<!-- kind: tutorial -->
# Sell it in the Hub and the Facility

A price, an unlock level, and a chance to find it on a chip in Facility runs.

![The Rail Kit magazine's page in a VendO that charges as the Hub's does, with its price in Meat, Mustard, and Metal marked 1 and its description marked 2](img/gun-hub-facility-price-in-hub.jpg)

## What you will make

The Rail Kit magazine sold in the Hub's VendO for 40 Meat, 10 Mustard, and 25 Metal from the start, and found by
chance on a chip in the VendOs of two Facility levels. The same group sells a round or a gun. Without it, your items
are in the VendOs of sandbox levels only, such as the Indoor Range.

Props and attachments are sold the same way, with one difference: they have no template, so they need a price of
their own. [Sell a prop or an attachment in the Hub](item-hub-facility.md) covers them.

## What you need

- [A magazine](gun-magazine.md), done: the Rail Kit's **Magazine**, listed in the VendO.
- TubeKit 1.3.0 or newer, installed on RETUBED's Mods page.
- The game closed.
- For step 9: your headset and its VR app running, as for playing. The desktop has no wrist to turn.

## Steps

### Set the price

1. Click the **Magazine** prefab in the Project window, and open the **Hub and Facility** group of its **TubeKit
   Item**.

   The group has one box, **In The Hub And Facility**, off. The picture shows the group as this page leaves it.

   ![The Hub and Facility group of the magazine: In The Hub And Facility marked 1, Meat, Mustard, and Metal marked 2, the recycle line marked 3, Unlock By Level and Unlock Level marked 4, and Chip Levels and Chip Chance marked 5](img/gun-hub-facility-group.png)

2. Check **In The Hub And Facility** (1 in the picture).

   **Meat**, **Mustard**, and **Metal** appear, each off and saying `template's`, with a line under them: `Off: the
   template's price. It recycles by the game's rule on the price it has`. A round, a magazine, or a gun left off costs
   what its template costs in the game.

3. Turn on the switches of **Meat**, **Mustard**, and **Metal** (2 in the picture), and set them to `40`, `10`, and
   `25`.

   Each may be 0 to 30000. The line under them (3 in the picture) now says what the RecyclR pays back, by the game's
   rule: `Recycles for 5, 1, 3 at the start and 20, 5, 12 at the last upgrade`.

### Set when it is sold

4. Leave **Unlock By Level** on, and set **Unlock Level** to `1` (4 in the picture).

   Every VendO that charges lists the magazine from player level 1, the start. A higher level keeps it from a player
   until that level. With **Unlock By Level** off, only a chip sells it.

5. Open the list of **Chip Levels** (5 in the picture), and check **Upper Reach** and **Infected Reach**.

   **Chip Chance** appears, at `0.25`. In a Facility run, each VendO of those two levels carries the magazine on a chip
   with a chance of 1 in 4. **Everything** in the list picks every level with a VendO.

6. Look at the line under **Folders**, in the **VendO** group.

   It ends with `, and in the Hub and the Facility from the start.`

7. Press **Check** in the TubeKit window.

   The Output says `Check: no errors or warnings.` When it warns `The mod has items in the Hub and the Facility, which
   need TubeKit 1.0.0 or newer. ...`, set **TubeKit Version** in the window's **Mod** group to `1.0.0`, and press
   **Check** again.

### Turn it on in your game, and buy it

8. Choose **Build and Install** with the arrow beside the big button, and press it.

   The Output ends with `Done.`

9. In RETUBED, press **Play**. In the Hub, turn the inside of your wrist toward your face to open the wrist menu.
   Press the **RETUBED** tab, then **TubeKit**, and set **Mod Items in Hub and Facility** to **On**.

   ![TubeKit's page on the wrist menu, with the switch Mod Items in Hub and Facility marked 1 and the line Restart the game to apply marked 2](img/gun-hub-facility-switch.jpg)

   The page says `Restart the game to apply`: the switch takes effect when the game starts again. The Hub sells mod
   items only with this switch on. It also
   keeps every mod item you have across a level change, a Facility run, and a restart. Each player turns it on in their
   own game: it is off at first. The same switch is `ModItemsInVault` under `[Saves]` in
   `C:\RETUBED\recompdata\mods\BepInEx\config\retubed.tubekit.cfg`.

10. Quit the game, press **Play** again, and go to the Hub's VendO. Press **SPAWNR**, and find the magazine in the
    folder of the game's G-pistol magazine.

    The magazine's page shows its price, 40, 10, and 25, and its description. **Spawn** buys it when you have that
    much of each.

## Check it worked

- **Test in Game** passes `<id> unlocks at level 1` for the magazine. The Indoor Range's VendO lists every item free,
  so the test checks the unlock and the price in the Hub, with `ModItemsInVault` on for its run.
- The Hub's VendO lists the magazine with its price, as in the picture at the top of this page.
- Buying it takes the price from your Meat, Mustard, and Metal, and the magazine stays with you in the vault, the
  InVentO, the pockets, and the quick belt, after a restart too.
- In Facility runs on Upper Reach and Infected Reach, a VendO now and then shows it on a chip.

## If it did not work

| You see | Do this |
| --- | --- |
| The Hub's VendO does not list the magazine | **Mod Items in Hub and Facility** on the **TubeKit** page of the wrist menu's **RETUBED** tab is off, or was turned on without starting the game again, or your player level is below **Unlock Level**. |
| Your Hub has no VendO | A new save starts without one. The VendOs of Facility runs sell the magazine too, from its unlock level. |
| `In The Hub And Facility needs the VendO part. Turn on Listed in the VendO settings, or turn In The Hub And Facility off.` | Press **Turn on Listed** on the line. |
| `Meat is 40000, more than a player can ever hold (30000). Lower it.` | Press **Lower it to 30000**, or set a lower price. A price above 5000 is a warning: a Facility VendO holds no more, so only the Hub sells it. |

## Next

- [The Hub and the Facility](../UNITY.md#the-hub-and-the-facility) in TubeKit for Unity's manual: every field.
- [hub-item.md](../recipes/hub-item.md): the same sale written in code.
- [Make the players' zip](release-make-zip.md): your mod for other players, who turn on **Mod Items in Hub and Facility** too.
