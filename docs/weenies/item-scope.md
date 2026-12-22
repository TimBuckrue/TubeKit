<!-- kind: tutorial -->
# A scope

A magnified scope for a rail, with a zoom ring the hand twists.

![The view through the Scope at 6x, held up to the eye on the Rail Kit rifle and pointed down the Indoor Range](img/item-scope-6x.jpg)

## What you will make

A 1x to 6x scope that clicks onto a gun's rail. Shoulder the gun, and the eyepiece comes to your eye with the
magnified picture in it. Take hold of the ring and twist it, and the picture zooms. It is the game's own scope, copied
from one of the game's scopes: the game's scope camera draws the picture and the gun's eye relief brings it to the eye.

## What you need

- [A rail attachment](item-rail-attachment.md), read: a scope is a rail attachment with a scope on its eyepiece.
- The game closed, for the test at the end.

## Steps

### Make the item

1. Click an empty part of the Hierarchy, and choose **GameObject > TubeKit > Scope**.

   A scope on a high mount appears. The prefab **Scope** is selected in `Assets > Rail Kit > Items`, with the ID
   `Scope`. Besides **RailPoint**, **Sensor**, and **Grip**, it has these children:

   | Child | What it is |
   | --- | --- |
   | **Base** | The high mount on the rail, with its Box Collider. It holds the scope 75 mm over the rail, so a gun's own front sight stays below the middle of the picture. At 1x the tip of the game's M4A1's front sight shows at the bottom. |
   | **Tube** | The scope's body, with its Capsule Collider. |
   | **Eyepiece** | A Quad with a **TubeKit Scope**: the rear lens, facing the eye. |
   | **Objective** | A Quad: the front lens. |
   | **Ring** | The zoom ring, an empty GameObject with the cylinder **Band** under it. It turns about its own z axis. |

   In the **Attachment** group, **Kind** is **Optic**.

2. Double-click the **Scope** prefab, and click **Eyepiece** in the Hierarchy.

   ![The Scene view on the Scope with its Eyepiece selected, the scope's line marked 1 and the ring's circle marked 2](img/item-scope-scene.png)

   The Scene view draws the scope's line (1 in the picture): a green line through the eyepiece along its z axis, with
   the word `scope`, and a dotted line to the front lens. A circle marks the zoom ring (2 in the picture).

3. For your own model, put **Eyepiece** and **Objective** where your lenses are, each a Quad in its GameObject's x and
   y plane, with the blue z axis toward the target.

   A lens's width is its size in the game: the eye relief comes from the eyepiece's width and the zoom, as on the
   game's scopes. The lens materials are for Unity and the VendO picture only: in the game, the copied scope's own
   lens material draws them.

4. For your own zoom ring, make an empty GameObject on the scope's line where the ring is, with its z axis along the
   scope, and put the ring's model under it.

   The ring turns about the empty GameObject's z axis, and a hand takes it there.

### Set the scope

5. Look at the Inspector of **Eyepiece**.

   ![The TubeKit Scope inspector, with Copy From and its search button marked 1, Objective marked 2, Zoom marked 3, and Ring marked 4](img/item-scope-inspector.png)

6. Leave **Copy From** (1 in the picture) on `Scope_VRZ_1_6x24mm`.

   The scope is the game's 1 to 6 power scope, with its reticles and its ring's hold. Its search button lists the game's
   items.

7. Check that **Objective** (2 in the picture) holds **Objective**.

   It is the front lens. Drag another GameObject of the item onto it for your own model, or leave it empty for none.

8. Look at **Zoom** (3 in the picture).

   Checked, **Lowest** `1` and **Highest** `6` are the zoom. Unchecked, the field says `game item's`, the copied scope's
   zoom.

9. Check that **Ring** (4 in the picture) holds **Ring**.

   Empty, the scope has no ring for a hand to twist. **Ring Turn**, under it,
   sets how many degrees the ring turns from the lowest zoom to the highest, and **Field Of View** what is seen at the
   lowest zoom. Unchecked, both are the copied scope's.

10. Press the left arrow at the top left of the Hierarchy, and **Save** when Unity asks.

### Test it

11. Close the game, if it runs, and press **Test in Game** in the TubeKit window.

    The test puts the scope on a rail of a game M4A1, takes its pictures, and takes it off again.

12. Build and install the mod, put **Scope** on a gun's top rail in a headset, and shoulder the gun.

    ![The view through the Scope at 1x, on the Rail Kit rifle, pointed down the Indoor Range](img/item-scope-1x.jpg)

    The eyepiece comes to your eye and shows the range ahead. Take hold of the ring and twist it: the picture zooms from
    1x to 6x, and the ring turns with it.

## Check it worked

- The Output of **Test in Game** has `PASS Scope: goes on a rail of a game M4A1: ...`.
- In the game, the picture in the eyepiece zooms when you twist the ring.

## If it did not work

| You see | Do this |
| --- | --- |
| `Objective must be another node of this item.` or `Ring must be another node of this item.` | Drag a GameObject of this item, other than **Eyepiece**, onto the field. |
| `The lowest zoom is above the highest. Swap them.` | Set **Lowest** below **Highest**. |
| The gun's front sight stands in the middle of the picture in the eyepiece | Your model sits lower than the starter's. Raise **Tube**, **Eyepiece**, **Objective**, and **Ring** together, and make **Base** taller to meet them, so the scope's line is about 75 mm over the rail, as the starter's is. |

## Next

- [A foregrip](item-foregrip.md): a grip for the second hand.
- [Sights and scopes](../UNITY.md#sights-and-scopes) in TubeKit for Unity's manual, and the
  [scope recipe](../recipes/unity-scope.md).
