using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// AJOUTÉ (2026-12-24, retours utilisateur : « les couleurs ne sont pas du tout visibles... avec cette police les lettres sont très
// proches, surtout en noir », puis « oui » pour l'appliquer à tous les boutons parchemin) - rendu commun du texte des boutons en
// parchemin (onglets du menu, Jouer, achat de l'arbre, cartes et apparences de la Réputation, page Personnages).
// Choisi après comparaison en jeu de 17 variantes, contraste mesuré sur captures (rapport WCAG texte / parchemin) :
//  - le matériau par défaut de Bangers a un CONTOUR NOIR (0,2) : sur un texte foncé il épaissit et colle les lettres ;
//  - ACTIF : brun très foncé SANS contour, lettres un peu plus grasses (dilate 0,06) et espacées (+5) -> 9,9:1, lettres nettes ;
//  - ÉTEINT (bouton inactif : déjà acheté, sélectionné, pas assez de monnaie...) : parchemin assombri OPAQUE (DisabledTint ;
//    l'ancien parchemin à moitié transparent devenait une bouillie sombre, 3,5:1 au mieux) + texte crème à fin contour brun
//    -> 5,6:1, et l'état inactif se lit tout de suite.
// Les polices de repli (chinois, japonais, coréen) reprennent les réglages du matériau : le rendu suit dans toutes les langues.
public static class ParchmentLabel
{
    public static readonly Color ActiveText = new Color32(0x2E, 0x22, 0x16, 0xFF);
    public static readonly Color InactiveText = new Color32(0xFF, 0xF3, 0xDA, 0xFF);
    public static readonly Color DisabledTint = new Color32(0x7E, 0x76, 0x6C, 0xFF);   // parchemin éteint (opaque)
    public const float Spacing = 5f;

    private static readonly Dictionary<Material, Material[]> _mats = new Dictionary<Material, Material[]>();

    // À appeler une fois : texte qui rétrécit plutôt que de déborder (l'espacement élargit les mots, langues longues).
    public static void Prepare(TMP_Text label)
    {
        if (label == null) return;
        if (!label.enableAutoSizing)
        {
            label.fontSizeMax = label.fontSize;
            label.fontSizeMin = Mathf.Round(label.fontSize * 0.6f);
            label.enableAutoSizing = true;
        }
        label.characterSpacing = Spacing;
    }

    // Bouton dont l'état inactif passe par la teinte « désactivé » du Button : parchemin éteint opaque.
    public static void PrepareButton(Button button)
    {
        if (button == null) return;
        ColorBlock cb = button.colors;
        cb.disabledColor = DisabledTint;
        button.colors = cb;
        Prepare(button.GetComponentInChildren<TMP_Text>(true));
    }

    // Bouton dont le code teinte lui-même le parchemin (Image.color) : la teinte « désactivé » du Button doit rester neutre,
    // sinon les deux assombrissements s'additionnent.
    public static void NeutralDisabledTint(Button button)
    {
        if (button == null) return;
        ColorBlock cb = button.colors;
        cb.disabledColor = Color.white;
        button.colors = cb;
    }

    public static void Apply(TMP_Text label, bool active)
    {
        if (label == null || label.font == null) return;
        Material src = label.font.material;
        if (!_mats.TryGetValue(src, out Material[] pair) || pair[0] == null)
        {
            var on = new Material(src) { name = src.name + " (parchemin)" };
            on.SetFloat(ShaderUtilities.ID_OutlineWidth, 0f);
            on.SetFloat(ShaderUtilities.ID_FaceDilate, 0.06f);
            var off = new Material(src) { name = src.name + " (parchemin éteint)" };
            off.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.18f);
            off.SetColor(ShaderUtilities.ID_OutlineColor, new Color32(0x2A, 0x1D, 0x10, 0xFF));
            off.SetFloat(ShaderUtilities.ID_FaceDilate, 0.04f);
            pair = new[] { on, off };
            _mats[src] = pair;
        }
        Material m = active ? pair[0] : pair[1];
        if (label.fontSharedMaterial != m) label.fontSharedMaterial = m;
        label.color = active ? ActiveText : InactiveText;
        label.characterSpacing = Spacing;
    }
}
