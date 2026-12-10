using System.Collections.Generic;
using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Generates and caches stylised meshes for vegetation, rocks, ores and ruins. A handful of
    /// variants per visual type are built once and shared, so thousands of props cost only a few
    /// meshes (and batch through the SRP Batcher / GPU instancing).
    /// </summary>
    public static class PropMeshFactory
    {
        public const int VariantsPerVisual = 4;
        private static readonly Dictionary<int, Mesh> Cache = new Dictionary<int, Mesh>();
        private static readonly MeshBuilder Builder = new MeshBuilder();

        public static Mesh Get(NodeVisual visual, int variant)
        {
            variant = Mathf.Abs(variant) % VariantsPerVisual;
            int key = (int)visual * 16 + variant;
            if (Cache.TryGetValue(key, out var mesh) && mesh != null) return mesh;
            Builder.Clear();
            int seed = key * 7919 + 13;
            switch (visual)
            {
                // One oak variant in four is a cherry-blossom tree: the concept's pink accents.
                case NodeVisual.OakTree: if (variant == 3) BuildSakura(seed); else BuildOak(seed); break;
                case NodeVisual.PineTree: BuildPine(seed); break;
                case NodeVisual.MagicTree: BuildMagicTree(seed); break;
                case NodeVisual.Bush: BuildBush(seed); break;
                case NodeVisual.FiberPlant: BuildFiber(seed); break;
                case NodeVisual.Rock: BuildRock(seed, DesignAssets.World.stone, null); break;
                case NodeVisual.IronVein: BuildRock(seed, DesignAssets.World.ironStone, DesignAssets.World.ironOre); break;
                case NodeVisual.Crystal: BuildCrystal(seed); break;
                case NodeVisual.Pebbles: BuildPebbles(seed); break;
                case NodeVisual.Cactus: BuildCactus(seed); break;
            }
            mesh = Builder.ToMesh(visual + "_" + variant);
            Cache[key] = mesh;
            return mesh;
        }

        public static bool IsTree(NodeVisual v) => v == NodeVisual.OakTree || v == NodeVisual.PineTree || v == NodeVisual.MagicTree;

        private static readonly Dictionary<int, Mesh> FarCache = new Dictionary<int, Mesh>();

        /// <summary>
        /// Low-poly stand-in for a tree in the distant ring (about 30 triangles instead of thousands). Same
        /// silhouette size and the same per-variant colours as the full tree, so the swap at the near ring is
        /// hard to notice.
        /// </summary>
        public static Mesh FarTree(NodeVisual visual, int variant)
        {
            variant = Mathf.Abs(variant) % VariantsPerVisual;
            int key = (int)visual * 16 + variant;
            if (FarCache.TryGetValue(key, out var mesh) && mesh != null) return mesh;
            int seed = key * 7919 + 13; // the full tree's seed: identical colours and heights
            var look = DesignAssets.World;
            var b = new MeshBuilder();
            switch (visual)
            {
                case NodeVisual.OakTree when variant == 3:
                {
                    float h = 2.4f + R(seed, 0) * 0.6f;
                    Color top = Color.Lerp(look.sakuraBlossomA, look.sakuraBlossomB, R(seed, 12));
                    b.AddCylinder(Vector3.zero, h + 0.4f, 0.3f, 0.16f, 4, look.sakuraBark, false);
                    b.AddSphere(new Vector3(0, h + 1.0f, 0), new Vector3(3.1f, 1.9f, 3.1f), top, 0, 0.12f, seed, look.sakuraBlossomShadow);
                    break;
                }
                case NodeVisual.OakTree:
                {
                    float h = 2.6f + R(seed, 0) * 0.8f;
                    Color top = Color.Lerp(look.oakLeavesA, look.oakLeavesB, R(seed, 1));
                    b.AddCylinder(Vector3.zero, h + 0.4f, 0.34f, 0.18f, 4, look.oakBark, false);
                    b.AddSphere(new Vector3(0, h + 1.2f, 0), new Vector3(2.7f, 2.2f, 2.7f), top, 0, 0.12f, seed, look.oakLeavesShadow);
                    break;
                }
                case NodeVisual.PineTree:
                {
                    float h = 4.5f + R(seed, 0) * 1.5f;
                    Color top = Color.Lerp(look.pineNeedlesA, look.pineNeedlesB, R(seed, 1));
                    Color dark = look.pineNeedlesShadow;
                    b.AddCylinder(Vector3.zero, h * 0.3f, 0.28f, 0.18f, 4, look.pineBark, false);
                    b.AddCylinder(new Vector3(0, h * 0.2f, 0), h * 0.55f, 2.0f, 0.6f, 6, Color.Lerp(dark, top, 0.45f), true);
                    b.AddCylinder(new Vector3(0, h * 0.6f, 0), h * 0.55f, 1.2f, 0f, 6, top, true, Quaternion.Euler(0, 30f, 0));
                    break;
                }
                case NodeVisual.MagicTree:
                {
                    float h = 3.2f + R(seed, 0);
                    Color leaf = Color.Lerp(new Color(0.55f, 0.82f, 1f), new Color(0.9f, 0.6f, 1f), R(seed, 90));
                    b.AddCylinder(Vector3.zero, h + 0.3f, 0.3f, 0.18f, 4, new Color(0.42f, 0.34f, 0.5f), false);
                    b.AddSphere(new Vector3(0, h + 1.1f, 0), new Vector3(2.4f, 2.0f, 2.4f), leaf, 0, 0.12f, seed, new Color(0.3f, 0.35f, 0.6f));
                    break;
                }
                default: return null;
            }
            mesh = b.ToMesh("FarTree_" + visual + "_" + variant);
            FarCache[key] = mesh;
            return mesh;
        }

        /// <summary>
        /// Forgets the generated meshes so the next request rebuilds them (after WorldLook edits). The old
        /// meshes are not destroyed: objects outside the streamed chunks (floating islands) still use them.
        /// </summary>
        public static void ClearCache() => Cache.Clear();

        /// <summary>The node's mesh: the definition's custom mesh when set, otherwise the generated one.</summary>
        public static Mesh MeshFor(ResourceNodeDefinition def, int variant)
        {
            var custom = def.customMeshes;
            if (custom != null && custom.Length > 0)
            {
                var m = custom[Mathf.Abs(variant) % custom.Length];
                if (m != null) return m;
            }
            return Get(def.visual, variant);
        }

        /// <summary>The node's material: the definition's custom material, or the toon prop material.</summary>
        public static Material MaterialFor(ResourceNodeDefinition def, bool allowWind = true)
        {
            if (def.customMaterial != null) return def.customMaterial;
            if (IsGlowing(def.visual)) return MaterialLibrary.Crystal;
            return allowWind && UsesWind(def.visual) ? MaterialLibrary.PropsWind : MaterialLibrary.PropsStatic;
        }

        public static bool UsesWind(NodeVisual v) => v == NodeVisual.OakTree || v == NodeVisual.PineTree || v == NodeVisual.MagicTree || v == NodeVisual.Bush || v == NodeVisual.FiberPlant;
        public static bool IsGlowing(NodeVisual v) => v == NodeVisual.Crystal || v == NodeVisual.MagicTree;

        private static float R(int seed, int i) => HashUtil.Hash01(seed, i, 977);

        private static void BuildOak(int seed)
        {
            var look = DesignAssets.World;
            Color bark = look.oakBark;
            float h = 2.6f + R(seed, 0) * 0.8f;
            Builder.AddCylinder(Vector3.zero, h, 0.36f, 0.2f, 8, bark, false);
            // Branches reaching into the crown.
            for (int i = 0; i < 3; i++)
            {
                float a = i * 120f + R(seed, 3 + i) * 40f;
                Builder.AddCylinder(new Vector3(0, h * (0.6f + i * 0.1f), 0), 1.3f, 0.13f, 0.05f, 5, bark, false, Quaternion.Euler(0, a, -48f));
            }
            Color leafTop = Color.Lerp(look.oakLeavesA, look.oakLeavesB, R(seed, 1));
            Color leafBottom = look.oakLeavesShadow;
            Crown(seed, new Vector3(0, h + 1.1f, 0), 2.0f, leafTop, leafBottom, 1f);
        }

        /// <summary>
        /// A full, cloud-like crown: a dense core plus two rings of smaller lumpy clusters and a few
        /// sunlit tufts on top, instead of a handful of big blobs.
        /// </summary>
        private static void Crown(int seed, Vector3 c, float radius, Color top, Color bottom, float lightTufts)
        {
            Builder.AddSphere(c, new Vector3(radius * 0.95f, radius * 0.8f, radius * 0.95f), Color.Lerp(bottom, top, 0.55f), 2, 0.16f, seed, bottom);
            int ring = 7;
            for (int i = 0; i < ring; i++)
            {
                float a = i / (float)ring * Mathf.PI * 2f + R(seed, 110 + i);
                float rad = radius * (0.75f + R(seed, 120 + i) * 0.25f);
                Vector3 p = c + new Vector3(Mathf.Cos(a) * rad, -radius * 0.15f + R(seed, 130 + i) * radius * 0.35f, Mathf.Sin(a) * rad);
                float sz = radius * (0.5f + R(seed, 140 + i) * 0.2f);
                Builder.AddSphere(p, new Vector3(sz, sz * 0.85f, sz), Color.Lerp(bottom, top, 0.75f), 1, 0.22f, seed + 7 * i, bottom);
            }
            int upper = 5;
            for (int i = 0; i < upper; i++)
            {
                float a = i / (float)upper * Mathf.PI * 2f + R(seed, 150 + i) + 0.6f;
                float rad = radius * (0.45f + R(seed, 160 + i) * 0.2f);
                Vector3 p = c + new Vector3(Mathf.Cos(a) * rad, radius * (0.45f + R(seed, 170 + i) * 0.2f), Mathf.Sin(a) * rad);
                float sz = radius * (0.42f + R(seed, 180 + i) * 0.15f);
                Color tc = Color.Lerp(top, Color.Lerp(top, new Color(1f, 1f, 0.85f), 0.35f), lightTufts * R(seed, 190 + i));
                Builder.AddSphere(p, new Vector3(sz, sz * 0.8f, sz), tc, 1, 0.2f, seed + 13 * i, Color.Lerp(bottom, top, 0.6f));
            }
        }

        private static void BuildSakura(int seed)
        {
            var look = DesignAssets.World;
            Color bark = look.sakuraBark;
            float h = 2.4f + R(seed, 0) * 0.6f;
            // Leaning, slightly twisted trunk with spreading limbs.
            Vector3 p = Vector3.zero;
            float lean = (R(seed, 1) - 0.5f) * 0.5f;
            for (int i = 0; i < 3; i++)
            {
                Builder.AddCylinder(p, h / 3f + 0.08f, 0.32f - i * 0.06f, 0.26f - i * 0.06f, 7, bark, false);
                p += new Vector3(lean * 0.4f, h / 3f, (R(seed, 2 + i) - 0.5f) * 0.25f);
            }
            for (int i = 0; i < 4; i++)
            {
                float a = i * 90f + R(seed, 6 + i) * 50f;
                Builder.AddCylinder(p - Vector3.up * 0.3f, 1.6f, 0.14f, 0.04f, 5, bark, false, Quaternion.Euler(0, a, -58f));
            }
            Color top = Color.Lerp(look.sakuraBlossomA, look.sakuraBlossomB, R(seed, 12));
            Color bottom = look.sakuraBlossomShadow;
            Crown(seed, p + new Vector3(0, 1.0f, 0), 2.1f, top, bottom, 1f);
            // Wide, low canopy spread typical of cherry trees.
            for (int i = 0; i < 4; i++)
            {
                float a = i / 4f * Mathf.PI * 2f + 0.4f;
                Vector3 c = p + new Vector3(Mathf.Cos(a) * 2.4f, 0.2f, Mathf.Sin(a) * 2.4f);
                Builder.AddSphere(c, new Vector3(1.0f, 0.65f, 1.0f), top, 1, 0.25f, seed + 31 * i, bottom);
            }
        }

        private static void BuildPine(int seed)
        {
            var look = DesignAssets.World;
            Color bark = look.pineBark;
            float h = 4.5f + R(seed, 0) * 1.5f;
            Builder.AddCylinder(Vector3.zero, h * 0.4f, 0.3f, 0.2f, 6, bark, false);
            Color top = Color.Lerp(look.pineNeedlesA, look.pineNeedlesB, R(seed, 1));
            Color dark = look.pineNeedlesShadow;
            int tiers = 6;
            for (int i = 0; i < tiers; i++)
            {
                float t = i / (float)tiers;
                float y = h * 0.2f + t * h * 0.68f;
                float rad = Mathf.Lerp(2.0f, 0.55f, t) * (0.9f + R(seed, 5 + i) * 0.2f);
                Builder.AddCylinder(new Vector3(0, y, 0), h * 0.26f, rad, 0f, 11, Color.Lerp(dark, top, 0.35f + t * 0.65f), true, Quaternion.Euler(0, i * 17f, 0));
            }
        }

        private static void BuildMagicTree(int seed)
        {
            Color bark = new Color(0.42f, 0.34f, 0.5f);
            float h = 3.2f + R(seed, 0);
            // Twisting trunk built from offset segments.
            Vector3 p = Vector3.zero;
            for (int i = 0; i < 4; i++)
            {
                Vector3 off = new Vector3((R(seed, 50 + i) - 0.5f) * 0.25f, 0, (R(seed, 60 + i) - 0.5f) * 0.25f);
                Builder.AddCylinder(p, h / 4f + 0.05f, 0.32f - i * 0.05f, 0.27f - i * 0.05f, 7, bark, false);
                p += new Vector3(off.x, h / 4f, off.z);
            }
            Color leafA = new Color(0.55f, 0.82f, 1f), leafB = new Color(0.9f, 0.6f, 1f);
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * Mathf.PI * 2f;
                float rad = i == 0 ? 0f : 1.3f;
                Vector3 c = p + new Vector3(Mathf.Cos(a) * rad, 0.5f + R(seed, 70 + i) * 1.2f, Mathf.Sin(a) * rad);
                float s = i == 0 ? 1.7f : 1.05f + R(seed, 80 + i) * 0.4f;
                Builder.AddSphere(c, new Vector3(s, s * 0.8f, s), Color.Lerp(leafA, leafB, R(seed, 90 + i)), 1, 0.15f, seed + i, new Color(0.3f, 0.35f, 0.6f));
            }
            // Hanging glow fruit.
            for (int i = 0; i < 5; i++)
            {
                float a = R(seed, 100 + i) * Mathf.PI * 2f;
                Vector3 c = p + new Vector3(Mathf.Cos(a) * 1.6f, -0.3f, Mathf.Sin(a) * 1.6f);
                Builder.AddSphere(c, Vector3.one * 0.16f, new Color(1f, 0.95f, 0.6f), 0);
            }
        }

        private static void BuildBush(int seed)
        {
            Color leaf = new Color(0.3f, 0.62f, 0.3f), dark = new Color(0.15f, 0.38f, 0.2f);
            for (int i = 0; i < 4; i++)
            {
                float a = i / 4f * Mathf.PI * 2f + R(seed, i);
                Vector3 c = new Vector3(Mathf.Cos(a) * 0.45f, 0.45f + R(seed, 10 + i) * 0.2f, Mathf.Sin(a) * 0.45f);
                Builder.AddSphere(c, new Vector3(0.65f, 0.55f, 0.65f), leaf, 1, 0.2f, seed + i, dark);
            }
            for (int i = 0; i < 9; i++)
            {
                float a = R(seed, 20 + i) * Mathf.PI * 2f;
                float y = 0.35f + R(seed, 30 + i) * 0.6f;
                Vector3 c = new Vector3(Mathf.Cos(a) * 0.85f, y, Mathf.Sin(a) * 0.85f);
                Builder.AddSphere(c, Vector3.one * 0.11f, new Color(0.95f, 0.25f, 0.4f), 0);
            }
        }

        private static void BuildFiber(int seed)
        {
            Color baseC = new Color(0.38f, 0.6f, 0.25f), tip = new Color(0.82f, 0.9f, 0.45f);
            for (int i = 0; i < 10; i++)
            {
                float a = i / 10f * Mathf.PI * 2f + R(seed, i) * 0.6f;
                float lean = 15f + R(seed, 10 + i) * 25f;
                var rot = Quaternion.Euler(Mathf.Sin(a) * lean, 0, -Mathf.Cos(a) * lean);
                Builder.AddCylinder(new Vector3(Mathf.Cos(a) * 0.12f, 0, Mathf.Sin(a) * 0.12f), 0.9f + R(seed, 20 + i) * 0.5f, 0.06f, 0f, 3,
                    Color.Lerp(baseC, tip, R(seed, 30 + i)), false, rot);
            }
        }

        private static void BuildRock(int seed, Color color, Color? oreColor)
        {
            Color dark = color * 0.7f;
            dark.a = 1f;
            Builder.AddSphere(new Vector3(0, 0.45f, 0), new Vector3(1.25f, 0.95f, 1.1f), color, 1, 0.22f, seed, dark);
            Builder.AddSphere(new Vector3(0.7f, 0.25f, 0.4f), new Vector3(0.6f, 0.5f, 0.55f), color, 1, 0.25f, seed + 1, dark);
            if (oreColor.HasValue)
            {
                for (int i = 0; i < 7; i++)
                {
                    float a = R(seed, i) * Mathf.PI * 2f;
                    Vector3 c = new Vector3(Mathf.Cos(a) * 0.95f, 0.4f + R(seed, 10 + i) * 0.6f, Mathf.Sin(a) * 0.85f);
                    Builder.AddSphere(c, Vector3.one * (0.16f + R(seed, 20 + i) * 0.1f), oreColor.Value, 0, 0.3f, seed + i);
                }
            }
        }

        private static void BuildCrystal(int seed)
        {
            Builder.AddSphere(new Vector3(0, 0.15f, 0), new Vector3(0.9f, 0.4f, 0.9f), new Color(0.45f, 0.45f, 0.55f), 1, 0.25f, seed);
            Color a = new Color(0.45f, 0.85f, 1f), b = new Color(0.8f, 0.55f, 1f);
            for (int i = 0; i < 6; i++)
            {
                float ang = i / 6f * Mathf.PI * 2f + R(seed, i);
                float tilt = i == 0 ? 0f : 18f + R(seed, 10 + i) * 18f;
                var rot = Quaternion.Euler(Mathf.Sin(ang) * tilt, R(seed, 30 + i) * 60f, -Mathf.Cos(ang) * tilt);
                Vector3 basePos = i == 0 ? Vector3.zero : new Vector3(Mathf.Cos(ang) * 0.35f, 0.05f, Mathf.Sin(ang) * 0.35f);
                float h = i == 0 ? 2.2f : 0.9f + R(seed, 20 + i) * 0.8f;
                Builder.AddCrystal(basePos, h, i == 0 ? 0.32f : 0.18f, Color.Lerp(a, b, R(seed, 40 + i)), rot);
            }
        }

        private static void BuildPebbles(int seed)
        {
            Color c = new Color(0.62f, 0.62f, 0.64f);
            for (int i = 0; i < 5; i++)
            {
                float a = R(seed, i) * Mathf.PI * 2f;
                float r = R(seed, 10 + i) * 0.5f;
                float s = 0.16f + R(seed, 20 + i) * 0.14f;
                Builder.AddSphere(new Vector3(Mathf.Cos(a) * r, s * 0.6f, Mathf.Sin(a) * r), new Vector3(s * 1.3f, s, s * 1.1f), c, 0, 0.25f, seed + i);
            }
        }

        private static void BuildCactus(int seed)
        {
            Color g = new Color(0.36f, 0.62f, 0.38f);
            float h = 2f + R(seed, 0) * 0.6f;
            Builder.AddCylinder(Vector3.zero, h, 0.3f, 0.26f, 8, g, false);
            Builder.AddSphere(new Vector3(0, h, 0), new Vector3(0.26f, 0.2f, 0.26f), g, 1);
            Builder.AddCylinder(new Vector3(0.25f, h * 0.45f, 0), 0.5f, 0.15f, 0.15f, 6, g, false, Quaternion.Euler(0, 0, -90));
            Builder.AddCylinder(new Vector3(0.7f, h * 0.45f, 0), 0.7f, 0.15f, 0.13f, 6, g, false);
            Builder.AddSphere(new Vector3(0.7f, h * 0.45f + 0.7f, 0), Vector3.one * 0.13f, g, 0);
            Builder.AddSphere(new Vector3(0, h + 0.2f, 0), Vector3.one * 0.15f, new Color(1f, 0.5f, 0.7f), 0);
        }

        // ------------------------------------------------------------------ Decorations

        /// <summary>A broken colonnade with a ring of pillars – ancient ruins.</summary>
        public static Mesh Ruins(int variant)
        {
            int key = 1000 + Mathf.Abs(variant) % 3;
            if (Cache.TryGetValue(key, out var m) && m != null) return m;
            Builder.Clear();
            int seed = key * 31;
            Color stone = new Color(0.78f, 0.76f, 0.7f), moss = new Color(0.45f, 0.62f, 0.4f);
            Builder.AddCylinder(new Vector3(0, -0.5f, 0), 0.75f, 5.2f, 5f, 16, Color.Lerp(stone, moss, 0.2f), true);
            int pillars = 8;
            for (int i = 0; i < pillars; i++)
            {
                float a = i / (float)pillars * Mathf.PI * 2f;
                Vector3 p = new Vector3(Mathf.Cos(a) * 4.2f, 0.2f, Mathf.Sin(a) * 4.2f);
                float h = R(seed, i) < 0.35f ? 0.8f + R(seed, 10 + i) : 3.5f + R(seed, 20 + i) * 1.5f;
                Builder.AddCylinder(p, h, 0.42f, 0.38f, 8, Color.Lerp(stone, moss, R(seed, 30 + i) * 0.4f), true);
                if (h > 3f) Builder.AddBox(p + new Vector3(0, h + 0.15f, 0), new Vector3(1f, 0.3f, 1f), stone);
            }
            // A glowing rune stone in the centre.
            Builder.AddBox(new Vector3(0, 0.9f, 0), new Vector3(0.9f, 1.4f, 0.9f), new Color(0.55f, 0.55f, 0.65f), Quaternion.Euler(0, 45, 0));
            Builder.AddCrystal(new Vector3(0, 1.6f, 0), 1.2f, 0.25f, new Color(0.6f, 0.85f, 1f), Quaternion.identity);
            m = Builder.ToMesh("Ruins_" + variant);
            Cache[key] = m;
            return m;
        }

        /// <summary>
        /// Builds a combined grass/flower mesh for one chunk. Combined geometry keeps draw calls to
        /// one per chunk instead of one per tuft.
        /// </summary>
        public static Mesh BuildGrassMesh(WorldGenerator gen, int cx, int cz, int chunkSize, float densityScale)
        {
            var look = DesignAssets.World;
            densityScale *= look.grassDensity;
            if (densityScale <= 0.01f) return null;
            var b = new MeshBuilder();
            // Blade vertices get the ground normal instead of their own (see below); flowers keep theirs.
            var bladeVerts = new List<int>(4096);
            var bladeNormals = new List<Vector3>(4096);
            int cells = Mathf.Max(4, Mathf.RoundToInt(chunkSize / 1.55f));
            float cell = chunkSize / (float)cells;
            float ox = cx * chunkSize, oz = cz * chunkSize;
            for (int ix = 0; ix < cells; ix++)
            for (int iz = 0; iz < cells; iz++)
            {
                float r0 = HashUtil.Hash01(cx * 4096 + ix, cz * 4096 + iz, gen.Seed + 17);
                if (r0 > 0.55f * densityScale) continue;
                float x = ox + (ix + HashUtil.Hash01(ix, iz, cx * 31 + cz + gen.Seed)) * cell;
                float z = oz + (iz + HashUtil.Hash01(iz, ix, cz * 37 + cx + gen.Seed)) * cell;
                float h = gen.GetHeight(x, z);
                if (h < gen.SeaLevel + 0.6f) continue;
                Biome biome = gen.GetBiome(x, z, h);
                if (biome == Biome.Desert || biome == Biome.Snow || biome == Biome.Mountain || biome == Biome.Beach || biome == Biome.Volcanic) continue;
                Vector3 n = gen.GetNormal(x, z);
                if (n.y < 0.8f) continue;
                Color grass = WorldGenerator.BiomeGroundColor(biome);
                // Roots sink into the ground colour, slightly darker (contact shadow); tips catch the light.
                Color root = grass * 0.82f;
                root.a = 1f;
                Color tip = Color.Lerp(grass, look.grassTip, look.grassTipBlend * (0.75f + 0.5f * r0));
                Vector3 basePos = new Vector3(x - ox, h - 0.05f, z - oz);
                // Lighting normal: the ground's, tipped a little up so blades read like a soft lit carpet,
                // never as dark spikes (a thin blade's own normal points sideways, half of them into shade).
                Vector3 litNormal = Vector3.Normalize(n + Vector3.up * 0.6f);
                int blades = 5;
                for (int k = 0; k < blades; k++)
                {
                    float a = (k / (float)blades + r0) * Mathf.PI * 2f;
                    float spread = 0.06f + 0.14f * HashUtil.Hash01(k + 11, ix * 13 + iz, gen.Seed);
                    Vector3 dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    Vector3 side = new Vector3(-dir.z, 0, dir.x) * 0.05f;
                    Vector3 p = basePos + dir * spread;
                    float bh = 0.32f + HashUtil.Hash01(k, ix * 7 + iz, gen.Seed) * 0.38f;
                    Vector3 top = p + dir * (0.14f + bh * 0.18f) + Vector3.up * bh;
                    // One triangle per face (both faces, so blades never vanish edge-on).
                    for (int face = 0; face < 2; face++)
                    {
                        int i0 = b.AddVertex(p - side, root);
                        int i1 = b.AddVertex(p + side, root);
                        int i4 = b.AddVertex(top, tip);
                        if (face == 0) b.AddTriangle(i0, i4, i1);
                        else b.AddTriangle(i0, i1, i4);
                        for (int v = i0; v <= i4; v++) { bladeVerts.Add(v); bladeNormals.Add(litNormal); }
                    }
                }
                // Flowers: sparse everywhere, plentiful in meadow patches (low-frequency noise), as in the concept.
                float meadow = Mathf.PerlinNoise(x * 0.018f + gen.Seed * 0.001f, z * 0.018f + 37.1f);
                float flowerChance = (0.05f + Mathf.Clamp01((meadow - 0.55f) * 3f) * 0.35f) * look.flowerAmount;
                if (biome == Biome.Forest) flowerChance *= 0.5f;
                float rf = HashUtil.Hash01(cx * 4096 + ix, cz * 4096 + iz, gen.Seed + 29);
                if (rf < flowerChance)
                {
                    float kind = HashUtil.Hash01(ix, iz, gen.Seed + 31 + cx * 5 + cz);
                    Color petal = biome == Biome.MagicGrove ? look.magicFlower : look.FlowerPetal(kind);
                    int heads = 1 + (int)(kind * 7f) % 3;
                    for (int f = 0; f < heads; f++)
                    {
                        float fa = (f / 3f + kind) * Mathf.PI * 2f;
                        Vector3 fp = basePos + new Vector3(Mathf.Cos(fa), 0, Mathf.Sin(fa)) * (f == 0 ? 0f : 0.22f);
                        float fh = 0.38f + 0.12f * ((f + kind * 3f) % 1f);
                        b.AddCylinder(fp, fh, 0.018f, 0.018f, 3, grass, false);
                        b.AddSphere(fp + Vector3.up * (fh + 0.03f), new Vector3(0.13f, 0.05f, 0.13f), petal, 0);
                        b.AddSphere(fp + Vector3.up * (fh + 0.06f), new Vector3(0.045f, 0.03f, 0.045f), look.flowerCentre, 0);
                    }
                }
            }
            if (b.VertexCount == 0) return null;
            var mesh = b.ToMesh($"Grass_{cx}_{cz}");
            var normals = mesh.normals;
            for (int i = 0; i < bladeVerts.Count; i++) normals[bladeVerts[i]] = bladeNormals[i];
            mesh.normals = normals;
            mesh.UploadMeshData(false);
            return mesh;
        }
    }
}
