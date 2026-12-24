<!-- kind: tutorial -->
# A rifle

A rifle on the game's M4A1.

![The Rail Kit rifle held still in the Indoor Range after Test in Game fired it, seen from its right side](img/gun-rifle-fired.jpg)

## What you will make

A rifle for **Rail Kit**, made on the game's M4A1. It works as the M4A1 does: it loads itself, fires in semi-automatic
and automatic, and takes the M4A1's magazines and rounds. The steps are those of [Your first pistol](gun-first-pistol.md),
with a few differences, which this page goes through.

## What you need

- [Your first pistol](gun-first-pistol.md), done once: this page does not explain **Make Sheets**, the Scene view's
  wire boxes, or **TubeKit Part** again.
- The game closed.

## Steps

1. Click an empty part of the Hierarchy, then choose **GameObject > TubeKit > Rifle**.

   A rifle of boxes appears. The folder `Assets > Rail Kit > Items` has a new prefab, **Rifle**, and the TubeKit window
   lists `Rifle   Rifle`. Its **TubeKit Firearm** says **Template** `M4A1`.

2. Press **Make Sheets** in the TubeKit window, then **Make Sheets** in the box, and wait until the game closes.

   The Output's last line names `M4A1.md` among the sheets it wrote. The sheets of your other guns, magazines, and
   rounds are read again with it.

3. Double-click the **Rifle** prefab in the Project window.

   The prefab opens. The Hierarchy shows the starter's parts under **Rifle**: **Receiver**, **Handguard**, **Barrel**,
   **BufferTube**, **Stock**, and **Grip**. Only **Receiver** has a TubeKit Part, with **Role** **Frame**. The others
   stay fixed to the frame, as the M4A1's own handguard, barrel, stock, and grip do.

   ![The Scene view on the rifle's prefab with the M4A1 drawn behind it: the receiver's green box marked 1, the gray boxes of the M4A1's hidden parts marked 2, and the M4A1's muzzle point marked 3](img/gun-rifle-scene.png)

4. Look at the Scene view.

   The M4A1 is drawn behind the boxes. The receiver's box is green (1 in the picture): your receiver replaces the
   M4A1's. Every other part of the M4A1 is gray (2 in the picture), hidden in the game. The axes named `muzzle`
   (3 in the picture) are the M4A1's muzzle. The rifle has no Muzzle point of its own, so its shots leave from there.

5. When your barrel ends somewhere else, select **Rifle** at the top of the Hierarchy, and press **Add Point** under
   **Parts and Points** on **TubeKit Firearm**.

   A child **Muzzle** appears, with a TubeKit Point of **Role** **Muzzle**, at the M4A1's muzzle. Move it to the end of
   your bore, its blue z axis along the bore. The M4A1's muzzle mount, where flash hiders and suppressors thread on,
   moves with it, so they end at your bore's end. The Rail Kit rifle keeps the starter's barrel and adds no Muzzle point.

   Where your grips are far from the M4A1's, as on a bullpup, add a point for each the same way: a child with a
   TubeKit Point of **Role** **Main Grip** or **Fore Grip**, where the hand holds your rifle. The game holds the rifle
   there, and the hand goes with it. A hand moved there in its hand shapes instead floats off the player's own hand.
   **Move Grip to Hand**, in [Shape the hand on a gun](hand-shape-gun.md), makes the point from a hand you placed.

   ![The Hands HandguardGrab inspector of a rifle whose hand is moved 30 cm back, with the line under Main marked 1 and Move Grip to Hand beside it marked 2](img/gun-rifle-move-grip.png)

6. To have a part of yours move as the M4A1's charging handle, its bolt carrier, or its trigger, select it, choose
   **Add Component > TubeKit > TubeKit Part**, and set **Role** to **Charging Handle**, **Bolt**, or **Trigger**.

   **Parts and Points** lists it, with the M4A1's part in brackets. [Parts and points](gun-parts-and-points.md) has
   every role.

7. Press the left arrow at the top of the Hierarchy. On the **Rifle** prefab's **TubeKit Item**, in the **VendO**
   group, press **+** under **Folders**, choose **Item's folder**, and type `M4A1` in the field.

   The line under the list says the rifle is listed in the folder of the M4A1, in sandbox levels.

8. Close the game, if it runs, and press **Test in Game**.

   The test fills an M4A1 magazine, seats it, chambers a round, and fires three shots. Then it sets the selector to
   automatic and holds the trigger for a moment.

9. Choose **Build and Install** with the arrow beside the big button, and press it.

   The Output ends with `Done.`

## Check it worked

The Output has these lines among its checks, each followed by what the test measured:

```text
PASS Rifle: three pulls fire three shots out of the muzzle
PASS Rifle: three cases come out
PASS Rifle: the selector takes automatic
PASS Rifle: a short held pull fires more than one shot
```

The two last checks are a rifle's: a gun whose template has an automatic mode is fired in automatic too. The picture
`items_Rifle_fired` shows the rifle after the shots. In the game, SPAWNR lists the rifle beside the M4A1.

## If it did not work

| You see | Do this |
| --- | --- |
| `Rifle: a magazine it takes and a round that magazine holds` fails | Leave **Calibers** and **Fits** on TubeKit Firearm empty, so the rifle takes the M4A1's magazines and rounds, or make a magazine and a round for the ones you set. |
| A warning `... is bound to the ..., which the template M4A1 does not have, so it is drawn on the frame.` | The M4A1 has no part of that role. Remove the TubeKit Part, or choose **Object Name** and one of its parts in the list. |
| The shots leave from the wrong place | Add a Muzzle point at the end of your bore, as in step 5. |
| In the headset the second hand floats off your fore grip | Add a Fore Grip point there, as in step 5, or press **Move Grip to Hand** on the fore grip's hand shapes. |

## Next

- [Parts and points](gun-parts-and-points.md): every role a part can have, and rails of the gun's own.
- [A magazine](gun-magazine.md): a magazine of your own look.
- [How guns are made: templates](gun-templates.md): the other game guns you can build on.
