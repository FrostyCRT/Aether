using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// AJOUTE (2026-09-19) - liste déroulante des lignes « choix » de la page Paramètres.
//
// Un clic sur le bouton d'une ligne ouvre ici la liste de toutes les valeurs possibles, sous le bouton (au-dessus s'il
// n'y a pas la place). Elle se ferme d'elle-même quand le curseur s'éloigne du bouton et de la liste, quand on clique
// ailleurs, ou avec Échap. Elle vit à la racine de la page (et non dans la ligne) : la zone de défilement des lignes
// la couperait. Au-delà de 8 valeurs (résolutions), la liste défile à la molette et s'ouvre sur la valeur courante.
public class SettingsDropdown : MonoBehaviour
{
    [SerializeField] private RectTransform _panel;
    [SerializeField] private RectTransform _content;
    [SerializeField] private ScrollRect _scroll;
    [SerializeField] private Button _itemTemplate;
    [SerializeField] private float _itemHeight = 50f;
    [SerializeField] private float _spacing = 3f;
    [SerializeField] private float _padding = 8f;
    [SerializeField] private int _maxVisible = 8;
    [SerializeField] private float _leaveMargin = 14f;

    private readonly List<Button> _items = new List<Button>();
    private RectTransform _anchor;
    private Action<int> _onPick;
    private float _openedAt;

    // AJOUTÉ (2026-12-12, retour utilisateur) - fermeture en fondu léger, déclenchée quand le curseur quitte TOUTE la ligne du
    // réglage (et non plus seulement le bouton) et la liste. Un clic pendant le fondu l'interrompt (Close() immédiat, puis
    // réouverture) ; si le curseur revient sur la ligne avant la fin, la liste reprend toute son opacité.
    private const float FadeDuration = 0.18f;
    private RectTransform _zone;          // ligne entière du réglage
    private CanvasGroup _group;
    private float _fadeT = -1f;           // < 0 : pas de fondu en cours

    public bool IsOpen => gameObject.activeSelf;
    public int ClosedFrame { get; private set; } = -1;     // image de la dernière fermeture (l'Échap qui ferme la liste ne doit pas fermer la page)
    public RectTransform Anchor => IsOpen && _fadeT < 0f ? _anchor : null;   // pendant le fondu, un clic sur le même bouton rouvre la liste

    private CanvasGroup Group => _group != null ? _group : (_group = gameObject.GetComponent<CanvasGroup>() ?? gameObject.AddComponent<CanvasGroup>());

    private void Awake()
    {
        if (_itemTemplate != null) _itemTemplate.gameObject.SetActive(false);
    }

