# Aether Storm Survivor — reprise de travail pour Claude Code

Fichier lu automatiquement par Claude Code à l'ouverture du projet. Écrit le 2026-11-27 (changement de PC), mis à jour le 2026-12-26 (changement de PC). **À la première réponse : prendre connaissance de ce fichier, de
`Claude_Memoire/MEMORY.md` et des fichiers qu'il référence, puis reprendre là où on en était, sans tout redemander.**

## Le projet
Jeu Unity 6 (URP) de type « survivor » vu de dessus (caméra orthographique inclinée à 65°), 3 héros (Aether, Kael,
Lyra), 3 boss (Dragon, Cerf ancestral, boss 3 « La Source corrompue »), traduit en 11 langues. Modèles 3D faits par
code dans Blender (scripts dans `Blender/`, fichier `Blender/Archon.blend`), pilotés via le MCP Blender ; Unity piloté
via le MCP Unity. Journal détaillé de TOUT ce qui a été fait : `NOTES.md` (les entrées les plus récentes sont en haut
de chaque section du jour).

## Façon de travailler avec l'utilisateur (important)
- Répondre en **français**, **court**, sans jargon inutile : l'utilisateur surveille sa consommation de tokens.
- Toutes ses règles et préférences sont dans `Claude_Memoire/` (copie de la mémoire de Claude, mise à jour le 2026-12-26).
  Les plus importantes :
  - **jamais** modifier un script `.cs` pendant le Play ; vérifier l'état de l'éditeur (GetState) avant chaque
    modification de script et avant de lancer un test ; si Unity est déjà en Play, c'est peut-être SA partie : ne rien
    injecter, ne rien arrêter, le signaler ;
  - ne **pas** proposer de commit après chaque petit correctif (attendre un gros morceau ou sa demande) ;
  - la sauvegarde de l'éditeur = données de test (ne pas proposer de la restaurer) ;
  - **tester EN JEU** avant d'affirmer qu'une chose marche (captures, mesures) — il l'a reproché quand ce n'était pas
    fait (voir `feedback_measure_ground_in_game.md`) ;
  - rouge = réservé aux zones au sol à esquiver ; pas de cristaux ajoutés par défaut ; pas d'humanoïde modélisé par code.
- Il apprécie l'honnêteté : dire clairement ce qui n'est pas au niveau et proposer une recommandation.

## Où on en est (2026-12-26) — changement de PC
**Chantier en cours : les effets sonores → lire `SONS_REPRISE.md` en premier** (état, décisions de l'utilisateur,
ce que Claude peut faire ou installer pour le son, question en attente, procédure pour ajouter un son). Liste
complète des ~70 sons : `SONS_INVENTAIRE.md`.

**Du 2026-12-22 au 2026-12-26** (détail : `NOTES.md`, section « ▶ REPRENDRE ICI ») :
- **Grande analyse du jeu** : `ANALYSE_JEU_2026-12-25.md`. Note 6,5/10 sans le son. Priorités : sons, bloquants de
  sortie (FreshSaveOnNewBuild, companyName, IL2CPP), vrais testeurs, signature des héros dès le départ,
  relancer/bannir + passifs universels, carte.
- **Retours du 25/12**, tout testé en jeu :
  - esquive d'1 s après un choix de carte (« Esquive ! ») ;
  - info-bulle de la Cadence ;
  - correctifs de la Nova d'absorption et de l'onde de l'Aura ;
  - zone de clic des cartes ;
  - brume marron sur les décors.
- **Menus du 26/12** :
  - achat par maintien refait (barre qui accélère, or qui se charge) ;
  - traînée de lumière vers ce qu'on achète (`PurchaseRewardFX`), aussi au déblocage de personnage et à l'achat de
    skin ;
  - survol des boutons calmé (+11 px environ au lieu de +6 %).
- **Console** : polices zh, ja et ko régénérées pour les nouveaux caractères (`Tools/build_language_fonts.py` puis le
  menu Aether > Rebuild Language Fonts). 0 erreur.
- **Sons** :
  - gestionnaire central `Sfx` + banque `Resources/SfxBank.asset` + menu Aether > Sons > Mettre à jour la banque ;
  - 23 sons de priorité 1 branchés, avec des sons provisoires synthétisés ;
  - décision : pas de pack payant, l'utilisateur trouve les sons lui-même.
- **Outils du PC** : ffmpeg installé par winget (`Gyan.FFmpeg`), à réinstaller sur le nouveau PC pour le traitement
  des sons.

