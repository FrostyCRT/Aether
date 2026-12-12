using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// AJOUTE (2026-09-19) - PAGE PARAMÈTRES (refonte complète ; remplace SettingsManager).
//
// Principe : un CARROUSEL de catégories (Affichage, Graphismes, Audio, Jeu, Interface, Commandes) que l'on parcourt
// avec les flèches (comme la page Personnages), les pastilles de catégorie, PageHaut/PageBas ou les gâchettes
// LB/RB d'une manette. Chaque catégorie est une liste défilante de lignes construites à partir de SettingsSchema
// (données) : la page ne connaît aucun réglage en particulier.
//
// Tout s'applique EN DIRECT (SettingsApplier écoute GameSettings.Changed). Exceptions gérées ici :
//  - changement d'affichage (mode / résolution) : fenêtre "Conserver ces paramètres ?" avec retour automatique
//    au bout de 12 s, comme dans les grands jeux (si le nouvel affichage est illisible, le joueur n'a rien à faire) ;
//  - configuration d'une touche : fenêtre de capture (Échap = annuler, Retour arrière = effacer) et gestion des
//    conflits (une touche n'appartient jamais à deux actions) ;
//  - remise à zéro d'une page / de tout, quitter le jeu : fenêtre de confirmation.
//
// La hiérarchie est dans la scène (créée par l'outil d'éditeur Aether > Rebuild Settings Page, modifiable à la
// main) ; ce composant ne fait que la remplir.
public class SettingsPage : MonoBehaviour
{
    [Header("En-tête / carrousel")]
    [SerializeField] private TextMeshProUGUI _title;
    [SerializeField] private TextMeshProUGUI _subtitle;
    [SerializeField] private Button _arrowLeft;
    [SerializeField] private Button _arrowRight;
    [SerializeField] private RectTransform _tabsRoot;
    [SerializeField] private Button _tabTemplate;

    [Header("Liste")]
    [SerializeField] private ScrollRect _scroll;
    [SerializeField] private RectTransform _content;
    [SerializeField] private CanvasGroup _contentGroup;
    [SerializeField] private SettingsRow _rowTemplate;
    [SerializeField] private RectTransform _headerTemplate;
    [SerializeField] private RectTransform _noteTemplate;

    [Header("Pied de page")]
    [SerializeField] private Button _resetPageButton;
    [SerializeField] private Button _resetAllButton;
    [SerializeField] private Button _quitButton;

    [Header("Liste déroulante des lignes « choix »")]
    [SerializeField] private SettingsDropdown _dropdown;

    [Header("Message")]
    [SerializeField] private CanvasGroup _toastGroup;
    [SerializeField] private TextMeshProUGUI _toastText;

    [Header("Fenêtre : capture d'une touche")]
    [SerializeField] private GameObject _captureRoot;
    [SerializeField] private TextMeshProUGUI _captureTitle;
    [SerializeField] private TextMeshProUGUI _captureHint;

    [Header("Fenêtre : confirmation")]
    [SerializeField] private GameObject _confirmRoot;
    [SerializeField] private TextMeshProUGUI _confirmTitle;
    [SerializeField] private TextMeshProUGUI _confirmBody;
    [SerializeField] private Button _confirmYes;
    [SerializeField] private TextMeshProUGUI _confirmYesText;
    [SerializeField] private Button _confirmNo;

    [Header("Fenêtre : conserver l'affichage ?")]
    [SerializeField] private GameObject _revertRoot;
    [SerializeField] private TextMeshProUGUI _revertText;
    [SerializeField] private Button _revertKeep;
    [SerializeField] private Button _revertUndo;
    [SerializeField] private float _revertSeconds = 12f;

    [Header("Mode partie (menu pause)")]
    [SerializeField] private bool _inGame;

    // Vrai tant que la page est ouverte depuis le menu pause : GameManager ignore alors la touche Pause (Échap ferme
    // la page, pas la partie en pause). ClosedFrame évite que l'Échap qui ferme la page relance aussitôt la partie.
    public static bool InGameOpen { get; private set; }
    public static event Action InGameClosed;                // levé quand la page (mode partie) se ferme : le menu pause se réaffiche
    public static int ClosedFrame { get; private set; } = -1;

    // AJOUTÉ (2026-10-28, session manette) - une fenêtre (confirmation, capture de touche, liste déroulante) est
    // ouverte sur cette page : les raccourcis de manette des écrans autour (onglets du menu principal) attendent.
    public static bool ModalOpen { get; private set; }

    // Mettre à vrai pour tester la fenêtre "conserver ?" dans l'éditeur (où l'affichage ne change pas vraiment).
    public static bool AlwaysConfirmDisplay;

    private List<CategoryDef> _cats;
    private readonly List<SettingsRow> _rows = new List<SettingsRow>();
    private readonly List<Button> _tabs = new List<Button>();
    private int _index;
    private Coroutine _transition, _toast;

    // capture d'une touche
    private bool _capturing;
    private bool _capPad;          // capture d'un bouton de manette (colonne affichée à la manette)
    private GameAction _capAction;
    private int _capSlot;
    private SettingsRow _capRow;
    private int _capFrame;

    // confirmation d'affichage
    private bool _hasSnapshot;
    private int _snapMode;
    private string _snapResolution;
    private string _snapMonitor;
    private float _revertTimer;
    private bool _revertOpen;

    private Action _confirmAction;

