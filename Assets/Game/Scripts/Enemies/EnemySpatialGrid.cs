using System.Collections.Generic;
using UnityEngine;

// AJOUTÉ (2026-10-04) - optimisation performance : retour utilisateur "toujours ~20 FPS avec beaucoup d'ennemis,
// alors que j'ai un bon PC... que font les meilleurs jeux du genre pour n'avoir aucun problème de latence ?".
//
// Cause trouvée en lisant le code (pas supposée) : EnemyBase.GetBaseSeparation() ET sa copie quasi-identique
// EnemyShooter.GetSeparationForce() (force de répulsion pour ne pas que les ennemis se chevauchent visuellement)
// appelaient CHACUNE Physics.OverlapSphereNonAlloc() - un vrai appel au moteur physique (broadphase + narrowphase)
// - À CHAQUE FRAME, POUR CHAQUE ENNEMI. Avec 300 ennemis, ça fait jusqu'à 300 requêtes physiques séparées par
// frame, rien que pour cette répulsion cosmétique, AVANT même de compter l'IA, les dégâts ou le rendu - cause la
// plus probable du ralentissement observé (confirmé par benchmark : même SANS aucune arme équipée, 300 ennemis
// faisaient déjà chuter le framerate significativement par rapport à 150, alors qu'aucune autre logique ne tourne
// à cette fréquence pour chaque ennemi).
//
// Solution standard dans les jeux à forte densité d'unités (ce que font les horde-survivors qui encaissent des
// centaines d'ennemis sans ralentir) : une grille spatiale (spatial hash) reconstruite UNE SEULE FOIS par frame
// (coût total O(n), pas O(n) requêtes séparées), interrogée ensuite en O(1) amorti par chaque ennemi - aucun appel
// au moteur physique nécessaire pour un simple "qui est près de moi".
//
// Reconstruction paresseuse (premier appel de la frame) plutôt qu'un MonoBehaviour dédié avec un ordre d'exécution
// précis à garantir : plus simple, et correct quel que soit l'ordre d'Update() entre ennemis.
// OPTIMISÉ (2026-11-29, mesuré avec l'espacement entre ennemis : 4 ms par image à 160 ennemis) : la position est
// relevée UNE fois à la construction (lire transform.position à chaque candidat coûtait l'essentiel), la clé de case est
// un entier, et seules les cases réellement touchées par le rayon sont visitées. Les positions ont au pire une image de
// retard (quelques centimètres), sans effet sur une répulsion.
public static class EnemySpatialGrid
{
    private const float CellSize = 2.5f;

    private struct Entry
    {
        public EnemyBase enemy;
        public float x, z;
    }

    private static readonly Dictionary<int, List<Entry>> _cells = new Dictionary<int, List<Entry>>(256);
    // CORRIGÉ (2026-12-06, audit) - seules les cases OCCUPÉES restent dans _cells : avant, chaque case traversée une fois
    // y restait pour toute la partie (carte ouverte : des milliers en fin de partie), et toutes étaient vidées à chaque
    // image. Les listes des cases libérées sont gardées de côté pour être réutilisées, sans allocation.
    private static readonly List<int> _usedKeys = new List<int>(256);
    private static readonly Stack<List<Entry>> _spareLists = new Stack<List<Entry>>(256);
    private static readonly List<EnemyBase> _registered = new List<EnemyBase>(512);
    private static int _builtFrame = -1;

    // AJOUTÉ (2026-10-16) - nombre d'ennemis normaux actifs (enregistrés dans OnEnable, retirés dans OnDisable) : lu
    // par EnemySpawner à la place de FindGameObjectsWithTag("Enemy"), qui allouait un tableau à chaque vague.
    public static int Count => _registered.Count;

    public static void Register(EnemyBase enemy)
    {
        if (!_registered.Contains(enemy)) _registered.Add(enemy);
    }

    public static void Unregister(EnemyBase enemy)
    {
        _registered.Remove(enemy);
    }

    private static int Cell(float coordinate) => Mathf.FloorToInt(coordinate / CellSize);
    private static int Key(int x, int z) => (x << 16) ^ (z & 0xFFFF);

    private static void BuildIfNeeded()
    {
        if (_builtFrame == Time.frameCount) return;
        _builtFrame = Time.frameCount;

        for (int i = 0; i < _usedKeys.Count; i++)
        {
            List<Entry> used = _cells[_usedKeys[i]];
            used.Clear();
            _spareLists.Push(used);
        }
        _cells.Clear();
        _usedKeys.Clear();

        for (int i = 0; i < _registered.Count; i++)
        {
            EnemyBase e = _registered[i];
            if (e == null || !e.isActiveAndEnabled) continue;

            Vector3 position = e.transform.position;
            int key = Key(Cell(position.x), Cell(position.z));
            if (!_cells.TryGetValue(key, out List<Entry> list))
            {
                list = _spareLists.Count > 0 ? _spareLists.Pop() : new List<Entry>(8);
                _cells[key] = list;
                _usedKeys.Add(key);
            }
            list.Add(new Entry { enemy = e, x = position.x, z = position.z });
        }
    }

    // Remplit 'results' avec les ennemis à moins de 'radius' de 'position' (sauf 'self'), jamais d'allocation ici
    // (buffer fourni par l'appelant, même convention que Physics.OverlapSphereNonAlloc qu'elle remplace).
    // 'positions' (facultatif) reçoit leur position à plat (y = 0), sans relire leur Transform.
    public static int QueryNeighbors(Vector3 position, float radius, EnemyBase self, EnemyBase[] results,
                                     Vector3[] positions = null)
    {
        BuildIfNeeded();

        int count = 0;
        float sqrRadius = radius * radius;
        int maxX = Cell(position.x + radius), maxZ = Cell(position.z + radius);

        for (int cx = Cell(position.x - radius); cx <= maxX; cx++)
        {
            for (int cz = Cell(position.z - radius); cz <= maxZ; cz++)
            {
                if (!_cells.TryGetValue(Key(cx, cz), out List<Entry> list)) continue;

                for (int i = 0; i < list.Count; i++)
                {
                    Entry entry = list[i];
                    float dx = entry.x - position.x, dz = entry.z - position.z;
                    if (dx * dx + dz * dz > sqrRadius || ReferenceEquals(entry.enemy, self)) continue;

                    if (positions != null) positions[count] = new Vector3(entry.x, 0f, entry.z);
                    results[count++] = entry.enemy;
                    if (count >= results.Length) return count;
                }
            }
        }
        return count;
    }
}
