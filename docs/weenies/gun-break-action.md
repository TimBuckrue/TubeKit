<!-- kind: tutorial -->
# A break-action shotgun

A shotgun on the game's single-barrel break action, loaded with its barrel broken open.

![The Rail Kit break shotgun in the Indoor Range broken open, its barrel a plain box tipped down on the template's hinge](img/gun-break-action-open.jpg)

## What you will make

A break-action shotgun for **Rail Kit**, made on the game's `ThrowbackSingleShotgun_12Gauge`. The template does the
work: its hinge, its top lever, its hammer, recoil, and sounds. You make the barrel, and it breaks open with the
template's. The template draws the rest until your model has it.

How it loads, in the game and in the test: the top lever is pressed, and the barrel swings down on its hinge. A shell
goes into the chamber, the barrel is shut, and the hammer is thumbed back before the pull. Opening the barrel again
throws the case out, or, on a gun with an extractor only, a hand takes it out.

The roles of a break action:

| Role | Your part that moves as |
| --- | --- |
| **Barrel** | The barrels on their hinge. A part under your barrel breaks open with it. |
| **Latch** | The top lever. |
| **Ejector** | The ejector or extractor, when you model it. |
| **Hammer** | The first hammer. A second hammer has no role: bind it by **Object Name** and the template's part in its list. |
| **Trigger**, **Safety**, **Stock** | The template's part of that name, when its sheet lists one. |
| **Frame** | The receiver. |

The hinge stays where the template has it: build your barrel to break about the same pin. For two barrels, use
`CoachGun12g`. `ContenderG2` and the derringers that break open work the same way, and a derringer with several barrels
fires them in turn.

## What you need

- [Your first pistol](gun-first-pistol.md), done once: this page does not explain **Make Sheets**, the Scene view's
  wire boxes, or **TubeKit Part** again.
- TubeKit 1.0.0 or newer, installed on RETUBED's Mods page. **Test in Game** works these guns with it.
- The game closed.

## Steps

### Make the shotgun

1. Click an empty part of the Hierarchy, then choose **GameObject > TubeKit > Rifle**.

   A new prefab appears in `Assets > Rail Kit > Items`, named **Rifle**, or **Rifle 1** when you have a rifle already.

2. Right-click the new prefab in the Project window, choose **Rename**, type `BreakShotgun`, and press Enter. On its
   **TubeKit Item**, set **ID** to `BreakShotgun` and **Display Name** to `Break Shotgun`.

   The TubeKit window lists `BreakShotgun   Break Shotgun` under **Items**.

3. On **TubeKit Firearm**, press the search button at the end of **Template**, and choose
   `ThrowbackSingleShotgun_12Gauge` in the list.

   **Template** says `ThrowbackSingleShotgun_12Gauge`.

4. Press **Make Sheets** in the **Template Sheet** group at the end of **TubeKit Firearm**, then **Make Sheets** in
   the box, and wait until the game closes.

   The Output's last line names `ThrowbackSingleShotgun_12Gauge.md` among the sheets it wrote.

### Make the barrel

5. Double-click the **BreakShotgun** prefab. Select the starter's **Receiver**, **Handguard**, **Barrel**,
   **BufferTube**, **Stock**, and **Grip** in the Hierarchy, right-click them, and choose **Delete**.

   Only **BreakShotgun** is left. The Scene view draws the shotgun as gray wire boxes.

6. Right-click **BreakShotgun** in the Hierarchy, and choose **3D Object > Cube**. Right-click the new **Cube**,
   choose **Rename**, type `Barrel`, and press Enter.

7. In **Transform**, set **Position** to `0`, `0.026`, `0.426` and **Scale** to `0.034`, `0.054`, `0.66`.

   A long box lies on the wire box of the template's barrel. These are the numbers of its barrel in its sheet,
   `UserSettings\TubeKit\templates\ThrowbackSingleShotgun_12Gauge.md`.

8. Choose **Add Component > TubeKit > TubeKit Part**, and set **Role** to **Barrel**.

   A line under it names the template's barrel. The barrel's wire box turns green. **Pivot** is not shown: the barrel
   turns about the template's hinge.

### Show the template's own parts

9. Click **BreakShotgun** at the top of the Hierarchy. On **TubeKit Firearm**, set **Hide Template** to **Bound** and
   **Colliders** to **Template**. Leave **Slide Travel** off.

   ![The TubeKit Firearm inspector of the break shotgun: Template on ThrowbackSingleShotgun_12Gauge marked 1, and Hide Template on Bound and Colliders on Template marked 2](img/gun-break-action-parts.png)

   **Template** says `ThrowbackSingleShotgun_12Gauge` (1 in the picture). With **Bound** and **Template** (2 in the
   picture), the template draws every part you have not made, with its own colliders.

   ![The end of the break shotgun's TubeKit Firearm inspector: Parts and Points with the barrel's line marked 1](img/gun-break-action-points.png)

   **Parts and Points** (1 in the picture), at the end of the inspector, lists `Barrel: barrel`, with the template's
   part in brackets.

   ![The Scene view on the break shotgun's prefab: the barrel's green box marked 1, and the template's parts it still draws, in orange, marked 2](img/gun-break-action-scene.png)

10. Look at the Scene view.

    Your barrel is green (1 in the picture). The orange boxes (2 in the picture) are the template's parts it still
    draws in the game, every part you have not made.

### Finish and test

11. Press the left arrow at the top of the Hierarchy. On the **BreakShotgun** prefab's **TubeKit Item**, in the
    **VendO** group, press **+** under **Folders**, choose **Item's folder**, and type `ThrowbackSingleShotgun_12Gauge`
    in the field.

    The line under the list says the shotgun is listed in the folder of the template, in sandbox levels.

12. Press **Check** in the TubeKit window.

    When your profile's **TubeKit Version** is below 1.0.0, **Problems** shows `The gun BreakShotgun is built on a gun
    that does not load itself, which needs TubeKit 1.0.0 or newer. ...`

13. Press **Set TubeKit Version to 1.0.0** on that line, then press **Check** again.

    The Output says `Check: no errors or warnings.` Your players need TubeKit 1.0.0 or newer too.

14. Close the game, if it runs, and press **Test in Game**.

    The test spawns the shotgun, presses the top lever so the barrel swings open, puts a shell in, shuts the barrel,
    cocks the hammer, fires once, and opens it again for the case.

15. Choose **Build and Install** with the arrow beside the big button, and press it.

    The Output ends with `Done.`

## Check it worked

The Output has these lines among its checks, each followed by what the test measured:

```text
PASS BreakShotgun: spawns through the VendO's spawning, made from ThrowbackSingleShotgun_12Gauge
PASS BreakShotgun: its kind of action can be read
PASS BreakShotgun: a round it chambers
PASS BreakShotgun: the gun spawned
PASS BreakShotgun: loose rounds go in with its action open
PASS BreakShotgun: loaded, closed, and the safety off
PASS BreakShotgun: one pull fires one shot out of the muzzle
PASS BreakShotgun: it stays where it was while firing (5 mm at most)
PASS BreakShotgun: the spent case leaves the gun
```

The detail of the last line says whether opening the barrel threw the case out, or a hand took it out after. The
picture `items_BreakShotgun_fired` shows the shotgun after the shot. In the headset, press the top lever, load, shut
the barrel, and thumb the hammer back, as on the template.

## If it did not work

| You see | Do this |
| --- | --- |
| The barrel box does not swing down with the barrel | Check that **Barrel** has a TubeKit Part with **Role** **Barrel**, directly under **BreakShotgun**. |
| Your barrel swings about the wrong place | The hinge is the template's. Move your barrel so it breaks about the template's hinge pin, which the sheet's page lists. |
| `BreakShotgun: loaded, closed, and the safety off` fails | Read its detail: which of closed and safety off is `False`. Look at the run's log, as [The test failed](fix-test-failed.md) says. |

## Next

- [A rolling-block rifle](gun-rolling-block.md): the next kind of action.
- [Parts and points](gun-parts-and-points.md): every role, and what the Action point moves on a break action.
- [A gun](../UNITY.md#a-gun) in TubeKit for Unity's manual: the kinds, their roles, and what this version does not do.
