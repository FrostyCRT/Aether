using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// AJOUTÉ (2026-12-26, retour utilisateur sur l'achat en maintien : « on ne trouve pas ça très poignant, pas comme une récompense,
// pas satisfaisant ») - la récompense se joue maintenant SUR CE QU'ON ACHÈTE, pas seulement sur le bouton :
//   1. une traînée de lumière part du bouton d'achat et file en courbe vers la compétence (ou la carte) achetée ;
//   2. à l'arrivée : éclair doux, gerbe de rayons qui tourne lentement en s'effaçant, étincelles qui jaillissent ;
//      le rappel `onImpact` est appelé à cet instant (le médaillon « s'allume » au moment où la lumière le touche).
// Version « grand » (dernier palier, compétence maîtrisée) : rayons dorés plus grands et plus longs, plus d'étincelles.
// Pas d'anneau (réservés aux attaques ennemies) ; tout est additif (éclaire au lieu de griser), en temps réel (menus).
public class PurchaseRewardFX : MonoBehaviour
{
    private const float TravelSeconds = 0.40f;
    private const int TrailCount = 16;
    private const int SparkCount = 30;

    private struct Spark { public Image img; public Vector2 pos, vel; public float age, life, size; public bool alive; }

    private RectTransform _root;
    private Image _head, _headGlow, _flash, _core, _rays, _rays2;
    private readonly List<Image> _trail = new List<Image>();
    private readonly Vector3[] _history = new Vector3[TrailCount];
    private Spark[] _sparks;
    private Vector3 _from, _to, _ctrl;
    private float _t;                  // temps depuis le départ
    private float _impactAt = -1f;     // temps de l'impact (-1 = pas encore)
    private float _targetSize;
    private Color _color;
    private bool _big;
    private Action _onImpact;

    private static Sprite _dotSprite, _raySprite;
    private static Material _additive;

    // from / to : rectangles (n'importe quel canvas en mode Overlay). color : teinte de la branche (or si big).
    public static void Play(RectTransform from, RectTransform to, Color color, bool big, Action onImpact)
    {
        if (to == null) { onImpact?.Invoke(); return; }
        Canvas canvas = to.GetComponentInParent<Canvas>();
        if (canvas == null) { onImpact?.Invoke(); return; }
        canvas = canvas.rootCanvas;

        var go = new GameObject("PurchaseRewardFX", typeof(RectTransform), typeof(Canvas));
        go.transform.SetParent(canvas.transform, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        Canvas c = go.GetComponent<Canvas>();
        c.overrideSorting = true;
        c.sortingOrder = 400;              // au-dessus de la fiche de détail et des cartes
        var fx = go.AddComponent<PurchaseRewardFX>();
        fx.Init(from, to, color, big, onImpact);
    }

    private void Init(RectTransform from, RectTransform to, Color color, bool big, Action onImpact)
    {
        _root = (RectTransform)transform;
        _color = color; _big = big; _onImpact = onImpact;
        EnsureAssets();

        _to = Center(to);
        _from = from != null ? Center(from) : _to;
        Vector2 sz = to.rect.size;
        _targetSize = Mathf.Clamp(Mathf.Max(sz.x * Mathf.Abs(to.lossyScale.x), sz.y * Mathf.Abs(to.lossyScale.y)) / Mathf.Max(0.0001f, _root.lossyScale.x), 60f, 240f);   // grand portrait : rayons plafonnés

        // courbe : point de contrôle soulevé au-dessus du milieu (la lumière « saute » vers la compétence)
        Vector3 mid = (_from + _to) * 0.5f;
        float dist = Vector3.Distance(_from, _to);
        _ctrl = mid + Vector3.up * dist * 0.35f;

        Color warm = Color.Lerp(color, new Color(1f, 0.93f, 0.7f), 0.45f);
        _rays2 = NewImage("Rays2", _raySprite, warm);
        _rays = NewImage("Rays", _raySprite, warm, true);   // mélange normal : lisible aussi sur le ciel clair
        _flash = NewImage("Flash", _dotSprite, warm);
        for (int i = 0; i < TrailCount; i++) _trail.Add(NewImage("Trail", _dotSprite, warm, true));
        _headGlow = NewImage("HeadGlow", _dotSprite, warm);
        // cœur en mélange normal (pas additif) : reste visible même sur le ciel clair et le parchemin
        _head = NewImage("Head", _dotSprite, new Color(1f, 0.9f, 0.55f), true);
        _core = NewImage("Core", _dotSprite, new Color(1f, 0.98f, 0.9f), true);
        _sparks = new Spark[SparkCount];
        for (int i = 0; i < SparkCount; i++) { _sparks[i].img = NewImage("Spark", _dotSprite, warm); }

        for (int i = 0; i < TrailCount; i++) _history[i] = _from;
        bool noTravel = from == null || Vector3.Distance(_from, _to) < 1f;
        if (noTravel) { _t = TravelSeconds; Impact(); }
    }

    private static Vector3 Center(RectTransform r)
    {
        return r.TransformPoint(r.rect.center);
    }

    private Image NewImage(string name, Sprite sprite, Color color, bool opaqueBlend = false)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(_root, false);
        Image im = go.GetComponent<Image>();
        im.sprite = sprite;
        im.raycastTarget = false;
        if (_additive != null && !opaqueBlend) im.material = _additive;
        im.color = new Color(color.r, color.g, color.b, 0f);
        im.enabled = false;
        RectTransform rt = im.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        return im;
    }

