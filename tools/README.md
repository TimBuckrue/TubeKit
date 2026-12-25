# TubeKit's tools

Tools to build, install, package, and test a RETUBED mod. They run on the Python that comes with RETUBED, so you need
no SDK and no Python of your own. In the commands below, `python` means `C:\RETUBED\app\python\python.exe`.

A mod made from TubeKit's template has `build.cmd`, `test.cmd`, and `package.cmd`. They run these tools for you.

## Commands

Run them in your mod's folder, the one with `tubekit.json`.

| Command | What it does |
| --- | --- |
| `python tubekit.py new <folder> --name "My Mod" --author yourname` | Copies the template into a new folder and fills in the names. |
| `python tubekit.py unity-new <folder> [--name "My Mod"] [--embed]` | Makes a Unity project for TubeKit for Unity. See below. **New Unity Project.cmd** in TubeKit's folder asks for the folder and the name and runs it. |
| `python tubekit.py unity-update <project> [--yes]` | Finds the copies of TubeKit for Unity in a Unity project and an old line in its manifest, asks, and moves it onto the package beside these tools. See below. **Update Unity Project.cmd** in TubeKit's folder asks for the project's folder and runs it. |
| `python tubekit.py unity-use <project> [--package <folder>] [--old <folder>]` | Moves a Unity project onto TubeKit for Unity beside these tools. See below. The TubeKit window's **Use RETUBED's Copy** runs it. |
| `python tubekit.py build [--release] [--install]` | Compiles the mod with RETUBED's compiler. `--release` is the players' build. `--install` copies it into RETUBED. |
| `python tubekit.py install [--release]` | Copies the last build into `BepInEx\plugins\<assembly>`. The game must be closed. |
| `python tubekit.py package [--out <folder>]` | Builds the release, makes `dist\<namespace>-<name>-<version>.zip`, and checks it. |
| `python tubekit.py release-check` | Asks GitHub once for the latest release of `tubekit.json`'s `github` repository and says whether players would be offered it, the way RETUBED's Mods page decides. |
| `python tubekit.py test [--suite <name>] [options]` | Runs a self-test suite in the game on the desktop and says PASS or FAIL. |
| `python tubekit.py test-kit [--only <modules>]` | Runs TubeKit's own module tests and prints one table. |
| `python tubekit.py kit-install` and `kit-package` | In TubeKit's repository only: install TubeKit (the DLL, its `python` folder with its data files, these tools, the project template, TubeKit for Unity in `unity\com.retubed.tubekit`, and the guides in `docs`: `README.md`, `LLM.md`, `QUICKSTART.md`, `UNITY.md`, `FROM_MEATKIT.md`, `ITEM_PACKAGE.md`, `LEVEL_PACKAGE.md`, `CAMPAIGNS.md`, `SOUNDS.md`, `TEMPLATE_SHEET.md`, `HAND_SHEET.md`, `ITEM_SHEET.md`, `PORTING_H3VR.md`, `GAMEAPI.md`, `EXAMPLES.md`, `CHANGES.md`, `DEVELOPING.md`, `recipes`, `reference`, `schemas`, and `weenies`, TubeKit 4 Weenies with the pictures its pages show) into RETUBED, or make `dist\H3VR2-TubeKit-<version>.zip`. |
| `python tubekit.py generate` | Writes `obj\ModInfo.cs` and `obj\AssemblyInfo.cs` from `tubekit.json`. The .csproj runs it. |
| `python tubekit.py content [--out <folder>] [--no-mods] [--no-prefabs] [--sounds]` | Starts the game on the desktop and lists the content IDs a mod names, one page per kind. `--sounds` starts it with sound and lists every game sound too, for `sounds.json`. See below. |
| `python tubekit.py sounds <sounds.json, or its folder>` | Checks a sound replacement file exactly as TubeKit reads it, with no game. See `docs\SOUNDS.md`. |
| `python tubekit.py templates --ids <ID>,<ID> [--for <package folder>] [--item-sheets]` | Starts the game on the desktop and writes a sheet of each template: its parts, points, and values. See below. |
| `python tubekit.py hands [--gloves <ID>,<ID>] [--items <ID>,<ID>] [--for <package folder>] [--no-textures] [--item-sheets]` | Starts the game on the desktop and writes the hand sheet: the hand's joints, the bare hand and gloves as models, and items' grab points with their hand shapes. See below. |
| `python tubekit.py items --ids <ID>,<ID> [--for <package folder>] [--no-textures]` | Starts the game on the desktop and writes the item sheet of each game item: its meshes, materials, and base maps. See below. |
| `python tubekit.py campaigns <campaigns.json>` | Checks a campaign file exactly as TubeKit reads it, with no game. With `--content <listing>`, the names of its stages' loot and enemies against the game's in your content listing. `campaigns bake <campaigns.json> --campaign <id> --seed <N or random> --write` bakes one campaign seed into the stages' seeds. See `docs\CAMPAIGNS.md`. |
| `python tubekit.py convert`, `inspect`, `find-h3vr`, `verify` | TubeKit's converter for content from H3VR, the same as `python -m tubekit_py ...` with no PYTHONPATH to set. Each takes its own `--help`. See `docs\PORTING_H3VR.md`. |

