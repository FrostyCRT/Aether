using UnityEngine;
using System.Collections;
using System.Collections.Generic;

// AJOUTÉ (2026-10-22, retour utilisateur sur la fusion "Terre Calcinée" : "il faut revoir cette fusion, il faut
// trouver une idée originale qui se démarque des autres fusions [...] météorite qui tombe du ciel ?") - jusqu'ici
// cette fusion réutilisait tel quel le prefab de flaque de la Boue (juste teinté orange, en spirale) : aucune
// identité visuelle propre. Ce composant gère UNIQUEMENT l'objet qui tombe du ciel pendant la fenêtre de télégraphe
// au sol (voir WeaponFusionScorchedEarth, qui pilote GroundTelegraphFX en parallèle pour le cercle de danger) -
// l'impact lui-même (déflagration) réutilise FireExplosionVFX tel quel, déjà au niveau de qualité visé (retour
// utilisateur sur la Boule de feu : "ça tu l'as bien réussi en terme de graphismes"). Billboard caméra directe
// (transform.rotation = cam.rotation), même convention que BossFX.UpdatePillar - pas FXSprites.SetFlat (qui pose à
// PLAT au sol, review pour un effet aérien qui tombe, pas un décalque au sol). Pool statique de Runner réutilisés,
// même patron anti-churn que FireExplosionVFX/ImpactSparkVFX/ExpandingRingVFX.
public static class MeteorFallVFX
{
    private const int MaxConcurrent = 12;

    private static readonly Stack<MeteorFallRunner> _pool = new Stack<MeteorFallRunner>();
    private static int _activeCount = 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void HookSceneReset()
    {
        ResetState();
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode) => ResetState();

    private static void ResetState()
    {
        _activeCount = 0;
        _pool.Clear();
    }

    // landPosition : point d'impact au sol (déjà choisi par l'appelant, même position que le GroundTelegraphFX).
    // fallDuration : doit correspondre à la fenêtre de windup du télégraphe - le météore touche le sol pile quand
    // le télégraphe atteint sa progression 1 (voir WeaponFusionScorchedEarth.StrikeRoutine).
    // Retourne le Runner (MODIFIÉ 2026-10-23, retour utilisateur : "je veux que ça cible un ennemi en permanence")
    // pour que l'appelant puisse recaler la cible en vol via UpdateLandPosition() tant que l'ennemi verrouillé bouge.
    public static MeteorFallRunner Spawn(Vector3 landPosition, float fallDuration, float startHeight = 13f, float markRadius = 2.2f)
    {
        if (_activeCount >= MaxConcurrent) return null;

        MeteorFallRunner runner = _pool.Count > 0 ? _pool.Pop() : null;
        if (runner == null)
        {
            GameObject go = new GameObject("MeteorFallVFX");
            runner = go.AddComponent<MeteorFallRunner>();
        }
        else
        {
            runner.gameObject.SetActive(true);
        }

        _activeCount++;
        runner.Play(landPosition, fallDuration, startHeight, markRadius, ReturnToPool);
        return runner;
    }

    private static void ReturnToPool(MeteorFallRunner runner)
    {
        _activeCount = Mathf.Max(0, _activeCount - 1);
        runner.gameObject.SetActive(false);
        _pool.Push(runner);
    }
}

// REFAIT (2026-12-08, 2 retours utilisateur le même jour) :
//  1) « on ne voit pas la météorite tombée » - avant : 3 sprites bruns translucides tombant à la verticale (invisible vu de
//     dessus) -> chute EN BIAIS depuis le haut-gauche de l'écran, traînée de feu, fumée, braises.
//  2) « il faut que ce soit bien plus reconnaissable d'une boule de feu dans la fantasy [...] et aussi une zone de warning
//     qui montre où ça tombe » - le rocher 3D (essai intermédiaire) est remplacé par une BOULE DE FEU classique (shader
//     Aether/Fireball sur un quad face caméra : tête ronde blanc-jaune, flammes orange animées, queue effilée orientée à
//     l'opposé du mouvement à l'écran) + MARQUE AU SOL (shader Aether/MeteorMark : sceau de feu or-ambré, couronne de
//     flammes trouée + runes qui s'allument + étoile centrale ; volontairement PAS la grammaire des télégraphes ennemis :
//     ni rouge, ni anneau lisse, ni disque plein). L'ancienne ombre posée par WeaponFusionScorchedEarth est retirée.
// Le point d'impact et la durée de chute ne changent pas (gameplay identique).
public class MeteorFallRunner : MonoBehaviour
{
    // direction d'arrivée (identique pour toutes les météorites) : du haut-gauche de l'écran, en biais
    private static readonly Vector3 SkyOffset = new Vector3(-4.5f, 12f, 3.2f);

