using UnityEngine;
using System.Collections;
using System.Collections.Generic;

// AJOUTÉ (2026-10-27, retour utilisateur : "tu peux faire des visuels comme tu as fait pour la déflagration de boule de
// feu ou fragmentation de Aether") - effets propres à la Tourbière Magnétique (WeaponFusionCursedSwamp), au même niveau
// de qualité que FireExplosionVFX / ArcaneBurstVFX, en deux temps :
//
// CHARGE (toute la durée de la tourbière) - "ça aspire et ça se charge" :
//  1. Voile bleu nuit d'orage sous la tourbière (contraste sur le sol clair, et couleur de la tempête).
//  2. Traînées de cristal aspirées en spirale depuis le bord de la zone d'attraction vers le centre, de plus en plus
//     rapides : le joueur VOIT l'aspiration, même sans ennemi dedans.
//  3. Fragments de cristal en orbite qui tournent de plus en plus vite en se resserrant vers le centre.
//  4. Cœur : deux étoiles de cristal contrarotatives qui grossissent et battent comme un cœur, de plus en plus vite.
//  5. Implosion finale très brève (tout se contracte et blanchit) juste avant la surcharge.
// SURCHARGE (2026-11-29) : gerbe de boue 3D (Burst3DVFX) et foudre tirée par l'arme.
// Grammaire visuelle du projet : aucun anneau lisse ni gradué (réservés aux télégraphes ennemis), seulement des formes
// de cristal. Or électrique + bleu nuit : distinct du rubis de Fragmentation et de l'orange de la Boule de feu.
// Même modèle que les autres effets : pools statiques de Runner, matériaux mis en cache par FXSprites, plafonds.
public static class MagneticBogVFX
{
    private const int MaxConcurrentCharges = 12;

    public static readonly Color Gold = new Color(1f, 0.86f, 0.3f);
    public static readonly Color WhiteHot = new Color(1f, 0.98f, 0.88f);
    public static readonly Color Amber = new Color(0.82f, 0.5f, 0.1f);
    public static readonly Color StormShade = new Color(0.05f, 0.06f, 0.17f);

    private static readonly Stack<MagneticBogChargeRunner> _chargePool = new Stack<MagneticBogChargeRunner>();
    private static int _activeCharges;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void HookSceneReset()
    {
        ResetState();
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode) => ResetState();

    private static void ResetState()
    {
        _activeCharges = 0;
        _chargePool.Clear();
    }

    public static MagneticBogChargeRunner SpawnCharge(Vector3 position, float bogRadius, float pullRadius, float duration)
    {
        if (_activeCharges >= MaxConcurrentCharges) return null;
        MagneticBogChargeRunner runner = _chargePool.Count > 0 ? _chargePool.Pop() : null;
        if (runner == null) runner = new GameObject("MagneticBogCharge").AddComponent<MagneticBogChargeRunner>();
        else runner.gameObject.SetActive(true);
        _activeCharges++;
        runner.Play(position, bogRadius, pullRadius, duration, ReturnCharge);
        return runner;   // la tourbière se déplace : ses effets la suivent
    }

    // 2026-11-29 : gerbe de boue 3D (voir Burst3DVFX) à la place des éclats plats ; la foudre est tirée par l'arme.
    public static void SpawnBurst(Vector3 position, float radius) => Burst3DVFX.Mud(position, radius);

    private static void ReturnCharge(MagneticBogChargeRunner runner)
    {
        _activeCharges = Mathf.Max(0, _activeCharges - 1);
        runner.gameObject.SetActive(false);
        _chargePool.Push(runner);
    }

    // Partie en pause (montée de niveau, menu) : les effets longs se figent avec le jeu au lieu de continuer seuls.
    public static bool GameFrozen =>
        GameManager.Instance != null && (GameManager.Instance.IsPaused || GameManager.Instance.IsGameOver);
}

public class MagneticBogChargeRunner : MonoBehaviour
{
    private const int StreakCount = 16;
    private const int OrbitCount = 6;
    private const float ImplodeDuration = 0.2f;   // dernière fraction de la charge : tout se contracte

    private SpriteRenderer _shade, _halo, _coreA, _coreB;
    private SpriteRenderer[] _streaks, _orbits;
    private float[] _streakAngle, _streakRadius, _streakSpeed, _streakLength;
    private float[] _orbitPhase, _orbitSpin, _orbitSize;

    private float _bogRadius, _pullRadius, _duration;
    private System.Action<MagneticBogChargeRunner> _onComplete;
    private Coroutine _co;

