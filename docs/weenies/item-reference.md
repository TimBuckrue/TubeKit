<!-- kind: tutorial -->
# Put a game item beside your model

One of the game's own items drawn in the Scene view beside your model, to compare its size, its shape, and where its
parts sit. It is your own view: nothing of it goes into your mod.

![The Scene view with the Rail Kit pistol and the game's M1911A1 drawn see-through over it](img/item-reference-scene.png)

## What you will make

A reference: the game's M1911A1 drawn over the **Rail Kit** pistol, to check that the pistol is the size of a real
one. The reference holds only the game item's name. Its model is drawn from the item sheet that **Read Item** reads
from your own game into your project's `UserSettings` folder, and the mod leaves the reference out with everything
under it.

## What you need

- [Your first pistol](gun-first-pistol.md), done once.
- The game closed.

## Steps

### Add the reference

1. Double-click the **Pistol** prefab, then choose **GameObject > TubeKit > Reference Item**.

   **Pistol** has a new child, **Reference**, selected. Its **TubeKit Reference** says
   `Choose a game item to draw here.`

   ![The TubeKit Reference inspector with Item marked 1, See Through marked 2, and Read Item marked 3](img/item-reference-inspector.png)

2. Press the search button beside **Item** (1 in the picture), type `M1911`, and choose `M1911A1`.

   The line under it says `No sheet of M1911A1 yet. Read Item draws its model.`

3. Press **Read Item** (3 in the picture), then **Read Item** in the box that asks.

   The game starts on the desktop and closes again. The Scene view draws the M1911A1 at **Reference**, and the line
   says `Drawn as M1911A1, from its item sheet.`

### Place it

4. Move **Reference** with Unity's Move tool until the M1911A1 lies over your pistol, its slide on your slide and its
   grip on your grip. Turn it with the Rotate tool if your model is turned.

   The game item's root sits at the GameObject. Its scale is always the game's.

5. Check **See Through** (2 in the picture) to draw it faint, so your model shows inside it.

6. Close prefab mode with the arrow at the top of the Hierarchy, and **Save** when Unity asks.

## Check it worked

- The Scene view draws the M1911A1 at **Reference** whenever the prefab is open, or the scene with it is.
- **Problems** in the TubeKit window says `The reference M1911A1 is left out of the mod.` as a note, and nothing else
  about it. Your mod builds as it did without the reference, on any PC, with the item sheet there or not.

## If it did not work

| You see | Do this |
| --- | --- |
| `No sheet of ... yet. Read Item draws its model.` | Do step 3 with the game closed. |
| `The reference is not tagged EditorOnly. ...` | Press **Tag It EditorOnly**. The mod leaves the reference out either way, but Unity's own builds keep an object that is not tagged. |
| Nothing is drawn, and the line says it is drawn | The Scene view draws a reference only while its GameObject is switched on. Check its box at the top of the Inspector. |

[Unity says something is wrong](fix-unity-messages.md) has the other messages.

## Next

- [Use a game part in your item](item-game-part.md): a part of a game item drawn by your item, in the game too.
- [Parts and points](gun-parts-and-points.md): the template's places and turns, with their numbers.
