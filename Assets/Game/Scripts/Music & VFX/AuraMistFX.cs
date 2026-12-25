using UnityEngine;

// AJOUTÉ (2026-12-08) - partie « en volume » de l'Aura de mana, d'après l'illustration de la carte (AuraV2.png) :
// volutes de brume verte qui montent du bord de la zone et poussières dorées qui s'élèvent du tourbillon. Le sol
// (vortex, liseré, brume plate) est dessiné par le shader Aether/AuraSigil. Objet indépendant du héros (pas d'échelle
// ni de rotation héritées) : WeaponAura le place chaque image au centre de la zone (Place) ; les particules sont en
// espace local, elles suivent donc la zone sans laisser de traînée derrière Kael.
public class AuraMistFX : MonoBehaviour
{
    public static readonly Color WispColor = new Color(0.38f, 0.74f, 0.54f, 0.26f);   // ADOUCI 2026-12-08 (0,72 -> 0,42), puis 2026-12-19 (0,42 -> 0,26 : « brume trop épaisse »)
    public static readonly Color MoteColor = new Color(1f, 0.97f, 0.72f, 0.95f);

    private static Material _wispMaterial, _moteMaterial;
    private ParticleSystem _wisps, _motes;

    public static AuraMistFX Create(string name)
    {
        var go = new GameObject(name);
        var fx = go.AddComponent<AuraMistFX>();
        fx.Build();
        return fx;
    }

    public void Place(Vector3 groundCenter) => transform.SetPositionAndRotation(groundCenter, Quaternion.identity);

    // Volutes sur le liseré (le rayon des dégâts), poussières sur tout le disque ; débit proportionnel au périmètre /
    // à la surface pour garder la même densité quand le rayon grandit (palier 2 : +40 %).
    public void SetRadius(float radius)
    {
        if (_wisps == null) return;
        var shape = _wisps.shape;
        shape.radius = radius;
        var emission = _wisps.emission;
        // ALLÉGÉ (2026-12-24, retour utilisateur : « un peu trop de particules dans l'aura », « trop d'éléments graphiques et trop
        // épais ») - volutes 1,9 -> 1,0 par mètre de rayon, poussières 0,30 -> 0,09 par m² (environ 3 fois moins).
        emission.rateOverTime = 1.0f * radius;
        shape = _motes.shape;
        shape.radius = radius * 1.05f;
        emission = _motes.emission;
        emission.rateOverTime = 0.09f * radius * radius;
    }

