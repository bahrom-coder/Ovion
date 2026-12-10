using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Ovion.Tests
{
    /// <summary>Milestone 1: V1 → V2 save migration, V1 save protection, backups and recovery.</summary>
    public class SaveMigrationTests
    {
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            TestContent.Activate();
            _dir = Path.Combine(Path.GetTempPath(), "ovion_test_migration_" + System.Guid.NewGuid().ToString("N"));
            SaveManager.Directory = _dir;
            Directory.CreateDirectory(_dir);
        }

        [TearDown]
        public void TearDown()
        {
            SaveManager.Directory = null;
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private static SaveData Sample(int day = 4)
        {
            var d = new SaveData { worldSeed = 777, seedText = "hanami", worldTime = 1234.5, timeOfDay = 9.5f, day = day, activeSpell = "fireball" };
            d.player.position = new Vector3(12f, 6f, -40f);
            d.player.health = 72f;
            d.inventory.Add(new ItemStack("wood", 30));
            d.inventory.Add(new ItemStack("stone_axe", 1, 40));
            d.spells.Add(new SpellSave { id = "fireball", level = 2, xp = 5f });
            d.buildings.Add(new BuildingSave { pieceId = "wooden_wall", position = new Vector3(14f, 6f, -38f), yaw = 90f, health = 100f });
            d.depletedNodes.Add(new DepletedNodeSave { key = 123456789L, respawnAt = 2000.0 });
            d.progression.enemiesDefeated = 3;
            d.progression.discoveredBiomes.Add("Forest");
            return d;
        }

        /// <summary>JSON exactly as OVION V1 wrote it: version 1, game version 1.0.0, none of the V2 fields.</summary>
        private static string V1Json(int day = 4)
        {
            string json = JsonUtility.ToJson(Sample(day), true);
            json = Regex.Replace(json, @"^\s*""(worldGenVersion|originalVersion|migratedFromGameVersion)"":.*\r?\n", "", RegexOptions.Multiline);
            json = Regex.Replace(json, @"""version"": \d+", @"""version"": 1");
            json = Regex.Replace(json, @"""gameVersion"": ""[^""]*""", @"""gameVersion"": ""1.0.0""");
            StringAssert.DoesNotContain("worldGenVersion", json);
            return json;
        }

        private string WriteSlot(string slot, string json)
        {
            string path = SaveManager.PathFor(slot);
            File.WriteAllText(path, json);
            return path;
        }

        // ------------------------------------------------------------------ Migration

        [Test]
        public void V1Save_MigratesToV2_KeepingAllData_AndExpandsTheV1Terrain()
        {
            WriteSlot("slot1", V1Json());
            var d = SaveManager.Load("slot1");
            Assert.IsNotNull(d);
            Assert.AreEqual(2, d.version);
            Assert.AreEqual(1, d.originalVersion);
            Assert.AreEqual("1.0.0", d.migratedFromGameVersion);
            Assert.AreEqual(WorldGenVersions.V3ExpandedRegion, d.worldGenVersion, "V1 worlds move to the expanded V1 generator");
            Assert.AreEqual(777, d.worldSeed);
            Assert.AreEqual("hanami", d.seedText);
            Assert.AreEqual(4, d.day);
            Assert.AreEqual(72f, d.player.health, 0.001f);
            Assert.AreEqual(2, d.inventory.Count);
            Assert.AreEqual(40, d.inventory[1].durability);
            Assert.AreEqual(1, d.buildings.Count);
            Assert.AreEqual(1, d.depletedNodes.Count);
            Assert.AreEqual(2, d.spells[0].level);
            Assert.AreEqual(3, d.progression.enemiesDefeated);
        }

        [Test]
        public void PreReleaseSave_WithoutVersionField_IsTreatedAsV1()
        {
            string json = Regex.Replace(V1Json(), @"^\s*""version"": 1,\r?\n", "", RegexOptions.Multiline);
            StringAssert.DoesNotContain("\"version\"", json);
            WriteSlot("slot1", json);
            Assert.AreEqual(1, SaveManager.ReadFileVersion(SaveManager.PathFor("slot1")));
            var d = SaveManager.Load("slot1");
            Assert.IsNotNull(d);
            Assert.AreEqual(WorldGenVersions.V3ExpandedRegion, d.worldGenVersion);
            Assert.AreEqual(1, d.originalVersion);
        }

        [Test]
        public void LoadingAV1Save_DoesNotTouchTheFile()
        {
            string path = WriteSlot("slot1", V1Json());
            byte[] before = File.ReadAllBytes(path);
            Assert.IsNotNull(SaveManager.Load("slot1"));
            SaveManager.GetInfo("slot1");
            CollectionAssert.AreEqual(before, File.ReadAllBytes(path));
        }

        [Test]
        public void MigratedSave_KeepsProvenance_WhenSavedAgain()
        {
            WriteSlot("slot1", V1Json());
            var d = SaveManager.Load("slot1");
            Assert.IsTrue(SaveManager.Save("slot1", d));
            var again = SaveManager.Load("slot1");
            Assert.AreEqual(SaveData.CurrentVersion, again.version);
            Assert.AreEqual(OvionVersion.Game, again.gameVersion);
            Assert.AreEqual(1, again.originalVersion);
            Assert.AreEqual(WorldGenVersions.V3ExpandedRegion, again.worldGenVersion);
            Assert.AreEqual("1.0.0", again.migratedFromGameVersion);
        }

        [Test]
        public void NewSave_UsesCurrentGenerator_AndIsNotMarkedMigrated()
        {
            Assert.IsTrue(SaveManager.Save("slot1", Sample()));
            var d = SaveManager.Load("slot1");
            Assert.AreEqual(WorldGenVersions.Current, d.worldGenVersion);
            Assert.AreEqual(SaveData.CurrentVersion, d.originalVersion);
            Assert.AreEqual("", d.migratedFromGameVersion);
            Assert.IsFalse(SaveManager.GetInfo("slot1").needsMigration);
        }

        [Test]
        public void SaveWithUnknownWorldGenerator_IsRejected()
        {
            var d = Sample();
            d.worldGenVersion = 999;
            WriteSlot("slot1", JsonUtility.ToJson(d, true));
            LogAssert.ignoreFailingMessages = true;
            Assert.IsNull(SaveManager.Load("slot1"));
            LogAssert.ignoreFailingMessages = false;
        }

        // ------------------------------------------------------------------ V1 protection

        [Test]
        public void FirstSaveOverAV1Slot_PreservesTheOriginalV1File()
        {
            string v1 = V1Json();
            WriteSlot("slot1", v1);
            var d = SaveManager.Load("slot1");
            Assert.IsTrue(SaveManager.Save("slot1", d));

            string original = Path.Combine(SaveManager.BackupDirectoryFor("slot1"), "original-v1.json");
            Assert.IsTrue(File.Exists(original), "V1 original must be kept");
            Assert.AreEqual(v1, File.ReadAllText(original));
            Assert.AreEqual(2, SaveManager.ReadFileVersion(SaveManager.PathFor("slot1")));
        }

        [Test]
        public void PreservedV1Original_IsNeverOverwritten()
        {
            string v1 = V1Json();
            WriteSlot("slot1", v1);
            for (int i = 0; i < 4; i++)
            {
                var d = SaveManager.Load("slot1");
                d.day = 10 + i;
                Assert.IsTrue(SaveManager.Save("slot1", d));
            }
            var originals = SaveManager.ListBackups("slot1").Where(b => b.kind == SaveBackupKind.OriginalFormat).ToList();
            Assert.AreEqual(1, originals.Count);
            Assert.AreEqual(v1, File.ReadAllText(originals[0].path));
        }

        [Test]
        public void ADifferentV1File_InTheSameSlot_IsKeptToo()
        {
            WriteSlot("slot1", V1Json(day: 4));
            Assert.IsTrue(SaveManager.Save("slot1", SaveManager.Load("slot1")));
            // The player went back to the V1 build and saved into the same slot again.
            string second = V1Json(day: 9);
            WriteSlot("slot1", second);
            Assert.IsTrue(SaveManager.Save("slot1", SaveManager.Load("slot1")));

            var originals = SaveManager.ListBackups("slot1").Where(b => b.kind == SaveBackupKind.OriginalFormat).ToList();
            Assert.AreEqual(2, originals.Count);
            Assert.IsTrue(originals.Any(o => File.ReadAllText(o.path) == second));
        }

        [Test]
        public void SaveFromANewerBuild_IsNotLoaded_AndIsPreservedIfOverwritten()
        {
            var future = Sample();
            future.version = SaveData.CurrentVersion + 5;
            string json = JsonUtility.ToJson(future, true);
            WriteSlot("slot2", json);

            LogAssert.ignoreFailingMessages = true;
            Assert.IsNull(SaveManager.Load("slot2"));
            var info = SaveManager.GetInfo("slot2");
            LogAssert.ignoreFailingMessages = false;
            Assert.IsTrue(info.exists);
            Assert.IsTrue(info.tooNew);
            Assert.IsFalse(info.loadable);
            Assert.IsNull(SaveManager.MostRecentSlot(), "Continue must not pick an unloadable slot");

            Assert.IsTrue(SaveManager.Save("slot2", Sample()));
            string kept = Path.Combine(SaveManager.BackupDirectoryFor("slot2"), $"original-v{future.version}.json");
            Assert.AreEqual(json, File.ReadAllText(kept));
        }

        [Test]
        public void UnreadableSave_IsKeptWhenOverwritten()
        {
            WriteSlot("slot3", "{ this is not json");
            Assert.IsTrue(SaveManager.Save("slot3", Sample()));
            var bad = SaveManager.ListBackups("slot3").Where(b => b.kind == SaveBackupKind.Unreadable).ToList();
            Assert.AreEqual(1, bad.Count);
            Assert.AreEqual("{ this is not json", File.ReadAllText(bad[0].path));
        }

        // ------------------------------------------------------------------ Backups & recovery

        [Test]
        public void RotatingBackups_KeepOnlyTheNewest()
        {
            for (int i = 1; i <= SaveManager.MaxRotatingBackups + 3; i++)
                Assert.IsTrue(SaveManager.Save("slot1", Sample(day: i)));
            var rotating = SaveManager.ListBackups("slot1").Where(b => b.kind == SaveBackupKind.Rotating).ToList();
            Assert.AreEqual(SaveManager.MaxRotatingBackups, rotating.Count);
            // Newest backup is the save that the last write replaced.
            var newest = JsonUtility.FromJson<SaveData>(File.ReadAllText(rotating[0].path));
            Assert.AreEqual(SaveManager.MaxRotatingBackups + 2, newest.day);
        }

        [Test]
        public void Load_RecoversFromRotatingBackup_WhenMainAndBakAreCorrupt()
        {
            for (int day = 1; day <= 3; day++) Assert.IsTrue(SaveManager.Save("slot1", Sample(day)));
            string path = SaveManager.PathFor("slot1");
            File.WriteAllText(path, "garbage");
            File.WriteAllText(path + ".bak", "");
            LogAssert.ignoreFailingMessages = true;
            var d = SaveManager.Load("slot1");
            LogAssert.ignoreFailingMessages = false;
            Assert.IsNotNull(d);
            Assert.AreEqual(2, d.day, "newest intact backup");
        }

        [Test]
        public void RestoreBackup_ReplacesTheSlot_AndBacksUpWhatItReplaced()
        {
            Assert.IsTrue(SaveManager.Save("slot1", Sample(day: 1)));
            Assert.IsTrue(SaveManager.Save("slot1", Sample(day: 2)));
            var day1 = SaveManager.ListBackups("slot1").First(b => b.kind == SaveBackupKind.Rotating);

            Assert.IsTrue(SaveManager.RestoreBackup("slot1", day1.path));
            Assert.AreEqual(1, SaveManager.Load("slot1").day);
            var newest = SaveManager.ListBackups("slot1").First(b => b.kind == SaveBackupKind.Rotating);
            Assert.AreEqual(2, JsonUtility.FromJson<SaveData>(File.ReadAllText(newest.path)).day, "day 2 is recoverable");
        }

        [Test]
        public void RestoreBackup_RefusesAnUnloadableFile()
        {
            Assert.IsTrue(SaveManager.Save("slot1", Sample(day: 5)));
            string junk = Path.Combine(_dir, "junk.json");
            File.WriteAllText(junk, "nope");
            LogAssert.ignoreFailingMessages = true;
            Assert.IsFalse(SaveManager.RestoreBackup("slot1", junk));
            LogAssert.ignoreFailingMessages = false;
            Assert.AreEqual(5, SaveManager.Load("slot1").day);
        }

        [Test]
        public void Delete_RemovesTheSlot_ButLeavesItRecoverable()
        {
            Assert.IsTrue(SaveManager.Save("slot1", Sample(day: 7)));
            Assert.IsTrue(SaveManager.Delete("slot1"));
            Assert.IsFalse(SaveManager.Exists("slot1"));
            Assert.IsFalse(File.Exists(SaveManager.PathFor("slot1") + ".bak"));
            var backup = SaveManager.ListBackups("slot1").First();
            Assert.IsTrue(SaveManager.RestoreBackup("slot1", backup.path));
            Assert.AreEqual(7, SaveManager.Load("slot1").day);
        }

        [Test]
        public void SlotInfo_FlagsV1Saves()
        {
            WriteSlot("slot1", V1Json());
            var info = SaveManager.GetInfo("slot1");
            Assert.IsTrue(info.exists);
            Assert.IsTrue(info.loadable);
            Assert.IsTrue(info.needsMigration);
            Assert.AreEqual(1, info.fileVersion);
            Assert.AreEqual("1.0.0", info.gameVersion);
            Assert.AreEqual(4, info.day);
        }
    }

    /// <summary>The V1 terrain must stay bit-for-bit stable so migrated V1 worlds line up with their saves.</summary>
    public class WorldGenVersionTests
    {
        // Captured from the unmodified OVION V1 generator.
        private static readonly object[] V1Golden =
        {
            new object[] { 2026, 0f, 0f, -0.4722717f, Biome.Ocean },
            new object[] { 2026, 37.5f, -120.25f, 4.5375495f, Biome.Grassland },
            new object[] { 2026, -200f, 180f, -10.4028025f, Biome.Ocean },
            new object[] { 2026, 255f, 10f, -14f, Biome.Ocean },
            new object[] { 42, 0f, 0f, 5.32669f, Biome.Grassland },
            new object[] { 42, 37.5f, -120.25f, 5.28371429f, Biome.Grassland },
            new object[] { 42, -200f, 180f, -10.0214081f, Biome.Ocean },
            new object[] { 42, 255f, 10f, -14f, Biome.River },
        };

        [TestCaseSource(nameof(V1Golden))]
        public void V1Generator_MatchesTheOriginalV1Terrain(int seed, float x, float z, float height, Biome biome)
        {
            var g = new WorldGenerator(seed, WorldGenVersions.V1Region);
            float h = g.GetHeight(x, z);
            Assert.AreEqual(height, h, 1e-4f);
            Assert.AreEqual(biome, g.GetBiome(x, z, h));
        }

        [Test]
        public void LegacyConstructor_IsTheV1Generator()
        {
            var a = new WorldGenerator(31337);
            var b = new WorldGenerator(31337, WorldGenVersions.V1Region);
            Assert.AreEqual(WorldGenVersions.V1Region, a.Version);
            for (int i = -200; i <= 200; i += 50)
                Assert.AreEqual(b.GetHeight(i, -i * 0.5f), a.GetHeight(i, -i * 0.5f));
        }

        [Test]
        public void UnsupportedGeneratorVersion_Throws()
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(() => WorldSettings.ForVersion(0));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => WorldSettings.ForVersion(WorldGenVersions.Current + 1));
        }
    }
}
