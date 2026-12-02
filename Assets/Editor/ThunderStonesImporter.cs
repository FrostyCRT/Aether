using UnityEditor;
using UnityEngine;

// Matériaux des pierres de la Constellation Orageuse (Blender/build_thunder_stones.py) : URP Lit, lueur des runes active.
// Créés comme ressources pour que la variante « émission » soit bien présente dans la version finale.
public static class ThunderStonesImporter
{
    private const string Folder = "Assets/Resources/ThunderStones/";

    [MenuItem("Aether/Importer les pierres orageuses")]
    public static void Import()
    {
        AssetDatabase.Refresh();
        for (int i = 0; i < 3; i++)
        {
            string path = Folder + "Stone" + i + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "Stone" + i + "_Albedo.png"));
            material.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "Stone" + i + "_Glow.png"));
            material.SetColor("_BaseColor", new Color(1.65f, 1.55f, 1.25f));   // éclaircie et réchauffée : les cartes tirent sur le violet
            material.SetColor("_EmissionColor", new Color(0.95f, 0.66f, 0.04f));
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            material.SetFloat("_Smoothness", 0.18f);
            material.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(material);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("Pierres orageuses importées.");
    }
}
