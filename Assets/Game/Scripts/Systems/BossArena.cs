using System.Collections.Generic;
using UnityEngine;

// AJOUTÉ (2026-12-22, idée de l'utilisateur : « lors des combats de boss, une sorte de limite comme un ring [...] en Modéré des
// barrières de tous les côtés, en Violent juste à gauche et à droite [...] un peu moins grand que la carte Apocalyptique ») -
// ARÈNE DE BOSS. Quand le boss arrive (Modéré / Violent uniquement : l'Apocalyptique est déjà une boîte fermée), la terre se
// soulève autour du héros : des dalles de roche litée sortent du sol en biais (modèles Blender/hq/build_arena.py, kit
// Resources/Maps/HQ/Arena) et ferment une arène centrée sur le héros. Elles retombent à la mort du boss.
//   - Modéré : arène 40 x 40 m à coins arrondis (rayon 8 m), comme la boîte de l'Apocalyptique (44 m, rayon 9) en un peu plus petit ;
//   - Violent : murs à gauche et à droite seulement (40 m d'écart), le couloir (±11 m) ferme déjà le haut et le bas.
// Les bornes passent par MapBoundaryUtils.SetArena : tout ce qui est déjà tenu dans la carte (héros, boss, ennemis, événements,
// projectiles qui rebondissent) l'est dans l'arène sans autre changement. Le décor au sol, lui, lit les bornes de la carte (Map*).
// Pas de rouge, pas de cristal, pas d'anneau (réservés aux zones ennemies) : de la roche naturelle et de la terre retournée.
// Côté bas de l'écran (côté caméra) : dalles basses seulement (< 1,2 m) - elles ne cachent jamais le héros.
public class BossArena : MonoBehaviour
{
    public const float HalfSize = 20f;          // demi-largeur de l'arène (m)
    public const float ModerateCorner = 8f;     // rayon des coins (Modéré)

    // MODIFIÉ (2026-12-22, retour utilisateur : « la hitbox n'est pas précise par rapport aux vraies barrières ») - la face de
    // roche (au-dessus de 30 cm) est mesurée à +0,1..0,3 m de l'origine des pièces ; elles étaient posées 1,6 à 2,8 m derrière la
    // borne : le héros butait sur du vide, 1,4 à 2,6 m avant la roche, et l'écart changeait d'une pièce à l'autre. Désormais la
    // face est à ~0,2-0,6 m de la borne (le corps du héros touche la roche) ; seuls la terre et les éclats bas dépassent devant.
    private const float WallDepth = 0.7f;
    private const float Step = 3.2f;            // pas entre deux pièces le long du mur (pièces de ~4,5 m : elles se chevauchent)
    private const float RiseTime = 0.55f;       // durée de sortie d'une pièce
    private const float CloseSpread = 0.75f;    // décalage max entre la 1re et la dernière pièce (fermeture du haut vers le bas)
    private const float FallTime = 0.7f;

    private static readonly string[] High = { "Ar_High_A", "Ar_High_B", "Ar_High_C" };
    private static readonly string[] Low = { "Ar_Low_A", "Ar_Low_B", "Ar_Low_C" };
    private static readonly string[] Crag = { "Ar_Crag_A", "Ar_Crag_B" };
    private static readonly string[] Shard = { "Ar_Shard_A", "Ar_Shard_B" };

    private static BossArena _current;
    private static readonly Dictionary<string, GameObject> _prefabs = new Dictionary<string, GameObject>();
    private static Material _dustMat;

    private class Piece
    {
        public Transform t;
        public Vector3 rest;     // position finale (y = 0)
        public float depth;      // de combien la pièce est enfoncée au départ
        public float delay;
        public float seed;
    }

    private readonly List<Piece> _pieces = new List<Piece>();
    private ParticleSystem _dust;
    private System.Random _rng;
    private float _t;
    private bool _falling;
    private string _lastPick;
    private float _phase;
    private bool _box;

    // Le palier actuel a-t-il une arène de boss ? (Choc des titans : jamais - arène fixe à part)
    public static bool Applies =>
        GameModes.UsesDifficultyTier && !GameModes.IsTitans &&
        (DifficultyTiers.Current == DifficultyTier.Moderate || DifficultyTiers.Current == DifficultyTier.Violent);

