using UnityEngine;

public class HealthSystem : MonoBehaviour
{
    [Header("Stats")]
    [SerializeField] private float _maxHealth = 2000f;

    [Header("Invincibilité")]
    [SerializeField] private float _invincibilityDuration = 1f;

    private float _currentHealth;
    private bool _isInvincible = false;
    private int _externalInvincibilitySources = 0;
    private float _invincibilityTimer = 0f;

    private float _damageTimer = 0f;

    // MODIFIÉ (2026-11-07, retour utilisateur : "quand ils meurent, l'animation de mort leur fait passer 1 sec sous le sol")
    // - l'ancienne chute abaissait tout le personnage de sa hauteur normale à 0,4 en 1,2 s DÈS la mort, alors que
    // l'animation le garde debout ~1,4 s avant de le faire tomber : il s'enfonçait dans le sol pendant ce temps. Désormais
    // la hauteur SUIT l'animation : à chaque image, le point le plus bas du squelette est ramené à la hauteur qu'avaient
    // les orteils au moment de la mort (= au ras du sol), en douceur. Le corps ne descend que quand il tombe vraiment,
    // et ne flotte pas non plus une fois allongé (ce que l'ancienne chute corrigeait).
    [Header("Chute a la mort")]
    [Tooltip("Durée pendant laquelle la hauteur suit l'animation de mort (un peu plus longue que l'animation).")]
    [SerializeField] private float _deathGroundFollowDuration = 5f;
    [Tooltip("Vitesse max de correction de la hauteur (unités/s) : évite tout à-coup.")]
    [SerializeField] private float _deathGroundFollowSpeed = 4f;
    private Transform[] _deathBones;
    private float _deathGroundRef, _deathFollowUntil = -1f;

    public bool IsInvincible => _isInvincible || _externalInvincibilitySources > 0;
    public float MaxHealth => _maxHealth;
    // AJOUTÉ (2026-10-03) - même pattern que EnemyBase.CurrentHealth : utile pour tout outil de test/debug qui doit
    // lire les PV du joueur sans réflexion (ex. le bot de playtest d'équilibrage, voir GameInput.DebugMoveOverride).
    public float CurrentHealth => _currentHealth;
    public static bool DebugNeverDie;          // tests uniquement, voir TakeDamage
    public static int DebugPreventedDeaths;    // morts évitées par DebugNeverDie depuis la dernière remise à 0

    // AJOUTE (2026-10-07, retour utilisateur : "même si on a pas pris réputation régén, on récupère 5pv toutes
    // les secondes") - jusqu'ici _regenPerSecond venait UNIQUEMENT du nœud méta "Réputation - Régénération" :
    // sans lui, _regenPerSecond valait 0 et le bloc de régénération plus bas (Update) ne faisait jamais rien.
    // Ce socle s'additionne au bonus du nœud (voir Awake) - un joueur qui a investi dans le nœud cumule les 2.
    [Header("Régénération")]
    [SerializeField] private float _baseRegenPerSecond = 5f;

    private float _armorReduction = 0f;
    private float _regenPerSecond = 0f;
    private float _regenTimer = 0f;
    private const float RegenHitDelay = 1.5f;
    private float _lastHitTime = -999f;
    private bool _secondWindUsed = false;

    // AJOUTÉ (2026-10-01) - vrai dès que le joueur est mort. Le délai avant le panel de Game Over étant plus long
    // (pour laisser finir l'animation de mort), les ennemis peuvent encore frapper le joueur pendant ce temps :
    // sans ce garde-fou, chaque coup relancerait Die() (animation de mort rejouée + chute du corps relancée).
    private bool _isDead = false;

    // AJOUTE - retient la source du DERNIER coup encaisse, pour remonter la
    // cause de la mort jusqu'au Game Over (messages d'ambiance contextuels).
    // Defaut "horde" : la plupart des degats du jeu viennent d'ennemis normaux
    // qui n'ont pas encore ete mis a jour pour preciser une source (EnemyBase/
    // EnemyProjectile, non vus) - ce defaut reste donc pertinent tant que ces
    // scripts n'auront pas ete etendus, sans rien casser en attendant.
    private string _lastDamageSource = "horde";

    // AJOUTE - cache pour réinitialiser la Concentration (nœud Guerrier) à chaque
    // coup reçu. Null si le composant n'est pas sur le prefab → no-op.
    private PlayerBuffs _playerBuffs;

