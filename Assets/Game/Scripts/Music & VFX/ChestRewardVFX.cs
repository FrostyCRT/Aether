using TMPro;
using UnityEngine;

// AJOUTÉ (2026-11-28, retour utilisateur : « un nouvel effet plus festif qui montre la récompense ») - ouverture du coffre :
// rayons de lumière qui tournent, gerbe de confettis et d'étoiles, et les cartes gagnées qui jaillissent du coffre avec
// leur nombre (« +2 »). Tout est dessiné face à la caméra et animé en temps réel (le jeu est figé pendant l'ouverture).
public class ChestRewardVFX : MonoBehaviour
{
    private const float Life = 2.3f;
    private const int Rays = 12, Confetti = 80, Stars = 14, MaxCards = 4;

    private static readonly Color Gold = new Color(1f, 0.82f, 0.32f);
    private static readonly Color Cream = new Color(1f, 0.96f, 0.8f);
    // pas de rouge : réservé aux zones à esquiver
    private static readonly Color[] Party =
    {
        new Color(1f, 0.80f, 0.20f), new Color(0.30f, 0.85f, 0.80f), new Color(1f, 0.55f, 0.75f),
        new Color(0.65f, 0.50f, 0.95f), new Color(0.45f, 0.72f, 1f), new Color(1f, 0.97f, 0.88f)
    };
    private static Sprite _ray, _card, _star;

    private class Bit
    {
        public SpriteRenderer Renderer;
        public Vector2 Position, Velocity;
        public float Spin, Angle, Flip, Size, Delay;
        public Color Color;
    }

    private Vector3 _right, _up, _origin;
    private Quaternion _facing;
    private SpriteRenderer _glow;
    private SpriteRenderer[] _rays;
    private Bit[] _confetti, _stars;
    private Transform[] _cards;
    private SpriteRenderer[] _cardRenderers, _cardStars;
    private TextMeshPro _count;
    private float _age;

    public static void Spawn(Vector3 chestPosition, int rewards)
    {
        var vfx = new GameObject("ChestReward").AddComponent<ChestRewardVFX>();
        vfx.Build(chestPosition, Mathf.Max(1, rewards));
    }

    private void Build(Vector3 position, int rewards)
    {
        Camera cam = Camera.main;
        _facing = cam != null ? cam.transform.rotation : Quaternion.Euler(65f, 0f, 0f);
        _right = _facing * Vector3.right;
        _up = _facing * Vector3.up;
        _origin = position + Vector3.up * 0.5f - _facing * Vector3.forward * 4f;   // devant le décor, même place à l'écran

        _glow = Make("Glow", FXSprites.Glow(), 60);
        _rays = new SpriteRenderer[Rays];
        for (int i = 0; i < Rays; i++) _rays[i] = Make("Ray", RaySprite(), 61);

        _confetti = new Bit[Confetti];
        for (int i = 0; i < Confetti; i++)
        {
            float a = Random.Range(25f, 155f) * Mathf.Deg2Rad;
            float speed = Random.Range(4f, 11.5f);
            _confetti[i] = new Bit
            {
                Renderer = Make("Confetti", FXSprites.Square(), i % 3 == 0 ? 68 : 62),
                Velocity = new Vector2(Mathf.Cos(a) * speed * 0.8f, Mathf.Sin(a) * speed),
                Spin = Random.Range(-420f, 420f),
                Angle = Random.Range(0f, 360f),
                Flip = Random.Range(6f, 14f),
                Size = Random.Range(0.14f, 0.26f),
                Delay = i < Confetti * 0.7f ? 0f : 0.28f,   // une seconde petite gerbe
                Color = Party[i % Party.Length]
            };
        }
        _stars = new Bit[Stars];
        for (int i = 0; i < Stars; i++)
            _stars[i] = new Bit
            {
                Renderer = Make("Star", StarSprite(), 69),
                Position = new Vector2(Random.Range(-3.2f, 3.2f), Random.Range(0f, 4.2f)),
                Size = Random.Range(0.28f, 0.65f),
                Delay = Random.Range(0.05f, 1.3f),
                Color = Random.value < 0.6f ? Cream : Gold
            };

        int cards = Mathf.Min(rewards, MaxCards);
        _cards = new Transform[cards];
        _cardRenderers = new SpriteRenderer[cards];
        _cardStars = new SpriteRenderer[cards];
        for (int i = 0; i < cards; i++)
        {
            _cardRenderers[i] = Make("Card", CardSprite(), 64);
            _cards[i] = _cardRenderers[i].transform;
            _cardStars[i] = Make("CardStar", StarSprite(), 65);
        }

        var label = new GameObject("Count");
        label.transform.SetParent(transform, false);
        _count = label.AddComponent<TextMeshPro>();
        _count.text = "+" + rewards;
        _count.fontSize = 14f;
        _count.fontStyle = FontStyles.Bold;
        _count.alignment = TextAlignmentOptions.Center;
        _count.textWrappingMode = TextWrappingModes.NoWrap;
        _count.rectTransform.sizeDelta = new Vector2(8f, 2f);
        _count.color = new Color(1f, 0.9f, 0.45f);
        _count.fontMaterial.EnableKeyword("OUTLINE_ON");
        _count.outlineWidth = 0.28f;
        _count.outlineColor = new Color32(70, 38, 10, 255);
        _count.GetComponent<MeshRenderer>().sortingOrder = 70;
        label.transform.rotation = _facing;

        Animate();
    }

