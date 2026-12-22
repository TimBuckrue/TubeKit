# Changes

What each version of TubeKit added, changed, and fixed. The newest comes first. Each version names its game build and the oldest RETUBED
it runs on.

## 1.1.1 (not released yet)

## 1.1.1 (2026-12-22)

Made for game build v200599 (Update 2 - Patch 3) and RETUBED 0.2.20, as 1.1.0 is.

New:

- TubeKit for Unity: the TubeKit window's checklist warns when the project is open in a Unity version other than
  6000.3.3f1: `This is Unity .... TubeKit is made for Unity 6000.3.3f1.` Unity Hub offers 6000.3.31f1 first, whose
  name looks almost the same, and a newer editor converts the project when it opens it.

Changed:

- The front page, **What you need**, and **Install Unity** say that 6000.3.3f1 is the right number and that
  6000.3.31f1 is another version. **Unity says something is wrong** lists the new line.

## 1.1.0 (2026-12-22)

Made for game build v200599 (Update 2 - Patch 3) and RETUBED 0.2.20, as 1.0.0 is.

New:

- Glove skins: a glove of a mod's own look, made from a game glove as its template. The game's hand mesh is drawn with
  the mod's base map, and its normal map, packed map, tint, and normal strength when it gives them. One texture paints
  both hands, and replaces a colorway glove's own colors. Item package format 7, kind `gloves`
  (`docs\ITEM_PACKAGE.md`, "Gloves"). A TubeKit that reads format 6 skips a glove and reads the rest.
- A mod glove is worn from the wrist menu's glove slots as the game's gloves are, in either hand or two different ones,
  and the Hub's mirror and the wrist menu show it. The VendO lists it in the game's Gloves folder.
- A worn mod glove is put on again after every level change and after a restart, from a file of TubeKit's own per
  profile. The game's Cosmetics save never names it, and a glove whose mod is gone leaves the hand bare.
- TubeKit for Unity: **TubeKit Gloves**, **GameObject > TubeKit > Gloves**, a preview of the skin on the hand sheet's
  glove, **Write UV Layout**, and Test in Game wears the glove and pictures both hands. A glove needs TubeKit Version
  1.1.0.
- `ItemFeatures.Gloves`, `ItemKind.Gloves`, and `PackageItem.Gloves`. The content listing marks the game's gloves.
- **New Unity Project.cmd** in TubeKit's folder makes a Unity project for a mod. Double-click it, type the folder and
  the mod's name, and it runs `unity-new`. The guide's first project no longer needs a typed command.

Changed:

- New mods start at TubeKit 1.0.0, the first release: the template, TubeKit for Unity's TubeKit Version, and every
  example. No message or page names an older version.
- TubeKit for Unity names 1.0.0 in every warning that a feature needs a newer TubeKit Version, with **Set TubeKit
  Version to 1.0.0**. A profile from TubeKit 1.0.0 whose TubeKit Version is still older gets that warning for a
  feature it uses: press the button.
- `tubekit.py new --sounds` asks for TubeKit 1.0.0, as every new project does, not for the TubeKit that made it.

## 1.0.0 (2026-12-22)

New:

- Custom Facility campaigns: `mod.Campaigns`. A campaign is a row on the Hub's Facility panel after the game's own,
  with a banner, a minimum player level, a difficulty, loadouts with a price in Money like the game's own loadouts, and
  1 to 99 stages.
- A stage plays a Facility level, or a random pick of a few. It has a label, an extract rule (`container`,
  `everything`, or `none`), the stage its next exit leads to, and on five levels a key card door to a later stage with
  its card.
- A stage's seed is fixed or random. A fixed stage plays the same floor every run on one game build. A campaign seed
  bakes into the stages' own seeds, so moving a stage later changes no floor.
- Campaigns are written in `campaigns.json` beside the item package (format 1, `docs\CAMPAIGNS.md`) or in code.
  `python tubekit.py campaigns <file>` checks a file offline, and `campaigns bake` bakes a campaign seed.