    // AJOUTÉ (2026-12-19, bloc 3) - retours visuels du soin et des dégâts reçus (voir PlayerFeedbackFX).
    private PlayerFeedbackFX _feedback;

    private void Awake()
    {
        _feedback = GetComponent<PlayerFeedbackFX>();
        if (_feedback == null) _feedback = gameObject.AddComponent<PlayerFeedbackFX>();
        // AJOUTÉ (2026-10-18, diagnostic complet - audit §2.14) - même garde que PlayerController.Awake() : lancer
        // la scène Game directement depuis l'éditeur (sans passer par MainMenu) laissait Instance à null ici.
        if (MetaProgressionManager.Instance != null)
        {
            float bonusHP = MetaProgressionManager.Instance.GetBonusMaxHP();
            _maxHealth += _maxHealth * bonusHP;
            _armorReduction = MetaProgressionManager.Instance.GetBonusArmor();
            _regenPerSecond = _baseRegenPerSecond + MetaProgressionManager.Instance.GetReputationBonusRegen();
        }
        else
        {
            _regenPerSecond = _baseRegenPerSecond;
        }
        _currentHealth = _maxHealth;
        _secondWindUsed = false;
        _isDead = false;
        _playerBuffs = GetComponent<PlayerBuffs>();
    }

    private void Start()
    {
        if (GameUI.Instance != null)
            GameUI.Instance.UpdateHPBar(_currentHealth, _maxHealth);
    }

    private void Update()
    {
        if (GameManager.Instance == null) return;
        if (GameManager.Instance.IsGameOver || GameManager.Instance.IsPaused) return;

        if (_isInvincible)
        {
            _invincibilityTimer -= Time.deltaTime;
            if (_invincibilityTimer <= 0f)
                _isInvincible = false;
        }

        if (_damageTimer > 0f)
            _damageTimer -= Time.deltaTime;


        if (_regenPerSecond > 0f && _currentHealth < _maxHealth)
        {
            _regenTimer += Time.deltaTime;
            // AJOUTÉ (2026-12-24, retour utilisateur) - pas de régénération si le héros a pris des dégâts dans les 1,5 s
            // précédentes : le tick attend (minuterie bloquée à 1 s) et repart dès que les 1,5 s sont écoulées.
            if (_regenTimer >= 1f && Time.time - _lastHitTime < RegenHitDelay)
                _regenTimer = 1f;
            else if (_regenTimer >= 1f)
            {
                _regenTimer = 0f;
                _currentHealth = Mathf.Min(_currentHealth + _regenPerSecond, _maxHealth);
                // RETIRÉ (2026-12-21, retour utilisateur) - plus de « + » verts pour la régénération automatique : le héros est
                // rarement à 100 % de sa vie, l'effet était donc affiché en permanence. Il reste réservé aux vrais soins.

                if (GameUI.Instance != null)
                    GameUI.Instance.UpdateHPBar(_currentHealth, _maxHealth);

                // AJOUTE - la regen peut faire remonter le HP mais ne peut jamais
                // faire baisser le minimum deja enregistre (NotifyHealthChanged
                // ne garde que la plus basse valeur vue) - appel sans risque ici.
                if (ChallengeManager.Instance != null)
                    ChallengeManager.Instance.NotifyHealthChanged(_currentHealth, _maxHealth);
            }
        }
    }

    // AJOUTÉ (2026-10-28) - coup de contact d'un ennemi de la horde : le délai entre deux coups est tenu par CHAQUE ennemi
    // (EnemyBase._nextContactHitTime), pas par le joueur - plusieurs ennemis au contact frappent chacun à leur rythme.
    // Renvoie false si le coup n'a pas porté (invincibilité : dash, bouclier...), pour que l'ennemi ne perde pas son tour.
    // Plafond : au plus ContactHitsPerWindow coups par fenêtre de ContactHitWindow s (mesure 2026-10-28 sans plafond :
    // ~2 750 dégâts/s immobile dans la horde à 3:20, Kael mort en ~1 s). Coup refusé par le plafond = false aussi.
    private const int ContactHitsPerWindow = 3;
    // MODIFIÉ (2026-11-11, équilibrage choisi par l'utilisateur) - 0,5 -> 0,8 s : encerclé, au plus ~470 dégâts/s au lieu
    // de 750 (Kael à 2000 PV tient ~4,3 s au lieu de 2,7 s). Délai de chaque ennemi aussi allongé (prefabs : 0,5 -> 0,8 s,
    // Golem 1,2 -> 1,6 s, boss 0,8 -> 1 s).
    private const float ContactHitWindow = 0.8f;
    private readonly float[] _contactHitTimes = new float[ContactHitsPerWindow];
    private int _contactHitIndex;

