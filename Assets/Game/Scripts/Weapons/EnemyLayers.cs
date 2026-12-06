using UnityEngine;

// AJOUTÉ (2026-10-16, audit version finale) - masque de couche partagé par toutes les recherches d'ennemis des
// armes (Physics.OverlapSphereNonAlloc). Sans masque, les tampons de taille fixe (50/64) se remplissaient aussi avec
// les gemmes d'XP, les projectiles, le sol et le décor : avec beaucoup de gemmes au sol, des ennemis bien présents
// dans la zone n'étaient plus vus (Aura, Boue, Foudre, ciblage...). Ennemis ET boss sont sur la couche "Enemy"
// (vérifié sur tous les prefabs) - c'est déjà ce que fait le tir de base (WeaponBase._enemyLayer).
public static class EnemyLayers
{
    private static int _mask = -1;

    // AJOUTÉ (2026-12-06, audit) - taille de TOUS les tampons de recherche d'ennemis. Avant : 32 à 128 selon l'arme ; au-delà,
    // Unity renvoie les ennemis dans un ordre quelconque et oublie les autres. Mesuré dans une horde de 213 ennemis : la visée
    // auto (tampon de 50) prenait le mauvais ennemi 33 fois sur 49, jusqu'à 3,3 m plus loin que le plus proche. 512 couvre
    // largement le plafond d'ennemis du jeu (160 x multiplicateurs).
    public const int OverlapBufferSize = 512;

    public static int Mask
    {
        get
        {
            if (_mask == -1)
            {
                _mask = LayerMask.GetMask("Enemy");
                if (_mask == 0) _mask = Physics.DefaultRaycastLayers; // couche absente : comportement d'avant
            }
            return _mask;
        }
    }
}
