# A rail light with a switch

A flashlight for the game's Picatinny rails. The hand that holds it, or holds the gun it sits on by the light itself,
taps a button to switch it on and off. The beam, the glowing lens, and the light come and go with the switch. It is
made twice here: once as data only, and once in code.

## As data only

An item package can describe the whole light with no meshes or textures: Unity's built-in shapes (`primitive`) and
plain materials are enough. Put this in `items\items.json` beside the DLL, and set `"items": "items"` in `tubekit.json`.

```json
{
  "format": "tubekit.items",
  "version": 1,
  "producer": "written by hand",
  "materials": [
    { "id": "Body", "color": [0.1, 0.1, 0.11], "metal": 1.0, "roughness": 0.45 },
    { "id": "Lens", "color": [1.0, 0.95, 0.85], "blend": "additive" }
  ],
  "items": [
    {
      "id": "RailLight",
      "kind": "attachment",
      "name": "Rail Light",
      "mass": 0.12,
      "nodes": [
        { "name": "Hull",
          "colliders": [ { "shape": "box", "center": [0, 0.016, 0], "size": [0.032, 0.032, 0.11], "surface": "MildSteel_10mm" } ] },
        { "name": "Body", "primitive": "cylinder", "materials": ["Body"],
          "pos": [0, 0.016, 0], "rot": [0.70711, 0, 0, 0.70711], "scale": [0.03, 0.05, 0.03] },
        { "name": "Lens", "primitive": "cylinder", "materials": ["Lens"], "showWhen": "Light",
          "pos": [0, 0.016, 0.0505], "rot": [0.70711, 0, 0, 0.70711], "scale": [0.026, 0.001, 0.026] },
        { "name": "Beam", "showWhen": "Light", "pos": [0, 0.016, 0.052],
          "light": { "type": "spot", "color": [1.0, 0.95, 0.85], "intensity": 3, "range": 40, "spotAngle": 35 } },
        { "name": "RailPoint", "role": "attachPoint" },
        { "name": "Sensor", "role": "mountTrigger", "pos": [0, 0.002, 0],
          "colliders": [ { "shape": "box", "size": [0.02, 0.008, 0.08] } ] }
      ],
      "toggles": [ { "name": "Light", "button": "secondary", "on": false } ],
      "grab": { "points": [ { "node": "Hull", "copyFrom": "Laser_Nstar" } ] },
      "attachment": { "kind": "laserlight", "railFootprint": [-0.04, 0.04], "railSoundsFrom": "Laser_Nstar" },
      "vendo": { "type": "attachment", "folders": ["item:Laser_Nstar", "game:ToolsAndToys"],
                 "description": "A plain light for any Picatinny rail. Tap B or Y to switch it." }
    }
  ]
}
```

The plugin, `src\RailLightPack.cs`:

```csharp
// compile: file
using BepInEx;
using TubeKit;

[BepInPlugin("yourname.raillightpack", "Rail Light Pack", "1.0.0")]
[BepInDependency(TubeKitInfo.Guid, "0.1.0")]
public class RailLightPack : BaseUnityPlugin
{
    void Awake()
    {
        var mod = TubeMod.Register(this);
        var pack = mod.Items.LoadPackage("items");
        if (!pack.Status.IsAvailable)
            mod.Log.Error("Rail Light Pack cannot read its items: " + pack.Status.Reason);
        else
            mod.Vendo.AddPackage(pack);
    }
}
```

## In code

The same light as an `ItemSpec`, with the mod's own reaction to the switch.

`src\RailLight.cs`:

