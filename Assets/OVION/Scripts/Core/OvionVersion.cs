namespace Ovion
{
    /// <summary>
    /// Single source of truth for version numbers. Anything that is persisted (saves, generated
    /// worlds) records the version it was produced with, so later builds can migrate it instead of
    /// silently reinterpreting it.
    /// </summary>
    public static class OvionVersion
    {
        /// <summary>Player-facing game version (also written to PlayerSettings.bundleVersion).</summary>
        public const string Game = "2.0.0";

        /// <summary>Save file format. Bump together with a migration step in SaveManager.Migrate.</summary>
        public const int SaveFormat = 2;
    }

    /// <summary>
    /// Terrain generator versions. A world keeps the generator it was created with for its whole
    /// life: changing the height function under an existing save would bury or float its buildings.
    /// </summary>
    public static class WorldGenVersions
    {
        /// <summary>V1: the bounded 512 × 512 m starter region that fades into ocean at its border.</summary>
        public const int V1Region = 1;

        /// <summary>
        /// V2: a 16 km world with several continents and deep oceans, mountain ranges and valleys,
        /// rivers, lakes, volcanoes, latitude-based climate and swamp/volcanic biomes.
        /// </summary>
        public const int V2Continents = 2;

        /// <summary>
        /// V3: an expanded V1 world. The original 512 m region is unchanged out to ~230 m from the centre,
        /// then a ring of sea opens onto an endless V4 landscape. Old V1 saves are moved to this on load.
        /// </summary>
        public const int V3ExpandedRegion = 3;

        /// <summary>V4: the V2 continents without a border — endless, with repeating north/south climate bands.</summary>
        public const int V4Infinite = 4;

        /// <summary>Generator used for newly created worlds.</summary>
        public const int Current = V4Infinite;

        public static bool IsSupported(int version) => version >= V1Region && version <= Current;

        /// <summary>True when the world has no border.</summary>
        public static bool IsInfinite(int version) => version == V3ExpandedRegion || version == V4Infinite;
    }
}
