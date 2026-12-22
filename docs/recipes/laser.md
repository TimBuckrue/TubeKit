# A rail laser

A laser for the game's Picatinny rails that works as the game's lasers do. The hand that holds it by its grip, on the
gun or off it, taps B or Y to switch it. The beam leaves its front, and a dot sits where the beam meets the world. The
beam's look, the dot, and the switch clicks are the game's own, copied from a game laser. Only the color and the reach
are the mod's. It is made twice here: once as data only, and once in code.

## As data only

Put this in `items\items.json` beside the DLL, and set `"items": "items"` in `tubekit.json`. The plugin is the one in
[rail-light.md](rail-light.md#as-data-only).

```json
{
  "format": "tubekit.items",
  "version": 6,
  "producer": "written by hand",
  "materials": [
    { "id": "Body", "color": [0.1, 0.1, 0.11], "metal": 1.0, "roughness": 0.45 }
  ],
  "items": [
    {
      "id": "GreenLaser",
      "kind": "attachment",
      "name": "Green Laser",
      "mass": 0.09,
      "nodes": [
        { "name": "Hull",
          "colliders": [ { "shape": "box", "center": [0, 0.0125, 0], "size": [0.03, 0.025, 0.07], "surface": "MildSteel_10mm" } ] },
        { "name": "Body", "primitive": "cube", "materials": ["Body"], "pos": [0, 0.0125, 0], "scale": [0.03, 0.025, 0.07] },
        { "name": "Emitter", "pos": [0, 0.0125, 0.036],
          "laser": { "copyFrom": "Laser_Nstar", "color": [0, 1, 0], "range": 200 } },
        { "name": "RailPoint", "role": "attachPoint" },
        { "name": "Sensor", "role": "mountTrigger", "pos": [0, 0.002, 0],
          "colliders": [ { "shape": "box", "size": [0.02, 0.008, 0.06] } ] }
      ],
      "grab": { "points": [ { "node": "Hull", "copyFrom": "Laser_Nstar", "copyPoint": "_MainGrip" } ] },
      "attachment": { "kind": "laserlight", "railFootprint": [-0.035, 0.035], "allowDirectGrab": false,
                      "railSoundsFrom": "Laser_Nstar" },
      "vendo": { "type": "attachment", "folders": ["item:Laser_Nstar"],
                 "description": "A green laser for any Picatinny rail. Tap B or Y to switch it." }
    }
  ]
}
```

## In code

`src\GreenLaser.cs`:

```csharp
// compile: file
using System.Collections;
using BepInEx;
using TubeKit;
using UnityEngine;

[BepInPlugin("yourname.greenlaser", "Green Laser", "1.0.0")]
[BepInDependency(TubeKitInfo.Guid, "0.1.0")]
public class GreenLaser : BaseUnityPlugin
{
    const string Donor = "Laser_Nstar";
    TubeMod mod;

    void Awake()
    {
        mod = TubeMod.Register(this);
        mod.Vendo.Add(new VendoItemDefinition
        {
            Id = "GreenLaser",
            Name = "Green Laser",
            Description = "A green laser for any Picatinny rail. Tap B or Y to switch it.",
            Type = VendoItemType.Attachment,
            MassKg = 0.09f,
            Folders = { VendoFolderRef.OfGameItem(Donor) },
            Spawn = Spawn,
        });
    }

    IEnumerator Spawn(VendoSpawnRequest request)
    {
        if (!request.MustFinishNow)
            yield return mod.Items.Template(Donor).Wait();
        var spec = new ItemSpec
        {
            Name = "Green Laser",
            MassKg = 0.09f,
            Nodes =
            {
                new ItemNode
                {
                    Name = "Hull",
                    Colliders = { new ItemCollider { Center = new Vector3(0f, 0.0125f, 0f), Size = new Vector3(0.03f, 0.025f, 0.07f), Surface = "MildSteel_10mm" } },
                },
                new ItemNode
                {
                    Name = "Body", Mesh = mod.Items.PrimitiveMesh(PrimitiveType.Cube),
                    Materials = new[] { mod.Items.GameMaterial("Green Laser body", color: new Color(0.1f, 0.1f, 0.11f)) },
                    Position = new Vector3(0f, 0.0125f, 0f), Scale = new Vector3(0.03f, 0.025f, 0.07f),
                },
                new ItemNode
                {
                    // The beam leaves the node's origin along its z axis.
                    Name = "Emitter", Position = new Vector3(0f, 0.0125f, 0.036f),
                    Laser = new ItemLaser { CopyFrom = Donor, Color = Color.green, Range = 200f },
                },
                new ItemNode { Name = "RailPoint", Role = ItemRoles.AttachPoint },
            },
            Grab = new GrabSpec { GrabPoints = { new GrabPointSpec { Node = "Hull", CopyFrom = Donor, CopyGrabPoint = "_MainGrip" } } },
            Attachment = new AttachmentSpec { Kind = AttachmentKind.LaserLight, RailFootprint = new Vector2(-0.035f, 0.035f), AllowDirectGrab = false, RailSoundsFrom = Donor },
        };
        BuiltItem laser = mod.Items.Build(spec, request.Position, request.Rotation);
        if (laser == null)
        {
            request.Fail("the laser could not be built");
            yield break;
        }
        request.Done(laser.Root);
    }
}
```

## What you see

In a sandbox level's VendO, **Green Laser** is beside the game's N-Star laser. Spawn it and snap it to a gun's top
rail. Hold the gun by the laser's grip and tap B or Y: a green beam leaves its front, and a green dot sits on
whatever the gun points at. Tap again, and the beam and the dot go. Put it in a pocket while it is on: no beam shows
from the pocket, and it is still on when you take it out, as the game's lasers are.

## Notes

- **The switch is the game's.** The game's laser reads the hand on the item's first grab point, so a laser needs a
  grab point. Without one it is left out with a warning. A toggle of the item on the same button flips with it.
- **The grip while mounted.** The game's lasers let no hand take them off by their grip while they are mounted: a
  hand on the grip holds the gun, and B or Y switches the laser. `allowDirectGrab` false does the same for yours.
- **What is copied.** `copyFrom` names a game laser. Its beam, its dot, the layers the beam stops on, and its switch
  sounds are copied. `color` (it may go above 1 for a brighter beam) and `range` are the mod's, and the game laser's
  when left out. `on` switches it on when it is built.
- **From code.** `item.IsLaserOn` reads it and `item.SetLaser(true)` switches every laser of the item, with no sound.
- **Where it points.** The beam runs along the laser node's +z. On an attachment, turn that node as the attach point
  is turned, and the beam goes where the gun points.
- **More than one.** An item may have several lasers, one per node. They all switch together.
- **The game build.** When a game update moves something lasers need, `ItemFeatures.Lasers` is unavailable with the
  reason, and items are built without their lasers.

See [ITEM_PACKAGE.md](../ITEM_PACKAGE.md#a-laser) and [reference/items.md](../reference/items.md#itemlaser).
