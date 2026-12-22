using UnityEngine;

// AJOUTÉ (2026-11-28) - onde de mana au sol (shader Aether/ManaWave) pour la Nova et l'Ultime, à la place des cylindres.
// Le front suit la même progression linéaire que les dégâts (SetFront est appelé par CrystalSystem), puis l'onde reste un
// instant au rayon maximal et s'efface. Mesh et matériau partagés, une valeur par bloc de propriétés ; l'objet est
// réutilisé (pas de new à chaque Nova : elle part à chaque tir absorbé).
public class ManaWaveVFX : MonoBehaviour
{
    private static readonly int FrontId = Shader.PropertyToID("_Front");
    private static readonly int FadeId = Shader.PropertyToID("_Fade");
    private static readonly int SigilId = Shader.PropertyToID("_Sigil");
    private static readonly int StrongId = Shader.PropertyToID("_Strong");
    private static readonly int ScaleId = Shader.PropertyToID("_Scale");

    private static Mesh _quad;
    private static Material _material;
    private static readonly System.Collections.Generic.Stack<ManaWaveVFX> Free = new System.Collections.Generic.Stack<ManaWaveVFX>();

    private MeshRenderer _renderer;
    private MaterialPropertyBlock _block;
    private float _front, _fadeTime, _fadeElapsed = -1f;
    private bool _strong;
    private float _diameter;
    private float _width = 1f;
    private float _gain = 1f, _sigil = 1f;
    private static readonly int WidthId = Shader.PropertyToID("_Width");

    // Quad à plat (XZ), côté 1, centré : partagé par les effets au sol.
    public static Mesh FlatQuad()
    {
        if (_quad != null) return _quad;
        _quad = new Mesh { name = "AetherFlatQuad" };
        _quad.vertices = new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f) };
        _quad.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
        _quad.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        _quad.RecalculateBounds();
        return _quad;
    }

    // gain : opacité globale ; sigil : force du sceau de runes central (Nova allégée depuis le 2026-12-21, voir CrystalSystem)
    public static ManaWaveVFX Spawn(Vector3 position, float radius, bool strong = false, float width = 1f, float gain = 1f, float sigil = 1f)
    {
        ManaWaveVFX vfx = null;
        while (Free.Count > 0 && vfx == null) vfx = Free.Pop();   // les entrées détruites avec la scène sont ignorées
        if (vfx == null)
        {
            if (_material == null) _material = new Material(Shader.Find("Aether/ManaWave"));
            var go = new GameObject("ManaWaveVFX", typeof(MeshFilter), typeof(MeshRenderer));
            go.GetComponent<MeshFilter>().sharedMesh = FlatQuad();
            vfx = go.AddComponent<ManaWaveVFX>();
            vfx._renderer = go.GetComponent<MeshRenderer>();
            vfx._renderer.sharedMaterial = _material;
            vfx._renderer.sortingOrder = -5;   // sous les gemmes d'XP
            vfx._renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            vfx._block = new MaterialPropertyBlock();
        }
        vfx.gameObject.SetActive(true);
        // marge : le front ondule légèrement au-delà du rayon
        vfx._diameter = radius * 2.1f;
        vfx.transform.SetPositionAndRotation(position, Quaternion.identity);
        vfx.transform.localScale = new Vector3(vfx._diameter, 1f, vfx._diameter);
        vfx._strong = strong;
        vfx._width = width;
        vfx._gain = gain;
        vfx._sigil = sigil;
        vfx._front = 0f;
        vfx._fadeElapsed = -1f;
        vfx.Apply(1f);
        return vfx;
    }

    // progression 0..1 du front (1 = rayon maximal)
    public void SetFront(float progress)
    {
        _front = Mathf.Clamp01(progress);
        Apply(1f);
    }

    public void Release(float fadeTime)
    {
        _fadeTime = Mathf.Max(0.05f, fadeTime);
        _fadeElapsed = 0f;
    }

    private void Apply(float fade)
    {
        _renderer.GetPropertyBlock(_block);
        _block.SetFloat(FrontId, _front / 1.05f);
        _block.SetFloat(FadeId, fade * _gain);
        _block.SetFloat(SigilId, _sigil);
        _block.SetFloat(StrongId, _strong ? 1f : 0f);
        _block.SetFloat(ScaleId, _diameter);
        _block.SetFloat(WidthId, _width);
        _renderer.SetPropertyBlock(_block);
    }

    private void Update()
    {
        if (_fadeElapsed < 0f) return;
        _fadeElapsed += Time.unscaledDeltaTime;
        float k = _fadeElapsed / _fadeTime;
        if (k >= 1f)
        {
            _fadeElapsed = -1f;
            gameObject.SetActive(false);
            Free.Push(this);
            return;
        }
        Apply((1f - k) * (1f - k));
    }
}
