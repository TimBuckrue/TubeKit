# A scope with a zoom ring

A 1x to 6x scope for the game's Picatinny rails. The game's own scope draws it: the game's scope camera draws the
magnified picture in its eyepiece, the gun's eye relief brings the eyepiece to the eye when the gun is shouldered, and
a hand that twists the zoom ring changes the zoom, as on the game's own variable scopes.

## As data only

```json
{
  "format": "tubekit.items",
  "version": 6,
  "producer": "written by hand",
  "materials": [
    { "id": "Body", "color": [0.1, 0.1, 0.11], "metal": 1.0, "roughness": 0.45 },
    { "id": "Glass", "color": [0.3, 0.45, 0.5, 0.35], "roughness": 0.1, "blend": "transparent" }
  ],
  "items": [
    {
      "id": "ZoomScope",
      "kind": "attachment",
      "name": "Zoom Scope 1-6x",
      "mass": 0.45,
      "nodes": [
        { "name": "Hull",
          "colliders": [ { "shape": "box", "center": [0, 0.046, 0], "size": [0.036, 0.092, 0.18], "surface": "MildSteel_10mm" } ] },
        { "name": "Base", "primitive": "cube", "materials": ["Body"], "pos": [0, 0.03, 0], "scale": [0.025, 0.06, 0.05] },
        { "name": "Tube", "primitive": "cylinder", "materials": ["Body"], "pos": [0, 0.075, 0],
          "rot": [0.70711, 0, 0, 0.70711], "scale": [0.03, 0.09, 0.03] },
        { "name": "Ring", "primitive": "cylinder", "materials": ["Body"], "pos": [0, 0.075, -0.06],
          "rot": [0.70711, 0, 0, 0.70711], "scale": [0.036, 0.008, 0.036] },
        { "name": "Eyepiece", "primitive": "quad", "materials": ["Glass"], "pos": [0, 0.075, -0.0905], "scale": [0.026, 0.026, 1],
          "scope": { "copyFrom": "Scope_VRZ_1_6x24mm", "objective": "Objective", "ring": "Ring", "zoom": [1, 6] } },
        { "name": "Objective", "primitive": "quad", "materials": ["Glass"], "pos": [0, 0.075, 0.0905], "scale": [0.028, 0.028, 1] },
        { "name": "RailPoint", "role": "attachPoint" }
      ],
      "grab": { "points": [ { "node": "Hull", "copyFrom": "Laser_Nstar", "copyPoint": "_MainGrip", "pos": [0, 0.1, 0.02] } ] },
      "attachment": { "kind": "optic", "railFootprint": [-0.025, 0.025], "railSoundsFrom": "Laser_Nstar" },
      "vendo": { "type": "attachment", "folders": ["item:Scope_VRZ_1_6x24mm"], "description": "A 1-6x scope." }
    }
  ]
}
```

## In code

The eyepiece's node gets an `ItemScope`. The rest of the item is as in [laser.md](laser.md#in-code), with the nodes
above.

```csharp
// compile: page
var eyepiece = new ItemNode
{
    // The eyepiece is drawn in the node's x and y plane, facing the eye. Its z axis points from the eye to the target.
    Name = "Eyepiece", Mesh = mod.Items.PrimitiveMesh(PrimitiveType.Quad),
    Materials = new[] { mod.Items.GameMaterial("Scope glass", color: new Color(0.3f, 0.45f, 0.5f)) },
    Position = new Vector3(0f, 0.075f, -0.0905f), Scale = new Vector3(0.026f, 0.026f, 1f),
    Scope = new ItemScope { CopyFrom = "Scope_VRZ_1_6x24mm", Objective = "Objective", Ring = "Ring", MinZoom = 1f, MaxZoom = 6f },
};
```

## What you see

Snap **Zoom Scope 1-6x** to a gun's top rail and shoulder the gun: the eyepiece comes to your eye and shows the range
ahead. Take hold of the ring at the back and twist it: the picture zooms from 1x to 6x, and the ring turns with it.

## Notes

- **The lenses.** The eyepiece's node draws the eyepiece and the objective's node the front lens, each a quad or a
  disc in its node's x and y plane, with the node's z axis toward the target. Their size is their width: the eye
  relief comes from the eyepiece's width and the zoom, as for the game's scopes. Their materials are replaced by the
  game scope's lens material in the game.
- **The height.** The scope's line is 75 mm over the rail here, a high mount, as on the **Scope** starter of TubeKit
  for Unity ([unity-scope.md](unity-scope.md)). Lower, a carbine's front sight stands in the middle of the picture, as
  it would through a real scope.
- **The zoom.** `zoom` is `[lowest, highest]`. Left out, the copied scope's range and ring curve are used.
  `fieldOfView` is what is seen at the lowest zoom, in degrees. Left out, the picture fills the eyepiece as the copied
  scope's does.
- **The ring.** It turns about its node's z axis, `ringTurn` degrees from the lowest zoom to the highest (the copied
  scope's when left out). TubeKit puts a grab point on it, copied from the game scope's ring, at the ring's radius. The
  ring stays usable while the scope is mounted. A scope copied from one with no ring cannot have one: the warning says
  so.
- **From code.** `item.Zoom` reads the zoom and `item.SetZoom(4f)` sets it, turning the ring.
- **Reticles.** The copied scope's reticles, colors, and brightness steps are used, and the game's sight settings menu
  changes them. `reticle` and `reticleSize` give a picture of the mod's own, as for
  [a reflex sight](reflex-sight.md#the-reticle-picture).
- **The game build.** When a game update moves something scopes need, `ItemFeatures.Scopes` is unavailable with the
  reason, and the lenses draw the mod's own materials with no picture.

See [ITEM_PACKAGE.md](../ITEM_PACKAGE.md#a-scope) and [reference/items.md](../reference/items.md#itemscope).
