# Changes

What each version of TubeKit added, changed, and fixed. The newest comes first. Each version names its game build and the oldest RETUBED
it runs on.

## 0.5.0 (not released yet)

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
- `loot` and `enemies` blocks of a stage are read and kept for a later TubeKit.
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

Changed:

- Made for game build v200599 (Update 2 - Patch 3) on RETUBED 0.2.15 or newer.
- The starters of TubeKit for Unity select the new prefab, so the Inspector edits what the build reads.
- A scene copy of an item with changes its prefab does not have is a warning, with **Apply to Prefab** and **Revert**.
- The game content list's line has **Refresh**, and says when the list is from another game build.
- Messages name a step as its button does, such as `Build and Install`.
- **TubeKit > Documentation** opens TubeKit 4 Weenies, which is in TubeKit's zip. **TubeKit > Unity Manual** opens the
  manual.
- The VendO line of an item and the mod's log line say the VendO is the sandbox levels'.

Fixed:

- A gun's VendO picture shows the gun again when nothing else holds its template. It was a plain gray card.

## 0.4.0 (2026-12-17)

For game build v200596 on RETUBED 0.2.14 or newer.

New:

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
- An older TubeKit reads a format 5 package but keeps its items sandbox only, so their players need TubeKit 0.4.0.
- A price of 0, 0, 0 is free, and unlock level 1 lists the item from the start.
- The RecyclR pays the game's share of the price, as for the game's own items. There is no recycle value to set.
- The chip is a roll of TubeKit's own on top of the game's loot: the game's chips and odds stay the same.
- The `hub` part works while `[Saves] ModItemsInVault` is on. Props and attachments are not sold yet.
- An uploaded mod item is kept in TubeKit's own record, also while its mod is missing, and comes back with the mod.

Changed:

- TubeKit for Unity warns when the profile's TubeKit Version is below 0.4.0 and an item is in the Hub and the Facility.
- `tubekit.py test-kit` leaves out the suites that run only in a pair, and says where they run.

Fixed:

- A mod round or magazine with `inLoot` that lands on a game chip no longer puts its ID into the game's save, on the
  chip or in the uploads.

## 0.3.0

For game build v200596 on RETUBED 0.2.14 or newer.

New:

- Buttons on the VendO's main page: `mod.Vendo.AddButton` with a name, a color, a picture, and what a press does.
- A button is Sandbox Only by default and shows in sandbox levels alone. With `SandboxOnly = false` it shows on every
  VendO.
- In Unity, the mod profile's VendO Buttons list makes buttons, each with a Sandbox Only box.
- Item packages are format 4. A package that uses one of the next three fields writes `"version": 4`. An older
  TubeKit reads it but ignores those fields, so its players need TubeKit 0.3.0.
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

Changed:

- A level is left without touching the old scene's lighting, and what it made is destroyed after the next scene has
  loaded.
- TubeKit for Unity warns when the profile's TubeKit Version is below 0.3.0 and the mod has VendO buttons or a field of
  format 4.

Fixed, after headset checks of a converted pistol:

- A converted magazine goes in along the model's own well, and draws every round it holds with its follower under them.
- A converted gun's chamber point sits where a closed slide feeds the top round.
- A converted gun takes the template that has a part for each of its own parts.
- VendO pictures are drawn again when a package changes, and the related items show a mod item's picture.
- A muzzle mount on a moving barrel stays at the muzzle.

## 0.2.0

For game build v200596 on RETUBED 0.2.14 or newer.

- Rounds, magazines, and guns made from a game item, the template, in item package format 2, with calibers and
  magazine fits of the mod's own.
- Hand shapes on an item's grab points, in format 3, with `tubekit.py hands` and a hand tool in Unity.
- TubeKit for Unity: items made, checked, exported, built, and tested in the game from one window, and first-game mods
  imported as prefabs.
- The converter turns first-game rounds, magazines, and guns into template items.
- `tubekit.py templates` writes where a game item's parts and points are, for lining a model up.
- Test calls that fire a gun without hands (`run.Arms`) and show a hand (`run.Hands`).
- No save holds a mod's content ID.

## 0.1.0

For game build v200596 on RETUBED 0.2.14 or newer.

- The first release: Core, Settings, Vendo, Levels, Items with item package format 1, Bundles, Tasks, Import, and
  Testing.
- The converter for first-game mods, the tools that build, package, and test a mod, and the mod template.
- Lights, toggles, and primitive meshes in item packages, settings test calls, and the content ID listing.
- The guide for language models, the quick start, recipes, the porting guide, and the generated reference.
