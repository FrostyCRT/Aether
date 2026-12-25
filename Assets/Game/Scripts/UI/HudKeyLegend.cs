using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Légende des touches en jeu (AJOUTÉ 2026-09-24) : colonne à gauche de l'écran, une ligne par action utile en partie
// (Dash, Ultime, Clone, Orbites, Pause) — le déplacement est exclu. Chaque ligne = pastille de touche (cadre du HUD)
// + nom de l'action. Les touches affichées sont celles réellement configurées (InputBindings) et se mettent à jour
// quand le joueur les change ; le tout peut être masqué dans Paramètres > Interface (GameSettings.ShowKeyLegend).
// Créé par HudStyler (police et matériau Bangers repris du chrono). Ignoré par les layouts et les raycasts.
public class HudKeyLegend : MonoBehaviour
{
    private sealed class Row
    {
        public GameAction[] actions;
        public string label;
        public TextMeshProUGUI keyText;
        public RectTransform cap;
        public RectTransform root;
        public Func<bool> available;   // null = toujours affichée
        public Image fill, frame;
        public readonly List<PadGlyph> glyphs = new List<PadGlyph>();   // icônes de manette (créées à la demande)
        public string hint;                 // consigne montrée à côté du nom quand la ligne apparaît (null = aucune)
        public TextMeshProUGUI labelText, hintText;
        public CanvasGroup group;
        public bool highlightPending;       // ligne apparue pendant une pause : l'animation attend la reprise
        public float highlightStart = -1f;  // temps réel du début de l'animation (-1 = aucune)
    }

    private readonly List<Row> _rows = new List<Row>();
    private TextMeshProUGUI _fontRef;
    private RectTransform _rt;        // racine (toujours active : écoute les réglages)
    private RectTransform _content;   // contenu affiché / masqué selon le réglage

    // Marges / tailles (unités du canvas 1920×1080)
    private const float LeftMargin = 26f, RowHeight = 48f, RowGap = 10f, CapMinWidth = 56f, CapPad = 20f, LabelGap = 12f;
    private static readonly Color CapFill = new Color(0.05f, 0.06f, 0.08f, 0.78f);
    private static readonly Color CapFrame = new Color(1f, 1f, 1f, 1f);
    private static readonly Color KeyColor = new Color32(0xF5, 0xC1, 0x4A, 255);    // or, comme le texte de l'or
    private static readonly Color LabelColor = new Color(0.96f, 0.89f, 0.72f, 1f);  // ivoire, comme les légendes du HUD

