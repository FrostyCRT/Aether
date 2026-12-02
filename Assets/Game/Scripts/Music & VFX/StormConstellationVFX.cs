using UnityEngine;
using System.Collections.Generic;

// AJOUTÉ (2026-10-27, refonte de la fusion Orbitaux + Foudre en Constellation Orageuse, voir WeaponFusionThunderingOrbs) -
// visuel permanent de la fusion, piloté chaque image par l'arme (Render) :
//  (2026-11-29 : sillage doux comme l'orbe de cristal, pierres plus petites, foudre intermittente)
//  1. Orbes d'orage : cristaux 3D à 8 facettes (octaèdre allongé, normales plates) qui flottent au-dessus du sol en
//     tournant sur eux-mêmes, avec une traînée or -> rose (Foudre -> Orbitaux) et un halo au sol. Pendant la charge de
//     Surcharge, ils grossissent, blanchissent et tournent plus vite ; de petits arcs les relient au sol en permanence
//     (émis par l'arme via LightningBoltVFX).
//  2. Ionisation : sous chaque ennemi ionisé, un halo doré et UN ÉCLAT DE CRISTAL PAR CHARGE qui tourne autour de lui
//     (1 à 3) : le joueur lit d'un coup d'œil qui est chargé et combien. Les éclats s'affolent pendant la charge de
//     Surcharge. Tout est dessiné dans 2 maillages dynamiques (halos, éclats), pas un objet par ennemi.
//  3. Surcharge : à chaque maillon de la constellation, une étoile de cristal jaillit puis s'éteint (pool fixe).
// Grammaire visuelle du projet : aucun anneau lisse ni gradué (réservés aux télégraphes ennemis) - uniquement des
// formes de cristal et des éclairs. Or électrique de la Foudre + rose des Orbitaux : distinct de l'or/bleu nuit de la
// Tourbière Magnétique (pas de voile sombre) et du turquoise de la Couronne Prismatique.
// Racine jamais enfant du joueur : posée chaque image au SOL (hauteur absolue), rotation monde nulle.
public class StormConstellationVisual : MonoBehaviour
{
    public static readonly Color Bolt = new Color(1f, 0.95f, 0.55f);     // même jaune que LightningChainUtility
    public static readonly Color Spark = new Color(1f, 0.9f, 0.6f);
    private static readonly Color Gold = new Color(1f, 0.84f, 0.3f);
    private static readonly Color Rose = new Color(0.95f, 0.55f, 0.75f);  // DamageNumberSpawner.ColorOrbital
    private static readonly Color WhiteHot = new Color(1f, 0.99f, 0.92f);

    public const float OrbY = 0.6f;
    private const float MarkLift = 0.35f;   // au-dessus de la tête : jamais caché par le corps de l'ennemi
    private const int MaxMarks = 256;
    private const int MaxStars = 96;
    private const float StarLife = 0.42f;

    // Ennemi ionisé tel que l'arme le transmet au rendu.
    public struct Mark
    {
        public Vector3 position;
        public float height;  // au-dessus du pivot de l'ennemi
        public int stacks;
        public float fade;    // 1 = pleine charge, -> 0 dans les dernières fractions de seconde avant expiration
        public int seed;
    }

    private int _max;
    private Transform[] _orbs;
    private SpriteRenderer[] _orbGlows;
    private Transform[] _fx;
    private TrailRenderer[] _trails;
    private float _flash;

    private Mesh _glowMesh, _shardMesh;
    private Vector3[] _glowVerts, _shardVerts;
    private Color[] _glowColors, _shardColors;

    private SpriteRenderer[] _stars, _starGlows;
    private float[] _starAge, _starSize;
    private int _nextStar;

    private ElectricArcs _arcs;
    private readonly Material[] _stoneMaterials = new Material[3];   // copies : la lueur des runes y est animée
    private SpriteRenderer[] _flares, _flareStars;                    // éclats aux points de contact de la foudre
    private static readonly Color RuneYellow = new Color(0.95f, 0.66f, 0.04f);

