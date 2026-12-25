using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Médaillon d'une compétence dans l'arbre.
//
// REFONTE (2026-09-19) - l'ancien nœud n'avait que deux états visuels (icône assombrie à 45 %
// ou pleine), des pastilles "plates" sur un fond noir et aucune information de progression
// hors des pastilles. Le joueur devait cliquer sur chaque nœud pour savoir où il en était.
// Désormais, sans rien cliquer, un nœud dit :
//  - QUOI : le nom sous le médaillon ;
//  - OÙ J'EN SUIS : pastilles remplies (3 paliers) ou cartouche (talent unique) ;
//  - CE QUE JE PEUX FAIRE : halo doré qui respire = "achetable maintenant" ; halo de la
//    couleur du personnage = en cours ; halo doré fixe + pastilles dorées = maîtrisé ;
//  - CE QUI EST FERMÉ : icône désaturée + cadenas = prérequis manquant (les liaisons
//    entre nœuds, voir SkillTreeLinks, disent lequel).
// Un nœud d'un personnage non sélectionné est un cran plus terne : on peut le consulter,
// mais on ne peut acheter que pour le personnage actif.
//
// Toute la hiérarchie est dans la scène ; ce composant ne fait que la colorer/l'animer.
public class SkillNode : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public enum State { Locked, Available, InProgress, Maxed }

    [Header("Identité")]
    [SerializeField] private string _nodeId;
    [SerializeField] private bool _isUnique;

    [Header("Visuels")]
    [SerializeField] private Image _glow;          // halo additif derrière le médaillon
    [SerializeField] private Image _ringImage;     // cadre orné (Cadre / Cadre Vert / Cadre Bleu)
    [SerializeField] private Image _discImage;     // fond du médaillon
    [SerializeField] private Image _iconImage;
    [SerializeField] private GameObject _lockBadge;
    [SerializeField] private TextMeshProUGUI _nameLabel;
    [SerializeField] private RectTransform _plate;      // cartouche sombre : nom + pastilles (couvre les liaisons qui passent dessous)
    [SerializeField] private Image _plateBorder;
    [SerializeField] private Image _dot1;
    [SerializeField] private Image _dot2;
    [SerializeField] private Image _dot3;
    [SerializeField] private CanvasGroup _group;

    [Header("Matériau de désaturation (Aether/UI/Desaturate)")]
    [SerializeField] private Material _desaturateMaterial;

    [Header("Taille")]
    [Tooltip("Échelle de base du médaillon entier (cadre, nom, pastilles). Les nœuds d'origine étaient jugés trop petits.")]
    [SerializeField] private float _baseScale = 1.5f;

    [Header("Référence")]
    [SerializeField] private SkillTreeUI _skillTreeUI;

    public string NodeId => _nodeId;
    public RectTransform Rect => _rectTransform != null ? _rectTransform : (RectTransform)transform;
    public Sprite IconSprite => _iconImage != null ? _iconImage.sprite : null;
    public State CurrentState { get; private set; } = State.Locked;
    public bool IsBuyableNow { get; private set; }
    public SkillTreeData.CharacterBranch Branch { get; private set; }

    private RectTransform _rectTransform;
    private Button _button;
    private Material _iconMaterial;
    private bool _iconGrey;
    private CanvasRenderer _glowRenderer;

    private Color _accent = Color.white;
    private bool _activeBranch = true;
    private bool _hovered, _selected, _dimmed;
    private float _hover, _dim, _phase;
    private CanvasGroup _plateGroup;
    private float _plateT;                 // 0 = cartouche caché, 1 = affiché (survol / sélection)
    private float _popStart = -10f;
    private float _appearTime;
    private SkillTreeBackground _background;
    private float _haloFactor = 1f, _blurFactor = 1f;
    private Vector3 _haloPos = Vector3.positiveInfinity;   // position pour laquelle _haloFactor a été calculé

    private void Awake()
    {
        _background = GetComponentInParent<SkillTreeBackground>(true);
        _rectTransform = GetComponent<RectTransform>();
        _button = GetComponent<Button>();
        _phase = Random.Range(0f, 6.28f);

        // Le cartouche (nom + pastilles) n'apparaît qu'au survol ou quand le nœud est sélectionné :
        // 15 cartouches affichés en permanence mangeaient la place des liaisons. Caché, il ne capte
        // plus les clics (blocksRaycasts) : seul le disque du médaillon reste cliquable.
        if (_plate != null)
        {
            _plateGroup = _plate.GetComponent<CanvasGroup>();
            if (_plateGroup == null) _plateGroup = _plate.gameObject.AddComponent<CanvasGroup>();
            _plateGroup.alpha = 0f;
            _plateGroup.blocksRaycasts = false;
            _plateGroup.interactable = false;
        }

        // Zone cliquable : l'Image racine est transparente (alpha 0). Par défaut le CanvasRenderer
        // ne dessine pas (donc ne "raycaste" pas) un maillage transparent : sans ceci, plus aucun
        // clic ne touche le nœud. On la garde invisible mais cliquable.
        Image hit = GetComponent<Image>();
        if (hit != null)
        {
            hit.raycastTarget = true;
            hit.canvasRenderer.cullTransparentMesh = false;
        }

        if (_glow != null)
        {
            // sprite généré en code (TreeSprites) ; en scène l'image est transparente (pas de carré blanc dans l'éditeur)
            _glow.sprite = TreeSprites.Ring;
            _glow.color = Color.white;
            _glow.raycastTarget = false;
            _glowRenderer = _glow.GetComponent<CanvasRenderer>();
            _glowRenderer.SetColor(new Color(1, 1, 1, 0));
        }
        if (_iconImage != null && _desaturateMaterial != null)
        {
            // Matériau "gris" créé UNE fois, saturation fixée AVANT toute affectation, jamais modifié
            // ensuite : sous un Mask, Unity fabrique une copie "stencil" du matériau au premier rendu et
            // ne la met PAS à jour quand on change une propriété du matériau d'origine (le nœud restait
            // gris après achat du palier précédent). On change donc de matériau, pas de propriété.
            _iconMaterial = new Material(_desaturateMaterial);
            _iconMaterial.SetFloat("_Saturation", 0f);
        }

        if (_button == null) { Debug.LogError($"[SkillNode] Pas de Button sur {_nodeId} !"); return; }
        if (_skillTreeUI == null) { Debug.LogError($"[SkillNode] SkillTreeUI non assigné sur {_nodeId} !"); return; }

        _button.onClick.RemoveAllListeners();
        _button.onClick.AddListener(HandleClick);
        _skillTreeUI.RegisterNode(this);

        SkillTreeData.NodeData data = SkillTreeData.Get(_nodeId);
        if (data != null)
        {
            Branch = data.branch;
            _accent = SkillTreeStyle.Accent(data.branch);
            if (_nameLabel != null) _nameLabel.text = Loc.T(data.displayName);
        }
    }

    // Le cartouche épouse la longueur du nom. En Start (pas Awake) : TextMeshPro n'a pas encore
    // initialisé le texte des enfants quand Awake du parent s'exécute.
    private void Start()
    {
        if (_plate == null || _nameLabel == null) return;
        if (_nameLabel.enableAutoSizing) _nameLabel.fontSizeMin = Mathf.Min(_nameLabel.fontSizeMin, 7f);   // noms longs (japonais...) : le nom rétrécit dans le cartouche
        float w = _nameLabel.GetPreferredValues(_nameLabel.text).x + 24f;
        _plate.sizeDelta = new Vector2(Mathf.Max(_isUnique ? 72f : 80f, w), _plate.sizeDelta.y);
    }

    private void OnDestroy()
    {
        if (_skillTreeUI != null) _skillTreeUI.UnregisterNode(this);
        if (_iconMaterial != null) Destroy(_iconMaterial);
    }

    private void OnEnable()
    {
        ApplyName();
        _appearTime = Time.unscaledTime;
        _haloPos = Vector3.positiveInfinity;   // l'image de fond a pu changer avec la difficulté
        _hovered = false;
        _hover = 0f;
        _plateT = 0f;
        RefreshVisual();
    }

    // AJOUTÉ (2026-10-14) - nom réécrit à chaque affichage (langue changée entre-temps dans les Paramètres), cartouche
    // réajusté à sa nouvelle longueur.
    private void ApplyName()
    {
        SkillTreeData.NodeData data = SkillTreeData.Get(_nodeId);
        if (data == null || _nameLabel == null) return;
        string name = Loc.T(data.displayName);
        if (_nameLabel.text == name) return;
        _nameLabel.text = name;
        if (_plate != null)
        {
            float w = _nameLabel.GetPreferredValues(name).x + 24f;
            _plate.sizeDelta = new Vector2(Mathf.Max(_isUnique ? 72f : 80f, w), _plate.sizeDelta.y);
        }
    }

    private void HandleClick()
    {
        if (_skillTreeUI != null) _skillTreeUI.OnNodeClicked(_nodeId, _rectTransform);
    }

    public void OnPointerEnter(PointerEventData e) => _hovered = true;
    public void OnPointerExit(PointerEventData e) => _hovered = false;

    // --- API appelée par SkillTreeUI ------------------------------------

    public void SetSelected(bool selected) => _selected = selected;
    public void SetDimmed(bool dimmed) => _dimmed = dimmed;
    // MODIFIÉ (2026-12-26, refonte « achat satisfaisant ») - pop plus franc (montée rapide puis retombée douce, sans oscillation),
    // joué quand la lumière partie du bouton touche le médaillon (PurchaseRewardFX). PopSoft : nœud qui vient d'être débloqué.
    private float _popStrength = 1f;
    public void Pop() { _popStart = Time.unscaledTime; _popStrength = 1f; }
    public void PopSoft(float delay) { _popStart = Time.unscaledTime + delay; _popStrength = 0.45f; }

    public void RefreshVisual()
    {
        MetaProgressionManager meta = MetaProgressionManager.Instance;
        SkillTreeData.NodeData data = SkillTreeData.Get(_nodeId);
        if (meta == null || data == null || _button == null) return;

        int max = SkillTreeStyle.MaxLevel(data);
        int level = SkillTreeStyle.CurrentLevel(_nodeId);
        bool unlockable = meta.IsNodeUnlockable(_nodeId);

        _activeBranch = data.branch == meta.GetActiveBranch();
        // MODIFIÉ (2026-11-11, retour utilisateur : "mettre un cadenas sur les 2 premiers nœuds des personnages pas encore
        // débloqués") - personnage verrouillé : ses nœuds non achetés sont verrouillés eux aussi (gris + cadenas), même ceux
        // qui n'ont aucun prérequis.
        bool characterLocked = !SkillTreeStyle.IsCharacterUnlocked(data.branch);
        CurrentState = level >= max ? State.Maxed
                     : level > 0 ? State.InProgress
                     : unlockable && !characterLocked ? State.Available
                     : State.Locked;

        int cost = meta.GetNodeCost(_nodeId);
        IsBuyableNow = _activeBranch && unlockable && cost > 0 && meta.Data.totalGold >= cost;

        ApplyColors(level, max);
        _button.interactable = true;
    }

    private void ApplyColors(int level, int max)
    {
        bool locked = CurrentState == State.Locked;
        bool maxed = CurrentState == State.Maxed;
        // Un nœud n'est gris que s'il est VERROUILLÉ (prérequis manquant). Le personnage sélectionné
        // ne change que ce qu'on peut ACHETER (halo, fiche) : un nœud d'un autre personnage garde ses
        // couleurs, et ce qui est acquis reste en couleur quel que soit le personnage.
        if (_iconImage != null)
        {
            if (_iconMaterial != null && _iconGrey != locked)
            {
                _iconImage.material = locked ? _iconMaterial : null;
                _iconGrey = locked;
            }
            float b = locked ? 0.66f : 1f;
            _iconImage.color = new Color(b, b, b * (locked ? 1.1f : 1f), locked ? 0.92f : 1f);
        }

        if (_ringImage != null)
        {
            float r = locked ? 0.5f : 1f;
            _ringImage.color = new Color(r, r, r * (locked ? 1.1f : 1f), 1f);
        }

        if (_discImage != null)
        {
            Color d = SkillTreeStyle.Disc;
            d.a = locked ? 0.9f : 0.94f;
            _discImage.color = d;
        }

        if (_lockBadge != null) _lockBadge.SetActive(locked);

        if (_nameLabel != null)
        {
            _nameLabel.color = locked ? new Color(0.78f, 0.76f, 0.85f, 0.92f) : Color.white;
        }

        // CORRIGÉ (2026-10-18, retour utilisateur : "dans l'arbre de compétence ... quand on a mis tout au max,
        // tout est doré, les dots, les halos, les bandes") - les pastilles gardent la couleur du personnage même
        // maîtrisées ; l'or reste réservé au halo (UpdateGlow, state Maxed), seul signal de maîtrise du nœud.
        Color fill = _accent;
        if (_isUnique)
        {
            if (_dot2 != null) _dot2.gameObject.SetActive(false);
            if (_dot3 != null) _dot3.gameObject.SetActive(false);
            SetPip(_dot1, level >= 1, fill);
        }
        else
        {
            if (_dot2 != null) _dot2.gameObject.SetActive(true);
            if (_dot3 != null) _dot3.gameObject.SetActive(true);
            SetPip(_dot1, level >= 1, fill);
            SetPip(_dot2, level >= 2, fill);
            SetPip(_dot3, level >= 3, fill);
        }
        // liseré du cartouche : éteint (verrouillé) / couleur du perso (acquis, y compris maîtrisé)
        if (_plateBorder != null)
        {
            Color b = locked ? SkillTreeStyle.EmptyRing : _accent;
            b.a = locked ? 0.9f : 0.85f;
            _plateBorder.color = b;
        }
    }

    private static void SetPip(Image pip, bool on, Color fill)
    {
        if (pip == null) return;
        pip.color = on ? fill : SkillTreeStyle.EmptyPip;
    }

    // --- animation --------------------------------------------------------

    private void Update()
    {
        float t = Time.unscaledTime;
        float dt = Time.unscaledDeltaTime;

        _hover = Mathf.MoveTowards(_hover, (_hovered || _selected) ? 1f : 0f, dt * 7f);
        _dim = Mathf.MoveTowards(_dim, _dimmed ? 1f : 0f, dt * 6f);

        // pop d'achat : petit rebond du médaillon + flash du halo
        float pop = 0f, flash = 0f;
        float pt = t - _popStart;
        if (pt >= 0f && pt < 0.75f)
        {
            float rise = Mathf.Clamp01(pt / 0.09f);
            float fall = Mathf.Clamp01((pt - 0.09f) / 0.66f);
            float shape = pt < 0.09f ? rise * (2f - rise) : 1f - fall * fall * (3f - 2f * fall);
            pop = 0.24f * _popStrength * shape;
            flash = (1f - Mathf.Clamp01(pt / 0.75f)) * _popStrength;
        }

        // apparition à l'ouverture de l'onglet : le médaillon "se pose" avec un léger décalage par nœud
        float appear = Mathf.SmoothStep(0f, 1f, (t - _appearTime - (_phase * 0.03f)) / 0.35f);

        float s = _baseScale * (0.94f + 0.06f * appear) * (1f + 0.06f * _hover + pop);
        transform.localScale = new Vector3(s, s, 1f);

        if (_group != null) _group.alpha = appear * Mathf.Lerp(1f, 0.38f, _dim * (_selected ? 0f : 1f));

        UpdateGlow(t, flash);
        UpdatePlate(dt);
    }

    private void UpdatePlate(float dt)
    {
        if (_plateGroup == null) return;
        _plateT = Mathf.MoveTowards(_plateT, (_hovered || _selected) ? 1f : 0f, dt * 9f);
        float e = _plateT * _plateT * (3f - 2f * _plateT);
        _plateGroup.alpha = e;
        _plateGroup.blocksRaycasts = _plateT > 0.5f;
        _plate.localScale = Vector3.one * (0.88f + 0.12f * e);   // légère "sortie" du cartouche
    }

    private void UpdateGlow(float t, float flash)
    {
        if (_glowRenderer == null) return;

        float a; Color c;
        switch (CurrentState)
        {
            case State.Maxed:
                c = SkillTreeStyle.Gold;
                // MODIFIÉ (2026-11-08) - 0,55 -> 0,32 : sur les nouveaux fonds sombres, un nœud maîtrisé formait un gros disque moutarde
                // 2026-11-29 - la large lueur reste en fond, très discrète : sur la roche sombre elle paraissait bien plus
                // forte qu'ailleurs (« Cadence »). La maîtrise se lit au liseré doré serré (UpdateMaxedRing).
                a = 0.14f + 0.03f * Mathf.Sin(t * 0.9f + _phase);
                break;
            case State.InProgress:
                // MODIFIÉ (2026-12-22) - achetable : plus de grande lueur (repère des nœuds achetables à refaire, 2026-12-23)
                c = _accent;
                // MODIFIÉ (2026-11-08) - plus de décalage par nœud sur le doré : "celui en bas à gauche parait plus lumineux par rapport
                // aux autres" alors que tous étaient achetables. Tous les nœuds achetables pulsent ensemble.
                // MODIFIÉ (2026-12-05, retour utilisateur : « pourquoi le nœud Cadence d'Aether est en surbrillance alors que c'est
                // Kael qui est sélectionné » -> « atténue le halo pour les autres personnages ») - halo « en cours » d'un
                // personnage non sélectionné : ~3 fois plus discret, sans pulsation.
                a = IsBuyableNow ? 0f
                  : _activeBranch ? 0.48f + 0.10f * Mathf.Sin(t * 0.9f + _phase)
                  : 0.15f;
                break;
            case State.Available:
                c = _accent;
                a = IsBuyableNow ? 0f : (_activeBranch ? 0.22f : 0f);
                break;
            default:
                c = _accent;
                a = 0f;
                break;
        }


        // le même halo paraît plus gros sur un décor très sombre : intensité compensée selon ce qu'il y a derrière ce nœud
        if (_background != null && a > 0f)
        {
            Vector3 pos = transform.position;
            if (pos != _haloPos) { _haloPos = pos; _haloFactor = _background.HaloFactor(pos); _blurFactor = _background.MaxedBlurFactor(pos); }
            a *= CurrentState == State.Maxed ? MaxedStrength : _haloFactor;
        }

        // survol/sélection : le halo s'ouvre et se réchauffe
        c = Color.Lerp(c, Color.Lerp(c, Color.white, 0.4f), _hover);
        a += 0.30f * _hover + 0.9f * flash;

        float size = 172f * (1f + 0.12f * _hover + 0.6f * flash);
        _glow.rectTransform.sizeDelta = new Vector2(size, size);
        _glowRenderer.SetColor(new Color(c.r, c.g, c.b, Mathf.Clamp01(a)));
        UpdateMaxedRing(t);
        UpdateBuyableSheen(t);
    }

    // AJOUTÉ (2026-12-23) - repère des nœuds achetables (après 2 essais retirés : lucioles, puis rayons + éclats « hors DA ») :
    // le cadre du médaillon devient doré et respire doucement, et de temps en temps un reflet de lumière en fait le tour,
    // comme sur du métal poli, avec un éclat doux sur sa tête. Seul un léger halo déborde du cadre : le décor derrière ne
    // change presque rien. Chaque nœud a ses propres moments (respiration, premier passage, intervalle, angle de départ
    // tirés au hasard) : deux nœuds ne brillent jamais ensemble.
    // MODIFIÉ (2026-12-23, « c'est mieux, mais un peu trop discret ») - cadre doré permanent ajouté, reflet plus large
    // avec halo et plus longue traînée, plus fréquent, éclat plus grand.
    // MODIFIÉ (2026-12-23, « trop proche du nœud maxé » puis « mélange de la couleur de la branche et un peu de lueur dorée,
    // que ça tourne en permanence, plus lent et plus graphique ») - cadre allumé couleur de la branche + 30 % d'or, qui
    // respire ; deux reflets opposés tournent EN PERMANENCE (longue traînée dorée, tête blanche nette, petit éclat).
    // Vitesse (±), angle de départ et respiration tirés au hasard par nœud : jamais deux nœuds synchrones.
    private const float SheenPad = 8f;
    private const int SheenCount = 2;
    private Image _frameGlow;
    private Image[] _sheenTail, _sheenHead, _sheenGlint;
    private float _sheenSpeed, _sheenFrom, _frameBreath;

    private Image NewFrameLayer(string name, Sprite sprite)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        var rt = (RectTransform)go.transform;
        rt.SetParent(_ringImage.transform, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = -Vector2.one * SheenPad;
        rt.offsetMax = Vector2.one * SheenPad;
        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.raycastTarget = false;
        return img;
    }

    private void UpdateBuyableSheen(float t)
    {
        bool buyable = IsBuyableNow && (CurrentState == State.Available || CurrentState == State.InProgress);
        if (_frameGlow == null)
        {
            if (!buyable || _ringImage == null) return;
            _frameGlow = NewFrameLayer("BuyableFrame", TreeSprites.CadreGlow);
            _sheenTail = new Image[SheenCount]; _sheenHead = new Image[SheenCount]; _sheenGlint = new Image[SheenCount];
            for (int i = 0; i < SheenCount; i++) _sheenTail[i] = NewFrameLayer("BuyableSheenTail", TreeSprites.SheenTail);
            for (int i = 0; i < SheenCount; i++) _sheenHead[i] = NewFrameLayer("BuyableSheen", TreeSprites.SheenArc);
            for (int i = 0; i < SheenCount; i++)
            {
                var g = new GameObject("BuyableSheenGlint", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                g.transform.SetParent(_ringImage.transform, false);
                _sheenGlint[i] = g.GetComponent<Image>();
                _sheenGlint[i].sprite = TreeSprites.Glow;
                _sheenGlint[i].raycastTarget = false;
            }
            _sheenSpeed = Random.Range(38f, 52f);                  // degrés / s : un tour en 7 à 9,5 s
            _sheenFrom = Random.Range(0f, 360f);
            _frameBreath = Random.Range(1.5f, 2.2f);
        }
        _frameGlow.enabled = buyable;
        for (int i = 0; i < SheenCount; i++) _sheenTail[i].enabled = _sheenHead[i].enabled = _sheenGlint[i].enabled = buyable;
        if (!buyable) return;

        float breath = Mathf.Sin(t * _frameBreath + _phase);
        Color lit = Color.Lerp(Color.Lerp(_accent, SkillTreeStyle.Gold, 0.30f), Color.white, 0.10f);
        _frameGlow.color = new Color(lit.r, lit.g, lit.b, 0.72f + 0.16f * breath + 0.10f * _hover);

        Color gold = Color.Lerp(SkillTreeStyle.Gold, Color.white, 0.15f);
        Color head = Color.Lerp(Color.white, SkillTreeStyle.Gold, 0.10f);
        float half = _ringImage.rectTransform.rect.width * 0.5f * 0.96f;   // milieu de la bande du cadre
        float baseAngle = _sheenFrom + t * _sheenSpeed;
        for (int i = 0; i < SheenCount; i++)
        {
            float angle = baseAngle + i * (360f / SheenCount);
            var rot = new Vector3(0f, 0f, angle);
            _sheenTail[i].rectTransform.localEulerAngles = rot;
            _sheenHead[i].rectTransform.localEulerAngles = rot;
            _sheenTail[i].color = new Color(gold.r, gold.g, gold.b, 0.85f);
            _sheenHead[i].color = new Color(head.r, head.g, head.b, 1f);
            float rad = angle * Mathf.Deg2Rad;
            RectTransform grt = _sheenGlint[i].rectTransform;
            grt.anchoredPosition = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * half;
            grt.sizeDelta = Vector2.one * (24f + 4f * _hover);
            _sheenGlint[i].color = new Color(head.r, head.g, head.b, 0.70f + 0.10f * breath);
        }
    }

    // AJOUTÉ (2026-11-29, retour utilisateur : « rajouter un petit halo si un nœud est maxé ») - liseré doré lumineux qui
    // épouse le médaillon : même intensité devant tous les décors.
    private const float MaxedRingSize = 124f;
    private Image _maxedRing;

    // Un halo permanent doit paraître égal partout : devant un décor sombre, la même opacité ressort bien plus. Mesuré en
    // luminosité perçue autour des nœuds (2026-11-29) : +40 sur « Cadence » contre +21 sur fond orange. La compensation
    // générale du décor (0,75 à 1) est trop faible ici : elle est élevée à la puissance 6 (0,18 à 1).
    // MODIFIÉ (2026-12-09, retour utilisateur : « certains nœuds brillent moins que d'autres alors qu'ils sont achetés
    // comme les autres ») - la puissance 6 éteignait presque le liseré des nœuds du bas (0,2 contre 1). Compensation douce
    // (0,75 à 1) pour la lueur large seulement ; le liseré doré, lui, est identique partout (RingStrength).
    // MODIFIÉ (2026-12-21) - trait et partie floue séparés : le trait reste identique partout, le flou suit le décor (MaxedBlurFactor).
    private float MaxedStrength => _background != null ? _blurFactor : 1f;
    private Image _maxedTail;
    private const float RingStrength = 1f;

    private void UpdateMaxedRing(float t)
    {
        bool maxed = CurrentState == State.Maxed;
        if (_maxedRing == null)
        {
            if (!maxed) return;
            var go = new GameObject("MaxedRing", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            var rt = (RectTransform)go.transform;
            RectTransform source = _glow.rectTransform;
            rt.SetParent(source.parent, false);
            rt.anchorMin = source.anchorMin;
            rt.anchorMax = source.anchorMax;
            rt.pivot = source.pivot;
            rt.anchoredPosition = source.anchoredPosition;
            rt.sizeDelta = Vector2.one * MaxedRingSize;
            rt.SetSiblingIndex(source.GetSiblingIndex() + 1);   // devant la lueur large, derrière le médaillon
            _maxedRing = go.GetComponent<Image>();
            _maxedRing.sprite = TreeSprites.TightHalo;
            _maxedRing.raycastTarget = false;

            var tail = new GameObject("MaxedTail", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            var tr = (RectTransform)tail.transform;
            tr.SetParent(rt, false);
            tr.anchorMin = Vector2.zero;
            tr.anchorMax = Vector2.one;
            tr.offsetMin = tr.offsetMax = Vector2.zero;
            _maxedTail = tail.GetComponent<Image>();
            _maxedTail.sprite = TreeSprites.TightHaloTail;
            _maxedTail.raycastTarget = false;
        }
        _maxedRing.enabled = maxed;
        _maxedTail.enabled = maxed;
        if (!maxed) return;
        Color gold = Color.Lerp(SkillTreeStyle.Gold, Color.white, 0.15f);
        gold.a = (0.68f + 0.06f * Mathf.Sin(t * 1.4f + _phase)) * RingStrength;
        _maxedRing.color = gold;
        gold.a *= MaxedStrength;
        _maxedTail.color = gold;
    }
}
