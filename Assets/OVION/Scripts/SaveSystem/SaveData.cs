using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ovion { public enum Season { Spring, Summer, Autumn, Winter } }

namespace Ovion
{
    [Serializable]
    public sealed class PlayerSave
    {
        public Vector3 position;
        public float yaw;
        public float cameraPitch = 12f;
        public float health = 100f;
        public float stamina = 100f;
        public float mana = 100f;
        public float hunger = 100f;
        public float thirst = 100f;
        public float bodyTemperature = 37f;
        public Vector3 spawnPoint;
    }

    [Serializable] public sealed class QuestObjectiveSave { public string id; public int current; public bool completed; }
    [Serializable] public sealed class QuestSave { public string id; public bool started; public bool completed; public bool failed; public List<QuestObjectiveSave> objectives = new List<QuestObjectiveSave>(); }
    [Serializable] public sealed class FactionSave { public string id; public float reputation; }

    /// <summary>World progression and statistics.</summary>
    [Serializable]
    public sealed class ProgressionSave
    {
        public int enemiesDefeated;
        public int animalsHunted;
        public int itemsCrafted;
        public int piecesBuilt;
        public int deaths;
        public float playTimeSeconds;
        public List<string> discoveredBiomes = new List<string>();

        // New progression
        public int xp;
        public int level = 1;
        public int gold;
        public Season season = Season.Spring;
        public int seasonDay;
        public List<QuestSave> quests = new List<QuestSave>();
        public List<FactionSave> factions = new List<FactionSave>();
    }

    /// <summary>
    /// Complete save file. Versioned: when the format changes, bump OvionVersion.SaveFormat and add a
    /// migration step in SaveManager.Migrate so older saves keep loading.
    ///
    /// History:
    ///   1 — OVION V1.
    ///   2 — OVION V2: records the world generator version and migration provenance.
    /// </summary>
    [Serializable]
    public sealed class SaveData
    {
        public const int CurrentVersion = OvionVersion.SaveFormat;

        public int version = CurrentVersion;
        public string gameVersion = OvionVersion.Game;
        public string slotName = "";
        public string savedAtUtc = "";
        public int worldSeed;
        public string seedText = "";
        /// <summary>Terrain generator this world was created with (see WorldGenVersions). Never changes for a world.</summary>
        public int worldGenVersion = WorldGenVersions.Current;
        /// <summary>Save format the world was first written in (1 for worlds that began in V1).</summary>
        public int originalVersion = CurrentVersion;
        /// <summary>Game version that wrote the save before it was migrated, empty if never migrated.</summary>
        public string migratedFromGameVersion = "";
        public double worldTime;
        public float timeOfDay = 8f;
        public int day = 1;
        public PlayerSave player = new PlayerSave();
        public List<ItemStack> inventory = new List<ItemStack>();
        public List<EquipSaveEntry> equipment = new List<EquipSaveEntry>();
        public int selectedHotbar;
        public List<SpellSave> spells = new List<SpellSave>();
        public string activeSpell = "";
        public List<BuildingSave> buildings = new List<BuildingSave>();
        public List<DepletedNodeSave> depletedNodes = new List<DepletedNodeSave>();
        public WeatherSave weather;
        public ProgressionSave progression = new ProgressionSave();
    }

    /// <summary>Lightweight summary shown in the load menu.</summary>
    public struct SaveSlotInfo
    {
        public string slot;
        public bool exists;
        /// <summary>Save format stored on disk (before migration).</summary>
        public int fileVersion;
        /// <summary>True when the file is from an older format and will be migrated on load.</summary>
        public bool needsMigration;
        /// <summary>True when the file was written by a newer build and cannot be loaded.</summary>
        public bool tooNew;
        /// <summary>True when the slot (or one of its fallbacks) can be loaded by this build.</summary>
        public bool loadable;
        public string gameVersion;
        public string savedAtUtc;
        public int day;
        public float timeOfDay;
        public string seedText;
        public float playTimeSeconds;
        public DateTime lastWrite;
    }
}
