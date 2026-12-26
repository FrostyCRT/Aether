using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class CrystalSystem : MonoBehaviour
{
    // AJOUTÉ (2026-11-08) - carte Dégâts+ : l'Ultime et la Nova en profitent aussi (voir UpgradeData.Apply).
    public void AddDamage(float value) { _ultDamage += _ultDamage * value; _novaDamage += _novaDamage * value; }

    [Header("Jauge")]
    [SerializeField] private int _maxCharges = 6;

    [Header("Ulti")]
    [SerializeField] private float _ultDamage = 500f;
    [SerializeField] private float _ultRange = 10f;
    [SerializeField] private float _slowFactor = 0.3f;
    [SerializeField] private float _slowDuration = 3f;

    [Header("Scaling de l'ultime dans le temps")]
    [SerializeField] private float _ultScaleRampDuration = 900f;
    [SerializeField] private float _ultScaleMaxMultiplier = 4f;

    [Header("Nova")]
    [SerializeField] private float _novaDamage = 100f;
    [SerializeField] private float _novaRadius = 3f;
    [Tooltip("Durée de l'expansion visuelle de la Nova (0 -> rayon max). Historique : 0,3s d'origine jugé trop rapide, 0,7s presque parfait mais un chouïa trop lent, stabilisé à 0,5s. Redescendu à 0,35s (2026-10-21) sur retour utilisateur : \"rend la nova plus rapide au déclenchement, genre elle arrive à sa taille max en moins longtemps.\"")]
    [SerializeField] private float _novaVFXDuration = 0.35f;
    [Tooltip("Hauteur Y à laquelle le VFX de la Nova est instancié - même logique que WeaponMudPuddle._groundY : le pivot du joueur (transform.position) est à hauteur de torse (~1,5), pas au sol, donc un VFX plaqué au sol comme une onde de choc doit utiliser sa propre hauteur au lieu de suivre le pivot.")]
    [SerializeField] private float _novaGroundY = 0.2f;

    [Header("Ulti — VFX")]
    [SerializeField] private float _ultVFXDuration = 0.55f;
    [SerializeField] private float _hitstopDuration = 0.08f;
    // AJOUTÉ (2026-10-06, "hiérarchie Y des effets au sol") - même bug que la Nova juste au-dessus (voir son
    // commentaire dans NovaRoutine, corrigé le 2026-09-17) : jamais appliqué ici. Le VFX de l'Ultime flottait
    // réellement à hauteur de torse (~1,5, mesuré en jeu) au lieu d'être une onde de choc au sol comme la Nova.
    [SerializeField] private float _ultGroundY = 0.2f;

    [Header("Ulti — Absorption XP")]
    [SerializeField] private float _gemAttractRange = 14f;

    private int _currentCharges = 0;
    private int _storedUlts = 0;
    private bool _overpowerActive = false;

    // AJOUTE - cache pour le soin du nœud "Récupération" (Gardien) sur absorption.
    private HealthSystem _healthSystem;

    public int CurrentCharges => _currentCharges;
    public int MaxCharges => _maxCharges;
    public bool UltimateLocked;   // didacticiel (partie d'entraînement) : l'Ultime ne part pas tant que c'est vrai
    public int StoredUlts => _storedUlts;   // didacticiel (2026-11-16) : Ultime(s) pret(s)

    // AJOUTÉ (2026-12-21) - le cristal du bâton montre l'Ultime prêt (bleu) ou renforcé (doré), voir StaffCrystalFX.
    private void Awake()
    {
        if (GetComponent<StaffCrystalFX>() == null) gameObject.AddComponent<StaffCrystalFX>();
    }

    private void Start()
    {
        _healthSystem = GetComponent<HealthSystem>();

        float crystalBonus = MetaProgressionManager.Instance.GetBonusCrystalDamage();
        _ultDamage += _ultDamage * crystalBonus;
        _novaDamage += _novaDamage * crystalBonus;

        float novaBonus = MetaProgressionManager.Instance.GetBonusNovaRadius();
        _novaRadius += _novaRadius * novaBonus;

        if (MetaProgressionManager.Instance.HasCrystalMastery())
            _maxCharges = Mathf.Max(_maxCharges - 1, 2);

        GameUI.Instance.UpdateCrystalCharge(_currentCharges, _maxCharges);
        GameUI.Instance.UpdateUltStack(0);
    }

    private float GetUltDamageScale()
    {
        if (GameManager.Instance == null || _ultScaleRampDuration <= 0f) return 1f;

        // Escarmouche (2026-11-14) : montée compressée x3, x4 atteint à 5:00 au lieu de 15:00.
        float t = Mathf.Clamp01(GameModes.ScaledRunSeconds(GameManager.Instance.RunTimer) / _ultScaleRampDuration);
        return Mathf.Lerp(1f, _ultScaleMaxMultiplier, t);
    }

    private void Update()
    {
        if (GameManager.Instance == null || GameManager.Instance.IsGameOver) return;
        // CORRIGE (2026-10-16, audit) - la touche d'Ultime était lue même en pause / pendant le choix de cartes /
        // l'annonce du défi : l'Ultime partait derrière le menu et son hitstop relançait le temps (voir HitstopRoutine).
        if (GameManager.Instance.IsPaused) return;

        if (_storedUlts >= 1 && !UltimateLocked && GameInput.Down(GameAction.Ultimate))
            TriggerUlt();
    }

    public float NovaRadius => _novaRadius;

    public void AbsorbProjectile()
    {
        Sfx.Play(SfxId.Absorb, transform.position);
        TriggerNova();

        // AJOUTE - nœud "Récupération" (Gardien) : chaque projectile absorbé au dash
        // rend des PV plats (20/50/80 selon le palier). GetBonusRecuperation() renvoie
        // 0 hors branche Gardien, donc l'appel est sûr pour tous les personnages.
        // Placé avant l'early-return ci-dessous : le soin s'applique même si la jauge
        // de Cristal est déjà pleine (le projectile est absorbé dans tous les cas).
        if (_healthSystem != null && MetaProgressionManager.Instance != null)
            _healthSystem.HealFlat(MetaProgressionManager.Instance.GetBonusRecuperation());

        if (_storedUlts >= 2) return;

        _currentCharges++;

        if (_currentCharges >= _maxCharges)
        {
            _storedUlts++;
            _currentCharges = 0;

            GameUI.Instance.UpdateCrystalCharge(_maxCharges, _maxCharges);
            GameUI.Instance.SetCrystalReady(_storedUlts);
            GameUI.Instance.UpdateUltStack(_storedUlts);
        }
        else
        {
            if (_storedUlts == 1)
                GameUI.Instance.SetCrystalReady(0);

            GameUI.Instance.UpdateCrystalCharge(_currentCharges, _maxCharges);
        }
    }

    private void TriggerUlt()
    {
        Sfx.Play(SfxId.Ultimate, transform.position);
        PadRumble.Pulse(0.7f, 0.9f, 0.45f);   // manette : grosse secousse à l'ultime
        // AJOUTE - notifie le systeme de defis a chaque VRAI declenchement de
        // l'Ultime (defi "Sans Cristal" = ne jamais l'utiliser).
        if (ChallengeManager.Instance != null)
            ChallengeManager.Instance.NotifyUltimateUsed();

        bool isEmpowered = _storedUlts >= 2;

        if (isEmpowered)
        {
            _storedUlts = 0;
            _currentCharges = 0;
            GameUI.Instance.SetCrystalReady(0);
            GameUI.Instance.UpdateCrystalCharge(0, _maxCharges);
            GameUI.Instance.UpdateUltStack(0);
            TriggerEmpoweredUlt();
        }
        else
        {
            int savedCharges = _currentCharges;
            _storedUlts = 0;
            GameUI.Instance.SetCrystalReady(0);
            GameUI.Instance.UpdateUltStack(0);
            _currentCharges = savedCharges;
            GameUI.Instance.UpdateCrystalCharge(_currentCharges, _maxCharges);
            TriggerNormalUlt();
        }

        if (MetaProgressionManager.Instance.HasOverpower() && !_overpowerActive)
            StartCoroutine(OverpowerBuff());
    }

    private void TriggerNormalUlt()
    {
        DamageAllEnemies(GetUltDamageScale());
        StartCoroutine(SlowAllEnemies());
        AttractGems(_gemAttractRange, fast: false);
        StartCoroutine(ShowUltVFX(false));
        StartCoroutine(HitstopRoutine());
    }

    private void TriggerEmpoweredUlt()
    {
        float scale = GetUltDamageScale();
        // CORRIGÉ (2026-10-21) - même oubli que DamageAllEnemies ci-dessus (voir son commentaire) : l'Ultime
        // empouvoiré (2 charges) ne lisait pas non plus PlayerBuffs.OutgoingDamageMultiplier.
        float empoweredDamage = _ultDamage * 5f * scale * PlayerBuffs.OutgoingDamageMultiplier;

        EnemyBase[] allEnemies = FindObjectsByType<EnemyBase>(FindObjectsSortMode.None);
        foreach (EnemyBase enemy in allEnemies)
        {
            if (enemy != null)
                enemy.TakeDamage(empoweredDamage, DamageNumberSpawner.ColorUltimate);
        }

        Collider[] hits = Physics.OverlapSphere(transform.position, _ultRange, EnemyLayers.Mask);
        foreach (Collider hit in hits)
        {
            hit.TryGetComponent(out BossBase boss);
            if (boss != null) boss.TakeDamage(_ultDamage * 2f * scale * PlayerBuffs.OutgoingDamageMultiplier, DamageNumberSpawner.ColorUltimate);
        }

        StartCoroutine(SlowAllEnemies());
        AttractGems(float.MaxValue, fast: true);
        StartCoroutine(ShowUltVFX(true));
        StartCoroutine(HitstopRoutine());
    }

    private void DamageAllEnemies(float multiplier = 1f)
    {
        // CORRIGÉ (2026-10-21, retour utilisateur : "la nova ne prend pas les bonus de dégâts, c'est pas normal")
        // - en auditant toutes les sources de dégâts (2026-10-16), CHAQUE arme (WeaponBase, WeaponAura,
        // WeaponFireball, les Orbitaux, la Boue, la Foudre, toutes les fusions...) avait été corrigée pour lire
        // PlayerBuffs.OutgoingDamageMultiplier (Concentration + Surpuissance) à l'impact - sauf l'Ultime et la Nova
        // (CrystalSystem), oubliés de cet audit car ils ne passent pas par WeaponBase. Concrètement : le nœud
        // "Surpuissance" ("après l'ultime, tes dégâts sont doublés pendant 5 secondes") ne doublait donc JAMAIS les
        // dégâts de l'Ultime lui-même ni de la Nova, seulement ceux des autres armes.
        float buffMultiplier = multiplier * PlayerBuffs.OutgoingDamageMultiplier;
        Collider[] hits = Physics.OverlapSphere(transform.position, _ultRange, EnemyLayers.Mask);
        foreach (Collider hit in hits)
        {
            if (hit.CompareTag("Enemy"))
            {
                hit.TryGetComponent(out EnemyBase eb);
                if (eb != null) eb.TakeDamage(_ultDamage * buffMultiplier, DamageNumberSpawner.ColorUltimate);

                hit.TryGetComponent(out BossBase boss);
                if (boss != null) boss.TakeDamage(_ultDamage * buffMultiplier, DamageNumberSpawner.ColorUltimate);
            }
        }
    }

    private void AttractGems(float range, bool fast = false)
    {
        // MODIFIÉ (2026-10-28) - les gemmes sont des données d'XPGemField (plus de GameObjects à chercher).
        if (XPGemField.Count > 0) XPGemField.Instance.AttractInRange(transform.position, range, fast);
    }

    private void TriggerNova()
    {
        Sfx.Play(SfxId.Nova, transform.position);
        // MODIFIE (2026-09-16) - retour utilisateur : "les dégâts s'infligent
        // instant, alors que la zone n'a pas forcément atteint les ennemis".
        // Les dégâts étaient appliqués sur tout _novaRadius d'un coup, pendant
        // que le VFX grandissait séparément sur _novaVFXDuration - désynchro
        // visible. Les dégâts suivent maintenant le rayon réel du VFX, frame
        // par frame (voir NovaRoutine), un ennemi n'est touché qu'au moment où
        // l'anneau l'atteint visuellement.
        StartCoroutine(NovaRoutine());
    }

    // CORRIGÉ (2026-12-25, retour : « quand la nova se déclenche avec plein d'ennemis, pas tout le monde prend des dégâts ») -
    // les dégâts suivaient la position ACTUELLE du héros alors que l'onde visible reste au point d'absorption : on absorbe en
    // plein dash, le héros continuait d'avancer pendant l'expansion et les ennemis restés derrière lui, pourtant dans l'onde,
    // n'étaient pas touchés (mesuré en jeu : 7 sur 18 ratés pour ~4 m de déplacement). Les dégâts partent maintenant du
    // centre de l'onde, dans un cylindre vertical (une sphère au niveau du torse rognait aussi le bord au sol).
    private void ApplyNovaDamage(Vector3 center, float radius, HashSet<Collider> alreadyHit)
    {
        // CORRIGÉ (2026-10-21, retour utilisateur : "la nova ne prend pas les bonus de dégâts, c'est pas normal") -
        // voir le commentaire détaillé de DamageAllEnemies plus haut : même oubli, la Nova ne lisait jamais
        // PlayerBuffs.OutgoingDamageMultiplier (Concentration + Surpuissance).
        float novaDamage = _novaDamage * PlayerBuffs.OutgoingDamageMultiplier;
        Vector3 bottom = new Vector3(center.x, -2f, center.z), top = new Vector3(center.x, 6f, center.z);
        Collider[] hits = Physics.OverlapCapsule(bottom, top, radius, EnemyLayers.Mask);
        foreach (Collider hit in hits)
        {
            if (alreadyHit != null && !alreadyHit.Add(hit)) continue; // déjà touché par cette vague

            if (hit.CompareTag("Enemy"))
            {
                hit.TryGetComponent(out EnemyBase eb);
                if (eb != null) eb.TakeDamage(novaDamage, DamageNumberSpawner.ColorNova, true);

                hit.TryGetComponent(out BossBase boss);
                if (boss != null) boss.TakeDamage(novaDamage, DamageNumberSpawner.ColorNova);
            }
        }
    }

    // MODIFIÉ (2026-11-28) - onde de mana au sol (ManaWaveVFX) à la place des cylindres bleus. Le front suit exactement le
    // rayon des dégâts, comme avant ; les anciens prefabs de Nova et d'Ultime ont été supprimés (2026-12-02).
    private const float NovaGain = 0.62f, NovaGainStacked = 0.3f, NovaSigil = 0.4f;
    private float _lastNovaTime = -10f;

    private IEnumerator NovaRoutine()
    {
        Vector3 center = transform.position;
        center.y = _novaGroundY;
        // MODIFIÉ (2026-12-21, retour utilisateur : « pendant l'absorption d'un projectile, l'effet est un peu trop fort ») -
        // la Nova part à chaque tir absorbé : onde plus discrète et sceau de runes à peine marqué ; si plusieurs tirs sont
        // absorbés presque en même temps (rafale d'un boss), les ondes suivantes sont encore plus légères pour ne pas s'empiler.
        // Le front reste net : il montre la zone de dégâts.
        bool stacked = Time.time - _lastNovaTime < 0.3f;
        _lastNovaTime = Time.time;
        ManaWaveVFX wave = ManaWaveVFX.Spawn(center, _novaRadius, false, 1f, stacked ? NovaGainStacked : NovaGain, NovaSigil);
        float elapsed = 0f;
        var alreadyHit = new HashSet<Collider>();

        while (elapsed < _novaVFXDuration)
        {
            elapsed += Time.deltaTime;
            float currentRadius = Mathf.Lerp(0f, _novaRadius, elapsed / _novaVFXDuration);
            wave.SetFront(elapsed / _novaVFXDuration);

            ApplyNovaDamage(center, currentRadius, alreadyHit);

            yield return null;
        }
        wave.Release(0.28f);
    }

    // L'Ultime couvre tout l'écran : trois ondes qui se suivent, et la version renforcée (2 charges) avec un front doré.
    // AJOUTÉ (2026-12-05, retour utilisateur : « au déclenchement de l'ultime, il faut que la zone suive le joueur ») - les ondes
    // sont recentrées sur le héros à chaque image tant qu'elles s'étendent.
    private Vector3 UltCenter(float dy) => new Vector3(transform.position.x, _ultGroundY + dy, transform.position.z);
    private static void Follow(ManaWaveVFX w, Vector3 p) { if (w != null) w.transform.position = p; }

    private IEnumerator ShowEmpoweredUltVFX(Vector3 center)
    {
        const float Radius = 48f, Travel = 1.25f, Gap = 0.24f;
        var waves = new ManaWaveVFX[3];
        ManaWaveVFX heart = ManaWaveVFX.Spawn(center + Vector3.up * 0.04f, 13f, true, 3f);
        for (float elapsed = 0f; elapsed < Travel + Gap * 2f; elapsed += Time.unscaledDeltaTime)
        {
            for (int i = 0; i < waves.Length; i++)
            {
                float t = (elapsed - Gap * i) / Travel;
                if (t < 0f || t > 1f) continue;
                if (waves[i] == null) waves[i] = ManaWaveVFX.Spawn(center + Vector3.up * (0.01f * i), Radius, true, 7f - i);
                waves[i].SetFront(t);
                Follow(waves[i], UltCenter(0.01f * i));
            }
            heart.SetFront(Mathf.Clamp01(elapsed / 0.5f));
            Follow(heart, UltCenter(0.04f));
            yield return null;
        }
        foreach (ManaWaveVFX wave in waves)
            if (wave != null) wave.Release(0.5f);
        heart.Release(0.6f);
    }

    private IEnumerator ShowUltVFX(bool empowered)
    {
        Vector3 center = transform.position;
        center.y = _ultGroundY;
        // 2026-11-28 : renforcé (x2), il frappe toute la carte - mise en scène à part, bien plus grande que l'écran
        if (empowered)
        {
            yield return ShowEmpoweredUltVFX(center);
            yield break;
        }
        float radius = Mathf.Min(_ultRange, 30f);
        float duration = Mathf.Max(0.35f, _ultVFXDuration);

        ManaWaveVFX main = ManaWaveVFX.Spawn(center, radius, empowered, 2.8f);
        ManaWaveVFX second = null, heart = ManaWaveVFX.Spawn(center + Vector3.up * 0.02f, 4.2f, empowered, 1.6f);
        float elapsed = 0f;
        while (elapsed < duration * 1.35f)
        {
            elapsed += Time.unscaledDeltaTime;
            main.SetFront(1f - Mathf.Pow(1f - Mathf.Clamp01(elapsed / duration), 2f));
            heart.SetFront(Mathf.Clamp01(elapsed / (duration * 0.45f)));
            if (second == null && elapsed > duration * 0.28f) second = ManaWaveVFX.Spawn(center + Vector3.up * 0.01f, radius * 0.72f, empowered, 1.9f);
            if (second != null) second.SetFront(Mathf.Clamp01((elapsed - duration * 0.28f) / duration));
            Follow(main, UltCenter(0f));
            Follow(second, UltCenter(0.01f));
            Follow(heart, UltCenter(0.02f));
            yield return null;
        }
        main.Release(0.45f);
        if (second != null) second.Release(0.45f);
        heart.Release(0.7f);
    }

    private IEnumerator HitstopRoutine()
    {
        const float HitstopScale = 0.05f;
        Time.timeScale = HitstopScale;
        yield return new WaitForSecondsRealtime(_hitstopDuration);
        // CORRIGE (2026-10-16, audit) - ne rend le temps que si personne d'autre ne l'a pris entre-temps (pause ou
        // level-up ouverts pendant le hitstop : timeScale = 0). Avant, le jeu repartait derrière le menu.
        if (Mathf.Approximately(Time.timeScale, HitstopScale))
            Time.timeScale = 1f;
    }

    private IEnumerator SlowAllEnemies()
    {
        Collider[] hits = Physics.OverlapSphere(transform.position, _ultRange, EnemyLayers.Mask);
        foreach (Collider hit in hits)
        {
            hit.TryGetComponent(out EnemyBase eb);
            if (eb != null) eb.SetSpeedMultiplier(_slowFactor);

            hit.TryGetComponent(out BossBase boss);
            if (boss != null) boss.SetSpeedMultiplier(_slowFactor);
        }

        GameUI.Instance.ShowUltEffect(true);
        yield return new WaitForSeconds(_slowDuration);

        foreach (Collider hit in hits)
        {
            if (hit == null) continue;

            hit.TryGetComponent(out EnemyBase eb);
            if (eb != null) eb.SetSpeedMultiplier(1f);

            hit.TryGetComponent(out BossBase boss);
            if (boss != null) boss.SetSpeedMultiplier(1f);
        }

        GameUI.Instance.ShowUltEffect(false);
    }

    // MODIFIÉ (2026-12-11, demande utilisateur : « 10 sec -> 8 sec ») - durée du x2 de la Surpuissance.
    private const float OverpowerDuration = 8f;

    private IEnumerator OverpowerBuff()
    {
        // MODIFIÉ (2026-10-16, audit) - passe par le multiplicateur global (PlayerBuffs) au lieu de
        // WeaponBase.SetDamageMultiplier : double TOUTES les armes, pas seulement le tir de base.
        // AJOUTÉ (2026-10-21, retour utilisateur : "il faut mettre un indicateur de puissance pour le nœud
        // Surpuissance de Aether") - GameUI.SetOverpowerVisualActive suit EXACTEMENT la même durée que le
        // vrai multiplicateur (PlayerBuffs.SetOverpowerActive), jamais sa propre temporisation séparée.
        // MODIFIÉ (2026-10-22, retour utilisateur : "ça dure que 5 secondes, met 10 au lieu de 5, parce que 5
        // c'est vraiment pas assez") - 5s -> 10s.
        _overpowerActive = true;
        PlayerBuffs.SetOverpowerActive(true);
        if (GameUI.Instance != null) GameUI.Instance.SetOverpowerVisualActive(true, OverpowerDuration);
        yield return new WaitForSeconds(OverpowerDuration);
        PlayerBuffs.SetOverpowerActive(false);
        if (GameUI.Instance != null) GameUI.Instance.SetOverpowerVisualActive(false);
        _overpowerActive = false;
    }

    private void OnDisable()
    {
        // coroutine interrompue (fin de partie, changement de scène) : ne jamais laisser le x2 actif
        if (_overpowerActive)
        {
            PlayerBuffs.SetOverpowerActive(false);
            if (GameUI.Instance != null) GameUI.Instance.SetOverpowerVisualActive(false);
            _overpowerActive = false;
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, _ultRange);
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, _novaRadius);
    }
}