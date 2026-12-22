# A VendO item with a supplied picture

An item in the VendO of every sandbox level, with a picture you made. The VendO lists it in a game folder, shows your
picture and description, and spawns it through your routine.

## The picture

A PNG beside the DLL. The VendO shows every picture at 3:1 from a 1024 x 512 texture. Make it one of two ways:

- **1024 x 512, squeezed.** Draw the item 1.5 times narrower than it is, as the game's own pictures are. Use
  `VendoIcon.FromFile(path)`.
- **1536 x 512, true to 3:1.** Draw it as it looks. Use `VendoIcon.FromFile(path, trueAspect: true)`, and TubeKit
  squeezes it.

A picture made at 2:1 and not squeezed looks stretched in the VendO. Use the game's gray ground (134, 134, 132) to match
its pictures, or let TubeKit draw one: see [vendo-picture.md](vendo-picture.md).

## The code

`src\SteelPlate.cs`. Ship `steel_plate.png` beside the DLL: list it in `tubekit.json` under `bundles`, which
`build --install` and the zip both put beside the DLL.

```csharp
// compile: file
using System.Collections;
using BepInEx;
using TubeKit;
using UnityEngine;

[BepInPlugin("yourname.steelplate", "Steel Plate", "1.0.0")]
[BepInDependency(TubeKitInfo.Guid, "0.1.0")]
public class SteelPlate : BaseUnityPlugin
{
    TubeMod mod;

    void Awake()
    {
        mod = TubeMod.Register(this);
        VendoItem plate = mod.Vendo.Add(new VendoItemDefinition
        {
            Id = "SteelPlate",
            Name = "Steel Plate",
            Description = "A 30 cm steel plate on a stand. It rings when shot.",
            Type = VendoItemType.Misc,
            MassKg = 12f,
            Bounds = new Bounds(new Vector3(0f, 0.5f, 0f), new Vector3(0.4f, 1f, 0.4f)),
            Folders = { VendoFolderRef.FirstOf(VendoFolderRef.Game("Props/Target"), VendoFolderRef.Game("ToolsAndToys")) },
            Icon = VendoIcon.FromFile(mod.Paths.InPlugin("steel_plate.png"), trueAspect: true),
            Placement = VendoPlacement.InFrontOfVendo,
            Spawn = Spawn,
        });
        plate.Spawned += go => mod.Log.Debug("Steel Plate spawned, " + plate.Spawns + " this session.");
        plate.Status.Changed += f => mod.Log.Debug("Steel Plate in the VendO: " + f);
    }

    IEnumerator Spawn(VendoSpawnRequest request)
    {
        var steel = mod.Items.GameMaterial(new MaterialDescription { Name = "Plate steel", Color = new Color(0.3f, 0.3f, 0.32f), Metal = 1f, Roughness = 0.5f });
        var mesh = mod.Items.PrimitiveMesh(PrimitiveType.Cube);   // Unity's unit cube, sized by each node's Scale
        var spec = new ItemSpec
        {
            Name = "Steel Plate",
            MassKg = 12f,
            Nodes =
            {
                new ItemNode
                {
                    Name = "Plate", Mesh = mesh, Materials = new[] { steel },
                    Position = new Vector3(0f, 0.85f, 0f), Scale = new Vector3(0.3f, 0.3f, 0.01f),
                    Colliders = { new ItemCollider { Size = Vector3.one, Surface = "MildSteel_10mm" } },
                },
                new ItemNode
                {
                    Name = "Stand", Mesh = mesh, Materials = new[] { steel },
                    Position = new Vector3(0f, 0.35f, 0f), Scale = new Vector3(0.04f, 0.7f, 0.04f),
                    Colliders = { new ItemCollider { Size = Vector3.one, Surface = "MildSteel_10mm" } },
                },
                new ItemNode
                {
                    Name = "Foot", Mesh = mesh, Materials = new[] { steel },
                    Position = new Vector3(0f, 0.01f, 0f), Scale = new Vector3(0.4f, 0.02f, 0.4f),
                    Colliders = { new ItemCollider { Size = Vector3.one } },
                },
            },
        };
        BuiltItem built = mod.Items.Build(spec, request.Position, request.Rotation);
        if (built == null)
            request.Fail("the steel plate could not be built");
        else
            request.Done(built.Root);
        yield break;
    }
}
```

## What you see

In a sandbox level's VendO, **Steel Plate** is in the target props with your picture. Its page shows the description.
Spawn it, and it stands on the ground in front of the VendO, facing away from it. Shoot it, and bullets hit steel. Clear
Everything removes it unless you hold it.

## Notes

- **The spawn routine** builds the object and calls `request.Done(object)`, or `request.Fail(reason)`. It runs on the
  main thread. A routine that never answers fails after 60 seconds.
- **`MustFinishNow`.** Sometimes the game asks for an item without waiting. Then the routine runs to its end at once and
  must not wait for frames. This routine never waits, so it is always fine.
- **Placement.** `InFrontOfVendo` stands a large item on the ground in front of the VendO, clear of its body.
  `AsAsked` leaves it where the routine put it.
- **Clear Everything.** `ClearRule.RemoveUnlessHeld` (the default) removes the mod's spawned items unless a hand holds
  them. `ClearRule.Keep` leaves them.
- **When it is listed.** Register in `Awake`. TubeKit lists the item after every content initialization of the game.
  `AvailableWhen` lists it only while a condition holds, read again at `mod.Vendo.Refresh()`.
- **The Hub.** The Hub's VendO lists only unlocked items in its resource modes. Mod items are for sandbox levels.
- **Related items.** `RelatedItems` lists items the VendO shows beside this one, such as a gun's magazines and rounds:
  game items by ID or content ID, the mod's own by content ID. An ID this game build lacks is left out.
- **The content ID** is `extref://yourname.steelplate/Item/SteelPlate`. Keep `Id` between releases.

See [reference/vendo.md](../reference/vendo.md).