    // Appelé par WaveManager à l'arrivée du boss (pendant le gel de l'intro : l'animation tourne en temps réel).
    public static void Close(Vector3 center)
    {
        if (!Applies) return;
        if (_current != null) { Destroy(_current.gameObject); _current = null; }
        MapBoundaryUtils.ClearArena();

        bool box = DifficultyTiers.Current == DifficultyTier.Moderate;
        float minX = center.x - HalfSize, maxX = center.x + HalfSize;
        float minZ = box ? center.z - HalfSize : MapBoundaryUtils.MapMinZ;
        float maxZ = box ? center.z + HalfSize : MapBoundaryUtils.MapMaxZ;
        MapBoundaryUtils.SetArena(minX, maxX, minZ, maxZ, box ? ModerateCorner : 0f);

        var go = new GameObject("BossArena");
        _current = go.AddComponent<BossArena>();
        _current.Build(center, box, minX, maxX, minZ, maxZ);
    }

    // Appelé par WaveManager à la mort du boss : les bornes de la carte reviennent tout de suite, les roches retombent.
    public static void Open()
    {
        MapBoundaryUtils.ClearArena();
        if (_current == null || _current._falling) return;
        _current.BeginFall();
    }

    private void OnDestroy()
    {
        if (_current == this) _current = null;
    }

    // ---- construction ------------------------------------------------------------------------------------------------------------
    private void Build(Vector3 center, bool box, float minX, float maxX, float minZ, float maxZ)
    {
        _rng = new System.Random(Mathf.RoundToInt(center.x * 13f + center.z * 7f) + 1234);
        _dust = MakeDust(transform);
        _phase = Range(0f, 6.28f);
        _box = box;

        if (box)
        {
            float r = ModerateCorner;
            // côtés droits (haut, bas, gauche, droite), puis les 4 coins
            Line(new Vector3(minX + r, 0f, maxZ), Vector3.right, maxX - minX - 2f * r, Vector3.forward, center);
            Line(new Vector3(minX + r, 0f, minZ), Vector3.right, maxX - minX - 2f * r, Vector3.back, center);
            Line(new Vector3(minX, 0f, minZ + r), Vector3.forward, maxZ - minZ - 2f * r, Vector3.left, center);
            Line(new Vector3(maxX, 0f, minZ + r), Vector3.forward, maxZ - minZ - 2f * r, Vector3.right, center);
            Arc(new Vector3(maxX - r, 0f, maxZ - r), r, 0f, 90f, center);
            Arc(new Vector3(minX + r, 0f, maxZ - r), r, 90f, 180f, center);
            Arc(new Vector3(minX + r, 0f, minZ + r), r, 180f, 270f, center);
            Arc(new Vector3(maxX - r, 0f, minZ + r), r, 270f, 360f, center);
        }
        else
        {
            // Violent : les murs s'arrêtent au pied des remparts du couloir (sans les traverser)
            float z0 = minZ + 0.7f, len = maxZ - minZ - 1.4f;
            Line(new Vector3(minX, 0f, z0), Vector3.forward, len, Vector3.left, center);
            Line(new Vector3(maxX, 0f, z0), Vector3.forward, len, Vector3.right, center);
        }
        _t = 0f;
    }

    private void Line(Vector3 origin, Vector3 u, float length, Vector3 n, Vector3 center)
    {
        int count = Mathf.Max(1, Mathf.RoundToInt(length / Step));
        float step = length / count;
        for (int i = 0; i <= count; i++)
        {
            float s = i * step + (i > 0 && i < count ? Range(-0.35f, 0.35f) : 0f);
            Vector3 p = origin + u * s;
            Place(p, n, center, false, s);
        }
    }

    private void Arc(Vector3 c, float radius, float a0, float a1, Vector3 center)
    {
        float len = Mathf.Deg2Rad * (a1 - a0) * (radius + WallDepth);
        int count = Mathf.Max(2, Mathf.RoundToInt(len / Step));
        // les extrémités de l'arc sont déjà couvertes par les côtés droits : seulement les points intérieurs
        for (int i = 1; i < count; i++)
        {
            float a = Mathf.Lerp(a0, a1, i / (float)count) * Mathf.Deg2Rad;
            Vector3 n = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            bool mid = Mathf.Abs(i - count * 0.5f) < 0.75f;
            Place(c + n * radius, n, center, mid, a * radius);
        }
    }

