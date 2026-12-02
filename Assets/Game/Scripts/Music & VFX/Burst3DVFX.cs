using System.Collections.Generic;
using UnityEngine;

// AJOUTÉ (2026-11-29, retour utilisateur : « la petite explosion/fragmentation n'est pas graphique [...] vu qu'on peut faire
// des modèles 3D ») - explosions faites de pièces 3D (Blender/build_burst_pieces.py) au lieu d'éclats plats :
//  - cristal : une couronne de pointes surgit du sol, penchées vers l'extérieur, des éclats volent en tournoyant ;
//  - boue : une couronne d'éclaboussure s'ouvre, des mottes retombent et laissent des taches.
// La couronne et les retombées s'arrêtent au rayon de dégâts. Instances réutilisées, nombre plafonné.
public class Burst3DVFX : MonoBehaviour
{
    private const int MaxActive = 12;
    private const float Life = 0.85f;
    private const float GroundY = 0.18f;

    private static readonly Stack<Burst3DVFX> _poolCrystal = new Stack<Burst3DVFX>();
    private static readonly Stack<Burst3DVFX> _poolMud = new Stack<Burst3DVFX>();
    private static readonly Dictionary<Color, Material> _materials = new Dictionary<Color, Material>();
    private static Mesh[] _spikes, _shards, _splashes, _clods, _walls, _druses;
    private static int _active;

    private const int Walls = 7, Arcs = 4;   // boue : pans d'éclaboussure, puis les jets ; arcs électriques
    private ElectricArcs _arcs;
    private Vector3[] _arcEnd;
    private float _nextCrackle;

