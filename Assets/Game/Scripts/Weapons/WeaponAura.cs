using UnityEngine;
using System.Collections.Generic;
public class WeaponAura : MonoBehaviour
{
    [Header("Stats")]
    [SerializeField] private float _damagePerSecond = 80f; // MODIFIE - x10, cf. rescale global des degats/PV
    // MODIFIE - 3.5 -> 4.2 (+20%), rendue plus genereuse suite a la demande de
    // l'utilisateur, en meme temps qu'on lui ajoute enfin un visuel (voir plus bas)
    // qui va la rendre visible pour la premiere fois - autant que le rayon reel
    // corresponde a une taille qui se voit clairement a l'ecran.
    // MODIFIÉ (2026-10-06, retour utilisateur : "il faudrait que ça soit la même range que pour la boue") - aligné
    // sur WeaponMudPuddle._spawnDistance (6.5, la distance à laquelle les flaques de boue apparaissent autour du
    // joueur), pour que les 2 effets au sol donnent la même sensation de portée autour du personnage.
    [SerializeField] private float _radius = 6.5f;
    [SerializeField] private float _tickRate = 0.25f;
    [Header("Ralentissement léger")]
    [SerializeField] private float _slowMultiplier = 0.85f; // -15%
    // MODIFIÉ (2026-10-28, retour utilisateur : "60% de ralentissement en jeu c'est trop, baisse le à 40%") - plancher
    // 0,4 -> 0,6 : le palier 3 de l'Aura mène le ralentissement de 15% à 40% (valeur du palier 0,5 -> 0,25, voir l'asset).
    [SerializeField] private float _minSlowMultiplier = 0.6f;
    private float _tickTimer = 0f;

    // AJOUTÉ (2026-11-07, retour utilisateur : "pas bien de répéter 2 fois Ralentissement pour Kael" -> choix : nouvel
    // effet au palier 3) - ONDE DE CHOC : toutes les _shockwaveInterval secondes, l'aura repousse vers l'extérieur les
    // ennemis qu'elle touche (EnemyBase.ApplyKnockback, vitesse plafonnée par l'ennemi lui-même). Les boss ne sont jamais
    // repoussés. Visuel : onde de cristal brisée + éclats (ArcaneBurstVFX, grammaire « cristal » des effets du joueur),
    // teintée au vert de Kael.
    [Header("Onde de choc (palier 3)")]
    // MODIFIÉ (2026-12-24, retour utilisateur : « rallonger le délai du repousse à au moins 8 secondes ») - 4 -> 8 s.
    public const float DefaultShockwaveInterval = 8f;
    [SerializeField] private float _shockwaveInterval = DefaultShockwaveInterval;
    // MODIFIÉ (2026-11-07, retour utilisateur : "ça ne repousse pas assez loin") - vraie poussée (EnemyBase.Shove) au
    // lieu du recul plafonné : chaque ennemi touché est projeté jusqu'à _shockwavePushBeyond au-delà du bord de l'aura
    // (au moins _shockwaveMinPush), au moment où le front de l'onde l'atteint. Visuel : AuraShockwaveVFX.
    [SerializeField] private float _shockwavePushBeyond = 2.5f;
    [SerializeField] private float _shockwaveMinPush = 4f;
    [SerializeField] private float _shockwavePushDuration = 0.45f;
    private bool _shockwaveEnabled;
    private float _shockwaveTimer;
    public bool ShockwaveEnabled => _shockwaveEnabled;
    public float ShockwaveInterval => _shockwaveInterval;
    public void EnableShockwave() { _shockwaveEnabled = true; _shockwaveTimer = _shockwaveInterval * 0.5f; }
    private static readonly Collider[] _auraOverlapBuffer = new Collider[EnemyLayers.OverlapBufferSize];
    private readonly Dictionary<int, EnemyBase> _currentlySlowed = new Dictionary<int, EnemyBase>();
    private readonly HashSet<int> _inRangeThisTick = new HashSet<int>();

    // AJOUTE - meme correctif que MudPuddleZone : le boss ne recevait que les
    // degats, jamais SetSpeedMultiplier(). Un seul boss actif a la fois en
    // pratique, reference simple plutot que d'etendre le dictionnaire generique.
    private BossBase _currentlySlowedBoss = null;

