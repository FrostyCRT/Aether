using UnityEngine;

// AJOUTÉ (2026-10-27, refonte de la fusion Aura + Orbitaux en Couronne Prismatique, voir WeaponFusionManaVortex) -
// visuel permanent de la couronne, piloté chaque image par l'arme (Render).
// REFAIT (2026-12-08, d'après l'illustration de la carte Mana+Orbites.png, demande de l'utilisateur) :
//  1. Anneau : un épais anneau de mana jade torsadé au sol (shader Aether/ManaCrown : trois brins qui s'enroulent,
//     traînées claires, poussière gris-violet mouchetée, étincelles). Il remplace le polygone de rayons : sa largeur est
//     EXACTEMENT la zone de contact du contour (BandHalfWidth), le contact est donc calculé sur ce cercle.
//  2. Cristaux : émeraudes taillées 3D (prisme hexagonal à pointes, normales plates) posées dans l'anneau, qui
//     tournent sur elles-mêmes et flottent, avec un halo au sol.
//  3. Champ : voile intérieur léger dont l'intensité suit la DENSITÉ (resserrer la couronne la fait briller plus).
//  4. Charge puis Réfraction : les cristaux grossissent et blanchissent, l'anneau s'éclaircit, puis chaque cristal
//     projette un faisceau jade vers l'extérieur, avec un éclat de cristal à sa pointe.
// Racine jamais enfant du joueur : posée chaque image au SOL (hauteur absolue), rotation monde nulle.
public class PrismaticCrownVisual : MonoBehaviour
{
    public static readonly Color Prism = new Color(0.42f, 0.82f, 0.60f);      // jade de l'illustration
    public static readonly Color WhiteHot = new Color(0.88f, 0.98f, 0.90f);
    private static readonly Color EmeraldA = new Color(0.16f, 0.74f, 0.46f);
    // MODIFIÉ (2026-12-09, retour : « j'aime bien la couleur bleu ciel pour cette fusion qu'il y avait avant ») - 2e nuance des
    // facettes = aigue-marine bleu ciel : les cristaux sont émeraude ET bleu ciel ; lasers et étincelles bleu ciel.
    private static readonly Color EmeraldB = new Color(0.50f, 0.86f, 0.98f);
    public static readonly Color Sky = new Color(0.56f, 0.86f, 1f);
    private static readonly int ColorAId = Shader.PropertyToID("_ColorA");
    private static readonly int ColorBId = Shader.PropertyToID("_ColorB");
    private static readonly int GlowId = Shader.PropertyToID("_Glow");

    // Demi-épaisseur de l'anneau au sol, en mètres : c'est aussi la distance de contact du contour (WeaponFusionManaVortex).
    public const float BandHalfWidth = 0.85f;
    private const float GroundMargin = 2.2f;      // poussière au-delà de l'anneau
    private const float CrystalY = 0.75f;
    private const float LaserY = 0.3f;

    private int _max;
    private Transform[] _crystals;
    private Material _crystalMat;
    private SpriteRenderer[] _crystalGlows;
    private LineRenderer[] _laserGlow, _laserCore;
    private SpriteRenderer[] _laserTips, _laserTipGlows;
    private Transform _ground;
    private Material _groundMat;
    private float _flash;
    private float _aim;           // 0 = au repos (couché dans le courant), 1 = pointé vers l'extérieur pour tirer
    private const float CrystalTip = 1.25f;   // pointe du cristal (y local du maillage)

    private static Material _beamMat;
    private static Mesh _crystalMesh;
    private static readonly int ScaleId = Shader.PropertyToID("_Scale");
    private static readonly int RadiusId = Shader.PropertyToID("_Radius");
    private static readonly int BandId = Shader.PropertyToID("_Band");
    private static readonly int AngleId = Shader.PropertyToID("_Angle");
    private static readonly int DensityId = Shader.PropertyToID("_Density");
    private static readonly int ChargeId = Shader.PropertyToID("_Charge");

