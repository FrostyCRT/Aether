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
        foreach (string kit in new[] { "Dusk", "Night" })   // MODIFIÉ (2026-12-22, rangement) : kit Day retiré (plus utilisé)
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
                    // Day = détails à ras du sol : aucune ombre portée (ils doivent se lire comme une partie du sol)
                    r.shadowCastingMode = kit == "Day" ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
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

    // AJOUTÉ (2026-12-19) - détails au sol HQ (Blender/hq/build_ground_hq.py) : chaque pièce a son FBX + <pièce>_albedo.png +
    // <pièce>_normal.png dans 3D Models/Maps/HQ/<Kit>/ -> matériau URP Lit texturé (Maps/HQ/Mat) + prefab Resources/Maps/HQ/<Kit>/.
    [MenuItem("Aether/Maps/Construire les détails au sol HQ")]
    public static void BuildGroundHQ()
    {
        string root = ModelsRoot + "/HQ";
        if (!AssetDatabase.IsValidFolder(root)) { Debug.LogWarning("MapKitSetup : dossier absent " + root); return; }
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        EnsureFolder(OutRoot + "/HQ/Mat");
        int count = 0;
        foreach (string dir in Directory.GetDirectories(root))
        {
            string kit = Path.GetFileName(dir);
            EnsureFolder(OutRoot + "/HQ/" + kit);
            foreach (string fbx in Directory.GetFiles(dir, "*.fbx"))
            {
                string path = fbx.Replace('\\', '/');
                string piece = Path.GetFileNameWithoutExtension(path);
                // MapGroundDetails couche ces modèles sur le sol à l'exécution : le maillage doit être lisible, aussi en build
                if ((kit == "Nature" || piece == "Mg_Flowers") && AssetImporter.GetAtPath(path) is ModelImporter mi && !mi.isReadable) { mi.isReadable = true; mi.SaveAndReimport(); }
                Texture2D albedo = ImportTex(dir + "/" + piece + "_albedo.png", false);
                Texture2D normal = ImportTex(dir + "/" + piece + "_normal.png", true);
                string matPath = OutRoot + "/HQ/Mat/M_" + piece + ".mat";
                Material m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (m == null) { m = new Material(lit); AssetDatabase.CreateAsset(m, matPath); }
                m.shader = lit;
                m.SetTexture("_BaseMap", albedo);
                m.SetColor("_BaseColor", Color.white);
                if (normal != null) { m.SetTexture("_BumpMap", normal); m.SetFloat("_BumpScale", 1f); m.EnableKeyword("_NORMALMAP"); }
                // lueur magique faible (runes, gemme, fleurs d'aether) : <pièce>_emission.png
                Texture2D emi = ImportTex(dir + "/" + piece + "_emission.png", false);
                if (emi != null) { m.SetTexture("_EmissionMap", emi); m.SetColor("_EmissionColor", Color.white * 1.4f); m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
                else { m.SetTexture("_EmissionMap", null); m.SetColor("_EmissionColor", Color.black); m.DisableKeyword("_EMISSION"); }
                m.SetFloat("_Smoothness", 0.1f);
                m.SetFloat("_Metallic", 0f);
                m.SetFloat("_SpecularHighlights", 0f);
                m.SetFloat("_EnvironmentReflections", 0f);
                m.enableInstancing = true;
                EditorUtility.SetDirty(m);

                GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (model == null) { Debug.LogWarning("MapKitSetup : modèle introuvable " + path); continue; }
                GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
                foreach (Renderer r in inst.GetComponentsInChildren<Renderer>())
                {
                    var mats = new Material[r.sharedMaterials.Length];
                    for (int i = 0; i < mats.Length; i++) mats[i] = m;
                    r.sharedMaterials = mats;
                    // à ras du sol : lu comme une partie du sol ; les rochers (Nature) ont une petite ombre qui les ancre
                    r.shadowCastingMode = kit == "Nature" || kit == "Arena" ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.receiveShadows = true;
                }
                PrefabUtility.SaveAsPrefabAsset(inst, OutRoot + "/HQ/" + kit + "/" + piece + ".prefab");
                Object.DestroyImmediate(inst);
                count++;
            }
        }
        // taches au sol sous les scènes (MapGroundDetails) : textures 2 x 2 variantes à bords fondus -> matériaux transparents
        foreach (string patch in new[] { "Patch_Dirt" })   // MODIFIÉ (2026-12-22, rangement) : Patch_Scorch retiré (plus utilisé)
        {
        string tp = root + "/Patch/" + patch + ".png";
        Texture2D dirt = ImportTex(tp, false);
        if (dirt != null)
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(tp);
            if (ti.wrapMode != TextureWrapMode.Clamp || !ti.alphaIsTransparency) { ti.wrapMode = TextureWrapMode.Clamp; ti.alphaIsTransparency = true; ti.SaveAndReimport(); }
            string dp = OutRoot + "/HQ/Mat/M_" + patch + ".mat";
            Material dm = AssetDatabase.LoadAssetAtPath<Material>(dp);
            if (dm == null) { dm = new Material(lit); AssetDatabase.CreateAsset(dm, dp); }
            dm.shader = lit;
            dm.SetTexture("_BaseMap", dirt);
            dm.SetColor("_BaseColor", Color.white);
            dm.SetFloat("_Surface", 1f);   // transparent
            dm.SetFloat("_Blend", 0f);     // alpha
            dm.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            dm.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            dm.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            dm.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            dm.SetFloat("_ZWrite", 0f);
            dm.SetOverrideTag("RenderType", "Transparent");
            dm.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            dm.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent - 50;   // avant les autres transparents (effets)
            dm.SetFloat("_Smoothness", 0.05f);
            dm.SetFloat("_SpecularHighlights", 0f);
            dm.SetFloat("_EnvironmentReflections", 0f);
            Texture2D pe = ImportTex(root + "/Patch/" + patch + "_emission.png", false);
            if (pe != null) { dm.SetTexture("_EmissionMap", pe); dm.SetColor("_EmissionColor", Color.white); dm.EnableKeyword("_EMISSION"); dm.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
            EditorUtility.SetDirty(dm);
        }
        }
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("MapKitSetup : " + count + " détails au sol HQ reconstruits.");
    }

    private static Texture2D ImportTex(string path, bool isNormal)
    {
        path = path.Replace('\\', '/');
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) return null;
        bool changed = false;
        if (isNormal && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; changed = true; }
        if (!ti.mipmapEnabled) { ti.mipmapEnabled = true; changed = true; }
        if (ti.filterMode != FilterMode.Trilinear) { ti.filterMode = FilterMode.Trilinear; changed = true; }
        if (ti.maxTextureSize != 1024) { ti.maxTextureSize = 1024; changed = true; }
        if (changed) ti.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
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
