# Inventaire des sons — Aether Storm Survivor (2026-12-26)

> **Mise à jour du 2026-12-26 (soir)** :
> - le gestionnaire de la section 2 est FAIT et les 23 sons de priorité 1 sont branchés, avec des sons provisoires ;
> - pas de pack payant : l'utilisateur cherche les sons lui-même ;
> - état détaillé, procédure et suite : **`SONS_REPRISE.md`**.

## 1. Ce qui existe déjà
- **Musiques** : menu, 3 musiques de partie, 1 seule musique pour les 3 boss (`Game/Audio/Musiques`).
- **Bruitages** : 1 seul fichier (`SFX/Gentle_water_magic...mp3`), **utilisé nulle part**. Le jeu est donc muet.
- **Déjà prêt dans le code** :
  - mélangeur audio `MainMixer` avec un groupe SFX ;
  - réglage « Volume des effets » dans les Paramètres, déjà branché ;
  - emplacements vides pour le son du dash (`PlayerController._dashSound`), le cri des boss (`BossBase._roarClip`, joué
    par `BossIntro`) et le palier max d'une carte (`UpgradeUI._maxTierSfx`).

## 2. Le système à construire d'abord (indispensable pour un survivor)
Un gestionnaire central `Sfx.Play("nom", position)`. Il doit :
- **limiter le nombre de voix par son** : par exemple 6 coups d'arme en même temps au maximum, les suivants sont
  ignorés. Sans ça, 200 ennemis touchés = bouillie sonore ;
