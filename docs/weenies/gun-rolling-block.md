<!-- kind: tutorial -->
# A rolling-block rifle

A rifle on the game's rolling block, loaded with its block rolled back.

![The action of the Rail Kit block rifle in the Indoor Range, close up: its hammer back and its block rolled open, both plain boxes on the template's receiver](img/gun-rolling-block-open.jpg)

## What you will make

A rolling-block rifle for **Rail Kit**, made on the game's `RollingBlockRifle8x50`. The template does the work: its
hammer, its breech block, its ejector, recoil, and sounds. You make the block and the hammer, and they turn as the
template's. The template draws the rest until your model has it.

How it loads, in the game and in the test: the hammer is cocked, and the block is rolled back, which throws out what
was in the chamber. A round goes in, and the block is rolled forward. After the shot, the block rolls back again and
the case leaves.

The roles of a rolling block:

| Role | Your part that moves as |
| --- | --- |
| **Breech Block** | The block: it rolls back about its pin to open the chamber. |
| **Hammer** | The hammer: it rolls back about its own pin. |
| **Ejector** | The ejector, when you model it. |
| **Trigger**, **Safety**, **Stock** | The template's part of that name, when its sheet lists one. |
| **Frame** | The receiver. |

The block and the hammer turn about the template's pins. Build yours on the same pins. For a hammer of your own
layout, turn on **Pivot** on its TubeKit Part and put its node's origin on your pin. `RollingBlockCreedmoor` and
`RollingBlock1867Pistol` work the same way.

## What you need

- [Your first pistol](gun-first-pistol.md), done once: this page does not explain **Make Sheets**, the Scene view's
  wire boxes, or **TubeKit Part** again.
- TubeKit 1.0.0 or newer, installed on RETUBED's Mods page. **Test in Game** works these guns with it.
- The game closed.

## Steps

### Make the rifle

1. Click an empty part of the Hierarchy, then choose **GameObject > TubeKit > Rifle**.

   A new prefab appears in `Assets > Rail Kit > Items`, named **Rifle**, or **Rifle 1** when you have a rifle already.

2. Right-click the new prefab in the Project window, choose **Rename**, type `BlockRifle`, and press Enter. On its
   **TubeKit Item**, set **ID** to `BlockRifle` and **Display Name** to `Block Rifle`.

   The TubeKit window lists `BlockRifle   Block Rifle` under **Items**.

3. On **TubeKit Firearm**, press the search button at the end of **Template**, and choose `RollingBlockRifle8x50` in
   the list.

   **Template** says `RollingBlockRifle8x50`.

4. Press **Make Sheets** in the **Template Sheet** group at the end of **TubeKit Firearm**, then **Make Sheets** in
   the box, and wait until the game closes.

   The Output's last line names `RollingBlockRifle8x50.md` among the sheets it wrote.

### Make the block and the hammer

5. Double-click the **BlockRifle** prefab. Select the starter's **Receiver**, **Handguard**, **Barrel**,
   **BufferTube**, **Stock**, and **Grip** in the Hierarchy, right-click them, and choose **Delete**.

   Only **BlockRifle** is left. The Scene view draws the rifle as gray wire boxes.

6. Right-click **BlockRifle** in the Hierarchy, and choose **3D Object > Cube**. Right-click the new **Cube**, choose
   **Rename**, type `BreechBlock`, and press Enter.

7. In **Transform**, set **Position** to `0.006`, `0.046`, `0.062` and **Scale** to `0.029`, `0.05`, `0.043`, the
   numbers of the template's block in its sheet, `UserSettings\TubeKit\templates\RollingBlockRifle8x50.md`. Choose
   **Add Component > TubeKit > TubeKit Part**, and set **Role** to **Breech Block**.

   A line under it names the template's block, and its wire box turns green. **Pivot** is not shown: the Action point
   places the block.

8. Make a second cube under **BlockRifle** the same way, named `Hammer`, with **Position** `0`, `0.039`, `0.03` and
   **Scale** `0.017`, `0.063`, `0.044`. Add a **TubeKit Part** with **Role** **Hammer**.

   **Pivot** is shown and off: the hammer turns about the template's pin. When the template's pivot is more than 5 mm
   from your node, a blue line says how far.

### Show the template's own parts

9. Click **BlockRifle** at the top of the Hierarchy. On **TubeKit Firearm**, set **Hide Template** to **Bound** and
   **Colliders** to **Template**. Leave **Slide Travel** off.

   ![The TubeKit Firearm inspector of the block rifle: Template on RollingBlockRifle8x50 marked 1, and Hide Template on Bound and Colliders on Template marked 2](img/gun-rolling-block-parts.png)

   **Template** says `RollingBlockRifle8x50` (1 in the picture). With **Bound** and **Template** (2 in the picture),
   the template draws every part you have not made, with its own colliders.

   ![The end of the block rifle's TubeKit Firearm inspector: Parts and Points with the block's and the hammer's lines marked 1](img/gun-rolling-block-points.png)

   **Parts and Points** (1 in the picture), at the end of the inspector, lists `BreechBlock: breech block` and
   `Hammer: hammer`, each with the template's part in brackets.

   ![The Scene view on the block rifle's prefab: the block's green box marked 1, the hammer's green box marked 2, and the template's parts it still draws, in orange, marked 3](img/gun-rolling-block-scene.png)

10. Look at the Scene view.

    The block (1 in the picture) and the hammer (2 in the picture) are green. The orange boxes (3 in the picture) are
    the template's parts it still draws in the game.

### Finish and test

11. Press the left arrow at the top of the Hierarchy. On the **BlockRifle** prefab's **TubeKit Item**, in the
    **VendO** group, press **+** under **Folders**, choose **Item's folder**, and type `RollingBlockRifle8x50` in the
    field.

    The line under the list says the rifle is listed in the folder of the template, in sandbox levels.

12. Press **Check** in the TubeKit window.

    When your profile's **TubeKit Version** is below 1.0.0, **Problems** shows `The gun BlockRifle is built on a gun
    that does not load itself, which needs TubeKit 1.0.0 or newer. ...`

13. Press **Set TubeKit Version to 1.0.0** on that line, then press **Check** again.

    The Output says `Check: no errors or warnings.` Your players need TubeKit 1.0.0 or newer too.

14. Close the game, if it runs, and press **Test in Game**.

    The test spawns the rifle, cocks the hammer, rolls the block open, puts a round in, rolls it shut, fires once, and
    rolls the block open again for the case.

15. Choose **Build and Install** with the arrow beside the big button, and press it.

    The Output ends with `Done.`

## Check it worked

The Output has these lines among its checks, each followed by what the test measured:

```text
PASS BlockRifle: spawns through the VendO's spawning, made from RollingBlockRifle8x50
PASS BlockRifle: its kind of action can be read
PASS BlockRifle: a round it chambers
PASS BlockRifle: the gun spawned
PASS BlockRifle: loose rounds go in with its action open
PASS BlockRifle: loaded, closed, and the safety off
PASS BlockRifle: one pull fires one shot out of the muzzle
PASS BlockRifle: it stays where it was while firing (5 mm at most)
PASS BlockRifle: the spent case leaves the gun
```

The picture `items_BlockRifle_fired` shows the rifle after the shot. In the headset, cock the hammer, roll the block
back, load, and roll it forward, as on the template.

## If it did not work

| You see | Do this |
| --- | --- |
| Your hammer turns about the wrong place | Move the **Hammer** node's origin onto the template's pin, or turn on **Pivot** and put the origin on your own pin. |
| A warning `... the Action point places the breech block, so Pivot is ignored. Turn Pivot off.` | **Pivot** was on before you chose **Breech Block**. Press **Turn Pivot off** on the warning's line. |
| `BlockRifle: the spent case leaves the gun` fails | Read its detail, and the run's log, as [The test failed](fix-test-failed.md) says. |

## Next

- [A revolver](gun-revolver.md): the last kind of action.
- [Parts and points](gun-parts-and-points.md): every role, Pivot, and what the Action point moves on a rolling block.
- [A gun](../UNITY.md#a-gun) in TubeKit for Unity's manual: the kinds, their roles, and what this version does not do.
