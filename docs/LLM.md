# TubeKit: read this first

This file is for an LLM, or a person, about to write a mod with TubeKit. It holds the rules, the pitfalls, the exact
commands, and where everything else is. Read it whole before writing code. Then open the one recipe that fits the task.

## What TubeKit is

- A modding library for RETUBED, the PC VR rebuild of H3VR2 (Unity 6000.3.3f1, Mono, .NET Standard 2.1, URP, Vulkan).
- It is a **BepInEx 5** plugin, GUID `retubed.tubekit`. A mod that uses it is an ordinary BepInEx 5 plugin too.
- Players install TubeKit once, on RETUBED's Mods page. BepInEx loads it before the mods that need it.
- A mod registers with `TubeMod.Register(this)` and then adds settings pages, VendO items and main page buttons, wrist
  menu buttons, sandbox levels, items built at run time, bundles, background tasks, replaced game sounds, and self-tests
  through `mod.<Module>`.
- Everything that knows the game's internals is inside TubeKit. A mod that calls only TubeKit survives game updates
  better, and can move to another host, such as an official PC release, with little change.

## Hard rules

1. Write a BepInEx 5 plugin: `[BepInPlugin]`, `BaseUnityPlugin`, `Awake`. Not BepInEx 6, not IL2CPP, not .NET 3.5.
2. Declare the dependency with a minimum version: `[BepInDependency(TubeKitInfo.Guid, "1.0.0")]`. Use the oldest
   TubeKit that has every call the mod makes.
3. Call `TubeMod.Register(this)` first in `Awake`, and keep the result.
4. For anything TubeKit covers, call TubeKit's public API (namespace `TubeKit`). Never reach into `TubeKit.Backend`, and
   never patch the game where a TubeKit call exists. The [reference](reference/README.md) lists every call.
5. Register at any time. TubeKit keeps each registration and applies it after every content initialization of the
   game. Do not wait for the game, and do not apply a registration yourself.
6. Check state instead of assuming it. Every registration returns a handle with `Status`, a `Feature` with `State` and
   `Reason`. Every module has one in `TubeFeatures`. A feature that is not available says why in one sentence.
7. When a mod must patch the game, use `mod.TryPatch` or `mod.TryPatchAll`. It patches under the Harmony ID
   `<GUID>/<feature>`, and a failure takes out only that feature's patches. Keep every patch in one small file per
   feature. Find an ordinary target by type and name, and a compiler-made one (a local function, a lambda, an iterator
   or async body) by its shape, never by its exact generated name. Require exactly one match, and let the feature turn
   off with a reason when the target is gone. See [game-patch.md](recipes/game-patch.md).
8. Unity calls run on the main thread. `Feature.Set`, `TubeGame.Post`, and `ModLog` are safe on any thread. Task work
   (`TaskDefinition.Work`) runs on a worker and must not touch Unity objects.
9. Never ship the game's files: no DLLs from `Managed`, no content files, and nothing taken out of them. Reference
   them where they are. The same holds for the first game's files and for other people's mods.
10. Never edit `recompdata\game`. A rebuild deletes it.
11. Keep self-tests in `SelfTest*.cs` files. The release build leaves them out.
12. Text a player reads: short plain sentences, one line per event, what happened and what to do. No status lines that
    repeat. Detail goes to `mod.Log.Debug` or `mod.Log.Verbose`.

## Pitfalls that cost days

| Pitfall | Fix |
| --- | --- |
| Content registered too early or once. The game fills its content tables at start and again after every re-initialization, so a hand-made registration is lost. | Register through TubeKit (`mod.Vendo.Add`, `mod.Levels.Add`). For your own content work use `mod.WhenContentReady(action)`, which runs now when the game is up and after every initialization. |
| `Shader.Find` returns null for the game's shaders and for lit shaders, such as `Shader Graphs/Footlong Standard`, `Universal Render Pipeline/Lit`, and `Skybox/Cubemap`. They live in the game's content files. | `mod.Bundles.GameShader(name)`, `mod.Bundles.HoldGameShader(name)` for a shader only a content bundle has, or `mod.Bundles.ShaderOf(gameObject)`. For materials, `mod.Items.GameMaterial(...)`. |
| Objects draw pink. Unity's built-in shaders, and the default material of `GameObject.CreatePrimitive`, do not draw in this game. | Give every renderer a material on a game shader: `mod.Items.GameMaterial(...)`, or one on `mod.Bundles.GameShader("Shader Graphs/Footlong Standard")`, or a shader from your own bundle. For a shape, use `mod.Items.PrimitiveMesh` with such a material. |
| The player falls through a level's ground. Colliders on Unity's Default layer are not ground to the player. | Put ground on a layer the player walks on, such as the game's Environment layer (3), and set the spawn with `ctx.SetSpawn`. TubeKit fails a level build with that reason when it finds no walkable ground under the spawn point. |
| A bundle shader with a `LightMode` tag draws nothing. Without a render pipeline asset in the bundle's project, Shader Graph strips every pass that has the tag. | No `LightMode` and no `RenderPipeline` tag. Build with Unity 6000.3.3f1, StandaloneWindows64, Vulkan in the graphics APIs, URP 17.3. Use `multi_compile` for keywords set from code. Pass required shader names to `mod.Bundles.Load`. |
| VendO pictures look stretched or squashed. The VendO shows every picture at 3:1 from a 1024 x 512 texture. | Give a 1024 x 512 picture drawn 1.5 times narrower than true, or a true 3:1 picture with `VendoIcon.FromFile(path, trueAspect: true)`. Or let TubeKit draw it with `VendoIcon.Drawn`. |
| A copy of an item made only to be looked at (a picture model, a display piece) still acts: it has physics, can be grabbed, and is counted by the game. | Use `mod.Items.MakeInert(source)` or `ItemMode.Inert`. It has renderers only. Do not switch components off on a live copy. |
| A cache made by a task fails its check after the game ran, or a rebuild throws away files the mod wrote later. | Name every file the mod writes into its cache at run time in `CacheOptions.RunTimeFiles` (default `vendo_*.png` and `runtime/*`). Raise `CacheOptions.Format` when the layout changes. |
| A desktop test stops when its window loses focus. The game pauses itself. | Run suites through TubeKit's self-test. It takes the pause off and counts it. Wait with `run.WaitGame(seconds, realLimit)`, never with a fixed real-time wait. |
| A VendO main page button shows its picture but no name, or a squashed picture. The game's buttons have the app's name drawn into a 1024 x 256 picture on a clear background, and write no text of their own. | Draw the name into the picture as the game does, or give no `Picture` and no `PictureFile`, and TubeKit writes `Name` on the button. |
| A test finds the wrong settings app. The Hub has two VendOs, a main one and an onboarding one. | Test a page on the wrist with `run.OpenWristSettings(page)` and `PressWristSetting`, `SetWristSetting`, `WristSettingShown`, and `WristSettingDimmed`. For a page in ConfiguR too (`OnConfiguR = true`), use `run.OpenSettings(page)` and the setting calls, not the first ConfiguR app found. |
| A level's lights cast no shadows, and its shiny metal reflected black before TubeKit 1.2.0. The game's shaders draw no shadows of lights in real time, and a cubemap made at run time is never taken as a reflection. | Bake in Unity's Lighting window: TubeKit carries the lightmaps (with the Baked lights' shadows), light probes, and reflection probes into the level, and every level gets an environment probe. In a level built in code, a `ReflectionProbe` added under `ctx.Root` in Realtime mode with refresh Via Scripting is rendered once when the level loads. Never set `LightmapSettings`, `QualitySettings.realtimeReflectionProbes`, or light probes by hand in a level: TubeKit sets them and puts them back. |
| A test of a mod level stops early. `run.LoadLevel` ends at once, with no check of its own, when the level's build fails. | Check `level.IsBuilt` and `level.FailReason` after it. |
| Two copies of the mod in `BepInEx\plugins`, such as a hand install and a Mods page install. BepInEx would load both. | Keep one copy. `tubekit.py build --install` refuses while another copy is installed: uninstall it on the Mods page. The log line `<Name> <version> registered` names the version that runs. |
| A content ID, scene ID, config section, or cache folder renamed in an update. Saves, settings, and caches no longer match. | Pick them once. `ContentModule`, `FolderName`, `SettingsPageOptions.Key`, `LevelDefinition.SceneGuid`, and `ContentId` keep old values when a mod is renamed. `mod.Settings.AdoptConfigFile` and `MoveSection` carry settings over. |
| A Unity 5.6 bundle from the first game does not load, and its shaders cannot draw under URP and Vulkan. | Convert it to an item package with `tubekit_py`. See [PORTING_H3VR.md](PORTING_H3VR.md). |
| A spawn routine waits a frame when the game asked for the item at once. | Check `request.MustFinishNow`. When true, build and call `Done` without yielding a wait. |

