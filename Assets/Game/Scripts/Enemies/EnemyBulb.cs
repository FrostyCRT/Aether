using UnityEngine;

// Bulbe cracheur : tireur FIXE. Ne bouge jamais une fois apparu ; dès que sa cible (joueur ou clone de Lyra) est à portée,
// il crache un éventail de projectiles à cadence lente (bien plus lente que le gobelin tireur, qui tire toutes les ~0,67 s).
// Tout le reste (PV, XP, or, mort, ralentissements, brûlure...) vient d'EnemyBase ; il suffit de le mettre dans un
// prefab avec un Collider, le tag "Enemy" et une entrée de pool (voir ObjectPool / EnemySpawner).
public class EnemyBulb : EnemyBase
{
    [Header("Éventail")]
    [Tooltip("Nombre de projectiles par salve (impair = un projectile pile en direction de la cible).")]
    [SerializeField] private int _projectilesPerVolley = 5;
    [Tooltip("Angle total de l'éventail, en degrés.")]
    [SerializeField] private float _fanAngle = 60f;

    [Header("Cadence")]
    // CORRIGÉ (2026-10-21, retour utilisateur : "tu as mal compris, c'est pas la cadence mais la vitesse du
    // projectile lui-même [...] que je voulais ralentir") - la demande du 2026-10-20 (suite 17, point 4) avait été
    // mal interprétée comme une cadence à ralentir (3s -> 4,5s) ; cadence redescendue à sa valeur d'origine, voir
    // _projectileSpeed ci-dessous pour le VRAI correctif.
    [Tooltip("Secondes entre deux salves (gobelin tireur : ~0,67 s).")]
    [SerializeField] private float _fireInterval = 3f;
    [Tooltip("Délai avant la première salve après l'apparition (évite un tir instantané au spawn).")]
    [SerializeField] private float _firstShotDelay = 1.2f;
    [SerializeField] private float _attackRange = 14f;

    // AJOUTÉ (2026-10-21, retour utilisateur : "la vitesse du projectile lui-même pour se déplacer que je voulais
    // ralentir") - EnemyProjectile est PARTAGÉ avec le gobelin tireur/les boss (voir EnemyProjectile._speed, 6 par
    // défaut) : override local plutôt que de toucher au prefab partagé, pour ne ralentir QUE les tirs du Bulbe.
    [Tooltip("Vitesse de déplacement des projectiles du Bulbe (vitesse par défaut du prefab partagé : 6).")]
    [SerializeField] private float _projectileSpeed = 3.5f;

    [Header("Visuel")]
    [SerializeField] private Transform _projectileSpawnPoint;
    [Tooltip("Vitesse de rotation vers la cible (degrés/s). 0 = ne pivote jamais.")]
    [SerializeField] private float _rotationSpeed = 240f;

    private float _fireTimer;
    private float _spawnWait, _lastVolley;
    private EnemyAnimatorController _bulbAnimator;

    // AJOUTÉ (2026-10-20) - voir EnemyBase.ActiveRangedCount/IsRangedAttacker (plafond de tireurs simultanés).
    protected override bool IsRangedAttacker => true;

    protected override void OnEnable()
    {
        base.OnEnable();
        // Ennemi issu du pool : la première salve est retardée à chaque (ré)apparition.
        _fireTimer = -_firstShotDelay;
        _spawnWait = _firstShotDelay - 0.7f;   // l'inspiration fait le reste du délai
        _lastVolley = -999f;
    }

    protected override void UpdateBehaviour(Transform target)
    {
        if (target == null) return;

        if (_bulbAnimator == null)
            _bulbAnimator = GetComponentInChildren<EnemyAnimatorController>();

        Vector3 toTarget = target.position - transform.position;
        toTarget.y = 0f;
        bool inRange = toTarget.sqrMagnitude <= _attackRange * _attackRange;

        // Aucun déplacement : position fixe. Seule la rotation suit la cible.
        if (_rotationSpeed > 0f && toTarget.sqrMagnitude > 0.01f)
        {
            Quaternion look = Quaternion.LookRotation(toTarget.normalized);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, look, _rotationSpeed * Time.deltaTime);
        }

        // AJOUTÉ (2026-11-28, modèle 3D animé) - le crachat est piloté par l'animation : la boucle « Attack » dure
        // l'intervalle de tir et la salve part à l'image où la corolle s'ouvre (0,7 s d'inspiration visible avant).
        if (_bulbAnimator != null && _bulbAnimator.DrivesImpacts)
        {
            _spawnWait -= Time.deltaTime;
            bool attacking = inRange && _spawnWait <= 0f;
            _bulbAnimator.SetAttacking(attacking, _fireInterval);
            // la garde de temps empêche de tirer plus vite en entrant et sortant de la portée
            if (attacking && _bulbAnimator.ConsumeImpact() && Time.time - _lastVolley >= _fireInterval * 0.8f)
            {
                _lastVolley = Time.time;
                FireFan(toTarget.normalized);
            }
            return;
        }

        if (_bulbAnimator != null)
            _bulbAnimator.SetAttacking(inRange);

        if (!inRange)
        {
            // Hors de portée : la salve se recharge quand même (pas de tir "gratuit" dès qu'on entre dans la zone).
            _fireTimer = Mathf.Min(_fireTimer + Time.deltaTime, _fireInterval);
            return;
        }

        _fireTimer += Time.deltaTime;
        if (_fireTimer >= _fireInterval)
        {
            FireFan(toTarget.normalized);
            _fireTimer = 0f;
        }
    }

    private void FireFan(Vector3 centerDirection)
    {
        if (ObjectPool.Instance == null) return;

        int count = Mathf.Max(1, _projectilesPerVolley);
        Vector3 origin = _projectileSpawnPoint != null ? _projectileSpawnPoint.position : transform.position;

        for (int i = 0; i < count; i++)
        {
            // Répartit les projectiles de -fan/2 à +fan/2 (un seul projectile = droit devant).
            float t = count == 1 ? 0.5f : i / (float)(count - 1);
            float angle = Mathf.Lerp(-_fanAngle * 0.5f, _fanAngle * 0.5f, t);
            Vector3 direction = Quaternion.Euler(0f, angle, 0f) * centerDirection;

            GameObject projectileGO = ObjectPool.Instance.Get("EnemyProjectile", origin, Quaternion.identity);
            if (projectileGO == null) continue;

            projectileGO.TryGetComponent(out EnemyProjectile projectile);
            if (projectile != null)
            {
                projectile.Init(direction, "horde", _projectileSpeed);
                projectile.SetLook(EnemyProjectile.Look.Spore);   // Bulbe : spore duveteuse
            }
        }
    }
}
