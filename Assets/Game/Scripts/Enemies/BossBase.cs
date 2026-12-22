using UnityEngine;
using System.Collections;

public class BossBase : MonoBehaviour
{
    [Header("Stats")]
    [SerializeField] protected float _maxHealth = 5000f; // MODIFIE - x10, cf. rescale global des degats/PV
    [SerializeField] protected float _moveSpeed = 3f;
    [SerializeField] protected float _xpValue = 200f;
    [SerializeField] protected int _goldValue = 50;

    // AJOUTÉ (2026-10-01) - retour utilisateur : pas de soin à la mort du boss 3. Case à décocher dans l'Inspector du
    // prefab concerné (cochée par défaut : les boss 1 et 2 gardent leur soin de 50 % des PV max du joueur).
    [Header("Récompense de mort")]
    [Tooltip("Si coché, le joueur est soigné de 50 % de ses PV max quand ce boss meurt. À décocher sur le boss 3.")]
    [SerializeField] protected bool _healPlayerOnDeath = true;

    // AJOUTÉ (2026-10-03) - effets d'arrivée et de mort des boss (voir BossFX). La mort n'est plus un simple
    // Destroy() : le boss reste en place quelques instants, inoffensif, se débat, s'embrase et rétrécit, puis explose.
    [Header("Effets d'arrivée et de mort (BossFX)")]
    [Tooltip("Décoche pour revenir à l'ancienne mort instantanée (le boss disparaît d'un coup).")]
    [SerializeField] protected bool _deathSequenceEnabled = true;
    [Tooltip("Durée (secondes) entre le dernier coup et l'explosion finale. Pour le boss final, garde cette durée inférieure au Victory Delay du GameManager (2 s par défaut). Les mini-boss invoqués utilisent 60 % de cette durée.")]
    [SerializeField] protected float _deathSequenceDuration = 1.4f;
    [Tooltip("Couleur dominante des effets d'arrivée et de mort de ce boss.")]
    [SerializeField] protected Color _deathFxColor = new Color(1f, 0.72f, 0.3f, 1f);
    [Tooltip("Court ralenti de tout le jeu au dernier coup (jamais pour un mini-boss).")]
    [SerializeField] protected bool _deathSlowMotion = true;
    [Tooltip("Onde de choc et colonne de lumière à l'apparition du boss.")]
    [SerializeField] protected bool _arrivalFxEnabled = true;

    [Header("Attaque")]
    [SerializeField] protected float _fireRate = 1f;
    [SerializeField] protected int _projectileCount = 8;
    [SerializeField] protected float _chargeCooldown = 5f;   // plus utilisé pour le délai entre charges (voir _chargeIntervalMin/Max)
    // AJOUTÉ (2026-10-29, retour utilisateur : "Pour le boss 1, revoir ses paternes de charge, au lieu que ce soit à
    // interval fix, je veux que ce soit aléatoirement qu'il fasse une charge, aléatoirement entre 3 sec et 7 sec") -
    // un nouveau délai est tiré au hasard dans cette plage à l'apparition et après chaque charge (puis raccourci par le
    // bonus de cadence des paliers Violent / Apocalyptique, comme avant). Délai mesuré d'un DÉPART de charge au suivant :
    // le minuteur reprend à la fin de la récupération avec le temps réellement écoulé depuis ce départ.
    [SerializeField] protected float _chargeIntervalMin = 3f;
    [SerializeField] protected float _chargeIntervalMax = 7f;
    [SerializeField] protected float _chargeWindupDuration = 1f;

    [Header("Identité")]
    [SerializeField] protected string _bossName = "BOSS";

    // AJOUTE - clip a jouer pendant ce combat de boss specifique. Laisse vide
    // si tu veux garder la musique normale de la scene pour ce boss.
    [Header("Musique")]
    [SerializeField] protected AudioClip _bossMusicClip;
    public AudioClip BossMusicClip => _bossMusicClip;

    // AJOUTÉ (2026-11-21, arrivée des boss - BossIntro) - cri joué au moment où le boss tombe, pendant le gel de l'arrivée.
    // Vide = pas de cri (en attente des fichiers audio de l'utilisateur).
    [Tooltip("Cri du boss à son arrivée (joué pendant le gel de l'arrivée). Vide = pas de cri.")]
    [SerializeField] protected AudioClip _roarClip;
    public AudioClip RoarClip => _roarClip;
    // AJOUTÉ (2026-12-05) - durée du gel de l'arrivée pour ce boss : le temps de jouer son animation de cri en entier.
    [Tooltip("Durée (s, temps réel) du gel de l'arrivée de ce boss, le temps de son animation « Roar ».")]
    [SerializeField] protected float _arrivalFreeze = BossIntro.DefaultFreeze;
    public float ArrivalFreeze => _arrivalFreeze;

    [Header("Visuel Charge")]
    [SerializeField] protected Renderer _bodyRenderer;
    [SerializeField] protected string _emissionColorProperty = "_EmissionColor";
    [SerializeField] protected Color _manaGlowColor = new Color(0.3f, 0.6f, 1f);
    [SerializeField] protected float _maxEmissionIntensity = 3f;
    [SerializeField] protected float _windupAnimSpeed = 0.35f;
    [SerializeField] protected float _chargeAnimSpeed = 3f;

    [Header("Rotation")]
    [SerializeField] protected float _rotationSpeed = 500f;

    // MODIFIÉ (2026-10-03) - le télégraphe de charge n'est plus un cube rouge uni mais un couloir animé (ChargeLaneFX) :
    // visible sur toute sa longueur dès le début, remplissage qui avance avec le windup, bords nets, chevrons qui
    // défilent, anneau d'arrivée. Seule la COULEUR de ce champ est utilisée (la transparence est gérée par l'effet).
    [Header("Telegraphe de charge (couloir au sol)")]
    [SerializeField] protected Color _chargeTelegraphColor = new Color(1f, 0f, 0f, 0.4f);
    [SerializeField] protected float _chargeTelegraphHeightOffset = 0.05f;
    private ChargeLaneFX _chargeLane;

    [Header("Corps à corps")]
    [SerializeField] protected float _contactDamage = 300f; // MODIFIE - x10, cf. rescale global des degats/PV
    [SerializeField] protected float _contactDamageCooldown = 0.6f;

    [Header("Charge")]
    [SerializeField] protected float _chargeDamage = 450f; // MODIFIE - x10, cf. rescale global des degats/PV
    [SerializeField] protected float _chargeHitRadius = 2.5f;
    [SerializeField] protected float _chargeDistance = 16f;
    [SerializeField] protected float _chargeDuration = 0.55f;
    [SerializeField] protected float _minChargeDistance = 4f;
    [SerializeField] protected float _postChargeRecoveryDuration = 1.3f;

    private Vector3 _chargeStartPosition;
    private Vector3 _chargeEndPosition;
    private bool _isRecovering = false;
    private float _recoveryTimer = 0f;

    [Header("Caméra")]
    [SerializeField] protected float _cameraZoomMargin = 0f;

    [Header("Animator")]
    [SerializeField] protected string _isChargingParam = "IsCharging";
    [SerializeField] protected string _isWindingUpParam = "IsWindingUp";
    [SerializeField] protected string _isCruisingParam = "IsCruising";
    [SerializeField] protected string _isRecoveringParam = "IsRecovering";

