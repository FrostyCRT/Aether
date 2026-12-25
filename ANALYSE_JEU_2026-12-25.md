# Analyse complète d'Aether Storm Survivor (2026-12-25)

Comparaison avec les références du genre : Vampire Survivors, Halls of Torment, Brotato, 20 Minutes Till Dawn,
HoloCure, Deep Rock Galactic: Survivor, Soulstone Survivors.

## 0. Ce qui a été mesuré pour cette analyse
- **3 parties complètes de 15 min en Modéré**, une par héros, jouées par un « bot » : il se déplace, fuit les ennemis,
  ramasse les gemmes et le coffre, choisit des cartes au hasard (fusion en priorité). Il n'utilise ni le dash, ni
  l'Ultime, ni le Clone.
- Tous les arbres sont achetés dans la sauvegarde de test. Immortalité de test activée : on compte les « morts évitées ».
- Contrôle visuel : menu, partie à 4, 7, 10 et 13 min, Apocalyptique.
- Relecture du code : 246 scripts, environ 75 000 lignes.

| | Aether | Kael | Lyra |
|---|---|---|---|
| Niveau final | 25 | 24 | 25 |
| Éliminations | 5 241 | 4 826 | 4 907 |
| Boss 1 (Dragon) | ~112 s | 48 s | 48 s |
| Boss 2 (Cerf) | ~76 s | 62 s | 98 s |
| Morts évitées (bot sans esquive) | 742 | 1 315 | 1 547 |
| Erreurs console | 0 | 0 | 0 |

## 1. Verdict global
**Le jeu est solide, propre et stable, mais il n'est pas encore « excellent » au sens des meilleurs du genre.**
Ses points faibles ne sont pas des bugs. Ce sont :
1. l'absence de sons ;
2. un manque de variété dans les choix en cours de partie ;
3. une seule carte, plate et vide ;
4. l'identité des héros enfermée derrière l'arbre.

Note honnête aujourd'hui :
- **6,5/10** en l'état, sans sons ;
- **7,5/10** avec de bons sons ;
- **8+/10** possible si on ajoute de la variété de cartes et une vraie carte.

Pour comparer : Vampire Survivors, Halls of Torment et Brotato sont à 9+, mais avec des années de contenu.

## 2. Ce qui est au niveau (et parfois au-dessus)
- **Stabilité** : 3 parties complètes, 0 erreur, 0 avertissement. Le code est très commenté, sans TODO oublié.
  Les valeurs globales sont remises à zéro entre les parties. C'est rare pour un jeu indé de cette taille.
- **Finition des menus** : traduction en 11 langues, manette complète (curseur, icônes, vibrations), Grimoire,
  didacticiel, défis horaires, écrans de fin validés. Beaucoup de survivors sortis sur Steam en ont moins.
- **Lisibilité en combat** :
  - grammaire visuelle stricte : rouge = danger au sol, anneaux = attaques ennemies, cristal = joueur ;
  - ordre d'affichage : projectiles ennemis au-dessus de tout ;
  - alerte 10 s avant chaque boss.
  C'est le niveau de Halls of Torment.
- **Boss** : 3 boss avec arrivée, cri, attaques expliquées et mort en morceaux. Les survivors ont souvent des boss qui
  ne sont que « un gros ennemi » ; ici ce sont de vrais combats. C'est un vrai point fort.
- **Événements de partie** : Éclipse, Gobelin doré, Tempête de cristaux, Nuit des Éclats. Ils cassent la monotonie du
  milieu de partie, le défaut n°1 du genre.
- **Esquive après un choix de carte** : bonne idée, mieux pensée que l'invincibilité de la plupart des jeux.
- **Économie de la méta-progression** : calculée (cibles de 30-40 parties par branche, rendement décroissant des kills).
  On sent la réflexion.

