using UnityEngine;
using System.Collections.Generic;

// AJOUTÉ (2026-12-08) - cratère laissé par chaque météorite de la Pluie de Météores, d'après l'illustration de la carte :
// terre craquelée à fissures de lave (shader Aether/ScorchedCrater) + volutes de fumée noire qui montent du bord et
// braises qui s'élèvent. Purement visuel : la zone de dégâts/ralentissement reste une MudPuddleZone (visuel caché).
// Vie : fissures qui se propagent du centre (0,2 s), lave chaude pendant la durée de la zone, puis refroidissement et
// effacement (FadeTime). Pool statique remis à zéro à chaque chargement de scène (même patron que MeteorFallVFX).
public static class ScorchedCraterVFX
{
    private const int MaxConcurrent = 16;
    private static readonly Stack<ScorchedCraterRunner> _pool = new Stack<ScorchedCraterRunner>();
    private static int _active;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void HookSceneReset()
    {
        ResetState();
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m) => ResetState();
    private static void ResetState() { _active = 0; _pool.Clear(); }

    public static void Spawn(Vector3 groundPos, float radius, float hotDuration)
    {
        if (_active >= MaxConcurrent) return;
        ScorchedCraterRunner runner = null;
        while (_pool.Count > 0 && runner == null) runner = _pool.Pop();
        if (runner == null) runner = new GameObject("ScorchedCrater").AddComponent<ScorchedCraterRunner>();
        else runner.gameObject.SetActive(true);
        _active++;
        runner.Play(groundPos, radius, hotDuration, Release);
    }

    private static void Release(ScorchedCraterRunner runner)
    {
        _active = Mathf.Max(0, _active - 1);
        runner.gameObject.SetActive(false);
        _pool.Push(runner);
    }
}

public class ScorchedCraterRunner : MonoBehaviour
{
    private const float SpreadTime = 0.22f;
    private const float FadeTime = 1.1f;
    private const float Margin = 0.9f;   // cendre au-delà du bord

    private static readonly int ScaleId = Shader.PropertyToID("_Scale");
    private static readonly int RadiusId = Shader.PropertyToID("_Radius");
    private static readonly int SeedId = Shader.PropertyToID("_Seed");
    private static readonly int HeatId = Shader.PropertyToID("_Heat");
    private static readonly int SpreadId = Shader.PropertyToID("_Spread");
    private static readonly int FadeId = Shader.PropertyToID("_Fade");
    private static Material _smokeMat, _emberMat;
    private static int _order;

    private Transform _quad;
    private Material _mat;
    private MeshRenderer _renderer;
    private ParticleSystem _smoke, _embers;
    private float _age, _hot;
    private System.Action<ScorchedCraterRunner> _onDone;

    public void Play(Vector3 pos, float radius, float hotDuration, System.Action<ScorchedCraterRunner> onDone)
    {
        if (_quad == null) Build();
        _onDone = onDone;
        _age = 0f;
        _hot = hotDuration;
        transform.SetPositionAndRotation(new Vector3(pos.x, 0.02f, pos.z), Quaternion.identity);
        float diameter = (radius + Margin) * 2f;
        _quad.localScale = new Vector3(diameter, 1f, diameter);
        _mat.SetFloat(ScaleId, diameter);
        _mat.SetFloat(RadiusId, radius);
        _mat.SetFloat(SeedId, Random.Range(0f, 97f));
        _mat.SetFloat(HeatId, 1f);
        _mat.SetFloat(SpreadId, 0f);
        _mat.SetFloat(FadeId, 1f);
        // les cratères récents passent au-dessus des anciens (ils se chevauchent souvent)
        _renderer.sortingOrder = -31 + (_order++ % 3);

        var shape = _smoke.shape; shape.radius = radius * 0.9f;
        shape = _embers.shape; shape.radius = radius * 0.8f;
        var emission = _smoke.emission; emission.rateOverTime = 3.6f * radius;
        _smoke.Clear(); _embers.Clear();
        _smoke.Play(); _embers.Play();
        _embers.Emit(Mathf.RoundToInt(8 * radius));   // gerbe à l'impact
    }

