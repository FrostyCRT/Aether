using System.Collections.Generic;
using UnityEngine;

// AJOUTÉ (2026-12-12, refonte des cartes) - remparts visuels des murs invisibles des paliers Violent (tunnel, carte CRÉPUSCULE : ruines
// d'un domaine + arbres d'automne) et Apocalyptique (boîte, carte NUIT : falaises de basalte, arbres morts, grappes de cristaux de mana).
// Remplace BoundaryDecorationPlacer (boîte) et InfiniteDecorStreamer (tunnel), qui semaient des arbres au hasard sans jamais former de mur.
//
// Principe : la frontière est une LIGNE ; on la longe en couches de profondeur croissante (d = distance au-delà du mur invisible) :
//   couche 1 (d ~1,5-2) : muret / crête rocheuse CONTINU et bas (<1,6 m : au sud de la caméra il ne doit pas cacher le joueur) = le bord lisible ;
//   couche 2 (d ~3-7)   : repères (colonnes, arche / falaises continues + cristaux) ;
//   couche 3 (d ~8-20)  : arbres, flèches rocheuses, buissons.
// Dessous, le même sol que dans la zone jouable (c'est le muret qui marque la limite, pas la couleur du sol) ; un ombrage en dégradé
// commence DERRIÈRE le muret et s'assombrit vers le fond (2026-12-21, retour utilisateur : « on voit une vraie ligne tout autour »). Pièces : Assets/Resources/Maps/<Dusk|Night>/*.prefab (Blender -> MapKitSetup). Aucun collider : le mur reste invisible.
// Tunnel infini en X : tronçons de 30 m chargés autour du joueur, contenu déterministe par tronçon (même graine = même décor au retour),
// pièces recyclées via un petit pool. Boîte : tout est posé une fois au démarrage.
public class MapRampart : MonoBehaviour
{
    private enum Theme { Dusk, Night }

    private class PieceInfo { public GameObject prefab; public float length; }

    private class Chunk
    {
        public Transform root;
        public readonly List<KeyValuePair<GameObject, GameObject>> items = new List<KeyValuePair<GameObject, GameObject>>();   // (instance, prefab)
    }

    private struct Line
    {
        public Vector3 origin, u, n;   // origine, sens de marche, normale sortante (vers l'extérieur du jeu)
        public float length, outer;    // longueur à couvrir, profondeur maximale du décor
        public Quaternion rot;
        // AJOUTÉ (2026-12-19, coins arrondis de la boîte) - tronçon en ARC de cercle : centre, rayon (au mur invisible), angles de
        // début/fin en degrés (repère x/z). La longueur se mesure à la profondeur de chaque couche (rayon + d).
        public bool arc;
        public Vector3 center;
        public float radius, a0, a1;
    }

    // Bord visible du rempart, au-delà du mur invisible (muret / rochers bas) : la mare du boss 3 s'arrête là (LotusSourceFX),
    // pas au mur invisible, sinon on voit une coupure nette entre l'eau et les pierres.
    public const float VisibleEdge = 2.0f;

    private static float Len(Line l, float d) { return l.arc ? (l.radius + d) * Mathf.Abs(l.a1 - l.a0) * Mathf.Deg2Rad : l.length; }

    private const float ChunkWidth = 30f;
    private const float TunnelOuter = 16f;
    private const float BoxOuterSide = 16f;
    private const float BoxOuterEastWest = 21f;
    private const float ShadeNear = 2.3f, ShadeFull = 11f, ShadeFar = 50f, ShadeY = 0.03f;   // ombrage : début (derrière le muret), plein, fin

    private Theme _theme;
    private bool _tunnel;
    private DifficultyTier _tier;
    private string _kit;
    private Transform _player;
    private int _lastChunk = int.MinValue;
    private System.Random _rng;
    private readonly Dictionary<string, PieceInfo> _pieces = new Dictionary<string, PieceInfo>();
    private readonly Dictionary<int, Chunk> _chunks = new Dictionary<int, Chunk>();
    private readonly Dictionary<GameObject, Stack<GameObject>> _free = new Dictionary<GameObject, Stack<GameObject>>();

    // Vrai tant que BoundaryDecorationPlacer / InfiniteDecorStreamer (semis aléatoire d'arbres) sont désactivés au profit de ce système.
    public static readonly bool ReplacesRandomDecor = true;