## 3. Bugs : y en a-t-il 0 ?
- **Aucun bug bloquant trouvé** pendant les 3 parties complètes et la partie Apocalyptique, et 0 erreur console.
  Les bugs de cette session (Nova, onde de l'aura, zone de clic) sont corrigés et mesurés.
- **Honnêtement, je ne peux pas garantir 0 bug.** Un bot ne teste ni le dash, ni l'Ultime, ni le Clone, ni toutes les
  combinaisons de fusions, ni les modes Sans fin, Ruée, Titans et Escarmouche.
- **Reste à tester en vraie partie** (déjà noté) :
  - explosion du Clone ;
  - zones agrandies du boss 3 ;
  - remplacement des Bulbes ;
  - fusion pierres runiques + foudre ;
  - Surpuissance avec Ultime ;
  - liste de la fusion dans le « i » de Cadence ;
  - Gobelin doré non repoussé par l'onde de l'aura.
- **Avant la sortie (bloquant)** :
  - `SaveSystem.FreshSaveOnNewBuild = true` effacerait la sauvegarde des joueurs à chaque mise à jour ;
  - companyName = « DefaultCompany » : le dossier de sauvegarde Windows portera ce nom, et le changer plus tard perd
    les sauvegardes ;
  - IL2CPP non activé ;
  - 18 `Debug.Log` non protégés (petit coût en build) ;
  - Steam non branché (succès, Cloud).
- **Recommandation** : 2-3 personnes extérieures qui jouent 5 parties chacune trouveront plus de bugs qu'un bot. C'est
  ce que font tous les studios avant une démo.

## 4. Équilibrage entre les personnages
- **Les dégâts sont équilibrés** : à 10 % près en éliminations et niveaux, et des temps de boss comparables.
  C'est un bon résultat.
- **La survie est très différente.** Sans esquiver, Lyra encaisse deux fois plus de coups mortels qu'Aether.
  - C'est voulu (assassin fragile qui doit utiliser son dash), mais à vérifier en vrai : si un bon joueur trouve Lyra
    beaucoup plus dure, il faudra un petit coup de pouce (PV ou durée d'invulnérabilité du dash).
  - Aether est le plus confortable : c'est bien pour le héros de départ.
- **Pic de difficulté vers 2:00** : Kael et Lyra tombent à 1 PV vers 2:00 (mais le bot n'esquive pas). À surveiller chez
  un débutant : c'est le moment où on décide de rejouer ou non.
- **De 12:00 à 15:00**, les trois héros sont submergés, comme voulu dans le genre (final intense).
- **Gros problème d'identité** : en début de méta-progression, les héros se ressemblent trop.
  - Aether ne se distingue que par sa Boule de feu.
  - Le Clone de Lyra (sa signature) est le dernier nœud de l'arbre (120 000 or).
  - Dans les meilleurs jeux (HoloCure, 20MTD, Brotato), chaque héros est différent **dès la 1re partie** et
    l'arbre ne fait que l'améliorer.
  - **Recommandation forte** : donner la signature de chaque héros dès le départ, en version faible, et mettre dans
    l'arbre seulement les améliorations.

## 5. Méta-progression
**Bon** : Réputation commune + branche par héros, aides entre héros, défis horaires, Grimoire qui récompense la
découverte, économie calculée.

**À améliorer** :
- **Choix « verticaux » uniquement** : on achète tout dans l'ordre, on ne choisit jamais. Hades, Halls of Torment et
  Brotato donnent des choix (A ou B, objets à équiper). Résultat ici : une fois la branche finie, il n'y a plus de
  raison de jouer ce héros.
- **Longue traîne sans objectif** : après environ 40 parties par héros, que reste-t-il ? Les références ont des centaines
  de succès, des déblocages d'armes et des « malédictions » volontaires pour plus de récompense.
- **Peu de déblocages de contenu** : la progression donne des stats, rarement de nouvelles cartes ou armes. Or c'est
  LE moteur de Vampire Survivors (« qu'est-ce que je vais débloquer ensuite ? »).
- **21 skins prévus, 0 faits** : soit les faire, soit retirer le système pour la sortie.

## 6. Contenu et rejouabilité (le plus gros écart avec les leaders)
| | Aether Storm | Référence du genre |
|---|---|---|
| Cartes / niveaux | 1 (3 ambiances) | 20MTD : 4, Halls of Torment : 5+, VS : 15+ |
| Ennemis | 6 types + 3 boss | 15-40 types |
| Choix par héros | 9 cartes, 6 fusions | VS : ~50 armes + 20 passifs ; HoT : armes + objets + traits |
| Passifs universels | Dégâts, Cadence, Soin | vitesse, aimant, armure, chance, zone, durée, PV… |
| Relancer / bannir / passer | aucun | standard partout depuis 2022 |

Conséquences :
- après 5-10 parties, on a vu toutes les combinaisons ;
- le bot finit **sans aucune fusion** en choisissant au hasard : les fusions demandent un choix précis, ce qui est bien,
  mais un débutant risque de ne jamais les découvrir ;
- sans « relancer » ni « bannir », une mauvaise série de cartes ne se rattrape pas.

**Recommandations, par rapport coût / effet** :
1. **Relancer / Bannir / Passer** : peu de code, gros effet ressenti. Ce peut être une récompense de l'arbre ou de la
   Réputation.
2. **4 à 6 passifs universels** (vitesse, aimant, armure, zone, durée, chance) : multiplie les combinaisons sans
   nouveau modèle 3D.
3. **2-3 nouveaux types d'ennemis** : par exemple un chargeur, un ennemi qui se divise, un ennemi qui soigne les autres.
4. **Une 2e carte** : déjà prévu.

## 7. Graphismes et modélisation
**Bon** :
- héros et boss propres, animés, lisibles de dessus ;
- effets cohérents entre eux, plus aucune forme Unity de base ;
- interface soignée (parchemin, polices, contraste mesuré) ;
- l'ambiance de nuit Apocalyptique est réussie.

**À améliorer** :
- **Le sol est la plus grosse faiblesse visuelle** : texture d'herbe peinte, plate, et décor trop rare. L'arène paraît
  vide et toutes les minutes se ressemblent. Déjà prévu.
- **Flaques du Marécage** : disques marron simples, en dessous du reste des effets.
- **Nombres de dégâts** : en fin de partie ils couvrent la horde (capture 13:00). Les références les réduisent, les
  regroupent ou laissent les couper. Recommandation : option « Nombres de dégâts : tous / gros coups / aucun ».
- **Écart de style** entre les illustrations des menus (peinture détaillée, style anime) et le jeu (3D simple). Ça passe,
  mais la page Steam devra montrer surtout le jeu, sinon les joueurs seront déçus.

## 8. Originalité
**Points originaux** :
- le système de Cristal (absorber un projectile pour déclencher une Nova) : défense qui devient attaque, rare dans
  le genre ;
- la Cadence et ses liens entre sorts ;
- l'esquive après un choix de carte ;
- les événements (Éclipse, Nuit des Éclats) ;
- des boss avec de vraies phases.

**Moins original** : le thème (fantasy, cristaux, dragon, cerf) est classique et ne se démarque pas sur une page Steam.

**Recommandation** : mettre en avant l'**absorption de projectiles**, c'est l'accroche du jeu. Une phrase type :
« Les tirs ennemis sont tes munitions ». Construire le trailer autour.

## 9. Ressenti (« juice »)
- **Pas de sons du tout** : c'est de loin le manque n°1. Dans un survivor, le son des gemmes, des coups et du niveau
  supérieur fait la moitié du plaisir (le « ding » de Vampire Survivors). Sans sons, le jeu paraît vide même quand tout
  le reste est bon.
- **Une seule musique pour les 3 boss.**
- **Pas d'option pour réduire les secousses et les flashs** (accessibilité, demandée par Steam Deck et la presse).

## 10. Priorités recommandées (ordre conseillé)
1. **Sons** : coups, gemmes, niveau supérieur, absorption et Nova, boss, interface.
2. **Bloquants de sortie** : FreshSaveOnNewBuild, companyName (avant toute sortie publique), IL2CPP, Debug.Log.
3. **Tests par 2-3 vrais joueurs** + la liste « à tester en vraie partie ».
4. **Signature de chaque héros dès la 1re partie**.
5. **Relancer / Bannir / Passer** + **4-6 passifs universels**.
6. **Carte** : sol plus riche, puis une 2e carte.
7. **Option des nombres de dégâts** et **option secousses/flashs**.
8. 2-3 nouveaux ennemis, une musique par boss, choix dans l'arbre, succès Steam.
9. Skins : les faire ou retirer le système.

Avec les points 1 à 5, le jeu serait une démo Steam (Next Fest) solide. Avec 6 à 8, une sortie en accès anticipé
crédible face à la concurrence.
