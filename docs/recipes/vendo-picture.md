# A VendO item with a drawn picture

No picture to make: TubeKit draws one from the item itself, in the game's style, with a gray ground and a soft shadow.
It is drawn a few seconds after the Hub or a sandbox level loads, or when the VendO first shows the item if that comes
first. It is kept in the mod's cache and loaded from there at later starts.

## The code

`src\Lantern.cs`:

```csharp
// compile: file
using System.Collections;
using BepInEx;
using TubeKit;
using UnityEngine;

[BepInPlugin("yourname.lantern", "Lantern", "1.0.0")]
[BepInDependency(TubeKitInfo.Guid, "1.0.0")]
public class Lantern : BaseUnityPlugin
{
    TubeMod mod;

    void Awake()
    {
        mod = TubeMod.Register(this);
        VendoItem lantern = mod.Vendo.Add(new VendoItemDefinition
        {
            Id = "Lantern",
            Name = "Lantern",
            Description = "A camp lantern. It glows.",
            Type = VendoItemType.Tool,
            MassKg = 0.9f,
            // An inert copy of the item: renderers only. TubeKit moves it away, lights it, draws it, and destroys it.
            Icon = VendoIcon.Drawn(() => Build(ItemMode.Inert),
                new DrawnIconOptions { View = IconView.ThreeQuarter, CacheFile = "vendo_lantern_v1.png" }),
            Spawn = Spawn,
        });
        lantern.Status.Changed += f => mod.Log.Debug("Lantern picture: " + lantern.IconState);
    }

    IEnumerator Spawn(VendoSpawnRequest request)
    {
        GameObject made = Build(ItemMode.Live);
        if (made == null) { request.Fail("the lantern could not be built"); yield break; }
        made.transform.SetPositionAndRotation(request.Position, request.Rotation);
        request.Done(made);
    }

    GameObject Build(ItemMode mode)
    {
        var body = mod.Items.GameMaterial(new MaterialDescription { Name = "Lantern body", Color = new Color(0.2f, 0.3f, 0.2f), Metal = 0.8f });
        var glass = mod.Items.GameMaterial(new MaterialDescription
        {
            Name = "Lantern glass",
            Color = new Color(1f, 0.85f, 0.5f),
            Emission = new Color(2f, 1.6f, 0.8f),
        });
        var spec = new ItemSpec
        {
            Name = "Lantern",
            MassKg = 0.9f,
            Nodes =
            {
                new ItemNode
                {
                    Name = "Base", Mesh = mod.Items.PrimitiveMesh(PrimitiveType.Cylinder), Materials = new[] { body },
                    Position = new Vector3(0f, 0.02f, 0f), Scale = new Vector3(0.12f, 0.02f, 0.12f),
                    Colliders = { new ItemCollider { Shape = ColliderShape.Capsule, Radius = 0.5f, Height = 2f } },
                },
                new ItemNode
                {
                    Name = "Glass", Mesh = mod.Items.PrimitiveMesh(PrimitiveType.Cylinder), Materials = new[] { glass },
                    Position = new Vector3(0f, 0.12f, 0f), Scale = new Vector3(0.09f, 0.08f, 0.09f),
                    Colliders = { new ItemCollider { Shape = ColliderShape.Capsule, Radius = 0.5f, Height = 2f } },
                },
            },
        };
        BuiltItem item = mod.Items.Build(spec, Vector3.zero, Quaternion.identity, mode);
        return item != null ? item.Root : null;
    }
}
```

## What you see

The first time a sandbox level's VendO shows **Lantern**, it has the VendO's blank picture for a moment, then the drawn
one: the lantern from the front left and a little above, on the game's gray ground. `BepInEx\cache\Lantern` now holds
`vendo_lantern_v1.png`. At the next start the picture is there at once.

## Notes

- **Views.** `IconView.ThreeQuarter` is the game's view for large items. `IconView.Side` is a straight side view, as the
  game's attachments. `IconView.Custom` uses `Yaw` and `Pitch`.
- **Framing.** `Fill` is the share of the height the item fills (0.83, as the game's items), and `FillWidth` the most of
  the width (0.92).
- **Light.** The picture has a studio of its own: a key light from `KeyLight`, a fill light, a soft ambient light, and
  a gray reflection. The level's own lights and fog are switched off for that one drawing, so a picture looks the same
  in every level.
- **Metal.** `StudioReflection` (on by default) adds a highlight to the gray reflection, so metal does not draw black.
  Turn it off for an item with no metal.
- **Drawing again.** Change `CacheFile`, such as `vendo_lantern_v2.png`, and every player's picture is drawn again.
- **The cache check.** A mod with a first-start cache keeps its drawn pictures there. Their names start `vendo_` and end
  `.png`, which the cache check skips by default (`CacheOptions.RunTimeFiles`). Name other run-time files there too.
- **A routine for the model.** `VendoIcon.Drawn(Func<IconModelRequest, IEnumerator>)` lets the model take frames to
  make: call `request.Done(model)` or `request.Fail(reason)`. [rail-attachment.md](rail-attachment.md) uses it.
- **Never a live copy.** The model must be inert. A live copy would have physics and could be grabbed or counted.

See [reference/vendo.md](../reference/vendo.md#vendoicon).
