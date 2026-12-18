# A rail light with a switch, in the Unity editor

A flashlight for the game's Picatinny rails. The hand that holds it taps a button to switch it on and off, and the
beam and the glowing lens come and go with the switch. It is made in the editor with no code. The same light as data
and in code is [rail-light.md](rail-light.md).

You need a project made and set up as [UNITY.md](../UNITY.md#make-a-project) says.

## The steps

1. **Make the item.** With nothing selected, choose **GameObject > TubeKit > Rail Light**. It is made of Unity's
   cylinders, with these children:

   | Child | Component | What it is |
   | --- | --- | --- |
   | `Hull` | Box Collider | What hits |
   | `Body` | Cylinder | The dark body |
   | `Lens` | Cylinder, TubeKit Show When `Light` | The lens, an emissive URP Lit material, shown while the light is on |
   | `Beam` | Spot Light, TubeKit Show When `Light` | The beam, shining along z |
   | `RailPoint` | TubeKit Attach Point | The point that sits on the rail |
   | `Sensor` | TubeKit Mount Sensor and a Box Collider | The trigger that finds a rail |
   | `Grip` | TubeKit Grab Point | Copies the hold of the game's `Laser_Nstar` |

   The root has a **TubeKit Toggle** named `Light` on the Secondary button, off at the start. The Attachment settings
   have Kind Laser Light and a footprint from -0.04 to 0.04 m.
2. **Or wrap your own model.** Select the model in the scene first. The root goes to its bottom, the `Beam` light to
   its front, and the toggle onto the root. Add **TubeKit Show When** to your lens's part yourself,
   with Toggle Name `Light`.
3. **Aim the beam.** The light shines along its part's z axis. Turn `Beam` so its blue z points forward. Set its
   color, intensity, range, and spot angle on the Light. It must be Spot or Point.
4. **Set the switch.** On the TubeKit Toggle: **Button** Secondary (B or Y) or Trigger, **Starts On**, **Works While
   Attached**, and **Sound On** and **Sound Off** for the click.
5. **Place the attach point and the sensor** as in [unity-rail-attachment.md](unity-rail-attachment.md).
6. **Test it.** Press **Test in Game** in the TubeKit window. The test flips each toggle and checks the parts and the
   light that follow it.

## What you see

The output of **Test in Game** has these lines for the light, among the others:

```text
PASS RailLight: the toggle Light turns on
PASS RailLight: Lens shows while Light is on: ...
PASS RailLight: the light on Beam is on while Light is on: ...
PASS RailLight: the toggle Light turns off
PASS RailLight: Lens hides while Light is off: ...
PASS RailLight: the light on Beam is off while Light is off: ...
```

The pictures under the test's line show the light as the game draws it: `items_RailLight.png` at rest and dark,
`items_RailLight_mounted.png` on the rail, and `items_RailLight_Light_on.png` with the lens lit and the beam on.

Then try it in a headset after **Build and Install**: put it on a gun's rail, hold the light by its own grab, and tap
B or Y.

## Notes

- **The button.** On an attachment, Primary (A or X) also takes a held attachment off its mount. The inspector and
  the check warn. Use Secondary or Trigger.
- **Show When** hides its part, everything under it, and its light. Put it on a child part, never on the root. Its
  **Toggle Name** field lists the root's toggles.
- **A light off in the editor** still shines in the game. A note says so. Switch it with a toggle.
- **The lens** glows from its material's emission. A material that is cut out and emissive does not glow in the game.
- **The picture** shows the toggle's starting state with the item's own lights off.
- **Max Press** is 0.6 seconds by default. A longer press does not flip the switch.

See [UNITY.md](../UNITY.md#lights-and-switches).