    public void Play(Vector3 position, float bogRadius, float pullRadius, float duration, System.Action<MagneticBogChargeRunner> onComplete)
    {
        transform.position = position;
        _bogRadius = Mathf.Max(0.5f, bogRadius);
        _pullRadius = Mathf.Max(_bogRadius, pullRadius);
        _duration = Mathf.Max(0.3f, duration);
        _onComplete = onComplete;

        EnsureBuilt();
        if (_co != null) StopCoroutine(_co);
        _co = StartCoroutine(Animate());
    }

    private void EnsureBuilt()
    {
        if (_shade != null) return;

        _shade = FXSprites.MakeRenderer(transform, "Shade", FXSprites.Glow(), -19, 0f);
        _halo = FXSprites.MakeRenderer(transform, "Halo", FXSprites.Glow(), -17, 0.02f);
        _coreB = FXSprites.MakeRenderer(transform, "CoreB", FXSprites.CrystalShard(), -15, 0.05f);
        _coreA = FXSprites.MakeRenderer(transform, "CoreA", FXSprites.CrystalShard(), -14, 0.06f);

        _streaks = new SpriteRenderer[StreakCount];
        _streakAngle = new float[StreakCount];
        _streakRadius = new float[StreakCount];
        _streakSpeed = new float[StreakCount];
        _streakLength = new float[StreakCount];
        for (int i = 0; i < StreakCount; i++)
            _streaks[i] = FXSprites.MakeRenderer(transform, "Streak" + i, FXSprites.Splinter(), -16, 0.04f);

        _orbits = new SpriteRenderer[OrbitCount];
        _orbitPhase = new float[OrbitCount];
        _orbitSpin = new float[OrbitCount];
        _orbitSize = new float[OrbitCount];
        for (int i = 0; i < OrbitCount; i++)
            _orbits[i] = FXSprites.MakeRenderer(transform, "Orbit" + i, FXSprites.CrystalFragment(i), -13, 0.08f);
    }

    private void ResetStreak(int i, bool anywhere)
    {
        _streakAngle[i] = Random.Range(0f, Mathf.PI * 2f);
        _streakRadius[i] = anywhere ? Random.Range(0.3f, 1f) * _pullRadius : Random.Range(0.85f, 1f) * _pullRadius;
        _streakSpeed[i] = Random.Range(0.8f, 1.2f);
        _streakLength[i] = Random.Range(0.55f, 0.95f);
    }

