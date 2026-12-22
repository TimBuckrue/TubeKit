# The build fails

Every build and zip message, and what to do.

In Unity, the messages are in the TubeKit window's Output and its **Problems**. In a code project, they are the lines
that `build.cmd`, `package.cmd`, or `test.cmd` print. Find the line you see in the tables below. Its words may hold
your own folders, names, and numbers where the tables show `...`.

## Before the build starts

| You see | Do this |
| --- | --- |
| `Build stopped: 1 error. Fix them and try again.`, or the same with `Build and Install`, `Make Zip`, or `Test in Game` | The checks found errors. **Problems** lists them: click a line to select what it is about, or press the button on it that fixes it. See [Unity says something is wrong](fix-unity-messages.md). |
| A box that names the step and says how many warnings there are, with **Continue** and **Cancel** | Read the warnings under **Problems**. **Continue** builds all the same. |
| `Choose the RETUBED folder in the TubeKit window.` | Press **Choose...** on the checklist's first line, and pick the folder with `RETUBED.exe`. |
| `TubeKit is not installed in RETUBED. Install it on the Mods page.` | Install TubeKit's zip on RETUBED's Mods page. See [Turn mods on and install TubeKit](start-install-tubekit.md). |
| `RETUBED's Python is missing in ... Update RETUBED.` | Update RETUBED. |
| `TubeKit's tools were not found. Install TubeKit on RETUBED's Mods page, then try again.` from a `.cmd` file | The same: install TubeKit, then run it again. |
| `Stopped: Unity reloaded its scripts.` | Unity compiled scripts while the step ran. Press the button again. |

## RETUBED and the game

| You see | Do this |
| --- | --- |
| `The game from C:\RETUBED is running (process ...). Close it, then install again.`, or `then run the test again.` | Close the game. RETUBED's own window may stay open. Then press the button again. |
| `BepInEx is not in C:\RETUBED. Turn mods on in RETUBED's Mods page, then try again.`, or with `yet` after the folder | Check **Mods on** on the Mods page, and wait for its download to end. |
| `The game is not set up in C:\RETUBED yet. Start RETUBED and press Set Up first.` | Set the game up in RETUBED once, as for playing. |
| `C:\RETUBED has no compiler (app\tools\roslyn and app\dotnet). Update RETUBED.` | Update RETUBED. |
| `... is not a RETUBED folder (no app folder in it).` | Give the RETUBED folder, the one with `RETUBED.exe`: in Unity with **Choose...**, in code as `retubed` in `tubekit.json`. |
| `RETUBED is setting up the game in another window. Run the test when it is done.` | Wait for RETUBED's set-up to end. |

## Installing

| You see | Do this |
| --- | --- |
| `Another copy of this mod is installed (...). BepInEx would load both. Uninstall it on the Mods page, then install again.` | The mod's zip is installed too. On the Mods page, select that copy and press **Uninstall** beside it. |
| `TubeKit is not installed in C:\RETUBED. Install it on the Mods page, or the mod will not load.` | The mod was installed, but it needs TubeKit. Install TubeKit. |

## Compiling

| You see | Do this |
| --- | --- |
| A line with a file, a line number, and `error CS`, then `RailKit: the build failed (1 errors, 0 warnings).` | The C# compiler found a mistake in that line of code. In a code project, fix it there. In Unity with **Code** on **Generated**, TubeKit wrote the code: [report a bug](fix-report-a-bug.md). |
| `No .cs files in ...` | A code project needs its `.cs` files in `src`. |
| `TubeKit's build stopped with exit code 1. The output above says why.` | Read the lines above it in the Output. |
| `TubeKit's tools took too long and were stopped.` | Read the Output above it, and `build.log` in the build folder. Close other programs, then try again. |

## tubekit.json

A code project's `tubekit.json` is checked before every build. Each line names the field.

| You see | Do this |
| --- | --- |
| `tubekit.json: "guid" must be letters, digits, dots, hyphens, and underscores, such as "yourname.mymod".` | Fix `guid`. Never change it after a release. |
| `tubekit.json: "version" must be three numbers, such as "1.0.0".` | Fix `version`. |
| `tubekit.json: "author" is missing. The Mods page shows it.` | Add `author`. |
| `tubekit.json: "github" must be the repository as owner/repo, such as "yourname/MyMod", ...` | Write `github` as `owner/repo`, or take it out. |
| `No tubekit.json in ... or above it.` | Run the command in the project's folder. |

## Making the zip

Every refusal of **Make Zip** and `package.cmd` is one line, and the last says `Not packaged: N problem(s).`
[Make the players' zip](release-make-zip.md#what-it-refuses) lists them with what to do. Two more:

| You see | Do this |
| --- | --- |
| `... is older than ... Build it again.`, or `The DLL is version ..., tubekit.json says .... Build it again.` | Make the zip again: it builds first. |
| `The Mods page reads ... differently:` or `The Mods page shows the name "...", not "...".` | The test install read the zip another way than expected. Check **Mod Name** and **Author**, and [report a bug](fix-report-a-bug.md) when they are right. |

## Next

- [Unity says something is wrong](fix-unity-messages.md): the checks' messages in the TubeKit window and the inspectors.
- [tools\README.md](../../tools/README.md): every command, and its exit codes: 0 done, 1 failed or refused, 2 a set-up
  problem, such as no RETUBED or the game running.
