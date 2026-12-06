using UnityEngine;
using System.Collections.Generic;

// Instance poolée spawnée par WeaponMudPuddle. Reste statique au sol pendant _duration,
// applique un ralentissement + DPS léger aux ennemis dans son rayon, puis retourne au pool.
public class MudPuddleZone : MonoBehaviour
{
    // AJOUTÉ (2026-10-01) - arrivée dynamique : le cercle grandit de presque rien jusqu'à son rayon final au lieu
    // d'apparaître d'un coup. Courbe "ease-out" (démarrage vif, fin douce). La zone de ralentissement/dégâts suit
    // le visuel (même rayon courant), pour ne jamais blesser/ralentir dans une zone que l'écran ne montre pas encore.
    [Header("Arrivée dynamique")]
    [Tooltip("Durée (secondes) pour que la flaque atteigne son rayon final. 0 = apparition instantanée (ancien comportement).")]
    [SerializeField] private float _growDuration = 0.3f;

    private float _duration;
    private float _radius;          // rayon FINAL
    private float _currentRadius;   // rayon actuel pendant la croissance (visuel ET zone d'effet)
    private float _baseScaleY;
    private float _slowMultiplier;
    private float _damagePerSecond;

    private float _lifeTimer;
    private float _tickTimer;
    private const float TickRate = 0.25f;

    private static readonly Collider[] _overlapBuffer = new Collider[EnemyLayers.OverlapBufferSize];
    private readonly Dictionary<int, EnemyBase> _currentlySlowed = new Dictionary<int, EnemyBase>();
    private readonly HashSet<int> _inRangeThisTick = new HashSet<int>();

    // AJOUTE - les boss n'etaient jamais ralentis, seulement endommages : la
    // branche BossBase de Tick() ne faisait que TakeDamage(), jamais
    // SetSpeedMultiplier() (que BossBase possede pourtant deja). Un seul boss actif
    // a la fois en pratique, donc une reference simple suffit plutot que
    // d'etendre le dictionnaire generique.
    private BossBase _currentlySlowedBoss = null;

    private string _poolKey;
    private bool _isActive = false;

    // AJOUTÉ (2026-10-05) - retour utilisateur : les fusions qui réutilisent cette zone (Terre Calcinée = feu+boue,
    // Marécage Maudit = boue+foudre) affichaient exactement la même flaque brune que la Boue toute seule, aucun
    // moyen de les distinguer d'un coup d'œil. Teinte via MaterialPropertyBlock (jamais le Material partagé
    // "Maron" lui-même, qui resterait inchangé pour toutes les flaques de Boue normale) - _BaseColor est le nom de
    // propriété du shader URP Lit utilisé par ce matériau (vérifié dans Maron.mat).
    private MeshRenderer _meshRenderer;
    private MaterialPropertyBlock _propBlock;
    private static readonly int BaseColorID = Shader.PropertyToID("_BaseColor");

    private void Awake()
    {
        _poolKey = name.Replace("(Clone)", "").Trim();
        _meshRenderer = GetComponentInChildren<MeshRenderer>();
        _propBlock = new MaterialPropertyBlock();
    }

    // Appelé par les fusions juste après Init() pour se démarquer visuellement de la Boue normale (ex: orange
    // "braises" pour Terre Calcinée, vert sickly pour Marécage Maudit).
    public void SetColorTint(Color tint)
    {
        if (_meshRenderer == null) return;
        _meshRenderer.GetPropertyBlock(_propBlock);
        _propBlock.SetColor(BaseColorID, tint);
        _meshRenderer.SetPropertyBlock(_propBlock);
    }

    // Efface toute teinte précédente (property block vidé) pour retrouver la couleur D'ORIGINE du matériau
    // "Maron" - PAS un blanc qui écraserait/éclaircirait la couleur, juste "plus aucune surcharge".
    public void ClearColorTint()
    {
        if (_meshRenderer == null) return;
        _meshRenderer.SetPropertyBlock(null);
    }

    // AJOUTÉ (2026-10-28, passe visuelle de Sillage Boueux) - une fusion qui dessine sa propre flaque (voir
    // MudWakeVisual) garde la zone d'effet mais cache le disque du prefab. Réaffiché à chaque Init (pool partagé).
    public void HideVisual()
    {
        if (_meshRenderer != null) _meshRenderer.enabled = false;
    }

    public void Init(float duration, float radius, float slowMultiplier, float damagePerSecond)
    {
        ClearColorTint(); // remet la couleur d'origine à chaque réutilisation depuis le pool - les fusions la retintent juste après via SetColorTint()
        if (_meshRenderer != null) _meshRenderer.enabled = true;
        _duration = duration;
        _radius = radius;
        _slowMultiplier = slowMultiplier;
        _damagePerSecond = damagePerSecond;

        _lifeTimer = 0f;
        _tickTimer = 0f;
        _currentlySlowed.Clear();
        _isActive = true;

        // La hauteur (Y) du prefab n'est jamais modifiée : seule l'emprise au sol (X/Z) grandit.
        _baseScaleY = transform.localScale.y;

        // Démarre quasi à zéro (jamais exactement 0, pour éviter une échelle dégénérée), ou directement au rayon
        // final si la croissance est désactivée.
        _currentRadius = _growDuration > 0f ? Mathf.Max(0.05f, radius * 0.05f) : radius;
        ApplyScale();
    }

    private void ApplyScale()
    {
        transform.localScale = new Vector3(_currentRadius * 2f, _baseScaleY, _currentRadius * 2f);
    }

    private void UpdateGrowth()
    {
        if (_currentRadius >= _radius) return;

        float t = _growDuration > 0f ? Mathf.Clamp01(_lifeTimer / _growDuration) : 1f;
        float eased = 1f - (1f - t) * (1f - t) * (1f - t); // ease-out cubique
        _currentRadius = Mathf.Max(0.05f, _radius * eased);
        if (t >= 1f) _currentRadius = _radius;
        ApplyScale();
    }