    // AJOUTÉ (2026-12-05, demande utilisateur : « attaque du dragon en morsure ») - morsure en vol du dragon (boss 1),
    // animation « Bite » faite dans Blender (Blender/drake_boss_anims.py -> Drake_BossAnims.glb). Coché sur BossBase.prefab
    // seulement. Le dragon s'arrête et mord en boucle tant que le joueur est à portée (voir TickDragonBite).
    [Header("Morsure (dragon)")]
    [SerializeField] protected bool _biteAttack = false;
    // Portée = là où est vraiment sa gueule (mesuré en jeu le 2026-12-05 : bout du museau à 3,84 m du centre au claquement,
    // héros de 0,9 m de rayon). 6 m avant (« trop grande range, il faut que ça reste à portée de sa gueule »).
    [SerializeField] protected float _dragonBiteRange = 4.4f;      // distance à plat, au prefab d'échelle 2,5
    private const float DragonPrefabScale = 2.5f;
    private const float DragonBiteImpactPhase = 0.52f;   // image 12 sur 22 du clip Bite : la gueule claque
    // AJOUTÉ (2026-12-21, retour utilisateur : « réduire le délai d'attaque au corps à corps des boss, le joueur a largement le
    // temps de partir ») - dragon et cerf : la préparation de la morsure est accélérée (claquement 0,3 s après le départ au
    // lieu de 0,52 s) et le retour ralenti d'autant, donc toujours 1 morsure par seconde : mêmes dégâts par seconde.
    private const float BiteWindupTime = 0.3f, BiteLoopTime = 1f;
    private bool _biteSpeedSet;
    protected void UpdateBiteSpeed(Animator animator, bool inBite, AnimatorStateInfo info, float impactPhase)
    {
        if (!inBite)
        {
            if (_biteSpeedSet) { animator.speed = 1f; _biteSpeedSet = false; }
            return;
        }
        // l'état dure ~1 s à vitesse 1 : phase restante / temps voulu
        float phase = Mathf.Repeat(info.normalizedTime, 1f);
        animator.speed = phase < impactPhase ? impactPhase / BiteWindupTime : (1f - impactPhase) / (BiteLoopTime - BiteWindupTime);
        _biteSpeedSet = true;
    }

    // AJOUTÉ (2026-12-21, accord utilisateur) - règle des 2 morsures esquivées (dragon et cerf). À la limite de la portée, un bon
    // joueur sortait juste avant le claquement et recommençait sans fin : le boss ne tirait, ne chargeait et ne sautait plus.
    // Après 2 morsures esquivées de suite, il enchaîne sur son autre attaque (charge / saut), avec son télégraphe habituel.
    // Esquivée = le héros sort de portée avant le claquement, ou le claquement le rate. Une morsure sur le leurre ne compte pas.
    private const int BiteDodgesBeforeSwitch = 2;
    private const float BiteDodgeMemory = 8f;            // au-delà, 2 esquives ne sont plus « de suite »
    private bool _biteArmed;                             // une morsure est en cours et n'a pas encore claqué
    private int _biteDodges;
    private float _lastBiteDodgeTime;
    protected void ArmBite() { _biteArmed = AimTarget == _playerTransform; }
    protected void BiteLanded() { _biteArmed = false; _biteDodges = 0; }
    protected bool BiteDodged()   // vrai quand le boss doit changer d'attaque
    {
        if (!_biteArmed || AimTarget != _playerTransform) return false;
        _biteArmed = false;
        if (Time.time - _lastBiteDodgeTime > BiteDodgeMemory) _biteDodges = 0;
        _lastBiteDodgeTime = Time.time;
        if (++_biteDodges < BiteDodgesBeforeSwitch) return false;
        _biteDodges = 0;
        return true;
    }

    // Dragon : le télégraphe de la charge commence tout de suite (et empêche une nouvelle morsure).
    private void SwitchToCharge()
    {
        _dragonBiting = false;
        _stepAway = Vector3.zero;
        _chargeTimer = Mathf.Max(_chargeTimer, EffectiveChargeCooldown - _chargeWindupDuration);
    }

    private const float DragonMouthNear = 2.0f;          // zone touchée = segment cou/tête, de 2 m...
    private const float DragonMouthFar = 3.85f;          // ... au bout du museau (devant lui, échelle 2,5)
    private const float DragonMouthHitRadius = 1.3f;     // rayon du héros (0,9) + 0,4 de tolérance
    private const float DragonBiteKeepMargin = 0.4f;     // la morsure ne s'interrompt qu'au-delà de cette marge
    private const float DragonShotPauseAfterBite = 1f;   // la gerbe de tirs part 1 s après la dernière morsure (0,5 s avant le 2026-12-06)
    private float _shotPauseAfterBite;
    private bool _dragonBiting, _hasBiteParam;
    private int _dragonBitesDone;

    protected float _currentHealth;
    protected Transform _playerTransform;
    protected float _fireTimer = 0f;
    protected float _chargeTimer = 0f;
    protected float _chargeDelay = 5f;   // délai tiré pour la prochaine charge
    private float _chargeStartedAt;      // Time.time du dernier départ de charge
    private float _chargeResumeTimer;    // valeur de _chargeTimer à la fin de la dernière récupération
    protected bool _isCharging = false;
    protected Vector3 _chargeDirection;
    protected float _chargeDurationTimer = 0f;
    private bool _hasDealtChargeDamage = false;
    public float CameraZoomMargin => _cameraZoomMargin;
    public float MaxHealth => _maxHealth;

    // AJOUTÉ (2026-11-08) - la Source Corrompue (boss 3) ne laisse pas de coffre à sa mort.
    protected virtual bool DropsChest => true;
    public float CurrentHealth => _currentHealth;
    // AJOUTE (2026-09-15) - necessaire pour corriger le calcul d'XP des
    // mini-boss invoques par BossCorruptedSource (voir InitSummonedBoss) :
    // avant, SetXPValue(boss.MaxHealth * percent) utilisait _maxHealth, qui
    // n'est JAMAIS reduit par InitWithReducedHP() (seul _currentHealth
    // l'est) - donnait donc un mini-boss "a 30% de vie" mais recompense en
    // XP calculee sur 30% des PV COMPLETS du boss original (ex. 30% de
    // 20000 = 6000 XP, contre 420 XP attendu pour 30% de son _xpValue reel
    // de 1400) - retour utilisateur, "les mini boss donnent bien trop d'xp".
    public float XPValue => _xpValue;
    public bool IsSummoned { get; set; } = false;
    public const int MiniBossChestPicks = 1;   // coffre d'un écho de La Source (2026-11-15)
    public bool RageDisabled { get; set; } = false;

    protected float _speedMultiplier = 1f;

    protected Animator _animator;
    protected MaterialPropertyBlock _propBlock;
    protected bool _isWindingUp = false;

    public void SetSpeedMultiplier(float multiplier)
    {
        _speedMultiplier = multiplier;
    }

    // AJOUTE (2026-09-25) - cible de déplacement / de visée : le clone spectral de Lyra tant qu'il existe,
    // sinon le joueur. Les dégâts, eux, restent toujours vérifiés sur le vrai joueur (_playerTransform).
    // Le test `!= null` d'Unity gère aussi un clone détruit.
    protected Transform AimTarget =>
        PlayerController.ActivePhantomClone != null ? PlayerController.ActivePhantomClone : _playerTransform;

    // AJOUTÉ (2026-10-04) - retour utilisateur : "quand un boss spawn trop rapidement, des fois... il meurt
    // instantanément". Cause trouvée : `_currentHealth` n'était initialisé que dans Start(), qui ne s'exécute
    // qu'AVANT le premier Update() du boss - donc PAS synchrone avec Instantiate(). Si quoi que ce soit lui inflige
    // des dégâts dans la MÊME frame que son apparition (une zone d'Aura/Boue déjà active à cet endroit, un orbital
    // qui le touche au moment exact où son collider s'active...), `_currentHealth` valait encore 0 (défaut C#) ->
    // `TakeDamage` le passait directement en négatif -> mort instantanée, aléatoirement, sans rapport apparent avec
    // les dégâts réellement infligés. `Awake()` s'exécute lui de façon synchrone à Instantiate(), AVANT que quoi
    // que ce soit d'autre puisse interagir avec le nouvel objet - élimine la fenêtre de course entièrement.
    // AJOUTÉ (2026-10-27, hitbox des boss) - forme réelle du corps animé, voir BossBodyShape.
    private BossBodyShape _bodyShape;

    // Le point (vu de dessus) touche-t-il vraiment le corps du boss ? margin = rayon de ce qui touche (projectile,
    // joueur). Vrai par défaut si le boss n'a pas de forme calculable (aucun maillage lisible).
    public bool IsOnBody(Vector3 point, float margin)
    {
        return _bodyShape == null || _bodyShape.ContainsXZ(point, margin);
    }

    // Rayon du joueur pour les dégâts de contact (CapsuleCollider du joueur, vu de dessus).
    private const float PlayerContactRadius = 0.5f;

