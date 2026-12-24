using System.Collections.Generic;
using UnityEngine;

// AJOUTÉ (2026-12-21, idée de l'utilisateur) - OBJETS DE SOIN À RAMASSER : de temps en temps, une viande rôtie (courante, 15 % des
// PV max) ou une potion (rare, 40 %) apparaît au sol à 8-14 m du héros. Un seul objet à la fois, 20 s pour aller le chercher (il
// clignote à la fin), en marchant dessus : pas d'aimant, c'est un choix de détour. Vie pleine : l'objet reste au sol.
// Plus rare en Violent et en Apocalyptique ; aucune apparition tant qu'un boss est en vie (un objet déjà au sol y reste).
// Classique, Sans fin, Escarmouche (créé par WaveManager.Start). Modèles : Blender/build_heal_pickups.py -> Resources/FX.
public class HealPickupEvent : MonoBehaviour
{
    public static HealPickupEvent Instance { get; private set; }

    // ---- Réglages -----------------------------------------------------------------------------------------------------------
    // délai au hasard entre la disparition d'un objet et le suivant, par difficulté (Modéré, Violent, Apocalyptique)
    private static readonly Vector2[] Interval = { new Vector2(45f, 75f), new Vector2(70f, 105f), new Vector2(95f, 140f) };
    private const float MeatHeal = 0.15f, PotionHeal = 0.40f, PotionChance = 0.25f;
    private const float DistMin = 8f, DistMax = 14f, DistFloor = 6f, WallInset = 2.5f;
    private const float Lifetime = 20f, BlinkTime = 5f, PickupRadius = 1.9f;
    private const float Size = 1.3f;   // 1,75 avant (2026-12-21, retour utilisateur : « trop grand »)
    private static readonly Color Mint = new Color(0.62f, 1f, 0.66f);

    private float _delay;
    private Transform _player;
    private HealthSystem _health;

    // ---- Objet au sol ---------------------------------------------------------------------------------------------------------
    private GameObject _root;
    private Transform _model;
    private SpriteRenderer _halo, _glow;
    private bool _isPotion;
    private float _age, _collectAge = -1f;
    private Vector3 _collectFrom;
    private TutorialPointer _pointer;
    private readonly List<Vector3> _arrow = new List<Vector3>(1);

    public bool ItemOnGround => _root != null && _collectAge < 0f;
    public Vector3 ItemPosition => _root != null ? _root.transform.position : Vector3.zero;
    public bool ItemIsPotion => _isPotion;

    private void Awake()
    {
        Instance = this;
        RollDelay();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        Clear();
        if (_pointer != null) Destroy(_pointer.gameObject);
    }

    private void RollDelay()
    {
        Vector2 r = Interval[Mathf.Clamp((int)DifficultyTiers.Current, 0, Interval.Length - 1)];
        _delay = Random.Range(r.x, r.y);
    }

