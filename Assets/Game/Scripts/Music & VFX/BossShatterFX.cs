using UnityEngine;
using System.Collections.Generic;

// AJOUTÉ (2026-11-29, retour utilisateur : « revoir le visuel de la mort des boss, actuellement c'est pas très beau ») -
// à la place du disque blanc, des anneaux et de la colonne floue, des pièces 3D à la couleur du boss :
//  1. pendant qu'il tremble, des cristaux percent le sol autour de lui un à un et des éclats se détachent de son corps ;
//  2. au final, il vole en éclats : gros blocs et débris qui retombent, tournoient, puis s'enfoncent ; les cristaux
//     basculent vers l'extérieur ; quelques fragments lumineux montent en spirale.
public class BossShatterFX : MonoBehaviour
{
    private const int Spikes = 10;
    private const float Gravity = 22f;

    private class Piece
    {
        public Transform t;
        public Vector3 velocity, axis;
        public float spin, size, age, life, landedAt = -1f;
        public bool soul;
        public float angle, radius, rise;
    }

    private static Mesh[] _spikeMeshes, _shardMeshes;
    private static readonly Dictionary<Color, Material> _materials = new Dictionary<Color, Material>();

    private readonly List<Piece> _pieces = new List<Piece>(96);
    private Transform[] _spikes;
    private Quaternion[] _spikeRotation;
    private float[] _spikeSize, _spikeDelay;
    private Material _material, _bright;
    private SpriteRenderer _flash, _scorch;
    private Vector3 _ground;
    private Color _color;
    private float _radius, _build, _age, _burstAge = -1f, _nextChip;

    private static bool Load()
    {
        if (_spikeMeshes != null && _spikeMeshes[0] != null) return true;
        var all = new Dictionary<string, Mesh>();
        foreach (Mesh mesh in Resources.LoadAll<Mesh>("Burst/BurstPieces")) all[mesh.name] = mesh;
        if (!all.ContainsKey("Spike0")) return false;
        _spikeMeshes = new[] { all["Spike0"], all["Spike1"], all["Spike2"] };
        _shardMeshes = new[] { all["Shard0"], all["Shard1"] };
        return true;
    }

    private static Material MaterialFor(Color color, float glow)
    {
        Color key = new Color(color.r, color.g, color.b, glow);
        if (_materials.TryGetValue(key, out Material m) && m != null) return m;
        m = new Material(Resources.Load<Shader>("Burst/BurstPiece"));
        m.SetColor("_Deep", Color.Lerp(color, new Color(0.06f, 0.03f, 0.1f), 0.7f));
        m.SetColor("_Color", Color.Lerp(color, Color.black, 0.12f));
        m.SetColor("_Light", Color.Lerp(color, Color.white, 0.65f));
        m.SetFloat("_Gloss", 0.75f);
        m.SetFloat("_Glow", glow);
        _materials[key] = m;
        return m;
    }

    // build : durée de la montée avant l'éclatement (celle de la séquence de mort).
    public static BossShatterFX Create(Vector3 position, float radius, Color color, float build)
    {
        if (!Load()) return null;
        var fx = new GameObject("BossShatterFX").AddComponent<BossShatterFX>();
        fx.Setup(new Vector3(position.x, 0.15f, position.z), radius, color, build);
        return fx;
    }