## Where everything is

| File | Answers |
| --- | --- |
| [LLM.md](LLM.md) | The rules, the pitfalls, the commands. This file. |
| [Your first code mod](weenies/code-first-mod.md) | How do I make my first mod, step by step? |
| [recipes/](recipes/README.md) | How do I do one task? Each recipe is one complete mod file that compiles. |
| [reference/](reference/README.md) | What exactly does a call take, return, and do? Generated from the code. |
| [UNITY.md](UNITY.md) | How do I make an item mod in the Unity editor, with no code? |
| [FROM_MEATKIT.md](FROM_MEATKIT.md) | Where is what I knew from MeatKit and OtherLoader? |
| [ITEM_PACKAGE.md](ITEM_PACKAGE.md) | What is in an item package's `items.json`? Rounds, magazines, and guns on a template too. |
| [CAMPAIGNS.md](CAMPAIGNS.md) | What is in a `campaigns.json`? Custom Facility campaigns: loadouts, prices, stages, exits, seeds, and each stage's loot and enemies. |
| [SOUNDS.md](SOUNDS.md) | What is in a `sounds.json`? The game's sounds replaced, everywhere or on one item, and how to find a sound's name. |
| [TEMPLATE_SHEET.md](TEMPLATE_SHEET.md) | Where are a template's parts and points, to build a model around them? |
| [PORTING_H3VR.md](PORTING_H3VR.md) | How do I bring a mod from the first game, H3VR? |
| [GAMEAPI.md](GAMEAPI.md) | Which game class or method do I patch when TubeKit has no call? |
| [EXAMPLES.md](EXAMPLES.md) | Which real mods show this working? |
| [CHANGES.md](CHANGES.md) | What did each TubeKit version add, and which version brought a call or a package field? |
| RETUBED's [modding guide](https://github.com/TimBuckrue/RETUBED/blob/main/docs/MODDING.md) | Plain BepInEx plugins, the console and logs, shader bundles in Unity, the Mods page's zip rules. |

## The skeleton of every mod

```csharp
// compile: file
using BepInEx;
using TubeKit;

[BepInPlugin("yourname.mymod", "My Mod", "1.0.0")]
[BepInDependency(TubeKitInfo.Guid, "1.0.0")]
public class MyMod : BaseUnityPlugin
{
    TubeMod mod;

    void Awake()
    {
        mod = TubeMod.Register(this);
        var on = Config.Bind("General", "Enabled", true, "Turns My Mod on.");
        mod.Settings.AddPage("My Mod").Toggle(on, "Enabled");
        mod.Log.Info("My Mod is on.");
    }
}
```

## The call for each task