    // Visuel : voir CreateAuraRingVisual (cercle runique au sol). Le rayon dessiné est toujours celui des dégâts.
    // Hauteur au sol imposée en monde (2026-10-06) : le pivot du joueur est à hauteur de torse, pas au sol.
    [SerializeField] private float _ringGroundY = 0.05f;

    // AJOUTE - decalage de centrage, public pour reglage direct en Inspector (ou en
    // Play Mode pour tester vite). Corrige le fait que le centre de l'Aura
    // (transform.position, le pivot du personnage) ne correspond pas forcement au
    // centre visuel de Kael selon comment son modele est rigge. S'applique a la
    // fois au visuel (anneau) et a la zone de degats/ralentissement reelle, pour
    // que les deux restent toujours coherents entre eux.
    public Vector3 _centerOffset = new Vector3(0f, 0f, WeaponOrbital.VisualCenterZ);   // MODIFIÉ (2026-11-06) - était zéro, voir WeaponOrbital.VisualCenterZ

    private void Awake()
    {
        CreateAuraRingVisual();
    }

    // AJOUTE - Aura n'appliquait jamais le bonus de Reputation Degats, meme
    // manque que Fireball et Knives. Utilise Start() plutot que d'etendre
    // Awake() : convention deja suivie par WeaponBase (bonus meta appliques
    // dans Start(), pas Awake()).
    private void Start()
    {
        if (MetaProgressionManager.Instance != null)
        {
            float bonusDamage = MetaProgressionManager.Instance.GetReputationBonusDamage();
            _damagePerSecond += _damagePerSecond * bonusDamage;
        }
    }

    // MODIFIÉ (2026-11-28) - un seul quad au sol (shader Aether/AuraSigil) : cercle runique au rayon des dégâts et onde à
    // chaque coup. Matériau propre à cette arme, détruit avec elle.
    private Transform _sigil;
    private Material _sigilMaterial;
    // AJOUTÉ (2026-12-08, refonte d'après l'illustration) - le quad déborde du rayon des dégâts pour la brume extérieure :
    // diamètre du quad = rayon x 2 x FogExtent, le liseré lumineux reste exactement au rayon des dégâts (_Rim).
    private const float FogExtent = 1.3f;
    private static readonly int RimId = Shader.PropertyToID("_Rim");
    private AuraMistFX _mist;
    private static readonly int PulseId = Shader.PropertyToID("_Pulse");
    private static readonly int ScaleId = Shader.PropertyToID("_Scale");

    private void CreateAuraRingVisual()
    {
        var go = new GameObject("AuraSigilVisual", typeof(MeshFilter), typeof(MeshRenderer));
        _sigil = go.transform;
        _sigil.SetParent(transform, false);
        go.GetComponent<MeshFilter>().sharedMesh = ManaWaveVFX.FlatQuad();
        var meshRenderer = go.GetComponent<MeshRenderer>();
        _sigilMaterial = new Material(Shader.Find("Aether/AuraSigil"));
        meshRenderer.sharedMaterial = _sigilMaterial;
        meshRenderer.sortingOrder = -25;   // sous les gemmes d'XP
        meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _sigilMaterial.SetFloat(RimId, 1f / FogExtent);
        _mist = AuraMistFX.Create("AuraMist");
        RedrawAuraRing();
    }

    private void LateUpdate()
    {
        if (_sigil == null) return;
        _sigil.SetPositionAndRotation(new Vector3(transform.position.x + _centerOffset.x, _ringGroundY, transform.position.z + _centerOffset.z), Quaternion.identity);
        // taille imposée en monde : le héros n'a pas forcément une échelle de 1
        Vector3 parent = transform.lossyScale;
        _sigil.localScale = new Vector3(_radius * 2f * FogExtent / Mathf.Max(0.001f, parent.x), 1f, _radius * 2f * FogExtent / Mathf.Max(0.001f, parent.z));
        if (_mist != null) _mist.Place(_sigil.position);
        // l'onde part du centre à chaque coup et atteint le bord un peu avant le suivant
        // MODIFIÉ (2026-12-08) - une onde lente toutes les 1,6 s (une par coup, 4 par seconde, faisait clignoter le vortex)
        _sigilMaterial.SetFloat(PulseId, Mathf.Repeat(Time.time / 1.6f, 1f));
    }

    private void RedrawAuraRing()
    {
        if (_sigilMaterial != null) _sigilMaterial.SetFloat(ScaleId, _radius * 2f * FogExtent);
        if (_mist != null) _mist.SetRadius(_radius);
    }

