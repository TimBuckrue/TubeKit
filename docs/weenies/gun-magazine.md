<!-- kind: tutorial -->
# A magazine

A magazine with its own look, capacity, and rounds you see.

![The Rail Kit magazine seated in a game G17 in the Indoor Range, seen from the left side below the grip](img/gun-magazine-seated.jpg)

## What you will make

A pistol magazine for **Rail Kit**, made on the game's 17-round G-pistol magazine, `GPistol_9mm_17rd_Magazine`. The
game's magazine does the work: its fit in the well, its feed, its follower, and the hands' hold. You bring the look,
and the capacity when it differs. Every G17, and every gun that takes the same magazines, takes it, the pistol of
[Your first pistol](gun-first-pistol.md) among them.

## What you need

- [Your first pistol](gun-first-pistol.md), done once: this page does not explain **Make Sheets** or the Scene view's
  wire boxes again.
- The game closed.

## Steps

### Make the magazine

1. Click an empty part of the Hierarchy, then choose **GameObject > TubeKit > Magazine**.

   A magazine of two black boxes appears. The folder `Assets > Rail Kit > Items` has a new prefab, **Magazine**, and
   the TubeKit window lists `Magazine   Magazine`. Its **TubeKit Magazine** says **Template**
   `GPistol_9mm_17rd_Magazine`.

2. Press **Make Sheets** in the **Template Sheet** group at the end of **TubeKit Magazine**, then **Make Sheets** in
   the box, and wait until the game closes.

   The Output's last line names `GPistol_9mm_17rd_Magazine.md` among the sheets it wrote.

3. Double-click the **Magazine** prefab.

   ![The Scene view on the magazine's prefab: the template's top round marked 1 and the line of its stack marked 2, behind the magazine's Body and Base](img/gun-magazine-stack-scene.png)

   The game's magazine is drawn behind your **Body** and **Base**, with its top round (1 in the picture) and the line
   its rounds stack along (2 in the picture). The magazine's root is the point that meets the gun's well: your model
   hangs below it, as the game's does.

4. With a model of your own, put its parts under **Magazine** so its top sits where the game's does, and delete the
   starter's boxes. Never move the root.

   The top round's place is the game's and cannot change: the gun's slide is set to take a round from there. The
   Rail Kit magazine keeps the starter's boxes.

5. Press the left arrow at the top of the Hierarchy, and click the **Magazine** prefab in the Project window.

   ![The TubeKit Magazine inspector of the Rail Kit magazine: Fit marked 1, Capacity and Visible Rounds marked 2, Hide Template marked 3, and Own Stack marked 4](img/gun-magazine-inspector.png)

### Set what it holds and shows

6. Look at **Fit** (1 in the picture).

   Empty, it shows `template's`: the magazine has the fit of the game's G-pistol magazine, so every gun that takes
   those takes this one. A fit of your own is in [A cartridge of your own](gun-own-cartridge.md).

7. Look at **Capacity** and **Visible Rounds** (2 in the picture).

   Both are off and say `template's`, with the game magazine's numbers beside them now that a sheet is made. To hold
   more, turn on **Capacity** and set it, such as `33`: the game's stack is lengthened to it. **Visible Rounds** is how
   many rounds are drawn, from the top. The Rail Kit magazine keeps the template's 17.

8. Look at **Hide Template** (3 in the picture).

   **Auto** hides the game magazine's body once a part of yours draws, and keeps its follower, spring, and rounds.
   **All** hides those too. **Follower**, below, names a part of yours that is drawn as the follower.

9. Leave **Own Stack** off (4 in the picture).

   Off, the rounds stack as in the game's magazine. On, the stack is your own: **Spacing** between rounds,
   **Straight** before it curves, **Curve** and **Curve Radius** for a curved magazine, **Per Round Position** and
   **Per Round Rotation** for a drum, and **Top Steps** for a model with witness holes.

### List it and test it

10. On **TubeKit Item**, in the **VendO** group, press **+** under **Folders**, choose **Item's folder**, and type
    `GPistol_9mm_17rd_Magazine` in the field. Set **Description** to `Seventeen rounds of 9 mm for the Rail Kit
    pistol.`

    The line under the list says the magazine is listed in the folder of the game's magazine, in sandbox levels.

11. Click the **Pistol** prefab. In its **VendO** group, press **+** under **Related**, and type `Magazine`.

    The VendO shows the magazine beside the pistol.

12. Close the game, if it runs, and press **Test in Game**.

    The test fills the magazine, seats it in a gun that takes it, fires two shots, and takes it out again. The gun is
    your own pistol when one of your guns takes it, else a game gun.

## Check it worked

The Output has these lines among its checks, each followed by what the test measured:

```text
PASS Magazine: spawns through the VendO's spawning, made from GPistol_9mm_17rd_Magazine
PASS Magazine: a gun that takes it and a round it holds
PASS Magazine: filled, it holds its capacity of 17
PASS Magazine: it seats and locks in Pistol
PASS Magazine: it feeds two shots
PASS Magazine: it comes out of the gun
```

The gun named is the one the test chose. The picture `items_Magazine` shows the magazine at rest as the game draws it.

## If it did not work

| You see | Do this |
| --- | --- |
| A warning `The model is ... mm from the body of the template ..., so it does not sit in the well.` | Move your parts up to the template's body, which the Scene view draws. The root is the point that meets the well. |
| `Magazine: filled, it holds its capacity of ...` fails | Its detail says how many rounds went in. Turn **Capacity** off to test with the template's, and read the run's log, as [The test failed](fix-test-failed.md) says. |
| `Magazine: it seats and locks in ...` fails | The root was moved, or the magazine is turned. Put the root back where the starter made it. |

## Next

- [A round](gun-round.md): a round of your own for the magazine.
- [Sell it in the Hub and the Facility](gun-hub-facility.md): this magazine with a price in the Hub.
- [A magazine](../UNITY.md#a-magazine) in TubeKit for Unity's manual: every field, and
  [Top steps](../ITEM_PACKAGE.md#top-steps) for a model with witness holes.
