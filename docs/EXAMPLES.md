# Example mods

Two places to learn from real code: the project template and a large mod.

## The template

TubeKit's `template` folder is the start of every new mod in C#. [Your first code mod](weenies/code-first-mod.md) walks through it. A mod
made in the Unity editor starts from `tubekit.py unity-new` instead, and its first mod holds a box, a rail cover, and a
rail light, each tested in the game by Test in Game. See [UNITY.md](UNITY.md).

| File | Look at |
| --- | --- |
| `tubekit.json` | The one place for the GUID, name, version, author, description, and the RETUBED folder. |
| `build.cmd`, `test.cmd`, `package.cmd`, `tools.cmd` | One command each to build and install, test on the desktop, and make the players' zip. |
| `src\MyMod.cs` | `[BepInDependency(TubeKitInfo.Guid, ModInfo.TubeKit)]`, `TubeMod.Register`, and a settings page. |
| `src\SelfTestMyMod.cs` | One self-test suite, `main`, left out of the release build. |
| `MyMod.csproj` | The same build for Visual Studio and the .NET SDK. |

## F45-Redux

[F45-Redux](https://github.com/TimBuckrue/F45-Redux) brings two levels of the first game, a clay thrower, and six
flashlight attachments to H3VR2's sandbox. It converts them from the player's own copy of H3VR at first start. It is
MIT licensed. TubeKit's modules were lifted out of it, so its code shows what each module does underneath. F45-Redux
itself moves onto TubeKit piece by piece, so today it still does each part by hand.

| Its files | What they show | TubeKit's module today |
| --- | --- | --- |
| [src/Plugin.cs](https://github.com/TimBuckrue/F45-Redux/blob/main/src/Plugin.cs), [src/Rename.cs](https://github.com/TimBuckrue/F45-Redux/blob/main/src/Rename.cs) | Start-up, config sections moved and cleaned, a mod renamed without players losing settings or caches | Core, Settings (`MoveSection`, `RemoveOrphanedEntries`, `AdoptConfigFile`) |
| [src/Graphics.cs](https://github.com/TimBuckrue/F45-Redux/blob/main/src/Graphics.cs) | A ConfiguR page built by hand, dimmed rows, keeping its tab after RETUBED's | Settings |
| [src/Registration.cs](https://github.com/TimBuckrue/F45-Redux/blob/main/src/Registration.cs), [src/Patches.cs](https://github.com/TimBuckrue/F45-Redux/blob/main/src/Patches.cs) | Levels listed after each content initialization, added to an open panel, the grid text | Levels |
| [src/LevelBuilder.cs](https://github.com/TimBuckrue/F45-Redux/blob/main/src/LevelBuilder.cs) | Building a level in slices behind a black view, stripping the base scene, failing back to the Hub | Levels |
| [src/BuildingTile.cs](https://github.com/TimBuckrue/F45-Redux/blob/main/src/BuildingTile.cs) | The placeholder tile in the sandbox panel | Levels (`ShowPreparingTile`) |
| [src/VendoFlinger.cs](https://github.com/TimBuckrue/F45-Redux/blob/main/src/VendoFlinger.cs), [src/VendoLights.cs](https://github.com/TimBuckrue/F45-Redux/blob/main/src/VendoLights.cs) | VendO items without a prefab, spawning, placement in front of the VendO, Clear Everything, drawn pictures, a renamed folder | Vendo |
| [src/Lights.cs](https://github.com/TimBuckrue/F45-Redux/blob/main/src/Lights.cs), [src/Grab.cs](https://github.com/TimBuckrue/F45-Redux/blob/main/src/Grab.cs), [src/Grips.cs](https://github.com/TimBuckrue/F45-Redux/blob/main/src/Grips.cs) | Items built from scratch with the game's components, rail attachments, grab points copied from game items, distance grabs | Items |
| [src/Materials.cs](https://github.com/TimBuckrue/F45-Redux/blob/main/src/Materials.cs), [src/Wav.cs](https://github.com/TimBuckrue/F45-Redux/blob/main/src/Wav.cs) | Materials on the game's standard shader, sounds from WAV files | Items (`GameMaterial`, `LoadWav`) |
| [src/GameShaders.cs](https://github.com/TimBuckrue/F45-Redux/blob/main/src/GameShaders.cs), [src/Shading.cs](https://github.com/TimBuckrue/F45-Redux/blob/main/src/Shading.cs) | Finding the game's shaders, loading and checking its own shader bundle | Bundles |
| [shaders_project/Assets/Editor/F45BundleBuilder.cs](https://github.com/TimBuckrue/F45-Redux/blob/main/shaders_project/Assets/Editor/F45BundleBuilder.cs) | Building a shader bundle in batch mode and counting the variants each pass keeps | Bundles (built in Unity) |
| [src/FirstRun.cs](https://github.com/TimBuckrue/F45-Redux/blob/main/src/FirstRun.cs), [src/Converter.cs](https://github.com/TimBuckrue/F45-Redux/blob/main/src/Converter.cs), [src/ProgressRelay.cs](https://github.com/TimBuckrue/F45-Redux/blob/main/src/ProgressRelay.cs), [src/CacheStore.cs](https://github.com/TimBuckrue/F45-Redux/blob/main/src/CacheStore.cs) | First-start conversion in the background, progress lines, the cache, its lock, and its check | Tasks |
| [src/CacheFormat.cs](https://github.com/TimBuckrue/F45-Redux/blob/main/src/CacheFormat.cs), [src/Assets.cs](https://github.com/TimBuckrue/F45-Redux/blob/main/src/Assets.cs) | Reading converted textures, cubemaps, and meshes | Import |
| [tools/extract_f45.py](https://github.com/TimBuckrue/F45-Redux/blob/main/tools/extract_f45.py), [tools/f45x/](https://github.com/TimBuckrue/F45-Redux/tree/main/tools/f45x) | The converter: finding H3VR, reading its scenes and prefabs, meshes, textures, materials, and writing the cache | Import (`tubekit_py`) |
| [src/Autotest.cs](https://github.com/TimBuckrue/F45-Redux/blob/main/src/Autotest.cs), [src/AutotestVendo.cs](https://github.com/TimBuckrue/F45-Redux/blob/main/src/AutotestVendo.cs) | A desktop self-test: stages, checks, watchdogs, focus-pause recovery, pictures | Testing |
| [tools/build.py](https://github.com/TimBuckrue/F45-Redux/blob/main/tools/build.py), [tools/package.py](https://github.com/TimBuckrue/F45-Redux/blob/main/tools/package.py) | Building with RETUBED's compiler, and a players' zip the Mods page reads | TubeKit's tools |
| [docs/DEVELOPING.md](https://github.com/TimBuckrue/F45-Redux/blob/main/docs/DEVELOPING.md) | How it builds, packages, and tests | |

What to take from it:

- Every TubeKit call stands for code like this. Read it when you want to know what happens underneath, or when you
  need something TubeKit does not do yet.
- Content IDs, scene IDs, the config file, and the cache folder never change between releases. Players keep their
  saves, settings, and converted files.
- Everything that might fail on a player's PC says what to do in one line, and the game always runs on.

## More examples

Planned: a VendO item with a drawn picture, a ported first-game item pack, a small level, and an attachment. Until
then, every [recipe](recipes/README.md) is a complete mod file you can build. For rounds, magazines, and guns on a game
template, [gun-from-template.md](recipes/gun-from-template.md) is a whole mod with its package and a self-test that
fires it, and [Your first pistol](weenies/gun-first-pistol.md) makes the same in Unity. For the hands on an item's
grips, [hand-shapes-by-hand.md](recipes/hand-shapes-by-hand.md) writes them into a package,
[hand-shape-test.md](recipes/hand-shape-test.md) checks them in a self-test with pictures, and
[Shape the hand on a prop](weenies/hand-shape-prop.md) and [Shape the hand on a gun](weenies/hand-shape-gun.md)
shape them on the game's hand in Unity.
