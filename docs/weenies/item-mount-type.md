<!-- kind: tutorial -->
# A mount type of your own

A rail only your own attachments fit, such as a dovetail for your sights.

![The Dovetail Riser on the rear top rail of the game's M4A1, marked 1, with the Dovetail Block on its rail, marked 2, and the rifle's own rail ahead of them](img/item-mount-type-in-game.jpg)

## What you will make

A dovetail: a mount type of your mod's own. A riser carries a dovetail rail on top of a gun's Picatinny rail, and a
small block fits the dovetail and nothing else. No attachment of the game goes on the dovetail, and the block goes on
no rail of the game. A mount type of your own is made from one of the game's, so it slides and snaps as that one does.

## What you need

- [A mount on an item](item-mount-on-item.md), done once: you know **Add Mount**.
- The game closed, for the build at the end.

## Steps

### Declare the mount type

1. Select the **Rail Kit** profile in `Assets > Rail Kit`, and scroll its Inspector to **Mount Types**, under
   **Definitions**.

2. Press the **+** at the bottom right of **Mount Types**.

   A row is added with four fields: **ID**, **Name**, **Template** with its search button, and **Content ID**.
   **Template** says `1913Rail`, the game's Picatinny rail.

   ![The profile's Mount Types with one row, its ID marked 1, its Name marked 2, and its Template with the search button marked 3](img/item-mount-type-list.png)

3. Set **ID** (1 in the picture) to `Dovetail`.

   Your items name the type `own:Dovetail`. Letters, digits, and underscores, unique among the profile's definitions,
   and the same in every version you release.

4. Set **Name** (2 in the picture) to `Dovetail`.

   It is the name the game shows for the type.

5. Leave **Template** (3 in the picture) on `1913Rail`, and **Content ID** empty.

   The dovetail slides and snaps as a Picatinny rail. Its search button lists the game's other mount types. **Content
   ID** is only for keeping the content ID of an earlier release.

### The riser with a dovetail

6. Make a riser as in [A mount on an item](item-mount-on-item.md), steps 1 to 6, named `Dovetail Riser` with the ID
   `DovetailRiser`.

7. Double-click the **Dovetail Riser** prefab, click **Mount** in the Hierarchy, press the search button beside
   **Mount Type**, and choose **Dovetail, the mod's own**, the first row.

   **Mount Type** says `own:Dovetail`, and the Scene view's label says `mount own:Dovetail, 40 mm`.

8. Press the left arrow at the top left of the Hierarchy, and **Save** when Unity asks.

### The block that fits it

9. Click an empty part of the Hierarchy, choose **GameObject > TubeKit > Rail Attachment**, and rename the prefab
   `Dovetail Block`, with the ID `DovetailBlock` and the display name `Dovetail Block`.

10. In its **Attachment** group, press the search button on the line of **Mounts**, and choose **Dovetail, the mod's
    own**.

    ![The Attachment group of the Dovetail Block, with Mounts reading own:Dovetail marked 1](img/item-mount-type-mounts.png)

    **Mounts** (1 in the picture) says `own:Dovetail`, in place of the Picatinny rail. The block fits the dovetail
    and nothing else. A line of its own for each, with the **+**, makes an attachment fit both.

### Build and try it

11. Select the **Rail Kit** profile, and set **TubeKit Version** to `1.0.0` when it is lower.

    A mount type of your own needs TubeKit 1.0.0 or newer. Until it is set, **Problems** says so.

12. Close the game, if it runs, and press **Build and Install** in the TubeKit window.

13. In a headset, put the **Dovetail Riser** on a gun's top rail, and bring the **Dovetail Block** to the riser's top.

    The block snaps onto the riser. It does not go onto the gun's own rails, and the game's attachments do not go onto
    the riser.

## Check it worked

- **Problems** has no line about `own:Dovetail`.
- **Test in Game** passes the riser's rail checks. It leaves out the block's, as the game's M4A1 it tests on has no
  dovetail, and writes `DovetailBlock: the M4A1 has no rail of the mounts it fits (own:Dovetail). Its rail checks are
  left out.` in its log.
- In the game, the block goes onto the riser and onto nothing else.

## If it did not work

| You see | Do this |
| --- | --- |
| `The mount on Mount names the mount type own:Dovetail, and the profile has no mount type with the ID Dovetail. ...` | Press **Declare Mount Type** on the line. It adds `Dovetail` to **Mount Types**, made from `1913Rail`. |
| `No attachment, mount, or rail of the package has the mount type Dovetail, so nothing in the game could use it.` | No item names `own:Dovetail` yet. Do steps 7 and 10, or remove the row. |
| `Mount type 1 has no ID. Set one with letters, digits, and underscores. Items name it as own:<ID>.` | Fill in **ID**, as in step 3. |

Another mod's mount type with the same ID is another type: only your own items fit yours.

## Next

- [Sell a prop or an attachment in the Hub](item-hub-facility.md): a price for your attachments.
- [Mounts and mount types](../UNITY.md#mounts-and-mount-types) in TubeKit for Unity's manual, and the
  [mount type recipe](../recipes/unity-mount-type.md).
