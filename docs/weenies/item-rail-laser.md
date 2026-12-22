<!-- kind: tutorial -->
# A rail laser

A laser for a rail that works as the game's own lasers: a beam, a dot where it lands, and B or Y to switch it.

![The Rail Laser on the bottom rail of the game's M4A1 in the Indoor Range, switched on, its beam running to the wall](img/item-rail-laser-on-rifle.jpg)

## What you will make

A small laser that clicks onto a gun's rail. The hand that holds it by its grip taps B or Y: the beam leaves its front,
and a dot sits on whatever the gun points at. It is the game's own laser, copied from one of the game's lasers, with
your look and, if you want, your own color and reach. In a pocket or the quick belt it does what the game's lasers do.

## What you need

- [A rail attachment](item-rail-attachment.md), read: a laser is a rail attachment with a laser on one of its parts.
- A game content list in your project, for the search buttons.
- The game closed, for the test at the end.

## Steps

### Make the item

1. Click an empty part of the Hierarchy, and choose **GameObject > TubeKit > Rail Laser**.

   A small dark block with a red glass at its front appears. The prefab **Rail Laser** is selected in
   `Assets > Rail Kit > Items`, with the ID `RailLaser`. It has the children of [A rail attachment](item-rail-attachment.md),
   **Body**, **RailPoint**, **Sensor**, and **Grip**, and two more:

   | Child | What it is |
   | --- | --- |
   | **Emitter** | The red glass at the front. |
   | **Laser** | A **TubeKit Laser**: where the beam leaves, along the GameObject's z axis. |

   In the **Attachment** group, **Kind** is **Laser Light** and **Allow Direct Grab** is unchecked. On the game's
   lasers, a hand on the grip of a mounted laser holds the gun and switches the laser, and does not take it off.

   To put a laser on an item of your own, press **Add Laser** under the groups of its **TubeKit Item**: a child named
   **Laser** is added at the front of what the item draws. Then set the profile's **TubeKit Version** to `1.0.0`, as
   lasers need it. The starter does that for you.

### Aim the beam

2. Double-click the **Rail Laser** prefab, and click **Laser** in the Hierarchy.

   ![The Scene view on the Rail Laser with its Laser selected, the red beam line marked 1](img/item-rail-laser-scene.png)

   The Scene view draws the beam (1 in the picture): a red line from the GameObject's origin along its z axis. Zoom
   out to see its arrow and the word `laser`, 30 cm out, and the dotted line past them.

3. For your own model, move **Laser** to the front of the laser's glass, and keep its blue z axis along the rail.

   The beam must point where the gun points. A beam more than 5 degrees off the attach point's z axis is a warning
   with the fix **Align With Rail**, which turns it straight.

### Set the laser

4. Look at the Inspector of **Laser**.

   ![The TubeKit Laser inspector, with Copy From and its search button marked 1, Color marked 2, Range marked 3, and Starts On marked 4](img/item-rail-laser-inspector.png)

5. Leave **Copy From** (1 in the picture) on `Laser_Nstar`.

   The laser copies the beam, the dot, what the beam stops on, and the switch's sounds of this game laser, the N-Star.
   Its search button lists the game's items: choose another of the game's lasers for its look.

6. For a beam of your own color, check the box of **Color** (2 in the picture), and choose the color.

   Unchecked, the field says `game item's`, the copied laser's color. A color above 1 is brighter: open the color
   picker and raise **Intensity**.

7. For a reach of your own, check the box of **Range** (3 in the picture), and type the meters.

   Unchecked, the beam reaches as far as the copied laser's.

8. Leave **Starts On** (4 in the picture) unchecked.

   Checked, the laser is on when it is spawned.

9. Press the left arrow at the top left of the Hierarchy, and **Save** when Unity asks.

### Test it

10. Close the game, if it runs, and press **Test in Game** in the TubeKit window.

    The test spawns the laser, puts it on a rail of a game M4A1, takes its pictures, and takes it off again, as for
    every rail attachment.

11. Build and install the mod, and try it in a headset: put the laser on a gun's bottom rail, hold it by its grip, and
    tap B or Y.

    ![The Rail Laser's red dot on the wall of the Indoor Range](img/item-rail-laser-dot.jpg)

    The beam shows, and its dot sits where the gun points. Tap again, and they go. On a top rail, a gun's own front
    sight can stand in the beam: the dot then sits on the sight.

## Check it worked

- The Output of **Test in Game** has `PASS RailLaser: goes on a rail of a game M4A1: ...`.
- In the game, the beam and the dot come and go with B or Y, and the laser is still on when you take it out of a
  pocket you put it in lit.

## If it did not work

| You see | Do this |
| --- | --- |
| `The item has no grab point, and the game's laser switch reads the hand on one, so the laser on Laser is left out. ...` | Press **Add Grab Point** on the line. The game's switch reads the hand on the item's first grab point. |
| `The laser on Laser points ... degrees off the attach point's z axis, so it does not aim along the gun. ...` | Press **Align With Rail** on the line. |
| `The laser on Laser switches with the Secondary button, and so does the toggle ..., so one press flips both. ...` | The item has a TubeKit Toggle on B or Y too. Set the toggle's **Button** to **Trigger**. |

## Next

- [A reflex or holographic sight](item-reflex-sight.md): a sight that keeps its dot on the aim point.
- [Lasers](../UNITY.md#lasers) in TubeKit for Unity's manual, and the [laser recipe](../recipes/unity-laser.md).