    public void Build(int maxCrystals)
    {
        _max = Mathf.Max(3, maxCrystals);

        _crystals = new Transform[_max];
        _crystalGlows = new SpriteRenderer[_max];
        _laserGlow = new LineRenderer[_max];
        _laserCore = new LineRenderer[_max];
        _laserTips = new SpriteRenderer[_max];
        _laserTipGlows = new SpriteRenderer[_max];

        _crystalMat = MakeCrystalMaterial();
        BuildGround();

        for (int i = 0; i < _max; i++)
        {
            _crystalGlows[i] = FXSprites.MakeRenderer(transform, "CrystalGlow" + i, FXSprites.Glow(), 10, 0.06f);

            GameObject crystal = new GameObject("Crystal" + i);
            crystal.transform.SetParent(transform, false);
            crystal.AddComponent<MeshFilter>().sharedMesh = CrystalMesh();
            MeshRenderer mr = crystal.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _crystalMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            _crystals[i] = crystal.transform;

            _laserGlow[i] = MakeBeam("LaserGlow" + i, 13);
            _laserCore[i] = MakeBeam("LaserCore" + i, 14);
            _laserTipGlows[i] = FXSprites.MakeRenderer(transform, "LaserTipGlow" + i, FXSprites.Glow(), 15, LaserY);
            _laserTips[i] = FXSprites.MakeRenderer(transform, "LaserTip" + i, FXSprites.CrystalShard(), 16, LaserY + 0.01f);
        }
    }

    // Petit sursaut de lumière au déclenchement de la Réfraction (s'éteint en ~0,3 s).
    public void FlashRefraction() => _flash = 1f;

