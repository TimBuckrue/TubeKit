# My item looks or acts wrong

Black, floating, upside down, too big, or falling through the floor.

Most of these, TubeKit's checks see before you build: look at **Problems** in the TubeKit window, and press **Check**
there. The rest, **Test in Game**'s pictures show, with no headset. Find what you see below.

## How it looks

| You see | Why | Do this |
| --- | --- | --- |
| The item is invisible, and **Problems** says `The item draws nothing. Add a Mesh Filter and a Mesh Renderer to a node.` | No part of it has a mesh the game draws. | Give a child a Mesh Filter and a Mesh Renderer, or put your model under the item's root. |
| A part is missing, and a note says `... has a disabled Mesh Renderer, so its mesh is left out. Enable it to export the mesh.` | A turned-off Mesh Renderer is left out. | Turn the Mesh Renderer on. |
| A part is missing, and a note says `... has a mesh but no Mesh Renderer, so it draws nothing.` | A Mesh Filter alone draws nothing. | Add a Mesh Renderer, or remove the Mesh Filter. |
| The item is black or one flat color in the game, or the test's `its picture is not black` fails | Its material uses a shader TubeKit cannot export, or its textures are missing. | Use URP Lit, Simple Lit, Unlit, or TubeKit/Item Preview. **Problems** names a material with another shader. |
| The item is far too big or too small, and **Problems** says `The item's colliders are ... m across, far larger than a hand-held item.`, or `... mm across, far smaller` | The model's units are not meters: Unity's units are meters, and some modeling programs write centimeters. | Fix the scale on the model's import settings, or scale the child that holds the model. Never the root. |
| `The root has a scale of .... The root's scale must be 1.` | The game scales items by their parts, never their root. | Press **Move the scale into the children** on the line. |
| `The item has ... triangles. Keep a hand-held item well under 100,000, or the game slows down.` | The model is too detailed for a held item. | Use a lighter model. |

## How it acts

| You see | Why | Do this |
| --- | --- | --- |
| It falls through the floor, hands cannot pick it up, and **Problems** says `The item has no colliders, so it falls through the floor and hands cannot find it.` | The game feels the item only through its colliders. | Add a Box, Sphere, or Capsule Collider, or a convex Mesh Collider, to a part. |
| It floats in the air, or hands grab it far from its body | A collider is larger than the model, or far from it. | Select each collider and look at its green outline in the Scene view. Fit it to the model. |
| `... has a ... marked Is Trigger, so it is left out.` | Only a mount sensor's collider is a trigger. | Turn off **Is Trigger** on it. |
| A test check `comes to rest within 6 s`, or `stays above the ground`, fails | The item rolls, or falls through the floor. | Fit its colliders to its model, and check **Mass** on TubeKit Item. |
| The hand holds it in a strange place | Its grab point is not where the hand should be. | Move the grab point, and shape the hand: see [Shape the hand on a prop](hand-shape-prop.md). |

## On a rail

| You see | Why | Do this |
| --- | --- | --- |
| The attachment sits inside the gun, and **Problems** says `The attach point's y axis points away from the item, so the item would sit inside the gun.` | The attach point is upside down. | Turn the attach point so its green y arrow points up into the item. Its blue z arrow runs along the rail. |
| It does not click onto a rail, and **Problems** says `The mount sensor is ... cm from the attach point.` | The sensor that finds a rail is far from where the item meets it. | Move the mount sensor around the attach point, where the item touches the rail. |
| `The mount sensor ... has a ..., and only box colliders find a mount, so it is left out. Use a Box Collider.` | A mount sensor needs a Box Collider. | Replace its collider with a Box Collider: **Add Box Collider** on TubeKit Mount Sensor. |
| It clicks onto the rail without a sound | No game item gives it rail sounds. | Set **Rail Sounds From** in the Attachment group, such as to `Laser_Nstar`. |

## After a conversion from the first game

| You see | Do this |
| --- | --- |
| The item looks washed out or too shiny | The converted materials are on TubeKit/Item Preview, with textures in the game's layout. For ordinary textures, change the material to URP Lit. |
| A converted flashlight gives no light | The light of a first-game flashlight does not convert. Add a Light, a TubeKit Toggle, and TubeKit Show When yourself. |
| Every surface sounds like steel | Where the converter knows no game surface, it uses `MildSteel_10mm`. Set **Default Surface** on TubeKit Item. |

## Next

- [Unity says something is wrong](fix-unity-messages.md): every message of the checks.
- [The test failed](fix-test-failed.md): the test's pictures and checks.
- [Checks](../UNITY.md#checks) and [Colliders and surfaces](../UNITY.md#colliders-and-surfaces) in TubeKit for
  Unity's manual.