    public void Build(int maxOrbs)
    {
        _max = Mathf.Max(1, maxOrbs);
        _orbs = new Transform[_max];
        _orbGlows = new SpriteRenderer[_max];
        _fx = new Transform[_max];
        _trails = new TrailRenderer[_max];

        for (int i = 0; i < _max; i++)
        {
            _orbGlows[i] = FXSprites.MakeRenderer(transform, "OrbGlow" + i, FXSprites.Glow(), -4, 0.05f);   // sous les gemmes d'XP

            // MODIFIÉ (2026-11-29) - pierres taillées et gravées d'après l'illustration de la carte (build_thunder_stones.py)
            GameObject orb = new GameObject("StormOrb" + i);
            orb.transform.SetParent(transform, false);
            orb.AddComponent<MeshFilter>();
            MeshRenderer mr = orb.AddComponent<MeshRenderer>();
            int design = i % 3;
            foreach (Mesh mesh in Resources.LoadAll<Mesh>("ThunderStones/Stones"))
                if (mesh.name == "Stone" + design) orb.GetComponent<MeshFilter>().sharedMesh = mesh;
            if (_stoneMaterials[design] == null)
            {
                Material source = Resources.Load<Material>("ThunderStones/Stone" + design);
                if (source != null) _stoneMaterials[design] = new Material(source);
            }
            mr.sharedMaterial = _stoneMaterials[design];
            mr.receiveShadows = false;
            _orbs[i] = orb.transform;

            // habillage porté par un objet à part : il ne doit pas hériter de la taille de la pierre
            var holder = new GameObject("StormFx" + i).transform;
            holder.SetParent(transform, false);
            ThunderStoneFX.Attach(holder);
            _fx[i] = holder;

            // sillage sur un objet frère : il ne doit hériter ni de la rotation ni de la taille de la pierre
            TrailRenderer tr = new GameObject("StormTrail" + i).AddComponent<TrailRenderer>();
            tr.transform.SetParent(transform, false);
            OrbitalProjectile.MakeSoftTrail(tr, 1.2f, 0.27f, new Color(1f, 0.92f, 0.55f, 0.5f), new Color(1f, 0.68f, 0.15f, 0f));
            tr.sortingOrder = 3;
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tr.receiveShadows = false;
            tr.emitting = false;
            _trails[i] = tr;

        }

        _arcs = new GameObject("StormArcs").AddComponent<ElectricArcs>();
        _arcs.transform.SetParent(transform, false);
        _arcs.Setup(_max);
        _flares = new SpriteRenderer[_max * 2];
        _flareStars = new SpriteRenderer[_max * 2];
        for (int i = 0; i < _max * 2; i++)
        {
            _flares[i] = FXSprites.MakeRenderer(transform, "ArcFlare" + i, FXSprites.Glow(), 15, 0f);
            _flareStars[i] = FXSprites.MakeRenderer(transform, "ArcFlareStar" + i, ChestRewardVFX.StarSprite(), 16, 0f);
        }

        _glowMesh = BuildQuadMesh("IonGlows", MaxMarks, FXSprites.Glow(), 8, out _glowVerts, out _glowColors);
        _shardMesh = BuildQuadMesh("IonShards", MaxMarks * 3, FXSprites.CrystalShard(), 9, out _shardVerts, out _shardColors);

        _stars = new SpriteRenderer[MaxStars];
        _starGlows = new SpriteRenderer[MaxStars];
        _starAge = new float[MaxStars];
        _starSize = new float[MaxStars];
        for (int i = 0; i < MaxStars; i++)
        {
            _starGlows[i] = FXSprites.MakeRenderer(transform, "StarGlow" + i, FXSprites.Glow(), 15, 0f);
            _stars[i] = FXSprites.MakeRenderer(transform, "Star" + i, FXSprites.CrystalShard(), 16, 0f);
            _starGlows[i].enabled = _stars[i].enabled = false;
            _starAge[i] = StarLife;
        }
    }

    // Sursaut de lumière des orbes au déclenchement de la Surcharge (s'éteint en ~0,3 s).
    public void FlashSurge() => _flash = 1f;

    // Étoile de cristal à un maillon de la constellation (position monde, au-dessus de la tête de l'ennemi). Plus grande
    // sur un maillon frappé du ciel (racine d'un groupe isolé).
    public void SpawnStar(Vector3 worldPos, bool big)
    {
        int i = _nextStar;
        _nextStar = (_nextStar + 1) % MaxStars;
        _starAge[i] = 0f;
        _starSize[i] = big ? 1.35f : 1f;
        Vector3 local = worldPos - transform.position;
        _stars[i].transform.localPosition = local + Vector3.up * 0.01f;
        _starGlows[i].transform.localPosition = local;
        _stars[i].enabled = _starGlows[i].enabled = true;
    }

