using System;
using System.Collections.Generic;
using UnityEngine;

public class ChallengeManager : MonoBehaviour
{
    public static ChallengeManager Instance { get; private set; }

    [Header("Pondération des paliers (poids relatifs)")]
    [SerializeField] private float _easyWeight = 50f;
    [SerializeField] private float _mediumWeight = 35f;
    [SerializeField] private float _hardWeight = 15f;

    // MODIFIE (2026-09-13) - doubles sur retour utilisateur : +50% (x1,5) sur
    // le palier Difficile jugé trop faible vu l'effort demandé (ex. Résilience,
    // Éclair). Facile et Moyen doubles dans les memes proportions pour garder
    // un ecart coherent entre paliers (x1,2 / x1,5 / x2).
    // MODIFIÉ (2026-10-27, refonte de l'économie - voir MetaProgressionManager) - prime FIXE au lieu d'un pourcentage
    // de l'or de la partie (+20 % / +50 % / +100 %) : un pourcentage grossissait avec les builds les plus forts et
    // l'Apocalyptique (jusqu'à +45 000 or), et repassait en plus dans le multiplicateur de difficulté. Une victoire en
    // Modéré rapporte ~1 000 or : la prime pèse beaucoup pour un nouveau joueur, moins pour un vétéran en Apocalyptique.
    // Constantes : les anciens pourcentages étaient sérialisés dans la scène Game.
    // 2026-11-07 : x10 avec l'échelle de l'or (150 / 300 / 500 avant).
    public const int EasyRewardGold = 1500;
    public const int MediumRewardGold = 3000;
    public const int HardRewardGold = 5000;
    // Défi "Fortune" (id "gold3000" conservé : il est enregistré dans les sauvegardes). 3 000 or était devenu hors
    // d'atteinte : 1 200 = une victoire en Violent, ou une victoire en Modéré d'un joueur déjà aguerri.
    // MODIFIÉ (2026-11-07, demande utilisateur) - 1 200 → 1 000 : en Modéré, 1 200 n'était atteint qu'avec la prime de
    // victoire ; 1 000 tombe vers 13-14 min pour un joueur solide (avant la fin du boss 3), sinon à la victoire.
    // 2026-11-07 (suite) : échelle x10 de l'or, objectif recalé par mesure (voir NOTES.md).
    // MODIFIÉ (2026-11-08, retour utilisateur : objectif "bien trop simple") - l'or gagné est multiplié par la difficulté (x1,5 / x2) :
    // l'objectif suit le même multiplicateur. 10 000 / 15 000 / 20 000 (Modéré / Violent / Apocalyptique), atteint vers 13 min d'une
    // très bonne partie dans chaque palier (sur la partie de référence de l'utilisateur, 10 000 tombait dès 7 min en Apocalyptique).
    public const int FortuneBaseGold = 10000;
    // MODIFIÉ (2026-12-07, demande utilisateur : « adapter selon le personnage et sa condition en terme de gains d'or ») -
    // l'objectif suit aussi le bonus de rattrapage d'or du héros joué (MetaProgressionManager.GetCatchUpBonus) : un héros à
    // +26 % d'or doit en gagner 26 % de plus. Arrondi à la centaine.
    public static int FortuneGoldGoal
    {
        get
        {
            float goal = FortuneBaseGold * DifficultyTiers.RewardMultiplier(DifficultyTiers.Current);
            MetaProgressionManager meta = MetaProgressionManager.Instance;
            if (meta != null && !Tutorial.PracticeActive)
                goal *= 1f + meta.GetCatchUpBonus(meta.GetSelectedCharacterIndex());
            return Mathf.RoundToInt(goal / 100f) * 100;
        }
    }
    // AJOUTÉ (2026-11-07, mesuré sur 9 parties en Modéré, voir NOTES.md) - les ids restent ceux d'origine (kill150, dash20,
    // bossUnder30s, level30) car ils sont enregistrés dans les sauvegardes. 150 kills et 20 dashs tombaient vers 1 min 40
    // sans y penser ; le niveau 30 n'était jamais atteint (26 au mieux, toutes les gemmes ramassées).
    public const int HunterKillGoal = 500;
    public const int DashGoal = 50;
    public const float FastBossSeconds = 25f;
    public const int MaxPowerLevel = 25;

