using TMPro;
using UnityEngine;
using UnityEngine.UI;

// AJOUTÉ (2026-12-24) - contenu « Déblocage de Kael  +1 800 » + barre de progression. Utilisé par UnlockToast (petite fenêtre
// du retour au menu ; d'abord posé sur les écrans de fin, retiré à la demande de l'utilisateur). Préparé transparent ; dès qu'il
// devient visible, la barre glisse de l'ancien au nouveau total et le gain se compte, puis la barre s'illumine si le héros
// vient d'être débloqué.
public class UnlockStripReveal : MonoBehaviour
{
    public CanvasGroup Group { get; private set; }

    private TextMeshProUGUI _title, _gain;
    private UnlockProgressBar _bar;
    private int _gained, _before, _after, _goal;
    private bool _capped, _played;
    private string _goldHex = "#FFD700";
    private float _countStart = -1f;
    private const float FillDuration = 1.3f, StartDelay = 0.15f;

    public void Build(Color textColor)
    {
        Group = GetComponent<CanvasGroup>();
        RectTransform root = (RectTransform)transform;

        _title = NewText("Title", root, textColor, TextAlignmentOptions.MidlineLeft);
        Place(_title.rectTransform, new Vector2(0f, 1f), new Vector2(0.62f, 1f), new Vector2(18f, -6f), new Vector2(0f, -32f));
        _gain = NewText("Gain", root, Color.white, TextAlignmentOptions.MidlineRight);
        Place(_gain.rectTransform, new Vector2(0.62f, 1f), new Vector2(1f, 1f), new Vector2(0f, -6f), new Vector2(-18f, -32f));

        _bar = UnlockProgressBar.Create(root, new Vector2(100f, 20f), withCount: true, countSize: 15f);
        RectTransform br = (RectTransform)_bar.transform;
        br.anchorMin = new Vector2(0f, 0f);
        br.anchorMax = new Vector2(1f, 0f);
        br.pivot = new Vector2(0.5f, 0f);
        br.offsetMin = new Vector2(18f, 12f);
        br.offsetMax = new Vector2(-18f, 33f);
    }

    public void Setup(string title, int gained, bool capped, int before, int after, int goal, Color accent, string goldHex)
    {
        _title.text = title;
        _gained = gained; _capped = capped; _before = before; _after = after; _goal = goal; _goldHex = goldHex;
        _played = false;
        _countStart = -1f;
        _bar.SetAccent(accent);
        _bar.SetValue(before, goal);
        SetGain(0);
        if (Group != null) Group.alpha = 0f;
    }

    private void Update()
    {
        if (!_played && Group != null && Group.alpha > 0.4f)
        {
            _played = true;
            _bar.AnimateTo(_before, _after, _goal, FillDuration, StartDelay);
            _countStart = Time.unscaledTime + StartDelay;
        }
        if (_countStart >= 0f)
        {
            float k = Mathf.Clamp01((Time.unscaledTime - _countStart) / FillDuration);
            float e = 1f - Mathf.Pow(1f - k, 3f);
            SetGain(Mathf.RoundToInt(_gained * e));
            if (k >= 1f) _countStart = -1f;
        }
    }

    private void SetGain(int value)
    {
        string max = _capped ? " <size=75%><alpha=#B0>(" + Loc.T("max") + ")</size>" : "";
        _gain.text = "<color=" + _goldHex + ">+" + Loc.Int(value) + "</color>" + max;
    }

    private static TextMeshProUGUI NewText(string name, RectTransform parent, Color color, TextAlignmentOptions align)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        var t = go.GetComponent<TextMeshProUGUI>();
        t.rectTransform.SetParent(parent, false);
        t.font = GameFonts.Body;
        t.fontSize = 21f;
        t.enableAutoSizing = true;
        t.fontSizeMin = 13f;
        t.fontSizeMax = 21f;
        t.color = color;
        t.alignment = align;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        return t;
    }

    private static void Place(RectTransform rt, Vector2 aMin, Vector2 aMax, Vector2 offMin, Vector2 offMax)
    {
        // offMin = (gauche, haut), offMax = (droite, bas) mesurés depuis le haut
        rt.anchorMin = new Vector2(aMin.x, 1f);
        rt.anchorMax = new Vector2(aMax.x, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.offsetMin = new Vector2(offMin.x, offMax.y);
        rt.offsetMax = new Vector2(offMax.x, offMin.y);
    }
}