Every command takes `--retubed <folder>`. Without it, the tools use `"retubed"` in `tubekit.json`, then `C:\RETUBED`.

`build`, `package`, and `test` use the same TubeKit, found in this order:

1. `--tubekit <TubeKit.dll>`
2. the environment variable `TUBEKIT_DLL`
3. the TubeKit.dll beside these tools (TubeKit's own folder in RETUBED's plugins, where the tools come from)
4. the TubeKit installed in RETUBED's plugins
5. `build\TubeKit.dll` of TubeKit's repository, when the tools run from there

A TubeKit.dll in the repository's `build` folder that is older than a source in `src` is refused: build TubeKit again
first. In the game, the self-test names any of the mod's references to TubeKit that the loaded TubeKit lacks, in one
log line and the failed check "the mod was built against this TubeKit".

`test` stages that TubeKit for the game. An installed TubeKit goes in with its whole folder. A TubeKit.dll from
somewhere else goes in with TubeKit's `python` folder and its data files beside it, from TubeKit's repository.

### The zip's name

The Mods page reads a zip's name as `Namespace-Name-Version` and installs it into `plugins\Namespace-Name`. The
namespace is `"author"` in `tubekit.json`, or `"namespace"` when you give one, such as a team's name:
`"namespace": "H3VR2"` makes `H3VR2-My_Mod-1.0.0.zip`. The DLL's author stays `"author"`, and the Mods page shows
that as the mod's author. The dependency on TubeKit is written as `H3VR2-TubeKit-<version>` in `manifest.json`, the
name of TubeKit's own zip.

Exit status: 0 done or passed, 1 failed or refused, 2 a setup problem, such as no RETUBED or the game running.

## build

