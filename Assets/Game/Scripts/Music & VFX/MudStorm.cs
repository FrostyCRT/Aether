using System.Collections.Generic;
using UnityEngine;

// AJOUTÉ (2026-11-28) - flaque du Marécage (fusion boue + foudre) : deux petits arcs qui rampent à la surface (allégé le
// jour même : la foudre prenait trop de place). Suit sa flaque et disparaît avec elle (retour au pool).
public class MudStorm : MonoBehaviour
{
    private const int ArcCount = 2;
    private static readonly Dictionary<Transform, MudStorm> Active = new Dictionary<Transform, MudStorm>();

    private Transform _target;
    private float _radius;
    private ElectricArcs _arcs;
    private readonly float[] _arcLife = new float[ArcCount];

    public static void Attach(Transform puddle, float radius)
    {
        if (puddle == null) return;
        if (!Active.TryGetValue(puddle, out MudStorm storm) || storm == null)
        {
            storm = new GameObject("MudStorm").AddComponent<MudStorm>();
            storm._arcs = storm.gameObject.AddComponent<ElectricArcs>();
            storm._arcs.Setup(ArcCount);
            Active[puddle] = storm;
        }
        storm._target = puddle;
        storm._radius = radius;
    }

    private Vector3 RandomPoint(float reach)
    {
        Vector2 p = Random.insideUnitCircle * (_radius * reach);
        return new Vector3(_target.position.x + p.x, 0.35f, _target.position.z + p.y);
    }

    private void Update()
    {
        if (_target == null || !_target.gameObject.activeInHierarchy)
        {
            if (!ReferenceEquals(_target, null)) Active.Remove(_target);
            Destroy(gameObject);
            return;
        }

        for (int i = 0; i < ArcCount; i++)
        {
            _arcLife[i] -= Time.deltaTime;
            if (_arcLife[i] > 0f) continue;
            _arcLife[i] = Random.Range(0.10f, 0.26f);
            Vector3 a = RandomPoint(0.75f);
            Vector3 b = Vector3.MoveTowards(a, RandomPoint(0.8f), _radius * 0.6f);
            if (Random.value < 0.35f) _arcs.Hide(i);
            else { _arcs.Hide(i); _arcs.SetArc(i, a, b, _radius * 0.09f, 0.05f, 0.85f); }
        }

    }
}
