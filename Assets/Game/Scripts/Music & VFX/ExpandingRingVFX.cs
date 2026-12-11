using UnityEngine;
using System.Collections;
using System.Collections.Generic;

// AJOUTE - petit effet visuel procedural (aucun asset requis) : un anneau qui
// s'agrandit du centre vers un rayon cible en s'estompant, pour materialiser une
// zone d'effet (explosion, future aura, etc.) en attendant de vraies particules
// dediees. Utilise un LineRenderer forme en cercle plutot qu'un sprite/particule,
// donc fonctionne immediatement sans configuration prealable dans l'Inspector.
//
// HYPOTHESE - suppose que le sol du jeu est le plan XZ (Y = hauteur), coherent
// avec le reste du code vu jusqu'ici (direction.y = 0f partout). Si le jeu est
// en vue 2D pure (plan XY), dis-le-moi et j'adapte DrawCircle().
//
// MODIFIE (2026-10-07, retour utilisateur : "les FPS baissent tout au long de la game... toujours une perte de
// fps [au combat de boss], c'est pas normal si il n'y a plus que le boss") - ce fichier n'avait JAMAIS reçu le
// correctif anti-churn déjà appliqué à ses cousins ImpactSparkVFX/LightningBoltVFX (retour utilisateur antérieur,
// "je passe de 240 à 40 FPS" avec la Foudre en boucle, cause = Instantiate/Destroy + new Material() à chaque
// appel). Spawn() faisait exactement la même chose : un GameObject + un LineRenderer + un new Material(Shader.
// Find(...)) RECRÉÉS à chaque appel, jamais réutilisés, détruits ~0,2-0,6s plus tard. Cet effet est appelé en
// continu pendant un combat de boss (repositionnement/implosion de BossCorruptedSource toutes les quelques
// secondes PENDANT TOUTE LA DURÉE du combat, chaque projectile ennemi qui touche le joueur, chaque gemme d'XP
// ramassée...) - du vrai CHURN d'objets/matériaux qui dure du début à la fin d'une run, pas du tout lié au
// nombre d'ennemis à l'écran à un instant donné. Repris sur le même modèle que LightningBoltVFX : pool statique
// de Runner réutilisés (SetActive au lieu de Destroy) + UN SEUL Material partagé (jamais recréé) + plafond dur
// de rayons simultanés.
public static class ExpandingRingVFX
{
    private const int MaxConcurrent = 60;

    private static Material _material;
    private static readonly Stack<ExpandingRingRunner> _pool = new Stack<ExpandingRingRunner>();
    private static int _activeCount = 0;

    // CORRIGÉ (2026-12-06, audit) - un anneau encore affiché au changement de scène est détruit sans repasser par
    // ReturnToPool : le compteur ne redescendait jamais et, après quelques parties, plus aucun anneau ne s'affichait.
    // Même remise à zéro que ImpactSparkVFX.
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
        _activeCount = 0;
        _pool.Clear();
    }

    private static Material GetMaterial()
    {
        if (_material == null)
            _material = new Material(Shader.Find("Sprites/Default"));
        return _material;
    }

    public static void Spawn(Vector3 position, float targetRadius, Color color, float duration)
    {
        if (_activeCount >= MaxConcurrent) return;

        ExpandingRingRunner runner = _pool.Count > 0 ? _pool.Pop() : null;
        if (runner == null)
        {
            GameObject go = new GameObject("ExpandingRingVFX");
            runner = go.AddComponent<ExpandingRingRunner>();
        }
        else
        {
            runner.gameObject.SetActive(true);
        }

        _activeCount++;
        runner.Play(position, targetRadius, color, GetMaterial(), duration, ReturnToPool);
    }

    private static void ReturnToPool(ExpandingRingRunner runner)
    {
        _activeCount = Mathf.Max(0, _activeCount - 1);
        runner.gameObject.SetActive(false);
        _pool.Push(runner);
    }
}

// MODIFIÉ (2026-12-11, retour utilisateur sur l'anneau d'arrivée des boss : « prefab simple, rends-le plus beau et plus
// fluide fondu », puis « tu peux faire ces recommandations ») - le cercle en trait fin (LineRenderer, couleur unie, fondu
// linéaire) est remplacé par le rendu de l'onde de choc (ShockwaveVFX) : front net + traînée douce + halo, extension en
// ease-out, fondu lissé. Même API, même pool, mêmes tailles/couleurs/durées chez tous les appelants (impacts de tirs
// ennemis, Dash, bouclier de mana, gemmes d'XP, portail d'invocation, jaillissement et Implosion du boss 3).
public class ExpandingRingRunner : MonoBehaviour
{
    private SpriteRenderer _wave, _edge;
    private System.Action<ExpandingRingRunner> _onComplete;
    private Coroutine _co;

    public void Play(Vector3 center, float targetRadius, Color baseColor, Material material, float duration, System.Action<ExpandingRingRunner> onComplete)
    {
        _onComplete = onComplete;
        transform.position = center;

        if (_wave == null)
        {
            LineRenderer old = GetComponent<LineRenderer>();
            if (old != null) old.enabled = false;
            _wave = FXSprites.MakeRenderer(transform, "Wave", ShockwaveVFX.WaveSprite, 18, 0f);
            _edge = FXSprites.MakeRenderer(transform, "Edge", ShockwaveVFX.EdgeSprite, 19, 0.01f);
        }

        if (_co != null) StopCoroutine(_co);
        _co = StartCoroutine(Animate(targetRadius, baseColor, Mathf.Max(0.05f, duration)));
    }

    private IEnumerator Animate(float targetRadius, Color baseColor, float duration)
    {
        Color edgeColor = Color.Lerp(baseColor, Color.white, 0.55f);
        edgeColor.a = baseColor.a;
        float elapsed = 0f;
        Apply(targetRadius * 0.08f, baseColor, edgeColor, 0f);

        while (elapsed < duration)
        {
            elapsed += BossIntro.DeltaTime;   // temps réel pendant le gel de l'arrivée d'un boss, sinon Time.deltaTime
            float t = Mathf.Clamp01(elapsed / duration);
            float r = Mathf.Lerp(targetRadius * 0.08f, targetRadius, FXSprites.EaseOutCubic(t));
            float fadeIn = FXSprites.Smooth(Mathf.Clamp01(elapsed / Mathf.Min(0.06f, duration * 0.2f)));
            Apply(r, baseColor, edgeColor, fadeIn * Mathf.Pow(1f - t, 1.6f));
            yield return null;
        }

        Apply(0.01f, baseColor, edgeColor, 0f);
        _co = null;
        _onComplete?.Invoke(this);
    }

    private void Apply(float radius, Color baseColor, Color edgeColor, float alpha)
    {
        float diameter = Mathf.Max(0.01f, radius * 2f / ShockwaveVFX.SpriteFront);
        FXSprites.SetFlat(_wave, diameter, 0f);
        FXSprites.SetFlat(_edge, diameter, 0f);
        _wave.color = FXSprites.A(baseColor, baseColor.a * alpha * 0.85f);
        _edge.color = FXSprites.A(edgeColor, edgeColor.a * alpha);
    }
}
