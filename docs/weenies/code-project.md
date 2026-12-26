# The code project, file by file

What each file of a code mod's folder is for: `tubekit.json`, the `.cmd` files, and the plugin file.

`C:\MyMod`, as `tubekit.py new` made it in [Your first code mod](code-first-mod.md), holds these files. You change
`tubekit.json` and the files in `src`. The rest you run or leave as they are.

```text
C:\MyMod\
  tubekit.json          the mod's name, GUID, version, and author, and where RETUBED is
  build.cmd             builds the mod and installs it into RETUBED
  test.cmd              runs the self-test in the game on the desktop
  package.cmd           makes the players' zip and checks it
  tools.cmd             runs any of TubeKit's tools on this project
  src\MyMod.cs          the plugin: the mod's code
  src\SelfTestMyMod.cs  the desktop self-test, left out of the players' build
  MyMod.csproj          for Visual Studio and the .NET SDK, if you use them
  README.md             the text that goes in the players' zip
  LICENSE               the license that goes in the players' zip
  .gitignore            the folders Git should not keep, if you use Git
```

The tools make these folders as they work. Never change anything in them by hand: the next build writes them again.

```text
  obj\                  ModInfo.cs and AssemblyInfo.cs, written from tubekit.json at every build
  build\                MyMod.dll, the developer build
  build\release\        MyMod.dll, the players' build
  dist\                 the players' zip
  selftest_out\         the results, pictures, and logs of each test
```

## tubekit.json

The one place for the mod's name, GUID, author, and version. The build writes them into the DLL. Change them here,
never in the code.

```json
{
  "guid": "yourname.mymod",
  "name": "My Mod",
  "version": "1.0.0",
  "author": "yourname",
  "description": "What the mod does, in one sentence. The Mods page shows it.",
  "retubed": "C:\\RETUBED",
  "tubekit": "1.0.0",
  "assembly": "MyMod",
  "package": {
    "name": "My_Mod",
    "files": [
      "README.md",
      "LICENSE"
    ]
  },
  "bundles": [],
  "items": null,
  "website": ""
}
```

| Field | What it is |
| --- | --- |
| `guid` | The mod's ID for BepInEx, the game, and other mods: your name, a dot, and the mod's name, in lower case, such as `yourname.mymod`. Never change it after you share the mod. Its settings file is named after it: `BepInEx\config\yourname.mymod.cfg`. |
| `name` | The mod's name, as the Mods page, the log, and the settings page show it. |
| `version` | Three numbers, such as `1.0.0`. Raise it for each release you share. |
| `author` | Your name: letters, digits, and underscores. The Mods page shows it, and it is the first part of the zip's name. |
| `namespace` | Not in the template. The zip's first part when it should not be the author, such as a team's name. Letters, digits, and underscores. |
| `description` | One sentence on what the mod does. The Mods page shows it, and `package` refuses a mod without one. |
| `retubed` | Your RETUBED folder, with each backslash written twice, such as `"C:\\RETUBED"`. The tools build against it and install into it. |
| `tubekit` | The oldest TubeKit the mod works with. The mod asks BepInEx for it, so a player with an older TubeKit gets a clear line in the log instead of a broken mod. Raise it when your mod uses something a newer TubeKit added: its release notes say what. |
| `assembly` | The DLL's name, and the name of its folder in `BepInEx\plugins` when `build.cmd` installs it. |
| `package.name` | The name part of the zip: letters, digits, and underscores. The Mods page shows an underscore as a space. |
| `package.files` | Files that go into the players' zip beside the DLL, from this folder. `build.cmd` does not install them. |
| `bundles` | Files that go beside the DLL in the zip and when `build.cmd` installs, such as asset bundles and pictures your code reads. See [Asset bundles and shaders](code-bundles.md). |
| `items` | A folder of item data that goes beside the DLL, such as `"items"`. `null` means none. |
| `website` | Optional. A web address for the mod, written into the zip's `manifest.json`. |
| `suites` | Not in the template. The names of the mod's self-test suites. Leave it out: the tools find them in the code. |

The zip `package.cmd` makes is named from three of them: `dist\yourname-My_Mod-1.0.0.zip`.

## The .cmd files

