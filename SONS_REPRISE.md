# Effets sonores — document de reprise (2026-12-26)

À lire en premier pour reprendre le chantier des sons, par exemple sur un nouveau PC. Il complète
`SONS_INVENTAIRE.md`, qui contient la liste complète des ~70 sons par priorité et les sources possibles.

## 1. Où on en est

- **Fait et testé en jeu** : le gestionnaire central de sons, plus 23 sons de priorité 1 branchés dans le code.
- **Sons provisoires** : ils ont été synthétisés par un script Python (`Assets/Game/Audio/SFX/Provisoire/*.wav`,
  28 fichiers). Ils servent seulement à vérifier que tout se déclenche. Ils ne sont pas à garder.
- **Aucun vrai son pour l'instant.**

## 2. Décisions de l'utilisateur

- **Pas de pack payant** : l'utilisateur cherche les sons lui-même (sources gratuites : Freesound filtré CC0,
  Kenney, Sonniss GDC Bundle, etc.). Ne plus proposer d'acheter un pack.
- **Partage des rôles proposé par Claude**, que l'utilisateur n'a pas encore confirmé :
  - l'utilisateur trouve les sons et les dépose en vrac dans un dossier ;
  - Claude les nettoie, les égalise, les nomme, les branche, règle les volumes, teste en jeu et tient
    `Assets/Game/Audio/SFX/LICENCES.md` (source + licence de chaque son, indispensable pour Steam).

## 3. Question en attente (dernière question posée à l'utilisateur)

> On installe Stable Audio Open maintenant, ou tu commences par chercher les sons et je m'occupe du traitement ?

L'utilisateur n'a pas encore répondu : il change de PC.

## 4. Ce que Claude peut faire pour les sons (réponse donnée à l'utilisateur)

Limite principale : **Claude ne peut pas écouter.** Il peut mesurer un son (durée, silence au début, volume perçu,
saturation) et en tirer une image du spectre pour juger s'il manque de grave ou s'il est trop aigu. Le jugement
à l'oreille (volume, fatigue, style) revient à l'utilisateur.

