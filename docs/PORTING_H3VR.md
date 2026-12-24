# Porting a mod from H3VR

This page is for authors of mods for the first game, H3VR, who want their work in H3VR2 through RETUBED.

TubeKit runs on **BepInEx 5**, the same loader the first game's mod scene uses. Your plugin model, `[BepInPlugin]`,
`[BepInDependency]`, config files, the logger, HarmonyX, and Thunderstore-style zips all carry over. What changes is the
game under them.

## The short answer

- A first-game mod never runs in H3VR2 as it is. Its code and its asset bundles are made for the first game.
- Its **content** can be carried over: meshes, textures, materials, colliders, mass, names, VendO entries, and
  pictures. TubeKit's converter, `tubekit_py`, reads your mod's bundles as data and writes an **item package**. A short
  TubeKit plugin lists and builds the items.
- Props and simple rail attachments convert. Rounds, magazines, and guns convert too, each made from a game
  item of the same kind, its template: it looks like your mod and works like the template. A laser, a sight, a scope,
  or a mount is added by hand with TubeKit's part for it: the converter says which. Code, maps, and Take and Hold
  content do not convert.
- You convert **your own mod**, once, on your own PC, and ship the result as a TubeKit mod.

## In the Unity editor

TubeKit for Unity does the steps below from Unity 6000.3.3f1. **TubeKit > Import > H3VR Mod...** runs the converter on
your mod and opens each item as a prefab, with grab points and rail clicks copied from game items you name. You check
what the converter cannot know, and build, test, and zip the mod from the TubeKit window, with no code. See
[Importing an H3VR mod](UNITY.md#importing-an-h3vr-mod) and [FROM_MEATKIT.md](FROM_MEATKIT.md). The rest of this page
does the same from the command line.

## What stays and what changes

| Stays the same | Changes |
| --- | --- |
| BepInEx 5 plugins, `[BepInPlugin]`, `[BepInDependency]` | Unity 6000.3.3f1 instead of 5.6 |
| `Config.Bind` and `.cfg` files in `BepInEx\config` | .NET Standard 2.1 instead of .NET 3.5 |
| `Logger`, the console window, `LogOutput.log` | URP instead of the built-in render pipeline, and only Vulkan |
| HarmonyX patches | A different game codebase. The first game's `FistVR` classes do not exist |
| Thunderstore-style zips with `manifest.json` | RETUBED's Mods page installs them. No Thunderstore client, no r2modman |
| | No Stratum, Deli, OtherLoader, Sodalite, or MonoMod patchers. TubeKit's modules do their jobs |

## Why a first-game mod does not run as it is

- **Code.** A first-game plugin patches the first game's classes. H3VR2 is a different codebase. RETUBED's Mods page
  marks such a DLL "made for H3VR", and BepInEx cannot load what it refers to.
- **Asset bundles.** They were built with Unity 5.6. Their components point at first-game classes, which are missing
  here, so an object loses everything that made it an item. Their shaders were made for the old render pipeline and
  carry no Vulkan programs, so they do not draw.
- **Item registration.** Loaders such as OtherLoader write into the first game's item tables. H3VR2 keeps its items in
  another way.

The dependable route is to read the bundles as data and rebuild the content with H3VR2's own parts. TubeKit's
converter does this.

## What ports, and when

| | What | In TubeKit |
| --- | --- | --- |
| **Converts now** | Meshes, textures, materials (on the game's standard shader), colliders with surfaces, mass, names, VendO entries and pictures, static props, rail attachments without behavior (mounts, covers, dummy parts), rail lights that switch with B or Y, foregrips, suppressors as attachments | 0.1: item kinds `prop` and `attachment` |
| **On a template** | Rounds, magazines, calibers and magazine families of your own, and guns with a self-loading action (handguns with a slide, closed-bolt and open-bolt rifles and submachine guns). Pump guns, bolt actions, break actions, derringers, rolling blocks, and revolvers too, with their moving parts bound by hand. See [Rounds, magazines, and guns](#rounds-magazines-and-guns) | 0.2: item kinds `round`, `magazine`, and `firearm_from_template` |
| **By hand** | Lasers, reflex and holographic sights, scopes, and mounts for other attachments: the converter names the TubeKit part to add, and you add it in Unity or in the recipe | 1.0.0: the `laser`, `reflex`, `scope`, and `mount` parts |
| **Later** | Grenades and melee weapons, each on a game item of the same kind | Planned |
| **Does not port** | Lever actions, falling blocks, air guns, and other actions the game has no gun of that TubeKit builds on, code mods and Harmony patches, behavior from script libraries and a mod's own scripts, first-game-only actions (launchers, flamethrowers, novelty guns), maps, Take and Hold characters, sosig loadouts tied to Take and Hold, texture replacers, music packs for first-game modes | No |

Code that does not port can be written again for H3VR2. See [Porting code](#porting-code).

## Where conversion happens

- **On your PC, once.** You run the converter on your own mod and ship the converted files in your TubeKit mod. Players
  need no first-game install, start-up is fast, and you fix every problem once. This is the way for mods.
- **On the player's PC, at first start.** Only for content you may not share, such as the first game's own levels and
  items. The mod ships a conversion script, and TubeKit runs it in the background on the player's own copy of the first
  game. See [port-from-h3vr.md](recipes/port-from-h3vr.md).

## Rights

- Convert only mods you made, or mods whose authors gave you permission.
- Do not upload a converted mod of someone else without their permission. Most mods state no license, and no license
  means no permission to share.
- Never ship the first game's own files, or anything converted from them. Convert those on the player's PC.
- Real-world brands and content from other games in a mod are its author's business.

## If you knew H3VR

| In the first game | In TubeKit |
| --- | --- |
| A BepInEx 5 plugin | A BepInEx 5 plugin with `[BepInDependency(TubeKitInfo.Guid, "1.0.0")]` and `TubeMod.Register(this)` |
| Registering items and spawner entries from bundles (OtherLoader) | The Vendo module: `mod.Vendo.AddPackage`, `mod.Vendo.Add`, folders, and pictures |
| An item spawner category or subcategory | A VendO folder: `VendoFolderRef.Game`, `OfGameItem`, or a folder of your own |
| An item's prefab with its physical-object components | An `ItemSpec`, or an item in an item package, built with the game's own components |
| An attachment and its mount sensor | `AttachmentSpec` with mounts by ID, and a mount trigger |
| A wrist-menu panel or a mod settings panel (Sodalite) | A Settings page in the game's ConfiguR app: `mod.Settings.AddPage` |
| Staged asset loading (Stratum, Deli) | `mod.Bundles.Load` for bundles built for H3VR2, and `mod.Tasks` for slow first-start work |
| A custom sandbox map (Atlas) | The Levels module, for levels built in code. Converted first-game maps are not supported |
| A MeatKit build of bundles and a plugin | TubeKit for Unity's TubeKit window, or TubeKit's project template with `tubekit.py build` and `tubekit.py package`. See [FROM_MEATKIT.md](FROM_MEATKIT.md) |
| A Thunderstore package | The same zip layout, installed on RETUBED's Mods page |
| Config entries in the first game's mod panel | The same `Config.Bind` entries. The Mods page edits them, and a Settings page shows them in the game |

## Porting an item pack, step by step

What you need: RETUBED with TubeKit installed, and your mod's files: the bundles from your Thunderstore package, or the
ones your build wrote. Set these first.

```powershell
$R = 'C:\RETUBED'
$py = "$R\app\python\python.exe"
$TK = "$R\recompdata\mods\BepInEx\plugins\H3VR2-TubeKit"
$env:PYTHONPATH = "$TK\python"
```

### 1. Inspect

```powershell
& $py -m tubekit_py inspect C:\Mods\H3VR\MyAttachments
```

It finds the mod's bundles whatever its layout (a MeatKit build, a Stratum project, a Deli file, or loose bundles) and
lists each item: its prefab, the first-game components on it, the scripts of libraries and of the mod itself, its
shaders and sounds, and whether it converts now. It reads files as data and never runs anything from them. Add
`--prefab <name>` to see one prefab's fields, or `--json` for a tool.

### 2. Write a conversion recipe

A conversion recipe is a small JSON file beside your new project. It names the sources, marks whether each is your
own, and says what to convert. The names below are made up.

```json
{
  "format": "tubekit.recipe",
  "version": 1,
  "name": "My attachments",
  "producerVersion": "1.0.0",
  "contentModule": "yourname.myattachments",
  "sources": [
    { "id": "mine", "mod": "../H3VR/MyAttachments", "own": true }
  ],
  "defaults": {
    "surface": "MildSteel_10mm",
    "grab": { "copyFrom": "Laser_Nstar", "copyPoint": null },
    "railSoundsFrom": "Laser_Nstar",
    "vendo": { "description": "Ported from H3VR." }
  },
  "items": [
    { "source": "mine", "prefab": "MyRailCover", "id": "RailCover", "name": "Rail Cover", "kind": "attachment" }
  ],
  "all": [ { "source": "mine" } ]
}
```

- **Sources.** `mod` is a first-game mod's folder, zip, or `.deli` file. `files` lists Unity files opened together,
  such as a data bundle and its `late_` bundle. `h3vr` names files of the first game's own install, for conversion on
  the player's PC. Paths are relative to the recipe's folder.
- **`own`** is required on every source. `true` says you made it, or have permission to share it. The first game's
  own files are never yours. A folder converted from a source that is not your own may not be shipped: the packager
  refuses it.
- **Items.** Each item comes from one source, chosen by `prefab`, `asset` (its path in the bundle), or `itemId` (its
  first-game item ID). Each may set `id`, `name`, `kind` (`prop`, `attachment`, `round`, `magazine`, `firearm`, or
  `auto`), `mass`, `drag`, `angularDrag`, `surface`, `contentId`, `grab`, `attachment`, `vendo`, and `sounds`. A round,
  a magazine, or a gun may also set `template`, `parts`, `points`, and `mainGrip` (see
  [Rounds, magazines, and guns](#rounds-magazines-and-guns)). `all` converts every item of a source that converts, with
  the defaults.
- **`choices`** names a JSON file beside the recipe, such as `"choices": "myguns.choices.json"`. The converter keeps
  there every choice it made for rounds, magazines, and guns.
- **`contentModule`** is your mod's content module. With it, items the first game listed beside an item, such as a
  gun's magazines and rounds, become that item's related items in the VendO.

### 3. Convert

Make a new TubeKit mod from the [project template](weenies/code-first-mod.md), then convert into its `items` folder.

```powershell
cd C:\Mods\MyAttachments
& $py -m tubekit_py convert recipe.json --out items
& $py -m tubekit_py verify items
```

The result is an item package: `items.json`, `meshes.bin`, textures, sounds, pictures, and `tubekit.origin.json`,
which records the sources and whether the result may be shipped. Its format is in [ITEM_PACKAGE.md](ITEM_PACKAGE.md).
Anything the converter could not map is listed for you to finish by hand. In `tubekit.json`, set `"items": "items"`
so the build and the packager ship it.

- **Your own scripts.** A component from your mod's DLL or from a script library does not convert. For each one,
  `HANDWORK.md` names the class, the nodes it is on, the kind of first-game object it extended (a physical object, an
  interactive part such as a button, or a plain component), and what its fields pointed at: sounds, sound sources,
  prefabs it spawns, nodes, and colliders. `report.json` lists every field under `scriptsNotConverted`. The item
  itself converts with its look, colliders, and mass.
- **Names and listing.** An item is converted as the item its spawner entry lists, with the name the spawner showed.
  OtherLoader's entries that name their items by reference are read as OtherLoader reads them, and the items an entry
  lists beside its own become related items in the VendO.
- **Pictures on sprites.** A sprite, such as a manual's page or a sign, is drawn as a flat picture on both sides.
### 4. The plugin

The template's plugin needs two lines for the items. The whole file is in [item-package.md](recipes/item-package.md).

```csharp
// compile: page
var pack = mod.Items.LoadPackage("items");
mod.Vendo.AddPackage(pack);
```

### 5. Build, test, and ship

```powershell
& $py "$TK\tools\tubekit.py" build --install
& $py "$TK\tools\tubekit.py" test --suite main
& $py "$TK\tools\tubekit.py" package
```

Spawn each item in a sandbox level. Check its look, its weight in the hand, and that an attachment snaps to a rail,
slides, and comes off. Then try it in a headset.

## Rounds, magazines, and guns

The converter turns your rounds, magazines, and guns into the kinds of [item package format 2](ITEM_PACKAGE.md#items-made-from-a-template).
Each is made from a game item, its template: the package gives the look and a few numbers, and the template gives the
action, the fire control, recoil, the sounds, and the effects.

### What it reads

| Your item | What the converter reads |
| --- | --- |
| A round (`FVRFireArmRound`) | Its caliber (`RoundType`), the live and the spent renderer, the number of projectiles, the spread, and the projectile's mass, size, and base muzzle velocity |
| A magazine (`FVRFireArmMagazine`) | Its family (`MagazineType`), its caliber, its capacity, its follower, and its display rounds |
| A gun (`Handgun`, `ClosedBoltWeapon`, `OpenBoltReceiver`) | Its class, its size and fire modes, its caliber and family, the parts its own fields name, its chamber, muzzle, hold point, fore grip, stock point, and rails, and the slide's or bolt's forward and rear stops |
| A gun that does not load itself (`TubeFedShotgun`, `BoltActionRifle`, `BreakActionWeapon`, `Derringer`, `RollingBlock`, `Revolver`, `SingleActionRevolver`) | Its class, its size, its caliber, its chamber, muzzle, hold point, fore grip, stock point, and rails. Not its moving parts |

A pump gun (`TubeFedShotgun`), a bolt action (`BoltActionRifle`), a break action (`BreakActionWeapon`, `Derringer`), a
rolling block (`RollingBlock`), and a revolver (`Revolver`, `SingleActionRevolver`) convert on a game gun of the same
action, chosen by its caliber and size. Their look, chamber, muzzle, hold point, stock point, rails, and caliber come
across. Their moving parts do not: the gun's notes say which to bind, such as the bolt and its handle, and you bind them
in the recipe's `parts` or with TubeKit Part in Unity. A template that takes no magazine gets no well point. Any other
gun class, such as a lever action or a falling block, is listed as not converted, with the reason: the game has no gun
of that action that TubeKit builds on.

### What it chooses

The converter's tables hold only IDs and plain numbers. They are in `tubekit_py\tables.py`.

- **Calibers.** A caliber of the first game becomes the game's caliber of the same cartridge. A caliber your mod added
  becomes a caliber of your own (`definitions`), made from the game's caliber nearest in size: the bullet's diameter,
  the case's length, and the case head's diameter, measured on your rounds. A round's template is a round of its
  caliber, or the game's round nearest in size.
- **Magazine families.** A family with magazines in your mod becomes a fit of your own, so its rounds sit where your
  model holds them (a game fit keeps the template's top round). It is made from the game's fit of that family, or from
  the fit of its gun's template for a family your mod added. Choose the game's fit in the choices file to share it. A
  family with no magazine in your mod becomes the game's fit. A magazine's template is a game magazine of that fit
  with the nearest capacity, or, with sheets, one that stacks its rounds in as many columns as yours.
- **Your game's listing.** Give the converter your content listing (`tubekit.py content`) with
  `--content <its folder>`, and it chooses from the guns, magazines, and rounds your game has, so a game update needs
  no new table. A gun the tables do not know is used when you name it.
- **Guns.** The template is the game's gun of the same kind (handgun, rifle, submachine gun, open bolt, pump, bolt
  action, break action, rolling block, or revolver) that has a drawn part for each of your gun's parts (a hammer, a safety, a selector), then the one that best
  matches the caliber, the fit, the fire modes, and the size. A gun of a caliber or a fit other than
  its template's lists its own in `firearm.calibers` and `firearm.fits`.

Each choice and its reason are in `HANDWORK.md` and `report.json`. To change one, set it on the recipe's item
(`template`, `parts`, `points`, `mainGrip`), or edit the choices file. A choice you write there is kept by every later
run. Delete an entry to let the converter choose again. `--choices <file>` uses a choices file anywhere in place of
the recipe's. Without either, the run writes its choices to `choices.json` in the output.

### What it writes

- **A gun's parts.** The slide or bolt, the trigger, the hammer, the safety or selector, the slide stop, the magazine
  release, and the charging handle, as the gun's own fields name them, are each bound to the template's part of that
  role (`firearm.parts`). A part the template has no counterpart for stays on the frame, and the report names it.
  Every bound part but the slide, bolt, and barrel gets `"pivot": true`, so it turns about its own origin, the place
  your model turns it about. Set `"pivot": false` on a binding in `parts` to use the template's pivot instead.
- **A part's own motion.** A bound part moves as the template's part does, which is rarely how the first game moved
  yours. So the trigger, the hammer, the safety, the selector, the slide stop, and the magazine release each get the
  first game's own motion (`firearm.parts[].motion`, format 8) when your gun's fields give one: the axis, whether it
  turns or slides, and its value at each end, such as your safety's `SafetyOff` and `SafetyOn` or your trigger's
  `TriggerUnheld` and `TriggerHeld`. The first game sets a part's turn or place to each value, and the game moves it
  by the same amounts from the pose you modeled it in. `HANDWORK.md` says for each part the motion it takes, or why it
  moves as the template's: the first game gives it none, the gun's class does not say how, or it moves the part along
  an axis that is none of the part's own.
- **A gun's points.** `muzzle` at your muzzle, `action` at the case head of a round in your chamber (the first game
  centers a chambered round on the chamber, so half a round's length behind it), `well` where your gun seats its
  magazine, `mainGrip` where your gun is held,
  `foreGrip` for a long gun's fore grip (a handgun's support hand holds at the main grip), `stock`, and a rail point
  for each of your rails that the template has a rail for at the same place: from the template's sheet when you give
  one, else from the tables. `firearm.slideTravel` is the distance
  between your slide's or bolt's stops.
- **The well's path.** The first game drops an ejected magazine at the gun's magazine eject point, turned as when it is
  seated, and glides an inserted one back to the mount. The line from the eject point to the mount is the way a
  magazine goes in. The converter writes a `wellEntry` point (format 4) on that line, so a magazine slides into the
  model's own grip at its own angle. The game catches a magazine at the path's start, so the path is as long as how
  far your gun reaches below the seat around the magazine (its colliders and meshes there) plus how far your
  magazine's top is above its root: the magazine's top meets the well's mouth when the game takes over, as on the
  game's own guns. It is never shorter than the first game's eject distance. Without a magazine of your own, the
  template magazine's sheet measures one. Without either, or when the line runs more than 15 degrees off the seated
  magazine's up, the first game's distance is kept. The hand-work file gives the path's length and why, its angle,
  and how far two other measures of the first game are from it: the seated magazine's up axis and the up axis of the
  trigger that catches a magazine. An eject point on the mount gives no direction: the template's path is kept, and
  the file says so.
- **A rail the template does not have.** Each of your mounts with no template rail at its place (not a muzzle,
  stock, or bayonet mount) becomes a rail of the gun's own (`firearm.rails`, format 4): a Picatinny rail on a node at
  the middle of the mount's front and rear points, along them, on the mount's own node so a rail on the slide moves
  with it, and out of the gun on its side (up on top, down underneath). Its length is the distance between the points.
  A mount whose points meet is one place long, as the first game holds an attachment there. The hand-work file names
  each, and says when your mount was of another type than Picatinny.
- **The main grip.** The first game keeps where the hand's controller sits, and the game keeps where the hand sits.
  The converter moves your hold point by a fixed step, measured on guns both games have. On a handgun, when that puts
  the hand more than 20 mm ahead of the magazine, the hand goes on the magazine's line instead, 70 mm under the
  chambered round. A handgun's grip turns as its template's does (from the template's sheet, else 22 degrees down from
  the bore), so it points in the hand as the template does: the game's handguns hold within 4 degrees of each other,
  the first game's hold points much less alike. A long gun keeps the turn of the step. The hand-work file says which.
  Set `"mainGrip": "copied"` to use your hold point as it is.
- **A magazine.** Its look without the display rounds, with its root on your gun's `well` point as in the first game,
  its capacity, and its follower. The game draws every round it holds (`visibleRounds` is the capacity), so rounds
  show through witness holes. The template's body, follower, and spring are hidden (`hideTemplate` `all`). The stack
  comes from your display rounds (`stack`): the top round at the topmost one's height, centered between the columns,
  where the game feeds from, the spacing from all of them, and a curve only when four rounds or more bow clearly to one
  side. A follower that is a loose part of your magazine's mesh, inside the body
  just under the top round, is drawn as a node of its own, `Follower`, which rides under the rounds.
- **Witness holes.** With the magazine template's sheet, the converter looks for small round holes through the walls
  of your magazine's body. It takes the bottom one for the full magazine and counts up from it by the gaps between
  them. The game draws the first rounds of a stack of two columns that feeds from the middle further apart than the
  rest, so the holes of a first-game model read about two rounds high. The converter then sets the stack's spacing to
  the holes' pitch and draws the rounds just under the top one closer (`stack.topSteps`, format 4), so the lowest round
  of each fill shows in its own hole and in none below it. The top round stays where the gun feeds from. The hand-work
  file says how many fills read right, and when those top rounds overlap under the feed lips to do it. A model whose
  holes are only drawn in its texture is not read.
- **A gun's sounds.** Each sound of your gun's audio set that the template has a counterpart for becomes a sound
  replacement kept to your gun, and to its magazines for the magazine's sounds: the shot, the suppressed shot, the
  slide or bolt going back, forward, and locking back, the hammer falling, the trigger resetting, the safety, the fire
  selector, the charging handle, the magazine seating and coming out, and a round going into or out of the magazine.
  Every clip of a sound comes over, with its volume and pitch ranges. The clips are written to `sounds` and the
  replacements to `sounds.json` beside `items.json`, which TubeKit reads by itself ([SOUNDS.md](SOUNDS.md)). Your shot
  replaces the template's whole shot, the game's echo of the room with it, and takes the place of `shotSoundFrom`.
  `HANDWORK.md` says which sound went where, which had no counterpart, and which of the template's still play. It
  needs the template's sheet. Set `"sounds": false` on the recipe item to keep the template's sounds.
- **A round.** The live and the spent nodes, moved so the case head is at the origin. The projectile's mass, diameter,
  length, and base muzzle velocity, and the number of projectiles. A round keeps its template's mass.

### Template sheets

The converter lines a gun and its magazines up by your model's own points. The [template sheets](TEMPLATE_SHEET.md)
of the templates it chose tell it more. Make them in your own game and give their folder to the conversion:

```powershell
& $py "$TK\tools\tubekit.py" templates --ids G17Gen3,GPistol_9mm_17rd_Magazine --out sheets
& $py -m tubekit_py convert recipe.json --out items --sheets sheets
```

- **A gun.** The template is chosen by the parts its sheet shows drawn, and the report says how far your grip, chamber,
  muzzle, and magazine well are from the template's.
- **A magazine.** A template that stacks its rounds as your magazine does is preferred. A round's sheet gives the
  length of the rounds your model shows and of a chambered round. In two columns the spacing puts the columns as far
  apart as your display rounds are, at the template's angle. A straight stack runs along your magazine body's rake:
  the top round is turned so the template's stack, which turns with it, follows the body.
- **A round.** The report compares its length and width with the template's.
- **Sounds.** A gun's and a magazine's sheet names the game's sounds each part plays, so your gun's own sounds can
  replace them. A sheet made before TubeKit 1.2.0 names none: make it again.

A run without them names the sheets that would help, in `HANDWORK.md`. A sheet describes your own game: keep it out of
your mod and your repository.

### What to check in the game

The report lists the checks for each item. The ones every gun needs:

- The hand holds it at its grip, and it points where the hand points.
- A magazine goes in along your model's well, seats, and feeds, and the rounds it shows sit inside it.
- Each bound part moves, the slide travels as far as it should, and the gun fires, ejects, and holds open.

What does not carry over: recoil tuning (recoil follows the template), sounds the template has no counterpart for,
fire modes the template does not have, behavior from script libraries, and bespoke mounts.

## Porting code

Code does not convert. It is written again against H3VR2 and TubeKit.

1. **Use TubeKit where it has the job.** Settings, VendO items and folders, levels, items built at run time, bundles,
   and background work are in the [recipes](recipes/README.md).
2. **Find the game's side yourself.** H3VR2's classes are not the first game's. Look them up in your own game files
   with [gameapi](GAMEAPI.md). TubeKit's docs never list them.
3. **Patch defensively.** A Harmony patch on H3VR2 goes through `mod.TryPatch`, alone in its own file, as
   [game-patch.md](recipes/game-patch.md) shows. A game update then turns one feature off with a reason.
4. **Rebuild your own bundles.** Shaders and prefabs you made yourself are built again in Unity 6000.3.3f1 for URP with
   Vulkan. See [shader-bundle.md](recipes/shader-bundle.md).

Script libraries from the first game do not come along. Their behavior is written again where it is needed, within
each library's license.

## Honest limits

- Props and attachments look like the original, apart from shader differences. Physics feel is close.
- Ported guns handle like the H3VR2 gun they are built on, not like the original's tuning. They play their own sounds
  where the template has a counterpart, and the template's for the rest.
- More than half of the first game's item mods rely on a script library. That behavior is lost unless it is written
  again.
- A ported mod is tied to the game build like any other mod. A game update can change the items it copies grab points
  from, the mounts it names, or the surfaces it uses. TubeKit then turns the affected part off with a reason.
- Item packages are data, so they move with TubeKit to another host with no change.