    public static void Build()
    {
        if (!GameModes.UsesDifficultyTier) return;
        DifficultyTier tier = DifficultyTiers.Current;
        new GameObject("MapGroundDetails").AddComponent<MapGroundDetails>();   // pierres et fleurs au sol, sur les 3 cartes (2026-12-21)
        if (tier == DifficultyTier.Moderate) return;   // carte infinie : pas de mur, pas de rempart
        new GameObject("MapRampart").AddComponent<MapRampart>().Init(tier);
    }

    private void Init(DifficultyTier tier)
    {
        _tier = tier;
        _tunnel = tier == DifficultyTier.Violent;
        _theme = _tunnel ? Theme.Dusk : Theme.Night;
        _kit = _theme == Theme.Dusk ? "Dusk" : "Night";

        if (_tunnel) BuildTunnel();
        else BuildBox();
    }

    // ---- tunnel (Violent) -----------------------------------------------------------------------------------------------------
    private void BuildTunnel()
    {
        float zN = MapBoundaryUtils.MapMaxZ, zS = MapBoundaryUtils.MapMinZ;
        AddShade(new List<Vector3> { new Vector3(-4000f, 0f, zN), new Vector3(4000f, 0f, zN) }, new List<Vector3> { Vector3.forward, Vector3.forward });
        AddShade(new List<Vector3> { new Vector3(-4000f, 0f, zS), new Vector3(4000f, 0f, zS) }, new List<Vector3> { Vector3.back, Vector3.back });
        GameObject p = GameObject.FindWithTag("Player");
        if (p != null) _player = p.transform;
        RefreshChunks(_player != null ? Mathf.FloorToInt(_player.position.x / ChunkWidth) : 0);
    }

    private void Update()
    {
        if (!_tunnel) return;
        if (_player == null)
        {
            GameObject p = GameObject.FindWithTag("Player");
            if (p == null) return;
            _player = p.transform;
        }
        int c = Mathf.FloorToInt(_player.position.x / ChunkWidth);
        if (c == _lastChunk) return;
        RefreshChunks(c);
    }

    private void RefreshChunks(int center)
    {
        _lastChunk = center;
        List<int> drop = null;
        foreach (int c in _chunks.Keys)
            if (Mathf.Abs(c - center) > 2) (drop ??= new List<int>()).Add(c);   // hystérésis : un chunk n'est rendu qu'à 3 tronçons
        if (drop != null)
            foreach (int c in drop) UnloadChunk(c);
        for (int c = center - 1; c <= center + 1; c++)
            if (!_chunks.ContainsKey(c)) LoadChunk(c);
    }

    private void LoadChunk(int index)
    {
        var chunk = new Chunk { root = new GameObject("Chunk " + index).transform };
        chunk.root.SetParent(transform, false);
        _chunks[index] = chunk;
        float x0 = index * ChunkWidth;
        for (int side = 1; side >= -1; side -= 2)
        {
            _rng = new System.Random(unchecked(index * 73856093 ^ side * 19349663 ^ ((int)_tier + 1) * 83492791));
            var line = new Line { length = ChunkWidth, outer = TunnelOuter };
            if (side > 0) { line.origin = new Vector3(x0, 0f, MapBoundaryUtils.MapMaxZ); line.u = Vector3.right; line.n = Vector3.forward; }
            else { line.origin = new Vector3(x0 + ChunkWidth, 0f, MapBoundaryUtils.MapMinZ); line.u = Vector3.left; line.n = Vector3.back; }
            line.rot = Quaternion.LookRotation(line.n, Vector3.up);
            Generate(chunk, line);
        }
    }

    private void UnloadChunk(int index)
    {
        if (!_chunks.TryGetValue(index, out Chunk chunk)) return;
        foreach (var kv in chunk.items) Release(kv.Key, kv.Value);
        Destroy(chunk.root.gameObject);
        _chunks.Remove(index);
    }

