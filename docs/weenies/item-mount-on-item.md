<!-- kind: tutorial -->
# A mount on an item

A riser that carries a rail of its own, so other attachments go on top of it.

![The Riser on the rear top rail of the game's M4A1, marked 1, with the Rail Cover on the front end of the Riser's own rail, marked 2](img/item-mount-on-item-in-game.jpg)

## What you will make

A riser: a block that clicks onto a gun's rail and has a Picatinny rail of its own on top, where the game's attachments
and yours go, as on a gun. The same works on any prop or attachment: an adapter, a rail on a stand, or a rail on the
side of a light.

## What you need

- [A rail attachment](item-rail-attachment.md), done once.
- The game closed, for the build at the end.

## Steps

### Make the riser

1. Click an empty part of the Hierarchy, and choose **GameObject > TubeKit > Rail Attachment**.

2. Rename the prefab `Riser` in the Project window. In its **Identity** group, set **ID** to `Riser` and **Display
   Name** to `Riser`.

### Add the mount

3. Press **Add Mount** under the groups of the riser's **TubeKit Item**.

   A child named **Mount** is added on top of what the item draws, with a **TubeKit Mount**.

4. Double-click the **Riser** prefab, and click **Mount** in the Hierarchy.

   The Inspector shows **TubeKit Mount**, and the Scene view draws a rail on top of the riser, 10 cm long.

   ![The TubeKit Mount inspector, with Mount Type and its search button marked 1, and Length marked 2](img/item-mount-on-item-inspector.png)

5. Leave **Mount Type** (1 in the picture) empty.

   Empty, it says `Picatinny rail` in gray: the game's Picatinny rail, which the game's attachments and yours fit. Its
   search button lists your own mount types first, then the game's: see [A mount type of your own](item-mount-type.md).

6. Set **Length** (2 in the picture) to `0.04`.

   The rail is 4 cm long, centered on **Mount**, inside the riser's 6 cm top. `0` is one place to snap to.

   ![The Scene view on the Riser with its Mount selected, the drawn rail and its label marked 1](img/item-mount-on-item-scene.png)

   The Scene view draws the rail (1 in the picture): its outline at both ends, a tick every 10 mm where an attachment
   snaps, a blue line along its z axis, a green arrow up its y side, where attachments sit, and the label
   `mount Picatinny, 40 mm`.

7. For your own model, move **Mount** to the top of its rail, and turn it so its blue z axis runs along the rail and its
   green y arrow points out of it.

   The rail's middle is the GameObject's origin.

8. Press the left arrow at the top left of the Hierarchy, and **Save** when Unity asks.

### Build and try it

9. Select the **Rail Kit** profile in `Assets > Rail Kit`, and set **TubeKit Version** to `1.0.0` when it is lower.

   A mount needs TubeKit 1.0.0 or newer. Until it is set, a warning in **Problems** says `The mod has lasers, sights,
   scopes, mounts, or mount types of its own, which need TubeKit 1.0.0 or newer. ...`

10. Close the game, if it runs, and press **Build and Install** in the TubeKit window.

11. In a headset, put the riser on a gun's top rail, then a rail attachment, such as the Rail Cover, on the riser.

    It clicks onto the riser's rail and slides along it, as on the gun's own rail.

## Check it worked

- **Test in Game** passes `PASS Riser: goes on a rail of a game M4A1: ...`. The test does not put anything on the
  riser's own rail: try that in a headset, or look at the picture at the top of this page.
- In the game, attachments go onto the riser and come off again.

## If it did not work

| You see | Do this |
| --- | --- |
| `Mount Type must be a full content ID, such as extref://footlong.base/1913Rail, or own:<ID>, or empty for the Picatinny rail.` | Clear **Mount Type**, or choose one with its search button. |
| Attachments sit upside down or inside the riser | **Mount**'s green y arrow points into the riser. Turn **Mount** so it points out, as in step 7. |
| `This goes on a child node of the item, not on its root. Move it to a child.` | The TubeKit Mount is on the root. Press **Add Mount** for a child, and remove the one on the root. |

## Next

- [A mount type of your own](item-mount-type.md): a rail only your own attachments fit.
- [Mounts and mount types](../UNITY.md#mounts-and-mount-types) in TubeKit for Unity's manual.