    private static readonly Color HaloColor = new Color(1f, 0.62f, 0.2f);
    private const float BallSize = 4.4f;        // côté du quad de la boule (tête ≈ 1,6 m de diamètre)
    private const float HeadV = 0.24f;          // hauteur (0..1) de la tête dans le quad (= _HeadY du shader)
    private const float MarkMargin = 0.6f;      // marge du quad de la marque au-delà du rayon d'impact
    private const float LingerTime = 1.0f;      // la fumée finit de se dissiper après l'impact

    private static readonly int ProgressId = Shader.PropertyToID("_Progress");
    private static readonly int AlphaId = Shader.PropertyToID("_Alpha");
    private static readonly int SeedId = Shader.PropertyToID("_Seed");
    private static Material _smokeMat, _emberMat, _trailMat;

    private Transform _ball, _mark;
    private Material _ballMat, _markMat;
    private SpriteRenderer _halo;
    private TrailRenderer _trail;
    private ParticleSystem _smoke, _embers;
    private Transform _cam;

    private Vector3 _landPosition;
    private float _duration;
    private float _startHeight;
    private float _markRadius;
    private System.Action<MeteorFallRunner> _onComplete;
    private Coroutine _co;

    public void Play(Vector3 landPosition, float duration, float startHeight, float markRadius, System.Action<MeteorFallRunner> onComplete)
    {
        _landPosition = landPosition;
        _duration = Mathf.Max(0.05f, duration);
        _startHeight = startHeight;
        _markRadius = markRadius;
        _onComplete = onComplete;

        EnsureBuilt();

        float seed = Random.Range(0f, 50f);
        _ballMat.SetFloat(SeedId, seed);
        _markMat.SetFloat(SeedId, seed);
        _markMat.SetFloat("_Radius", _markRadius);
        _markMat.SetFloat("_Scale", (_markRadius + MarkMargin) * 2f);
        _mark.localScale = Vector3.one * ((_markRadius + MarkMargin) * 2f);

        transform.position = StartPoint();
        _trail.Clear();
        _smoke.Clear(); _embers.Clear();

        if (_co != null) StopCoroutine(_co);
        _co = StartCoroutine(Animate());
    }

    public void UpdateLandPosition(Vector3 landPosition) { _landPosition = landPosition; }

    private Vector3 StartPoint() => _landPosition + SkyOffset * (_startHeight / SkyOffset.y);

