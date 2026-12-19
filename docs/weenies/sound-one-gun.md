<!-- kind: tutorial -->
# A sound for one gun only

Your pistol fires with a shot of its own, and every other gun keeps the game's shot.

## What you will make

The pistol of **Rail Kit**, made in Unity on the game's G17Gen3, gets your WAV file as its shot. The game's own G17Gen3,
whose sounds your pistol borrows, keeps the game's shot, and so does every other gun. You set it up in the profile's
**Sound Replacements** list, with no code. The same works for any sound a gun plays: the slide, the trigger, the
magazine.

## What you need

- [Your first pistol](README.md#make-a-gun-a-magazine-or-a-round), built and installed: the pistol `Pistol` of
  **Rail Kit** in `C:\RailKit`. A gun of your own with another ID works the same: use its ID.
- TubeKit 0.5.0 or newer, installed on the Mods page, and the profile's **TubeKit Version** set to `0.5.0`.
- Your shot as a WAV file: 16-bit, 44100 or 48000 Hz, one channel (mono).
- The game closed.

## Steps

1. In the TubeKit window, press **Refresh** on the line **Game content list**, then **Refresh** in the box that asks.

   The game starts on the desktop with its sound on, lists its content and its sounds, and closes. The line shows the
   count again when it is done.

2. Drag your WAV file from File Explorer into the Project window, into `Assets/Rail Kit`, and name it `shot`.

   The Project window shows `shot` with a sound icon.

3. Select the profile `Rail Kit` in the Project window, and find **Sound Replacements** in the Inspector.

   ![The Rail Kit profile in the Inspector, with the Sound Replacements list marked 1, the Sound search button marked 2, Clips marked 3, and the Items search button marked 4](img/sound-one-gun-list.png)

   Press **+** under **Sound Replacements** (1 in the picture). A new replacement shows its fields: **Sound**,
   **Clips**, **Items**, **Mode**, **Loop**, and the rest.

4. Press the search button beside **Sound** (2 in the picture), type a word of the sound you want, such as `pistol`,
   and choose the pistol's shot.

   The list shows each of the game's sounds with its length and the game's sound sets that use it. When the list does
   not make the shot clear, find its name with [Find a sound's name](sound-find-names.md) and type it into **Sound**.

5. Under **Clips** (3 in the picture), press **+**, and drag `shot` from the Project window onto the new line.

   More clips are picked at random, so the shots do not all sound the same.

6. Press the search button beside **Items** (4 in the picture), and choose `own:Pistol` at the top of the list.

   **Items** says `own:Pistol`. The replacement is kept to your pistol: every other gun that plays this sound keeps
   the game's.

7. In the TubeKit window, press **Build and Install**.

   The Output ends with the mod installed. The Problems list names nothing about the sound replacement.

8. Start RETUBED, press **Play**, and fire your pistol in the Indoor Range. Then spawn the game's G17Gen3 and fire it.

   Your pistol fires with your shot. The G17Gen3 fires with the game's.

## Check it worked

`C:\RETUBED\recompdata\mods\BepInEx\LogOutput.log` has the line `items/sounds.json: 1 of 1 sound replacements
registered.` under `Rail Kit`, and no warning that names your sound.

## If it did not work

| You see | Do this |
| --- | --- |
| The search button beside **Sound** is gray | The game content list has no sounds. Refresh it as in step 1, with TubeKit 0.5.0 or newer installed. |
| Every gun plays your shot | **Items** is empty. Choose `own:Pistol` as in step 6. |
| A warning `the sound event:/... is not replaced` in the log | The name is not the game's. Choose it again from the search list, or copy it from your log as [Find a sound's name](sound-find-names.md) shows. |

## Next

- [Replace a game sound](sound-replace.md): a sound everywhere, in a mod made without Unity.
- [Sounds of the game replaced](../UNITY.md#sounds-of-the-game-replaced) in TubeKit for Unity's manual: every field of
  the list.
- [Replacing the game's sounds](../SOUNDS.md): what can and cannot be replaced, and how a replacement plays.
- [Sounds](item-sounds.md): the sounds your own items play when they hit something or click onto a rail.
