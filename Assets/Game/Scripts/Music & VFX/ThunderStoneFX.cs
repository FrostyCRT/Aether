using UnityEngine;

// AJOUTÉ (2026-11-29, retour utilisateur : « pas très spectaculaire [...] un peu plus comme le splash art de la carte ») -
// habillage d'une pierre de la Constellation Orageuse : volutes de fumée dorée et gerbes d'étincelles.
public static class ThunderStoneFX
{
    private static Material _smoke, _spark;

    public static void Attach(Transform holder)
    {
        if (_smoke == null)
        {
            _smoke = new Material(Shader.Find("Sprites/Default")) { mainTexture = FXSprites.Glow().texture };
            _spark = new Material(Shader.Find("Sprites/Default")) { mainTexture = FXSprites.Disc().texture };
        }

        ParticleSystem smoke = New(holder, "GoldSmoke", _smoke, -4);
        var main = smoke.main;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;   // elle suit la pierre : pas de file de points derrière
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.75f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.9f, 1.4f);
        main.startColor = new Color(1f, 0.82f, 0.36f, 0.4f);
        var emission = smoke.emission;
        emission.rateOverTime = 22f;
        var shape = smoke.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.45f;
        var noise = smoke.noise;                     // les volutes se tordent
        noise.enabled = true;
        noise.strength = 0.9f;
        noise.frequency = 0.8f;
        Fade(smoke, 0.4f, 1.35f);
        smoke.Play();

        ParticleSystem sparks = New(holder, "GoldSparks", _spark, 12);
        main = sparks.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.16f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.96f, 0.7f), new Color(1f, 0.72f, 0.15f));
        emission = sparks.emission;
        emission.rateOverTime = 6f;
        shape = sparks.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.48f;
        var renderer = sparks.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.velocityScale = 0.06f;
        renderer.lengthScale = 1.5f;
        Fade(sparks, 1f, 0.3f);
        sparks.Play();
    }

    private static ParticleSystem New(Transform holder, string name, Material material, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(holder, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 60;
        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.sortingOrder = order;
        return ps;
    }

    private static void Fade(ParticleSystem ps, float sizeStart, float sizeEnd)
    {
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, sizeStart, 1f, sizeEnd));
        var color = ps.colorOverLifetime;
        color.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
        color.color = gradient;
    }
}
