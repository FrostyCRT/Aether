using UnityEngine;

// AJOUTÉ (2026-12-19, liste « Test et Remarques », bloc 3 : « des feedback quand on se prend des dégâts [...] et quand le
// player se soigne, des petites animations fluides ; pour le heal, des petits + verts qui volent et s'élèvent autour du
// joueur, un peu comme l'effet de slow violet des flèches vers le bas ») - deux retours sur le héros, dans le style de
// SlowIndicatorFX (sprites face caméra : lueur + contour sombre + forme claire, calque EnemyFX, toujours visibles) :
//  - SOIN : des « + » verts apparaissent autour du héros et montent en s'effaçant, décalés dans le temps (2 à 5 selon le
//    soin ; un seul, petit, pour la régénération) ;
//  - DÉGÂTS REÇUS : un éclat chaud bref sur le héros (lueur qui gonfle et s'éteint) et quelques étincelles projetées,
//    plus forts quand le coup retire une grande part des PV. Pas de rouge (réservé aux zones au sol) ni d'anneau (réservé
//    aux télégraphes ennemis). La vignette d'écran (GameUI.FlashDamageVignette) reste en plus.
// Aucun matériau du héros n'est touché (le dash et le Second Souffle jouent déjà sur ses matériaux). Ajouté au héros par
// HealthSystem ; objets créés une fois, réutilisés.
public class PlayerFeedbackFX : MonoBehaviour
{
    private const int PlusCount = 8;
    private const float PlusLife = 0.85f;
    private const float PlusRise = 1.3f;
    private const int SparkCount = 6;
    private const float HurtLife = 0.28f;

    private static readonly Color Green = new Color(0.45f, 1f, 0.45f, 1f);
    private static readonly Color GreenCore = new Color(0.86f, 1f, 0.84f, 1f);
    private static readonly Color GreenDark = new Color(0.03f, 0.22f, 0.06f, 1f);
    private static readonly Color HurtHot = new Color(1f, 0.93f, 0.82f, 1f);
    private static readonly Color HurtWarm = new Color(1f, 0.62f, 0.32f, 1f);
    private static Sprite _plus;

    private struct Plus { public float age, life, size, drift; public Vector3 offset; public bool on; }
    private struct Spark { public Vector3 pos, vel; }

    private GameObject _root;
    private SpriteRenderer[] _pGlow, _pBack, _pFront;
    private Plus[] _plus2 = new Plus[PlusCount];
    private float _nextHealBurst;

    private SpriteRenderer _hurtGlow;
    private SpriteRenderer[] _sparks;
    private Spark[] _sparkData = new Spark[SparkCount];
    private float _hurtAge = -1f, _hurtPower, _nextHurt;

    private void Awake()
    {
        _root = new GameObject("PlayerFeedbackFX");   // hors du héros : pas d'échelle du prefab
        _pGlow = new SpriteRenderer[PlusCount]; _pBack = new SpriteRenderer[PlusCount]; _pFront = new SpriteRenderer[PlusCount];
        for (int i = 0; i < PlusCount; i++)
        {
            _pGlow[i] = FXSprites.MakeRenderer(_root.transform, "HealGlow", FXSprites.Glow(), 60, 0f);
            _pBack[i] = FXSprites.MakeRenderer(_root.transform, "HealPlusBack", PlusSprite(), 61, 0f);
            _pFront[i] = FXSprites.MakeRenderer(_root.transform, "HealPlus", PlusSprite(), 62, 0f);
            _pBack[i].sharedMaterial = new Material(Shader.Find("Sprites/Default"));   // voir SlowIndicatorFX
            SetLayer(_pGlow[i], _pBack[i], _pFront[i]);
            _pGlow[i].enabled = _pBack[i].enabled = _pFront[i].enabled = false;
        }
        _hurtGlow = FXSprites.MakeRenderer(_root.transform, "HurtGlow", FXSprites.Glow(), 63, 0f);
        _hurtGlow.enabled = false;
        _sparks = new SpriteRenderer[SparkCount];
        for (int i = 0; i < SparkCount; i++)
        {
            _sparks[i] = FXSprites.MakeRenderer(_root.transform, "HurtSpark", FXSprites.Glow(), 64, 0f);
            _sparks[i].enabled = false;
        }
        SetLayer(_hurtGlow);
        SetLayer(_sparks);
    }

