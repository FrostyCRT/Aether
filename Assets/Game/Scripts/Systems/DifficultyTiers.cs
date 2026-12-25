using UnityEngine;

public enum DifficultyTier
{
    Moderate = 0,    // palier de base - carte infinie sur les 2 axes, aucun décor de bordure
    Violent = 1,     // tunnel : mur sur Z (±20), X infini. PV ennemis/boss x1,35, dégâts x1,2, spawn x1,3, récompenses x1,5
    Apocalyptic = 2  // boîte fermée ±30 sur X et Z. PV ennemis/boss x1,8, dégâts x1,45, spawn x1,7, récompenses x2
}

// AJOUTÉ (2026-10-18, diagnostic complet - "créer le niveau de difficulté dans le mode classique") - 3 paliers de
// difficulté UNIQUEMENT pour le mode Classique (GameModes.IsClassic), calqués sur le patron de GameModes.cs lui-même
// (valeur statique persistée par PlayerPrefs, lue par tous les systèmes concernés). Noms choisis dans le vocabulaire
// météo français réel (modéré/violent sont de vrais termes d'intensité, cohérents avec "Aether STORM Survivor"),
// différents des mots déjà utilisés par les défis horaires (Facile/Moyen/Difficile).
//
// Chaque palier fait varier, au démarrage d'une partie Classique : la taille de la carte (ZoneHalfSize, voir
// Systems/MapBoundaryUtils.cs), le rayon/les plafonds de spawn (EnemySpawner), les PV et dégâts des ennemis/boss
// (branchés sur les points d'échelle UNIQUES déjà existants - EnemySpawner.SpawnEnemy, WaveManager.SpawnBoss,
// GameModes.UpdateScaling - plutôt que d'ajouter un multiplicateur parallèle), et l'Or/les Éclats de fin de partie
// (MetaProgressionManager). Tous les multiplicateurs ci-dessous sont des PREMIERS JETS, explicitement non
// playtestés (même traitement que RushPlayerDpsPerMinute/TitansPlayerDps dans GameModes.cs) - à retoucher après
// playtest réel.
public static class DifficultyTiers
{
    private const string PrefKey = "classic_difficulty";

    private static DifficultyTier? _cached;

    // Persisté indépendamment du mode de jeu (GameModes.Current) : un joueur qui explore Sans fin/Ruée de boss puis
    // revient au Classique retrouve le palier qu'il avait laissé.
    public static DifficultyTier Current
    {
        get
        {
            if (_cached.HasValue) return _cached.Value;
            int raw = 0;
            try { raw = PlayerPrefs.GetInt(PrefKey, 0); } catch { }
            _cached = System.Enum.IsDefined(typeof(DifficultyTier), raw) ? (DifficultyTier)raw : DifficultyTier.Moderate;
            return _cached.Value;
        }
        set
        {
            _cached = value;
            try { PlayerPrefs.SetInt(PrefKey, (int)value); } catch { }
        }
    }

    public static string TierName(DifficultyTier tier)
    {
        switch (tier)
        {
            case DifficultyTier.Violent: return Loc.T("VIOLENT");
            case DifficultyTier.Apocalyptic: return Loc.T("APOCALYPTIQUE");
            default: return Loc.T("MODÉRÉ");
        }
    }

    public static string TierDescription(DifficultyTier tier)
    {
        switch (tier)
        {
            case DifficultyTier.Violent:
                return Loc.T("Carte en tunnel sans limite de côté, ennemis plus résistants et plus dangereux, mais Or et Éclats plus généreux.");
            case DifficultyTier.Apocalyptic:
                return Loc.T("Carte resserrée sur les 4 côtés, ennemis nettement plus résistants et plus dangereux, Or et Éclats au maximum.");
            default:
                return Loc.T("Carte sans limite, l'expérience Classique telle qu'elle a toujours été.");
        }
    }

