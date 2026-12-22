<!-- kind: tutorial -->
# A round

A cartridge with its own look, speed, and damage.

## What you will make

A hot 9 mm load for **Rail Kit**, made on the game's 115 grain 9x19 round, `Round_9x19mm_FMJ_115gr`, and 10 percent
faster. It is a new load of the game's 9x19 caliber, so every magazine and gun that takes 9x19 takes it. The game's
round does the work: its caliber, its ballistics, and the spent case. You bring the look and the numbers.

## What you need

- [Your first pistol](gun-first-pistol.md), done once: this page does not explain **Make Sheets** or the Scene view's
  wire boxes again.
- The game closed.

## Steps

### Make the round

1. Click an empty part of the Hierarchy, then choose **GameObject > TubeKit > Round**.

   A small round of a brass cylinder and a copper bullet appears. The folder `Assets > Rail Kit > Items` has a new
   prefab, **Round**, and the TubeKit window lists `Round   Round`. Its **TubeKit Round** says **Template**
   `Round_9x19mm_FMJ_115gr`.

2. Press **Make Sheets** in the **Template Sheet** group at the end of **TubeKit Round**, then **Make Sheets** in the
   box, and wait until the game closes.

   The Output's last line names `Round_9x19mm_FMJ_115gr.md` among the sheets it wrote.

3. Double-click the **Round** prefab.

   The Scene view draws the box of the game's live round around your **Case** and **Bullet**. The round's root is the
   case head, the flat end, and its blue z axis points toward the bullet.

4. With a model of your own, put its parts under **Round**, the case head at the root and the bullet along z, the size
   of the box, and delete the starter's shapes. Give each drawn part one mesh with one material.

   A round far from its template's size is a warning, which names both sizes. The Rail Kit round keeps the starter's
   shapes.

5. Press the left arrow at the top of the Hierarchy, and click the **Round** prefab in the Project window.

   ![The TubeKit Round inspector of the Rail Kit round, with Velocity Scale turned on at 1.1 marked 1, and Own Projectile marked 2](img/gun-round-inspector.png)

### Set its numbers

6. On **TubeKit Round**, turn on the switch before **Velocity Scale** (1 in the picture), and set it to `1.1`.

   The round leaves the barrel 1.1 times as fast as the game's 115 grain round. **Velocity**, above it, sets a speed in
   meters a second instead: use one of the two, never both.

7. Leave the other numbers off.

   Each says `template's`, and keeps the game round's number. **Pressure Scale** changes how a gas gun cycles,
   **Recoil Scale** the kick, **Spread** and **Inaccuracy** the scatter. **Projectiles** is how many leave a shot,
   such as the pellets of a shell. **Own Projectile** (2 in the picture), on, gives the bullet a mass, a size, and a
   **Damage Scale** of its own.

8. Leave **Live Nodes** and **Spent Nodes** empty.

   A live round draws every part, and after a shot the game draws its own spent case. For a spent case of your own,
   put its parts in **Spent Nodes** and the live round's parts in **Live Nodes**.

### List it and test it

9. On **TubeKit Item**, set **Display Name** to `9x19 +P`. In the **VendO** group, press **+** under **Folders**,
   choose **Item's folder**, and type `Round_9x19mm_FMJ_115gr` in the field.

   The line under the list says the round is listed in the folder of the game's round, in sandbox levels.

   With **Folders** empty, the VendO lists the round in Tools and Toys, as it lists every item of yours, and the line
   says so. The folder of its template is never chosen by itself: add the line to put the round beside the game's.

10. Click the **Pistol** prefab. In its **VendO** group, press **+** under **Related**, and type `Round`.

    The VendO shows the round beside the pistol.

11. Close the game, if it runs, and press **Test in Game**.

    The test loads your round into a magazine of a gun of its caliber, your own pistol and magazine first, and checks
    that the magazine draws it where and as large as it draws the game's 115 grain round. It checks the round as an
    item the same way. It fires your round, then fires the game's round from the same gun, and compares their speeds.

## Check it worked

The Output has these lines among its checks, each followed by what the test measured:

```text
PASS Round: spawns through the VendO's spawning, made from Round_9x19mm_FMJ_115gr
PASS Round: a gun of its caliber and a magazine for it
PASS Round: drawn in Magazine, it fits the box of its template round Round_9x19mm_FMJ_115gr (1.5 mm)
PASS Round: drawn as an item, it fits the box of its template round Round_9x19mm_FMJ_115gr (1.5 mm)
PASS Round: fired from Pistol, a projectile leaves faster than 0 m/s
PASS Round: the muzzle velocity is 1.1 times its template's within 5 %
```

The detail of the last line gives both speeds, such as `371.0 m/s, expected 370.6 from Round_9x19mm_FMJ_115gr at
336.9 m/s`. Your numbers differ. The picture `items_Round` shows the round as the game draws it.

In a game magazine or chamber, the game draws your round with your model and throws out your spent case. The game's
own saves keep a round of yours in a game magazine as the game round it was made from, so a save loads the same
without your mod.

## If it did not work

| You see | Do this |
| --- | --- |
| `Set Velocity or Velocity Scale, not both.` | Turn one of the two off. |
| `The round's model is ... mm off the live round of the template ...` | The model's case head is not at the root. Press **Move the model onto the template's round**, or move your parts so the case head sits on the root and the bullet points along +z. |
| `Round: drawn ..., it fits the box of its template round ...` fails | Its detail gives both boxes in millimeters. A model larger than the template's round, or off it, shows through the magazine and the gun. Fix its parts as the line above says, then test again. |
| `The round is ... mm long and ... mm across, and the live round of the template ... is ...` | Check the model's scale, and that z points to the bullet, or choose a template of its size. |
| `Round: fired from ..., a projectile leaves faster than 0 m/s` fails | **Projectiles** is on at 0, which makes a blank. Turn it off. |

## Next

- [A cartridge of your own](gun-own-cartridge.md): a caliber only your gun takes.
- [Sell it in the Hub and the Facility](gun-hub-facility.md): a price for your round in the Hub.
- [A round](../UNITY.md#a-round) in TubeKit for Unity's manual: every field.