**Disponible sans rien installer** (sur l'ancien PC ; à revérifier sur le nouveau, voir section 8)

- **ffmpeg**, pour traiter les fichiers en série :
  - couper le silence au début (sinon le son arrive en retard sur l'action) ;
  - mettre tous les sons au même volume perçu (filtre `loudnorm`, le point le plus important) ;
  - fondus, hauteur, vitesse, égaliseur, écho, mono, conversion de format ;
  - superposer deux sons pour en faire un plus riche (variante pour une fusion, par exemple).
- **Outil Unity MCP `Unity_AudioClip_Edit`** : TrimSilence, TrimSound, ChangeVolume, LoopSound, sur un son déjà
  importé dans Unity.
- **Synthèse Python / numpy**, comme les sons provisoires : correcte pour les petits sons d'interface (clic,
  survol, carillon), mauvaise pour la magie, les impacts et les monstres.
- **Intégration** : nommage, banque, volumes, vérification en jeu par bot et compteurs.
- **Pas disponible** : le générateur de sons d'Unity AI. La console a répondu « NoSubscription », il faudrait un
  abonnement Unity.

**Installable sur demande** (rien n'est installé)

- **Stable Audio Open** : bruitages générés à partir d'un texte (impacts, souffles, magie), en local sur la
  RTX 4070 SUPER 12 Go, gratuit. Claude le piloterait comme Hunyuan3D (voir la mémoire
  `reference_hunyuan3d_local.md`).
  - Licence Stability AI Community : usage commercial autorisé sous 1 M$ de revenus annuels. **À revérifier au
    moment d'installer.**
  - À éviter : AudioGen de Meta, dont les poids sont interdits en usage commercial.
- **ElevenLabs** (serveur MCP officiel) : bruitages générés à partir d'un texte, de bonne qualité.
  - Il demande un compte.
  - L'offre gratuite n'autorise probablement pas l'usage commercial : à vérifier.
- **Freesound** :
  - avec une clé gratuite de l'utilisateur, Claude cherche par l'API avec un filtre de licence CC0 et de durée, puis
    propose une liste de sons avec leurs liens ;
  - les aperçus sont en MP3 de qualité réduite ; le téléchargement en pleine qualité passe par le compte de
    l'utilisateur.
- **Audacity ou REAPER pilotés par script** : possible, mais inutile, ffmpeg suffit.

**Recommandation donnée** :
- l'utilisateur cherche les sons gratuits ;
- Claude fait tout le traitement et l'intégration ;
- Stable Audio Open bouche les trous (magie très spécifique, cris de boss).

## 5. Comment ajouter un vrai son (procédure)

1. Nommer le fichier d'après l'identifiant du son, avec un numéro par variante : `gem_1.wav`, `gem_2.wav`,
   `card_pick_big_1.ogg`. Le suffixe `_1`, `_2` (ou `_v1`) est ignoré pour retrouver l'identifiant.
2. Le déposer n'importe où dans `Assets/Game/Audio/SFX/`, sauf dans `Provisoire/`.
3. Lancer le menu Unity **Aether > Sons > Mettre à jour la banque** (`Assets/Editor/SfxBankTools.cs`) :
   - il crée la banque si elle manque ;
   - il ajoute les sons absents avec des réglages de départ ;
   - il range les fichiers ; un vrai son remplace le provisoire du même nom.
4. Régler finement dans `Assets/Resources/SfxBank.asset`. Pour chaque son :
   - volume, variation de volume, hauteur, variation de hauteur (±5 % par défaut) ;
   - voix max, délai minimal entre deux lectures ;
   - importance (0 décor, 1 normal, 2 important, 3 alerte, qui passe toujours devant) ;
   - case « combat » (baissé pendant le choix de cartes) et placement gauche/droite selon l'écran ;
   - montée de hauteur en chaîne : demi-tons par pas, pas max, délai de remise à zéro (gemmes, pièces).
5. Avant de brancher, traitement conseillé : couper le silence au début, mettre en mono, et égaliser le volume
   perçu de tous les sons entre eux.
6. Noter la source et la licence dans `Assets/Game/Audio/SFX/LICENCES.md` (fichier à créer).

## 6. Le système (technique)

**Fichiers**
- `Assets/Game/Scripts/Audio/Sfx.cs` : la classe statique `Sfx` et la liste des identifiants `SfxId`, avec les
  réglages de départ dans `SfxId.Defaults`.
- `Assets/Game/Scripts/Audio/SfxBank.cs` : la banque (ScriptableObject), chargée depuis `Resources/SfxBank`.
- `Assets/Editor/SfxBankTools.cs` : le menu de mise à jour de la banque.

**Appels**
- `Sfx.Play(id, positionMonde)` pour un son de jeu ; `Sfx.PlayUI(id)` pour un son d'interface ;
  `Sfx.PlayUIDelayed(id, délai, hauteur)` pour un son en temps réel pendant la pause (cascade des cartes).

**Fonctionnement**
- 32 sources audio dans un objet `[Sfx]` (DontDestroyOnLoad), toutes en 2D, sorties sur le groupe **SFX** de
  `Resources/MainMixer`, donc soumises au réglage « Volume des effets ».
- Quand les voix d'un son sont toutes prises, la lecture est ignorée (sauf en importance 3, qui remplace la plus
  ancienne). Quand les 32 sources sont prises, un son plus important prend la place du moins important.
- Atténuation des répétitions : une « densité » qui diminue de moitié en 0,25 s, gain = 1/√densité, minimum 0,3.
- Baisse pendant le choix de cartes :
  - `Sfx.SetCombatDuck(true/false)` baisse les sons de combat à 35 % et appelle `SettingsApplier.SetMusicDuck`
    (musique à 40 %, en fondu) ;
  - appelé dans `LevelUpManager` au gel du jeu (`Time.timeScale = 0`) et à chaque reprise ;
  - remis à zéro à chaque changement de scène.
- Compteurs de vérification : `Sfx.DebugPlayed` et `Sfx.DebugSkipped` (lectures réelles et ignorées, par son).
- Un son sans fichier est muet, sans erreur.
- Les anciens emplacements vides ne sont pas branchés sur `Sfx` (ils jouent leur propre clip s'il est rempli) :
  - `PlayerController._dashSound` ;
  - `UpgradeUI._maxTierSfx` ;
  - `BossBase._roarClip`, joué par `BossIntro`. Il servira pour les cris des boss (priorité 3).

## 7. Les 23 sons branchés (identifiant -> où dans le code)

| Identifiant | Moment | Branché dans | Testé en jeu ? |
|---|---|---|---|
| `gem` | ramassage de gemme (hauteur qui monte en chaîne) | `XPGemField.Collect` | oui |
| `enemy_hit` | ennemi touché, coup non mortel | `EnemyBase.TakeDamage` | oui |
| `enemy_death` | ennemi tué | `EnemyBase.Die` | oui |
| `elite_death` | grosse mort | **non branché** (pas de notion d'élite dans le code) | — |
| `player_hit` | héros touché, coup non mortel | `HealthSystem.TakeDamage` | oui |
| `player_death` | mort du héros | `HealthSystem.Die` | non |
| `level_up` | niveau supérieur | `LevelUpManager.BeginPreShowFanfare` | oui |
| `card_appear` | apparition de chaque carte, en cascade, un peu plus aigu à chaque carte | `UpgradeUI.PlayIntro` | oui |
| `card_hover` | survol d'une carte | `LevelUpCardHoverFX.OnPointerEnter` | non |
| `card_pick` / `card_pick_big` | choix de carte ; version riche pour un palier max ou une fusion | `UpgradeUI.AnimatePickThenConfirm` | oui (normal) |
| `dodge` | « Esquive ! » (coup évité après un choix) | `HealthSystem.NotifyDodge` | non |
| `base_shot` | tir de base, une fois par salve | `WeaponBase.Shoot` | oui |
| `absorb` + `nova` | absorption d'un projectile, puis l'onde Nova | `CrystalSystem.AbsorbProjectile` / `TriggerNova` | non |
| `dash` | dash | `PlayerController.StartDash` | non |
| `ultimate` | Ultime | `CrystalSystem.TriggerUlt` | non |
| `victory` / `defeat` | écran de fin | `GameUI.ShowVictory` / `ShowGameOver` | non |
| `boss_warning` | « BOSS EN APPROCHE ! » | `WaveManager` (bandeau) | non |
| `chest_spawn` / `chest_open` | coffre de boss | `BossChest.Update` / `OpenLid` | non |
| `gold` | pièces du Gobelin doré | `GoldenGoblinEvent.ShowCoinGold` | non |

**Mesures du test bot** (100 s, Modéré, 0 erreur console) :
- tir 97 ;
- morts 108, dont 12 ignorées par la limite ;
- coups 33 ;
- gemmes 28 ;
- héros touché 7 ;
- 1 niveau avec 3 cartes et 1 choix.

**Points à surveiller à l'écoute**
- L'aura de Kael et la brûlure passent par `EnemyBase.TakeDamage` : beaucoup de sons `enemy_hit`. C'est limité par
  les voix, le délai et l'atténuation, mais à écouter avec Kael.
- Absorption et Nova se jouent ensemble : c'est voulu, ce sont deux couches.

## 8. Sur le nouveau PC

- **ffmpeg** : il était installé par winget (`Gyan.FFmpeg`). Sur le nouveau PC : `winget install Gyan.FFmpeg`,
  puis relancer le terminal.
- **Python** : `numpy` était présent, mais pas `scipy`, `soundfile`, `librosa`, `pydub` ni `torch`.
  - `pip install numpy` suffit pour régénérer les sons provisoires.
  - Script de génération : il était dans le dossier temporaire de la session, donc perdu. Ce n'est pas grave, les
    28 fichiers WAV sont dans le projet.
- **Unity** : après ouverture, lancer une fois **Aether > Sons > Mettre à jour la banque** pour vérifier que la
  banque retrouve ses fichiers (normalement inutile : la banque est commitée).

## 9. Prochaines étapes

1. Réponse de l'utilisateur à la question de la section 3.
2. Vérifier en jeu les sons pas encore déclenchés (colonne « non » de la section 7) : un bot qui dashe, absorbe,
   lance l'Ultime, tue un boss, ouvre le coffre et atteint la victoire.
3. Remplacer les provisoires par de vrais sons, en commençant par les plus entendus : gemme, ennemi touché ou tué,
   tir, héros touché.
4. Une vraie partie de 15 min à l'écoute (par l'utilisateur) : volume, fatigue, lisibilité des dangers.
5. Priorités 2, 3 et 4 de `SONS_INVENTAIRE.md` (armes et sorts, ennemis et boss, menus), puis mixage final avec la
   musique.