    public bool TakeContactHit(float damage, string source = "horde")
    {
        if (_isDead || IsInvincible) return false;
        // Le plus ancien des N derniers coups doit être sorti de la fenêtre.
        if (Time.time - _contactHitTimes[_contactHitIndex] < ContactHitWindow && _contactHitTimes[_contactHitIndex] > 0f) return false;
        _contactHitTimes[_contactHitIndex] = Time.time;
        _contactHitIndex = (_contactHitIndex + 1) % ContactHitsPerWindow;
        TakeDamage(damage, source);
        return true;
    }

    // Boss : délai global côté joueur (un seul boss, plusieurs zones de contact qui ne doivent pas cumuler).
    public void TryTakeContactDamage(float damage, float cooldown, string source = "horde")
    {
        if (IsInvincible) return;
        if (_damageTimer > 0f) return;

        TakeDamage(damage, source);
        _damageTimer = cooldown;
    }

    private const float MaxHitFraction = 0.5f;

    public void TakeDamage(float damage, string source = "horde")
    {
        // MODIFIÉ (2026-10-01) - ignore aussi les coups reçus une fois mort (voir _isDead).
        if (_isDead) return;
        if (IsInvincible) return;
        if (IsDodging) { NotifyDodge(); return; }

        // AJOUTE - retient la source de CE coup ; si c'est le coup fatal, Die()
        // (plus bas, appele de facon synchrone dans la meme execution) lira
        // cette valeur exactement telle qu'elle est ici, au moment du coup qui
        // tue - jamais un coup anterieur ni un coup encaisse apres coup.
        _lastDamageSource = source;
        _lastHitTime = Time.time;   // bloque la régénération (RegenHitDelay)

        // AJOUTE - même point : réinitialise la Concentration (nœud Guerrier).
        if (_playerBuffs != null)
            _playerBuffs.NotifyDamaged();

        damage *= (1f - _armorReduction);

        // AJOUTÉ (2026-11-12, choix de l'utilisateur) - aucun coup ne retire plus de la moitié des PV max :
        // les attaques de boss montaient à 1100-1565 pour 2000 PV de base (mort en un coup mesurée à 12:09).
        // Deux coups restent mortels ; Second Souffle se déclenche toujours sur le coup fatal.
        damage = Mathf.Min(damage, _maxHealth * MaxHitFraction);

        if (MetaProgressionManager.Instance != null && MetaProgressionManager.Instance.HasSecondWind() && !_secondWindUsed)
        {
            if (_currentHealth - damage <= 0f)
            {
                TriggerSecondWind();
                return;
            }
        }

        // TESTS UNIQUEMENT (bot d'équilibrage, 2026-11-15 ; faux par défaut, jamais activé par le jeu) : un coup mortel laisse
        // le joueur à 1 PV et compte une mort, pour mesurer une partie jusqu'au bout sans qu'elle s'arrête.
        if (DebugNeverDie && _currentHealth - damage <= 0f)
        {
            _currentHealth = 1f;
            DebugPreventedDeaths++;
            if (GameUI.Instance != null) GameUI.Instance.UpdateHPBar(_currentHealth, _maxHealth);
            return;
        }

        _currentHealth -= damage;
        _currentHealth = Mathf.Max(_currentHealth, 0f);

        if (DamageNumberSpawner.Instance != null)
            DamageNumberSpawner.Instance.Spawn(
                transform.position, damage, DamageNumberSpawner.ColorPlayer);

        if (GameUI.Instance != null)
        {
            GameUI.Instance.UpdateHPBar(_currentHealth, _maxHealth);
            // AJOUTÉ (2026-10-20, chantier satisfaction) - voir GameUI.FlashDamageVignette : un coup reçu n'avait
            // jusqu'ici aucun retour visuel propre (juste le chiffre + la barre), contrairement aux ennemis qui
            // flashent déjà à l'impact. Intensité proportionnelle à la part des PV max perdue dans CE coup.
            GameUI.Instance.FlashDamageVignette(damage / Mathf.Max(1f, _maxHealth));
        }
        if (_feedback != null && damage > 0f) _feedback.Hurt(damage / Mathf.Max(1f, _maxHealth));

        // AJOUTÉ (2026-10-28, session manette) - vibration proportionnelle à la part des PV perdue ; longue secousse au
        // coup fatal.
        float lost = damage / Mathf.Max(1f, _maxHealth);
        if (_currentHealth > 0f) Sfx.Play(SfxId.PlayerHit, transform.position);
        if (_currentHealth <= 0f) PadRumble.Pulse(1f, 0.8f, 0.7f);
        else PadRumble.Pulse(Mathf.Clamp(0.25f + lost * 4f, 0.25f, 0.8f), Mathf.Clamp(0.15f + lost * 3f, 0.15f, 0.6f),
                             Mathf.Clamp(0.1f + lost * 1.5f, 0.1f, 0.3f));

        // AJOUTE - tracke le minimum de vie atteint pour le defi "Sang-Froid"
        // (ne jamais descendre sous 30%).
        if (ChallengeManager.Instance != null)
            ChallengeManager.Instance.NotifyHealthChanged(_currentHealth, _maxHealth);

        if (_currentHealth <= 0f)
            Die();
    }

