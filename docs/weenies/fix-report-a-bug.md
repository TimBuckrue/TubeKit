# Report a bug

The files to attach and where to send them.

A bug is TubeKit doing something its pages say it does not, or not doing what they say it does. Before you report,
check that it is TubeKit's: the pages of [When something goes wrong](README.md#when-something-goes-wrong) cover what
your mod can fix itself.

## First, narrow it down

1. Update RETUBED and TubeKit to their newest releases, and try again.
2. Try with your mod alone: on the Mods page, turn every other mod off. A bug that goes away was another mod's.
3. Try it with **Test in Game**, or `test.cmd`: the test runs with only TubeKit and your mod, in a save folder of its
   own. A bug the test shows is one anyone can see again.

## What to attach

| File | Where it is | What it shows |
| --- | --- | --- |
| `LogOutput.log` | `C:\RETUBED\recompdata\mods\BepInEx\LogOutput.log`, right after the game showed the bug | TubeKit's and your mod's lines, and the game's errors. It holds the last start only: copy it before you start the game again. |
| `build.log` | In Unity: the build folder, `C:\RailKit\TubeKitBuild\RailKit\build.log`. **Open Build Folder** opens it | The profile, each step, and everything TubeKit's tools printed. |
| The Output | The TubeKit window: **Copy**, then paste it into your report | What the last step said. |
| The test's folder, zipped | `C:\RailKit\TubeKitBuild\RailKit\selftest_out\items`, or `selftest_out` of a code project | The results, the pictures, and the game's log of the test. |
| The game's own log | The newest file in `C:\RETUBED\recompdata\logs\game` | When the game itself crashed or froze. |

Leave out of your report what is not yours to share:

- Nothing from `UserSettings\TubeKit` of your Unity project: the content list, the template sheets, and the hand
  sheet describe the game, read from your copy of it.
- No first-game mod of someone else, and nothing of the game's files.

Look through the logs before you attach them: they may hold your folders' names, such as your Windows user name. Replace
it, or leave the file out and copy the lines that matter.

## Where to send it

- **TubeKit's bugs**: to the place the notes of your TubeKit release name. Each release's notes say where TubeKit's
  bugs are reported.
- **RETUBED's bugs**, such as the Mods page or the game itself without mods: RETUBED's
  [issues page](https://github.com/TimBuckrue/RETUBED/issues). Turn mods off and check again before you report there.
- **Another mod's bugs** go to its author.

## What to write

- What you did, step by step, so someone else can do it again.
- What you expected, and what happened instead.
- The versions: RETUBED, TubeKit, and the game build. TubeKit's first line in `LogOutput.log` has all three, such as
  `TubeKit 1.1.0 for game build v200599: RETUBED 0.2.20, game build v200599, Unity 6000.3.3f1`.
- For a bug in Unity: the TubeKit window's Output, and a picture of the window when it helps.

## Next

- [My mod does not load](fix-mod-does-not-load.md): the log in detail.
- [Where everything goes](start-where-files-go.md): every file and folder named here.
