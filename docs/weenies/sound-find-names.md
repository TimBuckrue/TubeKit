<!-- kind: tutorial -->
# Find a sound's name

The name of the game sound you want to replace, written into the log as the game plays it.

## What you will make

A list of the sounds the game played while you tried something, each with its name and the item it played on, in
`LogOutput.log`. You copy one name from it into your `sounds.json` on the next page. The switch that writes the list
stays on your PC: players never see it.

## What you need

- [Turn mods on and install TubeKit](start-install-tubekit.md), done once, with a TubeKit that replaces sounds (1.0.0
  or newer).
- The game started once with that TubeKit, so its settings file has the `[Sounds]` section.
- The game closed.
- Your headset, to do the thing whose sound you want: fire the gun, drop the can, press the button.

## Steps

1. Open `C:\RETUBED\recompdata\mods\BepInEx\config\retubed.tubekit.cfg` with Notepad.

   It is TubeKit's settings file. It has a section `[Sounds]` with the line `LogSoundNames = false`.

2. Change that line to `LogSoundNames = true`, and save the file.

   ```text
   [Sounds]
   LogSoundNames = true
   ```

3. Start RETUBED and press **Play**. In the game, do the thing whose sound you want, once, and little else. To find a
   gun's shot, spawn the gun in the Indoor Range and fire it once.

   The game plays as always. TubeKit only writes down each sound the first time it plays.

4. Close the game.

5. Open `C:\RETUBED\recompdata\mods\BepInEx\LogOutput.log` with Notepad, and search for `sound event:/`.

   Each sound has one line. The names below are made up for this page: yours are the game's own.

   ```text
   [Info   :   TubeKit] sounds: the name of every game sound goes to the log the first time it plays (Sounds.LogSoundNames)
   [Info   :   TubeKit] sound event:/Example/Pistol/Shot, on G17Gen3
   [Info   :   TubeKit] sound event:/Example/Pistol/SlideBack, on G17Gen3
   [Info   :   TubeKit] sound event:/Example/Impacts/Light, surface Metal
   ```

   `on` names the item the sound played on. `surface` names what an impact hit. A line with neither played on no item.

6. Find the line of the sound you want, and copy its name, from `event:/` to the comma.

   A gun plays several sounds for one shot: the shot, the slide or bolt, the case. The lines come in the order the
   sounds first played. Fire again with a sound in mind to tell them apart, or try each name on the next page.

7. When you have your names, set the line back to `LogSoundNames = false` and save the file.

   The game no longer writes the list.

## Check it worked

`LogOutput.log` has the line `sounds: the name of every game sound goes to the log the first time it plays`, and
lines that start `sound event:/` with the sounds you heard.

## If it did not work

| You see | Do this |
| --- | --- |
| No `[Sounds]` section in `retubed.tubekit.cfg` | Your TubeKit is older than 1.0.0, or the game has not started with it yet. Install the newest TubeKit, start the game once, close it, and look again. |
| No line starts with `sound event:/` | Check that the line says `true` and that you saved the file before starting the game. Then check that TubeKit's line `TubeKit 1.0.0` is in the log. |
| The line names a sound in braces, such as `sound {0123...}` | This game build does not name its sounds. Copy the whole ID with its braces: a replacement takes it in place of the name. |

## Next

- [Replace a game sound](sound-replace.md): use the name.
- [Finding a sound's name](../SOUNDS.md#find-a-sounds-name) in the reference: the list of every sound, and the same in code.
