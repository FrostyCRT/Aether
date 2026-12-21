using UnityEngine;

// AJOUTÉ (2026-11-15, chantier Grimoire décidé avec l'utilisateur) - collection des premières découvertes, avec une petite
// prime d'éclats pour chacune. Décisions de l'utilisateur :
//  - une découverte = une ACTION du joueur : carte CHOISIE au level-up (coffre compris), fusion OBTENUE, boss BATTU (les échos
//    invoqués par la Source ne comptent pas, ni les cartes données d'office comme le build complet du Choc des titans) ;
//  - prime : 10 éclats par carte, 50 par fusion, 80 par boss (650 pour tout compléter), sans
//    multiplicateur de palier ni de mode. Depuis le 2026-11-22 elle n'est plus versée d'office : le joueur la récupère dans le
//    Grimoire (bouton « Récupérer », MetaProgressionManager.ClaimDiscovery) ;
//  - pas d'annonce en jeu (retiré le 2026-11-15 à la demande de l'utilisateur : Grimoire passif, comme un bestiaire qu'on
//    découvre en le rouvrant) ;
//  - les ennemis normaux pourront s'ajouter plus tard (modèles pas encore définitifs).
// Identifiants enregistrés dans SaveData.grimoire : "card:<UpgradeType>", "fusion:<nom de l'asset>", "boss:<1-3>".
// La page elle-même est GrimoireUI (bouton livre en bas à gauche de l'Accueil).
public static class Grimoire
{
    // MODIFIÉ (2026-12-19, retour utilisateur : « 595 éclats au total, c'est moche, pas un chiffre rond ») - 5 -> 10 :
    // 11 cartes x 10 + 6 fusions x 50 + 3 boss x 80 = 650.
    public const int CardEclats = 10;
    // CHANGÉ (2026-11-22, demande utilisateur : « bien plus d'éclats pour les fusions et les boss, c'est rare ») - 15/20 -> 50/80
    // (environ 3,5 victoires en Modéré). La prime se récupère dans le Grimoire (bouton « Récupérer »).
    public const int FusionEclats = 50;
    public const int BossEclats = 80;

    public static string UpgradeId(UpgradeData upgrade) =>
        upgrade.upgradeType == UpgradeType.Fusion ? "fusion:" + upgrade.name : "card:" + upgrade.upgradeType;

    public static int UpgradeEclats(UpgradeData upgrade) =>
        upgrade.upgradeType == UpgradeType.Fusion ? FusionEclats : CardEclats;

    public static string BossId(int bossNumber) => "boss:" + bossNumber;

    // Les 3 boss ont chacun leur script : la Source corrompue (3), le Cerf (2), le Dragon (BossBase seul, 1).
    public static int BossNumberOf(BossBase boss) => boss is BossCorruptedSource ? 3 : boss is BossDeer ? 2 : 1;

    public static bool IsDiscovered(SaveData data, string id) => data != null && data.grimoire != null && data.grimoire.Contains(id);

    // Carte choisie au level-up (LevelUpManager.SelectUpgrade).
    public static void DiscoverUpgrade(UpgradeData upgrade)
    {
        if (upgrade == null) return;
        Discover(UpgradeId(upgrade), upgrade.Name, UpgradeEclats(upgrade));
    }

    // Boss vaincu (BossBase, mort d'un boss non invoqué).
    public static void DiscoverBoss(BossBase boss, string displayName)
    {
        if (boss == null || boss.IsSummoned) return;
        Discover(BossId(BossNumberOf(boss)), displayName, BossEclats);
    }

    private static void Discover(string id, string displayName, int eclats)
    {
        MetaProgressionManager meta = MetaProgressionManager.Instance;
        if (meta != null) meta.RegisterDiscovery(id, eclats);
    }
}
