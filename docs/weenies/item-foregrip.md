<!-- kind: tutorial -->
# A foregrip

A grip for a gun's bottom rail that the second hand holds to aim the gun, as the game's foregrips.

![The Foregrip on the bottom rail of the game's M4A1 in the Indoor Range](img/item-foregrip-on-rifle.jpg)

## What you will make

A vertical foregrip that clicks onto the rail under a gun's barrel. The hand that takes it holds the gun with both hands
and aims it, as with the game's own foregrips. There is no foregrip component: a grab point that copies the grip of one
of the game's foregrips makes the attachment a foregrip by itself.

## What you need

- [A rail attachment](item-rail-attachment.md), done once: you know the attach point and the sensor.
- [Grab points](item-grab-points.md), read.
- The game closed, for the test at the end.

## Steps

### Make the item

1. Click an empty part of the Hierarchy, and choose **GameObject > TubeKit > Rail Attachment**.

   A small steel block is made, the prefab **Rail Attachment** in `Assets > Rail Kit > Items`.

2. Rename the prefab `Foregrip` in the Project window. In its **Identity** group, set **ID** to `Foregrip` and
   **Display Name** to `Foregrip`. In the **Physics** group, set **Mass** to `0.15`.

3. In the **Attachment** group, set **Kind** to **Grip**, **Rail From** to `-0.015`, and **Rail To** to `0.015`.

   The game sorts it with its grips, and the foregrip takes 3 cm of the rail.

### Shape it

4. Double-click the **Foregrip** prefab, and click **Body** in the Hierarchy.

5. In the Inspector's **Transform**, set **Position** to `0`, `0.05`, `0` and **Scale** to `0.028`, `0.1`, `0.028`.

   The block becomes a post 10 cm long, standing up from the attach point along its green y axis.

   On a bottom rail, the rail's y side points down, so an attachment there hangs upside down. A grip that stands up in
   the prefab hangs down under the gun. For your own model, select it before step 1 instead, and its post must stand
   up along y from the attach point.

### Make it a foregrip

6. Click **Grip** in the Hierarchy, and set its **Position** to `0`, `0.05`, `0`, the middle of the post.

   ![The TubeKit Grab Point inspector of the Foregrip's Grip, with Copy From marked 1 and Copy Point marked 2](img/item-foregrip-grab-point.png)

7. Press the search button beside **Copy From** (1 in the picture), type `Foregrip`, and choose
   `Foregrip_KVertForegrip`.

   The grab point copies the hold of the game's vertical foregrip, and with it its grip: on a gun, the hand on it aims
   the gun.

8. Select the text of **Copy Point** (2 in the picture), delete it, and press Enter.

   The starter filled it with `_MainGrip`, the name of the laser's grab point it copied before. Empty, it copies the
   foregrip's first grab point, which is its grip. A grab point copied from a main grip makes no foregrip.

9. Press the left arrow at the top left of the Hierarchy, and **Save** when Unity asks.

### Test it

10. Close the game, if it runs, and press **Test in Game** in the TubeKit window.

    The test puts the foregrip on a rail of a game M4A1, takes its pictures, and takes it off again.

11. Build and install the mod, put **Foregrip** on the bottom rail of a gun in a headset, hold the gun by its grip, and
    take the foregrip with the other hand.

    Both hands hold the gun, and it aims from the foregrip as with the game's foregrips.

## Check it worked

- The Output of **Test in Game** has `PASS Foregrip: goes on a rail of a game M4A1: ...`, and the picture
  `Foregrip_mounted` shows it on the rail.
- In the game, the second hand on the foregrip steadies and aims the gun.

## If it did not work

| You see | Do this |
| --- | --- |
| The second hand holds the foregrip, but the gun does not follow it | **Copy Point** still names `_MainGrip`, or **Copy From** another item. Do steps 7 and 8 again. |
| `The attach point's y axis points away from the item, so the item would sit inside the gun. ...` | The post stands down along y in the prefab, or **RailPoint** is turned. Set **Body**'s **Position** as in step 5, and **RailPoint**'s **Rotation** to `0`, `0`, `0`. |
| The hand holds the foregrip in the laser's small hold | **Copy From** still says `Laser_Nstar`. Do step 7 again. |

## Next

- [A mount on an item](item-mount-on-item.md): a riser that carries a rail of its own.
- [Attachments](../UNITY.md#attachments) in TubeKit for Unity's manual.