    [Header("Anti-répétition")]
    [SerializeField] private int _recentHistorySize = 3;

    public ChallengeDefinition CurrentChallenge { get; private set; }
    public bool IsFailed { get; private set; } = false;
    public bool IsCompleted { get; private set; } = false;

    // AJOUTE (2026-09-15) - expose si la recompense du defi de CETTE heure a
    // deja ete touchee (lors d'une run precedente, meme heure) : au-dela,
    // ApplyGoldReward() l'ignore deja silencieusement, donc HUD/menu pause ne
    // doivent plus presenter le defi comme "a faire" pour le reste de l'heure
    // (retour utilisateur). Se base directement sur la donnee de sauvegarde
    // (pas un champ local) : ce flag doit rester correct meme au tout premier
    // frame d'une nouvelle run, avant que quoi que ce soit d'autre ne tourne.
    public bool IsRewardAlreadyClaimedThisHour =>
        MetaProgressionManager.Instance != null && MetaProgressionManager.Instance.Data != null
        && MetaProgressionManager.Instance.Data.currentChallengeRewardClaimed;

    // AJOUTE (2026-09-15) - minutes restantes avant que currentChallengeHourBucket
    // change et qu'un nouveau defi soit tire (voir EnsureCurrentChallenge) -
    // utilise pour le message "Nouveau defi dans X min" du menu pause. IMPORTANT :
    // ceci ne fait QUE lire l'heure courante pour l'affichage, ca ne declenche
    // JAMAIS le tirage d'un nouveau defi ici - ce dernier ne se produit que
    // dans EnsureCurrentChallenge(), appelee uniquement au demarrage de la
    // scene Jeu (donc HORS partie en cours, jamais en cours de run - retour
    // utilisateur, voir la note sur EnsureCurrentChallenge plus bas).
    // MODIFIE (2026-09-15) - retour utilisateur : affichait "Nouveau defi dans
    // moins d'une minute" indefiniment (meme des heures plus tard) des qu'on
    // etait deja PASSE l'heure de bascule - courant des qu'une run traverse
    // cette limite en cours de route, puisque EnsureCurrentChallenge() ne
    // re-tire qu'au PROCHAIN chargement de la scene Jeu, jamais en cours de
    // run (voir la note dessus). Retourne desormais -1 pour signaler
    // explicitement ce cas "deja du" plutot que de mentir sur un compte a
    // rebours qui n'en est plus vraiment un - a l'appelant de distinguer les
    // deux cas dans le message affiche.
    public int GetMinutesUntilNextChallenge()
    {
        if (MetaProgressionManager.Instance == null || MetaProgressionManager.Instance.Data == null) return -1;

        long bucket = MetaProgressionManager.Instance.Data.currentChallengeHourBucket;
        long nextBucketStartSeconds = (bucket + 1) * 3600;
        long nowSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        long secondsRemaining = nextBucketStartSeconds - nowSeconds;

        if (secondsRemaining <= 0) return -1;

        return Mathf.CeilToInt(secondsRemaining / 60f);
    }

    private int _dashUsedCount = 0;
    private bool _ultimateUsedThisRun = false;
    private float _minHealthPercent = 1f;
    private bool _level20ReachedInTime = false;

    // AJOUTÉ (2026-10-24, retour utilisateur : "le défi niveau 20 avant la 10eme minute, change en niveau 18") - niveau
    // visé par "Ascension Rapide". L'id "level20in10min" est gardé tel quel (il peut être enregistré dans la sauvegarde).
    // 2026-11-07 : passé à 17 puis remis à 18 par l'utilisateur, qui a atteint le niveau 18 avant 10 min en jouant.
    private const int FastAscentLevel = 18;

