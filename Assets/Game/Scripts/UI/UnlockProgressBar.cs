using TMPro;
using UnityEngine;
using UnityEngine.UI;

// AJOUTÉ (2026-12-24) - barre de progression du déblocage d'un héros par ennemis vaincus (Kael avec Aether, Lyra avec Kael ;
// voir MetaProgressionManager.AddUnlockKills). Construite en code, utilisée sur la fiche du héros verrouillé
// (CharacterSelectUI) et dans la petite fenêtre du retour au menu (UnlockToast) :
//  - rail sombre aux coins arrondis, liseré de la couleur du héros ;
//  - remplissage dans la couleur du héros (plus clair en haut), avec une tête lumineuse au bout ;
//  - un reflet traverse le remplissage de temps en temps ;
//  - compteur « 4 120 / 9 000 » au centre (optionnel) ;
//  - AnimateTo : le remplissage et le compteur glissent en douceur (départ rapide, arrivée lente), en temps réel (les écrans
//    de fin tournent jeu en pause).
public class UnlockProgressBar : MonoBehaviour
{
    private RectTransform _rect, _fillMask, _sheen;
    private Image _track, _border, _fill, _fillTop, _head, _sheenImg;
    private TextMeshProUGUI _count;
    private Color _accent = Color.white;
    private int _goal = 1;
    private float _shown, _from, _to, _animStart, _animDuration, _flash = 0f;
    private bool _animating;
    private float _nextSheen;

    public float Value01 => _goal > 0 ? _shown / _goal : 0f;

