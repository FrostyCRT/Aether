using UnityEngine;

// AJOUTÉ (2026-12-21, idée de l'utilisateur : « quand l'ultime est prêt, le cristal du bâton doit être bleu scintillant, et
// quand on a l'ult x2, il est doré fort ») - le cristal du bâton dit où en est l'Ultime, sans regarder le bas de l'écran :
//  - rien de prêt : bâton d'origine ;
//  - 1 Ultime prêt : cristal BLEU lumineux, reflet qui monte, facettes qui scintillent, petit halo et quelques étincelles ;
//  - 2 Ultimes (version renforcée) : cristal DORÉ, halo plus grand, étincelles plus nombreuses qui montent.
// Chaque passage à un état plus fort lance un bref éclat. Pareil pour les trois héros (chacun a un bâton à cristal).
// Le cristal est un maillage à part (Resources/Heroes/StaffCrystal_<bâton>, fait par l'outil d'éditeur StaffCrystalBaker)
// posé exactement sur le bâton à chaque image, avec le shader Aether/StaffCrystal. Il n'est PAS enfant du bâton : le bâton
// fantôme de Lyra (matériaux remplacés) et le clone (copie du bâton) ne le récupèrent pas ; il se cache quand le bâton est
// caché ou change de matériau. Ajouté au héros par CrystalSystem ; tout est créé une fois.
public class StaffCrystalFX : MonoBehaviour
{
    private const int TwinkleCount = 14;
    private static readonly Color BlueTint = new Color(0.28f, 0.7f, 1f), BlueCore = new Color(0.82f, 0.96f, 1f), BlueDeep = new Color(0.05f, 0.2f, 0.62f);
    private static readonly Color GoldTint = new Color(1f, 0.72f, 0.18f), GoldCore = new Color(1f, 0.96f, 0.74f), GoldDeep = new Color(0.62f, 0.3f, 0.04f);
    private static readonly Color BlueGlow = new Color(0.35f, 0.75f, 1f), GoldGlow = new Color(1f, 0.74f, 0.25f);
    private static Sprite _twinkle;

    private static readonly int TintId = Shader.PropertyToID("_Tint"), CoreId = Shader.PropertyToID("_Core"), DeepId = Shader.PropertyToID("_Deep");
    private static readonly int MixId = Shader.PropertyToID("_Mix"), GlintId = Shader.PropertyToID("_Glint"), PopId = Shader.PropertyToID("_Pop");
    private static readonly int HeightId = Shader.PropertyToID("_Height");

    private CrystalSystem _crystal;
    private MeshRenderer _staff;
    private Material _staffMaterial;
    private GameObject _root;
    private Transform _shell;
    private MeshRenderer _shellRenderer;
    private Material _mat;
    private SpriteRenderer _halo, _haloCore;
    private SpriteRenderer[] _tw;
    private struct Twinkle { public float age, life, size, spin; public Vector3 offset, drift; public bool gold; }
    private readonly Twinkle[] _twData = new Twinkle[TwinkleCount];
    private float _mix, _gold, _pop = -1f, _spawnClock;
    private int _lastState;

