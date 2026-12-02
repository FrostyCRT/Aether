using UnityEngine;

// Explosion de cristal du tir de base (nœud Réputation « Fragmentation » d'Aether, 1 projectile sur 4) et de la Frappe
// fantôme. Couleur d'Aether : rouge rubis aux reflets or. Forme dure et facettée, jamais d'anneau (réservé aux
// télégraphes ennemis) ni de flamme (Boule de feu).
// 2026-11-29 (retour utilisateur : « pas graphique [...] vu qu'on peut faire des modèles 3D ») - les éclats plats sont
// remplacés par des pointes et des éclats 3D, voir Burst3DVFX.
public static class ArcaneBurstVFX
{
    public static readonly Color AetherRuby = new Color(0.93f, 0.16f, 0.2f);
    public static readonly Color AetherGold = new Color(1f, 0.78f, 0.38f);   // reflets du cristal

    public static void Spawn(Vector3 position, float radius, Color tint) => Burst3DVFX.Crystal(position, radius, tint);
}