    public static UnlockProgressBar Create(RectTransform parent, Vector2 size, bool withCount, float countSize = 18f)
    {
        var go = new GameObject("UnlockProgressBar", typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.sizeDelta = size;
        var bar = go.AddComponent<UnlockProgressBar>();
        bar.Build(withCount, countSize);
        return bar;
    }

    private void Build(bool withCount, float countSize)
    {
        _rect = (RectTransform)transform;
        _border = NewImage("Border", _rect, Rounded, Image.Type.Sliced);
        Stretch(_border.rectTransform, -2f);
        _track = NewImage("Track", _rect, Rounded, Image.Type.Sliced);
        Stretch(_track.rectTransform, 0f);
        _track.color = new Color(0.05f, 0.04f, 0.07f, 0.92f);

        // le remplissage est un masque qui s'allonge : les coins arrondis du bout restent nets
        var mask = new GameObject("FillMask", typeof(RectTransform), typeof(RectMask2D));
        _fillMask = (RectTransform)mask.transform;
        _fillMask.SetParent(_rect, false);
        _fillMask.anchorMin = new Vector2(0f, 0f);
        _fillMask.anchorMax = new Vector2(0f, 1f);
        _fillMask.pivot = new Vector2(0f, 0.5f);
        _fillMask.offsetMin = new Vector2(2f, 2f);
        _fillMask.offsetMax = new Vector2(0f, -2f);

        _fill = NewImage("Fill", _fillMask, Rounded, Image.Type.Sliced);
        _fill.rectTransform.anchorMin = new Vector2(0f, 0f);
        _fill.rectTransform.anchorMax = new Vector2(0f, 1f);
        _fill.rectTransform.pivot = new Vector2(0f, 0.5f);
        _fillTop = NewImage("FillTop", _fill.rectTransform, TopBand, Image.Type.Simple);
        Stretch(_fillTop.rectTransform, 0f);

        _sheenImg = NewImage("Sheen", _fillMask, SheenSprite, Image.Type.Simple);
        _sheen = _sheenImg.rectTransform;
        _sheen.anchorMin = new Vector2(0f, 0f);
        _sheen.anchorMax = new Vector2(0f, 1f);
        _sheen.pivot = new Vector2(0.5f, 0.5f);

        _head = NewImage("Head", _rect, TreeSprites.Glow, Image.Type.Simple);
        _head.rectTransform.anchorMin = _head.rectTransform.anchorMax = new Vector2(0f, 0.5f);

        if (withCount)
        {
            var tgo = new GameObject("Count", typeof(RectTransform), typeof(TextMeshProUGUI));
            _count = tgo.GetComponent<TextMeshProUGUI>();
            _count.rectTransform.SetParent(_rect, false);
            Stretch(_count.rectTransform, 0f);
            _count.font = GameFonts.Body;
            _count.fontSize = countSize;
            _count.alignment = TextAlignmentOptions.Center;
            _count.color = Color.white;
            _count.raycastTarget = false;
            _count.textWrappingMode = TextWrappingModes.NoWrap;
            Material outlined = HudBar.OutlinedMaterial(GameFonts.Body != null ? GameFonts.Body.material : null, GameFonts.Outline(_count, 0.34f), new Color32(8, 6, 10, 255));
            if (outlined != null) _count.fontSharedMaterial = outlined;
        }
        _nextSheen = Time.unscaledTime + Random.Range(0.8f, 2f);
    }

    public void SetAccent(Color accent)
    {
        _accent = accent;
        Color b = Color.Lerp(accent, Color.black, 0.15f); b.a = 0.85f;
        _border.color = b;
        _fill.color = Color.Lerp(accent, Color.black, 0.18f);
        Color top = Color.Lerp(accent, Color.white, 0.45f); top.a = 0.55f;
        _fillTop.color = top;
    }

    // Valeur posée sans animation.
    public void SetValue(int value, int goal)
    {
        _goal = Mathf.Max(1, goal);
        _shown = _from = _to = Mathf.Clamp(value, 0, _goal);
        _animating = false;
        Apply();
    }

    // Glisse de « from » à « to » ; delay en secondes (temps réel).
    public void AnimateTo(int from, int to, int goal, float duration, float delay = 0f)
    {
        _goal = Mathf.Max(1, goal);
        _from = Mathf.Clamp(from, 0, _goal);
        _to = Mathf.Clamp(to, 0, _goal);
        _shown = _from;
        _animStart = Time.unscaledTime + delay;
        _animDuration = Mathf.Max(0.05f, duration);
        _animating = true;
        Apply();
    }

    public bool IsAnimating => _animating;

    // Petit éclat de toute la barre (déblocage atteint).
    public void Flash() => _flash = 1f;

    private void Update()
    {
        float now = Time.unscaledTime;
        if (_animating && now >= _animStart)
        {
            float k = Mathf.Clamp01((now - _animStart) / _animDuration);
            float e = 1f - Mathf.Pow(1f - k, 3f);                       // départ rapide, arrivée douce
            _shown = Mathf.Lerp(_from, _to, e);
            if (k >= 1f) { _shown = _to; _animating = false; if (_to >= _goal) Flash(); }
        }
        _flash = Mathf.MoveTowards(_flash, 0f, Time.unscaledDeltaTime * 1.6f);
        Apply();
    }

    private void Apply()
    {
        if (_rect == null) return;
        float w = _rect.rect.width, h = _rect.rect.height;
        float inner = Mathf.Max(0f, w - 4f);
        float v = _goal > 0 ? Mathf.Clamp01(_shown / _goal) : 0f;
        float fw = inner * v;
        // largeur mini = hauteur : le bout arrondi garde sa forme dès les premiers ennemis
        float drawn = v > 0f ? Mathf.Max(fw, h - 4f) : 0f;
        _fillMask.sizeDelta = new Vector2(drawn, _fillMask.sizeDelta.y);
        _fill.rectTransform.sizeDelta = new Vector2(drawn, 0f);

        // tête lumineuse au bout du remplissage (respire doucement)
        float t = Time.unscaledTime;
        bool show = v > 0f;
        _head.enabled = show;
        if (show)
        {
            // MODIFIÉ (2026-12-24, retour utilisateur : « légèrement trop lumineuse sur le bout, ça flash trop ») - halo plus petit,
            // plus teinté, respiration lente et faible
            float pulse = 0.85f + 0.15f * Mathf.Sin(t * 1.8f) + 0.4f * _flash;
            _head.rectTransform.anchoredPosition = new Vector2(drawn - h * 0.15f, 0f);
            _head.rectTransform.sizeDelta = Vector2.one * (h * 1.35f);
            Color hc = Color.Lerp(_accent, Color.white, 0.30f); hc.a = Mathf.Clamp01(0.28f * pulse);
            _head.color = hc;
        }

        // reflet : traverse le remplissage toutes les 2,5 à 4,5 s
        float sw = h * 2.2f;
        _sheen.sizeDelta = new Vector2(sw, 0f);
        if (t >= _nextSheen + 1.1f) _nextSheen = t + Random.Range(2.5f, 4.5f);
        float sk = (t - _nextSheen) / 1.1f;
        bool sheenOn = sk >= 0f && sk < 1f && drawn > sw * 0.5f;
        _sheenImg.enabled = sheenOn;
        if (sheenOn)
        {
            _sheen.anchoredPosition = new Vector2(Mathf.Lerp(-sw, drawn + sw, sk), 0f);
            _sheenImg.color = new Color(1f, 1f, 1f, 0.45f * Mathf.Sin(sk * Mathf.PI));
        }

        // éclat de déblocage : la barre s'illumine
        if (_flash > 0f)
        {
            Color b = Color.Lerp(Color.Lerp(_accent, Color.black, 0.15f), Color.white, _flash * 0.45f); b.a = 0.85f + 0.15f * _flash;
            _border.color = b;
        }

        if (_count != null) _count.text = Loc.Int(Mathf.RoundToInt(_shown)) + " / " + Loc.Int(_goal);
    }

    // ---------------------------------------------------------------- construction

    private static Image NewImage(string name, RectTransform parent, Sprite sprite, Image.Type type)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        var img = go.GetComponent<Image>();
        img.rectTransform.SetParent(parent, false);
        img.sprite = sprite;
        img.type = type;
        img.raycastTarget = false;
        if (type == Image.Type.Sliced) img.pixelsPerUnitMultiplier = 1.6f;
        return img;
    }

