using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// MODIFIE (2026-09-20) - REFONTE COMPLÈTE de l'onglet Réputation (l'ancienne version n'avait que 3 cartes brutes,
// des boutons Unity par défaut et une zone « ComingSoon »).
//
// À poser sur ReputationPanel (OnEnable : rafraîchit et rejoue l'entrée à chaque ouverture). Deux parties :
//   HAUT  : 3 bonus permanents de Réputation (Dégâts / Vitesse / Régénération), payés en ÉCLATS
//           (ReputationStatCardUI, une par carte).
//   BAS   : boutique de SKINS par personnage. Skins CLASSIQUES = OR, skins PRESTIGE = ÉCLATS. Les rangées lisent
//           SkinCatalog ; les skins n'étant pas encore fabriqués (Tripo3D), les emplacements libres affichent
//           « BIENTÔT ». Aperçu à gauche (portrait, nom, gamme, description) avec l'action Acheter / Équiper.
//
// Ce composant ne construit que les cartes de skins (copies du modèle) : le reste de la hiérarchie vient de la scène
// (Aether > Rebuild Reputation Page). Les données viennent de MetaProgressionManager (sauvegarde) et SkinCatalog.
public class ReputationUI : MonoBehaviour
{
    [Serializable]
    public class CharTab
    {
        public Button button;
        public Image fill;
        public Image border;
        public TextMeshProUGUI label;
        public Image lockIcon;
    }

    [Serializable]
    public class Preview
    {
        public CanvasGroup group;
        public Image frame;
        public Image glow;
        public RectTransform portrait;
        public Image portraitImage;
        public GameObject lockGroup;
        public TextMeshProUGUI lockText;
        public Image tierChip;
        public TextMeshProUGUI tierText;
        public TextMeshProUGUI nameText;
        public TextMeshProUGUI descText;
        public Button actionButton;
        public Image actionBg;
        public Image actionGlow;
        public TextMeshProUGUI actionLabel;
        public GameObject actionPriceRoot;
        public Image actionPriceIcon;
        public TextMeshProUGUI actionPriceText;
    }

    [Header("Monnaies")]
    [SerializeField] private TextMeshProUGUI _goldText;
    [SerializeField] private TextMeshProUGUI _eclatsText;
    [SerializeField] private RectTransform _goldPill;
    [SerializeField] private RectTransform _eclatsPill;

    [Header("Bonus de Réputation")]
    [SerializeField] private ReputationStatCardUI[] _statCards;

    [Header("Entrée animée (blocs de la page)")]
    [SerializeField] private CanvasGroup[] _introBlocks;

    [Header("Skins : personnage")]
    [SerializeField] private CharTab[] _charTabs;

    [Header("Skins : rangées")]
    [SerializeField] private RectTransform _classicContent;
    [SerializeField] private RectTransform _prestigeContent;
    [SerializeField] private SkinCardUI _cardTemplate;
    [SerializeField] private int _slotsPerRow = 4;

    [Header("Skins : aperçu")]
    [SerializeField] private Preview _preview;

    [Header("Images")]
    [SerializeField] private Sprite _goldIcon;
    [SerializeField] private Sprite _eclatIcon;
    [Tooltip("Portrait d'origine de chaque personnage (Aether, Kael, Lyra), utilisé quand un skin n'a pas d'image d'aperçu.")]
    [SerializeField] private Sprite[] _portraits = new Sprite[3];
    [Tooltip("Matériau désaturant (Aether/UI/Desaturate) : portrait d'un personnage verrouillé.")]
    [SerializeField] private Material _lockedMaterial;

    [Header("Message")]
    [SerializeField] private CanvasGroup _toastGroup;
    [SerializeField] private TextMeshProUGUI _toastText;

    // AJOUTE - bouton reserve au developpement, PAS destine a la version finale.
    [Header("DEBUG UNIQUEMENT - a retirer avant release")]
    [SerializeField] private Button _debugResetButton;

