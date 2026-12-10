# OVION

Anime-fantasy open-world survival RPG, Unity 6 (6000.6.10f1), URP, C#.
V2 is being built on top of V1, one milestone at a time. Every V1 feature that worked still works.

## Status

| # | Milestone | State |
|---|-----------|-------|
| 1 | V1 migration and architecture upgrade | **Done**, covered by tests |
| 2 | Large procedural world | **Done**, covered by tests (see below for what is deferred) |
| 3 | Advanced player movement | Not started |
| 4 | Advanced combat | Not started |
| 5 | Expanded magic | Not started |
| 6 | NPCs and factions | Not started |
| 7 | Quests and dungeons | Not started |
| 8 | Advanced crafting and economy | Not started |
| 9 | Multiplayer (2–4 co-op) | Not started. V1 has command and transport seams only, no networking (`Scripts/Multiplayer/NetworkArchitecture.cs`) |
| 10 | Mounts and settlements | Not started |
| 11 | Graphics and audio | **Done** (see below), apart from hand-made art |
| 12 | Optimization, testing, packaging | Not started |

"Not started" means not started. A feature is listed as done only when it works in a build and has tests.

## What V1 contains

About 13,000 lines of C# in `Assets/OVION/Scripts`, organised by system:

- **World:** a deterministic, seed-based generator. It creates a bounded 512 × 512 m region with ocean, beach, grassland, forest, desert, snow, mountain, mystic grove and river biomes, plus chunk streaming, water and floating islands.
- **Player:** a third-person controller and camera, plus a procedural anime-style character rig.
- **Survival:** health, stamina, mana, hunger, thirst and body temperature.
- **Inventory:** equipment, world items and resource gathering.
- **Crafting:** 18 recipes, some of which need a crafting station.
- **Magic:** 11 data-driven spells, with projectiles and status effects.
- **Building:** walls, floors, doors and campfires.
- **Creatures:** enemies (slime, goblin, skeleton, wolf) and animals (deer, rabbit).
- **Environment:** a day/night cycle and weather.
- **UI:** menus, HUD and game windows.
- **Saves:** versioned JSON saves.

Content lives in ScriptableObjects (`Assets/OVION/ScriptableObjects`). Running `OVION ▸ Setup Project` regenerates any missing content.

## Milestone 1: what changed

**Version numbers.** `Scripts/Core/OvionVersion.cs` is now the single source for the game version (`2.0.0`) and the save format (`2`).

**World generator versions.**
- Each world stores the generator version it was created with (`SaveData.worldGenVersion`).
- A world keeps that generator for its whole life. If the height function changed under an existing save, its buildings would end up buried or floating.
- V1 terrain is frozen: golden-value tests (`WorldGenVersionTests`) fail if it changes by even one bit.
- Milestone 2 adds the large V2 world as generator version 2. New games will use it, and V1 worlds will keep V1 terrain.

**Save migration from V1 to V2.**
- V1 saves load with all of their data. They are marked as V1 in the load menu.
- Saves from before versioning existed (with no `version` field) are also detected as V1.
- Loading a V1 save never modifies its file.

**V1 saves are never silently overwritten.**
- Before the first save in a new format replaces a V1 file, the V1 file is copied to `Saves/Backups/<slot>/original-v1.json`.
- That copy is never replaced. If a different V1 file later lands in the same slot, it is kept as well.
- The same protection applies to saves written by a newer build and to unreadable files.

**Backup and recovery.**
- Every overwrite keeps a rotating, timestamped backup. The newest 5 per slot are kept.
- Loading falls back in order: main file, then `.bak`, then the rotating backups, newest first.
- `SaveManager.RestoreBackup` restores a backup. It first backs up the save it replaces.
- Delete keeps the slot recoverable from its backups.

**Load menu.**
- Saves written by a newer build are shown as such, with no Load button.
- Damaged saves are shown as damaged, also with no Load button.
- Before this change, both appeared as "Empty slot", which invited overwriting them.

**V1 fixes.**
- **Missing script on `OVION_Bootstrap`.** It had a broken script reference, so the player build started with an empty scene.
- **Lost stamina regeneration.** When the regen delay ended partway through a frame, the rest of that frame's regeneration was thrown away, so a long frame could regenerate nothing at all.

**Known V1 limitation (kept on purpose).**
- With some seeds, the V1 region is mostly ocean. Seed 1 is about 15% land.
- Fixing this inside V1 would move the terrain under existing saves, so the V1 generator stays as it is.
- The terrain test for this is marked ignored, with the reason. The V2 generator will address it.