```csharp
// compile: file
using System.Collections;
using BepInEx;
using TubeKit;
using UnityEngine;

[BepInPlugin("yourname.raillight", "Rail Light", "1.0.0")]
[BepInDependency(TubeKitInfo.Guid, "0.1.0")]
public class RailLight : BaseUnityPlugin
{
    const string Donor = "Laser_Nstar";
    static readonly Quaternion AlongZ = Quaternion.Euler(90f, 0f, 0f);   // Unity's cylinder stands on y
    TubeMod mod;

    void Awake()
    {
        mod = TubeMod.Register(this);
        mod.Vendo.Add(new VendoItemDefinition
        {
            Id = "RailLight",
            Name = "Rail Light",
            Description = "A plain light for any Picatinny rail. Tap B or Y to switch it.",
            Type = VendoItemType.Attachment,
            MassKg = 0.12f,
            Folders = { VendoFolderRef.OfGameItem(Donor) },
            Icon = VendoIcon.Drawn(() => Build(Vector3.zero, Quaternion.identity, ItemMode.Inert)?.Root,
                                   new DrawnIconOptions { View = IconView.Side }),
            Spawn = Spawn,
        });
    }

    IEnumerator Spawn(VendoSpawnRequest request)
    {
        if (!request.MustFinishNow)
            yield return mod.Items.Template(Donor).Wait();
        BuiltItem light = Build(request.Position, request.Rotation, ItemMode.Live);
        if (light == null)
        {
            request.Fail("the rail light could not be built");
            yield break;
        }
        light.Toggled += (item, toggle, on) => mod.Log.Debug("Rail Light " + (on ? "on" : "off"));
        request.Done(light.Root);
    }

    BuiltItem Build(Vector3 position, Quaternion rotation, ItemMode mode)
    {
        Mesh cylinder = mod.Items.PrimitiveMesh(PrimitiveType.Cylinder);
        var body = mod.Items.GameMaterial(new MaterialDescription { Name = "Rail Light body", Color = new Color(0.1f, 0.1f, 0.11f), Metal = 1f, Roughness = 0.45f });
        var lens = mod.Items.GameMaterial(new MaterialDescription { Name = "Rail Light lens", Color = new Color(1f, 0.95f, 0.85f), Blend = MaterialBlend.Additive });
        var spec = new ItemSpec
        {
            Name = "Rail Light",
            MassKg = 0.12f,
            Nodes =
            {
                new ItemNode
                {
                    Name = "Hull",
                    Colliders = { new ItemCollider { Center = new Vector3(0f, 0.016f, 0f), Size = new Vector3(0.032f, 0.032f, 0.11f), Surface = "MildSteel_10mm" } },
                },
                new ItemNode
                {
                    Name = "Body", Mesh = cylinder, Materials = new[] { body },
                    Position = new Vector3(0f, 0.016f, 0f), Rotation = AlongZ, Scale = new Vector3(0.03f, 0.05f, 0.03f),
                },
                new ItemNode
                {
                    Name = "Lens", Mesh = cylinder, Materials = new[] { lens }, ShowWhen = "Light",
                    Position = new Vector3(0f, 0.016f, 0.0505f), Rotation = AlongZ, Scale = new Vector3(0.026f, 0.001f, 0.026f),
                },
                new ItemNode
                {
                    // The light shines along the node's z axis.
                    Name = "Beam", ShowWhen = "Light", Position = new Vector3(0f, 0.016f, 0.052f),
                    Light = new ItemLight { Type = LightType.Spot, Color = new Color(1f, 0.95f, 0.85f), Intensity = 3f, Range = 40f, SpotAngle = 35f },
                },
                new ItemNode { Name = "RailPoint", Role = ItemRoles.AttachPoint },
                new ItemNode
                {
                    Name = "Sensor", Role = ItemRoles.MountTrigger, Position = new Vector3(0f, 0.002f, 0f),
                    Colliders = { new ItemCollider { Size = new Vector3(0.02f, 0.008f, 0.08f) } },
                },
            },
            Toggles = { new ItemToggle { Name = "Light", Button = ItemButton.Secondary } },
            Grab = new GrabSpec { GrabPoints = { new GrabPointSpec { Node = "Hull", CopyFrom = Donor } } },
            Attachment = new AttachmentSpec
            {
                Kind = AttachmentKind.LaserLight,
                RailFootprint = new Vector2(-0.04f, 0.04f),
                RailSoundsFrom = Donor,
            },
        };
        return mod.Items.Build(spec, position, rotation, mode);
    }
}
```

## What you see

In a sandbox level's VendO, **Rail Light** is beside the game's N-Star laser, with a side-view picture. Spawn it and
snap it to a gun's top rail. Take hold of the light itself, on the gun or off it, and tap B or Y: the lens glows and a
spot beam lights the range ahead. Tap again, and it goes dark. A long press does nothing.

## Notes

- **Toggles.** A toggle is a switch of the item. The hand that holds the item by its own grab presses the button, and
  letting go within `MaxPressSeconds` (0.6 by default) flips it. A hand that holds only the gun does not.
  `WhileAttached` false ignores it while mounted. `On` is its state when built.
- **The button.** Use Secondary (B or Y) or Trigger on an attachment. Primary (A or X) also takes a held attachment off
  its mount, by the game's own rule.
- **`ShowWhen`.** A node with it, its children, and its light are shown only while that toggle is on. An inert copy,
  such as the picture's model, shows the toggles' starting state.
- **Lights.** `ItemLight` is Unity's light on its node, shining along the node's z axis, on live items only. Shadows are
  off unless `Shadows` is set, and the inner angle is 0.6 of `SpotAngle` unless `InnerSpotAngle` is given.
- **From code.** `item.IsOn("Light")` reads a toggle, `item.SetToggle("Light", true)` flips it, and `Toggled` is raised
  for every change, from a hand or from code. `SoundOn` and `SoundOff` play with the switch.
- **Primitives.** `primitive` in a package, or `mod.Items.PrimitiveMesh` in code, is Unity's unit sphere, cube,
  cylinder, quad, or capsule. Size it with `scale`. A node has a mesh or a primitive, not both, and a primitive needs
  exactly one material.

See [ITEM_PACKAGE.md](../ITEM_PACKAGE.md) and [reference/items.md](../reference/items.md#itemtoggle).
