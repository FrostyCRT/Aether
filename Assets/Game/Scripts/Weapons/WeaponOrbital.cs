using UnityEngine;
using System.Collections.Generic;

public class WeaponOrbital : MonoBehaviour
{
    [Header("Stats")]
    [SerializeField] private float _baseDamage = 150f; // MODIFIE - x10, cf. rescale global des degats/PV
    [SerializeField] private float _orbitRadius = 4.5f;   // MODIFIÉ (2026-12-06, retour utilisateur : distance par défaut plus loin) - était 3
    [SerializeField] private float _orbitSpeed = 180f;
    [SerializeField] private int _orbitalCount = 2;

    [Header("Contrôle Range (A/E)")]
    [SerializeField] private float _minOrbitRadius = 2.4f;   // 2026-11-28 : un espace est toujours gardé autour du héros
    [SerializeField] private float _maxOrbitRadius = 10f;   // MODIFIÉ (2026-11-06, retour utilisateur : 12 "un peu trop", "un entre 2 avec la précédente limite") - était 8 puis 12
    [SerializeField] private float _rangeChangeSpeed = 2f;

    [Header("Références")]
    [SerializeField] private GameObject _orbitalPrefab;

    [Header("Limites")]
    [SerializeField] private int _maxOrbitalCount = 10;

    // AJOUTÉ (2026-10-20, retour utilisateur : "la range des orbitaux et de l'aura n'est pas la même par rapport
    // au centre [...] je pense que c'est parce que les orbitaux sont en hauteur et pas au sol comme l'aura") -
    // diagnostic confirmé : Update() ci-dessous plaçait chaque orbe à transform.position.y, soit la hauteur de
    // TORSE du joueur (~1,5, voir WeaponAura._ringGroundY/_fillGroundY et CrystalSystem._novaGroundY pour le même
    // problème déjà corrigé ailleurs) - avec une caméra inclinée (pas purement zénithale), une orbite à hauteur de
    // torse se projette décalée par rapport à un cercle au sol de même rayon (celui de l'Aura), au lieu d'être
    // concentrique. Même technique de correction que WeaponAura (hauteur ABSOLUE au sol, pas relative au joueur).
    [SerializeField] private float _groundY = 0.2f;

    // AJOUTÉ (2026-11-06, retour utilisateur : "pas centrés exactement sur le joueur") - au sol, sous une caméra inclinée
    // à 65°, le centre du cercle tombe sous les pieds du héros : mesuré 21 px SOUS son corps en 1080p (514 contre 535),
    // quel que soit le rayon (caméra orthographique). Ce décalage vers le haut de l'écran recentre le cercle sur le corps,
    // sans le remonter en hauteur. Partagé avec l'Aura et les fusions orbitales pour que tout reste concentrique.
    public const float VisualCenterZ = 0.5f;

    private float _upgradeDamageModifier = 0f;
    private float _currentDamage;

    private readonly List<GameObject> _orbitals = new List<GameObject>();
    private readonly List<OrbitalProjectile> _orbitalScriptsCache = new List<OrbitalProjectile>();
    private float _currentAngle = 0f;
    private bool _isInitialized = false;

    public bool IsMaxOrbital() => _orbitalCount >= _maxOrbitalCount;

    // AJOUTE (2026-09-27) - sans ça, quand ce composant est détruit AVANT la fin de la partie (ex: fusion
    // ManaVortex/ThunderingOrbs qui fait Object.Destroy(orbital) une fois les 2 armes sources maxées), les orbitaux
    // déjà en orbite restent orphelins : plus aucun Update() ne les repositionne, ils gardent leur dernier offset
    // LOCAL au joueur figé - et comme ce offset était calculé en espace MONDE juste avant, il se retrouve balayé
    // autour du joueur à chaque rotation de celui-ci (symptôme rapporté : "les orbes bougent en fonction de la
    // rotation du personnage"). Les rendre au pool coupe immédiatement ce lien.
    private void OnDestroy()
    {
        if (ObjectPool.Instance == null) return;
        foreach (GameObject orbital in _orbitals)
            if (orbital != null) ObjectPool.Instance.ReturnToPool("OrbitalProjectile", orbital);
    }

    // MODIFIE - applique le bonus de Reputation Degats AVANT le premier calcul de
    // _currentDamage, meme trou que Fireball/Aura/Knives corrige plus tot.
    private void Awake()
    {
        if (MetaProgressionManager.Instance != null)
        {
            float bonusDamage = MetaProgressionManager.Instance.GetReputationBonusDamage();
            _baseDamage += _baseDamage * bonusDamage;
        }
        UpdateCalculatedStats();
    }

    private void Start()
    {
        if (!_isInitialized && _orbitalPrefab != null)
        {
            SpawnOrbitals();
        }
    }