    // ---- boîte (Apocalyptique) ------------------------------------------------------------------------------------------------
    private void BuildBox()
    {
        float x0 = MapBoundaryUtils.MapMinX, x1 = MapBoundaryUtils.MapMaxX, z0 = MapBoundaryUtils.MapMinZ, z1 = MapBoundaryUtils.MapMaxZ;
        var chunk = new Chunk { root = new GameObject("Box").transform };
        chunk.root.SetParent(transform, false);
        // MODIFIÉ (2026-12-19, retour utilisateur : « arrondir les bords, là c'est un angle droit trop brut ») - 4 côtés droits raccourcis
        // du rayon des coins + 4 arcs de cercle (avant : N et S dépassaient de 16 m pour remplir les angles droits).
        float r = Mathf.Max(0.5f, MapBoundaryUtils.MapCornerRadius);
        MakeSide(chunk, new Vector3(x0 + r, 0f, z1), Vector3.forward, (x1 - x0) - 2f * r, BoxOuterSide, 1);
        MakeSide(chunk, new Vector3(x1 - r, 0f, z0), Vector3.back, (x1 - x0) - 2f * r, BoxOuterSide, 2);
        MakeSide(chunk, new Vector3(x1, 0f, z1 - r), Vector3.right, (z1 - z0) - 2f * r, BoxOuterEastWest, 3);
        MakeSide(chunk, new Vector3(x0, 0f, z0 + r), Vector3.left, (z1 - z0) - 2f * r, BoxOuterEastWest, 4);
        MakeArc(chunk, new Vector3(x1 - r, 0f, z1 - r), r, 90f, 0f, 5);      // nord-est
        MakeArc(chunk, new Vector3(x1 - r, 0f, z0 + r), r, 0f, -90f, 6);     // sud-est
        MakeArc(chunk, new Vector3(x0 + r, 0f, z0 + r), r, -90f, -180f, 7);  // sud-ouest
        MakeArc(chunk, new Vector3(x0 + r, 0f, z1 - r), r, 180f, 90f, 8);    // nord-ouest
        // ombrage hors limites : un seul anneau qui suit les 4 côtés et les 4 coins arrondis
        var pts = new List<Vector3>();
        var nrm = new List<Vector3>();
        AddShadeCorner(pts, nrm, new Vector3(x1 - r, 0f, z1 - r), r, 90f, 0f);
        AddShadeCorner(pts, nrm, new Vector3(x1 - r, 0f, z0 + r), r, 0f, -90f);
        AddShadeCorner(pts, nrm, new Vector3(x0 + r, 0f, z0 + r), r, -90f, -180f);
        AddShadeCorner(pts, nrm, new Vector3(x0 + r, 0f, z1 - r), r, 180f, 90f);
        pts.Add(pts[0]);
        nrm.Add(nrm[0]);
        AddShade(pts, nrm);
    }

    private void MakeArc(Chunk chunk, Vector3 center, float radius, float a0, float a1, int salt)
    {
        _rng = new System.Random(unchecked(salt * 19349663 ^ 7919));
        var line = new Line { arc = true, center = center, radius = radius, a0 = a0, a1 = a1, outer = BoxOuterEastWest };
        Generate(chunk, line);
    }