    private int _char;
    private string _selectedSkinId;
    private string _confirmSkinId;
    private float _confirmUntil;
    private float _shownGold, _shownEclats;
    private int _lastGold = -1, _lastEclats = -1;
    // AJOUTÉ (2026-10-18, retour utilisateur, captures à l'appui : "quand on quitte et qu'on revient dans le jeu, ça
    // affiche ça [cartes de Réputation vides/pastilles grises] au lieu de l'affichage classique") - RefreshStatCards()
    // n'était appelé qu'une fois, dans OnEnable() ; si MetaProgressionManager.Instance.Data n'a pas fini de se
    // recharger depuis le disque à cet instant précis (ReputationStatCardUI.Refresh() retourne alors immédiatement
    // sans rien écrire), les cartes restent figées sur leur état par défaut du prefab pour toujours - rien ne les
    // rafraîchissait après coup. L'or/les éclats n'avaient jamais ce problème car Update() les recalcule à CHAQUE
    // frame dès que meta.Data existe (voir plus bas) ; _statCardsSynced applique le même principe de rattrapage aux
    // cartes de stats, qui n'avaient jusqu'ici qu'un seul essai.
    private bool _statCardsSynced;
    private Coroutine _toast, _intro, _fade, _punch;
    private readonly List<SkinCardUI> _cards = new List<SkinCardUI>();
    private readonly Dictionary<CanvasGroup, Vector2> _blockBase = new Dictionary<CanvasGroup, Vector2>();

    // ---- cycle de vie --------------------------------------------------------------------------------------
    private void Awake()
    {
        if (_statCards != null)
            foreach (ReputationStatCardUI c in _statCards) if (c != null) c.BuyClicked += OnBuyStat;

        if (_charTabs != null)
            for (int i = 0; i < _charTabs.Length; i++)
            {
                int index = i;
                if (_charTabs[i].button != null) _charTabs[i].button.onClick.AddListener(() => SelectCharacter(index));
            }

        if (_preview != null && _preview.actionButton != null) _preview.actionButton.onClick.AddListener(OnAction);

        if (_debugResetButton != null)
        {
            // CORRIGÉ (2026-10-18, diagnostic complet - audit §3) - ce bouton restait VISIBLE et CLIQUABLE en
            // version release (contrairement à celui de l'arbre de compétences, déjà caché par Debug.isDebugBuild) :
            // n'importe quel joueur pouvait se donner 20 000 Éclats gratuitement. Voir DevOnly.
            DevOnly.Show(_debugResetButton.gameObject);
            _debugResetButton.onClick.RemoveAllListeners();
            _debugResetButton.onClick.AddListener(OnDebugResetClicked);
        }

        if (_introBlocks != null)
            foreach (CanvasGroup g in _introBlocks) if (g != null) _blockBase[g] = ((RectTransform)g.transform).anchoredPosition;
        if (_toastGroup != null) _toastGroup.alpha = 0f;
        if (_cardTemplate != null) _cardTemplate.gameObject.SetActive(false);
        StyleBackdropNotes();
    }

    // AJOUTÉ (2026-10-25, audit de lisibilité) - sous-titre de la page et notes des rangées (« Achetés avec de l'or »,
    // « Améliorés avec des Éclats »...) sont posés directement sur le décor chargé : en gris-lavande sans contour, ils
    // tombaient à 1,7-2,3:1. Ils passent en lavande clair avec un contour sombre, comme les textes du HUD sur le sol.
    private static readonly string[] BackdropNoteNames = { "Subtitle", "Note", "ClassicNote", "PrestigeNote" };

    private void StyleBackdropNotes()
    {
        foreach (TextMeshProUGUI t in GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            if (System.Array.IndexOf(BackdropNoteNames, t.name) < 0 || t.color != ReputationStyle.Muted) continue;
            t.color = ReputationStyle.Body;
            Material outlined = HudBar.OutlinedMaterial(t.fontSharedMaterial, GameFonts.Outline(t, 0.22f), new Color32(10, 6, 3, 255));
            if (outlined != null) t.fontSharedMaterial = outlined;
        }
    }

    private void OnEnable()
    {
        MetaProgressionManager meta = MetaProgressionManager.Instance;
        _char = meta != null ? meta.GetSelectedCharacterIndex() : 0;
        SkinEntry equipped = meta != null ? meta.GetEquippedSkin(_char) : SkinCatalog.Instance.DefaultFor(_char);
        _selectedSkinId = equipped != null ? equipped.id : null;
        _confirmSkinId = null;
        if (_toastGroup != null) _toastGroup.alpha = 0f;

        if (meta != null && meta.Data != null)
        {
            _shownGold = meta.Data.totalGold;
            _shownEclats = meta.TotalEclats;
        }
        _lastGold = _lastEclats = -1;
        _statCardsSynced = meta != null && meta.Data != null;

        RefreshAll();
        if (_intro != null) StopCoroutine(_intro);
        _intro = StartCoroutine(IntroRoutine());
    }

