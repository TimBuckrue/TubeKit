# From MeatKit to TubeKit for Unity

This page is for authors who made mods for the first game, H3VR, with MeatKit and OtherLoader. It says where each thing
you know is in [TubeKit for Unity](UNITY.md), what an author of guns does differently, and what has no counterpart yet.

## The same, and different

The same:

1. A Unity project with a top menu of its own: **TubeKit**.
2. One profile per mod, with its name, author, version, and description, and a message under each field.
3. Components on a prefab: the item on the root, a sensor that finds a mount, and the point that sits on it.
4. One big build button with three outcomes, and the time and length of the last build.
5. Errors stop a build. Warnings ask once whether to continue.

Different:

1. Unity 6000.3.3f1 with URP, not Unity 5.6.
2. No game code in the project. Game items, surfaces, mount types, and VendO folders are named by ID, with search lists
   read from your own game.
3. No asset bundles and no loader. The items become an [item package](ITEM_PACKAGE.md) of data, and TubeKit builds them
   in the game.
4. No mod manager profile and no restart loop to see your item. Build and Install copies into RETUBED's own BepInEx
   folder. Test in Game runs a self-test on the desktop and brings back pictures of each item as the game draws it, at
   rest, on a rail, and with each switch on, without a headset.
5. Props, rail attachments, and rounds, magazines, and guns made from a game item. No maps, and no code compiled inside
   Unity.