`build` writes `obj\ModInfo.cs` (`Guid`, `Name`, `Version`, `Author`, `TubeKit`, `Release`) and `obj\AssemblyInfo.cs`
(the author as the company, the description, the version, and "Release" or "Development") from `tubekit.json`. It
compiles every `.cs` file in `src` against the game's assemblies, BepInEx, HarmonyX, and TubeKit.dll. The developer
build goes to `build\`. The release build defines `RELEASE`, leaves out every `SelfTest*.cs` file, and goes to
`build\release\`.

## package

`package` refuses, with one line for each problem, when:

- the namespace (by default the author), the package name, or the version breaks the Mods page's rule,
- the DLL is older than a source, is not the release build, holds the self-test, or has another version,
- the DLL has no `[BepInPlugin]`, another GUID, no author, or no description,
- it uses TubeKit without `[BepInDependency("retubed.tubekit", "<minimum>")]`, the minimum is not `tubekit.json`'s, or
  it is newer than the TubeKit the mod was built against,
- it uses the first game's code (`FistVR`),
- the zip would hold a file of the game, BepInEx, RETUBED, or TubeKit itself, a link, a path outside the mod's folder,
  a build leftover, anything under `cache`, or content converted from a source that is not the author's own (a
  `tubekit.origin.json` that does not say `"shippable": true`),
- it would break the Mods page's limits: 5,000 files, 512 MB a file, 1 GB in all.

Then it installs the zip with RETUBED's own Mods page code into a temporary folder and checks the name, version,
author, description, and folder the Mods page shows. This needs RETUBED 0.2.14 or later.

## test

```
python tubekit.py test --suite main
python tubekit.py test --mod <folder, zip, or DLL> --suite <GUID>:<suite> [--also <mod>]... [--timeout 2400] [--out <folder>]
```

Without `--mod`, `test` builds your project and tests that build. A run:

1. Refuses while the game from that RETUBED folder runs, or while RETUBED sets it up.
2. Stages a private BepInEx folder in `<out>\_stage`: BepInEx, TubeKit, and the mods under test. Your own plugins,
   settings, and log are never read or changed.
3. Starts the game as RETUBED's Play does, on the desktop: no headset, no console window, straight into the Hub, a new
   save folder in `<out>\userdata`, and the self-test switches.
4. Waits for the results file, the end of the game, or the time limit. It ends only the game it started.
5. Prints the failed checks and the summary, and writes `<out>\run.json`.

| Option | What it does |
| --- | --- |
| `--keep` | Leaves the game open after the run. |
| `--window aside` | The default. Moves the game window to another monitor when there is one, without taking the focus. |
| `--window minimized` | Minimizes the game window. Unproven: the game may draw nothing while minimized. |
| `--window normal` | Leaves the window where the game puts it. |
| `--sound` | Plays the game's sound. Without it the game is silent. |
| `--opening` | Goes through the game's opening instead of straight to the Hub. |
| `--saves <folder>` | Starts from a copy of this save folder. |
| `--config <file or folder>` | Copies settings files into the private BepInEx config folder. |
| `--game-arg <argument>` | Passes one more argument to the game. |

The game window opens at 1280 x 720. Windows gives a new window the focus, so the game may take it once as it opens.
The runner asks Windows to give it back after it moves the window. The game pauses itself when it loses the focus,
and the self-test takes that pause off again.

`<out>` holds the results file, the results text, the pictures, `LogOutput.log` (BepInEx's log of the run), `logs\`
(the game's own log), and `run.json`.

## The self-test in the game

The game runs a suite when its command line has `-tubekit-selftest <GUID>:<suite>`. `-tubekit-selftest-out <folder>`
sets the output folder (default `BepInEx\selftest`). `-tubekit-selftest-keep` leaves the game open after the run.
Without these, nothing of the self-test runs.

Each check is one line in the mod's log: `check 03 PASS what: detail`. The run ends with one summary line,
`self-test <GUID>:<suite>: N passed, M failed`, and these exit codes: 0 passed, 1 failed, 3 a stage took longer than
its limit, 4 the game drew no frame for 120 seconds, 5 nothing ran. The runner reads the results file, not the exit
code.

### The results file

`<GUID>.<suite>.selftest.json`, format 1. It is written whole each time, so a reader never sees half a file.

| Field | What it holds |
| --- | --- |
| `format`, `kind` | 1 and `"tubekit-selftest"` |
| `request` | `<GUID>:<suite>` |
| `mod` | `guid`, `name`, `version`, and `suites` |
| `suite`, `tubekit`, `retubed`, `game`, `unity` | the suite, and the versions of TubeKit, RETUBED, the game build, and Unity |
| `started`, `ended` | UTC times. `ended` is null while the run goes on |
| `seconds`, `suite_seconds` | real seconds since the self-test started, and since the suite started |
| `passed`, `failed` | the counts |
| `exit` | the exit code above, or -1 while the run goes on |
| `end` | `finished`, `stage-timeout`, `frozen`, `nothing-ran`, `quit` (the game was closed), or `running` |
| `reason` | one sentence when the run did not pass |
| `stage`, `stages` | the last stage, and every stage in order |
| `focus_unpauses` | how often the self-test took off a pause the game made when it lost the focus |
| `plugins` | the plugins BepInEx loaded, as `<GUID> <version>` |
| `checks` | each with `n`, `stage`, `what`, `ok`, `detail`, `seconds` (since the last check or the stage's start), and `at` |
| `pictures` | each with `name`, `file`, and `brightness` (0 to 255) |
| `complete` | the last field. `true` once the run ended. A file without it was cut off |

`<GUID>.<suite>.selftest.txt` holds every line of the run as it happened.

## content

```
python tubekit.py content --retubed C:\RETUBED
```

It starts the game on the desktop as `test` does (a private set of mods, a save folder of its own, silent, the window
aside), with your installed mods copied in, or none with `--no-mods`. Once the Hub is up, TubeKit lists the content
tables and the game closes. The pages go to `TubeKit\content\<RETUBED version>_<game build>` in your user folder, or
`--out`:

| Page | The IDs of |
| --- | --- |
| `items.md` | items: VendO related items, grab point donors, `SelfTestRun.Spawn`, and what each round, magazine, and gun is (its caliber or fit, calibers, capacity, action, and class) |
| `calibers.md` | calibers, with the loads (round items) of each |
| `magazine-fits.md` | magazine fits, with the magazines and guns that name each |
| `vendo-folders.md` | VendO folders, with their shown names and parents |
| `levels.md` | levels and scenes: `SelfTestRun.LoadLevel`, a level's base scene |
| `mounts.md`, `surfaces.md` | mount types and surfaces |
| `sound-classes.md` | a level's tail, reverb, and ambiance classes |
| `attachment-types.md`, `attachment-features.md`, `game-modes.md` | attachment types and features, game modes |
| `other-types.md` | how many assets of every other content type there are |
| `content.json` | all of it in one file |

Each ID says where it comes from: `game`, or `mod: <name>` for a mod's content module. Each round, magazine, and gun
says whether it can be a template (`template`, and `templateWhy` when it cannot), by the same checks TubeKit makes when
it builds a package's item, each magazine its container kind, and each gun its class. For that the listing loads the
prefab of every round, magazine, and gun, which takes a few seconds. `--no-prefabs` skips it: then `template` shows only
where the definition already says no, and a gun's class only when the game had its prefab loaded. Then it loads the
prefab of every item for its size (`bounds` in `content.json`, the Size column of `items.md`), which TubeKit for Unity
draws as a placed item's box. Each Sosig profile has its shown name, family, role, and whether the game's own spawner
offers it. A reference the listing could not find, such as a round's caliber that is not
in the content tables, is listed under **Problems** at the end of `index.md` (`problems` in `content.json`). A Quest mod installed through
the Mods page is built into the game's own content, so its IDs read as `game`. The pages describe your own game: keep
them on your PC, never in a repository or a mod's zip.

In the game, the switch is `-tubekit-content-list <folder>`. Without it nothing of the listing runs.

## templates

```text
tubekit.py templates --ids G17Gen3,GPistol_9mm_17rd_Magazine [--for <package folder>] [--out <folder>]
                    [--item-sheets [--items-out <folder>]]