    private void OnDisable()
    {
        _toast = _intro = _fade = _punch = null;
    }

    private void Update()
    {
        MetaProgressionManager meta = MetaProgressionManager.Instance;
        if (meta != null && meta.Data != null)
        {
            _shownGold = Mathf.MoveTowards(_shownGold, meta.Data.totalGold, Mathf.Max(3f, Mathf.Abs(_shownGold - meta.Data.totalGold) * 6f) * Time.unscaledDeltaTime);
            _shownEclats = Mathf.MoveTowards(_shownEclats, meta.TotalEclats, Mathf.Max(3f, Mathf.Abs(_shownEclats - meta.TotalEclats) * 6f) * Time.unscaledDeltaTime);
            int g = Mathf.RoundToInt(_shownGold), e = Mathf.RoundToInt(_shownEclats);
            // MODIFIÉ (2026-10-18, diagnostic complet - audit §9, séparateur de milliers)
            if (g != _lastGold && _goldText != null) { _goldText.text = Loc.Int(g); _lastGold = g; }
            if (e != _lastEclats && _eclatsText != null) { _eclatsText.text = Loc.Int(e); _lastEclats = e; }
            FitCurrencyPills();

            if (!_statCardsSynced)
            {
                _statCardsSynced = true;
                RefreshStatCards();
            }
        }

        // l'achat de skin demande une seconde confirmation : elle expire au bout de 3 s
        if (_confirmSkinId != null && Time.unscaledTime > _confirmUntil)
        {
            _confirmSkinId = null;
            RefreshPreview();
        }
    }

    // ---- rafraîchissement ------------------------------------------------------------------------------------
    private void RefreshAll()
    {
        RefreshStatCards();
        RefreshTabs();
        RebuildRows();
        RefreshPreview();
    }

    private void RefreshStatCards()
    {
        if (_statCards == null) return;
        foreach (ReputationStatCardUI c in _statCards) if (c != null) c.Refresh();
    }

    private void RefreshTabs()
    {
        if (_charTabs == null) return;
        MetaProgressionManager meta = MetaProgressionManager.Instance;
        for (int i = 0; i < _charTabs.Length; i++)
        {
            CharTab t = _charTabs[i];
            bool sel = i == _char;
            bool locked = meta != null && !meta.IsCharacterUnlocked(i);
            Color accent = ReputationStyle.CharacterAccent(i);
            if (t.fill != null) t.fill.color = sel ? new Color(accent.r * 0.85f, accent.g * 0.85f, accent.b * 0.85f, 1f) : ReputationStyle.Field;
            if (t.border != null) t.border.color = new Color(accent.r, accent.g, accent.b, sel ? 1f : 0.4f);
            if (t.label != null) t.label.color = sel ? Color.white : (locked ? new Color(ReputationStyle.Muted.r, ReputationStyle.Muted.g, ReputationStyle.Muted.b, 0.7f) : ReputationStyle.Muted);
            if (t.lockIcon != null) t.lockIcon.gameObject.SetActive(locked);
        }
    }

    private void RebuildRows()
    {
        if (_cardTemplate == null) return;
        foreach (SkinCardUI c in _cards) if (c != null) { c.transform.SetParent(null, false); Destroy(c.gameObject); }
        _cards.Clear();

        MetaProgressionManager meta = MetaProgressionManager.Instance;
        bool locked = meta != null && !meta.IsCharacterUnlocked(_char);
        SkinCatalog catalog = SkinCatalog.Instance;
        Sprite portrait = Portrait(_char);

        FillRow(_classicContent, SkinTier.Classic, catalog, meta, locked, portrait);
        FillRow(_prestigeContent, SkinTier.Prestige, catalog, meta, locked, portrait);
    }

