<!-- kind: tutorial -->
# A pump shotgun

A shotgun on the game's Model37, worked by its fore-end.

![The Rail Kit shotgun in the Indoor Range, its fore-end a plain box drawn back on the Model37's own receiver, barrel, and stock](img/gun-pump-open.jpg)

## What you will make

A pump shotgun for **Rail Kit**, made on the game's `Model37`. The Model37 does the work: its tube magazine, its
fore-end and bolt carrier, its trigger, recoil, and sounds. You make the fore-end, and it moves as the Model37's. The
Model37 draws the rest until your model has it.

How it loads, in the game and in the test: shells go one at a time into the tube under the barrel. A stroke of the
fore-end, back and forward, puts a shell in the chamber, and after each shot throws the case out and chambers the next.
While the hammer is cocked the fore-end is locked: the action release, or a pull of the trigger, lets it go.

To the game, a pump gun is a self-loading gun worked by its fore-end, so it has the roles of one:

| Role | Your part that moves as |
| --- | --- |
| **Slide** | The fore-end and the bolt carrier: they move together. |
| **Bolt**, **Barrel**, **Trigger**, **Hammer**, **Safety** | The Model37's part of that name, when its sheet lists one. |
| **Frame** | The receiver. Without it, your parts are fixed to the Model37's frame anyway. |

[Parts and points](gun-parts-and-points.md) lists every role of a self-loading gun.

## What you need

- [Your first pistol](gun-first-pistol.md), done once: this page does not explain **Make Sheets**, the Scene view's
  wire boxes, or **TubeKit Part** again.
- TubeKit 1.0.0 or newer, installed on RETUBED's Mods page. **Test in Game** works these guns with it.
- The game closed.

## Steps

### Make the shotgun

1. Click an empty part of the Hierarchy, then choose **GameObject > TubeKit > Rifle**.

   A new prefab appears in `Assets > Rail Kit > Items`, named **Rifle**, or **Rifle 1** when you have a rifle already.

2. Right-click the new prefab in the Project window, choose **Rename**, type `Shotgun`, and press Enter. On its
   **TubeKit Item**, set **ID** to `Shotgun` and **Display Name** to `Shotgun`.

   The TubeKit window lists `Shotgun   Shotgun` under **Items**.

3. On **TubeKit Firearm**, press the search button at the end of **Template**, and choose `Model37` in the list.

   **Template** says `Model37`. You can also type `Model37` into the field and press Enter.

4. Press **Make Sheets** in the **Template Sheet** group at the end of **TubeKit Firearm**, then **Make Sheets** in
   the box, and wait until the game closes.

   The Output's last line names `Model37.md` among the sheets it wrote.

### Make the fore-end

5. Double-click the **Shotgun** prefab.

   The prefab opens, with the starter's rifle parts under **Shotgun**: **Receiver**, **Handguard**, **Barrel**,
   **BufferTube**, **Stock**, and **Grip**. They are the M4A1's shapes, not the Model37's.

6. Select those six, right-click them, and choose **Delete**.

   Only **Shotgun** is left in the Hierarchy. The Scene view draws the Model37 as gray wire boxes.

7. Right-click **Shotgun** in the Hierarchy, and choose **3D Object > Cube**. Right-click the new **Cube**, choose
   **Rename**, type `ForeEnd`, and press Enter.

   A cube named **ForeEnd** is under **Shotgun**.

8. In the Inspector's **Transform**, set **Position** to `0`, `-0.032`, `0.2` and **Scale** to `0.05`, `0.047`,
   `0.33`.

   The cube sits under the barrel, on the wire box of the Model37's fore-end. These are the numbers of the Model37's
   fore-end in its sheet, `UserSettings\TubeKit\templates\Model37.md`: for your own model, line it up with the
   wire box the same way.

9. Choose **Add Component > TubeKit > TubeKit Part**, and set **Role** to **Slide**.

   A line under it names the Model37's part it stands for. The fore-end's wire box turns green.

### Show the Model37's own parts

10. Click **Shotgun** at the top of the Hierarchy. On **TubeKit Firearm**, set **Hide Template** to **Bound** and
    **Colliders** to **Template**.

    ![The TubeKit Firearm inspector of the shotgun: Template on Model37 marked 1, and Hide Template on Bound and Colliders on Template marked 2](img/gun-pump-parts.png)

    **Template** says `Model37` (1 in the picture). With **Bound** (2 in the picture), the Model37 hides only the
    parts yours stand for, and draws the rest: its receiver, barrel, stock, and trigger. With **Template**, the
    shotgun has the Model37's colliders. When your model has every part, set **Hide Template** to **All**.

    ![The end of the shotgun's TubeKit Firearm inspector: Parts and Points with the fore-end's line marked 1](img/gun-pump-points.png)

    **Parts and Points** (1 in the picture), at the end of the inspector, lists `ForeEnd: slide`, with the Model37's
    part in brackets.

    ![The Scene view on the shotgun's prefab: the fore-end's green box marked 1 and the Model37's parts it still draws, in orange, marked 2](img/gun-pump-scene.png)

11. Look at the Scene view.

    Your fore-end's box is green (1 in the picture). The orange boxes (2 in the picture) are the Model37's parts it
    still draws in the game.

12. Leave **Slide Travel** off.

    On a pump gun, **Slide Travel** sets how far the fore-end is drawn to move. Off, it moves as far as the Model37's.

### Finish and test

13. Press the left arrow at the top of the Hierarchy. On the **Shotgun** prefab's **TubeKit Item**, in the **VendO**
    group, press **+** under **Folders**, choose **Item's folder**, and type `Model37` in the field.

    The line under the list says the shotgun is listed in the folder of the Model37, in sandbox levels.

14. Press **Check** in the TubeKit window.

    The Output says `Check: no errors or warnings.` A pump gun needs no newer **TubeKit Version**.

15. Close the game, if it runs, and press **Test in Game**.

    The test spawns the shotgun, puts shells into its tube, pulls the trigger once on the empty chamber to let the
    fore-end go, strokes the fore-end to chamber a shell, fires once, and strokes it again.

16. Choose **Build and Install** with the arrow beside the big button, and press it.

    The Output ends with `Done.`

## Check it worked

The Output has these lines among its checks, each followed by what the test measured:

```text
PASS Shotgun: spawns through the VendO's spawning, made from Model37
PASS Shotgun: its kind of action can be read
PASS Shotgun: a round it chambers
PASS Shotgun: the gun spawned
PASS Shotgun: loose rounds go into its magazine
PASS Shotgun: loaded, closed, and the safety off
PASS Shotgun: one pull fires one shot out of the muzzle
PASS Shotgun: it stays where it was while firing (5 mm at most)
PASS Shotgun: the spent case leaves the gun
PASS Shotgun: working the action feeds the next round
```

The picture `items_Shotgun_fired` shows the shotgun after the shot. In the headset, load it and work it as the
Model37: shells into the tube, the fore-end back and forward, and the release when the fore-end is locked.

## If it did not work

| You see | Do this |
| --- | --- |
| A warning `ForeEnd is bound to the slide, which the template Model37 does not have, ...` | **Template** is not `Model37`. Set it again, and press **Make Sheets**. |
| The fore-end does not move in `items_Shotgun_fired` or in the headset | Check that **ForeEnd** has a TubeKit Part with **Role** **Slide**, and that it is not under another part with a TubeKit Part. |
| `Shotgun: loaded, closed, and the safety off` fails | Read its detail: `closed False` means the fore-end did not chamber a shell. Look at the run's log, as [The test failed](fix-test-failed.md) says. |

## Next

- [A bolt-action rifle](gun-bolt-action.md): the next kind of action.
- [Parts and points](gun-parts-and-points.md): every role, and the Action point.
- [A gun](../UNITY.md#a-gun) in TubeKit for Unity's manual: the kinds, their roles, and what this version does not do.
