using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

// AJOUTÉ (2026-12-26) - gestionnaire central des bruitages : Sfx.Play(SfxId.Gem, position).
// - nombre de voix limité par son (les lectures en trop sont ignorées) et délai minimal entre deux mêmes sons ;
// - légère variation de hauteur et de volume à chaque lecture ;
// - un son qui se répète vite est atténué (20 gemmes d'affilée ne sont pas 20 fois plus fortes) ;
// - montée de hauteur optionnelle sur les lectures rapprochées (gemmes) ;
// - priorités : quand toutes les voix sont prises, un son plus important prend la place d'un moins important ;
// - sons de combat (et musique) baissés pendant le choix de cartes (SetCombatDuck) ;
// - tout sort par le groupe SFX du mélangeur, donc par le réglage « Volume des effets ».
// Un son sans fichier dans la banque est simplement muet (aucune erreur).
public static class SfxId
{
    public const string Gem = "gem", EnemyHit = "enemy_hit", EnemyDeath = "enemy_death", EliteDeath = "elite_death";
    public const string PlayerHit = "player_hit", LevelUp = "level_up", CardAppear = "card_appear", CardHover = "card_hover";
    public const string CardPick = "card_pick", CardPickBig = "card_pick_big", Dodge = "dodge", BaseShot = "base_shot";
    public const string Absorb = "absorb", Nova = "nova", Dash = "dash", Ultimate = "ultimate", PlayerDeath = "player_death";
    public const string Victory = "victory", Defeat = "defeat", BossWarning = "boss_warning";
    public const string ChestSpawn = "chest_spawn", ChestOpen = "chest_open", Gold = "gold";

    // ordre et réglages de départ utilisés par le menu « Mettre à jour la banque » pour les sons pas encore présents
    // (id, volume, voix max, délai, importance, combat, montée en demi-tons)
    public static readonly (string id, float vol, int voices, float cd, int imp, bool combat, float chain)[] Defaults =
    {
        (Gem,         0.45f, 4, 0.035f, 0, true,  1f),
        (EnemyHit,    0.35f, 5, 0.03f,  0, true,  0f),
        (EnemyDeath,  0.45f, 5, 0.035f, 1, true,  0f),
        (EliteDeath,  0.8f,  2, 0.1f,   2, true,  0f),
        (PlayerHit,   0.9f,  1, 0.25f,  3, true,  0f),
        (LevelUp,     0.8f,  1, 0.5f,   2, false, 0f),
        (CardAppear,  0.5f,  3, 0.05f,  1, false, 0f),
        (CardHover,   0.25f, 1, 0.06f,  1, false, 0f),
        (CardPick,    0.8f,  1, 0.2f,   2, false, 0f),
        (CardPickBig, 0.9f,  1, 0.2f,   2, false, 0f),
        (Dodge,       0.5f,  1, 0.3f,   1, false, 0f),
        (BaseShot,    0.25f, 3, 0.06f,  0, true,  0f),
        (Absorb,      0.6f,  3, 0.05f,  2, true,  0f),
        (Nova,        1f,    1, 0.3f,   2, true,  0f),
        (Dash,        0.6f,  1, 0.15f,  1, true,  0f),
        (Ultimate,    1f,    1, 0.5f,   3, true,  0f),
        (PlayerDeath, 1f,    1, 1f,     3, false, 0f),
        (Victory,     0.9f,  1, 1f,     3, false, 0f),
        (Defeat,      0.9f,  1, 1f,     3, false, 0f),
        (BossWarning, 1f,    1, 2f,     3, true,  0f),
        (ChestSpawn,  0.8f,  1, 0.5f,   2, true,  0f),
        (ChestOpen,   0.9f,  1, 0.5f,   2, false, 0f),
        (Gold,        0.4f,  3, 0.05f,  0, true,  0.5f),
    };
}

public static class Sfx
{
    private const int PoolSize = 32;
    private const float DuckLevel = 0.35f, DuckSpeed = 4f;
    private const float RepeatHalfLife = 0.25f, RepeatMinGain = 0.3f;