    private void FillRow(RectTransform content, SkinTier tier, SkinCatalog catalog, MetaProgressionManager meta, bool locked, Sprite portrait)
    {
        if (content == null) return;
        List<SkinEntry> list = catalog.For(_char, tier);
        SkinEntry equipped = meta != null ? meta.GetEquippedSkin(_char) : null;
        foreach (SkinEntry skin in list)
        {
            SkinCardUI card = Instantiate(_cardTemplate, content);
            card.gameObject.SetActive(true);
            bool owned = meta != null && meta.IsSkinOwned(skin);
            card.Bind(skin, portrait, _goldIcon, _eclatIcon, owned, equipped != null && equipped.id == skin.id, locked, _lockedMaterial);
            card.SetAffordable(CanAfford(meta, skin));
            card.SetSelected(skin.id == _selectedSkinId);
            card.Clicked += OnSkinClicked;
            _cards.Add(card);
        }
        for (int i = list.Count; i < _slotsPerRow; i++)
        {
            SkinCardUI ph = Instantiate(_cardTemplate, content);
            ph.gameObject.SetActive(true);
            ph.BindPlaceholder(tier);
            _cards.Add(ph);
        }
        LayoutRebuilder.ForceRebuildLayoutImmediate(content);
    }

    private static bool CanAfford(MetaProgressionManager meta, SkinEntry skin)
    {
        if (meta == null || meta.Data == null) return false;
        return skin.tier == SkinTier.Prestige ? meta.TotalEclats >= skin.cost : meta.Data.totalGold >= skin.cost;
    }

    private Sprite Portrait(int characterIndex)
    {
        return _portraits != null && characterIndex >= 0 && characterIndex < _portraits.Length ? _portraits[characterIndex] : null;
    }

    private void RefreshPreview()
    {
        if (_preview == null) return;
        MetaProgressionManager meta = MetaProgressionManager.Instance;
        SkinCatalog catalog = SkinCatalog.Instance;
        SkinEntry skin = catalog.Get(_selectedSkinId);
        if (skin == null || skin.characterIndex != _char) skin = catalog.DefaultFor(_char);
        if (skin == null) return;
        _selectedSkinId = skin.id;

        bool locked = meta != null && !meta.IsCharacterUnlocked(_char);
        bool owned = meta != null && meta.IsSkinOwned(skin);
        SkinEntry equippedSkin = meta != null ? meta.GetEquippedSkin(_char) : null;
        bool equipped = equippedSkin != null && equippedSkin.id == skin.id;
        Color accent = ReputationStyle.CharacterAccent(_char);
        Color tierColor = ReputationStyle.TierColor(skin.tier);

        if (_preview.frame != null) _preview.frame.color = new Color(accent.r, accent.g, accent.b, 0.9f);
        if (_preview.glow != null) _preview.glow.color = new Color(accent.r, accent.g, accent.b, locked ? 0.08f : 0.22f);
        if (_preview.portraitImage != null)
        {
            _preview.portraitImage.sprite = skin.preview != null ? skin.preview : Portrait(_char);
            _preview.portraitImage.material = locked && _lockedMaterial != null ? _lockedMaterial : null;
            _preview.portraitImage.color = locked ? new Color(1f, 1f, 1f, 0.75f) : Color.white;
            RectTransform pm = _preview.portraitImage.transform.parent as RectTransform;
            ReputationStyle.FitPortrait(_preview.portraitImage, pm != null ? pm.rect.width * 0.92f : 380f);
        }
        if (_preview.lockGroup != null) _preview.lockGroup.SetActive(locked);
        if (_preview.lockText != null) _preview.lockText.text = Loc.F("{0} EST VERROUILLÉ", SkinCatalog.CharacterNames[_char]) + "\n<size=70%><color=#" + ReputationStyle.Hex(ReputationStyle.Muted) + ">" + Loc.T("Débloquez-le dans l'onglet Personnages\npour accéder à ses skins") + "</color></size>";

        if (_preview.tierChip != null) _preview.tierChip.color = new Color(tierColor.r, tierColor.g, tierColor.b, 0.2f);
        if (_preview.tierText != null)
        {
            _preview.tierText.text = skin.tier == SkinTier.Prestige ? Loc.T("PRESTIGE  ·  ÉCLATS") : Loc.T("CLASSIQUE  ·  OR");
            _preview.tierText.color = tierColor;
        }
        if (_preview.nameText != null) _preview.nameText.text = Loc.T(skin.displayName).ToUpperInvariant();
        if (_preview.descText != null) _preview.descText.text = SkinCatalog.DisplayDescription(skin);

        // action
        string label; bool interactable; bool showPrice = false; Color tint = Color.white; bool glow = false;
        // MODIFIÉ (2026-12-24) - rendu commun des boutons parchemin (ParchmentLabel) : tout état inactif = parchemin éteint
        // opaque + texte crème (avant : rouge brique sur parchemin teinté, ou gris foncé sur parchemin à moitié transparent).
        bool active = true;
        if (locked) { label = Loc.T("PERSONNAGE VERROUILLÉ"); interactable = false; tint = ParchmentLabel.DisabledTint; active = false; }
        // CORRIGÉ (2026-10-18, retour utilisateur : "pourquoi tu as mis du vert ? Je t'ai dis que je voulais que
        // ce soit comme dans la sélection de personnage") - dans CharacterSelectUI, "Sélectionné" ne recolore PAS
        // le bouton : même fond que d'habitude, bouton désactivé, texte gris neutre (0.5,0.5,0.5). Même traitement
        // ici : tint reste blanc (fond par défaut, pas de teinte), seul le texte passe au gris neutre (foncé depuis
        // l'audit de lisibilité du 2026-10-25, voir CharacterSelectUI.SelectedLabelColor).
        else if (owned && equipped) { label = Loc.T("ÉQUIPÉ"); interactable = false; tint = ParchmentLabel.DisabledTint; active = false; }
        else if (owned) { label = Loc.T("ÉQUIPER"); interactable = true; glow = true; }
        else if (!CanAfford(meta, skin))
        {
            label = skin.tier == SkinTier.Prestige ? Loc.T("ÉCLATS INSUFFISANTS") : Loc.T("OR INSUFFISANT");
            interactable = false; tint = ParchmentLabel.DisabledTint; active = false;
            showPrice = false;
        }
        else
        {
            bool confirm = _confirmSkinId == skin.id;
            label = confirm ? Loc.T("CONFIRMER L'ACHAT ?") : Loc.T("ACHETER");
            interactable = true; showPrice = !confirm; glow = true;
        }

        if (_preview.actionButton != null)
        {
            ParchmentLabel.NeutralDisabledTint(_preview.actionButton);   // la teinte est posée ci-dessous (sinon double assombrissement)
            _preview.actionButton.interactable = interactable;
        }
        if (_preview.actionBg != null) _preview.actionBg.color = tint;
        if (_preview.actionGlow != null) _preview.actionGlow.gameObject.SetActive(glow);
        if (_preview.actionLabel != null) { _preview.actionLabel.text = label; ParchmentLabel.Apply(_preview.actionLabel, active); }
        if (_preview.actionLabel != null) _preview.actionLabel.rectTransform.offsetMax = new Vector2(showPrice ? -150f : -24f, 0f);
        if (_preview.actionPriceRoot != null) _preview.actionPriceRoot.SetActive(showPrice);
        if (showPrice)
        {
            if (_preview.actionPriceIcon != null) _preview.actionPriceIcon.sprite = skin.tier == SkinTier.Prestige ? _eclatIcon : _goldIcon;
            if (_preview.actionPriceText != null) _preview.actionPriceText.text = skin.cost.ToString();
        }

        // sélection sur les cartes + prix en rouge si la monnaie manque
        foreach (SkinCardUI c in _cards)
        {
            if (c == null || c.IsPlaceholder) continue;
            c.SetSelected(c.Skin.id == skin.id);
            c.SetAffordable(CanAfford(meta, c.Skin));
        }
    }