- Custom campaigns are in free play too. Each stage is a level choice, free, by free play's rules. A fixed stage's seed
  is shown and locked, and a random stage takes the player's own.
- A custom run gives experience and counts in work orders. It sets no unlock and counts in no statistics or run
  history. It is never saved to resume.
- The game's own files never name a custom campaign. TubeKit keeps the player's picks and each campaign's record in its
  own file per profile.
- When a game update breaks a method campaigns need, they turn off with one warning and the rest of TubeKit works.
- The game's sounds replaced by a mod's own sound files: `mod.Sounds`, and `sounds.json` (format 1,
  `docs\SOUNDS.md`), which TubeKit reads by itself beside the mod's DLL or in its `items` folder. No code is needed.
- A replacement is everywhere, or only on some items (a gun of the mod's own gets a shot of its own), in some levels,
  for impacts on some surfaces, or for one voice line. It replaces, plays along (`layer`), or mutes. Several files are
  picked at random, with a volume and a pitch fixed or random in a range, and it loops when the game's sound does.
- A replacement plays through the game's sound system: at the game's sound effects volume (voice lines at the dialog
  volume), where the game's sound is, with its distance, delay, and walls, and paused with the game.
- Two mods that replace the same sound: the one with more scope wins, then `priority`, then the one registered last,
  with one warning that names both. A replacement switched off, removed, or of a mod turned off gives the game's sound
  back.
- The sound names switch, `[Sounds] LogSoundNames` in TubeKit's config, writes each sound's name to the log the first
  time it plays, with its item. `TubeSounds` does the same in code. `tubekit.py content --sounds` lists every sound,
  and `tubekit.py sounds <file>` checks a sound file offline.
- Nothing of it runs until a mod registers a replacement or the switch is on.
- TubeKit for Unity: the profile's **Sound Replacements**, each with a search list of the game's sounds, clips picked at
  random, and **Items** with a search list of the mod's own items and the game's. The build writes `items\sounds.json`
  and reads it back with TubeKit's own reader. A mod of sound replacements alone needs no item. **Refresh** of the game
  content list starts the game with its sound on and lists its sounds too.
- `tubekit.py new <folder> --sounds` makes a code project ready for `sounds.json`.
- `tubekit.py content --tubekit <DLL>` runs that TubeKit even when the player's installed mods hold another, and
  `content --sounds` says so when the TubeKit that ran listed no sounds.
- `PackageItem.HandShapes` gives a mod the hand shapes of a package item as they were read, as `Round`, `Magazine`,
  and `Firearm` give the other parts.
- Mod updates from GitHub: `"github": "owner/repo"` in `tubekit.json`, or **GitHub** on a Unity profile. Packaging
  writes it into the zip's manifest, and RETUBED's Mods page offers players each newer release of the mod there.
- `"retubedVersion"` in `tubekit.json`, or **RETUBED Version** on a Unity profile: the oldest RETUBED the mod works
  with. Packaging writes it into the manifest, and the Mods page installs no update that needs a newer RETUBED.
- `tubekit.py release-check` asks GitHub once, as the Mods page does, whether players would be offered the mod's
  latest release, and says what to fix when not.
- A custom campaign stage's own loot: a stage's `loot` block, or `CampaignStage.Loot` in code. It starts from the game's
  table for the stage's level or from none, and changes the budgets, the weather's loot, entries by loot class
  (`presets`), the game's entries (`remove`, `weights`), and adds entries of its own: one item, a weighted list of game
  and mod items, or a game loot asset such as a gun pattern with its magazines, picking from the list. It is the VendOs'
  table and the rooms'.
- A custom campaign stage's own enemies: a stage's `enemies` block, or `CampaignStage.Enemies` in code. The rooms' and
  halls' encounters, the room chance, the hall density and counts, a multiplier on both, Sosig type swaps, no civilians,
  no Warehouses boss, the alert pool and first count, and no repopulation.
- The game's own tables and levels never change. TubeKit hands the level generator a stage's own table and groups
  while that stage generates, and goes by the stage, so one level twice in a campaign has each stage's own.
- A mistake in a block's field leaves that block out, and a mistake in one entry leaves that entry out. In the game,
  TubeKit warns about a name the game lacks, a rule that matches no entry of a level's table, an item that costs more
  than a roll's budget, an item outside its pattern's item levels, and a Warehouses stage without its boss's key card.
- `tubekit.py content` lists the Facility levels with their loot tables and enemies, the loot tables with their entries,
  the loot assets, item sources, enemy encounters, Sosig profiles, and profile pools. `tubekit.py campaigns <file>
  --content <listing>` checks a file's names against them.
- Props and attachments are sold in the Hub and the Facility, as rounds, magazines, and guns are: a `hub` part with
  their own price, an unlock level, and the Facility levels their chip is found in. The price needs at least one of
  Meat, Mustard, and Metal, and each one left out is 0.
- A bought prop or attachment stays with the player in the hands, the pockets and quick belt, the InVentO, the vault,
  and on a gun's rail, across a level change, a Facility run, and a restart, with `[Saves] ModItemsInVault` on. The
  game's own save files still never name it.
- The RecyclR pays a prop's or an attachment's share of its price by the game's rule, alone or on a gun.
- TubeKit for Unity: In The Hub And Facility works on a prop or an attachment, with its recycle line. The checks of the
  group have fixes: **Turn on the three prices**, **Turn on Listed**, and a price set back into its range. A price box
  left off says `0` on a prop or an attachment, and `template's` on a round, a magazine, or a gun. The check
  warns when the profile's TubeKit Version is older than this release, which an older TubeKit keeps sandbox only,
  with a button that sets it.
- Sandbox levels made in the Unity editor, with no code. A level is a scene with a **TubeKit Level**, a **TubeKit
  Player Start**, and a **TubeKit VendO Place**. **TubeKit > Create > Level** makes one of Unity's shapes, and the
  profile's **Levels** list ships it. Its checks with their fixes say what would break in the game: no start, no
  floor under it, a shader the game does not have, more point and spot lights than leave room for the game's own,
  baked lights and lightmaps, colliders with no surface, and a level too large. Its Default Surface has the search
  button of the game's surfaces. **Take Picture** makes its picture in
  the Hub's panel. **Test in Game** loads each level and checks the panel, the ground under the player, the VendO, a
  picture, and leaving. See UNITY.md, "Levels", and TubeKit 4 Weenies, "Make a level in Unity".
- The level file, `levels.json`, beside `items.json` in an item package: the levels' nodes, colliders with their
  surfaces, lights, start, VendO place, sky, ambient light, fog, and sound, drawn with the package's meshes and materials.
  `mod.Levels.AddPackage` adds its levels through `mod.Levels.Add`, so they load and unload as every level does. The
  Python validator `tubekit_py.levelpkg` reads it by the same rules, and the converter's package check runs it. See
  LEVEL_PACKAGE.md.
- Lasers on items, the game's own: `ItemNode.Laser`, and `laser` in an item package. The hand on the item's grip
  switches it with B or Y, the dot sits where the beam meets the world, and it does in pockets and storage what the
  game's lasers do. The color and the reach are the mod's.
- Reflex and holographic sights, the game's own: `ItemNode.ReflexSight`, and `reflex`. The reticle stays on the aim
  point, the game's sight settings menu sets its color, brightness, and zero, and a mod may give a reticle picture of
  its own.
- Magnified scopes, the game's own: `ItemNode.Scope`, and `scope`. The game's scope camera draws the picture, the eye
  relief works, and a zoom ring the hand twists sets the zoom between the mod's lowest and highest.
- Foregrips: a grab point of an attachment copied from a game foregrip's grip aims the gun as that foregrip does.
- Mount types of a mod's own: `mod.Items.AddMountType`, and `mountType` in a package's definitions. A mod's attachments
  of its type fit its mounts of it and nothing else. Mounts on items, such as risers and adapters: `ItemNode.Mount`, and
  `mount`.
- `BuiltItem.IsLaserOn`, `SetLaser`, `Zoom`, and `SetZoom`.
- Item package format 6 (`docs\ITEM_PACKAGE.md`). A package with a `mountType` definition sets `minReader` 6.
- Each part is a feature of its own, `ItemFeatures.Lasers`, `Sights`, `Scopes`, `Foregrips`, and `MountTypes`: when a
  game update breaks one, items are built without it, with one line in the log.
- TubeKit for Unity: TubeKit Laser, TubeKit Reflex Sight, TubeKit Scope, and TubeKit Mount, the profile's Mount Types,
  their checks, and the starters Rail Laser, Reflex Sight, and Scope. The Scope sits on a high mount, its line 75 mm
  over the rail, clear of a carbine's front sight.
- Guns on every kind of action the game has: a pump gun (`Model37`), a bolt action (`M24A1`, `M24A2`, `Mosin9130`), a
  break action (`ThrowbackSingleShotgun_12Gauge`, `CoachGun12g`, `ContenderG2`, the derringers), a rolling block
  (`RollingBlockRifle8x50`, `RollingBlockCreedmoor`, `RollingBlock1867Pistol`), and a revolver (`PythonRevolver`,
  `Model442Revolver`), each as a `firearm_from_template`. The game has no lever action. Its falling block and trapdoor
  rifle are refused with a reason.
- New part roles: `boltHandle`, `latch`, `ejector`, `breechBlock`, `cylinder`, and `crane`. A part bound to the barrels,
  the block, or the cylinder moves with it. The action point moves each kind's own action, so a bolt still feeds and a
  cylinder still lines up.
- `SelfTestArms` works these guns as a hand does: `ActionKind`, `LiveRounds`, `LoadRounds`, `OpenAction`,
  `CloseAction`, `Cycle`, `Unload`, and `Cock`, with `ActionReport`. `Fire` pulls the trigger of every kind, through
  the hooks `Testing.Arms.ManualTrigger`, `Testing.Arms.RevolverTrigger`, and `Testing.Arms.Handle`.
- `RoundFor` finds a round for a gun that takes no box magazine: a pump gun's tube, a break action, a revolver fed by
  speedloaders, and a bolt action fed by stripper clips.
- `Arms.DrawnRounds`: the rounds a magazine or a gun draws, each as its box in the round's own frame. TubeKit for
  Unity's **Test in Game** checks that a round's box is within 1.5 mm of its template round's in a magazine of the same
  gun, and the round's check warns when its model sits more than 2 mm off the template's live round, with **Move the
  model onto the template's round**.
- `SelfTestOptions.FrameRate`: a suite runs at a headset's pace, such as 90 frames a second, and its first check says
  whether the pace held.
- Template sheets say a gun's kind of action in `firearm.kind`, and read the roles and points of every kind.
- TubeKit for Unity: Template takes every kind, Part's Role has the new roles, the check warns about a falling block or
  a trapdoor rifle, about Slide Travel on a gun that does not load itself (**Turn Slide Travel off**), about Pivot on a
  part the action places (**Turn Pivot off**), and about a TubeKit Version older than this release, with a button that
  sets it. **Test in Game** loads, closes, fires, and works such a gun, and checks that the case leaves and the next
  round feeds. It works the gun at 90 frames a second at most, as a headset does, so a fast desktop does not miss the
  hammer's fall.
- The converter converts first-game pump guns, bolt actions, break actions, derringers, rolling blocks, and revolvers on
  a game gun of their action. Their moving parts are bound by hand.
- TubeKit 4 Weenies pages for them: [A pump shotgun](weenies/gun-pump.md), [A bolt-action rifle](weenies/gun-bolt-action.md),
  [A break-action shotgun](weenies/gun-break-action.md), [A rolling-block rifle](weenies/gun-rolling-block.md), and
  [A revolver](weenies/gun-revolver.md).
- TubeKit 4 Weenies: the pages Make a level in Unity, Make a Facility campaign (with a stage's loot and enemies, the
  game's names, and the checker), Test in Game from Unity, and the Reference group. Its reference pages of menus,
  components, the profile, `tubekit.json`, and the commands are written from the code by `tools\docs\gen_weenies_ref.py`.

Changed:

- Made for game build v200599 (Update 2 - Patch 3) and RETUBED 0.2.20. It runs on RETUBED 0.2.15 or newer.
- The starters of TubeKit for Unity select the new prefab, so the Inspector edits what the build reads.
- The Pistol and Rifle starters are whole guns to look at. The pistol's slide lies on its frame, with a trigger guard
  (`TriggerGuard` and `TriggerGuardFront`) and a grip where the G17's is, so the template's hand holds it. The rifle has
  a `BufferTube` between its receiver and its stock, and its receiver and handguard end at the M4A1's own rails.
- A scene copy of an item with changes its prefab does not have is a warning, with **Apply to Prefab** and **Revert**.
- The game content list's line has **Refresh**, and says when the list is from another game build.
- Messages name a step as its button does, such as `Build and Install`.
- A mod with hand shapes and no round, magazine, or gun gets its own warning when the profile's **TubeKit Version** is
  too old. It named rounds, magazines, and guns before.
- The template's muzzle mount is named so in a Rail point's list and in the Scene view, and a Rail point on it warns
  that a Muzzle point moves it with the muzzle.
- **TubeKit > Documentation** opens TubeKit 4 Weenies, which is in TubeKit's zip. **TubeKit > Unity Manual** opens the
  manual.
- The VendO line of an item and the mod's log line say the VendO is the sandbox levels'.
- TubeKit for Unity: every warning about the profile's TubeKit Version has a button that sets the version it needs.
- A `hub` part on a prop or an attachment is read. One with no price is left out with `hub.price: is required for a
  prop or an attachment, with at least one of meat, mustard, and metal.`
- A prop or an attachment with no price goes through the RecyclR for nothing, as the game's unpriced items do, and the
  Facility's item destroyer gate takes it as it takes the game's items.
- From format 6, `own:<id>` in an attachment's mounts or a gun's rails must be a `mountType` of the package. In an older
  package it fits nothing, as before.
- The converter names the TubeKit part to add for a first-game laser, sight, or mount it does not convert.
- `tubekit.py package` ships an `items` folder that holds a `campaigns.json` and no item package, and refuses the zip
  when a campaign in it would be left out. A folder with neither `items.json` nor `campaigns.json` is refused with what
  to do. It said `manifest.json is missing` before.
- TubeKit for Unity: **Test in Game** checks the profile's VendO buttons. In the Hub, a button with Sandbox Only off
  is on the VendO's main page and one with it on is not. In the Indoor Range, each button is there, and a press does
  what it says and shows the item spawner. The generated test has this part only for a mod with buttons.
- TubeKit 4 Weenies: [VendO buttons](weenies/code-vendo-buttons.md) makes a button in Unity, and
  [Code with a Unity mod](weenies/code-with-unity.md) adds the self-test that **Test in Game** runs with Own Source.

Fixed:

- A gun's VendO picture shows the gun again when nothing else holds its template. It was a plain gray card.
- An item package's `cylinder` and `capsule` are drawn in the game as the Unity editor draws them. TubeKit took Unity's
  older built-in shapes, `Cylinder.fbx` (2 across) and `Capsule.fbx` (2 across and 4 long), where the editor uses
  `New-Cylinder.fbx` and `New-Capsule.fbx`, so every cylinder was drawn twice as wide and every capsule twice as large
  about its middle: a mod round made of them showed through the magazine and the gun. TubeKit now takes the editor's
  shapes by name, `New-Sphere.fbx` for the sphere too, and says in the log which it took. A shape of another size is
  still replaced by a copy at the editor's size, with one more line. **Test in Game** checks a round as a magazine
  draws it and as an item of its own against its template round.
- TubeKit for Unity writes a node drawn with one of Unity's older built-in shapes (`Sphere.fbx`, `Capsule.fbx`,
  `Cylinder.fbx`, reachable only from code or an old project) as the mesh it is, not as a primitive, so it looks in the
  game as in the editor. Only the shapes **GameObject > 3D Object** makes are primitives. An imported package's
  primitives are made with the same shapes.
- `Arms.OpenAction`, `CloseAction`, and `Cycle` wait in game time, as the game moves an action by it, with a real-time
  backstop of four times as long. Their `seconds` is game time now, 10 by default. On a busy PC a break action's barrels
  could stop part way open, as several physics steps a frame swung them back before the game read them: they are held
  all the way down from the moment they unlatch, and a push that stops short is pressed and pushed again, twice at
  most. A rolling block whose block did not move is pressed once more. A gun that truly does not open still fails, with
  what the game read.
- `Arms.AttachToMuzzle` takes a muzzle mount that sits behind the muzzle, as the M4A1's sits 38 mm behind it under the
  flash hider, when the mount's triggers reach the muzzle where a hand holds the device. It refused the game's own M4A1
  and every gun on it, so Test in Game failed each muzzle device of a rifle on the M4A1.
- A level's ambient light at an intensity other than 1 lit the game as the editor did not: the game took the color to
  linear before the intensity, the editor's Flat ambient light after it. The game now does as the editor, and a level
  looks in the game as in the Scene view.
- `SelfTestRun.Picture` draws the head camera's background color, so a picture of a mod level shows the level's sky.
  It drew Unity's default camera blue in its place, which every level's picture showed whatever its sky. The levels
  suites now compare a drawn sky pixel with the sky the level asks for.
- TubeKit for Unity: the warnings that a mod's VendO buttons, levels, or sound replacements need a newer TubeKit
  Version have the **Set TubeKit Version** button too. They had none.
- TubeKit for Unity: the generated plugin names levels and sound replacements only for a mod that has them. Every
  mod built with it named the level package, so it failed to load on an older TubeKit than its **TubeKit Version**
  allowed. The generated test's parts for guns, hands, and levels are written only for a mod that has them.
- A self-test part's `finally` block runs when the part throws or the run ends early on a time limit, as it does in
  plain code. The generated gun test's 90 frames a second cap for guns worked by hand is put back in both cases. It
  stayed on for the rest of the run before.
- A mod item the RecyclR cannot read, such as one a mod built in its own code, is no longer left in its chute. It is
  counted with the items that are not recyclable and destroyed at the recycle.
- A mod attachment on a gun put in the RecyclR no longer stays behind in the chute.

## Before 1.0.0

1.0.0 is the first release, and what the development builds before it added is part of it:

- Core, Settings, Vendo, Levels, Items with item package format 1, Bundles, Tasks, Import, and Testing.
- The converter for first-game mods, the tools that build, package, and test a mod, and the mod template.
- Lights, toggles, and primitive meshes in item packages, settings test calls, and the content ID listing.
- The guide for language models, the quick start, recipes, the porting guide, and the generated reference.
- Rounds, magazines, and guns made from a game item, the template, in item package format 2, with calibers and
  magazine fits of the mod's own.
- Hand shapes on an item's grab points, in format 3, with `tubekit.py hands` and a hand tool in Unity.
- TubeKit for Unity: items made, checked, exported, built, and tested in the game from one window, and first-game mods
  imported as prefabs.
- The converter turns first-game rounds, magazines, and guns into template items.
- `tubekit.py templates` writes where a game item's parts and points are, for lining a model up.
- Test calls that fire a gun without hands (`run.Arms`) and show a hand (`run.Hands`).
- No save holds a mod's content ID.
- Buttons on the VendO's main page: `mod.Vendo.AddButton` with a name, a color, a picture, and what a press does.
- A button is Sandbox Only by default and shows in sandbox levels alone. With `SandboxOnly = false` it shows on every
  VendO.
- In Unity, the mod profile's VendO Buttons list makes buttons, each with a Sandbox Only box.
- Item packages are format 4. A package that uses one of the next three fields writes `"version": 4`.
- `magazine.stack.topSteps` draws the rounds just under the top one at the steps you give, so a model's witness holes
  read right. In Unity: Own Stack, Top Steps.
- `firearm.rails` gives a gun a rail of its own where its template has none. In Unity: a Rail point with Own Rail.
- `firearm.points.wellEntry` says where a magazine starts into the well. In Unity: the Well Entry point, and the Scene
  view draws the path.
- The converter fills all three from a first-game mod, and `HANDWORK.md` says what it set.
- Built items go into pockets, quick belt slots, and storage grids, like the game item their grab point copies.
- A vault entry with mod items keeps them, in files of TubeKit's own beside the game's saves. The game's own save files
  stay as the game writes them.
- A vault entry shows `Missing mods: ...` in red when a mod it needs is not installed.
- A save that names a missing mod loads everything else, and TubeKit keeps a backup of the save before it is written
  again.
- Test calls that do what a hand does: `Arms.Feed` with its `FeedReport`, `Arms.MuzzleDevicesFor`, and
  `Arms.AttachToMuzzle`.
- Test calls for the buttons: `run.PressVendoButton`, `run.VendoButtonShown`, and `run.VendoCurrentApp`.
- `tubekit.py unity-new` starts a project on Direct3D 11.
- Mod items in the hands, the pockets, the quick belt, and the InVentO stay there across a level change and a restart.
  They are kept in files of TubeKit's own beside the game's saves, and the game's own save files stay as the game
  writes them.
- The setting `[Saves] ModItemsInVault` turns this on with the vault's mod items.
- When a mod is missing, the player's other items load as saved, its rounds load as their base rounds, and the backup
  before the next save holds TubeKit's files too.
- A MODS tab on the wrist menu lists every mod's settings pages, five a screen, so settings change mid-run without a
  VendO. A page is there unless `SettingsPageOptions.OnWristMenu` is false.
- `SettingsRow.AllowedIn` locks a row in Facility runs, on the wrist and on the VendO.
- Buttons on the wrist menu: `mod.WristMenu.AddButton` with a name and what a press does. A button is Sandbox Only by
  default.
- The MODS tab sits beside other mods' wrist menu tabs and never moves the game's tabs or buttons.
- Test calls for the wrist menu: `OpenWristMenu`, `OpenWristSettings`, `SetWristSetting`, `PressWristButton`,
  `WristMenuPicture`, `PixelsIn`, `WristMenuReport`, and `SetPlaceForTest`.
- Item packages are format 5. An item's `hub` part sells a round, a magazine, or a gun in the Hub and the Facility: a
  price in Meat, Mustard, and Metal, the player level that unlocks it, and the Facility levels whose VendOs can carry it
  on a chip. In code: `VendoItemDefinition.Hub`. In Unity: TubeKit Item's Hub and Facility settings.
- A price of 0, 0, 0 is free, and unlock level 1 lists the item from the start.
- The RecyclR pays the game's share of the price, as for the game's own items. There is no recycle value to set.
- The chip is a roll of TubeKit's own on top of the game's loot: the game's chips and odds stay the same.
- The `hub` part works while `[Saves] ModItemsInVault` is on.
- An uploaded mod item is kept in TubeKit's own record, also while its mod is missing, and comes back with the mod.