    private void TriggerSecondWind()
    {
        _secondWindUsed = true;
        _currentHealth = 1f;

        if (GameUI.Instance != null)
        {
            GameUI.Instance.UpdateHPBar(_currentHealth, _maxHealth);
            // Coup qui aurait dû être fatal sans Second Souffle : mérite le flash le plus fort (severity=1), pas
            // proportionnel aux PV réellement perdus comme TakeDamage() - sans ça ce "quasi-mort" paraîtrait anodin.
            GameUI.Instance.FlashDamageVignette(1f);
        }

        // AJOUTE - le Second Souffle ramene la vie a 1 PV, largement sous 30% -
        // doit compter pour "Sang-Froid" comme n'importe quelle autre chute de vie.
        if (ChallengeManager.Instance != null)
            ChallengeManager.Instance.NotifyHealthChanged(_currentHealth, _maxHealth);

        _isInvincible = true;
        _invincibilityTimer = 3f;

        PlayerController playerCtrl = GetComponent<PlayerController>();
        if (playerCtrl != null)
            playerCtrl.ActivateInvisibility(3f);
    }

    // CORRIGÉ (2026-10-11, retour utilisateur : "je me fais one shot parce que si je suis dans lui, et qu'il lance
    // ses projectiles, je les prends tous en même temps") - BossBase.ShootRadial() (et les autres tirs à plusieurs
    // projectiles : BossDeer.ShootSpiralProjectile x2, BossCorruptedSource CrystalPulse) spawnent TOUS leurs
    // projectiles à la position du boss la même frame ; si le joueur se tient collé au boss, chaque projectile
    // chevauche déjà son collider dès l'apparition et appelait TakeDamage() directement (EnemyProjectile.cs) - sans
    // AUCUNE protection entre projectiles différents (contrairement aux dégâts de contact, qui partagent déjà
    // _damageTimer via TryTakeContactDamage). 8 projectiles encaissés la même frame = mort instantanée. Cette
    // méthode existait déjà mais n'était jamais appelée (EnemyProjectile appelait TakeDamage directement) : lui
    // donne maintenant sa propre fenêtre anti-cumul très courte (bien plus courte que le cooldown de contact à
    // 0,6-0,8 s) - assez longue pour fondre une salve simultanée en 1 seul coup, assez courte pour ne jamais
    // bloquer 2 projectiles réellement distincts qui arrivent à des moments différents.
    // CORRIGÉ (2026-10-20, retour utilisateur : "quand je prends 2 projectiles en même temps, je prends des
    // dégâts que d'un au lieu de deux") - élargie à 0,22s plus tôt dans la même session (suite 8, pour le
    // problème "trop de tireurs") pour limiter le débit de dégâts d'un essaim de tireurs - ça a justement cassé la
    // garantie documentée ci-dessus : 220 ms est assez long pour que 2 vrais tirs DISTINCTS (2 ennemis différents,
    // pas la même salve) tombent dans la même fenêtre et que le 2e soit purement perdu. Le vrai problème "essaim de
    // tireurs" a depuis sa propre solution dédiée (`EnemySpawner._maxSimultaneousRanged`, voir EnemyBase.
    // ActiveRangedCount) - cette fenêtre n'a plus besoin de faire ce travail en double. Redescendue à 0,1s, plus
    // courte même que l'originale (0,15s) : une vraie salve simultanée (même frame, ~16 ms d'écart) reste fondue en
    // un coup, mais 2 tirs à 100 ms d'écart ou plus comptent maintenant chacun pour de vrai.
    // MODIFIÉ (2026-12-09, retour utilisateur : « si on se prend 2 balles dans la même frame, il n'y a qu'une balle sur
    // les 2 qui inflige des dégâts ») - la fenêtre de 0,1 s avalait aussi les tirs de 2 tireurs différents arrivés
    // ensemble. On ne fond plus que les projectiles d'une MÊME salve : même image d'apparition et même point de départ
    // (à 3 m près, ex. tir radial d'un boss collé au joueur). Toute autre balle compte.
    private const int SalvoMemory = 8;
    private const float SalvoMergeDistSqr = 9f;
    private readonly int[] _salvoFrames = new int[SalvoMemory];
    private readonly Vector3[] _salvoOrigins = new Vector3[SalvoMemory];
    private int _salvoIndex;

