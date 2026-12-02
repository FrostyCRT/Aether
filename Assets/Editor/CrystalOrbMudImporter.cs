using System.IO;
using UnityEditor;
using UnityEngine;

// Importe la boue plaquée sur l'Orbe de cristal (Blender/build_crystal_orb_mud.py) : maillage et matériau dans Resources.
public static class CrystalOrbMudImporter
{
    private const string Json = "Blender/Export/CrystalOrbMud.json";
    private const string Albedo = "Assets/Game/3D Models/Lot1/CrystalOrbMud_Albedo.png";
    private const string MeshPath = "Assets/Resources/CrystalOrbMud.asset";
    private const string MaterialPath = "Assets/Resources/CrystalOrbMudMat.mat";

    [System.Serializable]
    private class Data { public float[] v, n, uv; public int[] t; }

    [MenuItem("Aether/Importer l'orbe boueux")]
    public static void Import()
    {
        Data d = JsonUtility.FromJson<Data>(File.ReadAllText(Json));
        int count = d.v.Length / 3;
        var vertices = new Vector3[count];
        var normals = new Vector3[count];
        var uvs = new Vector2[count];
        for (int i = 0; i < count; i++)
        {
            vertices[i] = new Vector3(d.v[i * 3], d.v[i * 3 + 1], d.v[i * 3 + 2]);
            normals[i] = new Vector3(d.n[i * 3], d.n[i * 3 + 1], d.n[i * 3 + 2]);
            uvs[i] = new Vector2(d.uv[i * 2], d.uv[i * 2 + 1]);
        }

        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
        bool created = mesh == null;
        if (created) mesh = new Mesh { name = "CrystalOrbMud" };
        mesh.Clear();
        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.uv = uvs;
        mesh.triangles = d.t;
        mesh.RecalculateBounds();
        if (created) AssetDatabase.CreateAsset(mesh, MeshPath);
        else EditorUtility.SetDirty(mesh);

        AssetDatabase.ImportAsset(Albedo);
        Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, MaterialPath);
        }
        Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Albedo);
        material.SetTexture("_BaseMap", texture);
        material.SetColor("_BaseColor", Color.white);
        material.SetFloat("_Smoothness", 0.3f);
        material.SetFloat("_Metallic", 0f);
        material.SetFloat("_Cull", 0f);
        material.doubleSidedGI = true;
        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssets();
        Debug.Log("Orbe boueux importé : " + count + " sommets, " + d.t.Length / 3 + " triangles.");
    }
}
