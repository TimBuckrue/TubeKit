# A cartridge of your own, in the Unity editor

A round, a magazine, and a pistol that belong together and to nothing else: the game's guns refuse your round and your
magazine, and your pistol refuses the game's. A caliber and a magazine fit of the mod's own make it, each copied from
one of the game's, with no code.

You need a project made and set up as [UNITY.md](../UNITY.md#make-a-project) says, and the round, the magazine, and
the gun recipes read once: [unity-round.md](unity-round.md), [unity-magazine.md](unity-magazine.md), and
[unity-first-gun.md](unity-first-gun.md).

## The steps

1. **Add the caliber.** Select the mod's profile. In **Definitions**, add a line: **Kind** Caliber, **ID**
   `Long9`, **Display Name** `9x21 Long`, and **Template** `RoundType_9x19mmParabellum` with the search button. The
   new caliber behaves as the game's 9x19 and is apart from it.
2. **Add the magazine fit.** Add a second line: **Kind** Magazine Fit, **ID** `Long9Fit`, **Display Name**
   `9x21 Long Magazine`, and **Template** `RC_Magazine_GPistol_9mm_FullSize`.
3. **Make the round.** **GameObject > TubeKit > Round**, as in [unity-round.md](unity-round.md). On TubeKit Round, set
   **Caliber** to `own:Long9`. The search button lists the profile's own calibers.
4. **Make the magazine.** **GameObject > TubeKit > Magazine**, as in [unity-magazine.md](unity-magazine.md). On TubeKit
   Magazine, set **Fit** to `own:Long9Fit`, and add `own:Long9` to **Calibers**.
5. **Make the pistol.** **GameObject > TubeKit > Pistol**, as in [unity-first-gun.md](unity-first-gun.md). On TubeKit
   Firearm, add `own:Long9` to **Calibers** and `own:Long9Fit` to **Fits**.
6. **Relate them.** In each item's VendO group, add the other two IDs to **Related**, so the VendO shows them together.
7. **Check it.** Press **Check** in the TubeKit window. A caliber or a fit that nothing in the mod uses is a warning on
   the profile's Definitions. An `own:` name the profile does not have is an error.
8. **Test it.** Press **Test in Game**, with the game closed.

Keep each **ID** between releases: the caliber's and the fit's content IDs are made from it.

## What you see

**Test in Game** fires the pistol with the mod's own magazine and round. For the IDs `Long9Pistol`,
`Long9Mag`, and `Long9Round`:

```text
PASS Long9Pistol: a magazine it takes and a round that magazine holds: magazine Long9Mag, round Long9Round
PASS Long9Pistol: takes a magazine of the package's own, for its own magazine fit: magazine Long9Mag
PASS Long9Pistol: fires a round of the package's own, for its own caliber: round Long9Round
PASS Long9Pistol: three pulls fire three shots out of the muzzle: 3 of 3 shots, ...
PASS Long9Mag: a gun that takes it and a round it holds: gun Long9Pistol, round Long9Round
PASS Long9Mag: it seats and locks in Long9Pistol
PASS Long9Round: a gun of its caliber and a magazine for it: gun Long9Pistol, magazine Long9Mag
```

In the game, the VendO shows the three side by side. A game G17 refuses `Long9Mag`, and a game magazine refuses
`Long9Round`.

## Notes

- **The template's numbers.** The caliber and the fit are copies of the game's 9x19 and G-pistol fit, so the round
  flies and the magazine seats as theirs do. Change the round's numbers on TubeKit Round.
- **Content ID** on a definition keeps the content ID of an earlier release. Leave it empty in a new mod.
- **Saves.** None of the three is written into saves. A save made with them loads the same without the mod.

See [UNITY.md](../UNITY.md#a-cartridge-of-your-own).
