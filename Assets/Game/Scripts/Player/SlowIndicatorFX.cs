using UnityEngine;

// AJOUTÉ (2026-12-10, retour utilisateur : « mettre un indicateur quand le player est slow, par le slow du boss 3 et le slow
// de l'araignée, [...] une petite animation violette avec des flèches qui descendent vers le bas en fondu rapide ») -
// tant que PlayerController.IsTemporarilySlowed : 3 chevrons violets pointés vers le bas glissent le long du héros
// (de la tête vers la taille) en apparaissant et s'effaçant vite, décalés dans le temps -> un « flux » qui tire vers le bas.
// Pas d'anneau ni de disque au sol (réservés aux télégraphes ennemis). Sprites face caméra, calque EnemyFX (toujours
// visibles, même au milieu des ennemis). Ajouté au héros à la volée par PlayerController.ApplyTemporarySlow.
public class SlowIndicatorFX : MonoBehaviour
{
    private const int Count = 3;
    private const float Cycle = 0.6f;            // durée de la descente d'un chevron
    private const float TopY = 2.6f, BottomY = 1.1f;
    private const float Size = 0.85f;
    private static readonly float[] OffsetX = { -0.75f, 0f, 0.75f };
    private static readonly float[] Phase = { 0.33f, 0f, 0.66f };
    private static readonly Color Violet = new Color(0.72f, 0.45f, 1f, 1f);
    private static readonly Color Core = new Color(0.93f, 0.86f, 1f, 1f);
    private static readonly Color Dark = new Color(0.16f, 0.05f, 0.3f, 1f);
    private static Sprite _thick;

    private PlayerController _pc;
    private SpriteRenderer[] _glow, _back, _arrow;
    private float _time, _presence;
    private GameObject _root;

    private void Awake()
    {
        _pc = GetComponent<PlayerController>();
        // racine hors du héros : ses enfants ne subissent pas l'échelle du prefab du personnage
        GameObject root = new GameObject("SlowIndicator");
        _root = root;
        _glow = new SpriteRenderer[Count];
        _back = new SpriteRenderer[Count];
        _arrow = new SpriteRenderer[Count];
        for (int i = 0; i < Count; i++)
        {
            _glow[i] = FXSprites.MakeRenderer(root.transform, "SlowGlow", FXSprites.Glow(), 60, 0f);
            _back[i] = FXSprites.MakeRenderer(root.transform, "SlowArrowBack", ThickChevron(), 61, 0f);
            _arrow[i] = FXSprites.MakeRenderer(root.transform, "SlowArrow", ThickChevron(), 62, 0f);
            // le contour sombre et la flèche partagent le sprite : matériaux distincts (voir FXSprites.SpriteMaterial)
            _back[i].sharedMaterial = new Material(Shader.Find("Sprites/Default"));
            if (RenderPriority.EnemyFxLayer >= 0)
                foreach (SpriteRenderer sr in new[] { _glow[i], _back[i], _arrow[i] }) sr.gameObject.layer = RenderPriority.EnemyFxLayer;
        }
    }

    // chevron « v » au trait épais (celui de FXSprites est fin, illisible à cette taille sur un héros sombre)
    private static Sprite ThickChevron()
    {
        if (_thick != null) return _thick;
        const int n = 128;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f, au = Mathf.Abs(u);
                float d = Mathf.Abs(v - (0.45f - au * 1.1f));
                float a = FXSprites.Smooth((0.22f - d) / 0.05f) * FXSprites.Smooth((0.82f - au) / 0.05f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        tex.Apply(true);
        _thick = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n, 0, SpriteMeshType.FullRect);
        return _thick;
    }

    private void OnDestroy() { if (_root != null) Destroy(_root); }

    private void LateUpdate()
    {
        bool slowed = _pc != null && _pc.IsTemporarilySlowed;
        float dt = Time.deltaTime;
        _presence = Mathf.MoveTowards(_presence, slowed ? 1f : 0f, dt / (slowed ? 0.12f : 0.25f));
        if (_presence <= 0f && !slowed)
        {
            for (int i = 0; i < Count; i++) { _glow[i].enabled = false; _back[i].enabled = false; _arrow[i].enabled = false; }
            _time = 0f;
            return;
        }
        _time += dt;

        Camera cam = Camera.main;
        Quaternion face = cam != null ? cam.transform.rotation : Quaternion.Euler(65f, 0f, 0f);
        Vector3 right = cam != null ? cam.transform.right : Vector3.right;
        Quaternion down = face * Quaternion.Euler(0f, 0f, 180f);

        for (int i = 0; i < Count; i++)
        {
            float p = Mathf.Repeat(_time / Cycle + Phase[i], 1f);
            float y = Mathf.Lerp(TopY, BottomY, FXSprites.EaseOutQuad(p));
            // apparition rapide, puis fondu
            float a = FXSprites.Smooth(p / 0.18f) * (1f - FXSprites.Smooth((p - 0.45f) / 0.55f)) * _presence;
            float s = Size * (i == 1 ? 1.1f : 0.85f);
            Vector3 pos = transform.position + Vector3.up * y + right * OffsetX[i];

            _arrow[i].enabled = _back[i].enabled = _glow[i].enabled = a > 0.001f;
            _arrow[i].transform.SetPositionAndRotation(pos, down);
            _arrow[i].transform.localScale = Vector3.one * s;
            _back[i].transform.SetPositionAndRotation(pos - (cam != null ? cam.transform.forward : Vector3.down) * -0.02f, down);
            _back[i].transform.localScale = Vector3.one * (s * 1.22f);
            _back[i].color = FXSprites.A(Dark, a * 0.75f);
            _arrow[i].color = FXSprites.A(Color.Lerp(Core, Violet, p), a);

            _glow[i].transform.SetPositionAndRotation(pos, face);
            _glow[i].transform.localScale = Vector3.one * (s * 1.6f / 1.28f);   // Glow() mesure 1,28 m
            _glow[i].color = FXSprites.A(Violet, a * 0.55f);
        }
    }
}
