# TubeKit for Unity

TubeKit for Unity is a package for the Unity editor that makes RETUBED item mods from prefabs. You set an item up with
TubeKit's components, and the package checks it, exports it as an [item package](ITEM_PACKAGE.md), and builds,
installs, tests, and zips the mod with TubeKit's own tools. It also opens an item package, or an H3VR mod through
TubeKit's converter, as prefabs you can change and ship. It also makes sandbox levels from scenes: see
[Levels](#levels).

Made mods for the first game with MeatKit? Read [FROM_MEATKIT.md](FROM_MEATKIT.md) first. One task at a time is in the
[recipes](recipes/README.md) whose names start with `unity-`.

Mods made this way pass their test in the game on the desktop: props, rail attachments, a rail light with a switch,
and rail mounts converted from a first-game mod. Rounds, magazines, and guns made from a game item, the
[template](#rounds-magazines-and-guns), pass TubeKit's own test in the game. How an item feels in a headset is yours to
try.

## What you need

- Unity 6000.3.3f1. URP 17.3 comes with the project's package list.
- RETUBED 0.3.0 or newer, set up once, with **Mods on** checked on the Mods page.
- TubeKit installed on RETUBED's Mods page. Its tools, this package, and this guide come with it, in
  `<RETUBED>\recompdata\mods\BepInEx\plugins\H3VR2-TubeKit`.

You need nothing of the game's code or assets in the project. Game items, surfaces, mount types, and VendO folders are
named by ID. The package reads the IDs from your own game when you ask it to.

## Make a project

1. Make the project with TubeKit's tools. `<project>` is a new or empty folder, and `--name` is your mod's name.
   **New Unity Project.cmd** in TubeKit's folder asks for both and runs the same command: double-click it.
   **Update Unity Project.cmd** beside it moves a project with a copy of its own (put into `Assets` or `Packages` by
   hand, or a manifest that names an old install) onto the package in TubeKit's folder: it runs `unity-update`.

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

**A project you already have.** In **Window > Package Manager**, press **+**, choose **Install package from disk...**,
and choose `package.json` in `unity\com.retubed.tubekit` of TubeKit's folder in RETUBED. The project then follows each
TubeKit update, as one made by `unity-new` does. Never copy the package into `Assets`. A copy there, an embedded copy
(`--embed`), or a manifest that names an old install stays at its version.

**The package's own copy.** The build reads the generated code's templates from `Editor\Profile\Templates` beside the
scripts that run, wherever Unity found them, and never from another copy. A mod needs only its own parts' templates: the
plugin and the items suite always, and the guns, hands, levels, buttons, gloves, skins, and game parts templates only
when it has them. The checklist has a line when the project's copy differs from RETUBED's: another version, a missing
template, or two copies in one project. **Use RETUBED's Copy** on that line writes TubeKit's line in
`Packages\manifest.json` as `unity-new` does, then sends the project's copy under `Assets` or `Packages` to the
Recycle Bin. A package from elsewhere only gets its line changed. Nothing is written into RETUBED's folder. The button
is not offered when RETUBED has no TubeKit, when its TubeKit is older, when the project holds two copies, or when Unity
gave the project's copy its own script IDs, which the project's items then use.

## The TubeKit window

**TubeKit > TubeKit Window** opens it. It shows one mod profile at a time.

| Part | What it is |
| --- | --- |
| The profile row | The profile shown. The small list beside it holds every profile of the project. **New** makes one. |
| The checklist | The RETUBED folder, with **Change...** to choose another, and the game content list with its number of items and **Refresh**. The content list's line is marked and names both game builds when the list was made on another game build than the RETUBED folder runs. A line about TubeKit's tools shows only when they are missing. A line about TubeKit for Unity shows only when the project's copy differs from RETUBED's (see [The package's own copy](#make-a-project)). A line with a problem has its button, such as **Choose...**, **Refresh**, or **Use RETUBED's Copy**. |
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
| TubeKit Version | The oldest TubeKit the mod runs on. When the mod's items need a newer one, the check warns, with a button that sets it. |
| RETUBED Version | Optional. The oldest RETUBED the mod runs on, such as `0.2.20`. RETUBED installs no update of the mod that needs a newer one. |
| README | A text asset shipped as `README.md`. Empty: a short one with the name, the description, and the items. |
| License | A text asset shipped as `LICENSE`. Empty: none is shipped. |
| Items | The item prefabs. The TubeKit window shows them as its Items list. A mod with sound replacements or levels may have none. |
| Levels | The level scenes, each with one TubeKit Level. **Add Scene** adds a line, **New Level** makes one. See [Levels](#levels). |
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
game shows. Every ID field also takes typed text. Refresh the list after a game update. From TubeKit 1.2.0 the list
also holds each item's size and each Sosig profile's shown name, family, role, and whether the game's own spawner
offers it, for TubeKit Spawn: it reads the prefab of every item, a few seconds more.

## An item prefab

An item is a prefab whose root has a **TubeKit Item**. Everything under the root is the item.

| In the prefab | In the game |
| --- | --- |
| TubeKit Item on the root | The item: its ID, name, kind, mass, grabbing, attachment settings, sounds, and VendO entry |
| Each active child GameObject | A part of the item, with its name, position, rotation, and scale |
| A Mesh Filter and a Mesh Renderer | What the part draws: the mesh, one material per submesh, and Cast Shadows from the renderer |
| One of the built-in shapes **GameObject > 3D Object** makes: Cube, Sphere, Capsule, Cylinder, or Quad | The same shape, drawn by the game at the editor's size, with one material and no mesh data in the package. Unity's older built-in shapes of other sizes (`Sphere.fbx`, `Capsule.fbx`, `Cylinder.fbx`, reached only from code or an old project) and the Plane are written as the meshes they are |
| A Box, Sphere, or Capsule Collider, or a convex Mesh Collider | The part's colliders |
| TubeKit Surface, or the item's Default Surface | The game surface those colliders hit as |
| A Light of type Spot or Point | A light on the part, shining along its z axis |
| TubeKit Laser | A laser, the game's own, shining along the part's z axis. See [Lasers](#lasers) |
| TubeKit Reflex Sight or TubeKit Scope | A sight whose lens the part draws, the game's own. See [Sights and scopes](#sights-and-scopes) |
| TubeKit Mount | A mount other attachments go on. See [Mounts and mount types](#mounts-and-mount-types) |
| TubeKit Attach Point | The point that sits on a mount |
| TubeKit Mount Sensor | The trigger that finds a mount, made of its Box Colliders |
| TubeKit Toggle on the root | A switch the holding hand flips with a button |
| TubeKit Show When | The part and everything under it show only while a toggle is on |
| A child with TubeKit Grab Point | A place a hand holds the item, on its parent part. Not a part of its own |
| TubeKit Round, TubeKit Magazine, or TubeKit Firearm on the root | A round, a magazine, or a gun made from a game item, its template. See [Rounds, magazines, and guns](#rounds-magazines-and-guns) |
| TubeKit Part | On a gun: the part of the template this part is drawn as |
| TubeKit Point | On a gun: where the template's muzzle, chamber, grips, stock, or a rail moves to |
| TubeKit Hand Shapes | How the hands sit and close on a grab point. See [Hand shapes](#hand-shapes) |
| TubeKit Game Part | The part draws a part of a game item, or the whole item, in place of a mesh of its own. See [Game parts](#game-parts) |
| TubeKit Mount Cover | On a gun: the part and everything under it hide while something is on a mount of the gun, or show only then. See [Muzzle mounts and mount covers](#muzzle-mounts-and-mount-covers) |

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

A new item starts from **GameObject > TubeKit > Prop**, **Rail Attachment**, **Rail Light**, **Rail Laser**, **Reflex Sight**,
or **Scope** (also in the Hierarchy's
right-click menu and under **TubeKit > Create**). With a model selected in the scene, the item is made around it: the
model goes under a new root with a TubeKit Item, gets a Box Collider when it has no collider, and the mass is guessed
from its size. For an attachment the root goes to the bottom of the model, where it meets the rail. With nothing
selected, the item is made of Unity's shapes, with URP Lit materials saved beside the prefab. The prefab is saved in
the `Items` folder beside the profile open in the TubeKit window, and added to that profile. With no profile open, you
choose a folder. The prefab is then selected, so the Inspector edits what the build reads, and a copy of it stands in
the scene to look at. Edits made on that copy are not in the mod until they are applied: the checks say so.

**GameObject > TubeKit > Pistol**, **Rifle**, **Magazine**, and **Round** (also under **TubeKit > Create**) start the
kinds made from a template, always of Unity's shapes, whatever is selected. See
[Rounds, magazines, and guns](#rounds-magazines-and-guns). **GameObject > TubeKit > Gloves** starts a glove skin: see
[Gloves](#gloves). **GameObject > TubeKit > Knife** starts a melee weapon: see [Melee weapons](#melee-weapons).
**GameObject > TubeKit > Muzzle Device** starts a muzzle device: see [Muzzle devices](#muzzle-devices).
**GameObject > TubeKit > Skin** starts a skin on a game item: see [Skins](#skins). **GameObject >
TubeKit > Game Part** adds a part of a game item under the selected object of an item: see [Game parts](#game-parts).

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
| Hub and Facility | Sells the item in the Hub and the Facility, any kind. See [The Hub and the Facility](#the-hub-and-the-facility). |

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

### TubeKit Gloves

See [Gloves](#gloves).

### TubeKit Melee and TubeKit Blade

See [Melee weapons](#melee-weapons).

### TubeKit Muzzle Device

See [Muzzle devices](#muzzle-devices).

### TubeKit Game Part

See [Game parts](#game-parts). A TubeKit Skin is not on an item: see [Skins](#skins).

### TubeKit Mount Cover

See [Muzzle mounts and mount covers](#muzzle-mounts-and-mount-covers).

## Materials and textures

The game draws every item with its own standard shader. A package material is a short description of it: color,
roughness, metal, emission, cutout, two-sided, blend, and four textures. The export makes that description from your
Unity materials.

| Shader | What the export does |
| --- | --- |
| **Universal Render Pipeline/Lit** | Converts it. Use it with ordinary PBR textures. |
| **Universal Render Pipeline/Simple Lit**, **Universal Render Pipeline/Unlit** | Converts the base map, color, smoothness (Simple Lit), alpha clipping, render face, and surface type. A note says the game lights it with its standard shader, so it can look different there. A transparent Unlit material is an unlit glow. |
| **TubeKit/Item Preview** | Writes its values as they are. Imported items use it. |
| Any other shader | An error: "Change it to URP Lit, Simple Lit, or Unlit, or to TubeKit/Item Preview." |

From URP Lit, the export takes:

- the base map and color, with the base map's tiling and offset
- the normal map, turned into the game's layout, and its scale
- the metallic map, the occlusion map, and the smoothness (from the metallic map's alpha, or the base map's alpha),
  packed into one map, or the Metallic and Smoothness values when there are no maps
- the emission color and map, when Emission is on
- alpha clipping as cutout, and Render Face Both as two-sided
- Surface Type **Transparent** with Blending Mode **Alpha** or **Premultiply** as lit transparent: the game lights it
  as Unity does, and the base map's alpha times the color's alpha is how much of it shows. Emission and alpha clipping
  do not apply to it. Blending Mode **Multiply** is drawn as Alpha, with a warning. Blending Mode **Additive** is an
  unlit glow. Simple Lit follows the same rules.

Exports of TubeKit 1.1.1 and older drew a transparent URP Lit or Simple Lit material as an unlit glow. Since 1.2.0 it is
lit transparent (item package format 9), so an item exported again with one looks as Unity shows it. The first export
of a project with such a material says so once, and names the materials. For the old glow, use URP Unlit, or TubeKit/Item
Preview's **Transparent** blend. A package exported before keeps its look in the game.

Textures:

- A `.f45t` texture in the project, from an import, is written back byte for byte.
- Every other texture is read, given mips, compressed, and written as `.f45t`.
- A texture above 4096 pixels on a side gets a warning.
- A normal map should have its Texture Type set to Normal map. Packed and normal maps on the preview shader must be
  imported with sRGB off. The checks say so when they are not.

**TubeKit/Item Preview** shows a package material in the editor: an approximation of the game's look, built on URP.
Its fields are the description one to one: **Base Map** with the color beside it, **Normal Map (game layout)** with
its scale beside it once a map is set, **Packed Map (occlusion, roughness, metal)**, **Roughness**, **Metal**,
**Emission** with its map and color, **Cutout**, **Two Sided**, **Blend** (Opaque, Transparent, Additive, or Lit
Transparent), **Vertex Colors** (opaque and Lit Transparent: how much the mesh's vertex colors tint the surface),
**Decal Order** (the see-through blends: -1 for none, or a decal's draw order from 0 to 30), and the base map's Tiling
and Offset. Transparent and Additive are unlit glows. Its textures are taken as they are, so they must already be in the game's layout: a normal
map with y in the color channels and x in alpha, and a packed map with occlusion in red, roughness in green, and metal
in blue. Use URP Lit for ordinary textures. The pictures of [Test in Game](#testing-in-the-game) show the item as the
game draws it.

Not supported, each with a message:

- The specular workflow of URP Lit. Set Workflow Mode to Metallic.
- Render Face Back. Use Front or Both.
- Detail maps and height maps. They are left out.
- A material that is cut out and emissive. The game has no such variant, so it does not glow.
- An additive material, or a transparent URP Unlit one, is drawn by the game as an unlit glow.
- A transparent material that is emissive. The game has no such variant for a lit transparent material, so it does not
  glow.
- Vertex Colors above 0 on a mesh with no vertex colors. Use a mesh with vertex colors, or set Vertex Colors to 0.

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
| Kind | Other, Laser Light, Optic, Grip, or Muzzle. The game sorts attachments by it. Muzzle does not make the item a muzzle device. |
| Mounts | The mount types it fits, as content IDs, such as `extref://footlong.base/1913Rail`, or `own:<ID>` for one of the profile's Mount Types. Empty means the Picatinny rail. The search button lists the profile's mount types first, then the game's. |
| Auto Rail Footprint | On: the length it takes on the rail is its drawn length. Off: **Rail From** and **Rail To** set it, in meters along the attach point's z axis. The Scene view draws them as a red line on the rail. |
| Allow Direct Grab | Its grab points stay usable while it is mounted. |
| Rail Sounds From | A game item whose rail clicks it uses, such as `Laser_Nstar`. Empty: no clicks. |

A mount of the form `own:<ID>` is one of the profile's Mount Types (see [Mounts and mount types](#mounts-and-mount-types)).
A grab point that copies a game foregrip's grip, such as `Foregrip_KVertForegrip`, makes the attachment a foregrip that
aims the gun with the second hand, as the game's foregrips do. **Add Attach Point** and **Add Mount
Sensor** on the item's inspector add both parts. The beginner's page [A rail attachment](weenies/item-rail-attachment.md) goes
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

The beginner's page [A rail light with a switch](weenies/item-rail-light.md) puts the three together. The VendO picture shows each toggle in
its starting state, with the item's lights off.

## Lasers

**TubeKit Laser** goes on a part of a prop or an attachment, not on the root. The beam leaves the part's origin along
its z axis. In the game it is the game's own laser, copied from a game laser: the hand that holds the item by its first
grab point switches it with B or Y, a dot sits where the beam meets the world, and in pockets and storage it does what
the game's lasers do. **Add Laser** on the item's inspector adds one at the front of what the item draws. Turn Allow
Direct Grab off in the Attachment settings, as the Rail Laser starter does: on the game's lasers, a hand on the grip
of a mounted laser holds the gun and switches the laser, and does not take it off.

| Field | What it is |
| --- | --- |
| Copy From | The game laser it copies, such as `Laser_Nstar`: its beam, dot, what the beam stops on, and switch sounds. |
| Color | Off: the game laser's. On: the beam's and the dot's color. Above 1 is brighter. |
| Range | Off: the game laser's. On: how far the beam reaches, in meters. |
| Starts On | The laser is on when the item is built. |

The item needs a grab point, or the laser is left out: the check warns, and **Add Grab Point** adds one. A laser whose
z axis is more than 5 degrees off the attach point's warns, and **Align With Rail** turns it to the attach point's. A
toggle on Secondary in the same item flips with the laser, and the check says so. The Scene view draws the beam's
direction. See the [laser recipe](recipes/unity-laser.md).

## Sights and scopes

A sight is the game's own, copied from a game sight, on a part that draws the lens: a Quad, or a disc of your own, in
the part's x and y plane, with the part's z axis pointing from the eye to the target. In the game the copied sight's
lens material replaces the part's. An item has one sight. The Scene view draws the sight's line along the lens's z.

**TubeKit Reflex Sight**, for a reflex or holographic sight: the reticle is drawn far ahead on the sight's line, so it
stays on the aim point, and the game's sight settings menu sets its color, brightness, and zero.

| Field | What it is |
| --- | --- |
| Copy From | The game sight it copies, such as `Reflex_MicroT2`. |
| Holographic | Game's, On (drawn as a holographic sight), or Off (drawn as a reflex sight). |
| Distance | Off: the game sight's. On: how far away the reticle is seen, in meters. |
| Reticle | A picture of the reticle: white where it shows, black or clear elsewhere, the aim point in the middle. Empty: the game sight's reticles. The export writes the mark into both the color and the alpha. |
| Reticle Size | How wide the whole picture is seen, in degrees. |
| Colors | The colors the player steps through, the first at the start. Empty: the game sight's. |
| Brightness | The brightness steps, each above 0. The sight starts at the middle one. Empty: the game sight's. |

**TubeKit Scope**, on the eyepiece: the game's scope camera draws the magnified picture in it, the gun's eye relief
brings it to the eye, and a hand that twists the ring zooms it. Keep the scope's line high over the rail: the **Scope**
starter's high mount holds it 75 mm over, clear of a carbine's front sight.

| Field | What it is |
| --- | --- |
| Copy From | The game scope it copies, such as `Scope_VRZ_1_6x24mm`, with its zoom ring's hold. |
| Objective | A part of the item that draws the front lens. Empty: none. |
| Zoom | Off: the game scope's. On: the Lowest and Highest zoom. |
| Field Of View | Off: the picture fills the eyepiece as the game scope's. On: what is seen at the lowest zoom, in degrees. |
| Ring | A part of the item a hand twists to zoom. It turns about its own z axis, and gets a grab point copied from the game scope's ring. Empty: none. |
| Ring Turn | Off: the game scope's. On: the degrees the ring turns from the lowest zoom to the highest. |
| Reticle, Reticle Size | As for a reflex sight. Empty: the game scope's reticles. |

The checks name a sight part that draws no mesh, two sights, an Objective or Ring that is not another part of the item,
a zoom whose lowest is above its highest, a Ring on a scope whose zoom does not change (a note), a reticle picture
that is not square or not marked Read/Write (a note), and a sight that is turned off the attach point's z axis, with
**Align With Rail**. See the [reflex sight recipe](recipes/unity-reflex-sight.md) and the
[scope recipe](recipes/unity-scope.md).

## Mounts and mount types

**TubeKit Mount** goes on a part of a prop or an attachment: a rail other attachments go on, at the part's origin, along
its z axis, with attachments on its y side, as a gun's rail. An adapter or a riser carries one. **Add Mount** on the
item's inspector adds one on top of what the item draws.

| Field | What it is |
| --- | --- |
| Mount Type | A game mount type's full content ID, or `own:<ID>` for one of the profile's Mount Types. Empty: the Picatinny rail. The search button lists the profile's first. |
| Length | Meters along z, centered on the part, 0 or more. 0 is one place. |

**Mount Types** on the profile, under Definitions, are mount types of the mod's own, each made from a game mount type's
fit. The mod's attachments that list one as `own:<ID>` in Mounts fit its mounts of it, its TubeKit Mounts and its guns'
Own Rails, and nothing else. Another mod's mount type of the same ID is another type.

| Field | What it is |
| --- | --- |
| ID | Letters, digits, and underscores, unique among the profile's definitions. Items name it as `own:<ID>`. Keep it between releases. |
| Name | The name the game shows. |
| Template | The game mount type it is made from, such as `1913Rail`, which slides and snaps as a Picatinny rail. |
| Content ID | Only to keep the content ID of an earlier release. Empty: the default. |

An `own:<ID>` the profile does not declare is an error, and **Declare Mount Type** adds it with the Template `1913Rail`.
A mount type nothing uses is a warning. See the [mount type recipe](recipes/unity-mount-type.md).

A mod with lasers, sights, scopes, mounts, or mount types of its own needs TubeKit 1.0.0 or newer, and the check asks
for that TubeKit Version on the profile.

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

With **Copy From** set and the game item's hand sheet read (**Read Hands**), a line under the fields gives the game's
grab point in this item's frame, such as `The game's grab point: 0, -0.0111, 0.0219, turned -20, 0, 180, from the attach
point.`, with **Copy**. **Turn as the Game's** turns the grab point as the game's grab point is turned, in one undo step:
a copied hold brings the hand's shape, not the turn the game gives its grip. On an attachment the turn is carried from
the game item's attach point to the item's TubeKit Attach Point, on a prop it is the game's in the root's frame. The place
stays yours: the game's place belongs to the game's model.

## Sounds

| Where | Field | When it plays |
| --- | --- | --- |
| TubeKit Item | Impact Sound | The item hits something, in place of the game's impact. Empty: a gun, a magazine, or a round lands as its template, and an item a hand holds lands, holsters, and unholsters as the game item its first grab point copies. |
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
`sounds.json` back with TubeKit's own reader. Sound replacements need **TubeKit Version** 1.0.0 or newer, and the check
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
| A gun | TubeKit Firearm | A game gun: a self-loading gun such as `G17Gen3` or `M4A1`, a pump gun (`Model37`), a bolt action (`M24A1`), a break action (`ThrowbackSingleShotgun_12Gauge`), a rolling block (`RollingBlockRifle8x50`), or a revolver (`PythonRevolver`) | **GameObject > TubeKit > Pistol**, **Rifle** |

The component goes beside TubeKit Item and decides the kind: TubeKit Item's Kind is not used. TubeKit Item keeps
**ID**, **Display Name**, **Content ID**, **Default Surface**, and the VendO group. The mass is on the kind's component.
Drag, gravity, grabbing, toggles, grab points, and attach points are the template's, and the check warns about any of
yours that is left out. The profile's **TubeKit Version** must be 1.0.0 or newer: the check warns, with **Set
TubeKit Version to 1.0.0**, and a starter or an item added to the profile raises it.

The starters build in the template's frame with sizes that work in the game:

| Starter | Template | What it makes |
| --- | --- | --- |
| Pistol | `G17Gen3` | Frame (a TubeKit Part, Frame), Grip, TriggerGuard, TriggerGuardFront, Slide (a TubeKit Part, Slide), and a Muzzle point |
| Rifle | `M4A1` | Receiver (a TubeKit Part, Frame), Handguard, Barrel, BufferTube, Stock, and Grip |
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

**The template's real model.** **Make Sheets** also reads the item sheet of each template (see
[The item sheet](#the-item-sheet)). With it, the Scene view draws the template's real model too, its meshes with the
pictures of the game's textures: dimmed where the template still draws it, see-through green where a part of yours
replaces it, and faint gray where it is hidden. The wire boxes stay as a faint outline. Without an item sheet the wire
boxes are drawn alone, and the Template Sheet group says `No item sheet of ... yet, so wire boxes stand in for the real
model. Make Sheets reads it.` Nothing of the real model is selectable, saved in the scene, or exported.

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

[A round](weenies/gun-round.md) goes through it, step by step.

### A magazine

TubeKit Magazine. The root is the point that meets the well: your model hangs below it as the template's does. The
template's top round, feed, and grab points are used, unless Top Position or Top Rotation moves the top round. In the
game it goes into pockets and quick belt slots, spawn locks, and harnesses as its template does. A locked slot hands
out your magazine with the same rounds. Guns made on a template are not spawn locked.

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
| Own Stack | On: a stack of its own, with Top Position, Top Rotation, Spacing, Straight, Lean, Curve (Template, Straight, or Radius), and Curve Radius, and under **Drums and Witness Holes** Per Round Position, Per Round Rotation, and Top Steps. That group folds away, and stays open while one of them is set. Each value left off keeps the template's. Off: the template's. |
| Top Position, Top Rotation | Under Own Stack: the top round's place and turn in the magazine's own frame. Turned on, each starts at the template's top round from its sheet. Top Rotation shows its angles in degrees from -180 to 180, so a round tilted 22 degrees nose up reads -22. The rounds below, the follower, and the spring move and turn with it, and every gun that takes the magazine feeds the round from there, the game's guns too. See [ITEM_PACKAGE.md](ITEM_PACKAGE.md#the-top-round). |
| Lean | Under Own Stack: degrees from -45 to 45 the stack's line leans from the template's, about the top round. Above 0 the lower rounds sit further forward, toward the bullet. The rounds keep their turn, and the follower rides under the last round as before. With the template's sheet, a line under it says where the line runs against the top round, such as `The stack runs 21.5 degrees back from square to the top round.`, and **Square to the Top Round** sets the lean that makes it square. A lean past 20 needs TubeKit 1.2.1. |
| Top Steps | Under Own Stack: meters along the stack from the top round to each of the next rounds in turn, for a model with witness holes. The game draws the first rounds under the top one further apart than the rest, so holes cut for the model's own stack read high. The rounds below keep the game's steps. Empty: the game's. A converted magazine gets them from its holes. See [ITEM_PACKAGE.md](ITEM_PACKAGE.md#top-steps). |
| Colliders | Auto (yours when a part has a collider, else the template's), Nodes (yours replace the template's), or Template. |
| Calibers | The calibers it takes: `template`, `own:<ID>`, or a game caliber's ID. Empty: the template's. |
| In Loot | The magazine may turn up as loot. |

[A magazine](weenies/gun-magazine.md) goes through it, step by step.

#### Preview Rounds

**Preview Rounds**, under the fields of TubeKit Magazine, draws the magazine's rounds in the Scene view where the game puts
them, while the magazine is selected or its prefab is open. **Rounds** sets how many are loaded, from 0 to the capacity,
full at first. Each round is drawn at its place and turn by the same rule the game side uses: the template's stack, or
your own with Own Stack, with Capacity, Visible Rounds, Top Position, Top Rotation, Lean, Top Steps, and the per round
values. The template's follower and its dummy rounds are drawn where the
game moves them, and a Follower part of yours rides with the follower. The spring is drawn where the template has it.
Your own model hides what is inside it, so the rounds, the follower, and the dummy rounds there show as faint outlines
through it.

A round is drawn as the game round of the magazine's first caliber when the project has its item sheet, else at the
size of its live round from its template sheet, else as a box of the stack's spacing. A line under the slider says
which, and **Read Item** reads the round's item sheet. The template's sheet must be one TubeKit 1.2.0 or newer made:
an older one says `The template's sheet is older than Preview Rounds. Make Sheets again.`

With Own Stack on, a small box marks the top round. Click it to pick it, and click it again to drop it. A click alone
never moves the round. While it is picked, Unity's Move tool moves the top round and the Rotate tool turns it, the
magazine's own handle is hidden, and a drag turns on Top Position or Top Rotation and sets it. Undo takes a drag back.
With Preview Rounds or Own Stack off, or more than one object selected, there is no box.

The switch and the count are your own view, kept in Unity's preferences on your PC. Nothing of the preview is
selectable, saved in a prefab or a scene, exported, or packed, and it costs nothing while it is off. A template that
places its rounds at places of its own is not drawn.

### A gun

TubeKit Firearm. The root is the template's root: build the model in the template's frame, so the grip, the well, and
the chamber line up with the template's. It takes the template's magazines and rounds. The template is a game gun of
one of these kinds of action, and the template's sheet says which (its `kind`):

| Kind | Game guns | How a hand works it |
| --- | --- | --- |
| Self-loading | `G17Gen3`, `M1911A1`, `M4A1`, `AKM`, `SCARL`, `P90_USG`, `SterlingMk4`, `AKMS`, `AKS74`, `AKS74U`, `CivFlattopAR15`, `SPAS12`, and the other `SelfLoadingFirearm`s | It loads itself from its magazine as it fires |
| Pump | `Model37`, `Model37_Extended`, `Model37_Stakeout` | The fore-end back and forward between shots. Shells go into its tube |
| Bolt action | `M24A1` (its own magazine), `M24A2` (a magazine of its own fit), `Mosin9130` (stripper clips) | The bolt up, back, forward, and down between shots |
| Break action | `ThrowbackSingleShotgun_12Gauge`, `CoachGun12g`, `CoachGun12g_Full`, `CoachGun12g_SawedOff`, and `CortariShotgun_12Gauge` (two barrels each), `ContenderG2`, the derringers | The barrels broken open to load and to take the cases out |
| Rolling block | `RollingBlockRifle8x50`, `RollingBlockCreedmoor`, `RollingBlock1867Pistol` | The hammer cocked, the block rolled back to load, and forward again |
| Revolver | `PythonRevolver`, `Model442Revolver` | The cylinder swung out to load and to push the cases out |

The game has no lever action and no single-action revolver to build on. Its falling block (`MartiniHenry`) and trapdoor
rifle (`Trapdoor1884`) are not templates in this version: the check warns about them.

| Field | What it is |
| --- | --- |
| Template | The game gun it is made from. |
| Mass | The gun's mass in kilograms. |
| Hide Template | All (every renderer of the template), Bound (only the parts a part of yours is bound to), or Listed, with **Hide Template Names**. |
| Colliders | Auto, Nodes, or Template, as for a magazine. Your colliders move with the part they are bound to. |
| Slide Travel | Meters: how far the slide or carrier is drawn to move. The simulated travel stays the template's. Only for a self-loading or pump gun: on another kind the check warns, with **Turn Slide Travel off**. |
| Recoil Factor | A factor on the template's recoil. |
| Inaccuracy MOA | The gun's inaccuracy. |
| Shot Sound From | A game gun whose shot sound it uses. Empty: the template's. |
| Keep Tags | On: the template's classification tags are copied, so goals that ask for its action count this gun. |
| Calibers, Fits | What its chamber and its well take: `template`, `own:<ID>`, or a game caliber's or fit's ID. Empty: the template's. |
| Muzzle Mounts, Takes No Muzzle Device, Muzzle Thread Length | The muzzle devices it takes. See [Muzzle mounts and mount covers](#muzzle-mounts-and-mount-covers). |
| Hands | Which hand works each control, for a gun that is not ambidextrous. See [Hands](#hands). |

**TubeKit Part** on a part of yours draws it as a part of the template. The part keeps where you put it in the gun's
frame, and from then on moves with the template's part, its children with it. Parts without a TubeKit Part are fixed to
the frame.

| Field | What it is |
| --- | --- |
| Role | The part of the template it is drawn as, from the roles of the template's kind in the table below: TubeKit finds the template's object for it. A role the template does not have is skipped with a warning, and with a sheet the check names it. Object Name: the template's object named below. |
| Object Name | For Object Name: the template's object, such as `G17Gen3_Slide`. With a sheet, the search button lists them. |
| Pivot | Off: the part turns about the template's own pivot. Leave it off for a model built on the template's layout. On: the template's part is first moved to this node's origin, so it turns where your model has it. Turn it on for a trigger, a hammer, or a lever of a layout of your own. Not shown for Slide, Bolt, Barrel, Breech Block, Cylinder, and Crane, which the Action point places or which hold the action's parts. The check warns when it is on for one of them, with **Turn Pivot off**. With a sheet, a line says how far the template's pivot is from the node while Pivot is off. |
| Own Motion | Off: the node moves as the template's part moves. On: it moves by the values below instead, for a part that turns or slides another way than the template's. For Trigger, Hammer, Safety, Selector, Slide Stop, and Magazine Catch only. The check warns when it is on for another role or for Object Name, with **Turn Own Motion off**, and the motion is not written. With a sheet, a line says how the template moves the part, such as `Template: turns 11° about X from safe to fire.` |
| Type | Rotation: the node turns, in degrees. Linear: it slides, in meters. |
| Axis | The node's own axis it turns about or slides along. |
| Positions | One field for each position of the role, named for it with its unit, such as **Rest (°)** or **Rest (m)**, measured from the node's pose as you modeled it: Rest and Pulled for a trigger, Down and Back for a hammer, Fire and Safe for a safety, Safe, Semi, Burst, and Auto for a selector, Down and Up for a slide stop, and Rest and Pressed for a magazine catch. Model the part at one of them and give that one 0. A turn is from -360 to 360, a slide from -0.5 to 0.5. Own Motion needs TubeKit 1.2.0 or newer. An older TubeKit moves the part as the template's moves. |

The roles of each kind:

| Kind | Roles |
| --- | --- |
| Self-loading, pump | Frame, Slide (a pump's fore-end and carrier), Bolt, Barrel, Trigger, Hammer, Safety, Selector, Slide Stop, Magazine Catch, Charging Handle, Dust Cover, Stock (the part that folds, on a folding stock), Recoil Spring, Extractor, Action Lock (the action lock's lever), Pump (a pump that slides apart from the bolt, such as the SPAS-12's) |
| Bolt action | Frame, Bolt (it slides), Bolt Handle (when it turns apart from the bolt), Trigger, Hammer (the cocking piece), Safety, Magazine Catch, Stock |
| Break action | Frame, Barrel (the barrels on their hinge), Latch (the top lever), Ejector, Trigger, Hammer (the first hammer), Safety, Stock |
| Rolling block | Frame, Breech Block, Ejector, Trigger, Hammer, Safety, Stock |
| Revolver | Frame, Cylinder (it turns with every shot), Crane (it swings the cylinder out), Latch, Ejector (the rod), Trigger, Hammer, Stock |

A part of yours bound to a moving part keeps its place against that part as it moves: under the barrels it breaks open
with them, under the cylinder it turns and swings out with it. A part with no role, such as a second hammer, is bound by
Object Name.

**TubeKit Point** on an empty child moves a point of the template there: its position and axes are the point.

| Role | What moves to it |
| --- | --- |
| Muzzle | The muzzle and its mount, +z along the bore. The mount keeps its place against the muzzle as the template has it, so a flash hider or a suppressor ends at the point as on the game's gun. On a gun that hides all of the template's model, a mount the template has ahead of its muzzle sits at the point, and a mount on the template's moving barrel stands still unless a part of yours is the Barrel. |
| Action | The chamber. The slide or bolt, the barrel, and the well move with it by the same offset, so the template's magazines still feed. On a bolt action the bolt, its magazine, and its clip guide move with it. On a break action the chambers move in the barrels. On a rolling block the block and its ejector move with it. On a revolver it is the chamber in line with the barrel, and the cylinder with its crane and its speedloader place moves with it. |
| Main Grip, Fore Grip | The template's grab point of that meaning. A Fore Grip point's **Hold** is 1 for the template's fore grip. Hold 2 to 9 add extra holds of its kind, each at its point: the support hand takes the nearest, and the gun aims between the hands as with the first. Controls on the template's fore grip stay on Hold 1. Extra holds need Hold 1 and TubeKit 1.4.0, and a pistol's support hold takes none. The hand shapes of the template's fore grip shape them too. |
| Stock | The template's stock point. |
| Rail | The template's attachment mount named in **Rail Name**. With **Own Rail** on, a rail of the gun's own instead, which the template does not have. |
| Well | The magazine well: where the magazine's root sits when it is in, turned as this point. Only on a gun that takes a magazine, such as `M24A2`. |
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
**Template's Points and Parts**, a foldout below it, lists each point of the template and each part by its role with its
position in meters and its rotation in degrees from -180 to 180, in the gun's frame, where the game puts them once the
gun's points move them. **Copy** copies a row, and **Add Point** on a point's row makes a TubeKit Point of that role
exactly there, in one undo step. A point's inspector gives the template's point with its turn, and how far from it the
point is in millimeters and degrees.

#### Preview Magazine

**Preview Magazine**, at the end of TubeKit Firearm and in a Well or Well Entry point's inspector, draws a magazine
seated in the well in the Scene view, where the game puts it, while the gun or one of its points is selected or its
prefab is open. The game seats a locked magazine with its root on the well: the Well point, else the template's well,
moved with the Action point. With a Well Entry, the same magazine is drawn faint at the path's start, turned as the
well. The magazine is the mod's own magazine the gun takes when the profile has one, chosen with **Magazine** when it has
several, else the game's magazine of the gun's fit, from its item sheet, or as wire boxes from its template sheet. A
magazine of the mod is drawn from its prefab, with the template magazine's parts it keeps and its top round, and every
round while Preview Rounds is on. A change to the prefab shows once it is saved. The line under the switch says what is
drawn. When the magazine's own meshes reach above the gun's own meshes, a warning says
`The magazine's top is ... mm above the gun's top.` The switch and the choice are your own view, kept in Unity's
preferences on your PC. Nothing of the preview is selectable, saved in a prefab or a scene, exported, or packed.

[Your first pistol](weenies/gun-first-pistol.md) goes through it, step by step, and a page for each other kind:
[a rifle](weenies/gun-rifle.md), [a pump shotgun](weenies/gun-pump.md), [a bolt-action rifle](weenies/gun-bolt-action.md),
[a break-action shotgun](weenies/gun-break-action.md), [a rolling-block rifle](weenies/gun-rolling-block.md), and
[a revolver](weenies/gun-revolver.md). [Parts and points](weenies/gun-parts-and-points.md) lists every role and point.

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
A definition nothing in the mod uses is a warning. [A cartridge of your own](weenies/gun-own-cartridge.md) goes
through it.

### What this version does not do

- The game has no lever action and no single-action revolver, so neither has a template. Its falling block
  (`MartiniHenry`) and trapdoor rifle (`Trapdoor1884`) are not templates in this version.
- A gun of another kind than self-loading or pump has no drawn slide travel, and its action moves as the template's: a
  bolt's throw, a hinge's angle, a cylinder's turn, and a crane's swing are the template's. The hinge of a break action
  stays where the template has it.
- A gun's sounds are the template's, or the shot sound of another game gun. Sounds of your own on the gun come from
  the profile's **Sound Replacements**, kept to the gun with `own:<ID>`, not from a field of the gun. See
  [Sounds of the game replaced](#sounds-of-the-game-replaced).
- The game's own save files never hold these items. With `[Saves] ModItemsInVault` on in the player's
  `BepInEx\config\retubed.tubekit.cfg`, TubeKit keeps them in files of its own beside the saves: in the vault, in the
  hands, the pockets, and the quick belt, and in the InVentO. The setting is off by default. Off, a round of yours in a
  game magazine or chamber is saved as the game round it was made from, so a save loads the same without the mod.

## Gloves

A glove skin is a glove of your own look that the player wears on both hands. It is made from a game glove, its
**template**: the game's hand mesh, drawn with your maps. The player wears it as the game's gloves, from the glove slots
of the wrist menu, and the hands, the Hub's mirror, and the wrist menu's glove all show it. Gloves need TubeKit 1.1.0 or
newer: the check warns, with **Set TubeKit Version to 1.1.0**, and the starter or an item added to the profile raises it.

**GameObject > TubeKit > Gloves** (also under **TubeKit > Create**) makes one on `Gloves_Tactical_1`, with a base map of
colored squares saved beside the prefab for you to paint over. TubeKit Gloves goes on the root beside TubeKit Item and
makes the item a glove. TubeKit Item keeps **ID**, **Display Name**, **Content ID**, and the VendO and Hub groups. The
VendO lists a glove in the game's Gloves folder unless you name another. In the Hub group, a price left off is the
template glove's: the game's gloves have one from game build v200609, and none before it, where a price left off is 0.
The RecyclR takes a glove at its price.

| Field | What it is |
| --- | --- |
| Template | The game glove it is made from, such as `Gloves_Tactical_1`. Its material must be on the game's standard shader: the Slime gloves are not, and the glove picker leaves them out. |
| Base Map | Required. The color map, one texture for both hands, on the template's UV layout. |
| Normal Map | Optional. Imported as a normal map. Empty: the template's. |
| Packed Map | Optional. Occlusion in red, roughness in green, and metal in blue, imported with sRGB off. Empty: the template's. |
| Tint | On: the base map is multiplied by this color, from 0 to 1. Off: the template's tint, white on every game glove but Shooting Gloves. |
| Normal Strength | On: the normal map's strength. Off: the template's. |
| Mass | The pickup object's mass in kilograms. Off: the template's. |

**Template** has a search button that lists the game's gloves from the game content list, only those that can be a
template, and the gloves of your hand sheet. A warning names a template the list says is not a glove, or cannot be one,
with the reason.

**The pickup object.** The glove lies in the VendO tray and in the hand as the template's pickup object. A child of the
root with a mesh gives it a look of your own, as the parts of a magazine do, and a child's colliders replace the
template's. With none, a note says so: `The pickup object is the template's. Add a child with a mesh to give it a look
of your own.`

**Both hands share one texture.** The left hand is the right hand mirrored, on the same UV layout, so a picture lands
on both, and text reads mirrored on one hand. Paint nothing that must read the same way on both.

**Your base map is the whole color.** The game's colorway gloves, such as `Gloves_Tactical_1` and `Gloves_Camo_1`,
take their colors from a tint map over a blank base map. A skin turns that off, so your base map replaces their colors
entirely. **Tint** multiplies your base map, as on any material.

### See it on the hand, and its UV layout

The inspector's **Hand Sheet** group draws both hands of the template with your maps when your hand sheet has that
glove. Drag in it to turn the hands. The hands are drawn as the mesh holds them, not as the game bends them. Without it,
the group says how to read the glove from your game:

```text
The hand sheet has no model of Gloves_Tactical_1. Read it with: python tubekit.py hands --gloves Gloves_Tactical_1
```

See [HAND_SHEET.md](HAND_SHEET.md). The game must be closed while the tool reads it.

**Write UV Layout** writes a picture of where each part of the hands is on the texture, wire lines only, from the
mesh in your hand sheet: `UserSettings\TubeKit\UV Layout <template>.png`, 2048 x 2048, and opens its folder. Paint
your base map over it in an image editor. The picture stays on your PC and never goes into the mod. It holds no
texture of the game.

A texture painted over the game's own glove texture may not be shipped: it is the game's art. Paint your own on the UV
layout.

### The checks

- No template, or a template the game content list says is not a glove or cannot be a template: an error.
- No base map: an error.
- A normal map that is not imported as a normal map: a warning, with **Import as a normal map**.
- A packed map imported as sRGB: a warning, with **Turn off sRGB**. A base map imported with sRGB off: a warning.
- A Tint above 1 in a channel: an error.
- The profile's TubeKit Version below 1.1.0: a warning, with **Set TubeKit Version to 1.1.0**. An older TubeKit skips
  the glove, and its other items are read as before.

### What a glove cannot have yet

- A glove's own mesh. A glove is the game's hand mesh with your maps.
- A texture for each hand. Both hands share one.
- Emission, transparency, or a cutout on the hands. The material keeps the template's settings, and only the maps and
  values above are yours.

## The item sheet

A skin, the template behind a gun, and a game part all need to see a game item, and the project holds nothing of the
game. The **item sheet** is one game item read from your own game: its objects, each renderer's mesh with its UVs, each
material by its name with its shader, and each base map as a picture. [ITEM_SHEET.md](ITEM_SHEET.md) has the format.

- **Read Item**, in the inspectors of TubeKit Skin and TubeKit Game Part, starts the game on the desktop for a minute or
  two and reads the items they name. **Make Sheets** reads the item sheets of the templates, and **Read Hands** those of
  the items it reads, in the same start of the game. The game must be closed.
- The sheets go to `UserSettings\TubeKit\items`, which Unity keeps out of a repository. TubeKit draws them from memory
  and never writes any of them into `Assets`.
- An item sheet holds the game's art, so it stays on your PC. **Make Zip** and `tubekit.py package` refuse every file of
  it.
- Read an item again after a game update.

## Melee weapons

A melee weapon is made from a game melee item, its **template**: a knife, an axe, a hammer, a crowbar, a pipe wrench, a
nightstick, or brass knuckles. It is held, cuts, stabs, and flies as the template does. You make its look. The enemies'
weapons and the bayonets cannot be templates.

**GameObject > TubeKit > Knife** (also under **TubeKit > Create**) makes a knife on `KitchenKnife` that works as it
comes: a handle and a blade of shapes, every value the template's. TubeKit Melee goes on the root beside TubeKit Item.

| Field | What it is |
| --- | --- |
| Template | The game melee item, with a search button that lists the game's melee items that can be a template. |
| Mass | On: kilograms. Off: the template's. |
| Colliders | Auto: the nodes' colliders when a node has one, else the template's. Nodes or Template to choose. |
| Blunt Damage | On: how hard a blunt hit is, times the template's rule. Off: the template's. |

**TubeKit Blade** on a child puts one of the template's blades there: the blade cuts from the child's origin along its
blue (z) axis. The Knife starter's **Blade** already sits on the kitchen knife's blade, so a model of about its size
goes under **Blade** with nothing changed.

| Field | What it is |
| --- | --- |
| Blade | The template's blade, from 0, as its sheet numbers it. Most templates have one, a crowbar two. |
| Length, Width, Sharpness | On: the blade's own. Off: the template's. A longer blade needs Length on to cut its whole edge. |
| Colliders From This Node | On: the blade cuts with the colliders of this child and those under it. Needed when the item takes its colliders from its nodes. |

A **TubeKit Point** with **Main Grip** on a child moves the template's grab points there together, as one. Brass
knuckles have their grab point on their root, so a Main Grip does nothing on them: TubeKit Hand Shapes say how they are
held. With the template's sheet, the Scene view draws each of its blades as an arrow of its length, and the checks say
when a Blade names a blade the template does not have.

A mod with a melee weapon needs the TubeKit that reads item package format 10. The checks ask for it.

## Muzzle devices

A muzzle device is made from a game muzzle device, its **template**: a flash hider, a brake, a suppressor, or a rail
adapter. It threads on, comes off, and changes the shot as the template does, so it goes on every gun whose muzzle
takes the template, and the VendO lists it there. You make its look. The thread protector cannot be a template.

**GameObject > TubeKit > Muzzle Device** (also under **TubeKit > Create**) makes a flash hider on
`MuzzleDevice_A2FlashHider` that works as it comes: a body of shapes, every value the template's. The root is the end
of the thread, and the body runs forward along z. TubeKit Muzzle Device goes on the root beside TubeKit Item.

| Field | What it is |
| --- | --- |
| Template | The game muzzle device, with a search button that lists the game's muzzle devices that can be a template. |
| Mass | On: kilograms. Off: the template's. |
| Colliders | Auto: the nodes' colliders when a node has one, else the template's. Nodes or Template to choose. |
| Suppressed | On: whether it is a suppressor. Off: the template's. |
| Flash Suppression, Smoke Suppression | On: how much of the flash or the smoke it takes away, from 0 to 1. Off: the template's. |
| Inaccuracy | On: the inaccuracy it adds, in MOA. Off: the template's. |

A **TubeKit Point** with **Muzzle** on a child moves where the shot and the flash leave: put it at your model's front
end. One with **Rail** and a **Rail Name** moves one of the template's mounts there, such as a rail adapter's
`_RailTop` or a flash hider's `_QDMount`, where its suppressor goes. A **TubeKit Mount** on a child adds a rail of the
device's own, where attachments go and stay while it is on a gun. With the template's sheet, the inspector lists the
template's mounts, and the checks say when a Rail Name is not one of them. A template that draws another mesh on
another gun draws your model on all of them.

A mod with a muzzle device needs the TubeKit that reads item package format 10. The checks ask for it.

## Skins

A skin changes how one of the game's own items looks. It is not an item: every copy of each item it names draws with
it, the one from the VendO, the one found in the Facility, and the one a save brings back. The player chooses between
the skins of an item, or **Default**, on the **Skins** page of the wrist menu's **RETUBED** tab. Skins need TubeKit 1.2.0 or newer: the check
warns, with **Set TubeKit Version to 1.2.0**, and the starter raises it.

**GameObject > TubeKit > Skin** (also under **TubeKit > Create**) makes a prefab of its own with TubeKit Skin for
`G17Gen3`, and lists it with the profile's items. A skin's prefab has no TubeKit Item. The TubeKit window lists it with
`(skin)` after its name.

| Field | What it is |
| --- | --- |
| ID | Unique among the mod's skins. Letters, digits, and underscores. |
| Name | The name players see on the Skins page. |
| Items | The game items it is for, with the search button. Items that share a UV layout, such as `G17Gen3` and `G22Gen3`, can share a skin. A skin of one does not change the other. |
| Materials | One line for each of the item's materials, by the game's name. A line that changes nothing is not exported, and the material stays the game's. |

Each line of **Materials**:

| Field | What it is |
| --- | --- |
| Material | The game's name of the material, from the item sheet. |
| Mode | **Overlay**, the default: your Base Map is laid over the game's base map by its alpha. **Replace**: your Base Map is the base map. |
| Base Map | Your paint on the item's UV layout. Empty: the game's. |
| Normal Map | Optional. Imported as a normal map. Empty: the game's. |
| Packed Map | Optional, Replace only. Occlusion in red, roughness in green, and metal in blue, imported with sRGB off. Empty: the game's. |
| Tint | On: the base map is multiplied by this color, from 0 to 1. Off: the game's. A material with no base map takes only a tint. |
| Normal Strength | On: the normal map's strength. Off: the game's. |

**Read the item.** The **Item Sheet** group offers **Read Item** while an item of **Items** has no item sheet. After the
read, the **Materials** list fills itself with the item's own materials, each `unchanged`. A material of an item of its
own, such as a sight that comes on a gun, is that item's, and is not listed. A line notes a material on another
shader (`another shader, left as it is`) and one with no base map (`no base map, tint only`).

**Preview and UV layout.** The **Preview** draws the item with the skin: an overlay is laid over the item sheet's
picture of the game's base map, as the game lays it, and the materials the skin leaves are drawn as the game's. Drag in
it to turn the item. **Write UV Layout** writes a picture for each base map of the item, `UserSettings\TubeKit\UV Layout
<item> <material>.png`, the item's own renderers that draw with that material as black lines on clear, at the game's
size, and opens its folder. Paint on a clear layer over it.

**Paint your own layer.** In Overlay mode your texture holds only your own paint, and the game's texture shows where it
is clear. A Base Map that is mostly the game's own texture is an error, in either mode: a mod may not ship the game's
art. The check compares your texture with the item sheet's picture on a grid of 64 by 64 points.

**What a skin costs.** A skin in Replace mode adds only its own textures. An overlay makes one new base map for each game
base map it covers when the first copy of the item spawns, about 21 MB for a 2048 x 2048 map.

### The checks of a skin

- No ID, no name, no item, two skins of one ID, or a line of Items that is empty or twice: an error.
- An item with no item sheet: a warning, with **Read Item**. The materials are then not checked here, and TubeKit checks
  them in the game.
- A material the item does not have, one on another shader than the game's standard shader, or a map on one with no
  base map: an error. The last has **Keep only the Tint**.
- A Base Map that is mostly the game's own texture: an error.
- A Replace Base Map of another size than the game's: a warning.
- A packed map in Overlay mode: a warning, with **Remove the Packed Map**. A normal map not imported as one, a packed
  map imported as sRGB, and a base map imported with sRGB off: warnings, with their fixes.
- The profile's TubeKit Version below 1.2.0: a warning, with **Set TubeKit Version to 1.2.0**. An older TubeKit ignores
  the skins and reads the rest of the package.

### What a skin cannot have yet

- A skin on an enemy's gun. An enemy's gun is an item of its own.
- A skin for one copy of an item. A skin is the same on every copy.
- A skin on a game part inside a mod's item.
- A mesh of its own. A skin changes maps and values, never the item's mesh.

## Muzzle mounts and mount covers

A gun takes the game's muzzle devices of the mount types its muzzle mount has: flash hiders, brakes, and thread-on
suppressors on a thread, and a suppressor on the quick-detach mount a flash hider carries. TubeKit Firearm chooses the
types under **Muzzle Mounts**, one checkbox for each of the game's muzzle mount types by its shown name, from the game's
content list. Nothing checked is the template's, and the template's are marked `(template's)` and checked while
nothing is chosen, with a line that names them, such as `template's: Narrow Muzzle Thread`. The first box changed starts
from the template's, so the rest stay checked. **Template's** clears the choice. Unchecking the last box turns on
**Takes No Muzzle Device**. Without a content list of TubeKit 1.2.0 or newer the inspector asks for **Refresh** and
shows the list as text, where a full content ID still works.

| Field | What it is |
| --- | --- |
| Muzzle Mounts | The mount types its muzzle takes, as full content IDs. Empty: the template's. On a template with a muzzle mount, the mount gets these types. On one without, such as a revolver, a muzzle mount is built at the Muzzle point, pointing along it. A template with more than one barrel has its first barrel's muzzle changed. |
| Takes No Muzzle Device | On: no muzzle device goes on. The template's muzzle mount keeps no type. |
| Muzzle Thread Length | Meters, above 0 and at most 0.1: the length of each thread of the muzzle mount, which sets how many turns screw a device home. Off: the template's, or 15.75 mm on a thread the template does not have. |

A device on the muzzle works as on the game's guns: the shot leaves from its muzzle, it changes the sound and the
flash, and its mass counts toward the gun's. The VendO lists the muzzle devices of the chosen types beside the gun.

**TubeKit Mount Cover**, on a part of the gun's model, draws that part and everything under it or not by whether
something is on a mount of the gun. Its colliders stay.

| Field | What it is |
| --- | --- |
| Mount | Muzzle: the gun's muzzle mount, the template's or the one TubeKit builds. Rail: a mount by its name. |
| Rail Name | For Rail: the template's rail or a rail of the gun's own, with the search button. |
| While Mounted | Hide: hidden while something is on the mount, such as a thread protector. Show: drawn only then, such as bare threads or a longer barrel. |

A device on another, such as a suppressor on a flash hider, leaves the muzzle mount taken by the flash hider, so the
mount counts as taken. Muzzle mounts and mount covers need TubeKit 1.2.0 or newer. An older TubeKit gives the gun its
template's muzzle and always draws its covers, so the check warns, with **Set TubeKit Version to 1.2.0**. The tutorial
[Muzzle devices and thread protectors](weenies/gun-muzzle-devices.md) goes through it, and
[ITEM_PACKAGE.md](ITEM_PACKAGE.md#muzzle-mounts) has the package's fields.

### The checks of muzzle mounts and mount covers

- A muzzle mount that is `own:<ID>` or not an ID: an error. A type the content list has that is not a muzzle mount type,
  or one it does not have: a warning.
- Takes No Muzzle Device with types checked: a warning.
- Muzzle Thread Length at 0 or below, or above 0.1: an error.
- With the template's sheet: a template with no muzzle, with types or a length: a warning.
- A mount cover on an item that is not a gun: a warning. On the gun's root, or on a rail with no name: an error.
- With the sheet: a cover on the muzzle of a gun that takes no muzzle device, or on a rail the gun does not have: a
  warning.
- The profile's TubeKit Version below 1.2.0: a warning, with **Set TubeKit Version to 1.2.0**.

## Hands

**Hands** on TubeKit Firearm says which hand works each control a hand works by a button, for a gun that is not
ambidextrous. The hand is the player's left or right hand that holds the gun where the control is worked from, the
main grip for most controls. A control set to **Right hand only** works while the right hand holds the gun. Held in the
left hand, its button does nothing, and the hand shows no pose for it.

There is one row for each control the template's sheet lists. Each row is **As the template**, **Either hand**, **Left
hand only**, **Right hand only**, or **No hand**. **As the template** shows the template's own beside it, such as
`As the template (either hand)`. With no sheet of the template every control has a row, and **Make Sheets** reads which
the template has.

| Row | The control |
| --- | --- |
| Magazine Release | The magazine release. |
| Slide Release | Dropping the slide or bolt from its catch. |
| Slide Lock | Locking the slide or bolt back on its catch. |
| Carrier Release | Letting a pump gun's round carrier down from where it is held up, such as the SPAS-12's. |
| Safety | A selector with a safe position and one way to fire, such as the M1911A1's thumb safety. |
| Selector | Any other fire selector, such as the M4A1's. |
| Action Lock | An action lock worked by a button, such as the SPAS-12's. |
| Cylinder Release | A revolver's cylinder release. |
| Ejector | A revolver's ejector worked by a button. |
| Hammer | A revolver's hammer cocked by a button. |

A hand shape or a hand pose is only a look. **Hands** is what decides which hand works a control. Racking the slide by
hand is not changed. A template with a part for each hand, such as a release on each side, keeps the part of the hand
asked for. Hands need TubeKit 1.2.0 or newer. An older TubeKit lets the controls work as the template's do, so the check
warns, with **Set TubeKit Version to 1.2.0**. [ITEM_PACKAGE.md](ITEM_PACKAGE.md#hands) has the package's field.

### The checks of hands

- With the template's sheet: a control set that the template does not have: a warning, with a fix that sets it to
  **As the template**.
- The profile's TubeKit Version below 1.2.0: a warning, with **Set TubeKit Version to 1.2.0**.

## A reference item

**GameObject > TubeKit > Reference Item** makes a child **Reference** with **TubeKit Reference**, tagged EditorOnly:
one of the game's items drawn in the Scene view at the GameObject, from its item sheet, to compare a model with it.
**Item** is the game item, chosen with the search button. **See Through** draws it faint. The line under them says
what is drawn, and **Read Item** reads the item's sheet when the project has none. The game item's root sits at the
GameObject, unscaled, and Unity's own tools move it. Outside prefab mode it is made at the Scene view's pivot.

It is your own view. The component holds only the item's ID, the meshes and pictures are drawn in memory from the item
sheet in `UserSettings`, and the export leaves the GameObject out with everything under it, with the note
`The reference ... is left out of the mod.` The checks count nothing under it, and the mod builds the same with the item
sheet there or not, so a teammate without the sheets builds the same files.

## Game parts

A node of any item may draw a part of a game item, such as a slide, or the whole item, in place of a mesh of its own.
The package holds only the reference: the game item and the part's path. The game supplies the meshes and materials when
it runs, in the pose the game item has them below the part, at the node's place. None of the game item's scripts come,
so nothing of the part moves. Game parts need TubeKit 1.2.0 or newer: an older TubeKit refuses the whole package, since
it would build the item with a hole where the part goes. The check warns, with **Set TubeKit Version to 1.2.0**, and
the starter raises it.

**GameObject > TubeKit > Game Part**, on the selected object of an item, adds a child with TubeKit Game Part that draws
the whole `G17Gen3`.

| Field | What it is |
| --- | --- |
| Item | The game item the part comes from, with the search button. |
| Part | The part: the path of an object in the item, from its item sheet, with **Whole item** first. Empty: the whole item. |
| Colliders | On: the part's boxes, spheres, capsules, and mesh colliders come too, mesh colliders made convex. Off: only your own colliders. An item made from a template takes its colliders from its nodes or its template, never from a game part. |

**See it in the Scene view.** With the item's sheet in the project, the Scene view draws the real part at the object's
place, as the game puts it, so you can line your own model up with it. Without one it draws a box of the part's size
when the item is a template with a sheet, and its name, and the inspector offers **Read Item**.

A part with a skinned mesh is drawn without it, and a skin the player chose for the game item does not show on its part.

### The checks of a game part

- No item: an error.
- With the item's sheet: a part the item does not have, a part the game cannot find by its path (a second object of
  one name), and a part that draws nothing: errors that list the parts that draw. Without a sheet: a warning, with
  **Read Item**.
- A mesh of your own on the same object, or the game part on the item's root: an error.
- Colliders on an item made from a template: a warning.
- The profile's TubeKit Version below 1.2.0: a warning, with **Set TubeKit Version to 1.2.0**.

## Hand shapes

The game draws the player's hand on a grab point in the shape the grab point gives it, and blends in other shapes as
the item's scripts set its states, such as the trigger pressed. You can shape that hand yourself, on the game's own
hand model, in the Scene view. The package holds only what you changed. The game supplies the hand.

It works on every grab point TubeKit builds: a TubeKit Grab Point on a prop or an attachment, and the template's grab
points of a round, a magazine, or a gun. Hand shapes need the profile's **TubeKit Version** at 1.0.0 or newer. The
build warns while it is older.

The tutorials [Shape the hand on a prop](weenies/hand-shape-prop.md) and
[Shape the hand on a gun](weenies/hand-shape-gun.md) go through it.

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
- **On a round, a magazine, or a gun,** press **Shape Hands** at the end of the inspector of TubeKit Round, TubeKit
  Magazine, or TubeKit Firearm. It is also in the component's menu, a right click on its header. It makes a child named
  after the template's main grip, such as `Hands MainGrip`, with a TubeKit Hand Shapes on it, and selects it. When the
  child is there, it selects it. **Grip** lists the template's grab points from the hand sheet, the main grip marked
  `(main grip)`. For another grab point, press **Add Another Grip** under **Grip** and choose it from the grab points
  that have no hand shapes yet. A grab point has one TubeKit Hand Shapes.
- **Not TubeKit Grab Point on these kinds.** A round, a magazine, or a gun keeps the template's grab points, and a
  TubeKit Grab Point on one is left out. Its inspector says so, and its buttons replace it: **Replace With Hand Shapes**
  to shape the hand on one of the template's grips (Grip is set when the object's name matches one grab point, else
  left to choose), and on a gun **Replace With Fore Grip Point** or **Replace With Main Grip Point** to move that grip to
  the object, for a role the gun has no TubeKit Point of yet. The GameObject and its children stay, and one undo takes
  it back. The check's line has the same fixes. A glove skin has no grab points: there the button is **Remove Grab
  Point**.

On a round, a magazine, or a gun, the hand is drawn where the template's grab point is, moved with your TubeKit Points.
The child's own place is not exported.

**Change the grip.** A TubeKit Hand Shapes holds the poses of its grip. A change of **Grip** to a grab point that does
not have all of them asks first, in a box that names the poses the game would skip there: **Add Another Grip** keeps
these hand shapes and makes new ones for the grab point chosen, **Cancel** keeps the grip, and **Change Anyway** changes
it. Hand shapes whose Grip was changed with their poses still on them get one warning, with **Set Grip to ...** back to
the grip whose poses they hold.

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
| Pulled Trigger | On a gun's grip with a trigger state, on by default: draws your trigger pulled while `TRIGGER_PRESS` is previewed or marked. See [The trigger, pulled](#the-trigger-pulled). |
| Palmed Magazine | On a magazine's palm grip: the second magazine the hand holds, drawn where the game puts it. **Yours** (the default), **Template's**, or **Off**. See [A palmed magazine](#a-palmed-magazine). |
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
  grip with it. Click the square again, or press Escape, to put it away. The hand has one place on a grip, so on a grip
  with states a move of it changes every pose of that grip. Once the move ends, the box **Moving the hand** says so: set
  the place once on Main, then shape only the fingers. Tick `I understand that moving the hand changes every pose` to
  press **OK**. **Do not remind me again in this project** turns the box off for the project. **Undo** takes the move
  back. A grip whose only alternate has no blend ID, as the M4A1's handguard, has no states, and no box.
- **Move Grip to Hand.** The game holds an item at its grip, not at the hand. On a gun's main and fore grips the hold
  comes from the controller, so a hand moved far off its grip floats off the player's own hand, and a gun aims from
  the grip. When Main's wrist is moved 2 cm or more, or turned 20 degrees or more, a line under **Main** says so, such
  as `The right hand is moved 30 cm off its grip.`, with **Move Grip to Hand** beside it. The press moves the grip to
  where the hand is drawn: on a gun the TubeKit Point of **Role** **Main Grip** or **Fore Grip**, made at the
  template's point when the gun has none, and on a prop or an attachment, such as a foregrip, the TubeKit Grab Point's
  own GameObject. Its children keep their place. The wrist of the hand the sliders change loses the move on Main and
  on each state with changes of its own, so each draws where it did. The other hand keeps its changes and moves with
  the grip: **Mirror All to Left** sets it again. One undo takes it back. A TubeKit Grab Point on the item's root
  cannot move: `Put the TubeKit Grab Point on a child of its own to move the grip.` A gun's grip that no point moves,
  such as the slide's, has no line.
- **Wrap.** **Wrap** beside a finger closes it until the hand model touches the item's meshes, and Wrap in the Hand row
  closes every finger. A line names the fingers that closed without touching. Wrap goes by what the item draws in the
  editor, never by its colliders. On a gun it touches only your own parts, as the template is not in the project.
- **Joint Limits** keeps the rings, the dots, and the sliders from bending a joint the way a finger cannot. They are
  TubeKit's own, as the game has none. Turn it off for an odd grip.

### The main shape and the states

**Shapes** lists **Main** and every state of the grab point, each by the blend ID the item's scripts set, such as
`TRIGGER_PRESS`. Mark one to shape it.

- **Main** is the hand when no state is set. The list beside it chooses what its changes start from: **Game**, the grab
  point's shape in the game, or **Open Hand**, for a hand made from nothing. **Reset** takes this hand back to the
  game's main shape.
- **A state's slider** previews it: the hand as the game mixes it when the item's scripts set that state to the
  slider's value. A state moves only some fingers. When it is marked, a line names them, such as `TRIGGER_PRESS moves
  the index finger.`, and only those fingers have handles and sliders.
- **The mark after a state** says where its hand comes from. **follows**: the state takes the main shape's changes, so
  a grip reshaped once carries through the trigger, the safety, and every other state. **own**: the state has changes
  of its own and keeps them, with nothing of the main shape's. **game's**: the state is the game's, as the main shape
  has no changes for it to take.
- **Own** gives a state changes of its own, starting from what is drawn. Changing a state that follows does the same.
  **Reset** takes its changes away, and it follows the main shape again. **Own** and **Reset** act on the hand the
  sliders change.
- **The options button** at the end of each row, and a right-click on the shape's name, open its menu:
  - **Copy Pose** keeps the hand the shape draws, for the hand the sliders change: the main shape, or a state at 1 with
    nothing else mixed in. The clipboard lasts until Unity closes, so another grip, another item, or another prefab can
    take it.
  - **Paste Pose** gives the shape changes that draw the copied hand, for the same hand. The hand sits on this grab
    point as it sat on the one it was copied from, whichever way each grab point is turned. On Main it takes every
    joint and the wrist, keeps Main's **Game** or **Open Hand**, and the states that follow take it. On a state it takes
    the fingers the state moves, the wrist only when the state moves the palm, and the state becomes own. A right hand's
    pose goes on a right hand: `Paste a right hand's pose on the right hand. Mirror fills the other hand.` Where the
    target's game shape places the joints apart, `Close to the copied pose, not exact: up to ... mm and ... degrees off,
    ...` says how close it got. One undo takes it back.
  - **Reset Both Hands** resets both hands of the shape at once.
- **Removing a pose.** **Reset** removes your changes from one hand of a shape, and **Reset Both Hands** from both. A
  state itself cannot be removed, as the game plays every state of the grip: **Same as Main** keeps the hand still
  when it plays. Removing TubeKit Hand Shapes removes every pose of its grip.
- **Same as Main**, under the states while one is marked, is for a control the item does not have. A state cannot be
  removed: the game plays every state of the grip, and a state that follows still adds the game's own finger move. Same
  as Main gives the marked state, for the hands shown, a shape of its own equal to what Main draws on the fingers it
  moves, from the game's shape of the state or from the open hand, whichever draws Main exactly. The states the game
  mixes into it, such as `TRIGGER_TOUCH` into `TRIGGER_PRESS`, are made the same, and a line names them. Where the
  game's shape of the state places the joints apart from Main's, a line says how close it got. A state that plays at the
  same time as another, earlier in the grip's list, on the same fingers still pulls those fingers back to Main.

### The trigger, pulled

On a gun, the Scene view draws your trigger where the game moves it while `TRIGGER_PRESS` (a bolt action's `TRIGGER`)
shows: as far as its slider is up, and pulled through while it is marked. The game sets that state to the trigger's
travel, so the finger and the trigger meet as they will in the game. `TRIGGER_TOUCH` is the finger on the trigger at
rest, so the trigger stays where it is.

The node bound to the trigger (TubeKit Part, Role Trigger) is drawn pulled with everything under it, and the resting
one is hidden only while the Scene view draws. Nothing of yours moves, and nothing of it is saved or exported. **Wrap**
and the fingertip snap close on the pulled trigger. With **Show in Scene View** on TubeKit Firearm, the
template's own trigger moves too.

A trigger node whose TubeKit Part has **Own Motion** on is drawn by its own motion: from its Rest value to its Pulled
value, turned about or slid along its own axis, as the game moves it. It needs no template sheet. Every other node
bound to a part the trigger moves is drawn as the template's sheet moves that part (`firearm.motions` in
[TEMPLATE_SHEET.md](TEMPLATE_SHEET.md)). When nothing of the gun is drawn pulled, a line under the states says why:

- `The pulled trigger needs the template's sheet. Make Sheets reads it.`
- `The template's sheet is older than the pulled trigger. Make Sheets again.`: a sheet of TubeKit 1.1.1 or older.
- `The template's sheet has no motion for its trigger.`
- `No node is bound to the trigger.`

Turn **Pulled Trigger** off to shape the hand with the trigger at rest.

### A palmed magazine

The game lets one hand hold two magazines, so a player reloads with the second right after the first. The hand holds
the first magazine by its palm grip, such as `_MagPalm_Grab` of `GPistol_9mm_17rd_Magazine`, and the game puts the
second where the template's palming points say: the second magazine's reference point on the first one's secondary
point, one pair for each hand. Both magazines are yours, so both have your model at the template's numbers.

On that grip of a magazine, **Palmed Magazine** draws the second magazine in the hand while the hand shapes are
selected, for each hand shown: **Yours** draws your magazine's meshes, **Template's** the template's real model from its
item sheet, and **Off** nothing. It is drawn where it rests in the hand, before either magazine goes into a gun. Nothing
of it is selectable, saved, or exported. Its lines:

- `The hand sheet is older than Palmed Magazine. Read Hands again.`: a sheet read before TubeKit 1.2.0 has no palming
  points. Press **Read Hands**.
- `Template's needs the item sheet of .... Make Sheets reads it.`: press **Make Sheets**, or choose **Yours**.

The second magazine's place is the template's and cannot be moved yet. A model much larger than the template's, or
far from where the template's body sits, may cut into the second magazine. Keep your model close to the template's
outline where the two meet.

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
Toys. The VendOs of sandbox levels list every listed item. The Hub's VendO and the Facility's list only an item the
Hub and Facility group sells, and the line then adds where, such as ", and in the Hub and the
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

Buttons need the profile's **TubeKit Version** at 1.0.0 or newer, and the check warns until it is. The Hub's VendO
lists only unlocked items, so an item or a folder of mod items opens empty there. Keep Sandbox Only
checked for those. No button ever shows on the Hub's onboarding VendO. The buttons are made by generated code only.
With Own Source, add them in your code with `mod.Vendo.AddButton`, as [vendo-button.md](recipes/vendo-button.md)
shows. A button that runs code of its own needs Own Source too. **Test in Game** looks for the buttons in the Hub and
in the Indoor Range, and presses each, as [Test in Game](#test-in-game) says.

### The Hub and the Facility

The Hub and Facility group of TubeKit Item sells the item in the Hub's VendO and in the VendOs of Facility runs: a
prop, an attachment, a round, a magazine, or a gun. It writes the item's `hub` part and makes the package format 5 (see
[ITEM_PACKAGE.md](ITEM_PACKAGE.md#the-hub-and-the-facility)).

| Field | What it is |
| --- | --- |
| In The Hub And Facility | Off, the default: the item is in the sandbox VendOs only. On: sold in the Hub and the Facility. It needs Listed in the VendO group. |
| Meat, Mustard, Metal | The price, 0 to 30000 each. A box left off says `template's` on a round, a magazine, or a gun, and `0` on a prop or an attachment, which needs one on at least. All three on at 0 is free. |
| Unlock By Level, Unlock Level | The player level, 1 to 30, from which every VendO that charges lists the item. 1 is from the start. Off: no level unlock. |
| Chip Levels | The campaign's Facility levels whose VendOs can carry the item on a chip. All six is written as `all`. Nothing: no chip. |
| Chip Chance | The chance that one VendO of those levels carries it, 0.01 to 1. |

Under the price a line says what the RecyclR pays back, by the game's rule: "Recycles for 8, 2, 9 at the start and 30,
7, 35 at the last upgrade" for a price of 60, 15, 70. There is no recycle value to set. On a round, a magazine, or a
gun with a box left off the line says the template's price applies. A prop or an attachment with all three off is an
error, with the fix **Turn on the three prices**, and In The Hub And Facility with Listed off is an error, with the fix
**Turn on Listed**. A price below 0 or above 30000 is an error with a fix that sets it to the nearest it may be. The
profile's **TubeKit Version** must be 1.0.0 or newer. The check warns until it is, with **Set TubeKit Version to 1.0.0**.

What a player keeps depends on **Mod Items in Hub and Facility** on the **TubeKit** page of the wrist menu's **RETUBED** tab, which
is `[Saves] ModItemsInVault` in their `BepInEx\config\retubed.tubekit.cfg`, off by default, and takes effect when the
game starts again. Off: the item is sandbox only, nothing of it is sold, and nothing of it is kept after a level change or a
restart. On: it is sold as set here, and TubeKit keeps every mod item the player has, props and attachments included,
in its own files beside the game's saves: in the hands, the pockets and quick belt, the InVentO, the vault, and on a
gun's rail, across a level change, a Facility run, and a restart.

## Levels

A level is a scene: a new level in the Hub's sandbox panel, made of your models or Unity's shapes, with no code. A
level starts empty, with the game's player, VendO, and systems: the game loads the Indoor Range for them, switches
everything else of it off, and builds your scene there, while the view is black. One project holds items and levels,
and one profile ships both.

**TubeKit > Create > Level** makes a level to start from: a scene in the `Levels` folder beside the profile open in the
TubeKit window, added to that profile's **Levels** list and opened. It holds a floor, a concrete wall, a steel wall, a
pillar, a sun, the player's start, and the VendO's place, of Unity's shapes with URP Lit materials saved beside the
scene. With no profile open, you choose a folder. **New Level** under the profile's Levels list does the same.

| In the scene | In the game |
| --- | --- |
| TubeKit Level, on any GameObject, one per scene | The level: its name, picture, sky, light, fog, sound, and default surface |
| TubeKit Player Start | Where the player stands when the level loads, facing its blue arrow, and where the game's reset puts them |
| TubeKit VendO Place | Where the VendO stands, its screen facing the blue arrow |
| Each active GameObject with a mesh, a collider, or a light, and the GameObjects above it | A part of the level, with its name, position, rotation, and scale |
| A Mesh Filter and a Mesh Renderer | What the part draws: the mesh and one material per submesh, by the rules of [Materials and textures](#materials-and-textures). Unity's built-in shapes are drawn by the game's own |
| A Box, Sphere, Capsule, or Mesh Collider | A collider the player stands on and bullets hit. A Mesh Collider may be convex or not |
| TubeKit Surface, or the level's Default Surface | The game surface those colliders hit as: bullet impacts, holes, and their sounds |
| A Light of type Directional | The level's sun. One per level |
| A Light of type Point or Spot | A light of the level |
| A Light on Baked, and the bake of the Lighting window | The level's lightmaps, with the light's shadows. The light itself is not a light of the level |
| A Light Probe Group, baked | The level's light probes: they light the player's hands, items, and enemies where they stand |
| A Reflection Probe | A reflection probe the game renders from its place when the level loads |
| The Lighting window's Skybox Material, with Sky on Skybox | The level's sky, drawn into a cubemap at the export |
| A Skinned Mesh Renderer | A mesh drawn in the pose it has in the scene, with its blend shapes as set. It does not move. See [Skinned meshes](#skinned-meshes) |
| A Terrain | Its shape, holes, colliders, and trees, drawn in one material. See [Terrain](#terrain) |
| A URP Decal Projector, with a material on Shader Graphs/Decal | A decal: the level's meshes inside its box, cut to it, lifted 2 to 10 mm, drawn lit transparent in the draw order of its Priority. See [Decals](weenies/level-decals.md) |
| A Particle System, with a material on Universal Render Pipeline/Particles/Unlit | A particle system rebuilt by the game, module by module. See [Particle systems](weenies/level-particles.md) |

**GameObject > TubeKit > Player Start** and **VendO Place** add the two markers. The Scene view draws the player at 1.8
m and the VendO at its size, each with its arrow.

Rules:

- **Every part is on the layer the player walks on.** The export puts each part on the game's Environment layer, so
  Unity's layers in the scene do not matter.
- **Inactive GameObjects and GameObjects tagged `EditorOnly` are left out**, with everything under them. So are
  GameObjects with nothing to draw, collide, or shine below them.
- **Shared assets are written once.** A mesh or material used by a level and by an item is in the package once.
- **Left out, with one note per level:** rigidbodies, cameras, and scripts that are not TubeKit's.

### TubeKit Level

The inspector shows the fields in groups, the level's buttons, and its problems at the bottom. A change shows the
level's ambient light and fog in the Scene view.

| Group | Fields |
| --- | --- |
| Identity | **ID**: letters, digits, and underscores, unique in the mod. Keep it between releases: vault scenes saved in the level name it. **Display Name**: the name in the Hub's panel. **Description**: the level's own page in the panel. **Grid Description**: the short text under the name, `Sandbox Scene` as the game's levels. **Picture**: a PNG or JPG, about twice as wide as high. **Content ID** and **Scene ID**: only to keep those of an earlier release. |
| Sky and Light | **Sky**: Game Default (TubeKit's light blue), Color, with **Sky Color**, or Skybox, the Lighting window's **Skybox Material**, with **Sky Size** (512 or 1024 a face). **Ambient**: Game Default (a neutral gray), Color, with its **Color** and **Intensity** (0 to 8), or Environment, the Lighting window's **Environment Lighting** as Unity computes it: the light from every side, on the level, the player's hands, and every item. **Fog**: Game Default (no fog of the level's own), None, or Fog, with its **Color** and **Density** (0.005 hides things about 250 m away). |
| Surfaces | **Default Surface**: the game surface of every collider without a TubeKit Surface, such as `Concrete_Solid`. Its search button lists the game's surfaces, as a TubeKit Surface's does. |
| Game | **Draw Distance** in meters (0 keeps the game's). **Return To Hub** in the pause menu. **Enemy Navigation**, on by default: the game builds where enemies walk from the level's colliders (see [Where enemies can walk](weenies/level-enemy-navigation.md)). **Gunshot Tail**, **Reverb**, and **Ambience**: the game's sound class names, such as `OutsideForest`, `Forest`, and `Forest1`, or `None` for no ambience. Empty is TubeKit's default: tail `OutsideOpen`, no reverb, no ambience. |

The buttons: **Check** runs the level's checks again. **Take Picture** makes the picture from the Scene view as it looks
now, 512 x 256, with the level's sky behind, saves it beside the scene as `<scene> Picture.png`, and sets it.

Under **Enemy Navigation**, **Show Enemy Navigation** draws where the game's enemies can walk in the Scene view,
translucent blue, worked out as the game works it out when the level loads: the level's solid colliders, an agent 0.4 m
round and 1.7 m high, slopes up to 45 degrees, and steps up to 0.55 m, with Unity's own NavMeshBuilder. It follows
every change of the colliders, is for this editor session only, and is never exported. The enemy spawns' checks use the
same ground.

### TubeKit Spawn

Places a game item, an item of the mod, or the game's enemies at its GameObject's place when the level loads (or when
a signal starts it, with **Starts** on **Waits For A Signal** and a TubeKit On Signal set to **Spawn** on the same
GameObject, which is then a node a signal names). Add it
with **GameObject > TubeKit > Item Spawn** or **Enemy Spawn**, or **Add Component > TubeKit > TubeKit Spawn**. A level
has at most 256 spawns. The inspector shows **Kind**, the kind's fields, **Starts**, and the level's problems about
this spawn.

| Kind | Fields | In the game |
| --- | --- | --- |
| Item | **Item**: a game item's full content ID, or an item of the mod by its ID. Its search button lists the mod's items first, then the game's, targets marked. | Spawned through the game's own spawning while the view is black, turned as the spawn. From then on a normal item: taken, saved in vault scenes, removed by Clear Everything. An item of the mod is placed only when the VendO lists it. |
| Enemy | **Enemy**: a Sosig profile's full content ID, its search button listing the game spawner's own first. **Team**: Auto (Infected for Greydogs, Friendly for the Hub's people, Hostile for the rest), Hostile, Friendly, or Infected. **Behavior**: Guard, Wander (with **Radius**, 1 to 50 m), or Patrol (with **Loop**, Loop or Back And Forth, along the spawn's child objects in order, 2 to 32). **Count**: 1 to 8. **Respawn**: 0, or 5 to 3600 s after one dies, while the player is 15 m or more away. **Neutral Security** (SoSec only). **No Loot**. | Placed after the fade-in with the game's own idle behaviors. Kept out of vault scene saves, and placed again after a vault scene restore. At most 64 in a level, counted with Count. |

The Scene view draws every spawn: an item as a box of its size with its name (the size comes from the game content
list of TubeKit 1.2.0 or newer), an enemy as a figure colored by team (red Hostile, purple Infected, green Friendly)
with its facing, its count, a Guard's view, a Wander's circle, and a Patrol's route. A spawn drawn red has a problem.
See [Targets and items in a level](weenies/level-items.md) and [Enemies in a level](weenies/level-enemies.md).

### Dynamic shooting courses

A level with **TubeKit Course** on its root is a dynamic shooting course: it is in the game's Dynamic Shooting picker,
not in the Hub's sandbox panel. **Make It a Course** in the TubeKit Level's **Course** group adds the component, a
**TubeKit Course Area** at the Player Start, and a stop button. The course's name, description, and picture are the
TubeKit Level's, and its start is the **TubeKit Player Start**.

| Component | Fields | In the game |
| --- | --- | --- |
| TubeKit Course | **Pack** (empty: the mod's name), **Pack Picture** (PNG or JPG, about 600 x 900), **Kit** (None, Glock, 1911, 1911 climbing, 1911 light, Mosin-Nagant, Python), **Bronze**, **Silver**, **Gold** (scores: the hit factor times 1000, rising), **Stop Button**, **Second Stop Button**. **Par Time** and **Suggest Medals** set the medals from the most points. | The course's pack, its medals on the picker's button and the card, the kit of the Predefined mode, and the buttons that end a run when pressed or shot. |
| TubeKit Course Area | none. Its Box Collider, with Is Trigger on, is its shape. Up to 16. Add one with **GameObject > TubeKit > Course Area**. | A shot fired while the head is outside every area costs 10 points. A fault line shows on its floor. |
| TubeKit Spawn, Kind Course Target | **Type** (Paper, No-Shoot, Animated Paper, Steel, Spinner, Plate Rack, Hand Plinth, Climb Handle), **Shape** (the type's own), **Motion** and **Starts On Signal** (animated paper), **Sends When Down** (steel), **Sends While Held** and **Sends When Let Go** (hand plinth). Add one with **GameObject > TubeKit > Course Target**. Its front, the white arrow, faces the shooter. | The game's own element, placed into the course at each build and reset at each start of a run. Paper under a moving part rides it. |

A course fits in 160 x 40 x 160 m round the level's origin. It has no enemies and no navigation, and its lightmaps
are Non-Directional. Item spawns are placed again at each start of a run. The Scene view draws each target at its true
size with its zones and its front, the areas as green boxes, the start with its panel, the stop buttons in red, and the
stage's limit while TubeKit Course is selected. See [Make a dynamic shooting course](weenies/level-course.md) and
[Every course target](weenies/level-course-targets.md).

### The level's checks

They run in the TubeKit Level's inspector while the scene is open, and with every **Check**, **Build**, and **Test in
Game** for each scene of the profile's Levels list. A scene that is not open is opened beside the others for the
export and closed again. A scene with changes that are not saved is exported as it is, with a warning and **Save the
scene**.

| The check | Level | Fix |
| --- | --- | --- |
| No TubeKit Level in the scene, or more than one | Error | **Add a TubeKit Level** |
| No ID, an ID with other characters, no name | Error | **Make an ID from the name**, **Fix the ID**, **Use the scene's name** |
| A content ID or scene ID that is not valid, or the Indoor Range's scene ID | Error | |
| No TubeKit Player Start, or more than one | Error | **Add a player start** |
| No collider of the level below the start, from 3 m above it to 20 m below | Error | **Add a floor under the start** |
| The start more than 0.5 m above the floor | Warning | |
| No TubeKit VendO Place: the VendO stands where the game puts it | Warning | **Add a VendO place** |
| More than one VendO place, or a tilted one | Error, Warning | |
| A material on a shader the export does not know | Error | |
| A Wheel Collider, or a Terrain Collider without a Terrain | Error | |
| A skinned mesh: drawn in its scene pose, it does not move | Note | |
| A skinned mesh with no mesh, or missing some of its bones | Error | |
| A terrain's triangles above 1,500,000 for the level, or more than 16 terrains | Error | **Set Mesh Detail to Half** (or Quarter) |
| A terrain without a Terrain Collider: not solid | Note | **Add a Terrain Collider** |
| Neighbor terrains that do not meet, or whose height samples do not line up | Warning | |
| A terrain under parents that turn and scale it unevenly | Error | |
| A terrain with no layer and no Ground Material: drawn gray | Warning | |
| Painted layers (only the ground material is drawn), grass and details (left out) | Note | **Turn on Tint From Layers** for painted layers |
| Tint From Layers on with only the first layer painted | Note | |
| Tint From Layers with a painted layer lighter than the first in red, green, or blue: it adds nothing in that color | Warning | **Make ... the first layer** (its painted weights and surface move with it) |
| More than 2,000 trees, or more than 1,500,000 tree triangles | Error | **Turn off Trees** for 2,000 |
| More than 500 trees | Warning | |
| A tree material on a tree shader, a tree with no prefab or nothing Unity's terrain draws | Error, Warning | |
| A collider marked Is Trigger | Warning | |
| Colliders with no surface: bullets hit them as the game's default | Warning | **Use Concrete_Solid as the default** |
| More than one directional light | Error | |
| An area light | Error | |
| A Mixed light before a bake: the game uses its real-time part only | Warning | **Set to Realtime** |
| More than 24 point and spot lights: the game draws at most 32 at once, and keeps 8 for its own (muzzle flashes, lights on carried items, the VendO) | Warning | |
| A light with shadows: the game draws no shadows of lights in real time | Note | |
| Enemy Navigation off: enemies cannot walk in the level | Note | **Turn on Enemy Navigation** |
| A spawn with no item or enemy, or with a name that is not a full content ID | Error | **Choose an item**, **Choose an enemy**, **Use the game's ...** |
| A spawn's ID that the game content list lacks | Warning | **Use ...** when the list has that name under another path |
| An item named as an enemy, or an enemy as an item | Error | **Make it an Item Spawn**, **Make it an Enemy Spawn** |
| An item of the mod that the VendO does not list | Warning | **List it in the VendO** |
| An item spawn inside a collider, or with no ground within 5 m below | Warning | **Lift it onto the ground below** |
| An enemy spawn with Enemy Navigation off | Error | **Turn on Enemy Navigation** |
| An enemy spawn or a patrol point more than 1 m from walkable ground | Warning | **Move it onto the nearest walkable point** |
| A patrol with fewer than 2 points | Error | **Add points from the spawn** |
| A respawn other than 0 or 5 to 3600 s | Error | **Set it to 5 s**, **Set it to 3600 s** |
| A hostile enemy within 10 m of the Player Start with nothing between | Warning | |
| More than 24 enemies, or more than 64, counted with Count | Warning, Error | |
| More than 256 spawns | Error | |
| A spawn that waits for a signal with no TubeKit On Signal set to Spawn on it | Warning | **Add a TubeKit On Signal** |
| No sun and little ambient light: the level is dark | Warning | |
| More than 3,000,000 triangles, or more than 256 MB of meshes | Warning | |
| More than 2 GB of meshes, the most an item package holds | Error | |
| A collider more than 5 km from the scene's middle | Warning | |
| No picture | Warning | **Take Picture** |
| A picture that is not a PNG or JPG file | Error | |
| Two levels of the profile with one ID | Error | |
| The profile's TubeKit Version below 1.0.0 | Warning | |

The checks of baked lighting, light probes, reflection probes, and the sky, each with its fix, are in
[The level's checks and their fixes](weenies/level-checks.md#baked-lighting-and-the-sky). They hold a bake to what the
game draws: Linear color space, the High Quality lightmap encoding, Lighting Mode Baked Indirect, no Realtime Global
Illumination, and Light Probe Groups. A Baked light before the first bake, a lightmapped object that moves (an
Animator or an Animation on it or above it), a lightmapped mesh without second UVs, more than 32 lightmaps, lightmaps
above 4096 on a side or 256 MB in all, more than 4,604 light probes, and more than 64 reflection probes are each a
problem with its fix.

Then TubeKit's own level reader reads what the export wrote, as the game does, and its messages start with `The game
cannot read the levels.`, `The game leaves this level out.`, or `The game's check:`.

### Moving parts, signals, and sounds

Unity's own tools make them, and three small TubeKit components say how they play and what starts what. The guide's
pages are [Parts that move](weenies/level-moving-parts.md), [Doors, buttons, and signals](weenies/level-signals.md),
and [Sounds of your level](weenies/level-sounds.md).

**Moving parts.** Every object of the level with an **Animator** (its Controller's default state on the first layer)
or a legacy **Animation** is a moving part. The export samples its clip with Unity's own animation code, at 60 samples
a second, at every key, and just before every Constant key, so Euler and quaternion curves, weighted tangents, and
legacy clips play as Unity plays them. Then it keeps only the keys a straight line between them cannot reproduce
within 0.5 mm, 0.05 degrees, 0.1 % of a scale, and 0.5 % of a light value. A clip plays Position, Rotation, and Scale
of its object and of any object under it, the active box, and a Light's Enabled, Intensity, and Color. Anything else
is left out with a warning that names it. An inactive object that its clip switches on, or that a TubeKit On Signal
shows, is exported hidden.

**TubeKit Motion** (optional, beside the Animator): **Starts** (When The Level Loads, Waits For A Signal), **Plays**
(As The Clip Says, Once, There And Back, Loop, Ping Pong), and **Speed** (0.05 to 20, times the state's own speed).
Without it, a clip plays when the level loads, in a loop when its Loop Time is on.

In the game, parts play on the game's clock, so slow motion slows them and the pause stops them, from the moment the
view fades in. A part with colliders is a kinematic body moved in the physics step: it carries items resting on it,
and the player on a floor that moves straight up or down at most 1 m/s. The player is not carried sideways or turned.
Bullets leave no holes on moving parts, so none is left hanging in the air, and the impact sound still plays. Moving
parts are left out of the enemies' navigation.

**TubeKit Trigger** sends a signal: **When** (The Player Enters, The Player Leaves, A Hand Touches It, It Is Shot, The
Level Loads, A Signal Arrives, Its Motion Reaches The End, Its Motion Reaches The Start), **Signal In**, **Send**,
**Delay** (0 to 3600 s), **Repeat Every** (for The Level Loads and A Signal Arrives, 0.1 to 3600 s), and **Only Once**.
The zone of The Player Enters and The Player Leaves is a Box, Sphere, or Capsule Collider with Is Trigger on the same
object, drawn green in the Scene view. The game checks the player's head and feet (0.15 m above the ground, so a zone
flush with a floor holds a player on it) against it each frame, and once in, the player leaves only 0.1 m past it. A hand
touches by its fingertip within 1.5 cm of the object's colliders, as the game's own buttons are pressed. Without Only
Once, the player's and the hands' triggers rest half a second between sends. Several triggers may sit on one object.

**TubeKit On Signal** does one thing when its **Signal** arrives: **Do** Play, Play Backward, Toggle Direction, Stop
(its clip), Show, Hide, Toggle Shown, Move The Player Here, Play Sound, Stop Sound, Spawn (the object's TubeKit
Spawn that waits for a signal), Play Particles, or Stop Particles (the object's Particle System). The menu lists only what the object can do. A signal's name is 1 to 40 letters, digits, spaces, hyphens, and underscores, and case does not count.
A signal arrives the frame after it is sent. Several On Signals may sit on one object.

**Sounds.** A plain **Audio Source** with a `.wav` or `.ogg` clip is a sound of the level, its file copied into the
package under `snd`. The game plays it through its own sound system, under its sound effects volume, and pauses it
with the game. It plays its clip (the field Audio Generator in Unity 6000.3), Play On Awake (on load, and whenever its
object is shown), Loop, Volume, Pitch (0.1 to 3), Spatial Blend, Min and Max Distance, Logarithmic and Linear rolloff, and Spread. A mixer group, Reverb Zone Mix,
Custom rolloff (played as Logarithmic), Spatialize, Doppler, and filters are named in one note per source. There is no
game reverb on a level's own sounds.

Limits: 200 animated objects, 256 objects per clip, 200,000 keys after the reduction, 256 triggers, 512 On Signals, and
64 sounds. No logic: no counters, conditions, random choices, or scores. A level built in code has them.

### How a level is shipped

The export writes the level into the mod's item package, beside the items: its meshes into `meshes.bin`, its materials
and textures into `items.json` and `tex`, its picture into `levels\<ID>.png`, and the level itself into `levels.json`.
[LEVEL_PACKAGE.md](LEVEL_PACKAGE.md) describes the file. There is no asset bundle: the game draws a level with its own
shaders, as it draws an item, so a level never draws pink and does not depend on the Unity version that built it. A mod
of levels alone has an `items.json` with no item in it.

The generated plugin adds the levels with `mod.Levels.AddPackage`. With Own Source, call it yourself after
`mod.Items.LoadPackage("items")`. Levels need TubeKit 1.0.0 or newer: set the profile's **TubeKit Version** to 1.0.0.

In the game, the level's sky is one color or its skybox behind everything, and its ambient light also lights the items,
the player's hands, and the VendO. A bake's lightmaps (full HDR, BC6H) and its light probes go into the package's
`light` folder. Reflection probes go as places only: the game renders each when the level loads, and adds the
environment probe to every level, so shiny metal never reflects black. A collider on a surface the game does not have is one warning in the log, and hits as the game's
default. Bullets fly over the whole level and 50 m around it. When the player leaves, everything the level made is
destroyed after the Hub has loaded.

### Skinned meshes

A Skinned Mesh Renderer is drawn in the pose it has in the scene: its bones where they stand, its blend shapes at
their weights. The export bakes it into a plain mesh with its materials, under the renderer's own GameObject. A Mesh
Collider on the same GameObject that uses the same mesh takes the same pose, so the player and bullets meet what they
see. A Mesh Collider elsewhere keeps the mesh as modeled. Nothing about it moves in the game: pose a character or a
statue in the scene, and it stands so. A note on the TubeKit Level says so for each one.

### Terrain

A Unity Terrain is exported as meshes: its shape in squares of 64 x 64 height samples, its holes, its trees, and its
colliders, under the terrain's own part. Unity draws a terrain unturned and unscaled at its position, and so does the
game. See [Terrain in a level](weenies/level-terrain.md) for the steps.

| On the terrain | In the game |
| --- | --- |
| Heights, holes | The same, at the Mesh Detail. A square is a hole when at least half of it is a hole |
| Terrain Collider | Mesh Colliders of the same shape. Without one the terrain is not solid, as in Unity |
| Painted terrain layers | Not drawn. Each square hits as the surface of the layer painted most there. With **Tint From Layers**, they tint the ground |
| The terrain's look | One material: TubeKit Terrain's **Ground Material**, else URP Lit made from the first terrain layer (its color, normal, and mask maps, its tile size as tiling) |
| Trees | Each tree as its prefab's first level of detail (or the Mesh Renderer on its root) and its root's colliders, placed, turned, and scaled as on the terrain. Every tree of a prototype shares one mesh and one material |
| Neighbor terrains | Joined: each shared edge sample takes the mean of their heights |
| Grass, details, tree wind, billboards, SpeedTree and Nature shaders | Left out |

**TubeKit Terrain** (**Add Component > TubeKit > TubeKit Terrain**) is not needed: a terrain without it exports with
its defaults.

| Field | What it does |
| --- | --- |
| **Mesh Detail** | Full, Half, or Quarter: every height sample, every second, or every fourth. Default Full |
| **Ground Material** | The one material of the terrain, a URP Lit material. At Tiling 1 its texture repeats once a meter. Empty: made from the first terrain layer |
| **Tint From Layers** | Each vertex takes the painted layers' colors as a ratio to the first layer's (in linear light, each channel at most 1), softened between alphamap texels, on a copy of the ground material that draws vertex colors. White where the first layer is alone. It can only darken: make the first layer the lightest. Needs item package format 9. Default off |
| **Surfaces** | A game surface for each terrain layer, a row per layer with the surface search. Empty: the terrain's TubeKit Surface, else the level's Default Surface |
| **Trees** | Exports the terrain's trees. Default on |

The UV0 of the ground is in meters from the terrain's corner. The UV1 is Unity's own lightmap UV of a terrain, 0 to 1
over it, so a terrain baked in the Lighting window keeps its lightmap: every chunk takes the terrain's place in it.
Trees and skinned meshes are not lightmapped, in Unity or in the game: light probes light them. The limits: 1,500,000 terrain triangles and 16 terrains in a level, 2,000 trees (a warning above 500), and
1,500,000 tree triangles.

### What a level cannot have yet

- Shadows of lights in real time. The game's shaders draw none. Set the light to Baked and bake: its shadows are in
  the lightmaps.
- Shadowmask and Subtractive lighting, Realtime Global Illumination, and Adaptive Probe Volumes.
- Squads of enemies that call each other, alarms, Facility encounters, rolled loot, Weenies, and turrets. Placed
  items and enemies are TubeKit Spawn's.
- Enemies that jump gaps, climb ladders, or open doors.
- Logic in its signals (counters, conditions, random choices), floors that carry the player sideways or turn them,
  doors pushed open by hand, and the game's reverb on its own sounds. Moving parts, triggers, doors, and sounds of
  its own are in [Moving parts, signals, and sounds](#moving-parts-signals-and-sounds).
- Water. A see-through plane reads as a faint tint in the game, bullets pass through it, and there is no swimming, so
  it is not built. A lit transparent plane over a floor gives a puddle's look, and only its look.
- A terrain's painted layers, grass, and details. A skinned mesh that moves.
- In a dynamic shooting course: scoring numbers of its own, enemies, steel or spinners on a moving part, a kit of its
  own, and the pop-up motion.

## Checks

Checks run while you work. Their messages appear:

- in the item's inspector, at the bottom
- in the profile's inspector and the TubeKit window, under the field they are about
- in the TubeKit window's Problems list, with the item's ID before each line

A message says what is wrong and what to do, and names fields as the inspector shows them. Errors stop a build.
Warnings ask once. Notes are for your information. Click a line in the Problems list to select its object. A button on
the line repairs it when the check has a fix: **Make an ID from the name**, **Fix the ID**, **Use the GameObject's
name**, **Move the scale into the children**, **Make names unique**, **Set the scale to 1**, **Clear Grip**, **Set Grip to ...**, **Replace With Hand Shapes**,
**Replace With Fore Grip Point**, **Replace With Main Grip Point**, and **Remove Grab Point**.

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

With Generated code, the build holds a test suite named `items`. It starts in the Hub with the levels and the hand
shapes, then runs in the Indoor Range. When the mod has [levels](#levels), first, for each level:

- TubeKit's levels work on this game build, the levels were read, and no level was left out
- the level is listed, and the Hub's sandbox panel shows it with its name, and its picture when it has one
- it loads and is built. When it is not, the check names the reason, such as no ground under the start
- the player stands on the level's ground, and still stands there a second later
- the VendO stands on the level
- its picture from the player's head is not black, and one more looks at the sky
- leaving goes back to the Hub, the level is taken down, and nothing of it is left

Then it checks that:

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

When the profile has [VendO buttons](#buttons-on-the-main-page), in the Hub: a button with Sandbox Only unchecked is on
the VendO's main page, and one with it checked is not.

Then, in the Indoor Range, every button is on the VendO's main page, and a press, as a hand presses it, does what the
button says and shows the item spawner. Then, for every item the VendO lists:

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
- **A self-loading gun with a tube** and no magazine, such as one on the `SPAS12`, gets four loose rounds in its tube,
  its action worked once to chamber one, and three pulls that must fire three shots, eject three cases, and leave the
  gun where it was.
- **A gun that does not load itself** (a pump gun, a bolt action, a break action, a rolling block, or a revolver) is
  worked as a hand works it. It gets a round it chambers, and a box magazine when it takes one. Loose rounds go in with
  its action open, the action is closed, a break action's or a rolling block's hammer is cocked by the test (a bolt or a
  pump cocks its own, and a revolver fires double action), and one pull must fire one shot. Then the action is worked: the
  spent case must leave the gun, thrown out or taken out as a hand does, and a bolt or a pump must feed the next round.
  This part runs at 90 frames a second at most, as a headset does: such a hammer fires only when one frame carries it
  the last of its fall, which a desktop's faster frames can miss. A slower PC is left at its own pace.
- **A magazine**, filled, must hold its capacity, seat and lock in a gun that takes it (the mod's own first), feed two
  shots, and come out again.
- **A round** is loaded into a magazine of a gun of its caliber, the mod's own first, and the box of what the magazine
  draws of it must be within 1.5 mm of its template round's in a magazine of the same gun (`Arms.DrawnRounds`). It is
  fired from that gun. A projectile must leave faster than 0 m/s. With
  Velocity or Velocity Scale on, the template round is fired from the same gun as the base, and the round's muzzle
  velocity must be within 5 % of the base times Velocity Scale, or times Velocity over the template's base velocity.
- A gun with a magazine fit of the mod's own is fired with the mod's own magazine, and a gun with a caliber of the mod's own with the mod's own round.

Then, when the mod has [gloves](#gloves), each glove is worn:

- TubeKit makes gloves on this game build (the feature `Items.Gloves`)
- its pickup object spawns and is a wearable of the game
- put in the player's right glove slot as the wrist menu puts it, it dresses both hands: every material of each hand's
  mesh draws the glove's own base map
- taken off the slot, both hands are the game's again

Each node that draws a [game part](#game-parts) is checked once its item is pictured: the node is there, and under it
the game supplied the part, at least one switched on mesh with every material set. A part TubeKit left out fails, and
the mod's log says why.

Then, when the mod has [skins](#skins), each game item a skin names is spawned in a row behind the items:

- TubeKit makes skins on this game build (the feature `Items.Skins`), and no skin was left out of the package
- the item spawns as the VendO spawns it
- each material of the package's first skin of that item by ID draws TubeKit's copy with the skin's maps, none the
  game's own. A skin TubeKit leaves out on the item fails with its reason

A mod of skins alone loads the Indoor Range for them. At the end it clears every spawned item with Clear Everything and checks that none is left. Items with Listed off are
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
| `items_<ID>_worn.png` | Both hands wearing a glove, from in front of them |
| `items_<item>_<skin ID>.png` | A game item a skin names, with the skin |
| `items_levels_<level ID>_view.png` | A level, from the player's head at its start |
| `items_levels_<level ID>_sky.png` | A level's sky, from the start |

In a hand's picture name, every character of the grab point and the state but letters, digits, and `-` is `_`, so the
G17's main grip of a gun `Pistol` gives `items_Pistol__MainGrip_right_from_right.png`.

Each check's line, PASS or FAIL with its detail, goes to the output. The line under the buttons gives the count. The
pictures and the results file are in `<project>\TubeKitBuild\<Assembly Name>\selftest_out\items`, with the game's log.

The test shows that each item is built, draws, lies still, fits a rail, switches, feeds, and fires, and how the hands
sit on it. How it feels in the hand needs a headset: **Build and Install**, then press **Play** in RETUBED.

The test's code is in the build folder's `src`: `SelfTestItems.cs`, `SelfTestGuns.cs` for rounds, magazines, and guns,
`SelfTestGloves.cs` for gloves, `SelfTestSkins.cs` for skins, `SelfTestHub.cs` for items In The Hub And Facility (each
one's unlock level and price, read in the Hub from the game's level rewards, with `ModItemsInVault` on in the test's own
config, `selftest_config\retubed.tubekit.cfg` in the build folder), `SelfTestGameParts.cs` for game parts, with the list of the
mod's nodes with a game part at its top, `SelfTestLevels.cs` for levels, and `SelfTestHands.cs` for hand shapes, with the list of the mod's shaped grips at its
top, each written only for a mod that has those. Read it to learn the test calls, as
[firearm-test.md](recipes/firearm-test.md) and [hand-shape-test.md](recipes/hand-shape-test.md) explain them. It is written
again at every build. The plugin, `Plugin.cs`, names levels and sound replacements only for a mod that has them, so a mod
without them loads on an older TubeKit, down to the profile's **TubeKit Version**.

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
| `Items` | One prefab per item and per skin, named by its ID |

It also writes `Import Record.asset`: where the items came from. The prefabs are added to the profile open in the
TubeKit window. A round, a magazine, or a gun gets its kind's component, its parts their TubeKit Parts, and its points
their TubeKit Points. A skin becomes a prefab of its own with TubeKit Skin, its maps the imported textures, and a node
with a game part gets a TubeKit Game Part. The package's definitions go to the profile's Definitions. The output says what was made and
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
- **Lasers, sights, and mounts.** A first-game laser, sight, or mount for other attachments comes across as a plain
  part, and the converter's line names it. Add a TubeKit Laser, TubeKit Reflex Sight, TubeKit Scope, or TubeKit Mount.

The tutorial [Open an H3VR mod in Unity](weenies/convert-h3vr-mod.md) goes through it.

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
| `-tubekitResult` | A file the last line, the summary, is added to, as a line of its own. |

Every line in the log starts with `[TubeKit] `. The last is `[TubeKit] <step>: ok` or
`[TubeKit] <step>: failed at <step>, N errors`. `zip` also names the zip, and `test` gives the count and each picture.
Unity exits with 0 when the step worked, 1 when it failed, and 2 for bad arguments. A project made with `unity-new`,
set up with `-tubekitSetup`, and tested this way passes with its three sample items. See TubeKit's `tools\README.md`.

`-executeMethod TubeKit.Unity.Editor.TubeKitCommandLine.UseRetubedCopy` does what **Use RETUBED's Copy** does, without
its question, and takes `-tubekitResult` too. Its last line is `[TubeKit] use-retubed-copy: ok`,
`[TubeKit] use-retubed-copy: ok, already RETUBED's copy`, or `[TubeKit] use-retubed-copy: failed` after the reason.

## What is not supported yet

- Lever actions, single-action revolvers, falling blocks, and trapdoor rifles. See [What this version does not do](#what-this-version-does-not-do).
- Muzzle devices and suppressors of your own, stocks, and bipods. Lasers, sights, scopes, foregrips, and mounts are
  supported: see [Lasers](#lasers), [Sights and scopes](#sights-and-scopes), and
  [Mounts and mount types](#mounts-and-mount-types).
- Logic in a level's signals, water, and a terrain's blended layers. See [What a level cannot have yet](#what-a-level-cannot-have-yet).
- A campaign editor. A campaign of your own is written in `campaigns.json` or in code: see
  [CAMPAIGNS.md](CAMPAIGNS.md).
- Mod code compiled inside Unity. Own Source is compiled by TubeKit's tools.
- Trying an item in Unity's play mode. Use **Test in Game**.
- Skinned meshes, animations, particle systems, and audio sources on an item.
- A glove with a mesh of its own. See [What a glove cannot have yet](#what-a-glove-cannot-have-yet).
- A skin on an enemy's gun, on one copy of an item, or on a game part. See [What a skin cannot have yet](#what-a-skin-cannot-have-yet).
- A game item's meshes and textures copied into the project as files to change. Paint a [skin](#skins), or use a
  [game part](#game-parts) by reference.
- A toggle's state in saves. A kept light comes back with its switch as the item starts.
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
| `TubeKit for Unity is missing <file> in <folder>. Press Use RETUBED's Copy in the checklist.` | The project's own copy of the package lacks a template the mod needs. Press **Use RETUBED's Copy**. |
| `TubeKit for Unity is missing <file> in <folder>. Install TubeKit again on RETUBED's Mods page.` | RETUBED's copy lacks it. Install TubeKit again. |
| `TubeKit for Unity's own folder was not found. Close Unity and open the project again.` | Do that. |
| `TubeKit for Unity in this project is <version>. TubeKit in RETUBED is <version>.` | Press **Use RETUBED's Copy**. |
| `TubeKit for Unity in this project is missing <files>.` | Press **Use RETUBED's Copy**, or install TubeKit again when the copy is RETUBED's. |
| `Two copies of TubeKit for Unity are in this project, in <folder> and <folder>. Delete the one in <folder>.` | Delete that folder. Unity's Console also says `Assembly with name 'TubeKit.Unity.Editor' already exists`. |
| `The scene copy of <prefab> has changes its prefab does not have. Only the prefab goes into the mod.` | Press **Apply to Prefab** to keep the changes, or **Revert** to drop them. |
| `The game from <RETUBED> is running (process N). Close it, then ... again.` | Close the game. |
| `Another copy of this mod is installed (...). BepInEx would load both.` | On the Mods page, select the other copy and press **Uninstall** beside it. See the two install folders under [The TubeKit window](#the-tubekit-window). |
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
| `Choose one of the template's grab points in Grip.` | Choose one in **Grip** of TubeKit Hand Shapes. |
| `The item is not made from a template. Leave Grip empty and put this on a TubeKit Grab Point.` | On a prop or an attachment, use **Shape Hands** in the grab point's inspector. |
| `Open the prefab, or put it in a scene, to shape the hands.` | Open the prefab, then select the GameObject with TubeKit Hand Shapes. |
| `The hand shapes on ... are both for the grab point ...` | A grab point has one TubeKit Hand Shapes. Remove the other. |
| `A gun keeps the template's grab points, so the TubeKit Grab Point ... is left out. ...` | Press **Replace With Hand Shapes**, or on a gun **Replace With Fore Grip Point**. TubeKit Grab Point is for props and attachments. |
| `The grab point ... has no state ..., so the game skips ...` | The state is not one of the grab point's. The message lists its states. |
| `Index closed without touching the item.` after **Wrap** | The finger did not reach the item's meshes. Move the wrist closer, or shape the finger by hand. |
| A box named **Packages with Errors** when a project opens | Unity 6000.3 shows it on some PCs, also for projects without TubeKit's package. **Dismiss** closes it. |

The game's own log is `<RETUBED>\recompdata\mods\BepInEx\LogOutput.log`. The generated plugin writes one line there
with its count of items in the VendO in sandbox levels, and one line per item the package left out.