- **imposer un délai minimal** entre deux mêmes sons (par exemple 40 ms pour les gemmes) ;
- **varier légèrement la hauteur et le volume** à chaque lecture (±5 %), pour que la répétition ne soit pas machinale ;
- **atténuer un son qui se répète** (les 20 gemmes d'affilée ne doivent pas être 20 fois plus fortes) ;
- **gérer les priorités** : un danger (boss, zone au sol) passe toujours devant un tir du joueur ;
- **baisser la musique et les sons de combat** pendant le choix de cartes ;
- tout passer par le groupe SFX du mélangeur, donc par le réglage de volume existant ;
- **rendre les sons ajustables sans code** : une liste (nom, fichiers, volume, voix max, délai), modifiable dans
  l'éditeur.

## 3. Liste des sons, par priorité

### Priorité 1 : le cœur du ressenti (à faire en premier, ~20 sons)
| # | Moment | Remarque |
|---|---|---|
| 1 | Ramassage de gemme d'XP | Le son le plus entendu du jeu. Court, cristallin, hauteur qui MONTE si on en ramasse plusieurs à la suite (la « gamme » de Vampire Survivors) |
| 2 | Ennemi touché | Très court et sourd. Fortement limité en nombre |
| 3 | Ennemi tué | Petit « pop » ; variante plus grosse pour les élites |
| 4 | Héros touché | Net, reconnaissable entre mille (c'est une alerte) |
| 5 | Niveau supérieur | Montée lumineuse, joue pendant l'apparition du panneau |
| 6 | Apparition des cartes | Léger « fwip » par carte, en cascade |
| 7 | Survol d'une carte | Très discret |
| 8 | Choix d'une carte | Validation satisfaisante. Variante plus riche pour un palier max ou une fusion |
| 9 | « Esquive ! » après le choix | Léger souffle argenté |
| 10 | Tir de base (cristal d'Aether) | Doux : il joue tout le temps |
| 11 | Absorption d'un projectile | Le son signature du jeu |
| 12 | Nova | Grosse onde, grave + aigu cristallin |
| 13 | Dash | Souffle rapide (emplacement déjà prévu) |
| 14 | Ultime | Le son le plus imposant côté joueur |
| 15 | Mort du héros | Coupure, grave |
| 16 | Victoire | Petite fanfare (2-3 s) |
| 17 | Défaite | Accord descendant |
| 18 | Alerte « Boss en approche » | Grave, menaçant (10 s avant) |
| 19 | Coffre de boss : apparition / ouverture | Récompense festive |
| 20 | Pièces d'or ramassées | Différent des gemmes |

### Priorité 2 : armes et sorts (~20 sons)
| Personnage / source | Sons |
|---|---|
| Aether | Boule de feu (lancer + explosion) |
| Kael | Aura de mana (bourdonnement léger en boucle, très bas), onde de choc de l'aura, bouclier de Mana (blocage, recharge) |
| Lyra | Dagues (lancer, limité), Clone (apparition + explosion) |
| Communs | Pierres runiques (passage, limité), Chaîne de foudre (crépitement), Marécage (flaque qui apparaît), Orbe de cristal (rebond) |
| Fusions (6) | Une variante plus riche du son de base, pas un son entièrement nouveau |
| Héros | Surpuissance (activation + fin), Second Souffle, soin reçu |

### Priorité 3 : ennemis, boss et événements (~20 sons)
| Source | Sons |
|---|---|
| Tireurs / Bulbes | Tir ennemi (distinct du joueur, plus « sale ») |
| Golems / tanks | Pas lourds (rares), impact |
| Boss 1 Dragon | Cri (emplacement prévu), morsure, souffle ou attaque, mort |
| Boss 2 Cerf | Brame (cri), charge, mort |
| Boss 3 Lotus | Cri, Frappe, Onde, Implosion (aspiration puis explosion), jaillissement, mort |
| Zones au sol (rouge) | Un son d'avertissement commun : le joueur doit l'associer au danger |
| Événements | Éclipse (début / fin), Gobelin doré (apparition, fuite, mort + pluie d'or), Tempête de cristaux (météores), Nuit des Éclats |
| Défi réussi en partie | Tampon + petit carillon |

### Priorité 4 : menus (~12 sons)
| Moment | Remarque |
|---|---|
| Survol d'un bouton | Très discret, sinon agaçant |
| Clic / onglet | Papier ou parchemin (cohérent avec les boutons) |
| Maintien pour acheter | Son qui MONTE avec la barre, puis s'arrête si on relâche |
| Achat (impact de la lumière) | Le moment de récompense : carillon + éclat |
| Achat au dernier palier / déblocage de personnage | Version plus grande |
| Pas assez d'or | Petit refus discret |
| Ouverture du Grimoire / d'une fiche | Page qui tourne |
| Bouton Jouer | Départ affirmé |
| Compteur d'or qui défile (fin de partie) | Pièces en rafale, atténuées |

**Total : environ 70 sons.** Avec les variantes (2-4 par son fréquent), cela fait ~120 à 150 fichiers.

## 4. Où trouver les sons
| Source | Avantages | Inconvénients |
|---|---|---|
| **Pack payant cohérent** (Asset Store, itch.io : « fantasy magic spells », « RPG UI ») | Style homogène, licence commerciale claire, rapide | 20-60 € par pack |
| **Sonniss GDC Bundle** (gratuit, plusieurs dizaines de Go) | Gratuit, usage commercial autorisé, qualité pro | Énorme à trier |
| **Kenney** (gratuit, domaine public) | Parfait pour l'interface | Peu de magie |
| **Freesound** (filtre CC0) | Tout existe | Qualité et style inégaux, vérifier chaque licence |
| **Générateur de sons par IA** | Sur mesure | Vérifier la licence commerciale ; résultat inégal |

**Recommandation** :
- **1 pack de magie fantasy** comme base, pour que tout sonne pareil ;
- **Kenney ou un pack d'interface** pour les menus ;
- **Sonniss** pour combler les trous (impacts, monstres) ;
- garder un fichier `SFX/LICENCES.md` qui note la source de chaque son (indispensable pour Steam).

## 5. Ordre de travail proposé
1. Construire le gestionnaire de sons (section 2) et le brancher sur les ~20 sons de priorité 1, avec des sons
   provisoires si besoin.
2. Tester une vraie partie de 15 min en écoutant : volume, fatigue, lisibilité des dangers.
3. Priorités 2, 3 et 4.
4. Réglage final des volumes (mixage) en jeu, avec la musique.
