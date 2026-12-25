using UnityEngine;
using System.Collections;
using System.Collections.Generic;

/// <summary>
/// Boss final — La Source Corrompue.
/// Design : un colossal serpent de mana corrompue, ANCRÉ à son rift (ne "marche" jamais
/// classiquement). Toutes ses attaques suivent une machine à séquence (une seule à la fois,
/// avec windup + fenêtre "safe" entre chaque) au lieu de timers indépendants qui se chevauchaient
/// dans la version précédente. Chaque attaque a un tell visuel, cohérent avec la règle établie
/// sur Golem/Sanglier/Cerf.
///
/// Contrainte animation (Mesh2Motion) : seulement 6 clips disponibles — Idle, SideWinding,
/// Death, Coiled, Bite, Dance. Chacun est réutilisé pour plusieurs attaques distinctes plutôt
/// que d'avoir un clip dédié par attaque (budget anim limité, cf. deadline 1 mois).
///
/// MODIFIÉ (2026-10-03) : tous les signaux d'attaque au sol sont maintenant construits en code
/// (GroundTelegraphFX / SummonPortalFX) au lieu de prefabs de cercle. Les anciens champs prefab sont
/// conservés (obsolètes, peuvent rester vides) pour ne pas casser la sérialisation du prefab du boss.
/// </summary>
public class BossCorruptedSource : BossBase
{
    private enum AttackType { CrystalPulse, RearingStrike, CorruptionWave, Summon, Implosion }

    // NOTE : Le champ _animator est déjà déclaré et géré dans BossBase.
    // Le redéclarer ici provoquait une erreur de sérialisation (CS0108 / champ dupliqué).

    [Header("Ancrage / Rift")]
    [SerializeField] private float _anchorLeashRadius = 6f; // distance max avant de devoir se repositionner

    [Header("Cristaux orbitaux — Pulse")]
    [SerializeField] private GameObject _crystalPrefab;
    [SerializeField] private int _crystalCount = 6;
    // MODIFIÉ (2026-12-08) - rayon en MÈTRES DU MONDE : le boss est agrandi x5, l'ancien rayon local (3) les envoyait à 15 m,
    // loin du lotus et souvent hors écran. Converti en rayon local via l'échelle du boss (CrystalLocalRadius).
    [SerializeField] private float _crystalOrbitRadius = 7f;
    [SerializeField] private float _crystalOrbitSpeedIdle = 20f;
    [SerializeField] private float _crystalOrbitSpeedCharging = 180f;
    [SerializeField] private float _pulseWindupDuration = 1.2f;
    [SerializeField] private int _pulseVolleyCount = 4;
    [SerializeField] private float _pulseVolleyInterval = 0.25f;

    [Header("Frappe (Coiled -> Slither -> Bite)")]
    [SerializeField] private float _rearWindupDuration = 1.4f;
    [SerializeField] private float _strikeLungeDistance = 9f;
    [SerializeField] private float _strikeLungeSpeed = 22f;
    [SerializeField] private float _strikeImpactRadius = 2.5f;
    [SerializeField] private float _strikeDamage = 30f;
    // AJOUTÉ (2026-11-27, Lotus - retour utilisateur : « vu la taille du boss et de sa mare on se perd, il faut le rendre
    // moins mobile ») - délai minimum entre deux Frappes ; pendant ce délai, une autre attaque est choisie à la place.
    [SerializeField] private float _strikeCooldown = 10f;
    private float _lastStrikeTime = -999f;
    [Tooltip("Couleur du signal de la Frappe (zone d'impact au sol).")]
    [SerializeField] private Color _strikeTelegraphColor = new Color(1f, 0.28f, 0.18f, 1f);

    [Header("Vague de Corruption (ex Slow Wave)")]
    [SerializeField] private float _waveExpandSpeed = 6f;
    [SerializeField] private float _waveMaxRadius = 9f;
    [SerializeField] private float _slowDuration = 3f;
    [SerializeField] private float _slowMultiplier = 0.4f;
    [Tooltip("Couleur de l'onde de la Vague de Corruption.")]
    [SerializeField] private Color _waveColor = new Color(0.62f, 0.28f, 1f, 1f);

    [Header("Repositionnement Slither — Phase 2 uniquement")]
    [SerializeField] private float _diveCheckInterval = 4f;
    [SerializeField] private float _repositionTelegraphDuration = 0.6f; // fissures avant le départ
    [SerializeField] private float _repositionTravelDuration = 1f;
    [SerializeField] private GameObject _resurfaceBurstPrefab;
    [SerializeField] private float _resurfaceBurstRadius = 3f;
    [SerializeField] private float _resurfaceBurstDamage = 15f;
    [Tooltip("Distance au joueur à laquelle la fleur s'arrête quand elle se rapproche (elle ne fonce plus sur lui)")]
    [SerializeField] private float _repositionStopDistance = 10f;

    [Header("Invocation d'échos corrompus")]
    [SerializeField] private GameObject _miniBoss1Prefab;
    [SerializeField] private GameObject _miniBoss2Prefab;
    [SerializeField] private float _summonWindupDuration = 2f;
    [SerializeField] private float _summonedVisualScale = 0.75f; // MODIFIÉ — remplace _miniBossVisualChildName, était 0.6f codé en dur
    // AJOUTE (2026-09-15) - delai minimum entre deux Invocations : avant,
    // seule la presence d'un mini-boss VIVANT bloquait un nouveau Summon
    // (voir ChooseNextAttack) - des qu'il mourait, rien n'empechait un
    // NOUVEAU Summon d'etre retire tres vite (le windup de 2s + la fenetre
    // "safe" de 1.5-2.5s suffisaient), donnant l'impression d'un mini-boss
    // qui "respawn" en boucle (retour utilisateur). Applique en plus de
    // MiniBossAlive, pas a la place.
    [SerializeField] private float _minSummonInterval = 25f;
    private float _lastSummonRealTime = -999f;

    // AJOUTÉ (2026-11-15, retour utilisateur : « un délai de 15 s quand on tue un mini boss avant qu'il y ait une probabilité
    // que ça respawn ») - aucune invocation (tirée au sort OU garantie à mi-vie) moins de 15 s après la disparition d'un écho.
    [SerializeField] private float _summonDelayAfterMiniDeath = 15f;
    private float _miniBossGoneTime = -999f;
    private bool _miniBossTracked;
    private bool SummonCooldownAfterMini => Time.time - _miniBossGoneTime < _summonDelayAfterMiniDeath;