    private class Voice
    {
        public AudioSource src;
        public SfxBank.Entry entry;
        public float baseVolume, startTime;
    }

    private class State { public float lastPlay = -99f, density, lastChain = -99f; public int chainStep; }

    private static bool _init;
    private static Dictionary<string, SfxBank.Entry> _entries;
    private static readonly Dictionary<string, State> _states = new Dictionary<string, State>();
    private static Voice[] _voices;
    private static float _duck = 1f, _duckTarget = 1f;
    private static Runner _runner;
    // compteurs de lectures réelles / ignorées par son (vérification en jeu)
    public static readonly Dictionary<string, int> DebugPlayed = new Dictionary<string, int>(), DebugSkipped = new Dictionary<string, int>();
    private static void Count(Dictionary<string, int> d, string id) { d.TryGetValue(id, out int n); d[id] = n + 1; }

    public static void Play(string id) => PlayInternal(id, null, 1f, 1f);
    public static void Play(string id, Vector3 worldPos) => PlayInternal(id, worldPos, 1f, 1f);
    public static void Play(string id, Vector3 worldPos, float volumeScale, float pitchScale = 1f) => PlayInternal(id, worldPos, volumeScale, pitchScale);
    public static void PlayUI(string id, float volumeScale = 1f, float pitchScale = 1f) => PlayInternal(id, null, volumeScale, pitchScale);

    // son d'interface joué après un délai en temps réel (cascade d'apparition des cartes, jeu en pause)
    public static void PlayUIDelayed(string id, float delay, float pitchScale = 1f)
    {
        if (!Application.isPlaying) return;
        if (!_init) Init();
        if (delay <= 0f) { PlayUI(id, 1f, pitchScale); return; }
        _runner.StartCoroutine(Delayed(id, delay, pitchScale));
    }

    private static System.Collections.IEnumerator Delayed(string id, float delay, float pitchScale)
    {
        yield return new WaitForSecondsRealtime(delay);
        PlayUI(id, 1f, pitchScale);
    }

    // choix de cartes : sons de combat et musique baissés (les sons d'interface restent nets)
    public static void SetCombatDuck(bool on)
    {
        _duckTarget = on ? DuckLevel : 1f;
        SettingsApplier.SetMusicDuck(on);
    }

    public static void ResetAll()
    {
        _duck = _duckTarget = 1f;
        _states.Clear();
        if (_voices != null) foreach (Voice v in _voices) if (v.src != null) v.src.Stop();
    }

    private static void PlayInternal(string id, Vector3? worldPos, float volumeScale, float pitchScale)
    {
        if (!Application.isPlaying || string.IsNullOrEmpty(id)) return;
        if (!_init) Init();
        if (_entries == null || !_entries.TryGetValue(id, out SfxBank.Entry e) || e.clips == null || e.clips.Length == 0) return;

        float now = Time.unscaledTime;
        if (!_states.TryGetValue(id, out State st)) { st = new State(); _states[id] = st; }
        if (now - st.lastPlay < e.cooldown) { Count(DebugSkipped, id); return; }

        // voix de ce son déjà toutes prises : on ignore (sauf alerte, qui remplace la plus ancienne)
        int active = 0; Voice oldestSame = null;
        foreach (Voice v in _voices)
            if (v.src.isPlaying && v.entry == e) { active++; if (oldestSame == null || v.startTime < oldestSame.startTime) oldestSame = v; }
        Voice voice = null;
        if (active >= e.maxVoices)
        {
            if (e.importance < 3) { Count(DebugSkipped, id); return; }
            voice = oldestSame;
        }
        if (voice == null) voice = FindFreeVoice(e.importance);
        if (voice == null) return;

        AudioClip clip = e.clips[e.clips.Length == 1 ? 0 : Random.Range(0, e.clips.Length)];
        if (clip == null) return;

        // atténuation des répétitions rapides
        st.density = st.density * Mathf.Pow(0.5f, (now - st.lastPlay) / RepeatHalfLife) + 1f;
        float repeatGain = Mathf.Max(RepeatMinGain, 1f / Mathf.Sqrt(st.density));
        st.lastPlay = now;

        // montée de hauteur (gemmes)
        float chainPitch = 1f;
        if (e.chainSemitones > 0f)
        {
            st.chainStep = now - st.lastChain > e.chainResetTime ? 0 : Mathf.Min(st.chainStep + 1, e.chainMaxSteps);
            st.lastChain = now;
            chainPitch = Mathf.Pow(2f, st.chainStep * e.chainSemitones / 12f);
        }

        AudioSource s = voice.src;
        s.Stop();
        s.clip = clip;
        s.pitch = e.pitch * pitchScale * chainPitch * (1f + Random.Range(-e.pitchVariation, e.pitchVariation));
        voice.baseVolume = e.volume * volumeScale * repeatGain * (1f + Random.Range(-e.volumeVariation, e.volumeVariation));
        s.volume = voice.baseVolume * (e.combat ? _duck : 1f);
        s.panStereo = (worldPos.HasValue && e.stereoByPosition) ? PanFor(worldPos.Value) : 0f;
        s.priority = 200 - e.importance * 50;
        voice.entry = e;
        voice.startTime = now;
        s.Play();
        Count(DebugPlayed, id);
    }

