# Changes

What each version of TubeKit added, changed, and fixed. The newest comes first. Each version names its game build and the oldest RETUBED
it runs on.

## 1.5.0 (2027-01-01)

Made for game build v200609 (Update 3 - Meatmas) and RETUBED 0.3.0. TubeKit's pages sit on RETUBED's own wrist tab
with RETUBED 0.3.1 or newer.

New:

- Levels can have more than one VendO.

## 1.4.1 (2027-01-01)

Made for game build v200609 (Update 3 - Meatmas) and RETUBED 0.3.0.

Fixed:

- Fixed issue with materials on H3VR imported guns.

## 1.4.0 (2026-12-26)

Made for game build v200609 (Update 3 - Meatmas) and RETUBED 0.3.0. TubeKit's pages sit on RETUBED's own wrist tab
with RETUBED 0.3.1 or newer.

New:

- On RETUBED 0.3.1 and newer, which draw the wrist menu's **RETUBED** tab themselves, TubeKit puts every mod's
  settings pages and wrist buttons on RETUBED's tab and draws no tab of its own. On RETUBED 0.3.0 TubeKit draws its
  own tab as before. Mods need no change.
- `SettingsRow.ShownWhen`: a row shown only while it returns true. A hidden row takes no room on the wrist.
- Muzzle devices of your own, made on a game muzzle device. A flash hider, brake, suppressor, or rail adapter threads
  on where its template does, with your model, its muzzle where you put it, the suppression you set, and rails of its
  own. Item package format 10, kind `muzzleDevice`.
- Melee weapons made on a game melee item. A knife, axe, crowbar, or brass knuckles cuts, stabs, and throws as its
  template does, with its blades where you put them. Item package format 10, kind `melee`.
- TubeKit for Unity: TubeKit Muzzle Device and the Muzzle Device starter, which works as it comes. TubeKit Melee,
  TubeKit Blade, and the Knife starter.
- Templates of v200609: the SPAS-12's action lock, pump, and carrier release (Hands: Carrier Release and Action Lock,
  part roles Action Lock and Pump). A folding stock's Stock role is the part that folds.
- Gloves in the Hub can have a price of their own.
- More than one fore grip on a gun: a TubeKit Point of Role Fore Grip with Hold 2 to 9 adds an extra hold of the
  template's fore grip at its place, `firearm.points.foreGrip2` to `foreGrip9`. The support hand takes the nearest hold.
  An older TubeKit ignores the extra points with a warning.
- New guide pages: **A knife**, **A muzzle device of your own**, and **A SPAS-12**.

Changed:

- A settings page is on the wrist menu only by default (`SettingsPageOptions.OnConfiguR` false), so the VendO's
  ConfiguR stays short. Set it true for a page that belongs at a VendO too. A page still shows in ConfiguR when the
  wrist menu cannot show it, and when a VendO button opens it. Released mods follow the new default.
- The **Skins** page is on the wrist menu, beside the mods' pages, and no longer in ConfiguR.
- A mod that puts more than one page in ConfiguR gets one note in its log.
- The guide starts settings on the wrist menu: **Settings on the wrist menu** shows every row kind, a row that hides,
  a row locked in runs, and a button. **A page in ConfiguR too** is the exception.

## 1.3.0 (2026-12-25)

Made for game build v200609 (Update 3 - Meatmas) and RETUBED 0.3.0.

New:

- **Update Unity Project.cmd** in TubeKit's folder moves a Unity project with a copy of TubeKit for Unity of its own,
  put into `Assets` or `Packages` by hand or named from an old install, onto the one in TubeKit's folder, so it follows
  TubeKit's updates again. Double-click it or drop the project's folder onto it. It shows what it found and asks first,
  and old copies go to the Recycle Bin (`tubekit.py unity-update`).
- **Mod Items in Hub and Facility** is a switch on the **TubeKit** page of the wrist menu's **RETUBED** tab. It is the
  setting `ModItemsInVault` of `retubed.tubekit.cfg`, which still works, and it stays off until a player turns it on.
  It takes effect when the game starts again.
- `SettingsPageOptions.OnConfiguR`: false keeps a page on the wrist menu only, so the VendO's ConfiguR stays short.
  The page still shows in ConfiguR while the wrist menu cannot show it.

Changed:

- Made for game build v200609 and RETUBED 0.3.0. On an older game build TubeKit starts with one warning in the log, and
  a feature that does not fit that build turns itself off with its reason.
