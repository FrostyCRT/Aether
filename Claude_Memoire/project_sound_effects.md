---
name: project_sound_effects
description: Chantier des effets sonores (2026-12-26) — système Sfx fait, 23 sons provisoires, pas de pack payant, doc de reprise SONS_REPRISE.md
metadata:
  type: project
---

Le jeu était muet. Le 2026-12-26 :
- gestionnaire central `Sfx` + banque `Resources/SfxBank.asset` + menu « Aether/Sons/Mettre à jour la banque » ;
- 23 sons de priorité 1 branchés, avec des sons provisoires synthétisés.

L'utilisateur **refuse d'acheter un pack** : il cherche les sons gratuits lui-même. Claude les traite (ffmpeg :
silence, volume perçu, mono), les intègre, teste en jeu et tient `Audio/SFX/LICENCES.md`.

Question en attente : installer Stable Audio Open (génération locale, licence commerciale à revérifier) ou
commencer par sa recherche de sons.

**Why:** les sons sont la priorité n°1 de l'analyse du 2026-12-25 (6,5/10 sans son).

**How to apply:**
- reprendre depuis `SONS_REPRISE.md` (projet) ;
- ne pas proposer de pack payant ;
- rappeler que Claude ne peut pas écouter : le jugement à l'oreille revient à l'utilisateur.

Voir [[project_audit_version_finale]], [[feedback_no_edit_in_play]].