Save location (Linux): `~/.config/unity3d/OVION Team/OVION/Saves/`

## Milestone 2: what changed

**World.** New worlds use generator version 2, a world of 16.4 × 16.4 km. Worlds that began in V1 keep the V1 generator. Measured over 8 test seeds:

| Feature | How it is generated | Measured |
|---------|---------------------|----------|
| Continents and oceans | Domain-warped low-frequency noise. Seas along the zero lines of a second noise split the land into separate continents. The world rim is always deep ocean. | 31–48% land; 2–8 continents of at least 2.6 km² each; ocean down to −63 m |
| Mountain ranges and valleys | Ridged noise inside a range mask, only well inland. Deep valleys are cut along the zero lines of another noise. | Peaks up to about 195 m, snow-capped above 120 m |
| Rivers and lakes | A wide, gentle river valley first, then the channel itself, carved below sea level so the sea plane fills it. Rivers appear only in lowlands. Lakes form in wet basins. | No cliffs outside mountains; slope under 2.75 m per 2 m |
| Volcanoes | Rare cones with craters on a jittered 3 km grid, deep inside continents. They are surrounded by the new Volcanic Lands biome. | |
| Climate | Latitude (north is colder) + regional noise + altitude lapse rate + volcanic heat. Biome borders are interleaved with jitter rather than drawn as hard lines, and grass colour shifts with temperature and moisture. | |
| Biomes | Ocean, Beach, Grassland, Forest, Desert, Snow, Mountain, Mystic Grove, River, plus the new **Swamp** and **Volcanic**. | All 11 appear |
| Spawn | A spiral search for flat, dry grassland or forest deep inside a continent. | Every seed starts on a real landmass. This fixes the V1 "mostly ocean" seeds. |

**New biomes in content.** Swamp has oak trees, berry bushes, fiber, slimes and skeletons. Volcanic has rocks, iron, crystals and skeletons. `OVION ▸ Setup Project` adds these biomes to existing content assets without removing anything.

**Streaming and LOD.**
- Full-detail chunks (1.6 m vertex spacing, colliders, resources, grass) stream around the player as before.
- Beyond them, a distant LOD ring draws 256 m tiles at 8 m vertex spacing, with no colliders or props, generated on worker threads:

  | Quality | Distant ring radius |
  |---------|---------------------|
  | Low | 1 km |
  | Medium | 1.5 km |
  | High | 2 km |

- Each built near chunk cuts an exact hole in its distant tile, so the two layers never overlap and there is never a gap while streaming.
- Near chunks hang a 6 m skirt to hide the small cracks against the coarser ring.
- Camera clip distance, fog density and a flat far-sea ring all follow the view distance.
- V1 worlds do not draw the far ring: their whole region fits in the near ring.

**Deferred to later milestones.** These are not part of Milestone 2 and are not implemented:

| Feature | Planned in |
|---------|------------|
| Underground caves | Milestone 7 (needs non-heightmap geometry) |
| Magical dimensions | A later milestone |
| Trees and props in the distant ring (impostors) | Milestone 11 |
| Seasons | Not yet scheduled (Milestone 2 adds latitude-based climate only) |

Points of interest are still the V1 ancient ruins; dungeons and temples come in Milestone 7.

## Graphics upgrade (part of Milestone 11)

The art direction follows the OVION concept board: saturated blue skies, white cumulus clouds, lush greens, a blue–violet dusk and night, and a bluish haze on distant ranges.

**Root-cause fixes**

| Problem | Cause | Fix |
|---------|-------|-----|
| Washed-out, pastel look | Vertex colours (terrain, trees, rocks) were used as linear values in a linear-colour-space project | Converted from sRGB in the shader |
| Grey veil over the ground | The anime rim light also hit the terrain, which is always seen at grazing angles | Rim light removed from terrain and toned down on props; characters keep it |
| Flat, over-bright lighting | Ambient light was added on top of fully lit surfaces | Ambient now lights the shade side; the lit side gets direct light plus a small fill |

**Shading (`OvionToonCore.hlsl`)**
- Soft cel terminator with a warm band along the light/shade border.
- Cool tinted shade side.
- Optional hard-edged stylised highlight (`_Gloss`; used on crystals).
- Screen-space ambient occlusion support, with a DepthNormals pass.
- World-space surface detail on terrain (`_Detail`): macro colour patches, mottling, fine grain and rock strata on steep slopes.