- The wrist menu's **MODS** tab is now **RETUBED**. It always shows, because TubeKit's own page is on it.
- The game's new Slime gloves (Slime Gloves and the blue, orange, and pink ones) cannot be a glove skin's template:
  their shader has no maps a skin can replace. The game content list says so, and TubeKit for Unity's glove picker
  leaves them out with that reason. Santa Gloves can.
- Saving a scene to the vault fails in game build v200609 for every player, in the game's own code. TubeKit leaves
  nothing half done when it does, and its other saves (the vault's objects and loadouts, the hands, pockets, and
  quick belt, the InVentO) work as before.

## 1.2.1 (2026-12-24)

Made for game build v200599 (Update 2 - Patch 3) and RETUBED 0.2.20, as 1.2.0 is.

Changed:

- A magazine's **Lean** goes from -45 to 45 degrees, up from 20, so a raked template such as the M1911A1's takes a
  straight stack. A line under **Lean** says where the stack runs against the top round, and **Square to the Top
  Round** sets it square. A lean past 20 needs TubeKit 1.2.1, and the export asks for it.

Fixed:

- The Unity editor no longer slows down while a TubeKit Spawn, or the TubeKit Level, is selected. The level's checks run
  a moment after changes stop, not on every draw, and the Scene view's drawings of spawns no longer search the scene,
  read the game content list's file, or rebuild where enemies walk.

## 1.2.0 (2026-12-23)

Made for game build v200599 (Update 2 - Patch 3) and RETUBED 0.2.20, as 1.1.1 is.

New:

- Skins on the game's own items: a mod changes how a game item looks, and every copy of it draws with the skin, the
  one from the VendO, the one found in the Facility, and the one a save brings back. A skin names the item's materials
  by the game's names and lays its own paint over the game's base map by its alpha, or replaces it, with a normal map,
  a packed map, a tint, and a normal strength. Item package format 8, a list `skins` beside `items`
  (`docs\ITEM_PACKAGE.md`, "Skins"). A TubeKit that reads format 7 ignores the list.
- The **Skins** page in ConfiguR and on the wrist menu: one row for each game item that has a skin, with Default and
  each skin. One skin installed is enough, the item has it. The choice is kept in `retubed.tubekit.cfg`, never in a save.
- TubeKit for Unity: **TubeKit Skin**, on a prefab of its own listed with the mod's items, with its starter
  (**GameObject > TubeKit > Skin**), **Read Item**, a Materials list that fills itself from the item sheet, a preview of
  the item with the skin laid over the game's texture, **Write UV Layout** for each base map, and its checks. A Base Map
  that is mostly the game's own texture is an error: a mod may not ship the game's art.
- Game parts: a node of any mod item may draw a part of a game item, or the whole item, by reference. The game supplies
  the meshes and materials when it runs, and the part's colliders when asked. Format 8, a node's `gamePart`
  (`docs\ITEM_PACKAGE.md`, "Game parts"). A package with one sets `minReader` 8, so a TubeKit that reads format 7
  refuses it.
- TubeKit for Unity: **TubeKit Game Part**, on a child of an item, with its starter (**GameObject > TubeKit > Game
  Part**), the part as a choice from the item sheet with **Whole item** first, and the real part drawn in the Scene view
  at the object's place.
- The item sheet: one game item read from the author's own game, its objects, each renderer's mesh with its UVs, each
  material by its name with its shader, and each base map as a picture (`docs\ITEM_SHEET.md`). `tubekit.py items`
  writes it, and `templates` and `hands` with `--item-sheets` write it in the same start of the game. It stays in a Unity
  project's `UserSettings\TubeKit\items`, and **Make Zip** and `tubekit.py package` refuse every file of it.
- TubeKit for Unity: with the template's item sheet in the project, the Scene view draws a template's real model behind
  the model, dimmed where the template still draws, see-through green where a node of yours replaces it, and faint gray
  where it is hidden. **Make Sheets** and **Read Hands** read the item sheets too.
- TubeKit for Unity: **Test in Game** spawns each game item a skin names and checks its materials draw the skin, and
  checks each node with a game part draws it. A package's skins and game parts import, and export again the same.
- **TubeKit Reference** (**GameObject > TubeKit > Reference Item**): one of the game's items drawn in the Scene view
  beside the model from its item sheet, to compare. It holds only the item's ID, and the export leaves it out with
  everything under it.
