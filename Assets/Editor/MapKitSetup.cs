using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// AJOUTÉ (2026-12-12, refonte des cartes) - fabrique les matériaux URP et les prefabs des remparts à partir des FBX de
// Assets/Game/3D Models/Maps/<kit>/ (scripts Blender : build_map_dusk.py / build_map_night.py). À relancer après chaque export Blender.
//   matériaux : Assets/Resources/Maps/Mat/M_<nom>.mat (couleurs lues dans <kit>_palette.txt)
//   prefabs   : Assets/Resources/Maps/<Kit>/<pièce>.prefab (chargés à l'exécution par MapRampart)
public static class MapKitSetup
{
    private const string ModelsRoot = "Assets/Game/3D Models/Maps";
    private const string OutRoot = "Assets/Resources/Maps";

    [MenuItem("Aether/Maps/Construire matériaux + prefabs des remparts")]
    public static void Build()
    {
        EnsureFolder(OutRoot + "/Mat");
        var mats = new Dictionary<string, Material>();
        foreach (string kit in new[] { "Dusk", "Night" })
        {
            LoadPalette(kit, mats);
            EnsureFolder(OutRoot + "/" + kit);
            foreach (string fbx in Directory.GetFiles(ModelsRoot + "/" + kit, "*.fbx"))
            {
                string path = fbx.Replace('\\', '/');
                GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (model == null) { Debug.LogWarning("MapKitSetup : modèle introuvable " + path); continue; }
                GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
                foreach (Renderer r in inst.GetComponentsInChildren<Renderer>())
                {
                    Material[] src = r.sharedMaterials;
                    Material[] dst = new Material[src.Length];
                    for (int i = 0; i < src.Length; i++)
                    {
                        string n = src[i] != null ? src[i].name : "";
                        dst[i] = mats.TryGetValue(n, out Material m) ? m : src[i];
                        if (!mats.ContainsKey(n)) Debug.LogWarning("MapKitSetup : matériau « " + n + " » sans palette (" + model.name + ")");
                    }
                    r.sharedMaterials = dst;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    r.receiveShadows = true;
                }
                string prefabPath = OutRoot + "/" + kit + "/" + model.name + ".prefab";
                PrefabUtility.SaveAsPrefabAsset(inst, prefabPath);
                Object.DestroyImmediate(inst);
            }
        }
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("MapKitSetup : matériaux et prefabs des remparts reconstruits.");
    }

    private static void LoadPalette(string kit, Dictionary<string, Material> mats)
    {
        string file = ModelsRoot + "/" + kit + "_palette.txt";
        if (!File.Exists(file)) { Debug.LogWarning("MapKitSetup : palette absente " + file); return; }
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        foreach (string line in File.ReadAllLines(file))
        {
            string[] p = line.Split(';');
            if (p.Length < 4) continue;
            string path = OutRoot + "/Mat/M_" + p[0] + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(lit); AssetDatabase.CreateAsset(m, path); }
            m.shader = lit;
            ColorUtility.TryParseHtmlString(p[1], out Color c);
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", 0.12f);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_SpecularHighlights", 0f);
            m.SetFloat("_EnvironmentReflections", 0f);
            m.enableInstancing = true;
            if (p[2] != "-" && float.TryParse(p[3], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float strength) && strength > 0f)
            {
                ColorUtility.TryParseHtmlString(p[2], out Color e);
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", e * strength);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            else
            {
                m.DisableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", Color.black);
            }
            EditorUtility.SetDirty(m);
            mats[p[0]] = m;
        }
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