    private void Update()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null) return;
        if (gm.IsGameOver) { Clear(); return; }
        if (gm.IsPaused) { if (_pointer != null) _pointer.Hide(); return; }

        if (_player == null)
        {
            GameObject p = GameObject.FindWithTag("Player");
            if (p == null) return;
            _player = p.transform;
            _health = p.GetComponent<HealthSystem>();
        }

        if (_root != null) { UpdateItem(); return; }
        if (gm.IntroLockActive || (WaveManager.Instance != null && WaveManager.Instance.BossAlive)) return;
        _delay -= Time.deltaTime;
        if (_delay > 0f) return;
        // AJOUTÉ (2026-12-24, retour utilisateur) - vie pleine au moment de l'apparition : on saute ce palier (nouveau délai).
        if (_health != null && _health.CurrentHealth >= _health.MaxHealth - 0.5f) { RollDelay(); return; }
        Spawn(Random.value < PotionChance);
    }

    // ---- Apparition -----------------------------------------------------------------------------------------------------------

    public void DebugSpawn()
    {
        if (_player == null) return;
        Clear();
        Spawn(!_isPotion);   // alterne viande / potion
    }

    private void Spawn(bool potion)
    {
        GameObject prefab = Resources.Load<GameObject>(potion ? "FX/HealPotion" : "FX/HealMeat");
        if (prefab == null) { RollDelay(); return; }
        _isPotion = potion;
        _root = new GameObject(potion ? "HealPotionPickup" : "HealMeatPickup");
        _root.transform.position = PickPosition();
        _halo = FXSprites.MakeRenderer(_root.transform, "Halo", FXSprites.Glow(), 40, 0.15f);
        _glow = FXSprites.MakeRenderer(_root.transform, "Glow", FXSprites.Glow(), 41, 1f);
        _model = Instantiate(prefab, _root.transform).transform;
        _age = 0f;
        _collectAge = -1f;
        Animate();
    }

    // Direction au hasard, ramenée dans la carte ; près d'un mur, on garde le premier point assez loin (sinon le plus éloigné).
    private Vector3 PickPosition()
    {
        Vector3 origin = _player.position;
        origin.y = 0f;
        Vector3 best = origin;
        float bestDist = -1f;
        for (int i = 0; i < 16; i++)
        {
            float a = Random.value * Mathf.PI * 2f;
            Vector3 c = origin + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Random.Range(DistMin, DistMax);
            c = MapBoundaryUtils.ClampToZone(c, WallInset);
            c.y = 0f;
            float d = Vector3.Distance(c, origin);
            if (d >= DistFloor) return c;
            if (d > bestDist) { bestDist = d; best = c; }
        }
        return best;
    }

    // ---- Vie de l'objet -------------------------------------------------------------------------------------------------------

    private void UpdateItem()
    {
        _age += Time.deltaTime;
        if (_collectAge >= 0f) { AnimateCollect(); return; }
        if (_age >= Lifetime) { Clear(); RollDelay(); return; }
        Animate();
        UpdateArrow();

        Vector3 d = _player.position - _root.transform.position;
        d.y = 0f;
        if (d.sqrMagnitude > PickupRadius * PickupRadius || _health == null) return;
        if (_health.CurrentHealth <= 0f || _health.CurrentHealth >= _health.MaxHealth - 0.5f) return;   // vie pleine : il reste au sol
        _health.Heal(_isPotion ? PotionHeal : MeatHeal);
        _collectAge = 0f;
        _collectFrom = _model.position;
        _model.gameObject.SetActive(true);
        if (_pointer != null) _pointer.Hide();
    }

    // Flèche verte au bord de l'écran, seulement quand l'objet est hors de vue.
    private void UpdateArrow()
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        Vector3 p = _root.transform.position + Vector3.up;
        Vector3 v = cam.WorldToViewportPoint(p);
        bool visible = v.z > 0f && v.x > 0.02f && v.x < 0.98f && v.y > 0.02f && v.y < 0.98f;
        if (visible) { if (_pointer != null) _pointer.Hide(); return; }
        if (_pointer == null) _pointer = TutorialPointer.Create(Mint);
        _arrow.Clear();
        _arrow.Add(p);
        _pointer.Show(_arrow);
    }

    private void Animate()
    {
        Camera cam = Camera.main;
        Quaternion face = cam != null ? cam.transform.rotation : Quaternion.identity;
        float appear = Mathf.Clamp01(_age / 0.45f);
        float grow = FXSprites.EaseOutBack(appear, 1.6f);
        float left = Lifetime - _age;
        bool shown = left > BlinkTime || Mathf.Repeat(left, left > 2f ? 0.5f : 0.25f) > (left > 2f ? 0.15f : 0.09f);
        float breath = 0.5f + 0.5f * Mathf.Sin(_age * 2.6f);
        float a = appear * (shown ? 1f : 0.35f);

        Vector3 pos = _root.transform.position + new Vector3(0f, 0.9f + 0.12f * Mathf.Sin(_age * 2.2f), 0f);
        _model.position = pos;
        _model.rotation = face * Quaternion.Euler(0f, Mathf.Sin(_age * 1.3f) * 24f, Mathf.Sin(_age * 0.9f) * 5f);
        _model.localScale = Vector3.one * (Size * grow);
        _model.gameObject.SetActive(shown);

        FXSprites.SetFlat(_halo, 3.1f + 0.3f * breath, 0f);
        _halo.color = FXSprites.A(Mint, (0.30f + 0.12f * breath) * a);
        _glow.transform.position = pos + face * Vector3.forward * 0.15f;   // au centre de l'objet (plus loin, le sol coupait la lueur)
        _glow.transform.rotation = face;
        _glow.transform.localScale = Vector3.one * ((2.6f + 0.25f * breath) * grow / Mathf.Max(0.01f, _glow.sprite.bounds.size.x));
        _glow.color = FXSprites.A(Mint, (0.42f + 0.14f * breath) * a);
    }

    // Ramassé : l'objet file dans le héros en rétrécissant, avec un éclat vert (les « + » viennent de HealthSystem.Heal).
    private void AnimateCollect()
    {
        const float fly = 0.22f, fade = 0.35f;
        _collectAge += Time.deltaTime;
        Vector3 target = _player.position + Vector3.up * 1.1f;
        float k = Mathf.Clamp01(_collectAge / fly);
        if (k < 1f)
        {
            _model.position = Vector3.Lerp(_collectFrom, target, k * k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 0.8f);
            _model.localScale = Vector3.one * (Size * Mathf.Lerp(1.1f, 0.25f, k * k));
        }
        else if (_model.gameObject.activeSelf) _model.gameObject.SetActive(false);
        float f = Mathf.Clamp01((_collectAge - fly * 0.7f) / fade);
        _halo.color = FXSprites.A(Mint, 0.35f * (1f - k));
        _glow.transform.position = target;
        _glow.transform.localScale = Vector3.one * (Mathf.Lerp(1.3f, 3.8f, FXSprites.EaseOutCubic(f)) / Mathf.Max(0.01f, _glow.sprite.bounds.size.x));
        _glow.color = FXSprites.A(Mint, 0.7f * (1f - f) * k);
        if (_collectAge < fly * 0.7f + fade) return;
        Clear();
        RollDelay();
    }

    private void Clear()
    {
        if (_root != null) Destroy(_root);
        _root = null;
        _collectAge = -1f;
        if (_pointer != null) _pointer.Hide();
    }
}