    public void Render(Vector3 center, Vector3[] orbPositions, int count, float windup01, List<Mark> marks)
    {
        if (_orbs == null) return;
        count = Mathf.Clamp(count, 1, _max);
        transform.position = new Vector3(center.x, 0f, center.z);
        transform.rotation = Quaternion.identity;

        float time = Time.time;
        float dt = Time.deltaTime;
        _flash = Mathf.Max(0f, _flash - dt / 0.3f);
        float w = windup01 * windup01;
        float flicker = windup01 > 0f ? 0.5f + 0.5f * Mathf.Sin(time * Mathf.Lerp(10f, 45f, windup01)) : 0.5f;

        // Jamais blanc pur : un cristal surexposé se lit comme un carré blanc plat.
        for (int i = 0; i < _max; i++)
        {
            bool on = i < count;
            _orbs[i].gameObject.SetActive(on);
            _orbGlows[i].enabled = on;
            _fx[i].gameObject.SetActive(on);
            if (!on) { _trails[i].emitting = false; _trails[i].Clear(); continue; }

            Vector3 local = orbPositions[i] - transform.position;
            local.y = 0f;
            float bob = 0.07f * Mathf.Sin(time * 3.1f + i * 1.7f);
            float scale = 1.35f * (1f + 0.2f * w + 0.12f * _flash);

            Transform orb = _orbs[i];
            orb.localPosition = local + Vector3.up * (OrbY + bob);
            // grand côté dans le sens de la ronde, face gravée tournée vers la caméra, léger balancement
            Vector3 radial = local.sqrMagnitude > 0.01f ? local.normalized : Vector3.forward;
            orb.localRotation = Quaternion.Euler(-22f, 0f, 0f) * Quaternion.LookRotation(radial, Vector3.up)
                              * Quaternion.Euler(7f * Mathf.Sin(time * 1.7f + i), 0f, 6f * Mathf.Sin(time * 2.3f + i * 2f));
            orb.localScale = Vector3.one * scale;
            _fx[i].localPosition = orb.localPosition;
            _trails[i].transform.localPosition = local + Vector3.up * OrbY;
            if (!_trails[i].emitting) { _trails[i].Clear(); _trails[i].emitting = true; }

            SpriteRenderer glow = _orbGlows[i];
            glow.transform.localPosition = local + Vector3.up * 0.05f;
            FXSprites.SetFlat(glow, 2.2f * (1f + 0.5f * w + 0.35f * _flash) * (0.92f + 0.08f * flicker), 0f);
            glow.color = FXSprites.A(Color.Lerp(Gold, WhiteHot, w), 0.4f + 0.3f * w + 0.2f * _flash);
        }

        PulseRunes(windup01);
        UpdateArcs(count, windup01);
        UpdateMarks(marks, windup01, time);
        UpdateStars(dt, time);
    }

    // ------------------------------------------------------------------------------------------------------------
    // Ionisation : halos et éclats tournants (maillages dynamiques, quads posés à plat)
    // ------------------------------------------------------------------------------------------------------------

    // Les runes battent au rythme de la foudre : jaune éclair, avec des éclats presque blancs.
    private void PulseRunes(float windup01)
    {
        float flicker = Mathf.PerlinNoise(Time.time * 9f, 0.3f);
        float surge = Mathf.Clamp01((flicker - 0.62f) * 4f) + _flash + windup01 * windup01;
        Color glow = RuneYellow * (0.85f + 0.3f * flicker) + new Color(0.8f, 0.7f, 0.3f) * surge;
        foreach (Material material in _stoneMaterials)
            if (material != null) material.SetColor("_EmissionColor", glow);
    }