    // ---- cycle de vie --------------------------------------------------------------------------------------
    private void Awake()
    {
        if (_arrowLeft != null) _arrowLeft.onClick.AddListener(() => Step(-1));
        if (_arrowRight != null) _arrowRight.onClick.AddListener(() => Step(+1));
        if (_resetPageButton != null) _resetPageButton.onClick.AddListener(AskResetPage);
        if (_resetAllButton != null) _resetAllButton.onClick.AddListener(AskResetAll);
        if (_quitButton != null) _quitButton.onClick.AddListener(AskQuit);
        if (_inGame) { MakeQuitButtonBackButton(); ApplyInGameLook(); }
        if (_confirmNo != null) _confirmNo.onClick.AddListener(CloseConfirm);
        if (_confirmYes != null) _confirmYes.onClick.AddListener(() => { Action a = _confirmAction; CloseConfirm(); a?.Invoke(); });
        if (_revertKeep != null) _revertKeep.onClick.AddListener(KeepDisplay);
        if (_revertUndo != null) _revertUndo.onClick.AddListener(UndoDisplay);
    }

    private void OnEnable()
    {
        if (_cats == null) { _cats = SettingsSchema.Build(); BuildTabs(); }
        else if (_builtLanguage != Loc.Current) RebuildForLanguage();
        GameSettings.Changed += OnAnySettingChanged;
        Loc.Changed += RequestRebuild;
        InputBindings.Changed += OnBindingChanged;
        GameInput.DeviceChanged += OnDeviceChanged;

        if (_inGame) InGameOpen = true;

        CloseDialogs();
        ShowCategory(Mathf.Clamp(_index, 0, _cats.Count - 1), 0, true);
    }

    private void OnDisable()
    {
        GameSettings.Changed -= OnAnySettingChanged;
        InputBindings.Changed -= OnBindingChanged;
        GameInput.DeviceChanged -= OnDeviceChanged;
        Loc.Changed -= RequestRebuild;
        // fenêtre d'affichage encore ouverte quand on quitte la page : on garde ce que le joueur voit (pas de retour surprise)
        _hasSnapshot = false;
        CancelCapture();
        CloseDialogs();
        ModalOpen = false;
        GameSettings.Flush();
        InputBindings.Flush();
        if (_inGame) { InGameOpen = false; ClosedFrame = Time.frameCount; InGameClosed?.Invoke(); }
    }

    // En partie, la page ne doit pas ressembler au menu principal : plus de bibliothèque ni de lueurs, la partie en pause
    // reste visible derrière un voile sombre, et une mention « PARTIE EN PAUSE » coiffe le titre.
    private void ApplyInGameLook()
    {
        Image rootImage = GetComponent<Image>();                    // fond plein de la page (gris) : caché pour laisser voir la partie
        if (rootImage != null) rootImage.color = new Color(0f, 0f, 0f, 0f);
        Transform bg = transform.Find("SettingsBackground");
        if (bg != null) bg.gameObject.SetActive(false);
        Transform amb = transform.Find("Ambient");
        if (amb != null) amb.gameObject.SetActive(false);
        Transform dim = transform.Find("Dim");
        if (dim != null)
        {
            Image img = dim.GetComponent<Image>();
            if (img != null) { img.color = new Color(0.02f, 0.015f, 0.04f, 0.80f); img.raycastTarget = true; }   // bloque aussi les clics vers le menu pause
        }
        if (_subtitle != null)
        {
            TextMeshProUGUI badge = Instantiate(_subtitle, _subtitle.transform.parent);
            badge.name = "InGameBadge";
            badge.text = Loc.T("PARTIE EN PAUSE");
            _inGameBadge = badge;
            badge.fontSize = 28;
            badge.color = SettingsStyle.Gold;
            badge.characterSpacing = 10f;
            RectTransform rt = badge.rectTransform;
            rt.anchoredPosition = new Vector2(0f, 494f);
        }
    }

    // En partie, « Quitter le jeu » devient « Retour » (ferme la page, la partie reste en pause).
    private void MakeQuitButtonBackButton()
    {
        if (_quitButton == null) return;
        TextMeshProUGUI label = _quitButton.GetComponentInChildren<TextMeshProUGUI>(true);
        if (label != null) { label.text = Loc.T("Retour"); label.color = SettingsStyle.Body; }
        _backLabel = label;
        Transform border = _quitButton.transform.Find("Border");
        if (border != null) border.GetComponent<Image>().color = SettingsStyle.AccentSoft;
        Image fill = _quitButton.targetGraphic as Image;
        if (fill != null) fill.color = new Color32(0x2C, 0x25, 0x40, 0xFF);
    }

    // ---- premier lancement ----------------------------------------------------------------------------------------
    // AJOUTÉ (2026-12-06, retour utilisateur : « pour la première arrivée dans le jeu, mettre l'écran de paramètres en prenant
    // tout l'écran pour que le joueur configure son jeu, sans mettre les onglets au-dessus ; en bas un bouton pour accéder au
    // jeu ») - la page prend tout l'écran (la barre d'onglets du menu est cachée par MenuTutorial), « BIENVENUE » coiffe le
    // titre, et « Quitter le jeu » devient le bouton doré « Commencer », qui mène à l'Accueil et au didacticiel.
    public static bool FirstLaunchOpen { get; private set; }
    private Action _onFirstLaunchStart;
    private TextMeshProUGUI _welcomeBadge, _quitLabel;
    private Vector2 _savedOffsetMax;
    private Color _savedQuitTextColor, _savedQuitFill, _savedQuitBorder;
    private Vector2 _savedQuitSize;

