using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// AJOUTÉ (2026-12-22, demande utilisateur : refaire la page « quitter une partie en cours », restée telle qu'au tout début
// du jeu - fond gris opaque, texte noir, boutons Unity de base). Posé par GameUI.Awake sur AbandonConfirmPanel (enfant de
// PausePanel). Le panneau et son câblage restent ceux de la scène (Échap = fermer, AbandonConfirmReturnToPause rouvre la
// pause) ; ce script l'habille une fois, à sa première ouverture, dans le style du menu pause :
//   - voile sombre : le menu pause reste visible derrière ;
//   - petite fenêtre en parchemin (même image que le cadre de la pause) avec les filets et losanges (BrassFrameBorder) ;
//   - titre « ABANDONNER LA PARTIE ? » (police et matériau du titre PAUSE) ;
//   - ce que le joueur garde : temps, ennemis, or, puis « L'or gagné pendant cette partie est conservé » ;
//   - boutons Abandonner / Continuer = copies du bouton Abandonner de la pause (même plaque, même texte) ; les anciens
//     Oui / Non sont masqués. Continuer est sélectionné d'office (Entrée / manette : pas d'abandon par erreur).
// Ouverture : fondu + léger zoom (0,18 s, temps réel : la partie est en pause).
public class AbandonConfirmStyle : MonoBehaviour
{
    private static readonly Vector2 FrameSize = new Vector2(880f, 470f);
    private const float ButtonScale = 0.86f;
    private const float ButtonCenterX = 215f;

    private RectTransform _frame;
    private CanvasGroup _group;
    private TextMeshProUGUI _title, _stats, _note;
    private Button _continue;
    private bool _built;
    private Coroutine _anim;

    private void Awake() { Build(); }

