using UnityEngine;

// AJOUTÉ (2026-12-09, retour utilisateur : « mettre une petite animation lorsqu'on l'a pris, là il despawn juste ») -
// ramassage de l'éclat de l'Éclipse : la gemme s'élève en tournoyant et gonfle, puis file dans le héros en laissant une
// traînée lavande ; à l'arrivée, éclair de lumière, colonne de lumière sur le héros, éclats de cristal et étincelles.
// Pas d'anneau au sol (grammaire visuelle : anneau lisse = télégraphe ennemi). Tout se détruit seul (~1,5 s).
public class EclipseShardCollectFX : MonoBehaviour
{
    private const float RiseTime = 0.35f, FlyTime = 0.32f, BurstTime = 0.8f;
    private const int FragmentCount = 12;

    private Transform _gem, _player;
    private Vector3 _start, _apex;
    private float _gemScale, _t;
    private Color _lavender, _night;
    private SpriteRenderer _flare, _burst, _column;
    private TrailRenderer _trail;
    private SpriteRenderer[] _frags;
    private Vector3[] _fragVel;
    private bool _burstDone;
    private Vector3 _burstPos;
    private static Material _trailMat;

    public static void Spawn(Transform gem, Transform player, Color lavender, Color night)
    {
        var go = new GameObject("EclipseShardCollect");
        go.transform.position = gem.position;
        var fx = go.AddComponent<EclipseShardCollectFX>();
        fx.Init(gem, player, lavender, night);
    }

    private void Init(Transform gem, Transform player, Color lavender, Color night)
    {
        _gem = gem; _player = player; _lavender = lavender; _night = night;
        _gem.SetParent(transform, true);
        _start = _gem.position;
        _apex = _start + Vector3.up * 1.3f;
        _gemScale = _gem.localScale.x;

        _flare = FXSprites.MakeRenderer(transform, "Flare", FXSprites.Glow(), 47, 0f);
        _burst = FXSprites.MakeRenderer(transform, "Burst", FXSprites.Glow(), 48, 0f);
        _column = FXSprites.MakeRenderer(transform, "Column", FXSprites.Pillar(), 42, 0f);

        if (_trailMat == null) _trailMat = new Material(Shader.Find("Sprites/Default")) { mainTexture = FXSprites.Glow().texture };
        _trail = _gem.gameObject.AddComponent<TrailRenderer>();
        _trail.sharedMaterial = _trailMat;
        _trail.time = 0.28f;
        _trail.minVertexDistance = 0.05f;
        _trail.widthMultiplier = 0.9f;
        _trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(_lavender, 0.4f), new GradientColorKey(_night, 1f) },
                  new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
        _trail.colorGradient = g;
        _trail.sortingOrder = 45;
        _trail.emitting = false;
        _trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private void Update()
    {
        _t += Time.deltaTime;
        Camera cam = Camera.main;
        Quaternion face = cam != null ? cam.transform.rotation : Quaternion.identity;
        Vector3 toCam = cam != null ? -cam.transform.forward : Vector3.up;
        Vector3 target = _player != null ? _player.position + Vector3.up * 0.4f : _start;

        if (_gem != null)
        {
            float spin;
            if (_t < RiseTime)
            {
                // s'élève, tourne de plus en plus vite, gonfle
                float k = _t / RiseTime;
                _gem.position = Vector3.Lerp(_start, _apex, FXSprites.EaseOutCubic(k));
                _gem.localScale = Vector3.one * _gemScale * (1f + 0.35f * FXSprites.EaseOutBack(k, 2f));
                spin = Mathf.Lerp(180f, 1080f, k * k);
                SetBillboard(_flare, _gem.position + toCam * 0.4f, face, 1.4f + 2.2f * k, Color.Lerp(_lavender, Color.white, 0.4f), 0.25f + 0.45f * k);
            }
            else
            {
                // file dans le héros en rétrécissant, avec une traînée
                float k = Mathf.Clamp01((_t - RiseTime) / FlyTime);
                float e = k * k;
                _trail.emitting = true;
                Vector3 p = Vector3.Lerp(_apex, target, e);
                p += Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.8f;
                _gem.position = p;
                _gem.localScale = Vector3.one * _gemScale * Mathf.Lerp(1.35f, 0.2f, e);
                spin = 1080f;
                SetBillboard(_flare, p + toCam * 0.4f, face, Mathf.Lerp(3.6f, 1.2f, e), Color.Lerp(_lavender, Color.white, 0.4f), 0.7f * (1f - 0.5f * e));
                if (k >= 1f) Burst(target);
            }
            if (_gem != null) _gem.rotation = face * Quaternion.Euler(0f, _t * spin, 0f);
        }

        if (_burstDone) AnimateBurst(face, toCam);

        if (_t > RiseTime + FlyTime + BurstTime + 0.3f) Destroy(gameObject);
    }

