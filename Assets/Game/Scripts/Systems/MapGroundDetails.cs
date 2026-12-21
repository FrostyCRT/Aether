using System.Collections.Generic;
using UnityEngine;

// Décor AU SOL de la carte Modéré (infinie). 3e version (2026-12-19), après deux retours de l'utilisateur :
//   - v1 (fleurs, galets, cercle de pierres) : « pas survivor », « enfantin », « chevauchements » ;
//   - v2 (routes pavées + rares lieux de bataille) : « le chemin n'a pas de sens », « en Modéré je dois voir les décors plus
//     souvent », « retrouver la magie et le médiéval, sans que ça fasse tache sur la map ».
// Principe : de PETITES SCÈNES (1 à 3 objets) régulièrement réparties (grille de 13 m décalée au hasard -> 3 à 5 scènes à
// l'écran, jamais deux scènes collées), chacune posée sur une tache de terre/mousse aux bords fondus (ou une brûlure de la
// tempête). Deux familles mélangées : médiéval (restes de bataille, borne, margelle de puits) et magie (pierre runique,
// grimoire, bâton de mage, fleurs d'aether, champignons). Lueurs bleu-violet faibles, jamais de rouge.
// Déterministe (même endroit = même décor), à ras du sol (≤ ~0,16 m), sans collider ni ombre. Objets recyclés.
public class MapGroundDetails : MonoBehaviour
{
    private const float Cell = 20f;          // cases de chargement
    private const int LoadRadius = 2;        // 5 x 5 cases autour du joueur
    private const int UnloadRadius = 3;
    private const float Slot = 14f;          // une scène au plus par carré de 14 m
    private const float SlotChance = 0.85f;
    private const string PatchName = "GroundPatch";
    // les objets sont agrandis à l'horizontale seulement (lisibles à l'écran, toujours à ras du sol)
    private const float PropScale = 1.7f;

    // rayon d'empreinte au sol de chaque pièce (m)
    private static readonly Dictionary<string, float> Radius = new Dictionary<string, float>
    {
        { "Bt_Shield_A", 0.5f }, { "Bt_Shield_B", 0.5f }, { "Bt_Sword_A", 0.6f }, { "Bt_Sword_B", 0.6f },
        { "Bt_Helmet", 0.28f }, { "Bt_Wheel", 0.6f }, { "Bt_Banner", 0.75f }, { "Bt_Planks", 0.68f },
        { "Mg_Runestone", 0.75f }, { "Mg_Milestone", 0.4f }, { "Mg_Grimoire", 0.35f }, { "Mg_Staff", 0.75f },
        { "Mg_Flowers", 0.35f }, { "Mg_WellRim", 0.95f }, { "Mg_WellRimB", 0.95f }, { "Mg_Mushrooms", 0.3f },
    };

    // scènes : chaque case = un objet ; « A|B » = l'un ou l'autre ; « ? » devant = une chance sur deux.
    // Le 1er élément est « dirt » (tache de terre et mousse) ou « scorch » (brûlure de la tempête).
    private static readonly string[][] Scenes =
    {
        new[] { "dirt", "Bt_Shield_A|Bt_Shield_B", "Bt_Sword_A|Bt_Sword_B", "?Bt_Helmet" },
        new[] { "dirt", "Bt_Wheel", "Bt_Planks", "?Bt_Banner" },
        new[] { "dirt", "Bt_Banner", "?Bt_Sword_A|Bt_Sword_B|Bt_Helmet" },
        new[] { "dirt", "Mg_Runestone", "?Mg_Flowers" },
        new[] { "dirt", "Mg_Grimoire", "Mg_Staff", "?Mg_Flowers" },
        new[] { "dirt", "Mg_Milestone", "?Mg_Mushrooms" },
        new[] { "dirt", "Mg_WellRim|Mg_WellRimB", "?Mg_Mushrooms|Mg_Flowers" },
        new[] { "dirt", "Mg_Flowers", "Mg_Flowers", "?Mg_Mushrooms" },
        new[] { "dirt", "Mg_Mushrooms", "?Mg_Flowers" },
        new[] { "scorch", "?Mg_Staff|Bt_Sword_A|Bt_Shield_B" },
    };

    private readonly Dictionary<Vector2Int, List<GameObject>> _cells = new Dictionary<Vector2Int, List<GameObject>>();
    private readonly Dictionary<string, Stack<GameObject>> _free = new Dictionary<string, Stack<GameObject>>();
    private readonly Dictionary<string, GameObject> _prefabs = new Dictionary<string, GameObject>();
    private readonly Dictionary<string, Material> _patchMats = new Dictionary<string, Material>();
    private Mesh _quad;
    private Transform _player;
    private Vector2Int _lastCell = new Vector2Int(int.MinValue, int.MinValue);