    private void Update()
    {
        if (!_isActive) return;
        if (GameManager.Instance != null && (GameManager.Instance.IsGameOver || GameManager.Instance.IsPaused)) return;

        _lifeTimer += Time.deltaTime;
        if (_lifeTimer >= _duration)
        {
            ReturnToPool();
            return;
        }

        UpdateGrowth();

        _tickTimer += Time.deltaTime;
        if (_tickTimer >= TickRate)
        {
            Tick();
            _tickTimer = 0f;
        }
    }

    // MODIFIÉ (2026-11-28, retour utilisateur : « les dégâts doivent être infligés que sur le modèle 3D, pas sur de
    // l'invisible à côté ») - avant, effleurer la zone avec la boîte de collision suffisait. Il faut maintenant que le
    // centre de l'ennemi soit sur la boue visible (boss, très larges : leur point le plus proche).
    public const float EdgeRatio = 0.92f;   // bord de la flaque dans le shader Aether/MudPool

    private bool StandsInMud(Collider hit)
    {
        Vector3 point = hit.transform.position;
        if (hit.GetComponentInParent<BossBase>() != null) point = hit.ClosestPoint(transform.position);
        point -= transform.position;
        point.y = 0f;
        float reach = _currentRadius * EdgeRatio;
        return point.sqrMagnitude <= reach * reach;
    }

    private void Tick()
    {
        _inRangeThisTick.Clear();
        // MODIFIÉ (2026-10-01) - utilise le rayon COURANT (en croissance) et non le rayon final.
        int hitCount = Physics.OverlapSphereNonAlloc(transform.position, _currentRadius, _overlapBuffer, EnemyLayers.Mask);
        // Buffs dynamiques du joueur (Concentration) relus à chaque tick. 1f si inactif.
        float tickDamage = _damagePerSecond * TickRate * PlayerBuffs.OutgoingDamageMultiplier;

        for (int i = 0; i < hitCount; i++)
        {
            Collider hit = _overlapBuffer[i];
            if (hit == null || !hit.CompareTag("Enemy")) continue;
            if (!StandsInMud(hit)) continue;

            int enemyId = hit.GetInstanceID();
            if (_inRangeThisTick.Contains(enemyId)) continue;
            _inRangeThisTick.Add(enemyId);

            hit.TryGetComponent(out EnemyBase enemy);
            if (enemy != null)
            {
                // AJOUTE - immunite totale des ennemis volants (Corbeau) : ni degats,
                // ni ralentissement. La boue est au sol, un volant ne la touche jamais.
                // Verifie avant tout le reste, y compris les degats.
                if (enemy.IsFlying) continue;

                if (_damagePerSecond > 0f)
                    enemy.TakeDamage(tickDamage, DamageNumberSpawner.ColorMud);

                if (!_currentlySlowed.ContainsKey(enemyId))
                {
                    enemy.SetSpeedMultiplier(_slowMultiplier);
                    _currentlySlowed[enemyId] = enemy;
                }
                continue;
            }

            // MODIFIE - les boss subissent maintenant AUSSI le ralentissement, pas
            // seulement les degats. _inRangeThisTick.Add(enemyId) plus haut couvre
            // deja les boss (GetInstanceID fonctionne sur n'importe quel Collider),
            // donc la restauration de vitesse ci-dessous les detecte correctement
            // quand ils sortent du rayon.
            BossBase boss = hit.GetComponentInParent<BossBase>();
            if (boss != null)
            {
                // CORRIGE (2026-09-24) - la restauration plus bas compare l'ID du COMPOSANT BossBase
                // (boss.GetInstanceID()) alors que _inRangeThisTick ne contenait que l'ID du COLLIDER :
                // jamais égaux, donc le boss était ralenti puis remis à 1 dans le même tick (aucun effet visible).
                if (!_inRangeThisTick.Add(boss.GetInstanceID())) continue; // déjà traité ce tick (plusieurs colliders)

                if (_damagePerSecond > 0f)
                    boss.TakeDamage(tickDamage, DamageNumberSpawner.ColorMud);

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

        // AJOUTE - meme restauration pour le boss, s'il en avait un ralenti et
        // qu'il n'est plus dans le rayon ce tick (compare par instance ID, comme
        // les ennemis normaux, mais tracke a part faute de type commun EnemyBase/BossBase).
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

    private void ReturnToPool()
    {
        _isActive = false;

        foreach (var kvp in _currentlySlowed)
        {
            if (kvp.Value != null) kvp.Value.SetSpeedMultiplier(1f);
        }
        _currentlySlowed.Clear();

        // AJOUTE - meme securite pour le boss que pour les ennemis normaux.
        if (_currentlySlowedBoss != null)
        {
            _currentlySlowedBoss.SetSpeedMultiplier(1f);
            _currentlySlowedBoss = null;
        }

        if (ObjectPool.Instance != null)
            ObjectPool.Instance.ReturnToPool(_poolKey, gameObject);
        else
            Destroy(gameObject);
    }

    public void ForceExpire()
    {
        if (!_isActive) return;
        ReturnToPool();
    }

    private void OnDisable()
    {
        if (_currentlySlowed.Count > 0)
        {
            foreach (var kvp in _currentlySlowed)
            {
                if (kvp.Value != null) kvp.Value.SetSpeedMultiplier(1f);
            }
            _currentlySlowed.Clear();
        }

        // AJOUTE
        if (_currentlySlowedBoss != null)
        {
            _currentlySlowedBoss.SetSpeedMultiplier(1f);
            _currentlySlowedBoss = null;
        }
    }
}