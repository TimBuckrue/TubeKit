# A scope with a zoom ring, in the Unity editor

A 1x to 6x scope for the game's Picatinny rails, drawn by the game's own scope: the game's scope camera draws the
magnified picture in the eyepiece, the eye relief brings it to the eye, and a hand that twists the ring zooms it. The
same scope as data and in code is [scope.md](scope.md).

You need a project made and set up as [UNITY.md](../UNITY.md#make-a-project) says.

## The steps

1. **Make the item.** With nothing selected, choose **GameObject > TubeKit > Scope**. Its children:

   | Child | Component | What it is |
   | --- | --- | --- |
   | `Base` | Cube | A high mount, with its Box Collider. It holds the scope's line 75 mm over the rail |
   | `Tube` | Cylinder | The body, with its Capsule Collider |
   | `Eyepiece` | Quad, TubeKit Scope | The eyepiece, facing the eye. Its z axis points to the target |
   | `Objective` | Quad | The front lens |
   | `Ring` | an empty part, with a `Band` cylinder under it | The zoom ring. It turns about its own z axis |
   | `RailPoint` | TubeKit Attach Point | The point that sits on the rail |
   | `Sensor` | TubeKit Mount Sensor and a Box Collider | The trigger that finds a rail |
   | `Grip` | TubeKit Grab Point | Copies the hold of the game's `Laser_Nstar` |

   The TubeKit Scope has Objective `Objective`, Ring `Ring`, and Zoom 1 to 6.

   For a model of your own, keep the scope's line as high: lower, a carbine's front sight, such as the game's M4A1's,
   stands in the middle of the picture.
2. **Size the lenses.** A lens's width is its size in the game: the eye relief comes from the eyepiece's width and the
   zoom, as for the game's scopes. Keep both lenses in their part's x and y plane, with z toward the target.
3. **Set the scope.** **Copy From** the game scope it copies (its ring's hold is copied too), **Zoom** for a range of
   your own, **Field Of View** for what is seen at the lowest zoom, and **Ring Turn** for how far the ring turns.
4. **Test it.** Press **Test in Game** in the TubeKit window.

## What you see

After **Build and Install**, put **Scope** on a gun's top rail and shoulder the gun: the eyepiece comes to your eye and
shows the range ahead. Take hold of the ring and twist it: the picture zooms from 1x to 6x, and the ring turns.

## Notes

- **The ring** needs an item a hand can take. A Ring on a scope whose Lowest and Highest zoom are the same turns
  nothing, and a note says so.
- **Objective and Ring** must be other parts of this item. The checks say when they are not.
- **The lens materials** are only for the editor and the VendO picture. In the game the copied scope's lens material
  draws them.

See [UNITY.md](../UNITY.md#sights-and-scopes).
