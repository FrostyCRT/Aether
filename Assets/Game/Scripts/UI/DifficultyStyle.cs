using System.Collections.Generic;
using TMPro;
using UnityEngine;

// AJOUTÉ (2026-11-11, retour utilisateur : "mettre plus en valeur la couleur du niveau de difficulté Facile Moyen Difficile dans
// les défis, que ce soit dans l'animation de début ou dans le pause panel, les couleurs on ne les voit pas bien avec ce fond
// derrière [...] pas en rajoutant un fond noir derrière" ; pistes retenues : A + C) -
//  - C : couleurs plus claires et plus saturées (avant : vert / ambre / rouille sombres, proches de l'encre du parchemin) ;
//  - A : le MOT seul reçoit un contour sombre de sa propre teinte et une légère lueur colorée. TextMeshPro n'applique un
//    contour qu'à tout un texte : le mot passe donc par la balise <material="...">, avec un matériau créé ici (un par
//    difficulté et par police) et déclaré au MaterialReferenceManager, où TextMeshPro le retrouve par son nom.
// Utilisé par l'annonce du défi (GameUI) et le menu Pause (PauseMenuUI) : mêmes couleurs partout.
public static class DifficultyStyle
{
    private static readonly Color Easy = new Color32(0x5C, 0xE0, 0x4E, 0xFF);     // vert vif
    private static readonly Color Medium = new Color32(0xFF, 0xB3, 0x1F, 0xFF);   // ambre doré
    private static readonly Color Hard = new Color32(0xFF, 0x4D, 0x3A, 0xFF);     // rouge vif

    // Contour poussé vers l'extérieur (dilatation de la moitié de sa largeur : il ne mange plus l'intérieur des lettres) et
    // lueur faite avec l'ombre adoucie (underlay) : disponible aussi dans le shader « Mobile » du texte du menu Pause, qui
    // n'a pas de lueur et n'active son contour qu'avec le mot-clé OUTLINE_ON.
    private const float OutlineWidth = 0.30f;
    private const float GlowDilate = 0.55f;
    private const float GlowSoftness = 0.75f;
    private const float GlowAlpha = 0.55f;

    private static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();

    public static Color Tint(ChallengeDifficulty difficulty)
    {
        switch (difficulty)
        {
            case ChallengeDifficulty.Easy: return Easy;
            case ChallengeDifficulty.Hard: return Hard;
            default: return Medium;
        }
    }

    // AJOUTÉ (2026-11-22, retour utilisateur : « la couleur du niveau de difficulté dans le pause panel est trop flashy, donc on
    // ne la voit pas assez bien ») - variante SOBRE pour le menu Pause : teintes plus profondes, sans lueur colorée (elle bavait
    // sur le fond du menu), contour sombre gardé. L'annonce de début de partie garde la variante vive.
    private static readonly Color EasySober = new Color32(0x3F, 0xA8, 0x35, 0xFF);
    private static readonly Color MediumSober = new Color32(0xE0, 0x8E, 0x10, 0xFF);
    private static readonly Color HardSober = new Color32(0xD9, 0x3B, 0x2B, 0xFF);

    private static Color Tint(ChallengeDifficulty difficulty, bool sober)
    {
        if (!sober) return Tint(difficulty);
        switch (difficulty)
        {
            case ChallengeDifficulty.Easy: return EasySober;
            case ChallengeDifficulty.Hard: return HardSober;
            default: return MediumSober;
        }
    }

    // AJOUTÉ (2026-12-06, retour utilisateur sur le menu Pause : « la couleur de la difficulté et sa police, c'est un peu
    // bizarrement fait, je veux revenir à quelque chose de plus simple et plus lisible ») - le mot reste dans la police et la
    // taille du texte qui l'entoure, sans contour ni lueur : seule sa couleur change. Teintes claires (comparées en jeu) : le
    // fond du menu Pause est gris moyen, un rouge ou un ambre plus foncé s'y perdait.
    // MODIFIÉ (2026-12-06, retours utilisateur : « trop doux, insiste » puis « trop flash et vert fluo, un entre-deux ») -
    // teintes intermédiaires, comparées en jeu (gras retiré à sa demande).
    private static readonly Color EasyPlain = new Color32(0x86, 0xE0, 0x70, 0xFF);
    private static readonly Color MediumPlain = new Color32(0xFF, 0xC9, 0x40, 0xFF);
    private static readonly Color HardPlain = new Color32(0xFF, 0x84, 0x66, 0xFF);