```

It writes a sheet of each template a package can name: where the game item's parts and points are, the role each part
has, and the present value of each number a package can change. It starts the game on the desktop as `content` does,
with TubeKit alone (no installed mod), and closes it when the sheets are written. `--for` adds every template a
package's `items.json` names. Each ID gets `<ID>.template.json` (the format is
[TEMPLATE_SHEET.md](../docs/TEMPLATE_SHEET.md)) and `<ID>.md`, its tables. They go to `--out`, or to
`UserSettings\TubeKit\templates` when the command runs in a Unity project, and anywhere else to
`TubeKit\templates\<RETUBED version>_<game build>` in your user folder. `templates.json` names the sheets and says why
an ID got none. The exit status is 0 only when every ID got its sheet. `--item-sheets` also writes the item sheet of
each template in the same start of the game, as `items` does, into `--items-out` (see [items](#items)).

A sheet describes your own game: keep it on your PC. `package` refuses a mod with a sheet or its page in it.

In the game, the switches are `-tubekit-template-sheets <folder>` and `-tubekit-template-ids <ID>,<ID>`. Without them
nothing of the sheets runs.

## hands

```text
tubekit.py hands [--gloves <ID>,<ID> | all] [--items <ID>,<ID>] [--for <package folder>] [--out <folder>]
                [--item-sheets [--items-out <folder>]]