    // MODIFIÉ (2026-10-19, diagnostic complet - refonte de la forme de carte) - ZoneHalfSize (un seul scalaire,
    // carte carrée) remplacé par des bornes indépendantes par axe (voir MapBoundaryUtils) : Modéré = infini sur les
    // 2 axes (±Infinity), Violent = tunnel (mur sur Z seulement, X infini), Apocalyptique = boîte fermée.
    // Coordonnées initiales données par l'utilisateur (captures d'écran de murs-témoins dans la scène : Z=20/-20
    // pour Violent, Z=30/-30 et X=30/-30 pour Apocalyptique).
    // RÉDUIT (2026-10-19, session esthétique, retour utilisateur : "je trouve qu'il y a trop d'espace... baisse la
    // valeur de 5") - Violent Z=±20 -> ±15 (moins d'écart entre les 2 murs du tunnel), Apocalyptique ±30 -> ±25 sur
    // les 2 axes (boîte plus resserrée).
    // RÉDUIT ENCORE (2026-10-19, retour utilisateur : "raccourci encore un peu la range entre chaque côté pour les
    // murs invisible") - Violent Z=±15 -> ±12, Apocalyptique ±25 -> ±22 sur les 2 axes.
    // AJOUTÉ (2026-12-19) - rayon des coins arrondis de la carte (voir MapBoundaryUtils.CornerRadius) : boîte Apocalyptique seulement.
    public static float CornerRadius(DifficultyTier tier)
    {
        return tier == DifficultyTier.Apocalyptic ? 9f : 0f;
    }

    public static void GetBounds(DifficultyTier tier, out float minX, out float maxX, out float minZ, out float maxZ)
    {
        switch (tier)
        {
            case DifficultyTier.Violent:
                minX = float.NegativeInfinity;
                maxX = float.PositiveInfinity;
                minZ = -11f;   // RÉDUIT (2026-12-19, retour utilisateur : « raccourcis légèrement la map Violent en hauteur ») ±12 -> ±11
                maxZ = 11f;
                break;
            case DifficultyTier.Apocalyptic:
                minX = -22f;
                maxX = 22f;
                minZ = -22f;
                maxZ = 22f;
                break;
            default:
                minX = float.NegativeInfinity;
                maxX = float.PositiveInfinity;
                minZ = float.NegativeInfinity;
                maxZ = float.PositiveInfinity;
                break;
        }
    }

    // Multiplie _spawnRadius/_bulbSpawnRadius et chaque plafond maxEnemiesSurMap de phase (EnemySpawner).
    // RÉDUIT (2026-10-19, retour utilisateur - vraie partie jouée en Apocalyptique, arbre de compétences complet +
    // Réputation au max : "beaucoup trop dure et mal équilibré... il y a aussi bien trop d'ennemis, comme la map
    // est petite, les ennemis se pack rapidement, et quand c'est les tireurs, c'est presque inesquivable") - ce
    // multiplicateur venait du PREMIER plan ("une carte plus grande doit accueillir plus d'ennemis pour rester
    // aussi dense"), où Apocalyptique était PLUS GRAND que Modéré (±90 contre une carte infinie). Le plan a changé
    // en cours de route (voir GetBounds) : Apocalyptique est maintenant une boîte FERMÉE et plus PETITE que
    // Modéré (±22, rétrécie 2 fois sur retour utilisateur), alors que ce multiplicateur était resté à ×1,7 - plus
    // d'ennemis que la normale dans un espace plus petit que la normale, cumulé avec des murs qui empêchent toute
    // fuite : c'est la cause directe du "pack" et des tirs inesquivables. Ramené à peine au-dessus de x1 (le
    // plafond d'ennemis simultanés ne doit plus augmenter avec le palier tant que la carte rétrécit avec lui).
    public static float SpawnScaleMultiplier(DifficultyTier tier)
    {
        switch (tier)
        {
            case DifficultyTier.Violent: return 1.1f;
            case DifficultyTier.Apocalyptic: return 1.15f;
            default: return 1f;
        }
    }

    // AJOUTÉ (2026-10-24, retour utilisateur : "dans la difficulté 3, je trouve qu'il n'y a pas assez d'ennemis du
    // début à environ 12 min, vers la fin il y en a assez, mais pas du début au milieu") - multiplicateur
    // SUPPLÉMENTAIRE (par-dessus SpawnScaleMultiplier) appliqué par EnemySpawner.AppliquerPhase aux plafonds/tailles
    // de vague des phases qui commencent AVANT EarlySpawnBoostEndMinutes - la phase finale (12 min,
    // "06_L_Apocalypse_Finale", jugée correcte) n'est pas touchée. Apocalyptique seulement : x1,15 x 1,3 = x1,5 en
    // début/milieu de partie (max simultanés 0-1 min 23 -> 30, 1-3 min 52 -> 67, 3-5 min 86 -> 112, 5-9 min
    // 138 -> 179, 9-10 min 121 -> 157, 10-12 min 184 [nouvelle phase du 2026-10-24, plafonnée à la finale par
    // EnemySpawner.AppliquerPhase]) - plafonné à 1,3 pour que la phase 5-9 min reste SOUS la finale
    // (160 x 1,15 = 184), qui doit rester le pic de la partie. Le plafond de tireurs simultanés (EnemySpawner._maxSimultaneousRanged) reste le
    // même : le surplus est surtout de la mêlée, pas les tireurs "inesquivables" signalés le 2026-10-19.
    public const float EarlySpawnBoostEndMinutes = 12f;

