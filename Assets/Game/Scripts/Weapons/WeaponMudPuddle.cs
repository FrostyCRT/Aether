using UnityEngine;
using System.Collections.Generic;

public class WeaponMudPuddle : MonoBehaviour
{
    [Header("Stats")]
    [Tooltip("Temps entre le début d'une vague et le début de la suivante. Si cette valeur est INFÉRIEURE à la durée de vie d'une flaque (_puddleDuration), la vague précédente sera forcée à expirer immédiatement pour garantir la synchronisation — voir SpawnWave().")]
    [SerializeField] private float _spawnInterval = 4f;
    [SerializeField] private float _puddleDuration = 3f;
    // MODIFIE - 1.3 -> 1.8 (+38%), flaques agrandies a la demande de l'utilisateur.
    [SerializeField] private float _puddleRadius = 2.05f;   // 2026-11-29 : « légèrement plus grande » (était 1,8)
    [SerializeField] private float _slowMultiplier = 0.6f; // -40%

    [Tooltip("Dégâts par seconde infligés par une flaque. Le doc de design ne mentionnait que du ralentissement — ce léger DPS a été ajouté pour que l'upgrade ait une contribution offensive sur 15 min, cohérent avec la fusion 'Marécage Maudit' qui parle de DPS accru. Mets à 0 si tu préfères un pur outil de contrôle.")]
    [SerializeField] private float _damagePerSecond = 40f; // MODIFIE - x10, cf. rescale global des degats/PV

    [Header("Placement (anneau déterministe, pas de hasard)")]
    // MODIFIE - 5 -> 6.5 (+30%), agrandi en proportion du rayon des flaques pour
    // que l'anneau ne devienne pas trop serre/superpose autour du joueur
    // maintenant que chaque flaque est plus grande.
    [SerializeField] private float _spawnDistance = 6.5f;
    [Tooltip("Hauteur Y ABSOLUE au sol (pas relative au joueur). Le joueur/les ennemis sont à hauteur de centre de collider, donc hériter de leur Y plaçait la flaque au milieu des ennemis au lieu d'être plaquée au sol.")]
    [SerializeField] private float _groundY = 0.2f;

    [Tooltip("Fait tourner légèrement l'angle de départ de l'anneau à chaque nouvelle vague (déterministe, PAS aléatoire) pour que le motif ne soit pas parfaitement identique à chaque fois. Mets à 0 pour un anneau toujours identique en orientation.")]
    [SerializeField] private float _rotationPerWave = 25f;
    private float _currentWaveRotation = 0f;

    [SerializeField] private int _puddleCount = 3;

    [Header("Références")]

    private float _waveTimer = 0f;
    private readonly List<GameObject> _activePuddles = new List<GameObject>();

    // AJOUTE - dernier des 7 armes exclusives/universelles a manquer le bonus de
    // Reputation Degats (Fireball/Aura/Knives/Orbital/Lightning/BouncingOrb deja
    // corriges). Tourne avant Init(), meme raisonnement d'ordre synchrone.
    private void Awake()
    {
        _waveTimer = WeaponBase.FirstActivationTimer(_spawnInterval);   // (2026-12-06, retour utilisateur : sort trop long à se déployer) - 1er effet ~0,4 s après le choix de la carte, pas après une recharge complète
        if (MetaProgressionManager.Instance != null)
        {
            float bonusDamage = MetaProgressionManager.Instance.GetReputationBonusDamage();
            _damagePerSecond += _damagePerSecond * bonusDamage;
        }
    }

    // 2026-12-02 : plus de prefab passé (les flaques viennent du pool « MudPuddleZone »)
    public void Init() { }

    public void AddPuddle()
    {
        _puddleCount++;
    }

    // Lu par l'info-bulle du menu Pause (UpgradeData.GetCurrentStateDescription).
    public int PuddleCount => _puddleCount;

    public void AddDamage(float value) => _damagePerSecond += _damagePerSecond * value;

    // Lu par UpgradeData.ApplyFusionResult() pour hériter des dégâts déjà accumulés au moment d'une fusion.
    public float CurrentDamagePerSecond => _damagePerSecond;

    private void Update()
    {
        if (GameManager.Instance != null && GameManager.Instance.IsGameOver) return;
        if (GameManager.Instance != null && GameManager.Instance.IsPaused) return;
        if (WeaponBase.AutoFireDisabled) return;   // didacticiel : tir coupé pendant les étapes de déplacement

        _waveTimer += Time.deltaTime;
        if (_waveTimer >= _spawnInterval)
        {
            SpawnWave();
            _waveTimer = 0f;
        }
    }

    private void SpawnWave()
    {
        if (ObjectPool.Instance == null) return;

        ForceExpireAllActivePuddles();

        int slotCount = Mathf.Max(1, _puddleCount);
        float angleStep = 360f / slotCount;

        for (int i = 0; i < slotCount; i++)
        {
            float angle = _currentWaveRotation + angleStep * i;
            float rad = angle * Mathf.Deg2Rad;
            Vector3 offset = new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad)) * _spawnDistance;
            // CORRIGÉ (2026-11-08, retour utilisateur : "la boue n'est pas centrée pareil par rapport aux orbitaux et à
            // l'aura") - même centre visuel que l'Aura et les Orbitaux (WeaponOrbital.VisualCenterZ : sous la caméra
            // orthographique inclinée, le pivot du joueur tombe sous son corps à l'écran).
            Vector3 spawnPos = transform.position + new Vector3(0f, 0f, WeaponOrbital.VisualCenterZ) + offset;
            // MODIFIÉ (2026-10-18, diagnostic complet - audit §10) - WaveManager.MapBoundaryUtils (copie imbriquée
            // en double) a été supprimée ; référence désormais la classe autonome Systems/MapBoundaryUtils.cs.
            spawnPos = MapBoundaryUtils.ClampToZone(spawnPos);
            spawnPos.y = _groundY;

            GameObject puddleGO = ObjectPool.Instance.Get("MudPuddleZone", spawnPos, Quaternion.identity);
            if (puddleGO == null) continue;

            puddleGO.TryGetComponent(out MudPuddleZone zone);
            if (zone != null)
                zone.Init(_puddleDuration, _puddleRadius, _slowMultiplier, _damagePerSecond);

            _activePuddles.Add(puddleGO);
        }

        _currentWaveRotation = (_currentWaveRotation + _rotationPerWave) % 360f;
    }

    private void ForceExpireAllActivePuddles()
    {
        for (int i = 0; i < _activePuddles.Count; i++)
        {
            if (_activePuddles[i] == null) continue;
            _activePuddles[i].TryGetComponent(out MudPuddleZone zone);
            if (zone != null) zone.ForceExpire();
        }
        _activePuddles.Clear();
    }
}