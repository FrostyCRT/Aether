using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
public static class SaveSystem
{
    private static string _savePath => Application.persistentDataPath + "/save.json";
    private static string _backupPath => Application.persistentDataPath + "/save.bak";
    // Garde-fou pour les tests en éditeur : à vrai, plus rien n'est écrit sur disque (la vraie sauvegarde du
    // joueur reste intacte, les changements ne vivent qu'en mémoire).
    public static bool SuppressWrites;

    // AJOUTÉ (2026-10-18, diagnostic complet - audit §6) - numéro de version du format de sauvegarde, pour pouvoir
    // migrer proprement un jour sans deviner si un save vient d'avant ou après un changement de structure.
    // 2 (2026-11-07) : or à l'échelle x10, voir MetaProgressionManager.MigrateGoldScale.
    public const int CurrentVersion = 2;

    public static void Save(SaveData data)
    {
        if (SuppressWrites) return;
        try
        {
            data.version = CurrentVersion;
            string json = JsonUtility.ToJson(data, true);
            string tempPath = _savePath + ".tmp";
            File.WriteAllText(tempPath, json);

            // CORRIGÉ (2026-10-18, diagnostic complet - audit §6) - écriture ATOMIQUE : avant, File.WriteAllText
            // écrivait DIRECTEMENT sur save.json ; une coupure de courant pile à ce moment-là laissait un fichier
            // tronqué (JSON invalide) - récupérable via le backup, mais save.json restait cassé jusqu'à la
            // sauvegarde suivante. File.Replace() écrit d'abord sur un fichier à part, puis ne remplace save.json
            // (et ne met à jour save.bak avec l'ancien contenu) qu'en UNE SEULE opération atomique du système de
            // fichiers : plus aucune fenêtre où save.json peut se retrouver à moitié écrit.
            if (File.Exists(_savePath))
                File.Replace(tempPath, _savePath, _backupPath);
            else
                File.Move(tempPath, _savePath);
        }
        catch (Exception e)
        {
            Debug.LogError($"Erreur lors de la sauvegarde : {e.Message}");
        }
    }
    // AJOUTÉ (2026-11-16, demande utilisateur : « au Build and Run, j'arrive dans le tuto comme si c'était la première fois ») -
    // dans un JOUEUR construit (jamais dans l'éditeur), la 1re ouverture de CHAQUE nouvelle build efface la sauvegarde : le jeu
    // démarre vierge et lance le didacticiel. Les lancements suivants de la même build gardent leur sauvegarde (on peut tester le
    // conseil « après la 1re partie »). Repérée par Application.buildGUID. À METTRE À false avant une vraie sortie.
    private const bool FreshSaveOnNewBuild = true;

    // Fait au tout début du lancement (avant la lecture de la langue et des réglages), pas seulement au 1er chargement.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void WipeSaveOnNewBuild()
    {
        if (!FreshSaveOnNewBuild || Application.isEditor) return;
        const string key = "AetherFreshSaveBuild";
        if (PlayerPrefs.GetString(key, "") == Application.buildGUID) return;
        try { if (File.Exists(_savePath)) File.Delete(_savePath); if (File.Exists(_backupPath)) File.Delete(_backupPath); }
        catch (Exception e) { Debug.LogWarning($"Effacement de la sauvegarde impossible : {e.Message}"); }
        // AJOUTÉ (2026-12-05, « comme si c'était la première fois qu'un joueur lançait le jeu ») - réglages remis à zéro aussi
        // (langue = celle du système, touches, difficulté, mode...). Les préférences d'une build sont séparées de l'éditeur.
        PlayerPrefs.DeleteAll();
        PlayerPrefs.SetString(key, Application.buildGUID);
        PlayerPrefs.Save();
    }