    public void TakeDamageFromProjectile(float damage, string source, int salvoFrame, Vector3 salvoOrigin)
    {
        if (IsInvincible) return;
        for (int i = 0; i < SalvoMemory; i++)
            if (_salvoFrames[i] == salvoFrame && salvoFrame > 0 && (_salvoOrigins[i] - salvoOrigin).sqrMagnitude < SalvoMergeDistSqr)
                return;   // une autre balle de cette salve a déjà touché
        _salvoFrames[_salvoIndex] = salvoFrame;
        _salvoOrigins[_salvoIndex] = salvoOrigin;
        _salvoIndex = (_salvoIndex + 1) % SalvoMemory;

        TakeDamage(damage, source);
    }

    // AJOUTÉ (2026-10-27) - carte Soin : +percent des PV max de DÉPART de la partie (bonus de méta inclus, figés à la
    // première augmentation), additif d'un pick à l'autre comme Dégâts+ / Cadence+. Les PV courants gagnent la même
    // quantité : le pourcentage de vie affiché ne baisse jamais.
    private float _startMaxHealth;

    public void AddMaxHealthPercent(float percent)
    {
        if (_isDead || percent <= 0f) return;
        if (_startMaxHealth <= 0f) _startMaxHealth = _maxHealth;

        float gain = _startMaxHealth * percent;
        _maxHealth += gain;
        _currentHealth = Mathf.Min(_currentHealth + gain, _maxHealth);
        if (_feedback != null) _feedback.Healed(gain / Mathf.Max(1f, _maxHealth), false);

        if (GameUI.Instance != null)
            GameUI.Instance.UpdateHPBar(_currentHealth, _maxHealth);
    }

    public void Heal(float percent)
    {
        // AJOUTÉ (2026-10-01) - pas de soin sur un joueur déjà mort.
        if (_isDead) return;

        float before = _currentHealth;
        _currentHealth += _maxHealth * percent;
        _currentHealth = Mathf.Min(_currentHealth, _maxHealth);
        if (_feedback != null) _feedback.Healed((_currentHealth - before) / Mathf.Max(1f, _maxHealth), false);

        if (GameUI.Instance != null)
            GameUI.Instance.UpdateHPBar(_currentHealth, _maxHealth);
    }

    // AJOUTE - soin d'une valeur PLATE (pas un pourcentage), utilisé par le nœud
    // "Récupération" (Gardien) qui restaure X PV fixes à chaque absorption de dash.
    // Cappe à _maxHealth (pas d'overheal). Ignoré si le joueur est déjà mort.
    public void HealFlat(float amount)
    {
        if (_isDead || amount <= 0f || _currentHealth <= 0f) return;

        float before = _currentHealth;
        _currentHealth = Mathf.Min(_currentHealth + amount, _maxHealth);
        if (_feedback != null) _feedback.Healed((_currentHealth - before) / Mathf.Max(1f, _maxHealth), false);

        if (GameUI.Instance != null)
            GameUI.Instance.UpdateHPBar(_currentHealth, _maxHealth);
    }

