using System;
using UnityEngine;

// AJOUTÉ (2026-12-26) - liste des bruitages du jeu, réglable dans l'éditeur sans toucher au code.
// Fichier unique : Assets/Resources/SfxBank.asset (chargé par Sfx au premier son).
// Menu « Aether/Sons/Mettre à jour la banque » : ajoute les sons manquants et range automatiquement les fichiers
// de Assets/Game/Audio/SFX dont le nom commence par l'identifiant (ex. « gem_1.wav », « gem_2.wav » -> gem).
[CreateAssetMenu(menuName = "Aether/Banque de sons", fileName = "SfxBank")]
public class SfxBank : ScriptableObject
{
    [Serializable]
    public class Entry
    {
        public string id;
        [Tooltip("Plusieurs fichiers = une variante tirée au hasard à chaque lecture")]
        public AudioClip[] clips = new AudioClip[0];
        [Range(0f, 2f)] public float volume = 0.8f;
        [Range(0f, 0.3f)] public float volumeVariation = 0.05f;
        [Range(0.25f, 2f)] public float pitch = 1f;
        [Range(0f, 0.3f)] public float pitchVariation = 0.05f;
        [Tooltip("Nombre maximal de lectures simultanées de ce son")]
        [Range(1, 16)] public int maxVoices = 4;
        [Tooltip("Délai minimal entre deux lectures (secondes)")]
        [Range(0f, 1f)] public float cooldown = 0.03f;
        [Tooltip("0 = décor, 1 = normal, 2 = important, 3 = alerte (passe toujours devant)")]
        [Range(0, 3)] public int importance = 1;
        [Tooltip("Son de combat : baissé pendant le choix de cartes")]
        public bool combat = true;
        [Tooltip("Placé à gauche / droite selon la position à l'écran")]
        public bool stereoByPosition = true;
        [Tooltip("Hauteur qui MONTE à chaque lecture rapprochée (demi-tons par pas, 0 = désactivé)")]
        [Range(0f, 3f)] public float chainSemitones = 0f;
        [Range(1, 24)] public int chainMaxSteps = 12;
        [Tooltip("Temps sans lecture au bout duquel la montée repart du bas")]
        [Range(0.1f, 3f)] public float chainResetTime = 0.6f;
    }

    public Entry[] entries = new Entry[0];
}
