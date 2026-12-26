<!-- kind: tutorial -->
# A muzzle device of your own

A flash hider of your own look that threads on and works as the game's A2 flash hider does.

![The Rail Kit flash hider on the game's M4A1 in the Indoor Range, its body a plain cylinder on the muzzle](img/gun-muzzle-device-own-in-game.jpg)

## What you will make

A flash hider for **Rail Kit**, made on the game's `MuzzleDevice_A2FlashHider`. The A2 does the work: the guns it fits,
how it threads on and comes off, how much flash it hides, and the mount its suppressors go on. You make the look. The
same works for a brake, a suppressor, or a rail adapter: choose another template.

## What you need

- [Your first mod](start-first-mod.md), done once: this page does not explain the TubeKit window or Build and Install.
- TubeKit 1.4.0 or newer, installed on RETUBED's Mods page.
- The game closed.

## Steps

### Make the flash hider

1. Click an empty part of the Hierarchy, then choose **GameObject > TubeKit > Muzzle Device**.

   A new prefab appears in `Assets > Rail Kit > Items`, named **Muzzle Device**. It has a body of shapes on the A2
   flash hider, and it works in the game as it is.

2. Press **Make Sheets** in the **Template Sheet** group at the end of **TubeKit Muzzle Device**, then **Make Sheets**
   in the box, and wait until the game closes.

   The Output's last line names `MuzzleDevice_A2FlashHider.md` among the sheets it wrote.

   ![The TubeKit Muzzle Device inspector of the flash hider: Template on MuzzleDevice_A2FlashHider marked 1, and the line on its mounts marked 2](img/gun-muzzle-device-own-inspector.png)

   **Template** says `MuzzleDevice_A2FlashHider` (1 in the picture). Every value under it is off, so each is the
   template's. The line under them (2 in the picture) names the template's mounts.

### Give it your look

3. Double-click the **Muzzle Device** prefab and look at the Scene view.

   ![The Scene view on the flash hider's prefab: the A2 flash hider drawn behind the body, its thread's end at the root marked 1](img/gun-muzzle-device-own-scene.png)

   The root (1 in the picture) is the end of the thread: it meets the gun's muzzle. The body runs forward from it,
   along the blue (z) axis, as the A2 does.

4. Put your model under **Muzzle Device** in place of **Body**, its back end on the root and its front along z.

   A model longer than the A2 still fires from the A2's muzzle. Right-click the root, choose **Create Empty**, name it
   `Muzzle`, move it to your model's front end, and choose **Add Component > TubeKit > TubeKit Point** with **Role** on
   **Muzzle**. The shot and the flash then leave there.

### Finish and test

5. Press **Check** in the TubeKit window.

   The Output says `Check: no errors or warnings.`

6. Close the game, if it runs, and press **Test in Game**.

7. Choose **Build and Install** with the arrow beside the big button, and press it.

   The Output ends with `Done.`

## Check it worked

The Output has these lines among its checks, each followed by what the test measured:

```text
PASS MuzzleDevice: spawns through the VendO's spawning, made from MuzzleDevice_A2FlashHider
PASS MuzzleDevice: stays above the ground
PASS MuzzleDevice: comes to rest within 6 s
PASS MuzzleDevice: its picture is not black
PASS MuzzleDevice: goes on a game M4A1's muzzle, which the VendO lists it with
```

The picture `items_MuzzleDevice` shows the flash hider at rest as the game draws it. In the headset, spawn the M4A1
from the VendO: its list of muzzle devices has your flash hider beside the A2. Hold it to the muzzle until it snaps
on, twist it home, and fire.

## If it did not work

| You see | Do this |
| --- | --- |
| `The template ... cannot be a muzzle device's template: ...` | The thread protector is not a template: a gun's [mount cover](gun-muzzle-devices.md) does that. Choose another muzzle device with the search button beside **Template**. |
| `The template ... has no mount ..., so the Rail point on ... is not used.` | Set **Rail Name** on that TubeKit Point to one of the mounts the warning lists. |
| Your model sits in the gun's barrel, or ahead of it | Move the model so its back end is on the root. The root is where the thread ends. |

## Next

- [A muzzle device](../ITEM_PACKAGE.md#a-muzzle-device) in the format page: every field, and what a template refuses.
- [Muzzle devices and thread protectors](gun-muzzle-devices.md): the threads your own gun takes.
- [A mount on an item](item-mount-on-item.md): the same TubeKit Mount gives a muzzle device a rail of its own.
