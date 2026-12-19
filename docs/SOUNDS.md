# Replacing the game's sounds

A mod replaces a sound of the game with sound files of its own: everywhere, or only on some items, in some levels, on
some surfaces, or for one voice line. A gun of the mod's own can have a shot of its own while every other gun keeps the
game's. No code is needed: a file named `sounds.json` in the mod says what to replace. Code can do the same with
`mod.Sounds` (see [sound-replacement.md](recipes/sound-replacement.md)).

This page is the reference. The beginner's pages are [Replace a game sound](weenies/sound-replace.md) and
[A sound for one gun only](weenies/sound-one-gun.md).

## Where the file goes

TubeKit reads a `sounds.json` by itself when the mod registers, in one of two places:

| Place | For |
| --- | --- |
| In the mod's `items` folder, as `items/sounds.json` | A mod made in Unity: the profile's **Sound Replacements** list writes it at every build, with the sound files in `items/sounds`. See [Sounds of the game replaced](UNITY.md#sounds-of-the-game-replaced). A code project whose `tubekit.json` ships an `items` folder: `tubekit.py new <folder> --sounds` makes one ready. |
| Beside the mod's DLL | Any mod that ships the file there, such as one that lists it in a Unity profile's **Extra Files**. |

A file elsewhere is read with `mod.Sounds.LoadFile("<path>")`. The paths in a `sounds.json` are relative to its own
folder. TubeKit reads only a file whose `format` is `tubekit.sounds`: another file named `sounds.json` is left alone.

One line in the mod's log says how many replacements were registered:

```text
[Info   :    My Mod] items/sounds.json: 2 of 2 sound replacements registered.
```

## Find a sound's name

Every sound has a name that starts with `event:/`. Three ways to find the one you want:

1. **The sound names switch.** Set `LogSoundNames = true` in the `[Sounds]` section of TubeKit's config,
   `BepInEx\config\retubed.tubekit.cfg`, and start the game. Each sound is written to `BepInEx\LogOutput.log` the first
   time it plays, with the item it plays on, the surface an impact hit, and a voice line's key:

   ```text
   [Info   :   TubeKit] sound event:/Example/Pistol/Shot, on G17Gen3
   [Info   :   TubeKit] sound event:/Example/Impacts/Light, surface Metal
   [Info   :   TubeKit] sound event:/Example/Voice/Alert, line Alert_03
   ```

   The names above are made up for this page. Take yours from your own log. Do the thing whose sound you want (fire
   the gun, drop the item), then look for its line. "on" gives the item exactly as `items` names it. Set the switch
   back to `false` when you are done: it costs a little on every sound.

2. **The list of every sound.** `tubekit.py content --sounds` starts the game with sound and writes `sounds.md` beside
   the other content pages: every sound's name, its length, whether it loops, whether it is placed in the world, and
   the game's sound sets that use it. It lists music and ambience too, which cannot be replaced. In Unity, **Refresh**
   of the game content list does the same, and the **Sound** field of a sound replacement searches the list.

3. **In code.** `TubeSounds.Recording = true` remembers every sound heard, and `TubeSounds.Heard` lists them with their
   items. `TubeSounds.AllNames()` lists every name.

A game build that does not name its sounds gives an ID in braces in place of the name, such as
`{01234567-89ab-cdef-0123-456789abcdef}`. A replacement takes either.

## The file

```json
{
  "format": "tubekit.sounds",
  "version": 1,
  "replace": [
    {
      "sound": "event:/Example/Pistol/Shot",
      "files": ["sounds/shot1.wav", "sounds/shot2.wav", "sounds/shot3.wav"],
      "items": ["own:MyPistol"],
      "volume": [0.9, 1.0],
      "pitch": [0.97, 1.03]
    },
    {
      "sound": "event:/Example/Impacts/Light",
      "files": ["sounds/clank.wav"],
      "surfaces": ["Metal"]
    },
    {
      "sound": "event:/Example/UI/Click",
      "mode": "mute",
      "levels": ["Sandbox_IndoorRange"]
    }
  ]
}
```

The first entry gives the mod's pistol a shot of its own, one of three files at random, a little louder or softer and
higher or lower each time. Every other gun keeps the game's shot. The second makes impacts on metal clank. The third
silences a sound in one level.

### The top level

| Field | Rule |
| --- | --- |
| `format` | Required. Exactly `"tubekit.sounds"`. |
| `version` | Required. A whole number, 1 or more. This TubeKit writes and reads 1. |
| `minReader` | A whole number, 1 or more. Default 1. A TubeKit older than it refuses the file: "this file needs a newer TubeKit". |
| `producer`, `note` | Text, for you. |
| `replace` | Required. A list of replacements. |

### A replacement

| Field | Rule |
| --- | --- |
| `sound` | Required. The game's sound: `event:/` and the rest, or its ID in braces. |
| `files` | Required unless `mode` is `mute`. One file or a list: `.wav` or `.ogg`, with forward slashes, from the folder of `sounds.json`, never leaving it. One is picked at random each time the sound plays, never the same one twice in a row when there are three or more. |
| `items` | Only on these items. `own:<id>` for an item of the mod's own, a game item's ID such as `G17Gen3`, or a content ID. Default: every item, and where no item is involved. |
| `levels` | Only in these levels: a level's ID such as `Sandbox_IndoorRange`, or its content ID. Default: every level. |
| `surfaces` | Only for impacts on these surfaces, such as `Metal` (`tubekit.py content` lists them as Sound surfaces). Default: every surface. |
| `line` | Only for this voice line, by its key as the sound names switch writes it. Default: every line. |
| `mode` | `replace` (the default) plays the files in place of the game's sound. `layer` plays both. `mute` plays nothing. |
| `volume` | 0 to 4, where 1 is the file as it is, or `[lowest, highest]` for a random volume each time. Default 1. |
| `pitch` | 0.25 to 4, where 1 is the file as it is, or `[lowest, highest]`. Default 1. A higher pitch also plays faster. |
| `loop` | `"auto"` (the default) loops when the game's sound loops, and plays once when it plays once. `true` always loops, `false` never does. |
| `minDistance`, `maxDistance` | In meters: full volume within the first, silent beyond the second. Default: the game's sound's own. |
| `priority` | A whole number. Default 0. See [Which replacement plays](#which-replacement-plays). |

A field this TubeKit does not know is ignored with a warning. A mistake in one replacement leaves only that one out,
with one error in the mod's log that names it, such as `replace[2]: the file "shot.mp3" must be a .wav or .ogg file.`
The game's own sound plays for it.

### Sound files

- WAV: PCM at 8, 16, 24, or 32 bits, or 32-bit float. 16-bit at 44100 or 48000 Hz is the safe choice.
- OGG: OGG Vorbis. Smaller, so use it for long sounds.
- One channel (mono) for a sound in the world. A stereo file plays, but is placed less well. The check notes it.
- A file of more than 4 MB, or longer than 20 seconds, is streamed from the disk as it plays. Shorter files are kept in
  memory from their first play.

## Which replacement plays

A replacement fits a sound when every scope it names fits: its items, its levels, its surfaces, and its line. Of those
that fit:

1. The one with more kinds of scope wins. An item's replacement beats one everywhere, and an item's replacement in one
   level beats an item's replacement everywhere.
2. Then the higher `priority`.
3. Then the one registered last.

Two mods that tie on both give one warning per session in TubeKit's log, which names both and the one used. A mod
switched off on the Mods page is not loaded, so its replacements are gone. A mod TubeKit turns off
(`TubeMod.Disable`) has its replacements switched off. When no replacement fits, the game's own sound plays unchanged.

## How a replacement plays

A replacement plays through the game's sound system, so it follows the game's own settings and mix:

- the game's sound effects volume setting, and its master volume. A voice line follows the game's dialog volume
  setting instead.
- the place of the game's sound: on the item as it moves, or where an impact happened.
- the game's distance: full volume within the game's sound's minimum distance, silent beyond its maximum, unless the
  replacement sets its own.
- the delay of sound over distance, as the game's own sounds have.
- walls between the sound and the player, which make it quieter and duller, as the game computes for its own sound.
- the game's pause: a replacement pauses with the game, unless the game's sound plays on while paused.
- the game's own code that stops, pauses, or waits for the sound: it does the same with the replacement. A looping
  replacement plays until the game stops its sound.

Not the same as the game's sound:

- **Direction.** The game places its own sounds with a 3D audio processor of its own. A replacement is placed by the
  sound system's standard 3D panning: left, right, near, and far are right, but the sense of above and behind is weaker.
- **Echo.** The game adds the room's echo to some sounds. A replacement has none. Put the echo you want in the file.
- **Variations.** One game sound can hold many variations that the game picks by what happens: a shot indoors or
  outdoors, a light or a hard impact, a surface. A replacement replaces all of them with its files. Scope it with
  `surfaces` or `levels`, or put the variations you want in `files`. An impact's replacement is louder for a harder
  impact, as the game says it hit.

## What cannot be replaced

- **Music.** The game plays it apart from its sound effects.
- **Ambience**: the background of each area, and sound sources placed in a level.
- **One sound of the pause menu**, which the game plays apart from the others.

Everything else goes through one place in the game, which TubeKit watches: guns and their parts, magazines, rounds,
attachments, grenades, explosions, impacts, bullet hits, the hands, the VendO and the other machines, buttons and menus,
doors, Sosigs, their voices, and the rest. `tubekit.py content --sounds` lists music and ambience too, but replacing
them does nothing.

What `items` can tell apart:

- A sound the game plays on an item: a gun's shot, its slide, trigger, and safety, a magazine, an attachment, a grenade,
  and so on. This is most sounds.
- A grab sound is played on the hand, and counts as on the item the hand holds.
- **No item** for sounds the game plays at a point: impacts of things that hit something, bullet hits, and most
  explosions. Scope these with `surfaces` or `levels`. A replacement with `items` never fits them.

The sound names switch shows which sounds have an item: their lines say "on".

## Check a file

```powershell
C:\RETUBED\app\python\python.exe C:\RETUBED\recompdata\mods\BepInEx\plugins\H3VR2-TubeKit\tools\tubekit.py sounds C:\MyMod\items\sounds.json
```

```text
1 of 1 sound replacement(s) can be used. Whether the game has each sound is checked in the game.
```

It gives every message TubeKit would give, the same words. Whether the game has a sound of that name is checked in the
game: a name it does not have makes one warning in the mod's log, such as
`the sound event:/Example/Pistol/Shoot is not replaced: this game build has no sound named event:/Example/Pistol/Shoot.`

## After a game update

A game update can rename or remove sounds. A replacement whose sound is gone makes one warning and does nothing. The
rest of the mod works. Find the new name with the sound names switch.

## In code

```csharp
// compile: page
var shot = new SoundReplacementDefinition { Sound = "event:/Example/Pistol/Shot", Volume = 0.9f, VolumeTo = 1f };
shot.Files.Add("sounds/shot1.wav");
shot.Items.Add("own:MyPistol");
SoundReplacement r = mod.Sounds.Replace(shot);
mod.Log.Info(r.ToString());      // its state: Waiting until the game's sound system is up
r.Enabled = false;               // the game's own sound again, until it is on again
```

The whole recipe is [sound-replacement.md](recipes/sound-replacement.md). The API is in
[reference/sounds.md](reference/sounds.md).