    // Time.time plutot que GameManager.RunTimer pour la duree du combat de boss :
    // RunTimer NE PROGRESSE PAS pendant qu'un boss est vivant (bloque explicitement
    // dans GameManager.Update()), l'utiliser ici aurait rendu ce defi trivial.
    // Time.time avance normalement pendant un combat, et s'arrete bien en pause
    // (Time.timeScale = 0), ce qui est le comportement voulu.
    private float _fastestBossKillTime = float.MaxValue;
    private float _currentBossSpawnRealTime = -1f;
    private int _bossesDefeatedCount = 0;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    // AJOUTÉ (2026-10-22, retour utilisateur : "le défi, niveau 20 avant la 10eme minute ne fonctionne pas, j'ai
    // dépassé les 10 min sans être niveau 20, et le statut n'est pas en échoué") - CheckFailureConditions() n'était
    // JAMAIS appelée pour ce défi : les 3 seuls appelants (NotifyUltimateUsed/NotifyHealthChanged) ne couvrent que
    // les défis "endurance" (hp30never/noUltimate/hp50boss1), ce défi est un jalon TEMPOREL (dépend juste de
    // l'horloge qui avance, aucun évènement de jeu à écouter) - rien ne vérifiait jamais, après coup, s'il était
    // devenu impossible. IsFailed restait donc bloqué à false pour toujours, GetProgressText() continuait d'afficher
    // "Niv. X/20" au lieu de "Échoué" même bien après la 10e minute. CheckFailureConditions() appelée chaque frame
    // (switch déjà filtré par CurrentChallenge.id, négligeable) pour que ce cas temporel soit réévalué sans attendre
    // un évènement.
    private void Update()
    {
        CheckFailureConditions();
    }

    private void Start()
    {
        // MODES DE JEU (2026-09-26) - les défis n'existent qu'en partie Classique : ni tirage, ni suivi, ni récompense,
        // ni affichage dans les autres modes. CurrentChallenge reste null, ce que tout le reste (HUD, menu pause,
        // évaluation de fin de partie, notifications de boss / de dégâts) sait déjà gérer.
        // Partie d'entraînement : aucun défi (ni annonce, ni suivi, ni affichage).
        if (!GameModes.CountsForProgression || Tutorial.PracticeActive)
        {
            CurrentChallenge = null;
            return;
        }

        EnsureCurrentChallenge();
    }

    // MODIFIE (2026-09-15) - retour utilisateur : s'assurer que le tirage d'un
    // nouveau defi se fait bien HORS partie (jamais en cours de run, meme si
    // l'heure change pendant qu'une run est en cours). C'est deja garanti par
    // construction : cette methode n'est appelee QUE depuis Start() ci-dessus,
    // qui ne tourne qu'a la creation de ChallengeManager - donc uniquement au
    // chargement de la scene Jeu (debut de run), jamais pendant. Si l'heure
    // change en plein milieu d'une run, le defi de CETTE run reste inchange
    // jusqu'a son terme ; le nouveau defi n'est tire qu'au PROCHAIN chargement
    // de la scene Jeu (prochaine run). Documente ici pour eviter qu'un futur
    // appel de EnsureCurrentChallenge() soit ajoute par erreur en cours de
    // partie (ex. depuis Update()).
    private void EnsureCurrentChallenge()
    {
        if (MetaProgressionManager.Instance == null || MetaProgressionManager.Instance.Data == null) return;
        SaveData data = MetaProgressionManager.Instance.Data;

        long currentHourBucket = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 3600;

        if (data.currentChallengeHourBucket != currentHourBucket || string.IsNullOrEmpty(data.currentChallengeId))
        {
            data.currentChallengeId = PickNewChallenge(data);
            data.currentChallengeHourBucket = currentHourBucket;
            data.currentChallengeRewardClaimed = false;

            UpdateRecentHistory(data, data.currentChallengeId);
            SaveSystem.Save(data);
        }

        CurrentChallenge = ChallengeDatabase.Get(data.currentChallengeId);
        RefreshDisplay();
    }

    private void UpdateRecentHistory(SaveData data, string newId)
    {
        if (data.recentChallengeIds == null) data.recentChallengeIds = new List<string>();
        data.recentChallengeIds.Add(newId);
        while (data.recentChallengeIds.Count > _recentHistorySize)
            data.recentChallengeIds.RemoveAt(0);
    }

    private string PickNewChallenge(SaveData data)
    {
        ChallengeDifficulty difficulty = PickWeightedDifficulty();
        List<ChallengeDefinition> pool = ChallengeDatabase.GetByDifficulty(difficulty);

        List<ChallengeDefinition> available = pool.FindAll(c =>
            data.recentChallengeIds == null || !data.recentChallengeIds.Contains(c.id));

        // Filet de securite : si l'exclusion vide totalement le palier, on
        // retombe sur le palier complet plutot que de planter avec une liste vide.
        if (available.Count == 0) available = pool;

        return available[UnityEngine.Random.Range(0, available.Count)].id;
    }

