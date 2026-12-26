using System.Collections;
using UnityEngine;

// AJOUTÉ (2026-10-18, diagnostic complet - décision "mort de boss") : remplace le burst de gemmes d'XP à la mort
// d'un vrai boss (voir BossBase.Die, branche !IsSummoned) par ce coffre à ramasser. L'ancien système donnait de
// l'XP qui pouvait être "gâchée" (XP partielle sans level-up visible) ou au contraire déclencher une cascade de
// plusieurs cartes à la fois, peu lisible. Ce coffre accorde TOUJOURS exactement _freePicks tirages de carte
// complets (3 choix à chaque fois, via LevelUpManager.GrantFreePicks) sans jamais donner d'XP - une récompense
// fixe et cérémoniale plutôt qu'un gain variable. Depuis le 2026-10-27, ces tirages sont aussi de vrais niveaux
// (voir OpenRoutine et XPSystem.GrantBonusLevels). Instance poolée (ObjectPool, tag "BossChest"), suit le même
// patron que MudPuddleZone/BouncingOrbProjectile (Get/Init/retour au pool par l'objet lui-même).
public class BossChest : MonoBehaviour
{
    [Header("Récompense")]
    [SerializeField] private int _freePicks = 2;

    [Header("Apparition")]
    [SerializeField] private float _popDuration = 0.35f;

    [Header("Idle (avant ramassage)")]
    [SerializeField] private float _bobHeight = 0.18f;
    [SerializeField] private float _bobSpeed = 1.6f;
    [SerializeField] private float _spinSpeed = 35f; // degrés/s - tourne lentement sur lui-même pour bien se voir de dessus

    [Header("Ouverture")]
    [SerializeField] private float _hitstopDuration = 0.1f;
    [SerializeField] private float _hitstopScale = 0.3f;
    [SerializeField] private float _cameraShakeAmount = 0.4f;

    // MODIFIÉ (2026-11-28) - vrai coffre (Blender/build_boss_chest.py) : il s'ouvre au ramassage, face à la caméra, sur un
    // tas de pièces, avec une célébration (ChestRewardVFX). Le couvercle est l'enfant « Lid » (pivot sur la charnière).
    private const float LidOpenAngle = -108f;
    private const float LidOpenTime = 0.32f;
    private const float LidHoldTime = 1.5f;    // le temps de voir les récompenses sortir avant la montée de niveau
    private Transform _lid;

    private Vector3 _baseScale;
    private float _bobPhase;
    private float _groundY;
    private bool _collected;
    private float _spawnTime;
    private bool _spawnSfxDone;   // (2026-12-26) son d'apparition joué une fois
    private string _poolKey;

    private void Awake()
    {
        _poolKey = name.Replace("(Clone)", "").Trim();
        foreach (Transform child in GetComponentsInChildren<Transform>(true))
            if (child.name == "Lid") _lid = child;
        _baseScale = transform.localScale;
        _bobPhase = Random.Range(0f, 6.28f);
    }

    // Appelé par BossBase.Die() juste après ObjectPool.Get(). groundY = même hauteur que celle déjà calculée pour
    // les gemmes de boss (BossBase.Die, gemSpawnPos.y), pour reposer visuellement au même niveau que le reste du loot.
    // MODIFIÉ (2026-11-15, retour utilisateur : « pendant le boss 3, si on tue un mini boss, ça fait drop un coffre qui donne
    // 1 niveau, pas 2 ») - picks > 0 impose le nombre de niveaux (coffre d'un écho invoqué : 1, quel que soit le mode) ;
    // sizeScale réduit le coffre pour le distinguer de celui d'un vrai boss.
    private int _picksOverride;
    private float _sizeScale = 1f;

    // AJOUTÉ (2026-11-29) - delay : le coffre n'apparaît qu'après l'éclatement du boss (il surgissait sous lui pendant sa
    // mort). Temps de jeu, comme la séquence de mort. Ni visible ni ramassable d'ici là.
    public void Init(float groundY, int picks = 0, float sizeScale = 1f, float delay = 0f)
    {
        _groundY = groundY;
        _picksOverride = picks;
        _sizeScale = sizeScale;
        _spawnTime = Time.time + delay;
        _spawnSfxDone = false;
        if (delay > 0f) SetCollectable(false);
    }

    // le déclencheur est coupé pendant l'attente : rallumé, il détecte aussi un joueur déjà posé dessus
    private void SetCollectable(bool on)
    {
        foreach (Collider c in GetComponentsInChildren<Collider>(true)) c.enabled = on;
        _collectable = on;
    }

    private bool _collectable = true;

    private Vector3 TargetScale => _baseScale * _sizeScale;

    // Escarmouche (2026-11-14) : coffre généreux, 4 tirages au lieu de 2 (GameModes.BossChestPicks).
    private int Picks => _picksOverride > 0 ? _picksOverride : GameModes.BossChestPicks(_freePicks);

