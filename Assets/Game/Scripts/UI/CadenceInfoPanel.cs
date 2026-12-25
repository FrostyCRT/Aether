using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// AJOUTÉ (2026-12-25, retour utilisateur : « un petit bouton (?) ou (i) en haut à gauche de la carte Cadence, qui ouvre ce que la
// Cadence affecte, dont le tir de base »).
// REFAIT (2026-12-25, retour suivant : « bien trop graphique, je voulais juste une liste de texte courte, comme les info-bulles du
// menu pause, sans symboles ; la taille varie selon le nombre de compétences » + « le i trop haut, plus petit, dans l'angle ») :
//  - CadenceInfoButton : petit sceau brun « i » dans l'angle haut-gauche du parchemin de la carte (grossit au survol) ;
//  - CadenceInfoPanel : bulle sombre au style de l'info-bulle du menu pause (PauseMenuUI.ShowUpgradeDescription : fond brun très
//    sombre, Fira Sans blanc 22, sans contour), posée à côté du sceau. Une ligne d'en-tête, un sort par ligne (« À obtenir » en
//    gris à côté de ceux qui manquent), puis le bonus actuel. Taille = taille du texte. Fondu court en temps réel (jeu en pause).
//    Un clic n'importe où, Échap, Entrée ou B / A de la manette la ferme (voir UpgradeUI.Update).
public class CadenceInfoButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    private static readonly Color SealDark = new Color32(0x3A, 0x28, 0x17, 0xFF);
    private static readonly Color SealMid = new Color32(0x7A, 0x55, 0x30, 0xFF);
    private static readonly Color SealText = new Color32(0xFF, 0xF3, 0xDA, 0xFF);

    private UpgradeUI _owner;
    private int _cardIndex;
    private float _target = 1f, _scale = 1f;

    public static CadenceInfoButton Create(RectTransform parchment, UpgradeUI owner, int cardIndex)
    {
        // Calque calé sur le parchemin, dernier enfant de son parent : rien ne passe par-dessus le sceau (affichage et clic).
        RectTransform layer = new GameObject("CadenceInfo", typeof(RectTransform)).GetComponent<RectTransform>();
        layer.SetParent(parchment.parent, false);
        layer.anchorMin = parchment.anchorMin; layer.anchorMax = parchment.anchorMax; layer.pivot = parchment.pivot;
        layer.anchoredPosition = parchment.anchoredPosition; layer.sizeDelta = parchment.sizeDelta;
        layer.localRotation = parchment.localRotation; layer.localScale = parchment.localScale;
        layer.SetAsLastSibling();

        Rect r = parchment.rect;
        float d = Mathf.Clamp(r.width * 0.068f, 28f, 40f);
        RectTransform seal = new GameObject("InfoSeal", typeof(RectTransform)).GetComponent<RectTransform>();
        seal.SetParent(layer, false);
        seal.anchorMin = seal.anchorMax = new Vector2(0f, 1f);
        seal.pivot = new Vector2(0.5f, 0.5f);
        seal.anchoredPosition = new Vector2(r.width * 0.155f, -r.height * 0.125f);
        seal.sizeDelta = new Vector2(d, d);

        BuildSeal(seal, d).raycastTarget = true;   // zone de clic

        CadenceInfoButton b = seal.gameObject.AddComponent<CadenceInfoButton>();
        b._owner = owner; b._cardIndex = cardIndex;
        return b;
    }

    // Sceau brun en 3 disques + « i » crème. Renvoie le disque extérieur.
    private static Image BuildSeal(RectTransform seal, float d)
    {
        CadenceInfoPanel.Img("Shadow", seal, FXSprites.Glow(), new Color(0f, 0f, 0f, 0.4f), d * 1.6f, new Vector2(1.5f, -2f));
        Image outer = CadenceInfoPanel.Img("Outer", seal, FXSprites.Disc(), SealDark, d, Vector2.zero);
        CadenceInfoPanel.Img("Inner", seal, FXSprites.Disc(), SealMid, d * 0.80f, Vector2.zero);
        CadenceInfoPanel.Img("Core", seal, FXSprites.Disc(), SealDark, d * 0.66f, Vector2.zero);
        TextMeshProUGUI t = CadenceInfoPanel.Txt("i", seal, GameFonts.Body, d * 0.62f, SealText);
        t.alignment = TextAlignmentOptions.Center;
        t.fontStyle = FontStyles.Bold;
        t.rectTransform.sizeDelta = new Vector2(d, d);
        t.rectTransform.anchoredPosition = new Vector2(0f, d * 0.02f);
        return outer;
    }

    // Le calque (parent) porte l'affichage.
    public void SetVisible(bool on) { if (transform.parent.gameObject.activeSelf != on) transform.parent.gameObject.SetActive(on); }

    private void OnEnable() { _scale = _target = 1f; transform.localScale = Vector3.one; }

    private void Update()
    {
        _scale = Mathf.Lerp(_scale, _target, 1f - Mathf.Exp(-16f * Time.unscaledDeltaTime));
        transform.localScale = new Vector3(_scale, _scale, 1f);
    }

    public void OnPointerEnter(PointerEventData e) { _target = 1.14f; if (_owner != null) _owner.SetCardSealHover(_cardIndex, true); }
    public void OnPointerExit(PointerEventData e) { _target = 1f; if (_owner != null) _owner.SetCardSealHover(_cardIndex, false); }
    private void OnDisable() { if (_owner != null) _owner.SetCardSealHover(_cardIndex, false); }
    public void OnPointerClick(PointerEventData e) { if (_owner != null) _owner.OpenCadenceInfo(_cardIndex, (RectTransform)transform); }
}

