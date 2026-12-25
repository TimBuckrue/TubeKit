<!-- kind: tutorial -->
# Sell a prop or an attachment in the Hub

A price in Meat, Mustard, and Metal, an unlock level, and a chance to find the item on a chip in Facility runs.

## What you will make

The crate of [Your first mod](start-first-mod.md) for sale in the Hub's VendO and in the VendOs of Facility runs, at 60
Meat, 15 Mustard, and 70 Metal, from player level 2, and sometimes on a chip in the Facility's Offices and Warehouses.
Without this, a mod's item is in the VendOs of sandbox levels only, free there as every item is. An attachment, such as
a rail light or a scope, is sold the same way, and stays on a gun's rail when the player carries the gun home.

## What you need

- [The VendO entry](item-vendo-entry.md), read: the item must be listed in the VendO.
- The players of your mod need **Mod Items in Hub and Facility** on: open the wrist menu, press the **RETUBED** tab,
  then **TubeKit**, turn the switch on, and start the game again. It is off by default. Off, the item stays in the sandbox levels only, nothing of it is
  sold, and nothing of it is kept after a level change. Say so in your release notes. The same switch is
  `ModItemsInVault` under `[Saves]` in `C:\RETUBED\recompdata\mods\BepInEx\config\retubed.tubekit.cfg`.

## Steps

1. Click the **Crate** prefab in the Project window, and open the **Hub and Facility** group of its **TubeKit Item**.

   The group shows one box, **In The Hub And Facility**, unchecked.

2. Check **In The Hub And Facility**.

   The price, the unlock level, and the chips show under it.

   ![The Hub and Facility group of the crate, with In The Hub And Facility marked 1, Meat, Mustard, and Metal marked 2, the recycle line marked 3, Unlock By Level and Unlock Level marked 4, and Chip Levels and Chip Chance marked 5](img/item-hub-facility-group.png)

   While no price is on, the line under the price says `A prop or an attachment needs a price: turn on Meat, Mustard, or
   Metal. A price left off is 0`, and **Problems** has an error with the button **Turn on the three prices**.

3. Check the box of **Meat**, **Mustard**, and **Metal** (2 in the picture), and type `60`, `15`, and `70`.

   Each is a whole number from 0 to 30000. A box left off says `0`, and is 0. All three on at 0 makes the item free. A price above 5000 is more than a Facility VendO holds: a warning
   says the item can then be bought only in the Hub.

4. Read the line under the price (3 in the picture).

   It says `Recycles for 8, 2, 9 at the start and 30, 7, 35 at the last upgrade`: what the game's RecyclR pays back for
   the item, by the game's own rule. There is no value of your own to set.

5. Leave **Unlock By Level** checked, and set **Unlock Level** (4 in the picture) to `2`.

   From player level 2, the Hub's VendO and the VendOs of Facility runs list the crate and sell it. `1` is from the
   start, for every player. Unchecked, no level unlocks it, and it is found only on chips.

6. Open the list of **Chip Levels** (5 in the picture), and check **Offices** and **Warehouses**.

   A VendO of those Facility levels may carry the crate on a chip. **Chip Chance** shows under the list: the chance
   that one VendO there carries it, from `0.01` to `1`. Leave it at `0.25`, one in four.

7. Scroll up to the **VendO** group, and read the line under **Folders**.

   It ends `, and in the Hub and the Facility from level 2.`

8. Select the **Rail Kit** profile, and set **TubeKit Version** to `1.0.0` when it is lower.

   Until it is set, a warning in **Problems** says `The mod has props or attachments in the Hub and the Facility, which
   need TubeKit 1.0.0 or newer. ...`, with the button **Set TubeKit Version to 1.0.0**.

9. Close the game, if it runs, and press **Build and Install**.

## Check it worked

- **Problems** has no line about the crate's price or its unlock.
- **Test in Game** passes `<id> unlocks at level 2` and `<id> costs its Hub part's price` for the crate. The Indoor
  Range's VendO lists every item free, so the test checks the unlock in the Hub, with `ModItemsInVault` on for its run.
- In the game, with **Mod Items in Hub and Facility** on and a player of level 2 or more, the Hub's VendO lists the crate in its
  folder with its price, and charges it.
- A crate bought there stays with the player in the hands, the pockets, the InVentO, and the vault, across a level
  change, a Facility run, and a restart.

## If it did not work

| You see | Do this |
| --- | --- |
| `In The Hub And Facility needs the VendO part. Turn on Listed in the VendO settings, or turn In The Hub And Facility off.` | Press **Turn on Listed** on the line. |
| `In The Hub And Facility has no unlock level and no chip levels, so the item can never be bought.` | Check **Unlock By Level**, or choose **Chip Levels**. |
| The Hub's VendO does not list the crate in the game | Turn on **Mod Items in Hub and Facility** on the **TubeKit** page of the wrist menu's **RETUBED** tab, start the game again, and reach the unlock level. Without the setting the item stays sandbox only. |

## Next

- [Sell it in the Hub and the Facility](gun-hub-facility.md), for a round, a magazine, or a
  gun, whose price can come from its template.
- [The Hub and the Facility](../UNITY.md#the-hub-and-the-facility) in TubeKit for Unity's manual, and the
  [Hub item recipe](../recipes/hub-item.md) for the same in code.
