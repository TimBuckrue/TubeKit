<!-- kind: tutorial -->
# Make the players' zip

Make Zip or package.cmd, and what they refuse.

## What you will make

`yourname-Rail_Kit-1.0.0.zip`, the one file players install on RETUBED's Mods page: the players' build of your mod,
its items, and a `manifest.json` that names it and says it needs TubeKit. TubeKit checks the zip before it hands it to
you, and installs it once into a folder of its own the way the Mods page does, to see that the Mods page lists it
right.

## What you need

- Your mod, built and tried: in Unity, [Your first mod, start to finish](start-first-mod.md), and in code, a project
  made from TubeKit's template.
- [Names and version numbers](release-versions.md), read: the zip carries your GUID and version.
- A **Description** on the profile, or `description` in `tubekit.json`: one sentence. The zip needs it.

## Steps

### In Unity

1. Select the profile, **Rail Kit**, and set **Version** to the version of this release, such as `1.0.0`.

   Under **Assembly Name**, the profile says the zip's name: "The zip is yourname-Rail_Kit-1.0.0.zip."

2. In the TubeKit window, press the small arrow beside the big button, and choose **Make Zip**.

   The big button says **Make Zip**. It keeps this choice until you choose another.

3. Press **Make Zip**.

   The Output fills with lines while TubeKit builds the players' build of the mod and checks it. A box asks first
   when the mod has warnings: read them under **Problems**, then press **Continue** or **Cancel**.

   ![The TubeKit window after Make Zip, with the arrow beside the big button marked 1, the line Last build marked 2, and the zip's path in the Output marked 3](img/release-make-zip-output.png)

4. Wait until the line under the buttons (2 in the picture) says `Last build`, the date and time, the seconds it took,
   and `zip made.`

   The Output ends with the zip's path (3 in the picture), the number of files in it, and its size:

   ```text
   C:\RailKit\TubeKitBuild\RailKit\dist\yourname-Rail_Kit-1.0.0.zip: 4 files, 0.01 MB unpacked, 0.00 MB
   Done.
   ```

   Your counts differ. The lines above it that start `Mods page:` are the test install: the last says how the Mods
   page lists your mod, such as `Mods page: listed as Rail Kit 1.0.0 by yourname, 4 files`.

5. Press **Open Build Folder**, beside the Output's heading, and open the folder `dist`.

   The zip is there. That file is what you share.

### In code

6. In your project's folder, set `version` in `tubekit.json`, then double-click `package.cmd`, or run it in a
   terminal there:

   ```powershell
   .\package.cmd
   ```

   It builds the players' build, checks it, and writes the zip into the project's `dist` folder. Its last line names
   the zip, as in step 4: `C:\MyMod\dist\yourname-My_Mod-1.0.0.zip:` and its files and size.

### What it refuses

When something is wrong, there is no zip. Each problem has one line, and the last line says
`Not packaged: N problem(s).` In Unity, the line under the buttons then says `failed at Make Zip`, and the Output
adds `TubeKit's package stopped with exit code 1. The output above says why.`

| A line like | Do this |
| --- | --- |
| `The DLL has no description (AssemblyDescription). The Mods page shows it.` | Write one sentence in **Description**, or `description` in `tubekit.json`. |
| `The namespace "..." (by default the author) breaks the Mods page's rule: letters, digits, and underscores.` | Use letters, digits, and underscores in **Author**, or set **Zip Namespace**. |
| `The version "..." must be x.y.z.` | Give **Version** three numbers, such as `1.0.0`. |
| `tubekit.json asks for TubeKit ..., newer than the TubeKit it was built against (...).` | Lower **TubeKit Version** to the TubeKit installed in RETUBED, or install the newer TubeKit. |
| `items/tubekit.origin.json: It holds content converted from ..., which is not the mod author's own.` | Converted items that are not marked as yours. See [Whose work you may ship](convert-whose-work.md). |
| `...: build leftovers and cache files never ship.` | A file from a `cache`, `obj`, `bin`, or `selftest_out` folder is in the mod's files. Take it out of **Extra Files**, or `package.files` in `tubekit.json`. |
| `...: a file of the game, of BepInEx, of RETUBED, or TubeKit itself. A mod never ships those.` | Take the file out. A mod ships only its own files. |
| `...: a template sheet. It describes your own game, so it never ships.`, or the same with `a hand sheet file` | Take the file out of **Extra Files**. The sheets stay on your PC. |
| `The DLL uses the first game's code (FistVR). It cannot run in H3VR2.` | Remove the code that uses the first game's classes. |
| `The zip would hold ... files. The Mods page takes at most 5000.`, or a file over 512 MB, or more than 1 GB in all | Ship less. |

## Check it worked

- The line under the buttons ends `zip made.`, or `package.cmd` ends with the zip's path and size.
- The zip is in `dist`. It holds `manifest.json`, `RailKit.dll`, the folder `items`, and `README.md`.
- Installed on the Mods page of your own RETUBED, it shows **Rail Kit** with its version and your name, and no
  problem in its row. Uninstall the copy that **Build and Install** put there first, or the page says the mod is
  installed twice.

## If it did not work

| You see | Do this |
| --- | --- |
| The warning `No zip can be made with the name "...". Use only the letters A to Z, digits, and spaces in it.` | Change **Mod Name** to letters A to Z, digits, and spaces. |
| `Make Zip stopped: 1 error. Fix them and try again.` | The **Problems** list says what is wrong. Fix it, then press **Make Zip** again. |
| `This RETUBED has no Mods page code` in the Output | The zip was made but not test-installed. Update RETUBED to 0.2.14 or newer for that check. |

[The build fails](fix-build-fails.md) has every message of the build and the zip.

A mod with an item **In The Hub And Facility**: tell your players in the release notes to turn on **Mod Items in Hub
and Facility** on the **TubeKit** page of the wrist menu's **RETUBED** tab and start the game again. Off, the item is in sandbox
VendOs only.

## Next

- [Share it on GitHub](release-github.md): put the zip where players find it.
- [When a player has no TubeKit](release-needs-tubekit.md): what to tell players.
- [release.md](../recipes/release.md): the zip's contents and every refusal, for a code project.
