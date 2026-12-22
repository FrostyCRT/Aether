using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class WaveManager : MonoBehaviour
{
    public static WaveManager Instance { get; private set; }

    [Header("Paramètres")]
    public float BossSpawnInterval = 300f;

    [Header("Boss")]
    [SerializeField] private GameObject _bossPrefab1;
    [SerializeField] private GameObject _bossPrefab2;
    [SerializeField] private GameObject _bossPrefab3;


    private int  _bossCount = 0;
    private bool _bossAlive = false;
    public bool BossAlive => _bossAlive;

    // Heure de chrono du prochain boss (Classique/Sans fin : tous les BossSpawnInterval ; Escarmouche : SkirmishBossTime ;
    // Ruée : RushBossInterval). Lu par NightOfShards pour retirer l'éclat avant l'arrivée du boss.
    public float NextBossTime => GameModes.IsSkirmish ? GameModes.SkirmishBossTime(_bossCount)
        : GameModes.IsBossRush ? GameModes.RushBossInterval * (_bossCount + 1)
        : BossSpawnInterval * (_bossCount + 1);
    public int CurrentWave => _bossCount + 1;
    // Escarmouche : nombre de boss déjà apparus (0 à 3), lu par GameModes.FrenzyActive.
    public int SkirmishBossesSpawned => GameModes.IsSkirmish ? _bossCount : 0;
    private bool _frenzyStarted;

    private EnemySpawner _enemySpawner;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void Start()
    {
        GameModes.ResetScaling();
        _enemySpawner = FindFirstObjectByType<EnemySpawner>();

        // Ruée de boss : nombre de boss à battre = 3 par boss déjà vaincu en classique (3, 6 ou 9). Filet de sécurité :
        // si le mode est sélectionné sans progression (save modifié...), on retombe sur le Classique.
        SaveData data = MetaProgressionManager.Instance != null ? MetaProgressionManager.Instance.Data : null;
        GameModes.EnsureCurrentIsAvailable(data);
        _rushBossTotal = GameModes.RushBossCount(data);

        ApplyDifficulty();
        UpdateModeHud(0f);

        // Nuit des Éclats (2026-11-18) : événement de mi-partie, hors Ruée de boss, Choc des titans et partie d'entraînement.
        if (!GameModes.IsTitans && !GameModes.IsBossRush && !Tutorial.PracticeActive && GetComponent<NightOfShards>() == null)
            gameObject.AddComponent<NightOfShards>();
        // Gobelin doré (2:30) et Tempête de cristaux (13:30), 2026-11-22 : Classique et Sans fin seulement (l'Escarmouche a déjà
        // l'Éclipse et la Frénésie en 5 min).
        bool longRun = (GameModes.IsClassic || GameModes.IsEndless) && !Tutorial.PracticeActive;
        if (longRun && GetComponent<GoldenGoblinEvent>() == null) gameObject.AddComponent<GoldenGoblinEvent>();
        if (longRun && GetComponent<CrystalStormEvent>() == null) gameObject.AddComponent<CrystalStormEvent>();

        // Objets de soin au sol (2026-12-21) : mêmes parties que ci-dessus, Escarmouche comprise.
        if ((longRun || (GameModes.IsSkirmish && !Tutorial.PracticeActive)) && GetComponent<HealPickupEvent>() == null)
            gameObject.AddComponent<HealPickupEvent>();

        if (GameModes.IsTitans)
        {
            if (GameUI.Instance != null) GameUI.Instance.HideXpHud();
            StartCoroutine(TitansStart());
        }
    }

    // ---- Choc des titans ------------------------------------------------------------------------------------------------
    // Build complet au départ, aucun ennemi normal, les 3 boss apparaissent ensemble (Boss 3 en haut, Boss 1 en bas à gauche,
    // Boss 2 en bas à droite, à distance du joueur). Victoire = les 3 boss abattus (voir OnBossDied).
    private readonly List<BossBase> _titans = new List<BossBase>();
    private float _titansMaxTotal = 0f;
    private int _titansRemaining = 0;
    public int TitansRemaining => _titansRemaining;

    // Somme des PV des titans encore en vie / PV max cumulés : alimente l'unique barre de boss du HUD.
    public void GetTitansHealth(out float current, out float max)
    {
        current = 0f;
        foreach (BossBase b in _titans)
            if (b != null) current += Mathf.Max(0f, b.CurrentHealth);
        max = Mathf.Max(1f, _titansMaxTotal);
    }

    private IEnumerator TitansStart()
    {
        // Laisse les autres systèmes (joueur, LevelUpManager, EnemySpawner, HUD) finir leur Start().
        yield return null;
        yield return null;

        if (_enemySpawner == null) _enemySpawner = FindFirstObjectByType<EnemySpawner>();
        if (_enemySpawner != null) _enemySpawner.gameObject.SetActive(false);
        ClearAllEnemies();

        GrantFullBuild();

        GameObject player = GameObject.FindWithTag("Player");
        Vector3 origin = player != null ? player.transform.position : Vector3.zero;

        _bossAlive = true;
        _titansRemaining = 0;
        _titansMaxTotal = 0f;
        float maxZoom = 0f;

        for (int number = 1; number <= 3; number++)
        {
            GameObject prefab = number == 1 ? _bossPrefab1 : number == 2 ? _bossPrefab2 : _bossPrefab3;
            if (prefab == null) { Debug.LogWarning($"Boss {number} prefab non assigné !"); continue; }

            Vector2 o = GameModes.TitansSpawnOffset(number);
            Vector3 pos = MapBoundaryUtils.ClampToZone(origin + new Vector3(o.x, 0f, o.y));
            GameObject go = Instantiate(prefab, pos, Quaternion.identity);
            go.TryGetComponent(out BossBase boss);
            if (boss == null) continue;

            float hp = GameModes.TitansBossHealth(number);
            boss.SetHealthOverride(hp);
            _titans.Add(boss);
            _titansMaxTotal += hp;
            _titansRemaining++;
            maxZoom = Mathf.Max(maxZoom, boss.CameraZoomMargin);
        }
        _bossCount = 3;

        if (BossCameraZoom.Instance != null) BossCameraZoom.Instance.SetBossZoom(maxZoom);

        // Les boss fixent leurs PV / affichent leur propre barre une frame après leur Start() : on prend la main juste après.
        yield return null;
        yield return null;
        if (GameUI.Instance != null)
        {
            GameUI.Instance.ShowBossHP("Les 3 Titans");
            GameUI.Instance.UpdateBossHP(_titansMaxTotal, _titansMaxTotal);
        }

        // AJOUTÉ (2026-11-21, arrivée des boss - BossIntro) - une seule mise en scène pour les 3 titans, une fois l'annonce de
        // début de partie terminée : gel, bandes de cinéma, liseré rouge, un seul cri (le premier titan qui en a un).
        // La musique ne change pas : celle du combat joue déjà depuis le début de la partie.
        GameManager gm = GameManager.Instance;
        yield return new WaitForSecondsRealtime(0.3f);   // l'annonce de début de partie (GameUI) pose son verrou dans les 1res images
        while (gm != null && !gm.IsGameOver && (gm.IntroLockActive || gm.IsPaused)) yield return null;
        if (gm == null || gm.IsGameOver) yield break;
        AudioClip roar = null;
        foreach (BossBase t in _titans) if (t != null && t.RoarClip != null) { roar = t.RoarClip; break; }
        float freeze = BossIntro.DefaultFreeze;   // le plus long des gels des titans (maximum : le gel finit avec le dernier cri)
        foreach (BossBase t in _titans) if (t != null) freeze = Mathf.Max(freeze, t.ArrivalFreeze);
        gm.SetIntroLock(true);
        _arrivalLocked = true;
        BossIntro.Begin(roar, freeze);
        float frozen = 0f;
        while (frozen < BossIntro.FreezeDuration) { frozen += Time.unscaledDeltaTime; yield return null; }
        EndArrivalFreeze();
    }

    // Toutes les améliorations au palier max (même logique que le raccourci de debug F4 de DebugCheats).
    private void GrantFullBuild()
    {
        if (LevelUpManager.Instance == null || LevelUpManager.Instance.AllUpgrades == null) return;
        foreach (UpgradeData upgrade in LevelUpManager.Instance.AllUpgrades)
        {
            if (upgrade == null) continue;
            if (upgrade.upgradeType == UpgradeType.Heal) continue;   // le soin n'a pas de sens ici (les boss soignent de 50 % à leur mort)
            int picks = 0;
            while (upgrade.IsAvailable() && picks < 10)
            {
                upgrade.Apply();
                picks++;
            }
        }
    }

    private int _rushBossTotal = 0;
    private float _nextModeHudRefresh = 0f;

    // HUD : la ligne du défi (masquée hors classique, voir ChallengeManager) affiche l'état du mode.
    private void UpdateModeHud(float runTimer)
    {
        if (GameUI.Instance == null || GameModes.IsClassic) return;
        if (Time.unscaledTime < _nextModeHudRefresh) return;
        _nextModeHudRefresh = Time.unscaledTime + 0.5f;

        if (GameModes.IsTitans)
        {
            int killed = GameManager.Instance != null ? GameManager.Instance.BossKillCount : 0;
            GameUI.Instance.UpdateChallengeDisplay(Loc.T("Choc des titans"), Loc.F("Titans {0}/3", killed), false);
        }
        else if (GameModes.IsBossRush)
        {
            int killed = GameManager.Instance != null ? GameManager.Instance.BossKillCount : 0;
            string progress;
            if (_bossAlive) progress = Loc.F("Boss {0}/{1} en cours", Mathf.Min(_bossCount, _rushBossTotal), _rushBossTotal);
            else if (_bossCount >= _rushBossTotal) progress = Loc.F("Boss {0}/{1}", killed, _rushBossTotal);
            else
            {
                float remaining = Mathf.Max(0f, GameModes.RushBossInterval * (_bossCount + 1) - runTimer);
                progress = Loc.F("Boss {0}/{1} · prochain {2} s", killed, _rushBossTotal, Mathf.CeilToInt(remaining));
            }
            GameUI.Instance.UpdateChallengeDisplay(Loc.T("Ruée de boss"), progress, false);
        }
        else if (GameModes.IsEndless)
        {
            int loop = GameModes.BossLoop(Mathf.Max(0, _bossCount - (_bossAlive ? 1 : 0))) + 1;
            float remaining = Mathf.Max(0f, BossSpawnInterval * (_bossCount + 1) - runTimer);
            string progress = _bossAlive
                ? Loc.F("Boucle {0} · boss en cours", loop)
                : TimeText.SpaceColons(Loc.F("Boucle {0} · boss dans {1:0}:{2:00}", loop, Mathf.FloorToInt(remaining / 60f), Mathf.FloorToInt(remaining % 60f)));
            GameUI.Instance.UpdateChallengeDisplay(Loc.T("Sans fin"), progress, false);
        }
        else if (GameModes.IsSkirmish)
        {
            string progress;
            if (_bossAlive) progress = _bossCount >= GameModes.SkirmishBossCount ? Loc.T("Boss final en cours") : Loc.T("Boss en cours");
            else if (GameModes.FrenzyActive) progress = Loc.T("Frénésie !");
            else
            {
                float remaining = Mathf.Max(0f, GameModes.SkirmishBossTime(_bossCount) - runTimer);
                string clock = TimeText.Clock(Mathf.FloorToInt(remaining / 60f), Mathf.FloorToInt(remaining % 60f));
                progress = _bossCount + 1 >= GameModes.SkirmishBossCount
                    ? Loc.F("Boss final dans {0}", clock)
                    : Loc.F("Boss dans {0}", clock);
            }
            GameUI.Instance.UpdateChallengeDisplay(Loc.T("Escarmouche"), progress, false);
        }
    }

    // AJOUTÉ (2026-11-14, mode Escarmouche) - début et fin de la Frénésie : bandeau et musique accélérée. Les ennemis en plus
    // et l'XP x2 lisent directement GameModes.FrenzyActive (EnemySpawner, GameModes.XpMultiplier).
    private void UpdateFrenzy()
    {
        if (!GameModes.IsSkirmish) return;
        bool active = GameModes.FrenzyActive;
        if (active == _frenzyStarted) return;
        _frenzyStarted = active;
        if (active && GameUI.Instance != null) GameUI.Instance.ShowFrenzyBanner();
        // Fin de Frénésie = vitesse normale tout de suite : sinon la musique du boss final démarrait (~0,5 s) avant la fin du
        // retour progressif (1,5 s) et sa 1re seconde était jouée trop vite.
        // MODIFIÉ (2026-11-18, retour utilisateur) - le boss final enchaîne directement : la musique de Frénésie reste accélérée
        // et fond vers celle du boss, qui s'ouvre à x1 (MusicStarter.SwitchRoutine) ; plus de 1 s de morceau normal entre les deux.
        if (MusicStarter.Instance != null)
        {
            if (!active && _bossAlive) MusicStarter.Instance.ResetPitchLater(3f);
            else MusicStarter.Instance.SetPitch(active ? GameModes.FrenzyMusicPitch : 1f, active ? 1.5f : 0f);
        }
    }

    private void OnDestroy()
    {
        if (Instance == this) GameModes.ResetScaling();
    }

    private void Update()
    {
        if (GameManager.Instance == null) return;
        if (GameManager.Instance.IsGameOver) { UpdateFrenzy(); SuspendBossCountdown(); return; }   // mort pendant la Frénésie : musique remise à vitesse normale
        if (GameManager.Instance.IsPaused) { SuspendBossCountdown(); return; }   // compte à rebours du boss caché sous les cartes / la pause

        // Choc des titans : pas de planning de boss ; on ne fait qu'afficher le chrono et l'état du mode.
        if (GameModes.IsTitans)
        {
            float t = GameManager.Instance.RunTimer;
            UpdateModeHud(t);
            if (GameUI.Instance != null) GameUI.Instance.UpdateTimer(t);
            return;
        }

        // MODIFIÉ (2026-11-14) - la ligne du mode est rafraîchie aussi pendant un combat : ses textes « boss en cours » ne
        // s'affichaient jamais (la ligne restait figée sur « boss dans 0:00 »).
        if (_bossAlive) { UpdateModeHud(GameManager.Instance.RunTimer); return; }

        // On utilise le timer de GameManager — un seul timer pour tout
        float runTimer = GameManager.Instance.RunTimer;

        ApplyDifficulty();

        // MODIFIE (2026-09-26) - mode sans fin : après le boss 3, les boss reviennent en boucle 1-2-3-1-2-3... (toujours
        // un boss tous les BossSpawnInterval de temps de jeu, le chrono ne tournant pas pendant un combat de boss).
        // En classique, comportement identique à avant : 3 boss puis plus rien (la victoire vient de OnBossDied).
        if (GameModes.IsBossRush)
        {
            // RUÉE DE BOSS : un boss par minute de temps de jeu, Boss 1 x3 puis Boss 2 x3 puis Boss 3 x3 (selon la
            // progression du joueur en classique). Le chrono ne tourne pas pendant un combat, donc entre deux boss il y a
            // toujours ~60 s d'ennemis normaux (XP, montée de niveau).
            if (_bossCount < _rushBossTotal && runTimer >= GameModes.RushBossInterval * (_bossCount + 1))
                SpawnBoss(GameModes.RushBossNumber(_bossCount));
        }
        else if (GameModes.IsSkirmish)
        {
            // ESCARMOUCHE : Boss 1 à 2:30, Boss 3 à 5:00 (chrono figé pendant les combats, comme en Classique).
            UpdateFrenzy();
            if (_bossCount < GameModes.SkirmishBossCount && runTimer >= GameModes.SkirmishBossTime(_bossCount))
            {
                SpawnBoss(GameModes.SkirmishBossNumber(_bossCount));
                UpdateFrenzy();   // l'apparition du boss final arrête la Frénésie dans la même frame
            }
        }
        else if (_bossCount < 3 || GameModes.IsEndless)
        {
            if (runTimer >= BossSpawnInterval * (_bossCount + 1))
                SpawnBoss((_bossCount % 3) + 1);
        }
        if (!_bossAlive) UpdateBossWarning(runTimer);

        GameModes.UpdateScaling(runTimer / 60f);
        UpdateModeHud(runTimer);

        GameUI.Instance.UpdateTimer(runTimer); // ← même timer partout
    }

    // MODIFIÉ (2026-10-16, audit version finale) - cette méthode imposait CHAQUE FRAME une cadence et un plafond
    // d'ennemis (15/25/30/40/50/60) qui écrasaient les phases de l'EnemySpawner (20/45/75/120/105/160, avec leurs
    // propres cadences) : seul "ennemisParVague" des phases comptait réellement. Les phases de l'EnemySpawner sont
    // désormais la seule source de la difficulté de spawn (réglables dans l'Inspector, objet EnemySpawner de la
    // scène Game). Il ne reste ici que la montée propre au mode Sans fin au-delà de 15 min, appliquée par-dessus la
    // dernière phase (0,6 s / 160 ennemis) : cadence qui accélère jusqu'à 0,3 s et plafond qui monte jusqu'à 200
    // (+1,5 par minute) - même pente qu'avant, partant du plafond réel de la dernière phase.
    private const float EndlessBaseInterval = 0.6f;
    private const int EndlessBaseMaxEnemies = 160;
    private const int EndlessMaxEnemiesCap = 200;

    private void ApplyDifficulty()
    {
        if (_enemySpawner == null || GameManager.Instance == null) return;
        if (!GameModes.IsEndless) return;

        float minutes = GameManager.Instance.RunTimer / 60f;
        if (minutes < GameModes.EndlessScaleStartMinutes) return;

        float extra = minutes - GameModes.EndlessScaleStartMinutes;
        _enemySpawner.SetSpawnInterval(Mathf.Max(0.3f, EndlessBaseInterval - 0.01f * extra));
        _enemySpawner.SetMaxEnemies(Mathf.Min(EndlessMaxEnemiesCap, EndlessBaseMaxEnemies + Mathf.RoundToInt(extra * 1.5f)));
    }

    // AJOUTÉ (2026-12-06, retour utilisateur : « mettre une alerte, boss en approche, 10 sec avant son arrivée ») - bandeau
    // « BOSS EN APPROCHE ! » une fois par boss, puis compte à rebours sous le chrono jusqu'à son arrivée. Orange, jamais
    // rouge (réservé aux zones au sol à esquiver).
    private const float BossWarningSeconds = 10f;
    private static readonly Color BossWarningColor = new Color(1f, 0.55f, 0.2f, 1f);
    private int _warnedBossIndex = -1;

    private bool BossStillPlanned => GameModes.IsBossRush ? _bossCount < _rushBossTotal
        : GameModes.IsSkirmish ? _bossCount < GameModes.SkirmishBossCount
        : _bossCount < 3 || GameModes.IsEndless;

    private void UpdateBossWarning(float runTimer)
    {
        if (GameUI.Instance == null) return;
        float left = NextBossTime - runTimer;
        bool show = BossStillPlanned && left > 0f && left <= BossWarningSeconds;
        if (show && _warnedBossIndex != _bossCount)
        {
            _warnedBossIndex = _bossCount;
            GameUI.Instance.ShowEventBanner(Loc.T("BOSS EN APPROCHE !"), BossWarningColor, null, 2f);
        }
        GameUI.Instance.UpdateBossCountdown(show ? left : -1f, BossWarningColor);
    }

    private static void SuspendBossCountdown()
    {
        if (GameUI.Instance != null) GameUI.Instance.SuspendBossCountdown();
    }

    private void SpawnBoss(int bossNumber)
    {
        _bossCount++;
        _bossAlive = true;
        if (GameUI.Instance != null) GameUI.Instance.UpdateBossCountdown(-1f, BossWarningColor);

        // Déblocage de Kael : atteindre le Boss 2 en une partie (le fait de le
        // faire apparaître suffit — mourir dessus juste après compte quand même).
        // (Classique uniquement : les autres modes ne touchent pas aux déblocages.)
        if (bossNumber == 2 && GameModes.CountsForProgression && MetaProgressionManager.Instance != null)
            MetaProgressionManager.Instance.UnlockCharacter(1);

        // MODIFIÉ (2026-11-21, arrivée des boss - BossIntro) - plus d'apparition d'ennemis dès l'heure du boss ; le boss lui-même
        // n'arrive qu'après le fondu de la musique (BossArrivalRoutine -> SpawnBossNow).
        if (_enemySpawner == null) _enemySpawner = FindFirstObjectByType<EnemySpawner>();
        if (_enemySpawner != null) _enemySpawner.gameObject.SetActive(false);
        if (_arrivalRoutine != null) { StopCoroutine(_arrivalRoutine); EndArrivalFreeze(); }   // debug : boss forcé en pleine arrivée
        _arrivalRoutine = StartCoroutine(BossArrivalRoutine(bossNumber));
    }

    // ---- Arrivée mise en scène (AJOUTÉ 2026-11-21, retour utilisateur : « rendre l'arrivée des boss plus impressionnante ») ----
    // 1. la musique s'éteint en fondu (BossIntro.MusicFadeOut), les ennemis restent encore là ;
    // 2. silence : le boss tombe, les ennemis sont soufflés, le jeu entier se fige BossIntro.FreezeDuration s (SetIntroLock),
    //    bandes de cinéma, liseré rouge, cri, nom en fondu long et barre de vie ;
    // 3. le jeu reprend et la musique du boss démarre d'un coup.
    // Le boss n'apparaît jamais pendant une pause, un choix de carte ou un ralenti (hitstop de l'Ultime) : il attend.
    private Coroutine _arrivalRoutine;
    private bool _arrivalLocked;

    private IEnumerator BossArrivalRoutine(int bossNumber)
    {
        GameManager gm = GameManager.Instance;
        if (MusicStarter.Instance != null) MusicStarter.Instance.FadeOutAndStop(BossIntro.MusicFadeOut);

        float waited = 0f;
        while (waited < BossIntro.MusicFadeOut)
        {
            if (gm == null || gm.IsGameOver) { _arrivalRoutine = null; yield break; }
            if (!gm.IsPaused) waited += Time.unscaledDeltaTime;
            yield return null;
        }
        while (gm != null && !gm.IsGameOver && (gm.IsPaused || !Mathf.Approximately(Time.timeScale, 1f))) yield return null;
        if (gm == null || gm.IsGameOver) { _arrivalRoutine = null; yield break; }

        GameObject prefab = BossPrefab(bossNumber);
        BossBase prefabBoss = prefab != null ? prefab.GetComponent<BossBase>() : null;

        gm.SetIntroLock(true);
        _arrivalLocked = true;
        BossIntro.Begin(prefabBoss != null ? prefabBoss.RoarClip : null, prefabBoss != null ? prefabBoss.ArrivalFreeze : BossIntro.DefaultFreeze);
        ClearAllEnemies(puffs: true);
        // AJOUTÉ (2026-12-22) - arène de boss (Modéré / Violent) : la terre se soulève autour du héros AVANT que le boss ne soit
        // placé, pour qu'il apparaisse déjà dedans (SpawnBossNow le tient dans les bornes).
        GameObject arenaPlayer = GameObject.FindWithTag("Player");
        if (arenaPlayer != null) BossArena.Close(arenaPlayer.transform.position);
        SpawnBossNow(bossNumber);

        // MODIFIÉ (2026-12-05) - FreezeDuration relu à chaque image : le gel s'arrête dès la fin du cri du boss
        // (BossIntro.RoarFinished), _arrivalFreeze n'étant plus qu'un maximum.
        float frozen = 0f;
        while (frozen < BossIntro.FreezeDuration) { frozen += Time.unscaledDeltaTime; yield return null; }

        EndArrivalFreeze();
        if (MusicStarter.Instance != null) MusicStarter.Instance.PlayNow(prefabBoss != null ? prefabBoss.BossMusicClip : null);
        _arrivalRoutine = null;
    }

    private void EndArrivalFreeze()
    {
        BossIntro.End();
        if (_arrivalLocked && GameManager.Instance != null && !GameManager.Instance.IsGameOver) GameManager.Instance.SetIntroLock(false);
        _arrivalLocked = false;
    }

    private GameObject BossPrefab(int bossNumber) =>
        bossNumber == 1 ? _bossPrefab1 : bossNumber == 2 ? _bossPrefab2 : _bossPrefab3;

    private void SpawnBossNow(int bossNumber)
    {
        GameObject player    = GameObject.FindWithTag("Player");
        // CORRIGÉ (2026-10-18, diagnostic complet - audit §2.5) - l'ancien décalage fixe (+10 en X) plaçait le boss
        // PILE sur le joueur si celui-ci se trouvait près du bord est de la carte (le clamp qui suit ramenait le
        // boss à la même position que le joueur). Décalage maintenant calculé VERS LE CENTRE de la zone depuis la
        // position du joueur : le boss apparaît toujours du côté où il y a de la place, quel que soit l'endroit où
        // se trouve le joueur sur la carte.
        Vector3 towardCenter = -player.transform.position;
        towardCenter.y = 0f;
        if (towardCenter.sqrMagnitude < 0.01f) towardCenter = Vector3.right;
        towardCenter.Normalize();
        // CORRIGÉ (2026-10-21) - même bug que EnemySpawner.FindFreeSpawnPosition (voir son commentaire) : reprendre
        // player.transform.position tel quel donnait un boss à Y=1,5 (hauteur de torse du joueur) au lieu du sol.
        Vector3 spawnPos = player.transform.position + towardCenter * 10f;
        spawnPos.y = 0f;
        spawnPos = MapBoundaryUtils.ClampToZone(spawnPos);

        GameObject bossPrefab = bossNumber == 1 ? _bossPrefab1 :
                                bossNumber == 2 ? _bossPrefab2 : _bossPrefab3;

        if (bossPrefab != null)
        {
            GameObject bossInstance = Instantiate(bossPrefab, spawnPos, Quaternion.identity); // MODIFIÉ — on garde la référence

            // AJOUTÉ (2026-10-20, chantier satisfaction - "tu peux faire les animations pour l'arrivée du boss") -
            // impact au sol à l'instant où le boss apparaît (onde de choc + étincelles + secousse de caméra) : le
            // seul retour avant ce correctif était un zoom de caméra (voir SetBossZoom plus bas) + la barre de vie
            // qui se remplissait, rien ne marquait le moment précis de L'ARRIVÉE elle-même. CameraShakeFX est
            // volontairement utilisée ici (contrairement aux dégâts courants, où elle est proscrite - voir son
            // en-tête) : l'arrivée d'un boss EST justement l'un des "gros moments rares" auxquels elle est réservée.
            // MODIFIÉ (2026-12-10) - plus d'anneau rouge en trait fin ni d'étincelles rouges ici (rouge = zones à esquiver) :
            // l'onde de choc et la gerbe d'étincelles de l'arrivée sont faites aux couleurs du boss par BossFX.PlayArrival.
            CameraShakeFX.Shake(0.55f);

            // AJOUTÉ — applique le zoom propre à CE boss, lu directement sur son prefab
            bossInstance.TryGetComponent(out BossBase bossScript);

            // Mode sans fin : chaque nouvelle série de boss (boucle) a plus de PV. Appliqué par le boss lui-même
            // une fois son Start() passé (voir BossBase.InitUI), car certains boss fixent leurs PV dans Start().
            if (bossScript != null && GameModes.IsEndless)
            {
                int loop = GameModes.BossLoop(_bossCount - 1);
                if (loop > 0)
                    bossScript.SetEndlessHealthMultiplier(GameModes.EndlessBossHealthMultiplier(loop));
            }

            // Ruée de boss : PV imposés d'après la puissance attendue du joueur à cette minute + dégâts qui montent à chaque
            // réapparition du même boss (voir GameModes, section Ruée de boss).
            if (bossScript != null && GameModes.IsBossRush)
            {
                int spawnIndex = _bossCount - 1;
                bossScript.SetHealthOverride(GameModes.RushBossHealth(spawnIndex));
                GameModes.SetRushBossDamage(GameModes.RushBossDamageScale(spawnIndex));
            }

            // Escarmouche (2026-11-14) : PV fixés d'après la puissance attendue du joueur à 2:30 et à 5:00 (premiers jets,
            // voir GameModes.SkirmishBossHealths) ; le multiplicateur de palier s'y ajoute plus bas, comme en Ruée.
            if (bossScript != null && GameModes.IsSkirmish)
                bossScript.SetHealthOverride(GameModes.SkirmishBossHealth(_bossCount - 1));

            // AJOUTÉ (2026-10-18, diagnostic complet - système de difficulté) - palier de difficulté ; x1 au palier
            // Modéré, donc SetDifficultyHealthMultiplier(1f) ne change rien (la garde Mathf.Max(1f,...) dans
            // BossBase laisse _maxHealth intact dans ce cas).
            // ÉTENDU (2026-10-20, carrousel de difficulté - "les boss [...] dans les autres difficultés bénéficient
            // du scale") - s'applique maintenant aussi en Sans fin et Ruée de boss, EN PLUS de leur propre
            // multiplicateur/valeur imposée (voir BossBase.InitUI, qui les cumule maintenant au lieu de les
            // traiter comme mutuellement exclusifs).
            if (bossScript != null && GameModes.UsesDifficultyTier)
            {
                // MODIFIÉ (2026-10-21, retour utilisateur : "le boss 2 a trop de vie dans apocalyptique") - le Boss 2
                // (BossDeer, PV de base 90000 à l'époque, bien au-dessus du Boss 1 à 20000) devenait disproportionné
                // une fois multiplié par le x2 partagé avec les 2 autres boss (180000, presque autant que le Boss 3
                // À SA BASE NON multipliée, 180000 lui aussi) - nerf spécifique à ce boss précis, uniquement à
                // l'Apocalyptique (Violent jamais signalé comme trop faible, reste sur la valeur partagée).
                // MODIFIÉ ENCORE (2026-10-22, retour utilisateur : "le boss 2 à toujours trop de vie, baisse la de
                // 30% dans chaque niveau de difficulté") - cette fois le PV DE BASE lui-même (BossDeer._maxHealth,
                // 90000 -> 63000, voir BossDeer.prefab), pas un multiplicateur de palier : s'applique donc déjà
                // identiquement aux 3 paliers (Modéré x1, Violent x1,25, Apocalyptique x1,5 via le nerf ci-dessus),
                // aucun changement nécessaire ici.
                float bossHealthMult = DifficultyTiers.BossHealthMultiplier(DifficultyTiers.Current);
                if (bossNumber == 2 && DifficultyTiers.Current == DifficultyTier.Apocalyptic)
                    bossHealthMult = 1.5f;
                // AJOUTÉ (2026-11-07, retour utilisateur : "le boss 3 dans la difficulté 1 a un peu trop de vie, diminue de
                // 20%") - Classique Modéré seulement : 300000 -> 240000 PV. Les échos qu'il invoque (fraction de ses PV)
                // suivent d'eux-mêmes. Violent / Apocalyptique inchangés.
                if (bossNumber == 3 && GameModes.IsClassic && DifficultyTiers.Current == DifficultyTier.Moderate)
                    bossHealthMult = 0.8f;
                // AJOUTÉ (2026-11-08, retour utilisateur : "baisse aussi un peu sa vie max dans la difficulté apocalyptique")
                // - x2 -> x1,7 : 600 000 -> 510 000 PV (-15 %).
                if (bossNumber == 3 && DifficultyTiers.Current == DifficultyTier.Apocalyptic)
                    bossHealthMult = 1.7f;
                bossScript.SetDifficultyHealthMultiplier(bossHealthMult);

                // AJOUTÉ (2026-10-21, retour utilisateur : "rendre les boss plus fort aussi dans leur vitesse de
                // déplacement et le délai entre chaque attaques [...] pour le boss 2, mettre plus de projectiles
                // dans ce même scale") - voir BossBase/BossDeer/BossCorruptedSource pour le détail de ce que chaque
                // boss fait de ces 2 multiplicateurs (très différent d'un boss à l'autre).
                bossScript.SetDifficultySpeedMultiplier(DifficultyTiers.BossSpeedMultiplier(DifficultyTiers.Current, bossNumber));
                bossScript.SetDifficultyAttackSpeedMultiplier(DifficultyTiers.BossAttackSpeedMultiplier(DifficultyTiers.Current));

                if (bossNumber == 2 && bossScript is BossDeer deer)
                {
                    int extraArms = DifficultyTiers.Current == DifficultyTier.Apocalyptic ? 2
                                  : DifficultyTiers.Current == DifficultyTier.Violent ? 1
                                  : 0;
                    deer.SetDifficultyExtraSpiralArms(extraArms);
                }
            }

            if (bossScript != null && BossCameraZoom.Instance != null)
                BossCameraZoom.Instance.SetBossZoom(bossScript.CameraZoomMargin);
        }
        else
            Debug.LogWarning($"Boss {bossNumber} prefab non assigné !");

        Debug.Log($"Boss {bossNumber} spawné !");
    }

    // SUPPRIMÉ (2026-10-18, diagnostic complet - audit §10) - classe MapBoundaryUtils imbriquée ici, en double avec
    // la classe autonome Systems/MapBoundaryUtils.cs. Tous les appels `MapBoundaryUtils.ClampToZone(...)` de ce
    // fichier résolvaient vers CETTE copie (le compilateur préfère un type imbriqué à un type de plus haut niveau
    // du même nom) ; ils résolvent maintenant naturellement vers la classe autonome, sans rien changer à leur
    // écriture - voir Systems/MapBoundaryUtils.cs pour le détail et la nouvelle taille de zone variable.

    // AJOUTE (2026-10-04) - DEBUG/TEST uniquement (voir DebugCheats.cs) : simple enrobage public pour exposer
    // ClearAllEnemies() (privee) a un raccourci clavier - "enlever les ennemis" a la demande.
    public void DebugClearAllEnemies()
    {
        ClearAllEnemies();
    }

    // puffs (2026-11-21, arrivée des boss) : petite gerbe sur chaque ennemi proche, comme soufflé par l'onde de choc du boss.
    private void ClearAllEnemies(bool puffs = false)
    {
        GameObject[] enemies = GameObject.FindGameObjectsWithTag("Enemy");
        GameObject player = puffs ? GameObject.FindWithTag("Player") : null;
        int puffCount = 0;
        foreach (GameObject enemy in enemies)
        {
            if (player != null && puffCount < 60 && (enemy.transform.position - player.transform.position).sqrMagnitude < 30f * 30f)
            {
                ImpactSparkVFX.Spawn(enemy.transform.position + Vector3.up * 0.5f, new Color(0.55f, 0.45f, 0.6f), 0.8f);
                puffCount++;
            }
            enemy.TryGetComponent(out EnemyBase eb);
            if (eb != null)
                ObjectPool.Instance.ReturnToPool(GetPoolTag(enemy), enemy);
            else
                Destroy(enemy);
        }
    }

    private string GetPoolTag(GameObject enemy)
    {
        enemy.TryGetComponent(out EnemyBase eb);
        return eb != null ? eb.PoolTag : "Enemy"; // MODIFIÉ — lit le tag configuré sur le prefab au lieu de deviner via une chaîne de GetComponent<X>()
    }

    // AJOUTE (2026-09-16) - DEBUG/TEST uniquement (voir DebugCheats.cs) : saute
    // directement au Boss 3 sans avoir a battre les Boss 1/2 ni attendre les
    // delais entre eux - retour utilisateur, "battre les 2 boss et attendre
    // le delai entre les boss c'est long" pour tester le Boss 3 en iteration.
    // Force _bossCount a 2 AVANT de spawner, pour qu'OnBossDied() declenche
    // correctement la Victoire une fois ce Boss 3 tue (comme un vrai run).
    public void DebugSkipToBoss3()
    {
        // Detruit un boss deja en vie s'il y en a un (ex: skip declenche en
        // plein combat de Boss 1/2), pour ne jamais en avoir deux en meme temps.
        BossBase[] existingBosses = FindObjectsByType<BossBase>(FindObjectsSortMode.None);
        foreach (BossBase b in existingBosses)
            if (b != null) Destroy(b.gameObject);

        // Filet de securite - _enemySpawner n'est normalement assigne qu'une
        // fois dans Start() ; le re-verifier ici evite un NullReferenceException
        // si ce raccourci est declenche avant que Start() ait pu s'executer
        // correctement (observe en testant via des rechargements de scene
        // scriptes rapprochés - improbable en jeu normal, mais coute rien a
        // securiser vu que c'est un outil de debug).
        if (_enemySpawner == null)
            _enemySpawner = FindFirstObjectByType<EnemySpawner>();

        _bossAlive = false;
        _bossCount = 2;
        SpawnBoss(3);
    }

    // DEBUG/TEST uniquement : fait apparaître le boss d'indice `spawnIndex` (0 = boss 1, 3 = boss 1 de la 2e série du sans fin...).
    public void DebugSpawnBossIndex(int spawnIndex)
    {
        BossBase[] existingBosses = FindObjectsByType<BossBase>(FindObjectsSortMode.None);
        foreach (BossBase b in existingBosses)
            if (b != null) Destroy(b.gameObject);

        if (_enemySpawner == null)
            _enemySpawner = FindFirstObjectByType<EnemySpawner>();

        _bossAlive = false;
        _bossCount = Mathf.Max(0, spawnIndex);
        SpawnBoss(GameModes.IsBossRush ? GameModes.RushBossNumber(_bossCount)
            : GameModes.IsSkirmish ? GameModes.SkirmishBossNumber(_bossCount)
            : (_bossCount % 3) + 1);
    }

    public void OnBossDied()
    {
        if (GameModes.IsTitans)
        {
            _titansRemaining = Mathf.Max(0, _titansRemaining - 1);
            if (_titansRemaining > 0) return;   // il reste des titans : le combat continue

            _bossAlive = false;
            if (BossCameraZoom.Instance != null) BossCameraZoom.Instance.ResetZoom();
            GameManager.Instance.TriggerVictory();
            return;
        }

        _bossAlive = false;
        BossArena.Open();   // AJOUTÉ (2026-12-22) - les roches de l'arène retombent, la carte redevient libre
        // CORRIGÉ (2026-10-03) - trouvé en testant un boss tué très tôt après le chargement de la scène (avant que
        // Start() n'ait eu l'occasion de peupler _enemySpawner) : NullReferenceException ici. Même garde défensive
        // que les autres usages de _enemySpawner dans ce fichier (TitansStart, SetSpawnInterval...).
        if (_enemySpawner == null) _enemySpawner = FindFirstObjectByType<EnemySpawner>();
        if (_enemySpawner != null) _enemySpawner.gameObject.SetActive(true);

        if (BossCameraZoom.Instance != null) BossCameraZoom.Instance.ResetZoom();

        GameModes.ClearRushBossDamage();

        // Victoire : Classique = 3e boss vaincu ; Ruée de boss = tous les boss prévus vaincus ; Sans fin = jamais (la partie
        // ne s'arrête qu'à la mort ou à l'abandon).
        if (GameModes.IsBossRush)
        {
            if (_bossCount >= _rushBossTotal && _rushBossTotal > 0)
                GameManager.Instance.TriggerVictory();
        }
        else if (GameModes.IsSkirmish)
        {
            if (_bossCount >= GameModes.SkirmishBossCount)
                GameManager.Instance.TriggerVictory();
        }
        else if (_bossCount >= 3 && !GameModes.IsEndless)
            GameManager.Instance.TriggerVictory();

        Debug.Log($"Boss vaincu ! Run continue — Vague {CurrentWave}");
    }
}