    // ---- interactions ------------------------------------------------------------------------------------------
    private void OnBuyStat(ReputationStatCardUI card)
    {
        MetaProgressionManager meta = MetaProgressionManager.Instance;
        if (meta == null) return;
        if (meta.TryBuyNode(card.NodeId))
        {
            // MODIFIÉ (2026-12-26, refonte « achat satisfaisant ») - une lumière part du bouton et file vers l'icône de la carte ;
            // la carte se met à jour (palier qui grossit, éclair) au moment où elle l'atteint.
            PunchPill(_eclatsPill);
            RefreshPreview();                 // les Éclats ont baissé : l'état des boutons de skins Prestige change
            bool maxed = meta.GetNodeCost(card.NodeId) <= 0;
            PurchaseRewardFX.Play(card.BuyRect, card.IconRect, card.Accent, maxed, () => { if (this != null) RefreshStatCards(); });
        }
    }

    private void SelectCharacter(int index)
    {
        if (index == _char) return;
        _char = index;
        MetaProgressionManager meta = MetaProgressionManager.Instance;
        SkinEntry equipped = meta != null ? meta.GetEquippedSkin(_char) : SkinCatalog.Instance.DefaultFor(_char);
        _selectedSkinId = equipped != null ? equipped.id : null;
        _confirmSkinId = null;
        RefreshTabs();
        RebuildRows();
        RefreshPreview();
        if (_fade != null) StopCoroutine(_fade);
        _fade = StartCoroutine(PreviewFade());
    }

