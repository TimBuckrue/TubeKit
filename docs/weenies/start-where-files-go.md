# Where everything goes

Your project, the build folder, RETUBED's mod folders, and the logs: every folder TubeKit reads or writes.

The examples use RETUBED in `C:\RETUBED`, the Unity project `C:\RailKit` with the mod **Rail Kit** by `yourname`, and
a code project `C:\MyMod` with the mod **My Mod**. Put your own folders and names in their place.

## In RETUBED

```text
C:\RETUBED\
  RETUBED.exe                                    the RETUBED window: Play and the Mods page
  app\python\python.exe                          RETUBED's own Python, which runs TubeKit's tools
  recompdata\mods\                               every mod. Open mods folder on the Mods page opens it
    BepInEx\
      LogOutput.log                              BepInEx's log of the last start of the game
      plugins\                                   the installed mods, one folder each
        H3VR2-TubeKit\                           TubeKit itself
        RailKit\                                 your mod, put there by Build and Install
        yourname-Rail_Kit\                       your mod, put there by the Mods page from your zip
      config\                                    the mods' settings, one <GUID>.cfg each
      cache\                                     what mods make on the player's PC and can make again
  recompdata\logs\game\                          the game's own log, one file per start
```

| Folder or file | What it is for you |
| --- | --- |
| `LogOutput.log` | The first place to look when a mod does not load. Every mod writes its lines here. The game writes it again at each start, so it holds the last start only. |
| `plugins\RailKit` and `plugins\yourname-Rail_Kit` | The same mod, installed two ways. Keep only one: BepInEx would load both, and **Build and Install** refuses while the other is there. To remove a copy, select it on the Mods page and press **Uninstall**. |
| `config\yourname.railkit.cfg` | Your mod's settings, for a mod that has any. A player changes them on the Mods page with **Settings**. |

## TubeKit's own folder

```text
C:\RETUBED\recompdata\mods\BepInEx\plugins\H3VR2-TubeKit\
  TubeKit.dll                    the library every TubeKit mod uses
  tools\tubekit.py               TubeKit's tools: build, install, test, zip, and more
  template\                      the starting point of a code mod
  unity\com.retubed.tubekit\     TubeKit for Unity, which your Unity project uses from here
  docs\                          TubeKit's manuals: UNITY.md, LLM.md, the recipes, and the API reference
  docs\weenies\                  these pages, which TubeKit > Documentation in Unity opens
  python\                        TubeKit's converter for mods of the first game
```

Your Unity project uses TubeKit for Unity from this folder, so a newer TubeKit installed on the Mods page brings a
newer TubeKit for Unity with it. Leave this folder as the Mods page made it: change nothing in it by hand.

## In your Unity project

```text
C:\RailKit\
  Assets\
    Rail Kit\
      Rail Kit.asset             the profile: the mod's name, version, author, and items
      Items\                     the mod's item prefabs, their materials, and their VendO pictures
    Settings\                    how Unity draws the project, made by Set Up Project
  Packages\manifest.json         the packages the project uses, TubeKit for Unity among them
  UserSettings\TubeKit\          what TubeKit read from your own game: never shipped, never shared
    content.json                 the game content list
    templates\                   template sheets, from Make Sheets
    hands\                       the hand sheet, from Read Hands
  TubeKitBuild\
    RailKit\                     the build folder of the mod Rail Kit, named after its Assembly Name
```

Unity shows only `Assets` and `Packages` in its Project window. The other folders are on disk, in File Explorer.

## In the build folder

**Open Build Folder**, beside the TubeKit window's **Output** heading, opens it in File Explorer. TubeKit writes it again at every build, so
change nothing in it: change the profile and the items in Unity.

```text
C:\RailKit\TubeKitBuild\RailKit\
  build.log                      the profile, each step, and everything the tools printed. Attach it to a bug report
  tubekit.json                   the mod's names and settings, written from the profile
  items\                         the item package: your items as the game reads them
  src\                           the mod's code, written by TubeKit
  build\RailKit.dll              the mod, from Build and from Build and Install
  dist\yourname-Rail_Kit-1.0.0.zip   the zip for players, from Make Zip
  selftest_out\items\            Test in Game's results, its pictures, and the game's log of the test
```

## In a code project

A mod written in C#, made from TubeKit's template:

```text
C:\MyMod\
  tubekit.json                   the mod's name, GUID, version, author, and where RETUBED is
  build.cmd                      builds the mod and installs it into RETUBED
  test.cmd                       runs the mod's test in the game on the desktop
  package.cmd                    makes the zip for players
  tools.cmd                      runs any of TubeKit's tools on this project
  src\MyMod.cs                   the mod's code
  src\SelfTestMyMod.cs           the mod's test, left out of the players' build
  build\MyMod.dll                the developer build, from build.cmd
  build\release\MyMod.dll        the players' build, from package.cmd
  dist\yourname-My_Mod-1.0.0.zip     the zip for players
  selftest_out\                  the test's results, pictures, and logs
```

## Outside a project

TubeKit's tools `tubekit.py content`, run by hand, and `tubekit.py templates` and `tubekit.py hands`, run outside a
Unity project, write into your user folder:
`%USERPROFILE%\TubeKit\content`, `templates`, and `hands`, one folder per RETUBED version and game build, such as
`0.2.20_v200599`. Like the files in `UserSettings`, they describe your own game and stay on your PC.

## Next

- [Your first mod, start to finish](start-first-mod.md): the build folder and the plugins folder in use.
- [A tour of the TubeKit window](start-tubekit-window.md): the buttons that write these folders.
- RETUBED's [modding guide](https://github.com/TimBuckrue/RETUBED/blob/main/docs/MODDING.md): the console window and
  the logs in detail.
