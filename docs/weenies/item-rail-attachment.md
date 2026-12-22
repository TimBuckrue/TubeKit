<!-- kind: tutorial -->
# A rail attachment

An item that clicks onto a gun's rail.

![A rail attachment made by the starter on the top rail of the game's M4A1 in the Indoor Range](img/item-rail-attachment-on-rifle.jpg)

## What you will make

A block that clicks onto the Picatinny rails of the game's guns, slides along them, and comes off again, with the
game's rail clicks. It is the start of every attachment: a cover, a riser, a light, a laser, a sight, or a grip. Your
project's sample **Rail Cover** was made the same way.

## What you need

- [Your first mod, start to finish](start-first-mod.md), done once.
- A game content list in your project, for the search buttons.
- The game closed, for the test at the end.

## Steps

### Make the item

1. Click an empty part of the Hierarchy, so nothing is selected. Or, for your own model, select it in the Scene view.

   With nothing selected, the item is made of Unity's cube. With your model selected, the item is made around it, as
   in [A prop from your own model](item-prop-from-model.md).

2. Choose **GameObject > TubeKit > Rail Attachment** in Unity's menu.

   A small steel block appears. The prefab **Rail Attachment** is selected in `Assets > Rail Kit > Items`, with the ID
   `RailAttachment`. It has these children:

   | Child | What it is |
   | --- | --- |
   | **Body** | The block you see, with its Box Collider. |
   | **RailPoint** | A **TubeKit Attach Point**: the point that sits on the rail. |
   | **Sensor** | A **TubeKit Mount Sensor** and a Box Collider: the trigger that finds a rail. |
   | **Grip** | A **TubeKit Grab Point** that copies the hold of the game's N-Star laser, `Laser_Nstar`. |

3. Rename the prefab `Rail Block` in the Project window, and set its **ID** to `RailBlock` and its **Display Name** to
   `Rail Block` in the **Identity** group.

### Place the attach point

4. Double-click the **Rail Block** prefab, and click **RailPoint** in the Hierarchy.

   ![The Scene view on a rail attachment made by the starter, with the attach point's axes marked 1 and the mount sensor's box marked 2](img/item-rail-attachment-gizmos.png)

5. Look at the attach point's axes (1 in the picture).

   The green arrow is its y axis: it points out of the rail, up into the item. The blue line is its z axis: it runs
   along the rail. The gray outline at both ends of the blue line is a Picatinny rail, drawn where the real one will
   be.

6. For your own model, move and turn **RailPoint** until the drawn rail sits under the model where a real rail would.

   For the starter's block it is already in place, at the bottom of the block.

### Size the sensor

7. Click **Sensor** in the Hierarchy, and look at its orange box (2 in the picture).

   The box finds the rail. Keep it around the attach point, a few millimeters high, over the part of the item that
   touches the rail. Change its **Size** on its **Box Collider**. The check warns when it is more than 5 cm from the
   attach point.

8. Press the left arrow at the top left of the Hierarchy, and **Save** when Unity asks.

### Set how it fits

9. Click the **Rail Block** prefab, and open the **Attachment** group of its **TubeKit Item**.

   ![The Attachment group of a rail attachment's TubeKit Item, with Kind marked 1, Mounts marked 2, Auto Rail Footprint with Rail From and Rail To marked 3, and Rail Sounds From marked 4](img/item-rail-attachment-inspector.png)

10. Leave **Kind** (1 in the picture) on **Other**.

    The game sorts attachments by it: **Laser Light**, **Optic**, **Grip**, **Muzzle**, or **Other**.

11. Look at **Mounts** (2 in the picture).

    It lists `extref://footlong.base/1913Rail`, the game's Picatinny rail. The item fits the mounts listed here. Its
    search button lists the game's mount types, and your own ones first: see [A mount type of your own](item-mount-type.md).

12. Look at **Auto Rail Footprint**, **Rail From**, and **Rail To** (3 in the picture).

    Off, **Rail From** `-0.03` and **Rail To** `0.03` say how much rail the block takes: 3 cm each way from the attach
    point, along its z axis, in meters. The Scene view draws them as a red line on the rail. Checked, the item takes
    the length it draws, which suits a model of your own.

13. Look at **Rail Sounds From** (4 in the picture).

    It says `Laser_Nstar`: the block clicks onto a rail with the N-Star laser's clicks. Empty, it clicks without a
    sound. **Attach Sound** and **Detach Sound** in the **Sounds** group play a sound of your own: see
    [Sounds](item-sounds.md).

### Test it

14. Close the game, if it runs, and press **Test in Game** in the TubeKit window.

    The test puts the block on a rail of a game M4A1, takes a picture of it there, and takes it off again.

## Check it worked

The Output has these lines among the others:

```text
PASS a game M4A1 spawned for the rail checks: ...
PASS RailBlock: is an attachment of the game
PASS RailBlock: goes on a rail of a game M4A1: ...
PASS RailBlock: comes off the rail: ...
```

The picture `RailBlock_mounted` under the test's line shows the block on the gun's rail. Check that it sits on the
rail, not inside it or above it. In the game, the VendO lists it in the folder of the N-Star laser.

## If it did not work

| You see | Do this |
| --- | --- |
| `The attach point's y axis points away from the item, so the item would sit inside the gun. ...` | Turn **RailPoint** so its green arrow points up into the item. |
| `The mount sensor is ... cm from the attach point. Put it around the attach point, where the item touches the rail.` | Move **Sensor** to the attach point, as in step 7. |
| The picture shows the block floating above the rail, or sunk into it | **RailPoint** is not where the item meets the rail. Move it to the bottom of the item, as in step 6. |

[My item looks or acts wrong](fix-item-looks-wrong.md#on-a-rail) has the rest.

## Next

- [A rail light with a switch](item-rail-light.md): a light on the same start.
- [A rail laser](item-rail-laser.md), [A reflex or holographic sight](item-reflex-sight.md), and
  [A scope](item-scope.md): attachments that work as the game's.
- [Attachments](../UNITY.md#attachments) in TubeKit for Unity's manual: every field.