```

It writes the hand sheet that TubeKit for Unity shapes hands with: the hand's 26 joints with their rest places and the
game's mirror rule, the bare hand and the gloves worn as hand models (meshes with bone weights, and their maps as PNG
files), and for each game item named, every grab point with its settings and its hand shapes for both hands. `--gloves` adds glove items
as models, `all` every one. `--items` names game items, and `--for` adds every game item a package's `items.json` copies
a hold from or makes an item from. `--no-textures` leaves the maps out. It starts the game on the desktop as `templates` does and closes it when the sheet is
written. The files are `hand.json`, a `.handmesh` per model, and a `.handitem.json` per item (the format is
[HAND_SHEET.md](../docs/HAND_SHEET.md)), with `hand.md` and an `<item>.hand.md` page per item as tables. They go to
`--out`, or to `UserSettings\TubeKit\hands` when the command runs in a Unity project, and anywhere else to
`TubeKit\hands\<RETUBED version>_<game build>` in your user folder. The exit status is 0 only when nothing had a problem.
`--item-sheets` also writes the item sheet of each item of `--items` and `--for` in the same start of the game, into
`--items-out` (see [items](#items)).

A hand sheet describes your own game: keep it on your PC. `package` refuses a mod with any of its files in it.

In the game, the switches are `-tubekit-hand-sheet <folder>`, `-tubekit-hand-gloves <ID>,<ID>`, and
`-tubekit-hand-items <ID>,<ID>`, with `-tubekit-hand-no-textures` for `--no-textures`. Without them nothing of the
hand sheet runs.

## items

```text
tubekit.py items --ids G17Gen3,M4A1 [--for <package folder>] [--no-textures] [--out <folder>]
```

It writes the item sheet that TubeKit for Unity draws game items with: a skin's preview and UV layout, the real model
behind a template, and a game part in the Scene view. For each game item: its objects with their places, each
renderer's mesh with its UVs, each material by its name with its shader, and each base map as a PNG file. `--for` adds
every game item a package's `items.json` names: the items of its skins, the items of its game parts, and its templates.
`--no-textures` leaves the pictures out. It starts the game on the desktop as `templates` does and closes it when the
sheets are written. The files are `itemsheet.json`, an `<ID>.item.json` per item, an `<ID>.<N>.itemmesh` per renderer,
and an `<ID>.<texture>.item.png` per base map (the format is [ITEM_SHEET.md](../docs/ITEM_SHEET.md)), with an
`<ID>.item.md` page per item as tables: the materials a skin may name and the paths a game part may name. They go to
`--out`, or to `UserSettings\TubeKit\items` when the command runs in a Unity project, and anywhere else to
`TubeKit\items\<RETUBED version>_<game build>` in your user folder. The exit status is 0 only when nothing had a problem.

`templates --item-sheets` and `hands --item-sheets` write the same sheets of the items they read, in the same start of
the game, into `--items-out` (by default the folder above). TubeKit for Unity always asks for them.

An item sheet describes your own game and holds its art: keep it on your PC. `package` refuses a mod with any of its
files in it.

In the game, the switches are `-tubekit-item-sheet <folder>` and `-tubekit-item-ids <ID>,<ID>`, with
`-tubekit-item-no-textures` for `--no-textures`. They may come with the template sheets' or the hand sheet's switches.
Without them nothing of the item sheet runs.

## unity-new

```
python tubekit.py unity-new D:\UnityMods --name "Rail Kit"
```

It makes a Unity project for TubeKit for Unity in a new or empty folder:

| File | What it holds |
| --- | --- |
| `Packages\manifest.json` | URP 17.3.0, the Unity modules an item project needs, and TubeKit for Unity as a `file:` reference to its folder |
| `ProjectSettings\ProjectVersion.txt` | Unity 6000.3.3f1 |
| `ProjectSettings\ProjectSettings.asset` | Direct3D 11 as the graphics API of Windows, the editor's platform. Unity fills in the rest on first open |
| `ProjectSettings\TubeKitProject.json` | with `--name`: the first mod's name, for Set Up Project |
| `Assets\` | empty |
| `.gitignore` | Unity's own folders, and `TubeKitBuild`, where each mod profile's TubeKit project is built |

The package is `unity\com.retubed.tubekit` beside these tools: in TubeKit's repository, and in TubeKit as installed in
RETUBED, whose zip carries it. `--package <folder>` names another copy. `--embed` copies the package into the project's
`Packages` folder instead, so the project does not depend on where TubeKit is. Open the project with Unity 6000.3.3f1.
On first open a TubeKit box offers Set Up Project: press **Set Up Project**. After **Not Now**, choose
**TubeKit > Set Up Project** instead.

## unity-use

```
python tubekit.py unity-use D:\UnityMods --old D:\UnityMods\Assets\TubeKit\com.retubed.tubekit
```

It moves a project of another setup onto the package beside these tools, the setup `unity-new` makes. First it writes
TubeKit's line in `Packages\manifest.json`, the same `file:` reference `unity-new` writes, and leaves every other byte
of the manifest as it was. Then the old copy given with `--old` goes to the Recycle Bin with its `.meta`, never deleted
for good. `--old` must be TubeKit for Unity (its `package.json` names `com.retubed.tubekit`) under the project's
`Assets` or `Packages`: a copy elsewhere, in Unity's package cache, or the package itself is refused, and nothing
changes. Without `--old`, only the line changes, as for a manifest that names an old install. When the old copy cannot
go to the Recycle Bin, the manifest is put back as it was. `--old` may be given more than once.

## unity-update

```
python tubekit.py unity-update D:\UnityMods
```

**Update Unity Project.cmd** in TubeKit's folder runs it for a maker: double-click it, or drop a project's folder onto
it. It finds what keeps a project from following TubeKit's updates: every folder under `Assets`, at any depth, or
straight under `Packages` whose `package.json` names `com.retubed.tubekit` (folders whose names start with a dot or
end with `~` are skipped, as Unity skips them), and a `com.retubed.tubekit` line in `Packages\manifest.json` that names
another place than the package beside these tools: an old or moved folder, a git URL, a tarball, or a version. It says
what it found, asks once, then moves the project with `unity-use`: the line first, then every copy and its `.meta` to
the Recycle Bin. `--yes` skips the question.

It refuses, changing nothing, a folder that is not a Unity project (no `Assets`, `Packages\manifest.json`, or
`ProjectSettings`), a project Unity has open, and a copy whose scripts have other GUIDs than the package's (Unity gave it
new ones when it met a second copy, and the project's items may name them). Unity keeps `Temp\UnityLockfile` open while
the project is open, and Windows then refuses to open it for writing: a lock file a Unity that ended left behind opens,
and does not stop it. A project for another Unity version than 6000.3.3f1 gets a note and goes on. A copy newer than
the package beside these tools is named before the question, since the update would move the project back.

### A profile's steps from the command line

TubeKit for Unity runs a mod profile's steps with no window, for a build server or a script:

```
"<Unity 6000.3.3f1>\Editor\Unity.exe" -batchmode -projectPath <project> ^
  -executeMethod TubeKit.Unity.Editor.TubeKitCommandLine.Run -tubekitProfile "Rail Kit" -tubekitStep zip -logFile -
