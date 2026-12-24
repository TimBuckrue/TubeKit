<!-- kind: tutorial -->
# A bolt-action rifle

A rifle on the game's M24A1, worked by its bolt.

![The Rail Kit bolt rifle in the Indoor Range with its bolt drawn back, a plain box on the M24A1's own receiver, barrel, and stock](img/gun-bolt-action-open.jpg)

## What you will make

A bolt-action rifle for **Rail Kit**, made on the game's `M24A1`. The M24A1 does the work: its bolt, its magazine, its
trigger, recoil, sounds, and the hands' hold. You make the bolt and the trigger, and they move as the M24A1's. The
M24A1 draws the rest until your model has it.

How it loads, in the game and in the test: the bolt is turned up and drawn back, rounds go one at a time into the
magazine, and the bolt is pushed forward and turned down, which chambers the top round and cocks the rifle. After
each shot the bolt is worked again: back throws the case out, forward chambers the next round.

The roles of a bolt action:

| Role | Your part that moves as |
| --- | --- |
| **Bolt** | The bolt: it slides back and forward, and turns. |
| **Bolt Handle** | The handle, when the template turns it apart from the bolt. Otherwise put your handle under your bolt. |
| **Trigger** | The trigger. |
| **Hammer** | The cocking piece at the back of the bolt. |
| **Safety**, **Magazine Catch**, **Stock** | The template's part of that name, when its sheet lists one. |
| **Frame** | The receiver. |

The other bolt actions work the same way: `M24A2` takes a magazine of its own fit, which the test fills and seats, and
`Mosin9130` loads from stripper clips, or one round at a time as the test does.

## What you need

- [Your first pistol](gun-first-pistol.md), done once: this page does not explain **Make Sheets**, the Scene view's
  wire boxes, or **TubeKit Part** again.
- TubeKit 1.0.0 or newer, installed on RETUBED's Mods page. **Test in Game** works these guns with it.
- The game closed.

## Steps

### Make the rifle

1. Click an empty part of the Hierarchy, then choose **GameObject > TubeKit > Rifle**.

   A new prefab appears in `Assets > Rail Kit > Items`, named **Rifle**, or **Rifle 1** when you have a rifle already.

2. Right-click the new prefab in the Project window, choose **Rename**, type `BoltRifle`, and press Enter. On its
   **TubeKit Item**, set **ID** to `BoltRifle` and **Display Name** to `Bolt Rifle`.

   The TubeKit window lists `BoltRifle   Bolt Rifle` under **Items**.

3. On **TubeKit Firearm**, press the search button at the end of **Template**, and choose `M24A1` in the list.

   **Template** says `M24A1`.

4. Press **Make Sheets** in the **Template Sheet** group at the end of **TubeKit Firearm**, then **Make Sheets** in
   the box, and wait until the game closes.

   The Output's last line names `M24A1.md` among the sheets it wrote.

### Make the bolt and the trigger

5. Double-click the **BoltRifle** prefab. Select the starter's **Receiver**, **Handguard**, **Barrel**, **BufferTube**,
   **Stock**, and **Grip** in the Hierarchy, right-click them, and choose **Delete**.

   Only **BoltRifle** is left. The Scene view draws the M24A1 as gray wire boxes.

6. Right-click **BoltRifle** in the Hierarchy, and choose **3D Object > Cube**. Right-click the new **Cube**, choose
   **Rename**, type `Bolt`, and press Enter.

7. In **Transform**, set **Position** to `0`, `0.002`, `-0.09` and **Scale** to `0.025`, `0.021`, `0.048`.

   The box sits on the wire box of the M24A1's bolt. These are the numbers of the M24A1's bolt in its sheet,
   `UserSettings\TubeKit\templates\M24A1.md`.

8. Choose **Add Component > TubeKit > TubeKit Part**, and set **Role** to **Bolt**.

   A line under it names the M24A1's bolt. The bolt's wire box turns green.

9. Make a second cube under **BoltRifle** the same way, named `Trigger`, with **Position** `0`, `-0.046`, `-0.095`
   and **Scale** `0.008`, `0.058`, `0.027`. Add a **TubeKit Part** with **Role** **Trigger**.

   A thin box hangs under the receiver, on the wire box of the M24A1's trigger.

### Show the M24A1's own parts

10. Click **BoltRifle** at the top of the Hierarchy. On **TubeKit Firearm**, set **Hide Template** to **Bound** and
    **Colliders** to **Template**. Leave **Slide Travel** off.

    ![The TubeKit Firearm inspector of the bolt rifle: Template on M24A1 marked 1, and Hide Template on Bound and Colliders on Template marked 2](img/gun-bolt-action-parts.png)

    **Template** says `M24A1` (1 in the picture). With **Bound** and **Template** (2 in the picture), the M24A1 draws
    every part you have not made, with its own colliders. A bolt action has no slide to draw: with **Slide Travel**
    on, the check warns and offers **Turn Slide Travel off**.

    ![The end of the bolt rifle's TubeKit Firearm inspector: Parts and Points with the bolt's and the trigger's lines marked 1](img/gun-bolt-action-points.png)

    **Parts and Points** (1 in the picture), at the end of the inspector, lists `Bolt: bolt` and `Trigger: trigger`,
    each with the M24A1's part in brackets.

    ![The Scene view on the bolt rifle's prefab: the bolt's green box marked 1, the trigger's green box marked 2, and the M24A1's parts it still draws, in orange, marked 3](img/gun-bolt-action-scene.png)

11. Look at the Scene view.

    The bolt (1 in the picture) and the trigger (2 in the picture) are green. The orange boxes (3 in the picture) are
    the M24A1's parts it still draws in the game.

### Finish and test

12. Press the left arrow at the top of the Hierarchy. On the **BoltRifle** prefab's **TubeKit Item**, in the **VendO**
    group, press **+** under **Folders**, choose **Item's folder**, and type `M24A1` in the field.

    The line under the list says the rifle is listed in the folder of the M24A1, in sandbox levels.

13. Press **Check** in the TubeKit window.

    When your profile's **TubeKit Version** is below 1.0.0, **Problems** shows `The gun BoltRifle is built on a gun
    that does not load itself, which needs TubeKit 1.0.0 or newer. Set TubeKit Version to 1.0.0, or an older TubeKit
    leaves the gun out.`

14. Press **Set TubeKit Version to 1.0.0** on that line, then press **Check** again.

    The Output says `Check: no errors or warnings.` Your players need TubeKit 1.0.0 or newer too.

15. Close the game, if it runs, and press **Test in Game**.

    The test spawns the rifle, opens the bolt, puts rounds into its magazine one at a time, and closes the bolt, which
    cocks it. It fires once and works the bolt again, a step a frame, as a hand does.

16. Choose **Build and Install** with the arrow beside the big button, and press it.

    The Output ends with `Done.`

## Check it worked

The Output has these lines among its checks, each followed by what the test measured:

```text
PASS BoltRifle: spawns through the VendO's spawning, made from M24A1
PASS BoltRifle: its kind of action can be read
PASS BoltRifle: a round it chambers
PASS BoltRifle: the gun spawned
PASS BoltRifle: loose rounds go in with its action open
PASS BoltRifle: loaded, closed, and the safety off
PASS BoltRifle: one pull fires one shot out of the muzzle
PASS BoltRifle: it stays where it was while firing (5 mm at most)
PASS BoltRifle: the spent case leaves the gun
PASS BoltRifle: working the action feeds the next round
```

On `M24A2`, a line `its magazine ... is filled and seated` comes before the shot. The picture `items_BoltRifle_fired`
shows the rifle after the shot. In the headset, work the bolt as the M24A1's: up, back, forward, and down.

## If it did not work

| You see | Do this |
| --- | --- |
| The bolt box stays still in `items_BoltRifle_fired` or in the headset | Check that **Bolt** has a TubeKit Part with **Role** **Bolt**, and that it is directly under **BoltRifle**, not under another part with a TubeKit Part. |
| The rifle is not in the game's VendO | **TubeKit Version** is below 1.0.0, or your game's TubeKit is older than 1.0.0. Step 14, and update TubeKit on the Mods page. |
| `BoltRifle: working the action feeds the next round` fails | Only one round went in. Read the detail of `loose rounds go in with its action open`, and the run's log, as [The test failed](fix-test-failed.md) says. |

## Next

- [A break-action shotgun](gun-break-action.md): the next kind of action.
- [Parts and points](gun-parts-and-points.md): every role, and what the Action point moves on a bolt action.
- [A gun](../UNITY.md#a-gun) in TubeKit for Unity's manual: the kinds, their roles, and what this version does not do.