    private void EnsureBuilt()
    {
        if (_ball != null) return;

        if (_smokeMat == null) _smokeMat = new Material(Shader.Find("Sprites/Default")) { mainTexture = AuraMistFX.WispTexture() };
        if (_emberMat == null) _emberMat = new Material(Shader.Find("Sprites/Default")) { mainTexture = AuraMistFX.DotTexture() };
        if (_trailMat == null) _trailMat = new Material(Shader.Find("Sprites/Default")) { mainTexture = FXSprites.Glow().texture };

        // boule de feu (quad face caméra, indépendant du transform racine pour l'orienter librement)
        var ballGO = new GameObject("Fireball");
        ballGO.transform.SetParent(transform, false);
        ballGO.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        var br = ballGO.AddComponent<MeshRenderer>();
        _ballMat = new Material(Shader.Find("Aether/Fireball"));
        br.sharedMaterial = _ballMat;
        br.sortingOrder = 20;
        br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        br.receiveShadows = false;
        _ball = ballGO.transform;

        // marque au sol (posée à plat, en coordonnées monde)
        var markGO = new GameObject("MeteorMark");
        markGO.transform.SetParent(transform, false);
        markGO.AddComponent<MeshFilter>().sharedMesh = ManaWaveVFX.FlatQuad();
        var mr = markGO.AddComponent<MeshRenderer>();
        _markMat = new Material(Shader.Find("Aether/MeteorMark"));
        mr.sharedMaterial = _markMat;
        mr.sortingOrder = -28;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        _mark = markGO.transform;

        _halo = FXSprites.MakeRenderer(transform, "Halo", FXSprites.Glow(), 17, 0f);

        _trail = gameObject.AddComponent<TrailRenderer>();
        _trail.sharedMaterial = _trailMat;
        _trail.time = 0.45f;
        _trail.minVertexDistance = 0.08f;
        _trail.widthMultiplier = 1.6f;
        _trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.35f, 0.65f), new Keyframe(1f, 0f));
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.86f, 0.45f), 0f), new GradientColorKey(new Color(1f, 0.5f, 0.1f), 0.3f),
                          new GradientColorKey(new Color(0.22f, 0.16f, 0.14f), 1f) },
                  new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0.75f, 0.35f), new GradientAlphaKey(0f, 1f) });
        _trail.colorGradient = g;
        _trail.sortingOrder = 16;
        _trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _trail.receiveShadows = false;

        // fumée sombre qui reste derrière la boule (espace monde)
        _smoke = NewSystem("Smoke", _smokeMat, 14, 80);
        var main = _smoke.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 0.95f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.8f, 1.25f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.17f, 0.14f, 0.13f, 0.85f), new Color(0.30f, 0.26f, 0.24f, 0.75f));
        var em = _smoke.emission; em.rateOverTime = 0f; em.rateOverDistance = 4f;
        var sh = _smoke.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.4f;
        Fade(_smoke, 0.8f, 2.0f, 0.15f);

        // braises arrachées à la boule
        _embers = NewSystem("Embers", _emberMat, 21, 140);
        main = _embers.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.65f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.4f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.24f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.92f, 0.55f), new Color(1f, 0.55f, 0.12f));
        em = _embers.emission; em.rateOverTime = 0f; em.rateOverDistance = 10f;
        sh = _embers.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.6f;
        Fade(_embers, 1f, 0.4f, 0.05f);
    }

    private ParticleSystem NewSystem(string name, Material mat, int order, int max)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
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

    // oriente le quad de la boule : face caméra, queue (+Y du quad) à l'opposé du mouvement À L'ÉCRAN, tête sur la position
    private void PlaceBall(Vector3 headPos, Vector3 moveDir, float size)
    {
        if (_cam == null) return;
        Vector2 screen = new Vector2(Vector3.Dot(moveDir, _cam.right), Vector3.Dot(moveDir, _cam.up));
        Vector2 tail = screen.sqrMagnitude > 1e-6f ? -screen.normalized : Vector2.up;
        float angle = Mathf.Atan2(-tail.x, tail.y) * Mathf.Rad2Deg;
        _ball.rotation = _cam.rotation * Quaternion.Euler(0f, 0f, angle);
        _ball.localScale = new Vector3(size, size, 1f);
        Vector3 tailWorld = _cam.right * tail.x + _cam.up * tail.y;
        // recentrage du quad sur la tête + léger décalage vers la caméra (la queue ne s'enfonce pas dans le sol à l'impact)
        _ball.position = headPos + tailWorld * ((0.5f - HeadV) * size) - _cam.forward * 2f;
    }

    private IEnumerator Animate()
    {
        if (_cam == null && Camera.main != null) _cam = Camera.main.transform;
        _ball.gameObject.SetActive(true);
        _mark.gameObject.SetActive(true);
        _halo.enabled = true;
        _trail.emitting = true;
        _smoke.Play(); _embers.Play();

        Vector3 moveDir = -SkyOffset.normalized;

        float t = 0f;
        while (t < _duration)
        {
            t += Time.deltaTime;
            if (_cam == null && Camera.main != null) _cam = Camera.main.transform;

            float p = Mathf.Clamp01(t / _duration);
            float fallP = p * (0.3f + 0.7f * p);                // accélère, mais bouge dès le début
            transform.position = Vector3.Lerp(StartPoint(), _landPosition, fallP);

            float appear = Mathf.Clamp01(t / 0.1f);
            float size = BallSize * Mathf.Lerp(0.85f, 1.1f, p) * appear;
            PlaceBall(transform.position, moveDir, size);
            _ballMat.SetFloat(AlphaId, appear);

            Billboard(_halo, transform.position - _cam.forward * 1.9f, size * 0.75f, FXSprites.A(HaloColor, 0.45f * appear));

            // marque au sol : suit la cible, se remplit avec la chute
            _mark.position = new Vector3(_landPosition.x, 0.05f, _landPosition.z);
            _mark.rotation = Quaternion.identity;
            _markMat.SetFloat(ProgressId, p);
            _markMat.SetFloat(AlphaId, Mathf.Clamp01(t / 0.15f));
            yield return null;
        }

        // impact : FireExplosionVFX + cratère prennent le relais, la fumée se dissipe
        transform.position = _landPosition;
        _ball.gameObject.SetActive(false);
        _mark.gameObject.SetActive(false);
        _halo.enabled = false;
        _trail.emitting = false;
        _smoke.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        _embers.Stop(true, ParticleSystemStopBehavior.StopEmitting);

        float w = 0f;
        while (w < LingerTime) { w += Time.deltaTime; yield return null; }

        _co = null;
        _onComplete?.Invoke(this);
    }

    private void Billboard(SpriteRenderer sr, Vector3 pos, float diameter, Color c)
    {
        float s = diameter / Mathf.Max(0.01f, sr.sprite.bounds.size.x);
        sr.transform.localScale = new Vector3(s, s, 1f);
        sr.transform.position = pos;
        if (_cam != null) sr.transform.rotation = _cam.rotation;
        sr.color = c;
    }
}