**Atmosphere (`OvionAtmosphere.hlsl`)**
- Shared aerial-perspective haze that thins with altitude and takes the sun's colour when you look into it.
- Distant ranges fade into the sky at the end of the view distance.

**Sky**
- Two drifting cloud layers that are lit by the sun, take sunset colours, and thicken with the weather.
- A wide sun glow, a large moon with surface detail, and a horizon haze matching the terrain fog.

**Water**
- Depth-tinted colour (turquoise shallows to deep blue) and moving shoreline foam.
- Distance-faded ripples, sky reflection with fresnel, and a sun glint.

**Post-processing**
- ACES tonemapping and HDR colour grading.
- Cool shadows and warm highlights, raised saturation and contrast.
- Soft bloom and vignette.
- Contrast-adaptive sharpening after post-processing (`OvionSharpen.shader`, a URP full-screen renderer feature added by `OVION ▸ Setup Project`). It is stronger on Low, where the 0.8 render scale softens the image.

**Graphics presets** (`Scripts/Core/GraphicsQuality.cs`, cycled in Settings):

| Preset | Shadows | MSAA | Render scale | Water depth effects | SSAO | Bloom | Sharpen | Far terrain | Grass |
|--------|---------|------|--------------|---------------------|------|-------|---------|-------------|-------|
| Low (Intel Iris Xe) | 45 m, 1 cascade, 1024 | – | 0.8 | – | – | – | strong | 1 km | off |
| Medium | 80 m, 2 cascades, 2048 | FXAA | 1 | ✓ | – | ✓ | ✓ | 1.5 km | 70% |
| High | 130 m, 4 cascades, 2048 | 2× | 1 | ✓ | ✓ | ✓ | ✓ | 2 km | 100% |
| Ultra | 200 m, 4 cascades, 4096 | 4× | 1 | ✓ | ✓ | ✓ | ✓ | 3 km | 100% |

Ultra used to add a distance blur (depth of field); it was removed because it made the far view look soft.

**Art style** (`ArtStyle` in `Scripts/Core/GraphicsQuality.cs`, "Art Style" row in Settings, saved with the settings):

| Style | Shading | Outlines | Colour grading |
|-------|---------|----------|----------------|
| Anime (default) | Cel shading from the concept art | Yes | Vivid: high saturation and contrast, stronger bloom |
| Realistic | URP physically based lighting (soft falloff, real specular), procedural ground relief and bare-soil patches, full-strength sun shadows | No | Natural: near-neutral saturation, lighter bloom and vignette |

Switching is instant: it toggles the global shader keyword `_OVION_REALISTIC`. Geometry is the same in both styles, so the realistic style still shows the procedural low-poly trees and characters.

**Player flags for screenshots**

| Flag | Effect |
|------|--------|
| `-ovion-quality 0..3` | Graphics preset for this run (not saved) |
| `-ovion-style 0..1` | Art style for this run: 0 Anime, 1 Realistic (not saved) |
| `-ovion-open <window>` | Opens `inventory`, `crafting`, `spells` or `settings` before the screenshot |
| `-ovion-time <hour>` | Time of day |
| `-ovion-pitch <deg>` | Camera pitch |
| `-ovion-yaw <deg>` | Camera yaw |

**UI restyle** (concept board style)
- Dark-navy translucent panels with a glowing blue border (`UIFactory.AddGlowFrame`: crisp edge line, outer glow, faint inner glow).
- Bright-blue primary buttons (`UIFactory.PrimaryButton`), window headers with an emblem, left-aligned title, fading rule and a plain close cross.
- Item icons are drawn at runtime (`UI/ItemIcons.cs`): sword, axe, pickaxe, potions, gems, berries, meat, logs, rocks, armour, campfire and building pieces, with ink outline and top-left lighting. An authored `ItemDefinition.icon` still takes precedence.
- Main menu: letter-spaced glowing logo, tagline, moonlit night sky behind a navy fade.
- HUD as on the concept: hero portrait, circular north-up minimap (`UI/MiniMap.cs`: biome colours, hill shading, water depth, compass letters, player arrow, Ancient Tower marker), and a main-quest tracker that guides the player to the Ancient Tower with a live distance.
- Spell icons are drawn per school (flame, snowflake, bolt, sun, wind, spikes, shield, portal, droplet, dark moon) in the HUD and the spellbook.