    private void OnDestroy() { if (_onFirstLaunchStart != null) FirstLaunchOpen = false; }   // scène quittée avant « Commencer »

    public void EnterFirstLaunch(Action onStart)
    {
        if (_inGame || _onFirstLaunchStart != null) return;
        _onFirstLaunchStart = onStart;
        FirstLaunchOpen = true;
        // MODIFIÉ (2026-12-12, demande utilisateur) - étape 1 : panneau de choix de la langue (toutes les langues visibles d'un
        // coup, sans onglets ni liste déroulante) ; « Continuer » mène à la catégorie Affichage avec ses onglets, puis
        // « Commencer » lance le jeu.
        if (_cats != null) ShowCategory(0, 0, true);

        RectTransform rt = (RectTransform)transform;
        _savedOffsetMax = rt.offsetMax;
        rt.offsetMax = new Vector2(rt.offsetMax.x, 0f);   // la place de la barre d'onglets est rendue à la page

        if (_subtitle != null && _welcomeBadge == null)
        {
            _welcomeBadge = Instantiate(_subtitle, _subtitle.transform.parent);
            _welcomeBadge.name = "WelcomeBadge";
            _welcomeBadge.fontSize = 30;
            _welcomeBadge.color = SettingsStyle.Gold;
            _welcomeBadge.characterSpacing = 10f;
            _welcomeBadge.rectTransform.anchoredPosition = new Vector2(0f, 494f);
        }
        if (_welcomeBadge != null) { _welcomeBadge.text = Loc.T("BIENVENUE"); _welcomeBadge.gameObject.SetActive(true); }

        if (_quitButton != null)
        {
            _quitLabel = _quitButton.GetComponentInChildren<TextMeshProUGUI>(true);
            RectTransform q = (RectTransform)_quitButton.transform;
            _savedQuitSize = q.sizeDelta;
            q.sizeDelta = new Vector2(q.sizeDelta.x, q.sizeDelta.y + 10f);
            if (_quitLabel != null)
            {
                _savedQuitTextColor = _quitLabel.color;
                _quitLabel.text = Loc.T("Continuer");
                _quitLabel.color = SettingsStyle.Gold;
            }
            Image fill = _quitButton.targetGraphic as Image;
            if (fill != null) { _savedQuitFill = fill.color; fill.color = new Color32(0x3A, 0x2A, 0x0E, 0xFF); }
            Transform border = _quitButton.transform.Find("Border");
            Image borderImg = border != null ? border.GetComponent<Image>() : null;
            if (borderImg != null) { _savedQuitBorder = borderImg.color; borderImg.color = SettingsStyle.Gold; }
        }
        BeginLanguageStep();
    }

    // ---- étape « langue » du premier lancement --------------------------------------------------------------------
    private bool _langStep;
    private GameObject _langPanel;
    private readonly List<Button> _langButtons = new List<Button>();
    private GameObject[] _langHidden;

    private void BeginLanguageStep()
    {
        if (_tabTemplate == null || _title == null) return;
        _langStep = true;
        _langHidden = new[]
        {
            _tabsRoot != null ? _tabsRoot.gameObject : null,
            _arrowLeft != null ? _arrowLeft.gameObject : null,
            _arrowRight != null ? _arrowRight.gameObject : null,
            _scroll != null ? _scroll.gameObject : null,
            _resetPageButton != null ? _resetPageButton.gameObject : null,
            _resetAllButton != null ? _resetAllButton.gameObject : null,
            _title.gameObject,
            _subtitle != null ? _subtitle.gameObject : null,
        };
        foreach (GameObject g in _langHidden) if (g != null) g.SetActive(false);

        if (_langPanel == null)
        {
            _langPanel = new GameObject("FirstLaunchLanguage", typeof(RectTransform));
            RectTransform pr = (RectTransform)_langPanel.transform;
            pr.SetParent(transform, false);
            pr.anchorMin = Vector2.zero; pr.anchorMax = Vector2.one; pr.offsetMin = pr.offsetMax = Vector2.zero;

            // titre et sous-titre : copies des originaux (même place), écrits dans les deux langues
            TextMeshProUGUI t = Instantiate(_title, _title.transform.parent);
            t.name = "LangTitle"; t.gameObject.SetActive(true);
            TextMeshProUGUI s = _subtitle != null ? Instantiate(_subtitle, _subtitle.transform.parent) : null;
            if (s != null) { s.name = "LangSubtitle"; s.gameObject.SetActive(true); }
            _langTitleText = t; _langSubText = s;
            // le groupe (bienvenue + titre + sous-titre) descend : même écart en haut de l'écran qu'entre le sous-titre et le cadre
            t.rectTransform.anchoredPosition += new Vector2(0f, -LangHeaderDrop);
            if (s != null) s.rectTransform.anchoredPosition += new Vector2(0f, -LangHeaderDrop);
            // les copies héritent de l'opacité du fondu d'apparition de la page (0 au moment de la copie) : remise à 1
            foreach (TextMeshProUGUI x in new[] { t, s })
                if (x != null && x.TryGetComponent(out CanvasGroup cgx)) cgx.alpha = 1f;
            _langPanel.AddComponent<LangStepMarker>().Targets = s != null ? new[] { t.gameObject, s.gameObject } : new[] { t.gameObject };

            // 3 colonnes x 4 rangées (11 langues : la dernière rangée, à 2, est centrée), centrées dans le cadre de la page
            // (centre du cadre ~55 px sous le centre de l'écran en 1920x1080)
            const float w = 360f, h = 96f, gap = 26f, centerY = -55f;
            const int cols = 3, count = 11;
            for (int i = 0; i < SettingsSchema.LanguageNames.Length; i++)
            {
                int idx = i;
                Button b = Instantiate(_tabTemplate, pr);
                b.gameObject.SetActive(true);
                b.name = "Lang_" + i;
                RectTransform rt = (RectTransform)b.transform;
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(w, h);
                int row = i / cols, col = i % cols;
                int inRow = Mathf.Min(cols, count - row * cols);   // éléments de cette rangée (centrée)
                rt.anchoredPosition = new Vector2((col - (inRow - 1) * 0.5f) * (w + gap), centerY + (1.5f - row) * (h + gap));
                TextMeshProUGUI lt = b.GetComponentInChildren<TextMeshProUGUI>();
                lt.text = SettingsSchema.LanguageNames[i];
                b.onClick.AddListener(() => PickFirstLanguage(idx));
                _langButtons.Add(b);
            }
        }
        _langPanel.SetActive(true);
        RefreshLanguageButtons();
        if (_welcomeBadge != null) _welcomeBadge.rectTransform.anchoredPosition += new Vector2(0f, -LangHeaderDrop);

        // « Continuer » centré sous la grille pendant cette étape (il retrouve sa place à droite ensuite)
        if (_quitButton != null)
        {
            RectTransform q = (RectTransform)_quitButton.transform;
            _savedQuitPos = q.anchoredPosition;
            RectTransform page = (RectTransform)transform;
            float dx = page.TransformPoint(page.rect.center).x - q.TransformPoint(q.rect.center).x;
            q.position += new Vector3(dx, 0f, 0f);
        }
    }
    private Vector2 _savedQuitPos;
    private const float LangHeaderDrop = 24f;
    private TextMeshProUGUI _langTitleText, _langSubText;