    private static void SetLayer(params SpriteRenderer[] rs)
    {
        if (RenderPriority.EnemyFxLayer < 0) return;
        foreach (SpriteRenderer r in rs) r.gameObject.layer = RenderPriority.EnemyFxLayer;
    }

    private void OnDestroy() { if (_root != null) Destroy(_root); }

    // « + » épais aux bords doux (même principe que le chevron de SlowIndicatorFX)
    private static Sprite PlusSprite()
    {
        if (_plus != null) return _plus;
        const int n = 128;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = Mathf.Abs((x + 0.5f) / n * 2f - 1f), v = Mathf.Abs((y + 0.5f) / n * 2f - 1f);
                // deux barres arrondies : distance à chaque barre (demi-épaisseur 0,2, demi-longueur 0,72)
                float dh = Mathf.Max(u - 0.52f, 0f), dv = Mathf.Max(v - 0.52f, 0f);
                float barH = Mathf.Sqrt(dh * dh + Mathf.Max(v - 0f, 0f) * Mathf.Max(v - 0f, 0f));
                float barV = Mathf.Sqrt(dv * dv + u * u);
                float d = Mathf.Min(barH, barV);
                float a = FXSprites.Smooth((0.2f - d) / 0.05f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        tex.Apply(true);
        _plus = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n, 0, SpriteMeshType.FullRect);
        return _plus;
    }

    // ------------------------------------------------------------------ API (HealthSystem)

    // fraction : part des PV max rendue. regen : tic de régénération (un seul petit « + »).
    public void Healed(float fraction, bool regen)
    {
        if (fraction <= 0f) return;
        float now = Time.time;
        if (!regen && now < _nextHealBurst) regen = true;   // soins rapprochés : on n'empile pas les gerbes
        int n = regen ? 1 : Mathf.Clamp(2 + Mathf.RoundToInt(fraction * 20f), 2, 5);
        if (!regen) _nextHealBurst = now + 0.35f;
        for (int k = 0; k < n; k++)
        {
            int slot = FreePlus();
            if (slot < 0) return;
            float ang = Random.Range(0f, Mathf.PI * 2f);
            float rad = Random.Range(0.45f, 0.95f);
            _plus2[slot] = new Plus
            {
                on = true,
                age = -k * 0.09f,                       // décalés dans le temps : un « flux » qui monte
                life = PlusLife * Random.Range(0.85f, 1.15f),
                size = (regen ? 0.55f : 0.75f) * Random.Range(0.8f, 1.15f),
                drift = Random.Range(-0.25f, 0.25f),
                offset = new Vector3(Mathf.Cos(ang) * rad * 1.1f, Random.Range(0.7f, 1.6f), Mathf.Sin(ang) * rad * 0.6f)
            };
        }
    }

    // fraction : part des PV max perdue par ce coup.
    public void Hurt(float fraction)
    {
        float now = Time.time;
        if (now < _nextHurt) return;
        _nextHurt = now + 0.12f;
        _hurtAge = 0f;
        _hurtPower = Mathf.Clamp01(0.45f + fraction * 4f);
        Vector3 center = transform.position + Vector3.up * 1.4f;
        for (int i = 0; i < SparkCount; i++)
        {
            float a = (i + Random.Range(-0.3f, 0.3f)) / SparkCount * Mathf.PI * 2f;
            _sparkData[i].pos = center;
            _sparkData[i].vel = new Vector3(Mathf.Cos(a), Random.Range(0.2f, 0.9f), Mathf.Sin(a)) * Random.Range(3.5f, 5.5f);
        }
    }