    public static HudKeyLegend Create(Transform hudParent, TextMeshProUGUI fontRef)
    {
        var go = new GameObject("KeyLegend", typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(hudParent, false);
        rt.anchorMin = new Vector2(0f, 0.5f);
        rt.anchorMax = new Vector2(0f, 0.5f);
        rt.pivot = new Vector2(0f, 0.5f);
        rt.anchoredPosition = new Vector2(LeftMargin, -60f);
        var le = go.AddComponent<LayoutElement>();
        le.ignoreLayout = true;

        var legend = go.AddComponent<HudKeyLegend>();
        legend._rt = rt;
        legend._fontRef = fontRef;

        var contentGo = new GameObject("Content", typeof(RectTransform));
        legend._content = (RectTransform)contentGo.transform;
        legend._content.SetParent(rt, false);
        legend._content.anchorMin = Vector2.zero;
        legend._content.anchorMax = Vector2.one;
        legend._content.offsetMin = legend._content.offsetMax = Vector2.zero;

        legend.Build();
        legend.ApplyVisibility();
        return legend;
    }

    private void Build()
    {
        AddRow("Dash", null, GameAction.Dash);
        AddRow("Ultime", null, GameAction.Ultimate);
        // Clone : seulement si la branche Fantôme (Lyra) est active ET la compétence achetée
        AddRow("Clone", () => MetaProgressionManager.Instance != null && MetaProgressionManager.Instance.HasPhantomDash(), GameAction.PhantomClone);
        // Orbites : seulement une fois l'arme orbitale obtenue (carte de montée de niveau choisie)
        AddRow("Pierres runiques", HasOrbital, GameAction.OrbitShrink, GameAction.OrbitGrow);
        _rows[_rows.Count - 1].hint = "Maintenir pour changer la portée";
        AddRow("Pause", null, GameAction.Pause);

        Refresh();
        Relayout();
    }

    private void AddRow(string label, Func<bool> available, params GameAction[] actions)
    {
        var rowGo = new GameObject("Row_" + label, typeof(RectTransform));
        var rowRt = (RectTransform)rowGo.transform;
        rowRt.SetParent(_content, false);
        rowRt.anchorMin = rowRt.anchorMax = new Vector2(0f, 1f);
        rowRt.pivot = new Vector2(0f, 1f);
        rowRt.sizeDelta = new Vector2(300f, RowHeight);

        // pastille de touche : fond sombre + cadre bronze du HUD
        var capGo = new GameObject("Key", typeof(RectTransform));
        var capRt = (RectTransform)capGo.transform;
        capRt.SetParent(rowRt, false);
        capRt.anchorMin = capRt.anchorMax = new Vector2(0f, 0.5f);
        capRt.pivot = new Vector2(0f, 0.5f);
        capRt.anchoredPosition = Vector2.zero;
        capRt.sizeDelta = new Vector2(CapMinWidth, RowHeight);

        var fill = capGo.AddComponent<Image>();
        fill.sprite = HudSprites.Pill;
        fill.type = Image.Type.Sliced;
        fill.pixelsPerUnitMultiplier = 1.5f;
        fill.color = CapFill;
        fill.raycastTarget = false;

        var frameGo = new GameObject("Frame", typeof(RectTransform));
        var frameRt = (RectTransform)frameGo.transform;
        frameRt.SetParent(capRt, false);
        frameRt.anchorMin = Vector2.zero;
        frameRt.anchorMax = Vector2.one;
        frameRt.offsetMin = frameRt.offsetMax = Vector2.zero;
        var frame = frameGo.AddComponent<Image>();
        frame.sprite = HudSprites.PillOutline;
        frame.type = Image.Type.Sliced;
        frame.pixelsPerUnitMultiplier = 1.5f;
        frame.color = CapFrame;
        frame.raycastTarget = false;

        var keyText = NewText("KeyText", capRt, 29f, KeyColor, TextAlignmentOptions.Center, 0.28f);
        var keyRt = keyText.rectTransform;
        keyRt.anchorMin = Vector2.zero;
        keyRt.anchorMax = Vector2.one;
        keyRt.offsetMin = new Vector2(4f, 0f);
        keyRt.offsetMax = new Vector2(-4f, 0f);

        // nom de l'action, à droite de la pastille (positionné dans Refresh, selon la largeur de la pastille)
        var labelText = NewText("Label", rowRt, 29f, LabelColor, TextAlignmentOptions.MidlineLeft, 0.32f);
        labelText.text = label;
        LocalizedText.Attach(labelText);   // traduit + suit les changements de langue
        labelText.characterSpacing = 2f;
        var lrt = labelText.rectTransform;
        lrt.anchorMin = lrt.anchorMax = new Vector2(0f, 0.5f);
        lrt.pivot = new Vector2(0f, 0.5f);
        lrt.sizeDelta = new Vector2(200f, RowHeight);

        _rows.Add(new Row { actions = actions, label = label, labelText = labelText, keyText = keyText, cap = capRt, root = rowRt, available = available, fill = fill, frame = frame });
    }

    private TextMeshProUGUI NewText(string name, Transform parent, float size, Color color, TextAlignmentOptions align, float outline)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        if (_fontRef != null)
        {
            t.font = _fontRef.font;
            t.fontSharedMaterial = HudBar.OutlinedMaterial(_fontRef.fontSharedMaterial, outline, new Color32(14, 9, 5, 255));
        }
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.raycastTarget = false;
        return t;
    }

    private Transform _player;
    private float _pollTimer;
    private int _lastMask = -1;

    private bool HasOrbital()
    {
        if (_player == null)
        {
            GameObject p = GameObject.FindWithTag("Player");
            if (p != null) _player = p.transform;
        }
        // MODIFIÉ (2026-10-27) - les 2 fusions qui reprennent le contrôle A/E des Orbitaux (Couronne Prismatique,
        // Constellation Orageuse) le gardent : la ligne disparaissait du HUD au moment de la fusion.
        return _player != null && (_player.GetComponent<WeaponOrbital>() != null
            || _player.GetComponent<WeaponFusionManaVortex>() != null
            || _player.GetComponent<WeaponFusionThunderingOrbs>() != null);
    }

    // AJOUTÉ (2026-12-25) - après la fusion des pierres runiques, la ligne prend le nom de la fusion (sans rejouer
    // l'animation d'apparition : seul le texte change).
    private string _orbitalLabel = "Pierres runiques";

    private void UpdateOrbitalLabel()
    {
        if (_player == null) return;
        string want = _player.GetComponent<WeaponFusionManaVortex>() != null ? "Couronne Prismatique"
            : _player.GetComponent<WeaponFusionThunderingOrbs>() != null ? "Constellation Orageuse"
            : "Pierres runiques";
        if (want == _orbitalLabel) return;
        _orbitalLabel = want;
        foreach (Row r in _rows)
        {
            if (r.label != "Pierres runiques") continue;
            r.labelText.text = want;
            LocalizedText.Attach(r.labelText);
        }
    }