    public static float EarlySpawnBoost(DifficultyTier tier)
    {
        switch (tier)
        {
            case DifficultyTier.Apocalyptic: return 1.3f;
            default: return 1f;
        }
    }

    // Multiplie les PV des ennemis normaux (EnemySpawner.SpawnEnemy, aux côtés du palier et de GameModes.EndlessHealthScale)
    // et des boss (WaveManager.SpawnBoss, aux côtés de SetEndlessHealthMultiplier/SetHealthOverride).
    // RÉDUIT (2026-10-19, même retour utilisateur que SpawnScaleMultiplier ci-dessus) - en plus du problème de
    // densité, des PV à x1,8 veut dire que chaque ennemi reste en vie (donc sur la carte, donc dans le "pack")
    // bien plus longtemps avant de mourir, ce qui aggrave encore l'encombrement une fois la densité elle-même
    // corrigée. Adouci pour qu'un build complet (arbre de compétences + Réputation au max, comme testé) tue
    // encore assez vite pour empêcher l'accumulation.
    // AJOUTÉ (2026-12-25, retour utilisateur : « les ennemis n'ont pas assez de vie en apo et sûrement violent de 5 à 15 min ») -
    // mesuré au bot (arbre + Réputation au max, 3 héros) : seulement 35-55 ennemis vivants pour un plafond de 140-185, environ 2
    // à moins de 6 m du héros, ils meurent avant d'arriver. Bonus de PV qui monte de 4 à 6 min puis reste (Sans fin compris).
    // L'XP donnée n'en dépend pas (EnemySpawner : SetXpHealthMultiplier lit la partie temporelle seule).
    public const float MidGameBoostStartMinutes = 4f, MidGameBoostFullMinutes = 6f;
    public static float MidGameHealthBoost(DifficultyTier tier, float runMinutes)
    {
        float full;
        switch (tier)
        {
            case DifficultyTier.Violent: full = ViolentMidGameBoost; break;
            case DifficultyTier.Apocalyptic: full = ApocalypticMidGameBoost; break;
            default: return 1f;
        }
        return Mathf.Lerp(1f, full, Mathf.InverseLerp(MidGameBoostStartMinutes, MidGameBoostFullMinutes, runMinutes));
    }
    // Mesuré (Aether, 11-15 min, arbre + Réputation au max) : un ennemi qui arrive à moins de 10 m du héros survit 0,5 s
    // (médiane) sans bonus, 1,15 s avec x2,5. Lyra a x2,5 : toujours victoire, ennemis bien plus proches, un peu plus de
    // « morts évitées ». Retenu un cran en dessous : x2,2 (Apocalyptique) ; Violent x1,5 (même logique, non mesuré à part).
    public static float ViolentMidGameBoost = 1.5f;
    public static float ApocalypticMidGameBoost = 2.2f;

    public static float HealthMultiplier(DifficultyTier tier)
    {
        switch (tier)
        {
            case DifficultyTier.Violent: return 1.25f;
            case DifficultyTier.Apocalyptic: return 1.5f;
            default: return 1f;
        }
    }

    // AJOUTÉ (2026-10-20, retour utilisateur : "les boss 1 et 2 n'ont pas assez de vie en difficulté 3, il faut la
    // doubler, pareil pour les mini boss") - jusqu'ici WaveManager.SpawnBoss appliquait HealthMultiplier ci-dessus
    // aux boss, EXACTEMENT le même multiplicateur que les ennemis normaux (x1,5 en Apocalyptique). Un combat de
    // boss dure bien plus longtemps et bénéficie beaucoup moins de l'esquive/du kiting qu'un simple ennemi dans la
    // masse - x1,5 se sent trop faible une fois testé en vrai combat de boss. Boss dédié, Violent inchangé (jamais
    // signalé comme trop faible), Apocalyptique doublé (x2, pas juste +50%). Les mini-boss invoqués par le Boss 3
    // (BossCorruptedSource.InitSummonedBoss) héritent automatiquement de ce changement : ils sont une fraction du
    // _maxHealth DÉJÀ multiplié du Boss 3 (InitWithReducedHP), jamais recalculés depuis une base indépendante.
    public static float BossHealthMultiplier(DifficultyTier tier)
    {
        switch (tier)
        {
            case DifficultyTier.Violent: return 1.25f;
            case DifficultyTier.Apocalyptic: return 2f;
            default: return 1f;
        }
    }