    public void Render(Vector3 center, float radius, float angleDeg, int count, float density01, float charge01, float laserLength, float laserAlpha)
    {
        if (_crystals == null) return;
        count = Mathf.Clamp(count, 3, _max);
        transform.position = new Vector3(center.x, 0f, center.z);
        transform.rotation = Quaternion.identity;

        float time = Time.time;
        _flash = Mathf.Max(0f, _flash - Time.deltaTime / 0.3f);
        float step = 360f / count;
        float chargeEase = charge01 * charge01;

        // AJOUTÉ (2026-12-09, retour : « quand ils font leur laser, ils sont pas du bon sens [...] une animation où ils tournent
        // vers l'extérieur, s'illuminent et jaillissent les lasers ») - pendant la charge les cristaux pivotent vers l'extérieur
        // (petit dépassement, comme un viseur qui se cale), restent pointés pendant les faisceaux, puis reviennent au repos.
        bool firing = laserAlpha > 0f && laserLength > 0.05f;
        float aimTarget = firing ? laserAlpha : Mathf.Clamp01(charge01 / 0.65f);
        _aim = Mathf.MoveTowards(_aim, aimTarget, Time.deltaTime * (aimTarget > _aim ? 4.5f : 2.2f));
        float aimEase = FXSprites.EaseOutBack(_aim, 1.2f);

        // Teinte des cristaux : émeraude -> blanc pendant la charge, avec un scintillement qui accélère.
        float flicker = charge01 > 0f ? 0.5f + 0.5f * Mathf.Sin(time * Mathf.Lerp(8f, 40f, charge01)) : 0.5f;
        float white = Mathf.Clamp01(Mathf.Max(chargeEase * (0.6f + 0.4f * flicker), _aim * 0.7f) + _flash);   // reste illuminé pendant le tir
        _crystalMat.SetColor(ColorAId, Color.Lerp(EmeraldA, WhiteHot, white));
        _crystalMat.SetColor(ColorBId, Color.Lerp(EmeraldB, WhiteHot, white));
        _crystalMat.SetFloat(GlowId, 1.05f + 0.6f * white);

        for (int i = 0; i < _max; i++)
        {
            bool on = i < count;
            _crystals[i].gameObject.SetActive(on);
            _crystalGlows[i].enabled = on;
            bool laserOn = on && laserAlpha > 0f && laserLength > 0.05f;
            _laserGlow[i].enabled = laserOn;
            _laserCore[i].enabled = laserOn;
            _laserTips[i].enabled = laserOn;
            _laserTipGlows[i].enabled = laserOn;
            if (!on) continue;

            float a = (angleDeg + step * i) * Mathf.Deg2Rad;
            Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Vector3 local = dir * radius;

            // Cristal : flotte, tourne sur lui-même, penché comme une gemme posée dans le courant, grossit à la charge.
            float bob = 0.08f * Mathf.Sin(time * 2.4f + i * 1.3f);
            float scale = 1.25f * (1f + 0.45f * chargeEase + 0.25f * _flash);
            Transform cr = _crystals[i];
            cr.localPosition = local + Vector3.up * (CrystalY + bob);
            // couché dans le sens du courant (tangente, sens de rotation), pointe relevée de 30° : vu du dessus on lit une
            // gemme allongée comme sur l'illustration, et non sa seule pointe ; il tourne sur son propre axe.
            Vector3 tangent = new Vector3(-dir.z, 0f, dir.x);
            Vector3 axisRest = (tangent * 0.866f + Vector3.up * 0.5f).normalized;
            Vector3 axisOut = (dir * 0.985f + Vector3.up * 0.17f).normalized;     // pointé vers l'extérieur, à peine relevé
            Vector3 axis = Vector3.SlerpUnclamped(axisRest, axisOut, aimEase).normalized;
            cr.localRotation = Quaternion.FromToRotation(Vector3.up, axis) * Quaternion.Euler(0f, time * Mathf.Lerp(70f, 220f, _aim) + i * 37f, 0f);
            cr.localScale = Vector3.one * scale;

            SpriteRenderer glow = _crystalGlows[i];
            glow.transform.localPosition = local + Vector3.up * 0.06f;
            FXSprites.SetFlat(glow, 2.4f * (1f + 0.8f * chargeEase + 0.6f * _flash), 0f);
            glow.color = FXSprites.A(Color.Lerp(Color.Lerp(Prism, Sky, 0.35f), WhiteHot, Mathf.Max(chargeEase, _aim * 0.6f)), 0.30f + 0.35f * Mathf.Max(chargeEase, _aim) + 0.2f * _flash);

            if (!laserOn) continue;

            // Faisceau de Réfraction, du cristal vers l'extérieur.
            float laserFlicker = 1f + 0.15f * Mathf.Sin(time * 31f + i * 1.7f);
            // le faisceau jaillit de la POINTE du cristal, dans l'axe où il pointe
            Vector3 l0 = cr.localPosition + axis * (CrystalTip * scale * 0.95f);
            Vector3 l1 = l0 + dir * laserLength;
            SetBeam(_laserGlow[i], l0, l1, 1.15f * laserFlicker, FXSprites.A(Color.Lerp(Prism, Sky, 0.7f), 0.6f * laserAlpha));
            SetBeam(_laserCore[i], l0, l1, 0.28f * laserFlicker, FXSprites.A(WhiteHot, laserAlpha));

            Vector3 tip = l1 + Vector3.up * 0.01f;
            _laserTips[i].transform.localPosition = tip;
            FXSprites.SetFlat(_laserTips[i], 1.3f * laserFlicker, time * 260f + i * 40f);
            _laserTips[i].color = FXSprites.A(Color.Lerp(Sky, WhiteHot, 0.5f), laserAlpha);
            _laserTipGlows[i].transform.localPosition = tip - Vector3.up * 0.01f;
            FXSprites.SetFlat(_laserTipGlows[i], 2.4f, 0f);
            _laserTipGlows[i].color = FXSprites.A(Sky, 0.5f * laserAlpha);
        }

        UpdateGround(radius, angleDeg, density01, Mathf.Clamp01(chargeEase + _flash * 0.6f));
    }

    // ------------------------------------------------------------------------------------------------------------
    // Anneau au sol (shader Aether/ManaCrown)
    // ------------------------------------------------------------------------------------------------------------

    private void BuildGround()
    {
        var go = new GameObject("CrownRing", typeof(MeshFilter), typeof(MeshRenderer));
        _ground = go.transform;
        _ground.SetParent(transform, false);
        _ground.localPosition = new Vector3(0f, 0.04f, 0f);
        go.GetComponent<MeshFilter>().sharedMesh = ManaWaveVFX.FlatQuad();
        var mr = go.GetComponent<MeshRenderer>();
        _groundMat = new Material(Shader.Find("Aether/ManaCrown"));
        _groundMat.SetFloat(BandId, BandHalfWidth);
        mr.sharedMaterial = _groundMat;
        mr.sortingOrder = -24;   // sous les gemmes d'XP, comme l'Aura
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
    }