    private void PickFirstLanguage(int index)
    {
        GameSettings.SetInt(GameSettings.Language, index);   // la page se reconstruit dans la langue choisie (RequestRebuild)
        RefreshLanguageButtons();
    }

    private void RefreshLanguageButtons()
    {
        if (_langTitleText != null) _langTitleText.text = Loc.T("LANGUE");
        if (_langSubText != null) _langSubText.text = Loc.T("Choisissez votre langue");
        int cur = (int)Loc.Current;
        for (int i = 0; i < _langButtons.Count; i++)
        {
            bool sel = i == cur;
            Image bg = _langButtons[i].targetGraphic as Image;
            TextMeshProUGUI t = _langButtons[i].GetComponentInChildren<TextMeshProUGUI>();
            if (bg != null) bg.color = sel ? SettingsStyle.AccentFill : SettingsStyle.Field;
            if (t != null) t.color = sel ? Color.white : SettingsStyle.Body;
        }
    }

    private void EndLanguageStep()
    {
        _langStep = false;
        if (_langPanel != null)
        {
            LangStepMarker m = _langPanel.GetComponent<LangStepMarker>();
            if (m != null) foreach (GameObject g in m.Targets) if (g != null) g.SetActive(false);
            _langPanel.SetActive(false);
        }
        if (_langHidden != null) foreach (GameObject g in _langHidden) if (g != null) g.SetActive(true);
        _langHidden = null;
        if (_quitLabel != null) _quitLabel.text = Loc.T("Commencer");
        if (_welcomeBadge != null) _welcomeBadge.rectTransform.anchoredPosition += new Vector2(0f, LangHeaderDrop);
        if (_quitButton != null) ((RectTransform)_quitButton.transform).anchoredPosition = _savedQuitPos;
        ShowCategory(0, 0, true);
    }

    // porte les 2 textes copiés (titre / sous-titre de l'étape) pour pouvoir les masquer à la sortie de l'étape
    private class LangStepMarker : MonoBehaviour { public GameObject[] Targets; }

    private void ExitFirstLaunch()
    {
        if (_onFirstLaunchStart == null) return;
        _onFirstLaunchStart = null;
        FirstLaunchOpen = false;
        ((RectTransform)transform).offsetMax = _savedOffsetMax;
        if (_welcomeBadge != null) _welcomeBadge.gameObject.SetActive(false);
        if (_quitButton != null)
        {
            ((RectTransform)_quitButton.transform).sizeDelta = _savedQuitSize;
            if (_quitLabel != null) { _quitLabel.text = Loc.T("Quitter le jeu"); _quitLabel.color = _savedQuitTextColor; }   // langue du moment (elle a pu changer)
            Image fill = _quitButton.targetGraphic as Image;
            if (fill != null) fill.color = _savedQuitFill;
            Transform border = _quitButton.transform.Find("Border");
            Image borderImg = border != null ? border.GetComponent<Image>() : null;
            if (borderImg != null) borderImg.color = _savedQuitBorder;
        }
    }

    private void OnAnySettingChanged(string key) => RefreshRows();

    // AJOUTÉ (2026-10-14) - changement de langue en direct : toute la page (onglets, titres, lignes) est reconstruite
    // dans la nouvelle langue, sur la même catégorie.
    private TextMeshProUGUI _inGameBadge, _backLabel;
    private GameLanguage _builtLanguage;
    private bool _rebuildPending;

    // Reportée à la fin de l'image : le changement vient souvent d'un clic sur une ligne de CETTE page (qu'on ne
    // détruit pas pendant son propre rappel).
    private void RequestRebuild() => _rebuildPending = true;

