# A reflex sight with a reticle of your own

A red dot sight for the game's Picatinny rails. The game's own reflex sight draws it: the reticle sits far ahead on
the sight's line, so it stays on the aim point as the head moves, and the game's sight settings menu sets its reticle,
color, brightness, and zero. The lens and the reticle picture are the mod's.

## The reticle picture

A square picture, white where the reticle is and black or clear elsewhere, with the aim point in its middle. Its width
is `reticleSize` degrees as seen through the sight: a 64 pixel picture 4 degrees wide puts a dot 12 pixels across at
0.75 degrees, about 45 minutes of angle. TubeKit for Unity writes it as `tex\<name>.f45t` (see
[unity-reflex-sight.md](unity-reflex-sight.md)), with the mark in both the color and the alpha, so the game's lens
shader reads it either way. Leave `reticle` out to use the copied game sight's own reticles.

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
      "id": "RingDot",
      "kind": "attachment",
      "name": "Ring Dot Sight",
      "mass": 0.12,
      "nodes": [
        { "name": "Hull",
          "colliders": [ { "shape": "box", "center": [0, 0.0235, 0], "size": [0.03, 0.047, 0.05], "surface": "MildSteel_10mm" } ] },
        { "name": "Base", "primitive": "cube", "materials": ["Body"], "pos": [0, 0.006, 0], "scale": [0.03, 0.012, 0.05] },
        { "name": "Hood", "primitive": "cube", "materials": ["Body"], "pos": [0, 0.0455, 0], "scale": [0.03, 0.003, 0.008] },
        { "name": "Lens", "primitive": "quad", "materials": ["Glass"], "pos": [0, 0.028, 0], "scale": [0.024, 0.024, 1],
          "reflex": { "copyFrom": "Reflex_MicroT2", "reticle": "tex/ringdot.f45t", "reticleSize": 4,
                      "colors": [[1, 0.1, 0.1], [0.1, 1, 0.1]], "brightness": [0.25, 0.5, 1, 2, 4] } },
        { "name": "RailPoint", "role": "attachPoint" }
      ],
      "grab": { "points": [ { "node": "Hull", "copyFrom": "Laser_Nstar", "copyPoint": "_MainGrip", "pos": [0, 0.05, -0.02] } ] },
      "attachment": { "kind": "optic", "railFootprint": [-0.025, 0.025], "railSoundsFrom": "Laser_Nstar" },
      "vendo": { "type": "attachment", "folders": ["item:Reflex_MicroT2"], "description": "A red ring and dot." }
    }
  ]
}
```

## In code

The node of the lens gets an `ItemReflexSight`. The rest of the item is as in [laser.md](laser.md#in-code).

```csharp
// compile: page
Texture2D picture = null;   // your own reticle picture, such as one from your asset bundle
var lens = new ItemNode
{
    // The lens is drawn in the node's x and y plane. Its z axis points from the eye to the target.
    Name = "Lens", Mesh = mod.Items.PrimitiveMesh(PrimitiveType.Quad),
    Materials = new[] { mod.Items.GameMaterial("Lens glass", color: new Color(0.3f, 0.45f, 0.5f)) },
    Position = new Vector3(0f, 0.028f, 0f), Scale = new Vector3(0.024f, 0.024f, 1f),
    ReflexSight = new ItemReflexSight
    {
        CopyFrom = "Reflex_MicroT2",
        Reticle = picture,
        ReticleSize = 4f,
        Colors = new List<Color> { new Color(1f, 0.1f, 0.1f), new Color(0.1f, 1f, 0.1f) },
        Brightness = new List<float> { 0.25f, 0.5f, 1f, 2f, 4f },
    },
};
```

## What you see

Snap **Ring Dot Sight** to a gun's top rail and look through it: a red ring with a dot in the middle sits on what the
gun points at, and stays there when you move your head. The game's sight settings menu changes its color to green,
steps its brightness from dim to bright, and zeroes it, as for the game's own sights.

## Notes

- **The lens.** The node draws the lens, a quad or a disc, and its material is replaced by the game sight's lens
  material in the game. Its z axis points from the eye to the target. A scaled lens node is drawn from a copy of its
  mesh at the node's scale, so a mesh of the package's own must be readable: TubeKit's packages are.
- **What is copied.** `copyFrom` names a game reflex or holographic sight. Its lens material, its reticles when the mod
  has none, its colors and brightness steps when the mod gives none, how far ahead it draws the reticle, and its zero
  settings are copied. `holographic` draws it as a holographic sight.
- **The settings menu.** It lists the mod's colors and steps. With a reticle of the mod's own, it lists one reticle, and
  its small picture there is the copied game sight's.
- **One sight per item.** An item has at most one reflex sight or scope.
- **The game build.** When a game update moves something sights need, `ItemFeatures.Sights` is unavailable with the
  reason, and the lens draws the mod's own material with no reticle.

See [ITEM_PACKAGE.md](../ITEM_PACKAGE.md#a-reflex-sight) and [reference/items.md](../reference/items.md#itemreflexsight).