    public static SaveData Load()
    {
        WipeSaveOnNewBuild();
        if (!File.Exists(_savePath))
        {
            if (!File.Exists(_backupPath)) return new SaveData();
            // CORRIGÉ (2026-12-06, audit) - la copie du backup se faisait ici HORS de toute protection : un échec (fichier
            // verrouillé, disque plein...) faisait planter le chargement. AttemptBackupRecovery lit le backup et le recopie
            // dans un try/catch.
            Debug.LogWarning("Fichier de sauvegarde principal manquant. Restauration du backup...");
            return AttemptBackupRecovery();
        }
        try
        {
            string json = File.ReadAllText(_savePath);
            SaveData data = JsonUtility.FromJson<SaveData>(json);
            if (data == null) return AttemptBackupRecovery();
            return data;
        }
        catch (Exception e)
        {
            Debug.LogError($"Fichier corrompu : {e.Message}");
            return AttemptBackupRecovery();
        }
    }
    private static SaveData AttemptBackupRecovery()
    {
        if (File.Exists(_backupPath))
        {
            try
            {
                string backupJson = File.ReadAllText(_backupPath);
                SaveData backupData = JsonUtility.FromJson<SaveData>(backupJson);
                if (backupData != null)
                {
                    // CORRIGÉ (2026-12-06, audit) - un échec de cette copie tombait dans le catch « Backup corrompu » et
                    // jetait des données pourtant lues sans erreur (retour à une sauvegarde vierge). La copie est
                    // maintenant facultative : la prochaine sauvegarde réécrira save.json de toute façon.
                    try { File.Copy(_backupPath, _savePath, true); }
                    catch (Exception copyError) { Debug.LogWarning($"Backup lu mais non recopié : {copyError.Message}"); }
                    Debug.Log("Récupération via backup réussie !");
                    return backupData;
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"Backup corrompu : {e.Message}");
            }
        }
        // CORRIGÉ (2026-10-18, diagnostic complet - audit §6) - avant, un save ET un backup tous les deux illisibles
        // faisaient directement repartir sur une SaveData vierge, qui écrasait le fichier corrompu dès la prochaine
        // sauvegarde automatique - aucune chance de l'inspecter après coup. Copié en save.corrupt d'abord.
        try
        {
            if (File.Exists(_savePath))
                File.Copy(_savePath, Application.persistentDataPath + "/save.corrupt", true);
        }
        catch (Exception e)
        {
            Debug.LogError($"Impossible de conserver le fichier corrompu : {e.Message}");
        }
        Debug.LogError("Création d'une nouvelle sauvegarde vierge.");
        return new SaveData();
    }
}
[System.Serializable]
public class SaveData
{
    // AJOUTÉ (2026-10-18, diagnostic complet - audit §6) - permet de savoir, à la lecture, si un save vient d'avant
    // ou après un futur changement de structure (migration). 0 = sauvegarde créée avant l'ajout de ce champ.
    public int version = 0;

    // Statistiques
    public int totalGold = 0;
    public int totalRuns = 0;
    public float bestTime = 0f;
    // AJOUTÉ (2026-10-20, carrousel de difficulté - "il faut aussi adapter le 'meilleur temps' par difficulté,
    // parce que c'est pas le même pour tous") - bestTime ci-dessus devient le record du palier MODÉRÉ uniquement
    // (migration dans MetaProgressionManager.EnsureBestTimeByTierArray, même technique que bestTimeByCharacter) ;
    // Violent/Apocalyptique démarrent à 0 pour chaque joueur. Null sur une sauvegarde pré-existante (JsonUtility) -
    // toujours passer par EnsureBestTimeByTierArray()/MetaProgressionManager.GetBestTime(), jamais lire ce tableau
    // directement avant qu'il ait été redimensionné.
    public float[] bestTimeByTier;
    public int bestKills = 0;
    // AJOUTE - 2 records supplementaires (le systeme ne couvrait que temps/kills
    // jusqu'ici), pour enrichir les messages de record du Game Over.
    public int bestLevel = 0;
    public int bestGoldInRun = 0;
    // AJOUTE (2026-09-26) - records du MODE SANS FIN, séparés du classique (sinon une seule partie sans fin de 40 min
    // écraserait à jamais les records de la partie de 15 min). Valeur par défaut 0 : anciens saves compatibles.
    public float bestEndlessTime = 0f;
    public int bestEndlessBossKills = 0;
    public int bestEndlessKills = 0;