    private void RebuildForLanguage()
    {
        foreach (Button b in _tabs) if (b != null) Destroy(b.gameObject);
        _tabs.Clear();
        _cats = SettingsSchema.Build();
        BuildTabs();
        if (_inGameBadge != null) _inGameBadge.text = Loc.T("PARTIE EN PAUSE");
        if (_backLabel != null) _backLabel.text = Loc.T("Retour");
        if (_onFirstLaunchStart != null)
        {
            if (_welcomeBadge != null) _welcomeBadge.text = Loc.T("BIENVENUE");
            if (_quitLabel != null) _quitLabel.text = Loc.T(_langStep ? "Continuer" : "Commencer");
            RefreshLanguageButtons();
        }
        if (isActiveAndEnabled) ShowCategory(Mathf.Clamp(_index, 0, _cats.Count - 1), 0, true);
    }
    private void OnBindingChanged(GameAction a) => RefreshRows();

    private void RefreshRows()
    {
        foreach (SettingsRow r in _rows) if (r != null) r.Refresh();
    }

    // Manette branchée / changée : les icônes de la colonne Manette suivent sa marque (voir SettingsRow). Pendant une
    // capture, la ligne en attente garde son « … » : tout est rafraîchi à la fin de la capture.
    private void OnDeviceChanged()
    {
        if (_capturing) return;
        RefreshRows();
    }

    // ---- carrousel -----------------------------------------------------------------------------------------
    private void BuildTabs()
    {
        _builtLanguage = Loc.Current;
        if (_tabTemplate == null || _tabsRoot == null) return;
        _tabTemplate.gameObject.SetActive(false);
        for (int i = 0; i < _cats.Count; i++)
        {
            int idx = i;
            Button b = Instantiate(_tabTemplate, _tabsRoot);
            b.gameObject.SetActive(true);
            b.name = "Tab_" + _cats[i].id;
            b.GetComponentInChildren<TextMeshProUGUI>().text = _cats[i].title;
            b.onClick.AddListener(() => Go(idx));
            _tabs.Add(b);
        }
        FitTabs();
    }

    // AJOUTÉ (2026-10-25) - depuis l'onglet Langue, les 7 onglets à largeur fixe dépassent la rangée : la mise en page les
    // alignait alors à gauche, tout décalés vers la droite. Ils se partagent maintenant la largeur de la rangée (le texte
    // se réduit seul au besoin), donc restent centrés quel que soit leur nombre.
    private void FitTabs()
    {
        HorizontalLayoutGroup row = _tabsRoot.GetComponent<HorizontalLayoutGroup>();
        float spacing = row != null ? row.spacing : 0f;
        float available = (_tabsRoot.rect.width - spacing * (_tabs.Count - 1)) / Mathf.Max(1, _tabs.Count);
        foreach (Button b in _tabs)
        {
            RectTransform rt = (RectTransform)b.transform;
            rt.sizeDelta = new Vector2(Mathf.Min(rt.sizeDelta.x, available), rt.sizeDelta.y);
        }
    }

    private void Step(int dir)
    {
        if (_cats == null || DialogOpen) return;
        int next = (_index + dir + _cats.Count) % _cats.Count;
        ShowCategory(next, dir, false);
    }

    private void Go(int index)
    {
        if (DialogOpen || index == _index) return;
        ShowCategory(index, index > _index ? 1 : -1, false);
    }

    private void ShowCategory(int index, int direction, bool instant)
    {
        _index = index;
        if (_dropdown != null) _dropdown.Close();
        CategoryDef cat = _cats[index];
        _title.text = cat.title;
        _subtitle.text = cat.subtitle;

        // pastilles : la catégorie courante est pleine
        for (int i = 0; i < _tabs.Count; i++)
        {
            bool sel = i == index;
            Image bg = _tabs[i].targetGraphic as Image;
            TextMeshProUGUI t = _tabs[i].GetComponentInChildren<TextMeshProUGUI>();
            if (bg != null) bg.color = sel ? SettingsStyle.AccentFill : SettingsStyle.Field;
            if (t != null) t.color = sel ? Color.white : SettingsStyle.Muted;
        }

        // lignes
        for (int i = _content.childCount - 1; i >= 0; i--)
        {
            Transform child = _content.GetChild(i);
            child.SetParent(null, false);           // sort tout de suite de la mise en page (Destroy n'agit qu'en fin d'image)
            Destroy(child.gameObject);
        }
        _rows.Clear();
        foreach (RowDef def in cat.rows)
        {
            if (def.kind == RowKind.Header)
            {
                RectTransform h = Instantiate(_headerTemplate, _content);
                h.gameObject.SetActive(true);
                h.GetComponentInChildren<TextMeshProUGUI>().text = def.label;
                if (def.keyColumns && _rowTemplate != null) _rowTemplate.AddColumnTitles(h);
            }
            else if (def.kind == RowKind.Note)
            {
                RectTransform n = Instantiate(_noteTemplate, _content);
                n.gameObject.SetActive(true);
                n.GetComponentInChildren<TextMeshProUGUI>().text = def.label;
            }
            else
            {
                SettingsRow row = Instantiate(_rowTemplate, _content);
                row.gameObject.SetActive(true);
                row.Bind(def, this);
                _rows.Add(row);
                // une ligne sans description est plus basse (les autres gardent 2 lignes de texte)
                LayoutElement le = row.GetComponent<LayoutElement>();
                if (le != null) le.preferredHeight = string.IsNullOrEmpty(def.description) ? 66f : 88f;
            }
        }
        LayoutRebuilder.ForceRebuildLayoutImmediate(_content);
        if (_scroll != null)
        {
            _scroll.verticalNormalizedPosition = 1f;
            UpdateScrollbarVisibility();
        }
        // CORRIGÉ (2026-12-06, retour utilisateur : « Légende des touches », « Zone morte du stick », « Vibrations » sans
        // description, touches des pierres runiques sans titre) - un texte à taille automatique hors de la zone visible à
        // l'ouverture de la page restait sans dessin une fois la liste défilée : tous les textes sont redessinés une fois
        // la mise en page finie.
        foreach (TMP_Text t in _content.GetComponentsInChildren<TMP_Text>(false)) t.ForceMeshUpdate(true, true);

        if (_transition != null) StopCoroutine(_transition);
        if (instant || !isActiveAndEnabled)
        {
            if (_contentGroup != null) _contentGroup.alpha = 1f;
            _content.anchoredPosition = new Vector2(0f, _content.anchoredPosition.y);
        }
        else
        {
            _transition = StartCoroutine(TransitionRoutine(direction));
        }
    }

