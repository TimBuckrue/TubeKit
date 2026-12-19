<!-- kind: tutorial -->
# Replace a game sound

One of the game's sounds replaced everywhere by a sound file of your own, with no code.

## What you will make

A mod, **My Sounds** by `yourname`, that plays your WAV file wherever the game played its own sound. The mod is a
folder with a file named `sounds.json` that says which sound to replace and with what. TubeKit reads it by itself:
you write no code, and you need no Unity. The [next page](sound-one-gun.md) does the same in Unity, kept to one gun.

## What you need

- The name of the sound, from [Find a sound's name](sound-find-names.md). This page uses the made-up name
  `event:/Example/UI/Click`: use yours.
- Your sound as a WAV file: 16-bit, 44100 or 48000 Hz, one channel (mono) for a sound in the world. Most sound
  editors save this with **Export** or **Save As**. An OGG file works too.
- The game closed.

## Steps

1. Make the mod's folder from TubeKit's template, as a sound mod. Run, in PowerShell:

   ```powershell
   C:\RETUBED\app\python\python.exe C:\RETUBED\recompdata\mods\BepInEx\plugins\H3VR2-TubeKit\tools\tubekit.py new C:\MySounds --name "My Sounds" --author yourname --sounds
   ```

   ```text
   New sound mod My Sounds in C:\MySounds. Put your sound files in items\sounds, write items\sounds.json, then run build.cmd there.
   ```

   The folder holds the files every mod needs, and `items\sounds.json` with the folder `items\sounds` beside it. The
   template's code also adds a page with an **Enabled** switch to the game's ConfiguR app, as an example. It does not
   touch sounds: leave it.

2. Put your WAV file in `C:\MySounds\items\sounds` as `click.wav`.

3. Open `C:\MySounds\items\sounds.json` with Notepad. Make it this, with your sound's name, and save:

   ```json
   {
     "format": "tubekit.sounds",
     "version": 1,
     "replace": [
       { "sound": "event:/Example/UI/Click", "files": ["sounds/click.wav"] }
     ]
   }
   ```

   `sound` is the name from your log. `files` is your file, from the folder `sounds.json` is in, with `/`.

4. Check the file:

   ```powershell
   C:\RETUBED\app\python\python.exe C:\RETUBED\recompdata\mods\BepInEx\plugins\H3VR2-TubeKit\tools\tubekit.py sounds C:\MySounds\items\sounds.json
   ```

   ```text
   1 of 1 sound replacement(s) can be used. Whether the game has each sound is checked in the game.
   ```

   An `error:` line says what to fix, in the same words TubeKit uses in the game.

5. Double-click `C:\MySounds\build.cmd`.

   The last line says the mod was installed in `C:\RETUBED\recompdata\mods\BepInEx\plugins\MySounds`.

6. Start RETUBED, press **Play**, and do the thing that plays the sound.

   You hear your file where the game played its sound. It is as loud as the game's sound effects setting makes it,
   and it comes from where the game's sound came from.

## Check it worked

`C:\RETUBED\recompdata\mods\BepInEx\LogOutput.log` has the line

```text
[Info   : My Sounds] items/sounds.json: 1 of 1 sound replacements registered.
```

and no warning under `My Sounds` that names your sound. To give players your mod, double-click `package.cmd`: the zip
is in `C:\MySounds\dist`.

## If it did not work

| You see | Do this |
| --- | --- |
| A warning `the sound event:/... is not replaced: this game build has no sound named ...` | The name is not the game's. Copy it again from your log, from `event:/` to the comma, with no space at either end. |
| No line `items/sounds.json: ...` under `My Sounds` | Check that `tubekit.json` says `"items": "items"`, as `--sounds` wrote it, and that `items\sounds.json` is still there. |
| An error `the file "sounds/click.wav" cannot be played: ...` | Save the sound again as a plain 16-bit WAV, as the error says. |
| Your sound plays, but the game's plays too | Look for `"mode": "layer"` in the entry and take it out. Another mod may replace the same sound: its warning in the log names both mods. |

## Next

- [A sound for one gun only](sound-one-gun.md): the same, kept to one item.
- [Replacing the game's sounds](../SOUNDS.md): every field, several files at random, volume and pitch, mute, and what
  cannot be replaced.
- [Make the players' zip](README.md#release-your-mod): when your mod is ready.
