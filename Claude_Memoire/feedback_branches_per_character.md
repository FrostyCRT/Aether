---
name: feedback_branches_per_character
description: L'arbre de compétences reste par personnage ; la Réputation est le tronc commun. Ne jamais mettre les branches en commun
metadata:
  type: feedback
---

Chaque branche de l'arbre appartient à son personnage (Guerrier = Aether, Gardien = Kael, Fantôme = Lyra) et ne sert qu'à lui. Le 2026-12-07, j'ai rendu l'arbre partagé entre les héros pour qu'un nouveau héros ne reparte pas de zéro. L'utilisateur a refusé net : « les branches sont faites par personnages [...] la Réputation a été créée justement pour régler ce problème ». J'ai annulé le changement.

**Why:** l'identité de chaque héros passe par sa branche ; la Réputation (payée en éclats) est le bonus commun à tous les héros.

**How to apply:** pour qu'un nouveau héros ne reparte pas de zéro, chercher des solutions qui gardent les branches séparées, par exemple :
- un coup de pouce au déblocage ;
- un rattrapage de gains ;
- des conditions de victoire ;
- la Réputation.

Proposer avant de coder un changement de structure de la progression. Voir [[project_economy_targets]].

Solution retenue le 2026-12-07, choisie par l'utilisateur parmi mes propositions. Les trois aides ci-dessous ne remettent pas en cause les branches séparées :
- prix réduit (ex-« réduction de maître », nom refusé) : -25 % par autre héros qui a déjà le palier au même endroit de sa branche, jusqu'à -50 % ;
- victoires en Modéré du milieu de l'arbre valables avec n'importe quel héros ;
- rattrapage d'or : jusqu'à +50 % d'or selon le retard de la branche.