    private void OnSkinClicked(SkinCardUI card)
    {
        if (card == null || card.Skin == null) return;
        _selectedSkinId = card.Skin.id;
        _confirmSkinId = null;
        RefreshPreview();
        if (_fade != null) StopCoroutine(_fade);
        _fade = StartCoroutine(PreviewFade());
    }

    private void OnAction()
    {
        MetaProgressionManager meta = MetaProgressionManager.Instance;
        SkinCatalog catalog = SkinCatalog.Instance;
        SkinEntry skin = catalog.Get(_selectedSkinId);
        if (meta == null || skin == null) return;

        if (!meta.IsCharacterUnlocked(skin.characterIndex))
        {
            Toast(Loc.F("{0} est verrouillé", SkinCatalog.CharacterNames[skin.characterIndex]));
            return;
        }

        if (meta.IsSkinOwned(skin))
        {
            if (meta.EquipSkin(skin.id))
            {
                Toast(Loc.F("{0} équipé pour {1}", Loc.T(skin.displayName), SkinCatalog.CharacterNames[skin.characterIndex]));
                RebuildRows();
                RefreshPreview();
                PunchPreview();
            }
            return;
        }

        // achat : deux clics (le premier arme la confirmation, 3 s pour confirmer)
        if (_confirmSkinId != skin.id)
        {
            _confirmSkinId = skin.id;
            _confirmUntil = Time.unscaledTime + 3f;
            RefreshPreview();
            return;
        }
        _confirmSkinId = null;
        MetaProgressionManager.SkinBuyResult r = meta.TryBuySkin(skin.id);
        switch (r)
        {
            case MetaProgressionManager.SkinBuyResult.Ok:
                meta.EquipSkin(skin.id);           // un skin acheté est équipé tout de suite
                PunchPill(skin.tier == SkinTier.Prestige ? _eclatsPill : _goldPill);
                // MODIFIÉ (2026-12-26, refonte « achat satisfaisant ») - une lumière part du bouton et file vers l'aperçu ; le skin
                // s'affiche et le message apparaît quand elle le touche.
                RectTransform from = _preview != null && _preview.actionButton != null ? (RectTransform)_preview.actionButton.transform : null;
                RectTransform to = _preview != null ? _preview.portrait : null;
                Color accent = skin.tier == SkinTier.Prestige ? new Color(0.62f, 0.58f, 1f) : new Color(1f, 0.8f, 0.4f);
                string name = Loc.T(skin.displayName);
                PurchaseRewardFX.Play(from, to, accent, true, () =>
                {
                    if (this == null) return;
                    Toast(Loc.F("Nouveau skin : {0} !", name));
                    RebuildRows();
                    RefreshPreview();
                    PunchPreview();
                });
                break;
            case MetaProgressionManager.SkinBuyResult.NotEnoughCurrency:
                Toast(skin.tier == SkinTier.Prestige ? Loc.T("Il vous manque des Éclats") : Loc.T("Il vous manque de l'or"));
                RefreshPreview();
                break;
            case MetaProgressionManager.SkinBuyResult.CharacterLocked:
                Toast(Loc.F("{0} est verrouillé", SkinCatalog.CharacterNames[skin.characterIndex]));
                RefreshPreview();
                break;
            default:
                RefreshPreview();
                break;
        }
    }

    // AJOUTE
    private void OnDebugResetClicked()
    {
        if (MetaProgressionManager.Instance == null) return;
        MetaProgressionManager.Instance.DebugResetReputation();
        RefreshAll();
    }

