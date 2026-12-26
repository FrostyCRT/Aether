---
name: project-parchment-label-style
description: "Texte des boutons parchemin = style commun ParchmentLabel (brun sans contour noir / crème sur parchemin éteint opaque), validé 2026-12-24"
metadata:
  node_type: memory
  type: project
  originSessionId: 80655685-e4db-4523-80e1-833c4210ddca
  modified: 2026-12-24T16:22:09.150Z
---

Depuis le 2026-12-24, tous les boutons en parchemin du menu passent par `ParchmentLabel` (Assets/Game/Scripts/UI/ParchmentLabel.cs) : actif = brun #2E2216 SANS contour, dilate 0,06, espacement +5 ; inactif = parchemin éteint opaque #7E766C + texte crème #FFF3DA à fin contour brun.

**Why:** l'utilisateur trouvait le texte illisible (« les lettres sont très proches, surtout en noir ») ; cause = contour noir 0,2 du matériau par défaut de Bangers. 17 variantes testées en jeu avec mesure de contraste ; il a validé l'extension à tous les boutons parchemin.

**How to apply:** tout nouveau bouton parchemin doit utiliser `ParchmentLabel.Prepare/Apply` (et `DisabledTint` pour l'état inactif), pas une couleur de texte posée à la main ni le parchemin à 50 % de transparence. Voir aussi [[feedback-no-justified-text]].