    private void Update()
    {
        if (GameManager.Instance != null && GameManager.Instance.IsGameOver) return;
        _tickTimer += Time.deltaTime;
        if (_tickTimer >= _tickRate)
        {
            ApplyAuraTick();
            _tickTimer = 0f;
        }

        if (_shockwaveEnabled)
        {
            _shockwaveTimer += Time.deltaTime;
            if (_shockwaveTimer >= _shockwaveInterval)
            {
                _shockwaveTimer = 0f;
                FireShockwave();
            }
        }
    }

    // MODIFIÉ (2026-12-25, même famille que le bug de la Nova) - les ennemis étaient choisis au départ de l'onde, autour de la
    // position de Kael à cet instant, alors que l'onde visible le suit pendant son expansion : si Kael courait, un ennemi entré
    // dans l'onde après son départ n'était pas repoussé, et la poussée partait de l'ancien centre. Maintenant, à chaque image,
    // le front (même courbe que le visuel, AuraShockwaveVFX.FrontFraction, après l'inspiration de 0,08 s) cherche autour de la
    // position ACTUELLE de Kael, dans un cylindre vertical ; chaque ennemi n'est repoussé qu'une fois, dès que le front l'atteint.
    private const float ShockwaveInhale = 0.08f;
    private readonly HashSet<int> _shoved = new HashSet<int>();

    private void FireShockwave()
    {
        AuraShockwaveVFX.Spawn(transform.position + _centerOffset, _radius, transform, _centerOffset);   // suit Kael pendant l'animation
        StopCoroutine(nameof(ShockwaveRoutine));
        StartCoroutine(nameof(ShockwaveRoutine));
    }

    private System.Collections.IEnumerator ShockwaveRoutine()
    {
        _shoved.Clear();
        float end = ShockwaveInhale + AuraShockwaveVFX.ExpandDuration;
        for (float t = 0f; ; t += Time.deltaTime)
        {
            float wt = t - ShockwaveInhale;
            if (wt > 0f)
            {
                float front = _radius * Mathf.Clamp01(AuraShockwaveVFX.FrontFraction(Mathf.Min(wt, AuraShockwaveVFX.ExpandDuration)));
                PushInsideFront(transform.position + _centerOffset, front);
            }
            if (t >= end) break;
            yield return null;
        }
    }

