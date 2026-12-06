using TMPro;
using UnityEngine;
using UnityEngine.UI;

// AJOUTÉ (2026-10-28, retour utilisateur : "faire un écran de validation de quitter si un joueur Alt + F4 par erreur") -
// Alt+F4 ou la croix de la fenêtre ne ferment plus le jeu directement : Application.wantsToQuit est refusé une première
// fois et cette fenêtre demande confirmation, partout (menus et partie). En partie, le jeu passe d'abord en pause
// (menu Pause ouvert derrière la fenêtre) : annuler ramène le joueur sur le menu Pause, jamais en plein combat.
// Les fermetures DÉJÀ confirmées (bouton Quitter des Paramètres) passent par QuitNow(), sans seconde question.
// Fenêtre construite par Aether > Rebuild Quit Confirm Dialog (même style que les fenêtres de la page Paramètres) et
// chargée depuis Resources ; elle vit hors scène (DontDestroyOnLoad), au-dessus de toute autre interface.
public class QuitConfirm : MonoBehaviour
{
    [SerializeField] private GameObject _dialogRoot;
    [SerializeField] private TextMeshProUGUI _title;
    [SerializeField] private TextMeshProUGUI _body;
    [SerializeField] private TextMeshProUGUI _yesText;
    [SerializeField] private TextMeshProUGUI _noText;
    [SerializeField] private Button _yes;
    [SerializeField] private Button _no;

    private const string ResourcePath = "UI/QuitConfirmDialog";

    private static QuitConfirm _instance;
    // Lu seulement dans un jeu compilé (#if !UNITY_EDITOR de OnWantsToQuit) : l'avertissement CS0414 de l'éditeur est faux.
#pragma warning disable CS0414
    private static bool _quitConfirmed;
#pragma warning restore CS0414

    public static bool IsOpen => _instance != null && _instance._dialogRoot != null && _instance._dialogRoot.activeSelf;
    public static int ClosedFrame { get; private set; } = -1;   // le B qui ferme la fenêtre ne doit pas aussi reprendre la partie

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _instance = null;
        _quitConfirmed = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        Application.wantsToQuit -= OnWantsToQuit;
        Application.wantsToQuit += OnWantsToQuit;
    }

    private static bool OnWantsToQuit()
    {
#if UNITY_EDITOR
        return true;   // arrêt du Play dans l'éditeur : jamais bloqué (tester avec QuitConfirm.Show())
#else
        if (_quitConfirmed) return true;
        Show();
        return false;
#endif
    }

    // Ferme le jeu sans demander (fermeture déjà confirmée ailleurs).
    public static void QuitNow()
    {
        _quitConfirmed = true;
        GameSettings.Flush();
        InputBindings.Flush();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    public static void Show()
    {
        if (_instance == null)
        {
            GameObject prefab = Resources.Load<GameObject>(ResourcePath);
            if (prefab == null) { QuitNow(); return; }   // fenêtre introuvable : ne jamais empêcher de quitter
            GameObject go = Instantiate(prefab);
            go.name = "QuitConfirm";
            DontDestroyOnLoad(go);
            _instance = go.GetComponent<QuitConfirm>();
            _instance._yes.onClick.AddListener(QuitNow);
            _instance._no.onClick.AddListener(_instance.Close);
        }
        _instance.Open();
    }

    private void Open()
    {
        // En partie : pause d'abord (le menu Pause s'ouvre derrière), sauf si le jeu est déjà arrêté (pause, choix de
        // carte, écran de fin).
        bool inRun = GameManager.Instance != null && !GameManager.Instance.IsGameOver;
        if (inRun && !GameManager.Instance.IsPaused) GameManager.Instance.TogglePause();

        _title.text = Loc.T("QUITTER LE JEU ?");
        // MODIFIÉ (2026-11-11, retour utilisateur : "quand on quitte sous Alt F4, c'est quand même écrit que ça sauvegarde les
        // paramètres choisis, alors qu'on n'était pas forcément dans la page des paramètres, enlève ce message") - hors partie,
        // plus de message : la fenêtre se resserre sur le titre et les boutons.
        _body.text = inRun ? Loc.T("Votre partie en cours sera perdue") : "";
        ApplyLayout(inRun);
        _yesText.text = Loc.T("Quitter");
        _noText.text = Loc.T("Annuler");
        _dialogRoot.SetActive(true);
    }

    // Fenêtre sans message : 90 px de moins en hauteur, titre et boutons gardent leur distance aux bords.
    private const float NoBodyShrink = 90f;
    private bool _layoutCached;
    private Vector2 _boxSize, _titlePos, _yesPos, _noPos;

    private void ApplyLayout(bool withBody)
    {
        RectTransform box = _title.rectTransform.parent as RectTransform;
        RectTransform yes = (RectTransform)_yes.transform, no = (RectTransform)_no.transform;
        if (!_layoutCached)
        {
            _layoutCached = true;
            _boxSize = box.sizeDelta;
            _titlePos = _title.rectTransform.anchoredPosition;
            _yesPos = yes.anchoredPosition;
            _noPos = no.anchoredPosition;
        }
        float half = withBody ? 0f : NoBodyShrink * 0.5f;
        box.sizeDelta = _boxSize - new Vector2(0f, half * 2f);
        _title.rectTransform.anchoredPosition = _titlePos - new Vector2(0f, half);
        yes.anchoredPosition = _yesPos + new Vector2(0f, half);
        no.anchoredPosition = _noPos + new Vector2(0f, half);
        _body.gameObject.SetActive(withBody);
    }

    private void Close()
    {
        _dialogRoot.SetActive(false);
        ClosedFrame = Time.frameCount;
    }

    private void Update()
    {
        if (!_dialogRoot.activeSelf) return;
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) QuitNow();
        else if (GameInput.BackDown()) Close();   // Échap / B : annuler
    }
}
