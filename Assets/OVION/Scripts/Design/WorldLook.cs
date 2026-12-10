using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Editable look of the generated world: ground colours per biome, rock, grass, flowers and the main
    /// prop (tree / rock) colours. Lives at Resources/OVION/Design/WorldLook.asset (menu OVION ▸ Design).
    ///
    /// Only colours and densities of decoration live here — never terrain shape — so editing it can not
    /// break existing saves. Values are plain fields, so worker threads may read them once loaded.
    /// Changes in Play mode stay after stopping; press "Rebuild world" in the inspector to see them.
    /// </summary>
    [CreateAssetMenu(menuName = "OVION/Design/World Look", fileName = "WorldLook")]
    public sealed class WorldLook : ScriptableObject
    {
        [Header("Biome ground")]
        public Color grassland = new Color(0.34f, 0.62f, 0.2f);
        public Color forest = new Color(0.16f, 0.42f, 0.2f);
        public Color magicGrove = new Color(0.3f, 0.48f, 0.7f);
        public Color swamp = new Color(0.3f, 0.42f, 0.26f);
        public Color beach = new Color(0.95f, 0.86f, 0.62f);
        public Color desert = new Color(0.93f, 0.76f, 0.47f);
        public Color snow = new Color(0.93f, 0.96f, 1f);
        public Color mountain = new Color(0.55f, 0.55f, 0.6f);
        public Color volcanic = new Color(0.28f, 0.24f, 0.24f);
        public Color oceanFloor = new Color(0.72f, 0.66f, 0.5f);
        public Color riverBed = new Color(0.5f, 0.48f, 0.38f);

        [Header("Ground blending")]
        [Tooltip("Warm, dry grass near deserts.")] public Color dryGrass = new Color(0.78f, 0.74f, 0.42f);
        [Tooltip("Cold, grey grass near tundra.")] public Color coldGrass = new Color(0.62f, 0.7f, 0.6f);
        public Color rock = new Color(0.5f, 0.47f, 0.46f);
        public Color snowRock = new Color(0.62f, 0.64f, 0.72f);
        public Color volcanicRock = new Color(0.2f, 0.17f, 0.17f);
        [Tooltip("Wet sand at the waterline.")] public Color wetSand = new Color(0.55f, 0.5f, 0.38f);
        [Range(0f, 0.2f), Tooltip("Strength of the small colour noise on the ground.")] public float groundNoise = 0.06f;

        [Header("Grass and flowers")]
        [Range(0f, 2f), Tooltip("Multiplies the graphics preset's grass density.")] public float grassDensity = 1f;
        [Tooltip("Colour blended into grass blade tips.")] public Color grassTip = new Color(0.85f, 0.95f, 0.55f);
        [Range(0f, 1f)] public float grassTipBlend = 0.45f;
        [Range(0f, 3f), Tooltip("Multiplies how many flowers grow.")] public float flowerAmount = 1f;
        public Color[] flowerPetals =
        {
            new Color(1f, 0.62f, 0.78f), new Color(1f, 0.86f, 0.35f), new Color(0.98f, 0.97f, 1f), new Color(0.62f, 0.55f, 1f),
        };
        public Color magicFlower = new Color(0.6f, 0.85f, 1f);
        public Color flowerCentre = new Color(1f, 0.85f, 0.3f);

        [Header("Trees")]
        public Color oakBark = new Color(0.42f, 0.28f, 0.18f);
        public Color oakLeavesA = new Color(0.42f, 0.76f, 0.3f);
        public Color oakLeavesB = new Color(0.58f, 0.84f, 0.34f);
        public Color oakLeavesShadow = new Color(0.14f, 0.36f, 0.2f);
        public Color sakuraBark = new Color(0.32f, 0.2f, 0.17f);
        public Color sakuraBlossomA = new Color(1f, 0.74f, 0.86f);
        public Color sakuraBlossomB = new Color(1f, 0.82f, 0.9f);
        public Color sakuraBlossomShadow = new Color(0.78f, 0.4f, 0.58f);
        public Color pineBark = new Color(0.4f, 0.27f, 0.18f);
        public Color pineNeedlesA = new Color(0.18f, 0.48f, 0.38f);
        public Color pineNeedlesB = new Color(0.24f, 0.55f, 0.36f);
        public Color pineNeedlesShadow = new Color(0.1f, 0.3f, 0.26f);

        [Header("Rocks")]
        public Color stone = new Color(0.58f, 0.58f, 0.62f);
        public Color ironStone = new Color(0.48f, 0.45f, 0.47f);
        public Color ironOre = new Color(0.8f, 0.52f, 0.38f);

        public Color BiomeColor(Biome b)
        {
            switch (b)
            {
                case Biome.Ocean: return oceanFloor;
                case Biome.River: return riverBed;
                case Biome.Beach: return beach;
                case Biome.Forest: return forest;
                case Biome.Desert: return desert;
                case Biome.Snow: return snow;
                case Biome.Mountain: return mountain;
                case Biome.MagicGrove: return magicGrove;
                case Biome.Swamp: return swamp;
                case Biome.Volcanic: return volcanic;
                default: return grassland;
            }
        }

        public Color FlowerPetal(float kind)
        {
            if (flowerPetals == null || flowerPetals.Length == 0) return Color.white;
            // Same split as the original hand-tuned palette for four colours: 40 / 25 / 20 / 15 %.
            if (flowerPetals.Length == 4)
                return flowerPetals[kind < 0.4f ? 0 : kind < 0.65f ? 1 : kind < 0.85f ? 2 : 3];
            return flowerPetals[Mathf.Clamp((int)(kind * flowerPetals.Length), 0, flowerPetals.Length - 1)];
        }
    }
}