    // p : point sur la borne ; n : normale vers l'extérieur
    // s : abscisse le long du mur (serpentement régulier, sans à-coups)
    private void Place(Vector3 p, Vector3 n, Vector3 center, bool cornerMid, float s)
    {
        bool bottom = n.z < -0.45f;   // côté caméra
        string[] set = bottom ? Low : (cornerMid ? Crag : High);
        // le mur serpente vers l'extérieur (jamais vers l'arène) : une bande de roche soulevée, pas une ligne tirée à la règle
        // (le serpentement de la 1re rangée reste faible : c'est la face qui fait la limite ; il est porté par les rangées de derrière)
        float d = WallDepth + 0.12f * Mathf.Sin(s * 0.33f + _phase) + Range(0f, 0.08f);
        Add(Pick(set), p + n * d, n, Range(0.92f, 1.1f), 4f, center, true);
        d += 0.5f + 0.4f * Mathf.Sin(s * 0.33f + _phase);

        // 2e rangée, décalée d'un demi-pas, plus loin et un peu plus basse (pas en bas : on n'y verrait que du dos de roche)
        Vector3 side = Vector3.Cross(Vector3.up, n);
        if (!bottom && Range(0f, 1f) < 0.65f)
            Add(Pick(High), p + n * (d + Range(1.5f, 2.1f)) + side * Step * 0.5f, n, Range(0.82f, 0.98f), 10f, center, false);

        // profondeur : éclats et blocs épars derrière le mur (la poussée a soulevé le sol sur une bande, pas sur un trait)
        if (Range(0f, 1f) < 0.55f)
            Add(Pick(Shard), p + n * (d + Range(3.0f, 5.0f)) + side * Range(-1.4f, 1.4f), n, Range(0.75f, 1.15f), 180f, center, false);
        if (!bottom && Range(0f, 1f) < 0.18f)
            Add(Pick(Crag), p + n * (d + Range(4.2f, 6.0f)) + side * Range(-1.2f, 1.2f), n, Range(0.8f, 1.0f), 25f, center, false);
    }

    private void Add(string name, Vector3 pos, Vector3 outward, float scale, float yawJitter, Vector3 center, bool front)
    {
        GameObject prefab = Prefab(name);
        if (prefab == null) return;
        // les pièces sont modélisées « extérieur = -Z local » (FBX Blender +Y)
        Quaternion rot = Quaternion.LookRotation(-outward, Vector3.up) * Quaternion.Euler(0f, Range(-yawJitter, yawJitter), 0f);
        GameObject go = Instantiate(prefab, transform);
        pos.y = 0f;
        go.transform.SetPositionAndRotation(pos, rot);
        go.transform.localScale = Vector3.one * scale;

        // AJOUTÉ (2026-12-22, retour utilisateur : « en Violent, sur le mur de gauche, en haut, ça dépasse sur le muret de la limite
        // de base ») - rien ne passe sur les remparts du couloir : la 1re rangée est ramenée le long du mur, le reste est retiré.
        if (!float.IsInfinity(MapBoundaryUtils.MapMaxZ) && !_box)
        {
            Bounds b = PieceBounds(go);
            float over = Mathf.Max(0f, b.max.z - (MapBoundaryUtils.MapMaxZ + RampartMargin));
            float under = Mathf.Max(0f, (MapBoundaryUtils.MapMinZ - RampartMargin) - b.min.z);
            if (over > 0f || under > 0f)
            {
                if (!front || over + under > 3f) { Destroy(go); return; }
                pos.z += under - over;
                go.transform.position = pos;
            }
        }

        float height = Mathf.Max(0.3f, PieceBounds(go).size.y);
        // fermeture du haut de l'écran vers le bas (les deux côtés se rejoignent sous le héros)
        Vector3 off = pos - center;
        float a = Mathf.Atan2(off.x, off.z);                       // 0 = droit vers le haut de l'écran
        float delay = Mathf.Abs(a) / Mathf.PI * CloseSpread + Range(0f, 0.08f);
        var piece = new Piece { t = go.transform, rest = pos, depth = height + 0.25f, delay = delay, seed = Range(0f, 100f) };
        go.transform.position = pos + Vector3.down * piece.depth;
        _pieces.Add(piece);
    }

