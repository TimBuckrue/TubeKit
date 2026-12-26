<!-- kind: tutorial -->
# Muzzle devices and thread protectors

The muzzle devices your gun takes, chosen with a checkbox each, and a thread protector that is gone while one is on.

![Rail Kit's pistol with the game's Magma 45 suppressor screwed on and its thread protector gone, in the Indoor Range](img/gun-muzzle-devices-in-game.jpg)

## What you will make

Your pistol from [Your first pistol](gun-first-pistol.md) takes the game's muzzle devices of two threads, and a brass
thread protector sits on its muzzle until a device goes on.

Four things to know first:

- A gun takes a muzzle device when its muzzle mount has the mount type the device goes on. The game's flash hiders and
  brakes go on the narrow thread, and each carries a quick-detach mount of its own for its suppressor. A thread-on
  suppressor goes on the thread itself.
- Until you change a box, the gun takes the template's: the G17 has the narrow thread, so your pistol takes what goes
  on it. A template with no muzzle mount, such as a revolver, gets one at your **Muzzle** point when you check a type.
- A muzzle device of your own look goes on these threads too: see
  [A muzzle device of your own](gun-muzzle-device-own.md).
- A mod that chooses its muzzle mounts or has a mount cover needs TubeKit 1.2.0 or newer. TubeKit sets the mod's
  **TubeKit Version** for you.

## What you need

- [Your first pistol](gun-first-pistol.md), done. The pistol has a **Muzzle** point.
- A game content list made by TubeKit 1.2.0 or newer: press **Refresh** beside the content list in the TubeKit window
  when the inspector asks for it.
- The game closed.

## Steps

### Choose the muzzle devices

1. Double-click the pistol's prefab in the Project window, and select its root in the Hierarchy.

   **TubeKit Firearm** has a **Muzzle Mounts** group, with a checkbox for each of the game's muzzle mount types by the
   name the game gives it. The narrow thread is checked and marked `(template's)`, and the line under the boxes says
   `template's: ` and its name.

2. Check the large pistol thread. Hold the pointer on a box to see its ID: this one is `MuzzleThreaded_LargePistol`.

   ![The TubeKit Firearm inspector of the pistol: its Muzzle Mounts checkboxes with both pistol threads checked marked 1, Takes No Muzzle Device marked 2, and Muzzle Thread Length marked 3](img/gun-muzzle-devices-mounts.png)

   Both threads are checked now (1 in the picture), and a **Template's** button under the boxes clears your choice
   again. Check none of them, or turn on **Takes No Muzzle Device** (2 in the picture), and no muzzle device goes on
   the gun. Leave **Muzzle Thread Length** off (3 in the picture): it keeps the template's thread length, which sets
   how many turns screw a device home. **Hands** under it is for [one hand or both](gun-parts-and-points.md#one-hand-or-both).

### Add the thread protector

3. Right-click the pistol's root in the Hierarchy, and choose **3D Object > Cylinder**.

   The pistol has a new child, **Cylinder**. Rename it `Protector`.

4. Set the **Position** of **Protector** to your **Muzzle** point's, `0.008` further along z. Set its **Rotation** to
   `90`, `0`, `0`, and its **Scale** to `0.013`, `0.008`, `0.013`.

   A short cylinder sits on the end of the barrel, along the bore. Give it a material of your own.

5. With **Protector** selected, choose **Add Component > TubeKit > TubeKit Mount Cover**.

   ![The TubeKit Mount Cover inspector of the protector: Mount marked 1, While Mounted marked 2, and the line under them marked 3](img/gun-muzzle-devices-cover.png)

   **Mount** says **Muzzle** (1 in the picture) and **While Mounted** says **Hide** (2 in the picture). The line under
   them (3 in the picture) says `Hidden while something is on the muzzle mount, with everything under it. Its colliders
   stay.`

   **Show** does the other way round: a part drawn only while a device is on, such as a longer barrel or bare threads.
   **Rail** in **Mount** follows a rail instead of the muzzle, the one you choose in **Rail Name**.

### Test it

6. Close prefab mode, close the game if it runs, and press **Build and Install** in the TubeKit window.

   The Problems list has no warning about the muzzle. The output ends with `Build: ok`.

## Check it worked

Start RETUBED, load the Indoor Range, and spawn your pistol from the VendO, where
[Your first pistol](gun-first-pistol.md) found it. The protector is on its muzzle. The VendO lists the muzzle devices
of both threads beside the pistol. Spawn the game's Magma 45 suppressor from there, and hold it to the pistol's
muzzle until it snaps on, then twist it home. The protector is gone, and the shot comes out of the suppressor's end,
with the suppressor's sound and flash. Take the suppressor off and the protector is back.

## If it did not work

| You see | Do this |
| --- | --- |
| `No game content list, or one older than TubeKit 1.2.0` under **Muzzle Mounts** | Press **Refresh** beside the content list in the TubeKit window. A full content ID typed into the list still works. |
| `... is not a muzzle mount type of the game, so no muzzle device goes on it.` | You checked a type that is a rail's or another mount's. Uncheck it. |
| The protector is always drawn | The gun takes no muzzle device, or **Mount** names a rail it does not have. The Problems list says which: see [Unity messages](fix-unity-messages.md). |

## Next

- [Parts and points](gun-parts-and-points.md): where the **Muzzle** point puts the mount.
- [The full reference](../UNITY.md#muzzle-mounts-and-mount-covers): every field of **Muzzle Mounts** and **TubeKit Mount Cover**.
- [A muzzle device of your own](gun-muzzle-device-own.md): a flash hider, a brake, or a suppressor of your own look.