    private SpriteRenderer Make(string name, Sprite sprite, int order)
    {
        SpriteRenderer renderer = FXSprites.MakeRenderer(transform, name, sprite, order, 0f);
        renderer.transform.rotation = _facing;
        return renderer;
    }

    private Vector3 At(float x, float y) => _origin + _right * x + _up * y;

    private static void Size(SpriteRenderer renderer, float width, float height)
    {
        Vector3 bounds = renderer.sprite.bounds.size;
        renderer.transform.localScale = new Vector3(width / bounds.x, height / bounds.y, 1f);
    }

    private void Update()
    {
        _age += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        if (_age >= Life) { Destroy(gameObject); return; }
        Animate();
    }

    private void Animate()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        float appear = Mathf.Clamp01(_age / 0.2f);
        float vanish = 1f - Mathf.Clamp01((_age - 1.55f) / 0.45f);

        _glow.transform.position = At(0f, 0.9f);
        Size(_glow, 6.5f * appear, 6.5f * appear);
        _glow.color = FXSprites.A(Gold, 0.55f * vanish);

        for (int i = 0; i < Rays; i++)
        {
            float angle = i * 360f / Rays + _age * 28f;
            float length = (i % 2 == 0 ? 4.6f : 3.2f) * FXSprites.EaseOutBack(appear);
            Transform ray = _rays[i].transform;
            ray.rotation = _facing * Quaternion.Euler(0f, 0f, angle);
            ray.position = At(0f, 0.9f) + ray.up * (length * 0.5f);
            Size(_rays[i], i % 2 == 0 ? 0.95f : 0.6f, Mathf.Max(0.01f, length));
            _rays[i].color = FXSprites.A(Cream, (i % 2 == 0 ? 0.6f : 0.42f) * vanish);
        }

        foreach (Bit bit in _confetti)
        {
            float t = _age - bit.Delay;
            if (t < 0f) { bit.Renderer.color = Color.clear; continue; }
            bit.Velocity.y -= 11f * dt;
            bit.Velocity *= 1f - 1.4f * dt;                        // freinage de l'air : les confettis flottent
            if (bit.Velocity.y < -2.2f) bit.Velocity.y = -2.2f;
            bit.Position += bit.Velocity * dt;
            bit.Angle += bit.Spin * dt;
            Transform tr = bit.Renderer.transform;
            tr.position = At(bit.Position.x + Mathf.Sin(t * 5f + bit.Angle * 0.02f) * 0.12f, bit.Position.y + 0.4f);
            tr.rotation = _facing * Quaternion.Euler(0f, 0f, bit.Angle);
            float flip = Mathf.Abs(Mathf.Cos(t * bit.Flip));       // retournement
            Size(bit.Renderer, bit.Size * Mathf.Max(0.15f, flip), bit.Size * 1.5f);
            bit.Renderer.color = FXSprites.A(Color.Lerp(bit.Color * 0.75f, bit.Color, flip), 1f - Mathf.Clamp01((_age - 1.8f) / 0.45f));
        }

        foreach (Bit star in _stars)
        {
            float t = (_age - star.Delay) / 0.55f;
            if (t < 0f || t > 1f) { star.Renderer.color = Color.clear; continue; }
            float pulse = Mathf.Sin(Mathf.PI * t);
            star.Renderer.transform.position = At(star.Position.x, star.Position.y);
            star.Renderer.transform.rotation = _facing * Quaternion.Euler(0f, 0f, t * 90f);
            Size(star.Renderer, star.Size * pulse + 0.01f, star.Size * pulse + 0.01f);
            star.Renderer.color = FXSprites.A(star.Color, pulse);
        }