    private void Build()
    {
        if (_wispMaterial == null)
        {
            _wispMaterial = new Material(Shader.Find("Sprites/Default")) { mainTexture = WispTexture() };
            _moteMaterial = new Material(Shader.Find("Sprites/Default")) { mainTexture = DotTexture() };
        }

        // ---- volutes : traînées de fumée en S qui naissent au bord, montent, s'écartent un peu et s'effacent
        _wisps = NewSystem("AuraWisps", _wispMaterial, 2, 140);
        var main = _wisps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 2.8f);
        main.startSpeed = 0f;
        main.startSize3D = true;
        main.startSizeX = new ParticleSystem.MinMaxCurve(1.5f, 2.1f);
        main.startSizeY = new ParticleSystem.MinMaxCurve(2.2f, 3.0f);
        main.startSizeZ = 1f;
        main.startRotation = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
        main.flipRotation = 0.5f;
        main.startColor = WispColor;
        var shape = _wisps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radiusThickness = 0.06f;
        shape.rotation = new Vector3(90f, 0f, 0f);   // cercle posé au sol (XZ)
        var vel = _wisps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.y = new ParticleSystem.MinMaxCurve(0.55f, 0.95f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.radial = new ParticleSystem.MinMaxCurve(0.10f, 0.30f);
        var noise = _wisps.noise;
        noise.enabled = true;
        noise.strength = 0.22f;
        noise.frequency = 0.45f;
        noise.scrollSpeed = 0.25f;
        noise.damping = true;
        var rot = _wisps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
        Fade(_wisps, 0.75f, 1.25f, 0.25f);

        // ---- poussières : petits points dorés qui s'élèvent lentement du tourbillon en scintillant
        _motes = NewSystem("AuraMotes", _moteMaterial, 3, 120);
        main = _motes.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.6f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.11f, 0.22f);
        main.startColor = MoteColor;
        shape = _motes.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radiusThickness = 1f;
        shape.rotation = new Vector3(90f, 0f, 0f);
        vel = _motes.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.y = new ParticleSystem.MinMaxCurve(0.35f, 1.0f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        // CORRIGÉ (2026-12-25, erreur console « Particle Orbital Velocity curves must all be in the same mode ») - les 3 axes
        // orbitaux doivent avoir le même mode : X et Z passent aussi en « deux constantes » (à 0).
        vel.orbitalX = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.orbitalZ = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.orbitalY = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);   // elles tournent avec le vortex
        var color = _motes.colorOverLifetime;
        color.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.35f, 0.45f),
                          new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });   // scintillement
        color.color = g;

        SetRadius(6.5f);
        _wisps.Play();
        _motes.Play();
    }

    private ParticleSystem NewSystem(string name, Material material, int order, int max)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.maxParticles = max;
        main.playOnAwake = true;
        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.sortingOrder = order;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return ps;
    }

    private static void Fade(ParticleSystem ps, float sizeStart, float sizeEnd, float peak)
    {
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, sizeStart, 1f, sizeEnd));
        var color = ps.colorOverLifetime;
        color.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, peak), new GradientAlphaKey(0f, 1f) });
        color.color = g;
    }

    // Traînée de fumée en S, à la manière des volutes peintes de l'illustration : un brin principal qui ondule et
    // s'affine en montant, un brin secondaire plus fin, bords irréguliers. Blanc + alpha, teinté par la particule.
    private static Texture2D _wispTex;
    internal static Texture2D WispTexture()   // aussi la fumée des cratères (ScorchedCraterVFX)
    {
        if (_wispTex != null) return _wispTex;
        const int W = 64, H = 128;
        _wispTex = new Texture2D(W, H, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "AuraWisp" };
        var px = new Color32[W * H];
        for (int y = 0; y < H; y++)
        {
            float v = y / (H - 1f);
            float c1 = 0.5f + 0.24f * Mathf.Sin(v * 7.0f + 0.4f) * (0.25f + 0.75f * v);   // S plus marqué : volute, pas colonne
            float c2 = 0.5f + 0.22f * Mathf.Sin(v * 6.3f + 2.3f) * (0.2f + 0.8f * v);
            float w1 = Mathf.Lerp(0.20f, 0.07f, v), w2 = Mathf.Lerp(0.09f, 0.035f, v);
            float vert = Mathf.SmoothStep(0f, 1f, v / 0.2f) * (1f - Mathf.SmoothStep(0f, 1f, (v - 0.5f) / 0.5f));
            for (int x = 0; x < W; x++)
            {
                float u = x / (W - 1f);
                float n = Mathf.PerlinNoise(u * 7f, v * 11f);
                float a1 = Mathf.Exp(-Mathf.Pow((u - c1) / (w1 * (0.8f + 0.4f * n)), 2f));
                float a2 = Mathf.Exp(-Mathf.Pow((u - c2) / w2, 2f)) * 0.55f * Mathf.Clamp01(v * 2f);
                float core = Mathf.Max(a1, a2);
                float a = Mathf.Clamp01(core * 0.95f * vert * (0.7f + 0.3f * n));
                // cœur clair, bords plus foncés : le liseré d'une volute peinte à l'aquarelle
                byte lum = (byte)(255f * Mathf.Lerp(0.78f, 1f, Mathf.Clamp01(core * 1.4f - 0.2f)));
                px[y * W + x] = new Color32(lum, lum, lum, (byte)(a * 255f));
            }
        }
        _wispTex.SetPixels32(px);
        _wispTex.Apply(true, true);
        return _wispTex;
    }

    // Point lumineux doux (cœur plein + halo) pour les poussières.
    private static Texture2D _dotTex;
    internal static Texture2D DotTexture()
    {
        if (_dotTex != null) return _dotTex;
        const int S = 32;
        _dotTex = new Texture2D(S, S, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "AuraMote" };
        var px = new Color32[S * S];
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float d = new Vector2(x - (S - 1) * 0.5f, y - (S - 1) * 0.5f).magnitude / (S * 0.5f);
                float a = Mathf.Clamp01(1f - d / 0.32f) * 0.85f + Mathf.Clamp01(1f - d) * Mathf.Clamp01(1f - d) * 0.45f;
                px[y * S + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
            }
        _dotTex.SetPixels32(px);
        _dotTex.Apply(true, true);
        return _dotTex;
    }
}
