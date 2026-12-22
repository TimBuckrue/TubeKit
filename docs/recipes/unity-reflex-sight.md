# A reflex sight with a reticle of your own, in the Unity editor

A red dot sight for the game's Picatinny rails, drawn by the game's own reflex sight: the reticle stays on the aim
point as the head moves, and the game's sight settings menu sets its color, brightness, and zero. The same sight as
data is [reflex-sight.md](reflex-sight.md).

You need a project made and set up as [UNITY.md](../UNITY.md#make-a-project) says.

## The steps

1. **Make the item.** With nothing selected, choose **GameObject > TubeKit > Reflex Sight**. Its children:

   | Child | Component | What it is |
   | --- | --- | --- |
   | `Base` | Cube | The base, with its Box Collider |
   | `Hood` | `Left`, `Right`, and `Top` cubes | The hood around the lens |
   | `Lens` | Quad, TubeKit Reflex Sight | The lens. Its z axis points from the eye to the target |
   | `RailPoint` | TubeKit Attach Point | The point that sits on the rail |
   | `Sensor` | TubeKit Mount Sensor and a Box Collider | The trigger that finds a rail |
   | `Grip` | TubeKit Grab Point | Copies the hold of the game's `Laser_Nstar` |

   The Attachment settings have Kind Optic.
2. **Draw the reticle.** Make a square picture, white where the reticle is and black or clear elsewhere, with the aim
   point in its middle: a dot, a ring, or a chevron. Turn on **Read/Write** in its import settings.
3. **Set the sight.** On the TubeKit Reflex Sight: **Copy From** the game sight it copies, **Reticle** your picture,
   **Reticle Size** how wide the whole picture is seen, in degrees, **Colors** and **Brightness** for steps of your own,
   and **Holographic** to draw it as a holographic sight. Leave Reticle empty to use the game sight's reticles.
4. **Keep the lens on the line.** The lens's z axis is the sight's line. The Scene view draws it, and a check with
   **Align With Rail** turns it when it is off the attach point's.
5. **Test it.** Press **Test in Game** in the TubeKit window.

## What you see

After **Build and Install**, put **Reflex Sight** on a gun's top rail and look through it: your reticle sits on what
the gun points at, and stays there as your head moves. The game's sight settings menu steps its colors and brightness
and zeroes it.

## Notes

- **The lens material** you give the Quad is only for the editor and the VendO picture. In the game the copied sight's
  lens material draws the lens.
- **The picture.** The export writes the mark into both the color and the alpha, so the game's lens shader reads it
  either way. A picture that is not square, or not marked Read/Write, gets a note.
- **One sight per item.** A second TubeKit Reflex Sight or TubeKit Scope in the item is an error.

See [UNITY.md](../UNITY.md#sights-and-scopes).