    private ChallengeDifficulty PickWeightedDifficulty()
    {
        float total = _easyWeight + _mediumWeight + _hardWeight;
        float roll = UnityEngine.Random.Range(0f, total);

        if (roll < _easyWeight) return ChallengeDifficulty.Easy;
        if (roll < _easyWeight + _mediumWeight) return ChallengeDifficulty.Medium;
        return ChallengeDifficulty.Hard;
    }

    // AJOUTE - expose la recompense du defi en cours, pour
    // l'affichage detaille dans le menu pause (PauseMenuUI).
    public int GetCurrentRewardGold()
    {
        if (CurrentChallenge == null) return 0;

        switch (CurrentChallenge.difficulty)
        {
            case ChallengeDifficulty.Easy: return EasyRewardGold;
            case ChallengeDifficulty.Medium: return MediumRewardGold;
            case ChallengeDifficulty.Hard: return HardRewardGold;
            default: return 0;
        }
    }

    // AJOUTE (2026-09-13) - "Or xN" plutot que "+100%" (retour utilisateur :
    // "plus parlant dans le langage jeu video, on est pas en maths"). Partage
    // entre le chip de fin de run (GameUI) et le detail du menu pause
    // (PauseMenuUI) pour rester coherent partout ou la recompense s'affiche.
    // Virgule francaise explicite (pas de dependance a la culture systeme) ;
    // pas de decimale quand le multiplicateur est un nombre entier (x2, pas x2,0).
    // MODIFIÉ (2026-10-27) - prime fixe : "+500 or" (séparateur de milliers de la langue).
    public static string FormatRewardGold(int gold)
    {
        return Loc.F("+{0} or", Loc.Int(gold));
    }

    // =====================
    // NOTIFICATIONS EN COURS DE RUN
    // =====================

    public void NotifyDashUsed()
    {
        _dashUsedCount++;
        RefreshDisplay();
    }

    public void NotifyUltimateUsed()
    {
        _ultimateUsedThisRun = true;
        CheckFailureConditions();
    }

    public void NotifyHealthChanged(float current, float max)
    {
        if (max <= 0f) return;
        float percent = current / max;
        if (percent < _minHealthPercent) _minHealthPercent = percent;
        CheckFailureConditions();
    }

    // A appeler depuis le script qui gere l'XP/les niveaux, a chaque montee de
    // niveau, avec le nouveau niveau atteint.
    public void NotifyLevelChanged(int newLevel)
    {
        if (CurrentChallenge != null && CurrentChallenge.id == "level20in10min"
            && newLevel >= FastAscentLevel && GameManager.Instance != null && GameManager.Instance.RunTimer <= 600f)
        {
            _level20ReachedInTime = true;
        }
        RefreshDisplay();
    }

    public void NotifyBossSpawned()
    {
        _currentBossSpawnRealTime = Time.time;

        // "Sans Cristal" : atteindre le boss 1 suffit, il n'a pas à être vaincu. L'Ultime est libre dès son apparition.
        if (CurrentChallenge != null && CurrentChallenge.id == "noUltimate" && !IsFailed)
        {
            _enduranceCompleted = true;
            RefreshDisplay();
        }
    }

    public void NotifyBossDefeated()
    {
        _bossesDefeatedCount++;

        if (_currentBossSpawnRealTime >= 0f)
        {
            float fightDuration = Time.time - _currentBossSpawnRealTime;
            if (fightDuration < _fastestBossKillTime)
                _fastestBossKillTime = fightDuration;
        }
        _currentBossSpawnRealTime = -1f;

        if (IsEnduranceChallenge && !IsFailed
            && _bossesDefeatedCount >= RequiredBossesForEndurance(CurrentChallenge.id))
            _enduranceCompleted = true;

        RefreshDisplay();
    }

