using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Sélecteur de mode de jeu de la page Accueil du menu principal (juste au-dessus de JOUER) : deux flèches, le nom du mode,
// sa description et le meilleur résultat. Le choix est mémorisé (GameModes.Current) et lu au lancement d'une partie.
// Un mode verrouillé (Ruée de boss sans progression en Classique) reste consultable : son nom est grisé, la condition
// s'affiche à la place de la description et le bouton JOUER est désactivé tant qu'il est sélectionné.
// Ajouter un mode = une valeur dans GameMode + une entrée dans GameModes.Info / IsUnlocked : rien à changer ici.
public class GameModeSelector : MonoBehaviour
{
    [SerializeField] private Button _leftButton;
    [SerializeField] private Button _rightButton;
    [SerializeField] private TextMeshProUGUI _modeLabelText;   // « MODE DE JEU »
    [SerializeField] private TextMeshProUGUI _nameText;
    [SerializeField] private TextMeshProUGUI _descriptionText;
    [SerializeField] private TextMeshProUGUI _recordText;
    [SerializeField] private RectTransform _punchTarget;      // élément qui « rebondit » au changement de mode
    [Tooltip("Bouton JOUER du menu : désactivé tant qu'un mode verrouillé est sélectionné.")]
    [SerializeField] private Button _playButton;

    [SerializeField] private Color _nameColor = new Color(1f, 0.79f, 0.30f, 1f);
    [SerializeField] private Color _lockedColor = new Color(0.6f, 0.58f, 0.55f, 1f);
    [SerializeField] private float _punchDuration = 0.25f;
    [SerializeField] private float _punchScale = 1.08f;

    private Coroutine _punchRoutine;

    // AJOUTÉ (2026-10-20, carrousel de difficulté) - le "meilleur temps" du Classique dépend maintenant du palier
    // (voir RefreshRecord) : sans repoller, changer de palier via le carrousel (un script séparé, sans référence
    // directe vers celui-ci - même principe de découplage que DifficultySelector/GameModeSelector déjà en place)
    // laisserait ce texte affiché sur l'ancien palier jusqu'au prochain changement de MODE. Polling léger, même
    // style que DifficultySelector.Update() juste à côté.
    private DifficultyTier _lastSeenTier;
    private bool _lastNoHero;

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

    private void OnEnable()
    {
        GameModes.EnsureCurrentIsAvailable(CurrentData());
        _lastSeenTier = DifficultyTiers.Current;
        Refresh(animate: false);
        Loc.Changed += OnLanguageChanged;
    }

    private void OnDisable() => Loc.Changed -= OnLanguageChanged;

    private void Update()
    {
        if (Tutorial.NoHeroYet != _lastNoHero) Refresh(animate: false);
        if (DifficultyTiers.Current != _lastSeenTier)
        {
            _lastSeenTier = DifficultyTiers.Current;
            Refresh(animate: false);
        }
    }

    private void OnLanguageChanged() => Refresh(animate: false);

    private static SaveData CurrentData()
    {
        return MetaProgressionManager.Instance != null ? MetaProgressionManager.Instance.Data : null;
    }

    private void Step(int direction)
    {
        // MODIFIÉ (2026-10-18, diagnostic complet - décision "modes de jeu") - saute tout mode non commercialisé
        // (GameModes.IsShippable, ex: Choc des titans) : le joueur ne peut plus s'y arrêter en tournant les
        // flèches, sans rien retirer du code/des données qui le sous-tendent. Boucle bornée à `count` tours pour
        // rester sûr même si, un jour, TOUS les modes devenaient non commercialisés par erreur.
        // MODIFIÉ (2026-11-14) - ordre d'affichage (GameModes.SelectorOrder) au lieu de l'ordre de l'enum, qui est figé par
        // les sauvegardes : l'Escarmouche, jouable dès la 1re partie, vient juste après le Classique.
        GameMode[] order = GameModes.SelectorOrder;
        int count = order.Length;
        int next = System.Array.IndexOf(order, GameModes.Current);
        if (next < 0) next = 0;
        for (int i = 0; i < count; i++)
        {
            next = (next + direction + count) % count;
            if (GameModes.IsShippable(order[next])) break;
        }
        GameModes.Current = order[next];
        Refresh(animate: true);
    }

