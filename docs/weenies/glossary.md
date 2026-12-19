# Glossary

Every word these pages use that you may not know, in one plain sentence each.

## The game and RETUBED

| Word | What it means |
| --- | --- |
| H3VR | The first game, Hot Dogs, Horseshoes and Hand Grenades, on PC. Its mods do not run in H3VR2. |
| H3VR2 | The game RETUBED runs, first made for the Quest. |
| RETUBED | The PC VR rebuild of H3VR2. Its window starts the game and has the Mods page. |
| Game build | The version of the game itself, such as v200599. A mod made for one game build may need an update after the next. |
| Mods page | The page of the RETUBED window where players turn mods on and off and install them. |
| The Hub | The game's home level, where the game starts. |
| Sandbox level | A level for trying items out, such as the Indoor Range. Its VendO lists mod items. |
| Indoor Range | One of the game's sandbox levels, with a VendO and targets. TubeKit's tests run there. |
| The Facility | The game's campaign of levels you fight through, started from a panel in the Hub. |
| VendO | The game's vending machine. Its screen starts on VENDOS, a page of app buttons: SPAWNR, HIFIVR, CONFIGUR, WIENRPEDIA, and RECYCLR. |
| SPAWNR | The VendO's item spawner app, the first button on its screen. It lists items in folders and spawns them. |
| Tools and Toys | A folder of SPAWNR. Your items go there unless you choose another folder. |
| Spawn | To make an item appear in the level, such as with the VendO's **Spawn** button. |
| ConfiguR | The VendO's settings app, drawn CONFIGUR on its button. TubeKit's code and reference call it ConfiguR. Mods can add pages to it. |
| Wrist menu | The menu on the player's wrist. Its MODS tab shows the mods' settings pages. |
| InVentO | The game's inventory of the items a player keeps. |
| RecyclR | The game's machine that takes an item back and pays out part of its price. |
| Meat, Mustard, Metal | The three resources the VendOs of the Hub and the Facility charge for items. |
| Money | What a Facility campaign's loadouts are paid with. |
| Chip | How an item turns up, by chance, in a VendO of a Facility run. |

## Mods

| Word | What it means |
| --- | --- |
| Mod | A file that adds something to the game or changes it. |
| BepInEx | The program that loads mods into the game. RETUBED downloads it when you turn mods on. |
| Plugin | One mod in the form BepInEx loads: a `.dll` file. |
| `.dll` | A file of compiled code. A plugin is one. |
| Library | A mod other mods use, such as TubeKit. Players install it once. |
| TubeKit | The library these pages are about, with its tools and TubeKit for Unity. |
| TubeKit for Unity | TubeKit's part for the Unity editor: the TubeKit menu, the TubeKit window, and the components. |
| Zip | One file that holds other files, packed. Players install mods as zips on the Mods page. |
| GUID | A mod's ID for BepInEx, such as `yourname.railkit`. It never changes once the mod is released. |
| Content ID | The full ID of an item, folder, or level in the game, such as `extref://yourname.railkit/Item/Crate`. |
| ID | The short name the game and saves know a thing by. On an item: letters, digits, and underscores, such as `Crate`. |
| Display name | The name the game shows for an item. |
| `LogOutput.log` | BepInEx's log of the last start of the game, in `C:\RETUBED\recompdata\mods\BepInEx`. Every mod writes its lines there. |
| Console window | The window BepInEx opens beside the game. It shows the log as the game runs. |
| Item package | Your items written as data, `items\items.json` and its files, which TubeKit reads in the game to build them. |
| Sound name | The game's name for one of its sounds, starting with `event:/`. The game's sound system calls a sound an event. |
| `sounds.json` | The file in your mod that says which of the game's sounds to replace, and with which files. TubeKit reads it by itself. |
| Sound names switch | `LogSoundNames` in TubeKit's settings file, `retubed.tubekit.cfg`. On, the game writes each sound's name into `LogOutput.log` as it plays. |
| WAV, OGG | Two kinds of sound file a mod can ship. WAV is plain and large, OGG is smaller. |
| Self-test | A test of your mod that runs in the game on the desktop, without a headset. **Test in Game** runs one. |
| Suite | One named set of a self-test's checks. A mod made in Unity has the suite `items`. |
| Game content list | The IDs of the game's items, folders, surfaces, and mount types, read from your own game into your Unity project. |
| MeatKit | The Unity kit for making mods for the first game, H3VR. |
| C# | The programming language mods are written in. |

## Unity

| Word | What it means |
| --- | --- |
| Unity | The program games and their items are made in. TubeKit uses version 6000.3.3f1. |
| Unity Hub | The program that installs Unity's versions and opens your projects. |
| Project | A folder Unity works in. Its `Assets` folder holds everything you make. |
| URP | Unity's Universal Render Pipeline: the way of drawing the game uses. **Set Up Project** sets it in your project. |
| Scene | The space you place objects in to look at them. |
| Hierarchy | Unity's list, on the left, of what is in the open scene. |
| Scene view | Unity's view, in the middle, of the scene in 3D. |
| Inspector | Unity's panel, on the right, with the settings of what you selected. |
| Project window | Unity's panel, at the bottom, with the files of your project. |
| GameObject | One object in Unity: a model, a light, an empty point, or a group of them. |
| Component | A part of a GameObject with settings of its own, such as a collider or a TubeKit Item. |
| Prefab | A GameObject saved as a file, with everything on it. Each item of your mod is one. |
| Copy of a prefab | A prefab placed in a scene, which Unity calls a prefab instance. Its name is blue in the Hierarchy. Changes to it stay on the copy until **Apply to Prefab**. |
| Collider | The shape the game feels for an object: what hands find and bullets hit. |
| Material | How a surface looks: its color, texture, and shine. |

## TubeKit for Unity

| Word | What it means |
| --- | --- |
| TubeKit window | TubeKit's window in Unity, where you build, check, and test a mod. See [A tour of the TubeKit window](start-tubekit-window.md). |
| Profile | The file that holds one mod: its name, author, version, and its items. |
| Build folder | The folder where TubeKit writes your mod at each build: `TubeKitBuild\<Assembly Name>` in your project. |
| Prop | An item to pick up, carry, and throw. |
| Attachment | An item that goes on a mount, such as a flashlight on a gun's rail. |
| Mount | A place on a gun that takes an attachment, such as a Picatinny rail. |
| Attach point | The point of an attachment that sits on the mount. |
| Mount sensor | The box around an attachment's foot that finds a mount. |
| Grab point | A place a hand holds an item. |
| Starter | An item TubeKit makes for you to start from, such as **GameObject > TubeKit > Prop**. |
| Template | The game's own gun, magazine, or round that yours is made from. The game's code runs it with your look and numbers. |
| Template sheet | Where a template's parts and points are, read from your own game by **Make Sheets**. |
| Hand sheet | The game's hand, read from your own game by **Read Hands**, so Unity can draw it. |
| Caliber | The kind of round a gun and a magazine take. |
| Magazine fit | The kind of magazine a gun takes. |
| Surface | What a collider is made of for the game, such as steel, which decides how bullets and impacts treat it. |

## Next

- [The index](README.md): every page.
- [What TubeKit is](start-what-is-tubekit.md): where to start.
