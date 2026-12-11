---
name: project-code-audit-next
description: "Audit du code (demandé le 2026-12-06) : rapport livré le 2026-12-06, corrections lot par lot à valider par l'utilisateur"
metadata:
  node_type: memory
  type: project
  originSessionId: f44a3547-d69e-4611-8648-6d34ee36031e
  modified: 2026-12-06T13:52:10.046Z
---

Le 2026-12-06, l'utilisateur a demandé : « inspecter tous les codes et leur propreté [...] comme si le code venait d'une
équipe professionnelle », et « prend le plus de temps que possible pour que tout soit parfait ».

**État (2026-12-06)** : AUDIT TERMINÉ. Lots A, C, B faits et testés en jeu (détail dans NOTES.md) ; lot D volontairement NON fait (fusion d'utilitaires, découpage GameUI, allègement des commentaires datés : risque > gain avant la sortie, ne le relancer que s'il le demande). Historique : RAPPORT livré dans la conversation (rien modifié). Lots proposés : A bugs (compteurs VFX
Aura/Anneau jamais remis à zéro au changement de scène, visée auto limitée à 50 colliders, IgnoreLayerCollision qui
peut rester actif, File.Copy hors try dans SaveSystem.Load), B équité/perf (cadence dépendante des FPS = `_cooldownTimer
= 0f` dans 5 armes, double requête de voisins dans EnemyBase, grille spatiale qui grossit sans fin), C propreté (27
avertissements compilateur, code mort LOD Animator/teinte brûlure, commentaires EnemyKaiju, TutorialInfo/Readme),
D gros chantiers optionnels (doublons d'utilitaires, GameUI 4 735 lignes, commentaires-journaux ~15 % des lignes).
Points « à vérifier en jeu » : Échap pendant le délai entre 2 choix de niveau.

**How to apply:**
- Le 2026-12-06 il a dit « tu peux tout faire maintenant, je te fais confiance » pour l'audit (pas une permission générale).
- Méthode suivie : chaque lot : liste des changements, son accord, GetState avant tout Edit .cs, test EN JEU,
  note dans NOTES.md. Pas de proposition de commit sauf demande. Lien : [[feedback-commit-cadence]].
- Corriger la cadence (lot B) change l'équilibrage (≈ +5-10 % de tirs) : le lui signaler.