| Task | Call | Recipe |
| --- | --- | --- |
| A settings page | `mod.Settings.AddPage(title)`, then `.Toggle`, `.Choice`, `.Slider`, `.Button`, `.Label` on config entries | [settings-page.md](recipes/settings-page.md) |
| Settings and buttons on the wrist menu | Settings pages are on the RETUBED tab with no work. pages are on the wrist only by default, `SettingsPageOptions.OnConfiguR = true` makes a ConfiguR tab too (a page also shows in ConfiguR while the wrist menu is unavailable and when a VendO button opens it), `OnWristMenu = false` keeps a page off the wrist, `row.ShownWhen` hides a row, `row.AllowedIn = SettingsPlaces.Hub \| SettingsPlaces.Sandbox` locks a row in Facility runs. `mod.WristMenu.AddButton(new WristButtonDefinition { Id, Name, Press = WristButtonAction.Run(...) })`, or `OpenSettings(page)`. `SandboxOnly` is true by default. Test it with `run.OpenWristSettings(page)` and `run.PressWristButton(button)` | [wrist-menu.md](recipes/wrist-menu.md) |
| A VendO item with a picture file | `mod.Vendo.Add(new VendoItemDefinition { ..., Icon = VendoIcon.FromFile(path), Spawn = ... })` | [vendo-item.md](recipes/vendo-item.md) |
| A VendO item with a drawn picture | `Icon = VendoIcon.Drawn(() => mod.Items.MakeInert(...))` | [vendo-picture.md](recipes/vendo-picture.md) |
| A VendO folder, or a game folder renamed | `mod.Vendo.AddFolder(...)`, `VendoFolderRef.Path(names)`, `VendoFolderRef.Parse(text)`, `mod.Vendo.RenameFolder(...)` | [vendo-folders.md](recipes/vendo-folders.md) |
| A button on the VendO's main page | `mod.Vendo.AddButton(new VendoButtonDefinition { Id, Name, Press = VendoButtonAction.Run(...) })`, or `OpenSettings(page)`, `OpenFolder(folder)`, `OpenItem(item)`. `SandboxOnly` is true by default: sandbox levels only. False: every VendO. Test it with `run.PressVendoButton(button)` | [vendo-button.md](recipes/vendo-button.md) |
| An item sold in the Hub and the Facility | The package item's `hub` part (format 5), or `pack.Item(id).Vendo.Hub = new HubOptions { Price = new ResourcePrice { Meat, Mustard, Metal }, UnlockLevel, Chip = new ChipOptions { Levels = { FacilityLevels.Offices }, Chance } }` before `mod.Vendo.AddPackage(pack)`. A prop or an attachment needs `Price` (a resource left out is 0), a round, magazine, or gun takes its template's. Needs the player's `[Saves] ModItemsInVault` on. No recycle value: the game's rule on the price | [hub-item.md](recipes/hub-item.md) |
| A custom Facility campaign on the Hub's panel | `mod.Campaigns.LoadFile("items/campaigns.json")` ([CAMPAIGNS.md](CAMPAIGNS.md)), or `mod.Campaigns.Add(new CampaignDefinition { ... })` with `CampaignLoadout`, `CampaignStage { Level, Seed, Extract, Next, KeycardDoor, Loot, Enemies }`. Check a file with `python tubekit.py campaigns <file>`. The game's own campaign never changes | [custom-campaign.md](recipes/custom-campaign.md) |
| A campaign stage's own loot table or enemies | A stage's `loot` block (`base`, `budget`, `presets`, `remove`, `weights`, `add`) and `enemies` block (`rooms`, `halls`, `countTimes`, `replace`, `civilians`, `boss`, `alert`, `repopulate`), or `StageLoot` and `StageEnemies` in code. Names come from `python tubekit.py content`, and `tubekit.py campaigns <file> --content <listing>` checks them | [campaign-loot-and-enemies.md](recipes/campaign-loot-and-enemies.md) |
| A game sound replaced, everywhere or on one item | In Unity, the profile's **Sound Replacements**. Else `sounds.json` beside the DLL or in `items` ([SOUNDS.md](SOUNDS.md)), read by TubeKit with no code (`tubekit.py new <folder> --sounds` makes a project for it), or `mod.Sounds.Replace(new SoundReplacementDefinition { Sound = "event:/...", Files, Items = { "own:MyPistol" } })`. Find the name with `[Sounds] LogSoundNames = true` in TubeKit's config, `TubeSounds.Heard`, or `tubekit.py content --sounds`. Check a file with `tubekit.py sounds <file>`. Music and ambience cannot be replaced | [sound-replacement.md](recipes/sound-replacement.md) |
| A sandbox level | `mod.Levels.Add(new LevelDefinition { ..., Build = ... })` | [sandbox-level.md](recipes/sandbox-level.md) |
| Moving parts, doors, triggers, and sounds in a level made in Unity | No code. An Animator (or legacy Animation) clip made in the Animation window, sampled into keys by the export, with an optional **TubeKit Motion** (Starts, Plays, Speed). **TubeKit Trigger** (When: enter, leave, touch, shot, load, signal, motion end or start, with a Box, Sphere, or Capsule Collider Is Trigger as the zone) sends a signal by name. **TubeKit On Signal** (Play, Play Backward, Toggle Direction, Stop, Show, Hide, Toggle Shown, Move The Player Here, Play Sound, Stop Sound) acts on it. A plain Audio Source with a .wav or .ogg clip is a level sound. No logic: no counters, conditions, or random choices. Floors carry the player only straight up or down, at most 1 m/s. levels.json `motions`, `triggers`, `listeners`, `sounds` | [LEVEL_PACKAGE.md](LEVEL_PACKAGE.md#moving-parts-signals-and-sounds) |
| Decals and particle systems in a level made in Unity | A URP Decal Projector with a material on Shader Graphs/Decal: exported as a lit transparent mesh clipped from the level's meshes in its box, lifted 2 to 10 mm, its Priority the decal order (0 to 30). A Particle System with a material on Universal Render Pipeline/Particles/Unlit (Opaque, Alpha, or Additive): levels.json's node `particles`, every module but Lights, Triggers, External Forces, and Custom Data. At most 1,000 particles a system, 10,000 and 64 systems a level. No code. TubeKit Version 1.2.0 | [level-decals.md](weenies/level-decals.md), [level-particles.md](weenies/level-particles.md), [LEVEL_PACKAGE.md](LEVEL_PACKAGE.md#a-particle-system) |
| A dynamic shooting course in the game's Dynamic Shooting picker | No code. **TubeKit Course** on the TubeKit Level's root (Make It a Course): Pack, Pack Picture, Kit, Bronze, Silver, Gold (hit factor times 1000), Stop Button, Second Stop Button. **TubeKit Course Area** (a Box Collider Is Trigger) where the player shoots from. Start is the TubeKit Player Start. Targets: TubeKit Spawn Kind Course Target with Type paper, noShoot, animated, steel, spinner, plateRack, plinth, climb and its Shape, front (+z) toward the shooter. Steel and plinths send signals, animated paper starts with the run or on a signal, paper under a moving part rides it, the course sends `run started` and `run ended`. Fits in 160 x 40 x 160 m round the origin. No enemies. The game's scoring, never changed. Runs are kept on TubeKit's board per profile, never the game's save. levels.json `course` and spawns of kind `courseTarget`, `minReader` 2 | [COURSES.md](COURSES.md) |
| A placeholder tile while levels prepare | `mod.Levels.ShowPreparingTile(text)`, or `TaskDefinition.HubTileText` | [level-placeholder.md](recipes/level-placeholder.md) |
| Targets, items, or enemies placed in a level made in Unity | **TubeKit Spawn** (GameObject > TubeKit > Item Spawn or Enemy Spawn): Kind Item with **Item** (a game item's full content ID, such as `extref://footlong.base/Item/Target_PopSteelPlate20cm`, or an item of the mod by its ID, which the VendO must list), or Kind Enemy with **Enemy** (a Sosig profile's full content ID), Team, Behavior (Guard, Wander with Radius, Patrol along the spawn's child objects), Count 1 to 8, Respawn 0 or 5 to 3600 s. levels.json's `spawns`, at most 256 spawns and 64 enemies. Items are normal items after the load. Enemies stay out of vault scene saves and come back after a restore. A level built in code spawns its own in its Build routine | [LEVEL_PACKAGE.md](LEVEL_PACKAGE.md#a-spawn) |
| A physical item built at run time | `mod.Items.Build(new ItemSpec { ... }, position, rotation)` | [runtime-item.md](recipes/runtime-item.md) |
| A rail attachment | `ItemSpec.Attachment = new AttachmentSpec { ... }` | [rail-attachment.md](recipes/rail-attachment.md) |
| A light with a switch | `ItemNode.Light`, `ItemNode.ShowWhen`, `ItemSpec.Toggles`, `BuiltItem.SetToggle` | [rail-light.md](recipes/rail-light.md) |
| A simple shape for an item | `mod.Items.PrimitiveMesh(PrimitiveType.Cube)` with a `GameMaterial` | [runtime-item.md](recipes/runtime-item.md) |
| Items from an item package | `mod.Vendo.AddPackage(mod.Items.LoadPackage("items"))` | [item-package.md](recipes/item-package.md) |
| A round, a magazine, or a gun made from a game item | Package kinds `round`, `magazine`, `firearm_from_template`, listed by `AddPackage`, built by `mod.Items.Build(packageItem, position, rotation)` | [gun-from-template.md](recipes/gun-from-template.md) |
| A glove skin | Package kind `gloves` (format 7): `gloves.template`, a game glove's ID such as `Gloves_Tactical_1`, and `gloves.material` with `base` (and `normal`, `packed`, `color`, `normalScale`), listed by `AddPackage`. One texture for both hands, on the template's UV layout. Worn from the wrist menu's glove slots, put on again at every level change and restart by TubeKit. Check `ItemFeatures.Gloves` | [ITEM_PACKAGE.md](ITEM_PACKAGE.md#gloves) |
| A knife, an axe, a club, or brass knuckles | Package kind `melee` (format 10): `melee.template`, a game melee item such as `KitchenKnife`, `melee.blades` (`index`, `node` as the blade's frame with the cut along its +z, `length`, `width`, `sharpness`, `colliders`), `melee.bluntDamage`, `melee.colliders`, `melee.points.grip`. Not an enemy's weapon (`SosigMelee_*`) or a bayonet. Check `ItemFeatures.Melee` | [ITEM_PACKAGE.md](ITEM_PACKAGE.md#a-melee-weapon) |
| A flash hider, a brake, a suppressor, or a rail adapter | Package kind `muzzleDevice` (format 10): `muzzleDevice.template`, a game muzzle device such as `MuzzleDevice_A2FlashHider` (not the thread protector), `muzzleDevice.points.muzzle` (where the shot leaves), `muzzleDevice.points["rail:<name>"]` (moves the template's mount of that name), `suppressed`, `flashSuppression` and `smokeSuppression` (0 to 1), `inaccuracyMOA`, `hideTemplate`, `colliders`. A node's `mount` adds a rail of its own. The root is the end of the thread: the thread, bore, and what fits are the template's. Check `ItemFeatures.MuzzleDevices` | [ITEM_PACKAGE.md](ITEM_PACKAGE.md#a-muzzle-device) |
| A skin on a game item | Package list `skins` (format 8) beside `items`: each skin an `id`, a `name`, `items` (game item IDs), and `materials`, each naming one of the item's materials by the game's name with `mode` (`overlay` default, or `replace`), `base`, `normal`, `packed` (replace only), `color`, `normalScale`. Every copy of each item draws with it. The player picks on the Skins page on the wrist menu. Material names come from the item sheet (`tubekit.py items --ids <ID>`, [ITEM_SHEET.md](ITEM_SHEET.md)). Never ship the game's texture: overlay only your own paint. Check `ItemFeatures.Skins` | [ITEM_PACKAGE.md](ITEM_PACKAGE.md#skins) |
| A part of a game item on a mod's item | A node's `gamePart` (format 8): `{ "item": "<game item ID>", "part": "<path in its prefab, empty for the whole item>", "colliders": false }`, in place of `mesh` or `primitive`. The package sets `minReader` 8. The game supplies the meshes and materials. Part paths come from the item sheet | [ITEM_PACKAGE.md](ITEM_PACKAGE.md#game-parts) |
| The muzzle devices a gun takes, and a part that hides while one is on | `firearm.muzzleMounts` (format 8): game mount type IDs such as `MuzzleThreaded_Narrow` or their full content IDs, `template` for the template's, `[]` for none. Left out: the template's. A template with no muzzle mount gets one at the `muzzle` point. `firearm.muzzleThreadLength` in meters, above 0 and at most 0.1. A node's `mountCover`: `{ "mount": "muzzle" or "rail:<name>", "whileMounted": "hide" or "show" }` (defaults `muzzle` and `hide`), on a gun only. Muzzle mount types and their shown names are in the content list (`muzzle: true`) | [ITEM_PACKAGE.md](ITEM_PACKAGE.md#muzzle-mounts) |
| Which hand works each control of a gun that is not ambidextrous | `firearm.hands` (format 8): an object of controls (`magazineRelease`, `slideRelease`, `slideLock`, `carrierRelease`, `safety`, `selector`, `actionLock`, `cylinderRelease`, `ejector`, `hammer`), each `both`, `left`, `right`, or `none`. The hand is the one holding the gun where the control is worked from. Left out: the template's. The template sheet's `firearm.hands` has the template's. A hand pose is only a look: this decides which hand works it | [ITEM_PACKAGE.md](ITEM_PACKAGE.md#hands) |
| A gun's trigger, hammer, safety, selector, slide stop, or magazine catch that turns or slides its own way | `firearm.parts[].motion` (format 8) on a part bound by `role`: `{ "type": "rotation" or "linear", "axis": "x", "y", or "z", "at": { "<position>": value } }`, degrees or meters about or along the node's own axis, from the node's modeled pose. Positions: trigger `rest`, `pulled`. Hammer `down`, `back`. Safety `fire`, `safe`. Selector `safe`, `semi`, `burst`, `auto`. Slide stop `down`, `up`. Magazine catch `rest`, `pressed`. A position left out is 0. A turn is from -360 to 360, a move from -0.5 to 0.5. The template sheet's `firearm.motions` says how the template moves each part | [ITEM_PACKAGE.md](ITEM_PACKAGE.md#a-parts-own-motion) |
| A magazine's rounds that sit higher, lower, or further forward than the template's, or a raked stack | `magazine.stack.top` (`pos`, `rot` in the magazine's frame: the stack, the follower, and the feed move with it, on any fit from format 9) and `magazine.stack.lean` (format 9: degrees from -45 to 45 the stack's line leans toward the top round's forward, the rounds keep their turn. Past 20 the mod needs TubeKit 1.2.1). In Unity: Top Position, Top Rotation, and Lean under Own Stack, and the top round's box in the Scene view with Preview Rounds on. A shown round that differs from the fed one, or a top round turned without the stack, cannot be made | [ITEM_PACKAGE.md](ITEM_PACKAGE.md#the-top-round) |
| Glass, a visor, a sticker, vertex colors, a decal's order, or a particle material | A material's format 9 fields: `"lit": true` with `"blend": "transparent"` (lit see-through. Without it, transparent is an unlit glow), `vertexColors` 0 to 1, `decal` 0 to 30 (transparent or additive only), `particle` `{ "flipbookBlending": false, "cameraFade": [near, far] }` (a level's particle system). The package sets `"version": 9` and keeps its `minReader`. A mod with them needs TubeKit 1.2.0. In code: `MaterialBlend.LitTransparent` and `MaterialDescription.VertexColors`. In Unity: URP Lit or Simple Lit with Surface Type Transparent is lit transparent, URP Unlit transparent is a glow | [ITEM_PACKAGE.md](ITEM_PACKAGE.md#a-material) |
| Which TubeKit reads a package | A package with any format 8 field sets `"version": 8`. A TubeKit that reads format 7 ignores `skins`, `muzzleMounts`, `muzzleThreadLength`, `mountCover`, `hands`, and `motion`, so a package with them keeps its `minReader`. A node's `gamePart` needs `minReader` 8: an older TubeKit refuses the whole package. A mod with any of them needs TubeKit 1.2.0: `[BepInDependency(TubeKitInfo.Guid, "1.2.0")]`, or the profile's TubeKit Version in Unity | [ITEM_PACKAGE.md](ITEM_PACKAGE.md#versions) |
| Fire a gun in a self-test | `run.Arms`: `Steady`, `Fill`, `Insert`, `Chamber`, `Selector`, `Fire`, `FireAutomatic`, `Release`, and the `ShotReport`. `MagazineFor`, `RoundFor`, `GunFor`, `HasMode`, `Capacity`, `BaseVelocity` find what goes with what | [firearm-test.md](recipes/firearm-test.md) |
| Hand shapes on an item's grips | Package field `handShapes` (format 3): per grab point and state, the changed joints and the wrist, each a change against the game's shape. Check `ItemFeatures.Hands` | [hand-shapes-by-hand.md](recipes/hand-shapes-by-hand.md) |
| Check a hand shape in a self-test | `run.Hands`: `Show`, `Blend`, `Read`, `Picture`, `Clear`, and the `HandReading` | [hand-shape-test.md](recipes/hand-shape-test.md) |
| A material on the game's own shader | `mod.Items.GameMaterial(new MaterialDescription { ... })` | [material.md](recipes/material.md) |
| A shader bundle | `mod.Bundles.Load(file, requiredShaders)`, then `.Shader(name)` | [shader-bundle.md](recipes/shader-bundle.md) |
| One of the game's shaders | `mod.Bundles.GameShader(name)`, `HoldGameShader(name)`, `ShaderOf(go)` | [game-shader.md](recipes/game-shader.md) |
| First-start work with progress and a cache | `mod.Tasks.Start(new TaskDefinition { Work = ..., Cache = mod.Tasks.Cache() })` | [first-start-task.md](recipes/first-start-task.md) |
| First-game content converted on the player's PC | `TaskDefinition.Python` with a `tubekit_py` script, then `LoadPackage` from the cache | [port-from-h3vr.md](recipes/port-from-h3vr.md) |
| A desktop self-test | `mod.SelfTest.Suite(name, routine)` | [self-test.md](recipes/self-test.md) |
| A release zip | `tubekit.py package` | [release.md](recipes/release.md) |
| Saying the mod needs TubeKit | `[BepInDependency(TubeKitInfo.Guid, "1.0.0")]` | [needs-tubekit.md](recipes/needs-tubekit.md) |
| A game patch where TubeKit has no call | `mod.TryPatch(feature, harmony => ...)` | [game-patch.md](recipes/game-patch.md) |
| Finding a game class or method | `gameapi.py find`, `gameapi.py show` | [find-game-api.md](recipes/find-game-api.md) |
| Your own work after each content initialization | `mod.WhenContentReady(action)`, `TubeGame.ContentInitialized` | [reference/core.md](reference/core.md#tubemodwhencontentready) |
| Scene changes | `TubeGame.SceneLoaded`, `TubeGame.SceneLeaving`, `TubeGame.CurrentScene` | [reference/core.md](reference/core.md#tubegame) |
| A coroutine that cannot crash the game | `mod.Run(routine, what)` | [reference/core.md](reference/core.md#tubemodrun) |

## Rounds, magazines, and guns

TubeKit makes each of them from a game item of the same kind, the **template**. In the game it copies the template,
draws the copy with the package's nodes, changes the values the package sets, and lists it as an item of its own. The
template does the work: the action, the fire control, the feed, recoil, the sounds, the effects, the hands' hold, and
the physics. The mod brings the look and the numbers.

1. They are item package kinds, not code: `round`, `magazine`, and `firearm_from_template`, in a package of
   `"version": 2`. Each names its template by the game's ID, such as `G17Gen3`, `GPistol_9mm_17rd_Magazine`, or
   `Round_9x19mm_FMJ_115gr`. Write them by hand ([gun-from-template.md](recipes/gun-from-template.md)) or in Unity
   ([Your first pistol](weenies/gun-first-pistol.md)). The fields are in
   [ITEM_PACKAGE.md](ITEM_PACKAGE.md#items-made-from-a-template).
2. A gun's model is built in its template's frame. Its moving parts are bound to the template's parts by role
   (`frame`, `slide`, `bolt`, and so on) or by object name, and its points (`muzzle`, `action`, grips, `stock`, rails)
   move the template's. A binding with `pivot` true moves the template's part to the node's origin first: use it when
   the model's layout is its own, as a converted first-game gun's is. A magazine's root is the point that meets the
   well. A round's root is the case head, +z toward the bullet.
3. Where the template's parts and points are: a template sheet, read from the author's own game by `tubekit.py
   templates --ids <id>,<id>`. See [TEMPLATE_SHEET.md](TEMPLATE_SHEET.md). Never ship or commit a sheet.
4. A caliber or a magazine fit of the mod's own: the package's `definitions`, named as `own:<id>` by the items.
5. Check `ItemFeatures.Rounds`, `ItemFeatures.Magazines`, and `ItemFeatures.Firearms` before relying on a kind. An item
   of an unavailable kind is not listed, with one line in the log.
6. Test them with `run.Arms` in a self-test: hold the gun with `Steady`, fill a magazine with `Fill(magazine, roundId,
   count)`, seat it with `Insert`, chamber with `Chamber`, set `Selector`, then `Fire(gun, shots)` or `FireAutomatic(gun,
   seconds)`. The `ShotReport` gives shots fired, muzzle velocities, cases ejected, rounds left, bolt travel, hold-open,
   rate of fire, and drift. A magazine just taken out is refused for a moment: `Insert` waits for it. Find what goes
   with what with `MagazineFor(gun, package)`, `RoundFor(gun or magazine, package)`, and `GunFor(magazine or round,
   package)` (the package's own items first, then the game's), and read `HasMode`, `Capacity`, and `BaseVelocity`. The
   package's own numbers are `PackageItem.Round`, `Magazine`, and `Firearm`. See [firearm-test.md](recipes/firearm-test.md)
   and [reference/testing.md](reference/testing.md).
7. Not in this version: lever actions and single-action revolvers (the game has none), falling blocks, trapdoor
   rifles, air guns, and the sliding-barrel derringer, and these items in the game's own saves. With `[Saves]
   ModItemsInVault` on, TubeKit keeps them in files of its own. With it off, a mod round in a game magazine or chamber
   is saved as the game round it was made from. A gun's own
   sounds: `shotSoundFrom` takes another game gun's shot, and `sounds.json` with `"items": ["own:<id>"]` replaces any of
   its template's sounds on the mod's gun only ([SOUNDS.md](SOUNDS.md)).

## Commands

Every command below is PowerShell. Set these three lines first, with your own RETUBED folder. `$TK` is TubeKit's
installed folder, which holds its tools.

```powershell
$R = 'C:\RETUBED'
$py = "$R\app\python\python.exe"
$TK = "$R\recompdata\mods\BepInEx\plugins\H3VR2-TubeKit"
```

### Look up the game's API

gameapi reads the game's own files on this PC and writes an index of classes and members, signatures only. TubeKit's
docs never list the game's internals. Look them up here. See [GAMEAPI.md](GAMEAPI.md).

```powershell
& $py "$TK\tools\gameapi\gameapi.py" --retubed $R
& $py "$TK\tools\gameapi\gameapi.py" find Sprinkler --kind method --patch
& $py "$TK\tools\gameapi\gameapi.py" show Acme.Garden.Sprinkler
```

The index goes to `TubeKit\gameapi\<RETUBED version>_<game build>` in the user folder. Read `llm.md` there before
searching `api.jsonl`. Never publish the index.

### Start, build, install, package, and test

Run these in the mod's folder, the one with `tubekit.json`. A project made from TubeKit's template has `build.cmd`
(`build --install`), `test.cmd` (`test --suite main`), `package.cmd`, and `tools.cmd <command>`, which run the same
tools with the RETUBED folder from `tubekit.json`.

```powershell
& $py "$TK\tools\tubekit.py" build --install
& $py "$TK\tools\tubekit.py" build --release
& $py "$TK\tools\tubekit.py" test --suite main
& $py "$TK\tools\tubekit.py" package
```

- `new <folder> --name "My Mod" --author yourname` copies the template into a new folder and fills in the names. It
  uses TubeKit's `template` folder beside its `tools` folder, as TubeKit installs it in `plugins\H3VR2-TubeKit`.
- `build` writes `obj\ModInfo.cs` (`Guid`, `Name`, `Version`, `Author`, `TubeKit`, `Release`) and
  `obj\AssemblyInfo.cs` from `tubekit.json`, then compiles every `.cs` in `src`. `--release` defines `RELEASE` and
  leaves out `SelfTest*.cs`. `--install` copies the DLL, bundles, and item package into `BepInEx\plugins\<assembly>`,
  and refuses while the game runs or while another copy of the mod is installed.
- `test` builds the developer build and runs one suite in the game on the desktop, with a private BepInEx folder, a
  new save folder, and only TubeKit and the mod. The player's own plugins, settings, saves, and log are never read or
  changed. It refuses while the game runs, ends only the game it started, and exits 0 only when every check passed.
  Results, pictures, and logs go to `selftest_out`. `--keep` leaves the game open, `--also <mod>` adds another mod.
- `package` builds the release and writes `dist\<namespace>-<name>-<version>.zip`, where the namespace is `tubekit.json`'s
  `namespace`, else its `author`. It refuses a zip the Mods page would
  refuse, a DLL that does not match `tubekit.json`, a file of the game, BepInEx, RETUBED, or TubeKit, a cache, or
  converted content that is not the author's own.
- Exit status: 0 done or passed, 1 failed or refused, 2 a setup problem, such as no RETUBED or the game running.
- `content` starts the game on the desktop and lists the IDs a mod names, one page per kind, and `content.json`:
  items (with each round's caliber, each magazine's fit, calibers, and capacity, and each gun's calibers and fits),
  calibers with their loads, magazine fits with their magazines and guns, VendO folders, levels, mount types,
  surfaces, sound classes, attachment types and features, and game modes. With `--sounds` it starts the game with sound
  and lists every game sound too. The pages describe the author's own game: never publish them.
- `templates --ids <ID>,<ID>` (or `--for <package folder>`) starts the game on the desktop and writes a template sheet
  of each template ([TEMPLATE_SHEET.md](TEMPLATE_SHEET.md)). `hands` writes the hand sheet
  ([HAND_SHEET.md](HAND_SHEET.md)). With `--item-sheets`, both also write the item sheet of each item they read, in the
  same start of the game.
- `items --ids <ID>,<ID>` (or `--for <package folder>`) starts the game on the desktop and writes the item sheet of each
  game item: its objects, each renderer's mesh with its UVs, each material by its name with its shader, and each base
  map as a picture ([ITEM_SHEET.md](ITEM_SHEET.md)). Skins name materials, and game parts name part paths, from it. In a
  Unity project it goes to `UserSettings\TubeKit\items`. It holds the game's art: `package` and **Make Zip** refuse
  every file of it. Never publish it.
- `sounds <sounds.json>` checks a sound replacement file offline, with TubeKit's own messages.
- `kit-install` and `kit-package` are for TubeKit's own repository: they install TubeKit into RETUBED, or make its
  players' zip.

TubeKit's `tools\README.md` has every option.

### Convert first-game content

`tubekit_py` is in `$TK\python`. Set `$env:PYTHONPATH = "$TK\python"`, then:

```powershell
& $py -m tubekit_py inspect <mod folder, zip, or .deli>
& $py -m tubekit_py convert recipe.json --out items
& $py -m tubekit_py verify items
& $py -m tubekit_py find-h3vr
```

See [PORTING_H3VR.md](PORTING_H3VR.md).
### Logs

- `$R\recompdata\mods\BepInEx\LogOutput.log`: BepInEx's log of the last start, with every mod's lines.
- `$R\recompdata\logs\game\player_<date>_<time>.log`: the game's own log, one per start.
- The console window shows the same lines live. For Debug lines, set `LogLevels = All` in
  `$R\recompdata\mods\BepInEx\config\BepInEx.cfg`.

## Folders a mod uses at run time

| Property | Folder | Holds |
| --- | --- | --- |
| `mod.Paths.PluginFolder` | `BepInEx\plugins\<folder>` | The DLL and what ships beside it. Replaced on update, deleted on uninstall. Never write here. |
| `mod.Paths.CacheFolder` | `BepInEx\cache\<FolderName>` | What the mod can make again, such as converted content and drawn pictures. |
| `mod.Paths.DataFolder` | `BepInEx\config\<FolderName>` | Files a player edits. |
| `mod.Paths.ConfigFile` | `BepInEx\config\<GUID>.cfg` | The mod's BepInEx settings. |

## Reading a feature

```csharp
// compile: page
var page = mod.Settings.AddPage("My Mod");
if (!page.Status.IsAvailable)
    mod.Log.Info("The settings page is not shown: " + page.Status.Reason);
TubeFeatures.Vendo.Changed += f => mod.Log.Debug("VendO support: " + f);
```

States: `Waiting` (not decided yet, such as before the game's content is up), `Available`, `Unavailable` (with a
reason), `Off` (turned off by the mod or by `AvailableWhen`), and `NotImplemented`. `Changed` is raised on the main
thread.

## Before you call a mod done

1. `tubekit.py build --release` has 0 errors and 0 warnings.
2. The mod has `[BepInDependency(TubeKitInfo.Guid, "<minimum>")]`, and that TubeKit has every call it makes.
3. The log of a start has no error or warning line from the mod, and one clear line for each thing a player must know.
4. Every handle the mod depends on is checked through `Status`, and the mod still starts when one is unavailable.
5. Every game patch goes through `TryPatch`, in its own file, and was looked up with gameapi on the current game build.
   A compiler-made target is found by shape.
6. Every renderer has a material on a game shader or a shader of the mod's own bundle, so nothing draws pink. A level's
   ground is on a layer the player walks on.
7. `test.cmd` (`tubekit.py test`) passes on the desktop, and the mod was tried once in a headset.
8. `tubekit.py package` passes. The zip holds no game file, no cache, and no self-test.
9. Content IDs, scene IDs, config sections, and cache folder names are the same as in the last release.
10. Player text follows the style rule above. The README says what the mod needs, how to install it, and what it does.

## TubeKit for Unity

- A Unity 6000.3.3f1 editor package (URP 17.3), `unity\com.retubed.tubekit` in TubeKit's folder. It makes item mods
  from prefabs with no code: props, rail attachments, and rounds, magazines, and guns on a game template, with the
  hands shaped on their grips in the Scene view. It writes an
  item package, a generated plugin, and `tubekit.json`, and runs TubeKit's tools with RETUBED's Python. Guide:
  [UNITY.md](UNITY.md).
- Start: `tubekit.py unity-new <project> --name "My Mod"`, open the project, **TubeKit > Set Up Project** (a first mod
  named My Mod with three sample items), choose the RETUBED folder in the TubeKit window.
- An existing project gets the package from **Window > Package Manager > + > Install package from disk...**, the
  `package.json` of `unity\com.retubed.tubekit` in TubeKit's folder in RETUBED. Never copy it into `Assets`. A project
  with its own copy gets a checklist line and **Use RETUBED's Copy** (`tubekit.py unity-use`). The build reads the code
  templates beside the scripts that run: `TubeKit for Unity is missing <file> in <folder>.` names a missing one.
- Proven on the desktop: Unity-made props, rail attachments, a rail light with a switch, and converted first-game rail
  mounts pass their `items` test. Rounds, magazines, and guns on a template pass TubeKit's own test. Nothing is proven
  in a headset.
- Nothing of the game goes into the project. Game items, surfaces, mount types, and VendO folders are IDs. **TubeKit >
  Refresh Game Content List** fills the search lists from the author's own game.

| Menu | Does |
| --- | --- |
| TubeKit > TubeKit Window | The profile, the checklist, the items, the problems, Build (Build, Build and Install, Make Zip), Check, Test in Game with its pictures, the output |
| TubeKit > Set Up Project | URP asset, linear color, the first mod in `Assets\<name>` (`Sample Mod` without `--name`) |
| TubeKit > Import > Item Package..., H3VR Mod... | A package, or a first-game mod through the converter, as prefabs. H3VR Mod takes Grab Points Copy and Rail Sounds From for every item |
| TubeKit > VendO Picture | The picture camera: Side, Three Quarter, Free, Take Picture |
| TubeKit > Refresh Game Content List, Check Selected Item | As named |
| TubeKit > Documentation, Unity Manual | Open `docs\weenies\README.md` (TubeKit 4 Weenies) and `docs\UNITY.md` |
| GameObject > TubeKit > Prop, Rail Attachment, Rail Light | A working item around the selected model, or of Unity's shapes |
| GameObject > TubeKit > Pistol, Rifle, Magazine, Round (also TubeKit > Create) | A gun on `G17Gen3` or `M4A1`, a magazine on `GPistol_9mm_17rd_Magazine`, or a round on `Round_9x19mm_FMJ_115gr`, of Unity's shapes in the template's frame |
| GameObject > TubeKit > Gloves (also TubeKit > Create) | A glove skin on `Gloves_Tactical_1`, with a base map of colored squares beside the prefab to paint over |
| GameObject > TubeKit > Knife (also TubeKit > Create) | A knife on `KitchenKnife` of shapes that works as it comes, its Blade on the template's blade |
| GameObject > TubeKit > Muzzle Device (also TubeKit > Create) | A flash hider on `MuzzleDevice_A2FlashHider` of shapes that works as it comes, its root the end of the thread |
| GameObject > TubeKit > Skin (also TubeKit > Create) | A prefab of its own with TubeKit Skin for `G17Gen3`, listed with the items. Read Item fills its Materials |
| GameObject > TubeKit > Game Part | A child of the selected object of an item with TubeKit Game Part, the whole `G17Gen3` to start |
| Make Sheets, in the TubeKit window and the kind's inspector | `tubekit.py templates --item-sheets` for the templates the mod's items name. The Scene view then draws each template behind the model, its real model from the item sheet |
| Read Item, in the TubeKit Skin and TubeKit Game Part inspectors | `tubekit.py items` for the items they name, into `UserSettings\TubeKit\items` (the item sheet: meshes, materials, base map pictures). Never into Assets, never shipped |
| Assets > Create > TubeKit > Mod Profile | A profile: one mod, one DLL, one zip |

| Component (Add Component > TubeKit) | Fields as the inspector names them |
| --- | --- |
| TubeKit Item, on the root | ID, Display Name, Kind (Prop, Attachment), Content ID, Mass, Override Recoil Mass, Recoil Mass, Drag, Angular Drag, Gravity, Kinematic, Default Surface, Grabbable, Distance Grab, Distance Grab While Kinematic, Two Handed, Hover Volume, Pull To Palm, Impact Sound, Attach Sound, Detach Sound. Attachment: Kind (Other, Laser Light, Optic, Grip, Muzzle), Mounts, Auto Rail Footprint, Rail From, Rail To, Allow Direct Grab, Rail Sounds From. VendO: Listed, Name, Type, Folders, Related, Description, Icon |
| TubeKit Attach Point | None. Its transform: y out of the mount, z along it |
| TubeKit Mount Sensor | None. Its Box Colliders are the trigger |
| TubeKit Grab Point, on an empty child of a prop or an attachment | Point Name, Copy From, Copy Point, Shape, Edge Length, Slide, Near Only, Hands, Distance Multiplier, Copies Around, Copies Axis, and the button Shape Hands. On a round, a magazine, or a gun it is left out, and its inspector offers Replace With Hand Shapes and, on a gun, Replace With Fore Grip Point or Replace With Main Grip Point. On a glove skin it offers Remove Grab Point |
| TubeKit Surface | Surface, for the colliders on its GameObject |
| TubeKit Toggle, on the root | Toggle Name, Button (Secondary, Primary, Trigger), Starts On, Works While Attached, Max Press, Sound On, Sound Off |
| TubeKit Show When | Toggle Name: the part shows only while that toggle is on |
| TubeKit Round, on the root | Template, Caliber, Mass, Live Nodes, Spent Nodes, Projectiles, Velocity, Velocity Scale, Pressure Scale, Recoil Scale, Spread, Inaccuracy, Own Projectile (Mass, Diameter, Length, Damage Scale, Drag Scale), In Loot, then the Template Sheet group and the button Shape Hands |
| TubeKit Magazine, on the root | Template, Fit, Mass, Capacity, Visible Rounds, Hide Template (Auto, Body, All, None, Listed), Hide Template Names, Follower, Spring, Own Stack (Spacing, Straight, Curve, Curve Radius, Per Round Position, Per Round Rotation, Top Steps), Colliders (Auto, Nodes, Template), Calibers, In Loot, Preview Rounds with Rounds (draws the rounds in the Scene view where the game puts them, for that many loaded. The author's own view, never exported. Needs a template sheet of TubeKit 1.2.0), then the Template Sheet group and the button Shape Hands |
| TubeKit Firearm, on the root | Template, Mass, Hide Template (All, Bound, Listed), Hide Template Names, Colliders, Slide Travel, Recoil Factor, Inaccuracy MOA, Shot Sound From, Keep Tags, Calibers, Fits, Muzzle Mounts (Takes No Muzzle Device, one checkbox per game muzzle mount type by its shown name, the template's marked `(template's)`, Template's to clear the choice, Muzzle Thread Length), Hands (one row per control of the template: As the template, Either hand, Left hand only, Right hand only, No hand), Parts and Points with Add Point, then the Template Sheet group and the button Shape Hands |
| TubeKit Mount Cover, on a child of a gun | Mount (Muzzle, Rail), Rail Name (for Rail), While Mounted (Hide, Show). The object and everything under it hide while something is on the mount, or show only then. Its colliders stay. Needs TubeKit Version 1.2.0 |
| TubeKit Gloves, on the root | Template (a game glove), Base Map, Normal Map, Packed Map, Tint, Normal Strength, Mass (the pickup object's). The Hand Sheet group draws the skin on the template's hands and has Write UV Layout. Children with meshes draw the pickup object. Needs TubeKit Version 1.1.0 |
| TubeKit Melee, on the root | Template (a game melee item), Mass, Colliders, Blunt Damage, each value off for the template's. TubeKit Blade on a child: Blade (the template's blade index), Length, Width, Sharpness, Colliders From This Node. A TubeKit Point with Main Grip moves the grab points. Needs the TubeKit that reads format 10 |
| TubeKit Muzzle Device, on the root | Template (a game muzzle device), Mass, Colliders, Suppressed, Flash Suppression, Smoke Suppression, Inaccuracy, each value off for the template's. A TubeKit Point with Muzzle moves where the shot leaves, one with Rail and a Rail Name moves the template's mount of that name, and a TubeKit Mount on a child adds a rail of its own. Needs the TubeKit that reads format 10 |
| TubeKit Skin, on the root of a prefab of its own (no TubeKit Item) | ID, Name, Items (game items), the Item Sheet group with Read Item, Materials (filled from the item sheet: Material, Mode Overlay or Replace, Base Map, Normal Map, Packed Map for Replace only, Tint, Normal Strength), Add Material. Preview, Write UV Layout (one picture per base map in UserSettings\TubeKit). A Base Map that is mostly the game's own texture is an error. Needs TubeKit Version 1.2.0 |
| TubeKit Game Part, on a child node with no mesh of its own | Item, Part (from the item sheet, Whole item first), Colliders, the Item Sheet group with Read Item. The Scene view draws the real part from the item sheet. Needs TubeKit Version 1.2.0 |
| TubeKit Part, on a gun's part | Role (Frame, Slide, Bolt, Barrel, Trigger, Hammer, Safety, Selector, Slide Stop, Magazine Catch, Charging Handle, Dust Cover, Stock, Recoil Spring, Extractor, Bolt Handle, Latch, Ejector, Breech Block, Cylinder, Crane, Action Lock, Pump, Object Name), Object Name, Pivot (on: the template's part turns about the node's origin, for a model of its own layout or a converted gun. Not shown for Slide, Bolt, Barrel, Breech Block, Cylinder, Crane), Own Motion (Trigger, Hammer, Safety, Selector, Slide Stop, and Magazine Catch only) with Type (Rotation, Linear), Axis (X, Y, Z), and one field per position of the role, named with its unit, such as Rest (°) (Trigger: Rest, Pulled. Hammer: Down, Back. Safety: Fire, Safe. Selector: Safe, Semi, Burst, Auto. Slide Stop: Down, Up. Magazine Catch: Rest, Pressed), in degrees or meters from the node's modeled pose. With a sheet, a line says how the template moves the part, such as `Template: turns 11° about X from safe to fire.` Needs TubeKit Version 1.2.0 |
| TubeKit Point, on an empty child of a gun | Role (Muzzle, Action, Main Grip, Fore Grip, Stock, Rail, Well, Well Entry), Hold (Fore Grip: 1 the template's fore grip, 2 to 9 extra holds of its kind, `firearm.points.foreGrip2` and on, TubeKit 1.4.0), Rail Name. Rail with Own Rail: a rail the template does not have, with Rail Length and Mount Type. On other items, Muzzle, Magazine, and Ejection are kept and unused |
| TubeKit Hand Shapes, on a grab point's GameObject or a child of a round, magazine, or gun | Grip (named Grab Point before 1.2.0. The serialized field and the package key stay `grabPoint`. Empty on a prop or an attachment, else the template's grab point, chosen from the hand sheet's list, the main grip marked `(main grip)`) with Add Another Grip (makes hand shapes for a grab point that has none yet), then the tool: Read Hands, Right, Left, Both, Model (Gloves Worn, Bare Hand, a glove read), See Through, Joint Limits, Pulled Trigger (on a gun's grip with a trigger state, on by default), Palmed Magazine (on a magazine's palm grip: Yours, Template's, or Off), Sliders Change, Shapes (Main with Game or Open Hand and Reset, Move Grip to Hand beside a line when Main's wrist is 2 cm or 20 degrees off its grip, each state with a preview slider, follows, own, or game's, Own or Reset, an options button per row with Copy Pose, Paste Pose, and Reset Both Hands, and Same as Main for the marked state), Fingers (Curl, Spread, Wrap per finger and for the Hand), Mirror to Left or Right, Mirror All to Left or Right, Changes. Added by Shape Hands on a grab point's inspector, or by the button Shape Hands at the end of TubeKit Round, TubeKit Magazine, or TubeKit Firearm (also in the component's menu) |

A value of these kinds that the template supplies has a switch: off, the template's value holds. TubeKit Item keeps ID,
Display Name, Content ID, Default Surface, and the VendO group. The profile's TubeKit Version must be 1.0.0 or newer.

| Profile field | Rule |
| --- | --- |
| GUID, Mod Name, Version, Author, Description | As `tubekit.json`. A zip needs a Description and a Mod Name of A to Z, digits, and spaces |
| Zip Namespace, Assembly Name | Empty: the author, and the name in letters and digits. The zip installs into `plugins\<namespace>-<Name>`, Build and Install into `plugins\<Assembly Name>`. Keep one installed |
| Code | Generated (no code), or Own Source with a Source Folder of `.cs` files outside `Assets` and a Test Suite (empty: the only suite) |
| Extra Files | Files shipped beside the DLL |
| Definitions | Calibers and magazine fits of the mod's own: Kind, ID, Display Name, Template, Content ID. Items name one as `own:<ID>` |
| VendO Buttons | Buttons on the VendO's main page, Generated code only: Id, Name, Color, Picture (PNG or JPG, 1024 x 256), Opens (Item or Folder), Item (one of the profile's listed items), Folder (as an item's VendO folders), Sandbox Only (checked by default: sandbox levels only. Unchecked: every VendO) |
| Sound Replacements | The game's sounds replaced: Sound (`event:/...` or an ID in braces, with a search list from the content list), Clips (one at random), Items (comma list: `own:<ID>`, a game item, a content ID), Mode (Replace, Layer, Mute), Loop (Auto, Loop, Once), Volume and Pitch (lowest, highest), Levels, Surfaces, Line, Priority. Written to `items\sounds.json`. A mod of sound replacements alone needs no item. TubeKit Version 1.0.0 or newer |
| Converted Items Are Mine | On only when converted items are the author's own work |

Rules the checks hold:

1. One TubeKit Item per prefab, on the root. The root's scale is 1. Its position and rotation are ignored.
2. Every active child is a part. Part names are unique. Inactive and `EditorOnly` objects are left out.
3. A mesh needs a Mesh Renderer with one material per submesh, on URP Lit, Simple Lit, Unlit, or TubeKit/Item Preview.
   No skinned meshes.
4. Colliders: box, sphere, capsule, or convex mesh. Is Trigger only on a mount sensor.
5. Lights: Spot or Point, shining along the part's z axis.
6. A grab point's GameObject is empty with a scale of 1, and names a game item in Copy From. TubeKit Grab Point is for
   props and attachments: a round, a magazine, or a gun keeps the template's grab points, and one there is left out with
   a warning whose fixes replace it with TubeKit Hand Shapes or, on a gun, a TubeKit Point of Role Fore Grip or Main Grip.
   The GameObject and its children stay. A glove skin has no grab points: its fix is Remove Grab Point.
7. A toggle is on the root. Show When names one of its toggles and is not on the root. Use Secondary or Trigger on an
   attachment.
8. An attachment has an attach point and a mount sensor with a Box Collider near it.
9. An Icon is 1024 x 512, or empty for a drawn one.
10. Rigidbody, layers, audio sources, animators, particle systems, and other scripts are left out with a note.
11. A round, a magazine, or a gun has one kind's component on the root and a Template. A gun's template is a
    self-loading gun, a pump gun, a bolt action, a break action, a rolling block, or a revolver, each with roles of its
    own. A TubeKit Part is on a gun's child, not on the root or under another part. Each point Role
    is on one child. An `own:<ID>` is in the profile's Definitions.

In a level scene, two things an item may not have are exported: a Skinned Mesh Renderer is baked in its scene pose (it
does not move, and a Mesh Collider beside it of the same mesh takes the pose), and a Unity Terrain becomes meshes of its
shape, holes, Mesh Colliders with a surface per terrain layer, and trees, drawn in one material (TubeKit Terrain's
Ground Material, else the first layer's). Painted layers are never drawn blended, and grass is left out: tell an
author to use one ground texture and meshes for paths. TubeKit Terrain is optional: Mesh Detail (Full, Half, Quarter),
Ground Material, Tint From Layers (the layers' colors as vertex colors), Surfaces, Trees. Limits: 1,500,000 terrain triangles, 16 terrains, 2,000 trees. See
[UNITY.md](UNITY.md#terrain).

What to tell an author:

- Start a new item from **GameObject > TubeKit**, never from an empty GameObject.
- Fix every error in the TubeKit window's Problems list. A click selects the object. Use the fix button where there is
  one.
- Press **Check** before a build. It runs the game's own reader on the package.
- Press **Test in Game** with the game closed. The suite `items` spawns, rests, rails, and switches every listed item,
  fires every gun (three shots, three cases, held still, a short automatic pull where it has one), feeds every
  magazine (its capacity, seated, two shots, out again), and fires every round (a projectile faster than 0 m/s, and
  Velocity or Velocity Scale within 5 % of the template round's from the same gun). It checks that each node with a
  game part draws it, and spawns each game item a skin names and checks that its materials draw the skin. It takes
  pictures as the game draws each (`selftest_out\items\items_<ID>.png`, `_mounted`, `_<toggle>_on`, `_fired`, and
  `items_<item>_<skin ID>.png`). Read the FAIL lines and look at the pictures. The suite's code is
  `src\SelfTestItems.cs` and `src\SelfTestGuns.cs` in the build folder (`SelfTestSkins.cs` and `SelfTestGameParts.cs`
  for skins and game parts): an example of the test calls.
- For a round, a magazine, or a gun, press **Make Sheets** first and build the model around the template the Scene view
  draws.
- For hand shapes, press **Shape Hands** on the grab point (a prop or an attachment) or at the end of the kind's
  component (a round, a magazine, or a gun), then **Read Hands**, then shape with the sliders, rings, fingertip dots,
  the wrist square, and Wrap, and **Mirror All to Left**. A state marked follows takes the main shape's changes. For a
  control the item does not have, mark its state and press **Same as Main**: the state gets a shape of its own equal
  to Main on the fingers it moves, for the hands shown, so the hand stays still when the game plays it. **Reset** makes
  it follow again. A row's options button copies a shape's drawn hand (**Copy Pose**) and pastes it on another shape of
  any grip or item (**Paste Pose**), the hand sitting on the target grip as it sat on its own, for the same hand only. The hand has one place on a grip: on a grip with states, a move of the wrist changes every pose,
  and the box **Moving the hand** says so, with a box to tick before **OK**, **Do not remind me again in this
  project**, and **Undo**. The game holds an item at its grip, not at the hand, so never place a hand far off its grip
  by the wrist: move the grip (a gun's TubeKit Point of Role Main Grip or Fore Grip, a prop's or a foregrip's TubeKit
  Grab Point). When Main's wrist is 2 cm or 20 degrees off, a line says so, such as `The right hand is moved 30 cm off
  its grip.`, and **Move Grip to Hand** moves the grip to the hand, keeping the hand where it is drawn. On a magazine's
  palm grip (`_MagPalm_Grab`), **Palmed Magazine** draws the second magazine the game puts in the same hand, at the
  hand sheet's palming points (`palm` in [HAND_SHEET.md](HAND_SHEET.md)). Its place is the template's and cannot be
  moved yet. A change of **Grip** that would leave poses behind asks first, with **Add Another Grip**,
  **Cancel**, and **Change Anyway**. Hand shapes whose Grip was changed with their poses on them get one warning with
  **Set Grip to ...**. While `TRIGGER_PRESS` (a bolt action's `TRIGGER`) is previewed or marked, the Scene view draws
  the gun's own trigger pulled, so the finger has it to lie on, and Wrap closes on it. A trigger node with Own Motion on
  is drawn by its own motion, Rest to Pulled, and needs no sheet. Any other node is drawn from the template sheet's
  `firearm.motions`. **Pulled Trigger** turns it off. Nothing of the model moves or is exported. The profile's TubeKit
  Version must be 1.0.0 or newer. The `items` suite then shows each hand with changes on each shaped grip in
  the Hub, checks it is on the grip, and pictures it from both sides and in each state of its own
  (`items_<ID>_<grab point>_<hand>_from_right.png`, `_from_left`, `_<state>`), before the other checks. Its code is
  `src\SelfTestHands.cs`. No new states, no finger tracking, and nothing of the game's hand ships: the hand sheet stays
  in `UserSettings\TubeKit\hands`. See [UNITY.md](UNITY.md#hand-shapes).
- For an unattended run: `Unity.exe -batchmode -projectPath <project> -executeMethod
  TubeKit.Unity.Editor.TubeKitCommandLine.Run -tubekitProfile <profile> -tubekitStep check|export|build|install|zip|test`.
- For behavior beyond the components, set Code to Own Source and write C# as the recipes show. Do not add MonoBehaviours
  to the item: they are left out.
- For a converted first-game mod, set Grab Points Copy and Rail Sounds From at the import, or add them by hand after.
  Ship it only when it is the author's own.
- Attach `build.log` from `<project>\TubeKitBuild\<Assembly Name>` to a bug report.

## If you knew H3VR

TubeKit is BepInEx 5, with config files and HarmonyX as in the first game. The game's code is different, so no
first-game plugin runs as it is. Item registration is the Vendo module. A settings panel is a Settings page. Custom
sandbox maps are the Levels module. Content from first-game asset bundles comes through an item package made by
`tubekit_py`. See [PORTING_H3VR.md](PORTING_H3VR.md).
