using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// AJOUTÉ (2026-12-21, idée de l'utilisateur : « quand l'ultime est prêt, le cristal du bâton doit être bleu scintillant, et
// quand on a l'ult x2, il est doré fort ») - isole le CRISTAL de chacun des trois bâtons (Aether, Kael, Lyra) et l'enregistre
// comme un petit maillage à part (Resources/Heroes/StaffCrystal_<nom du bâton>.asset), que StaffCrystalFX pose par-dessus le
// bâton pour le recolorer. Les bâtons viennent de Tripo3D (un seul maillage, une seule texture) : le cristal est repéré par
// la couleur de sa texture et sa hauteur (Aether, Kael), ou parce que c'est une pièce détachée du reste (Lyra). Règles
// vérifiées au rendu le 2026-12-21 (cristal seul, ni manche ni bois de cerf). À relancer si un bâton est remplacé.
public static class StaffCrystalBaker
{
    private const string OutDir = "Assets/Resources/Heroes";

    [MenuItem("Aether/Héros/Construire les cristaux des bâtons")]
    public static void BakeAll()
    {
        if (!Directory.Exists(OutDir)) Directory.CreateDirectory(OutDir);
        foreach (string hero in new[] { "Aether", "Kael", "Lyra" })
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/Player/Player_" + hero + ".prefab");
            MeshRenderer staff = null;
            if (prefab != null)
                foreach (MeshRenderer r in prefab.GetComponentsInChildren<MeshRenderer>(true))
                    if (r.name.StartsWith("Baton")) { staff = r; break; }
            if (staff == null) { Debug.LogWarning("StaffCrystalBaker : bâton introuvable pour " + hero); continue; }
            Mesh crystal = Bake(staff);
            if (crystal == null) { Debug.LogWarning("StaffCrystalBaker : cristal introuvable sur " + staff.name); continue; }

            string path = OutDir + "/StaffCrystal_" + staff.name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) { EditorUtility.CopySerialized(crystal, existing); EditorUtility.SetDirty(existing); Object.DestroyImmediate(crystal); }
            else AssetDatabase.CreateAsset(crystal, path);
            Debug.Log("StaffCrystalBaker : " + path + " (" + (existing != null ? existing : crystal).triangles.Length / 3 + " triangles)");
        }
        AssetDatabase.SaveAssets();
    }

    private static Mesh Bake(MeshRenderer staff)
    {
        Mesh src = staff.GetComponent<MeshFilter>().sharedMesh;
        if (src == null) return null;
        Vector3[] v = src.vertices; Vector3[] n = src.normals; Vector2[] uv = src.uv; int[] tr = src.triangles;

        List<int> keep;
        if (staff.name == "BatonLyra") keep = SmallestPiece(v, tr);
        else
        {
            var tex = staff.sharedMaterial.GetTexture("_BaseMap");
            var img = new Texture2D(2, 2);
            img.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(tex)));
            bool kael = staff.name == "BatonKael";
            keep = new List<int>();
            for (int i = 0; i < tr.Length; i += 3)
            {
                Vector3 c = (v[tr[i]] + v[tr[i + 1]] + v[tr[i + 2]]) / 3f;
                Vector2 cu = (uv[tr[i]] + uv[tr[i + 1]] + uv[tr[i + 2]]) / 3f;
                Color col = Color.black;
                for (int k = 0; k < 3; k++) { Vector2 u = uv[tr[i + k]] * 0.6f + cu * 0.4f; col += img.GetPixelBilinear(u.x, u.y); }
                col /= 3f;
                // bâton dressé sur z (0 = pied, ~0,98 = sommet) ; cristal bleu, le reste brun / orangé
                bool ok = kael ? c.z > 0.73f && col.b > col.r + 0.12f && col.b > 0.45f
                               : c.z > 0.76f && col.b > col.r + 0.08f;
                if (ok) keep.Add(i / 3);
            }
            Object.DestroyImmediate(img);
        }
        if (keep.Count == 0) return null;

        var map = new Dictionary<int, int>();
        var nv = new List<Vector3>(); var nn = new List<Vector3>(); var nuv = new List<Vector2>(); var nt = new List<int>();
        foreach (int t in keep)
            for (int k = 0; k < 3; k++)
            {
                int o = tr[t * 3 + k];
                if (!map.TryGetValue(o, out int idx))
                {
                    idx = nv.Count; map[o] = idx;
                    nv.Add(v[o]); nn.Add(n != null && n.Length == v.Length ? n[o] : Vector3.up); nuv.Add(uv != null && uv.Length == v.Length ? uv[o] : Vector2.zero);
                }
                nt.Add(idx);
            }
        var m = new Mesh { name = "StaffCrystal_" + staff.name };
        m.SetVertices(nv); m.SetNormals(nn); m.SetUVs(0, nuv); m.SetTriangles(nt, 0);
        m.RecalculateBounds();
        return m;
    }

    // plus petite pièce détachée du maillage (sommets soudés par position)
    private static List<int> SmallestPiece(Vector3[] v, int[] tr)
    {
        var key = new Dictionary<Vector3Int, int>();
        var id = new int[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            var k = new Vector3Int(Mathf.RoundToInt(v[i].x * 10000f), Mathf.RoundToInt(v[i].y * 10000f), Mathf.RoundToInt(v[i].z * 10000f));
            if (!key.TryGetValue(k, out int x)) { x = key.Count; key[k] = x; }
            id[i] = x;
        }
        var parent = new int[key.Count];
        for (int i = 0; i < parent.Length; i++) parent[i] = i;
        int Find(int a) { while (parent[a] != a) { parent[a] = parent[parent[a]]; a = parent[a]; } return a; }
        for (int i = 0; i < tr.Length; i += 3)
        {
            int a = Find(id[tr[i]]);
            parent[Find(id[tr[i + 1]])] = a;
            parent[Find(id[tr[i + 2]])] = a;
        }
        var groups = new Dictionary<int, List<int>>();
        for (int i = 0; i < tr.Length; i += 3)
        {
            int g = Find(id[tr[i]]);
            if (!groups.TryGetValue(g, out var list)) groups[g] = list = new List<int>();
            list.Add(i / 3);
        }
        List<int> best = null;
        foreach (var g in groups.Values) if (best == null || g.Count < best.Count) best = g;
        return groups.Count > 1 ? best : new List<int>();
    }
}
