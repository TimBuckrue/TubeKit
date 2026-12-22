# The pictures of TubeKit 4 Weenies

Every picture in `docs\weenies\img` is a shot in `shots.json`, taken and annotated by `shots.py`. Never by hand.

## Once, before the first run

- `C:\RETUBED` is a RETUBED folder with its game built, mods on, and TubeKit installed:

  ```powershell
  C:\RETUBED\app\python\python.exe -E -s C:\RETUBED\app\converter\recomp\release\gui.py mods on --data C:\RETUBED\recompdata
  C:\RETUBED\app\python\python.exe tools\tubekit.py kit-install --retubed C:\RETUBED --tubekit build\TubeKit.dll
  ```

  The first line is RETUBED's **Mods on** switch. It downloads BepInEx once. Pressing **Mods on** on RETUBED's Mods
  page does the same.
- Unity 6000.3.3f1 is installed, and `unity\DevProject` has been opened in it once. Unity and the game are closed.

## Retake every picture, in this order

```powershell
python tools\docs\shots.py unity --link --run
C:\RETUBED\app\python\python.exe tools\docs\shots.py game --retubed C:\RETUBED --run
C:\RETUBED\app\python\python.exe tools\docs\shots.py launcher --retubed C:\RETUBED --run
python tools\docs\shots.py annotate
python tools\docs\check_weenies.py
```

1. `unity` opens Unity on `unity\DevProject` with its UI scaling at 150 percent for this run only, takes every Unity
   shot, and closes Unity. `--link` makes the folder link `C:\RailKit` to the project once and opens it through that,
   so the Output of the Build and Install shot shows `C:\RailKit`, as the pages do. That shot installs the example mod
   into `C:\RETUBED`, a test copy. It puts the scaling back afterwards. About 3 minutes. Its log is
   `tests\_out\docshots\unity\docshots.txt`: one line per shot, taken or failed and why.
2. `game` runs each suite of `tests\docs\shotmod` in the game on the desktop, one start of the game each. About 3 to
   6 minutes a suite.
3. `launcher` takes RETUBED's own window: each shot on a data folder of its own in `tests\_out\docshots\launcher`,
   made fresh and brought to its page's step with RETUBED's `gui.py` (`mods on`, `mods install`, the update settings,
   and GitHub faked for the update offer), never `C:\RETUBED\recompdata`. It installs TubeKit's zip, packed from
   `build\TubeKit.dll` (or `--tubekit`, `--tubekit-zip`), and the Rail Kit zip that the Unity shots' Make Zip leaves (or
   `--railkit-zip`), so it runs after `unity`. It refuses to start while a RETUBED game runs. About a minute.
4. `annotate` draws the callouts again on every picture taken, after a change to a shot's `annotate` in `shots.json`.
   `unity`, `game`, and `launcher` already annotate what they take.
5. `check_weenies.py` checks the pages and their pictures. Look at every new picture before it is committed.

Without `--run`, `unity`, `game`, and `launcher` print what they would do. `--only <id>,<id>` takes some shots only.

## Pages and files made from the code

- `gen_weenies_ref.py` writes the reference pages `ref-menus-windows.md`, `ref-components.md`, `ref-mod-profile.md`,
  `ref-tubekit-json.md`, and `ref-commands.md` from TubeKit's code. Run it after a change to a menu, a component, a
  tooltip, an inspector's label, `tools\tk\project.py`, or `tubekit.py`'s help. A new menu item needs its line in its
  `MENU_TEXT` first. `tests\docs\test_weenies_tools.py` fails while a page is out of date.
- `tests\docs\make_docs_levels.py` writes the docs level Yard for the game pictures of the level pages, in
  `tests\docs\shotmod\items\yard` and `yard_dusk`. After the Unity shots, run it once with
  `--picture unity\DevProject\Assets\_TkDocs\Rail Kit\Levels\Level Picture.png`, so the level's tile in the game shows
  the picture Take Picture drew.
