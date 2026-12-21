using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// AJOUTÉ (2026-11-18) - NUIT DES ÉCLATS : événement de mi-partie.
//   1. Au milieu de la partie, un éclat d'Aether apparaît à 30-40 m du joueur (hors écran : il faut marcher) (pilier de lumière + flèche de bord d'écran).
//   2. Le ramasser (passer à moins de PickupRadius) déclenche la nuit : éclairage sombre et bleuté, lueur autour du joueur.
//   3. Pendant la nuit : dégâts du joueur x GameModes.NightDamageMultiplier, mais GameModes.NightSpawnMultiplier fois plus
//      d'ennemis par vague. L'XP par minute et l'économie (or, éclats) ne bougent pas (voir GameModes.XpMultiplier).
//   4. Fin après NightDuration, ou dès qu'un boss apparaît.
// Une fois par partie (Classique, Escarmouche) ; une fois par cycle de boss en Sans fin. Jamais en Ruée de boss, Choc des
// titans, ni dans la partie d'entraînement du didacticiel (voir WaveManager.Start, qui crée ce composant).
// Tout est construit par le code (aucun objet de scène). Le minuteur suit Time.deltaTime : figé pendant les pauses et les
// choix de carte. Le chrono de partie (RunTimer) n'est pas touché : les défis horaires ne changent pas.
public class NightOfShards : MonoBehaviour
{
    public static NightOfShards Instance { get; private set; }

    private enum Phase { Waiting, Shard, Night, Done }
    private Phase _phase = Phase.Waiting;
    private int _index;                 // nombre de nuits déjà passées (Sans fin : une par cycle de boss)

    // ---- Réglages -----------------------------------------------------------------------------------------------------------
    private const float PickupRadius = 2.3f;
    private const float SpawnDistMin = 30f, SpawnDistMax = 40f, SpawnDistFloor = 22f;   // hors écran : il faut marcher un peu
    private const float FadeIn = 3f, FadeOut = 3f;
    private static readonly Color NightBlue = new Color(0.45f, 0.75f, 1f);
    private static readonly Color DawnGold = new Color(1f, 0.85f, 0.45f);

    // Escarmouche (5 min, boss à 1:30 / 3:00 / 5:00) : éclat à 2:05, 45 s pour le ramasser, nuit de 20 s => finie avant 3:00.
    // Classique (15 min, boss à 5 / 10 / 15 min) : éclat à 6:30, 80 s pour le ramasser, nuit de 45 s.
    // Sans fin : même chose à 6:30, puis 11:30, 16:30...
    // MODIFIÉ (2026-11-21, vérification de l'Éclipse, choix de l'utilisateur) - 7:30 -> 6:30 : la nuit (~7:40-8:25) tombait
    // sur l'arrivée des Tisseuses à 8:00, deux pics de difficulté cumulés. Elle se joue maintenant vers 6:40-7:25.
    private float TriggerTime(int index)
    {
        if (GameModes.IsSkirmish) return 125f;
        float interval = WaveManager.Instance != null ? WaveManager.Instance.BossSpawnInterval : 300f;
        return interval * (index + 1) + interval * 0.3f;
    }
    private float ShardLifetime => GameModes.IsSkirmish ? 45f : 80f;
    private float NightDuration => GameModes.IsSkirmish ? 20f : 45f;
    private bool Repeats => GameModes.IsEndless;

    // ---- État ---------------------------------------------------------------------------------------------------------------
    private float _timer;               // temps passé dans la phase courante
    private float _k;                   // intensité de la nuit, 0..1
    // Lue par les visuels qui doivent rester lisibles sous le voile de la nuit (EnemyProjectile : spores du Bulbe).
    public static float NightFactor => Instance != null ? Instance._k : 0f;
    private Transform _player;