- Muzzle mounts a gun chooses itself: a gun on a template takes the game's muzzle devices of the mount types it names,
  not only its template's. On a template with a muzzle mount the mount gets the types, on one without, such as a
  revolver, a muzzle mount is built at the Muzzle point, and an empty list takes every type away. The shot leaves from
  the mounted device's muzzle, and its sound, flash, and mass count, as on the game's guns. The VendO lists the muzzle
  devices of the chosen types beside the gun. Format 8, `firearm.muzzleMounts` and `firearm.muzzleThreadLength`
  (`docs\ITEM_PACKAGE.md`, "Muzzle mounts"). A TubeKit that reads format 7 gives the gun its template's muzzle.
- Mount covers: a part of a gun's model hides while something is on a mount of the gun, such as a thread protector, or
  shows only then, such as a longer barrel. It follows the muzzle mount, the template's or the one TubeKit builds, or a
  rail by its name. Format 8, a node's `mountCover`. A TubeKit that reads format 7 always draws the part.
- TubeKit for Unity: **Muzzle Mounts** on TubeKit Firearm, a checkbox for each of the game's muzzle mount types by its
  shown name with the template's marked, **Takes No Muzzle Device**, and **Muzzle Thread Length**. **TubeKit Mount
  Cover**, with **Mount** and **While Mounted**. Their checks, export, and import.
- The content list says which mount types are a muzzle's and their shape, and each gun's muzzle mount types. A template
  sheet has its gun's in `firearm.muzzleMounts`.
- Hands: a gun on a template says which hand works each of its controls, for a gun that is not ambidextrous: the
  magazine release, the slide release and slide lock, the safety, the fire selector, an action lock, and a revolver's
  cylinder release, ejector, and hammer, each either hand, the left only, the right only, or no hand. The hand is the
  one holding the gun, as the game's own setting on each control means it. Format 8, `firearm.hands`
  (`docs\ITEM_PACKAGE.md`, "Hands"). A TubeKit that reads format 7 lets the controls work as the template's do. A
  template sheet has the template's in `firearm.hands`.
- TubeKit for Unity: **Hands** on TubeKit Firearm, one row for each control of the template with **As the template**
  showing the template's own, its check of a control the template does not have with a fix, its export, and its import.
- A part's own motion: a gun's trigger, hammer, safety, selector, slide stop, or magazine catch bound to the template's
  part turns or slides by values of its own, at each of the control's positions, in place of the template's. The game
  moves it as it moves the template's part, and the gun shows the position it is in from the start. Format 8,
  `firearm.parts[].motion` (`docs\ITEM_PACKAGE.md`, "A part's own motion"). A TubeKit that reads format 7 moves the
  part as the template's.
- TubeKit for Unity: **Own Motion** on TubeKit Part, with **Type**, **Axis**, and one value for each position of the
  role, a line with the template's own motion when there is a sheet, its checks, export, and import.
- A template sheet's `firearm.motions` says how the game moves the trigger, the hammer, the safety, the selector, the
  slide stop, and the magazine catch, and each motion names its positions (`positions`) (`docs\TEMPLATE_SHEET.md`).
  Make Sheets again for it.
- **Template's Points and Parts** on TubeKit Firearm: each point and part of the template with its position and
  rotation, **Copy**, and **Add Point** to make a point exactly there. A point's inspector gives the template's turn
  too, and a template sheet's page writes its turns from -180 to 180.
- TubeKit for Unity: **Preview Rounds** on TubeKit Magazine draws the magazine's rounds in the Scene view where the game
  puts them, for a number of rounds loaded, with the template's follower and dummy rounds where the game moves them.
  What the magazine's own model hides shows as faint outlines through it. A template sheet gets `magazine.column`, the
  numbers it places them from (`docs\TEMPLATE_SHEET.md`). Make Sheets again for it.
- A magazine's top round on the template's fit, and a leaned stack (item package format 9): TubeKit Magazine shows
  **Top Position** and **Top Rotation**, which start at the template's top round, and **Lean**, and with Preview Rounds
  on a box at the top round moves and turns it in the Scene view. Every gun feeds the round from where it is drawn.
- **Preview Magazine** on TubeKit Firearm and its Well points: the Scene view draws the mod's magazine, or the game's,
  seated in the well where the game puts it, with its top round, faint at the Well Entry, and says when it reaches
  above the gun's top.
