using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// AJOUTÉ (2026-12-05, retour utilisateur : « le bouton Jouer est trop simple, il sort des codes du jeu ») - le bouton Jouer
// reprend la plaque de parchemin gravée de runes des onglets (Parchemin-removebg-preview.png, en 9 tranches : coins et runes
// gardent leurs proportions), en plus grand, texte brun foncé comme les onglets. Ce qui le distingue des onglets : un halo
// doré doux qui respire derrière lui, et un léger grossissement au survol / à la sélection manette. Halo éteint quand le
// bouton est bloqué (palier verrouillé). Ajouté par HomeCommandPanelFX, rien à poser dans la scène.
public class PlayButtonFX : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    private static readonly Color GlowColor = new Color(1f, 0.78f, 0.32f, 1f);

    private Button _button;
    private Image _glow;
    private bool _hover, _down;
    private float _scale = 1f, _glowK = 1f;

    public void Init(Sprite parchment, TextMeshProUGUI label)
    {
        _button = GetComponent<Button>();
        Image bg = GetComponent<Image>();
        if (bg != null && parchment != null)
        {
            bg.sprite = parchment;
            bg.type = parchment.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple;
            bg.pixelsPerUnitMultiplier = 2.2f;
            bg.color = Color.white;
        }
        if (label != null)
        {
            label.color = new Color(0.20f, 0.12f, 0.06f, 1f);
            label.fontSize = 56f;
        }

        // halo : point doux étiré, posé derrière le bouton (frère précédent) pour ne pas teinter le parchemin
        var go = new GameObject("PlayGlow", typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)go.transform;
        rt.SetParent(transform.parent, false);
        rt.SetSiblingIndex(transform.GetSiblingIndex());
        var me = (RectTransform)transform;
        rt.anchorMin = me.anchorMin; rt.anchorMax = me.anchorMax; rt.pivot = me.pivot;
        rt.anchoredPosition = me.anchoredPosition;
        rt.sizeDelta = new Vector2(me.sizeDelta.x + 220f, me.sizeDelta.y + 120f);
        _glow = go.GetComponent<Image>();
        _glow.sprite = SoftGlow();
        _glow.raycastTarget = false;
        _glow.color = new Color(GlowColor.r, GlowColor.g, GlowColor.b, 0f);
    }

    private static Sprite _soft;
    // halo très doux (décroissance gaussienne jusqu'au bord, aucun contour visible)
    private static Sprite SoftGlow()
    {
        if (_soft != null) return _soft;
        const int n = 64;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float r2 = dx * dx + dy * dy;
                float a = Mathf.Exp(-r2 * 3.2f) * Mathf.Clamp01((1f - Mathf.Sqrt(r2)) * 4f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        tex.Apply();
        _soft = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        _soft.hideFlags = HideFlags.DontUnloadUnusedAsset;
        return _soft;
    }

    public void OnPointerEnter(PointerEventData e) => _hover = true;
    public void OnPointerExit(PointerEventData e) { _hover = false; _down = false; }
    public void OnPointerDown(PointerEventData e) => _down = true;
    public void OnPointerUp(PointerEventData e) => _down = false;

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        bool usable = _button == null || _button.interactable;
        // CORRIGÉ (2026-12-05, retour utilisateur : clic maintenu puis souris glissée hors du bouton -> le survol restait) -
        // le bouton cliqué devenait « sélectionné » et la sélection comptait comme un survol. Inutile : la manette passe par
        // le curseur PadCursor (vrai survol), il n'y a pas de navigation par sélection dans les menus.
        bool focus = usable && _hover;

        float target = !usable ? 1f : focus ? 1.05f : 1f;   // pas d'enfoncement au clic (comme les onglets)
        _scale = Mathf.Lerp(_scale, target, 1f - Mathf.Exp(-dt * 14f));
        transform.localScale = Vector3.one * _scale;

        if (_glow == null) return;
        _glowK = Mathf.MoveTowards(_glowK, usable ? 1f : 0f, dt * 3f);
        // Paramètres > Effets d'ambiance désactivés : halo fixe (pas de respiration)
        float breath = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 2.1f) * GameSettings.MenuEffectsFactor;
        float a = (0.30f + 0.20f * breath + (focus ? 0.22f : 0f)) * _glowK;
        _glow.color = new Color(GlowColor.r, GlowColor.g, GlowColor.b, a);
        _glow.rectTransform.localScale = Vector3.one * (_scale * (0.97f + 0.05f * breath));
    }
}