    // CORRIGE (2026-09-26) - les défis "endurance" (jamais sous 30 % de vie / sans Ultime / sans dégât)
    // étaient marqués réussis dès qu'on n'avait PAS échoué au moment où la partie s'arrêtait : abandonner
    // (ou mourir) sans avoir rien raté validait le défi. Ils exigent maintenant d'avoir tenu la condition
    // jusqu'à la mort d'un nombre précis de vrais boss (les invocations ne comptent pas, voir
    // BossBase.Die). Une fois ce jalon atteint, le défi est acquis pour de bon (verrou
    // _enduranceCompleted) : ce qui arrive ensuite ne peut plus le faire échouer.
    private static int RequiredBossesForEndurance(string challengeId)
    {
        switch (challengeId)
        {
            case "hp30never": return 2;
            case "noUltimate": return 1;   // validé dès l'apparition du boss, voir NotifyBossSpawned
            case "hp50boss1": return 1;
            default: return 0;
        }
    }

    private bool _enduranceCompleted = false;

    private bool IsEnduranceChallenge =>
        CurrentChallenge != null && RequiredBossesForEndurance(CurrentChallenge.id) > 0;

    private void CheckFailureConditions()
    {
        if (CurrentChallenge == null || IsFailed || _enduranceCompleted) return;

        bool failed = false;
        switch (CurrentChallenge.id)
        {
            case "noUltimate":
                failed = _ultimateUsedThisRun;
                break;
            case "hp50boss1":
                failed = _minHealthPercent < 0.50f;
                break;
            case "hp30never":
                failed = _minHealthPercent < 0.30f;
                break;
            case "level20in10min":
                failed = !_level20ReachedInTime && GameManager.Instance != null && GameManager.Instance.RunTimer > 600f
                    && XPSystem.Instance != null && XPSystem.Instance.CurrentLevel < FastAscentLevel;
                break;
        }

        if (failed)
        {
            IsFailed = true;
            RefreshDisplay();
        }
    }

    // AJOUTE (2026-09-13) - le Statut du menu pause restait bloque sur "En
    // cours" meme quand la condition etait deja acquise en cours de partie
    // (ex. "Vaincre 1 boss" apres avoir tue un boss) - retour utilisateur.
    // Les defis "jalon" (kills/niveau/boss/or/dash/rapidite) sont acquis pour
    // de bon des que le seuil est franchi, peu importe la suite. Les defis
    // "endurance" (hp30never/noUltimate/hp50boss1) ne PEUVENT pas etre confirmes
    // avant la fin reelle de la partie (la condition doit tenir jusqu'au bout) -
    // ils restent donc "En cours" tant qu'ils n'ont pas echoue, c'est correct
    // et voulu, pas un oubli.
    public bool IsCurrentlySucceeding()
    {
        if (CurrentChallenge == null || IsFailed) return false;

        int bossKills = GameManager.Instance != null ? GameManager.Instance.BossKillCount : 0;
        int gold = MetaProgressionManager.Instance != null ? MetaProgressionManager.Instance.RunGold : 0;
        int level = XPSystem.Instance != null ? XPSystem.Instance.CurrentLevel : 1;
        int kills = GameManager.Instance != null ? GameManager.Instance.KillCount : 0;

        switch (CurrentChallenge.id)
        {
            case "kill150": return kills >= HunterKillGoal;
            case "level10": return level >= 10;
            case "boss1": return bossKills >= 1;
            case "dash20": return _dashUsedCount >= DashGoal;
            case "boss2": return bossKills >= 2;
            case "level20in10min": return _level20ReachedInTime;
            case "bossUnder30s": return _fastestBossKillTime <= FastBossSeconds;
            case "gold3000": return gold >= FortuneGoldGoal;
            case "level30": return level >= MaxPowerLevel;
            case "hp30never":
            case "noUltimate":
            case "hp50boss1":
                return _enduranceCompleted;
            default: return false;
        }
    }

    // Public - appelee aussi depuis GameManager.AddKill() et
    // MetaProgressionManager.AddRunGold() pour rafraichir la progression en
    // temps reel des defis bases sur les kills/l'or.
    public void RefreshDisplay()
    {
        if (GameUI.Instance == null || CurrentChallenge == null) return;

        // AJOUTE (2026-09-15) - retour utilisateur : le defi ne doit plus
        // s'afficher dans le HUD pour le reste de l'heure une fois deja
        // reussi (le refaire ne rapporte plus rien, voir ApplyGoldReward).
        if (IsRewardAlreadyClaimedThisHour)
        {
            GameUI.Instance.HideChallengeDisplay();
            return;
        }

        GameUI.Instance.UpdateChallengeDisplay(CurrentChallenge.Name, GetProgressText(), IsFailed);
    }