### État au 2026-12-11 (historique)
**Depuis le 2026-11-28** (détail : `NOTES.md`, section « ▶ REPRENDRE ICI » puis le journal) :
- **Boss 3 = Lotus de la Source**, terminé : cri, cristaux en 3D, zones agrandies le 10/12 (Frappe 7 m, Onde 14 m,
  jaillissement 7 m, Implosion 14 m), illustration du Grimoire = Lotus. **Boss 1 et 2** : cris faits dans Blender (le
  Dragon crie tête relevée, gueule ouverte pendant toute la pause d'arrivée), morsure et mort du Dragon, brame du Cerf,
  marche/course du Cerf selon sa vitesse réelle. Mort des boss en pièces 3D (`BossShatterFX`). Arrivée des boss : onde de
  choc douce aux couleurs du boss (`ShockwaveVFX`, plus d'anneau rouge).
- **Modèles 3D faits par code dans Blender** : Bulbe cracheur animé, coffre de boss (+ ouverture festive), Orbe de boue,
  pierres de la Constellation, foudre en relief, explosions 3D, bouclier de Mana, éclat de l'Éclipse, pièces d'or du
  Gobelin doré, météores de la Tempête de cristaux (raccourci de test « $ »). **Plus aucun objet visible en forme Unity de
  base.** Cartes (maps) : à retravailler (prévu par l'utilisateur).
- **Effets** : tous les anneaux d'impact au rendu « onde de choc » (`ExpandingRingVFX`), indicateur de ralentissement
  (flèches violettes, `SlowIndicatorFX`), effet à l'écran de la Surpuissance refait (cadre doré + braises, centre intact),
  Nova / Ultime en onde au sol, ordre d'affichage (projectiles ennemis > ennemis > sorts).
- **Héros** : Surpuissance d'Aether 8 s ; Kael commence avec son bouclier ; bouclier de Mana à 2 charges ; dagues de Lyra
  sans limite de perforation ; Clone de Lyra : recharge 9 s, explosion qui grandit avec le temps de partie et les bonus de
  dégâts (carte « Dégâts + » comprise).
- **Menus** : Accueil = logo + bloc de lancement unique + bouton Jouer en parchemin (diorama abandonné) ; Grimoire : fiches
  des boss (attaques et conseil, textes simples, sans « marquage au sol ») ; arbre : 3 aides entre héros (prix réduit,
  victoires du milieu partagées, rattrapage d'or), branches toujours séparées ; plus de texte justifié ; Paramètres :
  volume général 50 % par défaut, visée manuelle retirée ; alerte « BOSS EN APPROCHE ! » 10 s avant chaque boss.
- **Audit du code (2026-12-06)** : lots A (bugs), C (propreté), B (perf/équité) faits et testés ; lot D volontairement
  non fait (fusion des utilitaires, découpage de GameUI).

**Pas encore testé en partie réelle** : explosion du Clone de Lyra, zones agrandies du boss 3, Bulbes remplacés par de la
mêlée quand l'écran est plein, portée de la fusion pierres runiques + foudre, Surpuissance avec un vrai Ultime, nouveaux
anneaux du bouclier / portail / jaillissement du boss 3.
**Reste** : cartes à retravailler ; **vrais bruitages** (système prêt, voir `SONS_REPRISE.md`) ; idée : mode coop à 2 joueurs.
**Git** : l'utilisateur fait lui-même le commit de tout le travail en cours au changement de PC (2026-12-26) ; commit seulement sur sa demande.
**Rangement (2026-12-22)** : tout ce que le jeu n'utilisait plus est parti à la Corbeille Windows (anciens kits de carte
Day/Battle/Road/Magic, anciens modèles Archonte/serpent, pack FlexUnit, images UI inutilisées, `.blend1`, scripts Blender
abandonnés...). Gardé exprès : l'audio utilisé (Musiques, SFX) ; le pack inutilisé « 10 Fantasy Medieval Ambient Tracks » (638 Mo) a aussi été supprimé sur demande.
- **Avant version publique** : `SaveSystem.FreshSaveOnNewBuild` à remettre à `false`.
- MCP Unity : `unity-mcp` marche ; l'ancienne entrée `unity` (npx @unity/mcp-server) échoue : l'ignorer.

## MCP Blender (réinstallé le 2026-11-28, Blender 5.3 depuis)
- uv installé par winget ; add-on dans `%APPDATA%\Blender Foundation\Blender\5.3\scripts\addons\blender_mcp.py`
  (source : `blender_mcp/bundled/addon.py` du paquet `mcp-for-blender`) ; serveur déclaré au niveau utilisateur :
  `uvx --system-certs --from mcp-for-blender python -m blender_mcp.server` (DISABLE_TELEMETRY=true).
- Côté Blender : activer l'add-on (Édition > Préférences > Add-ons), puis dans la vue 3D (N) > onglet MCP > démarrer
  le serveur. Dans un nouveau terminal, si `uvx` est introuvable, redémarrer le shell (PATH modifié par winget).

## Réinstaller la mémoire de Claude sur un nouveau PC
La mémoire de Claude Code est rangée dans le dossier utilisateur, pas dans le projet. Pour la récupérer :
copier le contenu de `Claude_Memoire/` dans
`C:\Users\<utilisateur>\.claude\projects\<chemin-du-projet-avec-des-tirets>\memory\`
(le nom du dossier dépend de l'emplacement du projet ; Claude Code le crée à la première conversation dans le projet —
on peut aussi demander à Claude de faire la copie). Tant que ce n'est pas fait, ce fichier et `Claude_Memoire/`
suffisent pour reprendre.
- Scripts Blender sans le MCP : `"C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" -b Fichier.blend --python script.py`
  (utilisé le 2026-12-10 pour recuire et réexporter les animations du Dragon sans toucher au Blender ouvert).
