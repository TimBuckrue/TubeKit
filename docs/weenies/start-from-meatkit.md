# Coming from MeatKit

What is the same as making mods for the first game, H3VR, with MeatKit and OtherLoader, and what is new.

## The same

- A Unity project with a menu of its own, **TubeKit**, and one window you build from.
- One profile per mod, with its name, author, version, and description.
- Components on a prefab: the item on the root, a sensor that finds a mount, and the point that sits on it.
- One big build button with three choices, and a line with the time of the last build.
- Errors stop a build. Warnings ask once.
- BepInEx 5 plugins, config files, and HarmonyX, as in the first game's mods.

## What is new

- **Unity 6000.3.3f1 with URP**, not Unity 5.6.
- **No game code in the project.** Nothing to import from the game. Game items, surfaces, mount types, and VendO
  folders are named by their IDs, with search lists read from your own game.
- **No asset bundles and no loader.** Your items become an item package, a set of data files, and TubeKit builds the
  items from it in the game.
- **No mod manager.** **Build and Install** copies the mod into RETUBED. **Test in Game** runs it in the game on the
  desktop and brings back pictures, with no headset.
- **Guns start from one of the game's guns.** You choose a game gun as the template. The game's own code fires,
  feeds, and ejects, and you bring the look and the numbers.

## If you know this, here it is

| In MeatKit | In TubeKit |
| --- | --- |
| The MeatKit project, downloaded as a zip | A project made by `tubekit.py unity-new`. See [Make a Unity project for your mod](start-unity-project.md). |
| MeatKit > Scripts > Import Game | Nothing to import. **TubeKit > Refresh Game Content List** reads the game's IDs for the search lists. |
| MeatKit > Build Window | **TubeKit > TubeKit Window**. See [A tour of the TubeKit window](start-tubekit-window.md). |
| A build profile | A mod profile: **New** in the TubeKit window |
| Package Name, Author, Version, Description | **Mod Name**, **Author**, **Version**, **Description** on the profile, and **GUID**, the mod's ID |
| Build Items | The profile's items, the **Items** list of the TubeKit window |
| The build actions `Just Build Files`, `Copy To Profile`, and `Create Thunderstore Package` | **Build**, **Build and Install**, **Make Zip** |
| `buildlog.txt` | `build.log` in the build folder. See [Where everything goes](start-where-files-go.md). |
| An r2modman profile | RETUBED's own mods folder, listed on its Mods page |
| A Thunderstore package | The zip from **Make Zip**, installed on RETUBED's Mods page |
| `FVRPhysicalObject` and its Rigidbody | **TubeKit Item** with **Kind** Prop. Mass, drag, and gravity are on it. |
| `FVRFireArmAttachment` | **TubeKit Item** with **Kind** Attachment |
| `FVRObject`: Item ID, Display Name | **ID** and **Display Name** on TubeKit Item |
| `ItemSpawnerID` and its entry: category, subcategory, icon | The **VendO** group of TubeKit Item: **Folders**, **Related**, **Description**, **Icon** |
| The enum picker | The search button beside each ID field |
| `FVRFireArmAttachmentSensor` and its trigger | **TubeKit Mount Sensor** on a child, with a Box Collider |
| The attachment's root on the mount | **TubeKit Attach Point** on a child, drawn in the Scene view |
| `PMat` and `MatDef` | **TubeKit Surface**, or the item's **Default Surface**: a game surface's ID |
| `CollisionSound`, `AudClipAttach`, `AudClipDettach` | **Impact Sound**, **Attach Sound**, **Detach Sound** on TubeKit Item |
| The first game's shader and its packed metal map | URP Lit with ordinary textures. The build converts them. |
| `FVRFireArm`, `ClosedBoltWeapon`, `Handgun` | **TubeKit Firearm** with a game gun as its **Template** |
| `FVRFireArmMagazine`, `FVRFireArmRound` | **TubeKit Magazine** and **TubeKit Round**, each with a game item as its **Template** |
| The hand's place and its pose override on an item | **Shape Hands** on a grab point: the game's own hand, shaped in the Scene view. See [Shape the hand on a prop](hand-shape-prop.md). |
| Ripping a game gun to line your model up | **Make Sheets**: the Scene view draws the template's parts behind your model |
| New calibers and magazine types | The profile's **Definitions**, named as `own:<ID>` |
| The play mode helper | **Test in Game** |
| Atlas scenes and maps | Levels are built in C#. See [sandbox-level.md](../recipes/sandbox-level.md). |

## What does not carry over

- **Scripts in the prefab.** Only what TubeKit reads goes into the game: meshes, materials, colliders, lights, sounds,
  and TubeKit's own components. Any other script on an item is left out, with a note. Behavior of your own is C# in a plugin, built by TubeKit's tools.
- **The first game's code.** A plugin that uses H3VR's code, the `FistVR` namespace, does not run in H3VR2. The Mods
  page marks it "made for H3VR".
- **Your mod's own files, as they are.** A first-game mod is converted, not loaded: see the next section.

## Your mods from the first game

**TubeKit > Import > H3VR Mod...** converts a first-game mod into prefabs you can change and ship: props,
attachments, rounds, magazines, and guns, all but lever actions, falling blocks, air guns, and launchers. Ship only
your own work, or work you have permission
to share.

1. [Whose work you may ship](convert-whose-work.md): what you may put in a zip, and what TubeKit refuses.
2. [Open an H3VR mod in Unity](convert-h3vr-mod.md): the import, step by step.
3. [Converted guns](convert-guns.md): the templates of converted rounds, magazines, and guns.

## Next

- [Make a Unity project for your mod](start-unity-project.md): your first TubeKit project.
- [Your first mod, start to finish](start-first-mod.md): one item from Unity to the game.
- [Open an H3VR mod in Unity](convert-h3vr-mod.md): your first-game mod in your new project.
- [FROM_MEATKIT.md](../FROM_MEATKIT.md): the full list, with a prop, a rail attachment, and a gun step by step.