    protected virtual void Awake()
    {
        RenderPriority.ApplyEnemy(gameObject);   // AJOUTÉ (2026-11-27) - boss au-dessus des sorts et des chiffres de dégâts
        _currentHealth = _maxHealth;

        _bodyShape = GetComponent<BossBodyShape>();
        if (_bodyShape == null) _bodyShape = gameObject.AddComponent<BossBodyShape>();

        // AJOUTÉ (2026-10-24, retour utilisateur : "les boss quand ils spawn [...] font un 360 degré pour trouver le
        // joueur [...] c'est pas beau") - instanciés avec Quaternion.identity (WaveManager, invocations du Boss 3),
        // ils pivotaient ensuite vers le joueur à _rotationSpeed pendant leurs premières frames. Awake() s'exécute
        // pendant Instantiate(), position déjà posée et avant le premier rendu : le boss apparaît déjà tourné vers
        // le joueur (ou son clone spectral).
        GameObject player = GameObject.FindWithTag("Player");
        Transform aim = PlayerController.ActivePhantomClone != null ? PlayerController.ActivePhantomClone
                      : player != null ? player.transform : null;
        if (aim != null)
        {
            Vector3 toAim = aim.position - transform.position;
            toAim.y = 0f;
            if (toAim.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(toAim.normalized);
        }
    }

    protected virtual void Start()
    {
        _currentHealth = _maxHealth;
        RollChargeDelay();

        GameObject player = GameObject.FindWithTag("Player");
        if (player != null)
            _playerTransform = player.transform;

        _animator = GetComponentInChildren<Animator>();
        _hasBiteParam = _biteAttack && HasAnimatorParam(_animator, "IsBiting");

        StartCoroutine(InitUI());
        if (BossIntro.Active && !IsSummoned) StartCoroutine(RoarRoutine());
    }

    // AJOUTÉ (2026-12-05, demande utilisateur : « cris des boss ») - le boss pousse son cri (animation « Roar » faite dans
    // Blender) pendant le gel de son arrivée (BossIntro) : l'Animator passe en temps réel le temps du cri, l'état Roar joue à
    // vitesse normale (gel allongé à 3 s le 2026-12-05 pour lui laisser le temps).
    private IEnumerator RoarRoutine()
    {
        yield return null;
        Animator a = _animator != null ? _animator : GetComponentInChildren<Animator>();
        if (a == null || !HasAnimatorParam(a, "Roar")) yield break;
        AnimatorUpdateMode mode = a.updateMode;
        a.updateMode = AnimatorUpdateMode.UnscaledTime;
        a.SetTrigger("Roar");
        float t = 0f;
        // AJOUTÉ (2026-12-05) - fin du clip de cri = fin du gel de l'arrivée (« quand son cri termine, ça se lance direct »)
        bool inRoar = false, told = false;
        BossIntro.RoarStarted();
        while (t < BossIntro.FreezeDuration + 0.3f)
        {
            t += Time.unscaledDeltaTime;
            if (!told && a != null)
            {
                AnimatorStateInfo st = a.GetCurrentAnimatorStateInfo(0);
                if (st.IsName("Roar")) inRoar = true;
                if (inRoar && (!st.IsName("Roar") || st.normalizedTime >= 1f)) { told = true; BossIntro.RoarFinished(); }
            }
            yield return null;
        }
        if (a != null) a.updateMode = mode;
    }

    protected static bool HasAnimatorParam(Animator a, string name)
    {
        if (a == null || a.runtimeAnimatorController == null) return false;
        foreach (AnimatorControllerParameter p in a.parameters)
            if (p.name == name) return true;
        return false;
    }

    // AJOUTE (2026-09-26) - mode sans fin : multiplicateur de PV pour les séries de boss suivantes. Posé par WaveManager
    // juste après l'instanciation ; appliqué ici après le Start() (qui, selon le boss, fixe déjà ses PV en dur).
    private float _endlessHealthMultiplier = 1f;
    public void SetEndlessHealthMultiplier(float multiplier) { _endlessHealthMultiplier = Mathf.Max(1f, multiplier); }

    // AJOUTE - Ruée de boss : PV absolus imposés par l'équilibrage du mode (GameModes.RushBossHealth), quelles que soient
    // les PV du boss en classique. Même mécanisme d'application que le multiplicateur ci-dessus.
    private float _healthOverride = 0f;
    public void SetHealthOverride(float hp) { _healthOverride = Mathf.Max(0f, hp); }

    // AJOUTÉ (2026-10-18, diagnostic complet - système de difficulté) - palier de difficulté, posé par
    // WaveManager.SpawnBoss comme les 2 ci-dessus.
    // MODIFIÉ (2026-10-20, carrousel de difficulté - "les boss [...] dans les autres difficultés bénéficient du
    // scale [...] logique qu'il y ait un niveau de difficulté pour ça aussi") - n'est plus mutuellement exclusif
    // avec les 2 ci-dessus : le palier de difficulté s'applique maintenant EN PLUS du multiplicateur Sans fin ou
    // de la valeur imposée en Ruée de boss (voir InitUI plus bas, qui les cumule au lieu de les traiter comme des
    // alternatives).
    private float _difficultyHealthMultiplier = 1f;
    public void SetDifficultyHealthMultiplier(float multiplier) { _difficultyHealthMultiplier = Mathf.Max(0.1f, multiplier); }   // < 1 permis depuis 2026-11-07 (Boss 3 en Modéré x0,8)

    // AJOUTÉ (2026-10-21, retour utilisateur : "rendre les boss plus fort aussi dans leur vitesse de déplacement
    // et le délai entre chaque attaques") - même principe que _difficultyHealthMultiplier ci-dessus, mais SÉPARÉ de
    // _speedMultiplier (déjà utilisé par les effets de ralentissement temporaires du joueur - Boue/Aura/Vortex -
    // qui l'écrasent à `_slowFactor` puis le remettent à 1 une fois le ralentissement terminé : y mélanger un
    // bonus de difficulté PERMANENT aurait fait disparaître ce bonus dès le premier ralentissement subi). Les 2
    // se multiplient ensemble au moment du calcul de vitesse réelle (voir HandleMovement). Chaque boss applique
    // _difficultyAttackSpeedMultiplier à SA PROPRE notion de cadence (très différente d'un boss à l'autre) :
    // BossBase l'applique ici à _fireRate/_chargeCooldown (Boss 1), BossDeer à son saut/sa spirale (Boss 2),
    // BossCorruptedSource à sa fenêtre de récupération entre attaques (Boss 3).
    protected float _difficultySpeedMultiplier = 1f;
    public void SetDifficultySpeedMultiplier(float multiplier) { _difficultySpeedMultiplier = Mathf.Max(1f, multiplier); }

    protected float _difficultyAttackSpeedMultiplier = 1f;
    public void SetDifficultyAttackSpeedMultiplier(float multiplier) { _difficultyAttackSpeedMultiplier = Mathf.Max(1f, multiplier); }

    // Délai réel entre 2 charges, après application du bonus de difficulté - utilisé partout où _chargeCooldown
    // était comparé à _chargeTimer, pour ne jamais avoir deux calculs différents du même "temps restant".
    // Plancher : le télégraphe reste entier même quand le délai tiré est plus court que charge + récupération + télégraphe
    // (3 s divisées par le bonus d'Apocalyptique).
    protected float EffectiveChargeCooldown =>
        Mathf.Max(_chargeResumeTimer + _chargeWindupDuration + 0.1f, _chargeDelay / _difficultyAttackSpeedMultiplier);

    protected void RollChargeDelay()
    {
        _chargeDelay = Random.Range(_chargeIntervalMin, Mathf.Max(_chargeIntervalMin, _chargeIntervalMax));
    }

    private IEnumerator InitUI()
    {
        yield return null;

        if (!IsSummoned)
        {
            // MODIFIÉ (2026-10-20, carrousel de difficulté) - ces 3 sources de PV se CUMULENT maintenant (base ou
            // valeur imposée, puis multiplicateur Sans fin, puis multiplicateur de palier) plutôt que de s'exclure
            // mutuellement - jusqu'ici un if/else if, donc un boss de Ruée de boss ou de Sans fin ignorait
            // totalement le palier de difficulté choisi, malgré l'appel à SetDifficultyHealthMultiplier.
            if (_healthOverride > 0f) _maxHealth = _healthOverride;
            if (_endlessHealthMultiplier > 1f) _maxHealth *= _endlessHealthMultiplier;
            if (!Mathf.Approximately(_difficultyHealthMultiplier, 1f)) _maxHealth *= _difficultyHealthMultiplier;
            _currentHealth = _maxHealth;
        }

        if (!IsSummoned)
        {
            GameUI.Instance.ShowBossHP(_bossName);

            // AJOUTÉ (2026-10-03) - onde de choc + colonne de lumière à l'apparition du boss.
            if (_arrivalFxEnabled)
                BossFX.PlayArrival(transform.position, ComputeFxRadius(), _deathFxColor);

            // AJOUTE - bascule sur la musique de ce boss, seulement pour un vrai
            // boss (pas une invocation) et seulement si un clip est assigne.
            // MODIFIÉ (2026-11-21) - pendant l'arrivée mise en scène (BossIntro), c'est WaveManager qui lance la musique du boss
            // d'un coup à la fin du gel.
            if (MusicStarter.Instance != null && _bossMusicClip != null && !BossIntro.Active)
                MusicStarter.Instance.SwitchTo(_bossMusicClip);

            // AJOUTE - demarre le chrono du defi "Eclair" (vaincre un boss en
            // moins de 25 secondes). Utilise Time.time cote ChallengeManager,
            // jamais GameManager.RunTimer (qui ne progresse pas tant qu'un boss
            // est en vie).
            if (ChallengeManager.Instance != null)
                ChallengeManager.Instance.NotifyBossSpawned();
        }
    }

    protected virtual void Update()
    {
        if (_playerTransform == null) return;
        if (GameManager.Instance == null) return;
        if (GameManager.Instance.IsGameOver || GameManager.Instance.IsPaused) return;

        Vector3 pos = transform.position;
        if (Mathf.Abs(pos.y) > 0.001f)
        {
            pos.y = 0f;
            transform.position = pos;
        }

        _isWindingUp = !_isCharging && !_isRecovering && (EffectiveChargeCooldown - _chargeTimer) <= _chargeWindupDuration;

        HandleMovement();
        HandleShooting();
        HandleCharge();
        UpdateChargeTelegraph();
        UpdateAnimatorState();
    }

    protected virtual void UpdateAnimatorState()
    {
        if (_animator == null) return;

        _animator.SetBool(_isChargingParam, _isCharging);
        _animator.SetBool(_isWindingUpParam, _isWindingUp);
        _animator.SetBool(_isRecoveringParam, _isRecovering);
        _animator.SetBool(_isCruisingParam, !_isCharging && !_isWindingUp && !_isRecovering);
        if (_biteAttack && _hasBiteParam)
        {
            _animator.SetBool("IsBiting", _dragonBiting);
            HandleDragonBiteImpact();
        }
    }

    protected virtual void HandleMovement()
    {
        if (_isCharging || _isRecovering) return;
        if (_biteAttack && TickDragonBite(canStart: !_isWindingUp)) return;
        if (_isWindingUp)
        {
            RotateTowards(AimTarget.position - transform.position);
            return;
        }

        Vector3 direction = (AimTarget.position - transform.position).normalized;
        Vector3 nextPosition = transform.position + direction * _moveSpeed * _speedMultiplier * _difficultySpeedMultiplier * Time.deltaTime;
        transform.position = MapBoundaryUtils.ClampToZone(nextPosition);
        RotateTowards(direction);
    }

    // MODIFIÉ (2026-12-05, retour utilisateur : « il met des dégâts quand on est collé à lui alors qu'il ne fait même pas
    // l'animation de morsure [...] faire un peu comme le fonctionnement du cerf ») - même logique que la morsure du Cerf
    // (BossDeer.HandleMovement / HandleBiteImpact) : tant que le joueur est à portée de gueule, le dragon s'arrête, pivote
    // vers lui et mord en boucle (booléen IsBiting du contrôleur Drake, état Bite bouclé, 1 s par morsure) ; il ne tire
    // pas, son compte à rebours de charge est en pause ; les dégâts tombent à chaque claquement de gueule
    // (HandleDragonBiteImpact). Son corps n'inflige plus aucun dégât de contact (BodyContactMuted) : ses dégâts viennent
    // de la morsure, de la charge et des projectiles. Vrai tant qu'il mord.
    private bool TickDragonBite(bool canStart)
    {
        Vector3 flat = AimTarget.position - transform.position;
        flat.y = 0f;
        float scale = transform.localScale.x / DragonPrefabScale;   // écho invoqué plus petit
        float range = _dragonBiteRange * scale + (_dragonBiting ? DragonBiteKeepMargin * scale : 0f);
        bool wasBiting = _dragonBiting;
        _dragonBiting = _animator != null && _hasBiteParam && (_dragonBiting || canStart) && flat.magnitude <= range;
        if (wasBiting && !_dragonBiting) { _fireTimer = 0f; _shotPauseAfterBite = DragonShotPauseAfterBite; if (BiteDodged()) SwitchToCharge(); }
        if (!wasBiting && _dragonBiting) ArmBite();
        if (!_dragonBiting) { _stepAway = Vector3.zero; return false; }
        RotateTowards(flat);
        // joueur sous son poitrail : il recule pour l'avoir devant la gueule (sinon il mordrait dans le vide)
        float near = (DragonMouthNear + 0.6f) * scale;
        StepAwayWhileBiting(flat, near, _moveSpeed * _speedMultiplier * _difficultySpeedMultiplier);
        return true;
    }

    private void HandleDragonBiteImpact()
    {
        AnimatorStateInfo info = _animator.GetCurrentAnimatorStateInfo(0);
        if (_animator.IsInTransition(0) && _animator.GetNextAnimatorStateInfo(0).IsName("Bite"))
            info = _animator.GetNextAnimatorStateInfo(0);
        UpdateBiteSpeed(_animator, _dragonBiting && info.IsName("Bite"), info, DragonBiteImpactPhase);
        if (!info.IsName("Bite")) { _dragonBitesDone = 0; return; }

        int reached = Mathf.FloorToInt(info.normalizedTime - DragonBiteImpactPhase) + 1;
        if (reached <= _dragonBitesDone)
        {
            if (_dragonBiting && Mathf.FloorToInt(info.normalizedTime) >= _dragonBitesDone) ArmBite();   // morsure suivante lancée
            return;
        }
        _dragonBitesDone = reached;
        if (!_dragonBiting || _playerTransform == null) return;

        Vector3 toPlayer = _playerTransform.position - transform.position;
        toPlayer.y = 0f;
        float scale = transform.localScale.x / DragonPrefabScale;
        // touché seulement si le héros est sur la gueule : distance au segment cou/tête (devant lui)
        Vector3 fwd = transform.forward; fwd.y = 0f; fwd.Normalize();
        // CORRIGÉ (2026-12-21, retour utilisateur : « à la même position que le boss, la morsure ne fait aucun dégât ») - la zone
        // part du CENTRE du corps (avant : de 2 m devant lui, on était à l'abri dessous)
        float along = Mathf.Clamp(Vector3.Dot(toPlayer, fwd), 0f, DragonMouthFar * scale);
        if ((toPlayer - fwd * along).magnitude <= DragonMouthHitRadius * Mathf.Max(scale, 0.6f)
            && _playerTransform.TryGetComponent(out HealthSystem health))
        {
            BiteLanded();
            health.TryTakeContactDamage(_contactDamage * GameModes.EnemyDamageScale, _contactDamageCooldown * 0.8f, "boss");
        }
        else if (BiteDodged()) SwitchToCharge();
    }

    protected virtual void HandleShooting()
    {
        if (_isCharging || _isRecovering) return;
        if (_dragonBiting) return;   // 2026-12-05 (retour utilisateur) : pas de tirs pendant une morsure
        // AJOUTÉ (2026-12-05, « après sa morsure, si le joueur s'éloigne, il déclenche ses projectiles directement, le
        // joueur s'en prend forcément un ») - répit après une morsure, le temps de s'éloigner de la gerbe de tirs.
        // 2026-12-06 : la règle « pas de tir à moins de 6,9 m » a été retirée à la demande de l'utilisateur ; seul reste ce
        // délai (DragonShotPauseAfterBite, 1 s) après la dernière morsure, puis la gerbe part aussitôt (le temps de quitter la zone de morsure).
        if (_shotPauseAfterBite > 0f)
        {
            _shotPauseAfterBite -= Time.deltaTime;
            if (_shotPauseAfterBite <= 0f) _fireTimer = float.MaxValue;   // tir dès la fin du délai
            return;
        }

        float timeUntilCharge = EffectiveChargeCooldown - _chargeTimer;
        if (timeUntilCharge <= _chargeWindupDuration) return;

        _fireTimer += Time.deltaTime;
        if (_fireTimer >= 1f / (_fireRate * _difficultyAttackSpeedMultiplier))
        {
            ShootRadial();
            _fireTimer = 0f;
        }
    }

    protected virtual void ShootRadial()
    {
        float angleStep = 360f / _projectileCount;

        for (int i = 0; i < _projectileCount; i++)
        {
            float angle = angleStep * i;
            Vector3 direction = Quaternion.Euler(0, angle, 0) * Vector3.forward;

            GameObject projectileGO = ObjectPool.Instance.Get("EnemyProjectile", ShotOrigin(direction), Quaternion.identity);
            if (projectileGO == null) continue;

            projectileGO.TryGetComponent(out EnemyProjectile projectile);
            if (projectile != null)
            {
                projectile.Init(direction, "boss");
                projectile.SetLook(BossProjectileLook);
            }
        }
    }

    // AJOUTÉ (2026-11-28, retour utilisateur : « pas du même point, mais autour de lui, sinon on ne voit même pas le modèle
    // 3D du boss ») - chaque tir naît sur un anneau autour du corps, dans sa direction de vol.
    [SerializeField] protected float _shotSpawnRadius = 3.6f;
    protected Vector3 ShotOrigin(Vector3 direction) => transform.position + direction * (_shotSpawnRadius * (IsSummoned ? 0.7f : 1f));

    // Aspect des tirs de ce boss (EnemyProjectile.Look) : le Dragon (BossBase) par défaut, redéfini par le Cerf et la Source.
    protected virtual EnemyProjectile.Look BossProjectileLook => EnemyProjectile.Look.Venom;   // boss 1 : exactement le tir du Gobelin (2026-11-28, choix utilisateur)

    protected virtual void HandleCharge()
    {
        if (_isRecovering)
        {
            _recoveryTimer -= Time.deltaTime;
            if (_recoveryTimer <= 0f)
            {
                _isRecovering = false;
                _chargeTimer = Time.time - _chargeStartedAt;
                _chargeResumeTimer = _chargeTimer;
            }
            return;
        }

        // 2026-12-05 (retour utilisateur) : le compte à rebours de la charge est en pause pendant une morsure
        if (!_dragonBiting) _chargeTimer += Time.deltaTime;

        if (_chargeTimer >= EffectiveChargeCooldown && !_isCharging && !_dragonBiting)
        {
            // CORRIGE (2026-09-24) - avant, la charge ne partait que si le joueur était à _minChargeDistance ou plus :
            // collé au boss, la charge n'était jamais lancée, _isWindingUp restait vrai (le boss ne bougeait ni ne tirait plus)
            // et il restait figé indéfiniment. La charge part maintenant toujours ; si le joueur est pile dessus,
            // elle part dans la direction où regarde le boss.
            {
                Vector3 toPlayer = AimTarget.position - transform.position;
                toPlayer.y = 0f;
                _isCharging = true;
                _isWindingUp = false;
                _chargeDirection = toPlayer.sqrMagnitude > 0.0001f ? toPlayer.normalized : transform.forward;
                _chargeTimer = 0f;
                _chargeResumeTimer = 0f;
                _chargeStartedAt = Time.time;
                RollChargeDelay();
                _chargeDurationTimer = _chargeDuration;
                _hasDealtChargeDamage = false;

                _chargeStartPosition = transform.position;
                // MODIFIÉ (2026-12-22, retour utilisateur : « tu ne le fais pas glisser, quand il arrive au bord, il s'arrête ») -
                // plus ramené au mur ici (ça le faisait glisser le long) : il s'arrête net en route, voir plus bas
                _chargeEndPosition = transform.position + _chargeDirection * _chargeDistance;

                _fireTimer = 0f;

                if (_animator != null) _animator.speed = _chargeAnimSpeed;
            }
        }

        if (_isCharging)
        {
            float progress = 1f - Mathf.Clamp01(_chargeDurationTimer / _chargeDuration);
            Vector3 next = Vector3.Lerp(_chargeStartPosition, _chargeEndPosition, progress);
            bool blocked = (MapBoundaryUtils.ClampToZone(next) - next).sqrMagnitude > 0.0001f;
            // au bord : arrêt net sur la limite (boss déjà hors limites : ramené comme avant)
            if (blocked) next = (MapBoundaryUtils.ClampToZone(transform.position) - transform.position).sqrMagnitude < 0.0001f
                ? LastInside(transform.position, next) : MapBoundaryUtils.ClampToZone(next);
            transform.position = next;
            RotateTowards(_chargeDirection);

            if (!_hasDealtChargeDamage)
            {
                float distanceToPlayer = Vector3.Distance(transform.position, _playerTransform.position);
                if (distanceToPlayer <= _chargeHitRadius)
                {
                    _playerTransform.TryGetComponent(out HealthSystem playerHealth);
                    // MODIFIE - meme source "boss" pour les degats de charge.
                    if (playerHealth != null)
                        playerHealth.TryTakeContactDamage(_chargeDamage * GameModes.EnemyDamageScale, _contactDamageCooldown, "boss");
                    _hasDealtChargeDamage = true;
                }
            }

            _chargeDurationTimer -= Time.deltaTime;
            if (_chargeDurationTimer <= 0f || blocked)
            {
                StopCharge();
            }
        }
    }

    // point le plus loin de from vers to encore dans les limites (la ruée s'y arrête net)
    private static Vector3 LastInside(Vector3 from, Vector3 to)
    {
        float lo = 0f, hi = 1f;
        for (int i = 0; i < 12; i++)
        {
            float m = (lo + hi) * 0.5f;
            Vector3 p = Vector3.Lerp(from, to, m);
            if ((MapBoundaryUtils.ClampToZone(p) - p).sqrMagnitude < 0.0001f) lo = m; else hi = m;
        }
        return Vector3.Lerp(from, to, lo);
    }

    protected void RotateTowards(Vector3 direction)
    {
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.01f) return;

        Quaternion targetRotation = Quaternion.LookRotation(direction.normalized);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRotation, TurnSpeed() * Time.deltaTime);
    }

    // AJOUTÉ (2026-12-21, retour utilisateur : « quand on lui tourne autour très proche, il a beaucoup de rotation d'un coup,
    // ça paraît ridicule ») - plus le héros est près du centre du boss, plus il tourne lentement (le moindre pas y change
    // beaucoup l'angle) : 70°/s au centre, 200°/s à 3,5 m, pleine vitesse dès 7 m. Pleine vitesse aussi pendant une charge.
    private float TurnSpeed()
    {
        if (_isCharging || _playerTransform == null) return _rotationSpeed;
        Vector3 d = AimTarget.position - transform.position;
        d.y = 0f;
        float dist = d.magnitude / Mathf.Max(0.1f, transform.localScale.x / DragonPrefabScale);
        float speed = dist < 3.5f ? Mathf.Lerp(70f, 200f, dist / 3.5f) : Mathf.Lerp(200f, _rotationSpeed, (dist - 3.5f) / 3.5f);
        return Mathf.Min(speed, _rotationSpeed);
    }

    // AJOUTÉ (2026-12-21) - héros sous le corps du boss pendant une morsure : le boss s'écarte en douceur pour l'avoir devant la
    // gueule (vitesse lissée : pas d'à-coup quand le héros passe de l'autre côté ; pile au centre, il recule).
    private Vector3 _stepAway;
    protected void StepAwayWhileBiting(Vector3 flatToPlayer, float near, float speed)
    {
        Vector3 wanted = Vector3.zero;
        if (flatToPlayer.magnitude < near)
            wanted = (flatToPlayer.magnitude > 0.3f ? -flatToPlayer.normalized : -transform.forward) * speed;
        wanted.y = 0f;
        _stepAway = Vector3.MoveTowards(_stepAway, wanted, 16f * Time.deltaTime);
        if (_stepAway.sqrMagnitude > 0.0001f)
            transform.position = MapBoundaryUtils.ClampToZone(transform.position + _stepAway * Time.deltaTime);
    }

    protected virtual void StopCharge()
    {
        _isCharging = false;
        _isRecovering = true;
        _recoveryTimer = _postChargeRecoveryDuration;
        if (_animator != null) _animator.speed = 1f;
    }

    protected virtual void UpdateChargeTelegraph()
    {
        if (_isCharging)
        {
            DestroyTelegraphZone();
            return;
        }

        if (_isRecovering)
        {
            if (_animator != null) _animator.speed = 1f;
            UpdateGlowEffect(0f);
            DestroyTelegraphZone();
            return;
        }

        if (_isWindingUp)
        {
            if (_animator != null) _animator.speed = _windupAnimSpeed;

            float progress = 1f - Mathf.Clamp01((EffectiveChargeCooldown - _chargeTimer) / _chargeWindupDuration);
            UpdateGlowEffect(progress);
            UpdateTelegraphZone(progress);
        }
        else
        {
            if (_animator != null) _animator.speed = 1f;
            UpdateGlowEffect(0f);
            DestroyTelegraphZone();
        }
    }

    // MODIFIÉ (2026-10-03) - même contrat qu'avant (créer / mettre à jour / détruire le télégraphe de charge, les trois
    // restent virtuelles pour les boss qui ont leur propre signal), mais le visuel est maintenant un ChargeLaneFX :
    // le couloir est tracé sur toute la longueur réelle de la charge (même largeur et même longueur que la zone de dégâts)
    // et son remplissage suit la progression du windup.
    protected virtual void UpdateTelegraphZone(float progress)
    {
        if (_playerTransform == null) return;

        if (_chargeLane == null)
            CreateTelegraphZone();

        Vector3 dir = AimTarget.position - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f) dir = transform.forward;
        dir.Normalize();

        Vector3 origin = transform.position;
        origin.y = _chargeTelegraphHeightOffset;

        _chargeLane.UpdateLane(origin, dir, _chargeDistance, _chargeHitRadius * 2f, progress);
    }

    protected virtual void CreateTelegraphZone()
    {
        _chargeLane = ChargeLaneFX.Spawn(_chargeTelegraphColor);
    }

    // AJOUTÉ (2026-11-28, retour utilisateur : les boss « attaquent dans le vide » à la mort du joueur) - partie terminée :
    // attaques en cours abandonnées, zones au sol retirées, animation de repos.
    private void HandleGameEndedIdle()
    {
        if (_deathTriggered) return;   // un boss en train de mourir garde sa mise en scène
        StopAllCoroutines();
        DestroyTelegraphZone();
        _isCharging = false;
        _isWindingUp = false;
        UpdateGlowEffect(0f);
        Vector3 p = transform.position;
        p.y = 0f;
        transform.position = p;
        EnterIdlePose();
    }

    // Dragon : l'état « Idle » du contrôleur est tenu tant que IsWindingUp reste vrai (sinon il repart en vol battu).
    protected virtual void EnterIdlePose()
    {
        _dragonBiting = false;   // AJOUTÉ (2026-12-05) : le dragon arrêtait pas de mordre le héros mort
        if (_animator == null) return;
        if (_hasBiteParam) _animator.SetBool("IsBiting", false);
        _animator.SetBool(_isChargingParam, false);
        _animator.SetBool(_isRecoveringParam, false);
        _animator.SetBool(_isCruisingParam, false);
        _animator.SetBool(_isWindingUpParam, true);
    }

    protected virtual void OnEnable() { GameManager.OnGameEnded += HandleGameEndedIdle; }
    protected virtual void OnDisable() { GameManager.OnGameEnded -= HandleGameEndedIdle; }

    protected virtual void DestroyTelegraphZone()
    {
        if (_chargeLane != null)
        {
            Destroy(_chargeLane.gameObject);
            _chargeLane = null;
        }
    }

    // CORRIGÉ (2026-10-03) - cette lueur ne s'affichait jamais en jeu : les modèles importés de Tripo utilisent un
    // Shader Graph glTF ("Shader Graphs/glTF-pbrMetallicRoughness") dont les propriétés s'appellent baseColorFactor/
    // emissiveFactor, PAS _BaseColor/_EmissionColor (noms standard Unity, uniquement valables sur Universal Render
    // Pipeline/Lit) - _emissionColorProperty ne faisait donc rien, sans la moindre erreur. En plus, même sur le bon
    // nom, l'émission dépend d'un mot-clé/poids d'exposition pas garanti actif. On pulse maintenant aussi la
    // COULEUR DE BASE (toujours active, sur n'importe quel shader) en plus de la tentative d'émission d'origine
    // (gardée, inoffensive si elle ne fait rien) - teinte vers _manaGlowColor au lieu d'un blanc neutre, pour rester
    // dans l'esprit "mana" de ce signal plutôt qu'un flash générique.
    protected void UpdateGlowEffect(float progress)
    {
        if (_bodyRenderer == null) return;

        if (_propBlock == null)
            _propBlock = new MaterialPropertyBlock();

        Color emission = _manaGlowColor * Mathf.Lerp(0f, _maxEmissionIntensity, progress);
        Color baseTint = Color.Lerp(Color.white, _manaGlowColor, progress * 0.8f) * Mathf.Lerp(1f, 1.8f, progress);
        baseTint.a = 1f;

        // AJOUTÉ (2026-11-26, Archonte de la Source) - un modèle à plusieurs matériaux (porcelaine, or, lumière...) : un
        // bloc posé sur TOUT le rendu écrasait la couleur de base de chacun par la même teinte (l'or devenait blanc).
        // Un bloc par matériau, teinte MULTIPLIÉE par la couleur d'origine du matériau.
        Material[] mats = _bodyRenderer.sharedMaterials;
        if (mats.Length > 1)
        {
            if (_baseColorsByMaterial == null || _baseColorsByMaterial.Length != mats.Length)
            {
                _baseColorsByMaterial = new Color[mats.Length];
                for (int i = 0; i < mats.Length; i++)
                    _baseColorsByMaterial[i] = mats[i] != null && mats[i].HasProperty("_BaseColor") ? mats[i].GetColor("_BaseColor") : Color.white;
            }
            for (int i = 0; i < mats.Length; i++)
            {
                _bodyRenderer.GetPropertyBlock(_propBlock, i);
                Color c = _baseColorsByMaterial[i] * baseTint; c.a = _baseColorsByMaterial[i].a;
                _propBlock.SetColor("_BaseColor", c);
                _propBlock.SetColor(_emissionColorProperty, emission);
                _bodyRenderer.SetPropertyBlock(_propBlock, i);
            }
            return;
        }

        _bodyRenderer.GetPropertyBlock(_propBlock);
        _propBlock.SetColor(_emissionColorProperty, emission);
        _propBlock.SetColor("emissiveFactor", emission);
        _propBlock.SetColor("_BaseColor", baseTint);
        _propBlock.SetColor("baseColorFactor", baseTint);
        _bodyRenderer.SetPropertyBlock(_propBlock);
    }
    private Color[] _baseColorsByMaterial;

    // AJOUTE (2026-09-16) - DEBUG/TEST uniquement (voir DebugCheats.cs, F8) :
    // invincibilite du boss actif, pour observer tranquillement un combat/
    // pattern sans qu'il ne meure avant d'avoir vu ce qu'on veut tester (ex.
    // l'alternance des mini-boss invoques par le Boss 3). Statique - un seul
    // interrupteur global, coherent avec le fait qu'un seul boss est actif a
    // la fois. Jamais actif en dehors de l'Editeur/d'un build de developpement
    // (DebugCheats.cs se neutralise lui-meme hors de ces contextes).
    public static bool DebugInvincible = false;

    // CORRIGE (2026-09-26) - Destroy() n'est effectif qu'en fin de frame : plusieurs coups (zones, éclairs, cristaux...) reçus
    // dans la même frame après la mort rappelaient Die() -> mort comptée plusieurs fois (BossKillCount, OnBossDied).
    // Invisible en classique, mais en Choc des titans un seul boss tué déclenchait la victoire.
    private bool _deathTriggered = false;

    // AJOUTÉ (2026-10-04) - retour utilisateur : "l'indicateur de dégât on ne le voit pas car le boss est gros, et
    // l'affichage est sous le boss, donc le modèle 3D du boss passe devant l'affichage". `DamageNumberSpawner.Spawn`
    // ajoute +1,5 unité à la position reçue (pensé pour des ennemis normaux, bien plus petits) - sur un boss de
    // plusieurs unités de haut, ça tombe en plein milieu du torse/des jambes, caché par le modèle vu de la caméra
    // top-down du jeu. Calculé UNE SEULE FOIS (pas de GetComponent/bounds à chaque coup) à partir du haut réel du
    // modèle (`_bodyRenderer.bounds`, déjà assigné pour la lueur de charge) : les nombres flottent maintenant
    // au-dessus de la tête du boss, jamais cachés derrière lui vu d'en haut.
    private float? _damageNumberHeight;
    private float DamageNumberHeight()
    {
        if (_damageNumberHeight.HasValue) return _damageNumberHeight.Value;
        float topY = _bodyRenderer != null ? _bodyRenderer.bounds.max.y - transform.position.y : 3.5f;
        _damageNumberHeight = Mathf.Max(1.5f, topY + 0.6f) - 1.5f; // -1,5 pour compenser le +1,5 déjà ajouté par Spawn()
        return _damageNumberHeight.Value;
    }

    // RETIRÉ (2026-10-18, retour utilisateur : "je veux que tu enlève la limite de dégâts qu'on peut infliger au
    // boss 1 2 et 3. Il ne faut pas de limite de dégâts en fait") - le plafond anti-cumul par fenêtre glissante
    // (introduit le 2026-10-06, assoupli le 2026-10-07) limitait encore les builds les plus optimisés ; supprimé
    // entièrement, plus aucune limite sur les dégâts infligés à un boss.
    public virtual void TakeDamage(float damage, Color color = default)
    {
        if (DebugInvincible) return;
        if (_deathTriggered) return;
        if (damage <= 0f) return;

        _currentHealth -= damage;

        if (DamageNumberSpawner.Instance != null)
        {
            Color c = color == default ? DamageNumberSpawner.ColorCritical : color;
            Vector3 spawnPos = transform.position + Vector3.up * DamageNumberHeight();
            DamageNumberSpawner.Instance.Spawn(spawnPos, damage, c, transform, true);
        }

        // MODIFIE (2026-10-07) - un mini-boss invoqué (IsSummoned=true) a sa propre barre, voir GameUI.UpdateMiniBossHP.
        if (!IsSummoned)
            GameUI.Instance.UpdateBossHP(_currentHealth, _maxHealth);
        else
            GameUI.Instance.UpdateMiniBossHP(_currentHealth, _maxHealth);

        if (_currentHealth <= 0)
        {
            _deathTriggered = true;
            Die();
        }
    }

    // AJOUTE (2026-10-07, retour utilisateur : "si on tue le boss 3 alors qu'un mini boss est encore en vie, il
    // ne faut pas lancer le Victory panel tout de suite, il faut abattre le mini boss même si la source est
    // morte") - mise à mort immédiate, sans passer par TakeDamage(). Réservé à ce genre de mise à mort scriptée
    // (voir BossCorruptedSource.Die()), jamais aux dégâts du joueur.
    // Mort forcée par le code (ex. écho tué en même temps que La Source) : pas de coffre d'écho dans ce cas.
    private bool _forcedKill;

    public void ForceKill()
    {
        if (_deathTriggered) return;
        _deathTriggered = true;
        _forcedKill = true;
        _currentHealth = 0f;
        Die();
    }

    protected virtual void Die()
    {
        DestroyTelegraphZone();

        // AJOUTÉ (2026-12-05, demande utilisateur : « animation de mort du boss ») - le dragon n'en avait pas : animation
        // « Death » faite dans Blender (les ailes se replient, il bascule), jouée pendant la séquence BossFX. Le cerf et le
        // Lotus déclenchent la leur dans leur propre Die().
        if (GetType() == typeof(BossBase) && _animator != null && HasAnimatorParam(_animator, "Death"))
        {
            _animator.speed = 1f;   // mort en pleine charge : l'Animator tournait à _chargeAnimSpeed
            _dragonBiting = false;
            if (_hasBiteParam) _animator.SetBool("IsBiting", false);
            _animator.SetTrigger("Death");
        }

        // Choc des titans : aucune récompense (build complet, pas de niveaux).
        if (!GameModes.IsTitans)
        {
            // CORRIGE (2026-09-16) - le pivot des boss est au sol (Y=0),
            // contrairement aux ennemis normaux : les gemmes d'XP spawnaient
            // donc quasiment sous la map, hors de portée du joueur (retour
            // utilisateur). Force Y=1,5, une hauteur ramassable normale.
            Vector3 gemSpawnPos = transform.position;
            gemSpawnPos.y = 1.5f;

            // MODIFIÉ (2026-10-18, diagnostic complet - décision "mort de boss") - un VRAI boss (pas un mini-boss
            // invoqué) ne donne plus de burst d'XP : il fait apparaître un coffre (BossChest) qui accorde 2 vrais
            // tirages de carte complets au ramassage, sans jamais donner d'XP (voir BossChest.cs). Choix retenu
            // pour avoir une récompense fixe et lisible plutôt qu'une XP qui pouvait être "gâchée" (pas de level-up
            // visible) ou au contraire déclencher une cascade de plusieurs cartes peu lisible. Un mini-boss invoqué
            // garde le comportement d'origine (gemmes classiques, discret, cohérent avec un ennemi un peu plus gros).
            if (!IsSummoned)
            {
                if (ObjectPool.Instance != null && DropsChest)
                {
                    GameObject chestGO = ObjectPool.Instance.Get("BossChest", gemSpawnPos, Quaternion.identity);
                    BossChest chest = chestGO != null ? chestGO.GetComponent<BossChest>() : null;
                    if (chest != null) chest.Init(gemSpawnPos.y, delay: ChestDelay);
                }
            }
            // AJOUTÉ (2026-11-15, retour utilisateur) - écho invoqué par La Source tué par le joueur : petit coffre d'un seul
            // niveau (1 tirage), aussi en Escarmouche. Toujours aucune XP (voir plus bas).
            else if (!_forcedKill && ObjectPool.Instance != null)
            {
                GameObject chestGO = ObjectPool.Instance.Get("BossChest", gemSpawnPos, Quaternion.identity);
                BossChest chest = chestGO != null ? chestGO.GetComponent<BossChest>() : null;
                if (chest != null) chest.Init(gemSpawnPos.y, MiniBossChestPicks, 0.75f, ChestDelay);
            }
            // Mini-boss sans XP (SetXPValue(0) sans fraction de barre, voir BossCorruptedSource.InitSummonedBoss).
            else if (XPGemSpawner.Instance != null && (_xpValue > 0f || _xpBarFraction > 0f))
            {
                float xpReward = _xpValue;
                // Mini-boss invoqué : récompense = fraction de la barre d'XP du niveau ACTUEL, lue à la mort
                if (_xpBarFraction > 0f && XPSystem.Instance != null)
                    xpReward = XPSystem.Instance.XPToNextLevel * _xpBarFraction;

                // RETIRÉ (2026-10-21, retour utilisateur : voir le commentaire détaillé dans EnemyBase.Die()) - le
                // ralentissement global passe maintenant par le coût des niveaux (XPSystem._baseXP/XPToNextLevel),
                // plus par une réduction de la récompense elle-même - d'autant que `xpReward` ici est DÉJÀ calculée
                // à partir de `XPToNextLevel` (ligne au-dessus), donc elle suit automatiquement la nouvelle courbe
                // sans rien y ajouter.
                XPGemSpawner.Instance.SpawnGems(gemSpawnPos, xpReward);
            }
        }

        GameManager.Instance.AddKill();
        MetaProgressionManager.Instance.AddBossGold(_goldValue); // réduit en Ruée / Choc des titans (voir AddBossGold)

        if (!IsSummoned && GameManager.Instance != null)
            GameManager.Instance.AddBossKill();
        if (!IsSummoned) Grimoire.DiscoverBoss(this, Loc.T(_bossName));   // 1re victoire sur ce boss : entrée du Grimoire + prime

        if (!IsSummoned)
        {
            PadRumble.Pulse(0.9f, 0.5f, 0.6f);   // manette : le boss tombe
            GameUI.Instance.HideBossHP();   // (Choc des titans : ne masque la barre qu'à la mort du dernier titan, voir GameUI)
            WaveManager.Instance.OnBossDied();

            // AJOUTE - revient a la musique normale de la scene a la mort du
            // boss, meme filtre !IsSummoned que le reste de ce bloc.
            // Choc des titans : seulement quand le dernier des 3 boss tombe.
            if (MusicStarter.Instance != null && (!GameModes.IsTitans || WaveManager.Instance.TitansRemaining <= 0))
                MusicStarter.Instance.RevertToDefault();

            // AJOUTE - notifie le systeme de defis (chrono "Eclair" + compteur
            // de boss vaincus pour "Double Chasse").
            if (ChallengeManager.Instance != null)
                ChallengeManager.Instance.NotifyBossDefeated();

            // MODIFIÉ (2026-10-01) - le soin n'est donné que si _healPlayerOnDeath est coché sur ce boss
            // (décoché sur le boss 3 : inutile de soigner le joueur juste avant l'écran de Victoire).
            if (_healPlayerOnDeath)
            {
                HealthSystem playerHP = GameObject.FindWithTag("Player")?.GetComponent<HealthSystem>();
                if (playerHP != null)
                {
                    // CORRIGE (2026-10-16, audit) - Heal() attend un POURCENTAGE (0..1) : lui passer MaxHealth * 0.5
                    // (ex. 150) soignait 150 x MaxHealth, donc toujours 100 %. On passe directement 0.5 ;
                    // healAmount reste en PV pour le chiffre vert affiché.
                    float healAmount = playerHP.MaxHealth * 0.5f;
                    playerHP.Heal(0.5f);

                    if (DamageNumberSpawner.Instance != null)
                    {
                        DamageNumberSpawner.Instance.Spawn(
                            playerHP.transform.position,
                            healAmount,
                            Color.green
                        );
                    }
                }
            }
        }
        else
        {
            // AJOUTE (2026-10-07) - un mini-boss invoqué masque sa propre barre à sa mort (jamais celle du boss
            // principal, qui garde la sienne tant que la Source elle-même n'est pas morte).
            GameUI.Instance.HideMiniBossHP();
        }

        FinishDeath();
    }

    private float DeathDuration => IsSummoned ? _deathSequenceDuration * 0.6f : _deathSequenceDuration;
    // le coffre surgit quand les éclats retombent, juste après l'explosion finale
    private float ChestDelay => _deathSequenceEnabled ? DeathDuration + 0.3f : 0f;

    // AJOUTÉ (2026-10-03) - toute la logique de jeu de la mort (XP, or, victoire, musique, défis, soin) s'est déjà
    // exécutée dans Die() : ce qui suit ne concerne QUE le visuel. Le boss reste en place pendant la séquence mais
    // devient totalement inoffensif (script coupé, coroutines arrêtées, colliders désactivés, retiré de la liste des
    // cibles), puis BossFX le détruit au moment de l'explosion finale.
    private void FinishDeath()
    {
        if (!_deathSequenceEnabled)
        {
            Destroy(gameObject);
            return;
        }

        StopAllCoroutines();
        enabled = false;
        _contactDamageSuppressed = true;

        Rigidbody rb = GetComponent<Rigidbody>();
        if (rb != null) rb.isKinematic = true;

        foreach (Collider c in GetComponentsInChildren<Collider>())
            c.enabled = false;

        // Plus ciblable par les armes à visée automatique.
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
            if (t.CompareTag("Enemy")) t.gameObject.tag = "Untagged";

        float duration = DeathDuration;
        BossFX.PlayDeath(
            transform,
            ComputeFxRadius(),
            _deathFxColor,
            duration,
            _deathSlowMotion && !IsSummoned,
            _bodyRenderer,
            _emissionColorProperty,
            Color.Lerp(_deathFxColor, Color.white, 0.5f));
    }

    // Rayon des effets (arrivée / mort) déduit automatiquement de la taille visible du boss : pas de réglage par boss.
    protected float ComputeFxRadius()
    {
        Bounds bounds = new Bounds(transform.position, Vector3.zero);
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
            bounds.Encapsulate(r.bounds);

        float radius = Mathf.Clamp(Mathf.Max(bounds.extents.x, bounds.extents.z), 1.5f, 7f);
        return IsSummoned ? radius * 0.7f : radius;
    }

    protected virtual void OnDestroy()
    {
        DestroyTelegraphZone();
    }

    // AJOUTE (2026-09-16) - permet a une sous-classe de suspendre temporairement
    // les degats de CONTACT generiques (ci-dessous) pendant un deplacement
    // rapide deja telegraphie par ailleurs (ex. la Frappe du Boss 3, qui
    // affiche un cercle rouge au point d'ARRIVEE puis inflige ses propres
    // degats d'impact explicites une fois sur place) - retour utilisateur :
    // sans ca, le corps du boss inflige AUSSI des degats de contact tout le
    // long de sa trajectoire (avant meme d'arriver), donc une zone de degats
    // reelle plus large que ce que montre le seul cercle d'avertissement au
    // point B. Chaque attaque doit avoir un tell fiable (regle deja etablie
    // sur Golem/Sanglier/Cerf/ce boss meme, voir l'en-tete du fichier) - un
    // trajet non-telegraphie qui blesse casse cette regle.
    protected bool _contactDamageSuppressed = false;

    // Un boss dont les dégâts viennent d'une attaque animée (morsure du Cerf) coupe le contact du corps pendant ce temps.
    // Dragon (_biteAttack) : jamais de dégâts de contact du corps (2026-12-05, retour utilisateur) - morsure, charge, tirs.
    protected virtual bool BodyContactMuted => _biteAttack;

    protected virtual void OnTriggerEnter(Collider other)
    {
        if (_contactDamageSuppressed || BodyContactMuted) return;
        // MODIFIÉ (2026-10-27, hitbox des boss) - contact uniquement si le joueur touche vraiment le corps (le collider
        // est la boîte qui l'englobe, voir BossBodyShape).
        if (other.CompareTag("Player") && IsOnBody(other.transform.position, PlayerContactRadius))
        {
            other.TryGetComponent(out HealthSystem health);
            // MODIFIE - precise "boss" comme source du degat, pour le message
            // d'ambiance contextuel du Game Over.
            if (health != null)
                health.TryTakeContactDamage(_contactDamage * GameModes.EnemyDamageScale, _contactDamageCooldown, "boss");
        }
    }

    protected virtual void OnTriggerStay(Collider other)
    {
        if (_contactDamageSuppressed || BodyContactMuted) return;
        if (other.CompareTag("Player") && IsOnBody(other.transform.position, PlayerContactRadius))
        {
            other.TryGetComponent(out HealthSystem health);
            if (health != null)
                health.TryTakeContactDamage(_contactDamage * GameModes.EnemyDamageScale, _contactDamageCooldown, "boss");
        }
    }

    public void InitWithReducedHP(float percent)
    {
        _currentHealth = _maxHealth * percent;
    }

    // PV absolus (mini-boss invoqués en Choc des titans : leurs PV suivent ceux des titans, pas ceux du classique).
    public void InitWithHealth(float health)
    {
        _currentHealth = Mathf.Max(1f, health);
    }

    // PV max ET courants imposés (mini-boss du boss 3 en Classique/Sans fin, voir BossCorruptedSource.InitSummonedBoss) :
    // la barre de vie du mini-boss part pleine, contrairement à InitWithReducedHP qui ne touche qu'aux PV courants.
    public void InitSummonedHealth(float health)
    {
        _maxHealth = Mathf.Max(1f, health);
        _currentHealth = _maxHealth;
    }

    public void SetXPValue(float value)
    {
        _xpValue = value;
    }

    // AJOUTÉ (2026-10-27, refonte de l'économie) - mini-boss du boss 3 sans or (voir BossCorruptedSource.InitSummonedBoss).
    public void SetGoldValue(int value)
    {
        _goldValue = Mathf.Max(0, value);
    }

    // AJOUTE (2026-09-24) - > 0 : l'XP donnée à la mort vaut cette fraction de la barre d'XP du niveau en cours
    // (au lieu de _xpValue). Utilisé par les mini-boss du boss 3 (0.5 = la moitié de la barre).
    private float _xpBarFraction = 0f;
    public void SetXPBarFraction(float fraction)
    {
        _xpBarFraction = fraction;
    }
}