    // AJOUTE (2026-09-26) - modes de jeu. bestClassicBossKills (0-3) = plus grand nombre de boss battus en une partie
    // CLASSIQUE : donne accès à la Ruée de boss et en fixe l'ampleur (voir GameModes). Les saves d'avant sont migrés
    // dans MetaProgressionManager.LoadData (Lyra débloquée = victoire = 3, Kael débloqué = au moins 1).
    // endlessRuns / rushRuns : compteurs de "Tentative n°X" par mode (le classique = totalRuns - les deux autres).
    public int bestClassicBossKills = 0;
    public int endlessRuns = 0;
    public int rushRuns = 0;
    public int rushWins = 0;
    public int rushBestBossKills = 0;
    // Choc des titans : parties jouées, victoires, meilleur temps de victoire (0 = jamais gagné), max de boss tués.
    public int titansRuns = 0;
    public int titansWins = 0;
    public float titansBestTime = 0f;
    public int titansBestBossKills = 0;
    // AJOUTÉ (2026-11-14) - Escarmouche : records à part. Pas de « meilleur temps » : le chrono se fige pendant les boss,
    // une victoire durerait toujours 5:00 au chrono. 0 par défaut : anciens saves compatibles.
    public int skirmishRuns = 0;
    public int skirmishWins = 0;
    public int skirmishBestKills = 0;
    public int skirmishBestBossKills = 0;
    public int selectedCharacterIndex = 0;

    // AJOUTE - déblocage des personnages. Aether est toujours disponible.
    // Kael : atteindre le Boss 2 en une partie (ou 500 Éclats).
    // Lyra : gagner une partie complète, Boss 3 (ou 1200 Éclats).
    // Un ancien save sans ces champs les charge à false : lancer
    // MetaProgressionManager.DebugUnlockAllCharacters() une fois en dev si besoin.
    public bool kaelUnlocked = false;
    public bool lyraUnlocked = false;
    // AJOUTÉ (2026-12-24) - déblocage par ennemis vaincus en Classique (toutes difficultés) : avec Aether pour Kael, avec Kael
    // pour Lyra. Compteurs plafonnés par partie (voir MetaProgressionManager.UnlockKillsPerRun). L'achat en Éclats reste.
    public int kaelUnlockKills = 0;
    public int lyraUnlockKills = 0;
    // Migration « progression boss d'après les déblocages » faite une seule fois (avant, un déblocage valait boss battus).
    public bool classicBossMigrated = false;

    // AJOUTE (2026-09-19) - parcours PAR personnage (index 0 Aether, 1 Kael, 2 Lyra),
    // affiché sur la fiche de l'onglet Personnage. Un ancien save sans ces champs les
    // charge avec ces valeurs par défaut (tableaux de 3 zéros) : le suivi démarre à
    // la première partie jouée après cette mise à jour, l'historique d'avant n'est pas
    // attribuable à un personnage.
    public int[] runsByCharacter = new int[3];
    public int[] winsByCharacter = new int[3];
    public float[] bestTimeByCharacter = new float[3];
    // AJOUTÉ (2026-10-27, refonte de l'économie) - victoires du Classique par personnage ET par palier de difficulté,
    // index = personnage * 3 + palier (DifficultyTier). Sert aux conditions de l'arbre (nœuds du milieu : une victoire
    // en Modéré, nœud du haut : une victoire en Violent) et aux primes d'éclats de première victoire. Null sur une
    // sauvegarde pré-existante : toujours passer par MetaProgressionManager.EnsureWinsByTierArray().
    public int[] winsByCharacterTier;
    // Branche Guerrier
    public int cadenceLevel = 0;
    public int crystalDamageLevel = 0;
    public bool fragmentationUnlocked = false;
    public bool overpowerUnlocked = false;
    public int concentrationLevel = 0;
    // Branche Gardien
    public int vitalityLevel = 0;
    public int armorLevel = 0;
    public bool secondWindUnlocked = false;
    public bool manaShieldUnlocked = false;
    public int recuperationLevel = 0;
    // Branche Fantôme
    public int dashLevel = 0;
    public int novaRadiusLevel = 0;
    public bool crystalMasteryUnlocked = false;
    public bool phantomDashUnlocked = false;
    public bool impulsionNovaUnlocked = false;
    // Réputation (tronc commun meta, indépendant de l'arbre)
    public int reputationDamageLevel = 0;
    public int reputationSpeedLevel = 0;
    public int reputationRegenLevel = 0;
    public int totalEclats = 0;

