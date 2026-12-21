using UnityEngine;

// Nœud capstone de la branche Gardien : "Bouclier de Mana".
//
// Barrière rechargeable à charges. Chaque projectile ennemi qui toucherait le
// joueur (hors i-frames de dash) consomme 1 charge et voit ses dégâts TOTALEMENT
// annulés. (Jusqu'au 2026-12-19 il alimentait aussi le Cristal comme une absorption
// au dash - Nova + jauge + soin : retiré, trop fort.)
//
// Recharge 1 charge toutes les _rechargeInterval secondes, jusqu'à _maxCharges.
// Si les charges tombent à 0, la recharge est verrouillée _breakLockoutDuration
// secondes : se faire submerger casse vraiment le bouclier.
//
// Le composant vit sur les 3 prefabs Player mais s'auto-neutralise (_active =
// false) si le nœud n'est pas acheté / si le personnage joué n'est pas Gardien
// (MetaProgressionManager.HasManaShield() gère les deux conditions).
//
// Portée volontairement limitée aux projectiles ennemis (EnemyProjectile) : ni
// dégâts de contact, ni charge de boss, ni zones au sol. "La bulle bouffe les
// balles" — lisible, et ça ne trivialise pas le reste du danger.
[RequireComponent(typeof(CrystalSystem))]
public class ManaShield : MonoBehaviour
{
    [Header("Charges")]
    // MODIFIÉ (2026-12-19, retour utilisateur : « le temps que le premier bouclier se recharge, le bouclier vient de se casser,
    // donc au final le deuxième n'est jamais utilisé ») - 1 SEULE charge, recharge de 8 s qui ne démarre qu'à la disparition
    // de la bulle, plus de verrou de casse (avant : 2 charges, 1 toutes les 3 s, verrou 4 s). Valeurs aussi dans les prefabs.
    [SerializeField] private int _maxCharges = 1;   // était 3 puis 2 (2026-12-09)
    [Tooltip("Temps pour regagner 1 charge (hors verrou de casse).")]
    [SerializeField] private float _rechargeInterval = 8f;
    [Tooltip("Durée pendant laquelle la recharge est bloquée après que les charges soient tombées à 0.")]
    [SerializeField] private float _breakLockoutDuration = 0f;

    [Header("Bulle (visuel procédural, aucun asset requis)")]
    // MODIFIE (2026-09-16) - vert plutôt que le cyan #2DD4CF d'origine (retour
    // utilisateur : "c'est représentatif de Kael").
    [SerializeField] private Color _bubbleColor = new Color(0.212f, 0.851f, 0.212f, 0.16f); // #36D936 translucide
    // MODIFIE (2026-09-16) - valeurs reprises telles quelles des reglages
    // trouves par l'utilisateur en testant en jeu (Inspector de la capsule :
    // Scale (1.7, 1.6, 1.7) -> rayon = 1.7/2, hauteur = 1.6*2).
    [Tooltip("Rayon de la capsule en mètres. À ajuster selon la taille du modèle du personnage.")]
    [SerializeField] private float _bubbleRadius = 0.85f;
    [Tooltip("Hauteur totale de la capsule en mètres (bout à bout, extrémités rondes comprises). À ajuster selon la taille du modèle.")]
    [SerializeField] private float _bubbleHeight = 3.2f;
    // CORRIGE (2026-09-16) - retour utilisateur : "la bulle est en Y = 3 au
    // lieu de 1.5". Le pivot racine du joueur (transform.position) est DEJA a
    // Y=1.5 en jeu (confirme sur les 3 prefabs : localPosition=(0,1.5,0), et
    // en live testing ou la bulle reelle atterrissait a Y=2.99 = 1.5 (pivot) +
    // 1.49 (ancien offset)) - ce n'est pas un pivot au sol comme suppose a
    // tort precedemment. Offset a 0 pour que la bulle reste exactement au
    // pivot du joueur (~Y=1.5, hauteur torse).
    [Tooltip("Décalage du centre de la bulle par rapport au pivot du joueur. Le pivot racine du joueur est déjà à hauteur de torse (~Y=1.5) en jeu, donc 0 par défaut.")]
    [SerializeField] private Vector3 _bubbleCenterOffset = Vector3.zero;
    // MODIFIE (2026-09-16) - retour utilisateur : incertain de vouloir garder
    // la bulle visible en PERMANENCE pendant toute la run - "une option serait
    // de l'afficher que si il prend un projectile, là ce serait bien". La
    // bulle est desormais invisible au repos (plus de _bubbleEmptyAlpha/alpha
    // de base lie aux charges restantes) et ne flashe que reactivement au
    // moment ou elle absorbe un coup (voir _hitFlash dans UpdateBubble),
    // avant de s'effacer a nouveau - le HUD (pips) reste la seule indication
    // permanente du nombre de charges restantes.
    [Tooltip("Alpha maximum de la bulle au pic du flash d'absorption (juste après avoir bloqué un projectile), avant qu'elle ne s'efface à nouveau.")]
    [SerializeField] private float _hitFlashPeakAlpha = 0.35f;
    [Tooltip("Durée totale du flash (pic -> invisible) après une absorption. Retour utilisateur : ~0,3s d'origine disparaissait trop vite.")]
    [SerializeField] private float _hitFlashDuration = 2.5f;