**Hero** (`Player/CharacterRig.cs`): anime proportions (smaller head, longer legs), black spiky hair, a dark-navy knee-length coat with silver trim and shoulder guards, glowing blue runes on the chest, coat and cloak hem, a long two-part cloak with a violet lining, and a sword across the back. It is still procedural geometry, not a modelled character.

**Nature and sky**
- Fuller tree crowns (dense core, two rings of clusters, sunlit tufts) and six-tier pines.
- Cherry-blossom trees: one oak variant in four (no change to resource placement or saves).
- About twice as much grass, and flower meadows (pink, yellow, white, violet) in noise-driven patches.
- Sky landmarks (`World/SkyLandmarks.cs`, visual only, no colliders): five large floating islands 330–660 m from spawn and 120–250 m up, with sakura-heavy trees and waterfalls, and the Ancient Tower: a 150 m glowing crystal spire with orbiting shards, rising from a white castle with blue roofs on the largest island.

**Second graphics pass**

| Change | Where | Presets |
|--------|-------|---------|
| **Light shafts (god rays).** A screen-space radial march toward the sun over the open sky (far-plane depth), so trees, hills and floating islands cut visible beams. Warm and strong with a low sun, gone at night and in thick weather. | `OvionSharpen.shader` (same full-screen pass as sharpening). The sun's screen position is computed per camera in `DayNightCycle`. | Medium 0.6, High 0.8, Ultra 1.0; off on Low (needs the depth texture) |
| **Cloud shadows.** Soft shadows of the sky's clouds drift over the land, following the weather's cloud coverage and the wind, projected along the sun. | `OvionCloudShadow` in `OvionToonCore.hlsl` | Medium 0.38, High/Ultra 0.45; off on Low |
| **Painterly ground.** Stronger macro/mid variation, directional brush-stroke streaks, warm yellow-green sunny patches and cool blue-green dim patches. | `OvionSurfaceDetail` | All |
| **Grass fix.** Blades used their own sideways normals, so half of them rendered as black spikes. They now take the ground normal (tilted up), with a darker root and a lit tip. Blades are thinner and there are more of them (5 per tuft, 1.55 m cells; about 1.5× the old vertex count). | `PropMeshFactory.BuildGrassMesh` | Medium+ |
| **Twilight glow.** After sunset the land took night ambient while the sky was still pink, so dusk scenes went almost black. Ambient now follows the sky's horizon and zenith colours through twilight. | `DayNightCycle.Apply` | All |

**Trees on the distant hills** (`FarTerrain`, `PropMeshFactory.FarTree`)
- The far ring now carries low-poly stand-ins (about 30 triangles each) for every oak, sakura, pine and mystic tree.
- They are placed by the same code as the near chunks' trees (`ChunkData.ComputeNodes`), so each one stands exactly where the real tree appears as you walk closer. Colours and sizes come from the same per-variant seed. A test checks the positions match.
- Each far tile combines its trees into one mesh, built on a worker thread. Triangles are grouped per near chunk, so built near chunks drop their stand-ins, the same way the terrain cuts its holes.
- GPU instancing is not used: the build strips unused instancing shader variants (`m_InstancingStripping: 0`).
- Known limit: a tree you chop down shows as standing in the far ring once you are more than about 200 m away, until it regrows.

| Preset | Far trees out to |
|--------|------------------|
| Low | off |
| Medium | 700 m |
| High | 1.1 km |
| Ultra | 1.6 km |

