# A rail attachment, in the Unity editor

An item that goes on the game's Picatinny rails, slides along them, and comes off again, with the game's rail clicks.
It is made in the editor with no code. The same item in code is [rail-attachment.md](rail-attachment.md).

You need a project made and set up as [UNITY.md](../UNITY.md#make-a-project) says.

## The steps

1. **Make the item.** Select your model in the scene, or nothing, and choose **GameObject > TubeKit > Rail
   Attachment**. With nothing selected, it is a small steel block of Unity's cube. It is made with these children:

   | Child | Component | What it is |
   | --- | --- | --- |
   | `Body` | Mesh and Box Collider | What it draws and what hits (the block, or your model) |
   | `RailPoint` | TubeKit Attach Point | The point that sits on the rail, at the root's origin |
   | `Sensor` | TubeKit Mount Sensor and a Box Collider | The trigger that finds a rail |
   | `Grip` | TubeKit Grab Point | Copies the hold of the game's `Laser_Nstar` |

   On TubeKit Item: Kind Attachment, **Mounts** the Picatinny rail (`extref://footlong.base/1913Rail`), **Rail Sounds
   From** `Laser_Nstar`, **Default Surface** `MildSteel_10mm`, and the VendO folders `item:Laser_Nstar` and
   `game:ToolsAndToys`. Around your model, the root goes to its bottom, where it meets the rail. The prefab is
   selected in the Project window, and a copy of it stands in the scene to look at. The build reads the prefab.
2. **Place the attach point.** Double-click the prefab in the Project window to open it. The Scene view draws the attach point: a green arrow for y, out of the
   rail and up into the item, a blue line for z, along the rail, and the outline of a rail at both ends. Move and turn
   `RailPoint` until the drawn rail sits where the real one would under your model.
3. **Size the sensor.** Select `Sensor`. Its box is drawn in orange. Make it cover the part of the model that touches
   the rail, a few millimeters high, around the attach point.
4. **Set the footprint.** **Auto Rail Footprint** on uses the drawn length. Off, **Rail From** and **Rail To** set it in
   meters along z, and the Scene view draws them as a red line. Made from the cube it is off, with -0.03 and 0.03, the
   block's length. Made around your model it is on.
5. **Set the sounds.** **Rail Sounds From** gives the rail clicks of a game attachment. **Attach Sound** and
   **Detach Sound** in the Sounds group are your own.
6. **Check it.** Press **Check** on the item, and fix every error. Leave the prefab with the arrow at the top left of
   the Hierarchy when you are done.
7. **Test it.** Press **Test in Game** in the TubeKit window. The test puts the item on a rail of a game M4A1, takes a
   picture of it there, and takes it off again.

## What you see

The output of **Test in Game** has these lines for the item, among the others:

```text
PASS a game M4A1 spawned for the rail checks: ...
PASS RailCover: is an attachment of the game
PASS RailCover: goes on a rail of a game M4A1: ...
PASS RailCover: comes off the rail: ...
```

The pictures under the test's line show the rail cover as the game draws it: `items_RailCover.png` at rest, and
`items_RailCover_mounted.png` on the gun's rail. Check in the second that it sits on the rail, not inside it or above
it.

In the game, the VendO lists the item in the folder of the game's N-Star laser, with a side-view picture when it has
none of its own.

## Notes

- **The axes.** y points out of the mount and z runs along it. An attach point whose y points away from the item is
  a warning: the item would sit inside the gun.
- **The sensor** needs at least one Box Collider. Its boxes are the trigger whether **Is Trigger** is on or not. The
  check warns when it is more than 5 cm from the attach point.
- **Mounts.** Empty means the Picatinny rail. The search button lists the game's mount types. A mount the game does
  not have is left out with a warning in the game's log.
- **Recoil Mass.** Turn on **Override Recoil Mass** for a mass the gun feels that differs from the item's own.
- **Grab points.** **Allow Direct Grab** keeps the grab points usable while the item is mounted.
- **Primitives.** A part on Unity's own cube, sphere, capsule, cylinder, or quad is written as that shape, with no mesh
  data.

See [UNITY.md](../UNITY.md#attachments).