Double-click one, or run it in PowerShell in the folder, such as `.\build.cmd`. Each finds RETUBED from `retubed` in
`tubekit.json`, and TubeKit's tools in RETUBED's plugins. A window opened by a double-click waits for a key at the end,
so you can read it.

| File | What it does |
| --- | --- |
| `build.cmd` | Builds the developer build into `build\MyMod.dll` and installs it into `C:\RETUBED\recompdata\mods\BepInEx\plugins\MyMod`. Close the game first: it refuses while the game runs. |
| `test.cmd` | Builds the developer build and runs the suite `main` of the self-test in the game on the desktop. See [A self-test in code](test-self-test.md). |
| `package.cmd` | Builds the players' build, checks it, and makes the players' zip in `dist`. |
| `tools.cmd` | Runs any of TubeKit's tools on this mod with RETUBED's Python, such as `.\tools.cmd build --release` or `.\tools.cmd test --suite main --keep`. |

Every command and option of the tools is in [TubeKit's tools](../../tools/README.md#commands).

## src\MyMod.cs

The plugin: a class BepInEx loads when the game starts. Every `.cs` file in `src` is part of the mod, so a feature can
have a file of its own, as the next pages do.

```csharp
// compile: no
[BepInPlugin(ModInfo.Guid, ModInfo.Name, ModInfo.Version)]
[BepInDependency(TubeKitInfo.Guid, ModInfo.TubeKit)]
public class MyModPlugin : BaseUnityPlugin
```

- `[BepInPlugin(...)]` gives BepInEx the mod's GUID, name, and version.
- `[BepInDependency(...)]` says the mod needs TubeKit, at least the version in `tubekit` of `tubekit.json`. Without
  TubeKit, BepInEx does not load the mod and writes why in the log.
- `ModInfo` is the class the build writes into `obj\ModInfo.cs` from `tubekit.json`: `ModInfo.Guid`, `ModInfo.Name`,
  `ModInfo.Version`, `ModInfo.Author`, `ModInfo.TubeKit`, and `ModInfo.Release`, which is true in the players' build.
- `Awake` runs once, when the game starts. Its first line, `Mod = TubeMod.Register(this);`, tells TubeKit about the
  mod. Everything else of TubeKit is reached through `Mod`: `Mod.Settings`, `Mod.Vendo`, `Mod.Log`, and the rest.
- `Config.Bind` makes a setting in the mod's settings file, `BepInEx\config\yourname.mymod.cfg`. The Mods page's
  settings show it too.
- `Mod.Log.Info` writes a line into `C:\RETUBED\recompdata\mods\BepInEx\LogOutput.log`, under the mod's name.

## src\SelfTestMyMod.cs

The desktop self-test. `test.cmd` runs its suite `main` in the game without a headset. The line in `MyMod.cs` that
adds it sits between `#if !RELEASE` and `#endif`, and the players' build leaves out every file whose name starts with
`SelfTest`, so nothing of the test reaches players. [A self-test in code](test-self-test.md) walks through it.

## The developer build and the players' build

| | Developer build | Players' build |
| --- | --- | --- |
| Made by | `build.cmd`, `test.cmd` | `package.cmd`, `.\tools.cmd build --release` |
| Goes to | `build\MyMod.dll` | `build\release\MyMod.dll`, then the zip in `dist` |
| `SelfTest*.cs` files | in it | left out |
| `RELEASE` | not set | set: code between `#if !RELEASE` and `#endif` is left out |

## MyMod.csproj

For Visual Studio, Rider, or `dotnet build`, when you have one of them and want its help while you type. It builds
the same DLL from the same files. Open it in a text editor first and set `RETUBED` near its top to your RETUBED
folder: it does not read `tubekit.json`. `build.cmd` never needs it.

## README.md, LICENSE, and .gitignore

`README.md` and `LICENSE` go into the players' zip, as `package.files` lists them. Replace the template's text in
`README.md` with what your mod does, and choose your license. `.gitignore` keeps the tools' folders out of Git, if
you keep the mod in Git.

## Next

- [Settings on the wrist menu](code-wrist-menu.md): the page on the wrist menu, row by row.
- [A self-test in code](test-self-test.md): what `test.cmd` runs.
- [TubeKit's tools](../../tools/README.md): every command and option, and the refusals of `package`.