The light shaft pass asks URP for the depth texture only on presets that use shafts (`GraphicsQuality.ApplyPipeline` sets the feature's `requirements`), so Low pays nothing extra.

**Blender nature models** (`ArtSource/Nature/build_nature.py`)

Every resource node is modelled in Blender, 4 variants each, in a natural, realistic palette (olive greens, grey-brown bark) instead of the anime WorldLook colours: oak (variant 3 is the cherry-blossom tree), pine, rock, berry bush, mystic tree (silver-barked, drooping blue-grey foliage), fiber plant (sedge clump with straw-coloured tips and seed heads), saguaro cactus, iron vein (rock with rusty ore), stone pile and quartz crystal cluster. Trees grow by recursive branching, with leaf clumps on the branch tips, so branches show through gaps in the crown.

| Model | Shape | Triangles (avg) |
|-------|-------|-----------------|
| Oak / sakura | Curved tapered trunk with root flare and branches; a crown of evenly spread puffs merged by a voxel remesh into one mass with clear lobes | ~2,300 |
| Pine | Tapered trunk; six drooping star-shaped tiers with jagged tips and a darker underside | ~1,700 |
| Rock | Merged blobs decimated into flat facets; two variants carry moss on the upward faces | ~330 |
| Berry bush | Puffy mass with round berries placed on its surface | ~3,000 |

- Colours come from `WorldLook.asset`. Ambient occlusion is baked into the vertex colours (crevices between crown puffs, under pine tiers, near the ground), so the existing toon materials and wind sway work unchanged.
- Rebuild: `blender -b --factory-startup -P ArtSource/Nature/build_nature.py` (add `-- --preview DIR` for Cycles preview renders). Output: `Assets/OVION/Models/Nature/*.fbx` and `ArtSource/Nature/Nature.blend`.
- `OVION ▸ Art ▸ Use Blender Nature Models` puts them in the node definitions (`customMeshes`); `Use Generated Nature Models` switches back. Trees keep the generated low-poly stand-in in the distant ring (`ResourceNodeDefinition.generatedFarStandIn`).
- `WorldLook.asset` was moved to the same natural palette: meadow and forest greens, sand, desert, mountain and grass-tip colours are less saturated, and its tree colours match the Blender models so the distant-ring stand-ins blend in.
- Floating-island sky landmarks still use the generated trees. Triangle counts above are from the first pass: oak ~3,100, pine ~2,400, rock ~700, bush ~2,600, mystic ~3,200, the small props 450–900.

**Not done yet**
- **Hand-made 3D art.** The hero (Bahrom) and all resource nodes are modelled in Blender. Creatures, buildings and the sky-island trees are still procedural low-poly meshes.
- **Authored audio.** Every sound and both music pieces are synthesised. Dropping an AudioClip with the same name into `Resources/OVION/Audio` replaces any of them.

## Audio (part of Milestone 11)

Everything is synthesised at startup, so the project ships without audio files.

**Music** (`Core/ProceduralMusic.cs`, played by `Core/AmbientAudio.cs`)
- **Day:** D major, 76 BPM.
- **Night:** A minor, 58 BPM, sparser.
- Both use warm pads, a soft bass and a music-box melody on a pentatonic scale, with a feedback echo.
- Each piece is a whole number of bars with its echo tail wrapped to the start, so it loops without a seam.
- Rendered on worker threads, so loading never waits for it.
- The two pieces crossfade with the daylight. Music dips in heavy rain.
- New **Music Volume** slider in Settings (`GameSettings.musicVolume`, default 60%).

**Ambience** (`AmbientAudio`)

| Sound | When |
|-------|------|
| Birdsong | By day. Loudest in forests, quiet in deserts and snow, silenced by rain |
| Crickets | At night, in grass, forest and swamp |
| Sea waves | When the sea is within about 40 m (the terrain around the listener is sampled twice a second) |
| River rush | Near rivers |
| Rain and wind | As before (`WeatherSystem`) |

**Richer effects:** chopping wood, pickups (rising chime), crafting, healing, weapon swing and level-up (bell arpeggio).

## Tests

Tests are in `Assets/OVION/Tests` (Window ▸ General ▸ Test Runner).

| Suite | Result |
|-------|--------|
| EditMode | 131 passed, 1 skipped (the V1 terrain limitation above) |
| PlayMode | 11 passed |

## Building

**From the Editor:**
- `OVION ▸ Build ▸ Linux (x64)` writes `Builds/Linux/OVION.x86_64`.
- `OVION ▸ Build ▸ Windows (x64)` writes `Builds/Windows/OVION.exe`. This needs the **Windows Build Support (Mono)** module, which you can add in Unity Hub (Installs ▸ 6000.6.10f1 ▸ Add modules). It is not installed on the current development machine, so Windows builds have not been produced yet.

**From the command line** (with the Editor closed):

```
Unity -batchmode -quit -projectPath . -executeMethod Ovion.Editor.BuildScript.BuildLinux
Unity -batchmode -quit -projectPath . -executeMethod Ovion.Editor.BuildScript.BuildWindows
```

**Command-line flags for the player:**

| Flag | Effect |
|------|--------|
| `-ovion-autostart <seed>` | Starts a new game with this seed |
| `-ovion-continue` | Loads the most recent save |
| `-ovion-screenshot <file.png>` | Saves a screenshot |
| `-ovion-quit-after <seconds>` | Quits after this many seconds |
# Ovion