    public void Open(RectTransform anchor, string[] options, int current, Action<int> onPick, RectTransform zone = null)
    {
        Close();
        if (anchor == null || options == null || options.Length == 0) return;
        _anchor = anchor;
        _zone = zone != null ? zone : anchor;
        _onPick = onPick;
        _openedAt = Time.unscaledTime;

        gameObject.SetActive(true);
        _fadeT = -1f;
        Group.alpha = 1f;
        Group.blocksRaycasts = true;
        transform.SetAsLastSibling();          // au-dessus des lignes et de la carte (les fenêtres restent au-dessus si elles sont rouvertes ensuite)

        for (int i = 0; i < options.Length; i++)
        {
            Button b = Instantiate(_itemTemplate, _content);
            b.gameObject.SetActive(true);
            b.name = "Item_" + i;
            bool selected = i == current;
            Transform border = b.transform.Find("Border");
            Transform fill = b.transform.Find("Fill");
            if (border != null) border.gameObject.SetActive(selected);
            if (fill != null) fill.GetComponent<Image>().color = selected ? SettingsStyle.AccentSoft : new Color32(0x1A, 0x15, 0x27, 0xFF);
            TextMeshProUGUI t = b.GetComponentInChildren<TextMeshProUGUI>(true);
            t.text = options[i];
            t.color = selected ? Color.white : SettingsStyle.Body;
            int index = i;
            b.onClick.AddListener(() => Pick(index));
            _items.Add(b);
        }

        // dimensions : largeur du bouton, hauteur selon le nombre de valeurs (8 visibles au plus)
        Canvas.ForceUpdateCanvases();
        RectTransform parent = (RectTransform)transform.parent;
        Vector3[] c = new Vector3[4];
        anchor.GetWorldCorners(c);
        Vector2 bl = parent.InverseTransformPoint(c[0]);
        Vector2 tr = parent.InverseTransformPoint(c[2]);
        float width = tr.x - bl.x;

        int shown = Mathf.Min(options.Length, _maxVisible);
        float full = options.Length * _itemHeight + (options.Length - 1) * _spacing + _padding * 2f;
        float height = shown * _itemHeight + (shown - 1) * _spacing + _padding * 2f;

        // en dessous du bouton ; au-dessus si le bas de l'écran est atteint
        Vector2 centerOffset = parent.rect.center;
        bool below = bl.y - 4f - height >= parent.rect.yMin + 8f;
        _panel.anchorMin = _panel.anchorMax = new Vector2(0.5f, 0.5f);
        _panel.pivot = new Vector2(0.5f, below ? 1f : 0f);
        _panel.sizeDelta = new Vector2(width, height);
        Vector2 pos = new Vector2((bl.x + tr.x) * 0.5f, below ? bl.y - 4f : tr.y + 4f) - centerOffset;
        _panel.anchoredPosition = pos;

        _content.sizeDelta = new Vector2(0f, full - _padding * 2f);
        _scroll.vertical = options.Length > _maxVisible;
        LayoutRebuilder.ForceRebuildLayoutImmediate(_panel);     // la zone visible doit avoir sa taille avant de placer le défilement
        _scroll.verticalNormalizedPosition = 1f;
        if (options.Length > _maxVisible)
        {
            // ouvre la liste sur la valeur courante
            float scrollable = full - height;
            float y = Mathf.Max(0f, current * (_itemHeight + _spacing) - (height - _padding * 2f) * 0.5f + _itemHeight * 0.5f);
            _scroll.verticalNormalizedPosition = scrollable > 0f ? 1f - Mathf.Clamp01(y / scrollable) : 1f;
        }
    }

    public void Close()
    {
        foreach (Button b in _items) if (b != null) Destroy(b.gameObject);
        _items.Clear();
        _anchor = null;
        _zone = null;
        _onPick = null;
        _fadeT = -1f;
        if (gameObject.activeSelf) { ClosedFrame = Time.frameCount; gameObject.SetActive(false); }
    }

    private void Pick(int index)
    {
        Action<int> cb = _onPick;
        Close();
        cb?.Invoke(index);
    }

    private void Update()
    {
        if (!IsOpen) return;
        if (_anchor == null || !_anchor.gameObject.activeInHierarchy) { Close(); return; }
        if (GameInput.BackDown()) { Close(); return; }
        if (Time.unscaledTime - _openedAt < 0.12f) return;

        // le curseur s'éloigne de la LIGNE du réglage ET de la liste (marge de 14 px, qui couvre l'espace entre les deux)
        RectTransform parent = (RectTransform)transform.parent;
        Canvas canvas = parent.GetComponentInParent<Canvas>();
        Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        bool outside;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, GameInput.PointerPosition, cam, out Vector2 local)) outside = true;
        else outside = !Contains(parent, _zone != null ? _zone : _anchor, local) && !Contains(parent, _panel, local);

        if (outside && _fadeT < 0f) { _fadeT = 0f; Group.blocksRaycasts = false; }
        else if (!outside && _fadeT >= 0f) { _fadeT = -1f; Group.alpha = 1f; Group.blocksRaycasts = true; }

        if (_fadeT >= 0f)
        {
            _fadeT += Time.unscaledDeltaTime;
            Group.alpha = 1f - Mathf.SmoothStep(0f, 1f, _fadeT / FadeDuration);
            if (_fadeT >= FadeDuration) Close();
        }
    }

    private bool Contains(RectTransform space, RectTransform target, Vector2 localPoint)
    {
        Vector3[] c = new Vector3[4];
        target.GetWorldCorners(c);
        Vector2 bl = space.InverseTransformPoint(c[0]);
        Vector2 tr = space.InverseTransformPoint(c[2]);
        return localPoint.x >= bl.x - _leaveMargin && localPoint.x <= tr.x + _leaveMargin
            && localPoint.y >= bl.y - _leaveMargin && localPoint.y <= tr.y + _leaveMargin;
    }

    private void OnDisable()
    {
        // désactivation par le parent (changement de page) : rien ne doit rester
        foreach (Button b in _items) if (b != null) Destroy(b.gameObject);
        _items.Clear();
    }
}