    // éclat
    private GameObject _shard;
    private SpriteRenderer _halo, _pillar, _gem, _gemGlow, _flare;
    // AJOUTÉ (2026-12-09, retour utilisateur : « faire le modèle 3D et restyliser l'animation de l'éclat de l'éclipse ») -
    // vraie gemme 3D (SM_EclipseShard, Blender/build_eclipse_shard.py, d'après l'icône de l'Éclat) au lieu du sprite ;
    // plus d'anneau blanc au sol (grammaire : anneau lisse = télégraphe ennemi) ; battement de cœur lumineux, poussières
    // lavande qui montent. Le sprite reste en secours si le modèle manque.
    private Transform _gemModel;
    private ParticleSystem _motes;
    private static Material _moteMat;
    private static readonly Color Lavender = new Color(0.72f, 0.66f, 1f);
    private const float GemHeight = 1.9f;
    private Light _shardLight;
    private TutorialPointer _pointer;
    private readonly List<Vector3> _arrowList = new List<Vector3>(1);

    // nuit
    private Light _sun;
    private Color _sunColor;
    private float _sunIntensity, _ambientIntensity, _reflectionIntensity;
    private bool _lightingCaptured;
    private Light _playerLight;
    private GameObject _overlay;
    private Image _overlayImage;
    private float _nextEnvUpdate;
    private static Sprite _vignette;

    private void Awake()
    {
        Instance = this;
        GameModes.NightActive = false;
        Shader.SetGlobalFloat(EclipseRimID, 0f);   // valeur globale : ne jamais hériter d'une partie précédente
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        RestoreLighting();
        GameModes.NightActive = false;
        PlayerBuffs.SetNightActive(false);
        DestroyShard();
        if (_overlay != null) Destroy(_overlay);
        if (_playerLight != null) Destroy(_playerLight.gameObject);
        if (GameUI.Instance != null) GameUI.Instance.HideNightCounter();
    }