    // AJOUTÉ (2026-10-21, retour utilisateur : "dans les difficultés 2 et 3, pour le boss 1 et 2 et 3, rendre les
    // boss plus fort aussi dans leur vitesse de déplacement et le délai entre chaque attaques") - jusqu'ici, seuls
    // les PV des boss montaient avec le palier de difficulté ; leur comportement (vitesse, cadence) restait
    // identique quel que soit le palier. 2 nouveaux multiplicateurs génériques, posés par WaveManager.SpawnBoss
    // comme BossHealthMultiplier - chaque boss les applique à SA PROPRE notion de "vitesse"/"cadence" (très
    // différente d'un boss à l'autre, voir BossBase/BossDeer/BossCorruptedSource).
    // MODIFIÉ (2026-10-29, retour utilisateur : "faire en sorte que le boss 1 et 2 avancent un peu plus vite dans la
    // difficulté 1 et 2") - les boss 1 et 2 marchent plus vite en Modéré (x1,15 au lieu de x1) et en Violent (x1,25 au
    // lieu de x1,15) ; Apocalyptique reste à x1,3 (toujours le plus rapide) et le Boss 3, ancré, n'est pas concerné.
    public static float BossSpeedMultiplier(DifficultyTier tier, int bossNumber = 0)
    {
        bool walker = bossNumber == 1 || bossNumber == 2;
        switch (tier)
        {
            case DifficultyTier.Violent: return walker ? 1.25f : 1.15f;
            case DifficultyTier.Apocalyptic: return 1.3f;
            default: return walker ? 1.15f : 1f;
        }
    }

    public static float BossAttackSpeedMultiplier(DifficultyTier tier)
    {
        switch (tier)
        {
            case DifficultyTier.Violent: return 1.15f;
            case DifficultyTier.Apocalyptic: return 1.3f;
            default: return 1f;
        }
    }

    // Multiplie les dégâts infligés AU JOUEUR par les ennemis/boss (GameModes.EnemyDamageScale, via UpdateScaling) -
    // monte moins vite que les PV, même philosophie que GameModes.EndlessDamageScale ("pour rester jouable").
    // RÉDUIT (2026-10-19, même retour utilisateur que ci-dessus) - dans une boîte fermée resserrée, un joueur
    // encerclé par des tireurs (dégâts venant de tous les angles, aucune retraite possible derrière un mur) subit
    // ce multiplicateur BEAUCOUP plus souvent qu'à ciel ouvert ; adouci en conséquence.
    public static float DamageMultiplier(DifficultyTier tier)
    {
        switch (tier)
        {
            case DifficultyTier.Violent: return 1.15f;
            case DifficultyTier.Apocalyptic: return 1.3f;
            default: return 1f;
        }
    }

    // Multiplie l'Or (MetaProgressionManager.AddRunGold) et les Éclats (CalculateEclatsEarned) de fin de partie - en
    // Classique, Sans fin et Ruée de boss (ÉTENDU 2026-10-20, carrousel de difficulté, voir HealthMultiplier plus
    // haut), x1 au palier Modéré. Le risque accru du palier doit être payant.
    // RÉDUIT (2026-10-20, retour utilisateur : "en une partie réussie en mode apocalyptique, j'ai gagné 45 000 d'or,
    // c'est pas un peu énorme ? [...] sans le bonus de quête") - 1,7 à l'Apocalyptique jugé trop généreux une fois
    // confronté au coût réel de la progression : la totalité de l'arbre de compétences d'un personnage (tous les
    // nœuds, tous les paliers, voir MetaProgressionManager.GetNodeCost/GetLevelCost/GetReputationLevelCost) coûte
    // environ 15 000-20 000 Or au total - 45 000 en UNE SEULE partie permettait de tout débloquer d'un coup, ce qui
    // vide le sens d'une progression étalée sur plusieurs parties. Ramené à 1,5 (-12%) : garde un vrai bonus pour le
    // palier le plus dur (toujours au-dessus de Violent, avec le même écart proportionnel que les autres
    // multiplicateurs du palier - voir HealthMultiplier/DamageMultiplier ci-dessus, tous ~x1,15-1,2 par rapport à
    // Violent), sans permettre de rafler la quasi-totalité de l'arbre en une partie.
    // MODIFIÉ (2026-10-27, refonte de l'économie, voir MetaProgressionManager) - x1,5 / x2 : le problème venait de l'or
    // par ennemi tué, pas de ce multiplicateur. Maintenant que l'or vient surtout des minutes, des boss et de la
    // victoire, la base est ~5 à 15 fois plus basse et un écart plus net récompense vraiment le risque du palier.
    public static float RewardMultiplier(DifficultyTier tier)
    {
        switch (tier)
        {
            case DifficultyTier.Violent: return 1.5f;
            case DifficultyTier.Apocalyptic: return 2f;
            default: return 1f;
        }
    }