    private void Update()
    {
        _pollTimer -= Time.unscaledDeltaTime;
        if (_pollTimer <= 0f)
        {
            _pollTimer = 0.25f;
            Relayout();
            UpdateOrbitalLabel();
        }
        for (int i = 0; i < _rows.Count; i++) AnimateHighlight(_rows[i]);
    }

    // AJOUTÉ (2026-12-06, retour utilisateur : « mettre une petite animation quand il y a quelque chose de nouveau à gauche »,
    // et pour les pierres runiques « insister sur le fait qu'il faut maintenir ») - une ligne qui apparaît en cours de partie
    // glisse depuis la gauche, sa pastille et son nom pulsent en or quelques secondes et sa consigne (Row.hint) s'affiche à
    // côté puis s'efface. Temps réel (la pastille anime même au ralenti), mais démarre seulement hors pause : une ligne
    // débloquée par une carte apparaît pendant que le panneau de niveau est encore ouvert.
    private const float HighlightDuration = 6f, SlideDuration = 0.35f, SlideFrom = -120f, FadeOut = 1f, PulseHz = 1.2f;
    private static readonly Color PulseColor = new Color32(0xFF, 0xD7, 0x5E, 255);

    private void StartHighlight(Row r)
    {
        r.highlightPending = true;
        if (r.group == null) r.group = r.root.gameObject.AddComponent<CanvasGroup>();
        r.group.alpha = 0f;   // invisible jusqu'au début de l'animation
        if (r.hint != null && r.hintText == null)
        {
            r.hintText = NewText("Hint", r.root, 24f, PulseColor, TextAlignmentOptions.MidlineLeft, 0.32f);
            r.hintText.text = r.hint;
            LocalizedText.Attach(r.hintText);
            RectTransform hrt = r.hintText.rectTransform;
            hrt.anchorMin = hrt.anchorMax = hrt.pivot = new Vector2(0f, 0.5f);
            hrt.sizeDelta = new Vector2(520f, RowHeight);
        }
        if (r.hintText != null) r.hintText.gameObject.SetActive(false);
    }

