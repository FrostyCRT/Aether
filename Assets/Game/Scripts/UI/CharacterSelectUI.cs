using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;

public class CharacterSelectUI : MonoBehaviour
{
    // MODIFIE (2026-09-17) - refonte visuelle de l'onglet Personnage (retour
    // utilisateur : "pas fini, pas beau par rapport aux autres onglets" - il
    // n'y avait que 2 aplats de couleur + une diagonale plate, alors que
    // Réputation/Paramètres ont une vraie illustration de fond). Remplace les
    // 2 aplats de couleur (_backgroundRight, plus l'ex-BackgroundLeft) par une
    // vraie image de fond partagée, dédiée par personnage (le cristal flottant
    // change de couleur selon le perso - même image de base retouchée 3 fois
    // pour garder une architecture identique, seul le cristal change).
    [Header("Fond de scène (par personnage)")]
    [Tooltip("Image qui affiche le fond dédié au personnage courant (voir _panelBackgroundImage pour le cadrage 'cover').")]
    [SerializeField] private Image _panelBackground;
    [Tooltip("Enfant de _panelBackground qui porte le vrai sprite - redimensionné en code (FitCover) pour remplir le cadre sans déformer l'image, quel que soit son ratio d'origine.")]
    [SerializeField] private RectTransform _panelBackgroundImageRect;
    [SerializeField] private Sprite _backgroundAether;
    [SerializeField] private Sprite _backgroundKael;
    [SerializeField] private Sprite _backgroundLyra;

    [Header("Personnage")]
    [SerializeField] private Image _characterImage;
    [SerializeField] private Image _characterName;
    [Tooltip("Lumière du logo-nom (halo, reflets, étincelles). Ajouté automatiquement au logo s'il manque.")]
    [SerializeField] private CharacterNameLight _nameLight;

    // AJOUTE (2026-09-17) - retour utilisateur : en retirant le fond beige des
    // portraits pour les poser sur la nouvelle illustration de fond, les lueurs
    // magiques peintes dans l'image d'origine (poussière ambiante autour du
    // corps, halo du cristal du bâton) ont disparu avec (la détourure ne garde
    // que le sujet, pas les halos diffus qui débordaient dessus). Recréées ici
    // procéduralement (ProceduralGlowUI, déjà utilisé sur le LoadingScreen) -
    // "fluide, vivante, dynamique" comme demandé : pulsation douce + légère
    // dérive, pas une image statique. Un seul rig partagé entre les 3 persos
    // (repositionné/reteint à chaque changement), comme le reste du portrait.
    [Header("Lueurs magiques (par personnage)")]
    [Tooltip("Petit halo vif bleu-blanc au niveau du cristal du bâton - couleur cohérente sur les 3 persos (le cristal lui-même est bleu chez les 3).")]
    [SerializeField] private ProceduralGlowUI _crystalGlow;
    [Tooltip("Halo ambiant plus large et plus doux, teinté à la couleur d'identité du perso (recrée la poussière/aura magique perdue avec le fond).")]
    [SerializeField] private ProceduralGlowUI _auraGlow;
    [Tooltip("Petites étincelles qui dérivent doucement autour de l'aura - teintées comme l'aura. Facultatif (tableau vide = désactivé).")]
    [SerializeField] private ProceduralGlowUI[] _sparkles = new ProceduralGlowUI[0];

    // AJOUTE (2026-09-19) - ambiance magique vivante (brume très diffuse, bokeh,
    // poussières de lumière, éclats rares) générée en code, teintée à la couleur
    // d'aura du perso et centrée sur le portrait. Facultatif (null = désactivé).
    // Voir CharacterAmbientFX pour le détail et les curseurs d'intensité.
    [Tooltip("Ambiance magique procédurale (brume, bokeh, poussières, éclats). Facultatif.")]
    [SerializeField] private CharacterAmbientFX _ambientFX;

    [Header("Fiche personnage (panneau de droite)")]
    [SerializeField] private CharacterInfoPanel _infoPanel;

    [Header("Navigation")]
    [SerializeField] private Button _leftArrow;
    [SerializeField] private Button _rightArrow;
    [SerializeField] private Button _selectButton;
    [SerializeField] private TextMeshProUGUI _selectButtonText;

    [Header("Verrouillage personnage")]
    [Tooltip("Panneau affiché par-dessus le portrait quand le personnage est verrouillé (cadenas, voile sombre...). Facultatif.")]
    [SerializeField] private GameObject _lockedOverlay;
    [Tooltip("Texte qui indique la condition de déblocage, ex : \"Atteins le Boss 2 dans une partie\".")]
    [SerializeField] private TextMeshProUGUI _unlockConditionText;
    [Tooltip("Bouton pour débloquer le perso contre des Éclats (filet anti-blocage). Facultatif.")]
    [SerializeField] private Button _unlockWithEclatsButton;
    [SerializeField] private TextMeshProUGUI _unlockWithEclatsButtonText;
    [Tooltip("Texte de la pastille d'Éclats en haut à droite (même pastille que la page Réputation). Facultatif.")]
    [SerializeField] private TextMeshProUGUI _eclatsText;
    [Tooltip("Opacité du portrait quand le personnage est verrouillé (1 = net ; l'effet 'pas encore à toi' vient de la désaturation, pas de la transparence).")]
    [SerializeField] private float _lockedPortraitAlpha = 1f;
    [Tooltip("Matériau désaturant appliqué au portrait d'un personnage verrouillé (Aether/UI/Desaturate). Vide = pas de désaturation.")]
    [SerializeField] private Material _lockedPortraitMaterial;