```

| Option | What it does |
| --- | --- |
| `-tubekitProfile` | The profile: its asset path, file name, mod name, or GUID. |
| `-tubekitStep` | `check` (the profile's and the items' checks, nothing written), `export`, `build`, `install`, `zip`, or `test`. |
| `-tubekitSetup` | Runs Set Up Project first. Without `-tubekitProfile`, it then uses the project's only profile. |

Every line in the log starts with `[TubeKit] `. The last one is `[TubeKit] <step>: ok` or
`[TubeKit] <step>: failed at <step>, N errors`. `zip` also prints `[TubeKit] zip: <path>`, and `test` prints
`[TubeKit] test: N passed, M failed` and `[TubeKit] picture: <path>` for each picture. Unity exits with 0 when the step
worked, 1 when it failed, and 2 for bad arguments. Close Unity's editor on that project first: one project opens once.

## test-kit

`test-kit` builds TubeKit from the repository, then every test mod in `tests\<module>\mod`, and runs each suite in its
own start of the game with only TubeKit and that mod. A test mod folder holds a `tubekit.json` project, or only `.cs`
files. Its suites are `tubekit.json`'s `"suites"`, else every `mod.SelfTest.Suite("name", ...)` call in its sources.
An `expect.json` beside them names suites that must end a set way, such as a failing check on purpose:

```json
{ "testing-failures": { "exit": 3, "end": "stage-timeout", "passed": 1, "failed": 3,
                        "failed_checks": ["a failing check on purpose", "a part that throws on purpose ran to the end", "watchdog"] } }
```

```
python tools\tubekit.py test-kit --retubed C:\RETUBED
python tools\tubekit.py test-kit --retubed C:\RETUBED --only settings,vendo
```

## Tests of the tools

```
set TUBEKIT_RETUBED=C:\RETUBED
python tests\testing\test_runner.py      the runner against a stand-in game, offline
python tests\testing\test_results.py     the results file, as TubeKit writes it and the runner reads it
python tests\tools\test_template.py      the template: new, build, package, install
python tests\tools\test_package.py       what the packager refuses
python tests\tools\test_kittests.py      test-kit with a stand-in game
python tests\tools\test_unity_new.py     unity-new, and TubeKit for Unity in TubeKit's zip
python tests\tools\test_unity_templates.py   the code TubeKit for Unity writes: build, release, package
python tests\tools\test_templates.py     the templates command with a stand-in game, and sheets kept out of zips
python tests\sheets\test_sheets.py       the template sheet format: both readers and the game side's writer
python tests\tools\test_hands.py         the hands command with a stand-in game, and hand sheets kept out of zips
python tests\hands\test_handsheet.py     the hand sheet format: both readers and the game side's writer
python tests\tools\test_itemsheet_tool.py  the items command and --item-sheets with a stand-in game, and item sheets kept out of zips
python tests\itemsheet\test_itemsheet.py  the item sheet format: both readers
```