- TubeKit for Unity: **Shape Hands** is a button at the end of TubeKit Firearm, TubeKit Magazine, and TubeKit Round. It
  adds the hands of the template's main grip as a child, or selects them. It was only in the component's menu.
- TubeKit for Unity: **Add Another Grip** under **Grip** of TubeKit Hand Shapes lists the item's grips that have no hand
  shapes yet and makes them for the one chosen.
- TubeKit for Unity: a change of **Grip** that would leave poses behind asks first, with **Add Another Grip**,
  **Cancel**, and **Change Anyway**. Hand shapes whose Grip was changed with their poses still on them get one warning
  with **Set Grip to ...**, in place of one for each pose.
- TubeKit for Unity: once the hand is moved on a grip with states, a box says that moving the hand changes every pose of
  that grip. It has a box to tick before **OK**, **Do not remind me again in this project**, and **Undo**, which takes
  the move back.
- TubeKit for Unity: the hand tool draws a gun's own trigger pulled while `TRIGGER_PRESS` is previewed or marked, as
  far as its slider, so the finger has the pulled trigger to lie on. Wrap closes on it. Nothing of the model moves. A
  trigger with Own Motion on is drawn by its own motion, any other from the template sheet's `firearm.motions`.
  **Pulled Trigger** under the hands' view turns it off.
- TubeKit for Unity: a TubeKit Grab Point on a gun, a magazine, or a round says at once that it is left out, as the
  item keeps the template's grab points. Its inspector and the check's line replace it with TubeKit Hand Shapes, to
  shape the hand on one of the template's grips, or on a gun with a TubeKit Point of Role Fore Grip or Main Grip, to
  move that grip there. The GameObject and its children stay, and one undo takes it back. On a glove skin they offer
  **Remove Grab Point**.
- TubeKit for Unity: **Same as Main** on a marked state of TubeKit Hand Shapes, for a control the item does not have.
  The state gets a shape of its own equal to the main shape on the fingers it moves, for the hands shown, and the
  states the game mixes into it the same, so the hand stays still when the game plays it. **Reset** makes it follow again.
- TubeKit for Unity's hand tool: **Copy Pose** and **Paste Pose** in each shape's options button, from one shape onto
  another of any grip or item, the pasted hand sitting on its grip as the copied one sat on its own, and **Reset Both
  Hands**. **Drop** and **Clear** are both named **Reset** now, and a long state's name is never cut.
- TubeKit for Unity's hand tool: **Move Grip to Hand** moves a gun's main or fore grip, or a foregrip's grab point, to a
  hand moved far off it, so the hand no longer floats off the player's own, and **Palmed Magazine** draws the second
  magazine a hand holds on a magazine's palm grip, from the hand sheet's new `palm` points.
- **Turn as the Game's** on TubeKit Grab Point: a grab point that copies a game item's hold is turned as the game's
  grab point is, from the attach point on an attachment, and the inspector gives the game's place and turn with
  **Copy**. The hand sheet's grab points carry their place from an attachment's attach point (`attach`).
- Import H3VR Mod: a converted gun's own sounds come over. Each sound of its first-game audio set that the template
  has a counterpart for, such as the shot, the slide, the hammer, the safety, and the magazine, becomes a sound
  replacement kept to that gun and its magazines, in the profile's Sound Replacements, or in `sounds.json` beside
  `items.json` from the command line. Importing again replaces those lines. Hand Work says which sound went where. The
  recipe's `"sounds": false` keeps the template's.
- A template sheet of a gun or magazine names the game's sounds its parts play (`sounds`).
- Baked lighting and the sky in mod levels, made with Unity's own Lighting window, Reflection Probes, Light Probe
  Groups, and skybox, with no new component: lightmaps, directional or not,
  with the Baked lights' shadows, light probes that light hands, items, and enemies where they stand, reflection probes
  the game renders when the level loads, and a skybox of any material, drawn into a cubemap and shown by the game's own sky
  shader, with its ambient light. Every level, an older one and a level built in code too, gets an environment probe,
  so shiny metal no longer reflects black. The checks hold a bake to what the
  game draws, each with its fix.
- Enemy navigation in every mod level: the game builds where enemies walk from the level's colliders while the view is
  black, so the VendO's Sosig spawner and the game's enemies work in mod levels. On by default: the TubeKit Level's
  **Enemy Navigation**, a level's `navigation` in levels.json (a level of format 1 has it), and
  `LevelDefinition.Navigation` for a level built in code. It goes with the level and leaves nothing in the Hub.
  **Show Enemy Navigation** draws where enemies can walk in the Scene view.