    private void OnEnable()
    {
        if (!_built) return;
        Refresh();
        if (_continue != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(_continue.gameObject);
        if (_anim != null) StopCoroutine(_anim);
        _anim = StartCoroutine(Open());
    }

    private void OnDisable()
    {
        if (_anim != null) { StopCoroutine(_anim); _anim = null; }
        if (_group != null) _group.alpha = 1f;
        if (_frame != null) _frame.localScale = Vector3.one;
    }

    private void Build()
    {
        if (_built) return;
        Transform pause = transform.parent;
        Transform mainFrame = pause != null ? pause.Find("MainFrame") : null;
        Transform pauseTitle = mainFrame != null ? mainFrame.Find("HeaderRow/TitleText") : null;
        Transform pauseButton = mainFrame != null ? mainFrame.Find("FooterRow/AbandonButton") : null;
        if (mainFrame == null || pauseButton == null) return;   // scène différente : on laisse l'ancienne fenêtre telle quelle

        // voile : le menu pause reste lisible derrière
        Image dim = GetComponent<Image>();
        // projet en espace linéaire : 0,55 n'assombrissait que d'environ 30 %, d'où 0,75
        if (dim != null) { dim.sprite = null; dim.color = new Color(0f, 0f, 0f, 0.75f); dim.raycastTarget = true; }

        // anciens contenus (texte + Oui / Non) masqués : leurs actions sont reprises par les nouveaux boutons
        Button oldYes = null, oldNo = null;
        foreach (Transform c in transform)
        {
            if (c.name == "ButtonOui") oldYes = c.GetComponent<Button>();
            else if (c.name == "ButtonNon") oldNo = c.GetComponent<Button>();
            c.gameObject.SetActive(false);
        }

        _group = GetComponent<CanvasGroup>();
        if (_group == null) _group = gameObject.AddComponent<CanvasGroup>();

        // fenêtre
        Image mainImg = mainFrame.GetComponent<Image>();
        Image frameImg = new GameObject("AbandonFrame", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        _frame = frameImg.rectTransform;
        _frame.SetParent(transform, false);
        _frame.anchorMin = _frame.anchorMax = _frame.pivot = new Vector2(0.5f, 0.5f);
        _frame.sizeDelta = FrameSize;
        _frame.anchoredPosition = Vector2.zero;
        frameImg.sprite = mainImg != null ? mainImg.sprite : null;
        frameImg.color = mainImg != null ? mainImg.color : new Color(0.85f, 0.78f, 0.65f, 1f);
        frameImg.raycastTarget = true;   // un clic dans la fenêtre ne fait rien
        _frame.gameObject.AddComponent<BrassFrameBorder>();

        // titre : même police / matériau que PAUSE
        TMP_Text titleModel = pauseTitle != null ? pauseTitle.GetComponent<TMP_Text>() : null;
        _title = NewText("Title", -92f, 110f, titleModel != null ? titleModel.font : GameFonts.Body, 66f);
        if (titleModel != null) { _title.fontSharedMaterial = titleModel.fontSharedMaterial; _title.color = titleModel.color; }

        // stats + note (police de lecture, contour sombre comme les infos du défi de la pause)
        _stats = NewText("Stats", -205f, 50f, GameFonts.Body, 30f);
        _note = NewText("Note", -255f, 44f, GameFonts.Body, 25f);
        _note.color = new Color(1f, 0.86f, 0.52f, 1f);
        foreach (TextMeshProUGUI t in new[] { _stats, _note })
        {
            Material outlined = HudBar.OutlinedMaterial(t.fontSharedMaterial, GameFonts.Outline(t, 0.22f), new Color32(10, 6, 3, 255));
            if (outlined != null) t.fontSharedMaterial = outlined;
        }

        // boutons : copies du bouton Abandonner de la pause
        Button quit = CloneButton(pauseButton, "QuitButton", -ButtonCenterX, "Abandonner");
        _continue = CloneButton(pauseButton, "ContinueButton", ButtonCenterX, "Continuer");
        quit.onClick.AddListener(() => { if (oldYes != null) oldYes.onClick.Invoke(); else if (GameManager.Instance != null) GameManager.Instance.AbandonRun(); });
        _continue.onClick.AddListener(() => { if (oldNo != null) oldNo.onClick.Invoke(); else gameObject.SetActive(false); });

        _built = true;
    }

    private TextMeshProUGUI NewText(string name, float y, float height, TMP_FontAsset font, float size)
    {
        TextMeshProUGUI t = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        RectTransform rt = t.rectTransform;
        rt.SetParent(_frame, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(FrameSize.x - 80f, height);
        rt.anchoredPosition = new Vector2(0f, y);
        if (font != null) { t.font = font; t.fontSharedMaterial = font.material; }
        t.fontSize = size;
        t.enableAutoSizing = true;
        t.fontSizeMax = size;
        t.fontSizeMin = size * 0.6f;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.color = Color.white;
        t.raycastTarget = false;
        return t;
    }

    private Button CloneButton(Transform model, string name, float x, string frenchLabel)
    {
        GameObject go = Instantiate(model.gameObject, _frame, false);
        go.name = name;
        go.SetActive(true);
        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = ((RectTransform)model).rect.size;
        rt.localScale = new Vector3(ButtonScale, ButtonScale, 1f);
        rt.anchoredPosition = new Vector2(x, 100f);
        Button b = go.GetComponent<Button>();
        for (int i = 0; i < b.onClick.GetPersistentEventCount(); i++)
            b.onClick.SetPersistentListenerState(i, UnityEngine.Events.UnityEventCallState.Off);   // le clone ne rouvre pas la confirmation
        b.onClick.RemoveAllListeners();
        TMP_Text label = go.GetComponentInChildren<TMP_Text>(true);
        if (label != null) { label.text = frenchLabel; LocalizedText.Attach(label); }
        return b;
    }

    private void Refresh()
    {
        float runTime = GameManager.Instance != null ? GameManager.Instance.RunTimer : 0f;
        int kills = GameManager.Instance != null ? GameManager.Instance.KillCount : 0;
        int gold = MetaProgressionManager.Instance != null ? MetaProgressionManager.Instance.RunGold : 0;
        int mins = Mathf.FloorToInt(runTime / 60f), secs = Mathf.FloorToInt(runTime % 60f);

        _title.text = Loc.T("ABANDONNER LA PARTIE ?");
        // même texte (déjà traduit) que l'ancien récapitulatif de la pause, sur une ligne
        _stats.text = TimeText.SpaceColons(Loc.F("Temps : {0:00}:{1:00}\nEnnemis tués : {2}\nOr : {3}", mins, secs, kills, Loc.Int(gold)))
            .Replace("\n", "   ·   ");
        _note.text = Loc.T("L'or gagné pendant cette partie est conservé");
    }

    private IEnumerator Open()
    {
        const float duration = 0.18f;
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / duration);
            float e = 1f - (1f - k) * (1f - k);
            _group.alpha = k;
            float s = Mathf.Lerp(0.94f, 1f, e);
            _frame.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        _group.alpha = 1f;
        _frame.localScale = Vector3.one;
        _anim = null;
    }
}
