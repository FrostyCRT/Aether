using UnityEngine;

// MODIFIÉ (2026-10-19, diagnostic complet - refonte de la forme de carte par palier de difficulté) - ZoneHalfSize
// (un seul scalaire, carte carrée symétrique) ne peut plus décrire les 3 formes voulues : Modéré = infini sur les
// 2 axes, Violent = tunnel (mur sur Z seulement, X infini), Apocalyptique = boîte fermée sur les 4 côtés. Remplacé
// par 2 paires de bornes indépendantes (X et Z), chacune pouvant valoir ±Infinity pour un axe sans mur. Mathf.Clamp
// gère nativement les bornes infinies (aucune comparaison ne peut dépasser ±Infinity), donc ClampToZone n'a besoin
// d'aucun cas particulier. Initialisée une fois par GameManager.Awake() via ResetForNewRun(), avant que quoi que ce
// soit (spawner, boss, décor) n'en ait besoin.
public static class MapBoundaryUtils
{
    public static float MinX { get; private set; } = float.NegativeInfinity;
    public static float MaxX { get; private set; } = float.PositiveInfinity;
    public static float MinZ { get; private set; } = float.NegativeInfinity;
    public static float MaxZ { get; private set; } = float.PositiveInfinity;

    // AJOUTÉ (2026-12-19, retour utilisateur : « arrondir les bords dans la difficulté apocalyptique, là c'est un angle droit trop
    // brut ») - rayon des coins de la boîte (0 = angle droit). Seule la boîte Apocalyptique en a un (DifficultyTiers.CornerRadius).
    public static float CornerRadius { get; private set; }

    public static bool HasBoundX => !float.IsInfinity(MinX) || !float.IsInfinity(MaxX);
    public static bool HasBoundZ => !float.IsInfinity(MinZ) || !float.IsInfinity(MaxZ);

    // MODIFIÉ (2026-10-20, carrousel de difficulté - "les boss [...] dans les autres difficultés bénéficient du
    // scale [...] logique qu'il y ait un niveau de difficulté pour ça aussi") - le palier de difficulté (et donc sa
    // forme/taille de carte) s'applique maintenant aussi en Sans fin et Ruée de boss, pas seulement le Classique :
    // les 3 modes partagent désormais le même carrousel de difficulté (page Accueil), il serait incohérent que la
    // carte elle-même n'en tienne pas compte. Choc des titans garde son ancienne carte carrée fixe (pas de palier,
    // jamais proposé dans le carrousel - 3 boss positionnés par GameModes.TitansSpawnOffset sur une arène dont la
    // taille ne doit pas changer).
    public static void ResetForNewRun()
    {
        ArenaActive = false;
        if (GameModes.IsTitans)
        {
            SetBounds(-55f, 55f, -55f, 55f);
            CornerRadius = 0f;
        }
        else
        {
            DifficultyTiers.GetBounds(DifficultyTiers.Current, out float minX, out float maxX, out float minZ, out float maxZ);
            SetBounds(minX, maxX, minZ, maxZ);
            CornerRadius = DifficultyTiers.CornerRadius(DifficultyTiers.Current);
        }
        MapMinX = MinX; MapMaxX = MaxX; MapMinZ = MinZ; MapMaxZ = MaxZ; MapCornerRadius = CornerRadius;
    }

    // AJOUTÉ (2026-12-22, arène de boss - voir BossArena) - pendant un combat de boss en Modéré / Violent, les bornes deviennent
    // celles de l'arène (tout ce qui appelle ClampToZone / DistanceToWall - héros, boss, ennemis, événements - y est donc tenu) ;
    // les bornes de la CARTE restent lisibles via Map* (décor au sol : ne doit pas dépendre de l'arène, sinon les cases de décor
    // générées pendant le combat resteraient vides après). ResetForNewRun annule toujours l'arène (statiques : survivent à la scène).
    public static bool ArenaActive { get; private set; }
    public static float MapMinX { get; private set; } = float.NegativeInfinity;
    public static float MapMaxX { get; private set; } = float.PositiveInfinity;
    public static float MapMinZ { get; private set; } = float.NegativeInfinity;
    public static float MapMaxZ { get; private set; } = float.PositiveInfinity;
    public static float MapCornerRadius { get; private set; }

    public static void SetArena(float minX, float maxX, float minZ, float maxZ, float cornerRadius)
    {
        ArenaActive = true;
        SetBounds(minX, maxX, minZ, maxZ);
        CornerRadius = cornerRadius;
    }

    public static void ClearArena()
    {
        if (!ArenaActive) return;
        ArenaActive = false;
        SetBounds(MapMinX, MapMaxX, MapMinZ, MapMaxZ);
        CornerRadius = MapCornerRadius;
    }

    private static void SetBounds(float minX, float maxX, float minZ, float maxZ)
    {
        MinX = minX;
        MaxX = maxX;
        MinZ = minZ;
        MaxZ = maxZ;
    }

    // MODIFIÉ (2026-12-19) - inset : marge gardée à l'intérieur des murs (0 = pile sur le mur) ; coins arrondis (CornerRadius) :
    // dans un coin, le point est ramené sur l'arc de cercle au lieu de l'angle droit.
    public static Vector3 ClampToZone(Vector3 position, float inset = 0f)
    {
        float minX = MinX + inset, maxX = MaxX - inset, minZ = MinZ + inset, maxZ = MaxZ - inset;
        position.x = Mathf.Clamp(position.x, minX, maxX);
        position.z = Mathf.Clamp(position.z, minZ, maxZ);
        float r = CornerRadius - inset;
        if (CornerRadius > 0f && r > 0.01f)
        {
            // centre de l'arc du coin le plus proche
            float cx = Mathf.Clamp(position.x, minX + r, maxX - r);
            float cz = Mathf.Clamp(position.z, minZ + r, maxZ - r);
            float dx = position.x - cx, dz = position.z - cz;
            float d2 = dx * dx + dz * dz;
            if (d2 > r * r)
            {
                float k = r / Mathf.Sqrt(d2);
                position.x = cx + dx * k;
                position.z = cz + dz * k;
            }
        }
        return position;
    }

    // Distance (signée) au mur : > 0 à l'intérieur, < 0 dehors (coins arrondis compris). Infini sans mur.
    public static float DistanceToWall(Vector3 p) => DistanceToWall(p, MinX, MaxX, MinZ, MaxZ, CornerRadius);

    // Même chose avec les bornes de la carte, arène ignorée (décor au sol).
    public static float DistanceToMapWall(Vector3 p) => DistanceToWall(p, MapMinX, MapMaxX, MapMinZ, MapMaxZ, MapCornerRadius);

    private static float DistanceToWall(Vector3 p, float minX, float maxX, float minZ, float maxZ, float r)
    {
        float dx = Mathf.Min(p.x - minX, maxX - p.x);
        float dz = Mathf.Min(p.z - minZ, maxZ - p.z);
        if (r > 0f && dx < r && dz < r)
        {
            float ex = r - dx, ez = r - dz;
            return r - Mathf.Sqrt(ex * ex + ez * ez);
        }
        return Mathf.Min(dx, dz);
    }
}
