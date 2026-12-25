using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// AJOUTÉ (2026-12-25, retour utilisateur : « le panneau de montée de niveau manque d'animation dans sa globalité, pas au survol des
// cartes, mais si on le regarde dans son ensemble ») - ambiance vivante DERRIÈRE les cartes et le titre, sans jamais bouger les
// cartes ni leurs textes (rien de flou, rien qui gêne le survol ou les animations d'UpgradeUI) :
//  - halo doré doux derrière chaque carte, qui respire lentement (décalé d'une carte à l'autre) et suit l'apparition / le fondu
//    de la carte (alpha de son CanvasGroup, échelle) ;
//  - halo derrière « NIVEAU SUPÉRIEUR ! » qui respire aussi ;
//  - braises dorées qui montent lentement en ondulant, visibles entre et autour des cartes.
// Temps réel (le jeu est en pause pendant le choix). Posé par UpgradeUI.Awake sur le panneau.
public class LevelUpAmbientFX : MonoBehaviour
{
    private const int EmberCount = 34;
    private static readonly Color Gold = new Color(1f, 0.78f, 0.38f, 1f);
    private static readonly Color Ember = new Color(1f, 0.72f, 0.3f, 1f);

    private class Halo { public bool card; public RectTransform target; public TMPro.TMP_Text text; public CanvasGroup group; public Image img; public float phase; public Vector2 scale; public float alpha; }
    private class Mote { public RectTransform rt; public Image img, core; public float x, speed, sway, swayHz, phase, size, life, age, alpha; }

    private RectTransform _layer;
    private readonly List<Halo> _halos = new List<Halo>();
    private readonly List<Mote> _motes = new List<Mote>();
    private float _t;
    private CanvasGroup _group;
    private UpgradeUI _owner;
    private float _reveal;   // halos des cartes : 0 tant que les cartes apparaissent (ou pendant le choix), 1 ensuite