    // MODIFIÉ (2026-10-19, diagnostic complet - refonte de la forme de carte) - retour utilisateur : les décors de
    // bordure du Modéré sont de vrais modèles 3D, visuellement bizarre à traverser dans un survivor en monde
    // "infini" (même sans collision, voir BoundaryDecorationPlacer) - décision : AUCUN décor en Modéré (carte
    // infinie, rien à border). Violent/Apocalyptique gardent du décor, mais plus comme une "ceinture" proportionnée
    // à une carte carrée : Violent suit le mur du tunnel en continu (généré dynamiquement par zones le long de
    // l'axe X infini, voir Systems/InfiniteDecorStreamer.cs), Apocalyptique remplit toute la boîte fermée
    // (voir BoundaryDecorationPlacer.PlaceDecorationsInBox) - decorCount y est un PLAFOND haut, le nombre réel
    // posé dépend de ce qui tient sans superposition (_minDistanceBetweenDecor).
    public static int ApocalypticDecorCount => 500;

    // AJOUTÉ (2026-10-19, session esthétique - retour utilisateur : "la lumière est blanche neutre, aucune
    // identité") - teinte la lumière directionnelle par palier pour renforcer l'identité "Fantasy Médiéval avec
    // magie et mana" (au lieu du blanc neutre 6570K d'origine, jamais retouché). Appliqué par
    // GameSceneSettingsApplier.Start(), AUSSI pour les modes non Classiques (qui utilisent alors Modéré comme
    // teinte par défaut - purement visuel, DifficultyTiers n'a aucun effet de jeu hors Classique).
    public static Color LightColor(DifficultyTier tier)
    {
        switch (tier)
        {
            // MODIFIÉ (2026-12-12, refonte des cartes) - teintes adoucies : chaque carte porte maintenant son identité dans son sol et ses
            // décors ; une lumière très colorée (ambre 0,72 / violet 0,5) écrasait tout dans la même couleur (nuit = tout violet, crépuscule = tout orange).
            case DifficultyTier.Violent: return new Color(1f, 0.84f, 0.66f);        // ambre doux
            case DifficultyTier.Apocalyptic: return new Color(0.76f, 0.78f, 1f);    // clair de lune bleuté
            default: return new Color(1f, 0.93f, 0.78f);                           // or chaud
        }
    }

    // AJOUTÉ (2026-12-12, refonte des cartes) - sol propre à chaque carte (Assets/Resources/Maps/), voir Blender/build_map_ground.py.
    public static string GroundMaterialPath(DifficultyTier tier)
    {
        switch (tier)
        {
            case DifficultyTier.Violent: return "Maps/Mat_Ground_Dusk";
            case DifficultyTier.Apocalyptic: return "Maps/Mat_Ground_Night";
            default: return "Maps/Mat_Ground_Day";
        }
    }

    public static float LightIntensity(DifficultyTier tier)
    {
        switch (tier)
        {
            case DifficultyTier.Violent: return 1.05f;
            case DifficultyTier.Apocalyptic: return 1.1f;
            default: return 1f;
        }
    }

    // Couleur HDR (volontairement > 1 par canal) des motes de mana ambiantes (voir AmbientManaMotes) : même teinte
    // que la lumière ci-dessus pour une ambiance cohérente, mais poussée au-delà de 1 pour accrocher le Bloom
    // (voir GameAmbienceProfile) même à travers un sprite alpha-blendé classique (Sprites/Default, via FXSprites) -
    // aucun nouveau shader/texture nécessaire, Unity ne borne pas Color à [0,1] avant la carte graphique.
    public static Color AmbientMoteColor(DifficultyTier tier)
    {
        const float boost = 2.6f;
        Color baseColor = LightColor(tier);
        return new Color(baseColor.r * boost, baseColor.g * boost, baseColor.b * boost, 1f);
    }
}