    private void Start()
    {
        _crystal = GetComponent<CrystalSystem>();
        foreach (MeshRenderer r in GetComponentsInChildren<MeshRenderer>(true))
            if (r.name.StartsWith("Baton")) { _staff = r; break; }
        Shader shader = Shader.Find("Aether/StaffCrystal");
        Mesh mesh = _staff != null ? Resources.Load<Mesh>("Heroes/StaffCrystal_" + _staff.name) : null;
        if (_crystal == null || mesh == null || shader == null)
        {
            if (_staff != null) Debug.LogWarning("StaffCrystalFX : cristal ou shader introuvable pour " + _staff.name);
            enabled = false;
            return;
        }
        _staffMaterial = _staff.sharedMaterial;

        _root = new GameObject("StaffCrystalFX");   // hors du héros (voir en-tête)
        _shell = new GameObject("CrystalShell").transform;
        _shell.SetParent(_root.transform, false);
        _shell.gameObject.layer = _staff.gameObject.layer;
        _shell.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        _shellRenderer = _shell.gameObject.AddComponent<MeshRenderer>();
        _mat = new Material(shader);
        _mat.SetVector(HeightId, new Vector4(mesh.bounds.min.z, mesh.bounds.max.z, 0f, 0f));
        _shellRenderer.sharedMaterial = _mat;
        _shellRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _shellRenderer.receiveShadows = false;
        _shellRenderer.enabled = false;

        _halo = FXSprites.MakeRenderer(_root.transform, "CrystalHalo", FXSprites.Glow(), 40, 0f);
        _haloCore = FXSprites.MakeRenderer(_root.transform, "CrystalHaloCore", FXSprites.Glow(), 41, 0f);
        _tw = new SpriteRenderer[TwinkleCount];
        for (int i = 0; i < TwinkleCount; i++)
        {
            _tw[i] = FXSprites.MakeRenderer(_root.transform, "CrystalTwinkle", TwinkleSprite(), 42, 0f);
            _tw[i].enabled = false;
            _twData[i].life = -1f;
        }
        _halo.enabled = _haloCore.enabled = false;
    }

    private void OnDestroy()
    {
        if (_root != null) Destroy(_root);
        if (_mat != null) Destroy(_mat);
    }

