# TubeKit for Unity

TubeKit for Unity is a package for the Unity editor that makes RETUBED item mods from prefabs. You set an item up with
TubeKit's components, and the package checks it, exports it as an [item package](ITEM_PACKAGE.md), and builds,
installs, tests, and zips the mod with TubeKit's own tools. It also opens an item package, or an H3VR mod through
TubeKit's converter, as prefabs you can change and ship.

Made mods for the first game with MeatKit? Read [FROM_MEATKIT.md](FROM_MEATKIT.md) first. One task at a time is in the
[recipes](recipes/README.md) whose names start with `unity-`.

Mods made this way pass their test in the game on the desktop: props, rail attachments, a rail light with a switch,
and rail mounts converted from a first-game mod. Rounds, magazines, and guns made from a game item, the
[template](#rounds-magazines-and-guns), pass TubeKit's own test in the game. How an item feels in a headset is yours to
try.

## What you need

- Unity 6000.3.3f1. URP 17.3 comes with the project's package list.
- RETUBED 0.2.15 or newer, set up once, with **Mods on** checked on the Mods page.
- TubeKit installed on RETUBED's Mods page. Its tools, this package, and this guide come with it, in
  `<RETUBED>\recompdata\mods\BepInEx\plugins\H3VR2-TubeKit`.

You need nothing of the game's code or assets in the project. Game items, surfaces, mount types, and VendO folders are
named by ID. The package reads the IDs from your own game when you ask it to.

## Make a project

1. Make the project with TubeKit's tools. `<project>` is a new or empty folder, and `--name` is your mod's name.

   ```powershell
   $R = '<RETUBED>'
   & "$R\app\python\python.exe" "$R\recompdata\mods\BepInEx\plugins\H3VR2-TubeKit\tools\tubekit.py" unity-new <project> --name "Rail Kit"
   ```

   It writes the package manifest (URP 17.3 and TubeKit for Unity), the Unity version file, an empty `Assets` folder,
   and a `.gitignore`. The project starts on Direct3D 11, as Direct3D 12 can make Unity 6000.3's menus flash: to
   change it, untick **Auto Graphics API for Windows** in **Edit > Project Settings > Player > Other Settings**, put
   another API first in the list, and restart Unity. The manifest points at the package inside TubeKit's folder in RETUBED. Add `--embed` to copy the
   package into the project instead, so the project does not depend on where RETUBED is.
2. Open the folder as a project in Unity 6000.3.3f1.
3. A dialog says the project has no render pipeline. Press **Set Up Project**. Or choose **TubeKit > Set Up Project**
   later. It makes a URP asset in `Assets\Settings`, sets it in Graphics and in every Quality level, sets linear color,
   and adds the first mod. A second run changes nothing and makes only what is missing.
4. The TubeKit window opens on the mod. In its checklist, choose the RETUBED folder, the one with `RETUBED.exe`.

The first mod is named after `--name`: the folder `Assets\Rail Kit`, the profile `Rail Kit`, and the GUID
`yourname.railkit`. Without `--name` it is `Sample Mod`. It holds three items made of Unity's own shapes in `Items`: a
box (`Box`), a rail cover (`RailCover`), and a rail light with a switch (`RailLight`). Build and test it once to try the
whole path, then change the items or add your own.

## The TubeKit window

**TubeKit > TubeKit Window** opens it. It shows one mod profile at a time.

| Part | What it is |
| --- | --- |
| The profile row | The profile shown. The small list beside it holds every profile of the project. **New** makes one. |
| The checklist | The RETUBED folder, with **Change...** to choose another, and the game content list with its number of items and **Refresh**. The content list's line is marked and names both game builds when the list was made on another game build than the RETUBED folder runs. A line about TubeKit's tools shows only when they are missing. A line with a problem has its button, such as **Choose...** or **Refresh**. |
| Mod | The profile's fields, each with its messages under it. |
| Items | The profile's item prefabs, each with a mark for its state. Click one to select it and see only its problems. The minus button takes it out of the mod. Drop item prefabs on the box to add them. |
| Problems | Errors first, then warnings, then notes. The heading is **Notes** when there are only notes. Click a line to select the object it is about. A button on the line repairs it when the check has a fix. **Show All** goes back from one item to all of them. |
| The Build button | Does what the arrow beside it is set to: **Build**, **Build and Install**, or **Make Zip**. |
| **Check**, **Test in Game**, **Make Sheets** | See below. **Cancel** stops a running step. |
| Last build | The time, the length, and the outcome of the last Build, Build and Install, or Make Zip. A second line gives the last test's count, and the test's pictures follow it. |
| Output | Everything the steps and TubeKit's tools print. **Copy**, **Clear**, and **Open Build Folder**. |

What the buttons do:

| Button | What it does |
| --- | --- |
| **Build** | Checks the profile and its items, exports the item package, writes a TubeKit project into `<project>\TubeKitBuild\<Assembly Name>`, and compiles the developer build there. Nothing is installed. |
| **Build and Install** | The same, then copies the mod into `<RETUBED>\recompdata\mods\BepInEx\plugins\<Assembly Name>`. The game must be closed. |
| **Make Zip** | Builds the players' build, checks it as the Mods page reads it, and writes `dist\<namespace>-<Name>-<Version>.zip` in the build folder, ready for the Mods page. A space in the name becomes an underscore. |
| **Check** | The profile's checks, every item's checks, and the game's own reader on the exported package. Writes nothing. |
| **Test in Game** | Builds the developer build and runs the mod's self-test in the game on the desktop. Installs nothing. See [Testing in the game](#testing-in-the-game). |
| **Make Sheets** | Shows when an item of the mod is a round, a magazine, or a gun. Starts the game on the desktop for a minute or two and reads a sheet of each template the items name, into the project's `UserSettings` folder. See [Template sheets](#the-template-and-its-sheet). |

Errors stop a step, and the output says how many. Warnings ask once, in a box titled with the step's name that says
how many there are: **Continue** or **Cancel**. Steps run beside the editor, so Unity stays usable. A step stops when
Unity reloads its scripts.

**Two install folders.** The profile says both under Assembly Name: "The zip is `<namespace>-<Name>-<Version>.zip`. The
Mods page installs it into `plugins\<namespace>-<Name>`." and "Build and Install copies into `plugins\<Assembly
Name>`." Keep one of them installed at a time. Build and Install refuses while the other copy is there, as BepInEx
would load both. When the Assembly Name changed since the profile's last install, Build and Install removes the old
folder first.

The build folder holds `tubekit.json`, the item package in `items`, the plugin's source in `src`, `README.md`,
`LICENSE` when the profile has one, the zip in `dist`, the test results in `selftest_out`, and `build.log`: the
profile's values, each step, and everything the tools printed. Attach `build.log` to a bug report.

The RETUBED folder is kept for your user on this PC, not in the project. The environment variable `TUBEKIT_RETUBED`
wins when it is set. TubeKit's tools are found in TubeKit installed in RETUBED, or in TubeKit's repository around the
package.

### The profile

A mod profile is one mod: one DLL and one zip. Make one with **New** in the TubeKit window, or **Assets > Create >
TubeKit > Mod Profile**. Its inspector shows the same fields and **Open in TubeKit Window**.

| Field | What it is |
| --- | --- |
| GUID | The plugin's GUID, such as `yourname.fieldkit`. 3 to 120 letters, digits, dots, hyphens, and underscores. Never change it after a release. |
| Mod Name | The mod's name on the Mods page. A zip needs a name of the letters A to Z, digits, and spaces. |
| Version | Three numbers, such as `1.0.0`. |
| Author | Shown on the Mods page. Also the zip's first part unless Zip Namespace is set, and then letters, digits, and underscores only. |
| Description | One sentence for the Mods page. Make Zip refuses a mod without one. |
| Website | Optional. |
| GitHub | Optional. Your repository as `owner/repo`. RETUBED then offers players each newer release there. See [Release your mod so it updates itself](recipes/release.md#release-your-mod-so-it-updates-itself). |
| Zip Namespace | The zip's first part, such as a team's name. Empty: the author. |
| Assembly Name | The DLL's name. Empty: the mod's name, in letters and digits. It is also the build folder's name and the install folder of Build and Install. |
| TubeKit Version | The oldest TubeKit the mod runs on. |
| RETUBED Version | Optional. The oldest RETUBED the mod runs on, such as `0.2.17`. RETUBED installs no update of the mod that needs a newer one. |
| README | A text asset shipped as `README.md`. Empty: a short one with the name, the description, and the items. |
| License | A text asset shipped as `LICENSE`. Empty: none is shipped. |
| Items | The item prefabs. The TubeKit window shows them as its Items list. A mod with sound replacements may have none. |
| Definitions | Calibers and magazine fits of the mod's own. See [A cartridge of your own](#a-cartridge-of-your-own). |
| VendO Buttons | Buttons on the VendO's main page, with **Sandbox Only** on each. See [Buttons on the main page](#buttons-on-the-main-page). |
| Sound Replacements | The game's sounds replaced by yours, everywhere or on some items. See [Sounds of the game replaced](#sounds-of-the-game-replaced). |
| Source | Where the items come from, for the log, such as `Field Kit 2.0 by yourname`. |
| Code | **Generated**: TubeKit writes the plugin. **Own Source**: your own `.cs` files. See [Your own code](#your-own-code). |
| Source Folder | For Own Source: the folder of your `.cs` files, from the project's folder, outside `Assets`. |
| Test Suite | For Own Source: the self-test suite Test in Game runs. Empty: the mod's only suite. |
| Extra Files | Files shipped beside the DLL, such as an asset bundle of your own: paths from the project's folder. |
| Converted Items Are Mine | On: converted items in this mod are your own work and may ship in the zip. See [Importing an H3VR mod](#importing-an-h3vr-mod). |

### The game content list

**TubeKit > Refresh Game Content List**, or **Refresh** in the checklist, starts the game on the desktop with its sound
on, lists its content IDs and its sounds into `<project>\UserSettings\TubeKit\content.json`, reads the prefabs of its
rounds, magazines, and guns to tell which can be templates, and closes the game. It takes about half a minute, at most 15 minutes. The game must be
closed. Every ID
field then has a search button beside it: game items, surfaces, mount types, and VendO folders, each with the name the
game shows. Every ID field also takes typed text. Refresh the list after a game update.

## An item prefab

An item is a prefab whose root has a **TubeKit Item**. Everything under the root is the item.

| In the prefab | In the game |
| --- | --- |
| TubeKit Item on the root | The item: its ID, name, kind, mass, grabbing, attachment settings, sounds, and VendO entry |
| Each active child GameObject | A part of the item, with its name, position, rotation, and scale |
| A Mesh Filter and a Mesh Renderer | What the part draws: the mesh, one material per submesh, and Cast Shadows from the renderer |
| One of Unity's built-in meshes: Cube, Sphere, Capsule, Cylinder, or Quad | The same shape, drawn by the game, with one material and no mesh data in the package |
| A Box, Sphere, or Capsule Collider, or a convex Mesh Collider | The part's colliders |
| TubeKit Surface, or the item's Default Surface | The game surface those colliders hit as |
| A Light of type Spot or Point | A light on the part, shining along its z axis |
| TubeKit Attach Point | The point that sits on a mount |
| TubeKit Mount Sensor | The trigger that finds a mount, made of its Box Colliders |
| TubeKit Toggle on the root | A switch the holding hand flips with a button |
| TubeKit Show When | The part and everything under it show only while a toggle is on |
| A child with TubeKit Grab Point | A place a hand holds the item, on its parent part. Not a part of its own |
| TubeKit Round, TubeKit Magazine, or TubeKit Firearm on the root | A round, a magazine, or a gun made from a game item, its template. See [Rounds, magazines, and guns](#rounds-magazines-and-guns) |
| TubeKit Part | On a gun: the part of the template this part is drawn as |
| TubeKit Point | On a gun: where the template's muzzle, chamber, grips, stock, or a rail moves to |
| TubeKit Hand Shapes | How the hands sit and close on a grab point. See [Hand shapes](#hand-shapes) |

Every component is under **Add Component > TubeKit**, and its inspector header carries the same name.

Rules:

- **The root is not a part.** When the root itself holds a mesh, a collider, a light, or a role, the export makes one
  extra part for it, named as the root.
- **The root's position and rotation are ignored.** Its scale must be 1. When the root holds nothing, a fix moves a
  uniform scale into its children.
- **Inactive GameObjects and GameObjects tagged `EditorOnly` are left out**, with everything under them.
- **Part names are unique in an item.** They come from the GameObjects' names. A fix renames the later ones.
- **One item per prefab.** A child with a TubeKit Item of its own is an error.
- **One role per part, one part per role.** A part holds at most one of TubeKit Attach Point and TubeKit Mount Sensor,
  and an item has at most one attach point and one mount sensor. On a gun, a part may hold several TubeKit Points, one
  per Role, and each Role is on one part only.
- **Not supported, each an error that names the object:** a Skinned Mesh Renderer, a Mesh Collider that is not
  convex, a Wheel or Terrain Collider, a Directional or Area light, and a material on a shader the export does not
  know.
- **Left out, with one note per item:** a Rigidbody (the mass and drag are on TubeKit Item), layers, audio sources,
  animators, particle systems, and scripts that are not TubeKit's.
- **Shared assets are written once.** A mesh, material, or sound used by two parts or two items is in the package once.

A new item starts from **GameObject > TubeKit > Prop**, **Rail Attachment**, or **Rail Light** (also in the Hierarchy's
right-click menu and under **TubeKit > Create**). With a model selected in the scene, the item is made around it: the
model goes under a new root with a TubeKit Item, gets a Box Collider when it has no collider, and the mass is guessed
from its size. For an attachment the root goes to the bottom of the model, where it meets the rail. With nothing
selected, the item is made of Unity's shapes, with URP Lit materials saved beside the prefab. The prefab is saved in
the `Items` folder beside the profile open in the TubeKit window, and added to that profile. With no profile open, you
choose a folder. The prefab is then selected, so the Inspector edits what the build reads, and a copy of it stands in
the scene to look at. Edits made on that copy are not in the mod until they are applied: the checks say so.

**GameObject > TubeKit > Pistol**, **Rifle**, **Magazine**, and **Round** (also under **TubeKit > Create**) start the
kinds made from a template, always of Unity's shapes, whatever is selected. See
[Rounds, magazines, and guns](#rounds-magazines-and-guns).

### TubeKit Item

The inspector shows the fields in groups, only those that apply, and the item's problems at the bottom.

| Group | Fields |
| --- | --- |
| Identity | **ID**: letters, digits, and underscores, unique in the mod. Keep it between releases: saves and other mods name the item by it. **Set from name** fills an empty ID. **Display Name**: the item's name in the game. **Kind**: Prop or Attachment. **Content ID**: only to keep the content ID of an earlier release. Empty, the line under it shows the content ID the item will have. |
| Physics | **Mass** in kilograms. **Override Recoil Mass** and **Recoil Mass**, attachments only: the mass a gun feels when the item is mounted. **Drag**, **Angular Drag**, **Gravity**, **Kinematic**. **Default Surface**: the surface of every collider without a TubeKit Surface of its own. |
| Grab | **Grabbable**: off, no hand can take the item. **Distance Grab** and **Distance Grab While Kinematic**. **Two Handed**. **Hover Volume**: a trigger box lets hands hover the item. **Pull To Palm**. **Show Hand Size** draws a 9 cm sphere at each grab point in the Scene view. |
| Sounds | **Impact Sound**. For an attachment also **Attach Sound** and **Detach Sound**. |
| Attachment | Attachments only. See [Attachments](#attachments). |
| VendO | See [The VendO](#the-vendo). |
| Hub and Facility | Rounds, magazines, and guns. See [The Hub and the Facility](#the-hub-and-the-facility). |

The buttons: **Check** runs the item's checks with the game's reader. **Take Picture** opens the VendO picture
camera. **Add Attach Point** and **Add Mount Sensor** (attachments), **Add Grab Point**, and **Add Toggle** add the part
with starting values.

### TubeKit Attach Point and TubeKit Mount Sensor

Attachments only. The attach point has no fields: its GameObject's position and axes are the point. The mount sensor
has no fields: its Box Colliders are the trigger. See [Attachments](#attachments).

### TubeKit Grab Point

On an empty child of the part it hangs on. See [Grab points](#grab-points).

### TubeKit Hand Shapes

On a grab point's GameObject, or on a child of a round, a magazine, or a gun. See [Hand shapes](#hand-shapes).

### TubeKit Surface

**Surface**: a game surface's ID, such as `MildSteel_10mm`, for every collider on the same GameObject. See
[Colliders and surfaces](#colliders-and-surfaces).

### TubeKit Toggle and TubeKit Show When

A toggle goes on the root. Show When goes on the part it shows and hides. See
[Lights and switches](#lights-and-switches).

### TubeKit Round, TubeKit Magazine, TubeKit Firearm, TubeKit Part, and TubeKit Point

See [Rounds, magazines, and guns](#rounds-magazines-and-guns). On an item that is not a gun, a TubeKit Point of Role
Muzzle, Magazine, or Ejection is kept in the package and used for nothing.

## Materials and textures

The game draws every item with its own standard shader. A package material is a short description of it: color,
roughness, metal, emission, cutout, two-sided, blend, and four textures. The export makes that description from your
Unity materials.

| Shader | What the export does |
| --- | --- |
| **Universal Render Pipeline/Lit** | Converts it. Use it with ordinary PBR textures. |
| **Universal Render Pipeline/Simple Lit**, **Universal Render Pipeline/Unlit** | Converts the base map, color, smoothness (Simple Lit), alpha clipping, render face, and surface type. A note says the game lights it with its standard shader, so it can look different there. |
| **TubeKit/Item Preview** | Writes its values as they are. Imported items use it. |
| Any other shader | An error: "Change it to URP Lit, Simple Lit, or Unlit, or to TubeKit/Item Preview." |

From URP Lit, the export takes:

- the base map and color, with the base map's tiling and offset
- the normal map, turned into the game's layout, and its scale
- the metallic map, the occlusion map, and the smoothness (from the metallic map's alpha, or the base map's alpha),
  packed into one map, or the Metallic and Smoothness values when there are no maps
- the emission color and map, when Emission is on
- alpha clipping as cutout, Render Face Both as two-sided, and a transparent surface type as transparent or additive

Textures:

- A `.f45t` texture in the project, from an import, is written back byte for byte.
- Every other texture is read, given mips, compressed, and written as `.f45t`.
- A texture above 4096 pixels on a side gets a warning.
- A normal map should have its Texture Type set to Normal map. Packed and normal maps on the preview shader must be
  imported with sRGB off. The checks say so when they are not.

**TubeKit/Item Preview** shows a package material in the editor: an approximation of the game's look, built on URP.
Its fields are the description one to one: **Base Map** with the color beside it, **Normal Map (game layout)** with
its scale beside it once a map is set, **Packed Map (occlusion, roughness, metal)**, **Roughness**, **Metal**,
**Emission** with its map and color, **Cutout**, **Two Sided**, **Blend** (Opaque, Transparent, or Additive), and the
base map's Tiling and Offset. Its textures are taken as they are, so they must already be in the game's layout: a normal
map with y in the color channels and x in alpha, and a packed map with occlusion in red, roughness in green, and metal
in blue. Use URP Lit for ordinary textures. The pictures of [Test in Game](#testing-in-the-game) show the item as the
game draws it.

Not supported, each with a message:

- The specular workflow of URP Lit. Set Workflow Mode to Metallic.
- Render Face Back. Use Front or Both.
- Detail maps and height maps. They are left out.
- A material that is cut out and emissive. The game has no such variant, so it does not glow.
- A transparent or additive material is drawn by the game as an unlit glow, not as lit glass.

## Colliders and surfaces

- Use Box, Sphere, and Capsule Colliders, or a Mesh Collider with **Convex** on. Each sits on the part's GameObject.
- A disabled collider is left out with a note. A collider marked **Is Trigger** is left out with a warning. Only a
  mount sensor's colliders are triggers.
- A collider's surface decides how bullets and impacts treat it. A TubeKit Surface on the GameObject sets it for every
  collider there. Without one, the item's Default Surface is used, and without that, the game's default.
- The search button beside each surface field lists the game's surfaces, such as `MildSteel_10mm`.
- An item with no collider falls through the floor, and hands cannot find it. The check warns. It also warns when the
  colliders are more than 5 m or less than 5 mm across, which is usually a model in the wrong units.

## Attachments

Set **Kind** to Attachment. Three parts make it fit a rail: the attach point, the mount sensor, and the Attachment
settings.

**The attach point** is an empty child with a TubeKit Attach Point, where the item meets the rail. Its y axis points
out of the mount, up into the item. Its z axis runs along the rail. While the item is selected, the Scene view draws
it: a green arrow for y, a blue line for z, and the outline of a Picatinny rail under it at both ends of the line. Turn
the attach point until the drawn rail sits where the real one would. Without an attach point, the root's origin sits on
the mount, and the check warns. When y points away from what the item draws, the check warns that the item would sit
inside the gun.

**The mount sensor** is a child with a TubeKit Mount Sensor and at least one Box Collider, around the part that touches
the rail. Its boxes are the trigger, whether **Is Trigger** is on or not. Other collider shapes on it are left out with
a warning. The Scene view draws its boxes in orange. The check warns when it is more than 5 cm from the attach point.
Without a mount sensor, the game puts a trigger box at the bottom of the colliders, and the check warns.

**The Attachment settings** on TubeKit Item:

| Field | What it is |
| --- | --- |
| Kind | Other, Laser Light, Optic, Grip, or Muzzle. The game sorts attachments by it. |
| Mounts | The mount types it fits, as content IDs, such as `extref://footlong.base/1913Rail`. Empty means the Picatinny rail. The search button lists the game's mount types. |
| Auto Rail Footprint | On: the length it takes on the rail is its drawn length. Off: **Rail From** and **Rail To** set it, in meters along the attach point's z axis. The Scene view draws them as a red line on the rail. |
| Allow Direct Grab | Its grab points stay usable while it is mounted. |
| Rail Sounds From | A game item whose rail clicks it uses, such as `Laser_Nstar`. Empty: no clicks. |

A mount of the form `own:<id>` fits nothing yet, as no mod can add a mount type, and the check warns. **Add Attach Point** and **Add Mount
Sensor** on the item's inspector add both parts. The [rail attachment recipe](recipes/unity-rail-attachment.md) goes
through it.

## Lights and switches

**A light** is a Unity Light of type Spot or Point on a part. It shines along the part's z axis. The export takes its
color, intensity, range, spot angle, inner spot angle, and shadows on or off. A light disabled in the editor still
shines in the game, and a note says so. Switch it with a toggle instead.

**A toggle** is a TubeKit Toggle on the item's root. The hand that holds the item by its own grab presses the button,
and letting go within Max Press flips it.

| Field | What it is |
| --- | --- |
| Toggle Name | Unique among the item's toggles. |
| Button | Secondary (B or Y), Primary (A or X), or Trigger. On an attachment, Primary also takes a held attachment off its mount, so use Secondary or Trigger. The inspector warns. |
| Starts On | Its state when the item is built. |
| Works While Attached | It works while the item is mounted. |
| Max Press | Seconds. A longer press does not flip it. |
| Sound On, Sound Off | Played with the switch. |

**TubeKit Show When** goes on a part: the part, everything under it, and its light show only while the named toggle is
on. Its **Toggle Name** field lists the root's toggles. Put it on the beam's part and on a glowing lens. Not on the
root.

The [rail light recipe](recipes/unity-rail-light.md) puts the three together. The VendO picture shows each toggle in
its starting state, with the item's lights off.

## Grab points

A grab point copies the hold of a game item. It is a TubeKit Grab Point on an empty child of the part it hangs on. Its
own position and rotation place it. Its GameObject holds nothing else: no mesh, collider, light, or children, and a
scale of 1. The inspector and the check say what to move.

| Field | What it is |
| --- | --- |
| Point Name | Unique among the item's grab points. Empty: the GameObject's name. |
| Copy From | The game item whose hold it copies, such as `Laser_Nstar`. Required. The search button lists the game's items. |
| Copy Point | The name of that item's grab point. Empty: its first one. |
| Shape | Point or Edge. An edge has an **Edge Length** in meters. The Scene view draws it along the grab point's z axis. |
| Slide, Near Only, Hands, Distance Multiplier | As in [ITEM_PACKAGE.md](ITEM_PACKAGE.md#grabbing). |
| Copies Around | Copies of the grab point turned about **Copies Axis**, from 0 to 64. |

An item with no grab point is held where the hand takes it. Grabbable off leaves every grab point out, with a warning.
The Scene view draws each grab point as pink rings with its name. **Show Hand Size** on the item adds a 9 cm sphere for
the hand's size. **Shape Hands** in the grab point's inspector shapes the hand on it: see [Hand shapes](#hand-shapes).

## Sounds

| Where | Field | When it plays |
| --- | --- | --- |
| TubeKit Item | Impact Sound | The item hits something. |
| TubeKit Item, attachments | Attach Sound, Detach Sound | The item goes on or comes off a mount. On a prop they are left out with a warning. |
| TubeKit Toggle | Sound On, Sound Off | The switch flips. |

A `.wav` file in the project is shipped as it is. Any other audio clip is converted to WAV from its samples, which needs
its **Load Type** set to Decompress On Load. The message says so. Rail clicks come from a game item: see Rail Sounds
From in [Attachments](#attachments).

### Sounds of the game replaced

The profile's **Sound Replacements** list replaces the game's own sounds with yours, everywhere or only on your items,
such as your gun's shot. Each build writes it into the build folder as `items\sounds.json`, with the clips in
`items\sounds`, and TubeKit reads it by itself when the mod starts: generated code and Own Source alike. A mod of sound
replacements alone needs no item. The beginner's page is [A sound for one gun only](weenies/sound-one-gun.md). The file
format, and what can and cannot be replaced, are in [SOUNDS.md](SOUNDS.md).

| Field | What it is |
| --- | --- |
| Sound | The game's sound, `event:/` and the rest, or its ID in braces. The search button lists the game content list's sounds, each with its length and the game's sound sets that use it. The list has sounds after a **Refresh**, which starts the game with its sound on. |
| Clips | Your sounds. One is picked at random each time. A `.wav` or `.ogg` file is shipped as it is. Any other clip is turned into a WAV file, which needs its **Load Type** set to Decompress On Load. |
| Items | Only on these items, separated by commas. The search button adds one: `own:<ID>` for the profile's items first, then the game's items. Empty: everywhere. |
| Mode | **Replace**, **Layer** (both play), or **Mute** (nothing plays). |
| Loop | **Auto** loops when the game's sound loops. **Loop** and **Once** say it outright. |
| Volume, Pitch | The lowest and the highest. Each play picks one between them. The same twice: fixed. |
| Levels | Only in these levels, separated by commas, such as `Sandbox_IndoorRange`. |
| Surfaces | Only for impacts on these surfaces, separated by commas, such as `Metal`. The search button adds one. |
| Line | Only for one voice line, by its key as the sound names switch writes it. |
| Priority | Which of two replacements of the same sound wins when both fit the same way: the higher number. |

The checks name each replacement as `Sound replacement 1 (event:/...)`, under the list. A build reads the written
`sounds.json` back with TubeKit's own reader. Sound replacements need **TubeKit Version** 0.5.0 or newer, and the check
warns until it is.

## Rounds, magazines, and guns

A round, a magazine, or a gun is made from a game item of the same kind, its **template**. In the game, TubeKit copies
the template, draws the copy with your parts, gives it the values you set, and lists it in the VendO as an item of its
own. The template does the work: the action, the fire control, the feed, recoil, the sounds, the effects, the hands'
hold, and the physics. You bring the look and the numbers. A value you leave off is the template's.

| Kind | Component on the root | Template | Starter |
| --- | --- | --- | --- |
| A round | TubeKit Round | A game round, such as `Round_9x19mm_FMJ_115gr` | **GameObject > TubeKit > Round** |
| A magazine | TubeKit Magazine | A game magazine, such as `GPistol_9mm_17rd_Magazine` | **GameObject > TubeKit > Magazine** |
| A gun | TubeKit Firearm | A game gun of class `SelfLoadingFirearm`, such as `G17Gen3` or `M4A1` | **GameObject > TubeKit > Pistol**, **Rifle** |

The component goes beside TubeKit Item and decides the kind: TubeKit Item's Kind is not used. TubeKit Item keeps
**ID**, **Display Name**, **Content ID**, **Default Surface**, and the VendO group. The mass is on the kind's component.
Drag, gravity, grabbing, toggles, grab points, and attach points are the template's, and the check warns about any of
yours that is left out. The profile's **TubeKit Version** must be 0.2.0 or newer: the check warns, and a starter or an
item added to the profile raises it. Top Steps, Own Rail, and Well Entry need 0.3.0 or newer, and the check warns
about those too.

The starters build in the template's frame with sizes that work in the game:

| Starter | Template | What it makes |
| --- | --- | --- |
| Pistol | `G17Gen3` | Frame (a TubeKit Part, Frame), Grip, Slide (a TubeKit Part, Slide), and a Muzzle point |
| Rifle | `M4A1` | Receiver (a TubeKit Part, Frame), Handguard, Barrel, Stock, and Grip |
| Magazine | `GPistol_9mm_17rd_Magazine` | Body and Base, the root where it meets the well |
| Round | `Round_9x19mm_FMJ_115gr` | Case and Bullet, the root at the case head |

### The template and its sheet

**Template** has a search button that lists the game's rounds, magazines, or guns from the game content list, only those
that can be a template. The content list says so of each item with its `template` field, checked by TubeKit's own run
time, and gives the reason when one cannot be. It also lists a gun's `class` and a magazine's `container` (a magazine,
a clip, a cylinder, or a speedloader). A warning names a template that cannot be one, with the reason. A content list
made by an older TubeKit has no `template` field: the warning then goes by the gun's class and the sheet, and a line
asks you to refresh the list.

You cannot see the template, since the project holds nothing of the game. A **template sheet** tells you where its parts
and points are, in numbers, read from your own game: [TEMPLATE_SHEET.md](TEMPLATE_SHEET.md) has the format. **Make
Sheets**, in the TubeKit window or in the Template Sheet group of the kind's inspector, starts the game on the desktop
for a minute or two and reads a sheet of every template the mod's items name. The game must be closed. The sheets go
to `UserSettings\TubeKit\templates`, which stays on your PC.

With a sheet, the Scene view draws the template behind your model while the item is selected or its prefab is open:
each object the template draws as a wire box, green where a part of yours replaces it, gray where it is hidden, and
orange where the template still draws it. Points are small axes with their names. A magazine shows its top round and
its stack, a round its live round. The template is drawn where your points put it: an Action point moves the
chamber, the slide, the bolt, the barrel, and the well, a Muzzle point the muzzle, and each other point and each part
with Pivot on its own object. The sheet lists what the action and the muzzle move. For a model of a layout of its own,
the hidden objects nothing moves are drawn faint. **Show in Scene View** in the Template Sheet group turns it off and on. A value that
is off shows the template's number from the sheet. The checks then also warn about a part, a rail, or a point the
template does not have, a round far from its template's size, and a magazine whose model does not reach the template's
body.

**A value left off.** A number such as **Capacity** or **Velocity Scale** has a switch before it. Off, the line says
`template's`, and the package leaves the value out. On, the item uses the value beside it.

### A round

TubeKit Round. The root is the case head, and +z points toward the bullet. Every drawn part has a mesh with one
submesh, or one of Unity's built-in meshes, and one material.

| Field | What it is |
| --- | --- |
| Template | The game round it is made from. |
| Caliber | Empty or `template's`: the template's caliber. `own:<ID>`: a caliber of the mod's own. See [A cartridge of your own](#a-cartridge-of-your-own). |
| Mass | The live round's mass in kilograms. |
| Live Nodes | The parts drawn on a live round. Empty: every drawn part not in Spent Nodes. |
| Spent Nodes | The parts drawn on a spent case. Empty: the template's spent case. |
| Projectiles | Projectiles per shot, 0 or more. 0 is a blank. |
| Velocity | The base muzzle velocity in m/s. Not with Velocity Scale. |
| Velocity Scale | A factor on the template's velocity. |
| Pressure Scale | A factor on the template's peak pressure. It changes how gas guns cycle. |
| Recoil Scale | A factor on the template's recoil. |
| Spread, Inaccuracy | MOA. Inaccuracy is added to the gun's and may be below 0. |
| Own Projectile | On: a projectile of its own, with Mass, Diameter, Length, Damage Scale, and Drag Scale. Off: the template's. |
| In Loot | The round may turn up as loot. |

The [round recipe](recipes/unity-round.md) goes through it.

### A magazine

TubeKit Magazine. The root is the point that meets the well: your model hangs below it as the template's does. The
template's top round, feed, and grab points are used.

| Field | What it is |
| --- | --- |
| Template | The game magazine it is made from. |
| Fit | Empty or `template's`: the template's magazine fit. `own:<ID>`: a fit of the mod's own. |
| Mass | The empty magazine's mass in kilograms. |
| Capacity | Rounds it holds, 1 or more. The template's stack is lengthened to it. |
| Visible Rounds | Rounds drawn, from the top, from 0 to the capacity. |
| Hide Template | Auto (Body when a part of yours draws, else None), Body (every renderer of the template but the follower, the spring, and the rounds), All, None, or Listed, with **Hide Template Names**. |
| Follower | The part drawn as the follower. Empty: the template's. |
| Spring | Whether the template's spring is kept. Off: kept when Follower is empty. |
| Own Stack | On: a stack of its own, with Spacing, Straight, Curve (Template, Straight, or Radius), Curve Radius, Per Round Position, Per Round Rotation, and Top Steps. Off: the template's. |
| Top Steps | Under Own Stack: meters along the stack from the top round to each of the next rounds in turn, for a model with witness holes. The game draws the first rounds under the top one further apart than the rest, so holes cut for the model's own stack read high. The rounds below keep the game's steps. Empty: the game's. A converted magazine gets them from its holes. See [ITEM_PACKAGE.md](ITEM_PACKAGE.md#top-steps). |
| Colliders | Auto (yours when a part has a collider, else the template's), Nodes (yours replace the template's), or Template. |
| Calibers | The calibers it takes: `template`, `own:<ID>`, or a game caliber's ID. Empty: the template's. |
| In Loot | The magazine may turn up as loot. |

The [magazine recipe](recipes/unity-magazine.md) goes through it.

### A gun

TubeKit Firearm. The root is the template's root: build the model in the template's frame, so the grip, the well, and
the chamber line up with the template's. The template must be a `SelfLoadingFirearm`: a handgun with a slide, a
closed-bolt rifle or submachine gun, or a blowback gun. It takes the template's magazines and rounds.

| Field | What it is |
| --- | --- |
| Template | The game gun it is made from. |
| Mass | The gun's mass in kilograms. |
| Hide Template | All (every renderer of the template), Bound (only the parts a part of yours is bound to), or Listed, with **Hide Template Names**. |
| Colliders | Auto, Nodes, or Template, as for a magazine. Your colliders move with the part they are bound to. |
| Slide Travel | Meters: how far the slide or carrier is drawn to move. The simulated travel stays the template's. |
| Recoil Factor | A factor on the template's recoil. |
| Inaccuracy MOA | The gun's inaccuracy. |
| Shot Sound From | A game gun whose shot sound it uses. Empty: the template's. |
| Keep Tags | On: the template's classification tags are copied, so goals that ask for its action count this gun. |
| Calibers, Fits | What its chamber and its well take: `template`, `own:<ID>`, or a game caliber's or fit's ID. Empty: the template's. |

**TubeKit Part** on a part of yours draws it as a part of the template. The part keeps where you put it in the gun's
frame, and from then on moves with the template's part, its children with it. Parts without a TubeKit Part are fixed to
the frame.

| Field | What it is |
| --- | --- |
| Role | Frame, Slide, Bolt, Barrel, Trigger, Hammer, Safety, Selector, Slide Stop, Magazine Catch, Charging Handle, Dust Cover, Stock, Recoil Spring, or Extractor: TubeKit finds the template's object for it. A role the template does not have is skipped with a warning. Object Name: the template's object named below. |
| Object Name | For Object Name: the template's object, such as `G17Gen3_Slide`. With a sheet, the search button lists them. |
| Pivot | Off: the part turns about the template's own pivot. Leave it off for a model built on the template's layout. On: the template's part is first moved to this node's origin, so it turns where your model has it. Turn it on for a trigger, a hammer, or a lever of a layout of your own. Not shown for Slide, Bolt, and Barrel, which the Action point places. With a sheet, a line says how far the template's pivot is from the node while Pivot is off. |

**TubeKit Point** on an empty child moves a point of the template there: its position and axes are the point.

| Role | What moves to it |
| --- | --- |
| Muzzle | The muzzle and its mount, +z along the bore. |
| Action | The chamber. The slide or bolt, the barrel, and the well move with it by the same offset, so the template's magazines still feed. |
| Main Grip, Fore Grip | The template's grab point of that meaning. |
| Stock | The template's stock point. |
| Rail | The template's attachment mount named in **Rail Name**. With **Own Rail** on, a rail of the gun's own instead, which the template does not have. |
| Well | The magazine well: where the magazine's root sits when it is in, turned as this point. |
| Well Entry | Where the magazine's root is as it starts into the well. It slides from here to the Well point, turned as the well, so the line between them is the well's path and its length. The Scene view draws the path, with a tick every 10 mm, its length, and its angle from the well's y axis, while either point is selected. A converted gun gets it from the first game's magazine eject point. |

**Own Rail** makes the point a rail the game builds on the gun: its middle at the point, along its z axis, attachments on
its +y side (turn a rail under the gun so +y points down). **Rail Length** is its length in meters, centered on the
point, and an attachment snaps every 10 mm along it. **Mount Type** is a mount type's full content ID, empty for the
Picatinny rail. **Rail Name** names it, empty for the GameObject's name. Put it under a part, such as the slide, and it
moves with the part. The Scene view draws it with its length, its 10 mm places, and its side. The checks warn when the
template already has a mount of that name, or a rail within 15 mm: move the template's rail then, with Own Rail off.
See [ITEM_PACKAGE.md](ITEM_PACKAGE.md#rails-of-a-guns-own).

One child may hold several points. TubeKit Firearm's inspector lists the parts and points under **Parts and Points**,
each a line that selects it, and **Add Point** adds a Muzzle point, at the template's muzzle when there is a sheet.

The [first gun recipe](recipes/unity-first-gun.md) goes through it.

### A cartridge of your own

A caliber or a magazine fit of the mod's own keeps the mod's rounds and magazines apart from the game's: the game's
guns refuse them, and the mod's gun refuses the game's. Add one to the profile's **Definitions**:

| Field | What it is |
| --- | --- |
| Kind | Caliber or Magazine Fit. |
| ID | Letters, digits, and underscores, unique in the mod. Items name it as `own:<ID>`. Keep it between releases. |
| Display Name | The name the game shows. |
| Template | The game caliber or fit it is copied from, such as `RoundType_9x19mmParabellum` or `RC_Magazine_GPistol_9mm_FullSize`. |
| Content ID | Only to keep the content ID of an earlier release. |

Then the round's **Caliber**, the magazine's **Fit** and **Calibers**, and the gun's **Calibers** and **Fits** name it.
A definition nothing in the mod uses is a warning. The [own cartridge recipe](recipes/unity-own-cartridge.md) goes
through it.

### What this version does not do

- Only self-loading guns have templates. Bolt actions, break actions, revolvers, and pump and lever guns do not.
- A gun's sounds are the template's, or the shot sound of another game gun. Sounds of your own on the gun come from
  the profile's **Sound Replacements**, kept to the gun with `own:<ID>`, not from a field of the gun. See
  [Sounds of the game replaced](#sounds-of-the-game-replaced).
- The game's own save files never hold these items. With `[Saves] ModItemsInVault` on in the player's
  `BepInEx\config\retubed.tubekit.cfg`, TubeKit keeps them in files of its own beside the saves: in the vault, in the
  hands, the pockets, and the quick belt, and in the InVentO. The setting is off by default. Off, a round of yours in a
  game magazine or chamber is saved as the game round it was made from, so a save loads the same without the mod.

## Hand shapes

The game draws the player's hand on a grab point in the shape the grab point gives it, and blends in other shapes as
the item's scripts set its states, such as the trigger pressed. You can shape that hand yourself, on the game's own
hand model, in the Scene view. The package holds only what you changed. The game supplies the hand.

It works on every grab point TubeKit builds: a TubeKit Grab Point on a prop or an attachment, and the template's grab
points of a round, a magazine, or a gun. Hand shapes need TubeKit 0.2.0 or newer, so set the profile's **TubeKit
Version** to 0.2.0. An older TubeKit builds the items with the game's hands.

The [prop recipe](recipes/unity-hand-shape.md) and the [gun recipe](recipes/unity-gun-hand-shapes.md) go through it.

### Read the hands from your game

The project holds nothing of the game, so the hand comes from your own game: the **hand sheet**. **Read Hands**, in the
inspector of TubeKit Hand Shapes, starts the game on the desktop for a minute or two and reads the hand's joints, the
bare hand, the gloves your hands wear in a new save, and the grab points of the game item your shapes start from: the
template, or the item the grab point copies. The game must be closed. The sheet goes to `UserSettings\TubeKit\hands`,
which stays on your PC, and the packagers refuse a mod with any of its files. Read it again after a game update.
[HAND_SHEET.md](HAND_SHEET.md) has the format.

The inspector shows Read Hands while something is missing, with a line that says what: `No hand sheet in this
project.` or `No hand sheet of G17Gen3 in this project.` To draw other gloves, read them once in the project's folder
with `tubekit.py hands --gloves <ID>,<ID>`. Read Hands keeps the gloves already read.

### Add TubeKit Hand Shapes

- **On a prop or an attachment,** press **Shape Hands** in the TubeKit Grab Point's inspector. It adds a TubeKit Hand
  Shapes on the grab point's GameObject and selects it. It shapes the grab point it sits on.
- **On a round, a magazine, or a gun,** choose **Shape Hands** in the menu of TubeKit Round, TubeKit Magazine, or
  TubeKit Firearm: a right click on the component's header. It makes a child named after the template's main grip, such
  as `Hands MainGrip`, with a TubeKit Hand Shapes on it, and selects it. **Grab Point** lists the template's grab points
  from the hand sheet, the main grip marked `(main grip)`. For another grab point, add an empty child with **Add
  Component > TubeKit > TubeKit Hand Shapes** and choose its Grab Point. A grab point has one TubeKit Hand Shapes.

On a round, a magazine, or a gun, the hand is drawn where the template's grab point is, moved with your TubeKit Points.
The child's own place is not exported.

### See the hand

Select the GameObject with TubeKit Hand Shapes in a scene, or with its prefab open. The Scene view draws the hand on the
grab point as the game would draw it, and hides Unity's move and turn handles while it is selected. A prefab selected in
the Project window shows only its changes: `Open the prefab, or put it in a scene, to shape the hands.`

| Field | What it is |
| --- | --- |
| **Right**, **Left**, **Both** | The hands drawn. |
| Model | The hand model drawn: **Gloves Worn** (the gloves your hands wear in the game, else the bare hand), **Bare Hand**, or a glove you read. |
| See Through | Draws the hand clear, so the item shows through it. |
| Joint Limits | Keeps each joint within the way a finger bends. Turn it off for an odd grip. |
| Sliders Change | With Both: the hand the sliders, Wrap, and Mirror change. The handles change the hand they are on. |

### Shape the hand

The handles and the sliders change the shape marked under **Shapes**, at first **Main**. What they do is written as
changes against the game's shape. **Edit > Undo** takes each one back.

- **The sliders.** Under **Fingers**, each of Thumb, Index, Middle, Ring, and Little has a **Curl** slider, which closes
  the finger as a finger closes, and a **Spread** slider, which turns it sideways at the knuckle. The **Hand** row moves
  every finger at once.
- **The rings.** Point at a finger, and rings appear on its joints. Drag a red ring to close or open that joint, and the
  green ring on the knuckle to turn the finger sideways. The rings stay on the finger last touched.
- **The fingertip handles.** Each fingertip has a yellow dot. Drag it, and the finger follows to reach it, its bones
  keeping their length.
- **The wrist handle.** Click the blue square on the wrist for a move and turn handle, and place the whole hand on the
  grip with it. Click the square again, or press Escape, to put it away.
- **Wrap.** **Wrap** beside a finger closes it until the hand model touches the item's meshes, and Wrap in the Hand row
  closes every finger. A line names the fingers that closed without touching. Wrap goes by what the item draws in the
  editor, never by its colliders. On a gun it touches only your own parts, as the template is not in the project.
- **Joint Limits** keeps the rings, the dots, and the sliders from bending a joint the way a finger cannot. They are
  TubeKit's own, as the game has none. Turn it off for an odd grip.

### The main shape and the states

**Shapes** lists **Main** and every state of the grab point, each by the blend ID the item's scripts set, such as
`TRIGGER_PRESS`. Mark one to shape it.

- **Main** is the hand when no state is set. The list beside it chooses what its changes start from: **Game**, the grab
  point's shape in the game, or **Open Hand**, for a hand made from nothing. **Clear** takes this hand back to the
  game's main shape.
- **A state's slider** previews it: the hand as the game mixes it when the item's scripts set that state to the
  slider's value. A state moves only some fingers. When it is marked, a line names them, such as `TRIGGER_PRESS moves
  the index finger.`, and only those fingers have handles and sliders.
- **The mark after a state** says where its hand comes from. **follows**: the state takes the main shape's changes, so
  a grip reshaped once carries through the trigger, the safety, and every other state. **own**: the state has changes
  of its own and keeps them, with nothing of the main shape's. **game's**: the state is the game's, as the main shape
  has no changes for it to take.
- **Own** gives a state changes of its own, starting from what is drawn. Changing a state that follows does the same.
  **Drop** takes its changes away, and it follows the main shape again.

### Mirror

**Mirror to Left** fills the left hand of the marked shape from the right by the game's own mirror rule, and **Mirror
All to Left** does the same for every shape of the grab point. When the sliders change the left hand, they read
**Mirror to Right** and **Mirror All to Right**. The mirrored hand is written as changes against its own game shape. The game's left and
right shapes are often not mirrors of each other, so look at the mirrored hand and change it where it differs.

**Changes**, at the bottom of the inspector, says what each hand of each shape changed, such as `Main. Right: 3 joints,
wrist moved 4 mm. Left: the game's.`

### Test in Game

**Test in Game** shows each shaped grip in the game on the desktop. For each hand with changes, the hand goes on the
grab point as the game draws it, and the test takes a picture from each side of the item, then one more with each state
that hand has changes of its own in. See [Testing in the game](#testing-in-the-game). Look at the pictures: they are
the hand as players will see it.

### What this version does not do

- No new states. A hand shape shapes the states the item's own scripts set, the grab point's blend IDs in the hand
  sheet.
- No finger tracking. The hand takes the shapes, and the controllers' buttons and the item's scripts set the states.
- No change to how a grab point matches the hand to the controller: the grab point's place and the settings it copies
  decide that.
- Nothing of the game's hand or gloves goes into a mod's zip. The package holds your changes only, and the hand sheet
  stays on your PC.

## The VendO

The VendO group of TubeKit Item:

| Field | What it is |
| --- | --- |
| Listed | Off: the VendO does not list the item. The mod's own code can still build it. |
| Name | The name the VendO shows. Empty: the item's Display Name. |
| Type | Auto (Attachment for an attachment, else Misc), Firearm, Magazine, Round, Attachment, Explosive, Melee, Tool, or Misc. |
| Folders | Where the VendO lists it. |
| Related | Items the VendO shows beside this one: IDs of this mod's items, or full content IDs. |
| Description | Text the VendO shows. |
| Icon | The VendO's picture, 1024 x 512. Empty: TubeKit draws one from the item in the game. |

**Folders** are tried in order, and the item is listed in the first that exists. Each line has one of four forms:

| Form | Written | Means |
| --- | --- | --- |
| Game folder | `game:<folder ID>` | A folder of the game's VendO, such as `game:ToolsAndToys`. |
| Item's folder | `item:<game item ID>` | The folder that holds a game item, such as `item:Laser_Nstar`. |
| Mod folder | `own:<mod folder ID>` | A folder the mod's own code makes. |
| Path | `path:<names>` | Folder names from the top, such as `path:Tools and Toys/My Mod`. Missing folders are made. |

Game folders and items have search buttons. The line under the list says where the item will be listed, such as
"Listed in Tools and Toys in sandbox levels.", and names a folder the game does not have. An empty list means Tools and
Toys. The VendOs of sandbox levels list every listed item. The Hub's VendO and the Facility's list only a round, a
magazine, or a gun the Hub and Facility group sells, and the line then adds where, such as ", and in the Hub and the
Facility from level 2". The forms are the ones
[vendo-folders.md](recipes/vendo-folders.md) explains.

**The picture camera**, **TubeKit > VendO Picture** or **Take Picture** on the item, shows the selected item as the
VendO shows it. Choose the **View**: Side (the default for an attachment), Three Quarter (the default for a prop), or
Free, with **Turn** and **Tilt**. **Take Picture** writes `<ID> Picture.png` beside the item's prefab, in the VendO's
1024 x 512 form, and sets it as the item's Icon. The item needs an ID first. The camera uses the same framing,
lighting, and ground as the pictures TubeKit draws in the game. Toggles show their starting state, and the item's own
lights are off.

A picture of your own must be 1024 x 512, drawn 1.5 times narrower than true, as the VendO stretches it to 3:1. Any
other size is an error. An item with no Icon gets a picture drawn by TubeKit in the game.

### Buttons on the main page

The profile's **VendO Buttons** puts buttons of the mod's own on the VendO's main page, after the game's, in the
list's order. A press opens one of the mod's items or a folder in the item spawner. Each button has:

| Field | What it is |
| --- | --- |
| Id | The button's own ID, such as `Crates`. Letters, digits, and underscores. Unique in the mod. |
| Name | The button's name, such as `CRATES`. It is written on the button when there is no picture. |
| Color | The button's color. |
| Picture | A PNG or JPG of 1024 x 256 with the name drawn in it, on a clear background, as the game's own buttons. Empty: the name is written on the button. |
| Opens | **Item**: the item's page in the item spawner. **Folder**: a folder there. |
| Item | For Item: one of the profile's items, listed in the VendO. |
| Folder | For Folder: a folder in one of the four forms above, such as `game:ToolsAndToys`. |
| Sandbox Only | Checked, the default: the button shows only on the VendOs of sandbox levels. Unchecked: it shows on every VendO, the Hub's and Facility runs' included. |

Buttons need the profile's **TubeKit Version** at 0.3.0 or newer, and the check warns until it is. The Hub's VendO
lists only unlocked items, so an item or a folder of mod items opens empty there. Keep Sandbox Only
checked for those. No button ever shows on the Hub's onboarding VendO. The buttons are made by generated code only.
With Own Source, add them in your code with `mod.Vendo.AddButton`, as [vendo-button.md](recipes/vendo-button.md)
shows. A button that runs code of its own needs Own Source too.

### The Hub and the Facility

The Hub and Facility group of TubeKit Item sells a round, a magazine, or a gun in the Hub's VendO and in the VendOs of
Facility runs. It writes the item's `hub` part and makes the package format 5 (see
[ITEM_PACKAGE.md](ITEM_PACKAGE.md#the-hub-and-the-facility)).

| Field | What it is |
| --- | --- |
| In The Hub And Facility | Off, the default: the item is in the sandbox VendOs only. On: sold in the Hub and the Facility. It needs Listed in the VendO group. |
| Meat, Mustard, Metal | The price, 0 to 30000 each. A box left off is the template's. All three on at 0 is free. |
| Unlock By Level, Unlock Level | The player level, 1 to 30, from which every VendO that charges lists the item. 1 is from the start. Off: no level unlock. |
| Chip Levels | The campaign's Facility levels whose VendOs can carry the item on a chip. All six is written as `all`. Nothing: no chip. |
| Chip Chance | The chance that one VendO of those levels carries it, 0.01 to 1. |

Under the price a line says what the RecyclR pays back, by the game's rule: "Recycles for 8, 2, 9 at the start and 30,
7, 35 at the last upgrade" for a price of 60, 15, 70. There is no recycle value to set. With a box left off the line
says the template's price applies. Props and attachments are not sold yet: the check warns and leaves the part out. The
player's TubeKit sells the item only with `[Saves] ModItemsInVault` on. The profile's **TubeKit Version** must be
0.4.0 or newer, and the check warns until it is.

## Checks

Checks run while you work. Their messages appear:

- in the item's inspector, at the bottom
- in the profile's inspector and the TubeKit window, under the field they are about
- in the TubeKit window's Problems list, with the item's ID before each line

A message says what is wrong and what to do, and names fields as the inspector shows them. Errors stop a build.
Warnings ask once. Notes are for your information. Click a line in the Problems list to select its object. A button on
the line repairs it when the check has a fix: **Make an ID from the name**, **Fix the ID**, **Use the GameObject's
name**, **Move the scale into the children**, **Make names unique**, **Set the scale to 1**, and **Clear Grab Point**.

**A scene copy with changes.** The build reads the item's prefab, never a copy of it in a scene. When a copy in an open
scene has changes its prefab does not have, a warning says "The scene copy of `<prefab>` has changes its prefab does not
have. Only the prefab goes into the mod." **Apply to Prefab** puts the changes into the prefab, and **Revert** takes them
off the copy. The copy's own place and turn in the scene do not count. The starters of **GameObject > TubeKit** leave a
copy in the scene and select the prefab, so the Inspector edits what the build reads.

The fast checks run as you edit. **Check**, in the TubeKit window or on an item, also exports the package in memory and
runs TubeKit's own reader on it, the same reader the game uses. Its messages start with one of these:

- `The game cannot read the package.` The whole package would be unavailable.
- `The game skips this item.` The game would leave the item out.
- `The game's check:` A warning the game would write in its log.

A package the editor accepts is a package the game reads, with the same messages. **TubeKit > Check Selected Item**
checks the items of the selection and shows the result in the TubeKit window.

The check also warns about things that read well in the editor and badly in the game: an item that draws nothing, more
than 100,000 triangles, colliders of the wrong size, a mount sensor far from the attach point, and an attach point
upside down.

## Testing in the game

**Test in Game** runs the mod's self-test in the game on the desktop, without a headset. The game must be closed. It
starts in a window, without sound, with a new save folder and only TubeKit and this mod. Your own mods, settings, and
saves stay as they are. It goes to the Hub, runs the test, and quits.

With Generated code, the build holds a test suite named `items`. It starts in the Hub with the hand shapes, then runs
in the Indoor Range. It checks that:

- TubeKit's items work on this game build, and the item package was read with no item left out
- TubeKit makes rounds, magazines, and guns on this game build, when the mod has them (the features `Items.Rounds`,
  `Items.Magazines`, and `Items.Firearms`). When one is not available, the test stops there with the reason

When the mod has [hand shapes](#hand-shapes), in the Hub:

- TubeKit's hand shapes work on this game build (the feature `Items.Hands`). When they do not, each check of a shaped
  grip fails with the reason
- for each listed item with hand shapes, spawned 1.2 m above the floor in front of the player and held still there, and
  for each hand with changes on one of its grab points: the hand goes on the grab point at its shape
- a picture from each side of the item shows the wrist and the index fingertip, with nothing of the level in front of
  them, and is not black
- each state that hand has changes of its own in is held at 1, and one more picture from the hand's side shows the
  hand

Then, in the Indoor Range, for every item the VendO lists:

- the item is in the VendO's list
- it spawns as the VendO spawns it, and a prop or an attachment is a TubeKit item in the level
- it stays above the ground and comes to rest within 6 seconds. A round is held still instead, as a round rolls
- its picture is not black
- an attachment goes on a rail of a game M4A1 spawned for the test, and comes off again
- each toggle turns on and off, and the parts and lights it shows follow it
- a light that no toggle switches shines

Then it fires the rounds, magazines, and guns, each from a gun and a magazine spawned for it and held still in front of
the player:

- **A gun** gets a magazine it takes and a round that magazine holds: the mod's own first, else the game's. Filled,
  seated, and chambered, three pulls must fire three shots out of the muzzle, eject three cases, and leave the gun where
  it was. A gun with an automatic mode then fires one short held pull, which must fire more than one shot.
- **A magazine**, filled, must hold its capacity, seat and lock in a gun that takes it (the mod's own first), feed two
  shots, and come out again.
- **A round** is fired from a gun of its caliber, the mod's own first. A projectile must leave faster than 0 m/s. With
  Velocity or Velocity Scale on, the template round is fired from the same gun as the base, and the round's muzzle
  velocity must be within 5 % of the base times Velocity Scale, or times Velocity over the template's base velocity.
- A gun with a magazine fit of the mod's own is fired with the mod's own magazine, and a gun with a caliber of the mod's own with the mod's own round.

At the end it clears every spawned item with Clear Everything and checks that none is left. Items with Listed off are
not tested. Nothing of the test is saved.

**The pictures.** The test takes pictures as the game draws the item, so you see your item in the game without a
headset: one of each item at rest, one of each attachment on the rail, one per toggle while it is on, and the hands on
each shaped grip. The TubeKit window shows them as thumbnails under the test's line. A click opens the file. An item's
picture that cannot be taken is a line in the log, not a failed check. A hand's picture is a check.

| File | When |
| --- | --- |
| `items_<ID>_<grab point>_<hand>_from_right.png`, `_from_left.png` | A hand on a shaped grab point, from each side of the item. `<hand>` is `right` or `left` |
| `items_<ID>_<grab point>_<hand>_<state>.png` | That hand with a state of its own held at 1, from the hand's side |
| `items_<ID>.png` | The item at rest |
| `items_<ID>_mounted.png` | An attachment on the rail |
| `items_<ID>_<toggle>_on.png` | While that toggle is on |
| `items_<ID>_fired.png` | A gun after its shots, from its right side |

In a hand's picture name, every character of the grab point and the state but letters, digits, and `-` is `_`, so the
G17's main grip of a gun `Pistol` gives `items_Pistol__MainGrip_right_from_right.png`.

Each check's line, PASS or FAIL with its detail, goes to the output. The line under the buttons gives the count. The
pictures and the results file are in `<project>\TubeKitBuild\<Assembly Name>\selftest_out\items`, with the game's log.

The test shows that each item is built, draws, lies still, fits a rail, switches, feeds, and fires, and how the hands
sit on it. How it feels in the hand needs a headset: **Build and Install**, then press **Play** in RETUBED.

The test's code is in the build folder's `src`: `SelfTestItems.cs`, `SelfTestGuns.cs` for rounds, magazines, and guns,
and `SelfTestHands.cs` for hand shapes, with the list of the mod's shaped grips at its top. Read it to learn the test
calls, as [firearm-test.md](recipes/firearm-test.md) and [hand-shape-test.md](recipes/hand-shape-test.md) explain them.
It is written again at every build.

## Your own code

With **Code** set to Generated, TubeKit writes the plugin at every build into the build folder's `src`: it loads the
item package, lists every item with a VendO part, and writes one line in the log with the count. Do not edit it there.
The next build writes it again.

For your own behavior, set **Code** to Own Source and **Source Folder** to a folder of `.cs` files in the project's
folder, outside `Assets`, such as `ModSource\FieldKit`. Unity does not compile it. The build copies its `.cs` files into
`src` and compiles them with RETUBED's compiler. `tubekit.json` and the item package are still written from the
profile, and `ModInfo` holds the profile's GUID, name, version, author, and TubeKit version. Your plugin loads the
package itself:

```csharp
// compile: file
using BepInEx;
using TubeKit;

namespace FieldKit
{
    [BepInPlugin(ModInfo.Guid, ModInfo.Name, ModInfo.Version)]
    [BepInDependency(TubeKitInfo.Guid, ModInfo.TubeKit)]
    public class FieldKitPlugin : BaseUnityPlugin
    {
        void Awake()
        {
            var mod = TubeMod.Register(this);
            // the item package the profile's items were exported to: items\items.json beside the DLL
            var pack = mod.Items.LoadPackage("items");
            if (!pack.Status.IsAvailable)
            {
                mod.Log.Error(ModInfo.Name + " cannot read its items: " + pack.Status.Reason);
                return;
            }
            mod.Vendo.AddPackage(pack);
        }
    }
}
```

What you can do from there is in the [recipes](recipes/README.md): settings pages, an item's own behavior before it is
built ([item-package.md](recipes/item-package.md)), and game patches. Put self-tests in files named `SelfTest*.cs`, as
[self-test.md](recipes/self-test.md) shows: the players' build leaves them out. **Test in Game** runs the suite named in
the profile's **Test Suite**, or the mod's only suite when it is empty.

## Importing an item package

**TubeKit > Import > Item Package...** asks for a folder with `items.json` and makes, under `Assets\<the folder's
name>` (the parent's name when the folder is named `items`):

| Folder | What |
| --- | --- |
| `Textures` | The `.f45t` textures, copied as they are, shown as textures |
| `Meshes` | The meshes |
| `Materials` | Materials on TubeKit/Item Preview |
| `Sounds` | The sounds |
| `Icons` | The VendO pictures |
| `Items` | One prefab per item, named by its ID |

It also writes `Import Record.asset`: where the items came from. The prefabs are added to the profile open in the
TubeKit window. A round, a magazine, or a gun gets its kind's component, its parts their TubeKit Parts, and its points
their TubeKit Points. The package's definitions go to the profile's Definitions. The output says what was made and
which items were not imported, with the reason, such as an item the game's reader skips. An import over an earlier one
replaces the assets in place, so references to them hold. Exporting what was imported gives the same package.

## Importing an H3VR mod

**TubeKit > Import > H3VR Mod...** opens a small window:

| Field | What it is |
| --- | --- |
| The mod | A zip, a folder, or a bundle, chosen with **File...** or **Folder...** |
| This mod is my own work | On only for a mod you made, or one whose author gave you permission to share it |
| Grab Points Copy | Optional. A game item, such as `Laser_Nstar`. Each converted prop and attachment gets a grab point named Grip on its root that copies that item's first hold, at the first game's hold point when it had one. Rounds, magazines, and guns keep their template's grab points. |
| Rail Sounds From | Optional. A game item whose rail clicks every converted attachment uses. |

Both game item fields apply to every item of the mod. Press **Import**. TubeKit's converter turns the mod into an item
package in a temporary folder, and the package is imported as above, into `Assets\<the mod's name>`. The converter's
lines go to the TubeKit window's output. The converter reads the mod's files as data and runs nothing from them.

What comes across for props and rail attachments: meshes, textures, materials, colliders with their surfaces, mass
and drag, names, the VendO entry and its picture, and for an attachment, its mount type, its mount sensor, an attach
point at the root's origin, its rail footprint, and its attach and detach sounds. Rounds, magazines, and guns become
items made from a game template: the converter chooses the template and binds the gun's parts, with Pivot on, as a
first-game model has its own layout. The package's calibers and fits go to the profile's Definitions. The working part
of a light or laser, script library behavior, and skinned meshes do not come across. The converter's lines name what it
left out. [PORTING_H3VR.md](PORTING_H3VR.md) has the whole list.

**The conversion rows.** After an import of a mod with rounds, magazines, or guns, the TubeKit window shows
**Converted:** with the mod's name and a row per item: its ID (a click selects its prefab, and the tooltip says why
that template and what is bound and dropped), its kind, the template with a search button, and for a gun "N bound, M
not": its parts bound to the template's, and the first-game parts with none. Choose another template in a row and the
row says "changed". **Convert Again** converts the mod again with the templates of the rows and the project's sheets,
replacing the items in place. **Hand Work** opens the converter's notes: what is bound, what was dropped, and what to
check in the game. When templates have no sheet, a line names them with **Make Sheets**: once the sheets are made, the
window asks to convert again, so the models line up with their templates. **Hide** hides the rows.

**Whose content it is.** Off, **This mod is my own work** marks the items as someone else's, and the zip cannot be
made. The marker stays with the imported items, and a note in the Problems list says so. When the items are yours
after all, turn on **Converted Items Are Mine** on the profile. Ship nothing of another author's mod without their
permission.

What to add or check by hand afterwards:

- **Grab points** of props and attachments. Without Grab Points Copy, none are made: add a Grab Point to each. With
  it, check that one game item's hold suits each, and move or change the Grip where it does not.
- **Rail Sounds From** on each attachment, when it was left empty at the import, or it clicks silently.
- **The attach point.** Check its axes with the gizmo: y out of the rail, z along it.
- **The surfaces.** Where the converter knows no game surface for a first-game material, it uses `MildSteel_10mm`.
- **The VendO folders**, the description, and the Icon. Take a new picture when the first game's one looks wrong.
- **Lights and switches.** A first-game flashlight comes across as a plain attachment. Add the light, the toggle, and
  Show When yourself.

The [import recipe](recipes/unity-import-h3vr-mod.md) goes through it.

## Several mods in one project

Each mod is one profile. Switch between them with the list beside the profile in the TubeKit window, and make one with
**New**. Each profile builds into its own folder, `<project>\TubeKitBuild\<Assembly Name>`, so every profile needs its
own Assembly Name. New items go into the `Items` folder beside the open profile, and imports are added to it. Give each
profile its own GUID.

## From the command line

The package runs a profile's steps with no window, for a script or a build server. Close the editor on that project
first: Unity opens a project once.

```powershell
& "<Unity 6000.3.3f1>\Editor\Unity.exe" -batchmode -projectPath <project> `
  -executeMethod TubeKit.Unity.Editor.TubeKitCommandLine.Run -tubekitProfile "Rail Kit" -tubekitStep test -logFile -
```

| Option | What it does |
| --- | --- |
| `-tubekitProfile` | The profile: its asset path, file name, mod name, or GUID. |
| `-tubekitStep` | `check` (the checks, nothing written), `export`, `build`, `install`, `zip`, or `test`. |
| `-tubekitSetup` | Runs Set Up Project first. Without `-tubekitProfile`, it then uses the project's only profile. |

Every line in the log starts with `[TubeKit] `. The last is `[TubeKit] <step>: ok` or
`[TubeKit] <step>: failed at <step>, N errors`. `zip` also names the zip, and `test` gives the count and each picture.
Unity exits with 0 when the step worked, 1 when it failed, and 2 for bad arguments. A project made with `unity-new`,
set up with `-tubekitSetup`, and tested this way passes with its three sample items. See TubeKit's `tools\README.md`.

## What is not supported yet

- Guns that do not load themselves. See [What this version does not do](#what-this-version-does-not-do).
- Lasers, sights, and other working parts of an attachment beyond a light and its switch.
- Mount types of your own. `own:<id>` mounts fit nothing yet.
- Levels made in the editor. Levels are built in code, see [sandbox-level.md](recipes/sandbox-level.md).
- Mod code compiled inside Unity. Own Source is compiled by TubeKit's tools.
- Trying an item in Unity's play mode. Use **Test in Game**.
- Skinned meshes, animations, particle systems, and audio sources on an item.
- New hand states and finger tracking. See [Hand shapes](#what-this-version-does-not-do-1).
- Shaders other than URP Lit, Simple Lit, Unlit, and TubeKit/Item Preview.

## Troubleshooting

| You see | Do this |
| --- | --- |
| `Choose the RETUBED folder, the one with RETUBED.exe.` | Press **Choose...** in the checklist and pick the folder with `RETUBED.exe`. |
| `TubeKit is not installed in RETUBED. Install it on the Mods page.` | Install TubeKit's zip on RETUBED's Mods page. |
| `RETUBED's Python is missing in <folder>. Update RETUBED.` | Update RETUBED. |
| `No game content list. ID fields have no search lists.` | Press **Refresh**, or type IDs by hand. |
| `URP's Lit shader is not in this project. Run TubeKit > Set Up Project first.` | Run **TubeKit > Set Up Project**. |
| `The project has no render pipeline. Run TubeKit > Set Up Project.` | The same. |
| `<name> is inside a prefab. Unpack the prefab first, or select nothing to make the item from shapes.` | Unpack the prefab instance, or select its root. |
| `Build stopped: N errors. Fix them and try again.`, or the same with `Build and Install`, `Make Zip`, or `Test in Game` | Fix the errors in the Problems list. A click selects the object. |
| `The scene copy of <prefab> has changes its prefab does not have. Only the prefab goes into the mod.` | Press **Apply to Prefab** to keep the changes, or **Revert** to drop them. |
| `The game from <RETUBED> is running (process N). Close it, then ... again.` | Close the game. |
| `Another copy of this mod is installed (...). BepInEx would load both.` | Remove the other copy on the Mods page. See the two install folders under [The TubeKit window](#the-tubekit-window). |
| `BepInEx is not in <RETUBED> ...` | Check **Mods on** on the Mods page. |
| `No zip can be made with the name "...".` | Use only the letters A to Z, digits, and spaces in the profile's Mod Name. |
| `The description is empty.` | Write one sentence in Description. Make Zip needs it. |
| `... came from a converted mod that is not marked as yours.` | Ship it only when it is yours, with Converted Items Are Mine on. Otherwise leave it out of the zip. |
| `The test in the game failed N of M checks. The output names each one.` | Read the FAIL lines and look at the pictures, fix the item, and test again. |
| `Set Test Suite in the profile to the suite to run.` | Own Source with more than one suite: name one in **Test Suite**. |
| `TubeKit's tools took too long and were stopped.` | Read the output above it, and `build.log` in the build folder. |
| `Stopped: Unity reloaded its scripts.` | Unity compiled scripts during the step. Run it again. |
| `The material ... uses the shader ..., which TubeKit cannot export.` | Change the material to URP Lit, Simple Lit, Unlit, or TubeKit/Item Preview. |
| `The sound ... cannot be exported: its samples cannot be read ...` | Set the clip's Load Type to Decompress On Load and press Apply. |
| `The VendO picture ... is W x H.` | Take a new picture, or import yours at 1024 x 512. |
| The converter stops: `The converter could not find the mod or a file it names.` | Choose the mod's zip or folder, or a bundle with its `late_` partner beside it. |
| `The page is not found.` after **TubeKit > Documentation** or **TubeKit > Unity Manual** | Choose the RETUBED folder in the TubeKit window so TubeKit is found. |
| `No hand sheet in this project.`, `No hand sheet of <ID> in this project.` | Press **Read Hands** in the inspector of TubeKit Hand Shapes, with the game closed. |
| `Choose the template's grab point.` | Choose one in **Grab Point** of TubeKit Hand Shapes. |
| `The item is not made from a template. Leave Grab Point empty and put this on a TubeKit Grab Point.` | On a prop or an attachment, use **Shape Hands** in the grab point's inspector. |
| `Open the prefab, or put it in a scene, to shape the hands.` | Open the prefab, then select the GameObject with TubeKit Hand Shapes. |
| `The hand shapes on ... are both for the grab point ...` | A grab point has one TubeKit Hand Shapes. Remove the other. |
| `The grab point ... has no state ..., so the game skips ...` | The state is not one of the grab point's. The message lists its states. |
| `Index closed without touching the item.` after **Wrap** | The finger did not reach the item's meshes. Move the wrist closer, or shape the finger by hand. |
| A box named **Packages with Errors** when a project opens | Unity 6000.3 shows it on some PCs, also for projects without TubeKit's package. **Dismiss** closes it. |

The game's own log is `<RETUBED>\recompdata\mods\BepInEx\LogOutput.log`. The generated plugin writes one line there
with its count of items in the VendO in sandbox levels, and one line per item the package left out.