    private bool _active;
    private int _charges;
    private float _rechargeTimer;
    private float _lockoutTimer;
    private float _hitFlash; // 0..1, décroît, pic à chaque projectile absorbé
    private float _hitT = 1f;            // onde d'impact sur la coque (0 -> 1)
    private Vector3 _hitDir = Vector3.forward;
    private bool _modelShield;           // vrai modèle 3D (SM_ManaShield + Aether/ManaShield) plutôt que la capsule de secours
    // modèle : rayon horizontal 0,95 m, demi-hauteur 1,55 m (Blender/build_mana_shield.py)
    private const float ModelRadius = 0.95f, ModelHalfHeight = 1.55f;
    private const float ModelPeak = 0.55f;   // opacité de la bulle (1 = shader à pleine force, jugé trop fort)
    private static readonly int AlphaID = Shader.PropertyToID("_Alpha");
    private static readonly int HitDirID = Shader.PropertyToID("_HitDir");
    private static readonly int HitTID = Shader.PropertyToID("_HitT");

    private CrystalSystem _crystal;

    private GameObject _bubble;
    private Renderer _bubbleRenderer;
    private MaterialPropertyBlock _bubbleBlock;
    private static readonly int BaseColorID = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorID = Shader.PropertyToID("_Color");

    public bool IsActive => _active;
    public int Charges => _charges;
    public int MaxCharges => _maxCharges;
    public bool IsLocked => _lockoutTimer > 0f;

    private void Awake()
    {
        _crystal = GetComponent<CrystalSystem>();
        _active = MetaProgressionManager.Instance != null
                  && MetaProgressionManager.Instance.HasManaShield();

        if (_active)
        {
            _charges = _maxCharges;
            BuildBubble();
        }
    }

    private void Start()
    {
        if (GameUI.Instance != null)
            GameUI.Instance.SetManaShieldAvailable(_active);

        if (_active)
            PushHUD();
    }

    private void Update()
    {
        if (!_active) return;
        if (GameManager.Instance == null) return;
        if (GameManager.Instance.IsGameOver || GameManager.Instance.IsPaused) return;

        float dt = Time.deltaTime;

        if (_lockoutTimer > 0f)
        {
            _lockoutTimer -= dt;
            if (_lockoutTimer <= 0f)
            {
                _lockoutTimer = 0f;
                _rechargeTimer = 0f;
                PushHUD(); // le verrou vient de sauter : le HUD repasse en couleur normale
            }
        }
        else if (_charges < _maxCharges && _hitFlash <= 0f)   // la recharge démarre quand la bulle a disparu
        {
            _rechargeTimer += dt;
            if (_rechargeTimer >= _rechargeInterval)
            {
                _rechargeTimer -= _rechargeInterval;
                _charges++;
                PushHUD();
            }
        }

        // horloge de recharge dans le HUD (2026-12-19) : progression du verrou, sinon de la prochaine charge
        if (GameUI.Instance != null)
        {
            float progress = _lockoutTimer > 0f ? 1f - _lockoutTimer / _breakLockoutDuration
                           : _charges < _maxCharges ? _rechargeTimer / _rechargeInterval : 0f;
            GameUI.Instance.UpdateManaShieldRecharge(progress);
        }

        if (_hitFlash > 0f)
            // MODIFIE (2026-09-16) - vitesse de decroissance derivee de
            // _hitFlashDuration (avant : dt*3f, un decroissance fixe en ~0,33s
            // - retour utilisateur, "elle devrait aussi rester au moins 2 sec
            // de plus quand elle est declenchee").
            _hitFlash = Mathf.MoveTowards(_hitFlash, 0f, dt / _hitFlashDuration);

        UpdateBubble();
    }

    // Appelé par EnemyProjectile quand un tir toucherait le joueur NON invincible.
    // Retourne true si le projectile a été absorbé (l'appelant annule alors les
    // dégâts et despawn le projectile).
    // MODIFIÉ (2026-12-09, retour utilisateur : « il reste visuellement plusieurs secondes, alors qu'on peut se prendre des
    // dégâts de balles qui viennent après ») - tant que la bulle est visible (_hitFlash > 0), elle arrête TOUS les tirs
    // sans prendre de charge ; une nouvelle charge n'est consommée que si la bulle précédente a complètement disparu.
    public bool IsBubbleUp => _active && _hitFlash > 0f;

