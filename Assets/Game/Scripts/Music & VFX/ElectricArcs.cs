using UnityEngine;

// AJOUTÉ (2026-11-28, retour utilisateur : « il faut vraiment voir que c'est de la foudre ») - arcs électriques persistants :
// lignes brisées qui se redessinent toutes les 50 ms, un halo jaune large sous un cœur blanc fin. Lignes créées une fois
// et réutilisées (jamais de new à chaque éclair).
public class ElectricArcs : MonoBehaviour
{
    private const int Points = 11;
    private const float Refresh = 0.05f;
    private static readonly Color Glow = new Color(1f, 0.82f, 0.22f);
    private static readonly Color Core = new Color(1f, 0.99f, 0.88f);
    private static Material _material;

    private LineRenderer[] _glow, _core;
    private Vector3[] _from, _to;
    private float[] _jitter, _width, _alpha;
    private readonly Vector3[] _buffer = new Vector3[Points];
    private float _next;

    public void Setup(int count)
    {
        if (_material == null) _material = new Material(Shader.Find("Sprites/Default"));
        _glow = new LineRenderer[count];
        _core = new LineRenderer[count];
        _from = new Vector3[count];
        _to = new Vector3[count];
        _jitter = new float[count];
        _width = new float[count];
        _alpha = new float[count];
        for (int i = 0; i < count; i++)
        {
            _glow[i] = MakeLine("ArcGlow" + i, 13);
            _core[i] = MakeLine("ArcCore" + i, 14);
        }
    }

    private LineRenderer MakeLine(string name, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.sharedMaterial = _material;
        line.positionCount = Points;
        line.numCapVertices = 2;
        line.sortingOrder = order;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.enabled = false;
        return line;
    }

    public void SetArc(int i, Vector3 from, Vector3 to, float jitter, float width, float alpha = 1f)
    {
        bool wasHidden = !_glow[i].enabled;
        _from[i] = from;
        _to[i] = to;
        _jitter[i] = jitter;
        _width[i] = width;
        _alpha[i] = alpha;
        _glow[i].enabled = _core[i].enabled = true;
        if (wasHidden) Draw(i);
    }

    public void Hide(int i) => _glow[i].enabled = _core[i].enabled = false;

    private void LateUpdate()
    {
        if (_glow == null || Time.time < _next) return;
        _next = Time.time + Refresh;
        for (int i = 0; i < _glow.Length; i++)
            if (_glow[i].enabled) Draw(i);
    }

    private void Draw(int i)
    {
        Vector3 a = _from[i], b = _to[i];
        Vector3 side = Vector3.Cross((b - a).normalized, Vector3.up);
        if (side.sqrMagnitude < 0.01f) side = Vector3.right;
        side.Normalize();
        for (int k = 0; k < Points; k++)
        {
            float t = k / (float)(Points - 1);
            float envelope = Mathf.Sin(Mathf.PI * t);                      // extrémités accrochées
            float offset = (Random.value - 0.5f) * 2f * _jitter[i] * envelope;
            float lift = (Random.value - 0.5f) * _jitter[i] * 0.6f * envelope;
            _buffer[k] = Vector3.Lerp(a, b, t) + side * offset + Vector3.up * lift;
        }
        float flicker = Random.Range(0.7f, 1f);
        Apply(_glow[i], _width[i] * 3.2f, Glow, 0.45f * flicker * _alpha[i]);
        Apply(_core[i], _width[i], Core, flicker * _alpha[i]);
    }

    private void Apply(LineRenderer line, float width, Color color, float alpha)
    {
        line.SetPositions(_buffer);
        line.widthMultiplier = width;
        color.a = alpha;
        line.startColor = color;
        line.endColor = color;
    }
}
