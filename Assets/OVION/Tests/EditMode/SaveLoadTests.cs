using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Ovion.Tests
{
    public class SaveLoadTests
    {
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            TestContent.Activate();
            _dir = Path.Combine(Path.GetTempPath(), "ovion_test_saves_" + System.Guid.NewGuid().ToString("N"));
            SaveManager.Directory = _dir;
        }

        [TearDown]
        public void TearDown()
        {
            SaveManager.Directory = null;
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private static SaveData Sample()
        {
            var d = new SaveData
            {
                worldSeed = 12345,
                seedText = "sakura",
                worldTime = 4321.5,
                timeOfDay = 19.25f,
                day = 4,
                selectedHotbar = 3,
                activeSpell = "fireball"
            };
            d.player.position = new Vector3(10, 20, 30);
            d.player.health = 55f;
            d.player.hunger = 40f;
            d.inventory.Add(new ItemStack("wood", 42));
            d.inventory.Add(new ItemStack("wooden_axe", 1, 17));
            d.equipment.Add(new EquipSaveEntry { slot = EquipSlot.Body, stack = new ItemStack("basic_armor", 1) });
            d.spells.Add(new SpellSave { id = "fireball", level = 3, xp = 12f });
            d.buildings.Add(new BuildingSave { pieceId = "wooden_wall", position = new Vector3(1, 2, 3), yaw = 90f, health = 80f });
            d.depletedNodes.Add(new DepletedNodeSave { key = 9876543210L, respawnAt = 5000.0 });
            d.weather = new WeatherSave { type = WeatherType.Rain, remainingHours = 2f };
            d.progression.enemiesDefeated = 7;
            d.progression.discoveredBiomes.Add("Forest");
            return d;
        }

        [Test]
        public void SaveAndLoad_RoundTripsAllData()
        {
            Assert.IsTrue(SaveManager.Save("slot1", Sample()));
            var d = SaveManager.Load("slot1");
            Assert.IsNotNull(d);
            Assert.AreEqual(SaveData.CurrentVersion, d.version);
            Assert.AreEqual(12345, d.worldSeed);
            Assert.AreEqual("sakura", d.seedText);
            Assert.AreEqual(4321.5, d.worldTime, 0.0001);
            Assert.AreEqual(19.25f, d.timeOfDay, 0.0001f);
            Assert.AreEqual(4, d.day);
            Assert.AreEqual(new Vector3(10, 20, 30), d.player.position);
            Assert.AreEqual(55f, d.player.health);
            Assert.AreEqual(2, d.inventory.Count);
            Assert.AreEqual(42, d.inventory[0].count);
            Assert.AreEqual(17, d.inventory[1].durability);
            Assert.AreEqual(EquipSlot.Body, d.equipment[0].slot);
            Assert.AreEqual(3, d.spells[0].level);
            Assert.AreEqual("wooden_wall", d.buildings[0].pieceId);
            Assert.AreEqual(9876543210L, d.depletedNodes[0].key);
            Assert.AreEqual(WeatherType.Rain, d.weather.type);
            Assert.AreEqual(7, d.progression.enemiesDefeated);
            Assert.Contains("Forest", d.progression.discoveredBiomes);
        }

        [Test]
        public void Load_MissingSlot_ReturnsNull()
        {
            Assert.IsNull(SaveManager.Load("slot3"));
            Assert.IsFalse(SaveManager.Exists("slot3"));
        }

        [Test]
        public void Load_CorruptFile_FallsBackToBackup()
        {
            SaveManager.Save("slot2", Sample());
            var second = Sample();
            second.day = 9;
            SaveManager.Save("slot2", second); // previous file becomes .bak
            File.WriteAllText(SaveManager.PathFor("slot2"), "{ this is not json");
            var d = SaveManager.Load("slot2");
            Assert.IsNotNull(d, "backup used");
            Assert.AreEqual(4, d.day);
        }

        [Test]
        public void Load_NewerVersion_IsRejected()
        {
            var d = Sample();
            Directory.CreateDirectory(_dir);
            d.version = SaveData.CurrentVersion + 1;
            File.WriteAllText(SaveManager.PathFor("slot1"), JsonUtility.ToJson(d));
            Assert.IsNull(SaveManager.Load("slot1"));
        }

        [Test]
        public void Validate_RepairsInvalidValues()
        {
            var d = new SaveData { timeOfDay = 30f, day = -2, selectedHotbar = 99, inventory = null, spells = null };
            d.player.health = -10f;
            SaveManager.Validate(d);
            Assert.AreEqual(6f, d.timeOfDay, 0.001f);
            Assert.AreEqual(1, d.day);
            Assert.AreEqual(PlayerInventory.HotbarSize - 1, d.selectedHotbar);
            Assert.IsNotNull(d.inventory);
            Assert.IsNotNull(d.spells);
            Assert.GreaterOrEqual(d.player.health, 1f);
        }

        [Test]
        public void MostRecentSlot_And_Delete()
        {
            Assert.IsNull(SaveManager.MostRecentSlot());
            SaveManager.Save("slot1", Sample());
            Assert.AreEqual("slot1", SaveManager.MostRecentSlot());
            Assert.IsTrue(SaveManager.Delete("slot1"));
            Assert.IsNull(SaveManager.MostRecentSlot());
        }

        [Test]
        public void WorldState_DepletionPersistsAndRespawns()
        {
            var ws = new WorldState();
            ws.MarkDepleted(42L, 10f);
            Assert.IsTrue(ws.IsDepleted(42L));
            var restored = new WorldState();
            restored.LoadFrom(ws.ToSave(), ws.WorldTime);
            Assert.IsTrue(restored.IsDepleted(42L));
            long respawned = 0;
            restored.NodeRespawned += k => respawned = k;
            restored.Advance(11);
            restored.ProcessRespawns();
            Assert.AreEqual(42L, respawned);
            Assert.IsFalse(restored.IsDepleted(42L));
        }
    }
}
