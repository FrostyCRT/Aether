using TMPro;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.UI;
public class MainMenuManager : MonoBehaviour
{
    [Header("Panels")]
    [SerializeField] private GameObject _upgradesPanel;
    [SerializeField] private GameObject _menuPanel;
    [SerializeField] private GameObject _settingsPanel;
    [SerializeField] private GameObject _characterSelectPanel;
    // AJOUTE - panel de la nouvelle page Reputation
    [SerializeField] private GameObject _reputationPanel;

    [Header("Onglets (rubans)")]
    [SerializeField] private Image _upgradesTabImage;
    [SerializeField] private Image _menuTabImage;
    [SerializeField] private Image _settingsTabImage;
    [SerializeField] private Image _characterSelectTabImage;
    // AJOUTE - onglet correspondant
    [SerializeField] private Image _reputationTabImage;

    private static readonly Color _activeTabColor = Color.white;
    private static readonly Color _inactiveTabColor = new Color(0.7f, 0.7f, 0.7f, 1f);
    private static readonly Vector3 _activeTabScale = new Vector3(1.08f, 1.08f, 1f);
    private static readonly Vector3 _inactiveTabScale = Vector3.one;
    [SerializeField] private AudioMixer _mainAudioMixer;
    private MenuTabBarFX _tabBarFX;
    private bool _firstShow = true;

    // AJOUTÉ (2026-10-02) - page actuellement affichée. Cliquer sur l'onglet de la page où l'on est DÉJÀ ne doit rien
    // refaire : avant, ShowPanel() désactivait puis réactivait ce même panneau, ce qui relançait toutes ses animations
    // d'ouverture (OnEnable) alors que rien n'avait changé.
    private GameObject _currentPanel;
    public GameObject CurrentPanel => _currentPanel;
    // AJOUTÉ (2026-11-16, didacticiel) - racine de l'interface du menu (le didacticiel y cherche les éléments à mettre en lumière).
    public Transform CanvasRoot => _menuPanel != null ? _menuPanel.transform.parent : null;
    public GameObject UpgradesPanelObject => _upgradesPanel;
    public GameObject MenuPanelObject => _menuPanel;
    public GameObject SettingsPanelObject => _settingsPanel;
    public GameObject CharacterSelectPanelObject => _characterSelectPanel;
    public GameObject ReputationPanelObject => _reputationPanel;

    // AJOUTÉ (2026-11-08) - bouton œil « contemplation » (voir MenuViewMode).
    private MenuViewMode _viewMode;

    // AJOUTE (2026-09-26) - barre de navigation dynamique (survol / appui / clic animés + liseré doré qui glisse) :
    // MenuTabBarFX est ajouté tout seul sur le parent des onglets, aucun objet à poser dans la scène.
    private void Awake()
    {
        // AJOUTÉ (2026-12-05) - filet de sécurité : le menu ne doit jamais tourner avec le temps figé (un écran de fin ou une pause
        // qui gèle Time.timeScale pendant le chargement asynchrone figeait les animations de l'Accueil).
        Time.timeScale = 1f;
        Image[] tabs = { _upgradesTabImage, _menuTabImage, _settingsTabImage, _characterSelectTabImage, _reputationTabImage };
        Transform bar = null;
        foreach (Image t in tabs)
        {
            if (t != null) { bar = t.transform.parent; break; }
        }
        if (bar == null) return;

        _tabBarFX = bar.GetComponent<MenuTabBarFX>();
        if (_tabBarFX == null) _tabBarFX = bar.gameObject.AddComponent<MenuTabBarFX>();
        _tabBarFX.Init(tabs);
    }

    private void Start()
    {
        ShowPanel(_menuPanel);
        if (_menuPanel != null && _menuPanel.transform.parent is RectTransform canvasRect)
        {
            _viewMode = gameObject.AddComponent<MenuViewMode>();
            Transform bar = _tabBarFX != null ? _tabBarFX.transform : null;
            _viewMode.Init(this, canvasRect, bar);
        }
        MenuTutorial.Install(this);   // didacticiel (2026-11-16) : visite guidée au 1er lancement, bouton « ? » de l'Accueil
        UnlockToast.TryShow(CanvasRoot as RectTransform);   // progression du déblocage de Kael / Lyra des dernières parties (2026-12-24)
    }