    private void AnimateHighlight(Row r)
    {
        if (r.highlightPending)
        {
            if (Time.timeScale <= 0f || !r.root.gameObject.activeInHierarchy) return;
            r.highlightPending = false;
            r.highlightStart = Time.unscaledTime;
            if (r.hintText != null)
            {
                r.hintText.gameObject.SetActive(true);
                var lrt = r.labelText.rectTransform;
                r.hintText.rectTransform.anchoredPosition = new Vector2(lrt.anchoredPosition.x + r.labelText.preferredWidth + 18f, 0f);
            }
        }
        if (r.highlightStart < 0f) return;

        float t = Time.unscaledTime - r.highlightStart;
        Vector2 pos = r.root.anchoredPosition;
        if (t >= HighlightDuration)
        {
            r.highlightStart = -1f;
            r.root.anchoredPosition = new Vector2(0f, pos.y);
            r.group.alpha = 1f;
            r.cap.localScale = Vector3.one;
            if (r.frame != null) r.frame.color = CapFrame;
            r.labelText.color = LabelColor;
            if (r.hintText != null) r.hintText.gameObject.SetActive(false);
            return;
        }

        float slide = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / SlideDuration), 3f);
        float fade = Mathf.Clamp01((HighlightDuration - t) / FadeOut);
        float pulse = (0.5f - 0.5f * Mathf.Cos(t * PulseHz * 2f * Mathf.PI)) * fade;
        r.root.anchoredPosition = new Vector2(Mathf.LerpUnclamped(SlideFrom, 0f, slide), pos.y);
        r.group.alpha = slide;
        r.cap.localScale = Vector3.one * (1f + 0.1f * pulse);
        if (r.frame != null) r.frame.color = Color.Lerp(CapFrame, PulseColor, pulse);
        r.labelText.color = Color.Lerp(LabelColor, PulseColor, pulse);
        if (r.hintText != null) r.hintText.alpha = Mathf.Clamp01((t - SlideDuration) / 0.4f) * fade;
    }

    // Affiche seulement les lignes disponibles et les empile sans trou.
    private void Relayout()
    {
        int mask = 0, shown = 0;
        for (int i = 0; i < _rows.Count; i++)
            if (_rows[i].available == null || _rows[i].available()) mask |= 1 << i;
        if (mask == _lastMask) return;
        int previous = _lastMask;
        _lastMask = mask;

        for (int i = 0; i < _rows.Count; i++)
        {
            bool on = (mask & (1 << i)) != 0;
            _rows[i].root.gameObject.SetActive(on);
            if (!on) continue;
            _rows[i].root.anchoredPosition = new Vector2(_rows[i].root.anchoredPosition.x, -shown * (RowHeight + RowGap));
            shown++;
            // ligne nouvellement disponible en cours de partie (pas au premier affichage) : animation d'apparition
            if (previous >= 0 && (previous & (1 << i)) == 0 && _rows[i].available != null) StartHighlight(_rows[i]);
        }
        _rt.sizeDelta = new Vector2(300f, Mathf.Max(0f, shown * (RowHeight + RowGap) - RowGap));
    }

    // Réécrit les touches affichées (et ajuste la largeur des pastilles) d'après les commandes actuelles.
    private void Refresh()
    {
        foreach (var r in _rows)
        {
            if (GameInput.UsingGamepad && ShowGlyphs(r)) continue;
            SetCapVisible(r, true);
            foreach (PadGlyph g in r.glyphs) g.gameObject.SetActive(false);

            string txt = "";
            foreach (var a in r.actions)
            {
                string k = GameInput.ShortBindingLabel(a);
                if (string.IsNullOrEmpty(k) || txt == k || txt.EndsWith(" / " + k)) continue;   // manette : « Stick » une seule fois
                txt += (txt.Length > 0 ? " / " : "") + k;
            }
            if (txt.Length == 0) txt = "—";
            r.keyText.text = txt;

            float w = Mathf.Max(CapMinWidth, r.keyText.GetPreferredValues(txt).x + CapPad * 2f);
            r.cap.sizeDelta = new Vector2(w, RowHeight);

            var label = r.cap.parent.Find("Label") as RectTransform;
            if (label != null) label.anchoredPosition = new Vector2(w + LabelGap, 0f);
        }
    }

    // AJOUTÉ (2026-10-28, session manette) - à la manette, la pastille laisse place aux icônes des boutons (voir
    // PadGlyph), côte à côte (orbites : LB puis RB). Seulement si chaque action de la ligne a un bouton de manette.
    private const float GlyphGap = 6f;

    private bool ShowGlyphs(Row r)
    {
        foreach (GameAction a in r.actions)
            if (InputBindings.GetPad(a) == PadButton.None) return false;

        while (r.glyphs.Count < r.actions.Length)
        {
            PadGlyph g = PadGlyph.Create(r.cap, RowHeight - 4f);
            g.Rect.anchorMin = g.Rect.anchorMax = g.Rect.pivot = new Vector2(0f, 0.5f);
            r.glyphs.Add(g);
        }
        SetCapVisible(r, false);
        float x = 0f;
        for (int i = 0; i < r.glyphs.Count; i++)
        {
            PadGlyph g = r.glyphs[i];
            if (i >= r.actions.Length) { g.gameObject.SetActive(false); continue; }
            float w = g.Show(InputBindings.GetPad(r.actions[i]), GameInput.PadStyle);
            g.Rect.anchoredPosition = new Vector2(x, 0f);
            x += w + GlyphGap;
        }
        float total = Mathf.Max(0f, x - GlyphGap);
        r.cap.sizeDelta = new Vector2(total, RowHeight);
        var label = r.cap.parent.Find("Label") as RectTransform;
        if (label != null) label.anchoredPosition = new Vector2(total + LabelGap, 0f);
        return true;
    }

    private static void SetCapVisible(Row r, bool on)
    {
        if (r.fill != null) r.fill.enabled = on;
        if (r.frame != null) r.frame.enabled = on;
        r.keyText.enabled = on;
    }

    private void ApplyVisibility()
    {
        if (_content != null) _content.gameObject.SetActive(GameSettings.GetBool(GameSettings.ShowKeyLegend));
    }

    private void OnEnable()
    {
        InputBindings.Changed += OnBindingChanged;
        GameInput.DeviceChanged += Refresh;               // manette <-> clavier : les pastilles changent de libellé
        GameSettings.Changed += OnSettingChanged;
        ApplyVisibility();
        Refresh();
    }

    private void OnDisable()
    {
        InputBindings.Changed -= OnBindingChanged;
        GameInput.DeviceChanged -= Refresh;
        GameSettings.Changed -= OnSettingChanged;
    }

    private void OnSettingChanged(string key)
    {
        if (key == GameSettings.ShowKeyLegend) ApplyVisibility();
        if (key == GameSettings.Language) Refresh();   // libellés plus longs/courts : repositionnés
    }

    private void OnBindingChanged(GameAction a) => Refresh();
}
