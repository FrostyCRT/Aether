using TMPro;
using UnityEngine;

// AJOUTÉ (2026-12-24, demande utilisateur) - largeur commune des pastilles d'Or / d'Éclats (arbre de compétences, Réputation,
// Personnages) : la pastille épouse le nombre (icône à gauche, chiffres à droite), comme celle de l'arbre depuis l'origine.
public static class CurrencyPillFit
{
    public const float MinWidth = 150f, Gap = 16f;

    public static float Width(TMP_Text text)
    {
        if (text == null) return MinWidth;
        return Mathf.Max(MinWidth, 62f + text.GetPreferredValues(text.text).x + 26f);
    }
}