    // La foudre passe d'une pierre à la suivante par à-coups (un lien sur trois environ à la fois) ; la chaîne ne se
    // referme entièrement que pendant la charge et la Surcharge. (Chaîne continue + filaments jugée « abusée ».)
    private void UpdateArcs(int count, float windup01)
    {
        float boost = 1f + 0.4f * windup01 + 0.4f * _flash;
        bool full = windup01 > 0f || _flash > 0f;
        for (int i = 0; i < _max; i++)
        {
            _flares[i * 2].color = _flares[i * 2 + 1].color = Color.clear;
            _flareStars[i * 2].color = _flareStars[i * 2 + 1].color = Color.clear;
            bool linked = i < count && count > 1 && (full || Mathf.PerlinNoise(i * 5.7f, Time.time * 2.4f) > 0.56f);
            if (!linked) { _arcs.Hide(i); continue; }

            Vector3 p = _orbs[i].position, next = _orbs[(i + 1) % count].position;
            Vector3 dir = (next - p).normalized;
            Vector3 a = p + dir * 0.6f + Vector3.up * 0.3f, b = next - dir * 0.6f + Vector3.up * 0.3f;
            _arcs.SetArc(i, a, b, 0.3f, 0.048f * boost, 0.85f);
            Flare(i * 2, a, boost, i * 1.7f);
            Flare(i * 2 + 1, b, boost, i * 3.1f + 1f);
        }
    }

    private void Flare(int index, Vector3 world, float boost, float phase)
    {
        float pulse = 0.65f + 0.35f * Mathf.PerlinNoise(Time.time * 14f, phase);
        SpriteRenderer glow = _flares[index], star = _flareStars[index];
        glow.transform.position = world;
        FXSprites.SetFlat(glow, 0.65f * boost * pulse, 0f);
        glow.color = FXSprites.A(Gold, 0.6f);
        star.transform.position = world + Vector3.up * 0.02f;
        FXSprites.SetFlat(star, 0.45f * boost * pulse, Time.time * 90f + phase * 40f);
        star.color = FXSprites.A(WhiteHot, 0.8f * pulse);
    }

    private void UpdateMarks(List<Mark> marks, float windup01, float time)
    {
        Vector3 origin = transform.position;
        int glowCount = 0, shardCount = 0;
        float spin = Mathf.Lerp(150f, 620f, windup01);
        float boost = 1f + 0.6f * windup01;

        for (int m = 0; m < marks.Count && glowCount < MaxMarks; m++)
        {
            Mark mk = marks[m];
            Vector3 p = new Vector3(mk.position.x - origin.x, mk.position.y + mk.height + MarkLift, mk.position.z - origin.z);
            int stacks = Mathf.Clamp(mk.stacks, 1, 3);
            float fade = Mathf.Clamp01(mk.fade);
            float phase = (mk.seed & 1023) * 0.37f;

            float glowSize = (1.1f + 0.3f * stacks) * boost;
            Color glowColor = FXSprites.A(Color.Lerp(Gold, WhiteHot, 0.5f * windup01), (0.22f + 0.1f * stacks) * fade * boost);
            SetQuad(_glowVerts, _glowColors, glowCount++, p, glowSize, 0f, glowColor);

            float orbitR = 0.62f;
            float baseAngle = (time * spin + phase * 57.3f) * Mathf.Deg2Rad;
            Color shardColor = FXSprites.A(Color.Lerp(Bolt, WhiteHot, 0.25f + 0.5f * windup01), 0.95f * fade);
            for (int s = 0; s < stacks; s++)
            {
                float a = baseAngle + s * (Mathf.PI * 2f / stacks);
                Vector3 sp = p + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * orbitR + Vector3.up * 0.02f;
                SetQuad(_shardVerts, _shardColors, shardCount++, sp, 0.7f * boost, a * Mathf.Rad2Deg * 2f, shardColor);
            }
        }

        ClearQuads(_glowVerts, _glowColors, glowCount, MaxMarks);
        ClearQuads(_shardVerts, _shardColors, shardCount, MaxMarks * 3);
        Push(_glowMesh, _glowVerts, _glowColors);
        Push(_shardMesh, _shardVerts, _shardColors);
    }