    private void PushInsideFront(Vector3 center, float front)
    {
        if (front <= 0.01f) return;
        Vector3 bottom = new Vector3(center.x, -2f, center.z), top = new Vector3(center.x, 6f, center.z);
        int hitCount = Physics.OverlapCapsuleNonAlloc(bottom, top, front, _auraOverlapBuffer, EnemyLayers.Mask);
        for (int i = 0; i < hitCount; i++)
        {
            Collider hit = _auraOverlapBuffer[i];
            if (hit == null || !hit.CompareTag("Enemy")) continue;
            if (!hit.TryGetComponent(out EnemyBase enemy)) continue;   // boss : jamais repoussés
            if (enemy.IsGoldenRunner) continue;   // Gobelin doré : reste dans l'aura (retour 2026-12-25)
            if (!_shoved.Add(enemy.GetInstanceID())) continue;   // déjà repoussé par cette onde
            Vector3 away = enemy.transform.position - center;
            away.y = 0f;
            float dist = away.magnitude;
            if (dist < 0.0001f) { away = Vector3.forward; dist = 0f; }
            float push = Mathf.Max(_shockwaveMinPush, _radius + _shockwavePushBeyond - dist);
            enemy.Shove(away, push, _shockwavePushDuration);
        }
    }
    private void ApplyAuraTick()
    {
        _inRangeThisTick.Clear();
        // MODIFIE - utilise transform.position + _centerOffset au lieu de
        // transform.position seul, pour que la zone de degats/ralentissement
        // reelle corresponde exactement a ce que montre le visuel (anneau).
        Vector3 center = transform.position + _centerOffset;
        int hitCount = Physics.OverlapSphereNonAlloc(center, _radius, _auraOverlapBuffer, EnemyLayers.Mask);
        float tickDamage = _damagePerSecond * _tickRate * PlayerBuffs.OutgoingDamageMultiplier; // + Concentration / Surpuissance (2026-10-16, audit)
        for (int i = 0; i < hitCount; i++)
        {
            Collider hit = _auraOverlapBuffer[i];
            if (hit == null || !hit.CompareTag("Enemy")) continue;
            int enemyId = hit.GetInstanceID();
            if (_inRangeThisTick.Contains(enemyId)) continue;
            _inRangeThisTick.Add(enemyId);
            hit.TryGetComponent(out EnemyBase enemy);
            if (enemy != null)
            {
                enemy.TakeDamage(tickDamage, DamageNumberSpawner.ColorAOE);
                if (!_currentlySlowed.ContainsKey(enemyId))
                {
                    enemy.SetSpeedMultiplier(_slowMultiplier);
                    _currentlySlowed[enemyId] = enemy;
                }
                continue;
            }
            // MODIFIE - le boss est desormais ralenti EN PLUS d'encaisser les degats.
            BossBase boss = hit.GetComponentInParent<BossBase>();
            if (boss != null)
            {
                // CORRIGE (2026-09-24) - voir MudPuddleZone : la restauration compare l'ID du composant BossBase,
                // pas celui du collider -> le boss était remis à vitesse normale dans le même tick.
                if (!_inRangeThisTick.Add(boss.GetInstanceID())) continue; // déjà traité ce tick (plusieurs colliders)
                boss.TakeDamage(tickDamage, DamageNumberSpawner.ColorAOE);
                boss.SetSpeedMultiplier(_slowMultiplier);
                _currentlySlowedBoss = boss;
            }
        }
        // Restaure la vitesse normale des ennemis sortis du rayon depuis le tick précédent
        List<int> toRemove = null;
        foreach (var kvp in _currentlySlowed)
        {
            if (_inRangeThisTick.Contains(kvp.Key)) continue;
            if (kvp.Value != null) kvp.Value.SetSpeedMultiplier(1f);
            (toRemove ??= new List<int>()).Add(kvp.Key);
        }
        if (toRemove != null)
            foreach (int id in toRemove) _currentlySlowed.Remove(id);

        // AJOUTE - meme restauration pour le boss.
        if (_currentlySlowedBoss != null)
        {
            int bossId = _currentlySlowedBoss.GetInstanceID();
            if (!_inRangeThisTick.Contains(bossId))
            {
                _currentlySlowedBoss.SetSpeedMultiplier(1f);
                _currentlySlowedBoss = null;
            }
        }
    }
    // Objet et matériau créés à la main : à détruire avec le composant (ex. fusion ManaVortex), sinon le cercle resterait.
    private void OnDestroy()
    {
        if (_sigil != null) Destroy(_sigil.gameObject);
        if (_mist != null) Destroy(_mist.gameObject);
        if (_sigilMaterial != null) Destroy(_sigilMaterial);
    }

    public void AddDamage(float value) => _damagePerSecond += _damagePerSecond * value;

    // Lu par UpgradeData.ApplyFusionResult() pour hériter des dégâts déjà accumulés au moment d'une fusion.
    public float CurrentDamagePerSecond => _damagePerSecond;

    // MODIFIE - redessine le visuel de zone a chaque fois que le rayon change.
    public void AddRadius(float value)
    {
        _radius += _radius * value;
        RedrawAuraRing();
    }

    // AJOUTÉ (2026-10-25) - lus par UpgradeData pour afficher le vrai ralentissement sur la carte du palier 3 (en %).
    public int SlowPercent => Mathf.RoundToInt((1f - _slowMultiplier) * 100f);
    // Lu par UpgradeData.ApplyFusionResult() : la Couronne Prismatique hérite du ralentissement accumulé.
    public float SlowMultiplier => _slowMultiplier;
    public int SlowPercentAfter(float value) => Mathf.RoundToInt((1f - Mathf.Max(_minSlowMultiplier, _slowMultiplier - value)) * 100f);

    public void AddSlowStrength(float value)
    {
        _slowMultiplier = Mathf.Max(_minSlowMultiplier, _slowMultiplier - value);
        foreach (var kvp in _currentlySlowed)
        {
            if (kvp.Value != null) kvp.Value.SetSpeedMultiplier(_slowMultiplier);
        }
        // AJOUTE - applique aussi au boss deja ralenti ce tick, meme raison que
        // pour les ennemis normaux (renfort visible immediatement).
        if (_currentlySlowedBoss != null)
            _currentlySlowedBoss.SetSpeedMultiplier(_slowMultiplier);
    }
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position + _centerOffset, _radius);
    }
}