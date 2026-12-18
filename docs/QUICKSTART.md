# Quick start: your first TubeKit mod

This page takes you from nothing to your own mod in the game: a page in the game's ConfiguR settings app with a switch
on it. You need no SDK and no Python of your own. RETUBED brings the compiler, .NET, and Python.

TubeKit is a BepInEx 5 plugin. Your mod will be one too.

Working with an LLM? Give it [LLM.md](LLM.md) first.

## Unity editor

An item mod needs no code: props, rail attachments, and rounds, magazines, and guns made from one of the game's own,
with the hands shaped on their grips.
Make it in Unity 6000.3.3f1 with TubeKit for Unity. Do step 1 below, then follow [UNITY.md](UNITY.md). The rest of this
page is for mods written in C#.

## What you need

- RETUBED 0.2.15 or newer, set up once, with **Mods on** checked on the Mods page. The examples use `C:\RETUBED`.
- A text editor. Visual Studio or VS Code is nice but not needed.

## 1. Install TubeKit

1. Download `H3VR2-TubeKit-<version>.zip` from TubeKit's latest release.
2. Open RETUBED's Mods page. Drop the zip on it, or press **Install...** and choose it.
3. Press **Play**, wait for the Hub, and close the game.

You should see TubeKit in the Mods page's list. `C:\RETUBED\recompdata\mods\BepInEx\LogOutput.log` has a line like this.

```text
[Info   :   TubeKit] TubeKit 0.4.0 for game build v200599: RETUBED 0.2.17, game build v200599, Unity 6000.3.3f1
```

Not there? Check that **Mods on** is checked and that TubeKit's row has no problem written in it.

TubeKit's tools are now in `C:\RETUBED\recompdata\mods\BepInEx\plugins\H3VR2-TubeKit\tools`.

## 2. Start a project

Copy the `template` folder from TubeKit's repository to a folder of your own, such as `C:\Mods\MyMod`. Or, in a copy of
TubeKit's repository, let the tools copy it and fill in the names:

```powershell
C:\RETUBED\app\python\python.exe tools\tubekit.py new C:\Mods\MyMod --name "My Mod" --author yourname
```

The project holds these.

```text
MyMod\
  tubekit.json          your mod's name, GUID, version, and author, and where RETUBED is
  build.cmd             builds the mod and installs it into the game
  test.cmd              runs the self-test in the game on the desktop
  package.cmd           makes the players' zip and checks it
  tools.cmd             runs any of TubeKit's tools on this project
  src\MyMod.cs          the plugin
  src\SelfTestMyMod.cs  the desktop self-test, left out of the players' build
  MyMod.csproj          for Visual Studio and the .NET SDK, if you use them
  README.md, LICENSE, .gitignore
```

The `.cmd` files find RETUBED from `tubekit.json`, and TubeKit's tools in RETUBED's plugins.

## 3. Name your mod

Open `tubekit.json` and change these.

```json
{
  "guid": "yourname.mymod",
  "name": "My Mod",
  "version": "1.0.0",
  "author": "yourname",
  "description": "Adds a page to the ConfiguR app.",
  "retubed": "C:\\RETUBED",
  "tubekit": "0.1.0",
  "assembly": "MyMod",
  "package": {"name": "My_Mod", "files": ["README.md", "LICENSE"]}
}
```

- `guid` is your mod's ID forever: your name, a dot, and the mod's name, in lower case. Never change it after a
  release.
- `author` and `package.name` may hold letters, digits, and underscores only. The Mods page splits zip names at
  hyphens and shows an underscore as a space.
- `retubed` is your RETUBED folder, with each backslash written twice.
- `tubekit` is the oldest TubeKit your mod works with.
- `assembly` is the DLL's name, and the name of its folder in `BepInEx\plugins`.

Leave the rest as it is for now. It is the one place for these values: the build writes them into the DLL.

## 4. Look at the plugin

`src\MyMod.cs` is the whole mod. `ModInfo` is made by the build from `tubekit.json`.

```csharp
// compile: file quickstart
using BepInEx;
using BepInEx.Configuration;
using TubeKit;

namespace MyMod
{
    [BepInPlugin(ModInfo.Guid, ModInfo.Name, ModInfo.Version)]
    [BepInDependency(TubeKitInfo.Guid, ModInfo.TubeKit)]
    public class MyModPlugin : BaseUnityPlugin
    {
        internal static TubeMod Mod;
        internal static ConfigEntry<bool> Enabled;

        void Awake()
        {
            // First: tell TubeKit about the mod.
            Mod = TubeMod.Register(this);

            // A setting in BepInEx's config file, and a page with a switch for it in the game's ConfiguR app.
            Enabled = Config.Bind("General", "Enabled", true, "Turns the mod's feature on or off.");
            Mod.Settings.AddPage(ModInfo.Name).Toggle(Enabled, "Enabled");
            Enabled.SettingChanged += (sender, args) => Mod.Log.Info("Enabled is now " + Enabled.Value);

#if !RELEASE
            // The desktop self-test: src\SelfTestMyMod.cs, left out of the players' build.
            SelfTests.Add(Mod);
#endif
            Mod.Log.Info($"{ModInfo.Name} {ModInfo.Version} is ready. Enabled: {Enabled.Value}");
        }
    }
}
```

