<!-- kind: tutorial -->
# The VendO picture

A picture of the item for the VendO, taken in Unity.

## What you will make

The crate's picture for SPAWNR, the VendO's item spawner, taken in Unity from the view you choose. Without one,
TubeKit draws a picture of the item in the game, from the side for an attachment and from three quarters for anything
else. TubeKit for Unity's picture camera uses the same framing, light, and ground as that drawn picture, so you see
here what the VendO will show.

## What you need

- [Your first mod, start to finish](start-first-mod.md), done: the **Crate** prefab, with its **ID** set.
- A project set up with **TubeKit > Set Up Project**, which [Make a Unity project for your mod](start-unity-project.md)
  did.

## Steps

1. Click the **Crate** prefab in the Project window, and press **Take Picture** under the groups of its **TubeKit
   Item**. Or choose **TubeKit > VendO Picture** in Unity's menu.

   The **VendO Picture** window opens on the crate. It follows what you select: select another item, and it shows that
   one.

   ![The VendO Picture window on the crate, with View marked 1, the preview marked 2, and Take Picture marked 3](img/item-vendo-picture-window.png)

2. Choose a **View** (1 in the picture): **Side**, **Three Quarter**, or **Free**.

   The preview (2 in the picture) shows the crate as the VendO will show it, stretched as the VendO stretches it.
   **Free** adds two sliders: **Turn**, the degrees about the item's up axis, and **Tilt**, the degrees the camera looks
   down on it.

3. Press **Take Picture** (3 in the picture).

   The line under the button says `Saved as Assets/Rail Kit/Items/Crate Picture.png.` The picture is saved beside the
   crate's prefab, and set in the **Icon** field of the crate's **VendO** group.

4. Build and install the mod, and open the crate's page in SPAWNR in the Indoor Range.

   The tile and the page show your picture.

5. After you change the item, press **Take Picture** again.

   The picture is taken again, over the old file. The picture never follows the model by itself.

## Check it worked

- The crate's **VendO** group shows `Crate Picture` in **Icon**.
- The **VendO Picture** window no longer says `Without a picture, TubeKit draws one in the game.`

## If it did not work

| You see | Do this |
| --- | --- |
| `The item needs an ID of letters, digits, and underscores before it gets a picture.` | Set the item's **ID** in its **Identity** group. |
| `The item draws nothing. Give it a mesh.` | The item has no part with a mesh. Add one, or select the right item. |
| `The VendO picture ... is W x H. Use a 1024 x 512 picture, or take one with the VendO picture camera.` | A picture of your own has the wrong size. Take one here, or see below. |

## A picture of your own

A picture made in another program works too: a PNG of 1024 x 512 pixels, drawn 1.5 times narrower than the item
really is, as the VendO stretches every picture to three times as wide as it is high. Put it in the project and drag
it onto **Icon** in the **VendO** group. Any other size is an error.

## Next

- [A rail attachment](item-rail-attachment.md): an item that clicks onto a gun's rail.
- [The VendO](../UNITY.md#the-vendo) in TubeKit for Unity's manual: the picture camera in full.