    private void Refresh(bool animate)
    {
        SaveData data = CurrentData();
        GameMode mode = GameModes.Current;
        GameModes.ModeInfo info = GameModes.Info(mode, data);
        bool unlocked = GameModes.IsUnlocked(mode, data);
        // MODIFIÉ (2026-10-29) - un mode débloqué peut encore être bloqué par la difficulté choisie (palier pas encore
        // débloqué, ou Sans fin sans victoire dans ce palier) : bouton Jouer grisé et raison à la place de la description.
        string blocked = GameModes.BlockReason(mode, DifficultyTiers.Current, data);
        // 1er lancement : Jouer reste grisé tant qu'aucun héros n'est choisi (didacticiel).
        if (blocked.Length == 0 && Tutorial.NoHeroYet) blocked = Loc.T("Sélectionnez d'abord un personnage");
        _lastNoHero = Tutorial.NoHeroYet;

        if (_nameText != null)
        {
            _nameText.text = info.name;
            _nameText.color = blocked.Length == 0 ? _nameColor : _lockedColor;
            _nameText.fontStyle |= FontStyles.Bold;   // (2026-12-06, demande utilisateur) nom du mode en gras, comme la difficulté
            _nameText.fontSize = 46f;                  // (2026-12-06) 53 -> 46 : textes trop collés au-dessus/au-dessous
        }
        if (_descriptionText != null) _descriptionText.text = blocked.Length > 0 ? blocked : info.description;
        RefreshRecord(mode, data, unlocked);

        // Un mode verrouillé ne peut pas être lancé.
        if (_playButton != null)
        {
            _playButton.interactable = blocked.Length == 0;
            // MODIFIÉ (2026-12-05, retour utilisateur : « le bouton Jouer se met trop transparent ») - bloqué, il s'assombrit
            // (comme le bouton Sélectionner d'un personnage déjà choisi) au lieu de devenir transparent.
            CanvasGroup group = _playButton.GetComponent<CanvasGroup>();
            if (group != null) group.alpha = 1f;
            ColorBlock cb = _playButton.colors;
            cb.disabledColor = new Color(0.42f, 0.40f, 0.38f, 1f);
            _playButton.colors = cb;
        }

        bool multiple = GameModes.Count > 1;
        if (_leftButton != null) _leftButton.gameObject.SetActive(multiple);
        if (_rightButton != null) _rightButton.gameObject.SetActive(multiple);

        // (2026-12-05) plus de rebond du nom au changement de mode (retour utilisateur : pas d'effet rebond au clic)

    }

    private static string Clock(float seconds)
    {
        int total = Mathf.FloorToInt(seconds);
        return TimeText.Clock(total / 60, total % 60);
    }

    private void RefreshRecord(GameMode mode, SaveData data, bool unlocked)
    {
        if (_recordText == null) return;
        if (data == null || !unlocked) { _recordText.text = ""; return; }

        switch (mode)
        {
            case GameMode.Endless:
                _recordText.text = data.bestEndlessTime > 0f
                    ? Loc.F("Meilleur : {0}  ·  {1} boss", Clock(data.bestEndlessTime), data.bestEndlessBossKills)
                    : Loc.T("Aucune partie sans fin jouée");
                break;
            case GameMode.BossRush:
                _recordText.text = data.rushRuns > 0
                    ? Loc.F("Meilleur : {0}/{1} boss  ·  {2} {3}", data.rushBestBossKills, GameModes.RushBossCount(data), data.rushWins, GameModes.Plural(data.rushWins, "victoire", "victoires"))
                    : Loc.T("Aucune ruée jouée");
                break;
            case GameMode.Titans:
                _recordText.text = data.titansRuns > 0
                    ? (data.titansBestTime > 0f
                        ? Loc.F("Meilleur temps : {0}  ·  {1} {2}", Clock(data.titansBestTime), data.titansWins, GameModes.Plural(data.titansWins, "victoire", "victoires"))
                        : Loc.F("Meilleur : {0}/3 titans  ·  aucune victoire", data.titansBestBossKills))
                    : Loc.T("Aucune partie jouée");
                break;
            case GameMode.Skirmish:
                _recordText.text = data.skirmishRuns > 0
                    ? Loc.F("Record d'éliminations : {0}  ·  {1} {2}", Loc.Int(data.skirmishBestKills), data.skirmishWins, GameModes.Plural(data.skirmishWins, "victoire", "victoires"))
                    : Loc.T("Aucune escarmouche jouée");
                break;
            default:
            {
                // MODIFIÉ (2026-10-20, carrousel de difficulté - "il faut aussi adapter le 'meilleur temps' par
                // difficulté, parce que c'est pas le même pour tous") - record désormais propre à CHAQUE palier
                // (voir MetaProgressionManager.GetBestTime) plutôt qu'un seul temps toutes difficultés confondues.
                float best = MetaProgressionManager.Instance != null ? MetaProgressionManager.Instance.GetBestTime(DifficultyTiers.Current) : 0f;
                _recordText.text = best > 0f ? Loc.F("Meilleur temps : {0}", Clock(best)) : "";
                break;
            }
        }
    }

    private IEnumerator Punch()
    {
        RectTransform target = _punchTarget != null ? _punchTarget : (RectTransform)transform;
        float t = 0f;
        while (t < _punchDuration)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / _punchDuration);
            float bump = Mathf.Sin(k * Mathf.PI);                       // 0 -> 1 -> 0
            float s = 1f + (_punchScale - 1f) * bump;
            target.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        target.localScale = Vector3.one;
        _punchRoutine = null;
    }
}
