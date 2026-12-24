<!-- kind: tutorial -->
# Turn mods on and install TubeKit

Mods on in RETUBED, and TubeKit's zip installed on the Mods page.

## What you will make

RETUBED with mods on and TubeKit installed, and a line in the game's log that says TubeKit started. You do this
once. Every mod you make, and every mod of others that needs TubeKit, uses this copy.

## What you need

- RETUBED 0.2.20, set up once, in `C:\RETUBED` or a folder of your own. See [What you need](start-what-you-need.md).
- For steps 7 to 9: your headset and its VR app running, as for playing. Without a headset, stop after step 6: the
  row on the Mods page is your check.

## Steps

1. Start RETUBED: double-click `RETUBED.exe` in `C:\RETUBED`.

   The RETUBED window opens.

2. Press **Mods** at the bottom of the RETUBED window.

   The Mods page opens. It lists the installed mods. With none installed, the list says `No mods installed.`

   ![RETUBED's Mods page with the Mods on box marked 1 and the Install from PC button marked 2](img/start-install-tubekit-mods-on.png)

3. Check **Mods on** at the top of the page (1 in the picture).

   The first time, RETUBED downloads BepInEx, the program that loads mods, and checks the file. Wait until the page
   says nothing more about the download. Mods stay on until you uncheck the box.

4. Download `H3VR2-TubeKit-1.2.1.zip` from the newest release on
   [TubeKit's release page](https://github.com/TimBuckrue/TubeKit/releases).

   The zip is in your Downloads folder. Leave it zipped: the Mods page installs the zip itself.

5. Drag the zip from your Downloads folder and drop it on the Mods page. Or press **Install from PC** (2 in the
   picture), choose the zip, and press **Open**.

   ![RETUBED's Mods page with TubeKit's row marked 1](img/start-install-tubekit-installed.png)

   TubeKit has a row in the list, with its version, 1.2.1 (1 in the picture). No problem is written in the row.

6. Look in `C:\RETUBED\recompdata\mods\BepInEx\plugins\H3VR2-TubeKit` with Windows' File Explorer.

   It holds `TubeKit.dll` and the folders `tools`, `template`, `docs`, `unity`, and `python`. These are TubeKit's
   tools and TubeKit for Unity, which the next pages use.

7. Press **Play** and wait for the Hub, the game's home level.

   The game starts with mods. A second window, BepInEx's console, opens beside it and shows the log as the game runs.

8. Close the game.

   The console window closes with it.

9. Open `C:\RETUBED\recompdata\mods\BepInEx\LogOutput.log` with Notepad, and find the line with `TubeKit 1.2.1`.

   ```text
   [Info   :   TubeKit] TubeKit 1.2.1 for game build v200599: RETUBED 0.2.20, game build v200599, Unity 6000.3.3f1
   ```

   `LogOutput.log` is BepInEx's log of the last start of the game. Every mod writes its lines there.

## Check it worked

- The Mods page lists TubeKit 1.2.1, with no problem written in its row.
- `C:\RETUBED\recompdata\mods\BepInEx\plugins\H3VR2-TubeKit\tools\tubekit.py` exists.
- After a start of the game, `LogOutput.log` has the line of step 9.

## If it did not work

| You see | Do this |
| --- | --- |
| No `BepInEx` folder in `C:\RETUBED\recompdata\mods`, or no TubeKit line in `LogOutput.log` | Check **Mods on** on the Mods page, and wait for the download to end. Then press **Play** again. |
| TubeKit's row has a problem written in it | Do what the row says. A row that asks for a newer RETUBED needs RETUBED updated first. |
| `LogOutput.log` has `TubeKit 1.2.1 was made for game build ...` with another build after `This is` | Your RETUBED runs another game build than TubeKit 1.2.1 is made for. Update RETUBED, or use the TubeKit made for your game build. |

## Next

- [Install Unity](start-install-unity.md): for items, guns, and hand shapes.
- [Where everything goes](start-where-files-go.md): every folder TubeKit uses.
- RETUBED's [Mods page guide](https://github.com/TimBuckrue/RETUBED/blob/main/docs/MODS.md): every button of the
  Mods page.