public class CadenceInfoPanel : MonoBehaviour
{
    private static CadenceInfoPanel _instance;
    public static bool IsOpen => _instance != null && !_instance._closing;

    // mêmes valeurs que l'info-bulle du menu pause (relevées en jeu sur DescriptionTooltip / TooltipText)
    private static readonly Color Bubble = new Color(0.08f, 0.05f, 0.03f, 0.92f);
    private const float FontSize = 22f, MaxTextWidth = 420f;
    private static readonly Vector2 Padding = new Vector2(20f, 14f);
    private const string HeadColor = "#F5C14A", MissingColor = "#9C9183";
    private static readonly Vector2 Offset = new Vector2(14f, -14f);   // depuis le bord bas-droit du sceau

    private const float FadeIn = 0.15f, FadeOut = 0.12f;

    private CanvasGroup _group;
    private float _t;
    private bool _closing;
    private float _closeT;

    public static void Open(RectTransform host, RectTransform seal)
    {
        CloseImmediate();
        var spells = new List<UpgradeData.FireRateSpell>();
        UpgradeData.FireRateSpells(spells);
        if (spells.Count == 0) return;

        Canvas canvas = host.GetComponentInParent<Canvas>();
        RectTransform canvasRect = canvas != null ? (RectTransform)canvas.rootCanvas.transform : host;

        RectTransform root = new GameObject("CadenceInfoPanel", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
        root.SetParent(host, false);
        root.SetAsLastSibling();
        root.position = canvasRect.position;   // centre de l'écran
        root.sizeDelta = Vector2.zero;
        CadenceInfoPanel p = root.gameObject.AddComponent<CadenceInfoPanel>();
        _instance = p;
        p._group = root.GetComponent<CanvasGroup>();
        p._group.alpha = 0f;

        // Capteur de clic invisible sur tout l'écran : un clic n'importe où ferme la bulle.
        Vector2 screen = canvasRect.rect.size;
        Image catcher = Img("ClickCatcher", root, FXSprites.Square(), new Color(0f, 0f, 0f, 0f), 0f, Vector2.zero);
        catcher.rectTransform.sizeDelta = screen * 1.5f + new Vector2(200f, 200f);
        catcher.raycastTarget = true;
        Button close = catcher.gameObject.AddComponent<Button>();
        close.transition = Selectable.Transition.None;
        close.onClick.AddListener(Close);

        // Texte : en-tête, un sort par ligne, bonus actuel.
        var sb = new StringBuilder();
        sb.Append("<color=").Append(HeadColor).Append('>').Append(Loc.T("La Cadence accélère ces sorts de tir")).Append("</color>");
        foreach (UpgradeData.FireRateSpell s in spells)
        {
            sb.Append('\n').Append(s.name);
            if (!s.owned) sb.Append("<color=").Append(MissingColor).Append(">  (").Append(Loc.T("À obtenir")).Append(")</color>");
        }
        float total = LevelUpManager.Instance != null ? LevelUpManager.Instance.FireRateBonusTotal : 0f;
        int pct = Mathf.RoundToInt(total * 100f);
        if (pct > 0) sb.Append("\n<color=").Append(HeadColor).Append('>').Append(Loc.F("Bonus actuel : +{0}% de cadence", pct)).Append("</color>");

        RectTransform bubble = new GameObject("Bubble", typeof(RectTransform)).GetComponent<RectTransform>();
        bubble.SetParent(root, false);
        bubble.anchorMin = bubble.anchorMax = new Vector2(0.5f, 0.5f);
        bubble.pivot = new Vector2(0f, 1f);
        Image bg = bubble.gameObject.AddComponent<Image>();
        bg.color = Bubble;
        bg.raycastTarget = false;

        TextMeshProUGUI t = Txt(sb.ToString(), bubble, GameFonts.Body, FontSize, Color.white);
        TextBalancer.Ignore(t);
        t.alignment = TextAlignmentOptions.TopLeft;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.characterSpacing = 1f;
        t.lineSpacing = 10f;
        t.fontMaterial.DisableKeyword("OUTLINE_ON");
        Vector2 pref = t.GetPreferredValues(t.text, MaxTextWidth, 0f);
        Vector2 size = new Vector2(Mathf.Min(pref.x, MaxTextWidth) + Padding.x * 2f, pref.y + Padding.y * 2f);
        bubble.sizeDelta = size;
        RectTransform trt = t.rectTransform;
        trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
        trt.offsetMin = Padding; trt.offsetMax = -Padding;

        // Position : à droite et en dessous du sceau, gardée dans l'écran.
        Vector2 local = Vector2.zero;
        if (seal != null)
        {
            Vector3[] c = new Vector3[4];
            seal.GetWorldCorners(c);   // 3 = haut-droit, 0 = bas-gauche
            Vector3 br = new Vector3(c[3].x, c[0].y, c[0].z);
            local = (Vector2)root.InverseTransformPoint(br) + Offset;
        }
        Vector2 half = screen * 0.5f;
        local.x = Mathf.Clamp(local.x, -half.x + 8f, half.x - size.x - 8f);
        local.y = Mathf.Clamp(local.y, -half.y + size.y + 8f, half.y - 8f);
        bubble.anchoredPosition = local;
    }

    public static void Close()
    {
        if (_instance == null || _instance._closing) return;
        _instance._closing = true;
        _instance._closeT = 0f;
    }

    public static void CloseImmediate()
    {
        if (_instance != null) Destroy(_instance.gameObject);
        _instance = null;
    }

    private void OnDestroy() { if (_instance == this) _instance = null; }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        if (_closing)
        {
            _closeT += dt;
            _group.alpha = 1f - Mathf.Clamp01(_closeT / FadeOut);
            if (_closeT >= FadeOut) CloseImmediate();
            return;
        }
        _t += dt;
        _group.alpha = Mathf.Clamp01(_t / FadeIn);
    }

    // ---- petites fabriques (partagées avec le sceau) ----
    public static Image Img(string name, RectTransform parent, Sprite sprite, Color color, float size, Vector2 pos)
    {
        Image img = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        img.rectTransform.SetParent(parent, false);
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        if (size > 0f) img.rectTransform.sizeDelta = new Vector2(size, size);
        img.rectTransform.anchoredPosition = pos;
        return img;
    }

    public static TextMeshProUGUI Txt(string text, RectTransform parent, TMP_FontAsset font, float size, Color color)
    {
        TextMeshProUGUI t = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        t.rectTransform.SetParent(parent, false);
        if (font != null) t.font = font;
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        t.raycastTarget = false;
        return t;
    }
}