    // AJOUTÉ (2026-12-25, retour utilisateur) - ESQUIVE au retour en jeu après un choix de carte (LevelUpManager). Remplace
    // l'ancienne invincibilité d'1 s, où les balles traversaient le héros (« effet de bug ») : pendant l'esquive, balles et
    // morsures TOUCHENT bien le héros (la balle disparaît, l'attaque se joue) mais n'infligent rien, et « Esquive ! » (bleu
    // argenté, couleur réservée) s'affiche au-dessus de lui, au plus toutes les 0,3 s. Reflet argenté sur le héros pendant
    // toute l'esquive (PlayerFeedbackFX). Temps de jeu : le décompte ne part qu'à la reprise.
    // Volontairement HORS de IsInvincible : les projectiles ne doivent pas passer à travers (voir EnemyProjectile).
    public static readonly Color DodgeColor = new Color(0.72f, 0.88f, 1f);
    private float _dodgeUntil = -1f, _nextDodgeText;

    public bool IsDodging => Time.time < _dodgeUntil;

    public void StartDodge(float duration)
    {
        _dodgeUntil = Time.time + duration;
        if (_feedback != null) _feedback.Protected(duration);
    }

    public void NotifyDodge()
    {
        if (_feedback != null) _feedback.DodgeFlash();
        if (Time.unscaledTime < _nextDodgeText) return;
        _nextDodgeText = Time.unscaledTime + 0.3f;
        Sfx.Play(SfxId.Dodge, transform.position);
        if (DamageNumberSpawner.Instance != null)
            DamageNumberSpawner.Instance.SpawnText(transform.position, Loc.T("Esquive !"), DodgeColor);
    }

    public void SetInvincible()
    {
        _isInvincible = true;
        _invincibilityTimer = _invincibilityDuration;
    }

    public void AddExternalInvincibility()
    {
        _externalInvincibilitySources++;
    }

    public void RemoveExternalInvincibility()
    {
        _externalInvincibilitySources = Mathf.Max(0, _externalInvincibilitySources - 1);
    }

    private void Die()
    {
        // AJOUTÉ (2026-10-01) - une seule mort possible (voir _isDead).
        if (_isDead) return;
        _isDead = true;
        Sfx.PlayUI(SfxId.PlayerDeath);

        PlayerAnimatorController animatorController = GetComponent<PlayerAnimatorController>();
        if (animatorController != null)
            animatorController.TriggerDeath();

        PlayerController playerController = GetComponent<PlayerController>();
        if (playerController != null)
            playerController.HideStaff();

        BeginDeathGroundFollow();

        // MODIFIE - transmet la cause du coup fatal, pour le message d'ambiance
        // contextuel du Game Over.
        if (GameManager.Instance != null)
            GameManager.Instance.TriggerGameOver(_lastDamageSource);
    }

    private void BeginDeathGroundFollow()
    {
        Animator anim = GetComponentInChildren<Animator>();
        if (anim == null || !anim.isHuman) return;
        var list = new System.Collections.Generic.List<Transform>();
        for (int i = 0; i < (int)HumanBodyBones.LastBone; i++)
        {
            Transform t = anim.GetBoneTransform((HumanBodyBones)i);
            if (t != null) list.Add(t);
        }
        if (list.Count == 0) return;
        _deathBones = list.ToArray();
        _deathGroundRef = LowestDeathBoneY();   // debout : les orteils, au ras du sol
        _deathFollowUntil = Time.time + _deathGroundFollowDuration;
    }

    private float LowestDeathBoneY()
    {
        float low = float.MaxValue;
        for (int i = 0; i < _deathBones.Length; i++)
            if (_deathBones[i] != null && _deathBones[i].position.y < low) low = _deathBones[i].position.y;
        return low;
    }

    // Après l'évaluation de l'Animator (LateUpdate) : la pose de CETTE image est déjà appliquée aux os.
    private void LateUpdate()
    {
        if (_deathFollowUntil < 0f || _deathBones == null) return;
        if (Time.time > _deathFollowUntil) { _deathFollowUntil = -1f; return; }
        float error = LowestDeathBoneY() - _deathGroundRef;   // > 0 : flotte, < 0 : sous le sol
        Vector3 pos = transform.position;
        pos.y = Mathf.MoveTowards(pos.y, pos.y - error, _deathGroundFollowSpeed * Time.deltaTime);
        transform.position = pos;
    }
}