    private static void Stretch(RectTransform rt, float outset)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(-outset, -outset);
        rt.offsetMax = new Vector2(outset, outset);
    }

    // Rectangle arrondi blanc découpé en 9 (rayon 12 px dans une texture 32x32).
    private static Sprite _rounded, _topBand, _sheenSprite;
    internal static Sprite Rounded
    {
        get
        {
            if (_rounded != null) return _rounded;
            const int S = 32; const float R = 12f;
            var tex = NewTex(S, S);
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, R, S - R), cy = Mathf.Clamp(y + 0.5f, R, S - R);
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                    px[y * S + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(R - d + 0.5f) * 255f));
                }
            tex.SetPixels32(px); tex.Apply(false, true);
            _rounded = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(R, R, R, R));
            _rounded.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return _rounded;
        }
    }

    // Bande claire en haut du remplissage (relief), qui s'efface vers le milieu.
    private static Sprite TopBand
    {
        get
        {
            if (_topBand != null) return _topBand;
            const int W = 4, H = 32;
            var tex = NewTex(W, H);
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
            {
                float v = (y + 0.5f) / H;                          // 0 = bas, 1 = haut
                float a = Mathf.Clamp01((v - 0.45f) / 0.55f); a = a * a * (1f - TreeSprites.Smooth(0.9f, 1f, v) * 0.6f);
                for (int x = 0; x < W; x++) px[y * W + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
            tex.SetPixels32(px); tex.Apply(false, true);
            _topBand = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100f);
            _topBand.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return _topBand;
        }
    }

    // Reflet oblique doux.
    private static Sprite SheenSprite
    {
        get
        {
            if (_sheenSprite != null) return _sheenSprite;
            const int W = 64, H = 32;
            var tex = NewTex(W, H);
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = (x + 0.5f) / W * 2f - 1f, v = (y + 0.5f) / H * 2f - 1f;
                    float d = u + v * 0.35f;                        // bande penchée
                    float a = Mathf.Exp(-d * d * 9f);
                    px[y * W + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
                }
            tex.SetPixels32(px); tex.Apply(false, true);
            _sheenSprite = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100f);
            _sheenSprite.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return _sheenSprite;
        }
    }

    private static Texture2D NewTex(int w, int h) => new Texture2D(w, h, TextureFormat.RGBA32, false)
    {
        wrapMode = TextureWrapMode.Clamp,
        filterMode = FilterMode.Bilinear,
        hideFlags = HideFlags.DontUnloadUnusedAsset
    };
}
