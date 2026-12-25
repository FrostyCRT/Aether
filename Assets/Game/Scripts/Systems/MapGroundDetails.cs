using System.Collections.Generic;
using UnityEngine;

// Décor AU SOL des 3 cartes (5e version, 2026-12-21). Choix de l'utilisateur : carte LIBRE, seulement des FLEURS variées
// (Blender/hq/build_flowers.py), des PIERRES naturelles (Blender/hq/build_rocks.py) et une tache de terre à peine visible dessous ;
// rien d'autre (armes, roue, grimoire, pilier à rune... refusés). De petits groupes (1 à 4 objets), environ 2 à l'écran, jamais
// contre un mur, teintés selon la carte. Déterministe (même endroit = même décor, différent d'une carte à l'autre), sans collider,
// objets recyclés. Tout est COUCHÉ sur le sol (LayFlat) : héros et ennemis passent par-dessus.
public class MapGroundDetails : MonoBehaviour
{
    private const float Cell = 20f;          // cases de chargement
    private const int LoadRadius = 2;        // 5 x 5 cases autour du joueur
    private const int UnloadRadius = 3;
    // Un groupe au plus par carré de ce côté (22 au départ, puis « légèrement plus, un entre-deux » ; 14 partout = trop chargé).
    // Plus serré en Violent (couloir) et Apocalyptique (petite arène) : leurs murs écartent une partie des groupes.
    private float _slot = 18f;
    private const float SlotChance = 0.85f;
    private const float WallGap = 2.2f;      // distance minimale entre un groupe et le mur (Violent, Apocalyptique)
    private const string PatchName = "GroundPatch";

    // rayon d'empreinte au sol de chaque pièce (m), à l'échelle 1
    private static readonly Dictionary<string, float> Radius = new Dictionary<string, float>
    {
        { "Rk_A", 0.85f }, { "Rk_B", 0.75f }, { "Rk_C", 0.65f }, { "Rk_D", 0.40f }, { "Rk_E", 0.30f },
        { "Fl_Daisy_L", 0.58f }, { "Fl_Daisy_S", 0.34f }, { "Fl_Butter_L", 0.54f }, { "Fl_Butter_S", 0.33f }, { "Fl_Cosmos_L", 0.60f },
        { "Fl_Cosmos_S", 0.34f }, { "Fl_Lavender_L", 0.58f }, { "Fl_Lavender_S", 0.36f }, { "Mg_Flowers", 0.45f },
    };

    // groupes : chaque case = un objet ; « A|B » = l'un ou l'autre ; « ? » devant = une chance sur deux. FL / FS = grosse / petite
    // touffe de fleurs, dont l'espèce est tirée pour chaque groupe (2026-12-21 : « les fleurs c'est toujours les mêmes, varier la
    // quantité et les couleurs ») ; F2 = petite touffe d'une AUTRE espèce. Modèles : Blender/hq/build_flowers.py.
    // Équilibre voulu (retour suivant) : environ DEUX PIERRES POUR UNE TOUFFE, et peu de fleurs au même endroit (une grosse touffe
    // OU deux petites au plus par groupe).
    private const string Big = "Rk_A|Rk_B|Rk_C", Small = "Rk_D|Rk_E";
    private static readonly string[] Species = { "Daisy", "Butter", "Cosmos", "Lavender", "Aether" };   // Aether = l'ancienne fleur violette
    private static readonly string[][] Scenes =
    {
        new[] { Big, Small, "?" + Small },
        new[] { Big, Small },
        new[] { Big, Small, "FS" },
        new[] { Big, "?" + Small, "FS" },
        new[] { Small, Small, "?FS" },
        new[] { Big, "FL" },
        new[] { Small, "FS", "?F2" },
        new[] { "FL" },
    };

    private readonly Dictionary<Vector2Int, List<GameObject>> _cells = new Dictionary<Vector2Int, List<GameObject>>();
    private readonly Dictionary<string, Stack<GameObject>> _free = new Dictionary<string, Stack<GameObject>>();
    private readonly Dictionary<string, GameObject> _prefabs = new Dictionary<string, GameObject>();
    private readonly Dictionary<Material, Material> _tinted = new Dictionary<Material, Material>();   // copies teintées pour la carte en cours
    private Material _patchMat;
    private Color _tint = Color.white;
    private Mesh _quad;
    private Transform _player;
    private Vector2Int _lastCell = new Vector2Int(int.MinValue, int.MinValue);