    private IEnumerator TransitionRoutine(int direction)
    {
        const float dur = 0.24f;
        float t = 0f;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.SmoothStep(0f, 1f, t / dur);
            if (_contentGroup != null) _contentGroup.alpha = k;
            _content.anchoredPosition = new Vector2(Mathf.Lerp(70f * direction, 0f, k), _content.anchoredPosition.y);
            yield return null;
        }
        if (_contentGroup != null) _contentGroup.alpha = 1f;
        _content.anchoredPosition = new Vector2(0f, _content.anchoredPosition.y);
    }

    private bool DialogOpen => _capturing || (_confirmRoot != null && _confirmRoot.activeSelf) || _revertOpen;

    // Ouvre la liste des valeurs sous `anchor` ; un second clic sur le même bouton la referme.
    public void ToggleDropdown(RectTransform anchor, string[] options, int current, Action<int> onPick, RectTransform zone = null)
    {
        if (_dropdown == null || DialogOpen) return;
        if (_dropdown.IsOpen && _dropdown.Anchor == anchor) { _dropdown.Close(); return; }
        _dropdown.Open(anchor, options, current, onPick, zone);
    }

    private void CloseDialogs()
    {
        if (_dropdown != null) _dropdown.Close();
        if (_captureRoot != null) _captureRoot.SetActive(false);
        if (_confirmRoot != null) _confirmRoot.SetActive(false);
        if (_revertRoot != null) _revertRoot.SetActive(false);
        _revertOpen = false;
        if (_toastGroup != null) _toastGroup.alpha = 0f;
    }

    // ---- boucle --------------------------------------------------------------------------------------------
    private void LateUpdate()
    {
        if (_rebuildPending) { _rebuildPending = false; RebuildForLanguage(); }
        // « BIENVENUE » apparaît en fondu avec le sous-titre dont il est la copie (apparition de la page, MenuPageReveal)
        if (_welcomeBadge != null && _welcomeBadge.gameObject.activeSelf && _subtitle != null
            && _welcomeBadge.TryGetComponent(out CanvasGroup badgeGroup) && _subtitle.TryGetComponent(out CanvasGroup subGroup))
            badgeGroup.alpha = subGroup.alpha;
        UpdateScrollbarVisibility();
    }

    // Barre de défilement visible seulement si la liste dépasse la zone visible. On joue sur la TRANSPARENCE (CanvasGroup),
    // pas sur SetActive : en mode « Permanent », le ScrollRect réactive lui-même la barre à chaque image (c'est ce qui la
    // laissait affichée sur les pages courtes).
    private CanvasGroup _scrollbarGroup;

    private void UpdateScrollbarVisibility()
    {
        if (_scroll == null || _scroll.verticalScrollbar == null || _scroll.viewport == null || _content == null) return;
        bool needed = _content.rect.height > _scroll.viewport.rect.height + 1f;
        if (_scrollbarGroup == null)
        {
            _scrollbarGroup = _scroll.verticalScrollbar.GetComponent<CanvasGroup>();
            if (_scrollbarGroup == null) _scrollbarGroup = _scroll.verticalScrollbar.gameObject.AddComponent<CanvasGroup>();
        }
        _scrollbarGroup.alpha = needed ? 1f : 0f;
        _scrollbarGroup.blocksRaycasts = needed;
        _scrollbarGroup.interactable = needed;
    }

    private void Update()
    {
        ModalOpen = DialogOpen || (_dropdown != null && (_dropdown.IsOpen || _dropdown.ClosedFrame == Time.frameCount));
        if (_capturing) { UpdateCapture(); return; }

        // manette (2026-10-28) : B ferme la fenêtre ouverte comme son bouton « Non » / « Annuler »
        if (GameInput.PadBackDown())
        {
            if (_revertOpen) { UndoDisplay(); return; }
            if (_confirmRoot != null && _confirmRoot.activeSelf) { CloseConfirm(); return; }
        }

        if (_revertOpen)
        {
            _revertTimer -= Time.unscaledDeltaTime;
            _revertText.text = Loc.F("Retour automatique à l'ancien affichage dans {0} s", Mathf.CeilToInt(Mathf.Max(0f, _revertTimer)));
            if (_revertTimer <= 0f) UndoDisplay();
            return;
        }

        if (DialogOpen) return;

        // en partie : Échap (ou la touche Pause) referme la page, sauf si une liste vient de se fermer avec cette même frappe
        if (_inGame && (GameInput.BackDown() || GameInput.Down(GameAction.Pause))
            && !(_dropdown != null && (_dropdown.IsOpen || _dropdown.ClosedFrame == Time.frameCount)))
        {
            gameObject.SetActive(false);
            return;
        }

        // raccourcis : PageHaut / PageBas, gâchettes LT / RT (LB / RB changent d'onglet dans le menu principal)
        if (Input.GetKeyDown(KeyCode.PageUp) || GameInput.PadDown(PadButton.LeftTrigger)) Step(-1);
        else if (Input.GetKeyDown(KeyCode.PageDown) || GameInput.PadDown(PadButton.RightTrigger)) Step(+1);
    }

    // ---- notification d'une ligne ------------------------------------------------------------------------------------
    public void OnRowChanged(SettingsRow row)
    {
        RefreshRows();
        if (row != null && row.Def != null && row.Def.affectsDisplay) OpenRevertIfNeeded();
    }

    // Appelé AVANT qu'une ligne change un réglage d'affichage : mémorise l'état précédent (une seule fois).
    public void BeforeDisplayChange(RowDef def)
    {
        if (def == null || !def.affectsDisplay || _hasSnapshot) return;
        _hasSnapshot = true;
        _snapMode = GameSettings.GetInt(GameSettings.DisplayMode);
        _snapResolution = GameSettings.GetString(GameSettings.Resolution);
        _snapMonitor = GameSettings.GetString(GameSettings.Monitor);
    }

    private void OpenRevertIfNeeded()
    {
        if (!_hasSnapshot) return;
        if (Application.isEditor && !AlwaysConfirmDisplay) { _hasSnapshot = false; return; }   // rien ne change dans l'éditeur
        _revertOpen = true;
        _revertTimer = _revertSeconds;
        _revertRoot.SetActive(true);
    }

    private void KeepDisplay()
    {
        _hasSnapshot = false;
        _revertOpen = false;
        _revertRoot.SetActive(false);
        Toast(Loc.T("Affichage conservé"));
    }

    private void UndoDisplay()
    {
        _revertOpen = false;
        _revertRoot.SetActive(false);
        if (_hasSnapshot)
        {
            GameSettings.SetInt(GameSettings.DisplayMode, _snapMode);
            GameSettings.SetString(GameSettings.Resolution, _snapResolution);
            GameSettings.SetString(GameSettings.Monitor, _snapMonitor);
            _hasSnapshot = false;
            Toast(Loc.T("Ancien affichage rétabli"));
        }
        RefreshRows();
    }

    // ---- capture d'une touche -------------------------------------------------------------------------------------
    public void BeginCapture(GameAction action, int slot, SettingsRow row)
    {
        if (DialogOpen) return;
        if (_dropdown != null) _dropdown.Close();
        _capturing = true;
        _capAction = action; _capSlot = slot; _capRow = row;
        _capFrame = Time.frameCount;
        _capPad = slot == SettingsRow.PadSlot;   // colonne Manette : on attend un bouton de manette, quel que soit l'appareil qui a cliqué

        _captureTitle.text = GameInput.ActionLabel(action).ToUpperInvariant();
        _captureHint.text = _capPad
            ? (UnityEngine.InputSystem.Gamepad.current != null ? Loc.T("Appuyez sur un bouton de la manette") : Loc.T("Aucune manette détectée : branchez-en une"))
              + "\n<color=#9C93AE>" + Loc.T("Échap : annuler     Retour arrière : effacer") + "</color>"
            : Loc.T("Appuyez sur une touche ou un bouton de souris") + "\n<color=#9C93AE>" + Loc.T("Échap : annuler     Retour arrière : effacer") + "</color>";
        _captureRoot.SetActive(true);
        if (row != null) row.SetCaptureVisual(slot, true);
    }

    private void CancelCapture()
    {
        if (!_capturing) return;
        _capturing = false;
        if (_captureRoot != null) _captureRoot.SetActive(false);
        if (_capRow != null) _capRow.SetCaptureVisual(-1, false);
        _capRow = null;
    }

    private void UpdateCapture()
    {
        if (Time.frameCount <= _capFrame) return;            // la frappe qui a ouvert la capture ne compte pas
        if (Input.GetMouseButtonDown(0)) { CancelCapture(); return; }
        if (_capPad) { UpdatePadCapture(); return; }
        if (GameInput.PadBackDown()) { CancelCapture(); return; }   // joueur à la manette sur une case clavier : B annule

        GameInput.Capture c = GameInput.PollCapture(out KeyCode key);
        if (c == GameInput.Capture.None) return;

        if (c == GameInput.Capture.Cancel) { CancelCapture(); return; }

        KeyCode assigned = c == GameInput.Capture.Clear ? KeyCode.None : key;
        KeyCode previous = InputBindings.Get(_capAction, _capSlot);
        InputBindings.RebindResult r = InputBindings.Rebind(_capAction, _capSlot, assigned);
        GameAction action = _capAction;
        CancelCapture();

        if (c == GameInput.Capture.Clear && !r.applied)
        {
            Toast(Loc.F("Impossible : « {0} » doit garder au moins une touche", GameInput.ActionLabel(action)));
        }
        else if (r.blocked)
        {
            Toast(Loc.F("« {0} » est la seule touche de « {1} » : libérez-la d'abord", GameInput.KeyLabel(key), GameInput.ActionLabel(r.displaced)));
        }
        else if (r.hasDisplaced)
        {
            if (previous != KeyCode.None)
                Toast(Loc.F("« {0} » était utilisée par « {1} » : elles échangent leurs touches (« {2} »)", GameInput.KeyLabel(key), GameInput.ActionLabel(r.displaced), GameInput.KeyLabel(previous)));
            else
                Toast(Loc.F("« {0} » était utilisée par « {1} » : elle lui est retirée", GameInput.KeyLabel(key), GameInput.ActionLabel(r.displaced)));
        }
        else if (r.applied && c == GameInput.Capture.Key)
        {
            Toast(Loc.F("« {0} » : {1}", GameInput.ActionLabel(action), GameInput.KeyLabel(key)));
        }
        RefreshRows();
    }

    // AJOUTÉ (2026-10-28, session manette) - un bouton de manette par action (InputBindings.RebindPad) ; Échap annule,
    // Retour arrière / Suppr vide la case (l'action n'a alors plus de bouton de manette).
    private void UpdatePadCapture()
    {
        if (Input.GetKeyDown(KeyCode.Escape)) { CancelCapture(); return; }
        if (Input.GetKeyDown(KeyCode.Backspace) || Input.GetKeyDown(KeyCode.Delete))
        {
            InputBindings.RebindPad(_capAction, PadButton.None);
            CancelCapture();
            RefreshRows();
            return;
        }
        if (!GameInput.PollPadCapture(out PadButton button)) return;

        GameAction action = _capAction;
        PadButton previous = InputBindings.GetPad(action);
        GameAction? displaced = InputBindings.RebindPad(action, button);
        CancelCapture();

        if (displaced.HasValue && previous != PadButton.None)
            Toast(Loc.F("« {0} » était utilisé par « {1} » : ils échangent leurs boutons (« {2} »)", GameInput.PadLabel(button), GameInput.ActionLabel(displaced.Value), GameInput.PadLabel(previous)));
        else if (displaced.HasValue)
            Toast(Loc.F("« {0} » était utilisé par « {1} » : il lui est retiré", GameInput.PadLabel(button), GameInput.ActionLabel(displaced.Value)));
        else
            Toast(Loc.F("« {0} » : {1}", GameInput.ActionLabel(action), GameInput.PadLabel(button)));
        RefreshRows();
    }

    // ---- pied de page ---------------------------------------------------------------------------------------------
    private void AskResetPage()
    {
        CategoryDef cat = _cats[_index];
        Confirm(Loc.F("RÉINITIALISER « {0} » ?", cat.title), Loc.T("Les réglages de cette page reprennent leur valeur d'origine"), Loc.T("Réinitialiser"), () =>
        {
            SettingsSchema.ResetCategory(cat);
            RefreshRows();
            Toast(Loc.F("Page « {0} » réinitialisée", cat.title));
        });
    }

    private void AskResetAll()
    {
        Confirm(Loc.T("TOUT RÉINITIALISER ?"), Loc.T("Tous les réglages et toutes les touches reprennent leur valeur d'origine"), Loc.T("Tout réinitialiser"), () =>
        {
            GameSettings.ResetAll();
            ShowCategory(_index, 0, true);
            Toast(Loc.T("Tous les paramètres ont été réinitialisés"));
        });
    }

    private void AskQuit()
    {
        if (_inGame) { gameObject.SetActive(false); return; }
        if (_onFirstLaunchStart != null && _langStep) { EndLanguageStep(); return; }
        if (_onFirstLaunchStart != null) { Action start = _onFirstLaunchStart; ExitFirstLaunch(); start(); return; }
        // CORRIGÉ (2026-10-18, diagnostic complet - audit §9 "formulation maladroite") - "La partie en cours de
        // préparation sera fermée" était une tournure passive et confuse pour un simple message de confirmation
        // de fermeture du jeu depuis le menu.
        // Déjà confirmé ici : QuitNow() ferme sans rouvrir la fenêtre de confirmation d'Alt+F4 (voir QuitConfirm).
        Confirm(Loc.T("QUITTER LE JEU ?"), Loc.T("Le jeu va se fermer. Vos réglages sont enregistrés."), Loc.T("Quitter"), QuitConfirm.QuitNow);
    }

    private void Confirm(string title, string body, string yesLabel, Action onYes)
    {
        if (DialogOpen) return;
        if (_dropdown != null) _dropdown.Close();
        _confirmTitle.text = title;
        _confirmBody.text = body;
        _confirmYesText.text = yesLabel;
        _confirmAction = onYes;
        _confirmRoot.SetActive(true);
    }

    private void CloseConfirm()
    {
        _confirmAction = null;
        _confirmRoot.SetActive(false);
    }

    // ---- message court -------------------------------------------------------------------------------------------
    public void Toast(string message)
    {
        if (_toastGroup == null) return;
        _toastText.text = message;
        if (_toast != null) StopCoroutine(_toast);
        _toast = StartCoroutine(ToastRoutine());
    }

    private IEnumerator ToastRoutine()
    {
        _toastGroup.alpha = 0f;
        float t = 0f;
        while (t < 0.15f) { t += Time.unscaledDeltaTime; _toastGroup.alpha = t / 0.15f; yield return null; }
        _toastGroup.alpha = 1f;
        yield return new WaitForSecondsRealtime(3.2f);
        t = 0f;
        while (t < 0.5f) { t += Time.unscaledDeltaTime; _toastGroup.alpha = 1f - t / 0.5f; yield return null; }
        _toastGroup.alpha = 0f;
    }
}
