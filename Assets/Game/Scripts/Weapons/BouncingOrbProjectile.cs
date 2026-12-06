using UnityEngine;
using System.Collections.Generic;

// Instance poolée gérée par WeaponBouncingOrb. Rebondit indéfiniment sur les bords du
// rectangle visible par la caméra (recalculé chaque frame car la caméra suit le joueur
// et dézoome en combat de boss — voir GetCameraGroundBounds()). Traverse les ennemis sans
// jamais se détruire ni retourner au pool tant que l'arme existe.
public class BouncingOrbProjectile : MonoBehaviour
{
    [Header("Anti-spam de dégâts")]
    [Tooltip("Délai minimum entre deux dégâts sur le MÊME ennemi, puisque l'orbe le traverse au lieu de disparaître au contact (contrairement à un projectile classique).")]
    [SerializeField] private float _hitCooldown = 0.5f;

    [Header("Sécurité rebond")]
    [Tooltip("Si aucune caméra valide n'est trouvée, l'orbe utilise ce rayon de secours autour du joueur plutôt que de partir à l'infini.")]
    [SerializeField] private float _fallbackBoundsRadius = 12f;

    [Tooltip("Rayon utilisé si aucun SphereCollider n'est trouvé sur ce prefab pour calculer automatiquement où rebondit le BORD de l'orbe (pas son centre).")]
    [SerializeField] private float _fallbackOrbRadius = 0.5f;

    private float _damage;
    private float _speed;
    private Vector3 _direction;
    private float _groundY;
    private float _orbRadius; // AJOUTÉ — rayon réel de l'orbe, pour rebondir sur son BORD
    private string _poolKey;
    private Transform _playerTransform;

    private readonly Dictionary<int, float> _recentHits = new Dictionary<int, float>();
    private List<int> _hitCleanupBuffer;

    // AJOUTÉ (2026-10-05) - retour utilisateur : "il faut travailler sur les animations des compétences [...]
    // pour les autres il y a rien" - l'Orbe rebondissant n'avait ni traînée ni éclat d'impact. Couleur azur
    // (ColorBouncingOrb, même teinte que les chiffres de dégâts).
    private TrailRenderer _trail;

    // CORRIGÉ (2026-11-29, retour utilisateur : « quand l'orbe rebondit [...] des fois ça se double », « quand elles partent
    // du milieu [...] une grosse épaisseur ») - le ruban se superposait à lui-même (demi-tour) ou à ceux des autres (départ
    // commun). Au rebond, l'ancienne queue se rétracte en un instant puis repousse dans la nouvelle direction ; au
    // départ, le sillage ne commence qu'une fois l'orbe écartée du centre, et s'élargit progressivement.
    private const float TrailTime = 0.6f, TrailRetract = 0.1f;
    private float _trailSince = 10f, _trailBorn = 10f;
    private Vector3 _trailDirection, _spawnPosition;

    private void UpdateTrail(float dt)
    {
        if (_trail == null) return;
        if (!_trail.emitting)
        {
            if ((transform.position - _spawnPosition).sqrMagnitude < _orbRadius * _orbRadius * 4f) { _trailDirection = _direction; return; }
            _trail.Clear();
            _trail.emitting = true;
            _trailBorn = 0f;
        }
        if (Vector3.Dot(_direction, _trailDirection) < 0.94f) _trailSince = 0f;   // virage de plus de 20°
        _trailDirection = _direction;
        _trailSince += dt;
        _trailBorn += dt;
        float length = _trailSince < TrailRetract ? Mathf.Lerp(TrailTime, 0.04f, _trailSince / TrailRetract)
                     : Mathf.Min(TrailTime, 0.04f + (_trailSince - TrailRetract));
        _trail.time = Mathf.Min(length, 0.04f + _trailBorn);
        _trail.widthMultiplier = _orbRadius * 2.4f * Mathf.Lerp(0.35f, 1f, Mathf.Clamp01(_trailBorn / 0.35f));
    }