## 5. Build and install

Close the game. Double-click `build.cmd`, or run it in a terminal in the mod's folder.

```powershell
.\build.cmd
```

You should see a line that says the developer build was built with 0 errors, and the folder it installed into:
`C:\RETUBED\recompdata\mods\BepInEx\plugins\MyMod`.

| You see | Do this |
| --- | --- |
| `RETUBED was not found in ...` | Set `retubed` in `tubekit.json` to the folder that has `RETUBED.exe` in it. |
| `TubeKit's tools were not found` | Do step 1, then build again. |
| An error with a file and line number | Fix that line. The compiler names the problem. |
| `The game from ... is running` | Close the game, then build again. |
| `Another copy of this mod is installed` | Remove the other copy on the Mods page. BepInEx would load both. |

## 6. See it in the game

1. Press **Play** in RETUBED and wait for the Hub.
2. Open the VendO and its ConfiguR app.
3. Your page, **My Mod**, is a tab after RETUBED's own tabs. Press the switch.

`LogOutput.log` and the console window show `My Mod 1.0.0 is ready`, and a line each time you press the switch.

No page? Look in the log for a line from TubeKit or from your mod. A line that says the settings feature is unavailable
names the reason. A line that says `Could not load [My Mod 1.0.0] because it has missing dependencies` means TubeKit is
missing or older than `tubekit` in `tubekit.json`.

## 7. Change it

Add a slider under the switch. Close the game, change the page lines in `Awake` to these, and build again.

```csharp
// compile: page
var enabled = Config.Bind("General", "Enabled", true, "Turns My Mod on.");
var volume = Config.Bind("General", "Volume", 0.8f,
    new BepInEx.Configuration.ConfigDescription("How loud My Mod is.",
        new BepInEx.Configuration.AcceptableValueRange<float>(0f, 1f)));
var page = mod.Settings.AddPage("My Mod");
page.Toggle(enabled, "Enabled");
page.Slider(volume, "Volume", new SliderOptions { Step = 0.05f, Format = v => (v * 100).ToString("0") + "%" });
```

The [recipes](recipes/README.md) show every other task, each as a complete file.

## 8. Test it without a headset

`src\SelfTestMyMod.cs` holds a suite of checks, `main`, that the game runs on the desktop.

```csharp
// compile: file quickstart
using System.Collections;
using TubeKit;

namespace MyMod
{
    internal static class SelfTests
    {
        internal static void Add(TubeMod mod)
        {
            mod.SelfTest.Suite("main", Main, new SelfTestOptions { TimeLimitSeconds = 300 });
        }

        static IEnumerator Main(SelfTestRun run)
        {
            run.Stage("settings", 30);
            run.Check("the settings page is there", run.Mod.Settings.Pages.Count == 1,
                      run.Mod.Settings.Pages.Count + " page(s)");

            bool before = MyModPlugin.Enabled.Value;
            MyModPlugin.Enabled.Value = !before;
            yield return null;
            run.Check("the toggle's setting changes", MyModPlugin.Enabled.Value != before,
                      $"{before} became {MyModPlugin.Enabled.Value}");
            MyModPlugin.Enabled.Value = before;
        }
    }
}
```

Close the game and run `test.cmd`. The game starts in a window with its own saves and only TubeKit and your mod, goes
to the Hub, runs the checks, and quits. Your own mods and saves stay as they are. The last line says PASS or FAIL, and
`selftest_out` holds the results, pictures, and logs. See [self-test.md](recipes/self-test.md) to write your own
checks.

## 9. Package and share

Run `package.cmd`. It builds the players' build, checks it, and writes `dist\yourname-My_Mod-1.0.0.zip`, ready for the
Mods page. Put it on a GitHub release, or wherever you share mods. Players install TubeKit first, then your zip. See
[release.md](recipes/release.md).

## Next

- [recipes/](recipes/README.md): one task each, with complete code.
- [reference/](reference/README.md): every call TubeKit has.
- [EXAMPLES.md](EXAMPLES.md): two real mods built this way.
- RETUBED's [modding guide](https://github.com/TimBuckrue/RETUBED/blob/main/docs/MODDING.md): plain BepInEx plugins,
  logs, and shader bundles.
