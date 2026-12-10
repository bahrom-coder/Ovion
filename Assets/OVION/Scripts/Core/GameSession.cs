using System;
using System.Collections;
using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// One play session: builds the world, player and every gameplay system for a seed (optionally
    /// restoring a save), connects them, and tears everything down when returning to the menu.
    /// </summary>
    public sealed class GameSession : MonoBehaviour
    {
        public static GameSession Instance { get; private set; }

        public int Seed { get; private set; }
        public string SeedText { get; private set; }
        /// <summary>Terrain generator version of this world (see WorldGenVersions).</summary>
        public int WorldGenVersion { get; private set; } = WorldGenVersions.Current;
        /// <summary>Save format this world was first written in (1 = started in V1).</summary>
        public int OriginalSaveVersion { get; private set; } = SaveData.CurrentVersion;
        public WorldGenerator World { get; private set; }
        public WorldState WorldState { get; private set; }
        public WorldStreamer Streamer { get; private set; }
        public PlayerCharacter Player { get; private set; }
        public ThirdPersonCamera CameraRig { get; private set; }
        public DayNightCycle DayNight { get; private set; }
        public WeatherSystem Weather { get; private set; }
        public CreatureManager Creatures { get; private set; }
        public BuildingSystem Building { get; private set; }
        public ProgressionSave Progress { get; private set; } = new ProgressionSave();

        // New systems (M3-M10)
        public ExperienceSystem Experience { get; private set; }
        public SeasonSystem Seasons { get; private set; }
        public QuestManager Quests { get; private set; }
        public FactionSystem Factions { get; private set; }
        public NPCManager NPCs { get; private set; }
        public MountSystem Mounts { get; private set; }
        public Currency Currency { get; private set; }
        public Vector3 SpawnPoint { get; private set; }
        public bool Ready { get; private set; }
        public Biome CurrentBiome { get; private set; } = Biome.Grassland;

        public const float AutosaveIntervalSeconds = 300f;
        private float _autosaveTimer = AutosaveIntervalSeconds;
        private WaterSystem _water;
        private FloatingIslands _islands;

        public event Action<Biome> BiomeChanged;

        /// <summary>Coroutine that builds a session. progress receives (0..1, message) for the loading screen.</summary>
        public static IEnumerator Create(string seedText, SaveData save, Camera camera, Light sun, Action<float, string> progress, Action<GameSession> done)
        {
            if (Instance != null) Instance.Shutdown();
            progress?.Invoke(0.05f, "Reading the stars…");
            yield return null;

            var root = new GameObject("GameSession");
            var s = root.AddComponent<GameSession>();
            Instance = s;
            s.SeedText = save != null ? save.seedText : seedText;
            int seed = save != null ? save.worldSeed : HashUtil.SeedFromText(seedText);
            if (save == null && string.IsNullOrWhiteSpace(seedText)) seed = UnityEngine.Random.Range(1, int.MaxValue);
            if (string.IsNullOrWhiteSpace(s.SeedText)) s.SeedText = seed.ToString();
            s.Seed = seed;

            // Core services.
            // A world keeps the generator it was created with (V1 saves stay on the V1 terrain).
            s.WorldGenVersion = save != null ? save.worldGenVersion : WorldGenVersions.Current;
            s.OriginalSaveVersion = save != null ? save.originalVersion : SaveData.CurrentVersion;
            s.World = new WorldGenerator(seed, s.WorldGenVersion);
            s.WorldState = new WorldState();
            if (save != null) s.WorldState.LoadFrom(save.depletedNodes, save.worldTime);
            Services.Register(s.World);
            Services.Register(s.WorldState);
            NetworkSession.Reset();

            progress?.Invoke(0.15f, "Shaping the land…");
            yield return null;

            var db = ContentDatabase.Active;
            var streamerGo = new GameObject("World");
            streamerGo.transform.SetParent(root.transform, false);
            s.Streamer = streamerGo.AddComponent<WorldStreamer>();
            s.Streamer.Initialize(s.World, db != null ? db.resourceNodes : null);
            var settings = GameBootstrap.Instance != null ? GameBootstrap.Instance.Settings : new GameSettings();
            s.Streamer.ApplySettings(settings);
            Services.Register(s.Streamer);

            s.SpawnPoint = s.World.FindSpawnPoint();
            if (save != null && save.player != null && save.player.spawnPoint != Vector3.zero) s.SpawnPoint = save.player.spawnPoint;
            Vector3 startPos = save != null && save.player != null ? save.player.position : s.SpawnPoint;

            // Generate the immediate surroundings synchronously, ring by ring, so the loading bar moves.
            for (int r = 0; r <= 2; r++)
            {
                s.Streamer.LoadImmediate(startPos, r);
                progress?.Invoke(0.2f + r * 0.18f, r == 0 ? "Growing forests…" : (r == 1 ? "Raising mountains…" : "Filling rivers and seas…"));
                yield return null;
            }

            if (s.Streamer.FarEnabled)
            {
                progress?.Invoke(0.74f, "Painting distant horizons…");
                yield return null;
                s.Streamer.LoadFarImmediate(startPos);
            }

            s._water = WaterSystem.Create(s.World.SeaLevel);
            s._water.transform.SetParent(root.transform, true);
            s._islands = FloatingIslands.Create(s.World, db);
            s._islands.transform.SetParent(root.transform, true);
            SkyLandmarks.Create(s.World).transform.SetParent(root.transform, true);
            var towerAccess = AncientTowerAccess.Create(s.World);
            if (towerAccess != null) towerAccess.transform.SetParent(root.transform, true);
            progress?.Invoke(0.8f, "Summoning creatures…");
            yield return null;

            // Environment.
            s.DayNight = DayNightCycle.Create(sun);
            s.DayNight.transform.SetParent(root.transform, true);
            s.Weather = WeatherSystem.Create(seed);
            s.Weather.transform.SetParent(root.transform, true);

            // Player + camera.
            s.CameraRig = ThirdPersonCamera.Create(camera);
            s.CameraRig.enabled = true;
            s.CameraRig.Apply(settings);
            Vector3 ground = GroundAt(startPos, s.World);
            s.Player = PlayerCharacter.Create(ground + Vector3.up * 0.1f, s.CameraRig, s.World);
            s.Player.transform.SetParent(root.transform, true);
            s.CameraRig.Target = s.Player.transform;
            s.Streamer.VisibleDistanceChanged += s.OnVisibleDistanceChanged;
            s.OnVisibleDistanceChanged(s.Streamer.VisibleDistance);
            s.Streamer.Focus = s.Player.transform;
            s._water.Follow = s.Player.transform;
            s.Weather.Follow = s.Player.transform;
            SpellExecutor.CameraShake = a => { if (s.CameraRig != null) s.CameraRig.Shake(a); };

            var creaturesGo = new GameObject("Creatures");
            creaturesGo.transform.SetParent(root.transform, false);
            s.Creatures = creaturesGo.AddComponent<CreatureManager>();
            s.Creatures.Initialize(s.World, db, s.Streamer);
            // Creatures only exist in dungeons — disable open-world spawning
            s.Creatures.SpawningEnabled = false;

            var buildGo = new GameObject("BuildingSystem");
            buildGo.transform.SetParent(root.transform, false);
            s.Building = buildGo.AddComponent<BuildingSystem>();
            s.Building.Initialize(s.Player, s.CameraRig);

            // ---- New systems ----
            s.Experience = s.Player.gameObject.AddComponent<ExperienceSystem>();
            s.Currency = s.Player.gameObject.AddComponent<Currency>();

            var seasonGo = new GameObject("SeasonSystem");
            seasonGo.transform.SetParent(root.transform, false);
            s.Seasons = seasonGo.AddComponent<SeasonSystem>();
            s.Seasons.Initialize(s.DayNight);

            var questGo = new GameObject("QuestManager");
            questGo.transform.SetParent(root.transform, false);
            s.Quests = questGo.AddComponent<QuestManager>();
            s.Quests.Initialize(db?.quests);

            var factionGo = new GameObject("FactionSystem");
            factionGo.transform.SetParent(root.transform, false);
            s.Factions = factionGo.AddComponent<FactionSystem>();

            var npcGo = new GameObject("NPCManager");
            npcGo.transform.SetParent(root.transform, false);
            s.NPCs = npcGo.AddComponent<NPCManager>();
            s.NPCs.Initialize(s.World, db?.npcs, s.SpawnPoint);

            s.Mounts = s.Player.gameObject.AddComponent<MountSystem>();
            s.Mounts.Initialize(s.Player);

            // Add combat components
            s.Player.gameObject.AddComponent<DodgeRoll>();
            s.Player.gameObject.AddComponent<ComboAttack>();
            s.Player.gameObject.AddComponent<ParrySystem>();
            s.Player.gameObject.AddComponent<BowSystem>();
            s.Player.gameObject.AddComponent<FishingSystem>();
            s.Player.gameObject.AddComponent<SwimmingSystem>();
            s.Player.gameObject.AddComponent<SkillTree>();
            var gemSockets = s.Player.gameObject.AddComponent<GemSocketSystem>();
            gemSockets.Initialize(s.Player);
            s.Player.gameObject.AddComponent<GemBuff>();
            s.Player.gameObject.AddComponent<ShieldSystem>();
            s.Player.gameObject.AddComponent<StealthSystem>();
            s.Player.gameObject.AddComponent<PetSystem>();
            s.Player.gameObject.AddComponent<PlayerMountSystem>();
            s.Player.gameObject.AddComponent<PlayerStats>();
            s.Player.gameObject.AddComponent<ClimbingSystem>();
            s.Player.gameObject.AddComponent<SpellCombo>();
            s.Player.gameObject.AddComponent<CreativeMode>();
            s.Player.gameObject.AddComponent<ScaffoldingPlacer>();

            // World systems
            var worldSys = new GameObject("WorldSystems");
            worldSys.AddComponent<RealTimeClock>();
            worldSys.AddComponent<RandomEventSystem>();
            worldSys.AddComponent<CraftingQueue>();
            worldSys.AddComponent<FurniturePlacement>();

            // WeatherSystem is already created by the world generator
            // ---- End new systems ----

            s.Player.Magic.LearnStarterSpells();
            if (save != null) s.ApplySave(save);
            else s.GiveStarterKit();

            s.CameraRig.SnapBehindTarget();
            if (save != null && save.player != null) s.CameraRig.Pitch = save.player.cameraPitch;

            CraftingSystem.Crafted += s.OnCrafted;
            GameEvents.PlayerDied += s.OnPlayerDied;
            TickManager.SlowTick += s.OnSlowTick;

            progress?.Invoke(1f, "Welcome to OVION");
            yield return null;
            s.Ready = true;
            done?.Invoke(s);
        }

        private static Vector3 GroundAt(Vector3 p, WorldGenerator gen)
        {
            if (Physics.Raycast(new Vector3(p.x, 300f, p.z), Vector3.down, out var hit, 600f, Layers.GroundMask, QueryTriggerInteraction.Ignore))
            {
                // Keep a saved position on top of buildings/islands if the player stood there.
                if (p.y > hit.point.y + 0.5f && Physics.Raycast(p + Vector3.up, Vector3.down, out var near, 3f, Layers.GroundMask, QueryTriggerInteraction.Ignore))
                    return near.point;
                return hit.point;
            }
            return new Vector3(p.x, Mathf.Max(gen.GetHeight(p.x, p.z), gen.SeaLevel) + 0.5f, p.z);
        }

        /// <summary>Camera clip, fog and the sea all follow how far terrain is drawn.</summary>
        private void OnVisibleDistanceChanged(float distance)
        {
            bool far = Streamer != null && Streamer.FarEnabled;
            if (CameraRig != null) CameraRig.MinFarClip = distance + 250f;
            if (DayNight != null)
            {
                DayNight.BaseFogDensity = far ? DayNightCycle.FogDensityFor(distance) : 0.0045f;
                DayNight.FogFadeDistance = far ? distance : 0f;
                DayNight.SeaLevelForFog = World != null ? World.SeaLevel : 0f;
            }
            if (_water != null) _water.SetFarExtent(far ? distance + 300f : 0f);
        }

        private void GiveStarterKit()
        {
            var inv = Player.Inventory;
            inv.Inventory.Add("berries", 6);
            inv.Inventory.Add("health_potion", 1);
            Progress = new ProgressionSave();
            DayNight.TimeOfDay = 8f;
            DayNight.Day = 1;
            GameEvents.Notify("Welcome to OVION! Gather wood and fiber, then press C to craft.", GameEvents.MagicColor);
        }

        private void OnCrafted(RecipeDefinition r)
        {
            Progress.itemsCrafted++;
            if (r != null) GameEvents.RaiseItemCrafted(r.outputItemId);
        }

        private void OnPlayerDied()
        {
            Progress.deaths++;
            UIManager.Instance?.ShowDeath();
        }

        /// <summary>Revives the player at the spawn point (or the nearest campfire within 120 m).</summary>
        public void Respawn()
        {
            if (Player == null) return;
            Vector3 target = SpawnPoint;
            float best = 120f;
            foreach (var t in EnvironmentQuery.HeatSources)
            {
                if (t == null) continue;
                float d = Vector3.Distance(t.position, Player.transform.position);
                if (d < best)
                {
                    best = d;
                    target = t.position + t.forward * 1.5f + Vector3.right * 1.2f;
                }
            }
            Player.Vitals.Stats.Revive();
            Player.Vitals.Status.Clear();
            Player.Controller.Teleport(GroundAt(target, World) + Vector3.up * 0.2f);
            CameraRig.SnapBehindTarget();
            GameEvents.RaisePlayerRespawned();
            GameEvents.Notify("You awaken, guided by the light of OVION.", GameEvents.MagicColor);
        }

        private void Update()
        {
            if (!Ready) return;
            float dt = Time.deltaTime;
            WorldState.Advance(dt);
            Progress.playTimeSeconds += dt;
            _autosaveTimer -= dt;
            if (_autosaveTimer <= 0f)
            {
                _autosaveTimer = AutosaveIntervalSeconds;
                if (Player != null && Player.Vitals.IsAlive) SaveTo(SaveManager.AutoSlot, true);
            }
        }

        private void OnSlowTick(float dt)
        {
            if (!Ready || Player == null) return;
            WorldState.ProcessRespawns();
            Vector3 p = Player.transform.position;
            Biome b = World.GetBiome(p.x, p.z);
            if (b != CurrentBiome)
            {
                CurrentBiome = b;
                BiomeChanged?.Invoke(b);
            }
            string name = WorldGenerator.BiomeName(b);
            if (!Progress.discoveredBiomes.Contains(name))
            {
                Progress.discoveredBiomes.Add(name);
                GameEvents.Notify($"Discovered: {name}", GameEvents.MagicColor);
                AudioService.PlayUI("levelup", 0.35f);
            }
            if (Weather != null) Weather.ColdBiome = b == Biome.Snow || b == Biome.Mountain;
        }

        // ------------------------------------------------------------------ Save / Load
        public SaveData CaptureSave()
        {
            var d = new SaveData
            {
                worldSeed = Seed,
                seedText = SeedText,
                worldGenVersion = WorldGenVersion,
                originalVersion = OriginalSaveVersion,
                worldTime = WorldState.WorldTime,
                timeOfDay = DayNight.TimeOfDay,
                day = DayNight.Day,
                selectedHotbar = Player.Inventory.SelectedSlot,
                activeSpell = Player.Magic.ActiveSpellId ?? string.Empty,
                weather = Weather.ToSave(),
                progression = Progress
            };
            var st = Player.Vitals.Stats;
            d.player = new PlayerSave
            {
                position = Player.transform.position,
                yaw = Player.transform.eulerAngles.y,
                cameraPitch = CameraRig.Pitch,
                health = st.Health.Current,
                stamina = st.Stamina.Current,
                mana = st.Mana.Current,
                hunger = st.Hunger.Current,
                thirst = st.Thirst.Current,
                bodyTemperature = st.BodyTemperature,
                spawnPoint = SpawnPoint
            };
            d.inventory = Player.Inventory.Inventory.ToList();
            d.equipment = Player.Inventory.Equipment.ToSave();
            d.spells = Player.Magic.ToSave();
            d.buildings = Building.ToSave();
            d.depletedNodes = WorldState.ToSave();
            if (Progress != null && Experience != null) { Progress.xp = Experience.Xp; Progress.level = Experience.Level; }
            if (Progress != null && Currency != null) Progress.gold = Currency.Gold;
            if (Progress != null && Seasons != null) { Progress.season = Seasons.CurrentSeason; Progress.seasonDay = Seasons.DayInSeason; }
            if (Progress != null && Quests != null) Progress.quests = Quests.ToSave();
            if (Progress != null && Factions != null) Progress.factions = Factions.ToSave();
            return d;
        }

        public bool SaveTo(string slot, bool silent = false)
        {
            if (!Ready || Player == null) return false;
            if (!Player.Vitals.IsAlive)
            {
                if (!silent) GameEvents.Notify("Cannot save while defeated.", GameEvents.WarnColor);
                return false;
            }
            bool ok = SaveManager.Save(slot, CaptureSave());
            if (!silent || !ok) GameEvents.Notify(ok ? $"Game saved ({slot})" : "Save failed!", ok ? GameEvents.GoodColor : GameEvents.BadColor);
            return ok;
        }

        private void ApplySave(SaveData d)
        {
            SaveManager.Validate(d);
            Progress = d.progression ?? new ProgressionSave();
            DayNight.TimeOfDay = d.timeOfDay;
            DayNight.Day = d.day;
            DayNight.Apply();
            Weather.LoadFrom(d.weather);
            var inv = Player.Inventory;
            inv.Inventory.LoadFrom(d.inventory);
            inv.Equipment.LoadFrom(d.equipment);
            inv.SetSelectedSlotSilently(d.selectedHotbar);
            // Max mana depends on equipment, so apply it before restoring the current value.
            Player.Vitals.Stats.Mana.SetMax(Player.Vitals.Stats.Tuning.baseMaxMana + inv.Equipment.BonusMaxMana);
            var p = d.player;
            Player.Vitals.LoadStats(p.health, p.stamina, p.mana, p.hunger, p.thirst, p.bodyTemperature);
            Player.transform.rotation = Quaternion.Euler(0f, p.yaw, 0f);
            Player.Magic.LoadFrom(d.spells, d.activeSpell);
            Building.LoadFrom(d.buildings);
            var prog = d.progression;
            if (prog != null)
            {
                if (Experience != null) Experience.LoadFrom(prog.xp, prog.level);
                if (Currency != null) Currency.LoadFrom(prog.gold);
                if (Seasons != null) Seasons.LoadFrom(prog.season, prog.seasonDay);
                if (Quests != null) Quests.LoadFrom(prog.quests);
                if (Factions != null) Factions.LoadFrom(prog.factions);
            }
            Physics.SyncTransforms();
            // Re-ground after buildings exist (the player may have saved on a floor).
            Player.Controller.Teleport(GroundAt(p.position, World) + Vector3.up * 0.1f);
        }

        /// <summary>Destroys everything belonging to the session.</summary>
        public void Shutdown()
        {
            Ready = false;
            CraftingSystem.Crafted -= OnCrafted;
            GameEvents.PlayerDied -= OnPlayerDied;
            TickManager.SlowTick -= OnSlowTick;
            SpellExecutor.CameraShake = null;
            if (Streamer != null) Streamer.VisibleDistanceChanged -= OnVisibleDistanceChanged;
            SpellProjectile.ClearAll();
            WorldItem.ClearAll();
            BuildingPiece.ClearAll();
            EnvironmentQuery.HeatSources.Clear();
            PlayerRegistry.Clear();
            if (CameraRig != null)
            {
                CameraRig.Target = null;
                CameraRig.enabled = false;
            }
            Services.Unregister(World);
            Services.Unregister(WorldState);
            if (Streamer != null) Services.Unregister(Streamer);
            if (Instance == this) Instance = null;
            Destroy(gameObject);
        }
    }
}