    public bool TryAbsorb(Vector3 hitPoint)
    {
        if (!_active) return false;
        bool bubbleUp = _hitFlash > 0f;
        if (!bubbleUp && (_charges <= 0 || _lockoutTimer > 0f)) return false;

        if (!bubbleUp) ConsumeCharge();
        _hitT = 0f;
        if (_bubble != null)
        {
            Vector3 local = _bubble.transform.InverseTransformPoint(hitPoint);
            _hitDir = local.sqrMagnitude > 1e-4f ? local.normalized : Vector3.forward;
        }

        // MODIFIÉ (2026-12-19, liste « Test et Remarques », bloc 4 : « trop fort quand il absorbe les projectiles ») - la bulle
        // PROTÈGE seulement : plus de Nova, de jauge de Cristal ni de soin Récupération par tir arrêté (avant : chaque tir arrêté
        // pendant les 2,5 s de bulle comptait comme une absorption au dash ; textes de l'arbre mis à jour dans les 11 langues).

        PushHUD();
        return true;
    }

    private void ConsumeCharge()
    {
        _charges--;
        _hitFlash = 1f;
        if (_charges == 0 && _breakLockoutDuration > 0f)
        {
            _lockoutTimer = _breakLockoutDuration;
            ExpandingRingVFX.Spawn(
                transform.position + _bubbleCenterOffset,
                _bubbleRadius * 2f,
                new Color(_bubbleColor.r, _bubbleColor.g, _bubbleColor.b, 0.8f),
                0.3f);
        }
    }

    private void PushHUD()
    {
        if (GameUI.Instance != null)
            GameUI.Instance.UpdateManaShield(_charges, _maxCharges, _lockoutTimer > 0f);
    }

    // ----- Bulle procédurale -----

    private void BuildBubble()
    {
        // AJOUTÉ (2026-12-09, retour utilisateur : « il faut faire le modèle 3D du bouclier de mana ») - coque hexagonale,
        // bande de runes et losanges (SM_ManaShield), shader Aether/ManaShield ; la capsule reste en secours.
        GameObject model = Resources.Load<GameObject>("FX/SM_ManaShield");
        Material shieldMat = Resources.Load<Material>("FX/M_ManaShield");
        MeshFilter modelFilter = model != null ? model.GetComponentInChildren<MeshFilter>() : null;
        if (modelFilter != null && shieldMat != null)
        {
            _modelShield = true;
            _bubble = new GameObject("ManaShieldBubble", typeof(MeshFilter), typeof(MeshRenderer));
            _bubble.GetComponent<MeshFilter>().sharedMesh = modelFilter.sharedMesh;
            _bubbleRenderer = _bubble.GetComponent<MeshRenderer>();
            _bubbleRenderer.sharedMaterial = shieldMat;
            _bubbleRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _bubbleRenderer.receiveShadows = false;
            _bubbleBlock = new MaterialPropertyBlock();
            ApplyBubbleScale();
            _bubble.transform.position = transform.position + _bubbleCenterOffset;
            UpdateBubble();
            return;
        }

        // MODIFIE (2026-09-16) - capsule plutôt que sphère (retour utilisateur) :
        // enveloppe le gabarit debout d'un personnage bien mieux qu'une boule
        // uniforme. Capsule primitive Unity : rayon 0,5 et hauteur 2 à l'échelle
        // 1 - voir le calcul de localScale plus bas pour _bubbleRadius/_bubbleHeight.
        _bubble = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        _bubble.name = "ManaShieldBubble";

        _bubble.TryGetComponent(out Collider col);
        if (col != null) Destroy(col);

        _bubbleRenderer = _bubble.GetComponent<Renderer>();
        _bubbleRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _bubbleRenderer.receiveShadows = false;

        // CORRIGÉ (2026-11-29) - dans un build, URP/Unlit n'était référencé par aucun contenu : Unity le retirait et la bulle
        // retombait en silence sur un shader de secours. Le matériau modèle (Resources) force son inclusion.
        Material template = Resources.Load<Material>("FX/M_ManaBubble");
        Material mat = template != null ? new Material(template)
                     : new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default"));
        mat.color = _bubbleColor;
        // CORRIGE (2026-09-16) - retour utilisateur : "elle n'est pas
        // transparente, elle va dessus Kael et on ne voit que la sphère".
        // _Surface seul ne suffit pas a activer le blend alpha sur le shader
        // URP/Unlit - il manquait _ALPHABLEND_ON (et _Blend), sans quoi le
        // shader ignore le canal alpha et rend en quasi-opaque quelle que soit
        // sa valeur. Meme reglage complet que PlayerController.CreateGhostMaterial()
        // (seul autre endroit du projet qui cree un materiau URP transparent a
        // la volée, et qui fonctionne correctement) plutôt que redeviner.
        mat.SetFloat("_Surface", 1f); // 0 = opaque, 1 = transparent (URP/Unlit)
        mat.SetFloat("_Blend", 0f); // 0 = Alpha
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.DisableKeyword("_ALPHATEST_ON");
        mat.EnableKeyword("_ALPHABLEND_ON");
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        // CORRIGE (2026-09-16) - LA vraie cause du "pas transparente du tout" :
        // _Surface/_Blend/les mots-cles ci-dessus sont juste des SELECTEURS
        // logiques - l'etat de blend GPU reel est lu sur _SrcBlend/_DstBlend,
        // que rien ne derive automatiquement d'eux en dehors du ShaderGUI de
        // l'Inspector (qui ne s'execute jamais pour un materiau cree par
        // script). Sans ce reglage explicite, ils restaient a leur valeur par
        // defaut "One/Zero" (= opaque, ecrase completement le pixel derriere)
        // quel que soit l'alpha demande - d'ou la bulle qui masquait
        // totalement Kael au lieu d'etre translucide (retour utilisateur).
        mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetInt("_ZWrite", 0);
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        mat.SetShaderPassEnabled("DepthOnly", false);
        _bubbleRenderer.material = mat;

        _bubbleBlock = new MaterialPropertyBlock();

        ApplyBubbleScale();
        _bubble.transform.position = transform.position + _bubbleCenterOffset;
        // CORRIGÉ (2026-12-09, retour utilisateur : « les premières secondes son bouclier est activé ») - le matériau
        // gardait l'alpha de _bubbleColor tant qu'Update n'avait pas tourné (partie en pause au départ) : invisible d'emblée.
        UpdateBubble();
    }