    public static LevelUpAmbientFX Attach(RectTransform panel, RectTransform title, IList<RectTransform> cards)
    {
        LevelUpAmbientFX fx = panel.gameObject.AddComponent<LevelUpAmbientFX>();
        fx._layer = new GameObject("AmbientFX", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
        fx._layer.SetParent(panel, false);
        fx._layer.anchorMin = Vector2.zero; fx._layer.anchorMax = Vector2.one;
        fx._layer.offsetMin = fx._layer.offsetMax = Vector2.zero;
        fx._layer.SetAsFirstSibling();   // derrière tout le reste du panneau
        fx._group = fx._layer.GetComponent<CanvasGroup>();
        fx._owner = panel.GetComponent<UpgradeUI>();
        fx._group.blocksRaycasts = false; fx._group.interactable = false;

        for (int i = 0; i < cards.Count; i++)
            if (cards[i] != null) fx.AddHalo(cards[i], new Vector2(1.42f, 1.26f), 0.55f, i * 2.1f, true);
        if (title != null) fx.AddHalo(title, new Vector2(1.35f, 3.2f), 0.38f, 0.7f, false);

        for (int i = 0; i < EmberCount; i++) fx.AddMote(true);
        return fx;
    }

    private void AddHalo(RectTransform target, Vector2 scale, float alpha, float phase, bool card)
    {
        Image img = new GameObject("Halo_" + target.name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        img.rectTransform.SetParent(_layer, false);
        img.sprite = FXSprites.Glow();
        img.color = new Color(Gold.r, Gold.g, Gold.b, 0f);
        img.raycastTarget = false;
        _halos.Add(new Halo { card = card, target = target, text = target.GetComponent<TMPro.TMP_Text>(), group = target.GetComponent<CanvasGroup>(), img = img, phase = phase, scale = scale, alpha = alpha });
    }

    private void AddMote(bool anywhere)
    {
        Image img = new GameObject("Ember", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        img.rectTransform.SetParent(_layer, false);
        img.sprite = FXSprites.Glow();
        img.raycastTarget = false;
        Image core = new GameObject("Core", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        core.rectTransform.SetParent(img.rectTransform, false);
        core.rectTransform.anchorMin = core.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        core.sprite = FXSprites.Disc();
        core.raycastTarget = false;
        var m = new Mote { rt = img.rectTransform, img = img, core = core };
        Respawn(m, anywhere);
        _motes.Add(m);
    }

    private void Respawn(Mote m, bool anywhere)
    {
        m.x = Random.Range(-0.5f, 0.5f);
        m.speed = Random.Range(34f, 70f);
        m.sway = Random.Range(10f, 34f);
        m.swayHz = Random.Range(0.15f, 0.4f);
        m.phase = Random.Range(0f, 6.3f);
        m.size = Random.Range(16f, 34f);
        m.alpha = Random.Range(0.5f, 0.95f);
        m.life = Random.Range(7f, 13f);
        m.age = anywhere ? Random.Range(0f, m.life) : 0f;
        m.rt.sizeDelta = new Vector2(m.size, m.size);
        float c = m.size * Random.Range(0.14f, 0.2f);
        m.core.rectTransform.sizeDelta = new Vector2(c, c);
    }

    private void OnEnable()
    {
        _t = 0f;
        _reveal = 0f;
        if (_group != null) _group.alpha = 0f;
    }

    private void Update()
    {
        if (_layer == null) return;
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        _t += dt;
        _group.alpha = Mathf.Clamp01(_t / 0.5f);
        // CORRIGÉ (2026-12-25, retour : « on voit l'animation des cartes avant même qu'elles soient apparues ») - les halos des
        // cartes attendent la fin de leur apparition (UpgradeUI.CardsBusy) puis viennent en fondu ; ils s'effacent pendant le choix.
        bool busy = _owner != null && _owner.CardsBusy;
        _reveal = Mathf.MoveTowards(_reveal, busy ? 0f : 1f, dt / (busy ? 0.15f : 0.5f));

        foreach (Halo h in _halos)
        {
            bool on = h.target.gameObject.activeInHierarchy;
            float a = 0f;
            if (on)
            {
                RectTransform rt = h.img.rectTransform;
                rt.position = h.target.TransformPoint(h.target.rect.center);
                Vector3 s = h.target.localScale;
                float breathe = 0.5f + 0.5f * Mathf.Sin(_t * 1.15f + h.phase);
                float w = h.text != null ? Mathf.Max(h.target.rect.width, h.text.preferredWidth) : h.target.rect.width;
                rt.sizeDelta = new Vector2(w * h.scale.x * s.x, h.target.rect.height * h.scale.y * s.y) * (1f + 0.04f * breathe);
                a = h.alpha * (0.55f + 0.45f * breathe) * (h.group != null ? h.group.alpha : 1f) * (h.card ? _reveal : 1f);
            }
            Color c = h.img.color; c.a = a; h.img.color = c;
        }

        Rect area = _layer.rect;
        foreach (Mote m in _motes)
        {
            m.age += dt;
            if (m.age >= m.life) Respawn(m, false);
            float k = m.age / m.life;
            float y = area.yMin - 20f + m.speed * m.age * 1.6f;
            if (y > area.yMax + 20f) { Respawn(m, false); continue; }
            float x = area.center.x + m.x * area.width + Mathf.Sin(_t * m.swayHz * 6.283f + m.phase) * m.sway;
            m.rt.anchoredPosition = new Vector2(x, y);
            float fade = Mathf.Clamp01(k / 0.15f) * Mathf.Clamp01((1f - k) / 0.25f);
            float flicker = 0.8f + 0.2f * Mathf.Sin(_t * 5f + m.phase * 3f);
            float a = m.alpha * fade * flicker;
            m.img.color = new Color(Ember.r, Ember.g, Ember.b, a);
            m.core.color = new Color(1f, 0.93f, 0.7f, a);
        }
    }
}
