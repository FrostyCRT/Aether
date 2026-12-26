using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

// AJOUTÉ (2026-12-26) - « Aether/Sons/Mettre à jour la banque » :
// 1. crée Assets/Resources/SfxBank.asset s'il n'existe pas ;
// 2. ajoute les sons de SfxId.Defaults absents de la banque (réglages de départ) ;
// 3. range les fichiers audio de Assets/Game/Audio/SFX (sous-dossiers compris) dans le bon son, d'après leur nom :
//    « gem.wav », « gem_1.wav », « gem_2.ogg »... -> gem. Les vrais sons remplacent les provisoires (dossier
//    « Provisoire ») dès qu'un fichier du même nom existe ailleurs.
public static class SfxBankTools
{
    private const string BankPath = "Assets/Resources/SfxBank.asset";
    private const string SfxFolder = "Assets/Game/Audio/SFX";

    [MenuItem("Aether/Sons/Mettre à jour la banque")]
    public static void UpdateBank()
    {
        SfxBank bank = AssetDatabase.LoadAssetAtPath<SfxBank>(BankPath);
        if (bank == null)
        {
            bank = ScriptableObject.CreateInstance<SfxBank>();
            AssetDatabase.CreateAsset(bank, BankPath);
        }

        List<SfxBank.Entry> list = new List<SfxBank.Entry>(bank.entries ?? new SfxBank.Entry[0]);
        int added = 0;
        foreach (var d in SfxId.Defaults)
        {
            if (list.Exists(e => e != null && e.id == d.id)) continue;
            list.Add(new SfxBank.Entry { id = d.id, volume = d.vol, maxVoices = d.voices, cooldown = d.cd, importance = d.imp,
                                         combat = d.combat, chainSemitones = d.chain, stereoByPosition = d.combat });
            added++;
        }

        // fichiers par identifiant ; les vrais sons (hors « Provisoire ») passent devant
        var real = new Dictionary<string, List<AudioClip>>();
        var temp = new Dictionary<string, List<AudioClip>>();
        Regex suffix = new Regex(@"_(v)?\d+$");
        foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { SfxFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            string id = suffix.Replace(Path.GetFileNameWithoutExtension(path).ToLowerInvariant(), "");
            var dict = path.Replace('\\', '/').Contains("/Provisoire/") ? temp : real;
            if (!dict.TryGetValue(id, out var clips)) dict[id] = clips = new List<AudioClip>();
            clips.Add(AssetDatabase.LoadAssetAtPath<AudioClip>(path));
        }

        int filled = 0;
        foreach (SfxBank.Entry e in list)
        {
            if (e == null || string.IsNullOrEmpty(e.id)) continue;
            List<AudioClip> clips = real.TryGetValue(e.id, out var r) ? r : (temp.TryGetValue(e.id, out var t) ? t : null);
            if (clips == null) continue;
            clips.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            e.clips = clips.ToArray();
            filled++;
        }

        bank.entries = list.ToArray();
        EditorUtility.SetDirty(bank);
        AssetDatabase.SaveAssets();
        Debug.Log($"[Sons] Banque à jour : {list.Count} sons ({added} ajoutés), {filled} avec fichiers.");
        Selection.activeObject = bank;
    }
}