    private string GetProgressText()
    {
        if (CurrentChallenge == null) return "";
        if (IsFailed) return Loc.T("Échoué");

        int kills = GameManager.Instance != null ? GameManager.Instance.KillCount : 0;
        int bossKills = GameManager.Instance != null ? GameManager.Instance.BossKillCount : 0;
        int gold = MetaProgressionManager.Instance != null ? MetaProgressionManager.Instance.RunGold : 0;
        int level = XPSystem.Instance != null ? XPSystem.Instance.CurrentLevel : 1;

        switch (CurrentChallenge.id)
        {
            case "kill150": return $"{Mathf.Min(kills, HunterKillGoal)}/{HunterKillGoal}";
            case "level10": return Loc.F("Niv. {0}/{1}", Mathf.Min(level, 10), 10);
            case "boss1": return $"{Mathf.Min(bossKills, 1)}/1";
            case "dash20": return $"{Mathf.Min(_dashUsedCount, DashGoal)}/{DashGoal}";
            case "hp30never": return Loc.F("Boss {0}/{1}", Mathf.Min(_bossesDefeatedCount, 2), 2);
            case "boss2": return $"{Mathf.Min(bossKills, 2)}/2";
            case "level20in10min": return Loc.F("Niv. {0}/{1}", Mathf.Min(level, FastAscentLevel), FastAscentLevel);
            case "noUltimate": return Loc.F("Boss {0}/{1}", _enduranceCompleted ? 1 : 0, 1);
            case "hp50boss1": return Loc.F("Boss {0}/{1}", Mathf.Min(_bossesDefeatedCount, 1), 1);
            // CORRIGÉ (2026-11-07) - restait « En cours » après un boss tué à temps (vu en partie réelle).
            case "bossUnder30s": return Loc.T(_fastestBossKillTime <= FastBossSeconds ? "Réussi" : "En cours");
            case "gold3000": return Loc.F("{0}/{1} Or", Mathf.Min(gold, FortuneGoldGoal), FortuneGoldGoal);
            case "level30": return Loc.F("Niv. {0}/{1}", Mathf.Min(level, MaxPowerLevel), MaxPowerLevel);
            default: return "";
        }
    }

    // =====================
    // ÉVALUATION FINALE (appelée par GameManager à la fin de la run)
    // =====================

    public void EvaluateAndApplyReward(int killCount, int levelReached, int bossKillCount, int runGoldEarned)
    {
        if (CurrentChallenge == null) return;
        if (IsFailed) { IsCompleted = false; return; }

        bool success = false;
        switch (CurrentChallenge.id)
        {
            case "kill150": success = killCount >= HunterKillGoal; break;
            case "level10": success = levelReached >= 10; break;
            case "boss1": success = bossKillCount >= 1; break;
            case "dash20": success = _dashUsedCount >= DashGoal; break;
            case "hp30never":
            case "noUltimate":
            case "hp50boss1":
                success = _enduranceCompleted; break;
            case "boss2": success = bossKillCount >= 2; break;
            case "level20in10min": success = _level20ReachedInTime; break;
            case "bossUnder30s": success = _fastestBossKillTime <= FastBossSeconds; break;
            case "gold3000": success = runGoldEarned >= FortuneGoldGoal; break;
            case "level30": success = levelReached >= MaxPowerLevel; break;
        }

        IsCompleted = success;
        if (!success) return;

        ApplyGoldReward(runGoldEarned);
    }

    private void ApplyGoldReward(int runGoldEarned)
    {
        if (MetaProgressionManager.Instance == null || MetaProgressionManager.Instance.Data == null) return;
        SaveData data = MetaProgressionManager.Instance.Data;

        if (data.currentChallengeRewardClaimed)
        {
            Debug.Log("Défi déjà réussi cette heure — pas de bonus supplémentaire.");
            return;
        }

        MetaProgressionManager.Instance.AddChallengeGold(GetCurrentRewardGold());

        data.currentChallengeRewardClaimed = true;
        SaveSystem.Save(data);
    }
}