    private static Voice FindFreeVoice(int importance)
    {
        Voice weakest = null;
        foreach (Voice v in _voices)
        {
            if (!v.src.isPlaying) return v;
            if (weakest == null || v.entry.importance < weakest.entry.importance
                || (v.entry.importance == weakest.entry.importance && v.startTime < weakest.startTime))
                weakest = v;
        }
        return weakest != null && weakest.entry.importance <= importance ? weakest : null;
    }

    private static float PanFor(Vector3 worldPos)
    {
        Camera cam = Camera.main;
        if (cam == null) return 0f;
        float x = cam.WorldToViewportPoint(worldPos).x;
        return Mathf.Clamp((x - 0.5f) * 0.7f, -0.45f, 0.45f);
    }

    private static void Init()
    {
        _init = true;
        SfxBank bank = Resources.Load<SfxBank>("SfxBank");
        _entries = new Dictionary<string, SfxBank.Entry>();
        if (bank != null) foreach (SfxBank.Entry e in bank.entries) if (e != null && !string.IsNullOrEmpty(e.id)) _entries[e.id] = e;

        AudioMixerGroup group = null;
        AudioMixer mixer = Resources.Load<AudioMixer>("MainMixer");
        if (mixer != null) { AudioMixerGroup[] g = mixer.FindMatchingGroups("SFX"); if (g.Length > 0) group = g[0]; }

        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
        GameObject go = new GameObject("[Sfx]");
        Object.DontDestroyOnLoad(go);
        _runner = go.AddComponent<Runner>();
        _voices = new Voice[PoolSize];
        for (int i = 0; i < PoolSize; i++)
        {
            AudioSource s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            s.outputAudioMixerGroup = group;
            _voices[i] = new Voice { src = s };
        }
    }

    // jamais de baisse qui survit à un changement de scène
    private static void OnSceneLoaded(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m) { _duck = _duckTarget = 1f; }

    // remise à zéro à chaque entrée en Play (le rechargement de domaine peut être désactivé dans l'éditeur)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _init = false; _entries = null; _voices = null; _runner = null;
        _duck = _duckTarget = 1f; _states.Clear(); DebugPlayed.Clear(); DebugSkipped.Clear();
    }

    private class Runner : MonoBehaviour
    {
        private void Update()
        {
            if (Mathf.Approximately(_duck, _duckTarget)) return;
            _duck = Mathf.MoveTowards(_duck, _duckTarget, Time.unscaledDeltaTime * DuckSpeed);
            foreach (Voice v in _voices)
                if (v.src.isPlaying && v.entry != null && v.entry.combat) v.src.volume = v.baseVolume * _duck;
        }
    }
}