    private void UpdateGround(float radius, float angleDeg, float density01, float charge)
    {
        float diameter = (radius + BandHalfWidth + GroundMargin) * 2f;
        _ground.localScale = new Vector3(diameter, 1f, diameter);
        _groundMat.SetFloat(ScaleId, diameter);
        _groundMat.SetFloat(RadiusId, radius);
        _groundMat.SetFloat(AngleId, angleDeg * Mathf.Deg2Rad);
        _groundMat.SetFloat(DensityId, density01);
        _groundMat.SetFloat(ChargeId, charge);
    }

    // ------------------------------------------------------------------------------------------------------------
    // Faisceaux (LineRenderer + texture au profil doux dans l'épaisseur)
    // ------------------------------------------------------------------------------------------------------------

    private LineRenderer MakeBeam(string objName, int sortingOrder)
    {
        GameObject g = new GameObject(objName);
        g.transform.SetParent(transform, false);
        LineRenderer lr = g.AddComponent<LineRenderer>();
        lr.useWorldSpace = false;
        lr.positionCount = 2;
        lr.sharedMaterial = BeamMaterial();
        lr.textureMode = LineTextureMode.Stretch;
        lr.numCapVertices = 2;
        lr.sortingOrder = sortingOrder;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.enabled = false;
        return lr;
    }

    private static void SetBeam(LineRenderer lr, Vector3 a, Vector3 b, float width, Color color)
    {
        lr.SetPosition(0, a);
        lr.SetPosition(1, b);
        lr.widthMultiplier = width;
        lr.startColor = color;
        lr.endColor = color;
    }

