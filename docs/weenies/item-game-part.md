<!-- kind: tutorial -->
# Use a game part in your item

A part of one of the game's items, such as a slide or a whole magazine, drawn by an item of your own.

![A box of the Rail Kit with the slide of a Glock 17 on it, in the Indoor Range](img/item-game-part-in-game.jpg)

## What you will make

A prop for **Rail Kit**: a box with the slide of the game's Glock 17, `G17Gen3`, on top. Your mod holds only a
reference to the slide: the game's item and the part's path. The game supplies the slide's meshes and materials when it
runs, so nothing of the game is in your mod.

Four things to know first:

- The part draws, and nothing more. None of the game item's scripts come with it, so a slide on your box does not move.
- The part has the game's own look. A skin the player chose for the game's item does not show on it.
- Colliders are your own. With **Colliders** off, the default, the part is not felt: your item's own colliders are.
- An older TubeKit cannot draw a game part, so a mod with one needs TubeKit 1.2.0 or newer. TubeKit sets the mod's
  **TubeKit Version** for you.

## What you need

- [Make a Unity project for your mod](start-unity-project.md), done once. The project is open in Unity, and the
  TubeKit window shows **Rail Kit**.
- The game closed.

## Steps

### Make the box

1. Click an empty part of the Hierarchy, then choose **GameObject > TubeKit > Prop**.

   The folder `Assets > Rail Kit > Items` has a new prefab, **Prop**: a brown box named **Body**.

2. Double-click **Prop** in the Project window.

   The prefab opens in prefab mode: the Hierarchy shows **Prop** with its **Body**.

### Add the part

3. Select **Prop** in the Hierarchy, then choose **GameObject > TubeKit > Game Part**.

   **Prop** has a new child, **Game Part**, selected. Its **TubeKit Game Part** says **Item** `G17Gen3` and **Part**
   `Whole item`, and its **Item Sheet** group says `No item sheet of G17Gen3 yet.`

   ![The TubeKit Game Part inspector with Item marked 1, Part marked 2, and Read Item marked 3](img/item-game-part-inspector.png)

4. Press **Read Item** (3 in the picture), then **Read Item** in the box that asks.

   The game starts on the desktop and closes again. The Scene view draws the whole Glock 17 at **Game Part**. The item
   sheet is drawn from your own game, so it stays in `C:\RailKit\UserSettings\TubeKit\items`, on your PC, out of the
   mod.

5. Press the search button at the end of **Part** (2 in the picture), and choose the Glock's slide in the list.

   The list holds the parts of the item that draw, by their paths in the game's item, with **Whole item** first. The
   Scene view now draws only the slide.

6. Set the **Position** of **Game Part** to `0`, `0.08`, `0`.

   The slide sits on top of the box. The game draws it in the same place.

   ![The Scene view with the Glock's slide drawn from the item sheet on top of the box](img/item-game-part-scene.png)

7. Leave **Colliders** off, and close prefab mode with the arrow at the top of the Hierarchy.

### Test it

8. Close the game, if it runs, and press **Test in Game**.

   The test spawns the box, takes its picture, and checks that the game supplied the slide under **Game Part**.

## Check it worked

The Output has these lines among its checks:

```text
PASS Prop: spawns through the VendO's spawning
PASS Prop: its node Game Part is there
PASS Prop: the node Game Part draws the game part G17Gen3/...
```

The picture `items_Prop` shows the box with the slide on top. In the game, the box is in the VendO's Tools and Toys,
with the slide.

## If it did not work

| You see | Do this |
| --- | --- |
| `No item sheet of G17Gen3 yet. Press Read Item, or run: python tubekit.py items --ids G17Gen3` | Do step 4 with the game closed. |
| `G17Gen3 has no part ... Its parts that draw: ...` | Choose a part from the list, as in step 5. After a game update, read the item again. |
| `Game Part draws a mesh of its own and has a TubeKit Game Part.` | A node draws a mesh or a game part, not both. Move the game part to a child of its own. |
| `The item Prop draws a game part, which needs TubeKit 1.2.0 or newer.` | Press **Set TubeKit Version to 1.2.0**. |
| `FAIL Prop: the node Game Part draws the game part ...` | TubeKit left the part out in the game. The mod's log says why, in the line `Item Prop: the game part of node Game Part is left out:`. |

[Unity says something is wrong](fix-unity-messages.md) has the other messages.

## Next

- [A gun skin](item-gun-skin.md): your own paint on one of the game's guns.
- [Game parts](../UNITY.md#game-parts) in TubeKit for Unity's manual, [Game parts](../ITEM_PACKAGE.md#game-parts) in
  the item package format, and [the item sheet format](../ITEM_SHEET.md), for every field and check.
