using UnityEngine;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    [Header("État du jeu")]
    [SerializeField] private bool _isGameOver = false;
    public bool IsGameOver => _isGameOver;
    public bool IsPaused { get; private set; } = false;

    // AJOUTÉ (2026-10-13, retour utilisateur : "pendant l'animation [...] le player ne peut pas bouger et la game
    // n'a pas commencé, le timer est à 0") - verrou posé par GameUI pendant toute la séquence d'annonce du défi au
    // lancement (aller au centre -> lecture -> retour au HUD). Réutilise IsPaused + Time.timeScale=0 : TOUT le
    // gameplay (PlayerController, EnemyBase, WeaponBase, EnemySpawner, le chrono ci-dessous) vérifie déjà
    // IsPaused, donc ce seul booléen gèle tout sans dupliquer une garde dans 6 fichiers différents. Un flag séparé
    // (_introLockActive) sert uniquement à empêcher Échap de rouvrir le jeu via TogglePause() pendant ce verrou
    // (sinon IsPaused repasserait à false avant la fin de l'animation) et à garder le curseur masqué (voir
    // UpdateCursor ci-dessous - pas de panneau à cliquer pendant cette cinématique).
    private bool _introLockActive = false;

    public bool IntroLockActive => _introLockActive;   // AJOUTÉ (2026-11-21) : lu par WaveManager (arrivée des titans)

    public void SetIntroLock(bool active)
    {
        _introLockActive = active;
        IsPaused = active;
        Time.timeScale = active ? 0f : 1f;
    }

    // AJOUTÉ (2026-10-01) - délais entre la fin de partie et l'apparition du panel, réglables dans l'Inspector.
    // Avant : valeurs codées en dur (1.5 s Game Over / 2 s Victoire). Le panel de Game Over arrivait avant la fin
    // de l'animation de mort du joueur. Le délai doit être AU MOINS égal à la durée du clip de mort.
    [Header("Délais de fin de partie")]
    [Tooltip("Secondes entre la mort du joueur et l'apparition du panel de Game Over. Doit couvrir toute l'animation de mort (durée du clip Death + chute du corps).")]
    [SerializeField] private float _gameOverDelay = 3f;
    [Tooltip("Secondes entre la mort du dernier boss et l'apparition du panel de Victoire.")]
    [SerializeField] private float _victoryDelay = 2f;

    // AJOUTE - retient la cause de la mort transmise par HealthSystem.Die(),
    // pour le message d'ambiance contextuel du Game Over.
    private string _deathCause = "horde";

    // MODIFIE - ne se contente plus de verifier que le panel est visible : passe
    // a vrai uniquement quand GameUI signale (OnEndScreenRevealComplete) que
    // TOUTE la sequence de reveal est terminee (comptage de l'Or, defi eventuel,
    // apercu de palier). Avant ce changement, le raccourci se debloquait des
    // l'affichage du panel, ce qui permettait de sauter par-dessus le message
    // de defi/record en spammant Entree - exactement ce qu'on veut eviter.
    private bool _replayShortcutReady = false;

    public static System.Action OnGameEnded;

    [Header("Spawn Personnage")]
    [SerializeField] private Transform _playerSpawnPoint;
    [SerializeField] private GameObject _prefabAether;
    [SerializeField] private GameObject _prefabKael;
    [SerializeField] private GameObject _prefabLyra;

    private float _runTimer = 0f;
    private int _killCount = 0;
    public int KillCount => _killCount;
    public float RunTimer => _runTimer;

    // AJOUTE (2026-09-27) - DEBUG/TEST uniquement (voir DebugCheats.cs) : avance directement le chrono de la run, pour
    // atteindre instantanément l'heure d'un boss classique (5/10/15 min) sans attendre.
    public void DebugSetRunTimer(float seconds) { _runTimer = Mathf.Max(0f, seconds); _survivalGoldMinutesPaid = Mathf.FloorToInt(_runTimer / 60f); }

    private int _bossKillCount = 0;
    public int BossKillCount => _bossKillCount;

    public void AddBossKill()
    {
        _bossKillCount++;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        // AJOUTÉ (2026-10-18, diagnostic complet - système de difficulté) - fixe la taille de la zone jouable pour
        // TOUTE la partie, avant que quoi que ce soit (spawner, boss, décor de bordure) n'en ait besoin. En premier
        // dans ce Awake() pour être certain que ça s'exécute avant le Start() de n'importe quel autre script, quel
        // que soit l'ordre d'exécution des scripts de la scène (Unity garantit tous les Awake avant tous les Start,
        // jamais l'inverse entre deux Awake de GameObjects différents - GameManager doit donc le faire au plus tôt).
        MapBoundaryUtils.ResetForNewRun();
        ScaleGroundToZone();
        MapRampart.Build();   // AJOUTÉ (2026-12-12, refonte des cartes) : remparts visuels des murs invisibles (Violent / Apocalyptique)

        SpawnSelectedCharacter();
    }

    // MODIFIÉ (2026-10-19, diagnostic complet - refonte de la forme de carte) - un seul ratio ne suffit plus : X et
    // Z peuvent avoir des bornes différentes (tunnel du Violent) ou être sans limite (Modéré entier, X du Violent).
    // Un axe sans limite reçoit une demi-taille "infinie" en pratique (très au-delà de ce qu'une partie peut
    // parcourir) plutôt qu'un vrai sol procédural sans fin - recommandation acceptée : simple et fiable, le joueur
    // n'atteindra jamais ce bord en jouant normalement. Un axe borné reçoit une marge de 30 % au-delà du mur
    // invisible, pour qu'il n'y ait jamais de bord de sol visible avant le mur lui-même. Multiplie l'échelle
    // EXISTANTE (pas une valeur en dur) : reste correct si l'échelle de base du sol est retouchée dans l'éditeur.
    private const float InfiniteGroundHalfSize = 2000f;
    private const float ReferenceHalfSize = 55f; // base historique (carte Modéré d'avant cette passe)
    // MODIFIÉ (2026-12-21) - le vrai sol passe aussi sous le décor hors limites (avant : ×1,3, puis une bande plus sombre par-dessus
    // dont le bord se voyait comme une ligne au pied des pierres ; l'ombrage en dégradé est posé par MapRampart).
    private const float OutsideGroundWidth = 55f;

    private void ScaleGroundToZone()
    {
        GameObject ground = GameObject.Find("Ground");
        if (ground == null) return;

        float halfX = MapBoundaryUtils.HasBoundX
            ? (MapBoundaryUtils.MaxX - MapBoundaryUtils.MinX) * 0.5f + OutsideGroundWidth
            : InfiniteGroundHalfSize;
        float halfZ = MapBoundaryUtils.HasBoundZ
            ? (MapBoundaryUtils.MaxZ - MapBoundaryUtils.MinZ) * 0.5f + OutsideGroundWidth
            : InfiniteGroundHalfSize;

        float ratioX = halfX / ReferenceHalfSize;
        float ratioZ = halfZ / ReferenceHalfSize;

        Vector3 scale = ground.transform.localScale;
        ground.transform.localScale = new Vector3(scale.x * ratioX, scale.y, scale.z * ratioZ);

        // CORRIGÉ (2026-10-19, retour utilisateur : "la texture est étirée, c'est pas du tout comme avant") - un
        // Plane Unity mappe son axe U sur X local et son axe V sur Z local : agrandir SEULEMENT l'échelle du
        // transform garde le nombre de répétitions de la texture fixe (le "Tiling" du matériau), donc chaque tuile
        // s'étire pour couvrir un plan plus grand. Il faut aussi multiplier le Tiling par le même ratio, pour que
        // la texture d'herbe garde exactement la même taille apparente au sol qu'avant, quel que soit le palier.
        // .material (pas .sharedMaterial) : instancie une copie à l'exécution, ne touche jamais l'asset du projet.
        ground.TryGetComponent(out Renderer groundRenderer);
        if (groundRenderer != null)
        {
            // AJOUTÉ (2026-12-12, refonte des cartes) - un sol par carte (jour / crépuscule / nuit), chargé avant de lire le tiling.
            Material tierGround = Resources.Load<Material>(DifficultyTiers.GroundMaterialPath(
                GameModes.UsesDifficultyTier ? DifficultyTiers.Current : DifficultyTier.Moderate));
            if (tierGround != null) groundRenderer.sharedMaterial = tierGround;

            Vector2 baseTiling = groundRenderer.sharedMaterial.mainTextureScale;
            Material groundMat = groundRenderer.material; // instancie une copie, voir commentaire ci-dessus
            groundMat.mainTextureScale = new Vector2(baseTiling.x * ratioX, baseTiling.y * ratioZ);
            // AJOUTÉ (2026-12-25) - sol dessiné en premier, puis les taches de terre (MapGroundDetails, 1995), puis les décors
            // couchés à ~1 cm (2000) : sinon la tache transparente passait par-dessus les pierres et les fleurs (brume marron).
            groundMat.renderQueue = 1990;

            // AJOUTÉ (2026-10-20, chantier graphismes - normal map + calque de variation macro du sol) - la "Detail
            // Albedo Map" a son PROPRE tiling (_DetailAlbedoMap_ST), indépendant de _BaseMap_ST (contrairement au
            // normal map _BumpMap, qui réutilise directement l'UV de base - rien à faire pour lui). Sans ce correctif,
            // le calque de variation garderait un nombre de répétitions FIXE quel que soit le palier, et chaque tache
            // deviendrait géante sur un sol agrandi (palier Modéré, ratio ×36) - même raisonnement que le correctif de
            // tiling de 2026-10-19 ci-dessus, appliqué au 2e calque de texture.
            if (groundMat.HasProperty("_DetailAlbedoMap"))
            {
                Vector2 detailTiling = groundRenderer.sharedMaterial.GetTextureScale("_DetailAlbedoMap");
                groundMat.SetTextureScale("_DetailAlbedoMap", new Vector2(detailTiling.x * ratioX, detailTiling.y * ratioZ));
            }
        }
    }

    private void SpawnSelectedCharacter()
    {
        if (MetaProgressionManager.Instance == null)
        {
            Debug.LogWarning("GameManager : MetaProgressionManager introuvable, spawn Aether par défaut.");
            SpawnPrefab(_prefabAether);
            return;
        }

        int index = MetaProgressionManager.Instance.GetSelectedCharacterIndex();

        GameObject prefab;
        switch (index)
        {
            case 1: prefab = _prefabKael; break;
            case 2: prefab = _prefabLyra; break;
            default: prefab = _prefabAether; break;
        }

        // AJOUTE (2026-09-20) - skin équipé (onglet Réputation) : son prefab remplace celui d'origine s'il en a un.
        SkinEntry skin = MetaProgressionManager.Instance.GetEquippedSkin(index);
        if (skin != null && skin.playerPrefab != null) prefab = skin.playerPrefab;

        SpawnPrefab(prefab);
    }

    private void SpawnPrefab(GameObject prefab)
    {
        if (prefab == null)
        {
            Debug.LogError("GameManager : prefab personnage non assigné !");
            return;
        }

        Vector3 spawnPos = _playerSpawnPoint != null
            ? _playerSpawnPoint.position
            : Vector3.zero;

        GameObject playerInstance = Instantiate(prefab, spawnPos, Quaternion.identity);

        AssignCinemachineTarget(playerInstance.transform);
    }

    private void AssignCinemachineTarget(Transform playerTransform)
    {
        Cinemachine.CinemachineVirtualCamera vcam =
            FindFirstObjectByType<Cinemachine.CinemachineVirtualCamera>();

        if (vcam == null)
        {
            Debug.LogWarning("GameManager : aucune CinemachineVirtualCamera trouvée.");
            return;
        }

        vcam.Follow = playerTransform;
        vcam.LookAt = playerTransform;
    }

    // AJOUTE - s'abonne/se desabonne proprement a l'evenement statique de GameUI :
    // necessaire car GameManager n'est PAS en DontDestroyOnLoad (une nouvelle
    // instance existe a chaque rechargement de scene) - sans desabonnement dans
    // OnDisable, chaque nouvelle instance s'accumulerait comme abonne
    // supplementaire sur l'evenement statique, jamais nettoye.
    private void OnEnable()
    {
        GameUI.OnEndScreenRevealComplete += HandleEndScreenRevealComplete;
    }

    private void OnDisable()
    {
        GameUI.OnEndScreenRevealComplete -= HandleEndScreenRevealComplete;

        // CORRIGÉ (2026-10-11, retour utilisateur : "je veux le même système qu'avant") - remettait ici la vraie
        // flèche système (Cursor.SetCursor(null,...), visible=true) en quittant la partie ; comme CustomCursor
        // (le gantelet) reste actif dans TOUTES les scènes, ça aurait affiché deux curseurs superposés en revenant
        // au menu. Le curseur système reste maintenant masqué partout, et NeedsCursor=false laisse CustomCursor
        // revenir à son propre comportement par défaut (gantelet affiché, voir CustomCursor.Update).
        NeedsCursor = false;
        CustomCursor.HideSystemCursor();
        _cursorState = -1;
    }

    private void HandleEndScreenRevealComplete()
    {
        _replayShortcutReady = true;
    }

    // AJOUTÉ (2026-09-24) - curseur invisible en pleine partie ; visible dès qu'un panneau doit être cliqué
    // (pause, paramètres, choix de niveau, Game Over, Victoire). Le curseur personnalisé viendra plus tard.
    // Cursor.visible = false ne suffit pas : dans l'éditeur, Échap (touche Pause) remet le curseur système visible et
    // ignore Cursor.visible jusqu'au prochain clic. On remplace donc AUSSI l'image du curseur par un carré 100 %
    // transparent : même si le système le déclare « visible », on ne voit rien, dans tous les cas.
    private int _cursorState = -1;   // 0 = caché, 1 = visible

    // AJOUTÉ (2026-10-11, retour utilisateur : "je veux le même système qu'avant") - lu par CustomCursor pour savoir
    // s'il doit afficher le gantelet (true : pause/paramètres/level-up/Game Over, le curseur doit pouvoir cliquer)
    // ou le masquer (false : pleine partie, comme le faisait l'ancien système avant que le gantelet n'existe).
    public bool NeedsCursor { get; private set; }

    private void ApplyCursor(bool show)
    {
        NeedsCursor = show;
        if (!Application.isFocused) { _cursorState = -1; return; }   // sans focus : flèche Windows (CustomCursor.ShowSystemCursor)

        // CORRIGÉ (2026-10-11, retour utilisateur : "je veux le même système qu'avant") - remettait ici la vraie
        // flèche système (Cursor.SetCursor(null,...)) quand show=true, ce qui aurait affiché la flèche blanche de
        // l'OS PAR-DESSUS le gantelet de CustomCursor (qui gère maintenant seul la visibilité via NeedsCursor
        // ci-dessus). Le curseur système reste désormais TOUJOURS masqué (texture transparente) ; seul show change,
        // lu par CustomCursor pour afficher ou non son image.
        // MODIFIÉ (2026-11-07) - curseur matériel transparent (CustomCursor.HideSystemCursor) au lieu d'un curseur
        // logiciel vide : Windows remplaçait ce dernier par sa flèche au retour d'un Alt+Tab.
        if (_cursorState != 0)
        {
            _cursorState = 0;
            CustomCursor.HideSystemCursor();
        }
        // CORRIGÉ (2026-10-11, retour utilisateur : "dans le menu je peux faire sortir la souris du cadre de
        // 1920x1080p") - lockState repassait à None dès qu'un panneau s'affichait (show=true), désactivant le
        // confinement à la fenêtre pendant justement tous les écrans où la souris doit cliquer (pause, paramètres,
        // level-up, game over) - c'est là que le joueur la fait le plus facilement sortir. Confined reste actif
        // dans tous les cas : la souris peut toujours bouger librement et cliquer DANS la fenêtre, seulement plus
        // en sortir.
        Cursor.lockState = CustomCursor.DesiredLockState;   // libérée par Échap en fenêtré (CustomCursor)
        Cursor.visible = false;
    }

    private void UpdateCursor()
    {
        bool needCursor = _isGameOver || (IsPaused && !_introLockActive)
            || SettingsPage.InGameOpen
            || (LevelUpManager.Instance != null && LevelUpManager.Instance.IsWaitingForChoice);
        ApplyCursor(needCursor);
    }

    // au retour dans la fenêtre / l'éditeur, le système peut avoir rendu son curseur : on force la réapplication
    private void OnApplicationFocus(bool focus)
    {
        if (focus) _cursorState = -1;
    }

    private void Update()
    {
        UpdateCursor();

        // AJOUTÉ (2026-10-13) - verrou de l'annonce de défi : bloque tout, y compris le toggle pause (Échap) et
        // l'incrément du chrono juste en-dessous (_runTimer += ... n'est jamais atteint).
        if (_introLockActive) return;

        // MODIFIE - raccourci de relance instantanee (Entree/Espace), desormais
        // verrouille tant que _replayShortcutReady n'est pas passe a vrai par
        // HandleEndScreenRevealComplete().
        if (_isGameOver)
        {
            if (_replayShortcutReady &&
                (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space)))
            {
                RestartGame();
            }
            // AJOUTÉ (2026-09-24) - Échap (ou la touche Pause rebindée) sur l'écran de Game Over / Victoire = retour au menu
            else if (_replayShortcutReady && (Input.GetKeyDown(KeyCode.Escape) || GameInput.Down(GameAction.Pause)))
            {
                _replayShortcutReady = false; // évite un double chargement
                GoToMainMenu();
            }
            return;
        }

        // la page Paramètres (ouverte depuis le menu pause) garde la touche Pause pour se refermer
        // MODIFIÉ (2026-12-07, retour utilisateur : « pouvoir appuyer sur Échap lors de la partie d'entraînement même si on est dans
        // une phase du tuto ») - en partie d'entraînement, une fenêtre du didacticiel n'empêche plus d'ouvrir le menu pause.
        if (GameInput.Down(GameAction.Pause) && !SettingsPage.InGameOpen && SettingsPage.ClosedFrame != Time.frameCount
            && (!TutorialOverlay.IsShowing || Tutorial.PracticeActive)
            && !QuitConfirm.IsOpen && QuitConfirm.ClosedFrame != Time.frameCount)
        {
            // CORRIGÉ (2026-12-06, audit) - IsChoosing au lieu de IsWaitingForChoice : Échap pendant la courte pause entre deux
            // choix de cartes relançait le jeu (timeScale 1) alors qu'un choix restait en attente (mesuré en jeu). Plus de
            // `return` ici : il sautait aussi la mise à jour du chrono pendant l'animation dorée, qui n'est pas en pause.
            if (LevelUpManager.Instance == null || !LevelUpManager.Instance.IsChoosing)
                TogglePause();
        }
        // AJOUTÉ (2026-10-28, session manette) - B (Rond) = retour dans le menu pause : referme la confirmation
        // d'abandon si elle est ouverte (le menu pause revient, voir AbandonConfirmReturnToPause), sinon reprend la
        // partie. Pas pendant les Paramètres ni la fenêtre Quitter, qui gèrent leur propre B.
        else if ((Tutorial.PracticeActive ? _practiceMenuOpen : IsPaused) && GameInput.PadBackDown()
                 && !SettingsPage.InGameOpen && SettingsPage.ClosedFrame != Time.frameCount
                 && (!TutorialOverlay.IsShowing || Tutorial.PracticeActive)
                 && !QuitConfirm.IsOpen && QuitConfirm.ClosedFrame != Time.frameCount
                 && !(LevelUpManager.Instance != null && LevelUpManager.Instance.IsChoosing))
        {
            if (GameUI.Instance != null && GameUI.Instance.IsAbandonConfirmOpen) GameUI.Instance.ShowAbandonConfirm(false);
            else TogglePause();
        }
        if (IsPaused) return;
        // Choc des titans : les boss sont là dès le début, le chrono (= temps de victoire) doit tourner pendant le combat.
        if (WaveManager.Instance != null && WaveManager.Instance.BossAlive && !GameModes.IsTitans) return;
        _runTimer += Time.deltaTime;

        // AJOUTÉ (2026-10-27, refonte de l'économie) - or de survie, versé à chaque minute pleine du chrono (voir
        // MetaProgressionManager.GoldPerMinute ; le chrono ne tourne pas pendant les combats de boss).
        while (_runTimer >= (_survivalGoldMinutesPaid + 1) * 60f)
        {
            _survivalGoldMinutesPaid++;
            if (MetaProgressionManager.Instance != null) MetaProgressionManager.Instance.AddSurvivalMinuteGold();
        }
    }

    private int _survivalGoldMinutesPaid;

    // AJOUTÉ (2026-12-07) - menu pause de la partie d'entraînement. Le didacticiel met lui-même le jeu en pause (fenêtres à lire) :
    // ouvrir le menu par-dessus mémorise cet état (pause, vitesse du temps) et le referme à l'identique, sans relancer le jeu
    // sous une fenêtre du didacticiel. Pendant que le menu est ouvert, les demandes du didacticiel (SetPausedFlag, SetRunTimeScale)
    // sont mises de côté et appliquées à la fermeture.
    private bool _practiceMenuOpen, _practicePausedBefore;
    private float _practiceScaleBefore = 1f;
    public bool PracticeMenuOpen => _practiceMenuOpen;

    private void OpenPracticeMenu()
    {
        _practiceMenuOpen = true;
        _practicePausedBefore = IsPaused;
        _practiceScaleBefore = Time.timeScale;
        IsPaused = true;
        Time.timeScale = 0f;
        GameUI.Instance.SetHUDVisible(false);
        GameUI.Instance.ShowPausePanel(true);
    }

    private void ClosePracticeMenu()
    {
        _practiceMenuOpen = false;
        IsPaused = _practicePausedBefore;
        Time.timeScale = _practicePausedBefore ? 0f : (_practiceScaleBefore > 0f ? _practiceScaleBefore : 1f);
        GameUI.Instance.SetHUDVisible(true);
        GameUI.Instance.ShowPausePanel(false);
    }

    // Vitesse du temps voulue par le didacticiel : appliquée tout de suite, ou à la fermeture du menu pause s'il est ouvert.
    public void SetRunTimeScale(float scale)
    {
        if (_practiceMenuOpen) _practiceScaleBefore = scale;
        else Time.timeScale = scale;
    }

    public void TogglePause()
    {
        if (Tutorial.PracticeActive)
        {
            if (_practiceMenuOpen) ClosePracticeMenu(); else OpenPracticeMenu();
            return;
        }
        IsPaused = !IsPaused;
        Time.timeScale = IsPaused ? 0f : 1f;
        GameUI.Instance.SetHUDVisible(!IsPaused);
        GameUI.Instance.ShowPausePanel(IsPaused);
    }

    public void ResumePause()
    {
        if (_practiceMenuOpen) { ClosePracticeMenu(); return; }
        IsPaused = false;
        Time.timeScale = 1f;
        GameUI.Instance.SetHUDVisible(true);
        GameUI.Instance.ShowPausePanel(false);
    }

    public void SetPausedFlag(bool paused)
    {
        if (_practiceMenuOpen) { _practicePausedBefore = paused; return; }
        IsPaused = paused;
    }

    public void AbandonRun()
    {
        IsPaused = false;
        Time.timeScale = 1f;

        int levelReached = XPSystem.Instance != null ? XPSystem.Instance.CurrentLevel : 1;

        // CORRIGE (2026-09-17) - abandonner sautait entierement l'evaluation du
        // defi : contrairement a ShowGameOver()/ShowVictory(), cet appel
        // manquait, donc un defi deja "Reussi" dans le HUD en cours de run
        // (ex. "Tuer 500 ennemis") ne rapportait jamais son bonus d'Or si le
        // joueur abandonnait au lieu de mourir/gagner - meme progres reel,
        // recompense perdue sans raison. Meme traitement que les 2 autres fins
        // de run desormais.
        if (ChallengeManager.Instance != null)
            ChallengeManager.Instance.EvaluateAndApplyReward(_killCount, levelReached, _bossKillCount, MetaProgressionManager.Instance.RunGold);

        MetaProgressionManager.Instance.PendingRunAbandoned = true;
        MetaProgressionManager.Instance.SaveRunResults(_runTimer, _killCount, levelReached, _bossKillCount, false);

        // MODIFIE (2026-09-14) - passe par SceneLoader/LoadingScreen (vrai
        // chargement async + retour visuel) au lieu d'un SceneManager.LoadScene
        // brut et synchrone, source de hitch. Voir SceneLoader.cs.
        SceneLoader.LoadScene("MainMenu");
    }

    public void AddKill()
    {
        _killCount++;
        if (GameUI.Instance != null)
            GameUI.Instance.UpdateKillCount(_killCount);

        // AJOUTE - rafraichit la progression des defis bases sur les kills
        // (ex. "Tuer 500 ennemis") en temps reel, pas seulement en fin de run.
        if (ChallengeManager.Instance != null)
            ChallengeManager.Instance.RefreshDisplay();
    }

    public void TriggerGameOver(string deathCause = "horde")
    {
        if (_isGameOver) return;
        _isGameOver = true;
        _deathCause = deathCause;
        // AJOUTÉ (2026-10-18, retour utilisateur : "si on prend un niveau et qu'on meurt [...] il peut encore y
        // avoir le levelup panel") - ferme immédiatement un panneau de level-up resté ouvert/en file à cet instant
        // (ex: WaveManager.OnBossDied/mort du joueur sans garde IsPaused, pendant qu'une rafale de plusieurs
        // niveaux était en cours de choix) - sinon Time.timeScale restait à 0 (posé par le level-up) et l'Invoke
        // ci-dessous, basé sur le temps mis à l'échelle, ne se déclenchait jamais tant que le joueur n'avait pas
        // fini de choisir ses cartes, avec le panneau de level-up visible en même temps que l'écran de fin une fois
        // débloqué.
        if (LevelUpManager.Instance != null)
            LevelUpManager.Instance.CancelForGameEnd();
        OnGameEnded?.Invoke();
        // MODIFIÉ (2026-10-01) - délai réglable (_gameOverDelay) au lieu de 1.5 s en dur.
        Invoke(nameof(ShowGameOver), _gameOverDelay);
    }

    private void ShowGameOver()
    {
        FreezeWorldForEndScreen();
        GameUI.Instance.SetHUDVisible(false);

        // CORRIGE (2026-09-17) - ClearPool existait deja (commentaire d'origine :
        // "requise... pour nettoyer l'ecran a la victoire") mais n'etait jamais
        // appelee nulle part - les projectiles ennemis continuaient de voler a
        // l'ecran derriere le panneau de fin. Meme correctif sur les 2 ecrans de
        // fin (Victoire ET Game Over, le probleme visuel est identique).
        if (ObjectPool.Instance != null)
        {
            ObjectPool.Instance.ClearPool("EnemyProjectile");
            ObjectPool.Instance.ClearPool("Projectile");
        }

        int levelReached = XPSystem.Instance != null ? XPSystem.Instance.CurrentLevel : 1;

        // MODIFIE - baseGold capture AVANT le bonus de defi, totalGold APRES -
        // les deux sont necessaires pour l'animation en 2 temps (compte jusqu'a
        // baseGold, puis si defi reussi, reprend jusqu'a totalGold).
        int baseGold = MetaProgressionManager.Instance.RunGold;

        bool challengeCompleted = false;
        int challengeRewardGold = 0;

        if (ChallengeManager.Instance != null)
        {
            ChallengeManager.Instance.EvaluateAndApplyReward(_killCount, levelReached, _bossKillCount, baseGold);
            challengeCompleted = ChallengeManager.Instance.IsCompleted;
            challengeRewardGold = ChallengeManager.Instance.GetCurrentRewardGold();
        }

        int totalGold = MetaProgressionManager.Instance.RunGold;

        MetaProgressionManager.Instance.SaveRunResults(_runTimer, _killCount, levelReached, _bossKillCount, false);
        int eclatsEarned = MetaProgressionManager.Instance.LastRunEclatsEarned;

        // MODIFIE - ajout de levelReached, meme ordre de parametres que ShowVictory
        // desormais que GameUI.ShowGameOver() affiche aussi le niveau atteint.
        GameUI.Instance.ShowGameOver(_runTimer, _killCount, baseGold, totalGold, levelReached, eclatsEarned, challengeCompleted, challengeRewardGold, _deathCause, _bossKillCount);
    }

    // AJOUTÉ (2026-10-26, retour utilisateur : "quand le game over panel arrive, les animations jouées sont les même
    // qu'avant, ce qui veut dire que les ennemis/boss sont toujours en train de fraper le corps du joueur, et aussi les
    // projectiles bougent encore") - le monde se fige à l'apparition de l'écran de fin (Défaite comme Victoire) :
    // ennemis, animations, projectiles, particules. Les écrans de fin n'utilisent que le temps réel (comptage de l'Or,
    // fondus), et RestartGame / GoToMainMenu remettent Time.timeScale à 1.
    private void FreezeWorldForEndScreen()
    {
        Time.timeScale = 0f;
    }

    public void RestartGame()
    {
        Time.timeScale = 1f;
        SceneLoader.LoadScene("Game");
    }

    public void GoToMainMenu()
    {
        Time.timeScale = 1f;
        SceneLoader.LoadScene("MainMenu");
    }

    public void TriggerVictory()
    {
        if (_isGameOver) return;
        _isGameOver = true;
        // AJOUTÉ (2026-10-18) - voir le commentaire identique dans TriggerGameOver() : ferme immédiatement un
        // panneau de level-up resté ouvert/en file (WaveManager.OnBossDied() n'a aucune garde IsPaused).
        if (LevelUpManager.Instance != null)
            LevelUpManager.Instance.CancelForGameEnd();
        OnGameEnded?.Invoke();
        // MODIFIÉ (2026-10-01) - délai réglable (_victoryDelay) au lieu de 2 s en dur.
        Invoke(nameof(ShowVictory), _victoryDelay);
    }

    private void ShowVictory()
    {
        FreezeWorldForEndScreen();
        GameUI.Instance.SetHUDVisible(false);

        if (ObjectPool.Instance != null)
        {
            ObjectPool.Instance.ClearPool("EnemyProjectile");
            ObjectPool.Instance.ClearPool("Projectile");
        }

        int levelReached = XPSystem.Instance != null ? XPSystem.Instance.CurrentLevel : 1;

        // AJOUTÉ (2026-10-27, refonte de l'économie) - prime de victoire, comptée dans l'or de la partie AVANT le défi.
        MetaProgressionManager.Instance.AddVictoryGold();

        // MODIFIE - meme logique que ShowGameOver() : baseGold/totalGold separes
        // pour l'animation en 2 temps.
        int baseGold = MetaProgressionManager.Instance.RunGold;

        bool challengeCompleted = false;
        int challengeRewardGold = 0;

        if (ChallengeManager.Instance != null)
        {
            ChallengeManager.Instance.EvaluateAndApplyReward(_killCount, levelReached, _bossKillCount, baseGold);
            challengeCompleted = ChallengeManager.Instance.IsCompleted;
            challengeRewardGold = ChallengeManager.Instance.GetCurrentRewardGold();
        }

        int totalGold = MetaProgressionManager.Instance.RunGold;

        MetaProgressionManager.Instance.SaveRunResults(_runTimer, _killCount, levelReached, _bossKillCount, true);
        int eclatsEarned = MetaProgressionManager.Instance.LastRunEclatsEarned;

        GameUI.Instance.ShowVictory(
            _runTimer,
            _killCount,
            baseGold,
            totalGold,
            levelReached,
            eclatsEarned,
            challengeCompleted,
            challengeRewardGold
        );
    }
}