    private static Material BeamMaterial()
    {
        if (_beamMat != null) return _beamMat;
        const int h = 64;
        Texture2D tex = new Texture2D(4, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        for (int y = 0; y < h; y++)
        {
            float v = (y + 0.5f) / h * 2f - 1f;              // -1 .. 1 dans l'épaisseur
            float alpha = Mathf.Exp(-v * v * 5f);             // profil gaussien : bords doux
            float core = Mathf.Exp(-v * v * 40f);             // filet plus clair au centre
            Color col = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha + core * 0.3f));
            for (int x = 0; x < 4; x++) tex.SetPixel(x, y, col);
        }
        tex.Apply();
        _beamMat = new Material(Shader.Find("Sprites/Default")) { mainTexture = tex };
        return _beamMat;
    }

    // ------------------------------------------------------------------------------------------------------------
    // Cristal 3D : émeraude taillée comme celles de l'illustration - prisme hexagonal court (une face sur deux plus
    // étroite : taille irrégulière qui accroche la lumière), pointe haute longue, pointe basse courte, normales plates.
    // ------------------------------------------------------------------------------------------------------------

    private static Mesh CrystalMesh()
    {
        if (_crystalMesh != null) return _crystalMesh;
        const int sides = 6;
        const float top = 1.25f, shoulderTop = 0.35f, shoulderBottom = -0.20f, bottom = -0.70f;
        Vector3 up = new Vector3(0.03f, top, 0f), down = new Vector3(0f, bottom, 0.02f);
        Vector3[] hi = new Vector3[sides], lo = new Vector3[sides];
        for (int i = 0; i < sides; i++)
        {
            float a = i * Mathf.PI * 2f / sides + (i % 2 == 0 ? 0.08f : -0.08f);
            float r = i % 2 == 0 ? 0.46f : 0.38f;
            hi[i] = new Vector3(Mathf.Cos(a) * r, shoulderTop, Mathf.Sin(a) * r);
            lo[i] = new Vector3(Mathf.Cos(a) * r * 0.92f, shoulderBottom, Mathf.Sin(a) * r * 0.92f);
        }

        // Shader Aether/PaintedCrystal : RVB des sommets = barycentriques (arêtes blanches), alpha = identité de facette.
        // Les flancs sont des quadrilatères en 2 triangles : leur diagonale est masquée (canal +1, voir AddTri).
        var verts = new System.Collections.Generic.List<Vector3>();
        var colors = new System.Collections.Generic.List<Color>();
        var tris = new System.Collections.Generic.List<int>();
        for (int i = 0; i < sides; i++)
        {
            int j = (i + 1) % sides;
            float f = (i * 0.37f) % 1f;
            AddTri(verts, colors, tris, up, hi[j], hi[i], f, -1);                    // pointe haute
            AddTri(verts, colors, tris, hi[i], hi[j], lo[j], (f + 0.5f) % 1f, 1);    // flanc (diagonale hi[i]-lo[j])
            AddTri(verts, colors, tris, hi[i], lo[j], lo[i], (f + 0.5f) % 1f, 2);
            AddTri(verts, colors, tris, down, lo[i], lo[j], (f + 0.25f) % 1f, -1);   // pointe basse
        }
        Mesh m = new Mesh { name = "PrismCrystal" };
        m.SetVertices(verts);
        m.SetColors(colors);
        m.SetTriangles(tris, 0);
        m.RecalculateNormals();   // sommets non partagés : une normale par facette
        m.RecalculateBounds();
        _crystalMesh = m;
        return m;
    }

    // hiddenEdge = indice (0..2) du sommet OPPOSÉ à l'arête à ne pas tracer (diagonale d'un quadrilatère), -1 = aucune.
    // Le triangle est retourné si besoin pour que sa normale pointe vers l'extérieur (le shader coupe les faces arrière).
    private static void AddTri(System.Collections.Generic.List<Vector3> verts, System.Collections.Generic.List<Color> colors,
                               System.Collections.Generic.List<int> tris, Vector3 a, Vector3 b, Vector3 c, float facet, int hiddenEdge)
    {
        Vector3 n = Vector3.Cross(b - a, c - a);
        Vector3 centroid = (a + b + c) / 3f;
        bool flip = Vector3.Dot(n, centroid) < 0f;   // forme convexe autour de l'origine : la normale doit s'en éloigner
        Color[] bary = { new Color(1f, 0f, 0f, facet), new Color(0f, 1f, 0f, facet), new Color(0f, 0f, 1f, facet) };
        if (hiddenEdge >= 0)
            for (int k = 0; k < 3; k++) bary[k][hiddenEdge] += 1f;
        int s = verts.Count;
        verts.Add(a); verts.Add(b); verts.Add(c);
        colors.Add(bary[0]); colors.Add(bary[1]); colors.Add(bary[2]);
        if (flip) { tris.Add(s); tris.Add(s + 2); tris.Add(s + 1); }
        else { tris.Add(s); tris.Add(s + 1); tris.Add(s + 2); }
    }

    // MODIFIÉ (2026-12-08) - cristal « peint » (shader de l'Orbe rebondissant) en émeraude : facettes nettes à 2 nuances,
    // arêtes blanches fines, reflet du ciel, liseré clair : les émeraudes taillées de l'illustration.
    private static Material MakeCrystalMaterial()
    {
        var m = new Material(Shader.Find("Aether/PaintedCrystal"));
        m.SetColor(ColorAId, EmeraldA);
        m.SetColor(ColorBId, EmeraldB);
        m.SetColor("_DeepColor", new Color(0.02f, 0.26f, 0.18f));
        m.SetColor("_SkyColor", new Color(0.82f, 0.95f, 1f));
        m.SetColor("_RimColor", new Color(0.78f, 0.94f, 1f));
        m.SetFloat("_EdgePixels", 0.9f);
        m.SetFloat("_EdgeOpacity", 0.6f);
        m.SetFloat("_Iridescence", 0.12f);
        m.SetFloat("_Alpha", 0.92f);
        m.SetFloat("_Natural", 0.35f);
        m.SetFloat("_ZWrite", 1f);
        m.SetFloat(GlowId, 1.05f);
        return m;
    }

    private void OnDestroy()
    {
        if (_crystalMat != null) Destroy(_crystalMat);
        if (_groundMat != null) Destroy(_groundMat);
    }
}
