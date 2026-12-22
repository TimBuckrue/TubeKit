# Example mods

Three places to learn from real code: the project template, a small mod, and a large one.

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

## ShoulderTweaks: the small one

ShoulderTweaks has two switches for a shouldered gun. **No Eye Relief** stops the game from pulling a scope to the eye
when you look through it. **No Virtual Stock** lets a shouldered gun follow the hands, where the game holds it at a set
distance from the eye. Each is one switch and one game patch, so the mod shows what almost every small mod needs:
a setting the player can change in the game, a patch kept small and safe, and a desktop self-test. It is a full
project made from TubeKit's template, MIT licensed. It will be published in a repository of its own.

| File | Look at |
| --- | --- |
| `tubekit.json` | Its GUID, name, version, author, and description. The build writes the author and description into the DLL, so it has no hand-written assembly attributes. |
| `src\Plugin.cs` | The BepInEx 5 plugin in a few lines: `[BepInPlugin(ModInfo.Guid, ModInfo.Name, ModInfo.Version)]`, the dependency on TubeKit, `TubeMod.Register`, the two patches through `mod.TryPatch`, the settings page, and the self-test under `#if !RELEASE`. It keeps each patch's `Feature` to know whether that patch is in place. |
| `src\Settings.cs` | Two config entries, `General.NoEyeRelief` and `General.NoVirtualStock`, and a ConfiguR page with a switch bound to each. `SettingChanged` keeps a plain flag in step, so the patch reads a field and not the config every frame. When a patch is not in place, its switch is dimmed (`row.Enabled = false`) and a label under the switches says it is unavailable on this game build. |
| `src\StockPatch.cs` | The virtual stock patch: a postfix that changes one value the game's method gives back, the gun's position, and leaves the rest of the method's work alone. The method still eases the stock blend the recoil reads, so a gun at the shoulder keeps the game's shouldered recoil. Its target is found by its name and its parameters. |
| `src\EyeReliefPatch.cs` | The scope patch. With `StockPatch.cs`, the only files of the players' build that know the game's code. Its target is a local function, a method the compiler made inside another method. It finds it by shape: the name parts that both the compiler's name and RETUBED's converter's name share, an instance method that returns nothing, the expected first parameter, and the rest passed by reference, and it requires exactly one match. The types are looked up by name, so the DLL is not bound to them. A prefix returns `!Settings.On`: it skips the game's check only while the switch is on, so a change works both ways at once. |
| `src\SelfTestShoulderTweaks.cs` | The suite `main` on `mod.SelfTest`. It checks that both patches are in place and that the scope lookup takes both names, then calls the game's scope check for every scope item with the switch off, with it on, and with the eye off the scope's axis. It calls the game's virtual stock method for a stand-in gun with the switch off and on, and checks that the gun stays where the hands put it and that the stock blend rises the same both ways. Then it opens the Hub's ConfiguR app, finds the page and its two switches, presses each both ways, and checks that the setting and the patch follow at once. The player's config file is never written. |
| `notes\RESEARCH.md` | How the author found the method to patch. Read it as a model for your own research with [gameapi](GAMEAPI.md). |
| `docs\DEVELOPING.md` | Its parts and commands. |

What to take from it:

- The patch is the part TubeKit cannot carry to another host. It is one small file, so a game update means one small
  fix.
- A compiler-made target is found by its shape, never by its exact name. See
  [Targets the compiler made](recipes/game-patch.md#targets-the-compiler-made).
- When the game changed and a target is gone, `TryPatch` writes one warning, that switch is dimmed with a line that
  says why, that part behaves as in the game, the other switch keeps working, and the game runs on.
- The player's switch takes effect at once, without a restart.
- The self-test checks the behavior the player sees, through the game's own code, on the desktop.
## F45-Redux: the large one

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
