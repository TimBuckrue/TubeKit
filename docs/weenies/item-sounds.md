# Sounds

The sounds your own items play: when they hit something, when they click onto a rail or come off it, and when their
switch flips.

These are the sounds of items you make in Unity. To change the sounds of the game's own items, or the sounds your gun
borrows from its template, see [Replace a game sound](sound-replace.md) and [A sound for one gun only](sound-one-gun.md).

## The fields

| Where | Field | When it plays |
| --- | --- | --- |
| TubeKit Item, its **Sounds** group | **Impact Sound** | The item hits something at 1 meter a second or faster. A harder hit plays it louder. It plays in place of the game's impact. Empty: the item lands with the game's sound of the item its grab point copies, or of its template. |
| TubeKit Item, its **Sounds** group, on an attachment | **Attach Sound**, **Detach Sound** | The item goes onto a mount, or comes off it. On a prop they are left out, with a warning in the Problems list. |
| TubeKit Toggle | **Sound On**, **Sound Off** | The switch turns on, or off. |

Drag a sound from the Project window onto the field. Leave a field empty for no sound.

A gun, a magazine, or a round plays its template's sounds: its shot, its slide, its magazine, and its landing unless
**Impact Sound** is set. A prop or an attachment that a hand holds lands, goes into a pocket, and comes out of it with
the sounds of the game item its grab point copies. A rail attachment clicks onto a rail with the rail clicks of the
game item named in **Rail Sounds From**.

## The sound files

- A `.wav` file in your project is shipped as it is.
- Any other sound, such as an `.mp3` or `.ogg`, is turned into a WAV file at the build. Unity must let TubeKit read its
  samples: select the sound in the Project window, set **Load Type** to **Decompress On Load** in the Inspector, and
  press **Apply**. When it is not set, the Problems list says so.
- Short sounds, under a second or two, suit these fields. One channel (mono) is placed best in the world.

## How they play

Your items' sounds play where the item is, quieter with distance, at the volume of the file. They do not follow the
game's sound effects volume setting. Keep them at a sensible volume in the file.

## Next

- [Replace a game sound](sound-replace.md): the game's own sounds replaced by yours.
- [Sounds](../UNITY.md#sounds) in TubeKit for Unity's manual: the same fields, in the reference.
