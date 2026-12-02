using UnityEngine;
using System.Collections.Generic;

// AJOUTÉ (2026-11-29, retour utilisateur : « un vrai modèle 3D sur son déploiement [...] là c'est qu'une ligne jaune ») -
// éclairs en relief du sort Foudre (Blender/build_lightning_bolt.py) : du héros à la première cible, puis éclairs
// fourchus d'un ennemi au suivant, gerbe et flash à l'impact. Objets réutilisés (pool plafonné).
public static class LightningBolt3D
{
    private const int MaxActive = 48;
    private const float ShortLength = 4f, LongLength = 10f;
    private const float Chest = 0.7f;

    private static Mesh[] _short, _long;
    private static Material _material;
    private static readonly Stack<LightningBolt3DRunner> _pool = new Stack<LightningBolt3DRunner>();
    private static int _active;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        Reset();
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m) => Reset();

    private static void Reset()
    {
        _pool.Clear();
        _active = 0;
    }

    // La foudre part du héros (sa position, à hauteur de torse) vers la première cible. Une frappe venue du ciel a été
    // essayée et écartée : avec cette caméra on ne distingue pas « en haut » de « plus loin sur la carte ».
    // scale : 1 = le sort Foudre ; les fusions (« pas aussi imposantes », 2026-12-02) passent ~0,65, sans gerbe.
    public static void Cast(Vector3 from, Vector3 to, float scale = 1f)
    {
        to += Vector3.up * Chest;
        Spawn(from, to, 0.75f * scale, 0.22f);
        Impact(to, 0.7f * scale, scale >= 0.9f ? 2 : 0);
    }

    public static void Jump(Vector3 from, Vector3 to, float scale = 1f)
    {
        from += Vector3.up * Chest;   // à mi-corps : au ras du sol, la moitié de l'éclat disparaissait dessous
        to += Vector3.up * Chest;
        Spawn(from, to, 0.8f * scale, 0.2f);
        Impact(to, 0.6f * scale, 0);   // pas de gerbe sur les sauts : ennemis serrés, cela faisait un fouillis
    }

    // Éclair entre deux points EXACTS (les fusions : orbes, marécage...). thickness : 0,5 = entre l'ancien trait et le sort.
    public static void Strike(Vector3 from, Vector3 to, float thickness = 0.5f, float life = 0.18f)
    {
        Spawn(from, to, thickness, life);
    }

    public static void Flash(Vector3 at, float size) => LightningFlash3D.Spawn(at, size);

    private static void Impact(Vector3 at, float size, int spikes)
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        float start = Random.Range(0f, 120f);
        for (int i = 0; i < spikes; i++)
        {
            float a = (start + i * 120f + Random.Range(-20f, 20f)) * Mathf.Deg2Rad;
            Vector3 dir = cam.transform.right * Mathf.Cos(a) + cam.transform.up * Mathf.Sin(a);
            Spawn(at, at + dir * (1.1f * size), 0.55f * size, 0.14f);
        }
        LightningFlash3D.Spawn(at, size);
    }

    private static void Spawn(Vector3 from, Vector3 to, float thickness, float life)
    {
        if (_active >= MaxActive) return;
        if (_short == null || _short.Length == 0 || _short[0] == null) LoadMeshes();
        if (_material == null) _material = new Material(Shader.Find("Aether/LightningBolt"));
        if (_short.Length == 0 || _long.Length == 0) return;

        LightningBolt3DRunner runner = null;
        while (_pool.Count > 0 && runner == null) runner = _pool.Pop();
        if (runner == null) runner = new GameObject("LightningBolt3D").AddComponent<LightningBolt3DRunner>();
        runner.gameObject.SetActive(true);
        _active++;
        float length = (to - from).magnitude;
        // au-delà de 6, le modèle long : étirer le court donnait un zigzag presque droit
        bool far = length > 6f;
        float model = far ? LongLength : ShortLength;
        float width = Mathf.Clamp(length / ShortLength, 0.45f, far ? 0.9f : 1.1f) * thickness;
        runner.Play(far ? _long : _short, _material, from, to, width, length / model, life);
    }

    private static void LoadMeshes()
    {
        var shorts = new List<Mesh>();
        var longs = new List<Mesh>();
        foreach (Mesh mesh in Resources.LoadAll<Mesh>("Lightning/Bolts"))
            (mesh.name.StartsWith("Long") ? longs : shorts).Add(mesh);
        _short = shorts.ToArray();
        _long = longs.ToArray();
    }

    internal static void Release(LightningBolt3DRunner runner)
    {
        _active = Mathf.Max(0, _active - 1);
        runner.gameObject.SetActive(false);
        _pool.Push(runner);
    }
}

