<!-- kind: tutorial -->
# A glove skin

Gloves of your own look on a game glove, worn on both hands.

![Both hands of the Rail Kit gloves in the game, a grid of four colors](img/item-glove-skin-in-game.jpg)

## What you will make

Gloves for **Rail Kit** made on the game's tactical gloves, `Gloves_Tactical_1`. The game's gloves do the work: the
hand's mesh, its bones, how the fingers move, and how the gloves are worn. You bring the texture. In the game the
gloves are in the VendO's Gloves folder, and the player puts them on in the wrist menu as the game's own gloves.

Four things to know before you paint:

- Both hands share one texture. The left hand is a mirror image of the right, so text or a logo in the texture reads
  mirrored on one hand.
- Your texture is the gloves' whole color. The game's colors of the template, such as the camouflage of a camo glove,
  are not drawn under it.
- You paint on the game glove's UV layout: where each part of the texture lands on the hand. TubeKit draws that layout
  from your own game as lines, for you to paint over.
- Paint a texture of your own. A texture painted over the game's own glove texture is the game's art, and you may not
  ship it.

## What you need

- [Make a Unity project for your mod](start-unity-project.md), done once. The project is open in Unity, and the
  TubeKit window shows **Rail Kit**.
- [Read the hands from your game](hand-read-hands.md), done once.
- A paint program that works with layers.
- The game closed.

## Steps

### Read the glove from your game

1. Read the tactical gloves into your project's hand sheet, in your project's folder:

   ```powershell
   cd C:\RailKit
   C:\RETUBED\app\python\python.exe C:\RETUBED\recompdata\mods\BepInEx\plugins\H3VR2-TubeKit\tools\tubekit.py hands --gloves Gloves_Tactical_1
   ```

   The game starts on the desktop and closes again. The last line ends `They describe your own game: keep them on
   your PC.`

### Make the gloves

2. Click an empty part of the Hierarchy, then choose **GameObject > TubeKit > Gloves**.

   The folder `Assets > Rail Kit > Items` has a new prefab, **Gloves**, selected, with a base map of colored squares
   beside it. Its **TubeKit Gloves** says **Template** `Gloves_Tactical_1`, and its **Hand Sheet** group draws both
   hands with the squares.

   ![The TubeKit Gloves inspector of the Rail Kit gloves, with Write UV Layout marked 1 and Base Map marked 2](img/item-glove-skin-inspector.png)

3. Press **Write UV Layout** (1 in the picture).

   A File Explorer window opens on `C:\RailKit\UserSettings\TubeKit`, which holds `UV Layout Gloves_Tactical_1.png`:
   the glove's UV layout as black lines on a clear background, 2048 x 2048. It is drawn from your own game, so it stays
   on your PC, out of the mod.

4. Open the layout in your paint program, and paint your texture on a layer of its own under the lines.

   The lines show where the palm, the back of the hand, and each finger land. Paint over the edges of each part a
   little, so no seam shows on the hand.

5. Hide the layer of lines, and save your texture as a PNG of the same size in your project, such as
   `Assets\Rail Kit\Textures\Gloves.png`.

   Unity's Project window shows **Gloves** in `Assets > Rail Kit > Textures`.

6. Drag the texture from the Project window onto **Base Map** (2 in the picture).

   The **Hand Sheet** group draws both hands with your texture. Drag in it to turn the hands. Leave **Normal Map**,
   **Packed Map**, **Tint**, and **Normal Strength** empty or off: the game's gloves keep theirs.

### List it and test it

7. On **TubeKit Item**, in the **VendO** group, set **Description** to `Work gloves for the Rail Kit.`

   The line under **Folders** says the gloves are listed in the game's Gloves folder.

8. Close the game, if it runs, and press **Test in Game**.

   The test spawns the gloves, puts them in the right glove slot, checks that both hands draw your texture, takes a
   picture of the hands, and takes the gloves off again.

## Check it worked

The Output has these lines among its checks:

```text
PASS Gloves: its pickup object spawns and is a wearable of the game
PASS Gloves: in the right glove slot
PASS Gloves: the left hand wears its skin
PASS Gloves: the right hand wears its skin
PASS Gloves: taken off, both hands are the game's again
```

The picture `items_Gloves_worn` shows the hands with your texture. In the game, the gloves are in the VendO under
**Wearables > Gloves**. Put them in a glove slot of the wrist menu: both hands wear them, in the Hub's mirror too, and
they stay on after a level change and after the game restarts.

## If it did not work

| You see | Do this |
| --- | --- |
| `The hand sheet has no model of Gloves_Tactical_1. Read it with: python tubekit.py hands --gloves Gloves_Tactical_1`, and **Write UV Layout** is gray | Do step 1 with the game closed, then select the prefab again. |
| The texture lands in the wrong place on the hand | Paint on the layout of the template you chose: a layout of another glove does not fit it. Write the layout again after you change **Template**. |
| Text reads backward on one hand | Both hands share one texture, and the left is a mirror image of the right. Keep text off the gloves, or make it read on the hand that matters. |

[Unity says something is wrong](fix-unity-messages.md) has the other messages.

## Next

- [The VendO entry](item-vendo-entry.md): the gloves' name, folder, and description in the VendO.
- [Gloves](../UNITY.md#gloves) in TubeKit for Unity's manual, and [Gloves](../ITEM_PACKAGE.md#gloves) in the item
  package format, for every field and check.
