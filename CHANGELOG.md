# OVION Development Changelog

All notable changes to the OVION project are recorded in this file.

## [2.3.6-natural-human-polish] — 2026-12-26 — Natural Human Proportions, Cloth Finish & Relaxed Idle Motion

### Improved
- **Natural Woven Textiles & Matte Fabric Shading ([OvionHeroToonOutline.shader](Assets/OVION/Resources/OVION/Shaders/OvionHeroToonOutline.shader#L196-L210), [CharacterModelImporter.cs](Assets/OVION/Editor/CharacterModelImporter.cs#L242-L249))**:
  - Replaced plastic specular highlights on woven fabrics (`_Gloss <= 0.44`) with a soft grazing velvet bounce (`pow(1 - ndv, 2.4)`), restricting crisp specular to metals, hair, and oiled leather.
  - Tuned softer, skin-harmonized outlines (`0.0016` warm brown `(0.30, 0.18, 0.17)` on `M_Skin`, `0.0024` on hair, `0.0034` on cloth/armor), warmer neutral cel shade tints, and gentle rim (`alpha = 0.34`).
- **Organic Bahrom Silhouette, Gravity Hair & Earthy Palette ([build_bahrom.py](ArtSource/Bahrom/build_bahrom.py))**:
  - Grounded colors into natural dyed indigo wool (`M_JacketNavy` `(0.17, 0.26, 0.46)`), weathered burgundy scarf wool (`M_Scarf` `(0.52, 0.18, 0.21)`), warm antique brass (`M_Gold` `(0.84, 0.68, 0.38)`), natural linen cream (`M_WhiteCloth`), warm charcoal-espresso lashes (`M_FaceLine`), and subtly shaded `Face_Base.png` (`eye_ao`, `nose_warm`, `lip_ao`, `jaw_ao`) (`45,047` total triangles).
  - Adjusted hair side-locks and back layers (`out_lift = 0.07..0.09`) so locks drape downward by gravity along the cheekbones instead of flaring stiffly outward; softened neck thickness (`NECK0 0.048`, `NECK1 0.045`), removed rigid center trim wire from the chest scarf drape, and tucked trouser calves (`KNEE 0.048`, `CALF 0.047`) cleanly inside leather boots while adding fuller upper thighs (`HIP 0.084`, `THIGH 0.075`).
- **Relaxed Contrapposto Idle & Biomechanical Stride ([animate_bahrom.py](ArtSource/Bahrom/animate_bahrom.py))**:
  - Extended `Idle` to `90` frames (`3.0 s` breathing cycle) with relaxed shoulders (`drop = 41°`), bent relaxed wrists/elbows, subtle contrapposto weight shift (`LeftUpperLeg -6°`, `LeftLowerLeg 9°`), out-of-phase upper-chest breathing, and gentle breeze cloak motion; added hip roll & elbow lag in `stride_pose`.
- **Natural Villager Proportions & Portrait Sync ([build_npcs_weapons.py](ArtSource/Props/build_npcs_weapons.py), [ItemIcons.cs](Assets/OVION/Scripts/UI/ItemIcons.cs))**:
  - Softened `Villager` colors, trapezius neck transition, downward cheek/neck hair drape, and tunic top collar seam (`Villager.fbx`, `306,636` bytes).
  - Synced `ItemIcons.Portrait()` (`portrait_v5`) to the natural indigo/burgundy/antique-brass palette.

### Verification
- `animate_bahrom.py` exported all `21` clips (`Idle: 90` frames), `ReimportHeroBatch` & `AnimationControllerBuilder.RunBatch` completed with zero shader/compile errors.
- `OVION.Tests.EditMode`: `141` passed, `0` failed, `1` pre-existing `[Ignore]` (`TerrainTests.RegionContainsLand_WaterAndSeveralBiomes`), `BlenderAssetsTests` `5/5` passed.
- `OVION.Tests.PlayMode`: `19/19` passed (`0` failed, `0` skipped).
- Standalone `Builds/Linux/OVION.x86_64` (`126 MB`) verified on `Mesa Intel(R) Iris(R) Xe Graphics (TGL GT2)` across `1.85 m` close-up (`59 FPS`), front (`60 FPS`), and back (`60 FPS`) captures.

## [2.3.5-hero-and-villager-upgrade] — 2026-12-26 — Hero Anime Proportions, Contrast Palette & Villager Overhaul

### Improved
- **Hero Proportions, Scarf & Vibrant Palette ([build_bahrom.py](ArtSource/Bahrom/build_bahrom.py))**:
  - Tuned Bahrom to heroic ~7.1-head anime proportions (`HEAD_R = (0.091, 0.098, 0.112)` at `HEAD_C.z = 1.635`, `EYE_W = 0.039`, `45,031` triangles across 16 sub-meshes) with refined 5-point anime jawline and fuller layered crown/temple bangs (`root_scale = 0.96`, zero temple gap or highlight lock notching).
  - Replaced dark-on-dark colors with a crisp JRPG adventurer-knight palette that stays vibrant in OVION outdoor lighting: royal cobalt coat (`M_JacketNavy`), bright burnished steel armor (`M_DarkMetal`), cognac leather riding boots (`M_Boots`), slate trousers (`M_TrousersBlack`), crimson-lined royal cape (`Cloak_Base.png` + `M_CloakLining`), and a new crimson-and-gold adventurer neck scarf (`M_Scarf`) seamlessly flowing from the collar cowl down the left chest.
- **Anime Cel Bounce Lighting ([OvionHeroToonOutline.shader](Assets/OVION/Resources/OVION/Shaders/OvionHeroToonOutline.shader), [CharacterModelImporter.cs](Assets/OVION/Editor/CharacterModelImporter.cs))**:
  - Raised minimum cel shadow bounce floor (`max(ambient * 1.65 + mainLight.color * 0.20, half3(0.38, 0.40, 0.50))`) and updated `_ShadeColor` (`(0.94, 0.77, 0.76)` skin, `(0.76, 0.78, 0.92)` cloth/metal) + `_RimColor` `(0.88, 0.95, 1.0, 0.52)` so dark fabrics and armor hold bright anime shading instead of crushing to charcoal.
- **Villager Human NPC Mesh Overhaul ([build_npcs_weapons.py](ArtSource/Props/build_npcs_weapons.py))**:
  - Replaced primitive stacked cones and spheres with lofted anime body/tunic silhouettes, sculpted cheek/jaw/nose head (`anime_head`), 5 layered front bangs + side/back hair blades, flush almond sclera/iris/eyelash eyes, rolled shawl collar, cuffed sleeves with rounded thumb hands, and grounded boots while preserving all 7 material slots and 12 armature bones (`Villager.fbx`, `306 KB`).
- **Portrait, Close-Up Camera & Tests ([ItemIcons.cs](Assets/OVION/Scripts/UI/ItemIcons.cs), [ThirdPersonCamera.cs](Assets/OVION/Scripts/Player/ThirdPersonCamera.cs), [GameBootstrap.cs](Assets/OVION/Scripts/Core/GameBootstrap.cs), [BlenderAssetsTests.cs](Assets/OVION/Tests/EditMode/BlenderAssetsTests.cs))**:
  - Updated `ItemIcons.Portrait()` (`portrait_v4`) with the crimson-gold scarf cowl, cobalt coat, and blush/eye highlights.
  - Added `ThirdPersonCamera.SetDistance` and `-ovion-dist` CLI screenshot option for live runtime close-up inspection.
  - Extended `HeroModel_UsesCelOutlineShader` to assert `M_Scarf` material presence alongside `M_Gold`.

### Verification
- Built & exported `Villager.fbx` (`306,076` bytes), `Bahrom.fbx` (`45,031` tris), and `21` animation clips (`Bahrom_Anims.fbx`), reimported in Unity (`CharacterModelImporter.ReimportHeroBatch`, `AnimationControllerBuilder.RunBatch`).
- `OVION.Tests.EditMode`: `141` passed, `0` failed, `1` pre-existing `[Ignore]` (`TerrainTests.RegionContainsLand_WaterAndSeveralBiomes`), `BlenderAssetsTests` `5/5` passed.
- `OVION.Tests.PlayMode`: `19/19` passed (`0` failed, `0` skipped).
- Standalone Linux build (`Builds/Linux/OVION.x86_64`, `126 MB`) verified on `Mesa Intel(R) Iris(R) Xe Graphics (TGL GT2)` across `1.85m` close-up (`59 FPS`), front (`60 FPS`), and back/village (`60 FPS`) captures with zero shader or runtime errors.

## [2.3.4-hero-art-polish] — 2026-12-26 — Bahrom Visual & Shader Polish

### Improved
- **Anime Skin & Hair Cel Shading ([OvionHeroToonOutline.shader](Assets/OVION/Resources/OVION/Shaders/OvionHeroToonOutline.shader), [CharacterModelImporter.cs](Assets/OVION/Editor/CharacterModelImporter.cs))**:
  - Added `_ShadowReceive` (`Cast Shadow Strength`) and `_HairSpec` (`Anime Hair Halo`) properties to `Ovion/HeroToonOutline` for softer skin terminator transitions (`lerp(-0.18, -0.04, _ShadowReceive)` .. `lerp(0.16, 0.08, _ShadowReceive)`) and a silky curved anime hair highlight band across crown locks.
  - Tuned `CharacterModelImporter` material mapping for `M_Skin` (warm rose shade `(0.90, 0.72, 0.72)`, slim `0.0030` outline, `_ShadowReceive = 0.22`) vs `M_Hair` (`_HairSpec = 0.72`, `_ShadowReceive = 0.50`) and `M_HairHighlight` (`_HairSpec = 0.85`), while keeping `0` outline on `M_Eye`, `M_FaceLine`, `M_Lips`, `M_Glow`, and `M_Crystal`.
- **Bahrom Costume Hierarchy, Face & Silhouette ([build_bahrom.py](ArtSource/Bahrom/build_bahrom.py))**:
  - Generated painted `Face_Base.png` blush/nose/jaw shading mapped via front planar projection on `Bahrom_Head`, added delicate upper-eyelid fold creases, removed dark nose-bridge artifacts, and cleaned the swept sapphire accent streak in `Bahrom_Hair` (`44,843` total triangles across all 16 meshes).
  - Introduced `M_Gold` champagne-gold trim paired with royal navy coat/scarf, ivory inner V-placket (`M_WhiteCloth`), asymmetric 3-tier darkmetal/silver left knight pauldron vs agile right brown-leather guard, knee/shin greaves with chestnut leather boot straps and snug cuffs, flush forearm bracers, and a fitted leather-and-gold back sword scabbard outside the gold-trimmed rune cloak.
- **HUD Portrait & Asset Validation ([ItemIcons.cs](Assets/OVION/Scripts/UI/ItemIcons.cs), [BlenderAssetsTests.cs](Assets/OVION/Tests/EditMode/BlenderAssetsTests.cs))**:
  - Updated `ItemIcons.Portrait()` (`portrait_v3`) with gold collar accents, chest scarf drape stripe, soft cheek blush, double-eyelid fold, and matching indigo/sapphire hair highlights.
  - Extended `HeroModel_UsesCelOutlineShader` to assert `M_Gold` presence, softened skin `_ShadowReceive`, and enabled hair `_HairSpec`.

### Verification
- Exported `21` clips to `Bahrom_Anims.fbx` via `animate_bahrom.py`, reimported `Bahrom.fbx` (`CharacterModelImporter.ReimportHeroBatch`), and rebuilt `BahromController.controller` (`AnimationControllerBuilder.RunBatch`) with zero shader or import errors.
- `OVION.Tests.EditMode`: `141` passed, `0` failed, `1` pre-existing `[Ignore]` (`RegionContainsLand_WaterAndSeveralBiomes`), including `5/5` in `BlenderAssetsTests`.
- `OVION.Tests.PlayMode`: `19/19` passed (`0` failed, `0` skipped).
- Built standalone `Builds/Linux/OVION.x86_64` and verified front (`-ovion-yaw 205`) and back (`-ovion-yaw 25`) runtime captures on `Mesa Intel(R) Iris(R) Xe Graphics (TGL GT2)` (`37–50 FPS` visible on HUD).

## [2.3.3-hero-redesign] — 2026-12-26 — Bahrom 3D Character Redesign & Animation Retargeting

### Fixed & Improved
- **Bahrom 3D Proportions, Face & Hair Sculpt ([build_bahrom.py](ArtSource/Bahrom/build_bahrom.py))**:
  - Replaced `185` bevel-tube hair curves (`31,200` tris) with intentional sculpted `hair_ribbon` anime hair blades (`3,980` tris): parted asymmetrical bangs framing the eyes unobstructed, temple side-locks, layered back locks, single crown sweep (`ahoge`), and muted midnight-sapphire sheen streaks (`M_HairHighlight`), reducing total hero mesh budget from `72,831` tris to **`43,339` tris**.
  - Added sculpted 3D anime nose bridge/tip (`build_head`) and replaced the horizontal nose bar with a delicate diagonal tip shadow tick (`build_face`), tuned cheekbones/jawline, and adjusted head-neck proportions (`HEAD_C.z = 1.638`).
  - Redesigned torso silhouette with heroic shoulder-to-waist V-taper (`SH.x = 0.188`), open-front navy coat collar with silver piping, form-fitted dark steel chest cuirass cast onto a sleeveless torso BVH (`torso_only.bvh`, eliminating under-arm geometry wings), open-front split adventurer trench coat (`CoatTails`) without a rigid front plank, and non-clipping leather hip tassets.
  - Fixed `Gloves` (`build_hands`) dorsal knuckle armor alignment along `-PALM_IN`, fixed `Boots` heel/arch ground contact (`z = 0.0`) with fused outsole + sculpted angular knee plates + flush toe cap, and refined `Cloak_Base` / `Cloak_Emission` textures into a sleek swallowtail cloak with a clean celestial compass emblem and hem diamond trim.
- **Animations & Held Items (`animate_bahrom.py`, [CharacterRig.cs](Assets/OVION/Scripts/Player/CharacterRig.cs))**:
  - Re-exported all `21` clips to `Bahrom_Anims.fbx` against the updated `Bahrom.blend` armature and rebuilt `BahromController.controller`.
  - Updated `CharacterRig.SetHeldItem` so non-weapon/non-tool consumables and resources (e.g., `Sunberries`) no longer attach an oversized sphere onto Bahrom's right fist.

### Verified (2026-12-26)
- **Blender Previews**: Visually inspected `front.png`, `face.png`, `side.png`, `threequarter.png`, and `back.png` in `/tmp/bahrom_v5`.
- **Unity Reimport & Animator Build** (`CharacterModelImporter.ReimportHeroBatch`, `AnimationControllerBuilder.RunBatch`): Exited `0`.
- **EditMode Tests** (`OVION.Tests.EditMode`): `142` total, `141` passed, `0` failed, `1` skipped (`RegionContainsLand_WaterAndSeveralBiomes`), `19.36s`.
- **PlayMode Tests** (`OVION.Tests.PlayMode`): `19` total, `19` passed, `0` failed, `0` skipped, `12.88s`.
- **Linux Standalone Build** (`BuildScript.BuildLinux`): `[OVION] Build succeeded: Builds/Linux/OVION.x86_64 (126 MB)`.
- **Intel Iris Xe Standalone Verification**: Captured and inspected `/tmp/ovion_bahrom_v2_front.png` (`51 FPS`, `1.2M`) and `/tmp/ovion_bahrom_v2_back.png` (`60 FPS`, `1.2M`) on `Mesa Intel(R) Iris(R) Xe Graphics (TGL GT2)` with clean exit `0`.

## [2.3.2-ui-models-polish] — 2026-12-26 — Anime Cel Hero Shader, World Models & UI/UX Overhaul

### Added & Improved
- **Hero Textured Cel-Outline Shader (`OvionHeroToonOutline.shader`, `CharacterModelImporter.cs`, `ProjectSetup.cs`)**:
  - Created `Assets/OVION/Resources/OVION/Shaders/OvionHeroToonOutline.shader` (`Shader "Ovion/HeroToonOutline"`), combining `_BaseMap`, `_BumpMap` normal detail, `_EmissionMap` (glowing cloak runes, sapphire eyes, belt crystals), two-band anime cel shading with warm subsurface terminator, sky-tinted rim lighting, crisp metallic specular highlights, atmospheric fog integration, and camera-distance-scaled inverted-hull outlines.
  - Updated `CharacterModelImporter.OnPostprocessMaterial` to bind `Bahrom.fbx` materials to `Ovion/HeroToonOutline` (preserving `Universal Render Pipeline/Lit` fallback) with `0` outline on facial details (`M_Eye`, `M_FaceLine`, `M_Lips`, `M_Glow`, `M_Crystal`), refined `0.0045` hair outlines, and `0.0068` outfit outlines, and registered `"Ovion/HeroToonOutline"` in `ProjectSetup.AddAlwaysIncludedShaders`.
- **Village Architecture & World Prop Models (`NPCManager.cs`, `BuildingPiece.cs`, `PropMeshFactory.cs`)**:
  - Fixed starter cottage floating walls and incomplete perimeters in `NPCManager.BuildSimpleHouse`: grounded `8` perimeter wall/door panels at local `y = 0`, sampled terrain slope in `SpawnSettlementBuildings`, added stone foundation plinth + front step (`AddFoundationPlinth`), and placed paired `2x2` gable roof panels at `y = 2.5m`.
  - Upgraded `BuildingPiece.GetMesh`: pitched shingled gable roofs with ridge caps and eaves overhang (`BuildingShape.Roof`), framed wall posts/sills/headers (`BuildPlanks`), and doorway pilasters (`BuildingShape.Door`).
  - Upgraded procedural flora/world meshes in `PropMeshFactory.cs`: flared root buttresses and multi-segment curved trunks (`BuildOak`), 7-tier continuous-trunk pines (`BuildPine`), woody stems and compact smooth `sub=1` clustered berries on leaf shoulders (`BuildBush`), angular mineral ore prisms (`BuildRock`), stone-socketed prism clusters (`BuildCrystal`), and stepped stone ruins with architrave lintels and fallen drums (`Ruins`).
- **UI/UX Overhaul (`UIFactory.cs`, `HUD.cs`, `MiniMap.cs`, `ItemIcons.cs`, `GameWindows.cs`, `MenuScreens.cs`, `UIManager.cs`)**:
  - Refined `UIFactory` obsidian-slate glass palette, tightened `GlowMargin` (`14` -> `10`), added `UIFactory.Pill(...)` backdrop helper and `UIFactory.TierColor(ItemDefinition)` slot rim coding, plus gold selected highlight in `ItemSlotView`.
  - Reworked `ItemIcons.Portrait()` to match upgraded Bahrom (parted obsidian + sapphire-highlighted hair, sharp jawline, detailed irises, silver collar crystal), and added a `HeroLevel` badge (`Lv N`) in `HUD`.
  - Added an outer compass bezel on `MiniMap` with `N`/`E`/`S`/`W` medallions seated outside the terrain disk (eliminating rim letter clipping) and clean spacing above `QuestTracker`.
  - Replaced bare floating notifications in `NotificationFeed` with pooled dark translucent toast pills with colored left accent bars, added pill backdrops on `_prompt`, `_hotbarName`, `_fps`, and bottom-left key hints, and refined the dark-halo dynamic crosshair.
  - Highlighted active category tabs (`Gold` rim + bold label) and selected recipe rows in `CraftingScreen`, added bag usage/mitigation stats and tier rim coding in `InventoryScreen`, added school-glow medallions in `SpellScreen`, updated `WindowFrame` headers, wrapped `MainMenuScreen` keybinds in a readable footer pill, and promoted `PauseScreen`'s `Resume` CTA to `PrimaryButton`.

### Verified (2026-12-26)
- **Hero Shader Reimport & Setup** (`CharacterModelImporter.ReimportHeroBatch` & `ProjectSetup.RunBatch`): Exited `0`, zero shader errors.
- **EditMode Tests** (`OVION.Tests.EditMode`): `142` total, `141` passed, `0` failed, `1` skipped (`RegionContainsLand_WaterAndSeveralBiomes`), `19.78s` (added `HeroModel_UsesCelOutlineShader` and `PropAndBuildingMeshes_BuildWithPolishedDetail`).
- **PlayMode Tests** (`OVION.Tests.PlayMode`): `19` total, `19` passed, `0` failed, `0` skipped, `12.83s` (added `HUD_And_MiniMap_BuildModernizedLayout`).
- **Linux Standalone Build** (`BuildScript.BuildLinux`): `[OVION] Build succeeded: Builds/Linux/OVION.x86_64 (128 MB)`.
- **Intel Iris Xe Standalone Verification**: Captured and inspected `/tmp/ovion_hud_final.png`, `/tmp/ovion_inventory_ui.png`, and `/tmp/ovion_mainmenu_ui.png` on `Mesa Intel(R) Iris(R) Xe Graphics (TGL GT2)`.

## [2.3.1-player-upgrade] — 2026-12-26 — Player (Bahrom) 3D Polish, Bind-Pose Fix & Combat Feel

### Fixed & Improved
- **Bahrom 3D Model & Textures (`ArtSource/Bahrom/build_bahrom.py`, `Bahrom.fbx`, `Bahrom_materials.json`)**:
  - Regenerated all 12 `Textures/*.png` (`Eye_Base`, `Cloak_Base`, `Cloak_Emission`, cloth/leather/metal PBR maps) directly into `Assets/OVION/Resources/OVION/Characters/Bahrom/Textures/`, fixing missing-texture links in `Bahrom.blend`.
  - Replaced protruding flat boot soles with contoured curved soles, heel pads, silver shin/knee guards, and hugged toe armor caps (`build_boots`).
  - Refined face, jawline, and parted anime hair bangs (`185` strands with cobalt-sapphire highlight streaks `M_HairHighlight`) so detailed sapphire anime eyes (`M_Eye` balanced glow) are clearly visible.
  - Tailored the mantle collar lower and closer around the neck (`build_cloak`) and lifted cloth/armor albedo contrast (`M_JacketNavy`, `M_TrousersBlack`, `M_Skin`, `M_DarkMetal`) for clean readability in grass and shade.
- **Unity Humanoid Retargeting & Animator Fix (`ArtSource/Bahrom/animate_bahrom.py`, `CharacterRig.Model.cs`)**:
  - Cleared stale duplicate/nested `bpy.data.actions` (`87` -> exact `21` actions) and reset the temporary export armature to neutral A-pose (`animation_data.action = None`, `reset_pose`) before exporting `Bahrom_Anims.fbx` (`5,341,692` bytes, `rest_LeftHand_x = -0.535`, `idle_LeftHand_x = -0.2049`), eliminating the frozen A-pose bug in Unity.
  - Set `animator.cullingMode = AnimatorCullingMode.AlwaysAnimate` and forced initial `animator.Update(0f)` inside `CharacterRig.Model.cs` so hero bone sockets and poses always stay active.
  - Polished `Idle`, `Run`, and `Sprint` clip arcs in `animate_bahrom.py`.
- **Player Combat & Movement Feel (`ComboAttack.cs`, `PlayerController.cs`)**:
  - Added weapon swing slash VFX bursts (`VfxSystem.Burst`, cyan for magic/crystal weapons and warm gold-white for steel, larger burst on finisher combo step 3) plus camera hit shake (`CameraRig?.Shake(...)`).
  - Added landing dust burst (`fall > 1.8f`) and heavy landing camera bump (`fall > 4f`) in `PlayerController.CompleteLanding()`.
- **Automated Verification (`BlenderAssetsTests.cs`, `PlayerPlayModeTests.cs`)**:
  - Asserted `Idle` clip curve count (`> 20`) and verified in PlayMode (`|LeftHand.x - Chest.x| < 0.38f`) that Bahrom's arms naturally lower from A-pose to his sides.

### Verified (2026-12-26)
- **Blender Previews**: Inspected rebuilt `front.png`, `face.png`, `threequarter.png`, `back.png` and EEVEE animated pose renders (`bahrom_idle.png`, `bahrom_run.png`, `bahrom_attack1.png`, `bahrom_block.png`).
- **Animator Controller Build** (`Ovion.Editor.AnimationControllerBuilder.RunBatch`): Exited `0`.
- **EditMode Tests** (`OVION.Tests.EditMode`): `140` total, `139` passed, `0` failed, `1` skipped (`RegionContainsLand_WaterAndSeveralBiomes`), `19.35s`.
- **PlayMode Tests** (`OVION.Tests.PlayMode`): `18` total, `18` passed, `0` failed, `0` skipped, `12.36s`.
- **Linux Standalone Build** (`BuildScript.BuildLinux`): `[OVION] Build succeeded: Builds/Linux/OVION.x86_64 (128 MB)`.
- **Standalone Runtime Smoke Test** (`OVION.x86_64 -ovion-autostart 42 -ovion-quality 0 -ovion-screenshot /tmp/ovion_player_smoke.png -ovion-quit-after 8`): `exit 0` on `Mesa Intel(R) Iris(R) Xe Graphics (TGL GT2)`, `0` runtime exceptions, `60 FPS`, verified animated relaxed Idle stance in `/tmp/ovion_player_smoke.png` (`857K`).

## [2.3.0-blender-polish] — 2026-12-26 — Blender Models, Mount Rig, Sheathing & Combat Parity

### Added & Improved
- **Hero Animation Parity (`ArtSource/Bahrom/animate_bahrom.py`, `Bahrom_Anims.fbx`)**:
  - Expanded `Bahrom_Anims.fbx` (`5,341,644` bytes) from 18 to **21 actions**, adding `Gather` (18f overhead tool chop/harvest strike), `Block` (30f shield/parry guard loop), and `Combat_Move` (24f combat-ready advance loop), plus marked `Block` and `Combat_Move` as looping in `CharacterModelImporter.cs`.
  - Wired `Combat_Move`, `Gather`, `Block` (`Blocking` bool synced from `PlayerController.IsBlocking`), and automatic back-sword (`Bahrom_Sword`) hiding while equipping melee swords (`CharacterRig.SetHeldItem`), preventing locomotion states from overriding `Block`.
- **Creature & Boss Sculpt Upgrades + Rigged `Mount_Horse` (`ArtSource/Creatures/build_creatures.py`)**:
  - Upgraded `Wolf` & `Deer` (`1214` polys) with muscular shoulders/thighs, digitigrade hind knees/hocks, sculpted toes/cloven hooves, wolf cheek tufts & fangs, and ivory-tipped forked deer antlers.
  - Upgraded `Goblin` (`1052` polys) with loincloth panels, shoulder strap, hip pouch, knee/elbow wraps, brow ridge, and banded iron-spiked mace.
  - Upgraded `Skeleton` (`856` polys) with arched curved ribs meeting a sternum plate, jagged pauldrons, necromancer collar & frayed cloak hem, kneecaps, and a curved tapered scimitar.
  - Upgraded `AncientDragon` (`1651` polys) with two-segment armored thighs/shins + 3 horn talons per foot, chest magma core plates, cheek horns, ember nostrils, wing wrist claws + extra finger strut, dorsal tail spikes + ember halberd tip.
  - Created and rigged **`Mount_Horse.fbx`** (`Assets/OVION/Resources/OVION/Mounts/Mount_Horse.fbx`, `414,124` bytes, `1353` polys) with saddle, royal saddlecloth, stirrups, gold bridle/reins, continuous mane, and 4 actions (`Idle`, `Walk`, `Run`, `Jump`).
- **Villager NPC Polish & 3D Projectile Arrows (`ArtSource/Props/build_npcs_weapons.py`)**:
  - Upgraded `Villager.fbx` (`883,356` bytes) with layered bangs/earlocks/bun hair, apron & belt pouch skirt, collars, eyebrows, and `EyeWhite` / `EyeIris` materials mapped cleanly in `NPC.cs`.
  - Created **`Weapon_Arrow.fbx`** (`Assets/OVION/Resources/OVION/Weapons/Weapon_Arrow.fbx`, `17,068` bytes, `92` polys) oriented along `+Z` forward in Unity.
- **Unity Mounts, Arrows & Tests**:
  - Extended `GeneratedArtImporter.cs` for `Assets/OVION/Resources/OVION/Mounts/` and `AnimationControllerBuilder.cs` to generate `Mount_HorseController.controller` alongside `BahromController` updates.
  - Updated `MountSystem.cs` to instantiate rigged `Mount_Horse` and `Wolf` mounts (scaling wolf mounts cleanly, adjusting saddle seat height, driving `Speed` / `Grounded` / `Jump`), with capsule fallback.
  - Updated `ArrowProjectile.cs` (`CreateArrowObject`) and `SpecialArrow.cs` to render `Weapon_Arrow` meshes with `MaterialLibrary.PropsStatic` or elemental tints.
  - Extended `BlenderAssetsTests.cs` (`21` hero clips, `8` weapons including `Weapon_Arrow`, `Mount_Horse` + `Mount_HorseController`) and `PlayerPlayModeTests.cs` (back-sword hide/show + `Mount_HorseController` runtime load).

### Verified (2026-12-26)
- **Blender EEVEE Pose Renders**: Visually inspected hero (`Gather`, `Block`, `Combat_Move`), upgraded creatures (`Wolf`, `Deer`, `Goblin`, `Skeleton`, `AncientDragon`), `Mount_Horse` (`Idle`, `Run`, `Jump`), `Villager` (`Idle`, `Talk`), and `Weapons_Lineup` previews.
- **Animator Controller Build** (`Ovion.Editor.AnimationControllerBuilder.RunBatch`): Exited `0`, zero rig warnings/errors.
- **EditMode Tests** (`OVION.Tests.EditMode`): `140` total, `139` passed, `0` failed, `1` skipped (`RegionContainsLand_WaterAndSeveralBiomes`), duration `19.97s`.
- **PlayMode Tests** (`OVION.Tests.PlayMode`): `18` total, `18` passed, `0` failed, `0` skipped, duration `12.34s`.
- **Linux Standalone Build** (`BuildScript.BuildLinux`): Exited `0`, `[OVION] Build succeeded: Builds/Linux/OVION.x86_64 (128 MB)`.
- **Standalone Runtime Smoke Test** (`OVION.x86_64 -ovion-autostart 42 -ovion-quality 0 -ovion-screenshot /tmp/ovion_improved_smoke.png -ovion-quit-after 8`): Exited `0` on `Mesa Intel(R) Iris(R) Xe Graphics (TGL GT2)`, `0` runtime exceptions, `60 FPS` on HUD (`/tmp/ovion_improved_smoke.png`, `857K`).

## [2.2.0-blender-assets] — 2026-12-25 — Blender 3D Models, Rigging & Animations

### Added
- **Hero Animations (`ArtSource/Bahrom/animate_bahrom.py`, `Bahrom_Animated.blend`, `Assets/OVION/Resources/OVION/Characters/Bahrom/Animations/Bahrom_Anims.fbx`)**:
  - Created 18 keyframed Humanoid actions (`Idle`, `Walk`, `Run`, `Sprint`, `Jump`, `Fall`, `Land`, `Crouch_Idle`, `Crouch_Walk`, `Dodge`, `Roll`, `Swim`, `Climb`, `Attack1`, `Attack2`, `Attack3`, `Cast`, `Die`) in live Blender `5.3.1` and exported with Unity `+Z` forward alignment.
- **Creatures & World Boss Models + Animations (`ArtSource/Creatures/build_creatures.py`, `Creatures.blend`, `Assets/OVION/Resources/OVION/Creatures/*.fbx`)**:
  - Built and rigged 7 stylized anime-fantasy creatures (`Slime`, `Wolf`, `Deer`, `Goblin`, `Skeleton`, `Rabbit`, `AncientDragon`) with vertex-colored (`Col` + baked AO) low-poly geometry (`476`–`1029` polys) and 6 actions each (`Idle`, `Walk`, `Run`, `Attack`, `Hurt`, `Die`).
- **Rigged NPC & Handheld Weapons (`ArtSource/Props/build_npcs_weapons.py`, `NpcAndWeapons.blend`)**:
  - Built `Assets/OVION/Resources/OVION/Characters/NPC/Villager.fbx` with 5 material slots (`Cloth`, `Trim`, `Skin`, `Hair`, `Leather`) and 3 actions (`Idle`, `Walk`, `Talk`).
  - Built 7 stylized handheld weapon/tool meshes (`Weapon_Sword`, `Weapon_MagicSword`, `Weapon_Axe`, `Weapon_Pickaxe`, `Weapon_Bow`, `Weapon_Shield`, `Weapon_Staff`) in `Assets/OVION/Resources/OVION/Weapons/`.
- **Unity Importers & Animator Controllers**:
  - Updated `Assets/OVION/Editor/CharacterModelImporter.cs` for `Bahrom_Anims.fbx` (Humanoid clip split) and `Villager.fbx` (Generic clips + `Ovion/ToonOutline`).
  - Added `Assets/OVION/Editor/GeneratedArtImporter.cs` for Creatures (`Generic` clips, vertex colors) and Weapons (`Mesh` only).
  - Added `Assets/OVION/Editor/AnimationControllerBuilder.cs` (`OVION ▸ Art ▸ Build Animation Controllers`) generating `BahromController.controller`, `VillagerController.controller`, and 7 creature controllers in `Resources/OVION/`.
- **Runtime Integration**:
  - Updated `CharacterRig.Model.cs` & `PlayerAnimationHooks.cs` to drive `BahromController` with `Dead` and `AttackStep` parameters (retaining math procedural fallback if absent).
  - Updated `CharacterRig.cs` (`SetHeldItem`) to equip sculpted Blender weapon/tool meshes.
  - Updated `CreatureModel.cs`, `WorldBoss.cs`, `NPC.cs`, `BlacksmithNPC.cs`, `LibrarianNPC.cs`, and `WanderingTrader.cs` to instantiate the rigged Blender models, cached SRP-batched `MaterialLibrary` shaders, and `AnimatorController`s.
- **Automated Tests**:
  - Added `Assets/OVION/Tests/EditMode/BlenderAssetsTests.cs` (3 tests verifying all Hero/Creature/Boss/NPC/Weapon FBXs, clips, and controllers).
  - Added `CharacterRig_Creatures_Boss_NPC_LoadBlenderModelsAndControllers` to `Assets/OVION/Tests/PlayMode/PlayerPlayModeTests.cs`.

### Verified (2026-12-25)
- **Blender EEVEE Pose Renders**: Inspected hero (`Idle`, `Run`, `Attack1`, `Attack3`, `Cast`, `Climb`, `Swim`, `Roll`, `Die`), all 7 creature `Idle`/`Attack` poses, `Villager` `Idle`/`Talk`, and `Weapons_Lineup` previews; fixed shoulder A-pose ordering and `bmesh` vertex index weighting leaks (`villager_leather_bad_faces = 0`).
- **Animator Controller Build** (`Ovion.Editor.AnimationControllerBuilder.RunBatch`): Exited `0`, zero rig errors.
- **EditMode Tests** (`OVION.Tests.EditMode`): `140` total, `139` passed, `0` failed, `1` skipped (`RegionContainsLand_WaterAndSeveralBiomes`), duration `19.62s`.
- **PlayMode Tests** (`OVION.Tests.PlayMode`): `18` total, `18` passed, `0` failed, `0` skipped, duration `12.35s`.
- **Linux Standalone Build** (`BuildScript.BuildLinux`): Exited `0`, zero compile errors, `Builds/Linux/OVION.x86_64` (`127 MB`).
- **Standalone Runtime Smoke Test** (`OVION.x86_64 -ovion-autostart 42 -ovion-quality 0 -ovion-screenshot /tmp/ovion_blender_smoke.png -ovion-quit-after 8`): Exited `0` on `Mesa Intel(R) Iris(R) Xe Graphics (TGL GT2)`, `0` exceptions, `60 FPS` on HUD, rendered animated Hero + Blender NPCs + Nature props (`/tmp/ovion_blender_smoke.png`, `856K`).

## [2.1.0-phase1] — 2026-12-25 — Phase 1: Foundation Stabilization & Modular Character Controller

### Added
- **Modular Player State Machine** (`Assets/OVION/Scripts/Player/PlayerStateMachine.cs`):
  - Implemented `PlayerMoveState`, `IPlayerMoveState`, and `PlayerStateMachine` with dedicated states: `Idle`, `Walk`, `Run`, `Sprint`, `Jump`, `Fall`, `Land`, `Crouch`, `Dodge`, `Roll`, `Swim`, `Climb`, and `CombatMove`.
  - Added `StateChanged`, `Dodged`, `IsWalking`, `IsRunning`, `IsClimbing`, `IsDodging`, `IsRolling`, `IsFalling`, and `IsInCombatMove` to `PlayerController`.
- **Gamepad / Controller Support** (`Assets/OVION/Scripts/Core/InputReader.cs`):
  - Added `GamepadInputProvider` (left stick movement with radial deadzone, right stick camera look, D-pad zoom, analog trigger edge detection for `Attack`/`Cast`, face/shoulder/stick button bindings) integrated inside `DeviceInputProvider`.
- **Content Asset Sync** (`Assets/OVION/Editor/ProjectSetup.cs`):
  - Added `ProjectSetup.SyncMissingContent()` (`OVION/Content/Sync Missing Content Assets`) to add missing items, recipes, spells, building pieces, NPCs, quests, and mounts into `Assets/OVION/ScriptableObjects/` and `Assets/OVION/Resources/OVION/ContentDatabase.asset` without overwriting designer-edited assets.
  - Added 117 missing content assets to `ContentDatabase.asset` during `ProjectSetup.RunBatch`.
- **Climbable Marker** (`Assets/OVION/Scripts/Player/ClimbingSystem.cs`):
  - Added `ClimbableSurface` component so climbable geometry does not rely on undefined Unity TagManager tags.
- **Automated Tests**:
  - Added `Assets/OVION/Tests/EditMode/Phase1FoundationTests.cs` (content ID uniqueness, gamepad null safety, input sanitization/gating, third-person camera defaults, state machine transition tracking).
  - Expanded `Assets/OVION/Tests/PlayMode/PlayerPlayModeTests.cs` with 6 PlayMode physics tests covering `Idle/Walk/Run/Sprint`, `Jump/Fall/Land`, `Crouch + Stealth`, `Dodge + Roll`, `Climb + WallJump`, and `CombatMove`.

### Fixed
- **Duplicate Recipe IDs** (`Assets/OVION/Scripts/Core/DefaultContent.cs`):
  - Assigned distinct recipe IDs (`magic_sword_ruby`, `greater_mana_potion_sapphire`, `health_potion_emerald`, `crystal_amulet_amethyst`) to gem-infused recipe variants, eliminating `ContentDatabase` duplicate-key warnings.
- **Input Key Conflict & Legacy Input Crash** (`Assets/OVION/Scripts/Core/InputReader.cs`, `CreativeMode.cs`, `UIManager.cs`):
  - Moved `GameAction.GemSocket` from `Key.G` to `Key.T` to resolve the collision with `GameAction.Drop`.
  - Routed `GameAction.Map` (`M`) alongside `GameAction.WorldMap` (`F1`) in `UIManager`.
  - Replaced `Input.GetAxis` calls in `CreativeMode.cs` with `InputReader.Move` (avoiding `InvalidOperationException` under Input System package backend).
- **Camera & Animation Hooks** (`ThirdPersonCamera.cs`, `PlayerAnimationHooks.cs`, `CharacterRig.cs`, `CharacterRig.Model.cs`):
  - Set `ThirdPersonCamera` default mode to third-person (`_firstPerson = false`, preserving `V` / scroll toggle).
  - Wired `Landed`, `Dodged`, and extended `CharacterRig.Animate` / `Animator` parameters (`State`, `Falling`, `Climbing`, `Dodging`, `Combat`, `Land`, `Dodge`).
- **Climbing, Swimming, Stealth & Combat Conflicts**:
  - Removed broken `Rigidbody` references from `ClimbingSystem` and replaced `CompareTag("Climbable")` error with slope + `ClimbableSurface` detection and ledge mantling.
  - Removed duplicate swimming stamina drain from `SwimmingSystem` so `PlayerController` owns swim movement/stamina while `SwimmingSystem` handles underwater drowning checks.
  - Removed per-frame `r.materials` allocation/instancing and notification spam from `StealthSystem`, and fixed backstab angle math.
  - Prevented `PlayerInteraction` and `ComboAttack` from double-firing on a single `Attack` input; wired durability wear, stealth backstab, weapon upgrades, and skill tree melee bonuses into `ComboAttack`.
- **Session Leaks, GPU Waste & World Spawning**:
  - Removed duplicate `MinimapHUD` overhead camera (`RenderTexture`) from `UIManager.Initialize()` (preserving `HUD`'s circular `MiniMap` for Intel Iris Xe performance).
  - Parented `WorldSystems`, `AncientTowerAccess` beam/landing pads, and `DungeonInstance` under `GameSession` so returning to the main menu cleans up cleanly.
  - Re-enabled `CreatureManager.SpawningEnabled = true` in `GameSession`.
- **Stripped Built-in Shader Fix in Standalone Builds**:
  - Replaced `Shader.Find("Unlit/Color")`, `Shader.Find("Universal Render Pipeline/Lit")`, and default primitive `.material` allocations with cached `MaterialLibrary.Toon(...)` across `AncientTowerAccess.cs`, `NPC.cs`, `GemShrine.cs`, `MountSystem.cs`, `ArrowProjectile.cs`, `SpecialArrow.cs`, `DungeonGenerator.cs`, `OreNode.cs`, and `FarmPlot.cs`, preventing `ArgumentNullException` crashes at runtime in standalone URP builds where built-in unreferenced shaders are stripped.

### Verified (2026-12-25)
- `ProjectSetup.RunBatch`: Exited `0`; synced 117 missing content assets into `ContentDatabase.asset` with zero duplicate recipe warnings.
- **EditMode Tests** (`OVION.Tests.EditMode`): `137` total, `136` passed, `0` failed, `1` skipped (`RegionContainsLand_WaterAndSeveralBiomes`), duration `21.05s`.
- **PlayMode Tests** (`OVION.Tests.PlayMode`): `17` total, `17` passed, `0` failed, `0` skipped, duration `12.07s`.
- **Linux Standalone Build** (`BuildScript.BuildLinux`): Exited `0`, zero compile errors, `Builds/Linux/OVION.x86_64` (`126 MB`).
- **Standalone Runtime Smoke Test** (`OVION.x86_64 -ovion-autostart 42 -ovion-quality 0 -ovion-screenshot /tmp/ovion_phase1_smoke.png -ovion-quit-after 8`): Exited `0` on `Mesa Intel(R) Iris(R) Xe Graphics (TGL GT2)`, `0` runtime exceptions, rendered third-person view + single minimap + HUD (`60 FPS` shown on HUD) and saved `/tmp/ovion_phase1_smoke.png` (`853K`).

## [2.0.0-baseline] — Pre-existing Repository Baseline (Inspected 2026-12-25)
- Unity 6000.6.10f1, URP 17.6.0, Input System 1.20.1, Test Framework 1.8.0.
- V1/V2 world generators (`V1Region`, `V2Continents`, `V3ExpandedRegion`, `V4Infinite`), chunk streaming, distant LOD ring, survival vitals, inventory, crafting, building, spells, shaders (`OvionToon`, `OvionSky`, `OvionWater`, `OvionSharpen`), procedural music/audio, and versioned JSON saves.
