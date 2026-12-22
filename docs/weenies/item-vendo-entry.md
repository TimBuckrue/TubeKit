<!-- kind: tutorial -->
# The VendO entry

The item's name, type, folder, related items, and description in the VendO.

## What you will make

The crate of [Your first mod](start-first-mod.md) listed where you choose in SPAWNR, the VendO's item spawner, with a
description and the box beside it as a related item. The **VendO** group of TubeKit Item holds all of it.

## What you need

- [Your first mod, start to finish](start-first-mod.md), done: the **Crate** prefab in `Assets > Rail Kit > Items`.
- A game content list in your project, for the search buttons.

## Steps

1. Click the **Crate** prefab in the Project window, and scroll its **TubeKit Item** down to the **VendO** group.

   ![The VendO group of the crate's TubeKit Item, with the form list of the folder line marked 1, the line under the folders marked 2, Related marked 3, and Description marked 4](img/item-vendo-entry-group.png)

2. Look at **Listed**, the group's first box.

   Checked, the VendO lists the crate. Unchecked, it does not, and the group hides its other fields.

3. Leave **Name** empty.

   Empty, the VendO shows the item's **Display Name**. Type a name here only when the VendO should show another one.

4. Leave **Type** on **Auto**.

   **Auto** is **Attachment** for an attachment and **Misc** for anything else. The VendO sorts by it: choose **Tool**,
   **Melee**, or another type when one fits better.

5. Press the **+** under the **Folders** list.

   A line is added: a list on its left reading **Game folder** (1 in the picture), and `ToolsAndToys` beside it, with a
   search button. The folder line means `game:ToolsAndToys`, the game's folder Tools and Toys.

6. Read the line under the list (2 in the picture).

   It says where the VendO will list the crate: `Listed in the game folder Tools and Toys in sandbox levels.` It changes
   with every folder line, and names a folder the game does not have.

   The list on the left of a folder line has four forms:

   | Form | Written | Lists the item |
   | --- | --- | --- |
   | **Game folder** | `game:ToolsAndToys` | In one of the game's own VendO folders. Its search button lists them. |
   | **Item's folder** | `item:Laser_Nstar` | In the folder that holds a game item, here the game's N-Star laser. Its search button lists the game's items. |
   | **Mod folder** | `own:<ID>` | In a folder your own code makes. See [VendO folders](code-vendo-folders.md). |
   | **Path** | `path:Tools and Toys/Rail Kit` | In folders by their names from the top. Folders that are missing are made. |

   With several lines, the VendO lists the item in the first folder that exists. An empty list is Tools and Toys.

7. Press the **+** under **Related** (3 in the picture), and type `Box` in the new line.

   The VendO shows the box beside the crate on the crate's page. A line takes an ID of one of your items, such as
   `Box`, or the full content ID of any item, game items included. Its search button lists the game's items.

8. Type a sentence into **Description** (4 in the picture), such as `A wooden crate to carry and throw.`

   The VendO shows it on the crate's page.

9. Leave **Icon** empty for now.

   Empty, TubeKit draws a picture of the crate in the game. [The VendO picture](item-vendo-picture.md) makes one in
   Unity instead.

10. Build and install the mod, and open the folder Tools and Toys in SPAWNR in the Indoor Range.

    ![SPAWNR open on the folder Tools and Toys, with the crate's tile marked 1](img/item-vendo-entry-in-game.jpg)

    The crate's tile is there (1 in the picture). Press it: its page shows the description, and the box beside it.

## Check it worked

- The line under **Folders** names the folder you chose, in sandbox levels.
- In the game, the item is in that folder of SPAWNR in the Indoor Range, with its description on its page.

## If it did not work

| You see | Do this |
| --- | --- |
| The line under **Folders** says `None of these folders is in the game, so the VendO does not list the item.` | Choose a folder with the search button, or add a **Path** line, which is always made. |
| The VendO of the Hub has no crate | The Hub's VendO lists only items sold in the Hub. Go to a sandbox level, such as the Indoor Range, or see [Sell a prop or an attachment in the Hub](item-hub-facility.md). |
| `The related item ... has a space. Use an item ID or a full content ID.` | Type the item's **ID**, not its name: `Box`, not `My Box`. |

## Next

- [The VendO picture](item-vendo-picture.md): a picture of the item, taken in Unity.
- [Sell a prop or an attachment in the Hub](item-hub-facility.md): a price, and the item in the Hub's VendO.
- [The VendO](../UNITY.md#the-vendo) in TubeKit for Unity's manual.