6. A gun is not built from scratch. It is a copy of one of the game's own guns, its template, with your look and your
   numbers. See [A gun, step by step](#a-gun-step-by-step).

## If you know this, here it is

| If you know this | Here it is |
| --- | --- |
| The MeatKit project, downloaded as a zip | A Unity project made by `tubekit.py unity-new`, with the TubeKit for Unity package. See [Make a project](UNITY.md#make-a-project). |
| A content package imported as a `.unitypackage` | Nothing to import. The package comes with TubeKit. **TubeKit > Set Up Project** adds a first mod with three sample items. |
| MeatKit > Scripts > Import Game, the Managed folder | No counterpart. The game's code never enters the project. **TubeKit > Refresh Game Content List** reads the game's IDs for the search lists. |
| `H3VRCode-CSharp`, Import Single | No counterpart. |
| MeatKit > Build Window | **TubeKit > TubeKit Window** |
| A build profile | A mod profile: **New** in the TubeKit window, or **Assets > Create > TubeKit > Mod Profile** |
| Package Name, Author, Version, Description, Website URL | **Mod Name**, **Author**, **Version**, **Description**, **Website** on the profile, with **GUID** for the plugin's ID |
| ReadMe | **README** on the profile. Empty, a short one is written. |
| Icon, Changelog | No field. |
| Additional Dependencies | **TubeKit Version**, the oldest TubeKit the mod needs. No other dependencies. |
| Strip Namespaces, Additional Namespaces | No counterpart. One profile is one DLL. |
| Apply Harmony Patches | No counterpart in the editor. Your own code patches through `mod.TryPatch`. See [game-patch.md](recipes/game-patch.md). |
| Build Items | The profile's **Items**: item prefabs |
| Build Action: Just Build Files, Copy To Profile, Create Thunderstore Package | The Build button's choice: **Build**, **Build and Install**, **Make Zip** |
| The big build button and the "Last build" line | **Build**, and the Last build line under it |
| An r2modman profile | RETUBED's own BepInEx folder. RETUBED's Mods page lists what is installed. |
| `buildlog.txt` | `build.log` in `<project>\TubeKitBuild\<Assembly Name>` |
| `AssetBundles\<PackageName>\<Version>\` | `<project>\TubeKitBuild\<Assembly Name>\`, with the zip in `dist` |
| The generated plugin, `MeatKitPlugin` | **Code**: Generated. Your own plugin is **Own Source**. See [Your own code](UNITY.md#your-own-code). |
| Store Files | **Extra Files** on the profile: files shipped beside the DLL |
| OtherLoader, OtherLoader Root, OtherLoader Item | No loader. The profile's items are exported to `items\items.json`, which TubeKit reads. |
| On Demand, `late_` bundles | No bundles. Items are data. |
| `FVRPhysicalObject` and its Rigidbody | A **TubeKit Item** with Kind Prop. Mass, Drag, and Angular Drag are on it. A Rigidbody is left out. |
| `FVRFireArmAttachment` | A **TubeKit Item** with Kind Attachment |
| `FVRObject`, Item ID, Display Name, Spawned From ID | **ID** and **Display Name** on TubeKit Item. One ID: the content ID is made from it. |
| Asset Name, the prefab's path typed by hand | No counterpart. The prefab is in the profile's Items. |
| `ItemSpawnerID`, `ItemSpawnerEntry` | The **VendO** group of TubeKit Item |
| Entry path, page, category, subcategory | **Folders**, each a Game folder, an Item's folder, a Mod folder, or a Path, with a line that says where the item lands |
| Secondary objects, spawn-with objects | **Related** |
| The entry's icon sprite, the Icon Camera | **Icon** in the VendO group, taken with **TubeKit > VendO Picture**. Empty, TubeKit draws one in the game. |
| The enum picker | The search button beside each ID field |
| The attachment's mount type enum, Picatinny | **Mounts**: mount type content IDs, or `own:<ID>` for one of the profile's Mount Types. Empty means the Picatinny rail. |
| An enum editor for new mount types | The profile's **Mount Types**: each is named `own:<ID>` in Mounts, a **TubeKit Mount**, or a gun's Own Rail. |
| An enum editor for new calibers and magazine types | The profile's **Definitions**: a caliber or a magazine fit of the mod's own, copied from one of the game's. Items name it as `own:<ID>`. |
| `FVRFireArm` and its subclass, `ClosedBoltWeapon` or `Handgun` | A **TubeKit Firearm** on the root, with a game gun as its **Template**. The game gun's action, fire control, and feed run as they are. |
| The gun's moving parts, its slide and bolt transforms, and their points | A **TubeKit Part** on each part of yours that moves, with the **Role** of the template's part it moves with |
| `MuzzlePos`, the round's spawn point, the grip transforms | A **TubeKit Point** with Role Muzzle, Action, Main Grip, Fore Grip, Stock, or Rail. More than one foregrip: a Fore Grip point each, Hold 1 for the first and 2 and on for the others |
| `FVRFireArmMagazine` | A **TubeKit Magazine** with a game magazine as its **Template**: your look, **Capacity**, and stack, on its fit |
| `FVRFireArmRound` | A **TubeKit Round** with a game round as its **Template**: your look and its numbers, such as **Velocity Scale** |
| `FVRFireArmMagazineReloadTrigger`, the chamber, the ejection | No counterpart needed. The template's well, chamber, and ejection work as they are. |
| `FVRFirearmAudioSet`, a recoil profile | The template's. **Shot Sound From** takes another game gun's shot, and **Recoil Factor** scales the recoil. |
| The attachment's root on the mount | A **TubeKit Attach Point** on a child: y out of the rail, z along it, drawn in the Scene view |
| `FVRFireArmAttachmentSensor` and its trigger | A **TubeKit Mount Sensor** on a child, with a Box Collider |
| Attachment interface: flashlight, laser, grip, sight | **Kind** in the Attachment settings. A light is a Unity Light with a **TubeKit Toggle** and **TubeKit Show When**. A laser is a **TubeKit Laser**, a reflex or holographic sight a **TubeKit Reflex Sight**, and a magnified scope a **TubeKit Scope**. A foregrip's grip copies a game foregrip's. |
| `AudClipAttach`, `AudClipDettach` | **Attach Sound** and **Detach Sound** on TubeKit Item |
| `CollisionSound` | **Impact Sound** on TubeKit Item |
| `AudioEvent` | One audio clip per sound |
| `PMat` and `MatDef` | **TubeKit Surface**, or the item's **Default Surface**: a game surface's ID |
| The first game's shader and its packed metal map | URP Lit with ordinary textures. The export packs the maps. See [Materials and textures](UNITY.md#materials-and-textures). |
| Prefab Loader, a copied game item | No counterpart. Grab points and rail clicks are copied from a game item by ID. |
| Gun Ripper | No counterpart. The game gun stays in your game: **Make Sheets** reads where its parts and points are, as numbers, and the Scene view draws them behind your model. |
| Layers and tags | Not used. Only `EditorOnly` matters: it leaves an object out. |
| Preload Assets | No counterpart. |
| Atlas Scene | No counterpart in Unity. Levels are built in code: [sandbox-level.md](recipes/sandbox-level.md). |
| The play mode helper | No counterpart. **Test in Game** runs the item in the game on the desktop and shows its pictures. |
| Copy To Profile, then a start through the mod manager | **Build and Install**, then **Play** in RETUBED |
| A Thunderstore package | **Make Zip**. Players install it on RETUBED's Mods page. |

## A prop, step by step

| There you did | Here you do |
| --- | --- |
| Import Game, so the game's components exist. | Nothing. Choose the RETUBED folder in the TubeKit window once. |
| Load a game item with the Prefab Loader and copy it, or build the object from scratch. | Put your model in the scene and select it. |
| Add `FVRPhysicalObject` and a Rigidbody, and set the mass. | **GameObject > TubeKit > Prop**. Your model goes under a root with a TubeKit Item, a Box Collider when it has none, and a mass from its size. Set **ID**, **Display Name**, and **Mass**. |
| Add box, sphere, and capsule colliders, and a `PMat` on each. | The same colliders. Set **Default Surface**, or a **TubeKit Surface** where a part differs. |
| Give the materials the first game's shader and pack the metal map. | Keep URP Lit and your textures. The export converts them. |
| Make an `FVRObject` with the item ID, display name, spawned-from ID, and prefab path. | Nothing more. The ID is on TubeKit Item. |
| Make a spawner entry with its path and icon. | Set **Folders** in the VendO group. Press **Take Picture**, or leave Icon empty. |
| Make an OtherLoader Item with the prefab, the `FVRObject`, and the entry, under an OtherLoader Root on the profile. | Nothing. The prefab is in the profile's Items already. |
| Set Copy To Profile, press the build button, start the game through the mod manager, find the item. | Press **Test in Game** for the checks and the pictures, then **Build and Install** and **Play** in RETUBED to hold it. |

The beginner's page [A prop from your own model](weenies/item-prop-from-model.md) has the details.

## A rail attachment, step by step

| There you did | Here you do |
| --- | --- |
| Add `FVRFireArmAttachment` to the root and set its mount type to Picatinny. | **GameObject > TubeKit > Rail Attachment**. Kind is Attachment, and **Mounts** holds the Picatinny rail. |
| Place the root where the attachment meets the rail. | Move the **RailPoint** child, a TubeKit Attach Point, to where it meets the rail. The Scene view draws the rail under it. |
| Add an attachment interface child. | Choose the **Kind** in the Attachment settings. For a light, start from **Rail Light**. |
| Add a sensor child with `FVRFireArmAttachmentSensor` and a trigger box. | Size the **Sensor** child's Box Collider around the part that touches the rail. |
| Set the attach and detach clips. | Set **Attach Sound** and **Detach Sound**, and **Rail Sounds From** for the game's rail clicks. |
| Copy a game attachment's hand setup. | The **Grip** child copies the hold of the game's `Laser_Nstar`. Choose another item in **Copy From**. |
| Build, start, find a gun, try the rail. | **Test in Game** puts it on a rail of a game M4A1, takes a picture of it there, and takes it off again. |

The beginner's page [A rail attachment](weenies/item-rail-attachment.md) has the details.

## A gun, step by step

In the first game you built a gun: you set up its action, its fire control, its chamber, its magazine well, its
recoil, and its sounds, often from a ripped game gun, and tuned them until it cycled. Here the game's own gun does all
of that. You choose a game gun of the same action as the **template**, and TubeKit copies it in the game, draws the
copy with your model, and changes only the numbers you set. Your gun cycles, feeds, ejects, and recoils as the
template does, because the game's own code runs it. You bring the look and the numbers.

| There you did | Here you do |
| --- | --- |
| Rip a game gun, or set up `ClosedBoltWeapon` or `Handgun` with every transform and value by hand. | **GameObject > TubeKit > Pistol** or **Rifle**. Set **Template** to the game gun of the same action, such as `G17Gen3` or `M4A1`. |
| Line your model up with the ripped gun. | **Make Sheets**. The Scene view draws the template's parts and points behind your model. Build the model around them, in the template's frame. |
| Parent the slide, bolt, trigger, and safety meshes to the gun's moving transforms. | Add a **TubeKit Part** to each moving part, with its **Role**: Slide, Bolt, Trigger, Safety, and so on. Parts without one are fixed to the frame. Your parts turned about their own pivots: where yours are not where the template has them, turn **Pivot** on, and the template's part turns about your part's origin. |
| Place `MuzzlePos`, the chamber, and the grip points. | A **TubeKit Point** with Role Muzzle, and Action, Main Grip, Fore Grip, or Stock only where yours differ from the template's. |
| Set the magazine type and the round type enums. | Nothing: the gun takes the template's magazines and rounds. For a cartridge of your own, add a caliber and a fit to the profile's **Definitions** and name them in **Calibers** and **Fits**. |
| Tune the recoil, the slide's travel, and the accuracy. | **Recoil Factor**, **Slide Travel** (how far it is drawn to move), and **Inaccuracy MOA** on TubeKit Firearm. Left off, each is the template's. |
| Set up the audio set. | The template's sounds. **Shot Sound From** takes another game gun's shot. |
| Build and fire it in the game to see whether it cycles. | **Test in Game** fires it without hands: three shots out of the muzzle, three cases out, a held pull in automatic, and a picture after the shots. |

What this version does not do: the game has no lever action and no single-action revolver to build on, its falling
block and trapdoor rifle are refused with a reason, and the game's own saves never hold these items. A gun's own sounds
come from the profile's **Sound Replacements**, kept to the gun with `own:<ID>`. With
`[Saves] ModItemsInVault` on, off by default, TubeKit keeps them in files of its own beside the saves.
[Your first pistol](weenies/gun-first-pistol.md) has the details, and [A magazine](weenies/gun-magazine.md) and
[A round](weenies/gun-round.md) do the same for a magazine and a round.

## The hand

In the first game you placed the hand on an item with a transform, its pose override, and the hand closed the same way
on every item. Here the game's hand has fingers, and each grab point gives them a shape: the grip of the game
item the grab point copies, or of the template, with states the item's scripts blend in, such as the trigger pressed.

What you do differently:

- You start from the game's grip, not from nothing. **Shape Hands** on the grab point, then change the hand on the
  game's own hand model in the Scene view: sliders and handles on each finger and on the wrist, and **Wrap** to close
  the fingers on your model.
- You shape both hands. **Mirror** fills one from the other.
- A state follows your main grip unless you give it a shape of its own, so a grip reshaped once carries through the
  trigger and the rest.
- The package holds only what you changed. The hand and the gloves come from the player's game, so nothing of them is
  in your mod.

See [Hand shapes](UNITY.md#hand-shapes).

## Moving an existing mod over

**TubeKit > Import > H3VR Mod...** runs TubeKit's converter on your mod's zip, folder, or bundle and imports the result
as prefabs, one per item. Turn on **This mod is my own work** only for your own mod, or one you have permission to
share. **Grab Points Copy** and **Rail Sounds From** name a game item whose hold and whose rail clicks every converted
item gets.

What comes across: meshes, textures, materials, colliders and their surfaces, mass, names, the VendO entry and its
picture, and for an attachment its mount type, its sensor, an attach point at the root's origin, its rail footprint,
and its attach and detach sounds. Your rounds, magazines, and guns become items on a game template, with
your mod's own calibers and fits in the profile's Definitions. A gun's moving parts are bound with **Pivot** on: your
parts were built about their own pivots, so the template's parts are moved to them. The TubeKit window shows a row per
converted item, where you choose another template, read the **Hand Work** notes, and **Convert Again**. See
[Importing an H3VR mod](UNITY.md#importing-an-h3vr-mod).

What does not: the first game's own grab points, the working part of a light or laser, script library behavior, and
guns that do not load themselves. The converter's lines in the TubeKit window's output name what it left out.

What to check afterwards: the grab points (add them when Grab Points Copy was empty), Rail Sounds From where it was
empty, each attach point's gizmo on the rail, the surfaces, the VendO folders, and the Icon, then **Test in Game**. The
[import tutorial](weenies/convert-h3vr-mod.md) goes through it, and [PORTING_H3VR.md](PORTING_H3VR.md) has what
ports and when.

## No counterpart yet

- Lever actions, falling blocks, and trapdoor rifles.
- Sounds of your own on a gun's events.
- Stocks and bipods. A muzzle device or suppressor of your own is made on a game muzzle device: see
  [Muzzle devices](UNITY.md#muzzle-devices).
- Mount types of your own.
- Maps and Take and Hold content.
- Code compiled inside Unity, and script libraries. Your own code is C# built by TubeKit's tools, see
  [Your own code](UNITY.md#your-own-code).
- Trying an item in Unity's play mode.
- A package icon and a changelog on the profile.