    private void Setup(Vector3 ground, float radius, Color color, float build)
    {
        _ground = ground;
        _radius = Mathf.Clamp(radius, 3f, 5.5f);   // le cerf, étroit, faisait une explosion minuscule
        _color = color;
        _build = Mathf.Max(0.3f, build);
        _material = MaterialFor(color, 0.15f);
        _bright = MaterialFor(color, 0.9f);
        transform.position = ground;

        _spikes = new Transform[Spikes];
        _spikeRotation = new Quaternion[Spikes];
        _spikeSize = new float[Spikes];
        _spikeDelay = new float[Spikes];
        float start = Random.Range(0f, 360f);
        for (int i = 0; i < Spikes; i++)
        {
            float yaw = start + 360f / Spikes * i + Random.Range(-14f, 14f);
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
            _spikes[i] = Mesh("Spike", _spikeMeshes[i % 3], _material);
            // très large boss (le Lotus et sa mare) : les cristaux percent autour de lui, pas sous lui où on ne les voit pas
            float ring = radius > 6.5f ? radius * Random.Range(0.92f, 1.12f) : _radius * Random.Range(0.55f, 0.85f);
            _spikes[i].position = ground + turn * Vector3.forward * ring;
            _spikeRotation[i] = turn * Quaternion.Euler(Random.Range(18f, 38f), 0f, Random.Range(-10f, 10f));
            _spikeSize[i] = _radius * Random.Range(0.34f, 0.58f);
            _spikeDelay[i] = _build * 0.75f * ((i * 7) % Spikes) / Spikes;   // pas dans l'ordre du cercle
            _spikes[i].localScale = Vector3.zero;
        }

        _scorch = FXSprites.MakeRenderer(transform, "Scorch", FXSprites.Glow(), -28, 0f);
        _flash = FXSprites.MakeRenderer(transform, "Flash", FXSprites.Glow(), 20, 0f);
        _scorch.color = _flash.color = Color.clear;
    }

    private Transform Mesh(string name, Mesh mesh, Material material)
    {
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(transform, false);
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = go.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return go.transform;
    }

    private Piece Throw(Vector3 from, Vector3 velocity, float size, float life, Material material)
    {
        var piece = new Piece
        {
            t = Mesh("Chunk", _shardMeshes[Random.Range(0, 2)], material),
            velocity = velocity, size = size, life = life,
            axis = Random.onUnitSphere, spin = Random.Range(240f, 720f),
        };
        piece.t.position = from;
        piece.t.rotation = Random.rotation;
        piece.t.localScale = Vector3.one * size;
        _pieces.Add(piece);
        return piece;
    }

    // Le boss vole en éclats.
    public void Burst()
    {
        if (_burstAge >= 0f) return;
        _burstAge = 0f;
        Vector3 core = _ground + Vector3.up * (_radius * 0.45f);

        for (int i = 0; i < 64; i++)
        {
            bool big = i < 16;
            Vector2 around = Random.insideUnitCircle.normalized * Random.Range(big ? 2.5f : 4f, big ? 7f : 12f);
            Vector3 velocity = new Vector3(around.x, Random.Range(big ? 6f : 4f, big ? 11f : 9f), around.y);
            float size = _radius * (big ? Random.Range(0.28f, 0.46f) : Random.Range(0.09f, 0.18f));
            Throw(core + Random.insideUnitSphere * (_radius * 0.35f), velocity, size, Random.Range(1.1f, 1.7f), _material);
        }
        for (int i = 0; i < 14; i++)   // fragments lumineux qui s'élèvent en spirale
        {
            Piece soul = Throw(core, Vector3.zero, _radius * Random.Range(0.07f, 0.13f), Random.Range(1.1f, 1.8f), _bright);
            soul.soul = true;
            soul.angle = Random.Range(0f, 360f);
            soul.radius = _radius * Random.Range(0.15f, 0.7f);
            soul.rise = Random.Range(2.2f, 4.5f);
        }
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        // comme BossFX : la mort continue pendant le choix de compétence du coffre, et jusqu'au bout derrière l'écran de
        // Victoire (le dernier boss : sinon les éclats restaient figés en l'air)
        if (BossFX.KeepsPlayingWhileFrozen) dt = Time.unscaledDeltaTime;
        _age += dt;

        if (_burstAge < 0f) UpdateBuild(dt);
        else
        {
            _burstAge += dt;
            UpdateAfter(dt);
            if (_burstAge > 2.2f) Destroy(gameObject);
        }
    }

