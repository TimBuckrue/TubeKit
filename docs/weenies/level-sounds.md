<!-- kind: tutorial -->
# Sounds of your level

A hum that plays from the start, and an alarm that sounds on a signal: Unity's own Audio Source, played by the game's
sound system.

## What you will make

A speaker that loops an alarm sound when the alarm of [Doors, buttons, and signals](level-signals.md) goes off. The
game plays a level's sounds under its own sound effects volume, so the player's volume settings govern them, and the
pause menu pauses them.

## What you need

- [Your first level](level-first.md), done: a level scene open in Unity.
- A sound saved as a `.wav` or `.ogg` file. Drag it into your mod's folder in the Project window.
- The game closed.

## Steps

1. In the Hierarchy, right-click an empty spot, choose **Create Empty**, and name it `Speaker`. Move it to where the
   sound comes from.

2. With `Speaker` selected, press **Add Component** and add **Audio Source**.

   ![The Audio Source inspector of the speaker: Audio Generator with the clip Alarm marked 1, Play On Awake cleared and Loop checked marked 2, Spatial Blend at 3D marked 3, and the 3D Sound Settings group marked 4](img/level-sounds-audio-source.png)

   Drag your sound onto its **Audio Generator** (1 in the picture).

3. Clear **Play On Awake**, so it waits for its signal, and check **Loop** (2 in the picture).

4. Set **Spatial Blend** (3 in the picture) to `1` (3D), so the sound comes from the speaker and fades with distance.
   Open **3D Sound Settings** (4 in the picture), and set **Min Distance** to `2` and **Max Distance** to `40`.

5. Add a **TubeKit On Signal** to `Speaker`. Set **Signal** to `alarm` and **Do** to `Play Sound`.

6. Press **Check** on the TubeKit Level.

   No problem about the speaker. A setting the game does not play is named in one note, such as `The game plays the
   Audio Source on Speaker without its custom rolloff (it fades as Logarithmic).`

## Check it worked

Test the level in the game and cross the alarm's line: the alarm sounds from the speaker and keeps sounding. Turn
down the sound effects volume in the game's settings: the alarm gets quieter with the game's own sounds.

## What the game plays of an Audio Source

| Setting | In the game |
| --- | --- |
| **Audio Generator** | A `.wav` or `.ogg` file. Another format, or a generator that is not a file, is an error: save it as `.wav` or `.ogg` |
| **Play On Awake** | Plays when the level loads, and again whenever its object is shown. It stops when its object is hidden |
| **Loop**, **Volume** | Played |
| **Pitch** | `0.1` to `3`. The game's slow motion does not change it |
| **Spatial Blend** | `0` is the same everywhere, `1` comes from the object |
| **Min Distance**, **Max Distance**, **Volume Rolloff** | Played, Logarithmic or Linear. Custom Rolloff fades as Logarithmic |
| **Spread** | Played |
| **Output** (a mixer group), **Reverb Zone Mix**, **Spatialize**, Doppler, and audio filters | Not played, with a note |

The game adds no reverb or echo of the room to a level's own sounds: bake the room's sound into the file. A level has
at most 64 sounds of its own. Long files, above 20 seconds or 4 MB, are streamed as the game plays them.

To set the gunshot tail, the reverb, and the ambience of the whole level, see [Sound, draw distance, and the pause
menu](level-sound-and-distance.md).

## If it did not work

| You see | Do this |
| --- | --- |
| `The clip Alarm of Speaker is a .mp3 file. The game plays .wav and .ogg files: save it as .wav or .ogg.` | Save the sound as `.wav` or `.ogg` in a sound editor, and set the new file on **Audio Generator**. |
| `The Audio Source on Speaker has no clip, so it is left out. Set its Audio Generator to a .wav or .ogg clip.` | Drag a `.wav` or `.ogg` file onto **Audio Generator**. |
| The game is silent where the speaker stands | Check that the game's sound effects volume is up, and that the speaker's object is shown when it should play. |

## Next

- [Decals](level-decals.md): signs, stains, and paths on your floors and walls.
- [Doors, buttons, and signals](level-signals.md): the triggers that play a sound.
- [The level's checks and their fixes](level-checks.md): every message about sounds.
- [Sounds of a level](../UNITY.md#moving-parts-signals-and-sounds) in TubeKit for Unity's manual.
