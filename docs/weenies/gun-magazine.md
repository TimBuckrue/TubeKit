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
   hangs below it, as the game's does. The game's magazine is drawn in the gun's own frame, as it sits in the gun, so
   the magazine of a slanted grip, such as the M1911A1's, is drawn slanted, and so is its stack.

4. With a model of your own, put its parts under **Magazine** so its top sits where the game's does, and delete the
   starter's boxes. Never move the root.

   If your model's feed lips sit higher, lower, or further forward than the game's, leave the rounds for now:
   [Fit the rounds to your model](#fit-the-rounds-to-your-model) moves them. The Rail Kit magazine keeps the starter's
   boxes.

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

   Off, the rounds stack as in the game's magazine. On, the stack is your own: **Top Position** and **Top Rotation**
   for the top round, **Spacing** between rounds, **Straight** before it curves, **Lean** for a raked stack, **Curve**
   and **Curve Radius** for a curved magazine, and under **Drums and Witness Holes** the values for a drum and for a
   model with witness holes. Each value you leave off keeps the game's.

### See its rounds

10. Turn on **Preview Rounds** at the bottom of **TubeKit Magazine**, then double-click the **Magazine** prefab.

    ![The Scene view on the magazine's prefab with Preview Rounds on and Rounds at 17, seen from the left: the 17 rounds in the template's double stack inside the Body marked 1, and the template's follower under the last round marked 2](img/gun-magazine-preview-scene.png)

    The Scene view draws every round the game will draw, each at its place and turn (1 in the picture), and the
    follower under the last one (2 in the picture). Inside your **Body** they show as faint outlines. Move **Rounds** to see the magazine part loaded. The line under it
    says how the rounds are drawn: as the game's round once **Read Item** has read it, else as boxes. The preview is
    your own view: nothing of it goes into the prefab or the mod. Press the left arrow at the top of the Hierarchy, and
    click the **Magazine** prefab in the Project window.

### Fit the rounds to your model

The Rail Kit magazine's boxes fit the game's rounds, so it skips this part. Do it when your model's rounds come up short
of its feed lips, sit behind them, or stack along a raked line.

11. Turn on **Own Stack**, then turn on **Top Position** and **Top Rotation**.

    ![The TubeKit Magazine inspector with Own Stack on: Top Position and Top Rotation marked 1, and Lean marked 2](img/gun-magazine-top-inspector.png)

    Both start at the game's top round (1 in the picture), so nothing moves yet.

12. With **Preview Rounds** on, double-click the **Magazine** prefab. Click the small box on the top round, then drag
    the arrows of the Move tool until the top round sits under your model's feed lips.

    ![The Scene view on a magazine with Preview Rounds on: the top round's box picked with the Move tool on it, marked 1, and the rounds below raised with it, marked 2](img/gun-magazine-top-scene.png)

    The rounds below, the follower, and the spring move with the top round (2 in the picture). Choose the Rotate tool
    to tilt the round nose up, as feed lips hold it. Click the box again to let it go. **Edit > Undo** takes a drag
    back.

    Every gun that takes the magazine feeds the round from where you put it, the game's G17s too, so the round never
    jumps as the slide strips it. Past 5 mm or 10 degrees from the game's place, the export warns that the round may
    show through a game gun's slide.

13. For a raked stack, turn on **Lean** (2 in the picture of step 11) and set it in degrees.

    Above 0, the lower rounds sit further forward. The rounds keep their turn, and the follower rides under the last
    one. Lean counts from the template's own line, and the line under it says where the stack runs against the top
    round. **Square to the Top Round** sets the lean that runs it square.

    The M1911A1's magazine rakes its stack 17.5 degrees back, so a Lean of `17.5` runs it straight down. With **Top
    Rotation** set to `0`, `0`, `0` for level rounds, **Square to the Top Round** sets `21.5`.

Three things stay as the game has them:

- The round you see is the round the gun feeds. A round drawn anywhere else would jump to the gun's place as the slide
  strips it.
- The top round never turns without the stack under it, because the game turns the stack with it. Set **Lean** to turn
  the stack back.
- The follower never follows **Per Round Position**, because the game carries it along the stack's line. Use **Lean**
  for a raked stack.

### List it and test it

14. On **TubeKit Item**, in the **VendO** group, press **+** under **Folders**, choose **Item's folder**, and type
    `GPistol_9mm_17rd_Magazine` in the field. Set **Description** to `Seventeen rounds of 9 mm for the Rail Kit
    pistol.`

    The line under the list says the magazine is listed in the folder of the game's magazine, in sandbox levels.

15. Click the **Pistol** prefab. In its **VendO** group, press **+** under **Related**, and type `Magazine`.

    The VendO shows the magazine beside the pistol. To see the magazine seated in the pistol, turn on **Preview
    Magazine** at the end of the pistol's **TubeKit Firearm**, as
    [See your magazine in the well](gun-parts-and-points.md#see-your-magazine-in-the-well) shows.

16. Close the game, if it runs, and press **Test in Game**.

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

In the game, your magazine goes into pockets and quick belt slots, spawn locks, and harnesses as the template's does.

## If it did not work

| You see | Do this |
| --- | --- |
| A warning `The model is ... mm from the body of the template ..., so it does not sit in the well.` | Move your parts up to the template's body, which the Scene view draws. The root is the point that meets the well. |
| `Magazine: filled, it holds its capacity of ...` fails | Its detail says how many rounds went in. Turn **Capacity** off to test with the template's, and read the run's log, as [The test failed](fix-test-failed.md) says. |
| `Magazine: it seats and locks in ...` fails | The root was moved, or the magazine is turned. Put the root back where the starter made it. |
| `The template's sheet is older than Preview Rounds. Make Sheets again.` under **Preview Rounds** | Press **Make Sheets** again. A sheet of an older TubeKit has no numbers to place the rounds from. |
| A warning `The top round is ... from the template's, and every gun of the template's fit feeds it from there, ...` | Check that the round still fits the game's guns, or give the magazine a fit of its own, as [A cartridge of your own](gun-own-cartridge.md) shows, if only your guns take it. |
| No box on the top round | Turn on **Own Stack** and **Preview Rounds**, and select only the magazine. |

## Next

- [A round](gun-round.md): a round of your own for the magazine.
- [Sell it in the Hub and the Facility](gun-hub-facility.md): this magazine with a price in the Hub.
- [A magazine](../UNITY.md#a-magazine) in TubeKit for Unity's manual: every field,
  [The top round](../ITEM_PACKAGE.md#the-top-round), and [Top steps](../ITEM_PACKAGE.md#top-steps) for a model with
  witness holes.