    private void OnEnable()
    {
        _picksOverride = 0;   // remis à zéro avant Init (ObjectPool.Get active l'objet, puis BossBase appelle Init)
        _sizeScale = 1f;
        _collected = false;
        _spawnTime = Time.time;
        _spawnSfxDone = false;
        SetCollectable(true);
        transform.localScale = Vector3.zero;
        transform.rotation = Quaternion.identity;
        if (_lid != null) _lid.localRotation = Quaternion.identity;
    }

    private IEnumerator OpenLid()
    {
        Quaternion from = transform.rotation;
        Quaternion facing = Quaternion.Euler(0f, 180f, 0f);   // façade vers la caméra
        for (float t = 0f; t < LidOpenTime; t += Time.unscaledDeltaTime)
        {
            float k = t / LidOpenTime;
            transform.rotation = Quaternion.Slerp(from, facing, Mathf.Clamp01(k * 2f));
            if (_lid != null) _lid.localRotation = Quaternion.Euler(LidOpenAngle * EaseOutBack(k), 0f, 0f);
            yield return null;
        }
        if (_lid != null) _lid.localRotation = Quaternion.Euler(LidOpenAngle, 0f, 0f);
        transform.rotation = facing;
        // 2026-11-28 : célébration (l'ancien cercle doré ressemblait à la Nova et à l'Ultime)
        ChestRewardVFX.Spawn(transform.position, Picks);
        Sfx.PlayUI(SfxId.ChestOpen);
        yield return new WaitForSecondsRealtime(LidHoldTime);
    }

    private void Update()
    {
        if (_collected) return;
        if (GameManager.Instance != null && (GameManager.Instance.IsGameOver || GameManager.Instance.IsPaused)) return;

        float t = Time.time - _spawnTime;
        if (t < 0f) return;
        if (!_collectable) SetCollectable(true);
        if (!_spawnSfxDone) { _spawnSfxDone = true; Sfx.Play(SfxId.ChestSpawn, transform.position); }

        if (t < _popDuration)
        {
            float p = Mathf.Clamp01(t / _popDuration);
            transform.localScale = TargetScale * EaseOutBack(p);
            return;
        }

        transform.localScale = TargetScale;
        float bob = Mathf.Sin((t - _popDuration) * _bobSpeed + _bobPhase) * _bobHeight;
        Vector3 pos = transform.position;
        pos.y = _groundY + 0.5f + bob;
        transform.position = pos;
        transform.Rotate(Vector3.up, _spinSpeed * Time.deltaTime, Space.World);
    }

    private static float EaseOutBack(float x)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        float x1 = x - 1f;
        return 1f + c3 * x1 * x1 * x1 + c1 * x1 * x1;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (_collected) return;
        if (!other.CompareTag("Player")) return;
        _collected = true;

        CameraShakeFX.Shake(_cameraShakeAmount);
        StartCoroutine(OpenRoutine());
    }

    private IEnumerator OpenRoutine()
    {
        // Même garde-fou que CrystalSystem.HitstopRoutine : ne remet timeScale à 1 que si rien d'autre (pause,
        // level-up) ne l'a entre-temps repris à 0 - sinon le hitstop pourrait "rendre" le jeu derrière un menu.
        Time.timeScale = _hitstopScale;
        yield return new WaitForSecondsRealtime(_hitstopDuration);
        if (Mathf.Approximately(Time.timeScale, _hitstopScale))
            Time.timeScale = 1f;

        // couvercle qui s'ouvre ; le jeu est figé le temps de voir le trésor
        Time.timeScale = 0f;
        yield return OpenLid();
        if (Time.timeScale == 0f && (GameManager.Instance == null || !GameManager.Instance.IsGameOver)) Time.timeScale = 1f;

        // AJOUTÉ (2026-10-27, retour utilisateur : "les coffres à la mort de boss ne donnent pas de vrai niveau dans la
        // barre d'xp, alors que ça devrait le faire") - le coffre donne de VRAIS niveaux (+_freePicks au niveau affiché,
        // voir XPSystem.GrantBonusLevels) : la barre d'XP se remplit une fois par niveau puis revient à son avancement
        // d'avant. Jeu figé pendant cette animation (HUD visible), puis les choix de cartes s'ouvrent comme avant.
        int picks = Picks;
        float levelGain = XPSystem.Instance != null ? XPSystem.Instance.GrantBonusLevels(picks) : 0f;
        if (levelGain > 0f)
        {
            Time.timeScale = 0f;
            yield return new WaitForSecondsRealtime(levelGain);
            // Remis à 1 avant GrantFreePicks, qui le repasse à 0 dans la même frame s'il ouvre les cartes : jamais de jeu
            // figé pour de bon si rien n'est à proposer (build complet) ou si la partie s'est terminée entre-temps.
            if (Time.timeScale == 0f) Time.timeScale = 1f;
        }

        if (LevelUpManager.Instance != null)
            LevelUpManager.Instance.GrantFreePicks(picks);

        if (ObjectPool.Instance != null)
            ObjectPool.Instance.ReturnToPool(_poolKey, gameObject);
        else
            gameObject.SetActive(false);
    }
}