    private void Awake()
    {
        foreach (string n in Radius.Keys)
        {
            GameObject p = Resources.Load<GameObject>("Maps/HQ/" + (n.StartsWith("Bt_") ? "Battle/" : "Magic/") + n);
            if (p == null) Debug.LogWarning("MapGroundDetails : pièce introuvable " + n);
            else _prefabs[n] = p;
        }
        foreach (string k in new[] { "dirt", "scorch" })
        {
            Material m = Resources.Load<Material>("Maps/HQ/Mat/M_Patch_" + (k == "dirt" ? "Dirt" : "Scorch"));
            if (m == null) Debug.LogWarning("MapGroundDetails : matériau de tache introuvable " + k);
            else _patchMats[k] = m;
        }
        _quad = new Mesh { name = "PatchQuad" };
        _quad.SetVertices(new List<Vector3> { new Vector3(-0.5f, 0, -0.5f), new Vector3(-0.5f, 0, 0.5f), new Vector3(0.5f, 0, 0.5f), new Vector3(0.5f, 0, -0.5f) });
        _quad.SetUVs(0, new List<Vector2> { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) });
        _quad.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
        _quad.RecalculateNormals(); _quad.RecalculateTangents(); _quad.RecalculateBounds();
    }

    private void OnDestroy() { if (_quad != null) Destroy(_quad); }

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

    // ------------------------------------------------------------------ une case : les scènes dont le centre y tombe
    private void LoadCell(Vector2Int cell)
    {
        var items = new List<GameObject>();
        _cells[cell] = items;
        int sx0 = Mathf.FloorToInt(cell.x * Cell / Slot), sx1 = Mathf.FloorToInt((cell.x + 1) * Cell / Slot);
        int sz0 = Mathf.FloorToInt(cell.y * Cell / Slot), sz1 = Mathf.FloorToInt((cell.y + 1) * Cell / Slot);
        for (int sx = sx0; sx <= sx1; sx++)
            for (int sz = sz0; sz <= sz1; sz++)
                PlaceScene(sx, sz, cell, items);
    }

    private void PlaceScene(int sx, int sz, Vector2Int cell, List<GameObject> items)
    {
        var rng = new System.Random(unchecked(sx * 73856093 ^ sz * 19349663 ^ 0x3c6ef372));
        if (rng.NextDouble() > SlotChance) return;
        // centre dans la partie centrale du carré : deux scènes voisines restent à ≥ 4 m l'une de l'autre
        Vector3 center = new Vector3((sx + Lerp(rng, 0.18f, 0.82f)) * Slot, 0f, (sz + Lerp(rng, 0.18f, 0.82f)) * Slot);
        if (Mathf.FloorToInt(center.x / Cell) != cell.x || Mathf.FloorToInt(center.z / Cell) != cell.y) return;
        if (center.sqrMagnitude < 6f * 6f) return;   // rien sous le héros au départ

        string[] scene = Scenes[rng.Next(Scenes.Length)];
        var placed = new List<(Vector3 p, float r)>();
        float extent = 0.8f;
        for (int i = 1; i < scene.Length; i++)
        {
            string entry = scene[i];
            if (entry[0] == '?') { if (rng.NextDouble() < 0.5) continue; entry = entry.Substring(1); }
            string[] alts = entry.Split('|');
            string name = alts[rng.Next(alts.Length)];
            if (!Radius.TryGetValue(name, out float r)) continue;
            r *= PropScale;
            for (int attempt = 0; attempt < 14; attempt++)
            {
                Vector3 p = center;
                if (placed.Count > 0)
                {
                    var anchor = placed[rng.Next(placed.Count)];
                    float a = Lerp(rng, 0f, Mathf.PI * 2f), d = anchor.r + r + Lerp(rng, 0.15f, 0.7f);
                    p = anchor.p + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
                }
                bool ok = true;
                foreach (var q in placed)
                    if ((q.p - p).sqrMagnitude < (q.r + r + 0.12f) * (q.r + r + 0.12f)) { ok = false; break; }
                if (!ok) continue;
                GameObject go = Take(name);
                if (go == null) break;
                go.transform.SetPositionAndRotation(p, Quaternion.Euler(0f, Lerp(rng, 0f, 360f), 0f));
                go.transform.localScale = new Vector3(PropScale, 1f, PropScale);
                items.Add(go);
                placed.Add((p, r));
                extent = Mathf.Max(extent, (p - center).magnitude + r);
                break;
            }
        }
        // tache au sol sous la scène (même seule, une brûlure ou un coin de terre reste un détail du décor)
        if (_patchMats.TryGetValue(scene[0], out Material pm))
        {
            float size = Mathf.Min(2f * extent + Lerp(rng, 1.5f, 2.5f), 9f);
            var go = new GameObject(PatchName);
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(center + Vector3.up * (0.004f + 0.0007f * (((sx * 3) ^ sz) & 3)),
                Quaternion.Euler(0f, Lerp(rng, 0f, 360f), 0f));
            go.transform.localScale = new Vector3(size * Lerp(rng, 0.85f, 1.15f), 1f, size);
            go.AddComponent<MeshFilter>().sharedMesh = _quad;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = pm;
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
        return go;
    }

    private static float Lerp(System.Random rng, float a, float b) { return a + (float)rng.NextDouble() * (b - a); }
}
