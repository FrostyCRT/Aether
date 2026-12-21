using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// AJOUTÉ (2026-11-22, retour utilisateur : « un event entre chaque phase de boss » ; remplace la Frénésie en Classique, jugée trop
// proche de l'Éclipse) - TEMPÊTE DE CRISTAUX, l'événement de fin de partie (Classique : 13:30 -> 14:45, avant le Boss 3).
// (Nom « Tempête d'Aether » écarté : confusion avec le personnage Aether.)
//   1. Bannière, voile violet sur les bords de l'écran.
//   2. Par salves régulières (de plus en plus serrées), des SCEAUX DE CRISTAL s'allument au sol : étoile à six branches qui se
//      remplit en WarningTime secondes, colonne de lumière qui descend du ciel. Un sceau vise le joueur (là où il va) une salve
//      sur deux pendant la première moitié, puis à chaque salve ; les autres tombent sur des groupes d'ennemis proches.
//   3. Le sceau plein, une météorite de cristal s'écrase : blesse le joueur (PlayerDamageFraction de ses PV max, esquivable au
//      dash), écrase TOUS les ennemis courants dans la zone. Le jeu : esquiver, et attirer la horde sous les sceaux.
//   4. Fin après Duration (ou dès qu'un boss apparaît) : bannière avec le nombre d'ennemis écrasés.
// Le sceau a sa propre forme (étoile de cristal) : jamais les anneaux / disques des télégraphes ennemis, ni les éclats du joueur
// (voir la grammaire visuelle dans NOTES.md).
// Modèle de la météorite : Resources/FX/SM_CrystalMeteor (Blender, 2026-12-09 ; avant : prefab Tripo attendu, pointe vers le haut,
// ~1 m de haut, pivot au pied) ; en attendant, un cristal facetté construit par le code.
// Classique : une fois. Sans fin : une fois par cycle de boss (13:30, 18:30...). Jamais en Escarmouche, Ruée, Titans,
// entraînement (voir WaveManager.Start). Minuteurs en Time.deltaTime : figés pendant les pauses et les choix de carte.
public class CrystalStormEvent : MonoBehaviour
{
    public static CrystalStormEvent Instance { get; private set; }

    // ---- Réglages -----------------------------------------------------------------------------------------------------------
    private const float Duration = 75f;
    private const float WarningTime = 1.5f;
    private const float FallStart = 0.15f;           // le météore part dès 0,15 s (hors écran, en haut) et tombe jusqu'à l'impact (avant : 0,28 s de chute)
    private const float Radius = 2.6f;
    private const float PlayerDamageFraction = 0.15f;   // 20 % au premier essai : trop punitif avec un tir visé à chaque salve
    private const float WaveIntervalStart = 1.9f, WaveIntervalEnd = 1.1f;
    private const float EnemySearchRadius = 14f, MinStrikeSpacing = 3.6f;
    private const float FadeIn = 3f, FadeOut = 3f;
    private const float StuckTime = 1.1f;            // la météorite reste plantée avant de se briser

    public static readonly Color StormViolet = new Color(0.78f, 0.45f, 1f);
    private static readonly Color StormPale = new Color(0.9f, 0.8f, 1f);

    private enum Phase { Waiting, Storm, Done }
    private Phase _phase = Phase.Waiting;
    private int _index;
    private float _timer, _waveTimer, _duration;
    private int _kills, _wave;
    private Transform _player;
    private HealthSystem _playerHealth;
    private Vector3 _lastPlayerPos, _playerVelocity;

    private GameObject _overlay;
    private Image _overlayImage;

    private bool Repeats => GameModes.IsEndless;
    private float TriggerTime(int index)
    {
        float interval = WaveManager.Instance != null ? WaveManager.Instance.BossSpawnInterval : 300f;
        return interval * (index + 2) + interval * 0.7f;   // 13:30 (Sans fin : puis 18:30, 23:30...)
    }