    private void Update()
    {
        if (GameManager.Instance != null && GameManager.Instance.IsPaused) return;
        _age += Time.deltaTime;
        _mat.SetFloat(SpreadId, Mathf.Clamp01(_age / SpreadTime));
        // chaleur pleine, puis refroidissement sur le dernier tiers de la zone et pendant l'effacement
        float coolStart = _hot * 0.65f;
        _mat.SetFloat(HeatId, 1f - Mathf.Clamp01((_age - coolStart) / (_hot - coolStart + FadeTime * 0.6f)));
        _mat.SetFloat(FadeId, 1f - Mathf.Clamp01((_age - _hot) / FadeTime));
        if (_age >= _hot - 0.3f && _smoke.isEmitting) { _smoke.Stop(true, ParticleSystemStopBehavior.StopEmitting); _embers.Stop(true, ParticleSystemStopBehavior.StopEmitting); }
        if (_age >= _hot + FadeTime) _onDone?.Invoke(this);
    }

    private void Build()
    {
        var go = new GameObject("CraterGround", typeof(MeshFilter), typeof(MeshRenderer));
        _quad = go.transform;
        _quad.SetParent(transform, false);
        go.GetComponent<MeshFilter>().sharedMesh = ManaWaveVFX.FlatQuad();
        _renderer = go.GetComponent<MeshRenderer>();
        _mat = new Material(Shader.Find("Aether/ScorchedCrater"));
        _renderer.sharedMaterial = _mat;
        _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _renderer.receiveShadows = false;

        if (_smokeMat == null)
        {
            _smokeMat = new Material(Shader.Find("Sprites/Default")) { mainTexture = AuraMistFX.WispTexture() };
            _emberMat = new Material(Shader.Find("Sprites/Default")) { mainTexture = AuraMistFX.DotTexture() };
        }

        // fumée noire : volutes en S qui montent du cratère, comme les panaches sombres de l'illustration
        _smoke = NewSystem("CraterSmoke", _smokeMat, 4, 40);
        var main = _smoke.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 1.9f);
        main.startSpeed = 0f;
        main.startSize3D = true;
        main.startSizeX = new ParticleSystem.MinMaxCurve(1.1f, 1.5f);
        main.startSizeY = new ParticleSystem.MinMaxCurve(1.9f, 2.7f);
        main.startSizeZ = 1f;
        main.startRotation = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
        main.flipRotation = 0.5f;
        main.startColor = new Color(0.13f, 0.11f, 0.11f, 0.95f);
        var shape = _smoke.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radiusThickness = 0.2f;   // surtout du bord, comme les panaches de l'illustration
        shape.rotation = new Vector3(90f, 0f, 0f);
        var vel = _smoke.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.y = new ParticleSystem.MinMaxCurve(0.8f, 1.3f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        var noise = _smoke.noise;
        noise.enabled = true; noise.strength = 0.25f; noise.frequency = 0.6f; noise.scrollSpeed = 0.3f;
        Fade(_smoke, 0.7f, 1.3f, 0.2f);

        // braises : points or qui jaillissent puis montent en ralentissant
        _embers = NewSystem("CraterEmbers", _emberMat, 5, 60);
        main = _embers.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.3f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.24f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.88f, 0.45f), new Color(1f, 0.58f, 0.16f));
        main.gravityModifier = -0.15f;
        shape = _embers.shape;
        shape.shapeType = ParticleSystemShapeType.Hemisphere;
        shape.radiusThickness = 1f;
        shape.rotation = new Vector3(-90f, 0f, 0f);
        var emission = _embers.emission;
        emission.rateOverTime = 5f;
        var limit = _embers.limitVelocityOverLifetime;
        limit.enabled = true; limit.limit = 0.6f; limit.dampen = 0.08f;
        Fade(_embers, 1f, 0.5f, 0.1f);
    }

    private ParticleSystem NewSystem(string name, Material mat, int order, int max)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.maxParticles = max;
        main.playOnAwake = false;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.sortingOrder = order;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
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

    private void OnDestroy()
    {
        if (_mat != null) Destroy(_mat);
    }
}
