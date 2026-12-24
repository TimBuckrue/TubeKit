<!-- kind: tutorial -->
# Test in Game from Unity

The game checks your items and levels on the desktop and takes their pictures, no headset needed.

## What you will make

A test run of **Rail Kit** in the game, from one button in the TubeKit window. The game starts in a window on your
desktop, spawns every item from the VendO, checks that it is built, draws, lies still, fits a rail, switches, feeds, and
fires, loads every level of the mod, and takes pictures of what it tested. You read the result in the TubeKit window.

## What you need

- [Your first mod, start to finish](start-first-mod.md), done: **Rail Kit** open in the TubeKit window.
- The game closed. RETUBED's own window may stay open.
- No headset. The test runs on the desktop.

## Steps

1. Close the game, if it runs.

   **Test in Game** refuses while the game runs: it starts the game itself.

2. Press **Test in Game** in the TubeKit window.

   The build runs first, as for **Build**. Then the game starts in a window on your desktop, without sound, with a new
   save folder and only TubeKit and your mod. Your own mods, settings, and saves stay as they are. While it runs, a line
   under the buttons says how long it has run, and **Cancel** stops it.

3. Leave the game's window alone until it closes by itself.

   It goes to the Hub, tests your levels and hand shapes there, loads the Indoor Range, tests every item the VendO
   lists, fires your rounds, magazines, and guns, clears everything it spawned, and quits. It takes some minutes, and
   longer with guns and levels.

4. Look at the TubeKit window.

   ![The TubeKit window after Test in Game: the test's line marked 1, the pictures under it marked 2, and the PASS lines in the Output marked 3](img/test-in-game-unity-window.png)

   The line under the buttons (1 in the picture) says `Test`, the date and time, and how many checks passed and
   failed, such as `Test 2026-12-21 14:03: 40 passed, 0 failed.` The Output (3 in the picture) says
   `Passed: 40 checks.` and lists one line per check, `PASS` or `FAIL`, each with its detail after the last colon:

   ```text
   PASS Crate: stays above the ground: ...
   ```

5. Look at the pictures under the line (2 in the picture).

   They are your items as the game draws them: each item at rest, each attachment on a rifle's rail, each light while
   its toggle is on, the hands on each shaped grip, and each level from the player's start. The name under each is the
   picture's file name, such as `Crate` or `RailLight_mounted`.

6. Click a picture.

   It opens in your picture viewer, at full size.

7. Open the folder of the test's files: press **Open Build Folder** at the right of the Output's title, then open
   `selftest_out\items`.

   It holds every picture, the results file `yourname.railkit.items.selftest.json` with each check, and the game's
   log of the run. The next **Test in Game** writes them again.

## What the test checks

For each item the VendO lists, in the Indoor Range:

- it is in the VendO's list, and spawns as the VendO spawns it
- it stays above the ground and comes to rest within 6 seconds
- its picture is not black
- an attachment goes on a rail of a game M4A1 and comes off again
- each toggle turns on and off, and the lights and parts it shows follow it
- a gun fires three shots from three pulls, ejects three cases, and stays where it was, a magazine feeds two shots, and
  a round leaves a gun of its caliber

For each level of the mod, from the Hub: it is listed in the sandbox panel, it loads, the player stands on its ground,
the VendO stands on it, its picture is not black, and leaving takes it down. For each shaped grip: the hand goes on it,
and its pictures show the wrist and the fingertips.

Items with **Listed** off are not tested. Nothing of the test is saved.
[Testing in the game](../UNITY.md#testing-in-the-game) in TubeKit for Unity's manual lists every check.

## Check it worked

The line under the buttons ends with `0 failed.`, and the pictures show your items as you made them.

## If it did not work

| You see | Do this |
| --- | --- |
| The line says `failed` and a number above 0 | Read the `FAIL` lines in the Output: each names the item and what went wrong. [The test failed](fix-test-failed.md) explains the usual ones. |
| `The game from C:\RETUBED is running (process N). Close it, then ...` | Close the game, then press **Test in Game** again. |
| A picture is black or empty | The item draws nothing the game can see, or the picture could not be taken. A black picture of an item fails its check. See [My item looks or acts wrong](fix-item-looks-wrong.md). |
| The test stops with `Stopped: the profile or its items have errors.` | Fix the errors in **Problems**, as for a build. |
| An item with **Unlock Level** is free in the Indoor Range's VendO | The Indoor Range's VendO is a sandbox one: it lists every item free, the game's too. The test checks the unlock level and the price in the Hub instead, with the game's own lists, as `<id> unlocks at level N` and `<id> costs its Hub part's price`. |
| `... unlocks at level N` failed | Read its line: the item is in the level rewards too early or not at all. Check **Unlock Level** under **Hub and Facility**. |
| **Problems** says `TubeKit for Unity is missing ... in .... Press Use RETUBED's Copy in the checklist.` | The project has its own copy of TubeKit for Unity, often one copied into `Assets`, and it lacks a file. Press **Use RETUBED's Copy** on the checklist's line about it, then press **Test in Game** again. See [Unity says something is wrong](fix-unity-messages.md#a-build). |

## Next

- [A self-test in code](test-self-test.md): checks of your own, for a code mod.
- [Testing in the game](../UNITY.md#testing-in-the-game) in TubeKit for Unity's manual: every check and every
  picture's file name.
- [Make the players' zip](release-make-zip.md): when the test passes.