    private void Impact()
    {
        if (_impactAt >= 0f) return;
        _impactAt = _t;
        Vector2 local = _root.InverseTransformPoint(_to);
        int n = _big ? SparkCount : 20;
        for (int i = 0; i < n; i++)
        {
            float ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            float spd = UnityEngine.Random.Range(160f, _big ? 520f : 400f);
            Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
            _sparks[i].pos = local + dir * _targetSize * 0.25f;
            _sparks[i].vel = dir * spd;
            _sparks[i].age = 0f;
            _sparks[i].life = UnityEngine.Random.Range(0.45f, _big ? 1.1f : 0.85f);
            _sparks[i].size = UnityEngine.Random.Range(10f, _big ? 26f : 20f);
            _sparks[i].alive = true;
            _sparks[i].img.enabled = true;
        }
        try { _onImpact?.Invoke(); } catch (Exception e) { Debug.LogException(e); }
        _onImpact = null;
        PadRumble.Pulse(_big ? 0.55f : 0.35f, _big ? 0.75f : 0.5f, _big ? 0.28f : 0.18f);
    }

    private void Update()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        _t += dt;

        // --- trajet -----------------------------------------------------------------------------------------------
        if (_impactAt < 0f)
        {
            float u = Mathf.Clamp01(_t / TravelSeconds);
            float e = u * u * (1.6f - 0.6f * u);             // accélère jusqu'à la compétence : l'impact frappe
            Vector3 p = Bezier(e);
            // traînée continue : posée le long de la courbe, juste derrière la tête (indépendante des images par seconde)
            for (int i = 0; i < TrailCount; i++) _history[i] = Bezier(Mathf.Max(0f, e - (i + 1) * 0.022f));
            float appear = Mathf.Clamp01(_t / 0.06f);
            SetDot(_headGlow, p, 150f, appear);
            SetDot(_head, p, 58f, appear);
            SetDot(_core, p, 30f, appear);
            for (int i = 0; i < TrailCount; i++)
            {
                float k = 1f - (i + 1f) / (TrailCount + 1f);
                SetDot(_trail[i], _history[i], 46f * (0.25f + 0.75f * k), 0.85f * k * appear);
            }
            if (u >= 1f) Impact();
        }
        else
        {
            // la traînée se résorbe vers le point d'arrivée
            float since = _t - _impactAt;
            float fade = Mathf.Clamp01(1f - since / 0.15f);
            SetDot(_headGlow, _to, 150f * (1f + since * 4f), fade);
            SetDot(_head, _to, 58f * (1f + since * 3f), fade);
            float cu = Mathf.Clamp01(since / 0.22f);
            SetDot(_core, _to, Mathf.Lerp(30f, _targetSize * 0.9f, Mathf.Sqrt(cu)), 1f - cu);   // éclat blanc net
            for (int i = 0; i < TrailCount; i++)
            {
                _history[i] = Vector3.Lerp(_history[i], _to, 1f - Mathf.Exp(-30f * dt));
                float k = 1f - (i + 1f) / (TrailCount + 1f);
                SetDot(_trail[i], _history[i], 46f * (0.25f + 0.75f * k), 0.85f * k * fade);
            }

            // --- impact : éclair, rayons, étincelles ------------------------------------------------------------
            float raysLife = _big ? 1.5f : 1.15f;
            float fu = Mathf.Clamp01(since / 0.32f);
            SetDot(_flash, _to, _targetSize * (1.0f + 0.8f * Mathf.Sqrt(fu)), 0.7f * (1f - fu) * (1f - fu));

            float ru = Mathf.Clamp01(since / raysLife);
            float rIn = Mathf.Clamp01(since / 0.1f);
            float rOut = 1f - ru * ru;
            float rSize = _targetSize * (_big ? 3.0f : 2.4f) * (0.7f + 0.3f * Mathf.Sqrt(ru));
            SetRays(_rays, rSize, rIn * rOut * 0.8f, 18f * since + 7f);
            SetRays(_rays2, rSize * 0.75f, rIn * rOut * 0.6f, -11f * since);

            bool anyAlive = false;
            for (int i = 0; i < SparkCount; i++)
            {
                if (!_sparks[i].alive) continue;
                ref Spark s = ref _sparks[i];
                s.age += dt;
                float su = s.age / s.life;
                if (su >= 1f) { s.alive = false; s.img.enabled = false; continue; }
                anyAlive = true;
                s.vel *= Mathf.Exp(-3.2f * dt);              // freinées, retombent un peu
                s.vel += Vector2.down * 140f * dt;
                s.pos += s.vel * dt;
                RectTransform rt = s.img.rectTransform;
                rt.anchoredPosition = s.pos;
                float size = s.size * (1f - 0.5f * su);
                rt.sizeDelta = new Vector2(size, size);
                Color c = s.img.color; c.a = Mathf.Clamp01(su / 0.08f) * (1f - su); s.img.color = c;
            }

            if (since > raysLife && !anyAlive) Destroy(gameObject);
        }
    }

    private Vector3 Bezier(float t)
    {
        float a = 1f - t;
        return a * a * _from + 2f * a * t * _ctrl + t * t * _to;
    }

    private void SetDot(Image im, Vector3 worldPos, float size, float alpha)
    {
        bool on = alpha > 0.003f;
        if (im.enabled != on) im.enabled = on;
        if (!on) return;
        RectTransform rt = im.rectTransform;
        rt.position = worldPos;
        rt.sizeDelta = new Vector2(size, size);
        Color c = im.color; c.a = alpha; im.color = c;
    }

    private void SetRays(Image im, float size, float alpha, float angle)
    {
        bool on = alpha > 0.003f;
        if (im.enabled != on) im.enabled = on;
        if (!on) return;
        RectTransform rt = im.rectTransform;
        rt.position = _to;
        rt.sizeDelta = new Vector2(size, size);
        rt.localRotation = Quaternion.Euler(0f, 0f, angle);
        Color c = im.color; c.a = alpha; im.color = c;
    }

    // ---- textures générées une fois ----------------------------------------------------------------------------------
    private static void EnsureAssets()
    {
        if (_additive == null)
        {
            Shader sh = Shader.Find("Aether/UI/Additive");
            if (sh != null) _additive = new Material(sh) { name = "PurchaseRewardFX (additive)", hideFlags = HideFlags.DontSave };
        }
        if (_dotSprite == null) _dotSprite = MakeSprite(64, (x, y) =>
        {
            float d = Mathf.Sqrt(x * x + y * y);
            float a = Mathf.Clamp01(1f - d);
            return a * a * (0.6f + 0.4f * a);
        });
        if (_raySprite == null) _raySprite = MakeSprite(256, (x, y) =>
        {
            float d = Mathf.Sqrt(x * x + y * y);
            if (d >= 1f) return 0f;
            float ang = Mathf.Atan2(y, x);
            // 12 rayons de largeurs inégales (deux familles) + cœur doux
            float r1 = Mathf.Pow(Mathf.Abs(Mathf.Cos(ang * 6f)), 7f);
            float r2 = Mathf.Pow(Mathf.Abs(Mathf.Cos(ang * 6f + 1.5708f / 2f)), 16f) * 0.6f;
            float rays = Mathf.Max(r1, r2) * Mathf.Pow(1f - d, 1.2f) * Mathf.Clamp01(d * 5f);
            float core = Mathf.Pow(Mathf.Clamp01(1f - d * 2.6f), 2f) * 0.6f;
            return Mathf.Clamp01(rays + core);
        });
    }

    private static Sprite MakeSprite(int n, Func<float, float, float> alpha)
    {
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave
        };
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float fx = (x + 0.5f) / n * 2f - 1f, fy = (y + 0.5f) / n * 2f - 1f;
                byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha(fx, fy)) * 255f);
                px[y * n + x] = new Color32(255, 255, 255, a);
            }
        tex.SetPixels32(px);
        tex.Apply();
        Sprite sp = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        sp.hideFlags = HideFlags.DontSave;
        return sp;
    }
}
