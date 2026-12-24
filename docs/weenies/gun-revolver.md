<!-- kind: tutorial -->
# A revolver

A revolver on the game's Python, loaded with its cylinder swung out.

![The Rail Kit revolver in the Indoor Range with its cylinder swung out and loaded, the cylinder a plain shape on the Python's own frame and barrel](img/gun-revolver-open.jpg)

## What you will make

A revolver for **Rail Kit**, made on the game's `PythonRevolver`. The Python does the work: its cylinder, its crane,
its double-action trigger, its hammer, recoil, and sounds. You make the cylinder, the hammer, and the trigger, and they
move as the Python's. The Python draws the rest until your model has it.

How it loads, in the game and in the test: the cylinder swings out on its crane, rounds go into its chambers one at a
time, and it is pushed back in. A double-action pull turns the cylinder and drops the hammer. To unload, the cylinder
swings out again, and the ejector rod pushes the cases out. The Python's speedloaders fit your revolver too.

The roles of a revolver:

| Role | Your part that moves as |
| --- | --- |
| **Cylinder** | The cylinder: it turns with every shot, and swings out with the crane. |
| **Crane** | The crane, the arm that swings the cylinder out. Give it a node of its own, and never put the cylinder's node under it. |
| **Latch** | The cylinder latch. |
| **Ejector** | The ejector rod. |
| **Hammer**, **Trigger** | The hammer and the trigger. |
| **Stock**, **Frame** | The template's part of that name, and the frame. |

The game puts the rounds in the Python's chambers, so line your cylinder up with the Python's, which the sheet draws.
`Model442Revolver` works the same way.

**Single action.** The game's revolvers also fire single action, with the hammer thumbed back first. A test on the
desktop has no thumb to hold the hammer, so **Test in Game** fires your revolver double action. In the headset, thumb
the hammer back as on the Python.

## What you need

- [Your first pistol](gun-first-pistol.md), done once: this page does not explain **Make Sheets**, the Scene view's
  wire boxes, or **TubeKit Part** again.
- TubeKit 1.0.0 or newer, installed on RETUBED's Mods page. **Test in Game** works these guns with it.
- The game closed.

## Steps

### Make the revolver

1. Click an empty part of the Hierarchy, then choose **GameObject > TubeKit > Pistol**.

   A new prefab appears in `Assets > Rail Kit > Items`, named **Pistol**, or **Pistol 1** when you have a pistol
   already.

2. Right-click the new prefab in the Project window, choose **Rename**, type `Revolver`, and press Enter. On its
   **TubeKit Item**, set **ID** to `Revolver` and **Display Name** to `Revolver`.

   The TubeKit window lists `Revolver   Revolver` under **Items**.

3. On **TubeKit Firearm**, press the search button at the end of **Template**, and choose `PythonRevolver` in the list.

   **Template** says `PythonRevolver`.

4. Press **Make Sheets** in the **Template Sheet** group at the end of **TubeKit Firearm**, then **Make Sheets** in
   the box, and wait until the game closes.

   The Output's last line names `PythonRevolver.md` among the sheets it wrote.

### Make the cylinder, the hammer, and the trigger

5. Double-click the **Revolver** prefab. Select the starter's **Frame**, **Grip**, **TriggerGuard**,
   **TriggerGuardFront**, **Slide**, and **Muzzle** in the Hierarchy, right-click them, and choose **Delete**.

   Only **Revolver** is left. A revolver has no slide, and without a Muzzle point the shots leave from the Python's
   own muzzle. The Scene view draws the Python as gray wire boxes.

6. Right-click **Revolver** in the Hierarchy, and choose **3D Object > Cylinder**. Right-click the new **Cylinder**,
   choose **Rename**, type `Cylinder`, and press Enter.

7. In **Transform**, set **Position** to `0`, `-0.012`, `0.002`, **Rotation** to `90`, `0`, `0`, and **Scale** to
   `0.039`, `0.021`, `0.039`.

   A short drum lies along the bore, on the wire box of the Python's cylinder. These are the numbers of the Python's
   cylinder in its sheet, `UserSettings\TubeKit\templates\PythonRevolver.md`.

8. Choose **Add Component > TubeKit > TubeKit Part**, and set **Role** to **Cylinder**.

   A line under it names the Python's cylinder, and its wire box turns green. **Pivot** is not shown: the Action point
   places the cylinder.

9. Make two cubes under **Revolver** the same way: `Hammer`, with **Position** `0`, `-0.014`, `-0.046` and **Scale**
   `0.01`, `0.052`, `0.034`, and `Trigger`, with **Position** `0`, `-0.052`, `-0.014` and **Scale** `0.006`, `0.035`,
   `0.026`. Give each a **TubeKit Part**, with **Role** **Hammer** and **Trigger**.

   A box stands behind the cylinder, and a thin one hangs under it, each on the wire box of the Python's part.

### Show the Python's own parts

10. Click **Revolver** at the top of the Hierarchy. On **TubeKit Firearm**, set **Hide Template** to **Bound** and
    **Colliders** to **Template**.

    ![The TubeKit Firearm inspector of the revolver: Template on PythonRevolver marked 1, and Hide Template on Bound and Colliders on Template marked 2](img/gun-revolver-parts.png)

    **Template** says `PythonRevolver` (1 in the picture). With **Bound** and **Template** (2 in the picture), the
    Python draws every part you have not made, with its own colliders.

    ![The end of the revolver's TubeKit Firearm inspector: Parts and Points with the cylinder's, the hammer's, and the trigger's lines marked 1](img/gun-revolver-points.png)

    **Parts and Points** (1 in the picture), at the end of the inspector, lists `Cylinder: cylinder`, `Hammer: hammer`,
    and `Trigger: trigger`, each with the Python's part in brackets.

    ![The Scene view on the revolver's prefab: the cylinder's green box marked 1, the hammer's green box marked 2, and the Python's parts it still draws, in orange, marked 3](img/gun-revolver-scene.png)

11. Look at the Scene view.

    The cylinder (1 in the picture) and the hammer (2 in the picture) are green, and so is the trigger under them. The
    orange boxes (3 in the picture) are the Python's parts it still draws in the game: the crane among them, which
    swings your cylinder out.

### Finish and test

12. Press the left arrow at the top of the Hierarchy. On the **Revolver** prefab's **TubeKit Item**, in the **VendO**
    group, press **+** under **Folders**, choose **Item's folder**, and type `PythonRevolver` in the field.

    The line under the list says the revolver is listed in the folder of the Python, in sandbox levels.

13. Press **Check** in the TubeKit window.

    When your profile's **TubeKit Version** is below 1.0.0, **Problems** shows `The gun Revolver is built on a gun
    that does not load itself, which needs TubeKit 1.0.0 or newer. ...`

14. Press **Set TubeKit Version to 1.0.0** on that line, then press **Check** again.

    The Output says `Check: no errors or warnings.` Your players need TubeKit 1.0.0 or newer too.

15. Close the game, if it runs, and press **Test in Game**.

    The test spawns the revolver, swings the cylinder out and holds it there, puts six rounds in, pushes it in, fires
    one double-action pull, and swings it out again for the ejector rod.

16. Choose **Build and Install** with the arrow beside the big button, and press it.

    The Output ends with `Done.`

## Check it worked

The Output has these lines among its checks, each followed by what the test measured:

```text
PASS Revolver: spawns through the VendO's spawning, made from PythonRevolver
PASS Revolver: its kind of action can be read
PASS Revolver: a round it chambers
PASS Revolver: the gun spawned
PASS Revolver: loose rounds go in with its action open
PASS Revolver: loaded, closed, and the safety off
PASS Revolver: one pull fires one shot out of the muzzle
PASS Revolver: it stays where it was while firing (5 mm at most)
PASS Revolver: the spent case leaves the gun
```

The detail of `loose rounds go in` says `6 went in`. The picture `items_Revolver_fired` shows the revolver after the
shot.

## If it did not work

| You see | Do this |
| --- | --- |
| An error `... is bound to a part, and it is under ..., which is bound to a part too, ...` | The cylinder's node is under another bound node, such as the crane's. Move it directly under **Revolver**. |
| The rounds show beside your cylinder in the game | Line your cylinder up with the Python's, which the Scene view draws: the game puts the rounds in the Python's chambers. |
| The hammer stays down when you thumb it in a test of your own | A desktop test cannot hold a hammer back. `run.Arms.Cock` says so for a revolver. See [Fire a gun in a test](test-fire-a-gun.md). |

## Next

- [Parts and points](gun-parts-and-points.md): every role, and what the Action point moves on a revolver.
- [A gun](../UNITY.md#a-gun) in TubeKit for Unity's manual: the kinds, their roles, and what this version does not do.
- [Shape the hand on a gun](hand-shape-gun.md): the grip and the trigger finger on your revolver.