        int count = _cards.Length;
        for (int i = 0; i < count; i++)
        {
            float t = Mathf.Clamp01((_age - 0.08f - i * 0.11f) / 0.42f);
            float side = i - (count - 1) * 0.5f;
            float x = side * 1.35f * FXSprites.EaseOutCubic(t);
            float y = Mathf.Lerp(0.3f, 2.7f - Mathf.Abs(side) * 0.12f, FXSprites.EaseOutBack(t, 2.2f)) + Mathf.Sin(_age * 4f + i) * 0.06f;
            float scale = Mathf.Lerp(0.25f, 1f, FXSprites.EaseOutCubic(t)) * (0.85f + 0.15f * vanish);
            Quaternion tilt = _facing * Quaternion.Euler(0f, 0f, -side * 9f);
            _cards[i].position = At(x, y);
            _cards[i].rotation = tilt;
            Size(_cardRenderers[i], 1.15f * scale, 1.6f * scale);
            _cardRenderers[i].color = t > 0f ? FXSprites.A(Color.white, vanish) : Color.clear;
            _cardStars[i].transform.position = At(x, y);
            _cardStars[i].transform.rotation = tilt;
            Size(_cardStars[i], 0.72f * scale, 0.72f * scale);
            _cardStars[i].color = t > 0f ? FXSprites.A(new Color(0.95f, 0.65f, 0.12f), vanish) : Color.clear;
        }

        float pop = Mathf.Clamp01((_age - 0.35f) / 0.3f);
        _count.transform.position = At(0f, 4.35f);
        _count.transform.localScale = Vector3.one * Mathf.Max(0.01f, FXSprites.EaseOutBack(pop, 2.8f));
        _count.alpha = pop > 0f ? vanish : 0f;
    }

    // ---------- sprites dessinés une fois ----------
    private static Sprite Build(int width, int height, System.Func<float, float, Color> pixel)
    {
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                texture.SetPixel(x, y, pixel((x + 0.5f) / width * 2f - 1f, (y + 0.5f) / height * 2f - 1f));
        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f);
    }

    // faisceau : étroit à la base, large et estompé au bout
    private static Sprite RaySprite()
    {
        if (_ray != null) return _ray;
        return _ray = Build(64, 128, (u, v) =>
        {
            float along = (v + 1f) * 0.5f;
            float half = Mathf.Lerp(0.12f, 1f, along);
            float across = Mathf.Clamp01(1f - Mathf.Abs(u) / half);
            return new Color(1f, 1f, 1f, across * Mathf.Clamp01(1f - along) * Mathf.Clamp01(along * 8f));
        });
    }

    // étoile à quatre branches
    public static Sprite StarSprite()
    {
        if (_star != null) return _star;
        return _star = Build(96, 96, (u, v) =>
        {
            float d = Mathf.Pow(Mathf.Abs(u), 0.6f) + Mathf.Pow(Mathf.Abs(v), 0.6f);
            return new Color(1f, 1f, 1f, Mathf.Clamp01((1f - d) * 14f));
        });
    }

    // carte parchemin à bord doré
    private static Sprite CardSprite()
    {
        if (_card != null) return _card;
        return _card = Build(92, 128, (u, v) =>
        {
            float x = Mathf.Abs(u) * 46f, y = Mathf.Abs(v) * 64f;
            const float corner = 11f;
            float dx = Mathf.Max(x - (46f - corner), 0f), dy = Mathf.Max(y - (64f - corner), 0f);
            float inside = corner - Mathf.Sqrt(dx * dx + dy * dy);                 // distance au bord, vers l'intérieur
            inside = Mathf.Min(inside, Mathf.Min(46f - x, 64f - y));
            if (inside <= 0f) return Color.clear;
            Color color = Color.Lerp(new Color(0.99f, 0.95f, 0.82f), new Color(0.92f, 0.83f, 0.62f), (u * u + v * v) * 0.6f);
            if (inside < 9f) color = Color.Lerp(new Color(0.98f, 0.78f, 0.25f), new Color(0.80f, 0.55f, 0.14f), Mathf.Abs(inside - 4.5f) / 4.5f);
            if (inside < 2.2f) color = new Color(0.35f, 0.22f, 0.08f);
            color.a = Mathf.Clamp01(inside);
            return color;
        });
    }
}