    private IEnumerator Animate()
    {
        for (int i = 0; i < StreakCount; i++) ResetStreak(i, true);
        float fragmentScale = Mathf.Clamp(_bogRadius / 3f, 0.7f, 1.3f);
        for (int i = 0; i < OrbitCount; i++)
        {
            _orbitPhase[i] = (360f / OrbitCount) * i + Random.Range(-15f, 15f);
            _orbitSpin[i] = Random.Range(0f, 360f);
            _orbitSize[i] = Random.Range(0.4f, 0.55f) * fragmentScale;
        }
        float coreSpin = Random.Range(0f, 360f);
        float orbitAngle = 0f;
        float beat = 0f;

        float t = 0f;
        while (t < _duration)
        {
            if (MagneticBogVFX.GameFrozen) { yield return null; continue; }
            float dt = Time.deltaTime;
            t += dt;
            float charge = Mathf.Clamp01(t / _duration);
            float implode = Mathf.Clamp01((t - (_duration - ImplodeDuration)) / ImplodeDuration);
            float appear = FXSprites.Smooth(Mathf.Clamp01(t / 0.25f));

            // Battement de cœur : de plus en plus rapide (1,5 -> 7 battements/s), pic bref puis retombée.
            beat += dt * Mathf.Lerp(1.5f, 7f, charge * charge);
            float pulse = Mathf.Pow(0.5f + 0.5f * Mathf.Cos(beat * Mathf.PI * 2f), 6f);

            // 1. Voile d'orage + halo doré qui monte avec la charge.
            FXSprites.SetFlat(_shade, _bogRadius * 2.5f, 0f);
            _shade.color = FXSprites.A(MagneticBogVFX.StormShade, appear * Mathf.Lerp(0.35f, 0.6f, charge) * (1f - implode * 0.5f));
            FXSprites.SetFlat(_halo, _bogRadius * Mathf.Lerp(0.8f, 1.6f, charge) * (1f - 0.6f * implode), 0f);
            _halo.color = FXSprites.A(Color.Lerp(MagneticBogVFX.Gold, MagneticBogVFX.WhiteHot, implode), appear * (0.12f + 0.3f * charge + 0.2f * pulse));

            // 2. Traînées aspirées en spirale : vitesse vers le centre ET rotation, toutes deux accélérées par la charge.
            float inflow = Mathf.Lerp(2.5f, 9f, charge) * (1f + 2f * implode);
            float swirl = Mathf.Lerp(0.6f, 2.2f, charge);
            for (int i = 0; i < StreakCount; i++)
            {
                _streakRadius[i] -= inflow * _streakSpeed[i] * dt;
                _streakAngle[i] += swirl * _streakSpeed[i] * dt * (_pullRadius / Mathf.Max(0.6f, _streakRadius[i])) * 0.35f;
                if (_streakRadius[i] < 0.35f && implode <= 0f) ResetStreak(i, false);

                float r = Mathf.Max(0f, _streakRadius[i]);
                Vector3 radial = new Vector3(Mathf.Cos(_streakAngle[i]), 0f, Mathf.Sin(_streakAngle[i]));
                Vector3 tangent = new Vector3(-radial.z, 0f, radial.x);
                Vector3 velocity = -radial * inflow + tangent * swirl * r * 0.35f;
                float dirDeg = Mathf.Atan2(velocity.z, velocity.x) * Mathf.Rad2Deg;

                SpriteRenderer sr = _streaks[i];
                sr.transform.localPosition = radial * r + Vector3.up * 0.04f;
                // Le sprite pointe vers +X ; SetFlat(angle) l'oriente vers (cos, 0, sin) de cet angle (comme ArcaneBurstVFX).
                FXSprites.SetFlat(sr, _streakLength[i] * Mathf.Lerp(0.8f, 1.3f, charge), dirDeg);
                float edgeFade = FXSprites.Smooth(Mathf.Clamp01((_pullRadius - r) / 0.8f)) * FXSprites.Smooth(Mathf.Clamp01((r - 0.2f) / 0.4f));
                float nearCenter = 1f - Mathf.Clamp01(r / _pullRadius);
                Color c = Color.Lerp(MagneticBogVFX.Gold, MagneticBogVFX.WhiteHot, nearCenter * 0.7f);
                sr.color = FXSprites.A(c, appear * edgeFade * Mathf.Lerp(0.45f, 0.95f, charge));
            }

            // 3. Fragments en orbite qui se resserrent et accélèrent, puis plongent au centre à l'implosion.
            orbitAngle += Mathf.Lerp(50f, 420f, charge * charge) * dt;
            float orbitRadius = _bogRadius * Mathf.Lerp(0.85f, 0.45f, charge * charge) * (1f - 0.9f * FXSprites.EaseOutCubic(implode));
            for (int i = 0; i < OrbitCount; i++)
            {
                float deg = (_orbitPhase[i] + orbitAngle) * Mathf.Deg2Rad;
                SpriteRenderer sr = _orbits[i];
                sr.transform.localPosition = new Vector3(Mathf.Cos(deg), 0f, Mathf.Sin(deg)) * orbitRadius
                    + Vector3.up * (0.08f + 0.06f * Mathf.Sin(t * 5f + i));
                float pop = FXSprites.EaseOutBack(Mathf.Clamp01((t - 0.05f * i) / 0.25f), 1.8f);
                FXSprites.SetFlat(sr, _orbitSize[i] * pop * (1f - 0.5f * implode), _orbitSpin[i] + t * 160f);
                Color c = Color.Lerp(MagneticBogVFX.Amber, MagneticBogVFX.Gold, charge);
                c = Color.Lerp(c, MagneticBogVFX.WhiteHot, 0.6f * pulse + implode);
                sr.color = FXSprites.A(c, 0.92f);
            }

            // 4. Cœur : deux étoiles contrarotatives qui grossissent avec la charge, battent, puis se contractent.
            float coreSize = Mathf.Lerp(0.7f, 1.7f, charge) * (1f + 0.22f * pulse) * Mathf.Lerp(1f, 0.45f, FXSprites.EaseOutCubic(implode));
            float coreGrow = FXSprites.EaseOutBack(Mathf.Clamp01(t / 0.3f), 1.4f);
            FXSprites.SetFlat(_coreA, coreSize * coreGrow, coreSpin + t * Mathf.Lerp(40f, 200f, charge));
            FXSprites.SetFlat(_coreB, coreSize * 1.25f * coreGrow, coreSpin + 22f - t * Mathf.Lerp(30f, 150f, charge));
            _coreA.color = FXSprites.A(Color.Lerp(MagneticBogVFX.Gold, MagneticBogVFX.WhiteHot, 0.25f + 0.5f * pulse + implode), 1f);
            _coreB.color = FXSprites.A(Color.Lerp(MagneticBogVFX.Amber, MagneticBogVFX.Gold, charge), 0.75f);

            yield return null;
        }

        _co = null;
        _onComplete?.Invoke(this);
    }
}