    // AJOUTE (2026-09-16) - la capsule primitive Unity a un rayon de 0,5 et une
    // hauteur de 2 a l'echelle (1,1,1) - convertit _bubbleRadius/_bubbleHeight
    // (en metres, tels qu'exposes dans l'Inspector) vers le localScale
    // correspondant. X/Z pilotent le rayon, Y pilote la hauteur totale.
    private void ApplyBubbleScale()
    {
        if (_modelShield)
            _bubble.transform.localScale = new Vector3(_bubbleRadius / ModelRadius, _bubbleHeight * 0.5f / ModelHalfHeight, _bubbleRadius / ModelRadius);
        else
            _bubble.transform.localScale = new Vector3(_bubbleRadius * 2f, _bubbleHeight * 0.5f, _bubbleRadius * 2f);
    }

    private void UpdateBubble()
    {
        if (_bubble == null) return;

        _bubble.transform.position = transform.position + _bubbleCenterOffset;

        // MODIFIE (2026-09-16) - la bulle n'existe plus visuellement qu'au
        // moment du flash d'absorption (_hitFlash, remis à 1 dans TryAbsorb()
        // puis redescend vers 0) - voir la note sur _hitFlashPeakAlpha plus haut.
        if (_modelShield)
        {
            // MODIFIÉ (2026-12-09, « un peu trop fort, plus transparent ») - bulle stable pendant toute la protection (petit
            // éclat à l'apparition), extinction sur les ~0,4 dernières secondes : visible = protège, disparue = ne protège plus.
            // L'onde d'impact traverse la coque en ~0,7 s, relancée à chaque tir arrêté.
            _hitT = Mathf.MoveTowards(_hitT, 1f, Time.deltaTime / 0.7f);
            float pop = Mathf.Clamp01((_hitFlash - 0.92f) / 0.08f);
            float k = _hitFlash <= 0f ? 0f : ModelPeak * (0.8f + 0.35f * pop) * Mathf.SmoothStep(0f, 1f, _hitFlash / 0.16f);
            _bubble.transform.rotation = Quaternion.identity;
            _bubbleRenderer.enabled = k > 0.001f;
            _bubbleRenderer.GetPropertyBlock(_bubbleBlock);
            _bubbleBlock.SetFloat(AlphaID, k);
            _bubbleBlock.SetVector(HitDirID, _hitDir);
            _bubbleBlock.SetFloat(HitTID, _hitT);
            _bubbleRenderer.SetPropertyBlock(_bubbleBlock);
            return;
        }

        float alpha = Mathf.Clamp01(_hitFlash * _hitFlashPeakAlpha);

        Color c = new Color(_bubbleColor.r, _bubbleColor.g, _bubbleColor.b, alpha);

        _bubbleRenderer.GetPropertyBlock(_bubbleBlock);
        _bubbleBlock.SetColor(BaseColorID, c);
        _bubbleBlock.SetColor(ColorID, c);
        _bubbleRenderer.SetPropertyBlock(_bubbleBlock);
    }

    private void OnDestroy()
    {
        if (_bubble != null) Destroy(_bubble);
    }
}
