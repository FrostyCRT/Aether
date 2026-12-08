using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// REFAIT (2026-11-16, retour utilisateur : « la partie lancée avec le didacticiel doit être une partie de test, qui ne compte pas
// vraiment, donc tout doit être guidé ») - PARTIE D'ENTRAÎNEMENT SCÉNARISÉE. Créée à l'entrée dans la scène Game quand le menu l'a
// demandée (Tutorial.RequestPractice) ; il n'y a PAS de vraies vagues : le spawner est coupé et chaque ennemi est placé par le
// scénario, dans cet ordre :
//   1. déplacement  2. visite du HUD (chaque élément n'apparaît qu'à son étape)  3. un loup arrive d'un côté (tir automatique)
//   4. gemmes d'expérience (flèches)  5. loups un par un jusqu'au niveau suivant (jusqu'à ce que l'XP suffise)
//   6. choix des cartes  7. un gobelin immobile : au tir, ralenti + voile + « dash » (invincibilité, absorption, Nova, Cristal)
//   8. gobelins en temps réel jusqu'à ce que le Cristal soit plein  9. ~15 ennemis autour du joueur : ralenti + voile + « Ultime »
//   10. fin : fondu et retour au menu.
// La partie ne compte pas : la sauvegarde est figée pendant l'entraînement (SaveSystem.SuppressWrites) et restaurée à la sortie, le
// joueur ne peut pas mourir, l'Ultime est verrouillé jusqu'à son étape. Aux étapes « Dash » et « Ultime », l'écran est figé (ennemis et projectiles
// à l'arrêt, EnemyBase.TutorialFreeze) mais le joueur reste libre de ses mouvements ; armes retirées dès l'étape du dash.
public class GameTutorial : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Register()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != "Game") return;
        if (!Tutorial.ConsumePractice()) return;   // seulement la partie d'entraînement
        new GameObject("GameTutorial").AddComponent<GameTutorial>();
    }

    private const float SlowScale = 0.08f;       // ralenti « abusé »
    private const float FreezeAfter = 4f;        // secondes réelles sans action avant de figer
    private const string WolfTag = "Enemy";
    private const string GoblinTag = "EnemyShooter";
    private const float WolfXpScale = 2.5f;       // XP d'un loup d'entraînement : x2,5 (4 loups suffisent pour le 1er niveau)

    private GameManager _gm;
    private GameObject _player;
    private PlayerController _pc;
    private CrystalSystem _crystal;
    private XPSystem _xp;
    private TutorialPointer _pointer;
    private Func<List<Vector3>> _pointerSource;
    private readonly List<Vector3> _pointerBuf = new List<Vector3>();

    private bool _suppressed;
    private bool _pausedByUs;
    private float _prevTimeScale = 1f;
    private bool _ended;
    private bool _wasSuppressed;
    private string _saveSnapshot;
    private bool _prevNeverDie;

    // ---- cycle de vie -----------------------------------------------------------------------------------------------------
    private void Start()
    {
        _pointer = TutorialPointer.Create();
        StartCoroutine(Script());
    }

    private void Update()
    {
        HideHud();
        // Menu pause ouvert par le joueur (pas par nous, ni par le choix de carte) : flèches et fenêtre du didacticiel s'effacent.
        // MODIFIÉ (2026-12-07) - le menu s'ouvre aussi par-dessus une fenêtre du didacticiel : état tenu par GameManager.
        bool pauseMenu = _gm != null && _gm.PracticeMenuOpen;
        if (pauseMenu != _suppressed)
        {
            _suppressed = pauseMenu;
            if (TutorialOverlay.IsShowing) TutorialOverlay.Get().SetSuppressed(pauseMenu);
        }
        // une fenêtre présentée pendant que le menu est ouvert reste cachée elle aussi
        else if (pauseMenu && TutorialOverlay.IsShowing) TutorialOverlay.Get().SetSuppressed(true);
        if (_pointer == null) return;
        if (_pointerSource != null && !pauseMenu) _pointer.Show(_pointerSource());
        else _pointer.Hide();
    }

    private void OnDestroy()
    {
        if (_pointer != null) Destroy(_pointer.gameObject);
        EnemyShooter.TutorialHoldRange = 0f;   // entraînement quitté pendant l'étape Dash
        RevealHud(null);
        ReleasePause();
        if (TutorialOverlay.IsShowing) TutorialOverlay.Get().Dismiss();
        HealthSystem.DebugNeverDie = _prevNeverDie;
        Tutorial.PracticeActive = false;
        EnemyBase.TutorialFreeze = false;
        WeaponBase.AutoFireDisabled = false;
        LevelUpManager.TutorialPool = null;
        LevelUpManager.TutorialNoApply = null;
        if (_pc != null) { _pc.DashFilter = null; _pc.MovementLocked = false; _pc.DashLocked = false; }
        RestoreSave();
    }

    // ---- sauvegarde figée pendant l'entraînement --------------------------------------------------------------------------
    private void FreezeSave()
    {
        MetaProgressionManager meta = MetaProgressionManager.Instance;
        _wasSuppressed = SaveSystem.SuppressWrites;
        if (meta != null && meta.Data != null) _saveSnapshot = JsonUtility.ToJson(meta.Data);
        SaveSystem.SuppressWrites = true;
    }

    private void RestoreSave()
    {
        if (_saveSnapshot == null) return;
        MetaProgressionManager meta = MetaProgressionManager.Instance;
        if (meta != null && meta.Data != null)
            JsonUtility.FromJsonOverwrite(_saveSnapshot, meta.Data);
        _saveSnapshot = null;
        SaveSystem.SuppressWrites = _wasSuppressed;
        if (meta != null && meta.Data != null && !_wasSuppressed) SaveSystem.Save(meta.Data);
        Tutorial.FinishPractice();
    }

    // ---- fin -------------------------------------------------------------------------------------------------------------
    private void EndPractice()
    {
        if (_ended) return;
        _ended = true;
        StopAllCoroutines();
        _pointerSource = null;
        if (TutorialOverlay.IsShowing) TutorialOverlay.Get().Dismiss();
        ReleasePause();
        Time.timeScale = 1f;
        if (_crystal != null) _crystal.UltimateLocked = false;
        if (_gm != null) _gm.GoToMainMenu();   // fondu noir, puis le menu (la sauvegarde est restaurée à la destruction de la scène)
    }

    private void SkipPractice()
    {
        EndPractice();
    }

    // ---- scénario ----------------------------------------------------------------------------------------------------------
    private IEnumerator Script()
    {
        while ((_gm = GameManager.Instance) == null) yield return null;
        if (TutorialOverlay.IsShowing) TutorialOverlay.Get().Dismiss();   // reste éventuel d'une fenêtre du menu
        while ((_player = GameObject.FindWithTag("Player")) == null) yield return null;
        _pc = _player.GetComponent<PlayerController>();
        _crystal = _player.GetComponent<CrystalSystem>();
        while ((_xp = XPSystem.Instance) == null) yield return null;
        // l'annonce du défi gèle le jeu au départ : on attend la reprise
        while (Time.timeScale <= 0f || _gm.IsPaused) yield return null;

        Setup();
        yield return new WaitForSeconds(0.8f);

        // 1. déplacement ----------------------------------------------------------------------------------------------------
        yield return Modal(new TutorialStep
        {
            Title = () => Loc.T("DÉPLACEMENT"),
            Body = () => Loc.F("Déplacez-vous avec {0}.", Tutorial.MoveKeys()),
        });
        // CORRIGÉ (2026-11-22, retour utilisateur : « des fois ça paraît très long alors même que je fais des mouvements ») -
        // on comptait la distance À VOL D'OISEAU depuis le départ (6 m) : un aller-retour ou un petit cercle ne la faisait
        // presque pas avancer. On compte maintenant le chemin parcouru, quel que soit le sens : ~1,4 s de marche, toujours.
        Vector3 last = _player.transform.position;
        float walked = 0f;
        while (walked < 7f)
        {
            Vector3 p = _player.transform.position;
            walked += Flat(p, last);
            last = p;
            yield return null;
        }
        yield return new WaitForSeconds(0.4f);

        // 2. visite du HUD ----------------------------------------------------------------------------------------------------
        yield return HudStep("Health", "VIE", "Votre santé. Si elle tombe à 0, la partie est terminée.");
        yield return HudStep("XpGroup", "EXPÉRIENCE", "Ramassez les gemmes laissées par les monstres pour monter de niveau.");
        yield return HudStep("ActionCluster", "ACTIONS", null);
        yield return new WaitForSeconds(0.5f);

        // 3. le premier loup ------------------------------------------------------------------------------------------------
        // le tir automatique est expliqué avec le premier loup ; (2026-11-22, retour utilisateur) il ne démarre qu'une seconde
        // après l'apparition du loup : le joueur le voit arriver avant que le héros ne tire
        EnemyBase wolf = SpawnWolf(Side(1f), 13f, 0.7f, 0.55f);
        float fireAt = Time.time + 1f;
        if (wolf == null) WeaponBase.AutoFireDisabled = false;
        if (wolf != null)
        {
            _pointerSource = () => Single(wolf != null && wolf.gameObject.activeInHierarchy ? wolf.transform.position + Vector3.up * 1.2f : (Vector3?)null);
            while (wolf != null && wolf.gameObject.activeInHierarchy && Flat(wolf.transform.position, _player.transform.position) > 10.5f)
            {
                if (Time.time >= fireAt) WeaponBase.AutoFireDisabled = false;
                yield return null;
            }
            while (Time.time < fireAt && wolf != null && wolf.gameObject.activeInHierarchy) yield return null;
            WeaponBase.AutoFireDisabled = false;
            _pointerSource = null;
            if (wolf != null && wolf.gameObject.activeInHierarchy)
                yield return Modal(new TutorialStep
                {
                    Title = () => Loc.T("TIR AUTOMATIQUE"),
                    Body = () => Loc.T("Un ennemi approche. Votre héros vise et tire automatiquement : concentrez-vous sur vos déplacements pour garder vos distances."),
                });
            while (wolf != null && wolf.gameObject.activeInHierarchy) yield return null;
        }

        // 4. première gemme -----------------------------------------------------------------------------------------------
        yield return new WaitForSeconds(0.5f);
        if (XPGemField.Count > 0)
        {
            yield return Modal(new TutorialStep
            {
                Title = () => Loc.T("EXPÉRIENCE"),
                Body = () => Loc.T("L'ennemi vaincu laisse des gemmes d'expérience. Passez dessus pour les ramasser."),
            });
            _pointerSource = GemArrows;
            while (XPGemField.Count > 0 && !LevelUpPending()) yield return null;
            _pointerSource = null;
        }

        // 5. loups, un par un, jusqu'au niveau suivant ---------------------------------------------------------------------------
        // Nombre de loups calculé : XP manquante / XP d'un loup (+ une marge : le reste d'XP d'une gerbe de gemmes est inférieur à 10).
        int level = _xp.CurrentLevel;
        float wolfXp = wolf != null ? Mathf.Max(1f, wolf.XpReward) : 10f;
        int planned = Mathf.CeilToInt((_xp.XPToNextLevel - _xp.CurrentXP) / wolfXp) + 1;
        int spawned = 0;
        float sideSign = -1f;
        ShowHint("EXPÉRIENCE", "Éliminez les ennemis et ramassez leurs gemmes jusqu'à remplir la barre d'expérience.", TutorialStep.Place.Top);
        while (_xp.CurrentLevel == level && !LevelUpPending())
        {
            bool anyAlive = AliveCount(WolfTag) > 0;
            bool gemsOnGround = XPGemField.Count > 0;
            _pointerSource = gemsOnGround ? (Func<List<Vector3>>)GemArrows : null;
            // une génération seulement quand tout est ramassé (générations lentes)
            if (!anyAlive && !gemsOnGround && spawned < planned + 2)   // planned = loups nécessaires (calculé) ; +2 seulement si un reste d'XP de gemme manque
            {
                yield return new WaitForSeconds(1.3f);
                if (_xp.CurrentLevel != level || LevelUpPending()) break;
                SpawnWolf(Side(sideSign), 12f, 0.7f, 0.6f);
                sideSign = -sideSign;
                spawned++;
            }
            yield return null;
        }
        _pointerSource = null;
        HideHint();

        // 6. choix des cartes ----------------------------------------------------------------------------------------------------
        while (!(LevelUpManager.Instance != null && LevelUpManager.Instance.IsWaitingForChoice)) yield return null;
        yield return LevelUpPill();
        while (LevelUpManager.Instance != null && LevelUpManager.Instance.IsChoosing) yield return null;
        yield return new WaitForSeconds(1.2f);

        DisableWeapons();   // plus de tir ni d'armes jusqu'à la fin : le but n'est plus de tirer
        // 7. le gobelin immobile : le dash ------------------------------------------------------------------------------------------
        // REFAIT (2026-12-05, retour utilisateur après test : « le joueur ne peut pas bouger, quand le projectile est à portée
        // il peut juste s'orienter et dash, le dash se déclenche uniquement s'il maintient bien la touche pour aller sur la
        // droite […] la nova doit être à la limite de toucher le gobelin pour montrer que ça fait des dégâts ») - plus de
        // repère à rejoindre : héros cloué sur place, gobelin à droite, placé pour que la Nova l'atteigne tout juste.
        // MODIFIÉ (2026-12-05, retour utilisateur : « l'ennemi est trop proche, mets-le plus loin sur la droite, laisse le
        // temps au projectile d'avancer vers le joueur ») - gobelin loin à droite, autorisé à tirer de là (TutorialHoldRange).
        // MODIFIÉ (2026-12-05, retour utilisateur : « un peu trop loin, trouve un entre-deux, un seul projectile, projectile
        // figé à la portée max du dash pour pouvoir toucher l'ennemi avec la Nova ») - le gobelin tire UNE fois depuis
        // DashGoblinDistance et reste sur place ; le projectile se fige à portée de dash. (Essai du même jour : gobelin qui
        // s'avance pour que la Nova le touche - abandonné après test, retour utilisateur : « pas grave si la Nova ne le touche
        // pas, ne le fais pas avancer ».)
        EnemyShooter.TutorialHoldRange = DashGoblinDistance + 1f;
        EnemyBase goblin = SpawnGoblin(Side(1f), DashGoblinDistance, true);
        EnemyShooter shooter = goblin as EnemyShooter;
        if (_pc != null) { _pc.WalkAnchor = _player.transform.position; _pc.WalkRadius = 0.01f; _pc.DashLocked = true; }   // sur place, peut s'orienter
        bool absorbed = false;
        int chargesBefore = TotalCharges();
        while (!absorbed)
        {
            if (shooter != null) shooter.TutorialHoldFire = false;
            EnemyProjectile shot = null;
            while (shot == null)
            {
                if (shooter != null && !shooter.TutorialHoldFire && AnyEnemyProjectile())
                    shooter.TutorialHoldFire = true;   // un seul tir
                shot = IncomingProjectile(DashShotRange);
                yield return null;
            }
            EnemyProjectile tracked = shot;
            if (_pc != null)
            {
                _pc.DashLocked = false;
                _pc.ResetDashCooldown();
                // le dash ne part que si la direction est TENUE vers le projectile (à ~35°) : pas de dash sur l'orientation seule
                _pc.DashFilter = dir =>
                {
                    if (tracked == null || !tracked.gameObject.activeInHierarchy) return false;
                    Vector2 m = GameInput.Move();
                    if (m.sqrMagnitude < 0.25f) return false;
                    return Vector3.Angle(new Vector3(m.x, 0f, m.y), Flatten(tracked.transform.position - _player.transform.position)) <= 35f;
                };
            }
            _pointerSource = () => Single(tracked != null && tracked.gameObject.activeInHierarchy ? tracked.transform.position : (Vector3?)null);
            yield return SlowPrompt(new TutorialStep
            {
                Title = () => Loc.T("DASH"),
                Body = () => Loc.F("Maintenez la direction vers le projectile, puis effectuez un dash à travers lui ({0}). Le dash vous rend invincible : le projectile est absorbé, déclenche une Nova qui blesse les ennemis proches et charge le Cristal d'ultime.", Tutorial.Keys(GameAction.Dash)),
            }, SlowScale, () => TotalCharges() > chargesBefore, () => tracked == null || !tracked.gameObject.activeInHierarchy);
            _pointerSource = null;
            if (_pc != null) { _pc.DashFilter = null; _pc.DashLocked = true; }
            absorbed = TotalCharges() > chargesBefore;
        }
        if (_pc != null) _pc.DashLocked = false;
        if (_pc != null) _pc.WalkAnchor = null;
        EnemyShooter.TutorialHoldRange = 0f;
        // CORRIGÉ (2026-12-05, retour utilisateur : « après son premier tir, il en lance un deuxième ») - le gobelin restait
        // autorisé à tirer après l'absorption : le héros, libéré et rapproché par son dash, le remettait à portée de tir.
        // Il ne tire plus jusqu'à sa disparition (verrou remis à zéro à sa sortie du pool, EnemyShooter.OnEnable).
        yield return new WaitForSeconds(0.6f);
        yield return Modal(new TutorialStep
        {
            Title = () => Loc.T("DASH OFFENSIF"),
            Body = () => Loc.T("Le dash n'est pas qu'un déplacement : c'est aussi une attaque. Absorber un projectile inflige des dégâts avec la Nova et charge l'ultime, mais un dash mal chronométré vous laisse exposé."),
        });
        ClearEnemies(GoblinTag);
        ClearProjectiles();

        // 8. plusieurs gobelins, en temps réel, jusqu'à ce que le Cristal soit plein ----------------------------------------------
        ShowHint("ABSORPTION", "Absorbez les projectiles des gobelins avec le dash pour remplir le Cristal d'ultime.", TutorialStep.Place.Top);
        float nextGoblin = 0f;
        while (_crystal != null && _crystal.StoredUlts < 1)
        {
            if (AliveCount(GoblinTag) < 3 && Time.time >= nextGoblin)
            {
                SpawnGoblin(NotAboveDir(), 8f, false);   // jamais par le haut : la fenêtre du didacticiel y masque l'écran
                nextGoblin = Time.time + 1.2f;
            }
            yield return null;
        }
        HideHint();
        yield return new WaitForSeconds(0.4f);
        ClearEnemies(GoblinTag);
        ClearProjectiles();

        // 9. une quinzaine d'ennemis autour du joueur : l'Ultime ---------------------------------------------------------------------------
        float ringStart = Time.time;
        const int RingSize = 70;   // énormément d'ennemis : la horde doit être dense
        if (_pc != null) { _pc.MovementLocked = true; _pc.DashLocked = true; }   // le joueur reste sur place pendant l'ultime
        // tous les loups apparaissent dans la MÊME frame, juste hors portée de l'ultime (10) : ils arrivent ensemble
        for (int ring = 0; ring < RingSize; ring++)
        {
            float a = ring * 2.399963f;   // angle d'or : répartition homogène
            SpawnWolf(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), 11f + (ring % 4) * 1.1f, 0.8f, 1.1f, 0.2f);
        }
        yield return null;
        while (true)
        {
            // le temps se fige quand TOUS les loups sont dans la portée de l'ultime (10)
            if (FarthestEnemy(WolfTag) <= 9.5f && AliveCount(WolfTag) >= 40) break;
            if (Time.time - ringStart > 12f) break;   // garde-fou
            yield return null;
        }
        SpawnGemRing(6, 4.5f);
        _crystal.UltimateLocked = false;
        yield return SlowPrompt(new TutorialStep
        {
            Title = () => Loc.T("ULTIME"),
            Body = () => Loc.F("Le Cristal est chargé : {0} déclenche l'Ultime. Il blesse tous les ennemis, les ralentit et attire toutes les gemmes au sol.", Tutorial.Keys(GameAction.Ultimate)),
        }, 0.06f, () => _crystal == null || _crystal.StoredUlts < 1, null);

        // 10. fin ---------------------------------------------------------------------------------------------------------------------
        yield return new WaitForSeconds(3.2f);
        HideAllHud();   // dernière étape faite : le HUD disparaît
        // fenêtre de fin : plus de déplacement, de dash ni d'ultime, seule la souris sert (bouton Terminer)
        if (_pc != null) { _pc.MovementLocked = true; _pc.DashLocked = true; }
        if (_crystal != null) _crystal.UltimateLocked = true;
        yield return Modal(new TutorialStep
        {
            Title = () => Loc.T("ENTRAÎNEMENT TERMINÉ"),
            Body = () => Loc.T("Vous connaissez l'essentiel. Les vraies parties vous attendent."),
            NextLabel = () => Loc.T("Terminer"),
            ShowSkip = false,
            Position = TutorialStep.Place.Center,
        });
        EndPractice();
    }

    // Retire les armes du joueur (tir de base compris) : composants « Weapon* » coupés.
    private void DisableWeapons()
    {
        WeaponBase.AutoFireDisabled = true;
        foreach (MonoBehaviour m in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
        {
            if (m == null || !m.GetType().Name.StartsWith("Weapon")) continue;
            if (m.gameObject == _player) m.enabled = false;
            else m.gameObject.SetActive(false);
        }
    }

    // ---- mise en place ------------------------------------------------------------------------------------------------------
    // CORRIGÉ (2026-12-06, retour utilisateur) - la carte de sort du tirage était toujours la Boule de feu, réservée à Aether :
    // avec Kael ou Lyra, le choix n'avait que 2 cartes. On propose le sort exclusif du héros joué (même règle que
    // LevelUpManager.FindCharacterExclusiveUnlock).
    private UpgradeType ExclusiveSpell()
    {
        CharacterIdentity identity = _player != null ? _player.GetComponent<CharacterIdentity>() : null;
        if (identity != null && identity.Type == CharacterType.Kael) return UpgradeType.AuraUpgrade;
        if (identity != null && identity.Type == CharacterType.Lyra) return UpgradeType.Knives;
        return UpgradeType.Fireball;
    }

    private void Setup()
    {
        FreezeSave();
        _prevNeverDie = HealthSystem.DebugNeverDie;
        HealthSystem.DebugNeverDie = true;   // partie de test : on ne meurt pas
        if (_crystal != null) _crystal.UltimateLocked = true;
        if (_pc != null) _pc.DashLocked = true;   // le dash n'est débloqué qu'à son étape
        WeaponBase.AutoFireDisabled = true;       // pas de tir pendant les étapes de déplacement
        LevelUpManager.TutorialPool = new[] { ExclusiveSpell(), UpgradeType.Damage, UpgradeType.Heal };
        LevelUpManager.TutorialNoApply = new[] { ExclusiveSpell() };   // (2026-12-06, retour utilisateur) le sort choisi ne s'active pas
        EnemySpawner spawner = FindFirstObjectByType<EnemySpawner>();
        if (spawner != null) spawner.gameObject.SetActive(false);   // aucune vague : tout est placé par le scénario
        if (WaveManager.Instance != null) WaveManager.Instance.enabled = false;
        foreach (EnemyBase e in FindObjectsByType<EnemyBase>(FindObjectsSortMode.None))
            if (e != null && e.gameObject.activeInHierarchy && ObjectPool.Instance != null) ObjectPool.Instance.ReturnToPool(e.PoolTag, e.gameObject);
        HideHud();
    }

    // ---- fenêtres ----------------------------------------------------------------------------------------------------------------
    private bool _modalDone;

    // Fenêtre qui se lit : voile noir, jeu à l'arrêt, « Compris » pour continuer.
    private IEnumerator Modal(TutorialStep s, bool pause = true)
    {
        _modalDone = false;
        if (s.NextLabel == null) s.NextLabel = () => Loc.T("Compris");
        s.ShowSkip = false;   // plus de « Passer l'entraînement » (2026-11-18) : la souris n'est pas disponible, et le joueur sait ce qu'il fait
        s.SkipConfirm = false;
        s.Width = 780f;
        if (s.Position == TutorialStep.Place.Auto) s.Position = TutorialStep.Place.TopRight;
        if (pause) SetPause(true);
        TutorialOverlay.Get().Present(s, 0, 1, () => _modalDone = true, SkipPractice);
        while (!_modalDone) yield return null;
        TutorialOverlay.Get().Dismiss();
        if (pause) ReleasePause();
    }

    // Étape du HUD : l'élément n'apparaît qu'ici, entouré d'un cadre.
    private IEnumerator HudStep(string group, string title, string body)
    {
        TutorialStep s = new TutorialStep
        {
            Title = () => Loc.T(title),
            Body = body != null ? (Func<string>)(() => Loc.T(body)) : (() => Loc.F("Dash ({0}) et Ultime ({1}).", Tutorial.Keys(GameAction.Dash), Tutorial.Keys(GameAction.Ultimate))),
            Target = () => Hud(group),
            Tight = true,
            OnEnter = () => RevealHud(group),
            NextLabel = () => Loc.T("Suivant"),
        };
        yield return Modal(s);
    }

    // Conseil qui laisse jouer (sans voile) ; reste affiché jusqu'à HideHint.
    private bool _hintShown;
    private void ShowHint(string title, string body, TutorialStep.Place place)
    {
        TutorialStep s = new TutorialStep
        {
            Title = () => Loc.T(title),
            Body = () => Loc.T(body),
            Dim = false,
            BlockInput = false,
            RequireAction = true,
            ShowSkip = false,   // (2026-11-18) pas de bouton « passer » en partie d'entraînement
            SkipConfirm = false,
            Position = TutorialStep.Place.TopRight,
            Width = 720f,
            Compact = true,
        };
        _hintShown = true;
        TutorialOverlay.Get().Present(s, 0, 1, HideHint, SkipPractice);
    }

    private void HideHint()
    {
        if (!_hintShown) return;
        _hintShown = false;
        TutorialOverlay.Get().Dismiss();
    }

    // Choix de carte : la fenêtre se place en bas (les cartes occupent le haut et le milieu), sans voile.
    private IEnumerator LevelUpPill()
    {
        TutorialStep s = new TutorialStep
        {
            Title = () => "",   // le titre de l'écran (« Niveau supérieur ! ») suffit : une seule ligne, tout en bas, les cartes restent entières
            Body = () => Loc.T("Choisissez une carte : un nouveau sort, l'amélioration d'un sort, ou un bonus comme des dégâts, de la cadence ou du soin."),
            Dim = false,
            BlockInput = false,
            RequireAction = true,
            ShowSkip = false,
            Position = TutorialStep.Place.Bottom,
            Width = 1100f,
            Compact = true,
            DoneWhen = () => LevelUpManager.Instance == null || !LevelUpManager.Instance.IsWaitingForChoice,
        };
        bool done = false;
        TutorialOverlay.Get().Present(s, 0, 1, () => done = true, SkipPractice);
        while (!done) yield return null;
        TutorialOverlay.Get().Dismiss();
    }

    // Ralenti : voile léger, le temps coule à `scale` tant que le joueur agit, se fige sinon. Finit quand success() ou failed() est vrai.
    private IEnumerator SlowPrompt(TutorialStep s, float scale, Func<bool> success, Func<bool> failed)
    {
        bool done = false;
        s.Dim = true;
        s.DimAlpha = 0.7f;   // voile sombre : il faut lire ; l'action reste visible au travers
        s.BlockInput = false;
        s.RequireAction = true;
        s.ShowSkip = false;   // (2026-11-18) pas de bouton « passer » en partie d'entraînement
        s.SkipConfirm = false;
        s.Position = TutorialStep.Place.TopRight;
        s.Width = 820f;
        s.Compact = true;
        s.DoneWhen = () => success() || (failed != null && failed());
        TutorialOverlay.Get().Present(s, 0, 1, () => done = true, SkipPractice);
        // Écran figé : ennemis et projectiles s'arrêtent, mais le joueur reste libre de se déplacer (s'orienter) et d'agir.
        EnemyBase.TutorialFreeze = true;
        while (!done) yield return null;
        EnemyBase.TutorialFreeze = false;
        TutorialOverlay.Get().Dismiss();
    }

    // Étape Dash : le projectile est « à portée » quand le dash (2,25 m) peut l'atteindre.
    private const float DashShotRange = 2.4f;
    // Gobelin à droite (2026-12-05) : il tire de là (le projectile met le temps d'arriver, héros cloué sur place).
    private const float DashGoblinDistance = 10f;

    private static bool AnyEnemyProjectile()
    {
        foreach (EnemyProjectile p in FindObjectsByType<EnemyProjectile>(FindObjectsSortMode.None))
            if (p != null && p.gameObject.activeInHierarchy) return true;
        return false;
    }

    // ---- pause (visite, fenêtres) -----------------------------------------------------------------------------------------
    private void SetPause(bool pause)
    {
        if (pause && !_pausedByUs)
        {
            _pausedByUs = true;
            _prevTimeScale = Time.timeScale;
            _gm.SetPausedFlag(true);
            _gm.SetRunTimeScale(0f);
        }
        else if (!pause) ReleasePause();
    }

    private void ReleasePause()
    {
        if (!_pausedByUs) return;
        _pausedByUs = false;
        if (_gm != null) _gm.SetPausedFlag(false);
        if (_gm != null && !_gm.IsGameOver) _gm.SetRunTimeScale(_prevTimeScale > 0f ? _prevTimeScale : 1f);
    }

    // ---- ennemis, gemmes, projectiles --------------------------------------------------------------------------------------------
    private Vector3 Right()
    {
        Camera cam = Camera.main;
        Vector3 r = cam != null ? cam.transform.right : Vector3.right;
        r.y = 0f;
        return r.sqrMagnitude > 0.01f ? r.normalized : Vector3.right;
    }

    private Vector3 Side(float sign) => Right() * sign;

    // Direction aléatoire sur les côtés ou vers le bas de l'écran (pas vers le haut, où se trouve la fenêtre du didacticiel).
    private Vector3 NotAboveDir()
    {
        Camera cam = Camera.main;
        Vector3 up = cam != null ? cam.transform.up : Vector3.forward;
        up.y = 0f;
        up = up.sqrMagnitude > 0.01f ? up.normalized : Vector3.forward;
        for (int i = 0; i < 20; i++)
        {
            Vector3 d = RandomDir();
            if (Vector3.Dot(d, up) < 0.2f) return d;
        }
        return -up;
    }

    private static Vector3 RandomDir()
    {
        float a = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
        return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
    }

    private Vector3 Ground(Vector3 dir, float distance)
    {
        Vector3 p = _player.transform.position + dir.normalized * distance;
        p.y = 0f;
        return MapBoundaryUtils.ClampToZone(p);
    }

    private static Vector3 Flatten(Vector3 v) { v.y = 0f; return v; }

    private static float Flat(Vector3 a, Vector3 b) { float dx = a.x - b.x, dz = a.z - b.z; return Mathf.Sqrt(dx * dx + dz * dz); }

    private EnemyBase SpawnWolf(Vector3 dir, float distance, float healthScale, float speedScale, float xpScale = WolfXpScale)
    {
        return SpawnEnemy(WolfTag, dir, distance, healthScale, speedScale, xpScale);
    }

    private EnemyBase SpawnEnemy(string tag, Vector3 dir, float distance, float healthScale, float speedScale, float xpScale = 1f)
    {
        if (ObjectPool.Instance == null || _player == null) return null;
        GameObject go = ObjectPool.Instance.Get(tag, Ground(dir, distance), Quaternion.identity, healthScale, 0f);
        if (go == null) return null;
        go.TryGetComponent(out EnemyBase e);
        if (e == null) return null;
        e.SetXpHealthMultiplier(xpScale);
        e.SetSpeedMultiplier(speedScale);
        return e;
    }

    // Gobelin : immobile et indestructible pour l'explication (il reste à sa place et tire), sinon un vrai gobelin.
    private EnemyBase SpawnGoblin(Vector3 dir, float distance, bool still)
    {
        EnemyBase e = SpawnEnemy(GoblinTag, dir, distance, still ? 5000f : 1f, still ? 0f : 1f);
        if (e != null && !still) e.SetXpHealthMultiplier(0.3f);
        return e;
    }

    private int AliveCount(string tag)
    {
        int n = 0;
        foreach (EnemyBase e in FindObjectsByType<EnemyBase>(FindObjectsSortMode.None))
            if (e != null && e.gameObject.activeInHierarchy && e.PoolTag == tag) n++;
        return n;
    }

    private float NearestEnemy(string tag)
    {
        float best = float.MaxValue;
        foreach (EnemyBase e in FindObjectsByType<EnemyBase>(FindObjectsSortMode.None))
            if (e != null && e.gameObject.activeInHierarchy && e.PoolTag == tag)
                best = Mathf.Min(best, Flat(e.transform.position, _player.transform.position));
        return best;
    }

    private float FarthestEnemy(string tag)
    {
        float best = 0f;
        foreach (EnemyBase e in FindObjectsByType<EnemyBase>(FindObjectsSortMode.None))
            if (e != null && e.gameObject.activeInHierarchy && e.PoolTag == tag)
                best = Mathf.Max(best, Flat(e.transform.position, _player.transform.position));
        return best;
    }

    private void ClearEnemies(string tag)
    {
        foreach (EnemyBase e in FindObjectsByType<EnemyBase>(FindObjectsSortMode.None))
            if (e != null && e.gameObject.activeInHierarchy && e.PoolTag == tag && ObjectPool.Instance != null)
                ObjectPool.Instance.ReturnToPool(tag, e.gameObject);
    }

    private void ClearProjectiles()
    {
        foreach (EnemyProjectile p in FindObjectsByType<EnemyProjectile>(FindObjectsSortMode.None))
            if (p != null && p.gameObject.activeInHierarchy && ObjectPool.Instance != null) ObjectPool.Instance.ReturnToPool("EnemyProjectile", p.gameObject);
    }

    // Projectile qui fonce sur le joueur et passe sous `range` mètres.
    private EnemyProjectile IncomingProjectile(float range)
    {
        EnemyProjectile best = null;
        float bestD = range;
        foreach (EnemyProjectile p in FindObjectsByType<EnemyProjectile>(FindObjectsSortMode.None))
        {
            if (p == null || !p.gameObject.activeInHierarchy) continue;
            Vector3 to = _player.transform.position - p.transform.position; to.y = 0f;
            float d = to.magnitude;
            if (d < bestD && Vector3.Dot(p.Direction, to.normalized) > 0.3f) { bestD = d; best = p; }
        }
        return best;
    }

    // Une valeur qui ne fait que croître à chaque absorption (Ultimes prêts, puis charges du Cristal).
    private int TotalCharges() => _crystal == null ? 0 : _crystal.StoredUlts * (_crystal.MaxCharges + 1) + _crystal.CurrentCharges;

    private void SpawnGemRing(int count, float radius)
    {
        if (XPGemSpawner.Instance == null) return;
        for (int i = 0; i < count; i++)
        {
            float a = i * (360f / count) * Mathf.Deg2Rad;
            XPGemSpawner.Instance.SpawnGems(Ground(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), radius), 12f);
        }
    }

    private bool LevelUpPending()
    {
        LevelUpManager lu = LevelUpManager.Instance;
        return lu != null && lu.IsChoosing;
    }

    private static List<Vector3> Single(Vector3? p)
    {
        List<Vector3> l = new List<Vector3>(1);
        if (p.HasValue) l.Add(p.Value);
        return l;
    }

    private List<Vector3> GemArrows()
    {
        XPGemField.CollectPositions(_pointerBuf, 5);
        for (int i = 0; i < _pointerBuf.Count; i++) _pointerBuf[i] += Vector3.up * 0.3f;
        return _pointerBuf;
    }

    // ---- HUD masqué pendant l'entraînement, montré élément par élément ------------------------------------------------
    private RectTransform Hud(string name)
    {
        Transform canvas = GameUI.Instance != null ? GameUI.Instance.transform.parent : null;
        return canvas != null ? canvas.Find("HUD/" + name) as RectTransform : null;
    }

    private static readonly string[] HudGroups = { "Health", "XpGroup", "StatsGroup", "ActionCluster", "ChallengeGroup" };
    private readonly Dictionary<string, Transform> _hudHidden = new Dictionary<string, Transform>();
    private readonly Dictionary<Transform, Vector3> _hudScale = new Dictionary<Transform, Vector3>();
    private Transform _legendHidden;
    private bool _hudHideDone;

    // Masquage par échelle nulle (et non par alpha / activation) : le HUD pilote lui-même ses CanvasGroup et ses objets.
    private void HideHud()
    {
        if (_hudHideDone) return;
        Transform canvas = GameUI.Instance != null ? GameUI.Instance.transform.parent : null;
        Transform hud = canvas != null ? canvas.Find("HUD") : null;
        if (hud == null) return;
        _hudHideDone = true;
        foreach (string n in HudGroups)
        {
            Transform t = hud.Find(n);
            if (t == null) continue;
            _hudScale[t] = t.localScale;
            t.localScale = Vector3.zero;
            _hudHidden[n] = t;
        }
        HudKeyLegend legend = hud.GetComponentInChildren<HudKeyLegend>(true);
        if (legend != null)
        {
            _legendHidden = legend.transform;
            _hudScale[_legendHidden] = _legendHidden.localScale;
            _legendHidden.localScale = Vector3.zero;
        }
    }

    // Cache tout le HUD (fin de l'entraînement).
    private void HideAllHud()
    {
        Transform canvas = GameUI.Instance != null ? GameUI.Instance.transform.parent : null;
        Transform hud = canvas != null ? canvas.Find("HUD") : null;
        if (hud != null) hud.localScale = Vector3.zero;
    }

    /// <summary>Montre un groupe du HUD (null = tout).</summary>
    private void RevealHud(string group)
    {
        if (_legendHidden != null && (group == null || group == "ActionCluster")) {
            _legendHidden.localScale = _hudScale[_legendHidden];
            foreach (TMPro.TMP_Text t in _legendHidden.GetComponentsInChildren<TMPro.TMP_Text>(true)) t.ForceMeshUpdate();
            _legendHidden = null;
        }
        foreach (var kv in _hudHidden)
            if ((group == null || kv.Key == group) && kv.Value != null)
            {
                kv.Value.localScale = _hudScale[kv.Value];
                // TextMeshPro fige son maillage quand l'échelle est nulle (blocs gris au retour) : on le régénère
                foreach (TMPro.TMP_Text t in kv.Value.GetComponentsInChildren<TMPro.TMP_Text>(true))
                    t.ForceMeshUpdate();
            }
    }
}
