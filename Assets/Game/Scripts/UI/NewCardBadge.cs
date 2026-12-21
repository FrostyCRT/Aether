using TMPro;
using UnityEngine;
using UnityEngine.UI;

// AJOUTÉ (2026-12-19, demande utilisateur : « un petit message "Nouveau !" sur la carte, à un endroit visible (pas sur les
// lueurs) et qui ne gêne pas ») - marque les cartes de level-up jamais prises dans la partie.
// SIMPLIFIÉ (2026-12-20, retour utilisateur : « oublie les choses compliquées [...] un fond simple, qui fait un peu magie »,
// après 3 versions refusées : pastille dorée, languette de parchemin, tache d'encre) - texte blanc sur une bande sombre de la
// couleur de la carte, fondue aux deux bouts, bordée de deux filets lumineux ; en haut à droite de la carte, petite, filets atténués (« plus discret »).
// Images blanches teintées ici, générées par Tools/make_new_band.py (Assets/Resources/NewBadge). Temps réel : le jeu est en
// pause pendant le choix. UpgradeUI appelle Show / Hide.
public class NewCardBadge : MonoBehaviour
{
    private const float PosX = 112f;                      // depuis le milieu de la carte : à droite, sans toucher la lueur du bord
    private const float PosY = 4f;                        // depuis le haut de la carte, au-dessus de la ligne du titre
    private static readonly Vector2 Size = new Vector2(200f, 50f);
    private const float AppearTime = 0.28f;

    private RectTransform _bands;
    private CanvasGroup _group;
    private Image _band, _glow;
    private TextMeshProUGUI _label;
    private Color _light;
    private float _delay, _t = -1f;                       // _t : temps depuis Show, < 0 = caché

    public static NewCardBadge Create(RectTransform card, TMP_Text style)
    {
        var go = new GameObject("NewBadge", typeof(RectTransform), typeof(CanvasGroup));
        var rt = (RectTransform)go.transform;
        rt.SetParent(card, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(PosX, PosY);
        rt.sizeDelta = Size;
        var badge = go.AddComponent<NewCardBadge>();
        badge.Build(rt, style);
        go.SetActive(false);
        return badge;
    }

    private void Build(RectTransform rt, TMP_Text style)
    {
        _group = GetComponent<CanvasGroup>();
        _group.blocksRaycasts = false;
        _group.interactable = false;

        _bands = NewRect("Bands", rt, Size);
        _band = NewRect("Band", _bands, Size).gameObject.AddComponent<Image>();
        _band.sprite = Resources.Load<Sprite>("NewBadge/Band");
        _band.raycastTarget = false;
        _glow = NewRect("Glow", _bands, Size).gameObject.AddComponent<Image>();
        _glow.sprite = Resources.Load<Sprite>("NewBadge/BandGlow");
        _glow.raycastTarget = false;

        _label = NewRect("Label", rt, new Vector2(114f, 26f)).gameObject.AddComponent<TextMeshProUGUI>();
        if (style != null)
        {
            _label.font = style.font;
            _label.fontSharedMaterial = HudBar.OutlinedMaterial(style.fontSharedMaterial, 0.16f, new Color32(0x14, 0x0C, 0x0A, 0xFF));
        }
        _label.alignment = TextAlignmentOptions.Center;
        _label.textWrappingMode = TextWrappingModes.NoWrap;
        _label.enableAutoSizing = true;
        _label.fontSizeMax = 21f;
        _label.fontSizeMin = 12f;
        _label.characterSpacing = 3f;
        _label.color = Color.white;
        _label.raycastTarget = false;
    }

    public void Show(float delay, UpgradeBranch branch)
    {
        _delay = Mathf.Max(0f, delay);
        switch (branch)
        {
            case UpgradeBranch.Aether: _band.color = new Color32(74, 14, 14, 255); _light = new Color32(255, 110, 70, 255); break;
            case UpgradeBranch.Kael:   _band.color = new Color32(8, 52, 34, 255);  _light = new Color32(70, 235, 140, 255); break;
            case UpgradeBranch.Lyra:   _band.color = new Color32(12, 30, 84, 255); _light = new Color32(90, 180, 255, 255); break;
            default:                   _band.color = new Color32(62, 34, 12, 255); _light = new Color32(255, 200, 90, 255); break;
        }
        Color band = _band.color; band.a = 0.93f; _band.color = band;
        _label.text = Loc.T("NOUVEAU !");
        gameObject.SetActive(true);
        _t = 0f;
        Apply();
    }

    public void Hide()
    {
        _t = -1f;
        gameObject.SetActive(false);
    }

    private void Update()
    {
        if (_t < 0f) return;
        _t += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        Apply();
    }

    // Apparition : fondu, la bande s'ouvre depuis le centre. Ensuite, seuls les filets respirent doucement.
    private void Apply()
    {
        float p = Mathf.Clamp01((_t - _delay) / AppearTime);
        float open = 1f - (1f - p) * (1f - p) * (1f - p);
        _group.alpha = p;
        _bands.localScale = new Vector3(Mathf.Lerp(0.35f, 1f, open), 1f, 1f);
        Color c = _light;
        c.a = 0.45f + 0.10f * Mathf.Sin((_t - _delay) * 2.2f);
        _glow.color = c;
    }

    private static RectTransform NewRect(string name, RectTransform parent, Vector2 size)
    {
        var rt = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rt.SetParent(parent, false);
        rt.sizeDelta = size;
        return rt;
    }
}