    // AJOUTÉ (2026-12-07, retour utilisateur : « la lisibilité n'est pas encore entièrement là ») - petite ombre portée sombre
    // sous le mot (comparée en jeu à un contour fin, invisible, et à un contour normal, qui salissait les lettres à cette
    // taille). font = police du texte qui affiche le mot (le matériau en dépend) ; sans police, couleur seule.
    public static string Plain(TMP_FontAsset font, ChallengeDifficulty difficulty, string label)
    {
        Color c = difficulty == ChallengeDifficulty.Easy ? EasyPlain : difficulty == ChallengeDifficulty.Hard ? HardPlain : MediumPlain;
        string word = $"<color=#{ColorUtility.ToHtmlStringRGB(c)}>{label}</color>";
        string name = ShadowMaterialName(font);
        return name != null ? $"<material=\"{name}\">{word}</material>" : word;
    }

    private static string ShadowMaterialName(TMP_FontAsset font)
    {
        if (font == null || font.material == null) return null;
        string name = "Difficulty_Shadow_" + font.GetInstanceID();
        if (Materials.TryGetValue(name, out Material existing) && existing != null) return name;
        Material m = new Material(font.material) { name = name, hideFlags = HideFlags.HideAndDontSave };
        if (!m.HasProperty(ShaderUtilities.ID_UnderlayColor)) return null;
        m.EnableKeyword("UNDERLAY_ON");
        m.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0.08f, 0.06f, 0.04f, 0.85f));
        m.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.6f);
        m.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.6f);
        m.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.2f);
        m.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.35f);
        ShaderUtilities.UpdateShaderRatios(m);
        Materials[name] = m;
        MaterialReferenceManager.AddFontMaterial(TMP_TextUtilities.GetHashCode(name), m);
        return name;
    }

    // Même teinte, très assombrie : le contour fait ressortir le mot sur un fond clair comme sur un fond chargé.
    private static Color Dark(Color c)
    {
        UnityEngine.Color.RGBToHSV(c, out float h, out float s, out float v);
        return UnityEngine.Color.HSVToRGB(h, Mathf.Min(1f, s * 1.05f), 0.22f);
    }

    // Le mot, coloré et habillé, prêt à insérer dans un texte riche écrit avec la police font (le matériau en dépend). Le
    // texte qui l'affiche doit avoir extraPadding à vrai : contour et lueur du mot dépassent ceux du reste du texte.
    public static string Wrap(TMP_FontAsset font, ChallengeDifficulty difficulty, string label, bool sober = false)
    {
        string hex = ColorUtility.ToHtmlStringRGB(Tint(difficulty, sober));
        string name = MaterialName(font, difficulty, sober);
        if (name == null) return $"<color=#{hex}>{label}</color>";
        return $"<material=\"{name}\"><color=#{hex}>{label}</color></material>";
    }

    private static string MaterialName(TMP_FontAsset font, ChallengeDifficulty difficulty, bool sober = false)
    {
        if (font == null || font.material == null) return null;
        string name = "Difficulty_" + difficulty + (sober ? "_Sober_" : "_") + font.GetInstanceID();
        if (Materials.TryGetValue(name, out Material existing) && existing != null) return name;

        Material m = new Material(font.material) { name = name, hideFlags = HideFlags.HideAndDontSave };
        Color c = Tint(difficulty, sober);
        m.EnableKeyword("OUTLINE_ON");
        m.SetFloat(ShaderUtilities.ID_FaceDilate, OutlineWidth * 0.5f);
        m.SetFloat(ShaderUtilities.ID_OutlineWidth, OutlineWidth);
        m.SetColor(ShaderUtilities.ID_OutlineColor, Dark(c));
        if (!sober && m.HasProperty(ShaderUtilities.ID_UnderlayColor))
        {
            m.EnableKeyword("UNDERLAY_ON");
            m.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(c.r, c.g, c.b, GlowAlpha));
            m.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0f);
            m.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, 0f);
            m.SetFloat(ShaderUtilities.ID_UnderlayDilate, GlowDilate);
            m.SetFloat(ShaderUtilities.ID_UnderlaySoftness, GlowSoftness);
        }
        ShaderUtilities.UpdateShaderRatios(m);
        Materials[name] = m;
        MaterialReferenceManager.AddFontMaterial(TMP_TextUtilities.GetHashCode(name), m);
        return name;
    }
}