    private Mesh BuildQuadMesh(string objName, int quads, Sprite sprite, int sortingOrder, out Vector3[] verts, out Color[] colors)
    {
        GameObject g = new GameObject(objName);
        g.transform.SetParent(transform, false);
        Mesh mesh = new Mesh { name = objName };
        mesh.MarkDynamic();
        verts = new Vector3[quads * 4];
        colors = new Color[quads * 4];
        Vector2[] uv = new Vector2[quads * 4];
        int[] tris = new int[quads * 6];
        for (int q = 0; q < quads; q++)
        {
            int v = q * 4, t = q * 6;
            uv[v] = new Vector2(0f, 0f); uv[v + 1] = new Vector2(0f, 1f); uv[v + 2] = new Vector2(1f, 1f); uv[v + 3] = new Vector2(1f, 0f);
            tris[t] = v; tris[t + 1] = v + 1; tris[t + 2] = v + 2;
            tris[t + 3] = v; tris[t + 4] = v + 2; tris[t + 5] = v + 3;
        }
        mesh.vertices = verts;
        mesh.colors = colors;
        mesh.uv = uv;
        mesh.triangles = tris;
        g.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer mr = g.AddComponent<MeshRenderer>();
        mr.sharedMaterial = new Material(Shader.Find("Sprites/Default")) { mainTexture = sprite.texture };
        mr.sortingOrder = sortingOrder;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        return mesh;
    }

    // Quad à plat (plan XZ), côté "size", tourné de angleDeg autour de la verticale.
    private static void SetQuad(Vector3[] verts, Color[] colors, int q, Vector3 center, float size, float angleDeg, Color color)
    {
        float h = size * 0.5f;
        float a = angleDeg * Mathf.Deg2Rad;
        float cs = Mathf.Cos(a) * h, sn = Mathf.Sin(a) * h;
        Vector3 right = new Vector3(cs, 0f, sn), fwd = new Vector3(-sn, 0f, cs);
        int v = q * 4;
        verts[v] = center - right - fwd;
        verts[v + 1] = center - right + fwd;
        verts[v + 2] = center + right + fwd;
        verts[v + 3] = center + right - fwd;
        colors[v] = colors[v + 1] = colors[v + 2] = colors[v + 3] = color;
    }

    private static void ClearQuads(Vector3[] verts, Color[] colors, int from, int to)
    {
        for (int q = from; q < to; q++)
        {
            int v = q * 4;
            if (verts[v] == Vector3.zero && verts[v + 2] == Vector3.zero) break;   // déjà vidé lors d'une image précédente
            verts[v] = verts[v + 1] = verts[v + 2] = verts[v + 3] = Vector3.zero;
            colors[v] = colors[v + 1] = colors[v + 2] = colors[v + 3] = Color.clear;
        }
    }

    private static void Push(Mesh mesh, Vector3[] verts, Color[] colors)
    {
        mesh.vertices = verts;
        mesh.colors = colors;
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(200f, 10f, 200f));   // marques sur tout l'écran : jamais coupées
    }

    // ------------------------------------------------------------------------------------------------------------
    // Étoiles de Surcharge
    // ------------------------------------------------------------------------------------------------------------

    private void UpdateStars(float dt, float time)
    {
        for (int i = 0; i < MaxStars; i++)
        {
            if (_starAge[i] >= StarLife) continue;
            _starAge[i] += dt;
            float t = _starAge[i] / StarLife;
            if (t >= 1f) { _stars[i].enabled = _starGlows[i].enabled = false; continue; }

            float grow = FXSprites.EaseOutBack(Mathf.Clamp01(t / 0.35f));
            float alpha = 1f - FXSprites.Smooth((t - 0.35f) / 0.65f);
            float size = _starSize[i];
            FXSprites.SetFlat(_stars[i], 2.4f * size * grow, time * 200f + i * 23f);
            _stars[i].color = FXSprites.A(Color.Lerp(WhiteHot, Bolt, t * 0.8f), alpha);
            FXSprites.SetFlat(_starGlows[i], 3.6f * size * grow, 0f);
            _starGlows[i].color = FXSprites.A(Gold, 0.7f * alpha);
        }
    }

    // ------------------------------------------------------------------------------------------------------------
    // Orbe 3D : octaèdre allongé (4 côtés, pointes haute et basse), normales plates par facette
    // ------------------------------------------------------------------------------------------------------------

    private void OnDestroy()
    {
        if (_glowMesh != null) Destroy(_glowMesh);
        foreach (Material material in _stoneMaterials)
            if (material != null) Destroy(material);
        if (_shardMesh != null) Destroy(_shardMesh);
    }
}