    private void Update()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || _phase == Phase.Done) return;

        if (gm.IsGameOver)
        {
            if (_phase == Phase.Night) EndNight(false);
            if (_phase == Phase.Shard) { DestroyShard(); _phase = Phase.Done; }
            return;
        }
        if (gm.IsPaused)
        {
            if (_pointer != null) _pointer.Hide();   // flèche cachée pendant la pause et les choix de carte
            return;
        }

        bool bossAlive = WaveManager.Instance != null && WaveManager.Instance.BossAlive;
        if (bossAlive)
        {
            // un boss met fin à l'événement : éclat retiré, nuit terminée tout de suite
            if (_phase == Phase.Night) EndNight(false);
            else if (_phase == Phase.Shard) { DestroyShard(); NextNightOrDone(); }
            return;
        }

        if (_player == null)
        {
            GameObject p = GameObject.FindWithTag("Player");
            if (p != null) _player = p.transform;
            if (_player == null) return;
        }

        switch (_phase)
        {
            case Phase.Waiting:
                // pas d'éclat si le boss arrive dans moins de 15 s : il serait retiré aussitôt
                if (gm.RunTimer >= TriggerTime(_index) && TimeBeforeBoss() > 15f) SpawnShard();
                break;
            case Phase.Shard:
                UpdateShard();
                break;
            case Phase.Night:
                UpdateNight();
                break;
        }
    }

    // Secondes de chrono avant le prochain boss (l'éclat et la nuit ne doivent jamais lui survivre).
    private float TimeBeforeBoss()
    {
        if (WaveManager.Instance == null || GameManager.Instance == null) return float.MaxValue;
        return WaveManager.Instance.NextBossTime - GameManager.Instance.RunTimer;
    }

    private void NextNightOrDone()
    {
        _index++;
        _timer = 0f;
        _phase = Repeats ? Phase.Waiting : Phase.Done;
    }

    // =========================================================================================================================
    //  L'ÉCLAT À RAMASSER
    // =========================================================================================================================

    private void SpawnShard()
    {
        Vector3 pos = PickShardPosition();
        BuildShard(pos);
        _timer = 0f;
        _phase = Phase.Shard;
        if (_pointer == null) _pointer = TutorialPointer.Create();
        if (GameUI.Instance != null)
            GameUI.Instance.ShowEventBanner(Loc.T("UN ÉCLAT APPARAÎT !"), NightBlue,
                Loc.T("Allez le ramasser pour déclencher l'Éclipse."), 2.2f);
    }

    // Distance 30-40 m dans une direction au hasard, ramenée dans la carte (zone fermée ou tunnel). 24 essais ; si la carte est
    // trop étroite pour en trouver un assez loin, on garde le plus éloigné du joueur.
    private Vector3 PickShardPosition()
    {
        Vector3 origin = _player.position;
        origin.y = 0f;
        Vector3 best = origin + Vector3.right * SpawnDistMin;
        float bestDist = -1f;
        for (int i = 0; i < 24; i++)
        {
            Vector2 d = Random.insideUnitCircle.normalized;
            if (d.sqrMagnitude < 0.01f) d = Vector2.right;
            Vector3 cand = origin + new Vector3(d.x, 0f, d.y) * Random.Range(SpawnDistMin, SpawnDistMax);
            cand = ClampInsideWalls(cand);
            cand.y = 0f;
            float dist = Vector3.Distance(cand, origin);
            if (dist > bestDist) { bestDist = dist; best = cand; }
            if (dist >= SpawnDistFloor) return cand;
        }
        return best;
    }

    // AJOUTÉ (2026-11-21, vérification de l'Éclipse) - ClampToZone posait l'éclat PILE sur le mur (marge 0 m mesurée dans 5 parties sur 12
    // en Violent / Apocalyptique) : moitié du halo hors de la carte, éclat collé au mur que la horde longe. Il reste maintenant à
    // WallInset du mur (Violent : couloir de ±12 m, Apocalyptique : boîte de ±22 m).
    private const float WallInset = 4f;
    private static Vector3 ClampInsideWalls(Vector3 p)
    {
        return MapBoundaryUtils.ClampToZone(p, WallInset);   // MODIFIÉ (2026-12-19) : coins arrondis compris
    }

    private void BuildShard(Vector3 pos)
    {
        DestroyShard();
        _shard = new GameObject("NightShard");
        _shard.transform.position = pos;

        _halo = FXSprites.MakeRenderer(_shard.transform, "Halo", FXSprites.Glow(), 40, 0.15f);
        FXSprites.SetFlat(_halo, 5f, 0f);
        _pillar = FXSprites.MakeRenderer(_shard.transform, "Pillar", FXSprites.Pillar(), 42, 0.2f);
        _gemGlow = FXSprites.MakeRenderer(_shard.transform, "GemGlow", FXSprites.Glow(), 43, 1.9f);
        _flare = FXSprites.MakeRenderer(_shard.transform, "Flare", FXSprites.Glow(), 46, 1.9f);

        GameObject model = Resources.Load<GameObject>("FX/SM_EclipseShard");
        Material gemMat = Resources.Load<Material>("FX/M_EclipseShard");
        MeshFilter mf = model != null ? model.GetComponentInChildren<MeshFilter>() : null;
        if (mf != null && gemMat != null)
        {
            var go = new GameObject("GemModel", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(_shard.transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = gemMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.sortingOrder = 44;   // devant la couronne lumineuse (43), derrière l'éclat du battement (46)
            _gemModel = go.transform;
        }
        else
            _gem = FXSprites.MakeRenderer(_shard.transform, "Gem", FXSprites.Gem(), 44, 1.9f);

        BuildMotes();

        GameObject lightGO = new GameObject("ShardLight");
        lightGO.transform.SetParent(_shard.transform, false);
        lightGO.transform.localPosition = new Vector3(0f, 2.5f, 0f);
        _shardLight = lightGO.AddComponent<Light>();
        _shardLight.type = LightType.Point;
        _shardLight.color = NightBlue;
        _shardLight.range = 9f;
        _shardLight.intensity = 3f;
        _shardLight.shadows = LightShadows.None;

        AnimateShard(0f);
    }

    private void DestroyShard()
    {
        if (_shard != null) Destroy(_shard);
        _shard = null;
        if (_pointer != null) { Destroy(_pointer.gameObject); _pointer = null; }
    }

    private void UpdateShard()
    {
        _timer += Time.deltaTime;
        if (_shard == null) { NextNightOrDone(); return; }

        AnimateShard(_timer);

        // flèche : le joueur sait où aller même hors de l'écran
        if (_pointer != null)
        {
            _arrowList.Clear();
            _arrowList.Add(_shard.transform.position + Vector3.up * 1.5f);
            _pointer.Show(_arrowList);
        }

        Vector3 a = _player.position, b = _shard.transform.position;
        a.y = b.y = 0f;
        if ((a - b).sqrMagnitude <= PickupRadius * PickupRadius)
        {
            Collect();
            return;
        }

        if (_timer >= ShardLifetime || TimeBeforeBoss() <= 0f)
        {
            // non ramassé à temps (ou le boss arrive) : l'éclat s'éteint, la nuit n'a pas lieu
            DestroyShard();
            NextNightOrDone();
        }
    }

    private void BuildMotes()
    {
        if (_moteMat == null) _moteMat = new Material(Shader.Find("Sprites/Default")) { mainTexture = AuraMistFX.DotTexture() };
        var go = new GameObject("Motes");
        go.transform.SetParent(_shard.transform, false);
        go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);   // cercle d'émission à plat, vitesse vers le haut
        _motes = go.AddComponent<ParticleSystem>();
        _motes.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = _motes.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 80;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.6f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.7f, 1.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.26f);
        main.startColor = new ParticleSystem.MinMaxGradient(Lavender, new Color(0.9f, 0.95f, 1f));
        var em = _motes.emission; em.rateOverTime = 16f;
        var sh = _motes.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 1.7f; sh.radiusThickness = 0.6f;
        var col = _motes.colorOverLifetime; col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.2f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var size = _motes.sizeOverLifetime; size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.3f));
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = _moteMat;
        r.sortingOrder = 45;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _motes.Play();
    }

    // Battement de cœur (double pulsation toutes les 1,6 s) : la gemme enfle légèrement et s'illumine.
    private static float Heartbeat(float t)
    {
        float ph = t % 1.6f;
        float b1 = Mathf.Exp(-ph * 9f);
        float d = ph - 0.22f;
        float b2 = d >= 0f ? 0.6f * Mathf.Exp(-d * 9f) : 0f;
        return Mathf.Clamp01(b1 + b2);
    }

    private void AnimateShard(float t)
    {
        if (_shard == null) return;
        Camera cam = Camera.main;
        Quaternion face = cam != null ? cam.transform.rotation : Quaternion.identity;
        float appear = Mathf.Clamp01(t / 0.9f);
        float grow = FXSprites.EaseOutBack(appear, 1.6f);
        // clignote dans les 10 dernières secondes de sa vie : il va disparaître
        float blink = 1f;
        float left = Mathf.Min(ShardLifetime - t, TimeBeforeBoss());
        if (left < 10f) blink = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(t * 7f));
        float beat = Heartbeat(t) * appear;

        // flaque de lumière douce au sol (pas d'anneau)
        _halo.color = FXSprites.A(Lavender, (0.16f + 0.12f * beat) * appear * blink);

        // pilier : repérable de loin, face à la caméra, base au sol
        _pillar.transform.rotation = face;
        float pw = 1.8f / _pillar.sprite.bounds.size.x;
        float ph = 15f / _pillar.sprite.bounds.size.y;
        _pillar.transform.localScale = new Vector3(pw * (0.9f + 0.2f * beat), ph * appear, 1f);
        _pillar.color = FXSprites.A(Color.Lerp(NightBlue, Lavender, 0.5f), (0.30f + 0.15f * beat) * appear * blink);

        // la gemme : sort du sol, flotte, se balance face à la caméra et bat comme un cœur
        float rise = Mathf.Lerp(0.3f, 2.3f, FXSprites.EaseOutCubic(appear));
        Vector3 gemPos = _shard.transform.position + new Vector3(0f, rise + Mathf.Sin(t * 1.8f) * 0.18f, 0f);
        Quaternion sway = Quaternion.Euler(Mathf.Sin(t * 0.7f) * 6f, Mathf.Sin(t * 0.9f) * 38f, Mathf.Sin(t * 0.6f) * 7f);
        if (_gemModel != null)
        {
            _gemModel.position = gemPos;
            _gemModel.rotation = face * sway;
            _gemModel.localScale = Vector3.one * (GemHeight * grow * (1f + 0.07f * beat));
            _gemModel.gameObject.SetActive(blink > 0.6f || ((int)(t * 14f) & 1) == 0);
        }
        else if (_gem != null)
        {
            _gem.transform.position = gemPos;
            _gem.transform.rotation = face;
            _gem.transform.localScale = Vector3.one * (1.7f * grow / Mathf.Max(0.01f, _gem.sprite.bounds.size.y));
            _gem.color = FXSprites.A(new Color(0.75f, 0.95f, 1f), blink);
        }
        // couronne lumineuse derrière la gemme (éclipse) + éclat blanc au battement, devant
        _gemGlow.transform.position = gemPos + (cam != null ? cam.transform.forward * 0.6f : Vector3.zero);
        _gemGlow.transform.rotation = face;
        _gemGlow.transform.localScale = Vector3.one * (4.6f * grow / Mathf.Max(0.01f, _gemGlow.sprite.bounds.size.x)) * (0.9f + 0.3f * beat);
        _gemGlow.color = FXSprites.A(Color.Lerp(NightBlue, Lavender, 0.6f), (0.28f + 0.22f * beat) * blink);
        _flare.transform.position = gemPos - (cam != null ? cam.transform.forward * 0.6f : Vector3.zero);
        _flare.transform.rotation = face;
        _flare.transform.localScale = Vector3.one * (1.6f / Mathf.Max(0.01f, _flare.sprite.bounds.size.x)) * (0.5f + 0.7f * beat);
        _flare.color = FXSprites.A(Color.Lerp(Color.white, Lavender, 0.3f), 0.28f * beat * blink);
        if (_shardLight != null) _shardLight.intensity = (1.6f + 1.4f * beat) * appear * blink;
    }

    private void Collect()
    {
        Vector3 pos = _shard.transform.position;
        // MODIFIÉ (2026-12-09, « une petite animation lorsqu'on l'a pris ») - la gemme 3D quitte l'éclat avant sa destruction :
        // elle s'élève en tournoyant puis file dans le héros et éclate en lumière (EclipseShardCollectFX). Plus d'anneau au sol.
        if (_gemModel != null && _player != null)
        {
            _gemModel.gameObject.SetActive(true);
            EclipseShardCollectFX.Spawn(_gemModel, _player, Lavender, NightBlue);
            _gemModel = null;
        }
        else
        {
            ImpactSparkVFX.Spawn(pos + Vector3.up * 2.3f, Lavender, 2.6f);
            ImpactSparkVFX.Spawn(pos + Vector3.up * 2.3f, NightBlue, 1.8f);
            CameraShakeFX.Shake(0.25f);
        }
        DestroyShard();
        StartNight();
    }

    // =========================================================================================================================
    //  LA NUIT
    // =========================================================================================================================

    private void StartNight()
    {
        _phase = Phase.Night;
        _timer = 0f;
        _k = 0f;
        _nightKills = _nightEclats = 0;
        if (GameUI.Instance != null) GameUI.Instance.UpdateNightCounter(0, false);
        GameModes.NightActive = true;
        PlayerBuffs.SetNightActive(true);
        CaptureLighting();
        BuildOverlay();
        BuildPlayerLight();
        if (GameUI.Instance != null)
            GameUI.Instance.ShowEventBanner(Loc.T("ÉCLIPSE"), NightBlue,
                Loc.T("Vos dégâts augmentent, mais le nombre d'ennemis aussi."), 2.4f);
        ApplyNight(0f);
    }

    private void UpdateNight()
    {
        _timer += Time.deltaTime;
        float dur = NightDuration;
        float k = Mathf.Min(Mathf.Clamp01(_timer / FadeIn), Mathf.Clamp01((dur - _timer) / FadeOut));
        ApplyNight(k);
        if (_timer >= dur) EndNight(true);
    }

    // announce = true : fin naturelle (bandeau « le jour se lève ») ; false : coupure (boss, mort), retour immédiat à la normale.
    private void EndNight(bool announce)
    {
        GameModes.NightActive = false;
        PlayerBuffs.SetNightActive(false);
        RestoreLighting();
        if (_overlay != null) { Destroy(_overlay); _overlay = null; _overlayImage = null; }
        if (_playerLight != null) { Destroy(_playerLight.gameObject); _playerLight = null; }
        if (GameUI.Instance != null) GameUI.Instance.HideNightCounter();
        if (announce && GameUI.Instance != null)
            GameUI.Instance.ShowEventBanner(Loc.T("LE JOUR SE LÈVE"), DawnGold,
                _nightEclats > 0 ? Loc.F("+{0} éclats gagnés", _nightEclats) : null, 1.6f);
        NextNightOrDone();
    }

    // Éclats (monnaie) gagnés pendant la nuit : 1 par NightKillsPerEclat ennemis tués, ajoutés à ceux de la partie
    // (MetaProgressionManager.AddNightEclats). Appelé par MetaProgressionManager.AddKillGold tant que la nuit est active.
    private const int NightKillsPerEclat = 8;
    private int _nightKills, _nightEclats;

    public void RegisterKill()
    {
        if (_phase != Phase.Night) return;
        _nightKills++;
        if (_nightKills % NightKillsPerEclat != 0) return;
        _nightEclats++;
        if (MetaProgressionManager.Instance != null) MetaProgressionManager.Instance.AddNightEclats(1);
        if (GameUI.Instance != null) GameUI.Instance.UpdateNightCounter(_nightEclats, true);
    }

    private void CaptureLighting()
    {
        if (_lightingCaptured) return;
        _sun = RenderSettings.sun;
        if (_sun == null)
        {
            foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l != null && l.type == LightType.Directional) { _sun = l; break; }
        }
        if (_sun != null) { _sunColor = _sun.color; _sunIntensity = _sun.intensity; }
        _ambientIntensity = RenderSettings.ambientIntensity;
        _reflectionIntensity = RenderSettings.reflectionIntensity;
        _lightingCaptured = true;
    }

    private void RestoreLighting()
    {
        if (!_lightingCaptured) return;
        if (_sun != null) { _sun.color = _sunColor; _sun.intensity = _sunIntensity; }
        RenderSettings.ambientIntensity = _ambientIntensity;
        RenderSettings.reflectionIntensity = _reflectionIntensity;
        Shader.SetGlobalFloat(EclipseRimID, 0f);
        _lightingCaptured = false;
        _k = 0f;
    }

    // AJOUTÉ (2026-12-19, liste « Test et Remarques », bloc 6, choix de l'utilisateur) - en Apocalyptique la carte est DÉJÀ
    // de nuit : l'Éclipse n'assombrit plus, elle passe en « nuit magique » (lumière lavande, bords de l'écran légèrement
    // lumineux). Dans tous les paliers, contour clair sur les ennemis (shader Aether/VATLit, valeurs globales).
    private static bool MagicNight => GameModes.IsClassic && DifficultyTiers.Current == DifficultyTier.Apocalyptic;
    private static readonly int EclipseRimID = Shader.PropertyToID("_EclipseRim");
    private static readonly int EclipseRimColorID = Shader.PropertyToID("_EclipseRimColor");
    private static readonly Color EclipseRimColor = new Color(0.62f, 0.78f, 1f, 1f);
    private static readonly Color MagicLavender = new Color(0.66f, 0.56f, 1f);

    private void ApplyNight(float k)
    {
        _k = k;
        bool magic = MagicNight;
        if (_sun != null)
        {
            _sun.color = Color.Lerp(_sunColor, magic ? MagicLavender : new Color(0.42f, 0.52f, 1f), k);
            _sun.intensity = Mathf.Lerp(_sunIntensity, _sunIntensity * (magic ? 1.1f : 0.55f), k);
        }
        RenderSettings.ambientIntensity = Mathf.Lerp(_ambientIntensity, _ambientIntensity * (magic ? 1.1f : 0.65f), k);
        RenderSettings.reflectionIntensity = Mathf.Lerp(_reflectionIntensity, _reflectionIntensity * (magic ? 1f : 0.6f), k);
        Shader.SetGlobalFloat(EclipseRimID, 0.85f * k);
        Shader.SetGlobalColor(EclipseRimColorID, EclipseRimColor);
        // l'ambiance venant du ciel est recalculée par Unity ; pendant les fondus seulement, et pas à chaque frame
        if ((k > 0f && k < 1f) && Time.unscaledTime >= _nextEnvUpdate)
        {
            _nextEnvUpdate = Time.unscaledTime + 0.5f;
            DynamicGI.UpdateEnvironment();
        }
        if (_overlayImage != null)
            _overlayImage.color = magic ? new Color(0.62f, 0.5f, 1f, 0.32f * k) : new Color(0.02f, 0.05f, 0.22f, k);
        if (_playerLight != null) _playerLight.intensity = (magic ? 2.5f : 4f) * k;
    }

    // Voile bleu nuit avec bords plus sombres, sous tout le HUD (ordre de tri très bas) : indépendant du moteur de lumière,
    // donc la nuit se voit aussi à la qualité graphique la plus basse.
    private void BuildOverlay()
    {
        if (_overlay != null) return;
        _overlay = new GameObject("NightOverlay");
        Canvas c = _overlay.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = -500;
        CanvasScaler sc = _overlay.AddComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1920f, 1080f);
        sc.matchWidthOrHeight = 0.5f;
        GameObject img = new GameObject("Tint", typeof(RectTransform));
        img.transform.SetParent(_overlay.transform, false);
        RectTransform rt = (RectTransform)img.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        _overlayImage = img.AddComponent<Image>();
        _overlayImage.sprite = Vignette();
        _overlayImage.raycastTarget = false;
        _overlayImage.color = new Color(0.02f, 0.05f, 0.22f, 0f);
    }

    private static Sprite Vignette()
    {
        if (_vignette != null) return _vignette;
        const int n = 128;
        Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        Color32[] px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);                    // 0 au centre, 1 au milieu d'un bord, 1,41 aux coins
                float e = FXSprites.Smooth((r - 0.3f) / 1.0f);
                float a = Mathf.Lerp(0.10f, 0.62f, e);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        t.SetPixels32(px);
        t.Apply();
        _vignette = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        return _vignette;
    }

    // Lueur bleutée autour du joueur : lui et ses ennemis proches restent lisibles dans le noir.
    private void BuildPlayerLight()
    {
        if (_playerLight != null || _player == null) return;
        GameObject go = new GameObject("NightPlayerLight");
        go.transform.SetParent(_player, false);
        go.transform.localPosition = new Vector3(0f, 2.5f, 0f);
        _playerLight = go.AddComponent<Light>();
        _playerLight.type = LightType.Point;
        _playerLight.color = new Color(0.6f, 0.8f, 1f);
        _playerLight.range = 14f;
        _playerLight.intensity = 0f;
        _playerLight.shadows = LightShadows.None;
    }

    // Test / debug : fait apparaître l'éclat tout de suite (RunCommand).
    public void DebugSpawnNow()
    {
        if (_phase == Phase.Shard || _phase == Phase.Night)
        {
            Debug.Log("[NightOfShards] Éclat non créé : " + (_phase == Phase.Shard ? "un éclat est déjà là." : "l'Éclipse est en cours."));
            return;
        }
        _phase = Phase.Waiting;
        if (_player == null) { GameObject p = GameObject.FindWithTag("Player"); if (p != null) _player = p.transform; }
        if (_player != null) SpawnShard();
    }

    // Test / debug (Ctrl+F1) : lance la nuit tout de suite, sans passer par l'éclat. Sans effet si une nuit est déjà en cours.
    public void DebugStartNightNow()
    {
        if (_phase == Phase.Night) return;
        if (_shard != null) DestroyShard();
        if (_player == null) { GameObject p = GameObject.FindWithTag("Player"); if (p != null) _player = p.transform; }
        StartNight();
    }
}