    private void Awake()
    {
        switch (DifficultyTiers.Current)
        {
            case DifficultyTier.Violent: _tint = new Color(1f, 0.96f, 0.88f); _slot = 14f; break; // automne : un peu plus chaud (la lumière fait le reste)
            case DifficultyTier.Apocalyptic: _tint = new Color(0.74f, 0.76f, 0.88f); _slot = 17f; break; // nuit : plus sombre, à peine bleuté
        }
        foreach (string n in Radius.Keys)
        {
            GameObject p = Resources.Load<GameObject>("Maps/HQ/" + (n == "Mg_Flowers" ? "Magic/" : "Nature/") + n);
            if (p == null) Debug.LogWarning("MapGroundDetails : pièce introuvable " + n);
            else _prefabs[n] = p;
        }
        Material dirt = Resources.Load<Material>("Maps/HQ/Mat/M_Patch_Dirt");
        if (dirt == null) Debug.LogWarning("MapGroundDetails : matériau de tache introuvable");
        else
        {
            _patchMat = Tinted(dirt);
            Color c = _patchMat.GetColor("_BaseColor");
            c.a = 0.5f;   // à peine visible : juste de quoi poser les pierres
            _patchMat.SetColor("_BaseColor", c);
            // CORRIGÉ (2026-12-25, « brume marron » sur les décors) - transparente, la tache était dessinée APRÈS les pierres et
            // les fleurs couchées à ~1 cm au-dessus d'elle : trop près pour la profondeur, elle les recouvrait. Dessinée maintenant
            // entre le sol (1990, GameManager) et les décors (2000), toujours en fondu.
            _patchMat.renderQueue = 1995;
        }
        _quad = new Mesh { name = "PatchQuad" };
        _quad.SetVertices(new List<Vector3> { new Vector3(-0.5f, 0, -0.5f), new Vector3(-0.5f, 0, 0.5f), new Vector3(0.5f, 0, 0.5f), new Vector3(0.5f, 0, -0.5f) });
        _quad.SetUVs(0, new List<Vector2> { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) });
        _quad.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
        _quad.RecalculateNormals(); _quad.RecalculateTangents(); _quad.RecalculateBounds();
    }

    private void OnDestroy()
    {
        if (_quad != null) Destroy(_quad);
        foreach (List<Flat> list in _flats.Values) foreach (Flat f in list) if (f.mesh != null) Destroy(f.mesh);
        foreach (Material m in _tinted.Values) if (m != null) Destroy(m);
    }

    private Material Tinted(Material source)
    {
        if (source == null) return null;
        if (_tinted.TryGetValue(source, out Material m)) return m;
        m = new Material(source);
        m.SetColor("_BaseColor", source.GetColor("_BaseColor") * _tint);
        _tinted[source] = m;
        return m;
    }

    private void Update()
    {
        if (_player == null)
        {
            GameObject p = GameObject.FindWithTag("Player");
            if (p == null) return;
            _player = p.transform;
        }
        Vector2Int c = new Vector2Int(Mathf.FloorToInt(_player.position.x / Cell), Mathf.FloorToInt(_player.position.z / Cell));
        if (c == _lastCell) return;
        _lastCell = c;

        List<Vector2Int> drop = null;
        foreach (Vector2Int k in _cells.Keys)
            if (Mathf.Abs(k.x - c.x) > UnloadRadius || Mathf.Abs(k.y - c.y) > UnloadRadius) (drop ??= new List<Vector2Int>()).Add(k);
        if (drop != null)
            foreach (Vector2Int k in drop) Unload(k);
        for (int x = c.x - LoadRadius; x <= c.x + LoadRadius; x++)
            for (int z = c.y - LoadRadius; z <= c.y + LoadRadius; z++)
            {
                var k = new Vector2Int(x, z);
                if (!_cells.ContainsKey(k)) LoadCell(k);
            }
    }

    // ------------------------------------------------------------------ une case : les groupes dont le centre y tombe
    private void LoadCell(Vector2Int cell)
    {
        var items = new List<GameObject>();
        _cells[cell] = items;
        int sx0 = Mathf.FloorToInt(cell.x * Cell / _slot), sx1 = Mathf.FloorToInt((cell.x + 1) * Cell / _slot);
        // carrés centrés sur z = 0 : le couloir du Violent (±11 m) tient dans une seule rangée
        int sz0 = Mathf.FloorToInt(cell.y * Cell / _slot + 0.5f), sz1 = Mathf.FloorToInt((cell.y + 1) * Cell / _slot + 0.5f);
        for (int sx = sx0; sx <= sx1; sx++)
            for (int sz = sz0; sz <= sz1; sz++)
                PlaceScene(sx, sz, cell, items);
    }

    private void PlaceScene(int sx, int sz, Vector2Int cell, List<GameObject> items)
    {
        var rng = new System.Random(Hash(sx + 7919 * (int)DifficultyTiers.Current, sz));
        if (rng.NextDouble() > SlotChance) return;
        // centre dans la partie centrale du carré : deux groupes voisins restent à ≥ 6 m l'un de l'autre
        Vector3 center = new Vector3((sx + Lerp(rng, 0.18f, 0.82f)) * _slot, 0f, (sz - 0.5f + Lerp(rng, 0.18f, 0.82f)) * _slot);
        if (Mathf.FloorToInt(center.x / Cell) != cell.x || Mathf.FloorToInt(center.z / Cell) != cell.y) return;
        if (center.sqrMagnitude < 6f * 6f) return;   // rien sous le héros au départ
        if (MapBoundaryUtils.DistanceToMapWall(center) < WallGap + 1f) return;

        string[] scene = Scenes[rng.Next(Scenes.Length)];
        int species = rng.Next(Species.Length), other = (species + 1 + rng.Next(Species.Length - 1)) % Species.Length;
        var placed = new List<(Vector3 p, float r)>();
        float extent = 0.8f;
        for (int i = 0; i < scene.Length; i++)
        {
            string entry = scene[i];
            if (entry[0] == '?') { if (rng.NextDouble() < 0.5) continue; entry = entry.Substring(1); }
            string[] alts = entry.Split('|');
            string name = alts[rng.Next(alts.Length)];
            bool aether = false, large = name == "FL";
            if (name[0] == 'F')
            {
                string sp = Species[name == "F2" ? other : species];
                aether = sp == "Aether";
                name = aether ? "Mg_Flowers" : "Fl_" + sp + (large ? "_L" : "_S");
            }
            if (!Radius.TryGetValue(name, out float r)) continue;
            float scale = aether ? (large ? Lerp(rng, 1.4f, 1.8f) : Lerp(rng, 0.8f, 1.1f)) : Lerp(rng, 0.9f, 1.3f);
            r *= aether ? scale * 0.75f : scale;
            for (int attempt = 0; attempt < 14; attempt++)
            {
                Vector3 p = center;
                if (placed.Count > 0)
                {
                    var anchor = placed[rng.Next(placed.Count)];
                    float a = Lerp(rng, 0f, Mathf.PI * 2f), d = anchor.r + r + Lerp(rng, 0.05f, 0.45f);
                    p = anchor.p + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
                }
                bool ok = MapBoundaryUtils.DistanceToMapWall(p) > WallGap;
                foreach (var q in placed)
                    if ((q.p - p).sqrMagnitude < (q.r + r) * (q.r + r)) { ok = false; break; }
                if (!ok) continue;
                GameObject go = Take(name);
                if (go == null) break;
                go.transform.SetPositionAndRotation(p, Quaternion.Euler(0f, Lerp(rng, 0f, 360f), 0f));
                go.transform.localScale = new Vector3(scale, 1f, scale);
                LayFlat(go);
                items.Add(go);
                placed.Add((p, r));
                extent = Mathf.Max(extent, (p - center).magnitude + r);
                break;
            }
        }
        // tache de terre discrète sous le groupe : l'herbe est usée au pied des pierres
        if (_patchMat != null && placed.Count > 0)
        {
            float size = Mathf.Min(2f * extent + Lerp(rng, 0.8f, 1.4f), 7f);
            var go = new GameObject(PatchName);
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(center + Vector3.up * (0.004f + 0.0007f * (((sx * 3) ^ sz) & 3)),
                Quaternion.Euler(0f, Lerp(rng, 0f, 360f), 0f));
            go.transform.localScale = new Vector3(size * Lerp(rng, 0.85f, 1.15f), 1f, size);
            go.AddComponent<MeshFilter>().sharedMesh = _quad;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _patchMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = true;
            // 4 variantes de forme dans la même texture (2 x 2) : décalage d'UV par scène
            var block = new MaterialPropertyBlock();
            int v = rng.Next(4);
            block.SetVector("_BaseMap_ST", new Vector4(0.5f, 0.5f, (v & 1) * 0.5f, (v >> 1) * 0.5f));
            mr.SetPropertyBlock(block);
            items.Add(go);
        }
    }

    // ------------------------------------------------------------------ couché sur le sol
    // AJOUTÉ (2026-12-21, retour utilisateur : « ça ne va pas si un loup passe à travers une pierre, le player ou les ennemis doivent
    // passer par-dessus ») - chaque sommet glisse le long de l'axe de la caméra (orthographique, d'angle fixe) jusqu'à presque toucher
    // le sol : l'image est la même, mais l'objet n'a plus d'épaisseur. Tout ce qui marche dessus s'affiche donc par-dessus, sans
    // toucher à l'ordre d'affichage. FlatKeep garde l'ordre des faces entre elles. Refait à chaque placement (l'angle change).
    private const float FlatBase = 0.010f, FlatKeep = 0.06f;   // au-dessus des taches de terre (0,007 au plus) ; 0,2 m -> 0,022 m
    private class Flat { public MeshFilter filter; public Mesh mesh; public Vector3[] source; public Vector3[] work; }
    private readonly Dictionary<GameObject, List<Flat>> _flats = new Dictionary<GameObject, List<Flat>>();
    private Camera _cam;

    private void LayFlat(GameObject go)
    {
        if (_cam == null) _cam = Camera.main;
        if (_cam == null || _cam.transform.forward.y > -0.2f) return;
        Vector3 view = _cam.transform.forward;
        if (!_flats.TryGetValue(go, out List<Flat> list))
        {
            _flats[go] = list = new List<Flat>();
            foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                Vector3[] src = mf.sharedMesh.vertices;
                Mesh copy = Instantiate(mf.sharedMesh);
                mf.sharedMesh = copy;
                list.Add(new Flat { filter = mf, mesh = copy, source = src, work = new Vector3[src.Length] });
            }
        }
        foreach (Flat f in list)
        {
            Matrix4x4 toWorld = f.filter.transform.localToWorldMatrix, toLocal = f.filter.transform.worldToLocalMatrix;
            for (int i = 0; i < f.source.Length; i++)
            {
                Vector3 p = toWorld.MultiplyPoint3x4(f.source[i]);
                p += view * ((FlatBase + Mathf.Max(0f, p.y) * FlatKeep - p.y) / view.y);
                f.work[i] = toLocal.MultiplyPoint3x4(p);
            }
            f.mesh.SetVertices(f.work);
            f.mesh.RecalculateBounds();
        }
    }

    private void Unload(Vector2Int cell)
    {
        if (!_cells.TryGetValue(cell, out var items)) return;
        foreach (GameObject go in items)
        {
            if (go == null) continue;
            if (go.name == PatchName) { Destroy(go); continue; }
            go.SetActive(false);
            if (!_free.TryGetValue(go.name, out Stack<GameObject> st)) _free[go.name] = st = new Stack<GameObject>();
            st.Push(go);
        }
        _cells.Remove(cell);
    }

    private GameObject Take(string name)
    {
        if (_free.TryGetValue(name, out Stack<GameObject> st))
            while (st.Count > 0)
            {
                GameObject g = st.Pop();
                if (g != null) { g.SetActive(true); return g; }
            }
        if (!_prefabs.TryGetValue(name, out GameObject prefab)) return null;
        GameObject go = Instantiate(prefab, transform);
        go.name = name;
        foreach (Renderer rd in go.GetComponentsInChildren<Renderer>()) rd.sharedMaterial = Tinted(rd.sharedMaterial);
        return go;
    }

    // Graine bien mélangée : des graines régulièrement espacées donnaient des tirages voisins (même groupe tous les deux carrés).
    private static int Hash(int x, int z)
    {
        unchecked
        {
            uint h = (uint)x * 0x9E3779B1u ^ ((uint)z * 0x85EBCA77u + 0x3c6ef372u);
            h ^= h >> 16; h *= 0x85EBCA6Bu;
            h ^= h >> 13; h *= 0xC2B2AE35u;
            h ^= h >> 16;
            return (int)(h & 0x7fffffff);
        }
    }

    private static float Lerp(System.Random rng, float a, float b) { return a + (float)rng.NextDouble() * (b - a); }
}