    // AJOUTÉ (2026-10-01) - retour utilisateur : l'ancien cercle violet "ressemblait à un bug de cercle aléatoire".
    // Le nouvel effet (cercle runique qui grandit et tourne, halo, étincelles, anneau qui se resserre, pilier de lumière,
    // éclat à l'apparition) est construit par SummonPortalFX ; le mini-boss, lui, émerge en grandissant.
    [Header("Invocation — effet visuel (SummonPortalFX)")]
    [Tooltip("Rayon (en unités monde) du cercle d'invocation. Plus il est grand, plus on voit de loin où le mini-boss va apparaître.")]
    [SerializeField] private float _summonCircleRadius = 3.5f;
    [Tooltip("FACULTATIF. Image du cercle runique (blanc sur fond noir, Alpha Source = From Gray Scale). Vide = cercle généré par le code.")]
    [SerializeField] private Sprite _summonRuneSprite;
    [Tooltip("Couleur de l'effet (violet corrompu par défaut).")]
    [SerializeField] private Color _summonColor = new Color(0.62f, 0.28f, 1f, 1f);
    [Tooltip("Durée (secondes) pendant laquelle le mini-boss grandit de rien à sa taille réelle en apparaissant.")]
    [SerializeField] private float _summonedEmergeDuration = 0.35f;

    [Header("Implosion — signature Phase 2 (Dance)")]
    [SerializeField] private float _implosionPullDuration = 1.5f;   // durée de l'alerte d'implosion (plus d'attraction pendant)
    // AJOUTÉ (2026-12-25, retour utilisateur : « une zone warning plus grande avant, qui se lance rapidement et attire le joueur
    // vers la source de quelques mètres, puis le warning d'implosion ») - 1er temps de l'Implosion.
    [SerializeField] private float _implosionLureRadius = 26f;       // grande zone d'attraction
    [SerializeField] private float _implosionLureWarn = 0.55f;       // alerte courte
    [SerializeField] private float _implosionLureDistance = 4f;      // mètres d'attraction vers le cœur
    [SerializeField] private float _implosionLureTime = 0.25f;
    [SerializeField] private float _implosionLureMinDistance = 7f;   // jamais tiré plus près que ça du centre
    [SerializeField] private float _implosionRadius = 10f;
    [SerializeField] private float _implosionDamage = 40f;
    [Tooltip("Couleur du signal de l'Implosion.")]
    [SerializeField] private Color _implosionColor = new Color(0.78f, 0.22f, 1f, 1f);

    [Header("Rythme du pattern")]
    [SerializeField] private float _minSafeWindow = 1.5f;
    [SerializeField] private float _maxSafeWindow = 2.5f;

    [Header("Rotation")]
    [SerializeField] private float _bodyRotationSpeed = 150f; // degrés/seconde

    [Header("Phase 2")]
    [SerializeField] private float _phase2Threshold = 0.5f;

    private bool _isPhase2 = false;
    private bool _isAttacking = false;
    private bool _isRepositioning = false;
    private bool _lockRotation = false; // true pendant les mouvements directionnels (Frappe, repositionnement)

    private GameObject[] _crystals;
    private float _crystalAngle = 0f;

    private PlayerController _cachedPlayerController;
    private Rigidbody _cachedPlayerRigidbody;

    private List<AttackType> _phase1Pool;
    private List<AttackType> _phase2Pool;
    private AttackType _lastAttack = AttackType.CrystalPulse;

    private GameObject _activeMiniBossInstance = null;
    private bool MiniBossAlive => _activeMiniBossInstance != null;


    protected override void Start()
    {
        base.Start();
        _bossName = "La Source Corrompue";
        // MODIFIE - _maxHealth n'est plus codé en dur ici : il vient du prefab
        // (125000, valeur du rescale ×10). L'ancienne ligne _maxHealth = 12500f
        // écrasait le prefab et donnait au boss final MOINS de PV que le boss 1
        // (20000) ou le boss 2 (50000). _currentHealth est déjà initialisé à
        // _maxHealth par base.Start(), pas besoin de le refaire ici.
        // MODIFIÉ (2026-10-24, retour utilisateur : "le boss 3 n'a pas assez de vie") - prefab 180000 -> 250000
        // (+39 %, tous paliers ; x2 en Apocalyptique via DifficultyTiers.BossHealthMultiplier = 500000). Les
        // échos invoqués gardent leurs propres PV (prefabs des Boss 1/2), ils ne dépendent pas de cette valeur.
        _moveSpeed = 0f; // ancrée au rift — ne "marche" jamais (override volontaire du prefab, qui porte 4)

        if (_playerTransform != null)
        {
            _cachedPlayerController = _playerTransform.GetComponent<PlayerController>();
            _cachedPlayerRigidbody = _playerTransform.GetComponent<Rigidbody>();
        }

        // MODIFIÉ (2026-12-25, retour utilisateur : « implosion bien plus fréquente ») - dès la phase 1, et deux fois dans le tirage
        // de la phase 2.
        _phase1Pool = new List<AttackType> { AttackType.CrystalPulse, AttackType.RearingStrike, AttackType.CorruptionWave, AttackType.Implosion };
        _phase2Pool = new List<AttackType> { AttackType.CrystalPulse, AttackType.RearingStrike, AttackType.CorruptionWave, AttackType.Summon, AttackType.Implosion, AttackType.Implosion };

        SpawnCrystals();
        StartCoroutine(AttackPatternLoop());
        // RETIRÉ (2026-12-25, retour utilisateur : « enlever l'attaque Poursuite », le combat se joue maintenant dans l'arène) -
        // LeashWatcher / RepositionSlither ne sont plus lancés (sa petite zone rouge au trajet d'1 s fixe paraissait parfois lente).
    }

    protected override void Update()
    {
        if (_playerTransform == null) return;
        if (GameManager.Instance == null) return;
        if (GameManager.Instance.IsGameOver || GameManager.Instance.IsPaused) return;

        HandleCrystalOrbitVisual();
        CheckPhase2();
        RotateTowardsPlayer();

        if (MiniBossAlive && _activeMiniBossInstance.activeInHierarchy == false)
            _activeMiniBossInstance = null;
        if (_miniBossTracked && !MiniBossAlive)
        {
            _miniBossTracked = false;
            _miniBossGoneTime = Time.time;
        }
    }