    // étoile fine à 4 branches, cœur doux (scintillement)
    private static Sprite TwinkleSprite()
    {
        if (_twinkle != null) return _twinkle;
        const int n = 96;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                float au = Mathf.Abs(u), av = Mathf.Abs(v);
                // branches : très fines, s'amincissent vers la pointe
                float armH = Mathf.Clamp01(1f - av / (0.07f * (1f - au) + 0.004f)) * FXSprites.Smooth(1f - au);
                float armV = Mathf.Clamp01(1f - au / (0.07f * (1f - av) + 0.004f)) * FXSprites.Smooth(1f - av);
                float r = Mathf.Sqrt(u * u + v * v);
                float core = FXSprites.Smooth(1f - r / 0.32f);
                float a = Mathf.Clamp01(Mathf.Max(Mathf.Max(armH, armV), core * core));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        tex.Apply(true);
        _twinkle = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n, 0, SpriteMeshType.FullRect);   // 1 m
        return _twinkle;
    }

    private void LateUpdate()
    {
        float dt = Time.unscaledDeltaTime;
        GameManager gm = GameManager.Instance;
        int state = _crystal.UltimateLocked || (gm != null && gm.IsGameOver) ? 0 : Mathf.Min(_crystal.StoredUlts, 2);
        if (state > _lastState) { _pop = 0f; BurstTwinkles(state == 2 ? 7 : 5, state == 2); }
        _lastState = state;

        _mix = Mathf.MoveTowards(_mix, state > 0 ? 1f : 0f, dt / (state > 0 ? 0.18f : 0.3f));
        _gold = Mathf.MoveTowards(_gold, state == 2 ? 1f : 0f, dt / 0.25f);
        float pop = 0f;
        if (_pop >= 0f) { _pop += dt; pop = 1f - FXSprites.Smooth(_pop / 0.45f); if (_pop > 0.45f) _pop = -1f; }

        bool staffShown = _staff != null && _staff.enabled && _staff.gameObject.activeInHierarchy && _staff.sharedMaterial == _staffMaterial;
        bool show = staffShown && _mix > 0.001f;
        _shellRenderer.enabled = show;
        _halo.enabled = _haloCore.enabled = show;
        if (!show)
        {
            for (int i = 0; i < TwinkleCount; i++) { _tw[i].enabled = false; _twData[i].life = -1f; }
            return;
        }

        // posé sur le bâton (après l'animation)
        Transform st = _staff.transform;
        _shell.SetPositionAndRotation(st.position, st.rotation);
        _shell.localScale = st.lossyScale;

        _mat.SetColor(TintId, Color.Lerp(BlueTint, GoldTint, _gold));
        _mat.SetColor(CoreId, Color.Lerp(BlueCore, GoldCore, _gold));
        _mat.SetColor(DeepId, Color.Lerp(BlueDeep, GoldDeep, _gold));
        _mat.SetFloat(MixId, _mix);
        _mat.SetFloat(GlintId, Mathf.Lerp(1f, 1.4f, _gold));
        _mat.SetFloat(PopId, pop);

        Camera cam = Camera.main;
        Quaternion face = cam != null ? cam.transform.rotation : Quaternion.Euler(65f, 0f, 0f);
        Vector3 toCam = cam != null ? -cam.transform.forward : Vector3.up;
        Vector3 center = _shellRenderer.bounds.center;
        float t = Time.unscaledTime;

        // halo : léger battement, plus grand et plus fort en doré
        float beat = 0.5f + 0.5f * Mathf.Sin(t * Mathf.Lerp(3.2f, 4.4f, _gold));
        Color glow = Color.Lerp(BlueGlow, GoldGlow, _gold);
        float size = Mathf.Lerp(1.35f, 1.85f, _gold) * (1f + 0.08f * beat) * (1f + 0.9f * pop);
        _halo.transform.SetPositionAndRotation(center + toCam * 0.45f, face);
        _halo.transform.localScale = Vector3.one * (size / 1.28f);
        _halo.color = FXSprites.A(glow, _mix * (Mathf.Lerp(0.42f, 0.55f, _gold) + 0.1f * beat + 0.4f * pop));
        _haloCore.transform.SetPositionAndRotation(center + toCam * 0.5f, face);
        _haloCore.transform.localScale = Vector3.one * (size * 0.38f / 1.28f);
        _haloCore.color = FXSprites.A(Color.Lerp(glow, Color.white, 0.55f), _mix * (Mathf.Lerp(0.45f, 0.6f, _gold) + 0.4f * pop));

        // étincelles : 4 par seconde en bleu, 8 en doré
        if (state > 0)
        {
            _spawnClock += dt * (state == 2 ? 8f : 4f);
            while (_spawnClock >= 1f) { _spawnClock -= 1f; SpawnTwinkle(state == 2, false); }
        }
        for (int i = 0; i < TwinkleCount; i++)
        {
            ref Twinkle w = ref _twData[i];
            if (w.life < 0f) { _tw[i].enabled = false; continue; }
            w.age += dt;
            if (w.age >= w.life) { w.life = -1f; _tw[i].enabled = false; continue; }
            float k = w.age / w.life;
            float a = Mathf.Sin(k * Mathf.PI);
            Vector3 p = center + w.offset + w.drift * k + toCam * 0.55f;
            _tw[i].enabled = true;
            _tw[i].transform.SetPositionAndRotation(p, face * Quaternion.Euler(0f, 0f, w.spin + k * 40f));
            _tw[i].transform.localScale = Vector3.one * (w.size * (0.4f + 0.6f * a));
            Color c = w.gold ? Color.Lerp(GoldCore, GoldGlow, k * 0.6f) : Color.Lerp(BlueCore, BlueGlow, k * 0.6f);
            _tw[i].color = FXSprites.A(c, a * _mix);
        }
    }

    private void BurstTwinkles(int count, bool gold)
    {
        for (int i = 0; i < count; i++) SpawnTwinkle(gold, true);
    }

    private void SpawnTwinkle(bool gold, bool burst)
    {
        int slot = -1;
        for (int i = 0; i < TwinkleCount; i++) if (_twData[i].life < 0f) { slot = i; break; }
        if (slot < 0) return;
        Vector3 dir = Random.onUnitSphere;
        float reach = gold ? 0.5f : 0.38f;
        _twData[slot] = new Twinkle
        {
            age = 0f,
            life = Random.Range(0.35f, 0.6f) * (burst ? 1.2f : 1f),
            size = Random.Range(0.38f, 0.55f) * (gold ? 1.2f : 1f) * (burst ? 1.25f : 1f),
            spin = Random.value < 0.5f ? 0f : 45f,
            offset = dir * Random.Range(0.08f, reach),
            drift = burst ? dir * 0.45f : (gold ? Vector3.up * 0.35f : Vector3.up * 0.12f),
            gold = gold,
        };
    }
}
