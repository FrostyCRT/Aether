using UnityEngine;

// AJOUTÉ (2026-12-19, liste « Test et Remarques », bloc 3 : « des feedback quand on se prend des dégâts [...] et quand le
// player se soigne, des petites animations fluides ; pour le heal, des petits + verts qui volent et s'élèvent autour du
// joueur, un peu comme l'effet de slow violet des flèches vers le bas ») - deux retours sur le héros, dans le style de
// SlowIndicatorFX (sprites face caméra : lueur + contour sombre + forme claire, calque EnemyFX, toujours visibles) :
//  - SOIN : des « + » verts apparaissent autour du héros et montent en s'effaçant, décalés dans le temps (2 à 5 selon le
//    soin) ; rien pour la régénération automatique (2026-12-21) ;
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

    // ABSORPTION au dash (2026-12-21, demande utilisateur) : le projectile éclate en éclats de mana bleus aspirés par le
    // héros, qui s'illumine brièvement quand ils arrivent.
    // MODIFIÉ (2026-12-21, « un peu trop fort ») : 4 éclats plus petits (2 si un autre tir vient d'être absorbé), lueur
    // d'arrivée plus petite et plus douce.
    private const int MoteCount = 24, MotesPerAbsorb = 4;
    private const float MoteLife = 0.3f, PulseLife = 0.26f;
    private float _lastAbsorb = -10f;
    private static readonly Color ManaCore = new Color(0.88f, 0.98f, 1f, 1f);
    private static readonly Color ManaBlue = new Color(0.1f, 0.75f, 1f, 1f);
    private struct Mote { public float age, life, size; public Vector3 from, side; public bool on; }
    private SpriteRenderer[] _mGlow, _mCore;
    private Mote[] _motes = new Mote[MoteCount];
    private SpriteRenderer _pulse;
    private float _pulseAge = -1f;

    // ESQUIVE (2026-12-25, voir HealthSystem.StartDodge) : léger reflet argenté qui respire sur le héros pendant l'esquive,
    // et un petit éclair argenté à chaque coup esquivé. Bleu argenté = couleur propre à l'esquive (HealthSystem.DodgeColor).
    private static readonly Color Silver = new Color(0.86f, 0.94f, 1f, 1f);
    private SpriteRenderer _guard, _dodgeFlash;
    private float _guardUntil = -1f, _guardStart, _dodgeFlashAge = -1f;

    public void Protected(float duration)
    {
        _guardStart = Time.time;
        _guardUntil = Time.time + duration;
    }

    public void DodgeFlash()
    {
        if (_dodgeFlashAge < 0f || _dodgeFlashAge > 0.1f) _dodgeFlashAge = 0f;
    }

    private void UpdateDodge(float dt, Quaternion face, Vector3 toCam, Vector3 basePos)
    {
        Vector3 chest = basePos + Vector3.up * 0.9f + toCam * 0.6f;
        float now = Time.time;
        if (now < _guardUntil)
        {
            float t = now - _guardStart, left = _guardUntil - now;
            float a = FXSprites.Smooth(t / 0.15f) * FXSprites.Smooth(left / 0.3f) * (0.32f + 0.12f * Mathf.Sin(t * 14f));
            _guard.enabled = true;
            _guard.transform.SetPositionAndRotation(chest, face);
            _guard.transform.localScale = Vector3.one * (2.6f / 1.28f);
            _guard.color = FXSprites.A(Silver, a);
        }
        else if (_guard.enabled) _guard.enabled = false;

        if (_dodgeFlashAge < 0f) return;
        _dodgeFlashAge += dt;
        float p = _dodgeFlashAge / 0.22f;
        if (p >= 1f) { _dodgeFlashAge = -1f; _dodgeFlash.enabled = false; return; }
        _dodgeFlash.enabled = true;
        _dodgeFlash.transform.SetPositionAndRotation(chest + toCam * 0.05f, face);
        _dodgeFlash.transform.localScale = Vector3.one * (Mathf.Lerp(1.6f, 3.2f, FXSprites.EaseOutQuad(p)) / 1.28f);
        _dodgeFlash.color = FXSprites.A(Silver, 0.7f * (1f - FXSprites.Smooth(p)));
    }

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
        _mGlow = new SpriteRenderer[MoteCount]; _mCore = new SpriteRenderer[MoteCount];
        for (int i = 0; i < MoteCount; i++)
        {
            _mGlow[i] = FXSprites.MakeRenderer(_root.transform, "AbsorbGlow", FXSprites.Glow(), 65, 0f);
            _mCore[i] = FXSprites.MakeRenderer(_root.transform, "AbsorbCore", FXSprites.Glow(), 66, 0f);
            _mGlow[i].enabled = _mCore[i].enabled = false;
        }
        _pulse = FXSprites.MakeRenderer(_root.transform, "AbsorbPulse", FXSprites.Glow(), 63, 0f);
        _pulse.enabled = false;
        SetLayer(_mGlow); SetLayer(_mCore); SetLayer(_pulse);
        SetLayer(_hurtGlow);
        SetLayer(_sparks);
        _guard = FXSprites.MakeRenderer(_root.transform, "DodgeGuard", FXSprites.Glow(), 59, 0f);
        _dodgeFlash = FXSprites.MakeRenderer(_root.transform, "DodgeFlash", FXSprites.Glow(), 63, 0f);
        _guard.enabled = _dodgeFlash.enabled = false;
        SetLayer(_guard, _dodgeFlash);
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

    // fraction : part des PV max rendue. regen : un seul petit « + » (soins rapprochés).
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

    // point : position du projectile absorbé (EnemyProjectile).
    public void Absorbed(Vector3 point)
    {
        int made = 0, want = Time.unscaledTime - _lastAbsorb < 0.25f ? 2 : MotesPerAbsorb;
        _lastAbsorb = Time.unscaledTime;
        for (int i = 0; i < MoteCount && made < want; i++)
        {
            if (_motes[i].on) continue;
            float a = (made + Random.Range(-0.3f, 0.3f)) / want * Mathf.PI * 2f;
            Vector3 dir = new Vector3(Mathf.Cos(a), 0.25f, Mathf.Sin(a));
            _motes[i] = new Mote
            {
                on = true, age = -made * 0.02f, life = MoteLife * Random.Range(0.85f, 1.2f), size = Random.Range(0.42f, 0.58f),
                from = point, side = dir * Random.Range(1.3f, 2.1f)   // s'écarte d'abord du projectile, puis file vers le héros
            };
            made++;
        }
    }

    private void UpdateAbsorb(float dt, Quaternion face, Vector3 toCam, Vector3 basePos)
    {
        Vector3 chest = basePos + Vector3.up * 0.4f;   // pivot du héros à hauteur de torse
        for (int i = 0; i < MoteCount; i++)
        {
            ref Mote m = ref _motes[i];
            if (!m.on) continue;
            m.age += dt;
            if (m.age >= m.life)
            {
                m.on = false; _mGlow[i].enabled = _mCore[i].enabled = false;
                if (_pulseAge < 0f || _pulseAge > 0.12f) _pulseAge = 0f;
                continue;
            }
            if (m.age < 0f) continue;
            float t = m.age / m.life;
            // courbe : départ -> écart -> héros (suit le héros pendant son dash)
            Vector3 mid = m.from + m.side;
            Vector3 pos = Vector3.Lerp(Vector3.Lerp(m.from, mid, t), Vector3.Lerp(mid, chest, t), t) + toCam * 0.8f;
            float a = FXSprites.Smooth(t / 0.12f);
            float s = m.size * (1f - 0.45f * t);
            _mGlow[i].enabled = _mCore[i].enabled = true;
            _mGlow[i].transform.SetPositionAndRotation(pos, face);
            _mGlow[i].transform.localScale = Vector3.one * (s * 2f / 1.28f);
            _mGlow[i].color = FXSprites.A(ManaBlue, a * 0.7f);
            _mCore[i].transform.SetPositionAndRotation(pos + toCam * 0.02f, face);
            _mCore[i].transform.localScale = Vector3.one * (s / 1.28f);
            _mCore[i].color = FXSprites.A(ManaCore, a);
        }
        if (_pulseAge < 0f) return;
        _pulseAge += dt;
        float p = _pulseAge / PulseLife;
        if (p >= 1f) { _pulseAge = -1f; _pulse.enabled = false; return; }
        _pulse.enabled = true;
        _pulse.transform.SetPositionAndRotation(chest + toCam * 0.6f, face);
        _pulse.transform.localScale = Vector3.one * (Mathf.Lerp(1.3f, 2.3f, FXSprites.EaseOutQuad(p)) / 1.28f);
        _pulse.color = FXSprites.A(Color.Lerp(ManaCore, ManaBlue, p * 1.5f), 0.55f * (1f - FXSprites.Smooth(p)));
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

        UpdateAbsorb(dt, face, toCam, basePos);
        UpdateDodge(dt, face, toCam, basePos);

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