    // ---- manette (2026-10-28) ------------------------------------------------------------------------------------
    // LB / RB : onglet précédent / suivant, dans l'ordre de la barre (Compétences, Personnages, Accueil, Réputation,
    // Paramètres). En attente tant qu'une fenêtre est ouverte (confirmation des Paramètres, fenêtre Quitter).
    private void Update()
    {
        int dir = GameInput.PadDown(PadButton.LeftShoulder) ? -1 : GameInput.PadDown(PadButton.RightShoulder) ? 1 : 0;
        if (dir == 0 || SettingsPage.ModalOpen || SettingsPage.FirstLaunchOpen || QuitConfirm.IsOpen || GrimoireUI.IsOpen || TutorialOverlay.IsShowing) return;   // + fenêtre du Grimoire (2026-11-15), didacticiel (2026-11-16)

        GameObject[] order = { _upgradesPanel, _characterSelectPanel, _menuPanel, _reputationPanel, _settingsPanel };
        int i = System.Array.IndexOf(order, _currentPanel);
        if (i < 0) return;
        for (int step = 1; step < order.Length; step++)
        {
            GameObject next = order[(i + dir * step + order.Length * step) % order.Length];
            if (next == null) continue;
            ShowPanel(next);
            return;
        }
    }
    public void ShowPanel(GameObject panel)
    {
        if (_viewMode != null && _viewMode.Active) _viewMode.Exit();
        if (panel == null) return;

        // Déjà sur cette page (et elle est bien affichée) : on ne touche à rien, elle garde son état et ses animations.
        if (panel == _currentPanel && panel.activeInHierarchy) return;
        // AJOUTÉ (2026-10-29) - apparition différée de la page (décor seul, puis contenu en fondu), voir MenuPageReveal.
        if (_currentPanel != null) Reveal(_currentPanel).OnLeave();
        _currentPanel = panel;

        _upgradesPanel.SetActive(false);
        _menuPanel.SetActive(false);
        _settingsPanel.SetActive(false);
        _characterSelectPanel.SetActive(false);
        // AJOUTE
        if (_reputationPanel != null) _reputationPanel.SetActive(false);

        panel.SetActive(true);
        Reveal(panel).OnEnter();
        SetTabState(_upgradesTabImage, panel == _upgradesPanel);
        SetTabState(_menuTabImage, panel == _menuPanel);
        SetTabState(_settingsTabImage, panel == _settingsPanel);
        SetTabState(_characterSelectTabImage, panel == _characterSelectPanel);
        // AJOUTE
        SetTabState(_reputationTabImage, panel == _reputationPanel);

        if (_tabBarFX != null)
        {
            Image activeTab = panel == _upgradesPanel ? _upgradesTabImage
                : panel == _menuPanel ? _menuTabImage
                : panel == _settingsPanel ? _settingsTabImage
                : panel == _characterSelectPanel ? _characterSelectTabImage
                : panel == _reputationPanel ? _reputationTabImage : null;
            if (activeTab != null) _tabBarFX.SetActiveTab(activeTab.rectTransform, _firstShow);
        }
        _firstShow = false;
    }

    private static MenuPageReveal Reveal(GameObject panel)
    {
        return panel.TryGetComponent(out MenuPageReveal reveal) ? reveal : panel.AddComponent<MenuPageReveal>();
    }

    // Lancement d'une partie (changement de scène) : la page affichée est quittée, son minuteur démarre.
    private void OnDestroy()
    {
        if (_currentPanel != null && _currentPanel.TryGetComponent(out MenuPageReveal reveal)) reveal.OnLeave();
    }

    private void SetTabState(Image tabImage, bool isActive)
    {
        if (tabImage == null) return;

        MenuTabAnimator animator = tabImage.GetComponent<MenuTabAnimator>();
        if (animator != null)
        {
            animator.SetActiveState(isActive, _firstShow);
            return;
        }

        tabImage.color = isActive ? _activeTabColor : _inactiveTabColor;
        tabImage.rectTransform.localScale = isActive ? _activeTabScale : _inactiveTabScale;
    }
    public void ShowUpgrades() => ShowPanel(_upgradesPanel);
    public void ShowMenu() => ShowPanel(_menuPanel);
    public void ShowSettings() => ShowPanel(_settingsPanel);
    public void ShowCharacterSelect() => ShowPanel(_characterSelectPanel);
    // AJOUTE
    public void ShowReputation() => ShowPanel(_reputationPanel);
    public void PlayGame()
    {
        // Un mode verrouillé (ex. Ruée de boss sans progression en Classique) ne se lance pas ; le bouton est déjà grisé
        // par GameModeSelector, ceci couvre un éventuel raccourci clavier.
        SaveData data = MetaProgressionManager.Instance != null ? MetaProgressionManager.Instance.Data : null;
        if (Tutorial.NoHeroYet) return;   // didacticiel : aucun héros choisi, Jouer est grisé
        GameModes.EnsureCurrentIsAvailable(data);
        if (!GameModes.CanPlay(GameModes.Current, DifficultyTiers.Current, data)) return;   // palier verrouillé (2026-10-29)

        // MODIFIE (2026-09-14) - passe par SceneLoader/LoadingScreen (vrai
        // chargement async + retour visuel) au lieu d'un SceneManager.LoadScene
        // brut et synchrone : c'est la transition la plus lourde du jeu (Jeu
        // contient bien plus de systemes/assets que MainMenu), donc celle qui
        // avait le plus besoin d'un vrai chargement asynchrone. Voir
        // SceneLoader.cs.
        SceneLoader.LoadScene("Game");
    }
    public void QuitGame()
    {
        Application.Quit();
    }
}