public class LightningBolt3DRunner : MonoBehaviour
{
    private static readonly int AlphaId = Shader.PropertyToID("_Alpha");

    private MeshFilter _filter;
    private MeshRenderer _renderer;
    private MaterialPropertyBlock _block;
    private Mesh[] _meshes;
    private Quaternion _facing;
    private float _width, _stretch, _life, _age, _nextShape;

    public void Play(Mesh[] meshes, Material material, Vector3 from, Vector3 to, float width, float stretch, float life)
    {
        if (_filter == null)
        {
            _filter = gameObject.AddComponent<MeshFilter>();
            _renderer = gameObject.AddComponent<MeshRenderer>();
            _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _renderer.sortingOrder = 12;
            _block = new MaterialPropertyBlock();
        }
        _renderer.sharedMaterial = material;
        _meshes = meshes;
        _width = width;
        _stretch = stretch;
        _life = life;
        _age = _nextShape = 0f;

        Camera cam = Camera.main;
        Vector3 toCamera = cam != null ? -cam.transform.forward : Vector3.up;   // le zigzag fait face à la caméra
        transform.position = from;
        _facing = Quaternion.LookRotation((from - to).normalized, toCamera);   // le modèle s'étend vers -Z
        Apply();
    }

    private void Update()
    {
        _age += Time.deltaTime;
        if (_age >= _life) { LightningBolt3D.Release(this); return; }
        Apply();
    }

    private void Apply()
    {
        if (_age >= _nextShape)   // l'éclair change de forme en crépitant
        {
            _nextShape = _age + 0.055f;
            _filter.sharedMesh = _meshes[Random.Range(0, _meshes.Length)];
            transform.rotation = _facing * Quaternion.Euler(0f, 0f, Random.value < 0.5f ? 0f : 180f);
        }
        float grow = Mathf.Clamp01(0.35f + _age / 0.05f);   // il jaillit de sa source
        float fade = 1f - Mathf.Clamp01((_age / _life - 0.6f) / 0.4f);
        transform.localScale = new Vector3(_width * (0.6f + 0.4f * fade), _width, _stretch * grow);
        _block.SetFloat(AlphaId, fade);
        _renderer.SetPropertyBlock(_block);
    }
}

// Éclat à l'impact : étoile face à la caméra et lueur douce, très brèves.
public class LightningFlash3D : MonoBehaviour
{
    private const float Life = 0.2f;
    private SpriteRenderer _glow, _star;
    private float _age, _size;

    private static readonly Stack<LightningFlash3D> _pool = new Stack<LightningFlash3D>();

    public static void Spawn(Vector3 at, float size)
    {
        LightningFlash3D flash = null;
        while (_pool.Count > 0 && flash == null) flash = _pool.Pop();
        if (flash == null)
        {
            flash = new GameObject("LightningFlash").AddComponent<LightningFlash3D>();
            flash._glow = FXSprites.MakeRenderer(flash.transform, "Glow", FXSprites.Glow(), 11, 0f);
            flash._star = FXSprites.MakeRenderer(flash.transform, "Star", ChestRewardVFX.StarSprite(), 13, 0f);
        }
        flash.gameObject.SetActive(true);
        flash.transform.position = at;
        Camera cam = Camera.main;
        if (cam != null) flash.transform.rotation = cam.transform.rotation;
        flash._age = 0f;
        flash._size = size;
        flash.Apply();
    }

    private void Update()
    {
        _age += Time.deltaTime;
        if (_age >= Life) { gameObject.SetActive(false); _pool.Push(this); return; }
        Apply();
    }

    private void Apply()
    {
        float t = _age / Life;
        FXSprites.SetFlat(_glow, 1.8f * _size * (0.7f + 0.5f * t), 0f);
        FXSprites.SetFlat(_star, 1.2f * _size * (1f - 0.5f * t), 40f * t);
        _glow.transform.localRotation = Quaternion.identity;            // face à la caméra, pas à plat
        _star.transform.localRotation = Quaternion.Euler(0f, 0f, 40f * t);
        _glow.color = new Color(1f, 0.82f, 0.25f, 0.4f * (1f - t));
        _star.color = new Color(1f, 0.97f, 0.8f, 1f - t * t);
    }
}
