# A rail laser, in the Unity editor

A laser for the game's Picatinny rails that works as the game's lasers do: the hand that holds it by its grip taps B
or Y, the beam leaves its front, and a dot sits on what the gun points at. It is made in the editor with no code. The
same laser as data and in code is [laser.md](laser.md).

You need a project made and set up as [UNITY.md](../UNITY.md#make-a-project) says.

## The steps

1. **Make the item.** With nothing selected, choose **GameObject > TubeKit > Rail Laser**. It is made of Unity's
   shapes, with these children:

   | Child | Component | What it is |
   | --- | --- | --- |
   | `Body` | Cube | The body, with its Box Collider |
   | `Emitter` | Cylinder | The glass at the front |
   | `Laser` | TubeKit Laser | Where the beam leaves, along z |
   | `RailPoint` | TubeKit Attach Point | The point that sits on the rail |
   | `Sensor` | TubeKit Mount Sensor and a Box Collider | The trigger that finds a rail |
   | `Grip` | TubeKit Grab Point | Copies the hold of the game's `Laser_Nstar`, and is the laser's switch |

   The Attachment settings have Kind Laser Light and Allow Direct Grab off: as on the game's lasers, a hand on the grip
   of the mounted laser holds the gun, and B or Y switches the laser. To put a laser on an item of your own, press **Add Laser** on its
   TubeKit Item: a `Laser` child is added at the front of what it draws.
2. **Aim the beam.** The beam leaves the `Laser` part's origin along its blue z axis. Keep that axis along the attach
   point's: the Scene view draws the beam, and a check with **Align With Rail** turns it when it is off.
3. **Set the laser.** On the TubeKit Laser: **Copy From** the game laser whose beam, dot, and clicks it copies,
   **Color** on for a color of your own (above 1 is brighter), **Range** on for a reach of your own, and **Starts On**.
4. **Keep the grip.** The game's laser switch reads the hand on the item's first grab point. Without one the laser is
   left out, and the check offers **Add Grab Point**.
5. **Test it.** Press **Test in Game** in the TubeKit window.

## What you see

After **Build and Install**, spawn **Rail Laser** in a sandbox level, put it on a gun's top rail, hold it by its grip,
and tap B or Y: the beam and its dot show where the gun points. Tap again, and they go. Put it in a pocket while it is
on: no beam shows from the pocket, and it is still on when you take it out.

## Notes

- **The button.** A TubeKit Toggle on Secondary flips with the laser. The check says so. Put the toggle on Trigger.
- **More than one.** Each part may have a TubeKit Laser. They all switch together.
- **Not on the root,** a grab point, or a round, a magazine, or a gun. The checks say where it goes.

See [UNITY.md](../UNITY.md#lasers).
