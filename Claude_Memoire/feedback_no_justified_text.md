---
name: feedback_no_justified_text
description: Plus de texte justifié dans le jeu (2026-12-07) : toutes les descriptions alignées à gauche
metadata:
  type: feedback
---

Le 2026-12-07, l'utilisateur ne comprenait pas pourquoi certaines descriptions étaient justifiées et d'autres non. La règle venait de sa demande du 2026-10-26 : justifier à partir de 3 lignes. Il a choisi ma recommandation, tout aligner à gauche. Le réglage est `TextBalancer.JustifyEnabled = false`.

**Why:** dans des colonnes étroites, le justifié crée des trous entre les mots, et un format qui dépend de la longueur du texte paraît incohérent.

**How to apply:** ne pas remettre de justifié, ni pour un nouveau texte ni à l'échelle du jeu, sans demande explicite.
