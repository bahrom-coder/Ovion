using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Physics layer indices. Names are declared in ProjectSettings/TagManager.asset but the code
    /// only relies on the indices, so it keeps working even if the names are edited.
    /// </summary>
    public static class Layers
    {
        public const int Default = 0;
        public const int IgnoreRaycast = 2;
        public const int Water = 4;
        public const int Terrain = 8;
        public const int Player = 9;
        public const int Creature = 10;
        public const int Building = 11;
        public const int Resource = 12;
        public const int Item = 13;
        public const int Projectile = 14;
        public const int Preview = 15;

        public static readonly int TerrainMask = 1 << Terrain;
        public static readonly int GroundMask = (1 << Terrain) | (1 << Building) | (1 << Default);
        public static readonly int CameraCollisionMask = (1 << Terrain) | (1 << Building) | (1 << Default) | (1 << Resource);
        public static readonly int InteractMask = (1 << Resource) | (1 << Building) | (1 << Item) | (1 << Creature) | (1 << Default);
        public static readonly int HitMask = (1 << Terrain) | (1 << Building) | (1 << Resource) | (1 << Creature) | (1 << Default);
        public static readonly int DamageableMask = (1 << Creature) | (1 << Player);
        public static readonly int BuildBlockMask = (1 << Building) | (1 << Player) | (1 << Creature) | (1 << Resource);

        public static void SetLayerRecursive(GameObject go, int layer)
        {
            if (go == null) return;
            go.layer = layer;
            var t = go.transform;
            for (int i = 0; i < t.childCount; i++) SetLayerRecursive(t.GetChild(i).gameObject, layer);
        }
    }
}
