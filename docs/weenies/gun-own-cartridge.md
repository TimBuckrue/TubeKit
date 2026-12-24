<!-- kind: tutorial -->
# A cartridge of your own

A caliber and a magazine fit that only your round, magazine, and gun use.

## What you will make

A round, a magazine, and a pistol for **Rail Kit** that belong together and to nothing else: the game's guns refuse
your round and your magazine, and your pistol refuses the game's. A caliber and a magazine fit of the mod's own do it,
each copied from one of the game's, so the round flies and the magazine seats as the game's 9x19 and G-pistol magazine
do. The example is a 9x21 Long: the caliber `Long9`, the fit `Long9Fit`, and the items `Long9Round`, `Long9Mag`, and
`Long9Pistol`.

## What you need

- [Your first pistol](gun-first-pistol.md), [A magazine](gun-magazine.md), and [A round](gun-round.md), done once:
  this page makes one of each again, the same way.
- The game closed.

## Steps

### Add the caliber and the fit

1. Select the profile `Rail Kit` in the Project window, and find **Definitions** in the Inspector.

   **Definitions** is an empty list with a **+** button under it.

2. Press **+** under **Definitions**.

   ![The Definitions list of the Rail Kit profile with two lines: Kind marked 1, ID marked 2, and Template with its search button marked 3](img/gun-own-cartridge-definitions.png)

   A line appears with **Kind** and its list (1 in the picture), **ID** (2 in the picture), **Display Name**,
   **Template** with a search button (3 in the picture), and **Content ID**.

3. Set **Kind** to **Caliber**, **ID** to `Long9`, and **Display Name** to `9x21 Long`. Press the search button of
   **Template**, and choose `RoundType_9x19mmParabellum`.

   The caliber behaves as the game's 9x19, and is a caliber apart from it.

4. Press **+** again. Set **Kind** to **Magazine Fit**, **ID** to `Long9Fit`, **Display Name** to
   `9x21 Long Magazine`, and **Template** to `RC_Magazine_GPistol_9mm_FullSize`.

   Leave **Content ID** empty on both lines. It keeps the content ID of an earlier release only.

### Make the round, the magazine, and the pistol

5. Choose **GameObject > TubeKit > Round** with nothing selected. Rename the new prefab `Long9Round`, and set its
   **ID** to `Long9Round` and its **Display Name** to `9x21 Long`.

6. On its **TubeKit Round**, press the search button of **Caliber**, and choose `own:Long9`.

   The list names it `9x21 Long, the mod's own`. **Caliber** says `own:Long9`.

7. Choose **GameObject > TubeKit > Magazine** with nothing selected. Rename the new prefab `Long9Mag`, and set its
   **ID** to `Long9Mag` and its **Display Name** to `9x21 Long Magazine`.

8. On its **TubeKit Magazine**, set **Fit** to `own:Long9Fit` with its search button. Press **+** under
   **Calibers**, and on the new line choose `own:Long9` with its search button, or type it.

   The magazine takes only the Long9 rounds, and only a well of the Long9Fit takes it.

9. Choose **GameObject > TubeKit > Pistol** with nothing selected. Rename the new prefab `Long9Pistol`, and set its
   **ID** to `Long9Pistol` and its **Display Name** to `9x21 Long Pistol`.

10. On its **TubeKit Firearm**, press **+** under **Calibers** and set the new line to `own:Long9`, then press **+**
    under **Fits** and set the new line to `own:Long9Fit`, each with its search button.

    The pistol takes only the Long9 rounds and magazines.

11. In each of the three items' **VendO** group, add the other two IDs to **Related**.

    The VendO shows the three side by side.

### Check and test

12. Press **Check** in the TubeKit window.

    The Output says `Check: no errors or warnings.` A caliber or a fit that nothing uses is a warning on the profile,
    and an `own:` name the profile does not have is an error on the item.

13. Close the game, if it runs, and press **Test in Game**.

    The test fires the pistol with your magazine and your round, since its caliber and its fit are your own, and seats
    the magazine in your pistol. It checks that your round is drawn the size of the game's 9x19 round, in the magazine
    and as an item.

## Check it worked

The Output has these lines among its checks, each followed by what the test measured:

```text
PASS Long9Pistol: a magazine it takes and a round that magazine holds
PASS Long9Pistol: takes a magazine of the package's own, for its own magazine fit
PASS Long9Pistol: fires a round of the package's own, for its own caliber
PASS Long9Pistol: three pulls fire three shots out of the muzzle
PASS Long9Mag: a gun that takes it and a round it holds
PASS Long9Mag: it seats and locks in Long9Pistol
PASS Long9Round: a gun of its caliber and a magazine for it
PASS Long9Round: drawn in Long9Mag, it fits the box of its template round Round_9x19mm_FMJ_115gr (1.5 mm)
PASS Long9Round: drawn as an item, it fits the box of its template round Round_9x19mm_FMJ_115gr (1.5 mm)
```

In the game, a game G17 refuses `Long9Mag`, and a game magazine refuses `Long9Round`.

Keep each **ID** in every release: the caliber's and the fit's content IDs are made from it, and players' saves and
other mods know them by it.

## If it did not work

| You see | Do this |
| --- | --- |
| `The Caliber own:Long9 names no caliber of the profile's definitions. ...` | The profile has no caliber with that ID. Check the line in **Definitions**: its **Kind** must be **Caliber**, and its **ID** written the same. |
| `The Caliber own:Long9 names a caliber of the mod's own, but no profile lists the round, so it has none. ...` | The round is in no profile, so its calibers are not known. Drag its prefab onto **Items** in the TubeKit window, with this profile open. |
| A warning on the profile that no round has the caliber `Long9` | Set **Caliber** on `Long9Round` to `own:Long9`, as in step 6. |
| `Long9Pistol: a magazine it takes and a round that magazine holds` fails | The pistol's **Fits** and the magazine's **Fit**, or the pistol's and the magazine's **Calibers**, do not name the same definitions. |

## Next

- [Parts and points](gun-parts-and-points.md): a well of your own for your magazine, with Well and Well Entry.
- [A cartridge of your own](../UNITY.md#a-cartridge-of-your-own) in TubeKit for Unity's manual: every field of a
  definition.
- [Sell it in the Hub and the Facility](gun-hub-facility.md): prices for all three.
