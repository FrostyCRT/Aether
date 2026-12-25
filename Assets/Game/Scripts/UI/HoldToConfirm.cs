using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// AJOUTÉ (2026-12-12, idée de l'utilisateur : « pour rendre un achat plus satisfaisant et éviter les erreurs, il faut MAINTENIR le
// bouton, la barre s'illumine / scintille de gauche à droite, et il faut aller jusqu'au bout pour que ça achète ») - posé sur le
// bouton d'achat de l'arbre de compétences (SkillTreeUI) et sur celui des cartes de Réputation (ReputationStatCardUI).
//
// Le bouton n'achète plus au clic : le composant lève `Confirmed` quand la barre arrive au bout. Tant que le bouton est maintenu
// (et que le curseur reste dessus), une teinte dorée avance de gauche à droite, avec un bord en dégradé (« fondue ») et quelques
// petits points lumineux à sa tête. Relâché ou curseur sorti avant la fin : elle REDESCEND en douceur (et reprend d'où elle est
// si on rappuie). Une fois acheté il faut relâcher avant de pouvoir recommencer.
//
// Rendu : shader dédié (Resources/Shaders/UIHoldFill) sur une image du même sprite que le bouton, donc calquée sur la forme du
// parchemin. MODIFIÉ (même jour, retour utilisateur : une 1re version trop chargée - halo, étoiles, balayage - a été refusée :
// « trop excessif, remet comme avant mais avec une sorte de fondue ») : version sobre.
// Tout tourne en temps réel (menus), rien n'est à poser dans la scène : les images sont créées ici.
//
// Pas d'IPointerEnterHandler ici : ButtonHoverFX ne pose pas son grossissement au survol sur un bouton qui en possède un. La
// présence du curseur sur le bouton est donc relue chaque image à partir des données du pointeur.
public class HoldToConfirm : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    // MODIFIÉ (2026-12-26, refonte « achat satisfaisant ») - 0,75 -> 0,85 s, et la barre ACCÉLÈRE (lente au départ, rapide à la
    // fin) : la tension monte au lieu d'un remplissage linéaire. Vibration de manette qui grandit avec la barre.
    public const float HoldSeconds = 0.85f;      // durée du maintien pour acheter
    private const float FlashSeconds = 0.45f;
    private const int PoolSize = 18;

    public event Action Confirmed;
    public float Progress => _progress;

    private Button _button;
    private RectTransform _rect;                  // zone du remplissage = celle de l'image du bouton
    private Image _fill;
    private Material _mat;
    private bool _flatFallback;                   // shader introuvable : simple remplissage uni
    private float _progress;
    private float _flashT;
    private float _emit;
    private bool _pressed, _consumed, _built;
    private PointerEventData _pointer;
    private float _nextRumble;

    // progression affichée : lente au départ, rapide à la fin
    private float Shown => _progress <= 0f ? 0f : Mathf.Pow(_progress, 1.45f);

    private struct Particle
    {
        public Image image;
        public Vector2 pos, vel;
        public float age, life, size;
        public bool alive;
    }
    private Particle[] _particles;

    private static Sprite _dot;
    private static readonly int ID_UVRect = Shader.PropertyToID("_UVRect");

    // Pose (ou retrouve) le composant sur un bouton.
    public static HoldToConfirm Attach(Button button)
    {
        if (button == null) return null;
        if (!button.TryGetComponent(out HoldToConfirm hold)) hold = button.gameObject.AddComponent<HoldToConfirm>();
        hold.Build();
        return hold;
    }

    private void Awake() => Build();

    private void Build()
    {
        if (_built) return;
        _button = GetComponent<Button>();
        if (_button == null) return;
        _built = true;

        Image target = _button.targetGraphic as Image;
        Transform parent = target != null ? target.transform : transform;
        Sprite sprite = target != null ? target.sprite : null;
        _rect = (RectTransform)parent;

        if (_dot == null) _dot = BuildDot();

        // la teinte : image du même sprite que le bouton, dessinée par le shader
        _fill = NewImage("HoldFill", parent, sprite);
        RectTransform fr = _fill.rectTransform;
        fr.anchorMin = Vector2.zero; fr.anchorMax = Vector2.one;
        fr.offsetMin = fr.offsetMax = Vector2.zero;
        Shader shader = Resources.Load<Shader>("Shaders/UIHoldFill");
        if (shader == null) shader = Shader.Find("Aether/UI/HoldFill");
        if (shader != null && shader.isSupported)
        {
            _mat = new Material(shader) { name = "HoldFill (instance)" };
            Vector4 uv = sprite != null ? UnityEngine.Sprites.DataUtility.GetOuterUV(sprite) : new Vector4(0f, 0f, 1f, 1f);
            _mat.SetVector(ID_UVRect, uv);   // constant : ne dépend pas des copies de matériau faites par les masques
            _fill.material = _mat;
        }
        else
        {
            _flatFallback = true;
            _fill.type = Image.Type.Filled;
            _fill.fillMethod = Image.FillMethod.Horizontal;
            _fill.fillOrigin = (int)Image.OriginHorizontal.Left;
            _fill.color = new Color(1f, 0.9f, 0.5f, 0.55f);
        }

        _particles = new Particle[PoolSize];
        for (int i = 0; i < PoolSize; i++)
        {
            Image im = NewImage("HoldSpark", parent, _dot);
            im.rectTransform.anchorMin = im.rectTransform.anchorMax = im.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            _particles[i].image = im;
        }

        // sous le texte et le prix du bouton (leurs objets viennent après dans la hiérarchie), au-dessus du parchemin
        int index = 0;
        _fill.transform.SetSiblingIndex(index++);
        for (int i = 0; i < PoolSize; i++) _particles[i].image.transform.SetSiblingIndex(index++);
        HideAll();
    }

    private static Image NewImage(string name, Transform parent, Sprite sprite)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        Image im = go.GetComponent<Image>();
        im.sprite = sprite;
        im.raycastTarget = false;      // ne doit jamais capter un clic
        im.preserveAspect = false;
        im.enabled = false;
        return im;
    }

    private void OnDestroy()
    {
        if (_mat != null) Destroy(_mat);
    }

    // petit point lumineux doux (disque dégradé), généré une fois pour tout le jeu
    private static Sprite BuildDot()
    {
        const int n = 48;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontUnloadUnusedAsset
        };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n * 0.5f, n * 0.5f)) / (n * 0.5f);
                float a = Mathf.Clamp01(1f - d);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
            }
        tex.Apply();
        Sprite sp = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        sp.hideFlags = HideFlags.DontUnloadUnusedAsset;
        return sp;
    }

    // ---- entrées -----------------------------------------------------------------------------------------------------
    public void OnPointerDown(PointerEventData e)
    {
        if (e.button != PointerEventData.InputButton.Left) return;
        if (_button == null || !_button.IsInteractable()) return;
        _pressed = true;
        _consumed = false;
        _pointer = e;
    }

    public void OnPointerUp(PointerEventData e)
    {
        _pressed = false;
        _consumed = false;
    }

    // Achat immédiat (outil de capture de la bande-annonce) : même retour visuel, sans maintien.
    public void Complete()
    {
        if (_button == null || !_button.IsInteractable()) return;
        _progress = 0f;
        Celebrate();
        Confirmed?.Invoke();
    }

    private bool PointerOver()
    {
        if (_pointer == null) return true;
        return RectTransformUtility.RectangleContainsScreenPoint(_rect, _pointer.position, _pointer.pressEventCamera);
    }

    // à l'achat : le bouton s'éclaire doucement et quelques points s'en échappent
    private void Celebrate()
    {
        _flashT = 1f;
        Rect r = _rect.rect;
        for (int i = 0; i < 8; i++)
        {
            Vector2 p = new Vector2(UnityEngine.Random.Range(r.xMin, r.xMax) - r.center.x, UnityEngine.Random.Range(-0.25f, 0.25f) * r.height);
            Spawn(p, new Vector2(UnityEngine.Random.Range(-20f, 20f), UnityEngine.Random.Range(30f, 80f)), UnityEngine.Random.Range(0.5f, 0.8f), UnityEngine.Random.Range(16f, 30f));
        }
    }

    private void Spawn(Vector2 pos, Vector2 vel, float life, float size)
    {
        for (int i = 0; i < PoolSize; i++)
        {
            if (_particles[i].alive) continue;
            _particles[i].alive = true;
            _particles[i].pos = pos; _particles[i].vel = vel;
            _particles[i].age = 0f; _particles[i].life = life; _particles[i].size = size;
            _particles[i].image.enabled = true;
            return;
        }
    }

    // ---- animation ---------------------------------------------------------------------------------------------------
    private void Update()
    {
        if (!_built) return;
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);   // un à-coup d'image ne doit pas sauter la barre

        bool usable = _button != null && _button.IsInteractable();
        if (!usable) { _pressed = false; _consumed = false; }

        bool holding = _pressed && !_consumed && usable && PointerOver();
        if (holding)
        {
            _progress += dt / HoldSeconds;
            if (Time.unscaledTime >= _nextRumble)
            {
                _nextRumble = Time.unscaledTime + 0.08f;
                float r = Shown;
                PadRumble.Pulse(0.04f + 0.22f * r, 0.03f + 0.30f * r, 0.1f);
            }
            if (_progress >= 1f)
            {
                _progress = 0f;
                _consumed = true;          // il faut relâcher avant de racheter
                Celebrate();
                Confirmed?.Invoke();
            }
        }
        else if (_progress > 0f)
        {
            // redescente douce : un peu plus vite quand la barre est haute, une queue souple près de zéro
            _progress = Mathf.Max(0f, _progress - dt * (0.9f + 1.6f * _progress));
        }

        Draw(holding, dt);
    }

    private void Draw(bool holding, float dt)
    {
        bool bar = _progress > 0.0005f;
        if (_flashT > 0f) _flashT = Mathf.Max(0f, _flashT - dt / FlashSeconds);

        bool showFill = bar || _flashT > 0f;
        if (_fill.enabled != showFill) _fill.enabled = showFill;
        if (showFill)
        {
            if (_flatFallback) _fill.fillAmount = Shown;
            // progression (r) et éclair d'achat (g) passent par la couleur des sommets : voir le shader
            else _fill.color = new Color(Shown, _flashT, 0f, 1f);
        }

        // quelques points lumineux à la tête de la barre pendant le maintien
        Rect rect = _rect.rect;
        if (holding && bar)
        {
            _emit -= dt;
            while (_emit <= 0f)
            {
                _emit += Mathf.Lerp(0.09f, 0.035f, Shown);   // plus d'étincelles à mesure que la barre approche du bout
                float x = rect.xMin + Shown * rect.width + UnityEngine.Random.Range(-0.08f, 0f) * rect.width - rect.center.x;
                float y = UnityEngine.Random.Range(-0.3f, 0.3f) * rect.height;
                Spawn(new Vector2(x, y), new Vector2(UnityEngine.Random.Range(-6f, 22f), UnityEngine.Random.Range(4f, 26f)), UnityEngine.Random.Range(0.4f, 0.65f), UnityEngine.Random.Range(12f, 24f));
            }
        }

        for (int i = 0; i < PoolSize; i++)
        {
            if (!_particles[i].alive) continue;
            ref Particle p = ref _particles[i];
            p.age += dt;
            float u = p.age / p.life;
            if (u >= 1f) { p.alive = false; p.image.enabled = false; continue; }
            p.pos += p.vel * dt;
            RectTransform rt = p.image.rectTransform;
            rt.anchoredPosition = p.pos;
            float size = p.size * (0.7f + 0.3f * (1f - u));
            rt.sizeDelta = new Vector2(size, size);
            float a = Mathf.Clamp01(u / 0.15f) * (1f - u) * 0.9f;
            p.image.color = new Color(1f, 0.95f, 0.75f, a);
        }
    }

    private void HideAll()
    {
        if (_fill != null) _fill.enabled = false;
        if (_particles != null)
            for (int i = 0; i < _particles.Length; i++)
            {
                _particles[i].alive = false;
                if (_particles[i].image != null) _particles[i].image.enabled = false;
            }
    }

    private void OnDisable()
    {
        // fiche fermée en plein maintien : rien ne doit rester rempli à la réouverture
        _pressed = _consumed = false;
        _progress = 0f;
        _flashT = 0f;
        HideAll();
    }
}