    // ---- animations / message ------------------------------------------------------------------------------------
    private IEnumerator IntroRoutine()
    {
        if (_introBlocks == null || _introBlocks.Length == 0) yield break;
        for (int i = 0; i < _introBlocks.Length; i++)
        {
            CanvasGroup g = _introBlocks[i];
            if (g == null) continue;
            g.alpha = 0f;
            ((RectTransform)g.transform).anchoredPosition = _blockBase[g] + new Vector2(0f, -28f);
        }
        float t = 0f;
        float total = 0.42f + 0.09f * _introBlocks.Length;
        while (t < total)
        {
            t += Time.unscaledDeltaTime;
            for (int i = 0; i < _introBlocks.Length; i++)
            {
                CanvasGroup g = _introBlocks[i];
                if (g == null) continue;
                float u = Mathf.Clamp01((t - i * 0.09f) / 0.42f);
                float e = 1f - (1f - u) * (1f - u) * (1f - u);
                g.alpha = e;
                ((RectTransform)g.transform).anchoredPosition = _blockBase[g] + new Vector2(0f, -28f * (1f - e));
            }
            yield return null;
        }
        for (int i = 0; i < _introBlocks.Length; i++)
        {
            CanvasGroup g = _introBlocks[i];
            if (g == null) continue;
            g.alpha = 1f;
            ((RectTransform)g.transform).anchoredPosition = _blockBase[g];
        }
        _intro = null;
    }

    private IEnumerator PreviewFade()
    {
        if (_preview == null || _preview.group == null) yield break;
        float t = 0f;
        while (t < 0.22f)
        {
            t += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(t / 0.22f);
            _preview.group.alpha = 0.25f + 0.75f * u;
            if (_preview.portrait != null) _preview.portrait.localScale = Vector3.one * (1.03f - 0.03f * u);
            yield return null;
        }
        _preview.group.alpha = 1f;
        if (_preview.portrait != null) _preview.portrait.localScale = Vector3.one;
        _fade = null;
    }

    private void PunchPreview()
    {
        if (_punch != null) StopCoroutine(_punch);
        // (2026-09-26) coupé en plein rebond, le portrait resterait agrandi : on le remet à sa taille avant de relancer.
        if (_preview != null && _preview.portrait != null) _preview.portrait.localScale = Vector3.one;
        _punch = StartCoroutine(PunchRoutine(_preview != null ? _preview.portrait : null, 0.06f));
    }

    // AJOUTÉ (2026-12-24, demande utilisateur : « le format adaptatif comme dans Compétence ») - les pastilles épousent leur
    // nombre (CurrencyPillFit), toujours collées au bord droit : Éclats contre le bord, Or juste à sa gauche.
    private float _fitEclatsW = -1f, _fitGoldW = -1f;

    private void FitCurrencyPills()
    {
        if (_eclatsPill == null || _goldPill == null || _eclatsText == null || _goldText == null) return;
        float ew = CurrencyPillFit.Width(_eclatsText), gw = CurrencyPillFit.Width(_goldText);
        if (Mathf.Approximately(ew, _fitEclatsW) && Mathf.Approximately(gw, _fitGoldW)) return;
        _fitEclatsW = ew; _fitGoldW = gw;
        _eclatsPill.sizeDelta = new Vector2(ew, _eclatsPill.sizeDelta.y);
        _goldPill.sizeDelta = new Vector2(gw, _goldPill.sizeDelta.y);
        _goldPill.anchoredPosition = new Vector2(_eclatsPill.anchoredPosition.x - ew - CurrencyPillFit.Gap, _goldPill.anchoredPosition.y);
    }

    private void PunchPill(RectTransform pill)
    {
        // (2026-12-05) plus de rebond de la pastille cliquée (retour utilisateur : pas d'effet rebond au clic)
    }

    private IEnumerator PunchRoutine(RectTransform rt, float amount)
    {
        if (rt == null) yield break;
        float t = 0f;
        while (t < 0.4f)
        {
            t += Time.unscaledDeltaTime;
            float s = 1f + amount * Mathf.Sin(Mathf.Clamp01(t / 0.4f) * Mathf.PI);
            rt.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        rt.localScale = Vector3.one;
    }

    private void Toast(string message)
    {
        if (_toastGroup == null || _toastText == null) return;
        _toastText.text = message;
        if (_toast != null) StopCoroutine(_toast);
        _toast = StartCoroutine(ToastRoutine());
    }

    private IEnumerator ToastRoutine()
    {
        float t = 0f;
        while (t < 0.15f) { t += Time.unscaledDeltaTime; _toastGroup.alpha = t / 0.15f; yield return null; }
        _toastGroup.alpha = 1f;
        yield return new WaitForSecondsRealtime(2.4f);
        t = 0f;
        while (t < 0.3f) { t += Time.unscaledDeltaTime; _toastGroup.alpha = 1f - t / 0.3f; yield return null; }
        _toastGroup.alpha = 0f;
        _toast = null;
    }
}