    private void UpdateBuild(float dt)
    {
        for (int i = 0; i < Spikes; i++)
        {
            float rise = FXSprites.EaseOutBack(Mathf.Clamp01((_age - _spikeDelay[i]) / 0.16f), 2.4f);
            if (_age < _spikeDelay[i]) rise = 0f;
            _spikes[i].rotation = _spikeRotation[i];
            _spikes[i].localScale = Vector3.one * (_spikeSize[i] * rise);
        }

        float k = Mathf.Clamp01(_age / _build);
        FXSprites.SetFlat(_scorch, _radius * 2.6f, 0f);
        _scorch.color = FXSprites.A(Color.Lerp(_color, Color.black, 0.75f), 0.55f * k);

        // des éclats se détachent du corps, de plus en plus souvent
        _nextChip -= dt;
        if (_nextChip <= 0f)
        {
            _nextChip = Mathf.Lerp(0.16f, 0.045f, k);
            Vector2 around = Random.insideUnitCircle.normalized;
            Vector3 from = _ground + new Vector3(around.x * _radius * 0.4f, _radius * Random.Range(0.2f, 0.7f), around.y * _radius * 0.4f);
            Throw(from, new Vector3(around.x * 4f, Random.Range(3f, 6f), around.y * 4f), _radius * Random.Range(0.07f, 0.14f), 0.9f, _material);
        }
        UpdatePieces(dt);
    }

    private void UpdateAfter(float dt)
    {
        // les cristaux basculent vers l'extérieur puis rentrent sous terre
        float fall = FXSprites.Smooth(Mathf.Clamp01((_burstAge - 0.15f) / 0.5f));
        for (int i = 0; i < Spikes; i++)
        {
            _spikes[i].rotation = _spikeRotation[i] * Quaternion.Euler(fall * 40f, 0f, 0f);
            _spikes[i].localScale = Vector3.one * (_spikeSize[i] * (1f + 0.25f * Mathf.Clamp01(1f - _burstAge / 0.12f)) * (1f - fall));
        }

        float flash = Mathf.Clamp01(1f - _burstAge / 0.18f);
        Camera cam = Camera.main;
        float diameter = _radius * (1.4f + 1.6f * (1f - flash));
        _flash.transform.position = _ground + Vector3.up * (_radius * 0.45f);
        float s = diameter / Mathf.Max(0.01f, _flash.sprite.bounds.size.x);
        _flash.transform.localScale = new Vector3(s, s, 1f);
        if (cam != null) _flash.transform.rotation = cam.transform.rotation;
        _flash.color = FXSprites.A(Color.Lerp(_color, Color.white, 0.7f), flash * 0.9f);

        _scorch.color = FXSprites.A(Color.Lerp(_color, Color.black, 0.75f), 0.55f * Mathf.Clamp01((2.2f - _burstAge) / 0.8f));
        UpdatePieces(dt);
    }

    private void UpdatePieces(float dt)
    {
        for (int i = _pieces.Count - 1; i >= 0; i--)
        {
            Piece p = _pieces[i];
            p.age += dt;
            if (p.age >= p.life)
            {
                Destroy(p.t.gameObject);
                _pieces.RemoveAt(i);
                continue;
            }
            float q = p.age / p.life;
            if (p.soul)
            {
                p.angle += 160f * dt;
                float r = p.radius * (1f - 0.5f * q);
                p.t.position = _ground + Quaternion.Euler(0f, p.angle, 0f) * Vector3.forward * r
                             + Vector3.up * (_radius * 0.4f + p.rise * FXSprites.EaseOutCubic(q));
                p.t.Rotate(p.axis, 200f * dt, Space.World);
                p.t.localScale = Vector3.one * (p.size * Mathf.Clamp01(q / 0.15f) * (1f - q));
                continue;
            }

            if (p.landedAt < 0f)
            {
                p.velocity.y -= Gravity * dt;
                Vector3 next = p.t.position + p.velocity * dt;
                if (next.y <= _ground.y + p.size * 0.2f && p.velocity.y < 0f)
                {
                    next.y = _ground.y + p.size * 0.2f;
                    p.landedAt = p.age;
                }
                p.t.position = next;
                p.t.Rotate(p.axis, p.spin * dt, Space.World);
            }
            // posés au sol, ils restent un instant puis fondent
            p.t.localScale = Vector3.one * (p.size * Mathf.Clamp01((1f - q) / 0.35f));
        }
    }
}
