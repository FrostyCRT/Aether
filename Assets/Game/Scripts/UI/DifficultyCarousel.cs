using TMPro;
using UnityEngine;
using UnityEngine.UI;

// SÉLECTEUR DE DIFFICULTÉ de l'Accueil (Classique, Sans fin, Ruée de boss) : flèches ‹ › + libellé « DIFFICULTÉ » + nom du palier.
//
// Historique : 2026-10-20 carrousel avec aperçu (dégradé de ciel), 2026-12-02 diorama 3D, 2026-12-04 emblème peint.
// REFAIT (2026-12-04, retour utilisateur : « il faut que ça reste dans la DA, pas besoin d'une image ni d'indicateur de
// multiplicateur ») - plus aucune image : le FOND de l'Accueil montre déjà le palier (jour / crépuscule / nuit, voir
// MenuBackgroundController). Ce composant n'est plus qu'une ligne de texte posée sur la même pastille que le mode de jeu,
// au-dessus de lui (bloc de lancement unique, en bas de l'écran, le décor reste libre). Le nom prend la couleur du palier
// (or / orange / violet clair).
//
// Paliers Violent et Apocalyptique débloqués par une victoire dans le palier précédent (2026-10-29) : nom grisé + petit
// cadenas collé à gauche du nom ; le bouton Jouer est grisé et la raison s'affiche sous le mode (GameModes.BlockReason).
public class DifficultyCarousel : MonoBehaviour
{
    [SerializeField] private Button _leftButton;
    [SerializeField] private Button _rightButton;
    [SerializeField] private TextMeshProUGUI _tierNameText;
    [SerializeField] private TextMeshProUGUI _labelText;          // « DIFFICULTÉ »
    [Tooltip("Comme DifficultySelector._contentRoot : seule la racine (ce composant) doit rester active en permanence pour que Update() continue de tourner et puisse réafficher ce contenu plus tard.")]
    [SerializeField] private GameObject _contentRoot;
    [Tooltip("Pastille du mode de jeu (ModeSelector/Pill), agrandie vers le haut de _pillExtension quand la difficulté est affichée.")]
    [SerializeField] private RectTransform _sharedPill;
    [SerializeField] private float _pillExtension = 84f;
    private bool _pillSynced;

    [Tooltip("Couleur du nom par palier : Modéré, Violent, Apocalyptique.")]
    [SerializeField] private Color[] _tierColors =
    {
        new Color(1f, 0.79f, 0.30f, 1f),
        new Color(1f, 0.56f, 0.26f, 1f),
        new Color(0.74f, 0.60f, 1f, 1f),
    };

    [SerializeField] private Sprite _lockIcon;
    [SerializeField] private Color _lockedColor = new Color(0.6f, 0.58f, 0.55f, 1f);
    private Image _lock;

    private void Awake()
    {
        if (_leftButton != null)
        {
            _leftButton.onClick.RemoveAllListeners();
            _leftButton.onClick.AddListener(() => Step(-1));
        }
        if (_rightButton != null)
        {
            _rightButton.onClick.RemoveAllListeners();
            _rightButton.onClick.AddListener(() => Step(1));
        }
    }

    // Réécrit aussi au changement de langue (voir correctif du 2026-11-21 : nom resté dans l'ancienne langue).
    private void OnEnable() { Refresh(); Loc.Changed += Refresh; }
    private void OnDisable() => Loc.Changed -= Refresh;

    // Polling léger : ce sélecteur n'a de sens que pour les modes dont le palier a un vrai effet de jeu.
    private void Update()
    {
        if (_contentRoot == null) return;
        bool shouldShow = GameModes.UsesDifficultyTier;
        if (_contentRoot.activeSelf != shouldShow || !_pillSynced)
        {
            _contentRoot.SetActive(shouldShow);
            // la pastille du mode s'agrandit vers le haut pour accueillir la difficulté (un seul bloc de lancement)
            if (_sharedPill != null) _sharedPill.offsetMax = new Vector2(_sharedPill.offsetMax.x, shouldShow ? _pillExtension : 0f);
            _pillSynced = true;
            if (shouldShow) Refresh();
        }
    }

    // AJOUTÉ (2026-12-05, retour utilisateur : « met un délai de 1 s avant de pouvoir réappuyer sur la flèche pour changer ») -
    // le fond change en fondu : on laisse le temps de le voir avant le palier suivant.
    private const float StepCooldown = 1f;
    private float _nextStepTime;

    private void Step(int direction)
    {
        if (Time.unscaledTime < _nextStepTime) return;
        _nextStepTime = Time.unscaledTime + StepCooldown;
        int count = System.Enum.GetValues(typeof(DifficultyTier)).Length;
        // MODIFIÉ (2026-12-06, retour utilisateur : ‹ sur Modéré menait à Apocalyptique, pas intuitif) - plus de tour
        // complet : les flèches s'arrêtent aux bouts et la flèche du bout atteint est grisée (RefreshArrows).
        int next = Mathf.Clamp((int)DifficultyTiers.Current + direction, 0, count - 1);
        if (next == (int)DifficultyTiers.Current) return;
        DifficultyTiers.Current = (DifficultyTier)next;
        Refresh();
    }

    private void Refresh()
    {
        DifficultyTier tier = DifficultyTiers.Current;
        bool locked = !GameModes.IsTierUnlocked(tier);
        int last = System.Enum.GetValues(typeof(DifficultyTier)).Length - 1;
        SetArrow(_leftButton, (int)tier > 0);
        SetArrow(_rightButton, (int)tier < last);

        if (_labelText != null) _labelText.text = Loc.T("DIFFICULTÉ");
        if (_tierNameText == null) return;

        _tierNameText.text = DifficultyTiers.TierName(tier);
        int i = (int)tier;
        Color c = _tierColors != null && i < _tierColors.Length ? _tierColors[i] : Color.white;
        _tierNameText.color = locked ? _lockedColor : c;

        EnsureLock();
        if (_lock != null) _lock.gameObject.SetActive(locked);
    }

    // Cadenas collé à gauche du nom, quelle que soit sa longueur (11 langues) : mesuré sur le texte réellement affiché
    // (textBounds), pas sur GetPreferredValues (faux tant que le texte n'a pas été reconstruit).
    private void LateUpdate()
    {
        if (_lock == null || !_lock.gameObject.activeInHierarchy) return;
        Bounds b = _tierNameText.textBounds;
        if (b.size.x <= 0f) return;
        _lock.rectTransform.anchoredPosition = new Vector2(b.min.x - 20f, b.center.y + 1f);
    }

    // Flèche du bout atteint : grisée et inactive (teinte « désactivé » du bouton, en gris franc).
    private static void SetArrow(Button b, bool enabled)
    {
        if (b == null) return;
        ColorBlock cb = b.colors;
        cb.disabledColor = new Color(0.42f, 0.42f, 0.42f, 0.55f);
        b.colors = cb;
        b.interactable = enabled;
    }

    private void EnsureLock()
    {
        if (_lock != null || _lockIcon == null) return;
        var go = new GameObject("Lock", typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)go.transform;
        rt.SetParent(_tierNameText.rectTransform, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(30f, 30f);
        _lock = go.GetComponent<Image>();
        _lock.sprite = _lockIcon;
        _lock.preserveAspect = true;
        _lock.color = _lockedColor;
        _lock.raycastTarget = false;
    }
}
