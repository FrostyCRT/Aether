using System.IO;
using UnityEditor;
using UnityEngine;

// AJOUTÉ (2026-11-28) - importe le Bulbe cracheur calculé dans Blender (Blender/build_bulb.py : maillage, texture peinte et
// animations) au format des autres ennemis (voir VATBaker) : mesh statique + textures VAT + VATClipSet + matériau, puis
// branche le prefab. À relancer après toute modification du modèle : menu Aether > Importer le Bulbe.
public static class BulbImporter
{
    private const string Folder = "Assets/Game/VAT/Bulb";
    private const string BakePath = "Blender/Export/Bulb_bake.bytes";   // hors Assets : pas embarqué dans le jeu
    private const string PrefabPath = "Assets/Game/Prefabs/Enemies/Bulb.prefab";
    private const float SpitTime = 0.70f;   // instant du crachat dans « Attack » (build_bulb.py : SPIT)

    [MenuItem("Aether/Importer le Bulbe")]
    public static void Import()
    {
        var reader = new BinaryReader(File.OpenRead(BakePath));
        int count = reader.ReadInt32(), triCount = reader.ReadInt32(), clipCount = reader.ReadInt32();

        var uv = new Vector2[count];
        for (int i = 0; i < count; i++) uv[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
        var triangles = new int[triCount * 3];
        for (int i = 0; i < triangles.Length; i++) triangles[i] = reader.ReadInt32();
        Vector3[] Vectors()
        {
            var v = new Vector3[count];
            for (int i = 0; i < count; i++) v[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            return v;
        }
        Vector3[] rest = Vectors(), restNormals = Vectors();

        var ranges = new VATAnimatedRenderer.ClipRange[clipCount];
        var positions = new System.Collections.Generic.List<Vector3[]>();
        var normals = new System.Collections.Generic.List<Vector3[]>();
        for (int c = 0; c < clipCount; c++)
        {
            string name = System.Text.Encoding.ASCII.GetString(reader.ReadBytes(reader.ReadInt32()));
            float length = reader.ReadSingle();
            int frames = reader.ReadInt32();
            ranges[c] = new VATAnimatedRenderer.ClipRange { clipName = name, startFrame = positions.Count, frameCount = frames, length = length };
            for (int f = 0; f < frames; f++) { positions.Add(Vectors()); normals.Add(Vectors()); }
        }
        Vector3 mouth = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
        reader.Close();

        int rows = positions.Count;
        var posPixels = new Color[count * rows];
        var nrmPixels = new Color[count * rows];
        Bounds bounds = new Bounds(rest[0], Vector3.zero);
        for (int r = 0; r < rows; r++)
            for (int v = 0; v < count; v++)
            {
                Vector3 p = positions[r][v], n = normals[r][v];
                posPixels[r * count + v] = new Color(p.x, p.y, p.z, 1f);
                nrmPixels[r * count + v] = new Color(n.x, n.y, n.z, 0f);
                bounds.Encapsulate(p);
            }

        Directory.CreateDirectory(Folder);
        Texture2D MakeTexture(Color[] pixels, string path)
        {
            var t = new Texture2D(count, rows, TextureFormat.RGBAHalf, false, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            t.SetPixels(pixels);
            t.Apply(false, false);
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(t, path);
            return t;
        }
        Texture2D posTex = MakeTexture(posPixels, Folder + "/Bulb_VatPosition.asset");
        Texture2D nrmTex = MakeTexture(nrmPixels, Folder + "/Bulb_VatNormal.asset");

        var mesh = new Mesh { name = "Bulb_VatMesh" };
        mesh.vertices = rest;
        mesh.normals = restNormals;
        mesh.uv = uv;
        mesh.triangles = triangles;
        var vatUv = new Vector2[count];
        for (int v = 0; v < count; v++) vatUv[v] = new Vector2((v + 0.5f) / count, 0f);
        mesh.SetUVs(3, vatUv);
        bounds.Expand(bounds.size * 0.1f);
        mesh.bounds = bounds;
        AssetDatabase.DeleteAsset(Folder + "/Bulb_VatMesh.asset");
        AssetDatabase.CreateAsset(mesh, Folder + "/Bulb_VatMesh.asset");

        var clipSet = ScriptableObject.CreateInstance<VATClipSet>();
        clipSet.clips = ranges;
        AssetDatabase.DeleteAsset(Folder + "/Bulb_ClipSet.asset");
        AssetDatabase.CreateAsset(clipSet, Folder + "/Bulb_ClipSet.asset");

        AssetDatabase.ImportAsset(Folder + "/Bulb_Albedo.png", ImportAssetOptions.ForceUpdate);
        var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "/Bulb_Albedo.png");
        string matPath = Folder + "/Bulb_VatMat.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Aether/VATLit")) { enableInstancing = true };
            AssetDatabase.CreateAsset(mat, matPath);
        }
        mat.SetTexture("_BaseMap", albedo);
        mat.SetColor("_BaseColor", Color.white);
        mat.SetFloat("_Smoothness", 0.06f);
        mat.SetFloat("_Metallic", 0f);
        mat.SetTexture("_VatPositionTex", posTex);
        mat.SetTexture("_VatNormalTex", nrmTex);
        EditorUtility.SetDirty(mat);

        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        Transform old = root.transform.Find("VisualCube_PLACEHOLDER");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        Transform body = root.transform.Find("VAT_Mesh");
        if (body == null)
        {
            body = new GameObject("VAT_Mesh", typeof(MeshFilter), typeof(MeshRenderer)).transform;
            body.SetParent(root.transform, false);
            body.gameObject.layer = root.layer;
        }
        body.GetComponent<MeshFilter>().sharedMesh = mesh;
        body.GetComponent<MeshRenderer>().sharedMaterial = mat;
        var vat = body.GetComponent<VATAnimatedRenderer>();
        if (vat == null) vat = body.gameObject.AddComponent<VATAnimatedRenderer>();
        var so = new SerializedObject(vat);
        so.FindProperty("_clipSet").objectReferenceValue = clipSet;
        so.FindProperty("_idleClipName").stringValue = "Idle";
        so.FindProperty("_attackClipName").stringValue = "Attack";
        float attackLength = 3f;
        foreach (var range in ranges) if (range.clipName == "Attack") attackLength = range.length;
        so.FindProperty("_attackImpact").floatValue = SpitTime / attackLength;
        so.ApplyModifiedPropertiesWithoutUndo();
        if (root.GetComponent<EnemyAnimatorController>() == null) root.AddComponent<EnemyAnimatorController>();

        Transform spawn = root.transform.Find("ProjectileSpawnPoint");
        if (spawn != null) spawn.localPosition = mouth;
        if (root.TryGetComponent(out BoxCollider box)) { box.size = new Vector3(1.15f, 3f, 1.15f); box.center = new Vector3(0f, 0.65f, 0f); }

        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        PrefabUtility.UnloadPrefabContents(root);
        AssetDatabase.SaveAssets();
        Debug.Log($"[BulbImporter] {count} sommets, {triCount} triangles, {rows} images ; bouche {mouth}");
    }
}