    private void Burst(Vector3 at)
    {
        if (_burstDone) return;
        _burstDone = true;
        _burstPos = at;
        // la gemme disparaît dans le héros ; la traînée s'éteint seule
        _trail.transform.SetParent(transform, true);
        _trail.emitting = false;
        var mr = _gem.GetComponent<MeshRenderer>();
        if (mr != null) mr.enabled = false;
        _gem = null;
        _flare.color = Color.clear;

        ImpactSparkVFX.Spawn(at, _lavender, 2.2f);
        ImpactSparkVFX.Spawn(at, _night, 1.5f);
        CameraShakeFX.Shake(0.2f);

        _frags = new SpriteRenderer[FragmentCount];
        _fragVel = new Vector3[FragmentCount];
        for (int i = 0; i < FragmentCount; i++)
        {
            var sr = FXSprites.MakeRenderer(transform, "Frag" + i, FXSprites.CrystalFragment(i % 3), 46, 0f);
            sr.transform.position = at;
            float a = (i + Random.value * 0.6f) / FragmentCount * Mathf.PI * 2f;
            _fragVel[i] = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Random.Range(3.5f, 6f) + Vector3.up * Random.Range(2.5f, 5f);
            _frags[i] = sr;
        }
    }

    private float _burstT;

    private void AnimateBurst(Quaternion face, Vector3 toCam)
    {
        _burstT += Time.deltaTime;
        float k = Mathf.Clamp01(_burstT / BurstTime);

        // éclair : grand halo blanc-lavande qui s'ouvre et s'éteint vite
        float fk = Mathf.Clamp01(_burstT / 0.45f);
        SetBillboard(_burst, _burstPos + toCam * 0.8f, face, 2f + 6f * FXSprites.EaseOutCubic(fk), Color.Lerp(Color.white, _lavender, fk), 0.85f * (1f - fk));

        // colonne de lumière sur le héros
        Vector3 ground = new Vector3(_burstPos.x, 0.1f, _burstPos.z);
        _column.transform.position = ground;
        _column.transform.rotation = face;
        float cw = Mathf.Lerp(2.6f, 0.6f, k) / _column.sprite.bounds.size.x;
        float ch = 9f * FXSprites.EaseOutCubic(Mathf.Clamp01(_burstT / 0.2f)) / _column.sprite.bounds.size.y;
        _column.transform.localScale = new Vector3(cw, ch, 1f);
        _column.color = FXSprites.A(Color.Lerp(Color.white, _lavender, k), 0.7f * (1f - k));

        // éclats de cristal projetés, retombent et s'éteignent
        for (int i = 0; i < FragmentCount; i++)
        {
            var sr = _frags[i];
            _fragVel[i] += Vector3.down * 14f * Time.deltaTime;
            sr.transform.position += _fragVel[i] * Time.deltaTime;
            sr.transform.rotation = face * Quaternion.Euler(0f, 0f, _burstT * (i % 2 == 0 ? 540f : -420f) + i * 40f);
            float s = 0.45f * (1f - 0.5f * k) / Mathf.Max(0.01f, sr.sprite.bounds.size.x);
            sr.transform.localScale = new Vector3(s, s, 1f);
            sr.color = FXSprites.A(i % 3 == 0 ? Color.white : _lavender, 1f - k * k);
        }
    }

    private static void SetBillboard(SpriteRenderer sr, Vector3 pos, Quaternion face, float size, Color c, float alpha)
    {
        sr.transform.position = pos;
        sr.transform.rotation = face;
        float s = size / Mathf.Max(0.01f, sr.sprite.bounds.size.x);
        sr.transform.localScale = new Vector3(s, s, 1f);
        sr.color = FXSprites.A(c, Mathf.Clamp01(alpha));
    }
}
