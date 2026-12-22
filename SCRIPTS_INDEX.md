# Index des scripts — Aether Storm Survivor

Ce fichier est un **index de repérage rapide** : pour chaque script C# du projet, une ou deux lignes qui disent ce qu'il EST (type de composant) et ce qu'il FAIT. Ce n'est pas une documentation exhaustive.

- Pour l'historique détaillé session par session (pourquoi tel choix, quels bugs ont été corrigés, quelles valeurs ont été réglées à la main) : **`NOTES.md`**, la source la plus à jour.
- Pour la vue d'ensemble du design du jeu et l'état d'avancement (personnages, armes, modes, progression méta, ce qui reste à faire) : **`AETHER_STORM_SURVIVOR_PROJECT_COMPLET_V16.md`** (remis à jour le 2026-12-11, version V16 - le nom du fichier suit maintenant le numéro de version). En cas de doute, `NOTES.md` fait foi.
- Pour la liste des bugs / points à régler avant la sortie et leur avancement : **`AUDIT_VERSION_FINALE.md`**. Pour tout ce qui reste à modéliser en 3D (skins compris) et les sons manquants : **`A_MODELISER_3D.md`**.

*Index vérifié le 2026-12-11 contre les fichiers réels : tous les scripts du jeu y figurent (ajoutés depuis le 2026-11-22 : effets en 3D, Lotus de la Source, ordre d'affichage, onde de choc, indicateur de ralentissement, importeurs Blender...).*

## Comment naviguer

- **UI en général** : commence par `GameUI.cs` (le plus gros fichier, le plus central : HUD, grille d'armes du menu Pause ET de Victoire/Défaite, écrans de fin). `UpgradeSlotRefs.cs` référence les éléments internes des 2 prefabs de carte d'arme (`UpgradeSlot` pour le menu Pause, `UpgradeGridSlot` pour Victoire/Défaite) que `GameUI.ConfigureBuildGridSlot` remplit.
- **Armes** : commence par `WeaponBase.cs` (attaque de base, héritée par la plupart des mécaniques d'upgrade). `UpgradeData.cs` décrit chaque carte d'amélioration (ScriptableObject) et sait comment l'appliquer.
- **Système de Fusion** : `WeaponFusion*.cs` (les 6 armes fusionnées) + les champs `FusionSource1`/`FusionSource2`/`ApplyFusionResult` de `UpgradeData.cs` + la disposition visuelle dédiée dans `UpgradeSlotRefs.cs` (icône de fusion, 2 icônes sources, séparateur, "+").
- **Ennemis / Boss** : `EnemyBase.cs` (stats communes, brûlure, ralentissement) et `BossBase.cs` (charge télégraphiée, musique dédiée) sont les classes de base ; les autres n'en héritent que pour leur pattern spécifique.
- **Paramètres** : `GameSettings.cs` (valeurs) + `InputBindings.cs`/`GameInput.cs` (touches) sont la donnée ; `SettingsApplier.cs` l'applique en jeu, `SettingsPage.cs`/`SettingsRow.cs`/`SettingsSchema.cs` construisent la page.
- **Menu principal / méta-progression** : `MainMenuManager.cs` (onglets), `MetaProgressionManager.cs` (or, éclats, déblocages, sauvegarde — via `SaveSystem.cs`), `LevelUpManager.cs` (choix de cartes en run).

---

## Systems (`Assets/Game/Scripts/Systems`)

| Script | Rôle |
|---|---|
| `BossCameraZoom.cs` | Singleton qui dézoome/rezoome la caméra virtuelle Cinemachine pendant un combat de boss (transition douce vers une taille cible). |
| `BoundaryDecorationPlacer.cs` | Outil de scène (`[ContextMenu]`) qui parsème des arbres/rochers en bordure de map, avec échelle et espacement minimum aléatoires mais déterministes par catégorie. |
| `DamageNumberSpawner.cs` | Singleton qui spawne les nombres de dégâts flottants via l'`ObjectPool`, fusionne les coups rapprochés sur une même cible et respecte les réglages Paramètres (dégâts infligés/subis affichés ou non). |
| `DebugCheats.cs` | Raccourcis clavier DEBUG uniquement (inactifs hors éditeur/build dev) : F1-F3 sauter à un boss, F4 donner tout le build sauf fusions, F5 forcer un level-up, F6/F7 invincibilité joueur/ennemis, F8/F9/F11 faire apparaître une gemme petite/moyenne/grande, F12 vider les ennemis. |
| `GameManager.cs` | Singleton central d'une run : état Game Over/Pause, spawn du personnage sélectionné (avec son skin), chrono, compteur de kills/boss. |
| `DevOnly.cs` | Classe statique (2026-10-19) : point d'appel unique pour cacher un objet hors éditeur/build dev (`Application.isEditor \|\| Debug.isDebugBuild`) - utilisé par les 3 boutons de debug du jeu (Réputation, Personnages, Compétences), 2 d'entre eux restaient visibles en version release avant cette passe. |
| `DifficultyTiers.cs` | Classe statique (2026-10-19) : les 3 paliers de difficulté du mode Classique (Modéré/Violent/Apocalyptique, persisté par `PlayerPrefs`) - taille de carte, PV/dégâts ennemis, plafonds de spawn, Or/Éclats, nombre de décors de bordure. |
| `GameModes.cs` | Classe statique : définit les modes de jeu (Classique/Sans fin/Ruée de boss, + Titans conservé mais retiré de la sélection via `IsShippable` depuis le 2026-10-19), leurs règles d'échelle et si les fusions sont activées pour ce mode. (2026-11-14) Mode Escarmouche : chrono compressé ×3 (`ScaledRunSeconds`), boss, Frénésie (`FrenzyActive`), coffre (`BossChestPicks`) ; `UsesDifficultyTier` ; ordre du sélecteur (`SelectorOrder`). |
| `Grimoire.cs` | (2026-11-15) Classe statique : règles du Grimoire (découverte = carte choisie / fusion obtenue / boss battu ; prime 5 / 15 / 20 éclats ; identifiants `card:` / `fusion:` / `boss:`), appelée par `LevelUpManager` et `BossBase`, enregistre via `MetaProgressionManager.RegisterDiscovery`. (2026-11-15, suite) Plus d'annonce en jeu : Grimoire passif, on découvre ses entrées en le rouvrant. |
| `GameSceneSettingsApplier.cs` | Applique le réglage Ombres (Paramètres) à la lumière directionnelle de la scène Game au démarrage. |
| `InfiniteDecorStreamer.cs` | Décor de bordure du palier Violent (tunnel infini sur X) : génère/retire arbres et rochers par tronçons le long des murs, au fil des déplacements du joueur. |
| `LevelUpManager.cs` | Singleton qui gère les niveaux d'upgrade obtenus, présente les 3 cartes de choix (`UpgradeUI`) à chaque montée de niveau, garantit l'apparition de l'arme exclusive du personnage tôt dans la run. Retient aussi le total des bonus « Dégâts+ » / « Cadence+ » pris (`DamageBonusTotal` / `FireRateBonusTotal`), pour qu'ils soient additifs et identiques sur toutes les armes. Depuis le 2026-10-19, `GrantFreePicks(int)` accorde des paliers directement (coffre de boss), sans passer par l'XP. Bref temps fort jouable (0,3 s) avant l'ouverture des cartes : `LevelUpAscensionVFX` depuis le 2026-10-29 (remplace l'anneau doré). |
| `BossArena.cs` | (2026-12-22) Arène de boss en Modéré / Violent : rocs sortis de terre autour du héros à l'arrivée du boss, retombent à sa mort ; la zone de jeu devient l'arène (`MapBoundaryUtils.SetArena`). |
| `MapBoundaryUtils.cs` | Classe statique utilitaire : borne une position à la zone de jeu carrée (ou à l'arène de boss quand elle est active, `SetArena` / `ClearArena`). `ZoneHalfSize` n'est plus une constante depuis le 2026-10-19 (varie selon le palier de difficulté du Classique, fixée une fois par `GameManager.Awake()`) ; l'ancienne copie imbriquée dans `WaveManager` a été supprimée (doublon, voir `AUDIT_VERSION_FINALE.md` §10). |
| `MetaProgressionManager.cs` | Singleton persistant (`DontDestroyOnLoad`) : progression méta complète — Or/Éclats, sauvegarde (`SaveSystem`), déblocage de personnages, bonus de Réputation, aperçu du prochain palier pour le Game Over. (2026-11-12/13) `CalculateEclatsEarned` rend le détail par source ; éclats de survie 2 toutes les 45 s (`EclatsPerTick`, `EclatsTickSeconds`) ; Cadence de l'arbre sur toutes les armes de tir (`CadenceMultiplier`). |
| `ObjectPool.cs` | Singleton générique de pooling d'objets par tag (ennemis, projectiles, VFX...), pré-instanciés à taille fixe. |
| `SaveSystem.cs` | Classe statique : lecture/écriture de `save.json` (+ backup automatique), avec `SuppressWrites` pour tester sans toucher à la vraie sauvegarde. |
| `SkinCatalog.cs` | ScriptableObject : catalogue des skins de personnage (Classique=Or / Prestige=Éclats), un skin = une ligne éditable dans l'Inspector, aucun code à toucher pour en ajouter un. |
| `WaveManager.cs` | Singleton pilotant l'apparition des 3 boss classiques (ou la logique Sans fin/Ruée de boss/Titans selon le mode courant). La densité d'ennemis est réglée par les phases de l'`EnemySpawner` ; `WaveManager` n'y ajoute que la montée du mode Sans fin après 15 min (cadence jusqu'à 0,3 s, plafond 160 → 200). |
| `XPGem.cs` | Ancienne gemme d'XP en GameObject. **Remplacée le 2026-10-28 par `XPGemField`** (gemmes = données) ; voir ce script avant d'y toucher. |
| `XPGemField.cs` | Singleton (2026-10-28) : TOUTES les gemmes d'XP de la partie, gérées comme des données (un tableau, un seul maillage trié, seules les gemmes à l'écran dessinées, traînées réutilisées). Aucun plafond ni fusion de gemmes (choix de l'utilisateur), aimant passif conservé. 2 500 gemmes au sol : 114 → 233 images/s. `DebugClear()` / `Count` pour les sondes de test. |
| `XPGemSpawner.cs` | Singleton : calcule combien/quelles gemmes (10/20/50) spawner à la mort d'un ennemi, reporte le reste < 10 sur la mort suivante (aucune XP perdue), gère le rayon d'attraction global (débloqué niveau 3). Atterrissage toujours aplati au sol (`GemLandY=0`, 2026-10-23) plutôt que sur la position racine de l'ennemi mort - certains ennemis ont une racine haute (pose VAT), leurs gemmes flottaient sinon. La gerbe de gemmes (`SpawnBossGemBurst`) ne sert plus qu'aux mini-boss invoqués depuis le 2026-10-19 (un vrai boss fait apparaître un `BossChest`, voir Weapons). |
| `XPSystem.cs` | Singleton : XP courante, formule de niveau (`baseXP × niveau²`, baseXP=70 depuis le 2026-10-21 - était `55 × niveau^1,5`), déclenche les montées de niveau. |
| `BossIntro.cs` | (2026-11-21) **Arrivée des boss** : gel de 1,5 s, bandes de cinéma, liseré rouge, cri du boss (`BossBase._roarClip`). Piloté par `WaveManager.BossArrivalRoutine` (fondu de la musique, gel, `MusicStarter.PlayNow`). `BossIntro.DeltaTime` : temps réel pendant le gel pour les effets d'arrivée, la secousse et le zoom. |
| `GoldenGoblinEvent.cs` | (2026-11-22) Événement **Gobelin doré** (2:30) : gobelin doré qui fuit 30 s (`EnemyShooter.UpdateGoldenFlee`), sème des pièces, +750 or s'il est tué (ligne sur l'écran de fin), redevient normal sinon. Cible prioritaire des armes à visée à moins de 10 m (`PriorityTarget`). Créé par `WaveManager.Start` (Classique, Sans fin) ; `DebugSpawnNow`. |
| `CrystalStormEvent.cs` | (2026-11-22) Événement **Tempête de cristaux** (13:30 → 14:45) : sceaux de cristal au sol puis météorites (15 % PV max au joueur, écrase les ennemis de la zone). Modèle : `Resources/CrystalStorm/Meteor` (sinon cristal construit par le code). Créé par `WaveManager.Start` ; `DebugStartNow`. |
| `NightOfShards.cs` | (2026-11-18) Événement **Éclipse** (nom joueur ; ex-« Nuit des Éclats ») : crée l'éclat à ramasser à 30-40 m (pilier, halo, flèche de bord d'écran), puis la nuit (éclairage, voile, dégâts ×1,25, ennemis ×1,4, XP ÷ 1,4, 1 éclat par 8 kills, bandeaux). Créé par `WaveManager.Start` ; moments et durées par mode ; `DebugSpawnNow` / `DebugStartNightNow` pour tester. Constantes en tête + `GameModes` (`Night…`). |
| `RenderPriority.cs` | (2026-11-27) Ordre d'affichage : ennemis sur le calque « EnemyVisual », projectiles ennemis sur « EnemyFX » (toujours visibles), redessinés par les Render Objects URP. |

## Player (`Assets/Game/Scripts/Player`)

| Script | Rôle |
|---|---|
| `CharacterIdentity.cs` | Composant minimal qui tague un prefab joueur avec son `CharacterType` (Aether/Kael/Lyra). |
| `CrystalSystem.cs` | Charges d'Ultime, absorption au Dash, Nova (dégâts + ralentissement de zone), scaling de l'Ulti dans le temps, soin de "Récupération" à l'absorption. `OverpowerBuff()` : Surpuissance dure **10 s** (5 s jusqu'au 2026-10-23). |
| `HealthSystem.cs` | PV du joueur, invincibilité (dash + externe), régénération/armure méta, retient la cause de mort pour le message de Game Over. (2026-11-12) Aucun coup ne retire plus de 50 % des PV max (`MaxHitFraction`, après l'Armure). Fenêtre de dégâts de contact 0,8 s (3 coups max). |
| `ManaShield.cs` | Nœud capstone Gardien : bouclier à charges qui annule totalement un projectile ennemi et alimente le Cristal comme une absorption ; verrouillage temporaire si les charges tombent à 0. |
| `PlayerBuffs.cs` | Multiplicateur STATIQUE de dégâts sortants du joueur (`OutgoingDamageMultiplier` = Concentration × Surpuissance), lu par TOUTES les armes au moment des dégâts. Concentration est gérée ici ; Surpuissance est activée par `CrystalSystem` via `SetOverpowerActive`. |
| `PlayerController.cs` | Le plus gros script Player : déplacement, rotation, Dash (avec tout son VFX : silhouettes fantômes, squash & stretch), Clone spectral de Lyra, curseur, invincibilité temporaire externe. (2026-11-15) Lame fantôme (`DashBladeTick`) et explosion du Clone spectral (`CloneBurst`), branche Fantôme. |
| `StartingUpgradeGranter.cs` | Composant vidé de son contenu — les armes exclusives ne s'équipent plus au spawn (passent par les cartes de level-up), laissé en place pour ne pas casser les prefabs. |
| `SlowIndicatorFX.cs` | (2026-12-10) Indicateur de ralentissement du héros (Lotus, araignée) : 3 chevrons violets qui descendent en fondu, ajouté à la volée par `PlayerController.ApplyTemporarySlow`. |

## Enemies (`Assets/Game/Scripts/Enemies`)

| Script | Rôle |
|---|---|
| `BossBase.cs` | Classe de base de tous les boss : PV/dégâts, charge télégraphiée (zone rouge au sol), musique dédiée, visuel de charge de mana, rotation vers la cible (suit le Clone de Lyra s'il existe). |
| `BossBodyShape.cs` | (2026-10-27) Hitbox des boss calée sur le modèle animé : plusieurs volumes qui suivent les os (le Boss 3 serpent avait une capsule posée en travers de son corps, le Boss 1 une boîte de 10 m de haut). |
| `BossCorruptedSource.cs` | Boss 3 (hérite `BossBase`) : serpent ancré à son rift, machine à séquence d'attaques (Pulse de cristaux, Frappe, Onde de corruption, Invocation, Implosion), une seule attaque active à la fois. |
| `BossDeer.cs` | Boss 2 (hérite `BossBase`) : Cerf — saut d'attaque, spirale de projectiles, régénération, 2 phases (rage sous 30% PV). |
| `EnemyBase.cs` | Classe de base de tous les ennemis normaux : PV, dégâts de contact, drops (XP/or), scaling de difficulté, système de Brûlure (palier 3 Fireball), flag "vole" (immunité Boue). |
| `EnemyBulb.cs` | Ennemi tireur FIXE (hérite `EnemyBase`) : ne bouge jamais, crache un éventail de projectiles à cadence lente une fois la cible à portée. |
| `EnemyCorruptedWeaver.cs` | Ennemi additionnel palier 8 min (hérite `EnemyBase`) : saut vers une position figée avec ralentissement à l'atterrissage. |
| `EnemyProjectile.cs` | Projectile tiré par un ennemi/boss shooter : vol en ligne droite, portée max, dégâts au joueur (fenêtre anti-cumul), cause de mort « boss » ou « horde » transmise par `Init`. |
| `EnemyShooter.cs` | Ennemi tireur mobile (hérite `EnemyBase`) : garde ses distances (fuit si trop proche, se positionne à portée préférée) et tire. |
| `EnemySpatialGrid.cs` | Classe statique : grille spatiale des ennemis actifs (séparation entre ennemis sans appel physique par ennemi) ; `Count` = nombre d'ennemis normaux actifs, lu par `EnemySpawner`. |
| `EnemySpawner.cs` | Fait apparaître les ennemis normaux. **Seule référence de la densité** : 6 phases réglables dans l'Inspector (scène Game, liste « Phases De Jeu » : plafond, ennemis par vague, cadence), calées sur `GameManager.RunTimer`, + paliers de composition (types d'ennemis, multiplicateur de PV). (2026-11-15) `KeepSpawnDistance` : un ennemi tiré hors des murs (tunnel Violent, boîte Apocalyptique) n'est plus recollé au mur à côté du joueur mais repoussé le long de l'axe libre ; rampe de PV de début de partie aussi en Violent (x0,85 jusqu'à 6 min). |
| `EnemyTank.cs` | Ennemi "costaud" basique — hérite entièrement de `EnemyBase` sans rien ajouter (juste des stats différentes sur son prefab). |
| `LotusSourceFX.cs` | (2026-11-26) Mise en scène visuelle du boss 3 (Lotus de la Source) : apparition de la mare, respiration des pétales, cœur de cristal. |
| `BossCameraTilt.cs` | (2026-11-26) Redresse légèrement la vue d'un boss debout pour qu'on le lise de dessus (caméra à 65°). |

## Weapons (`Assets/Game/Scripts/Weapons`)

| Script | Rôle |
|---|---|
| `EnemyLayers.cs` | Classe statique : masque de couche « Enemy » partagé par toutes les recherches d'ennemis des armes (évite que gemmes/décor remplissent les tampons de détection). |
| `BouncingOrbProjectile.cs` | Instance poolée de l'Orbe Rebondissant : rebondit indéfiniment sur les bords de l'écran visible, traverse les ennemis sans se détruire. |
| `LightningBoltVFX.cs` | Utilitaire statique : dessine les éclairs visibles (ricochet + flash d'impact) de la Foudre et de ses fusions, avec un pool interne de `LineRenderer` pour éviter le churn d'objets à haute fréquence. |
| `LightningChainUtility.cs` | Algorithme statique de chaîne de foudre (saut d'ennemi en ennemi, dégâts dégressifs), extrait de `WeaponLightningChain` pour être réutilisé tel quel par les fusions qui ajoutent la foudre. |
| `MudPuddleZone.cs` | Instance poolée d'une flaque de Boue : ralentissement + DPS léger aux ennemis (et boss) dans son rayon pendant sa durée de vie. |
| `BossChest.cs` | Instance poolée (2026-10-19) : coffre qui apparaît à la mort d'un vrai boss (remplace le burst d'XP) - pop d'apparition, bob/rotation en attendant, ramassage par trigger (hitstop + `ExpandingRingVFX`) qui accorde `LevelUpManager.GrantFreePicks(2)`. (2026-11-15) `Init(groundY, picks, sizeScale)` : coffre d'un écho de La Source = 1 seul niveau, taille x0,75 (`BossBase.MiniBossChestPicks`). |
| `OrbitalProjectile.cs` | Un éclat en orbite autour du joueur (Orbitaux) : dégâts de contact avec cooldown par ennemi. |
| `ProjectileBasic.cs` | Projectile générique de l'attaque de base et de plusieurs armes : portée, fragmentation à l'impact, perforation, Brûlure, Ricochet (fusion Lames Ricochet). (2026-11-15) `SetBoomerang(owner, outDistance)` : demi-tour puis retour au lanceur, perforation et cibles remises à zéro. |
| `WeaponAura.cs` | Champ de dégâts/ralentissement continu autour du joueur (anneau visuel procédural en `LineRenderer`). |
| `WeaponBase.cs` | Attaque de base commune à tous les personnages : tir automatique vers l'ennemi le plus proche détecté, gère Double Tir et les modificateurs de dégâts/cadence des upgrades. |
| `WeaponBouncingOrb.cs` | Orbe Rebondissant : crée/gère les instances de `BouncingOrbProjectile`. |
| `WeaponFireball.cs` | Boule de feu (Aether) : explosion garantie à l'impact, palier 2 = dégâts, palier 3 = Brûlure. |
| `WeaponFusionCursedSwamp.cs` | Fusion **Tourbière Magnétique** (Boue + Foudre, ex-« Marécage Maudit », refaite le 2026-10-27, id conservé) : le seul contrôle de foule du jeu. Des tourbières électrisées apparaissent sur les groupes d'ennemis, les ASPIRENT pendant leur charge (`EnemyBase.PullTowards`) puis déchargent. Visuel : `MagneticBogVFX`. |
| `WeaponFusionManaVortex.cs` | Fusion **Couronne Prismatique** (Aura + Orbitaux, Kael, ex-« Vortex de Mana », refaite le 2026-10-27, id conservé) : les cristaux des Orbitaux (un de plus) sont reliés par des rayons de lumière qui brûlent et repoussent les ennemis, un rempart polygonal réglé avec A/E. Visuel : `PrismaticCrownVFX`. |
| `WeaponFusionMudOrb.cs` | Fusion **Sillage Boueux** (Orbe rebondissant + Boue, universelle) : les orbes rebondissent sur les bords de l'écran et laissent un sillage de flaques de Boue. Passe du 2026-10-28 : orbes dessinés en propre (plus de `BouncingOrbProjectile`), orbes qui ne longent plus un bord, puissance mesurée. Visuel : `MudWakeVFX`. |
| `WeaponFusionRicochetBlades.cs` | Fusion **Valse des Lames** (Couteaux + Orbe rebondissant, Lyra, ex-« Lames Ricochet », refaite le 2026-10-27/28, id conservé) : salve en éventail de lames de cristal qui rebondissent 2 fois sur les bords de l'écran en grandissant puis reviennent vers le joueur ; les lames rattrapées chargent une salve circulaire « Kaléidoscope ». Visuel : `BladeWaltzVFX`. |
| `WeaponFusionScorchedEarth.cs` | Fusion **Pluie de Météores** (Boule de feu + Boue, universelle, ex-« Terre Calcinée », refondue le 2026-10-23, renommée le 2026-10-24, id conservé) : bombardement de météorites, jusqu'à 3 simultanées par salve sur des ennemis différents (nombre adaptatif, 1 seule contre un boss) : télégraphe au sol + chute visible (`GroundTelegraphFX`/`MeteorFallVFX`), déflagration (`FireExplosionVFX`) et cratère résiduel (`MudPuddleZone`). |
| `WeaponFusionThunderingOrbs.cs` | Fusion **Constellation Orageuse** (Orbitaux + Foudre, universelle, ex-« Orbes Foudroyants », refaite le 2026-10-27, id conservé) : les orbes IONISENT les ennemis (jusqu'à 3 charges), la Foudre vise d'abord les ionisés, et une Surcharge périodique frappe tous les ennemis ionisés le long d'un arbre d'éclairs. Visuel : `StormConstellationVFX`. |
| `WeaponLightningChain.cs` | Chaîne de Foudre : tir qui saute d'ennemi en ennemi (dégâts dégressifs par saut), utilise `LightningChainUtility`/`LightningBoltVFX` pour le rendu. |
| `WeaponMudPuddle.cs` | Boue : fait apparaître des flaques (`MudPuddleZone`) en anneau autour du joueur à intervalle régulier. |
| `WeaponOrbital.cs` | Orbitaux : éclats en orbite autour du joueur, rayon ajustable en jeu (touches A/E). |
| `WeaponShurikenBarrage.cs` | Salve de Couteaux (Lyra) : plusieurs couteaux tirés simultanément en éventail, perforation partagée entre eux. (2026-11-15) Refait : 0,8 salve/s, 150 dégâts, perforation 3, 3 couteaux de base (4 = paire centrale parallèle + ±18°), couteaux boomerang ; `FusionInheritedDamage` pour la fusion. |

## Data (`Assets/Game/Scripts/Data`)

| Script | Rôle |
|---|---|
| `UpgradeData.cs` | **Le cœur du système d'amélioration.** ScriptableObject décrivant une carte d'upgrade : type, valeurs par palier, branche/personnage, et — pour une Fusion — ses 2 armes sources + quel composant créer (`ApplyFusionResult`). Contient aussi `Apply()` (applique l'effet en jeu) et la logique de disponibilité (`IsAvailable`). |

## Challenge (`Assets/Game/Scripts/Challenge`)

| Script | Rôle |
|---|---|
| `ChallengeDatabase.cs` | Classe statique : liste des 12 défis (4 Facile / 4 Moyen / 4 Difficile - "Sans Cristal" repassé Moyen le 2026-11-07, jusqu'au boss 1), chacun avec id, nom, description, difficulté. |
| `ChallengeManager.cs` | Singleton (scène Game) : tire le défi de l'heure (UTC, anti-répétition), suit sa progression/échec en temps réel, calcule et applique la récompense en or. |

## Settings (`Assets/Game/Scripts/Settings`)

| Script | Rôle |
|---|---|
| `GameInput.cs` | Classe statique : point de lecture UNIQUE des commandes du joueur (`Held`/`Down`/`Move`) à travers `InputBindings`, clavier/souris (ancien Input Manager) + manette (nouvel Input System, `Gamepad.current`). Depuis le 2026-10-28 : `UsingGamepad` / `PadStyle` (Xbox, PlayStation, Switch), `PadAimDirection` (visée au stick droit), `PointerPosition` / `PointerClickDown` (vraie souris ou curseur de la manette), `BackDown` / `PadBackDown`, `PadLabel`, `PadDown`. |
| `GameSettings.cs` | Classe statique : table de toutes les clés de réglages (audio, affichage, graphismes, jeu, interface) avec valeurs par défaut, événement `Changed`, écriture PlayerPrefs différée. |
| `InputDeviceTracker.cs` | (2026-10-28) Objet persistant auto-créé : met à jour chaque image, avant tous les autres scripts, le dernier appareil utilisé (`GameInput.UsingGamepad` / `PadStyle`). La souris virtuelle de `PadCursor` ne compte pas comme une vraie souris. |
| `InputBindings.cs` | Classe statique : configuration des touches (2 emplacements par action), défauts AZERTY (QWERTY/ZQSD→WASD si Windows n'est pas en français), préréglages, détection de conflits (échange automatique). |
| `PadRumble.cs` | (2026-10-28) Vibrations de la manette : `PadRumble.Pulse(grave, aigu, durée)`, plusieurs secousses fusionnées, coupées hors partie, en pause et au changement de focus. Réglages Vibrations + Intensité. Branchées sur les coups reçus, le dash, l'Ultime, la mort et la mort des boss. |
| `SettingsAmbientFX.cs` | Ambiance procédurale du fond de la page Paramètres (lueurs de bougies/cristaux, poussière), respecte le réglage "Effets d'ambiance des menus". |
| `SettingsApplier.cs` | Singleton persistant auto-créé au boot : applique EN DIRECT tous les réglages (`GameSettings`) dans toutes les scènes — audio, affichage, résolution, V-Sync, FPS, qualité, ombres, pause au perte de focus. (2026-11-15) Fenêtré : formats 16:9 seulement (`WindowedResolutionKeys`) + « Espace de travail » (`WorkAreaKey`, plus grand 16:9 sous la barre des tâches, barre de titre comprise, mesuré par Win32) ; fenêtre glissée contre le haut de l'écran puis relâchée = Espace de travail (`UpdateWindowSnap`). |
| `SettingsDropdown.cs` | Liste déroulante générique utilisée par les lignes "Choix" de la page Paramètres (défilement à la molette au-delà de 8 valeurs). |
| `SettingsPage.cs` | Contrôleur de la page Paramètres : carrousel de catégories, construction des lignes depuis `SettingsSchema`, gère les fenêtres de confirmation (affichage, touche, reset). |
| `SettingsRow.cs` | Une ligne de la page Paramètres (curseur/interrupteur/choix/touche/préréglages) : un seul composant, n'active que les éléments de son type. |
| `SettingsSchema.cs` | Classe statique : définition des catégories et lignes de la page Paramètres (données pures, lues par `SettingsPage`). Contient aussi `SettingsStyle` (palette de couleurs de la page). |

## Localization (`Assets/Game/Scripts/Localization`)

| Script | Rôle |
|---|---|
| `Loc.cs` | Classe statique : langue courante (français, anglais, allemand, espagnol, portugais du Brésil, italien, polonais, russe, chinois simplifié, japonais, coréen ; réglage `GameSettings.Language`, défaut = langue de Windows, anglais si elle n'est pas gérée). Le TEXTE FRANÇAIS EST LA CLÉ : `Loc.T("Reprendre")`, `Loc.F("Niveau {0}", n)`, `Loc.Plural`. Pluriels selon la règle de chaque langue (3ᵉ forme polonaise et russe, singulier russe pour 21, 31…, pas d'accord en chinois, japonais, coréen). `Loc.Num(v, "0.#")` : nombre à virgule avec le séparateur décimal de la langue du jeu. Événement `Loc.Changed` pour le changement en direct. Clé absente → repli anglais puis français + avertissement console `[Loc] Traduction manquante (langue)` (une fois). |
| `LocTableEN.cs` | La table français → anglais : RÉFÉRENCE de la liste des clés (toute nouvelle clé s'ajoute ici d'abord, en fin de table). |
| `LocTableDE.cs` / `LocTableES.cs` / `LocTablePT.cs` / `LocTableIT.cs` / `LocTablePL.cs` / `LocTableRU.cs` / `LocTableZH.cs` / `LocTableJA.cs` / `LocTableKO.cs` | Tables allemande, espagnole, portugaise (Brésil), italienne, polonaise, russe, chinoise (simplifié), japonaise, coréenne. GÉNÉRÉES par `Tools/loc/langs.js build xx` depuis `Tools/loc/tr_xx.txt` (une ligne « numéro\| traduction » par entrée de `skeleton.txt`) : corriger dans le .txt puis régénérer. |
| `LocalizedText.cs` | Composant posé sur un texte FIXE : se retraduit au changement de langue sans écraser un texte réécrit par le code. Posé automatiquement au chargement de chaque scène sur tout texte dont le contenu est une clé de la table (`LocalizeTree`, les scènes ne sont pas modifiées) ; `LocalizedText.Attach(tmp)` pour les libellés fixes construits par code. |
| `LanguageFonts.cs` | Met en tête des polices de repli TMP celle de la langue courante (chinois / japonais / coréen : un même idéogramme n'a pas le même dessin en Chine et au Japon), au démarrage et à chaque changement de langue ; ordre d'origine remis en sortie de Play. |
| `CjkTextStyle.cs` | Pas d'italique en chinois, japonais ni coréen : les textes de scène en italique passent en droit dans ces langues (faux italique TMP illisible sur des idéogrammes), et retrouvent leur italique dans les autres langues. Suit les changements de langue en direct. |

Outils de vérification (Node, dossier `Tools/loc/`) : `check_keys.js` (tout littéral passé à `Loc.T/F/Plural` existe dans la table), `check_data.js` (textes stockés en données : compétences, défis, personnages, skins...), `scene_texts.js` (textes TMP des scènes/prefabs absents de la table ; ceux qui restent sont des textes de remplissage réécrits par le code), `apply.js` (remplacements exacts en lot depuis un JSON), `langs.js` (`skeleton` : liste numérotée des clés ; `build xx` : génère la table d'une langue ; `check` : contrôle toutes les tables — clés manquantes, trous {0}, balises, retours à la ligne), `fix.py` (corrige des lignes d'un tr_xx.txt). `langs.js check` contrôle aussi l'écriture : ponctuation chinoise (pas de — … “ ” + que Bangers dessinerait), mots russes mêlant lettres latines et cyrilliques, guillemets droits en russe.

Polices des langues hors alphabet latin (voir NOTES.md, session 2026-10-15) : `Tools/patch_bangers_cyrillic.py` ajoute le cyrillique à Bangers (lettres de Fira Sans Extra Condensed Black Italic remises aux proportions de Bangers, crénage compris) ; `Tools/build_language_fonts.py` réduit Noto Sans SC / JP / KR Black aux caractères chinois / japonais / coréens du jeu ET vérifie que chaque caractère de chaque langue est dessinable. Sources et licences OFL : `Tools/fonts/`.

## UI (`Assets/Game/Scripts/UI`)

| Script | Rôle |
|---|---|
| `AbandonConfirmReturnToPause.cs` | Posé sur la fenêtre de confirmation d'abandon : « Non » rouvre le menu Pause au lieu de laisser le jeu figé sans menu. |
| `AimReticle.cs` | (2026-10-29) Viseur affiché en partie quand la visée est manuelle : suit la souris, ou tourne autour du héros dans la direction du stick droit (manette). Caché en visée automatique, en pause et sur les panneaux. |
| `ButtonHoverFX.cs` | (2026-10-28) Posé tout seul sur chaque bouton du jeu (balayage léger) : petit grossissement au survol, enfoncement à l'appui, en temps réel. `Exclude` pour les boutons qui ont leur propre animation. |
| `CharacterAmbientFX.cs` | Ambiance magique procédurale de l'onglet Personnage (brume, bokeh, poussières, éclats), teintée à la couleur du personnage actif. |
| `CharacterInfoPanel.cs` | Remplit la fiche personnage de l'onglet Personnage (épithète, arme exclusive, progression réelle de l'arbre, parcours) — ne construit pas la hiérarchie. |
| `CharacterLockOverlay.cs` | Habillage visuel d'un personnage verrouillé (voile, chaînes, cadenas dans un médaillon), teinté à sa couleur. |
| `CharacterNameLight.cs` | Génère la "lumière" additive (halo, reflets, étincelles) derrière/sur le logo-nom d'un personnage, calculée depuis le logo affiché. |
| `CharacterSelectUI.cs` | Contrôleur de l'onglet Sélection de personnage : fond dédié par personnage, portrait, logo, verrouillage. (2026-11-12) `OnDisable` libère la transition coupée (flèches qui restaient bloquées). |
| `CustomCursor.cs` | Remplace le curseur système par le gantelet fantasy (`Resources/Cursor_Gauntlet`) via une Image UI qui suit la souris ; objet auto-créé dans toutes les scènes (comme `SettingsApplier`), masqué pendant le jeu actif et affiché sur les panneaux (pause/paramètres/level-up/Game Over) via `GameManager.NeedsCursor`. |
| `DamageNumber.cs` | Instance poolée d'un nombre de dégâts flottant (texte 3D, contour, montée + fondu). |
| `DifficultySelector.cs` | Sélecteur du palier de difficulté du Classique (2026-10-19), sous `GameModeSelector` dans l'onglet Jouer : rangée fixe de 3 boutons toujours cliquables (jamais verrouillé, contrairement au mode de jeu), visible seulement en Classique. |
| `DifficultyCarousel.cs` | (2026-10-20) Carrousel du palier de difficulté de la page Accueil (remplace `DifficultySelector`) : flèches, nom du palier, cadenas sur un palier pas encore débloqué (2026-10-29, règles dans `GameModes`), emplacement du futur diorama (dégradé de ciel teinté à la lumière du palier en attendant). |
| `GameModeSelector.cs` | Sélecteur de mode de jeu du menu principal (flèches, nom, description, record), verrouille JOUER si le mode choisi n'est pas débloqué. Saute les modes non commercialisés (`GameModes.IsShippable`) depuis le 2026-10-19. |
| `GameOverMessagePool.cs` | Classe statique : pool de messages contextuels de Game Over selon la cause de mort et le temps de survie (ton "dur mais motivant"). |
| `GameUI.cs` | **Le plus gros script UI.** HUD complet (vie/XP/boss/dash/ultime), grille d'armes 3×3 partagée par le menu Pause ET les écrans Victoire/Défaite (`ConfigureBuildGridSlot`, `PopulatePauseGrid`, `PopulateBuildGrid`), messages de fin de run, records. (2026-11-12) Écran de victoire : bandeau « Nouveau personnage débloqué » (`ShowUnlockChip`, `AddVictoryChip`) ; défi réussi en partie : texte vert + badge coché (`PlayChallengeSuccess`). |
| `GameFonts.cs` | (2026-10-25) Classe statique des deux polices : Bangers (titres, noms, boutons, chiffres) et Fira Sans SemiBold (`Body`, toutes les phrases), avec `ToBody` / `Outline` pour les textes créés en code. |
| `HintPill.cs` | (2026-10-25) Pastille sombre derrière un message de page (Réputation, Personnages), largeur calée sur le texte. |
| `HomeCommandPanelFX.cs` | (2026-10-20) Habille le panneau de commande de la page Accueil (mode, difficulté, Jouer) dans le même langage que la barre d'onglets. |
| `LastRunPanel.cs` | (2026-11-07) Carte « Dernière partie » en haut à gauche de la page Accueil (posée sur MenuPanel, construite par le code) : résultat, personnage/mode/palier/durée, or et éclats gagnés avec leur icône, barre de répartition de l'or (ennemis, survie, boss, victoire, défi), stats. Lit `SaveData.lastRun` (écrit par `MetaProgressionManager.SaveRunResults`). (2026-11-12) Bouton « Sources des éclats / de l'or » : la barre et la légende basculent entre les deux répartitions (`LastRunSummary.eclatsTime/Bosses/Victory`). |
| `HudBar.cs` | Une barre du HUD habillée (vie/boss/XP/esquive) : cadre, remplissage animé, traînée de dégâts, flash au coup reçu, pulsation vie basse. |
| `HudKeyLegend.cs` | Légende des touches à gauche du HUD (Dash/Ultime/Clone/Orbites/Pause), adaptative selon les compétences du personnage et les touches réellement assignées. |
| `HudSprites.cs` | Classe statique : génère en code tous les sprites du HUD (cadres biseautés, capsules, cœur, éclair, gemme, losange...) — zéro asset à importer. |
| `HudStyler.cs` | Pose sur l'objet `HUD` de la scène Game : construit et positionne tout le HUD au lancement selon ses champs Inspector (marges, tailles, palette de couleurs). |
| `MainMenuManager.cs` | Contrôleur des onglets du menu principal (Jouer/Personnages/Compétences/Réputation/Paramètres). LB/RB à la manette. Pose `MenuPageReveal` sur chaque page (2026-10-29). |
| `MenuBackgroundController.cs` | Fond de la page Accueil selon le personnage sélectionné ET la difficulté (2026-10-29 : Modéré = jour, Violent = crépuscule, Apocalyptique = nuit ; 6 emplacements, le nouveau fond apparaît en fondu par-dessus l'ancien), avec effet de vent procédural (shader `Aether/UI/WindSway`) sur des zones de l'illustration. |
| `MenuLeavesFX.cs` | Feuilles/oiseaux/poussière du décor du menu principal, poussés par le vent de `MenuBackgroundController`. |
| `MenuPageReveal.cs` | (2026-10-29) Apparition d'une page du menu : le décor seul pendant 0,5 s, puis le contenu en fondu. Rejouée à la 1re ouverture et quand on revient sur la page au moins 60 s après l'avoir QUITTÉE (un minuteur par page, conservé entre les scènes). (2026-11-12) Durées ÷ 1,5 : 0,33 s de décor seul puis 0,4 s de fondu. |
| `MenuSprites.cs` | Classe statique : sprites générés en code pour le décor du menu (feuilles, ailes d'oiseau, poussière). |
| `MenuTabAnimator.cs` | Grossissement doux au survol/actif d'un onglet de la barre de navigation du menu principal. |
| `MenuTabBarFX.cs` | Fond "planche de bois + laiton" de la barre d'onglets du menu principal, ajoute automatiquement un `MenuTabAnimator` à chaque onglet. |
| `PadCursor.cs` | (2026-10-28) Curseur rond de la manette dans les menus : stick gauche (croix = lent), A clique, via une SOURIS VIRTUELLE Input System (survol, clic, glisser natifs). Mode défilement des zones déroulantes (A sur le fond, B pour sortir). Actif seulement à la manette et quand le jeu affiche un curseur. |
| `PadGlyph.cs` | (2026-10-28) Icônes des boutons de manette dessinées en code, au style de la marque branchée (Xbox, PlayStation, Switch) : HUD, pastille du clone, page Commandes. |
| `PauseMenuUI.cs` | Contrôleur du menu Pause : grille d'armes (via `GameUI.PopulatePauseGrid`), infos du défi en cours, tooltip de description au clic sur une carte. (2026-11-14) Cadre brun à losanges laiton aux coins (`BrassFrameBorder`, remplace le liseré sombre de 2026-11-12) ; écarts texte du défi / barre / statut mesurés sur les glyphes dessinés (`GlyphExtents`). (2026-11-15) Badge du défi sur `ChallengeHeaderIcon` : coche verte si réussi, croix rouge si échoué (`GameUI.AttachChallengeBadge`). |
| `GrimoireUI.cs` | (2026-11-15) Bouton livre en bas à gauche de l'Accueil (posé sur `MenuPanel/Grimoire`) et fenêtre du Grimoire : Cartes / Fusions / Boss, silhouettes « ??? » + prime tant que non découvert, description au survol. Construit par code. (2026-11-15, suite) Bouton 56 px (comme l'œil), texte du bas changé après 0,3 s d'arrêt sur une vignette, noms centrés sous les vignettes. |
| `BrassFrameBorder.cs` | (2026-11-14) Filets brun encre pleins le long des 4 bords d'un cadre + losange à chaque coin ; ajouté par code sur le `MainFrame` du menu Pause. (2026-11-15) Filets gris clair (0.84, 0.83, 0.80), losanges inchangés. |
| `OrnamentSprites.cs` | (2026-11-14) Textures partagées des filets décoratifs (barre de fusion du menu Pause, `BrassFrameBorder`) : avec ou sans fondu aux bouts, horizontale ou verticale. |
| `PixelSnapRule.cs` | (2026-10-26) Cale un filet fin mis à l'échelle sur la grille de pixels (même épaisseur sur toutes les cartes du menu Pause). |
| `QuitConfirm.cs` | (2026-10-28) Alt+F4 / croix de la fenêtre : demande confirmation partout (en partie, met d'abord en pause). Fenêtre construite par `QuitConfirmBuilder`. |
| `ReputationHallFX.cs` | Ambiance procédurale de l'onglet Réputation (flammes de torches, braises, poussières). |
| `ReputationStatCardUI.cs` | Une carte de bonus permanent (Dégâts/Vitesse/Régénération) de l'onglet Réputation : palier, coût en Éclats, achat. |
| `ReputationStyle.cs` | Classe statique : palette de couleurs de l'onglet Réputation. |
| `ReputationUI.cs` | Contrôleur de l'onglet Réputation : 3 cartes de bonus + boutique de skins par personnage (lit `SkinCatalog`). |
| `SkillDetailPanel.cs` | Fiche de détail d'un nœud de l'arbre de compétences (description, 3 paliers, prérequis, achat) — ne construit pas la hiérarchie. |
| `SkillNode.cs` | Un médaillon de l'arbre de compétences : 4 états visuels (verrouillé/disponible/en cours/maîtrisé), halo qui respire si achetable. |
| `SkillTreeData.cs` | Classe statique : données de tous les nœuds de l'arbre de compétences (nom, description, coûts par palier, prérequis, branche). |
| `SkillTreeLinks.cs` | Dessine les liaisons de prérequis entre nœuds de l'arbre (lues directement dans `SkillTreeData`, aucune duplication). |
| `SkillTreeStyle.cs` | Classe statique : palette de couleurs de l'onglet Compétences (par branche de personnage). |
| `SkillTreeUI.cs` | Contrôleur de l'onglet Compétences : sélection d'un nœud, ouverture de la fiche, achat, en-tête et progression par personnage. |
| `SkinCardUI.cs` | Une carte de skin dans les rangées Classique/Prestige de l'onglet Réputation (aperçu, prix, état Possédé/Équipé/À venir). |
| `SummonPortalFX.cs` | Effet d'invocation (construit en code) des mini-boss de la Source Corrompue : cercle runique qui grandit, halo violet, éclats. |
| `TreeAmbientFX.cs` | Ambiance lumineuse procédurale de l'onglet Compétences (halos, rayons de soleil, lucioles, feuilles, braises). |
| `TreeSprites.cs` | Classe statique : sprites de lumière générés en code pour l'onglet Compétences (halo, couronne, rayon). |
| `UpgradeCardHover.cs` | Transmet les événements de survol souris d'une carte d'arme vers `PauseMenuUI` (fermeture en fondu du tooltip de description). |
| `CloseButtonHover.cs` | Survol de la croix de fermeture (panneau de description de l'arbre de compétences) : fond rond qui passe au rouge, croix en blanc, bouton qui grossit. |
| `TextBalancer.cs` | Global, sans composant à poser : équilibre la longueur des lignes des textes centrés sur plusieurs lignes, passe en Justifié les paragraphes alignés à gauche (Fira) de 3 lignes ou plus, et rend insécables (balises <nobr>) les espaces dans les parenthèses et avant « : ; ! ? % » ; FitToLines cale la police pour tenir en N lignes (descriptions des cartes classiques : 2 lignes). |
| `TimeText.cs` | (2026-10-28) Format unique des durées « 03 : 24 » (espace fine de chaque côté des deux-points) : HUD, pause, écrans de fin, records, compte à rebours du boss. |
| `UpgradeSlotRefs.cs` | **Références du prefab de carte d'arme**, partagées par `UpgradeSlot` (menu Pause, style parchemin) et `UpgradeGridSlot` (Victoire/Défaite, tuile teintée) : icône, nom, pastilles de palier, losange de déblocage, et le visuel dédié de Fusion (icône + 2 sources + séparateur + "+", Pause uniquement). |
| `UpgradeUI.cs` | Contrôleur des 3 cartes de choix de level-up : remplit nom/description/icône/pastilles, anime le pick, et gère la disposition spéciale + le bandeau "FUSION DISPONIBLE !" quand une fusion fait partie du choix. `CardsBusy` pendant l'apparition et le choix. |
| `LevelUpCardHoverFX.cs` | (2026-10-28, simplifié le 2026-10-29) Survol d'une carte de level-up : léger grossissement (×1,04), en douceur et en temps réel. |
| `WheelToHorizontal.cs` | Convertit le défilement molette (vertical) en défilement horizontal, posé sur les rangées de skins de l'onglet Réputation. |
| `Tutorial.cs` | (2026-11-16) État du didacticiel enregistré dans la sauvegarde (`tutorialInit/MenuDone/HeroChosen/Hints/Pages`), migration (un joueur qui a déjà de la progression ne voit rien), `NoHeroYet`, `PracticeActive`, `Replay`, `DisableHints`, libellés de touches. |
| `TutorialOverlay.cs` | (2026-11-16) Fenêtre du didacticiel construite en code (carte brun sombre + `BrassFrameBorder`, titre Bangers), projecteur (4 bandes sombres + cadre qui pulse, marge égale sur les 4 côtés), sélecteur de langue, positions (`Place.TopRight`…), étapes compactes, flèche animée. DontDestroyOnLoad. |
| `MenuTutorial.cs` | (2026-11-16) Visite guidée du menu : visite principale au 1er lancement / bouton « ? » (langue, Personnages + choix du héros, Accueil, Grimoire, Entraînement), visites des pages Compétences / Réputation à leur 1re ouverture, réaffiche la page voulue si le joueur en sort. |
| `GameTutorial.cs` | (2026-11-16 → 18) **Partie d'entraînement scénarisée** (spawner coupé, tout placé par le scénario : déplacement, HUD élément par élément, loups, gemmes, niveau et cartes limitées, Dash au ralenti puis figé, Ultime face à 70 loups) ; ne compte pas (`SuppressWrites` + snapshot), HUD masqué puis révélé, fondu vers le menu. |
| `TutorialPointer.cs` | (2026-11-16) Flèches dorées animées qui désignent un point du monde (gemmes, projectile, ennemi, éclat de l'Éclipse) ; au bord de l'écran si la cible est hors champ. |
| `TextFit.cs` | (2026-11-18) Outils pour qu'un texte tienne dans sa place quelle que soit la langue (`ShrinkToWidth`, taille de base mémorisée). |
| `CharacterBackdropFX.cs` | (2026-11-07) Vie du décor de la page Personnages (gros cristal, lueurs, poussières). |
| `DifficultyStyle.cs` | (2026-11-11) Couleurs et habillage du mot de difficulté (annonce de début, menu Pause). |
| `HudRightColumn.cs` | (2026-11-11) Colonne de droite du HUD (or, éliminations, défi) : les lignes visibles se recalent sans trou. |
| `MenuShapedGlow.cs` | (2026-11-07) Lueur « sur mesure » d'un fond de menu, découpée dans l'illustration (`Tools/build_menu_glows.py`). |
| `MenuViewMode.cs` | (2026-11-08) Mode contemplation des menus (bouton œil : cache les panneaux pour admirer le fond). |
| `PlayButtonFX.cs` | (2026-12-05) Bouton Jouer en plaque de parchemin : halo doré qui respire, grossissement au survol, éteint si bloqué. |
| `SkillTreeBackground.cs` | (2026-11-08) Fond de la page Compétences selon la difficulté (jour / crépuscule / nuit). |

## Environment (`Assets/Game/Scripts/Environment`)

| Script | Rôle |
|---|---|
| `GroundPropScatterer.cs` | (2026-10-20) Petits décors de sol (herbe, fleurs, cailloux, éclats de mana...) dispersés à l'intérieur de la zone jouable, rendus en GPU instancing. |
| `GroundPropMeshFactory.cs` | (2026-10-20) Maillages provisoires de ces décors, générés en code ; un modèle Tripo3D se branche par le champ `meshOverride` de l'entrée. |

## Animation (`Assets/Game/Scripts/Animation`)

| Script | Rôle |
|---|---|
| `EnemyAnimatorController.cs` | Petit pont vers l'Animator d'un ennemi (`IsAttacking`, gel de l'animation en fin de partie). |
| `PlayerAnimatorController.cs` | Petit pont vers l'Animator du joueur (marche, mort, pose Idle forcée pour le bake du Clone spectral). |
| `VATAnimatedRenderer.cs` | Animation d'ennemis par texture (VAT, gros gain de performance) : remplace Animator + SkinnedMeshRenderer, avance juste un numéro de frame par instance (lu par `VATLit.shader`), déphasage aléatoire. |
| `VATClipSet.cs` | Plages de frames de chaque clip (« Walk », « Bite »...) dans la texture d'animation cuite d'un ennemi. |
| `VATBoneAttachment.cs` / `VATBoneAttachmentData.cs` | Fait suivre un objet tenu (sarbacane du Gobelin...) au corps animé par VAT, via une petite courbe position/rotation précuite. |

## WaitingScreen (`Assets/Game/Scripts/WaitingScreen`)

| Script | Rôle |
|---|---|
| `WindStreakGraphic.cs` | (2026-11-14) Trait de vent façon dessin animé (ruban UI effilé, bords adoucis, portion [Tail, Head] d'un tracé) utilisé par `ForestAmbienceUI`. |
| `ForestAmbienceUI.cs` | (2026-11-14) Ambiance de l'écran de chargement, enfant de `BackgroundImage` (suit le zoom lent), en deux plans autour d'un premier plan détouré (`Chargement_PremierPlan.png`, personnages + loups) pour que vent et feuilles passent derrière eux : brume au sol qui dérive, rayons de soleil additifs qui respirent avec poussières dorées, feuilles qui tombent au vent puis s'effacent, traits de vent blancs. Tout généré en code, repère fixe 1920 x 1080. Remplace les éclats (`AmbientParticles`/`AmbientParticlesTop` désactivés dans la scène). |
| `AetherShardsUI.cs` | (2026-11-11) Éclats de cristal qui montent lentement dans une bande de l'écran de chargement (remplace `AmbientDustUI` dans la scène) : profondeur, balancement, basculement, scintillements. Depuis le 2026-11-13, éclats peints par l'utilisateur (`_crystalSprites`, `Assets 2D/WaitingScreen/Eclat_Chargement_A/B.png`), 12 par bande. |
| `LoadingBarShimmerFX.cs` | Reflet lumineux qui balaie la barre de chargement. |
| `LoadingBarStyle.cs` | (2026-10-29) Habillage de la barre de l'écran de chargement dans la DA du logo, dessiné en code et posé tout seul par `LoadingScreenController` : plaque de bronze aux bouts pointus, liseré cuivre/or, petits losanges sur le liseré, losanges dorés sertis d'un cristal aux deux bouts, remplissage en cristal de mana facetté, pointe de cristal qui avance et reflet. Remplace visuellement l'ancien cadre/fond/remplissage (et `LoadingBarShimmerFX`, masqué avec eux) ; le Slider reste la source de la progression. |
| `LoadingScreenController.cs` | Contrôleur de la scène de chargement — réservée au tout premier démarrage du jeu (scène de boot), pas aux transitions en cours de jeu. |
| `ProceduralGlowUI.cs` | Halo procédural réutilisable (pulsation + dérive optionnelle) — utilisé sur l'écran de chargement et les portraits de sélection de personnage. |
| `SceneLoader.cs` | Classe statique : point d'entrée unique pour changer de scène en cours de jeu, délègue à `SceneTransitionFader`. |
| `SceneTransitionFader.cs` | Singleton persistant : fondu noir rapide entre les scènes en cours de jeu (chargement async caché derrière le fondu). |
| `SlowKenBurnsEffect.cs` | Effet Ken Burns très lent (zoom/pan discret) sur une image de fond, toujours à l'intérieur d'une marge de sécurité. |

## Music & VFX (`Assets/Game/Scripts/Music & VFX`)

| Script | Rôle |
|---|---|
| `BossFX.cs` | Effets d'ARRIVÉE et de MORT des boss, construits en code (flash, ondes de choc, pilier de lumière, braises, court ralenti global qui ne se bat jamais avec la pause). |
| `AmbientManaMotes.cs` | Poussière de mana flottante autour du joueur, teintée selon le palier de difficulté (purement visuel). |
| `ArcaneBurstVFX.cs` | (2026-10-27) Explosion de Fragmentation (Aether) en cristal rubis : étoile, onde brisée au rayon exact, fragments, éclats. Pool statique. |
| `BladeWaltzVFX.cs` | (2026-10-28) Visuel de la Valse des Lames : lames de cristal 3D avec traînée, charge du Kaléidoscope. |
| `CameraShakeFX.cs` | Tremblement de caméra (« trauma ») réservé aux gros impacts (explosion de Boule de feu, arrivée/mort de boss), figé en pause. Pas encore d'option pour le désactiver (voir audit). |
| `ChargeLaneFX.cs` | Couloir de charge d'un boss construit en code : couloir entier visible, remplissage selon le windup, chevrons qui défilent. |
| `EndScreenIntro.cs` | Animation d'arrivée des panneaux Victoire/Défaite (fondu, carte qui monte, éléments en cascade). |
| `EnemyDeathFX.cs` | Petit éclat (flash + 5 étincelles, ~0,3 s) à la mort d'un ennemi normal. |
| `EnemyDeathDissolve.cs` | (2026-11-14) Copie visuelle d'un ennemi mort qui s'efface en 0,35 s (vrai fondu : variante transparente du matériau, `_Dissolve` par instance de `VATLit.shader` = alpha) ; l'ennemi lui-même repart au pool tout de suite. Mesh non VAT : la copie rétrécit. Copies réutilisées. |
| `FireExplosionVFX.cs` | Déflagration enflammée poolée en plusieurs couches (flash, 2 `FlameBurst` superposés, braises qui jaillissent/montent, fumée qui traîne) : impact de la Boule de feu, réutilisée telle quelle pour l'impact de la fusion "Terre Calcinée" (météorites). |
| `FXSprites.cs` | Bibliothèque partagée des effets de combat : sprites générés en code (blancs, teintés par le `SpriteRenderer`), matériau commun, courbes d'animation. |
| `GroundTelegraphFX.cs` | Signal de danger au sol construit en code (zone à rayon fixe qui se remplit, ou onde), utilisé par toutes les attaques télégraphiées des boss et par la fusion "Terre Calcinée". |
| `LevelUpAscensionVFX.cs` | (2026-10-29) Temps fort du passage de niveau : halo doux aux pieds, trait de lumière, fragments de cristal dorés qui montent en spirale, étoile de cristal au-dessus du héros, éclats et poussières. Tout monte, rien ne s'étale au sol (l'ancien anneau se lisait comme une zone). Temps réel, suit le héros. |
| `MagneticBogVFX.cs` | (2026-10-27) Visuel de la Tourbière Magnétique : voile d'orage, aspiration et arcs pendant la charge, décharge. |
| `ImpactSparkVFX.cs` | Éclat d'impact générique poolé (4 traits, 0,18 s) à la couleur de l'arme qui frappe ; compteur remis à zéro à chaque scène. |
| `ExpandingRingVFX.cs` | Fonction statique poolée : anneau d'impact qui s'agrandit puis s'efface (impacts de tirs ennemis, Dash, bouclier de mana, gemmes, portail, boss 3). Rendu « onde de choc » depuis le 2026-12-11 (sprites de `ShockwaveVFX`, plus de `LineRenderer`). |
| `MeteorFallVFX.cs` | Objet qui tombe du ciel pendant la fenêtre de télégraphe (billboard caméra, pool statique de Runner réutilisés), utilisé uniquement par la fusion "Terre Calcinée" — `UpdateLandPosition` permet de recaler la chute en vol tant que l'ennemi ciblé reste vivant. |
| `MudWakeVFX.cs` | (2026-10-28) Visuel de Sillage Boueux : orbes de cristal 3D azur à cœur ambré (`OrbMesh`, à remplacer par un modèle Tripo3D), taches de boue semées d'éclats. |
| `MusicStarter.cs` | Singleton : lance/change la musique avec fondus courts, attend que les volumes sauvegardés soient appliqués avant de démarrer. |
| `PrismaticCrownVFX.cs` | (2026-10-27) Visuel de la Couronne Prismatique : cristaux 3D taillés reliés par des faisceaux de lumière. |
| `StormConstellationVFX.cs` | (2026-10-27) Visuel de la Constellation Orageuse : orbes d'orage 3D, éclats d'ionisation sous les ennemis, Surcharge. |
| `XPGemCollectFX.cs` | Petit éclat (~0,22 s) au ramassage d'une gemme d'XP. |
| `ShockwaveVFX.cs` | (2026-12-10) Onde de choc au sol (front net + traînée douce + halo, ease-out, fondu) : arrivée des boss ; ses sprites servent aussi à `ExpandingRingVFX`. |
| `AuraMistFX.cs` | (2026-12-08) Volutes de brume et poussières dorées de l'Aura de mana (le sol est dessiné par le shader AuraSigil). |
| `AuraShockwaveVFX.cs` | (2026-11-07) Onde de choc lisse et verte de l'Aura de Kael. |
| `BossShatterFX.cs` | (2026-11-29) Mort des boss en pièces 3D : cristaux qui percent le sol, éclats qui se détachent, éclatement final. |
| `Burst3DVFX.cs` | (2026-11-29) Explosions en pièces 3D (`Blender/build_burst_pieces.py`) : Fragmentation, surcharge de la Tourbière. |
| `ChestRewardVFX.cs` | (2026-11-28) Ouverture festive du coffre : rayons, confettis, cartes gagnées qui jaillissent. |
| `CrystalTumble.cs` | (2026-11-23) L'Orbe rebondissant roule dans le sens de son déplacement. |
| `EclipseShardCollectFX.cs` | (2026-12-09) Ramassage de l'éclat de l'Éclipse : la gemme s'élève, file dans le héros, éclair de lumière. |
| `ElectricArcs.cs` | (2026-11-28) Arcs électriques persistants (lignes brisées redessinées toutes les 50 ms). |
| `FireballFlight.cs` | (2026-11-22) Vol de la Boule de feu : flottement, pas de roulis. |
| `KnifeRoll.cs` | (2026-11-23) Balancement des dagues de Lyra autour de leur axe de vol (reliefs visibles). |
| `KnifeSwirl.cs` | (2026-11-22) Souffle magique menthe et rose en spirale derrière les dagues de Lyra. |
| `LightningBolt3D.cs` | (2026-11-29) Éclairs en relief du sort Foudre (`Blender/build_lightning_bolt.py`), pool plafonné. |
| `ManaWaveVFX.cs` | (2026-11-28) Onde de mana au sol de la Nova et de l'Ultime (shader ManaWave), front calé sur les dégâts. |
| `MudDrip.cs` | Fusion Orbe de boue : la boue plaquée sur l'orbe (`Blender/build_crystal_orb_mud.py`) et ses gouttes. |
| `MudStorm.cs` | (2026-11-28) Petits arcs électriques sur les flaques du Marécage (fusion boue + foudre). |
| `ScorchedCraterVFX.cs` | (2026-12-08) Cratère de la Pluie de Météores : terre craquelée de lave, fumée, braises. |
| `SpinY.cs` | (2026-11-24) Rotation lente et flottement d'un visuel (cristaux du boss 3). |
| `ThunderStoneFX.cs` | (2026-11-29) Fumée dorée et étincelles autour des pierres de la Constellation Orageuse. |
| `WaterSplashVFX.cs` | (2026-11-22) Éclaboussure 3D à l'impact du tir de base (goutte d'eau). |

---

## Outils Éditeur (`Assets/Editor`)

Scripts `[MenuItem]` sous le menu **Aether >**, jamais exécutés en jeu — ils (re)construisent des hiérarchies de scène idempotentes (supprimer ce qu'ils ont créé avant, refaire à neuf) ou préparent des assets.

| Script | Rôle |
|---|---|
| `BangersDigitsSetup.cs` | **Aether > Rebuild Bangers Digits** : branche la police Bangers retouchée (1/7 lisibles, accents réduits, cyrillique ajouté) sur l'atlas TMP, VIDE l'atlas puis le remplit (caractères déjà présents + ASCII, Latin-1, Latin étendu A, alphabet russe, ponctuation), crénage compris. |
| `LanguageFontsSetup.cs` | **Aether > Rebuild Language Fonts** : atlas TMP statiques des polices chinoise, japonaise et coréenne (`Assets/Game/Fonts/Lang/NotoSans<SC|JP|KR>-Black SDF`) depuis les polices réduites et leurs listes de caractères (`.chars.txt`), inscrits en polices de repli globales (TMP Settings). À chaque compilation : erreur console si un caractère de ces langues manque à la fois à Bangers et à l'atlas de sa langue. |
| `InputAxesSetup.cs` | **Aether > Setup Input Axes** : crée les axes manette `PadMoveX`/`PadMoveY` dans les Input Settings du projet (déjà exécuté une fois). |
| `MenuBackgroundBuilder.cs` | **Aether > Rebuild Menu Background** : construit le fond vivant du menu principal (3 illustrations + effet de vent + feuilles/oiseaux). |
| `QuitConfirmBuilder.cs` | **Aether > Rebuild Quit Confirm Dialog** : construit le prefab de la fenêtre de confirmation de fermeture (même style que les fenêtres des Paramètres), rangé dans `Resources`. |
| `ReputationPageBuilder.cs` | **Aether > Rebuild Reputation Page** : construit l'onglet Réputation complet (bonus + boutique de skins), crée `SkinCatalog.asset` s'il n'existe pas. |
| `SettingsPageBuilder.cs` | **Aether > Rebuild Settings Page** : construit la page Paramètres complète (carrousel de catégories, lignes). |
| `SkeletonSwapTool.cs` | Fenêtre d'éditeur (`EditorWindow`) : remplace le squelette d'un modèle Tripo3D par un squelette Mixamo en conservant mesh/texture/poids. |
| `VATBaker.cs` | Outil de cuisson VAT : précuit les animations d'un ennemi en textures (position + normale) + mesh statique + matériau `VATLit`. |
| `SkillTreePageBuilder.cs` | **Aether > Rebuild Skill Tree Page** (+ variante Nodes) : construit l'onglet Compétences complet (nœuds, liaisons, fiche, ambiance). |
| `TextFitAudit.cs` | (2026-11-18) Audit des textes en Play : `TextFitAudit.Begin("menu" ou "game", langues)` parcourt pages, nœuds, réglages, Grimoire, didacticiel, bandeaux, cartes, pause, victoire / défaite dans chaque langue et écrit `textfit_*.txt` + captures des textes qui dépassent. |
| `NightOfShardsDebugMenu.cs` | (2026-11-18) **Aether > Debug > Lancer la Nuit des Éclats** (raccourci **=**) : lance l'Éclipse tout de suite en Play. |
| `BulbImporter.cs` | (2026-11-28) Importe le Bulbe calculé dans Blender (VAT, matériau, prefab) : menu Aether > Importer le Bulbe. |
| `CrystalOrbMudImporter.cs` | Importe la boue de l'Orbe de cristal (maillage et matériau dans Resources). |
| `ThunderStonesImporter.cs` | Matériaux des pierres de la Constellation Orageuse (émission incluse dans la version finale). |

## Outil trailer (`Assets/TrailerCapture`)

Éditeur UNIQUEMENT (`#if UNITY_EDITOR`, jamais compilé dans un build) ; tout le dossier peut être supprimé sans effet sur le jeu.

| Script | Rôle |
|---|---|
| `TrailerShotDriver.cs` | Met en scène une partie (ou le menu) et capture les plans du trailer Steam image par image (`Time.captureFramerate`, 60 i/s). |
| `Editor/TrailerCapture.cs` | Passe la Game View en 1920×1080, lance un plan puis assemble les images en MP4 (ffmpeg de Remotion) dans `../Aether Storm Trailer/public/shots/`. |

## Hors jeu (exemples Unity, à supprimer avant la sortie)

`Assets/TutorialInfo/Scripts/Readme.cs` + `Editor/ReadmeEditor.cs` (page d'accueil du modèle de projet URP) et `Assets/Samples/Sequences/.../AssignDefaultMaterial.cs` (exemple du paquet Sequences) : ne font pas partie du jeu.
