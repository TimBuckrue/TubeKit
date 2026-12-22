<!-- kind: tutorial -->
# A reflex or holographic sight

A red dot sight for a rail whose reticle stays on the aim point, with a reticle of your own if you want one.

![The view through the Reflex Sight on the rear top rail of the Rail Kit rifle, the reticle on the aim point far down the range](img/item-reflex-sight-through.jpg)

## What you will make

A small sight that clicks onto a gun's rail and draws its reticle far ahead, so it stays on the aim point as the head
moves. It is the game's own reflex sight, copied from one of the game's sights: the game's sight settings menu sets
its color, brightness, and zero. You give it a look, and if you want, a reticle picture, colors, and brightness steps
of your own, or the holographic look.

## What you need

- [A rail attachment](item-rail-attachment.md), read: a sight is a rail attachment with a sight on its lens.
- For a reticle of your own: a square picture, white where the reticle is and black or clear everywhere else, with the
  aim point in its middle, such as a dot in a ring.
- The game closed, for the test at the end.

## Steps

### Make the item

1. Click an empty part of the Hierarchy, and choose **GameObject > TubeKit > Reflex Sight**.

   A small sight with a hood and a blue glass appears. The prefab **Reflex Sight** is selected in
   `Assets > Rail Kit > Items`, with the ID `ReflexSight`. Besides **RailPoint**, **Sensor**, and **Grip**, it has
   these children:

   | Child | What it is |
   | --- | --- |
   | **Base** | The base on the rail, with its Box Collider. |
   | **Hood** | The frame around the lens: **Left**, **Right**, and **Top**. |
   | **Lens** | A Quad with a **TubeKit Reflex Sight**: the glass the reticle shows in. |

   In the **Attachment** group, **Kind** is **Optic**.

2. Double-click the **Reflex Sight** prefab, and click **Lens** in the Hierarchy.

   The Scene view draws the sight's line: a green line through the lens along its z axis, with the words
   `reflex sight`. The lens's z axis points from the eye to the target.

3. For your own model, put **Lens** where your glass is, as a Quad in the GameObject's x and y plane, with its blue z
   axis along the rail toward the muzzle.

   The lens's material is for Unity and the VendO picture only. In the game, the copied sight's own lens material
   draws the glass and the reticle. A sight more than 5 degrees off the attach point's z axis is a warning, with the
   fix **Align With Rail**.

### Set the sight

4. Look at the Inspector of **Lens**.

   ![The TubeKit Reflex Sight inspector, with Copy From and its search button marked 1, Holographic marked 2, Reticle marked 3, and Colors and Brightness marked 4](img/item-reflex-sight-inspector.png)

5. Leave **Copy From** (1 in the picture) on `Reflex_MicroT2`.

   The sight is the game's Micro T2, with its reticles. Its search button lists the game's items: choose
   `Reflex_ClassicHolosight` for the game's holographic sight.

6. Leave **Holographic** (2 in the picture) on **Game's**.

   **Game's** draws the sight as the copied one does. **On** draws it as a holographic sight, **Off** as a reflex
   sight.

7. For a reticle of your own, select your picture in the Project window, check **Read/Write** in its Inspector, press
   **Apply**, and drag it onto **Reticle** (3 in the picture).

   **Reticle Size** shows under it: how wide the whole picture is seen, in degrees. `1` is a small dot. Empty,
   **Reticle** keeps the copied sight's reticles.

8. For colors of your own, press **+** under **Colors** (4 in the picture) for each color the player steps through.
   For brightness steps of your own, press **+** under **Brightness** for each step, each above 0.

   The first color is the color at the start, and the sight starts at the middle brightness step. Empty lists keep the
   copied sight's.

9. Press the left arrow at the top left of the Hierarchy, and **Save** when Unity asks.

### Test it

10. Close the game, if it runs, and press **Test in Game** in the TubeKit window.

    The test puts the sight on a rail of a game M4A1, takes its pictures, and takes it off again.

11. Build and install the mod, put **Reflex Sight** on a gun's top rail in a headset, and look through it.

    The reticle sits on what the gun points at, and stays there as your head moves, as in the picture at the top of
    this page, where the sight is on the Rail Kit rifle. On a rifle with a front sight, such as the game's M4A1, the
    sight's line passes over the front sight post, so you see the post in the sight, with the reticle over it. The game's sight settings menu steps its colors and brightness, and zeroes it.

## Check it worked

- The Output of **Test in Game** has `PASS ReflexSight: goes on a rail of a game M4A1: ...`.
- In the game, the reticle stays on the aim point when you move your head behind the sight.

## If it did not work

| You see | Do this |
| --- | --- |
| `This node draws the lens. Give it a Mesh Filter and a Mesh Renderer, such as a Quad.` | The TubeKit Reflex Sight is on a GameObject that draws nothing. Move it to the lens, or add a Quad there. |
| `The reticle ... of the reflex sight on Lens is not marked Read/Write, ...` | Check **Read/Write** on the picture, as in step 7. |
| `Lens and ... are both sights. An item has one. ...` | An item has one sight. Remove the second TubeKit Reflex Sight or TubeKit Scope. |

## Next

- [A scope](item-scope.md): a magnified sight with a zoom ring.
- [Sights and scopes](../UNITY.md#sights-and-scopes) in TubeKit for Unity's manual, and the
  [reflex sight recipe](../recipes/unity-reflex-sight.md).