    private static Material _bedMaterial;     // lit de cristaux : rubis sombre, pour ne pas se lire comme une zone de danger
    private bool _mud;
    private Transform[] _crown, _flying;
    private Vector3[] _crownScale, _velocity, _spinAxis;
    private float[] _delay, _spin, _size;
    private Quaternion[] _crownRotation;
    private bool[] _landed;
    private SpriteRenderer _flash, _stain;
    private MeshRenderer _pool;                 // nappe de boue (même matière que les flaques)
    private MaterialPropertyBlock _poolBlock;
    private Color _flashColor;
    private float _radius, _age;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        Reset();
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnScene;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnScene;
    }

    private static void OnScene(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode) => Reset();

    private static void Reset() { _active = 0; _poolCrystal.Clear(); _poolMud.Clear(); }

    public static void Crystal(Vector3 position, float radius, Color tint)
    {
        Color deep = Color.Lerp(tint, new Color(0.16f, 0.01f, 0.09f), 0.65f);
        Color light = Color.Lerp(tint, new Color(1f, 0.86f, 0.68f), 0.78f);
        Spawn(false, position, radius, Material(deep, Color.Lerp(tint, deep, 0.18f), light, 0.75f, 0.1f), Color.Lerp(tint, Color.white, 0.55f));
    }

    public static void Mud(Vector3 position, float radius)
    {
        Spawn(true, position, radius,
              Material(new Color(0.20f, 0.12f, 0.06f), new Color(0.50f, 0.32f, 0.16f), new Color(0.82f, 0.64f, 0.38f), 0.45f, 0.18f),
              new Color(1f, 0.9f, 0.5f));
    }

    private static Material Material(Color deep, Color tint, Color light, float gloss, float glow)
    {
        if (_materials.TryGetValue(tint, out Material material) && material != null) return material;
        material = new Material(Resources.Load<Shader>("Burst/BurstPiece"));
        material.SetColor("_Deep", deep);
        material.SetColor("_Color", tint);
        material.SetColor("_Light", light);
        material.SetFloat("_Gloss", gloss);
        material.SetFloat("_Glow", glow);
        _materials[tint] = material;
        return material;
    }

    private static bool LoadMeshes()
    {
        if (_spikes != null && _spikes[0] != null) return true;
        var all = new Dictionary<string, Mesh>();
        foreach (Mesh mesh in Resources.LoadAll<Mesh>("Burst/BurstPieces")) all[mesh.name] = mesh;
        if (!all.ContainsKey("Spike0")) return false;
        _spikes = new[] { all["Spike0"], all["Spike1"], all["Spike2"] };
        _shards = new[] { all["Shard0"], all["Shard1"] };
        _splashes = new[] { all["Geyser"] };
        _walls = new[] { all["Wall0"], all["Wall1"], all["Wall2"], all["Wall3"] };
        _druses = new[] { all["Druse0"], all["Druse1"] };
        _clods = new[] { all["Clod0"], all["Clod1"] };
        return true;
    }

    private static void Spawn(bool mud, Vector3 position, float radius, Material material, Color flash)
    {
        if (_active >= MaxActive || !LoadMeshes()) return;
        Stack<Burst3DVFX> pool = mud ? _poolMud : _poolCrystal;
        Burst3DVFX burst = null;
        while (pool.Count > 0 && burst == null) burst = pool.Pop();
        if (burst == null)
        {
            burst = new GameObject(mud ? "MudBurst3D" : "CrystalBurst3D").AddComponent<Burst3DVFX>();
            burst.Build(mud);
        }
        burst.gameObject.SetActive(true);
        _active++;
        burst.Play(position, radius, material, flash);
    }

    private void Build(bool mud)
    {
        _mud = mud;
        int crown = mud ? Walls + 4 : 13, flying = mud ? 24 : 11;   // boue : pans d'éclaboussure + masse centrale et petits jets
        _crown = new Transform[crown];
        _crownScale = new Vector3[crown];
        _crownRotation = new Quaternion[crown];
        _flying = new Transform[flying];
        _velocity = new Vector3[flying];
        _spinAxis = new Vector3[flying];
        _spin = new float[flying];
        _size = new float[flying];
        _landed = new bool[flying];
        _delay = new float[crown];
        for (int i = 0; i < crown; i++) _crown[i] = Piece("Crown", !mud ? (i == 12 ? _druses[0] : _spikes[i % 3]) : i < Walls ? _walls[i % 4] : _splashes[0]);
        for (int i = 0; i < flying; i++) _flying[i] = Piece("Flying", mud ? _clods[i % 2] : _shards[i % 2]);
        if (mud)
        {
            BuildPool();
            _arcs = gameObject.AddComponent<ElectricArcs>();
            _arcs.Setup(Arcs);
            _arcEnd = new Vector3[Arcs];
        }
        _flash = FXSprites.MakeRenderer(transform, "Flash", FXSprites.Glow(), -10, 0.1f);
        _stain = FXSprites.MakeRenderer(transform, "Stain", FXSprites.Glow(), -28, 0f);
    }

    private static Material _poolMaterial;

    private void BuildPool()
    {
        // même matière que les flaques (Aether/MudPool, utilisée par le prefab de la boue : présente dans la version finale)
        if (_poolMaterial == null)
        {
            Shader shader = Shader.Find("Aether/MudPool");
            if (shader == null) return;
            _poolMaterial = new Material(shader);
        }
        _pool = Piece("Pool", ManaWaveVFX.FlatQuad()).GetComponent<MeshRenderer>();
        _pool.sharedMaterial = _poolMaterial;
        _pool.sortingOrder = -29;
        _poolBlock = new MaterialPropertyBlock();
    }

    private Transform Piece(string name, Mesh mesh)
    {
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(transform, false);
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = go.GetComponent<MeshRenderer>();
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return go.transform;
    }

    private void Play(Vector3 position, float radius, Material material, Color flash)
    {
        transform.position = new Vector3(position.x, GroundY, position.z);
        _radius = Mathf.Max(0.6f, radius);
        _flashColor = flash;
        _age = 0f;
        float scale = Mathf.Clamp(_radius / 4f, 0.6f, 1.4f);

        int crown = _crown.Length;
        float start = Random.Range(0f, 360f);
        // boue : rien n'est régulier (retour : « si c'est toujours la même c'est redondant ») - nombre de pans, place, taille,
        // hauteur et départ de chaque morceau sont tirés à chaque explosion
        if (_mud) LayOutMud(material, scale, start);
        for (int i = 0; i < crown && !_mud; i++)
        {
            if (i == 12)
            {
                // le lit de cristaux qui remplit le centre (retour : « c'est creux entre les pics »)
                _crown[i].GetComponent<MeshFilter>().sharedMesh = _druses[Random.Range(0, _druses.Length)];
                _crown[i].localPosition = Vector3.zero;
                _crownRotation[i] = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                _crownScale[i] = new Vector3(_radius * 0.78f, scale * 2.6f, _radius * 0.78f);
                _delay[i] = 0f;
                if (_bedMaterial == null)
                {
                    _bedMaterial = new Material(material);
                    Color deep = material.GetColor("_Deep"), tint = material.GetColor("_Color");
                    _bedMaterial.SetColor("_Color", Color.Lerp(tint, deep, 0.55f));
                    _bedMaterial.SetColor("_Light", Color.Lerp(tint, deep, 0.1f));
                    _bedMaterial.SetFloat("_Gloss", 0.45f);
                }
                // la Frappe fantôme a sa propre couleur : elle garde le matériau de ses pointes
                bool ruby = material.GetColor("_Color").r > material.GetColor("_Color").b;
                _crown[i].GetComponent<MeshRenderer>().sharedMaterial = ruby ? _bedMaterial : material;
                continue;
            }
            // une pointe sur trois reste près du centre : le cœur de l'explosion est plein, le bord dessine la portée
            bool inner = i % 3 == 0;
            float angle = start + 360f / crown * i + Random.Range(-11f, 11f);
            Quaternion yaw = Quaternion.Euler(0f, angle, 0f);
            float distance = _radius * (inner ? Random.Range(0.12f, 0.3f) : Random.Range(0.52f, 0.72f));
            float height = scale * (inner ? Random.Range(1.5f, 2.1f) : Random.Range(1.1f, 1.7f));
            _crown[i].localPosition = yaw * Vector3.forward * distance;
            _crownRotation[i] = yaw * Quaternion.Euler(inner ? Random.Range(8f, 22f) : Random.Range(32f, 52f), 0f, Random.Range(-8f, 8f));
            _crownScale[i] = Vector3.one * height;
            _delay[i] = inner ? 0f : Random.Range(0.02f, 0.07f);
            _crown[i].GetComponent<MeshRenderer>().sharedMaterial = material;
        }
        for (int i = 0; i < _flying.Length; i++)
        {
            float angle = (_mud ? Random.Range(0f, 360f) : 360f / _flying.Length * i + Random.Range(-18f, 18f)) * Mathf.Deg2Rad;
            float reach = _radius * (_mud ? Random.Range(0.15f, 1.25f) : Random.Range(0.55f, 1f));
            float airTime = Random.Range(_mud ? 0.2f : 0.34f, _mud ? 0.65f : 0.55f);
            _velocity[i] = new Vector3(Mathf.Cos(angle) * reach / airTime, 9.81f * 1.6f * airTime * 0.5f, Mathf.Sin(angle) * reach / airTime);
            _spinAxis[i] = Random.onUnitSphere;
            _spin[i] = Random.Range(420f, 900f);
            _size[i] = scale * (_mud ? Mathf.Lerp(0.2f, 0.95f, Random.value * Random.value) : Random.Range(0.45f, 0.8f));
            _landed[i] = false;
            _flying[i].localPosition = Vector3.up * 0.4f;
            _flying[i].localRotation = Random.rotation;
            _flying[i].GetComponent<MeshRenderer>().sharedMaterial = material;
        }
        if (_mud) StartLightning();
        Animate(0f);
    }

    private void LayOutMud(Material material, float scale, float start)
    {
        int walls = Random.Range(4, Walls + 1);
        for (int i = 0; i < _crown.Length; i++)
        {
            var renderer = _crown[i].GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            if (i < Walls)
            {
                _crown[i].GetComponent<MeshFilter>().sharedMesh = _walls[Random.Range(0, _walls.Length)];
                float width = _radius * Random.Range(0.65f, 1.15f);
                float yaw = start + 360f / walls * i + Random.Range(-35f, 35f);
                _crown[i].localPosition = new Vector3(Random.Range(-0.5f, 0.5f), 0f, Random.Range(-0.5f, 0.5f));
                _crownRotation[i] = Quaternion.Euler(Random.Range(-7f, 7f), yaw, Random.Range(-7f, 7f));
                _crownScale[i] = i < walls ? new Vector3(width, scale * Random.Range(1.6f, 3.8f), width) : Vector3.zero;
                _delay[i] = Random.Range(0f, 0.13f);
            }
            else
            {
                bool main = i == Walls;
                Vector2 where = Random.insideUnitCircle * (_radius * (main ? 0.15f : 0.55f));
                float width = _radius * (main ? Random.Range(0.45f, 0.62f) : Random.Range(0.18f, 0.34f));
                _crown[i].localPosition = new Vector3(where.x, 0f, where.y);
                _crownRotation[i] = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                _crownScale[i] = new Vector3(width, scale * (main ? Random.Range(1.7f, 2.8f) : Random.Range(1.2f, 2.4f)), width);
                _delay[i] = main ? 0f : Random.Range(0.04f, 0.22f);   // les petits jets partent en retard
            }
        }
    }

    // La décharge de la surcharge : un gros éclair tombé du ciel et des arcs qui courent sur la boue jusqu'au bord.
    private void StartLightning()
    {
        for (int i = 0; i < Arcs; i++)
        {
            float angle = (360f / Arcs * i + Random.Range(-24f, 24f)) * Mathf.Deg2Rad;
            _arcEnd[i] = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (_radius * Random.Range(0.75f, 1.15f));
        }
        _nextCrackle = 0f;
        var gold = new Color(1f, 0.9f, 0.4f);
        Vector3 hit = transform.position + Vector3.up * 1.2f;
        Vector3 sky = hit + new Vector3(Random.Range(-4f, 4f), 7f, Random.Range(3f, 6f));
        LightningBolt3D.Strike(sky, hit, 0.6f, 0.3f);
    }

    private void UpdateLightning()
    {
        if (_age > 0.5f)
        {
            for (int i = 0; i < Arcs; i++) _arcs.Hide(i);
            return;
        }
        if (_age < _nextCrackle) return;
        _nextCrackle = _age + 0.07f;
        float fade = 1f - Mathf.Clamp01((_age - 0.3f) / 0.2f);
        Vector3 center = transform.position + Vector3.up * 1.7f;   // au-dessus de la boue qui jaillit
        for (int i = 0; i < Arcs; i++)
        {
            if (Random.value < 0.25f) { _arcs.Hide(i); continue; }
            Vector3 end = transform.position + _arcEnd[i] * Random.Range(0.85f, 1.1f) + Vector3.up * 0.9f;
            _arcs.Hide(i);
            _arcs.SetArc(i, center, end, _radius * 0.12f, 0.07f * fade, 0.9f * fade);
        }
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        _age += dt;
        if (_age >= Life)
        {
            gameObject.SetActive(false);
            _active = Mathf.Max(0, _active - 1);
            (_mud ? _poolMud : _poolCrystal).Push(this);
            return;
        }
        Animate(dt);
    }

    private void Animate(float dt)
    {
        for (int i = 0; i < _crown.Length; i++)
        {
            float t = _age - _delay[i];
            float rise = FXSprites.EaseOutBack(Mathf.Clamp01(t / 0.11f), 2.2f);
            float fall = FXSprites.Smooth(Mathf.Clamp01((t - 0.36f) / 0.28f));
            Vector3 s = _crownScale[i];
            // le cristal rentre dans le sol ; la couronne de boue s'ouvre en retombant
            float height = t <= 0f ? 0f : rise * (1f - fall);
            float width = _mud ? Mathf.Lerp(0.35f, 1f, FXSprites.EaseOutCubic(Mathf.Clamp01(t / 0.3f))) + 0.3f * fall : 1f - 0.4f * fall;
            if (!_mud && i == 12) width = Mathf.Lerp(0.3f, 1f, FXSprites.EaseOutCubic(Mathf.Clamp01(t / 0.16f)));
            _crown[i].localScale = new Vector3(s.x * width, s.y * height, s.z * width) * (fall >= 1f || t <= 0f ? 0f : 1f);
            _crown[i].localRotation = _crownRotation[i];
        }

        if (_mud) UpdateLightning();

        for (int i = 0; i < _flying.Length; i++)
        {
            Transform piece = _flying[i];
            float shrink = 1f - FXSprites.Smooth(Mathf.Clamp01((_age - 0.55f) / 0.3f));
            if (!_landed[i])
            {
                _velocity[i].y -= 9.81f * 1.6f * dt;
                piece.localPosition += _velocity[i] * dt;
                piece.Rotate(_spinAxis[i], _spin[i] * dt, Space.World);
                if (piece.localPosition.y <= 0.05f && _velocity[i].y < 0f)
                {
                    _landed[i] = true;
                    Vector3 p = piece.localPosition;
                    p.y = 0.05f;
                    piece.localPosition = p;
                }
            }
            Vector3 scale = Vector3.one * (_size[i] * shrink);
            if (_mud && _landed[i]) scale = new Vector3(scale.x * 1.6f, scale.y * 0.35f, scale.z * 1.6f);   // la motte s'écrase
            piece.localScale = scale;
        }

        float flash = Mathf.Clamp01(_age / 0.16f);
        FXSprites.SetFlat(_flash, Mathf.Lerp(_radius * 0.5f, _radius * 1.5f, FXSprites.EaseOutCubic(flash)), 0f);
        _flash.color = FXSprites.A(_flashColor, 0.85f * (1f - flash * flash));
        float stain = 1f - FXSprites.Smooth(Mathf.Clamp01((_age - 0.4f) / 0.45f));
        FXSprites.SetFlat(_stain, _radius * 1.9f, 0f);
        _stain.color = _mud ? new Color(0.2f, 0.12f, 0.05f, 0.4f * stain) : new Color(0.14f, 0.01f, 0.08f, 0.4f * stain);

        if (_pool == null) return;
        float spread = _radius * 2f * Mathf.Lerp(0.4f, 0.72f, FXSprites.EaseOutCubic(Mathf.Clamp01(_age / 0.25f)));
        _pool.transform.localPosition = Vector3.down * 0.03f;   // sous la masse en relief
        _pool.transform.localScale = new Vector3(spread, 1f, spread);
        _poolBlock.SetColor("_BaseColor", new Color(0.34f, 0.22f, 0.12f, stain));
        _pool.SetPropertyBlock(_poolBlock);
    }
}