    [Header("DEBUG UNIQUEMENT - à retirer avant release")]
    [Tooltip("Remet les déblocages à l'état 'première partie' (seul Aether). Se câble tout seul, glisse juste le bouton ici.")]
    [SerializeField] private Button _debugResetUnlocksButton;

    [Header("Transition")]
    [SerializeField] private float _slideDuration = 0.35f;
    [SerializeField] private AnimationCurve _slideCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("Sprites Personnages")]
    [SerializeField] private Sprite _spriteAether;
    [SerializeField] private Sprite _spriteKael;
    [SerializeField] private Sprite _sprayteLyra;

    [Header("Logos Noms")]
    [SerializeField] private Sprite _logoAether;
    [SerializeField] private Sprite _logoKael;
    [SerializeField] private Sprite _logoLyra;

    private struct CharacterData
    {
        public Sprite characterSprite;
        public Sprite nameLogoSprite;
        public Sprite backgroundSprite;
        public Vector2 crystalGlowOffset;
        public Vector2 auraGlowOffset;
        public Color auraColor;
        // Brume de CharacterAmbientFX : couleur propre + éclaircissement + force, car sur
        // certains fonds la teinte d'aura éclaircie disparaît (Aether : fond doré).
        public Color mistColor;
        public float mistWhitenScale;
        public float mistAlphaScale;
        // Fiche du panneau de droite (voir CharacterInfoPanel)
        public Color infoAccent;
        public string displayName;
        public string[] tags;
        public string weaponName;
        public string weaponDescription;
        public string weaponUpgrades;
        public SkillTreeData.CharacterBranch branch;
        public string branchName;
        public string branchFocus;
    }

    // AJOUTE - teinte bleu-blanc du cristal, identique sur les 3 persos (voir
    // _crystalGlow). Constante plutôt que dans CharacterData : ne dépend pas du
    // perso, seul son ANCRAGE (crystalGlowOffset) change d'un portrait à l'autre.
    private static readonly Color CrystalGlowColor = new Color(0.72f, 0.88f, 1f);

    private CharacterData[] _characters;
    private CharacterLockOverlay _lockStyle;
    private int _currentIndex = 0;
    private bool _isTransitioning = false;

    private RectTransform _characterRect;
    private RectTransform _nameRect;
    private Vector2 _characterOriginalPos;
    private Vector2 _nameOriginalPos;
    private float _screenWidth;

    private void Awake()
    {
        StyleParchmentButton(_selectButton);
        StyleParchmentButton(_unlockWithEclatsButton);
        _characterRect = _characterImage.GetComponent<RectTransform>();
        _nameRect = _characterName.GetComponent<RectTransform>();
        if (_nameLight == null)
        {
            _nameLight = _characterName.GetComponent<CharacterNameLight>();
            if (_nameLight == null) _nameLight = _characterName.gameObject.AddComponent<CharacterNameLight>();
        }
        _characterOriginalPos = _characterRect.anchoredPosition;
        _nameOriginalPos = _nameRect.anchoredPosition;

        Canvas canvas = GetComponentInParent<Canvas>();
        _screenWidth = canvas != null
            ? canvas.GetComponent<RectTransform>().rect.width
            : 1920f;

        BuildCharacterData();
        MoveAuraBehindPortrait();

        _lockStyle = _lockedOverlay != null ? _lockedOverlay.GetComponent<CharacterLockOverlay>() : null;

        _leftArrow.onClick.RemoveAllListeners();
        _leftArrow.onClick.AddListener(() => Navigate(-1));

        _rightArrow.onClick.RemoveAllListeners();
        _rightArrow.onClick.AddListener(() => Navigate(1));

        _selectButton.onClick.RemoveAllListeners();
        _selectButton.onClick.AddListener(OnSelectClicked);

        if (_unlockWithEclatsButton != null)
        {
            // MODIFIÉ (2026-12-24, demande utilisateur) - achat en MAINTENANT le bouton, comme dans l'arbre et la Réputation.
            _unlockWithEclatsButton.onClick.RemoveAllListeners();
            HoldToConfirm hold = HoldToConfirm.Attach(_unlockWithEclatsButton);
            hold.Confirmed -= OnUnlockWithEclatsClicked;
            hold.Confirmed += OnUnlockWithEclatsClicked;
        }

        if (_debugResetUnlocksButton != null)
        {
            // CORRIGÉ (2026-10-18, diagnostic complet - audit §3) - ce bouton restait VISIBLE et CLIQUABLE en
            // version release : n'importe quel joueur pouvait reverrouiller/déverrouiller Kael et Lyra à volonté.
            DevOnly.Show(_debugResetUnlocksButton.gameObject);
            _debugResetUnlocksButton.onClick.RemoveAllListeners();
            _debugResetUnlocksButton.onClick.AddListener(OnDebugResetUnlocksClicked);
        }
    }

    // AJOUTÉ (2026-11-22, retour utilisateur : « le halo de couleur sur l'image du personnage doit être derrière l'image et
    // non devant ») - AuraGlow était un enfant de CharacterImage, donc dessiné PAR-DESSUS le portrait. Il passe dans un
    // conteneur frère placé juste avant le portrait (= derrière), qui copie son cadre et suit son glissement (LateUpdate) :
    // les décalages d'aura (auraGlowOffset) restent les mêmes. Le halo du cristal et les étincelles restent devant.
    private RectTransform _auraBack;

    private void MoveAuraBehindPortrait()
    {
        if (_auraGlow == null || _characterRect == null || _characterRect.parent == null) return;
        if (_auraGlow.transform.parent != _characterRect) return;
        var go = new GameObject("AuraGlow_Back", typeof(RectTransform));
        _auraBack = (RectTransform)go.transform;
        _auraBack.SetParent(_characterRect.parent, false);
        _auraBack.SetSiblingIndex(_characterRect.GetSiblingIndex());   // juste avant (= derrière) le portrait
        SyncAuraBack();
        _auraGlow.transform.SetParent(_auraBack, false);
    }

    private void SyncAuraBack()
    {
        _auraBack.anchorMin = _characterRect.anchorMin;
        _auraBack.anchorMax = _characterRect.anchorMax;
        _auraBack.pivot = _characterRect.pivot;
        _auraBack.sizeDelta = _characterRect.sizeDelta;
        _auraBack.localScale = _characterRect.localScale;
        _auraBack.localRotation = _characterRect.localRotation;
        _auraBack.anchoredPosition = _characterRect.anchoredPosition;
    }

    // MODIFIÉ (2026-12-24, retour utilisateur : « dans le coin tout à gauche en haut ») - pastille dans le coin haut gauche, à
    // 60 / 26 px du coin comme sur la page Réputation (côté droit), largeur adaptée au nombre (CurrencyPillFit) ; la consigne
    // « Choisissez le héros... » se décale pour commencer juste après elle.
    private RectTransform _pageHint;
    private float _fitEclatsW = -1f;
    private const float PillMargin = 60f, PillTop = 26f;

    private void PlaceEclatsPill()
    {
        if (_eclatsText == null) return;
        RectTransform pill = _eclatsText.transform.parent as RectTransform;
        if (pill == null) return;
        float w = CurrencyPillFit.Width(_eclatsText);
        if (Mathf.Approximately(w, _fitEclatsW)) return;
        _fitEclatsW = w;
        pill.anchorMin = pill.anchorMax = pill.pivot = new Vector2(0f, 1f);
        pill.anchoredPosition = new Vector2(PillMargin, -PillTop);
        pill.sizeDelta = new Vector2(w, pill.sizeDelta.y);

        if (_pageHint == null) _pageHint = transform.Find("PageHint") as RectTransform;
        if (_pageHint != null)
        {
            _pageHint.anchorMin = _pageHint.anchorMax = new Vector2(0f, 1f);
            _pageHint.pivot = new Vector2(0f, 1f);
            // centrée verticalement sur la pastille
            float y = -PillTop - (pill.sizeDelta.y - _pageHint.sizeDelta.y) * 0.5f;
            _pageHint.anchoredPosition = new Vector2(PillMargin + w + CurrencyPillFit.Gap, y);
        }
    }

    // Pastille d'Éclats : le nombre glisse vers sa nouvelle valeur (achat), comme sur la page Réputation.
    private float _shownEclats = -1f;
    private int _lastEclatsShown = -1;

    private void Update()
    {
        MetaProgressionManager meta = MetaProgressionManager.Instance;
        if (_eclatsText == null || meta == null) return;
        if (_shownEclats < 0f) _shownEclats = meta.TotalEclats;
        _shownEclats = Mathf.MoveTowards(_shownEclats, meta.TotalEclats, Mathf.Max(3f, Mathf.Abs(_shownEclats - meta.TotalEclats) * 6f) * Time.unscaledDeltaTime);
        int e = Mathf.RoundToInt(_shownEclats);
        if (e != _lastEclatsShown) { _eclatsText.text = Loc.Int(e); _lastEclatsShown = e; }
    }

    private void LateUpdate()
    {
        if (_auraBack != null && _characterRect != null) SyncAuraBack();
        PlaceEclatsPill();
    }

    private void OnEnable()
    {
        if (MetaProgressionManager.Instance != null)
            _currentIndex = MetaProgressionManager.Instance.GetSelectedCharacterIndex();

        ApplyCharacter(instant: true);
        ApplySelectButtonState();
        RefreshArrows();
        _shownEclats = -1f; _lastEclatsShown = -1;   // pastille : valeur exacte à l'ouverture
        if (_infoPanel != null) _infoPanel.FadeTo(1f, 0f); // repart toujours pleinement visible (transition interrompue)
    }

    // AJOUTÉ (2026-11-12, bug signalé : « si on change de page pendant que ça tourne, en revenant la page reste bloquée ») -
    // quitter la page coupe la coroutine SlideTransition en plein milieu : _isTransitioning restait vrai et les flèches
    // non cliquables pour toujours. On libère tout ici ; OnEnable remet le portrait du perso sélectionné en place.
    private void OnDisable()
    {
        StopAllCoroutines();
        _isTransitioning = false;
        RefreshArrows();
        if (_characterRect != null) _characterRect.anchoredPosition = _characterOriginalPos;
        if (_nameRect != null) _nameRect.anchoredPosition = _nameOriginalPos;
    }

    private void BuildCharacterData()
    {
        _characters = new CharacterData[]
        {
            // MODIFIE (2026-09-19) - ancien lore + "spécialités" supprimés (paragraphe de
            // fiction + liste mélangeant boucle commune aux 3 persos, nœuds d'arbre payants
            // et un "dash ultra-rapide" inexistant) : remplacés par la FICHE structurée de
            // CharacterInfoPanel. Chaque donnée ci-dessous est vérifiable dans le jeu :
            // l'arme exclusive (UpgradeData : Fireball / AuraUpgrade / Knives, débloquée par
            // un level-up), ses paliers (Format*Description), la branche de l'arbre
            // (SkillTreeData) et les mots-clés, qui décrivent l'ARME (portée, effet), pas
            // des stats de perso qui n'existent pas encore. Couleurs d'accent = celles des
            // médaillons de l'onglet Compétences (orange / vert / cyan).
            new CharacterData
            {
                characterSprite      = _spriteAether,
                nameLogoSprite       = _logoAether,
                backgroundSprite     = _backgroundAether,
                // MODIFIE (2026-09-19) - offsets recalculés d'après les PNG réels
                // (AetherTR/KaelTR/LyraTR) au lieu de valeurs posées à l'œil sur
                // l'ancienne illustration : cristal = centre du cristal bleu du bâton
                // (détecté par la couleur, en haut de la silhouette), aura = centre de
                // masse alpha du personnage. Repère = CharacterImage (preserveAspect,
                // hauteur 836,46). Le cristal était ~45-57 px trop bas.
                crystalGlowOffset    = new Vector2(86.5f, 328.5f),
                auraGlowOffset       = new Vector2(-8f, 8f),
                auraColor            = new Color(1f, 0.78f, 0.35f), // poussière ambrée/dorée d'Aether
                // Brume ORANGE (pas jaune/dorée) : le fond derrière Aether est déjà doré, une
                // brume de la même teinte (et éclaircie) s'y confond. Orange profond, peu
                // éclairci, un peu plus forte pour compenser le faible contraste avec l'or.
                mistColor            = new Color(0.86f, 0.28f, 0.03f),
                mistWhitenScale      = 0.15f,
                mistAlphaScale       = 1.8f,
                infoAccent           = new Color32(0xF2, 0x8A, 0x2E, 0xFF),
                displayName           = "AETHER",
                tags                 = new[] { "DISTANCE", "ZONE", "BRÛLURE" },
                weaponName           = "Boule de feu",
                weaponDescription    = "Boule de feu qui explose à l'impact et touche tous les ennemis à proximité",
                weaponUpgrades       = "Rayon / Cadence / Brûlure",
                branch               = SkillTreeData.CharacterBranch.Guerrier,
                branchName           = "GUERRIER",
                branchFocus          = "Montée en puissance offensive"
            },
            new CharacterData
            {
                characterSprite      = _spriteKael,
                nameLogoSprite       = _logoKael,
                backgroundSprite     = _backgroundKael,
                crystalGlowOffset    = new Vector2(91f, 329f),
                auraGlowOffset       = new Vector2(-2f, 15f),
                auraColor            = new Color(0.42f, 0.9f, 0.46f), // volute verte de Kael
                mistColor            = new Color(0.42f, 0.9f, 0.46f),
                mistWhitenScale      = 1f,
                mistAlphaScale       = 1f,
                infoAccent           = new Color32(0x52, 0xD4, 0x6B, 0xFF),
                displayName           = "KAEL",
                tags                 = new[] { "MÊLÉE", "AURA", "RALENTISSEMENT" },
                weaponName           = "Aura de mana",
                weaponDescription    = "Champ permanent autour de vous qui blesse et ralentit les ennemis à portée",
                weaponUpgrades       = "Ralentissement / Rayon / Onde de choc",
                branch               = SkillTreeData.CharacterBranch.Gardien,
                branchName           = "GARDIEN",
                branchFocus          = "Survie et résilience"
            },
            new CharacterData
            {
                characterSprite      = _sprayteLyra,
                nameLogoSprite       = _logoLyra,
                backgroundSprite     = _backgroundLyra,
                crystalGlowOffset    = new Vector2(84f, 354f),
                auraGlowOffset       = new Vector2(-4f, -20f),
                auraColor            = new Color(0.56f, 0.55f, 1f), // volute bleu-violet de Lyra
                mistColor            = new Color(0.56f, 0.55f, 1f),
                mistWhitenScale      = 1f,
                mistAlphaScale       = 1f,
                infoAccent           = new Color32(0x33, 0xC6, 0xF0, 0xFF),
                displayName           = "LYRA",
                tags                 = new[] { "DISTANCE", "PERFORANT", "SALVE" },
                weaponName           = "Dagues",
                weaponDescription    = "Lance une salve de lames qui transpercent les ennemis puis reviennent",
                weaponUpgrades       = "Lame en plus / Portée / Lames larges",
                branch               = SkillTreeData.CharacterBranch.Fantome,
                branchName           = "FANTÔME",
                branchFocus          = "Mobilité et dash"
            }
        };
    }

    // MODIFIÉ (2026-12-06, retour utilisateur : « quand on est sur Aether la flèche de gauche est grisée, sur Lyra celle de
    // droite, pour bien montrer l'ordre des personnages ») - plus de bouclage : comme le carrousel de difficulté, les flèches
    // s'arrêtent aux bouts et la flèche du bout atteint est grisée et inactive (RefreshArrows).
    private void Navigate(int direction)
    {
        if (_isTransitioning) return;
        int newIndex = _currentIndex + direction;
        if (newIndex < 0 || newIndex >= _characters.Length) return;
        StartCoroutine(SlideTransition(direction, newIndex));
    }

    private void RefreshArrows()
    {
        int count = _characters != null ? _characters.Length : 0;
        SetArrow(_leftArrow, _currentIndex > 0);
        SetArrow(_rightArrow, _currentIndex < count - 1);
    }

    // même rendu que DifficultyCarousel.SetArrow : teinte « désactivé » du bouton, en gris franc
    private static void SetArrow(Button b, bool enabled)
    {
        if (b == null) return;
        ColorBlock cb = b.colors;
        cb.disabledColor = new Color(0.42f, 0.42f, 0.42f, 0.55f);
        b.colors = cb;
        b.interactable = enabled;
    }

    private IEnumerator SlideTransition(int direction, int newIndex)
    {
        _isTransitioning = true;   // les clics sont ignorés pendant le glissement (Navigate) : flèches laissées telles quelles, sans clignoter en gris

        // La fiche s'efface pendant que le portrait sort, puis réapparaît avec le nouveau contenu.
        if (_infoPanel != null) _infoPanel.FadeTo(0f, _slideDuration * 0.8f);

        float slideOutTarget = direction > 0 ? -_screenWidth :  _screenWidth;
        float slideInStart   = direction > 0 ?  _screenWidth : -_screenWidth;

        // Phase 1 — slide OUT
        float t = 0f;
        while (t < _slideDuration)
        {
            t += Time.deltaTime;
            float ratio = _slideCurve.Evaluate(Mathf.Clamp01(t / _slideDuration));
            _characterRect.anchoredPosition = Vector2.Lerp(
                _characterOriginalPos,
                new Vector2(slideOutTarget, _characterOriginalPos.y), ratio);
            _nameRect.anchoredPosition = Vector2.Lerp(
                _nameOriginalPos,
                new Vector2(slideOutTarget * 0.8f, _nameOriginalPos.y), ratio);
            yield return null;
        }

        // Phase 2 — swap contenu, PAS de SetSelectedCharacter ici
        _currentIndex = newIndex;
        ApplyCharacterContent();
        ApplyPanelBackground();
        if (_infoPanel != null) _infoPanel.FadeTo(1f, _slideDuration);

        _characterRect.anchoredPosition = new Vector2(slideInStart, _characterOriginalPos.y);
        _nameRect.anchoredPosition      = new Vector2(slideInStart * 0.8f, _nameOriginalPos.y);

        // Phase 3 — slide IN
        t = 0f;
        while (t < _slideDuration)
        {
            t += Time.deltaTime;
            float ratio = _slideCurve.Evaluate(Mathf.Clamp01(t / _slideDuration));
            _characterRect.anchoredPosition = Vector2.Lerp(
                new Vector2(slideInStart, _characterOriginalPos.y),
                _characterOriginalPos, ratio);
            _nameRect.anchoredPosition = Vector2.Lerp(
                new Vector2(slideInStart * 0.8f, _nameOriginalPos.y),
                _nameOriginalPos, ratio);
            yield return null;
        }

        // Snap final
        _characterRect.anchoredPosition = _characterOriginalPos;
        _nameRect.anchoredPosition      = _nameOriginalPos;

        // SUPPRIMÉ — plus de SetSelectedCharacter ici, uniquement dans OnSelectClicked

        _isTransitioning = false;
        RefreshArrows();
    }

    private void ApplyCharacter(bool instant)
    {
        ApplyCharacterContent();
        ApplyPanelBackground();

        if (!instant) return;
        _characterRect.anchoredPosition = _characterOriginalPos;
        _nameRect.anchoredPosition      = _nameOriginalPos;
    }

    private void ApplyCharacterContent()
    {
        CharacterData data = _characters[_currentIndex];

        if (_characterImage != null && data.characterSprite != null)
            _characterImage.sprite = data.characterSprite;

        if (_characterName != null && data.nameLogoSprite != null)
            _characterName.sprite = data.nameLogoSprite;
        if (_nameLight != null) _nameLight.SetAccent(data.infoAccent);

        if (_infoPanel != null)
        {
            _infoPanel.Show(new CharacterInfoPanel.Info
            {
                characterIndex    = _currentIndex,
                accent            = data.infoAccent,
                displayName       = data.displayName,
                tags              = data.tags != null ? System.Array.ConvertAll(data.tags, Loc.T) : null,
                weaponName        = Loc.T(data.weaponName),
                weaponDescription = Loc.T(data.weaponDescription),
                weaponUpgrades    = Loc.T(data.weaponUpgrades),
                branch            = data.branch,
                branchName        = Loc.T(data.branchName),
                branchFocus       = Loc.T(data.branchFocus)
            });
        }

        ApplyGlowFX(data);
        ApplySelectButtonState();
    }

    // AJOUTE (2026-09-17) - repositionne/reteint le rig de lueurs magiques
    // partagé pour le personnage courant. _crystalGlow garde toujours la même
    // teinte (le cristal est bleu chez les 3 persos) - seul son ancrage change.
    // _auraGlow et les étincelles changent à la fois d'ancrage ET de couleur
    // (poussière ambrée/volute verte/volute bleu-violet selon le perso).
    private void ApplyGlowFX(CharacterData data)
    {
        if (_crystalGlow != null)
        {
            _crystalGlow.SetColor(CrystalGlowColor);
            _crystalGlow.SetBasePosition(data.crystalGlowOffset);
        }

        if (_auraGlow != null)
        {
            _auraGlow.SetColor(data.auraColor);
            _auraGlow.SetBasePosition(data.auraGlowOffset);
        }

        // Centrée sur le portrait (pas sur l'ancrage d'aura, qui décale la lueur
        // vers un coin du corps selon le perso) : seule la teinte change.
        if (_ambientFX != null)
            _ambientFX.SetTint(data.auraColor, data.mistColor, data.mistWhitenScale, data.mistAlphaScale);

        if (_sparkles != null)
        {
            EnsureSparkleRelativeOffsets();
            for (int i = 0; i < _sparkles.Length; i++)
            {
                ProceduralGlowUI sparkle = _sparkles[i];
                if (sparkle == null) continue;
                sparkle.SetColor(data.auraColor);
                sparkle.SetBasePosition(data.auraGlowOffset + _sparkleRelativeOffsets[i]);
            }
        }
    }

    // AJOUTE - décalage FIXE de chaque étincelle par rapport au centre de
    // l'aura, calculé une seule fois à partir de sa position posée à la main
    // dans l'éditeur (autour du 1er personnage affiché) par rapport à l'ancrage
    // d'aura de ce même personnage. Ce décalage relatif ne change ensuite
    // jamais - seul l'ancrage d'aura (data.auraGlowOffset) bouge selon le
    // perso, donc les étincelles suivent l'aura en gardant leur dispersion
    // relative les unes des autres.
    private Vector2[] _sparkleRelativeOffsets;

    private void EnsureSparkleRelativeOffsets()
    {
        if (_sparkleRelativeOffsets != null) return;

        _sparkleRelativeOffsets = new Vector2[_sparkles.Length];
        Vector2 referenceAuraOffset = _characters[0].auraGlowOffset;
        for (int i = 0; i < _sparkles.Length; i++)
        {
            if (_sparkles[i] == null) continue;
            Vector2 editorPosition = _sparkles[i].GetComponent<RectTransform>().anchoredPosition;
            _sparkleRelativeOffsets[i] = editorPosition - referenceAuraOffset;
        }
    }

    // MODIFIE (2026-09-17) - remplace l'ancien aplat de couleur par une vraie
    // image de fond dédiée au personnage. FitCover reproduit un comportement
    // "background-size: cover" (CSS) : l'image remplit tout le cadre sans se
    // déformer, quel que soit son ratio d'origine (2048x1152 vs 2096x1184 selon
    // le fond) - elle déborde légèrement d'un côté et RectMask2D sur le parent
    // (_panelBackground) découpe le surplus, au lieu d'étirer l'image pour
    // qu'elle colle exactement au cadre (ce qui déformerait l'architecture
    // peinte, visible sur les colonnes/arches).
    private void ApplyPanelBackground()
    {
        Sprite sprite = _characters[_currentIndex].backgroundSprite;
        if (_panelBackground == null || _panelBackgroundImageRect == null || sprite == null) return;

        // CORRIGE - le sprite doit aller sur l'Image de l'ENFANT
        // (_panelBackgroundImageRect, celui qui est redimensionne par FitCover),
        // pas sur celle du conteneur (_panelBackground, qui ne sert qu'a porter
        // le RectMask2D qui decoupe le debordement).
        Image image = _panelBackgroundImageRect.GetComponent<Image>();
        if (image != null) image.sprite = sprite;

        FitCover(sprite);

        // AJOUTÉ (2026-11-07) - lueur du cristal du décor + poussières mystiques (voir CharacterBackdropFX).
        CharacterBackdropFX.Ensure(_panelBackgroundImageRect).SetCharacter(_currentIndex);
    }

    private void FitCover(Sprite sprite)
    {
        if (_panelBackgroundImageRect == null) return;

        RectTransform container = _panelBackground.rectTransform;
        float containerWidth = container.rect.width;
        float containerHeight = container.rect.height;
        if (containerWidth <= 0f || containerHeight <= 0f) return;

        float imageAspect = sprite.rect.width / sprite.rect.height;
        float containerAspect = containerWidth / containerHeight;

        float width, height;
        if (imageAspect > containerAspect)
        {
            // Image relativement plus large que le cadre : cale la hauteur,
            // laisse déborder en largeur (débordement gauche/droite découpé).
            height = containerHeight;
            width = containerHeight * imageAspect;
        }
        else
        {
            // Image relativement plus haute/étroite : cale la largeur, laisse
            // déborder en hauteur (débordement haut/bas découpé).
            width = containerWidth;
            height = containerWidth / imageAspect;
        }

        _panelBackgroundImageRect.sizeDelta = new Vector2(width, height);
    }

    private static CharacterSelectUI _tutorialInstance;

    /// <summary>Bouton « Sélectionner » (mis en lumière par le didacticiel).</summary>
    public static RectTransform SelectButtonRect
    {
        get
        {
            if (_tutorialInstance == null) _tutorialInstance = FindAnyObjectByType<CharacterSelectUI>(FindObjectsInactive.Include);
            return _tutorialInstance != null && _tutorialInstance._selectButton != null ? (RectTransform)_tutorialInstance._selectButton.transform : null;
        }
    }

    /// <summary>Héros affiché dans la page Personnages (didacticiel).</summary>
    public static int ViewedIndex => _tutorialInstance != null ? _tutorialInstance._currentIndex : 0;
    public static RectTransform LeftArrowRect { get { var u = Instance(); return u != null && u._leftArrow != null ? (RectTransform)u._leftArrow.transform : null; } }
    public static RectTransform RightArrowRect { get { var u = Instance(); return u != null && u._rightArrow != null ? (RectTransform)u._rightArrow.transform : null; } }
    private static CharacterSelectUI Instance()
    {
        if (_tutorialInstance == null) _tutorialInstance = FindAnyObjectByType<CharacterSelectUI>(FindObjectsInactive.Include);
        return _tutorialInstance;
    }

    public void OnSelectClicked()
    {
        if (MetaProgressionManager.Instance == null) return;
        if (!MetaProgressionManager.Instance.IsCharacterUnlocked(_currentIndex)) return;

        // CORRIGÉ — SetSelectedCharacter appelé ici et UNIQUEMENT ici
        MetaProgressionManager.Instance.SetSelectedCharacter(_currentIndex);
        Tutorial.NotifyHeroChosen();   // didacticiel (2026-11-16) : le décor de l'Accueil peut accueillir le héros

        if (SkillTreeUI.Instance != null)
            SkillTreeUI.Instance.RefreshAllNodes();

        ApplySelectButtonState();
    }

    // Filet anti-blocage : débloquer le perso courant contre des Éclats, puis le
    // sélectionner directement (on vient de payer pour lui).
    public void OnUnlockWithEclatsClicked()
    {
        if (MetaProgressionManager.Instance == null) return;

        if (MetaProgressionManager.Instance.TryUnlockCharacterWithEclats(_currentIndex))
        {
            MetaProgressionManager.Instance.SetSelectedCharacter(_currentIndex);
            if (SkillTreeUI.Instance != null)
                SkillTreeUI.Instance.RefreshAllNodes();
            // MODIFIÉ (2026-12-26, refonte « achat satisfaisant ») - une lumière part du bouton et file vers le portrait ;
            // le personnage se dé-grise au moment où elle le touche (éclat, rayons aux couleurs du héros).
            int index = _currentIndex;
            Color accent = _characters[index].auraColor;
            RectTransform from = _unlockWithEclatsButton != null ? (RectTransform)_unlockWithEclatsButton.transform : null;
            PurchaseRewardFX.Play(from, _characterRect, accent, true, () =>
            {
                if (this == null) return;
                if (_currentIndex == index) ApplyCharacterContent(); // rafraîchit portrait dé-grisé + boutons
            });
        }
        else
        {
            ApplySelectButtonState(); // Éclats insuffisants : juste re-refléter l'état
        }
    }

    // DEBUG - à retirer avant release. Simule un premier lancement : seul Aether
    // débloqué, retour sur Aether, panneau rafraîchi.
    public void OnDebugResetUnlocksClicked()
    {
        if (MetaProgressionManager.Instance == null) return;

        MetaProgressionManager.Instance.DebugResetCharacterUnlocks();
        _currentIndex = 0;
        ApplyCharacter(instant: true);
        RefreshArrows();

        if (SkillTreeUI.Instance != null)
            SkillTreeUI.Instance.RefreshAllNodes();
    }

    // MODIFIÉ (2026-12-24) - déblocage par ennemis vaincus en Classique (voir MetaProgressionManager.AddUnlockKills).
    private static string GetUnlockConditionText(int index)
    {
        if (index < 1 || index > 2) return "";
        return Loc.F("Vaincre {0} ennemis avec {1} en mode Classique",
            Loc.Int(MetaProgressionManager.UnlockKillsTarget(index)),
            MetaProgressionManager.GetCharacterDisplayName(MetaProgressionManager.UnlockKillsHero(index)));
    }

    // AJOUTÉ (2026-12-24) - sous la condition : barre de progression (couleur du héros, compteur au centre) qui se remplit en
    // douceur à chaque affichage de la fiche ; à droite du titre « Déblocage » : le plafond par partie.
    private UnlockProgressBar _unlockBar;
    private TextMeshProUGUI _unlockCapText;
    private const float UnlockBarY = -90f, UnlockBarHeight = 26f;

    private void ShowUnlockProgress(int index)
    {
        if (_unlockConditionText == null || MetaProgressionManager.Instance == null) return;
        RectTransform group = _unlockConditionText.rectTransform.parent as RectTransform;
        RectTransform cond = _unlockConditionText.rectTransform;
        if (_unlockBar == null)
        {
            // la condition tient sur 2 lignes au plus, la barre se pose dessous
            cond.sizeDelta = new Vector2(cond.sizeDelta.x, 56f);
            _unlockConditionText.fontSize = 22f;
            _unlockConditionText.enableAutoSizing = true;
            _unlockConditionText.fontSizeMin = 15f;
            _unlockConditionText.fontSizeMax = 22f;

            _unlockBar = UnlockProgressBar.Create(group, new Vector2(cond.sizeDelta.x, UnlockBarHeight), withCount: true, countSize: 18f);
            RectTransform br = (RectTransform)_unlockBar.transform;
            br.anchorMin = br.anchorMax = new Vector2(0f, 1f);
            br.pivot = new Vector2(0f, 1f);
            br.anchoredPosition = new Vector2(cond.anchoredPosition.x, UnlockBarY);

            Transform title = group.Find("UnlockTitle");
            var go = new GameObject("UnlockCapText", typeof(RectTransform), typeof(TextMeshProUGUI));
            _unlockCapText = go.GetComponent<TextMeshProUGUI>();
            RectTransform cr = _unlockCapText.rectTransform;
            cr.SetParent(group, false);
            cr.anchorMin = cr.anchorMax = new Vector2(0f, 1f);
            cr.pivot = new Vector2(1f, 1f);
            cr.sizeDelta = new Vector2(cond.sizeDelta.x * 0.6f, 26f);
            cr.anchoredPosition = new Vector2(cond.anchoredPosition.x + cond.sizeDelta.x, title != null ? ((RectTransform)title).anchoredPosition.y : 0f);
            _unlockCapText.font = GameFonts.Body;
            _unlockCapText.fontSize = 18f;
            _unlockCapText.enableAutoSizing = true;
            _unlockCapText.fontSizeMin = 12f;
            _unlockCapText.fontSizeMax = 18f;
            _unlockCapText.alignment = TextAlignmentOptions.BottomRight;
            _unlockCapText.color = new Color(0.78f, 0.74f, 0.86f, 0.9f);
            _unlockCapText.raycastTarget = false;
            _unlockCapText.textWrappingMode = TextWrappingModes.NoWrap;
        }
        _unlockBar.gameObject.SetActive(true);
        _unlockCapText.gameObject.SetActive(true);
        _unlockBar.SetAccent(_characters[index].infoAccent);
        int goal = MetaProgressionManager.UnlockKillsTarget(index);
        int have = MetaProgressionManager.Instance.GetUnlockKills(index);
        _unlockBar.AnimateTo(0, have, goal, 0.9f, 0.15f);
        _unlockCapText.text = Loc.F("{0} max par partie", Loc.Int(MetaProgressionManager.UnlockKillsPerRun(index)));
    }

    private void HideUnlockProgress()
    {
        if (_unlockBar != null) _unlockBar.gameObject.SetActive(false);
        if (_unlockCapText != null) _unlockCapText.gameObject.SetActive(false);
    }

    // AJOUTE (2026-09-19) - retour utilisateur : aucune lueur/ambiance magique sur un
    // personnage verrouillé (cadenas + chaînes + portrait grisé ; des lueurs vives
    // par-dessus contredisent l'état "inaccessible"). Désactive tout le rig : halos du
    // cristal et de l'aura, étincelles, ambiance procédurale (dont sa brume derrière le
    // portrait, qui suit via CharacterAmbientFX.OnDisable/OnEnable).
    private void SetGlowsActive(bool active)
    {
        if (_crystalGlow != null) _crystalGlow.gameObject.SetActive(active);
        if (_auraGlow != null) _auraGlow.gameObject.SetActive(active);

        if (_sparkles != null)
            foreach (ProceduralGlowUI sparkle in _sparkles)
                if (sparkle != null) sparkle.gameObject.SetActive(active);

        if (_ambientFX != null) _ambientFX.gameObject.SetActive(active);
    }

    // Texte du bouton « Sélectionné » (bouton désactivé) : gris neutre foncé, lisible sur le parchemin assombri.
    public static readonly Color SelectedLabelColor = new Color32(0x1E, 0x1E, 0x1E, 0xFF);
    // MODIFIÉ (2026-12-24, retours utilisateur sur la lisibilité) - rendu commun des boutons parchemin : voir ParchmentLabel.
    private static void StyleParchmentButton(Button button) => ParchmentLabel.PrepareButton(button);
    private static void SetParchmentLabel(TextMeshProUGUI label, bool active) => ParchmentLabel.Apply(label, active);

    // Reflète l'état du personnage courant : verrouillé (portrait grisé, condition
    // + bouton Éclats) ou débloqué (bouton Sélectionner).

    private void ApplySelectButtonState()
    {
        if (MetaProgressionManager.Instance == null) return;

        bool unlocked = MetaProgressionManager.Instance.IsCharacterUnlocked(_currentIndex);

        SetGlowsActive(unlocked);
        if (_nameLight != null) _nameLight.SetLit(unlocked);
        if (_infoPanel != null) _infoPanel.SetLocked(!unlocked);

        // Verrouillé : portrait désaturé et légèrement assombri mais NET (un alpha bas donnait
        // un fantôme délavé) ; débloqué : matériau et couleur d'origine.
        if (_characterImage != null)
        {
            _characterImage.material = unlocked ? null : _lockedPortraitMaterial;
            _characterImage.color = unlocked ? Color.white : new Color(0.86f, 0.86f, 0.92f, _lockedPortraitAlpha);
        }

        if (!unlocked && _lockStyle != null)
            _lockStyle.Apply(_characters[_currentIndex].infoAccent);

        if (_lockedOverlay != null)
            _lockedOverlay.SetActive(!unlocked);

        if (!unlocked)
        {
            if (_unlockConditionText != null)
            {
                _unlockConditionText.gameObject.SetActive(true);
                _unlockConditionText.text = GetUnlockConditionText(_currentIndex);
            }
            ShowUnlockProgress(_currentIndex);

            _selectButton.gameObject.SetActive(false);

            if (_unlockWithEclatsButton != null)
            {
                // MODIFIÉ (2026-12-24, demandes utilisateur) - prix qui baisse avec la progression (MetaProgressionManager),
                // Lyra seulement après Kael, « Obtenir » au lieu de « Débloquer » (le mot revenait partout sur la fiche),
                // texte foncé comme sur tous les autres boutons parchemin du jeu.
                MetaProgressionManager meta = MetaProgressionManager.Instance;
                int cost = meta.GetCharacterUnlockEclatsCost(_currentIndex);
                bool orderOk = meta.CanBuyCharacterWithEclats(_currentIndex);
                bool canAfford = orderOk && meta.TotalEclats >= cost;

                _unlockWithEclatsButton.gameObject.SetActive(true);
                _unlockWithEclatsButton.interactable = canAfford;

                if (_unlockWithEclatsButtonText != null)
                {
                    _unlockWithEclatsButtonText.text = orderOk
                        ? Loc.F("Obtenir — {0} Éclats", Loc.Int(cost))
                        : Loc.F("Obtenez d'abord {0}", MetaProgressionManager.GetCharacterDisplayName(_currentIndex - 1));
                    SetParchmentLabel(_unlockWithEclatsButtonText, canAfford);
                }
            }
            return;
        }

        // --- Personnage débloqué ---
        if (_unlockConditionText != null) _unlockConditionText.gameObject.SetActive(false);
        HideUnlockProgress();
        if (_unlockWithEclatsButton != null) _unlockWithEclatsButton.gameObject.SetActive(false);
        _selectButton.gameObject.SetActive(true);

        int savedIndex = MetaProgressionManager.Instance.GetSelectedCharacterIndex();
        bool isSelected = savedIndex == _currentIndex && !Tutorial.NoHeroYet;   // didacticiel : tant que le héros n'est pas choisi, rien n'est « Sélectionné »

        _selectButton.interactable = !isSelected;

        // Un bouton grisé qui dit toujours "Sélectionner" se lit comme désactivé sans raison :
        // le perso déjà choisi l'annonce explicitement.
        if (_selectButtonText != null)
            _selectButtonText.text = isSelected ? Loc.T("Sélectionné") : Loc.T("Sélectionner");

        // MODIFIÉ (2026-10-25, audit de lisibilité) - gris neutre foncé #1E1E1E au lieu de (0.5,0.5,0.5) : le gris moyen
        // se fondait dans le parchemin assombri du bouton désactivé (1,1:1), le foncé reste neutre et se lit (3,8:1).
        if (_selectButtonText != null)
            SetParchmentLabel(_selectButtonText, !isSelected);   // voir ParchmentLabel (2026-12-24)
    }
}