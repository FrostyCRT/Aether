using UnityEngine;

// AJOUTE (2026-09-19) - sprites de lumière de l'onglet Compétences, générés en code (même
// principe que CharacterAmbientFX : zéro asset à importer/maintenir). Créés à la première
// demande, partagés par tous les nœuds / liaisons / lueurs, recréés si Unity les a détruits.
//
// (Un premier essai avec des PNG générés puis importés a donné des alphas faux - le halo
// central sortait à 17 % au lieu de 100 % - ; la génération à l'exécution évite tout le
// problème d'import : compression, mode de sprite, espace colorimétrique.)
public static class TreeSprites
{
    private static Sprite _glow, _ring, _ray;

    // Halo radial doux : coeur lumineux, queue qui s'éteint avant le bord (aucune arête carrée).
    public static Sprite Glow => Get(ref _glow, 128, 128, (u, v) =>
    {
        float r = Mathf.Sqrt(u * u + v * v);
        float g = Mathf.Exp(-r * r * 4.5f);
        return g * (1f - Smooth(0.72f, 1f, r));
    });

    // Couronne : le maximum de lumière est juste au-delà du cadre d'un médaillon (rayon ~0,5 du
    // sprite), pas au centre (caché de toute façon par le médaillon).
    // Liseré serré autour d'un médaillon maîtrisé : trait net à 0,75 du rayon, léger débord lumineux vers l'extérieur.
    private static Sprite _tightHalo;
    public static Sprite TightHalo => Get(ref _tightHalo, 192, 192, (u, v) =>
    {
        float r = Mathf.Sqrt(u * u + v * v);
        float line = (r - 0.755f) / 0.045f;
        return Mathf.Exp(-line * line) * (1f - Smooth(0.94f, 1f, r));
    });

    // Débord lumineux du liseré, à part (2026-12-21) : sa force dépend du décor (SkillNode), pas celle du trait.
    private static Sprite _tightHaloTail;
    public static Sprite TightHaloTail => Get(ref _tightHaloTail, 192, 192, (u, v) =>
    {
        float r = Mathf.Sqrt(u * u + v * v);
        float outer = (r - 0.80f) / 0.11f;
        return (r > 0.755f ? 0.45f * Mathf.Exp(-outer * outer) : 0f) * (1f - Smooth(0.94f, 1f, r));
    });

    // AJOUTÉ (2026-12-23) - nœuds achetables : le sprite est posé sur un carré 108/92 du cadre (marge de 8 px de chaque
    // côté) pour qu'un léger halo puisse déborder ; la bande des images « Cadre » (42,5 à 46 px de rayon sur 54) tombe
    // donc entre 0,787 et 0,852 du rayon du sprite.
    private static float CadreBand(float r) => Smooth(0.765f, 0.795f, r) * (1f - Smooth(0.845f, 0.865f, r));
    private static float CadreHalo(float r) { float d = (r - 0.82f) / 0.075f; return Mathf.Exp(-d * d) * (1f - Smooth(0.94f, 1f, r)); }

    // Cadre doré permanent (respire dans SkillNode).
    private static Sprite _cadreGlow;
    public static Sprite CadreGlow => Get(ref _cadreGlow, 256, 256, (u, v) =>
    {
        float r = Mathf.Sqrt(u * u + v * v);
        return Mathf.Max(CadreBand(r), 0.40f * CadreHalo(r));
    });

    // Reflet qui glisse sur le cadre : tête lumineuse à l'angle 0 (à droite), traînée qui s'éteint dans le sens horaire.
    private static Sprite _sheenArc;
    public static Sprite SheenArc => Get(ref _sheenArc, 256, 256, (u, v) =>
    {
        float r = Mathf.Sqrt(u * u + v * v);
        float ang = Mathf.Atan2(v, u);                       // 0 = tête ; > 0 = devant (sens antihoraire), < 0 = traînée
        float along = ang >= 0f ? Mathf.Exp(-(ang * ang) / 0.004f) : Mathf.Exp(ang / 0.35f);
        return Mathf.Max(CadreBand(r), 0.55f * CadreHalo(r)) * along;
    });

    // Longue traînée du reflet (teintée dorée dans SkillNode), même tête que SheenArc mais qui s'éteint sur ~140°.
    private static Sprite _sheenTail;
    public static Sprite SheenTail => Get(ref _sheenTail, 256, 256, (u, v) =>
    {
        float r = Mathf.Sqrt(u * u + v * v);
        float ang = Mathf.Atan2(v, u);
        float along = ang >= 0f ? Mathf.Exp(-(ang * ang) / 0.004f) : Mathf.Exp(ang / 1.1f);
        return Mathf.Max(CadreBand(r), 0.45f * CadreHalo(r)) * along;
    });

    public static Sprite Ring => Get(ref _ring, 128, 128, (u, v) =>
    {
        float r = Mathf.Sqrt(u * u + v * v);
        float d = (r - 0.5f) / 0.2f;
        float a = Mathf.Exp(-d * d) + 0.30f * Mathf.Exp(-r * r * 7f);
        return a * (1f - Smooth(0.8f, 1f, r));
    });

    // Rayon de lumière vertical : bord gaussien en largeur ; le plus lumineux vers le HAUT (côté
    // source), qui s'éteint en descendant.
    public static Sprite Ray => Get(ref _ray, 32, 256, (u, v) =>
    {
        float across = Mathf.Exp(-u * u * 4.5f) * (1f - Smooth(0.7f, 1f, Mathf.Abs(u)));
        float t = v * 0.5f + 0.5f; // 0 = bas, 1 = haut
        float along = Mathf.Pow(Smooth(0f, 0.85f, t), 1.3f) * (1f - Smooth(0.92f, 1f, t));
        return across * along;
    });

    // smoothstep "shader" (bords e0/e1 -> 0..1). Attention : Mathf.SmoothStep(from, to, t) d'Unity
    // n'est PAS cette fonction (elle interpole entre deux valeurs) ; l'utiliser comme un smoothstep
    // GLSL donnait des halos ~4x trop faibles.
    public static float Smooth(float e0, float e1, float x)
    {
        float t = Mathf.Clamp01((x - e0) / (e1 - e0));
        return t * t * (3f - 2f * t);
    }

    private static Sprite Get(ref Sprite cache, int w, int h, System.Func<float, float, float> alphaAt)
    {
        if (cache != null) return cache;

        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.DontUnloadUnusedAsset
        };
        Color32[] px = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w * 2f - 1f;
                float v = (y + 0.5f) / h * 2f - 1f;
                px[y * w + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alphaAt(u, v)) * 255f + 0.5f));
            }
        tex.SetPixels32(px);
        tex.Apply(false, true);

        cache = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        cache.hideFlags = HideFlags.DontUnloadUnusedAsset;
        return cache;
    }
}
