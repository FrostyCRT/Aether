using UnityEngine;
using System.Collections.Generic;

// FUSION (2026-10-18) : Orbe rebondissant + Boue, toutes les deux au palier max -> cette arme les remplace [universelle].
// REFAITE (2026-11-28, retour utilisateur) : simplement l'Orbe de cristal au max (mêmes orbes, mêmes rebonds), avec de la
// boue plaquée dessus (MudDrip) et des flaques laissées derrière (MudPuddleZone : ralentissement + dégâts).
public class WeaponFusionMudOrb : MonoBehaviour
{
    [Header("Orbes (hérités de l'Orbe rebondissant)")]
    [SerializeField] private int _orbCount = 2;
    [SerializeField] private int _maxOrbCount = 4;

    [Header("Sillage de boue (hérité de la Boue)")]
    // RÉGLÉ (2026-10-18, retour utilisateur : "ça doit vraiment faire comme une trainée, avec un délai entre chaque boue
    // de environ moins d'1 sec" puis "je veux que tu mette 0,7 au lieu de 0,45").
    [SerializeField] private float _trailDropInterval = 0.7f;
    [SerializeField] private float _puddleDuration = 5f;
    [SerializeField] private float _puddleRadius = 2.05f;   // 2026-11-29 : « légèrement plus grande » (était 1,8)
    [SerializeField] private float _slowMultiplier = 0.6f;
    [SerializeField] private float _groundY = 0.2f;

    private float _orbDamage;
    private float _orbSpeed;
    private float _puddleDamagePerSecond;
    private float _trailTimer;
    private bool _initialized;

    private readonly List<GameObject> _trailPuddles = new List<GameObject>();
    // REFAIT (2026-11-28, retour utilisateur : « mal faite [...] reprends l'orbe de cristal au max et ajoute la boue qui y
    // coule ») - les orbes sont les VRAIS Orbes de cristal (même déplacement, rebonds, impacts), enrobés de boue, qui
    // laissent des flaques derrière eux.
    private const float DamageMultiplier = 2.5f;
    private readonly List<BouncingOrbProjectile> _orbs = new List<BouncingOrbProjectile>();
    private readonly List<GameObject> _mud = new List<GameObject>();

    // Appelé une fois par UpgradeData.ApplyFusionResult, juste après AddComponent. inheritedOrbDamage/inheritedSpeed/
    // inheritedOrbCount viennent de WeaponBouncingOrb (déjà boostés par la Réputation/les picks précédents) ;
    // inheritedPuddleDamage vient de WeaponMudPuddle, même principe.
    public void Init(float inheritedOrbDamage, float inheritedSpeed, int inheritedOrbCount, float inheritedPuddleDamage)
    {

        // MESURÉ (2026-10-28) en partie réelle, Violent 3:20 -> 4:20, joueur invincible qui tourne lentement en rond, tir de
        // base et Nova coupés, dégâts des deux côtés divisés par 6 (au-delà, la fusion tue la horde aussi vite qu'elle
        // apparaît et la mesure plafonne vers 3 000 PV/s). Orbe + Boue maxés = 1 100 PV/s. Retenu : orbe x4 (rayon de
        // contact 1 m, celui du grand disque de l'ancien orbe), sillage x2,6 = 2 753 PV/s, soit x2,5 (fourchette des
        // autres fusions, x2,2 à x2,9). Avant cette passe : orbe x2,5, sillage x1,5.
        _puddleDamagePerSecond = Mathf.Max(1f, inheritedPuddleDamage) * 2.6f;
        _orbCount = Mathf.Clamp(Mathf.Max(_orbCount, inheritedOrbCount), 1, _maxOrbCount);

        _orbDamage = Mathf.Max(1f, inheritedOrbDamage) * DamageMultiplier;
        _orbSpeed = Mathf.Max(1f, inheritedSpeed);
        SpawnOrbs();
        _initialized = true;
    }

    private void SpawnOrbs()
    {
        if (ObjectPool.Instance == null) return;
        float start = Random.Range(0f, 360f);
        while (_orbs.Count < _orbCount)
        {
            GameObject go = ObjectPool.Instance.Get("BouncingOrbProjectile", WeaponBase.StaffOrigin(this), Quaternion.identity);   // (2026-12-05) sort du cristal du bâton
            if (go == null || !go.TryGetComponent(out BouncingOrbProjectile orb)) break;
            float a = (start + 360f * _orbs.Count / _orbCount + 45f) * Mathf.Deg2Rad;
            orb.Init(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), _orbDamage, _orbSpeed, transform.position.y);
            _orbs.Add(orb);
            _mud.Add(MudDrip.Attach(go.transform));
            Transform drops = go.transform.Find("MudDrops");
            if (drops != null) _mud.Add(drops.gameObject);
        }
    }

    public void AddDamage(float value)
    {
        _orbDamage += _orbDamage * value;
        _puddleDamagePerSecond += _puddleDamagePerSecond * value;
        foreach (BouncingOrbProjectile orb in _orbs)
            if (orb != null) orb.SetStats(_orbDamage, _orbSpeed);
    }

    public int OrbCount => _orbCount;

    private void Update()
    {
        if (!_initialized) return;
        if (GameManager.Instance != null && (GameManager.Instance.IsGameOver || GameManager.Instance.IsPaused)) return;

        _trailPuddles.RemoveAll(go => go == null || !go.activeInHierarchy);
        _trailTimer += Time.deltaTime;
        if (_trailTimer >= _trailDropInterval)
        {
            _trailTimer = 0f;
            DropTrailPuddles();
        }
    }

    private void DropTrailPuddles()
    {
        if (ObjectPool.Instance == null) return;
        foreach (BouncingOrbProjectile orb in _orbs)
        {
            if (orb == null) continue;
            Vector3 spawnPos = orb.transform.position;
            spawnPos.y = _groundY;

            GameObject puddleGO = ObjectPool.Instance.Get("MudPuddleZone", spawnPos, Quaternion.identity);
            if (puddleGO == null) continue;

            puddleGO.TryGetComponent(out MudPuddleZone zone);
            if (zone != null)
                zone.Init(_puddleDuration, _puddleRadius, _slowMultiplier, _puddleDamagePerSecond);
            _trailPuddles.Add(puddleGO);
        }
    }

    // Rectangle visible par la caméra, projeté au sol, croisé avec les murs de la carte (même règle que l'Orbe
    // rebondissant et la Valse des Lames).
    private void OnDestroy()
    {
        foreach (GameObject mud in _mud)
            if (mud != null) Destroy(mud);
        if (ObjectPool.Instance != null)
            foreach (BouncingOrbProjectile orb in _orbs)
                if (orb != null) ObjectPool.Instance.ReturnToPool("BouncingOrbProjectile", orb.gameObject);
        foreach (GameObject puddle in _trailPuddles)
        {
            if (puddle == null) continue;
            puddle.TryGetComponent(out MudPuddleZone zone);
            if (zone != null) zone.ForceExpire();
        }
    }
}