    private void Awake() => Instance = this;

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        ClearStrikes();
        if (_overlay != null) Destroy(_overlay);
    }

    private void Update()
    {
        GameManager gm = GameManager.Instance;
        // CORRIGÉ (2026-12-19, liste « Test et Remarques », bloc 3 : « des zones au sol avec des petits cristaux violets »
        // encore visibles au boss 3) - à la fin NORMALE de la tempête (Classique : une seule, puis Done), les dernières frappes
        // en cours n'étaient plus jamais mises à jour (sortie immédiate ici) : sceaux, météorites et éclats restaient figés au
        // sol jusqu'à la fin de la partie. On les laisse finir leur animation, puis plus rien.
        if (gm == null || (_phase == Phase.Done && _strikes.Count == 0)) return;

        if (gm.IsGameOver)
        {
            if (_phase == Phase.Storm) EndStorm(false);
            _phase = Phase.Done;
            return;
        }
        if (gm.IsPaused) return;

        if (_player == null)
        {
            GameObject p = GameObject.FindWithTag("Player");
            if (p != null) { _player = p.transform; _playerHealth = p.GetComponent<HealthSystem>(); _lastPlayerPos = _player.position; }
            if (_player == null) return;
        }

        float dt = Time.deltaTime;
        if (dt > 0f)
        {
            Vector3 v = (_player.position - _lastPlayerPos) / dt;
            v.y = 0f;
            _playerVelocity = Vector3.Lerp(_playerVelocity, Vector3.ClampMagnitude(v, 12f), Mathf.Clamp01(dt * 6f));
        }
        _lastPlayerPos = _player.position;

        bool bossAlive = WaveManager.Instance != null && WaveManager.Instance.BossAlive;
        switch (_phase)
        {
            case Phase.Waiting:
                if (bossAlive || gm.RunTimer < TriggerTime(_index)) break;
                float left = TimeBeforeBoss() - 10f;          // 10 s de calme avant le boss
                if (left < 20f) { NextOrDone(); break; }
                if (GameModes.NightActive) break;              // Sans fin : jamais pendant l'Éclipse
                StartStorm(Mathf.Min(Duration, left));
                break;
            case Phase.Storm:
                if (bossAlive) { EndStorm(false); break; }
                UpdateStorm(dt);
                break;
        }
        UpdateStrikes(dt);
    }

    private float TimeBeforeBoss()
    {
        if (WaveManager.Instance == null || GameManager.Instance == null) return float.MaxValue;
        return WaveManager.Instance.NextBossTime - GameManager.Instance.RunTimer;
    }

    private void NextOrDone()
    {
        _index++;
        _phase = Repeats ? Phase.Waiting : Phase.Done;
    }

    // =========================================================================================================================
    //  LA TEMPÊTE
    // =========================================================================================================================

    private void StartStorm(float duration)
    {
        _phase = Phase.Storm;
        _duration = duration;
        _timer = 0f;
        _waveTimer = 2.2f;   // première salve après la bannière
        _kills = 0;
        _wave = 0;
        BuildOverlay();
        if (GameUI.Instance != null)
            GameUI.Instance.ShowEventBanner(Loc.T("TEMPÊTE DE CRISTAUX"), StormViolet,
                Loc.T("Évitez les sceaux au sol et attirez-y les ennemis !"), 2.4f);
    }

    private void UpdateStorm(float dt)
    {
        _timer += dt;
        float k = Mathf.Min(Mathf.Clamp01(_timer / FadeIn), Mathf.Clamp01((_duration - _timer) / FadeOut));
        if (_overlayImage != null) _overlayImage.color = FXSprites.A(new Color(0.35f, 0.12f, 0.55f), 0.55f * k);

        float progress = Mathf.Clamp01(_timer / _duration);
        _waveTimer -= dt;
        if (_waveTimer <= 0f && _duration - _timer > WarningTime + 0.5f)
        {
            _waveTimer = Mathf.Lerp(WaveIntervalStart, WaveIntervalEnd, progress);
            SpawnWave(progress < 0.4f ? 2 : 3, progress >= 0.5f || _wave % 2 == 0);
            _wave++;
        }
        if (_timer >= _duration) EndStorm(true);
    }

    private void EndStorm(bool announce)
    {
        if (_overlay != null) { Destroy(_overlay); _overlay = null; _overlayImage = null; }
        if (!announce) ClearStrikes();   // coupure (boss, mort) : plus rien ne tombe
        if (announce && GameUI.Instance != null)
            GameUI.Instance.ShowEventBanner(Loc.T("LA TEMPÊTE SE CALME"), StormPale,
                _kills > 0 ? Loc.F("{0} ennemis écrasés", Loc.Int(_kills)) : null, 1.6f);
        NextOrDone();
    }

    private static readonly Collider[] _buffer = new Collider[EnemyLayers.OverlapBufferSize];
    private readonly List<Vector3> _waveTargets = new List<Vector3>(4);

    private void SpawnWave(int count, bool aimAtPlayer)
    {
        _waveTargets.Clear();
        Vector3 origin = _player.position;
        origin.y = 0f;

        // 1) là où le joueur sera à l'impact (une partie de son élan), un peu au hasard
        if (aimAtPlayer)
        {
            Vector2 jitter = Random.insideUnitCircle * 1.2f;
            Vector3 aimed = origin + _playerVelocity * (WarningTime * 0.6f) + new Vector3(jitter.x, 0f, jitter.y);
            TryAddTarget(GoldenGoblinEvent.KeepInside(aimed));
        }

        // 2) sur des ennemis proches (les groupes sont plus souvent tirés, ils ont plus d'ennemis)
        int n = Physics.OverlapSphereNonAlloc(origin, EnemySearchRadius, _buffer, EnemyLayers.Mask);
        for (int tries = 0; tries < 12 && _waveTargets.Count < count && n > 0; tries++)
        {
            Collider col = _buffer[Random.Range(0, n)];
            if (col == null || !col.CompareTag("Enemy")) continue;
            Vector3 p = col.transform.position;
            p.y = 0f;
            if ((p - origin).sqrMagnitude < 4f * 4f) continue;   // pas collé au joueur : celui-là, c'est le tir visé
            TryAddTarget(GoldenGoblinEvent.KeepInside(p));
        }

        // 3) repli : au hasard autour du joueur
        for (int tries = 0; tries < 12 && _waveTargets.Count < count; tries++)
        {
            Vector2 d = Random.insideUnitCircle.normalized * Random.Range(4f, 12f);
            TryAddTarget(GoldenGoblinEvent.KeepInside(origin + new Vector3(d.x, 0f, d.y)));
        }

        for (int i = 0; i < _waveTargets.Count; i++) SpawnStrike(_waveTargets[i], i * 0.12f);
    }

    private void TryAddTarget(Vector3 p)
    {
        float min = MinStrikeSpacing * MinStrikeSpacing;
        foreach (Vector3 t in _waveTargets) if ((t - p).sqrMagnitude < min) return;
        foreach (Strike s in _strikes) if (s.age < WarningTime && (s.center - p).sqrMagnitude < min) return;
        _waveTargets.Add(p);
    }

    // =========================================================================================================================
    //  FRAPPES
    // =========================================================================================================================

    // MODIFIÉ (2026-12-09, retour utilisateur : « l'arrivée est un peu brusque, il faut savoir dans la foulée quand la
    // météorite va arriver ») - lecture du délai :
    //   - COMPTE À REBOURS : les 6 pointes du sceau s'allument une à une (la dernière juste avant l'impact) ;
    //   - le météore est visible presque toute l'alerte : il entre par le haut de l'écran dès FallStart, d'abord lent et
    //     petit, puis accélère et grossit (traînée violette), au lieu d'apparaître dans les 0,28 dernières secondes ;
    //   - dernier instant : le sceau et les pointes flashent en blanc.
    // Impact : météore planté (petit rebond d'écrasement), fissures en étoile au sol, éclats de cristal projetés ; il se
    // brise ensuite en éclats au lieu de rétrécir.
    private const int PipCount = 6;
    private const int FragsAtImpact = 10, FragsAtShatter = 14;
    private const float LingerTime = 0.9f;          // après la brisure : les éclats retombent

    private class Strike
    {
        public Vector3 center;
        public float age;              // < 0 : décalage avant d'apparaître
        public bool impacted, shattered;
        public GameObject root;
        public SpriteRenderer sigil, fill, glow, column, meteorGlow, cracks;
        public SpriteRenderer[] pips;
        public Transform meteor;
        public Renderer meteorRenderer;
        public TrailRenderer trail;
        public Vector3 fallFrom;
        public float spin, meteorSpin;
        public Quaternion landedRotation;
        public Light flash;
        public SpriteRenderer[] frags;
        public Vector3[] fragVel;
        public float[] fragAge;
        public int fragCount;
    }

    private readonly List<Strike> _strikes = new List<Strike>();
    private static Material _trailMat;

    private void SpawnStrike(Vector3 center, float delay)
    {
        Strike s = new Strike { center = center, age = -delay, spin = Random.Range(0f, 60f), meteorSpin = Random.Range(0f, 360f) };
        s.root = new GameObject("CrystalStrike");
        s.root.transform.position = center;
        s.cracks = FXSprites.MakeRenderer(s.root.transform, "Cracks", Cracks(), 37, 0.09f);
        s.glow = FXSprites.MakeRenderer(s.root.transform, "Glow", FXSprites.Glow(), 38, 0.1f);
        s.fill = FXSprites.MakeRenderer(s.root.transform, "Fill", SigilFill(), 39, 0.12f);
        s.sigil = FXSprites.MakeRenderer(s.root.transform, "Sigil", Sigil(), 40, 0.14f);
        s.pips = new SpriteRenderer[PipCount];
        for (int i = 0; i < PipCount; i++) s.pips[i] = FXSprites.MakeRenderer(s.root.transform, "Pip" + i, Pip(), 41, 0.16f);
        s.column = FXSprites.MakeRenderer(s.root.transform, "Column", FXSprites.Pillar(), 41, 0.2f);

        s.meteor = BuildMeteor(s.root.transform);
        s.meteorRenderer = s.meteor.GetComponentInChildren<Renderer>();
        s.meteor.gameObject.SetActive(false);
        s.meteorGlow = FXSprites.MakeRenderer(s.root.transform, "MeteorGlow", FXSprites.Glow(), 42, 0f);

        if (_trailMat == null) _trailMat = new Material(Shader.Find("Sprites/Default")) { mainTexture = FXSprites.Glow().texture };
        s.trail = s.meteor.gameObject.AddComponent<TrailRenderer>();
        s.trail.sharedMaterial = _trailMat;
        s.trail.time = 0.45f;
        s.trail.minVertexDistance = 0.1f;
        s.trail.widthMultiplier = 1.5f;
        s.trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
        Gradient g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(StormViolet, 0.35f), new GradientColorKey(new Color(0.35f, 0.12f, 0.6f), 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.6f, 0.4f), new GradientAlphaKey(0f, 1f) });
        s.trail.colorGradient = g;
        s.trail.sortingOrder = 41;
        s.trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        s.trail.emitting = false;

        // MODIFIÉ (2026-12-10, retour utilisateur : « on ne les voit pas bien tomber du ciel [...] on a l'impression que le cristal
        // spawn dessus ») - départ HORS DE L'ÉCRAN, en haut, sur l'axe vertical de l'écran qui passe par le sceau : le météore
        // descend exactement le long de la colonne de lumière (même axe à l'écran) jusqu'à l'étoile.
        Camera cam = Camera.main;
        float screenH = cam != null && cam.orthographic ? cam.orthographicSize : 11f;
        Vector3 upFlat = cam != null ? Vector3.ProjectOnPlane(cam.transform.up, Vector3.up) : Vector3.forward;
        upFlat = upFlat.sqrMagnitude > 1e-4f ? upFlat.normalized : Vector3.forward;
        float reach = screenH * 1.45f;
        s.fallFrom = center + Vector3.up * (reach * 0.9f) + upFlat * (reach * 0.6f);
        _strikes.Add(s);
        AnimateStrike(s, 0f);
    }

    private void UpdateStrikes(float dt)
    {
        for (int i = _strikes.Count - 1; i >= 0; i--)
        {
            Strike s = _strikes[i];
            s.age += dt;
            if (!s.impacted && s.age >= WarningTime) Impact(s);
            if (s.impacted && !s.shattered && s.age >= WarningTime + StuckTime) Shatter(s);
            if (s.age >= WarningTime + StuckTime + LingerTime)
            {
                if (s.root != null) Destroy(s.root);
                _strikes.RemoveAt(i);
                continue;
            }
            AnimateStrike(s, dt);
        }
    }

    private void ClearStrikes()
    {
        foreach (Strike s in _strikes) if (s.root != null) Destroy(s.root);
        _strikes.Clear();
    }

    // Position d'une pointe du sceau (6 pointes tous les 60°, à partir de 30°), dans le plan du sol.
    private static Vector3 TipOffset(int i, float radius, float spinDeg)
    {
        float a = (30f + 60f * i + spinDeg) * Mathf.Deg2Rad;
        return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
    }

    private void AnimateStrike(Strike s, float dt)
    {
        if (s.root == null) return;
        bool visible = s.age >= 0f;
        s.root.SetActive(visible);
        if (!visible) return;

        Camera cam = Camera.main;
        Quaternion face = cam != null ? cam.transform.rotation : Quaternion.identity;
        float t = s.age;
        float diameter = Radius * 2f / 0.86f;   // pointes de l'étoile = bord de la zone de dégâts
        float tipRadius = Radius * 1.02f;

        if (t < WarningTime)
        {
            float k = t / WarningTime;
            float appear = FXSprites.EaseOutBack(Mathf.Clamp01(t / 0.25f));
            float last = Mathf.Clamp01((t - (WarningTime - 0.18f)) / 0.18f);       // tout dernier instant : flash blanc
            float rot = s.spin + t * 18f;
            FXSprites.SetFlat(s.sigil, diameter * appear, rot);
            s.sigil.color = FXSprites.A(Color.Lerp(Color.Lerp(StormViolet, StormPale, 0.35f * k), Color.white, last), 0.7f + 0.3f * Mathf.Max(k, last));
            FXSprites.SetFlat(s.fill, diameter * Mathf.Max(0.05f, FXSprites.Smooth(k)), rot);   // l'étoile se remplit
            s.fill.color = FXSprites.A(Color.Lerp(StormViolet, Color.white, last * 0.6f), 0.22f + 0.25f * k + 0.25f * last);
            FXSprites.SetFlat(s.glow, diameter * 1.5f, 0f);
            s.glow.color = FXSprites.A(StormViolet, 0.14f + 0.26f * k * k);

            // compte à rebours : les pointes s'allument une à une, la dernière juste avant l'impact
            for (int i = 0; i < PipCount; i++)
            {
                SpriteRenderer pip = s.pips[i];
                float on = (WarningTime - 0.2f) * (i + 1) / PipCount;
                float lit = Mathf.Clamp01((t - on) / 0.12f);
                float pop = lit > 0f ? FXSprites.EaseOutBack(lit, 3f) : 0f;
                pip.transform.localPosition = TipOffset(i, tipRadius * appear, rot) + Vector3.up * 0.16f;
                FXSprites.SetFlat(pip, Mathf.Lerp(0.42f, 0.78f, pop) * appear, rot + 60f * i);
                Color c = lit > 0f ? Color.Lerp(Color.white, StormPale, lit * 0.6f) : new Color(0.32f, 0.12f, 0.52f);   // éteinte : emplacement sombre
                pip.color = FXSprites.A(Color.Lerp(c, Color.white, last), lit > 0f ? 1f : 0.8f);
            }

            // colonne de lumière qui s'intensifie à l'approche
            float colK = Mathf.Clamp01((t - 0.2f) / (WarningTime - 0.2f));
            s.column.transform.rotation = face;
            s.column.transform.localScale = new Vector3(0.9f / s.column.sprite.bounds.size.x * (0.5f + 0.7f * colK), 22f / s.column.sprite.bounds.size.y, 1f);
            s.column.color = FXSprites.A(StormPale, 0.12f + 0.35f * colK * colK);

            // le météore : entre par le haut, lent puis de plus en plus vite
            if (t >= FallStart)
            {
                float f = Mathf.Clamp01((t - FallStart) / (WarningTime - FallStart));
                float e = Mathf.Pow(f, 1.3f);   // presque régulier : on le suit tout du long
                if (!s.meteor.gameObject.activeSelf) { s.meteor.position = s.fallFrom; s.meteor.gameObject.SetActive(true); s.trail.Clear(); s.trail.emitting = true; }   // position AVANT la traînée : pas de trait parasite depuis le sol
                s.meteor.position = Vector3.Lerp(s.fallFrom, s.center, e);
                Vector3 dir = (s.center - s.fallFrom).normalized;
                s.landedRotation = Quaternion.FromToRotation(Vector3.up, -dir);
                s.meteor.rotation = s.landedRotation * Quaternion.Euler(0f, s.meteorSpin + t * 140f, 0f);   // pointe vers le ciel d'où il vient
                s.meteor.localScale = Vector3.one * MeteorScale * Mathf.Lerp(0.85f, 1f, e);
                s.trail.widthMultiplier = 2.2f;
                // tête de comète : grand halo clair autour du cristal, bien visible même du coin de l'œil
                float flick = 0.9f + 0.1f * Mathf.Sin(t * 47f);
                SetBillboard(s.meteorGlow, s.meteor.position + Vector3.up * 0.5f * MeteorScale, face,
                             Mathf.Lerp(5.5f, 4.5f, e) * flick, Color.Lerp(StormPale, StormViolet, 0.35f), 0.8f);
            }
        }
        else
        {
            float u = t - WarningTime;                        // après l'impact
            float fade = 1f - Mathf.Clamp01(u / 0.4f);
            float rot = s.spin + WarningTime * 18f;
            FXSprites.SetFlat(s.sigil, diameter * (1f + 0.3f * FXSprites.EaseOutCubic(1f - fade)), rot);
            s.sigil.color = FXSprites.A(Color.white, fade);
            FXSprites.SetFlat(s.fill, diameter, rot);
            s.fill.color = FXSprites.A(StormPale, 0.6f * fade * fade);
            s.glow.color = FXSprites.A(StormViolet, 0.45f * fade);
            s.column.color = FXSprites.A(StormPale, 0.55f * fade);
            for (int i = 0; i < PipCount; i++) s.pips[i].color = FXSprites.A(Color.white, fade);

            // fissures en étoile : s'ouvrent vite, restent, puis s'effacent
            float total = StuckTime + LingerTime;
            float crackIn = FXSprites.EaseOutCubic(Mathf.Clamp01(u / 0.15f));
            FXSprites.SetFlat(s.cracks, diameter * 0.95f * (0.6f + 0.4f * crackIn), s.spin);
            float glowCrack = Mathf.Clamp01(1f - u / 0.6f);
            s.cracks.color = FXSprites.A(Color.Lerp(new Color(0.3f, 0.12f, 0.45f), StormPale, glowCrack), 0.85f * crackIn * (1f - FXSprites.Smooth(Mathf.Clamp01((u - total * 0.55f) / (total * 0.45f)))));

            // planté : petit écrasement à l'impact, lueur qui palpite jusqu'à la brisure
            if (s.meteor != null && !s.shattered)
            {
                float squash = Mathf.Clamp01(u / 0.22f);
                float sx = 1f + 0.18f * (1f - squash) * Mathf.Cos(squash * Mathf.PI * 1.5f);
                s.meteor.localScale = new Vector3(MeteorScale * sx, MeteorScale * (2f - sx), MeteorScale * sx);
                float throb = 0.5f + 0.5f * Mathf.Sin(u * 18f) * Mathf.Clamp01(u / StuckTime);
                SetBillboard(s.meteorGlow, s.center + Vector3.up * 1.3f, face, 3.6f + 0.6f * throb, StormViolet, 0.35f * fade + 0.25f * throb);
            }
            else
                s.meteorGlow.color = Color.clear;
            if (s.flash != null) s.flash.intensity = 7f * Mathf.Clamp01(1f - u / 0.3f) + (s.shattered ? 4f * Mathf.Clamp01(1f - (u - StuckTime) / 0.25f) : 0f);

            // éclats de cristal : projetés, retombent, s'éteignent
            for (int i = 0; i < s.fragCount; i++)
            {
                SpriteRenderer sr = s.frags[i];
                s.fragAge[i] += dt;
                float a = s.fragAge[i];
                s.fragVel[i] += Vector3.down * 16f * dt;
                Vector3 p = sr.transform.position + s.fragVel[i] * dt;
                if (p.y < 0.1f) { p.y = 0.1f; s.fragVel[i] = new Vector3(s.fragVel[i].x * 0.4f, Mathf.Abs(s.fragVel[i].y) * 0.25f, s.fragVel[i].z * 0.4f); }
                sr.transform.position = p;
                sr.transform.rotation = face * Quaternion.Euler(0f, 0f, a * (i % 2 == 0 ? 520f : -430f) + i * 47f);
                float life = Mathf.Clamp01(a / 0.8f);
                float size = (i % 4 == 0 ? 0.6f : 0.38f) * (1f - 0.4f * life);
                float sc = size / Mathf.Max(0.01f, sr.sprite.bounds.size.x);
                sr.transform.localScale = new Vector3(sc, sc, 1f);
                sr.color = FXSprites.A(i % 3 == 0 ? Color.white : (i % 3 == 1 ? StormPale : StormViolet), 1f - life * life);
            }
        }
    }

    private static void SetBillboard(SpriteRenderer sr, Vector3 pos, Quaternion face, float size, Color c, float alpha)
    {
        sr.transform.position = pos;
        sr.transform.rotation = face;
        float sc = size / Mathf.Max(0.01f, sr.sprite.bounds.size.x);
        sr.transform.localScale = new Vector3(sc, sc, 1f);
        sr.color = FXSprites.A(c, Mathf.Clamp01(alpha));
    }

    private static void SpawnFrags(Strike s, int count, Vector3 at, float speed, float lift)
    {
        if (s.frags == null)
        {
            int n = FragsAtImpact + FragsAtShatter;
            s.frags = new SpriteRenderer[n];
            s.fragVel = new Vector3[n];
            s.fragAge = new float[n];
        }
        for (int k = 0; k < count && s.fragCount < s.frags.Length; k++)
        {
            int i = s.fragCount++;
            SpriteRenderer sr = FXSprites.MakeRenderer(s.root.transform, "Frag" + i, FXSprites.CrystalFragment(i % 3), 44, 0f);
            sr.transform.position = at + Random.insideUnitSphere * 0.3f;
            float a = (k + Random.value * 0.7f) / count * Mathf.PI * 2f;
            s.fragVel[i] = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * speed * Random.Range(0.6f, 1.15f) + Vector3.up * lift * Random.Range(0.6f, 1.2f);
            s.frags[i] = sr;
        }
    }

    private void Impact(Strike s)
    {
        s.impacted = true;
        Vector3 c = s.center;
        if (s.meteor != null)
        {
            s.meteor.gameObject.SetActive(true);
            s.meteor.position = c + Vector3.down * 0.3f;   // un peu enfoncé
            s.meteor.rotation = s.landedRotation * Quaternion.Euler(0f, s.meteorSpin + WarningTime * 140f, 0f);
            if (s.trail != null) s.trail.emitting = false;
        }

        GameObject lightGO = new GameObject("StrikeFlash");
        lightGO.transform.SetParent(s.root.transform, false);
        lightGO.transform.localPosition = new Vector3(0f, 1.5f, 0f);
        s.flash = lightGO.AddComponent<Light>();
        s.flash.type = LightType.Point;
        s.flash.color = StormViolet;
        s.flash.range = 8f;
        s.flash.intensity = 7f;
        s.flash.shadows = LightShadows.None;

        ImpactSparkVFX.Spawn(c + Vector3.up * 0.5f, StormViolet, 2.4f);
        ImpactSparkVFX.Spawn(c + Vector3.up * 0.3f, StormPale, 1.4f);
        SpawnFrags(s, FragsAtImpact, c + Vector3.up * 0.4f, 6.5f, 5f);

        // joueur
        if (_player != null)
        {
            Vector3 d = _player.position - c;
            d.y = 0f;
            if (d.sqrMagnitude <= Radius * Radius && _playerHealth != null)
                _playerHealth.TakeDamage(_playerHealth.MaxHealth * PlayerDamageFraction, "horde");
            if (d.sqrMagnitude <= 14f * 14f) CameraShakeFX.Shake(d.sqrMagnitude <= Radius * Radius ? 0.3f : 0.12f);
        }

        // ennemis courants : écrasés (les boss n'apparaissent jamais pendant la tempête)
        int n = Physics.OverlapSphereNonAlloc(c, Radius, _buffer, EnemyLayers.Mask);
        for (int i = 0; i < n; i++)
        {
            Collider col = _buffer[i];
            if (col == null || !col.TryGetComponent(out EnemyBase e) || e.IsDead) continue;
            Vector3 d = col.transform.position - c;
            d.y = 0f;
            if (d.sqrMagnitude > Radius * Radius) continue;
            e.TakeDamage(e.CurrentHealth + 1f, StormViolet);
            if (e.IsDead) _kills++;
        }
    }

    // Le météore planté se brise en éclats (plus de dégâts : purement visuel).
    private static void Shatter(Strike s)
    {
        s.shattered = true;
        Vector3 at = s.center + Vector3.up * 1.1f;
        if (s.meteor != null) s.meteor.gameObject.SetActive(false);
        ImpactSparkVFX.Spawn(at, StormPale, 1.6f);
        SpawnFrags(s, FragsAtShatter, at, 4.5f, 4.5f);
    }

    // =========================================================================================================================
    //  VISUELS
    // =========================================================================================================================

    private const float MeteorScale = 2.6f;
    private static GameObject _meteorModel;
    private static Material _meteorMat;
    private static bool _meteorModelLooked;
    private static Mesh _crystalMesh;
    private static Material _crystalMat;

    // MODIFIÉ (2026-12-09) : modèle Blender (Blender/build_crystal_meteor.py -> Resources/FX/SM_CrystalMeteor + M_CrystalMeteor,
    // shader PaintedCrystal) : grappe de cristaux violets, grande flèche, couronne de cristaux, cœur facetté. Le cristal
    // construit par le code reste en secours.
    private static Transform BuildMeteor(Transform parent)
    {
        if (!_meteorModelLooked)
        {
            _meteorModelLooked = true;
            _meteorModel = Resources.Load<GameObject>("FX/SM_CrystalMeteor");
            _meteorMat = Resources.Load<Material>("FX/M_CrystalMeteor");
        }
        MeshFilter src = _meteorModel != null ? _meteorModel.GetComponentInChildren<MeshFilter>() : null;
        GameObject go = new GameObject("CrystalMeteor", typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(parent, false);
        MeshRenderer r = go.GetComponent<MeshRenderer>();
        if (src != null && _meteorMat != null)
        {
            go.GetComponent<MeshFilter>().sharedMesh = src.sharedMesh;
            r.sharedMaterial = _meteorMat;
        }
        else
        {
            go.GetComponent<MeshFilter>().sharedMesh = CrystalMesh();
            r.sharedMaterial = CrystalMaterial();
        }
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.sortingOrder = 43;   // devant sa lueur (42) et sa traînée (41)
        go.transform.localScale = Vector3.one * MeteorScale;
        return go.transform;
    }

    // Cristal à six faces, deux pointes (la grande vers le haut), facettes nettes (sommets non partagés).
    private static Mesh CrystalMesh()
    {
        if (_crystalMesh != null) return _crystalMesh;
        const int sides = 6;
        Vector3 top = new Vector3(0f, 1.15f, 0f), bottom = new Vector3(0f, -0.35f, 0f);
        Vector3[] ring = new Vector3[sides];
        for (int i = 0; i < sides; i++)
        {
            float a = i * Mathf.PI * 2f / sides;
            float r = i % 2 == 0 ? 0.34f : 0.28f;    // légère irrégularité
            ring[i] = new Vector3(Mathf.Cos(a) * r, 0.25f + (i % 3) * 0.04f, Mathf.Sin(a) * r);
        }
        List<Vector3> v = new List<Vector3>();
        List<int> tri = new List<int>();
        for (int i = 0; i < sides; i++)
        {
            Vector3 a = ring[i], b = ring[(i + 1) % sides];
            AddTri(v, tri, top, b, a);
            AddTri(v, tri, bottom, a, b);
        }
        _crystalMesh = new Mesh { name = "CrystalMeteor" };
        _crystalMesh.SetVertices(v);
        _crystalMesh.SetTriangles(tri, 0);
        _crystalMesh.RecalculateNormals();
        _crystalMesh.RecalculateBounds();
        return _crystalMesh;
    }

    private static void AddTri(List<Vector3> v, List<int> tri, Vector3 a, Vector3 b, Vector3 c)
    {
        int i = v.Count;
        v.Add(a); v.Add(b); v.Add(c);
        tri.Add(i); tri.Add(i + 1); tri.Add(i + 2);
    }

    private static Material CrystalMaterial()
    {
        if (_crystalMat != null) return _crystalMat;
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        _crystalMat = new Material(lit != null ? lit : Shader.Find("Standard")) { name = "CrystalMeteor" };
        _crystalMat.SetColor("_BaseColor", new Color(0.6f, 0.38f, 1f));
        _crystalMat.SetFloat("_Metallic", 0.15f);
        _crystalMat.SetFloat("_Smoothness", 0.92f);
        _crystalMat.EnableKeyword("_EMISSION");
        _crystalMat.SetColor("_EmissionColor", new Color(0.55f, 0.25f, 1f) * 1.3f);
        return _crystalMat;
    }

    // Sceau de cristal : étoile à six branches (deux triangles) en trait, petits losanges aux pointes et au centre.
    // Forme réservée à la Tempête (ni anneau, ni disque).
    private static Sprite _sigil, _sigilFill, _vignette;

    private static Sprite Sigil()
    {
        if (_sigil == null) _sigil = BuildSigil(false);
        return _sigil;
    }

    private static Sprite SigilFill()
    {
        if (_sigilFill == null) _sigilFill = BuildSigil(true);
        return _sigilFill;
    }

    private static Sprite BuildSigil(bool fill)
    {
        const int n = 256;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        Color32[] px = new Color32[n * n];
        Vector2[] t1 = Triangle(90f), t2 = Triangle(-90f);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                Vector2 p = new Vector2((x + 0.5f) / n * 2f - 1f, (y + 0.5f) / n * 2f - 1f);
                float sdf = Mathf.Min(TriSdf(p, t1), TriSdf(p, t2));   // < 0 dedans
                float a;
                if (fill)
                    a = FXSprites.Smooth(-sdf / 0.02f);
                else
                {
                    float line = FXSprites.Smooth(1f - Mathf.Abs(sdf) / 0.03f);
                    // trait intérieur plus fin : hexagone central formé par les deux triangles
                    float inner = FXSprites.Smooth(1f - Mathf.Abs(Mathf.Max(TriSdf(p, t1), TriSdf(p, t2))) / 0.018f) * 0.7f;
                    float tips = 0f;   // MODIFIÉ (2026-12-09) : les pointes sont désormais les losanges du compte à rebours (Pip)
                    float core = Diamond(p, Vector2.zero, 0.12f) * 0.9f;
                    a = Mathf.Max(Mathf.Max(line, inner), Mathf.Max(tips, core));
                }
                px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
            }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n / 2f, 0, SpriteMeshType.FullRect);
    }

    private static Vector2[] Triangle(float startDeg)
    {
        Vector2[] t = new Vector2[3];
        for (int i = 0; i < 3; i++)
        {
            float a = (startDeg + i * 120f) * Mathf.Deg2Rad;
            t[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.86f;
        }
        return t;
    }

    // Distance signée approchée à un triangle convexe (max des distances aux côtés).
    private static float TriSdf(Vector2 p, Vector2[] t)
    {
        float d = float.MinValue;
        for (int i = 0; i < 3; i++)
        {
            Vector2 a = t[i], b = t[(i + 1) % 3];
            Vector2 e = (b - a).normalized;
            Vector2 nrm = new Vector2(e.y, -e.x);              // normale extérieure (sommets dans le sens trigonométrique)
            d = Mathf.Max(d, Vector2.Dot(p - a, nrm));
        }
        return d;
    }

    private static float Diamond(Vector2 p, Vector2 c, float size)
    {
        float d = (Mathf.Abs(p.x - c.x) + Mathf.Abs(p.y - c.y)) / size;
        return FXSprites.Smooth((1f - d) / 0.25f);
    }

    // Pointe du compte à rebours : losange plein à liseré clair.
    private static Sprite _pip, _cracks;
    private static Sprite Pip()
    {
        if (_pip != null) return _pip;
        const int n = 64;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        Color32[] px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = Mathf.Abs((x + 0.5f) / n * 2f - 1f), dy = Mathf.Abs((y + 0.5f) / n * 2f - 1f);
                float d = dx * 0.8f + dy;                                    // losange un peu allongé
                float a = FXSprites.Smooth((0.95f - d) / 0.08f);
                float shade = Mathf.Lerp(1f, 0.72f, FXSprites.Smooth((0.7f - d) / 0.15f));   // liseré plus clair
                byte v = (byte)(255f * shade);
                px[y * n + x] = new Color32(v, v, 255, (byte)(a * 255f));
            }
        tex.SetPixels32(px);
        tex.Apply();
        _pip = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n / 2f, 0, SpriteMeshType.FullRect);
        return _pip;
    }

    // Fissures en étoile laissées par l'impact : 9 lignes brisées qui partent du centre, avec quelques embranchements.
    private static Sprite Cracks()
    {
        if (_cracks != null) return _cracks;
        System.Random rng = new System.Random(5);
        float R() => (float)rng.NextDouble();
        List<Vector4> segs = new List<Vector4>();   // xy -> zw
        List<float> widths = new List<float>();
        for (int i = 0; i < 9; i++)
        {
            float ang = (i + R() * 0.6f) / 9f * Mathf.PI * 2f;
            float len = 0.55f + 0.4f * R();
            Vector2 p = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * 0.12f;
            int steps = 5;
            for (int k = 0; k < steps; k++)
            {
                float a2 = ang + (R() - 0.5f) * 0.7f;
                Vector2 q = p + new Vector2(Mathf.Cos(a2), Mathf.Sin(a2)) * (len / steps);
                float w = Mathf.Lerp(0.03f, 0.008f, (float)k / steps);
                segs.Add(new Vector4(p.x, p.y, q.x, q.y)); widths.Add(w);
                if (k == 2 && R() < 0.7f)
                {
                    float b = a2 + (R() < 0.5f ? 0.7f : -0.7f);
                    Vector2 e = q + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * len * 0.3f;
                    segs.Add(new Vector4(q.x, q.y, e.x, e.y)); widths.Add(0.01f);
                }
                p = q;
            }
        }
        const int n = 256;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
        Color32[] px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                Vector2 pt = new Vector2((x + 0.5f) / n * 2f - 1f, (y + 0.5f) / n * 2f - 1f);
                float a = 0f;
                for (int s = 0; s < segs.Count; s++)
                {
                    Vector2 A = new Vector2(segs[s].x, segs[s].y), B = new Vector2(segs[s].z, segs[s].w);
                    Vector2 ab = B - A;
                    float h = Mathf.Clamp01(Vector2.Dot(pt - A, ab) / ab.sqrMagnitude);
                    float d = (pt - (A + ab * h)).magnitude;
                    a = Mathf.Max(a, FXSprites.Smooth(1f - d / widths[s]));
                }
                // petit cratère étoilé au centre
                float r = pt.magnitude;
                float ang = Mathf.Atan2(pt.y, pt.x);
                float star = 0.13f + 0.04f * Mathf.Cos(ang * 6f);
                a = Mathf.Max(a, FXSprites.Smooth((star - r) / 0.03f) * 0.8f);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
            }
        tex.SetPixels32(px);
        tex.Apply();
        _cracks = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n / 2f, 0, SpriteMeshType.FullRect);
        return _cracks;
    }

    // Voile violet sur les bords de l'écran pendant la tempête, sous le HUD (même principe que l'Éclipse).
    private void BuildOverlay()
    {
        if (_overlay != null) return;
        _overlay = new GameObject("CrystalStormOverlay");
        Canvas c = _overlay.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = -490;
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
        _overlayImage.color = Color.clear;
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
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = FXSprites.Smooth((r - 0.55f) / 0.8f);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        t.SetPixels32(px);
        t.Apply();
        _vignette = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        return _vignette;
    }

    // Test / debug (RunCommand) : lance la tempête tout de suite.
    public void DebugStartNow(float duration = Duration)
    {
        if (_phase == Phase.Storm) return;
        if (_player == null)
        {
            GameObject p = GameObject.FindWithTag("Player");
            if (p != null) { _player = p.transform; _playerHealth = p.GetComponent<HealthSystem>(); _lastPlayerPos = _player.position; }
        }
        if (_player != null) StartStorm(duration);
    }

    public bool DebugActive => _phase == Phase.Storm;
    public int DebugKills => _kills;
    public int DebugStrikeCount => _strikes.Count;
}