    // AJOUTE - systeme de defis horaires. currentChallengeHourBucket identifie
    // une heure reelle precise (UTC) ; tant que ce nombre ne change pas, le
    // defi reste le meme quel que soit le nombre de runs tentees dans l'heure.
    public string currentChallengeId = "";
    public long currentChallengeHourBucket = -1;
    // AJOUTE - empeche de re-toucher le bonus plusieurs fois dans la meme heure
    // en reussissant le meme defi sur plusieurs runs courtes.
    public bool currentChallengeRewardClaimed = false;
    // AJOUTE - historique des 3 derniers defis pour eviter les repetitions,
    // qu'il s'agisse de runs consecutives ou d'heures consecutives.
    public List<string> recentChallengeIds = new List<string>();

    // AJOUTE (2026-09-20) - skins (onglet Réputation). ownedSkins = identifiants du SkinCatalog achetés (la tenue
    // d'origine est toujours possédée, elle n'y figure pas) ; equippedSkins = skin équipé par personnage
    // (index 0 Aether, 1 Kael, 2 Lyra ; vide = tenue d'origine). Un ancien save sans ces champs les charge vides.
    public List<string> ownedSkins = new List<string>();
    public string[] equippedSkins = new string[3];

    // AJOUTÉ (2026-11-07) - gains de la dernière partie terminée, affichés en haut à gauche du menu d'accueil.
    public LastRunSummary lastRun = new LastRunSummary();

    // AJOUTÉ (2026-11-15) - Grimoire : identifiants des premières découvertes ("card:...", "fusion:...", "boss:N"), voir Grimoire.cs.
    public List<string> grimoire = new List<string>();
    // AJOUTÉ (2026-11-22) - primes du Grimoire déjà récupérées (le joueur clique « Récupérer » sous chaque découverte).
    // grimoireClaimInit : migration faite (les découvertes d'avant ce système avaient déjà été payées : elles comptent comme récupérées).
    public List<string> grimoireClaimed = new List<string>();
    public bool grimoireClaimInit = false;

    // AJOUTÉ (2026-11-16) - didacticiel (voir Tutorial.cs). tutorialInit : la migration des anciennes sauvegardes a eu lieu
    // (un joueur qui a déjà joué ne revoit pas le didacticiel) ; tutorialMenuDone : visite du menu faite ou passée ;
    // tutorialHeroChosen : le héros a été choisi pendant la visite (avant : décor sans personnage) ; tutorialHints : masque de
    // bits des conseils de partie déjà montrés (Tutorial.Hint).
    public bool tutorialInit = false;
    public bool tutorialMenuDone = false;
    public bool tutorialHeroChosen = false;
    public int tutorialHints = 0;
    public int tutorialPages = 0;
    // AJOUTÉ (2026-12-07) - DEBUG : posé par le bouton de réinitialisation de l'arbre (MetaProgressionManager.ResetSkillTree) :
    // les conditions de victoire des nœuds sont ignorées. Sans effet hors éditeur / build de développement.
    public bool debugTreeAllOpen = false;   // bit par page du menu dont la visite guidée a été vue (voir Tutorial.Page)
}

[System.Serializable]
public class LastRunSummary
{
    public bool valid;
    public int gold, goldKills, goldTime, goldBosses, goldVictory, goldChallenge;
    public int goldGoblin;   // AJOUTÉ (2026-11-22) - Gobelin doré (pièces + prime) ; 0 sur une sauvegarde plus ancienne
    public int eclats, eclatsFirstWin;
    // AJOUTÉ (2026-11-12, « voir la source des gains d'éclats dans Dernière Partie ») - après multiplicateur de difficulté ;
    // eclatsTime + eclatsBosses + eclatsVictory + eclatsFirstWin = eclats. 0 partout sur une sauvegarde plus ancienne.
    public int eclatsTime, eclatsBosses, eclatsVictory;
    // AJOUTÉ (2026-11-15) - prime des premières découvertes du Grimoire ; compte dans eclats.
    public int eclatsDiscoveries;
    // AJOUTÉ (2026-11-18) - éclats gagnés pendant la Nuit des Éclats (Éclipse) ; comptent dans eclats.
    public int eclatsNight;
    public float runTime;
    public int kills, level, bossKills;
    public bool victory, abandoned;
    public int mode, tier, character;
    public long unixTime;
}