    private static Vector3 Dir(float deg) { float a = deg * Mathf.Deg2Rad; return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); }

    private void MakeSide(Chunk chunk, Vector3 origin, Vector3 n, float length, float outer, int salt)
    {
        _rng = new System.Random(unchecked(salt * 19349663 ^ 7919));
        var line = new Line { origin = origin, n = n, u = new Vector3(n.z, 0f, -n.x), length = length, outer = outer };
        line.rot = Quaternion.LookRotation(n, Vector3.up);
        Generate(chunk, line);
    }

    // ---- ombrage hors limites -----------------------------------------------------------------------------------------------------
    private static void AddShadeCorner(List<Vector3> pts, List<Vector3> nrm, Vector3 center, float radius, float a0, float a1)
    {
        const int seg = 16;
        for (int i = 0; i <= seg; i++)
        {
            Vector3 n = Dir(Mathf.Lerp(a0, a1, i / (float)seg));
            pts.Add(center + n * radius);
            nrm.Add(n);
        }
    }

    // Voile sombre posé sur le sol, le long du mur (points + normales sortantes) : transparent derrière le muret, plein au fond.
    private void AddShade(List<Vector3> pts, List<Vector3> nrm)
    {
        const int steps = 12;
        Color tint = _theme == Theme.Dusk ? new Color(0.10f, 0.06f, 0.02f, 0.40f) : new Color(0.02f, 0.02f, 0.08f, 0.42f);
        int cols = steps + 2;
        var verts = new List<Vector3>();
        var colors = new List<Color>();
        var tris = new List<int>();
        for (int i = 0; i < pts.Count; i++)
            for (int k = 0; k < cols; k++)
            {
                float t = Mathf.Min(1f, k / (float)steps);
                Vector3 p = pts[i] + nrm[i] * (k > steps ? ShadeFar : Mathf.Lerp(ShadeNear, ShadeFull, t));
                p.y = ShadeY;
                verts.Add(p);
                colors.Add(new Color(tint.r, tint.g, tint.b, tint.a * Mathf.SmoothStep(0f, 1f, t)));
            }
        for (int i = 0; i + 1 < pts.Count; i++)
            for (int k = 0; k + 1 < cols; k++)
            {
                int a = i * cols + k, b = a + cols;
                tris.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 });
            }
        var mesh = new Mesh { name = "OutsideShade" };
        mesh.SetVertices(verts);
        mesh.SetColors(colors);
        mesh.SetUVs(0, new Vector2[verts.Count]);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        var go = new GameObject("OutsideShade");
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = new Material(Shader.Find("Sprites/Default")) { renderQueue = 2900 };   // couleurs par sommet, deux faces ; avant les effets
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
    }

    // ---- composition des couches --------------------------------------------------------------------------------------------------
    private void Generate(Chunk chunk, Line line)
    {
        if (_theme == Theme.Dusk)
        {
            Continuous(chunk, line, new[] { "Dusk_WallLow_A", "Dusk_WallLow_B", "Dusk_WallLow_C" }, 1.55f, 0.3f);
            Scatter(chunk, line, new[] { "Dusk_Column_Tall", "Dusk_Column_Broken", "Dusk_Rubble_A", "Dusk_Column_Tall", "Dusk_Rubble_B", "Dusk_Column_Broken" }, 4.3f, 6.6f, 7f, 12f, 1f, 1.1f);
            Scatter(chunk, line, new[] { "Dusk_Arch" }, 4.8f, 5.4f, 26f, 40f, 1f, 1.05f, 8f);
            Scatter(chunk, line, new[] { "Dusk_Bush" }, 6.3f, 8.6f, 6f, 10f, 0.9f, 1.25f);
            Scatter(chunk, line, new[] { "Dusk_Tree_A", "Dusk_Tree_B", "Dusk_Tree_C" }, 8.5f, 14f, 4f, 6.5f, 0.95f, 1.3f);
            if (line.outer > TunnelOuter)
                Scatter(chunk, line, new[] { "Dusk_Tree_A", "Dusk_Tree_B", "Dusk_Tree_C" }, 14f, line.outer - 1f, 4.5f, 7f, 1.0f, 1.35f);
        }
        else
        {
            Continuous(chunk, line, new[] { "Night_RockLow_A", "Night_RockLow_B", "Night_RockLow_C" }, 1.9f, 0.5f);
            Continuous(chunk, line, new[] { "Night_Cliff_A", "Night_Cliff_B", "Night_Cliff_C" }, 5.3f, 1.0f);
            Scatter(chunk, line, new[] { "Night_Crystal_M", "Night_Crystal_L" }, 3.6f, 4.4f, 22f, 34f, 1f, 1.05f);
            Scatter(chunk, line, new[] { "Night_Crystal_S" }, 2.9f, 3.4f, 12f, 20f, 1f, 1.1f);
            Scatter(chunk, line, new[] { "Night_Spire" }, 8.5f, 12f, 10f, 16f, 0.9f, 1.3f);
            Scatter(chunk, line, new[] { "Night_DeadTree_A", "Night_DeadTree_B", "Night_DeadTree_C" }, 9.5f, 14f, 5f, 8f, 0.9f, 1.25f);
            if (line.outer > BoxOuterSide)
            {
                Scatter(chunk, line, new[] { "Night_Spire", "Night_Boulders" }, 14f, line.outer - 1f, 8f, 13f, 0.9f, 1.3f);
                Scatter(chunk, line, new[] { "Night_DeadTree_A", "Night_DeadTree_B", "Night_DeadTree_C" }, 14f, line.outer - 1f, 5f, 8f, 0.9f, 1.25f);
            }
        }
    }

    private float R(float a, float b) { return a + (float)_rng.NextDouble() * (b - a); }

    // Suite de pièces bout à bout (léger recouvrement) : le bord continu.
    private void Continuous(Chunk chunk, Line line, string[] names, float d, float overlap)
    {
        float s = 0f, len = Len(line, d);
        while (s < len)
        {
            PieceInfo info = Info(names[_rng.Next(names.Length)]);
            if (info == null) return;
            Put(chunk, line, info, s + info.length * 0.5f - 0.1f, d + R(-0.12f, 0.12f), 1f, 3f, d);
            s += info.length - overlap;
        }
    }

    // Pièces espacées au hasard (écart min-max) dans une bande de profondeur.
    private void Scatter(Chunk chunk, Line line, string[] names, float dMin, float dMax, float gapMin, float gapMax, float scaleMin, float scaleMax, float yaw = 180f)
    {
        float s = R(0f, gapMax * 0.6f), dRef = (dMin + dMax) * 0.5f, len = Len(line, dRef);
        while (s < len)
        {
            PieceInfo info = Info(names[_rng.Next(names.Length)]);
            if (info == null) return;
            Put(chunk, line, info, s, R(dMin, dMax), R(scaleMin, scaleMax), yaw, dRef);
            s += R(gapMin, gapMax);
        }
    }

    // dRef : profondeur de la couche (pour un arc, s est une longueur mesurée sur le cercle de rayon radius + dRef)
    private void Put(Chunk chunk, Line line, PieceInfo info, float s, float d, float scale, float yawJitter, float dRef)
    {
        Vector3 pos;
        Quaternion baseRot;
        if (line.arc)
        {
            float len = Len(line, dRef);
            Vector3 n = Dir(Mathf.Lerp(line.a0, line.a1, len > 0f ? s / len : 0f));
            pos = line.center + n * (line.radius + d);
            baseRot = Quaternion.LookRotation(n, Vector3.up);
        }
        else
        {
            pos = line.origin + line.u * s + line.n * d;
            baseRot = line.rot;
        }
        pos.y = 0f;
        Quaternion rot = baseRot * Quaternion.Euler(0f, R(-yawJitter, yawJitter), 0f);
        GameObject go = Take(info.prefab);
        go.transform.SetParent(chunk.root, false);
        go.transform.SetPositionAndRotation(pos, rot);
        go.transform.localScale = Vector3.one * scale;
        chunk.items.Add(new KeyValuePair<GameObject, GameObject>(go, info.prefab));
    }

    // ---- pièces & pool --------------------------------------------------------------------------------------------------------------
    private PieceInfo Info(string name)
    {
        if (_pieces.TryGetValue(name, out PieceInfo info)) return info;
        GameObject prefab = Resources.Load<GameObject>("Maps/" + _kit + "/" + name);
        if (prefab == null) { _pieces[name] = null; Debug.LogWarning("MapRampart : pièce introuvable " + name); return null; }
        info = new PieceInfo { prefab = prefab, length = MeasureLength(prefab) };
        _pieces[name] = info;
        return info;
    }

    // Longueur le long de l'axe X de la pièce (dans le repère de la racine du prefab, quelle que soit la rotation d'import du FBX).
    private static float MeasureLength(GameObject prefab)
    {
        float min = float.MaxValue, max = float.MinValue;
        Matrix4x4 toRoot = prefab.transform.worldToLocalMatrix;
        foreach (MeshFilter mf in prefab.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            Bounds b = mf.sharedMesh.bounds;
            Matrix4x4 m = toRoot * mf.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                float x = m.MultiplyPoint3x4(c).x;
                if (x < min) min = x;
                if (x > max) max = x;
            }
        }
        return max > min ? max - min : 4f;
    }

    private GameObject Take(GameObject prefab)
    {
        if (_free.TryGetValue(prefab, out Stack<GameObject> st))
        {
            while (st.Count > 0)
            {
                GameObject go = st.Pop();
                if (go != null) { go.SetActive(true); return go; }
            }
        }
        return Instantiate(prefab);
    }

    private void Release(GameObject go, GameObject prefab)
    {
        if (go == null) return;
        go.SetActive(false);
        go.transform.SetParent(transform, false);
        if (!_free.TryGetValue(prefab, out Stack<GameObject> st)) _free[prefab] = st = new Stack<GameObject>();
        st.Push(go);
    }
}
