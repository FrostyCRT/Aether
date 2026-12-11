---
name: project-deer-rig-limits
description: "Limites du squelette du Cerf (Deer.glb) pour toute nouvelle animation Blender — tête, gueule, poitrail"
metadata:
  node_type: memory
  type: project
  originSessionId: 8978aab1-77c2-4466-9c43-f560eb03f467
  modified: 2026-12-05T20:16:21.351Z
---

Constaté le 2026-12-05 (l'utilisateur a vu la tête du cerf « déformée » pendant un cabrage fait à la main) :
- la tête est pesée en partie sur Spine_4 et en partie sur Head : faire tourner Head seul la déforme ;
- l'os Chin n'a aucun sommet : la gueule ne peut pas s'ouvrir ;
- lever le haut des pattes avant de ~70° déchire le poitrail.

**Why:** les rotations ajoutées « à la main » sur ce rig cassent le maillage ; les poses de l'artiste (actions Idle, Jump, Run...) restent propres.

**How to apply:** pour toute animation du cerf, partir des poses de l'artiste et les mélanger (boss_anims_common.blend_pose / bake_pose), n'ajouter que de petits mouvements sur Spine_3 ou le bas des pattes, et vérifier en gros plan (rendu Blender qui suit la tête) AVANT de dire que c'est bon. Voir [[feedback-measure-ground-in-game]].
