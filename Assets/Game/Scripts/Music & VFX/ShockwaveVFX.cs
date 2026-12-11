using UnityEngine;

// AJOUTÉ (2026-12-10, retour utilisateur : « quand un boss spawn, il y a un petit anneau de couleur autour de lui, sauf que
// c'est un prefab simple, rend le plus beau visuellement et plus fluide fondu ») - onde de choc au sol de l'arrivée d'un
// boss, à la place des anneaux en trait fin (ExpandingRingVFX, LineRenderer de 0,12 m d'épaisseur, couleur unie).
// Deux sprites dessinés par le code, posés à plat :
//   - Wave : front lumineux net + traînée douce qui s'estompe vers l'intérieur + léger halo à l'extérieur ;
//   - Edge : liseré fin et clair sur le front (donne le « tranchant » de l'onde).
// L'onde s'étend en ease-out (rapide puis freine), s'affine et s'efface en douceur. Temps : BossIntro.DeltaTime (temps réel
// pendant le gel de l'arrivée). Effet rare (arrivée des boss) : pas de pool.
public class ShockwaveVFX : MonoBehaviour
{
    private const float FrontAt = 0.9f;   // le front est dessiné à 90 % du rayon du sprite

    private static Sprite _wave, _edge;

    private SpriteRenderer _waveSr, _edgeSr;
    private float _radius, _duration, _delay, _elapsed;
    private Color _color, _edgeColor;

    public static void Spawn(Vector3 groundPos, float radius, Color color, float duration, float delay = 0f)
    {
        GameObject go = new GameObject("ShockwaveVFX");
        go.transform.position = groundPos;
        ShockwaveVFX fx = go.AddComponent<ShockwaveVFX>();
        fx._radius = radius;
        fx._duration = Mathf.Max(0.1f, duration);
        fx._delay = delay;
        fx._color = color;
        fx._edgeColor = Color.Lerp(color, Color.white, 0.6f);
        fx._waveSr = FXSprites.MakeRenderer(go.transform, "Wave", Wave(), 18, 0f);
        fx._edgeSr = FXSprites.MakeRenderer(go.transform, "Edge", Edge(), 19, 0.01f);
        fx.Apply(0f, 0f);
    }

    private void Update()
    {
        _elapsed += BossIntro.DeltaTime;
        float e = _elapsed - _delay;
        if (e < 0f) return;
        float t = e / _duration;
        if (t >= 1f) { Destroy(gameObject); return; }

        float k = FXSprites.EaseOutCubic(t);
        float r = Mathf.Lerp(_radius * 0.12f, _radius, k);
        float fadeIn = FXSprites.Smooth(Mathf.Clamp01(e / 0.07f));
        float fadeOut = Mathf.Pow(1f - t, 1.6f);
        Apply(r, fadeIn * fadeOut);
    }

    private void Apply(float r, float alpha)
    {
        float diameter = Mathf.Max(0.01f, r * 2f / FrontAt);
        FXSprites.SetFlat(_waveSr, diameter, 0f);
        FXSprites.SetFlat(_edgeSr, diameter, 0f);
        _waveSr.color = FXSprites.A(_color, _color.a * alpha * 0.85f);
        _edgeSr.color = FXSprites.A(_edgeColor, alpha);
    }

    // ---- sprites ----

    // partagés avec ExpandingRingVFX (même rendu pour tous les anneaux d'impact du jeu)
    internal static Sprite WaveSprite => Wave();
    internal static Sprite EdgeSprite => Edge();
    internal const float SpriteFront = FrontAt;

    private static Sprite Wave()
    {
        if (_wave != null) return _wave;
        _wave = Make(r =>
        {
            float front = Band(r, FrontAt, 0.035f);
            float trail = r < FrontAt ? 0.55f * Mathf.Pow(FXSprites.Smooth((r - 0.35f) / (FrontAt - 0.35f)), 2.2f) : 0f;
            float halo = r >= FrontAt ? 0.4f * FXSprites.Smooth((1f - r) / (1f - FrontAt)) : 0f;
            return Mathf.Max(front, Mathf.Max(trail, halo));
        });
        return _wave;
    }

    private static Sprite Edge()
    {
        if (_edge != null) return _edge;
        _edge = Make(r => 0.9f * Band(r, FrontAt - 0.005f, 0.012f));
        return _edge;
    }

    private static float Band(float r, float c, float hw) => FXSprites.Smooth(1f - Mathf.Abs(r - c) / hw);

    private static Sprite Make(System.Func<float, float> alphaAt)
    {
        const int n = 512;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
        Color[] px = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                px[y * n + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(alphaAt(Mathf.Sqrt(u * u + v * v))));
            }
        tex.SetPixels(px);
        tex.Apply(true);
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
    }
}