    // Pas de mouvement classique : le seul déplacement du corps passe par le repositionnement Slither.
    protected override void HandleMovement() { }

    // Rotation continue vers le joueur, sauf pendant les mouvements directionnels (Frappe, repositionnement)
    // où la direction est volontairement figée au moment du windup — cohérent avec le principe
    // d'attaque "committed" déjà établi sur le Cerf. Rotation en Slerp continu, jamais de bascule
    // binaire par seuil (cf. le bug de tremblement identifié sur les autres ennemis).
    private void RotateTowardsPlayer()
    {
        if (_lockRotation) return;
        if (_playerTransform == null) return;

        Vector3 dir = AimTarget.position - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.001f) return;

        Quaternion targetRot = Quaternion.LookRotation(dir);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, _bodyRotationSpeed * Time.deltaTime);
    }

    // ---------- MACHINE À SÉQUENCE ----------
    private IEnumerator AttackPatternLoop()
    {
        yield return new WaitForSeconds(2f); // laisse le temps au joueur de voir le boss émerger

        while (_currentHealth > 0f)
        {
            if (GameManager.Instance == null || GameManager.Instance.IsGameOver)
                yield break;

            if (GameManager.Instance.IsPaused || _isRepositioning)
            {
                yield return null;
                continue;
            }

            List<AttackType> pool = _isPhase2 ? _phase2Pool : _phase1Pool;
            AttackType next = ChooseNextAttack(pool);

            yield return StartCoroutine(RunAttack(next));

            // MODIFIÉ (2026-10-21, retour utilisateur : "le délai entre chaque attaques") - fenêtre de récupération
            // raccourcie par _difficultyAttackSpeedMultiplier (BossBase) - le Boss 3 n'a pas de _chargeCooldown
            // classique (HandleCharge/HandleShooting vidées, sa propre machine à séquence ci-dessus fait office de
            // cadence), donc appliqué directement ici sur sa fenêtre "safe" entre 2 attaques.
            float safeWindow = Random.Range(_minSafeWindow, _maxSafeWindow) / _difficultyAttackSpeedMultiplier;
            yield return new WaitForSeconds(safeWindow);
        }
    }

    protected override bool DropsChest => false;

    // AJOUTÉ (2026-11-08, retour utilisateur : "dans tous les cas il fait spawn un mini boss quand il est à la moitié de sa
    // vie") - invocation garantie, prioritaire sur le tirage et sur le délai minimum. Si un mini-boss est encore en vie à
    // ce moment-là, elle a lieu dès qu'il disparaît.
    private bool _halfLifeSummonDone;

    private AttackType ChooseNextAttack(List<AttackType> pool)
    {
        if (!_halfLifeSummonDone && _currentHealth <= _maxHealth * 0.5f && !MiniBossAlive && !SummonCooldownAfterMini)
        {
            _halfLifeSummonDone = true;
            _lastSummonRealTime = Time.time;
            _lastAttack = AttackType.Summon;
            return AttackType.Summon;
        }

        AttackType choice;
        int guard = 0;
        do
        {
            choice = pool[Random.Range(0, pool.Count)];
            guard++;
        } while (choice == _lastAttack && guard < 10); // évite deux fois la même attaque d'affilée

        if (choice == AttackType.Implosion && MiniBossAlive)
            choice = AttackType.CrystalPulse;
        if (choice == AttackType.Summon && (MiniBossAlive || SummonCooldownAfterMini || Time.time - _lastSummonRealTime < _minSummonInterval))
            choice = AttackType.RearingStrike;
        if (choice == AttackType.RearingStrike && Time.time - _lastStrikeTime < _strikeCooldown)
            choice = _lastAttack == AttackType.CrystalPulse ? AttackType.CorruptionWave : AttackType.CrystalPulse;

        if (choice == AttackType.Summon)
            _lastSummonRealTime = Time.time;

        _lastAttack = choice;
        return choice;
    }

    private IEnumerator RunAttack(AttackType type)
    {
        _isAttacking = true;
        switch (type)
        {
            case AttackType.CrystalPulse: yield return StartCoroutine(CrystalPulseAttack()); break;
            case AttackType.RearingStrike: yield return StartCoroutine(RearingStrikeAttack()); break;
            case AttackType.CorruptionWave: yield return StartCoroutine(CorruptionWaveAttack()); break;
            case AttackType.Summon: yield return StartCoroutine(SummonAttack()); break;
            case AttackType.Implosion: yield return StartCoroutine(ImplosionAttack()); break;
        }
        _isAttacking = false;
    }

    // ---------- CRYSTAL PULSE ----------
    // Coiled (charge) puis plusieurs salves synchronisées successives, au lieu d'un tir unique
    // trop faible. Chaque salve retire la position ACTUELLE du joueur (pas figée au windup),
    // donc rester mobile pendant l'attaque ne désamorce plus complètement les tirs suivants.
    private IEnumerator CrystalPulseAttack()
    {
        if (_animator != null) _animator.SetBool("IsCoiling", true);

        yield return new WaitForSeconds(_pulseWindupDuration);

        if (_animator != null) _animator.SetBool("IsCoiling", false);

        for (int volley = 0; volley < _pulseVolleyCount; volley++)
        {
            if (_crystals != null)
            {
                foreach (GameObject crystal in _crystals)
                {
                    if (crystal == null) continue;
                    Vector3 dirToPlayer = (AimTarget.position - crystal.transform.position).normalized;
                    dirToPlayer.y = 0f;

                    GameObject projectileGO = ObjectPool.Instance.Get("EnemyProjectile", crystal.transform.position, Quaternion.identity);
                    if (projectileGO == null) continue;

                    projectileGO.TryGetComponent(out EnemyProjectile projectile);
                    if (projectile != null) { projectile.Init(dirToPlayer, "boss"); projectile.SetLook(BossProjectileLook); }
                }
            }

            yield return new WaitForSeconds(_pulseVolleyInterval);
        }

        yield return new WaitForSeconds(0.3f);
    }

    // ---------- FRAPPE (Coiled -> Slither -> Bite) ----------
    // Se love (tell), vise la position du joueur au moment du windup (comme le saut du Cerf),
    // glisse rapidement jusqu'à l'impact, puis mord.
    // MODIFIÉ (2026-10-03) : le cercle rouge est maintenant une zone de danger animée (GroundTelegraphFX) : contour complet
    // visible dès le début (rayon réel de l'impact), remplissage qui grandit avec le windup, éclat à l'impact.
    // Distance de la tête devant le pivot, à plat (0 si le modèle n'a pas d'os « head »).
    private Transform _headBone;
    [Tooltip("Décaler le point d'impact de la Frappe de la portée de la tête (serpent). Faux pour l'Archonte.")]
    [SerializeField] private bool _strikeFromHead = false;
    private float HeadForwardDistance()
    {
        // AJOUTÉ (2026-11-26, Archonte) - la tête de l'Archonte est au-dessus de son pivot (pas de long cou comme le
        // serpent) et le modèle est penché vers la caméra (BossCameraTilt) : la mesurer fausserait la portée de la Frappe.
        if (!_strikeFromHead) return 0f;
        if (_headBone == null)
            foreach (Transform t in GetComponentsInChildren<Transform>())
                if (t.name == "head") { _headBone = t; break; }
        if (_headBone == null) return 0f;
        Vector3 d = _headBone.position - transform.position; d.y = 0f;
        return Mathf.Max(0f, Vector3.Dot(d, transform.forward));
    }

    private const float BiteSnapDelay = 0.63f;   // 0,45 x 1,4 s (Blender/lotus_rig.py, clip_bite)

    private IEnumerator RearingStrikeAttack()
    {
        _lockRotation = true;
        if (_animator != null) _animator.SetBool("IsCoiling", true);

        Vector3 targetPos = AimTarget.position;
        Vector3 dir = (targetPos - transform.position).normalized;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f) dir = transform.forward;
        Quaternion targetRot = Quaternion.LookRotation(dir);

        // CORRIGE (2026-10-16, audit) - le point d'impact n'était pas borné : près du bord, le boss pouvait plonger hors
        // de la zone de jeu. Borné ici, et le lunge plus bas va EXACTEMENT à ce point (cercle affiché = vrai impact).
        // MODIFIÉ (2026-11-25, Serpent de la Faille) - le pivot du boss est au MILIEU de son corps (28 m) et non plus à sa
        // tête : le cercle est posé à _strikeLungeDistance DEVANT LA TÊTE, et la ruée amène la tête dessus (voir endPos).
        float headDist = HeadForwardDistance();
        // MODIFIÉ (2026-11-27, Lotus - « il faut adapter la zone cible de son dash ») - la fleur fait ~12 m : le cercle
        // n'est plus un petit point 9 m devant, c'est l'endroit EXACT où le centre de la fleur atterrit (rayon
        // _strikeImpactRadius ~ la taille de son cœur), et la ruée ne dépasse jamais le joueur.
        _lastStrikeTime = Time.time;
        float flatDist = Vector3.Distance(new Vector3(targetPos.x, 0f, targetPos.z), new Vector3(transform.position.x, 0f, transform.position.z));
        float lunge = Mathf.Clamp(flatDist, 3f, _strikeLungeDistance);
        Vector3 impactPos = MapBoundaryUtils.ClampToZone(transform.position + dir * (headDist + lunge));
        GroundTelegraphFX telegraph = GroundTelegraphFX.Spawn(impactPos, _strikeImpactRadius, _strikeTelegraphColor, GroundTelegraphFX.Style.Zone);
        Track(telegraph.gameObject);

        // la préparation est raccourcie du temps que les pétales mettent à claquer après l'atterrissage : l'alerte totale
        // avant les dégâts ne change pas
        float windup = Mathf.Max(0.5f, _rearWindupDuration - BiteSnapDelay);
        float t = 0f;
        while (t < windup)
        {
            t += Time.deltaTime;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, _bodyRotationSpeed * 2f * Time.deltaTime);
            if (telegraph != null) telegraph.SetProgress(t / windup);
            yield return null;
        }

        transform.rotation = targetRot; // aligne parfaitement avant le lunge, même si le windup était un peu court

        if (_animator != null)
        {
            _animator.SetBool("IsCoiling", false);
            _animator.SetTrigger("Slither");
        }

        Vector3 startPos = transform.position;
        // la tête (headDist devant le pivot) arrive sur le cercle : le pivot s'arrête headDist en deçà
        Vector3 endPos = new Vector3(impactPos.x - dir.x * headDist, startPos.y, impactPos.z - dir.z * headDist);
        float lungeElapsed = 0f;
        // MODIFIÉ (2026-10-21, retour utilisateur : "vitesse de déplacement") - le Boss 3 est ancré (_moveSpeed=0,
        // "ne marche jamais"), sa seule notion de "déplacement" est la ruée de la Frappe : _difficultySpeedMultiplier
        // (BossBase) y accélère la vitesse de la ruée, équivalent le plus proche pour ce boss.
        float lungeDuration = Mathf.Max(0.05f, Vector3.Distance(startPos, endPos) / (_strikeLungeSpeed * _difficultySpeedMultiplier));

        // MODIFIE (2026-09-16) - retour utilisateur : le corps du boss
        // infligeait aussi des degats de CONTACT generiques tout le long du
        // trajet A->B (voir BossBase.OnTriggerEnter/Stay), en plus des degats
        // d'impact explicites ci-dessous - la zone reelle touchee etait donc
        // plus large que le seul cercle rouge affiche au point B. Suspendu
        // pendant le trajet : seuls les degats d'impact (OverlapSphere sur
        // endPos, meme rayon que le cercle) comptent desormais, exactement la
        // zone telegraphiee.
        _contactDamageSuppressed = true;
        while (lungeElapsed < lungeDuration)
        {
            lungeElapsed += Time.deltaTime;
            transform.position = Vector3.Lerp(startPos, endPos, lungeElapsed / lungeDuration);
            if (telegraph != null) telegraph.SetProgress(1f);
            yield return null;
        }
        // MODIFIÉ (2026-11-28) - dégâts au claquement des pétales (45 % du clip « Bite »), pas à l'atterrissage
        if (_animator != null) _animator.SetTrigger("Bite");
        yield return new WaitForSeconds(BiteSnapDelay);
        _contactDamageSuppressed = false;
        if (telegraph != null) telegraph.Impact();

        Collider[] hits = Physics.OverlapSphere(new Vector3(impactPos.x, endPos.y, impactPos.z), _strikeImpactRadius);
        foreach (Collider hit in hits)
        {
            if (hit.CompareTag("Player"))
            {
                hit.TryGetComponent(out HealthSystem health);
                if (health != null) health.TakeDamage(_strikeDamage * GameModes.EnemyDamageScale, "boss"); // CORRIGE (2026-10-16, audit) : multiplicateur sans fin + cause "boss"
            }
        }

        _lockRotation = false;
        yield return new WaitForSeconds(0.4f); // recovery avant la prochaine attaque
    }

    // ---------- CORRUPTION WAVE (ex Slow Wave) ----------
    // Onde visible qui grandit au sol avant d'appliquer le ralentissement.
    // MODIFIÉ (2026-10-03) : onde animée (GroundTelegraphFX, style Wave) à la place du prefab d'anneau.
    private IEnumerator CorruptionWaveAttack()
    {
        if (_animator != null) _animator.SetBool("IsCoiling", true);

        GroundTelegraphFX ring = GroundTelegraphFX.Spawn(transform.position, _waveMaxRadius, _waveColor, GroundTelegraphFX.Style.Wave);
        Track(ring.gameObject);

        float radius = 0f;
        while (radius < _waveMaxRadius)
        {
            radius += _waveExpandSpeed * Time.deltaTime;
            if (ring != null) ring.SetRadius(radius);

            float distToPlayer = Vector3.Distance(_playerTransform.position, transform.position);
            if (distToPlayer <= radius && _cachedPlayerController != null)
            {
                _cachedPlayerController.ApplyTemporarySlow(_slowMultiplier, _slowDuration); // coroutine portée par le JOUEUR : survit à la mort du boss (StopAllCoroutines dans Die) - sinon le ralentissement restait coincé en mode sans fin
                break;
            }
            yield return null;
        }

        if (ring != null) ring.Dismiss();
        if (_animator != null) _animator.SetBool("IsCoiling", false);
    }


    // ---------- REPOSITIONNEMENT SLITHER ----------
    // Remplace le wander aléatoire : si le joueur s'éloigne trop du rift en phase 2,
    // le serpent glisse rapidement (à vue, pas de téléportation/invisibilité) vers une
    // position proche du joueur. Télégraphié par des fissures qui suivent le trajet.
    private IEnumerator LeashWatcher()
    {
        // MODIFIÉ (2026-11-28, retour utilisateur : « quand on s'éloigne trop il ne fait plus son déplacement ») - actif dans les
        // DEUX phases ; contrôle toutes les 0,5 s (avant : à intervalle long, il tombait souvent pendant une attaque), puis
        // _diveCheckInterval secondes de recharge après un déplacement.
        var poll = new WaitForSeconds(0.5f);
        while (_currentHealth > 0f)
        {
            yield return poll;

            if (_isRepositioning || _isAttacking) continue;
            if (GameManager.Instance != null && (GameManager.Instance.IsPaused || GameManager.Instance.IsGameOver)) continue;

            float dist = Vector3.Distance(transform.position, AimTarget.position);
            if (dist > _anchorLeashRadius)
            {
                yield return StartCoroutine(RepositionSlither());
                yield return new WaitForSeconds(_diveCheckInterval);
            }
        }
    }

    private IEnumerator RepositionSlither()
    {
        _isRepositioning = true;
        _lockRotation = true;

        // MODIFIÉ (2026-11-27, Lotus - « quand on est trop loin, il fait une énorme ruée vers le joueur sans qu'on soit
        // prévenu ») - la fleur ne fonce plus SUR le joueur : elle s'arrête à _repositionStopDistance de lui, la zone
        // d'arrivée est affichée au sol pendant tout le temps d'alerte, et son corps ne blesse pas pendant le trajet.
        Vector3 toPlayer = AimTarget.position - transform.position; toPlayer.y = 0f;
        float far = toPlayer.magnitude;
        Vector3 targetPos = transform.position + toPlayer.normalized * Mathf.Max(0f, far - _repositionStopDistance);
        targetPos = MapBoundaryUtils.ClampToZone(new Vector3(targetPos.x, transform.position.y, targetPos.z));
        Vector3 travel = targetPos - transform.position; travel.y = 0f;
        Quaternion targetRot = travel.sqrMagnitude > 0.01f ? Quaternion.LookRotation(travel.normalized) : transform.rotation;
        GroundTelegraphFX arrival = GroundTelegraphFX.Spawn(targetPos, _resurfaceBurstRadius, _strikeTelegraphColor, GroundTelegraphFX.Style.Zone); // même zone que la Frappe
        Track(arrival.gameObject);

        float telegraphElapsed = 0f;
        while (telegraphElapsed < _repositionTelegraphDuration)
        {
            telegraphElapsed += Time.deltaTime;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, _bodyRotationSpeed * 2f * Time.deltaTime);
            if (arrival != null) arrival.SetProgress(telegraphElapsed / _repositionTelegraphDuration);
            yield return null;
        }

        if (_animator != null) _animator.SetTrigger("Slither");
        _contactDamageSuppressed = true;

        Vector3 startPos = transform.position;
        float elapsed = 0f;
        while (elapsed < _repositionTravelDuration)
        {
            elapsed += Time.deltaTime;
            transform.position = Vector3.Lerp(startPos, targetPos, elapsed / _repositionTravelDuration);
            yield return null;
        }

        _contactDamageSuppressed = false;
        if (arrival != null) arrival.Impact();

        if (_resurfaceBurstPrefab != null)
        {
            GameObject burst = Instantiate(_resurfaceBurstPrefab, transform.position, Quaternion.identity);
            Destroy(burst, 1f);
        }

        // AJOUTÉ (2026-10-03) - onde de choc procédurale au point de ressurgissement (même zone que les dégâts).
        ExpandingRingVFX.Spawn(new Vector3(transform.position.x, 0.15f, transform.position.z), _resurfaceBurstRadius,
            new Color(_waveColor.r, _waveColor.g, _waveColor.b, 0.8f), 0.35f);

        Collider[] hits = Physics.OverlapSphere(transform.position, _resurfaceBurstRadius);
        foreach (Collider hit in hits)
        {
            if (hit.CompareTag("Player"))
            {
                hit.TryGetComponent(out HealthSystem health);
                if (health != null) health.TakeDamage(_resurfaceBurstDamage * GameModes.EnemyDamageScale, "boss"); // CORRIGE (2026-10-16, audit) : idem
            }
        }

        _isRepositioning = false;
        _lockRotation = false;
    }

    // ---------- SUMMON (Échos corrompus) ----------
    // MODIFIÉ (2026-10-01) - l'ancien portail (cercle violet simple) est remplacé par SummonPortalFX : cercle runique qui
    // grandit et tourne, halo, étincelles, anneau qui se resserre, pilier de lumière, puis éclat + onde de choc au moment
    // exact où le mini-boss apparaît (Burst). Pendant le windup, le corps du boss brille de plus en plus (même glow que les
    // autres boss, si "Body Renderer" est assigné sur le prefab). Le mini-boss, lui, émerge en grandissant
    // (voir InitSummonedBoss / EmergeRoutine). L'effet est suivi (Track) : détruit si le boss meurt en plein windup.
    // DEBUG/TEST uniquement (même famille que WaveManager.DebugSkipToBoss3/DebugSpawnBossIndex) : déclenche
    // l'invocation d'un mini-boss sans attendre le timer/tirage aléatoire normal de la machine à attaques.
    public void DebugForceSummon()
    {
        StartCoroutine(SummonAttack());
    }

    // DEBUG/TEST uniquement : force _activeMiniBossInstance sans passer par la coroutine SummonAttack (son windup
    // dépend de plusieurs ticks d'Update() réels, peu fiable à piloter depuis un outil externe).
    public void DebugSetMiniBoss(GameObject go)
    {
        _activeMiniBossInstance = go;
    }

    private IEnumerator SummonAttack()
    {
        if (_animator != null) _animator.SetBool("IsCoiling", true);

        // MODIFIÉ (2026-12-25, retour utilisateur : « appel du mini boss à un endroit où la source n'est pas ») - avant : 10 m du
        // joueur VERS la Source, donc souvent sous la fleur. Maintenant : 16 positions à 9 m autour du héros, ramenées dans la
        // zone de jeu (arène comprise) ; on garde celle qui est la plus loin de la Source.
        Vector3 playerPos = AimTarget.position; playerPos.y = 0f;
        Vector3 srcFlat = new Vector3(transform.position.x, 0f, transform.position.z);
        Vector3 spawnPos = playerPos;
        float bestDist = -1f;
        for (int i = 0; i < 16; i++)
        {
            float a = i * Mathf.PI / 8f;
            Vector3 cand = MapBoundaryUtils.ClampToZone(playerPos + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 9f, _summonCircleRadius);
            cand.y = 0f;
            float d = Vector3.Distance(cand, srcFlat);
            if (d > bestDist) { bestDist = d; spawnPos = cand; }
        }

        SummonPortalFX portal = SummonPortalFX.Spawn(spawnPos, _summonCircleRadius, _summonWindupDuration, _summonRuneSprite, _summonColor);
        Track(portal.gameObject);

        float elapsed = 0f;
        while (elapsed < _summonWindupDuration)
        {
            elapsed += Time.deltaTime;
            UpdateGlowEffect(Mathf.Clamp01(elapsed / _summonWindupDuration));
            yield return null;
        }
        UpdateGlowEffect(0f);

        if (portal != null) portal.Burst();
        if (_animator != null) _animator.SetBool("IsCoiling", false);

        // MODIFIE (2026-09-16) - alterne strictement au lieu d'un tirage 50/50
        // (retour utilisateur) : 1ere invocation = echo du Boss 1, 2e = echo
        // du Boss 2, 3e = Boss 1, etc.
        // MODIFIÉ (2026-11-08, retour utilisateur : "1 chance sur 2 par rapport au boss 1 ou 2") - tirage à chaque invocation
        // (avant : alternance stricte, boss 1 puis boss 2).
        GameObject prefabToSpawn = Random.value < 0.5f ? _miniBoss1Prefab : _miniBoss2Prefab;
        if (prefabToSpawn == null) yield break;

        GameObject mini = Instantiate(prefabToSpawn, spawnPos, Quaternion.identity);
        _activeMiniBossInstance = mini;
        _miniBossTracked = true;

        mini.TryGetComponent(out BossBase boss);
        if (boss != null)
        {
            boss.IsSummoned = true;
            StartCoroutine(InitSummonedBoss(boss, 0.3f));
        }
    }

    private IEnumerator InitSummonedBoss(BossBase boss, float percent)
    {
        yield return null;
        if (boss != null)
        {
            // Choc des titans : PV du mini-boss = 30 % de ceux du titan correspondant (Boss 1 ou Boss 2) ; sinon le mini Boss 1
            // (20 000 PV de base) tombait en quelques secondes face à un build complet, contrairement au mini Boss 2 (50 000).
            if (GameModes.IsTitans)
            {
                boss.InitWithHealth(GameModes.TitansBossHealth(boss is BossDeer ? 2 : 1) * percent);
            }
            else
            {
                // CORRIGE (2026-10-11, retour utilisateur : "les mini boss du boss 3 meurent trop rapidement, ils
                // n'ont pas du tout assez de vie, je l'ai tué en 3 sec") - même symptôme que le Choc des Titans
                // ci-dessus (même commentaire), jamais corrigé côté Classique/Sans-fin : ces mini-boss apparaissent
                // à partir de la minute 15 (le combat du Boss 3), un joueur largement plus fort qu'au moment où
                // Boss 1 (20 000 PV, pensé pour la minute 5) ou Boss 2 (PV pensés pour la minute 10) sont
                // normalement affrontés seuls - 30% de ces PV d'origine ne representait donc presque rien.
                // Pourcentage doublé (0.3 -> 0.6) UNIQUEMENT ici (le Choc des Titans, déjà réglé séparément plus
                // haut avec son propre repère de DPS, garde son 0.3 inchangé).
                // MODIFIÉ (2026-10-27, retour utilisateur : "les mini boss du boss 3 n'ont pas du tout assez de point de
                // vie, il faut qu'ils aient la moitié de la vie du boss 3 [...] et je ne veux pas qu'ils donnent de
                // l'xp") - 60 % des PV du boss d'origine (12 000 à 38 000 selon la difficulté) -> la MOITIÉ des PV max
                // de La Source (difficulté et boucle Sans fin déjà incluses), barre de vie pleine à l'apparition.
                boss.InitSummonedHealth(_maxHealth * 0.5f);
            }

            // AJOUTE (2026-10-07, retour utilisateur : barre de vie dédiée au mini-boss) - affichée dès que ses PV
            // sont fixés, masquée automatiquement à sa mort (voir BossBase.Die(), branche IsSummoned).
            if (GameUI.Instance != null) GameUI.Instance.ShowMiniBossHP();

            // MODIFIÉ — recherche par composant plutôt que par nom d'enfant : trouve tout
            // SkinnedMeshRenderer peu importe sa profondeur/nom dans la hiérarchie (ex: "Skinned Mesh 0"),
            // évite de deviner un nom qui varie d'un prefab à l'autre (cause du bug précédent où
            // le fallback scalait toute la racine, y compris le Collider — d'où les tirs qui passaient au-dessus)
            // MODIFIÉ (2026-10-01) - la taille finale est la même qu'avant (_summonedVisualScale), mais le mini-boss
            // l'atteint maintenant en GRANDISSANT (EmergeRoutine, exécutée sur le mini-boss lui-même : elle survit
            // à la mort de La Source et s'arrête toute seule si le mini-boss est détruit).
            List<Transform> emergeTargets = new List<Transform>();
            SkinnedMeshRenderer[] renderers = boss.GetComponentsInChildren<SkinnedMeshRenderer>();
            if (renderers.Length > 0)
            {
                foreach (SkinnedMeshRenderer smr in renderers)
                    emergeTargets.Add(smr.transform);
            }
            else
            {
                emergeTargets.Add(boss.transform); // fallback ultime, seulement si aucun SkinnedMeshRenderer trouvé du tout
            }
            boss.StartCoroutine(EmergeRoutine(emergeTargets, Vector3.one * _summonedVisualScale, _summonedEmergeDuration));

            // CORRIGE (2026-09-15) - boss.MaxHealth n'est JAMAIS reduit par
            // InitWithReducedHP() (seul _currentHealth l'est, voir BossBase) :
            // ce calcul donnait donc 30% des PV COMPLETS du boss original en
            // XP (ex. 30% de 20000 = 6000, alors que le boss normal ne
            // rapporte que 1400 XP au total) plutot que 30% de sa recompense
            // XP normale (retour utilisateur : "les mini boss donnent bien
            // trop d'xp"). boss.XPValue lit la valeur AVANT cet appel
            // (_xpValue de depart, ex. 1400/2450 pour BossBase/BossDeer).
            // MODIFIÉ (2026-10-27, même retour que les PV ci-dessus) - plus aucune XP (était 50 % de la barre du niveau
            // actuel depuis le 2026-09-24) : BossBase.Die ne fait apparaître aucune gemme quand l'XP vaut 0.
            boss.SetXPValue(0f);
            boss.SetXPBarFraction(0f);
            // AJOUTÉ (2026-10-27, refonte de l'économie) - pas d'or non plus : seul le boss 3 lui-même paie (MetaProgressionManager).
            boss.SetGoldValue(0);
            boss.RageDisabled = true;
        }
    }

    // AJOUTÉ (2026-10-01) - le mini-boss ne surgit plus à taille réelle : il grandit de presque rien jusqu'à sa taille
    // finale, avec un petit rebond (même courbe que les pops d'interface), pile au moment de l'éclat du portail.
    private IEnumerator EmergeRoutine(List<Transform> targets, Vector3 finalScale, float duration)
    {
        foreach (Transform t in targets)
            if (t != null) t.localScale = finalScale * 0.05f;

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float k = EaseOutBack(Mathf.Clamp01(elapsed / Mathf.Max(0.01f, duration)));
            foreach (Transform t in targets)
                if (t != null) t.localScale = Vector3.LerpUnclamped(finalScale * 0.05f, finalScale, k);
            yield return null;
        }

        foreach (Transform t in targets)
            if (t != null) t.localScale = finalScale;
    }

    private static float EaseOutBack(float t)
    {
        const float c1 = 1.4f;
        const float c3 = c1 + 1f;
        float u = t - 1f;
        return 1f + c3 * u * u * u + c1 * u * u;
    }

    // ---------- IMPLOSION — signature Phase 2 (Dance) ----------
    // MODIFIÉ (2026-10-03) : zone de danger au rayon réel de l'explosion, visible dès le début, qui se remplit pendant
    // l'aspiration, avec des anneaux qui se resserrent en boucle vers le centre ("ça aspire") et un éclat à l'explosion.
    private IEnumerator ImplosionAttack()
    {
        if (_animator != null) _animator.SetTrigger("Dance");

        // MODIFIÉ (2026-12-25) - 1) grande zone qui se remplit vite, puis le héros (s'il est dedans et ne dashe pas) est tiré de
        // quelques mètres vers le cœur ; 2) l'alerte d'implosion (plus grande qu'avant) démarre tout de suite après, sans
        // attraction continue : on a le temps d'en sortir en courant (et le Dash aide).
        GroundTelegraphFX lure = GroundTelegraphFX.Spawn(transform.position, _implosionLureRadius, _implosionColor, GroundTelegraphFX.Style.Zone, true);
        Track(lure.gameObject);
        float elapsed = 0f;
        while (elapsed < _implosionLureWarn)
        {
            if (GameManager.Instance == null || !GameManager.Instance.IsPaused) elapsed += Time.deltaTime;
            if (lure != null) lure.SetProgress(elapsed / _implosionLureWarn);
            yield return null;
        }
        if (lure != null) lure.Impact();
        if (_playerTransform != null && _cachedPlayerController != null && _cachedPlayerRigidbody != null)
        {
            Vector3 flat = _playerTransform.position - transform.position; flat.y = 0f;
            float dist = flat.magnitude;
            if (dist <= _implosionLureRadius && dist > _implosionLureMinDistance && !_cachedPlayerController.IsDashing)
            {
                float pull = Mathf.Min(_implosionLureDistance, dist - _implosionLureMinDistance);
                Vector3 dir = -flat / dist;
                float moved = 0f, t = 0f;
                while (t < _implosionLureTime)
                {
                    if (GameManager.Instance != null && GameManager.Instance.IsPaused) { yield return null; continue; }
                    t += Time.deltaTime;
                    float target = pull * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / _implosionLureTime));
                    // position posée directement (MovePosition était écrasé par le MovePosition du joueur à chaque pas physique)
                    if (!_cachedPlayerController.IsDashing)
                    {
                        Vector3 np = MapBoundaryUtils.ClampToZone(_cachedPlayerRigidbody.position + dir * (target - moved));
                        np.y = _cachedPlayerRigidbody.position.y;
                        _cachedPlayerRigidbody.position = np;
                        _playerTransform.position = np;
                    }
                    moved = target;
                    yield return null;
                }
            }
        }

        GroundTelegraphFX warning = GroundTelegraphFX.Spawn(transform.position, _implosionRadius, _implosionColor, GroundTelegraphFX.Style.Zone, true);
        Track(warning.gameObject);
        elapsed = 0f;
        while (elapsed < _implosionPullDuration)
        {
            if (GameManager.Instance != null && GameManager.Instance.IsPaused) { yield return null; continue; }
            elapsed += Time.deltaTime;
            if (warning != null) warning.SetProgress(elapsed / _implosionPullDuration);
            yield return null;
        }

        if (warning != null) warning.Impact();
        ExpandingRingVFX.Spawn(new Vector3(transform.position.x, 0.15f, transform.position.z), _implosionRadius,
            new Color(_implosionColor.r, _implosionColor.g, _implosionColor.b, 0.85f), 0.45f);

        Collider[] hits = Physics.OverlapSphere(transform.position, _implosionRadius);
        foreach (Collider hit in hits)
        {
            if (hit.CompareTag("Player"))
            {
                hit.TryGetComponent(out HealthSystem health);
                if (health != null) health.TakeDamage(_implosionDamage * GameModes.EnemyDamageScale, "boss"); // CORRIGE (2026-10-16, audit) : idem
            }
        }

        yield return new WaitForSeconds(0.6f);
    }

    // ---------- Cristaux : orbite visuelle, vitesse liée à l'état de charge ----------
    private void SpawnCrystals()
    {
        if (_crystalPrefab == null) return;
        _crystals = new GameObject[_crystalCount];
        for (int i = 0; i < _crystalCount; i++)
        {
            float angle = (360f / _crystalCount) * i * Mathf.Deg2Rad;
            Vector3 pos = transform.position + new Vector3(
                Mathf.Cos(angle) * _crystalOrbitRadius, 0f,
                Mathf.Sin(angle) * _crystalOrbitRadius);
            _crystals[i] = Instantiate(_crystalPrefab, pos, Quaternion.identity);
            _crystals[i].transform.SetParent(transform);
        }
    }

    private void HandleCrystalOrbitVisual()
    {
        if (_crystals == null) return;
        float speed = _isAttacking ? _crystalOrbitSpeedCharging : _crystalOrbitSpeedIdle;
        _crystalAngle += speed * Time.deltaTime;
        float angleStep = 360f / _crystalCount;
        float localRadius = _crystalOrbitRadius / Mathf.Max(0.01f, transform.lossyScale.x);
        for (int i = 0; i < _crystals.Length; i++)
        {
            if (_crystals[i] == null) continue;
            float angle = (_crystalAngle + angleStep * i) * Mathf.Deg2Rad;
            _crystals[i].transform.localPosition = new Vector3(
                Mathf.Cos(angle) * localRadius, 0f,
                Mathf.Sin(angle) * localRadius);
        }
    }

    private void CheckPhase2()
    {
        if (_isPhase2) return;
        if (_currentHealth / _maxHealth > _phase2Threshold) return;
        _isPhase2 = true;
        // Pas de clip dédié à la transition de phase (budget anim limité) : le signal visuel
        // passe par le pipeline de glow générique (MaterialPropertyBlock) déjà utilisé sur
        // Golem/Sanglier/Cerf plutôt que par une animation supplémentaire.
    }

    // CORRIGE (2026-09-26) - mode sans fin : le boss meurt maintenant en cours de partie (avant, la victoire mettait fin à la run).
    // Die() coupe toutes ses coroutines : les effets qu'elles détruisaient elles-mêmes à leur fin (télégraphes, onde, portail,
    // fissures, avertissement d'implosion) restaient donc à l'écran pour toujours. On les suit et on les détruit à la mort.
    private readonly System.Collections.Generic.List<GameObject> _transientEffects = new System.Collections.Generic.List<GameObject>();

    private GameObject Track(GameObject effect)
    {
        if (effect != null) _transientEffects.Add(effect);
        return effect;
    }

    // MODIFIÉ (2026-10-07, retour utilisateur : "si on tue le boss 3 alors qu'un mini boss est encore en vie, il
    // ne faut pas lancer le Victory panel tout de suite, il faut abattre le mini boss même si la source est
    // morte, pour après lancer le panel de victoire uniquement si tout les ennemis sont mort") - base.Die() (plus
    // bas) appelle WaveManager.OnBossDied() -> Victoire IMMÉDIATEMENT, sans savoir qu'un mini-boss invoqué (voir
    // SummonAttack/_activeMiniBossInstance) peut encore être vivant. On le tue d'abord, de façon synchrone, via
    // ForceKill() (sa propre Die() ne redéclenche jamais OnBossDied() elle-même, voir IsSummoned dans BossBase) :
    // la Victoire ne se déclenche donc qu'une fois le mini-boss déjà mort (XP/kill comptés), même si sa propre
    // séquence de mort visuelle continue en arrière-plan.
    protected override void EnterIdlePose()
    {
        foreach (GameObject effect in _transientEffects)
            if (effect != null) Destroy(effect);
        _transientEffects.Clear();
        _isRepositioning = false;
        if (_animator == null) return;
        _animator.SetBool("IsCoiling", false);
        _animator.ResetTrigger("Slither");
        _animator.ResetTrigger("Bite");
        _animator.ResetTrigger("Dance");
        _animator.CrossFade("Idle", 0.3f);
    }

    protected override void Die()
    {
        if (MiniBossAlive)
        {
            _activeMiniBossInstance.TryGetComponent(out BossBase mini);
            if (mini != null) mini.ForceKill();
            _activeMiniBossInstance = null;
        }

        StopAllCoroutines();
        foreach (GameObject effect in _transientEffects)
            if (effect != null) Destroy(effect);
        _transientEffects.Clear();
        if (_animator != null) _animator.SetTrigger("Death");
        if (_crystals != null)
            foreach (GameObject crystal in _crystals)
                if (crystal != null) Destroy(crystal);
        base.Die();
    }

    protected override EnemyProjectile.Look BossProjectileLook => EnemyProjectile.Look.BossSource;
}
