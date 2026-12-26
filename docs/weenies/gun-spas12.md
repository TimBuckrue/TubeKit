<!-- kind: tutorial -->
# A SPAS-12

A shotgun on the game's SPAS-12, which loads itself as it fires, with a pump of your own look and a folding stock.

![The Rail Kit SPAS-12 in the Indoor Range after three shots, its pump and its stock plain boxes on the SPAS-12's own receiver and barrel](img/gun-spas12-fired.jpg)

## What you will make

A shotgun for **Rail Kit**, made on the game's `SPAS12`. The SPAS-12 does the work: its tube magazine, its action,
its pump, its folding stock, its trigger, recoil, and sounds. You make the pump and the stock, and they move as the
SPAS-12's. The SPAS-12 draws the rest until your model has it.

How it loads, in the game and in the test: shells go one at a time into the tube under the barrel. One pull of the
charging handle chambers the first, and after each shot the gun throws the case out and chambers the next by itself.
A button on the pump turns the pump into one you work by hand between shots, as on a pump gun.

To the game, the SPAS-12 is a self-loading gun, so it has the roles of one, and two of its own:

| Role | Your part that moves as |
| --- | --- |
| **Pump** | The pump: it slides apart from the bolt. |
| **Stock** | The stock: it folds with the SPAS-12's. |
| **Action Lock** | The action lock's lever, the Quick-Safety, when the SPAS-12's sheet lists one. |
| **Bolt**, **Trigger**, **Hammer**, **Safety** | The SPAS-12's part of that name. |

The action lock is the gun's Quick-Safety. A falling hammer puts it to safe, and the shell carrier rising puts it to
fire. At fire a closed bolt stays shut, so a hand racks the SPAS-12 with it at safe. The game counts it as a safety.
A test of your own takes the safety off with `Selector` before it works the action with `Cycle`, as
[SelfTestArms.Cycle](../reference/testing.md#selftestarmscycle) says.

[Parts and points](gun-parts-and-points.md) lists every role of a self-loading gun.

## What you need

- [A pump shotgun](gun-pump.md), done once: this page does not explain the starter's parts or **Hide Template**
  again.
- TubeKit 1.4.0 or newer, installed on RETUBED's Mods page. Older game builds have no SPAS-12.
- The game closed.

## Steps

### Make the shotgun

1. Click an empty part of the Hierarchy, then choose **GameObject > TubeKit > Rifle**. Rename the new prefab `Spas`,
   and on its **TubeKit Item** set **ID** to `Spas` and **Display Name** to `SPAS`.

   The TubeKit window lists `Spas   SPAS` under **Items**.

2. On **TubeKit Firearm**, press the search button at the end of **Template**, and choose `SPAS12` in the list.

   **Template** says `SPAS12`.

3. Press **Make Sheets** in the **Template Sheet** group at the end of **TubeKit Firearm**, then **Make Sheets** in
   the box, and wait until the game closes.

   The Output's last line names `SPAS12.md` among the sheets it wrote.

### Make the pump and the stock

4. Double-click the **Spas** prefab. Select the starter's six parts under **Spas**, right-click them, and choose
   **Delete**.

   Only **Spas** is left in the Hierarchy. The Scene view draws the SPAS-12 as gray wire boxes.

5. Right-click **Spas**, choose **3D Object > Cube**, and rename the cube `Pump`. In its **Transform**, set
   **Position** to `0`, `0.055`, `0.476` and **Scale** to `0.063`, `0.077`, `0.285`.

   The cube sits on the wire box of the SPAS-12's pump, under the barrel.

6. Choose **Add Component > TubeKit > TubeKit Part**, and set **Role** to **Pump**.

   A line under it names the SPAS-12's part it stands for. The pump's wire box turns green.

7. Right-click **Spas** again, choose **3D Object > Cube**, and rename the cube `Stock`. Set **Position** to `0`,
   `-0.002`, `-0.301` and **Scale** to `0.042`, `0.106`, `0.037`. Add a **TubeKit Part** and set **Role** to
   **Stock**.

   The cube sits on the butt of the SPAS-12's stock, folded out. It folds with the stock in the game.

### Show the SPAS-12's own parts

8. Click **Spas** at the top of the Hierarchy. On **TubeKit Firearm**, set **Hide Template** to **Bound** and
   **Colliders** to **Template**.

   ![The end of the SPAS's TubeKit Firearm inspector: Parts and Points with the pump's and the stock's lines marked 1](img/gun-spas12-parts.png)

   **Parts and Points** (1 in the picture), at the end of the inspector, lists `Pump: pump` and `Stock: stock`, with
   the SPAS-12's part in brackets.

   ![The Scene view on the SPAS's prefab: the pump's and the stock's green boxes marked 1 and the SPAS-12's parts it still draws, in orange, marked 2](img/gun-spas12-scene.png)

9. Look at the Scene view.

   Your two boxes are green (1 in the picture). The orange boxes (2 in the picture) are the SPAS-12's parts it still
   draws in the game.

10. Leave **Hands** as the template. Its rows show the SPAS-12's own controls, among them **Carrier Release**, the
    button that lets the shell carrier down, and **Action Lock**.

### Finish and test

11. Press the left arrow at the top of the Hierarchy. On the **Spas** prefab's **TubeKit Item**, in the **VendO**
    group, press **+** under **Folders**, choose **Item's folder**, and type `SPAS12` in the field.

    The line under the list says the shotgun is listed in the folder of the SPAS-12, in sandbox levels.

12. Press **Check** in the TubeKit window.

    A Pump or Action Lock part needs a newer TubeKit than the profile's first one. When the Output says `The gun Spas
    binds an Action Lock or a Pump part, ...`, press the **Set TubeKit Version** button on that line, then press
    **Check** again. The Output says `Check: no errors or warnings.`

13. Close the game, if it runs, and press **Test in Game**.

    The test spawns the shotgun, puts four shells into its tube, pulls the charging handle once to chamber one, and
    fires three times.

14. Choose **Build and Install** with the arrow beside the big button, and press it.

    The Output ends with `Done.`

## Check it worked

The Output has these lines among its checks, each followed by what the test measured:

```text
PASS Spas: spawns through the VendO's spawning, made from SPAS12
PASS Spas: its kind of action can be read
PASS Spas: loose rounds go into its tube
PASS Spas: working the action chambers a round, and the safety goes off
PASS Spas: three pulls fire three shots out of the muzzle
PASS Spas: three cases come out
PASS Spas: it stays where it was while firing (5 mm at most)
```

The picture `items_Spas_fired` shows the shotgun after the shots. In the headset, load it as the SPAS-12, fold the
stock, and press the pump's button to work it as a pump.

## If it did not work

| You see | Do this |
| --- | --- |
| A warning `Pump is bound to the pump, which the template SPAS12 does not have, ...` | **Template** is not `SPAS12`. Set it again, and press **Make Sheets**. |
| The pump does not move in the headset when you work it by hand | Check that **Pump** has a TubeKit Part with **Role** **Pump**, and that it is not under another part with a TubeKit Part. |
| `Spas: loose rounds go into its tube` fails | Your game is older than build v200609 and has no SPAS-12, or your TubeKit is older. Update both on RETUBED's Mods page. |
| `Spas: three pulls fire three shots out of the muzzle` fails with one shot | The SPAS-12 was a pump when the test fired it. Look at the run's log, as [The test failed](fix-test-failed.md) says. |

## Next

- [A bolt-action rifle](gun-bolt-action.md): another kind of action.
- [Parts and points](gun-parts-and-points.md): every role, and which hand works each control.
- [A gun](../UNITY.md#a-gun) in TubeKit for Unity's manual: the kinds, their roles, and what this version does not do.