    private void Awake()
    {
        _poolKey = name.Replace("(Clone)", "").Trim();

        // AJOUTÉ — lit le vrai rayon depuis le SphereCollider du prefab (en tenant compte
        // de son échelle), plutôt qu'une valeur codée en dur qui se désynchroniserait
        // silencieusement si tu changes la taille du prefab dans l'Inspector plus tard.
        // CORRIGÉ (2026-11-08, retour utilisateur : "la collision entre les orbes rebondissantes se fait au centre de
        // l'orbe et pas sur sa surface") - le SphereCollider est sur l'enfant visuel « Sphere » (rayon 0,5 x échelle
        // 2,5 = 1,25), pas sur la racine : GetComponent renvoyait null et le rayon retombait sur 0,5.
        SphereCollider sphereCollider = GetComponentInChildren<SphereCollider>(true);
        _orbRadius = sphereCollider != null
            ? sphereCollider.radius * sphereCollider.transform.lossyScale.x
            : _fallbackOrbRadius;

        // RÉGLÉ (2026-10-05) - 1er essai (0,22 de large, 65% d'opacité, bleu) quasi invisible en jeu : confirmé par
        // diagnostic (le TrailRenderer existait bien, se remplissait bien - juste trop fin/transparent pour se voir
        // à l'écran, surtout vu l'angle de caméra assez plongeant qui aplatit visuellement la traînée). Élargie et
        // éclaircie jusqu'à bien se voir sans devenir un gros ruban blanc criard (testé en Play, capture à l'appui).
        _trail = gameObject.AddComponent<TrailRenderer>();
        // (2026-11-23, retour utilisateur : « mets aussi une traînée derrière ») - traînée large et douce, de la largeur de
        // l'orbe, qui se resserre : un sillage de cristal bleu glacier bien lisible.
        // (2026-11-25, retour utilisateur : « pas assez visible, elle doit faire la largeur de la boule ») - largeur = diamètre
        // de l'orbe, gardée pleine sur la première moitié avant de s'effiler, plus longue et plus opaque.
        _trail.time = 0.6f;
        _trail.minVertexDistance = 0.05f;
        // (2026-11-25, retour : « on voit que la ligne est vraiment tracée, bords des deux côtés très visibles ») - le ruban
        // a maintenant des bords fondus (texture T_TrailSoftEdge de M_FX_SoftTrail) : un peu plus large que l'orbe pour que
        // la partie bien visible garde la largeur de la boule.
        _trail.widthMultiplier = _orbRadius * 2.4f;
        _trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.45f, 0.88f), new Keyframe(1f, 0f));
        // (2026-11-23, orbe de cristal) traînée bleu glacier de l'illustration au lieu de la couleur des dégâts (jaune)
        _trail.startColor = new Color(0.74f, 0.88f, 1f, 0.85f);
        _trail.endColor = new Color(0.62f, 0.6f, 0.98f, 0f);
        Material soft = Resources.Load<Material>("FX/M_FX_SoftTrail");
        _trail.sharedMaterial = soft != null ? soft : new Material(Shader.Find("Sprites/Default"));   // (2026-12-06, audit) plus de matériau créé pour rien
        _trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _trail.receiveShadows = false;
        _trail.sortingOrder = 3;
    }

    // AJOUTÉ - même raison que OrbitalProjectile.OnEnable : sans ça, un orbe recyclé dessinerait une traînée
    // reliant sa position précédente à sa nouvelle position de réapparition.
    private void OnEnable()
    {
        if (_trail != null) _trail.Clear();
        if (!s_active.Contains(this)) s_active.Add(this);
    }

    private void OnDisable() => s_active.Remove(this);

    // Orbes actives : le contact orbe-orbe est testé à chaque image sur la distance entre centres (somme des rayons),
    // au lieu d'attendre le chevauchement des BoxCollider déclencheurs (2 de large, plus petits que la sphère de 2,5) :
    // le rebond part dès que les SURFACES se touchent.
    private static readonly List<BouncingOrbProjectile> s_active = new List<BouncingOrbProjectile>();

    private void LateUpdate()
    {
        if (GameManager.Instance != null && (GameManager.Instance.IsGameOver || GameManager.Instance.IsPaused)) return;
        for (int i = 0; i < s_active.Count; i++)
        {
            BouncingOrbProjectile other = s_active[i];
            if (other != null && other != this && other.isActiveAndEnabled) BounceOffOrb(other);
        }
    }

    public void Init(Vector3 direction, float damage, float speed, float groundY)
    {
        _direction = direction.sqrMagnitude > 0.01f ? direction.normalized : Vector3.right;
        _damage = damage;
        _speed = speed;
        _groundY = groundY;
        _recentHits.Clear();

        _spawnPosition = transform.position;
        _spawnPosition.y = groundY;
        _trailDirection = _direction;
        _trailSince = 10f;
        if (_trail != null) { _trail.Clear(); _trail.emitting = false; }

        if (_playerTransform == null)
        {
            GameObject player = GameObject.FindWithTag("Player");
            if (player != null) _playerTransform = player.transform;
        }
    }

    public void SetStats(float damage, float speed)
    {
        _damage = damage;
        _speed = speed;
    }

    private void Update()
    {
        if (GameManager.Instance != null && (GameManager.Instance.IsGameOver || GameManager.Instance.IsPaused)) return;

        // MODIFIÉ — combine la limite caméra ET la limite de map, rétrécies du rayon
        // de l'orbe (voir GetEffectiveBounds()).
        Bounds bounds = GetEffectiveBounds();
        Vector3 nextPos = transform.position + _direction * _speed * Time.deltaTime;

        // Rebond indépendant sur chaque axe (comme un pong classique), pour gérer
        // correctement le cas où l'orbe touche un coin sur les deux axes à la fois.
        bool bounced = false;
        // Rebond seulement si l'orbe va VERS ce bord : une orbe restée derrière le bord (qui suit la caméra) et qui
        // repart déjà vers l'intérieur était renvoyée vers l'extérieur à chaque image, et restait collée au bord.
        if ((nextPos.x <= bounds.min.x && _direction.x < 0f) || (nextPos.x >= bounds.max.x && _direction.x > 0f))
        {
            _direction.x = -_direction.x;
            nextPos.x = Mathf.Clamp(nextPos.x, bounds.min.x, bounds.max.x);
            bounced = true;
        }
        if ((nextPos.z <= bounds.min.z && _direction.z < 0f) || (nextPos.z >= bounds.max.z && _direction.z > 0f))
        {
            _direction.z = -_direction.z;
            nextPos.z = Mathf.Clamp(nextPos.z, bounds.min.z, bounds.max.z);
            bounced = true;
        }
        if (bounced) _direction = KeepAwayFromAxes(_direction);
        nextPos.x = Mathf.Clamp(nextPos.x, bounds.min.x, bounds.max.x);
        nextPos.z = Mathf.Clamp(nextPos.z, bounds.min.z, bounds.max.z);

        nextPos.y = _groundY;
        transform.position = nextPos;
        UpdateTrail(Time.deltaTime);

        CleanupHitCooldowns();
    }

    // AJOUTÉ (2026-10-28, retour utilisateur : même comportement que les orbes de Sillage Boueux) - une orbe dont la
    // trajectoire était presque parallèle à un bord se faisait pousser le long de l'écran par ce bord quand le joueur
    // avançait (le bord suit la caméra) : elle restait collée contre lui. Après chaque rebond, chaque axe garde au moins
    // MinAxis : l'orbe repart toujours franchement vers l'intérieur. Vitesse (_speed) jamais modifiée.
    private const float MinAxis = 0.35f;

    private static Vector3 KeepAwayFromAxes(Vector3 d)
    {
        if (Mathf.Abs(d.x) < MinAxis) d.x = MinAxis * (d.x < 0f ? -1f : 1f);
        if (Mathf.Abs(d.z) < MinAxis) d.z = MinAxis * (d.z < 0f ? -1f : 1f);
        d.y = 0f;
        return d.normalized;
    }

    // Calcule le rectangle visible par la caméra actuelle, projeté sur le plan du sol.
    // HYPOTHÈSE — caméra orthographique (confirmé : CinemachineVirtualCamera, Ortho Size 10),
    // sol globalement plat au niveau Y du joueur. Recalculé chaque frame car la caméra suit
    // le joueur ET dézoome dynamiquement pendant les combats de boss (BossCameraZoom) — un
    // cache figé au spawn de l'orbe deviendrait rapidement faux.
    private Bounds GetCameraGroundBounds()
    {
        Camera cam = Camera.main;
        if (cam == null)
        {
            // Filet de sécurité : pas de caméra trouvée (device en train de charger la scène,
            // caméra mal taguée MainCamera, etc.) → zone de secours autour du joueur plutôt
            // que de laisser l'orbe filer sans jamais rebondir.
            Vector3 center = _playerTransform != null ? _playerTransform.position : transform.position;
            return new Bounds(center, Vector3.one * (_fallbackBoundsRadius * 2f));
        }

        Plane groundPlane = new Plane(Vector3.up, new Vector3(0f, _groundY, 0f));

        Vector3 corner0 = ViewportPointOnGround(cam, groundPlane, new Vector3(0f, 0f, 0f));
        Vector3 corner1 = ViewportPointOnGround(cam, groundPlane, new Vector3(1f, 1f, 0f));

        Bounds bounds = new Bounds();
        bounds.SetMinMax(
            new Vector3(Mathf.Min(corner0.x, corner1.x), _groundY, Mathf.Min(corner0.z, corner1.z)),
            new Vector3(Mathf.Max(corner0.x, corner1.x), _groundY, Mathf.Max(corner0.z, corner1.z))
        );
        return bounds;
    }

    // AJOUTÉ — fusionne la limite caméra avec la limite RÉELLE de la map (WaveManager.
    // MapBoundaryUtils.ZoneHalfSize), pour que l'orbe ne dépasse jamais les murs de jeu
    // même si la caméra affiche une zone qui va au-delà (joueur près d'un bord de map).
    // Rétrécit ensuite le résultat du rayon de l'orbe, pour que ce soit son BORD qui
    // touche la limite, pas son centre.
    private Bounds GetEffectiveBounds()
    {
        Bounds cameraBounds = GetCameraGroundBounds();
        // MODIFIÉ (2026-10-19, diagnostic complet - refonte de la forme de carte) - un seul mapHalf symétrique ne
        // décrit plus la carte (tunnel du Violent, X infini ; boîte resserrée de l'Apocalyptique) : bornes séparées
        // par axe (Mathf.Max/Min gèrent nativement ±Infinity sur l'axe sans mur, aucun cas particulier requis).
        float minX = Mathf.Max(cameraBounds.min.x, MapBoundaryUtils.MinX) + _orbRadius;
        float maxX = Mathf.Min(cameraBounds.max.x, MapBoundaryUtils.MaxX) - _orbRadius;
        float minZ = Mathf.Max(cameraBounds.min.z, MapBoundaryUtils.MinZ) + _orbRadius;
        float maxZ = Mathf.Min(cameraBounds.max.z, MapBoundaryUtils.MaxZ) - _orbRadius;

        // Garde-fou — si la zone effective devient dégénérée (min > max, ex: caméra très
        // dézoomée sur une carte plus petite que le diamètre de l'orbe, cas extrême), on
        // retombe sur le centre plutôt que produire un Bounds invalide qui ferait bugger
        // le Clamp plus haut.
        if (minX > maxX) { float c = (minX + maxX) * 0.5f; minX = maxX = c; }
        if (minZ > maxZ) { float c = (minZ + maxZ) * 0.5f; minZ = maxZ = c; }

        Bounds result = new Bounds();
        result.SetMinMax(new Vector3(minX, _groundY, minZ), new Vector3(maxX, _groundY, maxZ));
        return result;
    }

    private Vector3 ViewportPointOnGround(Camera cam, Plane groundPlane, Vector3 viewportPoint)
    {
        Ray ray = cam.ViewportPointToRay(viewportPoint);
        if (groundPlane.Raycast(ray, out float enter))
            return ray.GetPoint(enter);

        // Le rayon caméra ne croise pas le plan du sol (config caméra inhabituelle) —
        // repli sur la position actuelle de l'orbe pour ne jamais planter/produire un
        // Bounds invalide (min > max).
        return transform.position;
    }

    private void OnTriggerEnter(Collider other) { TryHit(other); TryBounceOffOrb(other); }
    private void OnTriggerStay(Collider other) { TryHit(other); TryBounceOffOrb(other); }

    // Choc entre 2 orbes rebondissantes (2026-09-27 : elles se traversaient sans interagir).
    // MODIFIÉ (2026-10-01, retour utilisateur : "leur vitesse est modifiée après l'impact") : ce n'est plus
    // un choc élastique (qui échangeait les composantes de vitesse et changeait donc la vitesse de chaque
    // orbe). Chaque orbe ne fait plus que RÉFLÉCHIR sa direction sur la normale de contact, comme sur un
    // mur : sa vitesse (_speed) n'est jamais touchée.
    private void TryBounceOffOrb(Collider other)
    {
        other.TryGetComponent(out BouncingOrbProjectile otherOrb);
        if (otherOrb == null || otherOrb == this) return;
        BounceOffOrb(otherOrb);
    }

    private void BounceOffOrb(BouncingOrbProjectile otherOrb)
    {
        // Une seule des 2 orbes traite la collision (celle avec le plus petit InstanceID) - sinon les 2
        // recalculeraient le même rebond indépendamment le même frame, avec un risque de double-application.
        if (GetInstanceID() >= otherOrb.GetInstanceID()) return;

        // Normale aplatie sur le plan du sol : les orbes se déplacent toujours à _groundY.
        Vector3 delta = otherOrb.transform.position - transform.position;
        delta.y = 0f;
        float dist = delta.magnitude;
        float minDist = _orbRadius + otherOrb._orbRadius;
        if (dist >= minDist || dist < 0.0001f) return;

        Vector3 normal = delta / dist; // pointe de this vers otherOrb

        Vector3 velA = _direction * _speed;
        Vector3 velB = otherOrb._direction * otherOrb._speed;

        // Ne rebondit (change de direction) que si elles se rapprochent encore - évite un rebond répété en
        // boucle si elles restent chevauchées un instant après coup. Dot(velA-velB, normal) > 0 <=> la distance
        // entre les 2 diminue.
        float approachSpeed = Vector3.Dot(velA - velB, normal);

        // CORRIGÉ (2026-10-11, retour utilisateur : "des fois il y a un bug avec les orbes rebondissantes, des
        // fois elles sont collées") - la séparation plus bas était à l'intérieur du "if (approachSpeed <= 0f)
        // return;" : si les 2 orbes finissaient avec une vitesse IDENTIQUE (même direction, même vitesse - ex.
        // spawnées ensemble par la Fusion Orbes Jumeaux, ou reflétées la même frame sur le même mur), approachSpeed
        // restait à 0 pour toujours (Dot(velA-velB, normal) = Dot(zéro, normal) = 0) : ce early return sautait
        // AUSSI la séparation, donc les 2 orbes continuaient à se chevaucher indéfiniment en dérivant collées l'une
        // à l'autre, sans jamais pouvoir s'écarter. La séparation doit s'appliquer dès qu'elles se chevauchent,
        // qu'elles se rapprochent ou non - seul le changement de DIRECTION reste conditionné à approachSpeed > 0
        // (pour ne jamais rebondir en boucle sur un contact déjà résolu).
        if (approachSpeed > 0f)
        {
            // Chaque orbe ne réfléchit sa direction QUE si elle se dirige vers l'autre (sinon, ex. une orbe qui
            // s'éloigne pendant que l'autre la rattrape, la réfléchir l'enverrait vers l'autre au lieu de l'en
            // éloigner). Vector3.Reflect conserve la longueur : _speed n'est jamais modifié.
            if (Vector3.Dot(_direction, normal) > 0f)
                _direction = Vector3.Reflect(_direction, normal).normalized;
            if (Vector3.Dot(otherOrb._direction, normal) < 0f)
                otherOrb._direction = Vector3.Reflect(otherOrb._direction, normal).normalized;
        }

        // Sépare les 2 orbes de la moitié du chevauchement chacune, pour ne pas rester imbriquées et
        // redéclencher le même rebond en boucle la frame suivante.
        float overlap = minDist - dist;
        Vector3 separation = normal * (overlap * 0.5f + 0.01f);
        transform.position -= separation;
        otherOrb.transform.position += separation;
    }

    private const float BodyHitMargin = 0.35f;

    private void TryHit(Collider other)
    {
        if (!other.CompareTag("Enemy")) return;

        int id = other.GetInstanceID();
        if (_recentHits.TryGetValue(id, out float lastHitTime) && Time.time - lastHitTime < _hitCooldown)
            return;

        // AJOUTÉ (2026-10-27, hitbox des boss) - la boîte d'un boss englobe son corps (voir BossBodyShape) : l'orbe ne
        // touche que le corps lui-même (OnTriggerStay retente à chaque pas physique).
        if (other.TryGetComponent(out BossBase bodyCheck) && !bodyCheck.IsOnBody(transform.position, BodyHitMargin))
            return;

        _recentHits[id] = Time.time;

        // Buffs dynamiques du joueur (Concentration) lus à l'impact. 1f si inactif.
        float dmg = _damage * PlayerBuffs.OutgoingDamageMultiplier;

        other.TryGetComponent(out EnemyBase enemy);
        if (enemy != null)
        {
            enemy.TakeDamage(dmg, DamageNumberSpawner.ColorBouncingOrb);
            ImpactSparkVFX.Spawn(transform.position, DamageNumberSpawner.ColorBouncingOrb);
            return;
        }
        other.TryGetComponent(out BossBase boss);
        if (boss != null)
        {
            boss.TakeDamage(dmg, DamageNumberSpawner.ColorBouncingOrb);
            ImpactSparkVFX.Spawn(transform.position, DamageNumberSpawner.ColorBouncingOrb);
        }
    }

    // Nettoie régulièrement le dictionnaire de cooldowns pour éviter qu'il ne grossisse
    // indéfiniment sur 15 minutes de run avec un flux constant d'ennemis différents traversés.
    private void CleanupHitCooldowns()
    {
        if (_recentHits.Count == 0) return;

        _hitCleanupBuffer ??= new List<int>();
        _hitCleanupBuffer.Clear();

        foreach (var kvp in _recentHits)
        {
            if (Time.time - kvp.Value >= _hitCooldown)
                _hitCleanupBuffer.Add(kvp.Key);
        }
        for (int i = 0; i < _hitCleanupBuffer.Count; i++)
            _recentHits.Remove(_hitCleanupBuffer[i]);
    }
}