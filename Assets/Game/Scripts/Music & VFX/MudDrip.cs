using UnityEngine;

// Fusion Orbe de boue : l'Orbe de cristal CRASSEUX. La boue est un vrai modèle (Blender/build_crystal_orb_mud.py) plaqué sur
// une copie du cristal, comme sur un ballon après un match sous la pluie : elle roule avec l'orbe. Quelques gouttes tombent.
public static class MudDrip
{
    private static Material _dropMaterial;

    public static GameObject Attach(Transform orb)
    {
        var mud = new GameObject("MudCrust", typeof(MeshFilter), typeof(MeshRenderer));
        Transform crystal = orb.Find("Crystal");
        mud.transform.SetParent(crystal != null ? crystal : orb, false);   // enfant du cristal : tourne avec lui
        mud.GetComponent<MeshFilter>().sharedMesh = Resources.Load<Mesh>("CrystalOrbMud");
        var renderer = mud.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = Resources.Load<Material>("CrystalOrbMudMat");
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        AddDrops(orb, crystal != null ? crystal.localScale.x : 2.5f);
        return mud;
    }

    private static void AddDrops(Transform orb, float size)
    {
        var go = new GameObject("MudDrops");
        go.transform.SetParent(orb, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.7f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.28f);
        main.startColor = new Color(0.36f, 0.22f, 0.11f);
        main.gravityModifier = 0.35f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emission = ps.emission;
        emission.rateOverTime = 6f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.4f * size;
        var fade = ps.sizeOverLifetime;
        fade.enabled = true;
        fade.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.35f));
        var renderer = go.GetComponent<ParticleSystemRenderer>();
        if (_dropMaterial == null)
            _dropMaterial = new Material(Shader.Find("Sprites/Default")) { mainTexture = FXSprites.Disc().texture };
        renderer.sharedMaterial = _dropMaterial;
        renderer.sortingOrder = -4;
        ps.Play();
    }
}