    public void Init(GameObject orbitalPrefab)
    {
        _orbitalPrefab = orbitalPrefab;
        SpawnOrbitals();
    }

    public void AddOrbital()
    {
        if (IsMaxOrbital())
        {
            Debug.LogWarning("[WeaponOrbital] AddOrbital() appelé alors que le plafond interne est atteint — vérifier la config UpgradeData/LevelUpManager, ce cas ne devrait jamais arriver en jeu normal.");
            return;
        }
        _orbitalCount++;
        SpawnOrbitals();
    }

    private void SpawnOrbitals()
    {
        _isInitialized = true;

        foreach (GameObject orbital in _orbitals)
        {
            if (orbital != null) ObjectPool.Instance.ReturnToPool("OrbitalProjectile", orbital);
        }

        _orbitals.Clear();
        _orbitalScriptsCache.Clear();

        for (int i = 0; i < _orbitalCount; i++)
        {
            GameObject orbital = ObjectPool.Instance.Get("OrbitalProjectile", transform.position, Quaternion.identity);

            if (orbital != null)
            {
                orbital.transform.SetParent(transform);
                _orbitals.Add(orbital);

                orbital.TryGetComponent(out OrbitalProjectile projScript);
                if (projScript != null)
                {
                    _orbitalScriptsCache.Add(projScript);
                    projScript.SetDamage(_currentDamage);
                    projScript.SetVariant(i);   // (2026-11-22) une rune différente par place : jamais deux pierres identiques
                }
            }
        }
    }

    private void Update()
    {
        if (GameManager.Instance != null && GameManager.Instance.IsGameOver) return;
        if (_orbitals.Count == 0) return;

        if (GameInput.Held(GameAction.OrbitShrink))
            _orbitRadius = Mathf.Max(_minOrbitRadius, _orbitRadius - _rangeChangeSpeed * Time.deltaTime);
        if (GameInput.Held(GameAction.OrbitGrow))
            _orbitRadius = Mathf.Min(_maxOrbitRadius, _orbitRadius + _rangeChangeSpeed * Time.deltaTime);

        _currentAngle += _orbitSpeed * WideOrbitSlowdown(_orbitRadius, SlowFromRadius) * Time.deltaTime;
        float angleStep = 360f / _orbitalCount;

        for (int i = 0; i < _orbitals.Count; i++)
        {
            if (_orbitals[i] == null) continue;

            float angle = (_currentAngle + angleStep * i) * Mathf.Deg2Rad;
            float x = Mathf.Cos(angle) * _orbitRadius;
            float z = Mathf.Sin(angle) * _orbitRadius;

            // toGround : annule la hauteur de torse du parent (transform.position.y) pour retomber sur une
            // hauteur ABSOLUE au sol (_groundY), même technique que WeaponAura.LateUpdate() (toGround).
            float toGround = _groundY - transform.position.y;
            Vector3 orbitOffset = new Vector3(x, toGround, z + VisualCenterZ);
            _orbitals[i].transform.position = transform.position + orbitOffset;
        }
    }

    // 2026-11-29 (retour utilisateur : « il faut que ça tourne moins vite quand c'est bien élargi ») - pleine vitesse
    // jusqu'au rayon de départ, puis de plus en plus lent : à 10 de rayon, les deux tiers (« trop lent » à 43 %). Partagé avec la
    // Constellation Orageuse.
    private const float SlowFromRadius = 3f;
    public static float WideOrbitSlowdown(float radius, float fromRadius) =>
        radius <= fromRadius ? 1f : Mathf.Pow(fromRadius / radius, 0.35f);

    private void UpdateCalculatedStats()
    {
        _currentDamage = _baseDamage * (1f + _upgradeDamageModifier);

        for (int i = 0; i < _orbitalScriptsCache.Count; i++)
        {
            if (_orbitalScriptsCache[i] != null)
            {
                _orbitalScriptsCache[i].SetDamage(_currentDamage);
            }
        }
    }

    public void AddDamage(float value)
    {
        _upgradeDamageModifier += value;
        UpdateCalculatedStats();
    }

    // Lu par UpgradeData.ApplyFusionResult() pour hériter des dégâts déjà accumulés au moment d'une fusion.
    public float CurrentDamage => _currentDamage;

    // Lu par UpgradeData.ApplyFusionResult() pour hériter le VRAI nombre d'orbitaux au moment d'une fusion (voir
    // WeaponFusionManaVortex/ThunderingOrbs - avant ce correctif, ces fusions fixaient le nombre d'orbites à 3 en
    // dur, quel que soit le nombre réel accumulé par le joueur (jusqu'à 5 avec Orbitaux maxé seul) : une fusion
    // perdait jusqu'à 2 orbites sur 5, soit -40% de dégâts orbitaux jamais compensés).
    public int OrbitalCount => _orbitalCount;
}