    private int FreePlus()
    {
        for (int i = 0; i < PlusCount; i++) if (!_plus2[i].on) return i;
        return -1;
    }

    // ------------------------------------------------------------------ animation (temps réel : ne se fige pas en pause)

    private void LateUpdate()
    {
        float dt = Time.unscaledDeltaTime;
        Camera cam = Camera.main;
        Quaternion face = cam != null ? cam.transform.rotation : Quaternion.Euler(65f, 0f, 0f);
        Vector3 toCam = cam != null ? -cam.transform.forward : Vector3.up;
        Vector3 basePos = transform.position;

        for (int i = 0; i < PlusCount; i++)
        {
            ref Plus p = ref _plus2[i];
            if (!p.on) continue;
            p.age += dt;
            if (p.age >= p.life) { p.on = false; _pGlow[i].enabled = _pBack[i].enabled = _pFront[i].enabled = false; continue; }
            if (p.age < 0f) { _pGlow[i].enabled = _pBack[i].enabled = _pFront[i].enabled = false; continue; }
            float t = p.age / p.life;
            float a = FXSprites.Smooth(t / 0.15f) * (1f - FXSprites.Smooth((t - 0.5f) / 0.5f));
            float s = p.size * (0.7f + 0.3f * FXSprites.Smooth(t / 0.25f));
            Vector3 pos = basePos + p.offset + Vector3.up * (PlusRise * FXSprites.EaseOutQuad(t)) + Vector3.right * (p.drift * t);
            _pGlow[i].enabled = _pBack[i].enabled = _pFront[i].enabled = true;
            _pFront[i].transform.SetPositionAndRotation(pos, face);
            _pFront[i].transform.localScale = Vector3.one * s;
            _pFront[i].color = FXSprites.A(Color.Lerp(GreenCore, Green, t * 1.5f), a);
            _pBack[i].transform.SetPositionAndRotation(pos - toCam * 0.02f, face);
            _pBack[i].transform.localScale = Vector3.one * (s * 1.3f);
            _pBack[i].color = FXSprites.A(GreenDark, a * 0.7f);
            _pGlow[i].transform.SetPositionAndRotation(pos - toCam * 0.03f, face);
            _pGlow[i].transform.localScale = Vector3.one * (s * 1.7f / 1.28f);   // Glow() mesure 1,28 m
            _pGlow[i].color = FXSprites.A(Green, a * 0.45f);
        }

        if (_hurtAge >= 0f)
        {
            _hurtAge += dt;
            float t = _hurtAge / HurtLife;
            if (t >= 1f)
            {
                _hurtAge = -1f;
                _hurtGlow.enabled = false;
                for (int i = 0; i < SparkCount; i++) _sparks[i].enabled = false;
            }
            else
            {
                Vector3 center = basePos + Vector3.up * 1.4f + toCam * 0.6f;
                float a = (1f - FXSprites.Smooth(t)) * _hurtPower;
                _hurtGlow.enabled = true;
                _hurtGlow.transform.SetPositionAndRotation(center, face);
                _hurtGlow.transform.localScale = Vector3.one * (Mathf.Lerp(2.2f, 3.8f, FXSprites.EaseOutQuad(t)) / 1.28f);
                _hurtGlow.color = FXSprites.A(Color.Lerp(HurtHot, HurtWarm, t), a * 0.95f);
                for (int i = 0; i < SparkCount; i++)
                {
                    _sparkData[i].pos += _sparkData[i].vel * dt;
                    _sparkData[i].vel *= Mathf.Max(0f, 1f - 6f * dt);
                    _sparks[i].enabled = true;
                    _sparks[i].transform.SetPositionAndRotation(_sparkData[i].pos + toCam * 0.6f, face);
                    _sparks[i].transform.localScale = Vector3.one * (0.45f * (1f - t * 0.6f) / 1.28f);
                    _sparks[i].color = FXSprites.A(Color.Lerp(HurtHot, HurtWarm, t), a);
                }
            }
        }
    }
}