- Targets, items, and enemies placed in a level made in Unity: **TubeKit Spawn**, a level's `spawns` in levels.json.
  An item spawn places any game item or an item of the mod while the view is black, a normal item from then on. An
  enemy spawn places the game's enemies of a Sosig profile after the fade-in, with a team, Guard, Wander, or Patrol from
  the game's own behaviors, a count, and a respawn. Level enemies stay out of vault scene saves and come back after a
  restore. A spawn that waits for a signal starts on a TubeKit On Signal set to **Spawn** (the listeners' `spawn`).
  TubeKit for Unity has search lists of the mod's and the game's items and of the game's enemies, boxes of each
  item's size and drawings of each enemy group in the Scene view, and the checks with their fixes. The game content list holds each item's size and each Sosig
  profile's shown name, family, role, and spawner flag.
- Moving parts, signals, and sounds in levels made in Unity, with no code. A clip made in Unity's Animation window plays
  in the game on the game's clock: doors, targets on rails, lifts that carry the player straight up and down, blinking
  lights, and parts that show and hide. **TubeKit Motion** says when and how it plays. **TubeKit Trigger** sends a
  signal when the player enters or leaves a zone, a hand touches a part, a part is shot, the level loads, another
  signal arrives, or a motion reaches its end. **TubeKit On Signal** plays, stops, shows, hides, moves the player, or
  plays a sound. A plain Audio Source with a .wav or .ogg clip is a sound of the level, under the game's volume
  settings. levels.json `motions`, `triggers`, `listeners`, `sounds`, and a node's `hidden`.
- Decals in levels: a URP Decal Projector becomes a lit transparent mesh clipped from the level's meshes inside its box,
  lifted off the surface, in the draw order of its Priority, matte or shiny as its material says, with no normal
  map, and nothing where its picture is clear.
- Particle systems in levels: Unity's Particle System, rebuilt by the game on its own particle shader, every module but
  Lights, Triggers, External Forces, and Custom Data, with sub emitters, trails, collision with the level, and
  flip-book blending. A node's `particles` in levels.json. A TubeKit On Signal set to **Play Particles** or **Stop
  Particles** starts or stops it (the listeners' `playParticles` and `stopParticles`).
- Terrain in levels: a Unity Terrain is exported as meshes in chunks of 64 x 64 quads with its heights, holes, and
  Mesh Colliders, one ground material for the whole terrain, and a game surface per terrain layer. Neighbor terrains
  are joined along their edges, and a terrain baked in the Lighting window keeps its lightmap. The new **TubeKit
  Terrain** component sets Mesh Detail, Ground Material, Surfaces, and Trees, and **Tint From Layers** tints the ground
  with the painted layers' colors (item package format 9). A terrain without it exports with the defaults. Before, a
  terrain was an error.
- Terrain trees in levels: each tree is its prefab's first level of detail and its root's colliders, placed, turned,
  and scaled as the terrain has it. Every tree of a prototype shares one mesh and one material. At most 2,000 trees.
  Tree shaders, wind, and billboards are not drawn.
- Skinned meshes in levels: a Skinned Mesh Renderer is drawn in the pose it has in the scene, with its blend shapes as
  set, as a plain mesh with its materials. A Mesh Collider beside it that uses the same mesh takes the same pose. It
  does not move. Before, it was an error.
- Dynamic shooting courses made in Unity: a level with **TubeKit Course** is listed in the game's Dynamic Shooting
  picker in a pack of the mod's own, built on a stage of its own above the hall when the player starts it, and run by
  the game's own course runner: the start panel, the kit, the timer, the hits, the stop buttons, the card, and Return To
  Menu. **Make It a Course** on the TubeKit Level turns a level into one. Course targets are TubeKit Spawns of the kind
  Course target: paper of every shape, no-shoots, animated paper, steel, spinners, plate racks, hand plinths, and climb
  handles, drawn at their true size. Paper may ride a moving part, steel and plinths send signals, and a course sends
  `run started` and `run ended`. Every run is kept on a board on the player's PC, headed Best and Latest on the game's
  score panel, and never in the game's save or online (`docs\weenies\level-course.md`, `docs\COURSES.md`).
- TubeKit 4 Weenies: **A gun skin**, **Use a game part in your item**, **Muzzle devices and thread protectors**, and a
  page for each level feature, from light, sky, and fog to a dynamic shooting course, with pictures. **A whole level**
  is a training yard that uses every feature at once and links the page that teaches each. **Parts and points** has Own
  Motion and which hand works each control, and **The level's checks and their fixes** quotes every level check word for
  word.
- Item package format 9: a material's `lit` draws a transparent surface lit, as glass, a visor, or a sticker,
  `vertexColors` tints it by the mesh's vertex colors, `decal` gives a decal its draw order, and `particle` makes a
  material for a level's particle system on the game's particle shader. `MaterialBlend.LitTransparent` and
  `MaterialDescription.VertexColors` for materials made in code. An older TubeKit ignores the fields, so a mod with them
  sets its TubeKit Version to 1.2.0.
- Level file format 2 (`docs\LEVEL_PACKAGE.md`). TubeKit 1.2.0 reads every format 1 file as before. A file sets
  `minReader` 2 only when a level would be wrong without a field of format 2, such as lightmaps, moving parts, signals,
  particle systems, or a course.
- Level features: the level system is a pipeline of named features, each in files of its own and added with one line
  on each side, with steps at defined points of a level's life, a guard that keeps a failing feature from failing the
  level, and costs added up across features (`docs\LEVEL_FEATURES.md`).
- `ItemFeatures.Skins`, `ItemPackage.Skins`, `ItemPackage.SkippedSkins`, and `PackageSkin`.
- `run.Arms.Carry(item, position, rotation)` in a self-test: holds an item at a place and moves a held item there, to
  carry a magazine up to a well as a hand does.
- TubeKit's own test mods: suites for skins (`skins`, `skins-overlay`, `skins-page`, `skins-mistakes`), game parts
  (`parts`), muzzle mounts (`muzzle`, `muzzle-unknowns`, `muzzle-covers`), a gun's hands (`templates-hands`), a part's
  own motion (`templates-motion`), a magazine's rounds (`templates-preview`), and the VendO's first showing of a mod
  item (`templates-vendolag`), and control suites (`skins-control`, `parts-control`, `muzzle-control`) where the game's
  own items must stay as they are.

Changed:

- TubeKit for Unity: the field **Grab Point** of TubeKit Hand Shapes is now named **Grip**, as it was easy to take for
  the component TubeKit Grab Point. Its fix buttons are **Clear Grip** and **Set Grip to ...**. Saved prefabs and item
  packages are unchanged.
- What the Indoor Range left behind no longer reaches a mod level, made in Unity or in code. These change how today's
  levels look and sound, on purpose:
  - A level with no sky of its own has TubeKit's light blue (0.45, 0.62, 0.85), not the range's leftover blue, and the
    head camera always clears to the level's sky.
  - A level with no ambient light of its own has a neutral gray (0.5, 0.5, 0.5 at intensity 1), written into the
    ambient probe and every light probe of the scene. Items, hands, and the VendO are no longer lit by the range's baked
    light, and never black.
  - A level that names no sound has TubeKit's: the gunshot tail `OutsideOpen`, no reverb, and no ambience, not the
    range's indoor ambience. A class name the game does not have is one warning, and the default.
  - Bullets fly over the whole of a level built in code too, 50 m around its colliders.
  - The VendO's game mode is the sandbox's in every mod level, set before the VendO starts.
  - A top-level object of the base scene that TubeKit's list does not know and that draws or collides is switched off,
    with one warning. A mod's own `StripRoots` list still decides alone. An object another mod put into the scene
    always stays.
- TubeKit for Unity: a transparent URP Lit or Simple Lit material is now lit transparent in the game, as Unity shows
  it, not an unlit glow. An item exported again with one changes its look on purpose, and the first export says so once.
  A package exported before keeps its look. TubeKit/Item Preview has the blend **Lit Transparent**, **Vertex Colors**,
  and **Decal Order**.
- TubeKit for Unity: the value **Base Scene** of a level's Sky, Ambient, and Fog is now **Game Default**. Older scenes
  open as they were saved.
- Vault scenes of a level with `OwnVaultScenes` off are filed under the scene the base scene's own data names, which in
  game build v200599 is Proving Grounds. The docs and the warning now say so.
- TubeKit 4 Weenies: **Shape the hand on a gun** starts with how hands work on a gun, and has the Same as Main step.

Fixed:

- Import H3VR Mod: a converted gun's safety showed its fire look on safe, and on fire it turned only halfway toward
  safe. A bound part moved by its template's amounts, never by its own, and the trigger, hammer, and slide stop moved
  wrongly too, only less visibly. Each part now gets the first game's own motion where its gun gives one, and Hand
  Work says for each part what it takes.
- Import H3VR Mod: a magazine is straight or curved by all its display rounds, not the top three, so a straight
  pistol magazine with a hand-placed wobble no longer draws its rounds in a tight curve. The spacing comes from all the
  rounds too.
- Import H3VR Mod: a converted gun's main grip sat half a round too far forward. On a handgun whose first-game hold
  point puts the hand ahead of the magazine, under the barrel, the hand now goes on the magazine's line, and Hand
  Work says so.
- Import H3VR Mod: a converted handgun pointed higher or lower in the hand than its template. Its grip now turns as
  the template's does.
- Import H3VR Mod: a converted gun's magazine was hard to start into the well, because the game caught it with its top
  already inside the grip. The well's path is now long enough that the magazine's top meets the well's mouth when the
  game takes over.
- A gun with a Well Entry point takes a magazine from the hand at the start of its path, as a game gun does. The
  well's trigger was turned and scaled with the path, which put it beside the line a magazine's top travels, so a
  magazine had to be pushed around before the game took it. Since 1.0.0.
- A magazine or gun of a caliber its package has no round for comes with the game's round of that caliber, so its
  magazine is full from the VendO in a sandbox level. It came empty.
- A gun whose slide does not travel far enough to get behind its magazine's top round no longer chambers a round the
  moment a magazine is in, and the round is fed with the stroke. The game picks a round up where the breech face
  passes its base, and a base the face never passes counted as passed with the slide closed. TubeKit now sets where
  the slide pushes the round for such a gun, the game's own setting, so the slide's drawn travel and the magazine's
  drawn rounds stay as the model has them. A converted gun is where this showed.
- A muzzle device no longer hangs a few millimeters off the muzzle of a gun that hides all of its template's model. The
  M1911A1 and the G17Gen3 have their mount ahead of the muzzle, on a piece of threaded barrel they draw when a device
  goes on, and a gun that hides the template does not draw it. The mount now sits at the Muzzle point there. On such a
  gun with no part of its own as the barrel, the mount also stands still while the slide moves. It rode the template's
  hidden barrel, so a suppressor slid back into the muzzle with the slide.
- The game no longer hitches when the VendO first shows a mod item. TubeKit draws the pictures it has not kept yet a
  few seconds after the Hub or a sandbox level loads, one at a time, and spreads each drawing over frames: a template's
  model loads over frames, and the picture's averaging, shadow, and file are made off the main thread. The pictures
  look the same. Since 1.0.0.
- `SelfTestArms.AttachToMuzzle` screws a threaded device all the way home. It used to leave it at the thread's start,
  where the shot's pressure unscrewed it.
- TubeKit for Unity: a caliber or magazine fit of the mod's own on an item that no profile lists said the profile had
  no such definition and to add one there. It now says that no profile lists the item.
- TubeKit for Unity copied into `Assets` builds and tests: the code templates are read beside the scripts that run, a
  mod needs only its own parts' templates, a missing one is named with its folder, and the checklist offers **Use
  RETUBED's Copy** when the project's copy differs from RETUBED's or is there twice (`tubekit.py unity-use`).
- A magazine made on a template spawn locks as its template does: a locked pocket or quick belt slot hands out the
  mod's magazine with the same rounds, and a game gun's copy keeps a mod magazine in its well. It harnesses as its
  template does, as before.
- A prop or an attachment that a hand holds lands, goes into a pocket, and comes out of it with the sounds of the game
  item its grab point copies, where it was silent. An item's own Impact Sound now plays on a gun, a magazine, or a round
  too, where it was left out, and on every item it plays in place of the game's impact.
- TubeKit for Unity: Test in Game checks each item In The Hub And Facility, its unlock level and price by the game's own
  lists in the Hub, with `ModItemsInVault` on in the test's own config (`SelfTestHub.cs`). A note says where unlock levels
  act when the chosen RETUBED keeps mod items sandbox only.
- TubeKit 4 Weenies: **A foregrip** and **Grab points** place and turn the grab point as the game's own foregrip and
  coffee mug have it, since **Copy From** copies the hold but not the turn. The hand closed around the gun's handguard
  above the foregrip, and off the mug's handle.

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