    // ---- animation -------------------------------------------------------------------------------------------------------------
    private void Update()
    {
        // en temps réel pendant l'arrivée du boss (jeu gelé) ; ensuite au rythme du jeu (pause = arrêt)
        float dt = Time.timeScale > 0f ? Time.deltaTime : (_falling ? 0f : Time.unscaledDeltaTime);
        _t += dt;
        bool allDone = true;
        foreach (Piece p in _pieces)
        {
            if (p.t == null) continue;
            if (!_falling)
            {
                float k = (_t - p.delay) / RiseTime;
                if (k <= 0f) { allDone = false; continue; }
                if (k < 1f)
                {
                    allDone = false;
                    if (k - dt / RiseTime <= 0f) Puff(p.rest, 9);
                    float e = FXSprites.EaseOutBack(k, 1.1f);
                    // tremblement en sortant de terre, qui s'éteint
                    float shake = (1f - k) * 0.06f;
                    Vector3 j = new Vector3(Mathf.Sin((_t + p.seed) * 61f), 0f, Mathf.Cos((_t + p.seed) * 53f)) * shake;
                    p.t.position = p.rest + j + Vector3.down * (p.depth * (1f - e));
                }
                else if (p.t.position != p.rest) p.t.position = p.rest;
            }
            else
            {
                float k = (_t - p.delay) / FallTime;
                if (k <= 0f) { allDone = false; continue; }
                if (k - dt / FallTime <= 0f) Puff(p.rest, 6);
                if (k < 1f)
                {
                    allDone = false;
                    float e = k * k;
                    float shake = (1f - k) * 0.05f;
                    Vector3 j = new Vector3(Mathf.Sin((_t + p.seed) * 59f), 0f, Mathf.Cos((_t + p.seed) * 47f)) * shake;
                    p.t.position = p.rest + j + Vector3.down * (p.depth * e);
                }
                else if (p.t.gameObject.activeSelf) p.t.gameObject.SetActive(false);
            }
        }
        if (_falling && allDone && (_dust == null || _dust.particleCount == 0)) Destroy(gameObject);
    }

    private void BeginFall()
    {
        _falling = true;
        _t = 0f;
        // retombe dans l'ordre inverse (le bas d'abord), un peu plus vite
        float max = 0f;
        foreach (Piece p in _pieces) max = Mathf.Max(max, p.delay);
        foreach (Piece p in _pieces) p.delay = (max - p.delay) * 0.8f;
    }

    // ---- poussière de terre ------------------------------------------------------------------------------------------------------
    private void Puff(Vector3 pos, int count)
    {
        if (_dust == null) return;
        var ep = new ParticleSystem.EmitParams();
        for (int i = 0; i < count; i++)
        {
            float a = Range(0f, Mathf.PI * 2f);
            Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            ep.position = pos + dir * Range(0.3f, 1.8f) + Vector3.up * Range(0.1f, 0.5f);
            ep.velocity = dir * Range(0.5f, 1.6f) + Vector3.up * Range(0.4f, 1.2f);
            ep.startSize = Range(1.0f, 2.0f);
            ep.startLifetime = Range(0.7f, 1.2f);
            float g = Range(0f, 1f);
            ep.startColor = Color.Lerp(new Color(0.52f, 0.43f, 0.32f, 0.55f), new Color(0.66f, 0.58f, 0.46f, 0.45f), g);
            ep.rotation = Range(0f, 360f);
            _dust.Emit(ep, 1);
        }
    }

    private static ParticleSystem MakeDust(Transform parent)
    {
        var go = new GameObject("Dust");
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.useUnscaledTime = true;
        main.playOnAwake = false;
        main.maxParticles = 1200;
        main.gravityModifier = 0f;
        var em = ps.emission; em.enabled = false;
        var sh = ps.shape; sh.enabled = false;
        var vel = ps.limitVelocityOverLifetime; vel.enabled = true; vel.limit = 0.6f; vel.dampen = 0.08f;
        var size = ps.sizeOverLifetime; size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 1.4f));
        var col = ps.colorOverLifetime; col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var r = go.GetComponent<ParticleSystemRenderer>();
        if (_dustMat == null) _dustMat = new Material(Shader.Find("Sprites/Default")) { mainTexture = AuraMistFX.WispTexture() };
        r.sharedMaterial = _dustMat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        ps.Play();
        return ps;
    }

    // ---- utilitaires -------------------------------------------------------------------------------------------------------------
    private const float RampartMargin = 0.3f;   // jusqu'où les roches peuvent aller au-delà de la borne du couloir (pied du muret)

    private static Bounds PieceBounds(GameObject go)
    {
        Renderer[] rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one * 2.5f);
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    private string Pick(string[] set)
    {
        string n = set[_rng.Next(set.Length)];
        if (n == _lastPick && set.Length > 1) n = set[(System.Array.IndexOf(set, n) + 1 + _rng.Next(set.Length - 1)) % set.Length];
        _lastPick = n;
        return n;
    }

    private float Range(float a, float b) => a + (float)_rng.NextDouble() * (b - a);

    private static GameObject Prefab(string name)
    {
        if (_prefabs.TryGetValue(name, out GameObject p) && p != null) return p;
        p = Resources.Load<GameObject>("Maps/HQ/Arena/" + name);
        if (p == null) Debug.LogWarning("BossArena : pièce introuvable " + name);
        _prefabs[name] = p;
        return p;
    }
}
