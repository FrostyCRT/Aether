using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// AJOUTÉ (2026-12-24, retour utilisateur : le bandeau de déblocage prenait une place des récompenses sur l'écran de fin,
// « mettre un pop up quand on retourne dans le menu à un endroit pas gênant, de quelques secondes »).
// Au retour au menu après une ou plusieurs parties Classiques qui ont fait avancer le déblocage de Kael ou de Lyra
// (MetaProgressionManager.ConsumeMenuUnlockGain), une petite carte sombre au liseré de la couleur du héros apparaît en haut à
// gauche, sous l'encart « Dernière partie » (en bas à gauche elle cachait le bouton « ? » et les pieds du héros) : « Déblocage de Kael  +1 800 (max) » et la barre qui passe de l'ancien au nouveau total (UnlockStripReveal),
// puis elle repart d'elle-même. Purement informative : ne capte aucun clic.
public class UnlockToast : MonoBehaviour
{
    private const float Width = 470f, Height = 84f, Left = 30f, Top = 186f;
    private const float StartDelay = 0.9f, SlideIn = 0.45f, Hold = 4.2f, FadeOut = 0.55f;

    private static readonly Color PanelColor = new Color32(0x12, 0x0F, 0x1B, 0xF2);
    private static readonly Color TitleColor = new Color32(0xED, 0xE4, 0xD3, 0xFF);

    public static void TryShow(RectTransform canvasRoot)
    {
        MetaProgressionManager meta = MetaProgressionManager.Instance;
        if (canvasRoot == null || meta == null) return;
        MetaProgressionManager.UnlockKillsGain g = meta.ConsumeMenuUnlockGain();
        if (g.Target < 1) return;

        var go = new GameObject("UnlockToast", typeof(RectTransform), typeof(CanvasGroup));
        var rt = (RectTransform)go.transform;
        rt.SetParent(canvasRoot, false);
        rt.SetAsLastSibling();
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.sizeDelta = new Vector2(Width, Height);
        rt.anchoredPosition = new Vector2(Left, -Top);
        var group = go.GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;
        go.AddComponent<UnlockToast>().Build(g);
    }

    private void Build(MetaProgressionManager.UnlockKillsGain g)
    {
        Color accent = SkillTreeStyle.Accent(g.Target == 1 ? SkillTreeData.CharacterBranch.Gardien : SkillTreeData.CharacterBranch.Fantome);
        RectTransform root = (RectTransform)transform;

        // même construction que les pastilles de monnaie : liseré de couleur + fond sombre
        Image border = NewImage("Border", root, accent);
        Stretch(border.rectTransform, 0f);
        Image fill = NewImage("Fill", root, PanelColor);
        Stretch(fill.rectTransform, 2f);

        var stripGo = new GameObject("Strip", typeof(RectTransform), typeof(CanvasGroup));
        var srt = (RectTransform)stripGo.transform;
        srt.SetParent(root, false);
        Stretch(srt, 4f);
        var strip = stripGo.AddComponent<UnlockStripReveal>();
        strip.Build(TitleColor);
        string name = MetaProgressionManager.GetCharacterDisplayName(g.Target);
        strip.Setup(Loc.F("Déblocage de {0}", name), g.Gained, g.Capped, g.Before, g.After,
            MetaProgressionManager.UnlockKillsTarget(g.Target), accent, "#FFD34D");
        strip.Group.alpha = 0f;

        StartCoroutine(Play(strip.Group));
    }

    private IEnumerator Play(CanvasGroup strip)
    {
        CanvasGroup group = GetComponent<CanvasGroup>();
        RectTransform rt = (RectTransform)transform;
        Vector2 home = rt.anchoredPosition;
        yield return new WaitForSecondsRealtime(StartDelay);

        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / SlideIn)
        {
            float e = 1f - Mathf.Pow(1f - Mathf.Clamp01(t), 3f);
            group.alpha = e;
            rt.anchoredPosition = home + new Vector2(0f, 22f * (1f - e));
            yield return null;
        }
        group.alpha = 1f;
        rt.anchoredPosition = home;
        strip.alpha = 1f;   // lance la barre et le compte du gain (UnlockStripReveal)

        yield return new WaitForSecondsRealtime(Hold);

        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / FadeOut)
        {
            group.alpha = 1f - Mathf.Clamp01(t);
            rt.anchoredPosition = home + new Vector2(0f, 12f * Mathf.Clamp01(t));
            yield return null;
        }
        Destroy(gameObject);
    }

    private static Image NewImage(string name, RectTransform parent, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        var img = go.GetComponent<Image>();
        img.rectTransform.SetParent(parent, false);
        img.sprite = UnlockProgressBar.Rounded;
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = 1.0f;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private static void Stretch(RectTransform rt, float inset)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(inset, inset);
        rt.offsetMax = new Vector2(-inset, -inset);
    }
}
