# Items built in code

A prop or an attachment built while the game runs: what each part of an `ItemSpec` does.

[A VendO item in code](code-vendo-item.md) built a steel plate from three boxes. This page builds a harder item, a
lamp for the game's rails with a switch, and explains every part of it. Items made in Unity need none of this: TubeKit
builds them from their package. Code is for items you make while the game runs, such as items made from a setting.

![My Mod's Rail Lamp on the top rail of a game rifle, switched on](img/code-runtime-item-on-rail.jpg)

## What you need

- [A VendO item in code](code-vendo-item.md), done.
- The game closed.

## The lamp

1. Make a new file `MyRailLamp.cs` in `C:\MyMod\src`, with this in it, and save.

   ```csharp
   // compile: file
   using System.Collections;
   using TubeKit;
   using UnityEngine;

   namespace MyMod
   {
       // a lamp for the game's rails, built in code, with a switch
       internal static class MyRailLamp
       {
           // the game item whose hold and rail clicks the lamp copies: the N-Star laser
           const string Donor = "Laser_Nstar";
           // Unity's cylinder stands on y: this turns it to lie along z, along the rail
           static readonly Quaternion AlongZ = Quaternion.Euler(90f, 0f, 0f);

           internal static void Add(TubeMod mod)
           {
               mod.Vendo.Add(new VendoItemDefinition
               {
                   Id = "RailLamp",
                   Name = "Rail Lamp",
                   Description = "A lamp for any Picatinny rail. Hold it and tap B or Y to switch it.",
                   Type = VendoItemType.Attachment,
                   MassKg = 0.12f,
                   // in the folders of the N-Star laser, beside the game's lights
                   Folders = { VendoFolderRef.OfGameItem(Donor) },
                   Icon = VendoIcon.Drawn(() => Build(mod, Vector3.zero, Quaternion.identity, ItemMode.Inert)?.Root,
                                          new DrawnIconOptions { View = IconView.Side }),
                   Spawn = request => Spawn(mod, request),
               });
           }

           static IEnumerator Spawn(TubeMod mod, VendoSpawnRequest request)
           {
               // the donor must be loaded before its hold can be copied
               if (!request.MustFinishNow)
                   yield return mod.Items.Template(Donor).Wait();
               BuiltItem lamp = Build(mod, request.Position, request.Rotation, ItemMode.Live);
               if (lamp == null)
               {
                   request.Fail("the rail lamp could not be built");
                   yield break;
               }
               lamp.Toggled += (item, toggle, on) => mod.Log.Info("Rail Lamp " + (on ? "on" : "off"));
               request.Done(lamp.Root);
           }

           static BuiltItem Build(TubeMod mod, Vector3 position, Quaternion rotation, ItemMode mode)
           {
               Mesh cylinder = mod.Items.PrimitiveMesh(PrimitiveType.Cylinder);
               var body = mod.Items.GameMaterial(new MaterialDescription
               {
                   Name = "Rail Lamp body", Color = new Color(0.1f, 0.1f, 0.11f), Metal = 1f, Roughness = 0.45f,
               });
               var lens = mod.Items.GameMaterial(new MaterialDescription
               {
                   Name = "Rail Lamp lens", Color = new Color(1f, 0.95f, 0.85f), Blend = MaterialBlend.Additive,
               });
               var spec = new ItemSpec
               {
                   Name = "Rail Lamp",
                   MassKg = 0.12f,
                   Nodes =
                   {
                       // the shape hands and bullets feel: one box around the whole lamp
                       new ItemNode
                       {
                           Name = "Hull",
                           Colliders = { new ItemCollider { Center = new Vector3(0f, 0.016f, 0f), Size = new Vector3(0.032f, 0.032f, 0.11f), Surface = "MildSteel_10mm" } },
                       },
                       // what you see: the body, and the lens that glows only while the switch is on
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
                       // the light itself, shining along the node's z
                       new ItemNode
                       {
                           Name = "Beam", ShowWhen = "Light", Position = new Vector3(0f, 0.016f, 0.052f),
                           Light = new ItemLight { Type = LightType.Spot, Color = new Color(1f, 0.95f, 0.85f), Intensity = 3f, Range = 40f, SpotAngle = 35f },
                       },
                       // the point that sits on the rail: y out of the rail, z along it
                       new ItemNode { Name = "RailPoint", Role = ItemRoles.AttachPoint },
                       // the box that finds a rail, under the lamp
                       new ItemNode
                       {
                           Name = "Sensor", Role = ItemRoles.MountTrigger, Position = new Vector3(0f, 0.002f, 0f),
                           Colliders = { new ItemCollider { Size = new Vector3(0.02f, 0.008f, 0.08f) } },
                       },
                   },
                   // the switch: B or Y on the hand that holds the lamp
                   Toggles = { new ItemToggle { Name = "Light", Button = ItemButton.Secondary } },
                   // held as the N-Star laser is held
                   Grab = new GrabSpec { GrabPoints = { new GrabPointSpec { Node = "Hull", CopyFrom = Donor } } },
                   // it goes on the game's rails, with the laser's rail clicks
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
   }
   ```

2. Open `src\MyMod.cs`. In `Awake`, under the line `Mod = TubeMod.Register(this);`, add the line
   `MyRailLamp.Add(Mod);`, and save.

3. Double-click `build.cmd`. Then press **Play**, go to the Indoor Range, and open SPAWNR on the VendO.

   **Rail Lamp** is in the folders of the game's N-Star laser, **Attachments > Laser Aiming Device**, with a picture
   TubeKit drew from the side. Spawn it, put it on a gun's top rail, take hold of the lamp itself, and tap **B** or **Y**: the lens
   glows and the beam lights the range. `LogOutput.log` has `Rail Lamp on` and `Rail Lamp off` for each tap.

## The parts of an item

**`ItemSpec`** is the whole item: its `Name`, its `MassKg`, its `Nodes`, and what it does: `Toggles`, `Grab`, and
`Attachment`. `mod.Items.Build(spec, position, rotation)` makes it in the level and returns a `BuiltItem`, or null with
one error line in the log.

**Nodes** are the item's parts, a tree of named objects. Each node has a place (`Position`, `Rotation`, `Scale`) from
the item's origin, or from its `Parent` node, and may have any of these:

| Field | What it does |
| --- | --- |
| `Mesh` and `Materials` | What you see. `mod.Items.PrimitiveMesh` gives Unity's cube, sphere, cylinder, capsule, or quad, sized by `Scale`. |
| `Colliders` | What hands, the floor, and bullets feel. `ItemCollider` is a box by default, or a sphere or capsule with `Shape`, in the node's own space. `Surface` names one of the game's surfaces, such as `MildSteel_10mm`. |
| `Light` | A light, on live items only, shining along the node's z. |
| `ShowWhen` | The name of a toggle: the node, its children, and its light show only while that toggle is on. |
| `Role` | What the game uses the node for: `ItemRoles.AttachPoint` sits on a rail, and `ItemRoles.MountTrigger` is the box that finds a rail. |

**Materials.** `mod.Items.GameMaterial` makes a material on the game's own shader from a `MaterialDescription`:
`Color`, `Metal` and `Roughness` from 0 to 1, `Emission` for a glow, and `Blend` for a see-through glow such as a lens.
Unity's own shaders and a mesh's default material draw pink in this game. A material made before a level is loaded is
null: build items in a level.

**Toggles.** An `ItemToggle` is a switch of the item. The hand that holds the item by its own grab presses the button,
here `ItemButton.Secondary`, which is **B** or **Y**. `On` is its state when built. In code, `item.IsOn("Light")` reads
it, `item.SetToggle("Light", true)` sets it, and `Toggled` is raised for every change.

**Grab.** A `GrabPointSpec` copies the hold of a game item, by its ID, onto a node: the hand holds your item as it
holds that one. Load the game item first with `mod.Items.Template(id).Wait()`, as `Spawn` does, or the grab point is
left out with a warning. Without grab points, the hand holds the item where it took it.

**Attachment.** An `AttachmentSpec` puts the item on the game's rails. `Kind` is the kind of attachment,
`RailFootprint` the stretch of rail it covers in meters from the attach point, and `RailSoundsFrom` a game attachment
whose rail clicks it plays. `Mounts` names the rail types it fits: the default is the game's Picatinny rail.

**Inert copies.** `ItemMode.Inert` builds the same look with no physics and nothing to grab. The VendO's picture is
drawn from such a copy.

## Without the VendO

Build an item anywhere with `mod.Items.Build`, such as in every sandbox level when it loads:

```csharp
// compile: page
TubeGame.SceneLoaded += scene =>
{
    if (!scene.IsSandbox) return;
    var spec = new ItemSpec
    {
        Name = "Crate",
        MassKg = 4f,
        Nodes =
        {
            new ItemNode
            {
                Name = "Body",
                Mesh = mod.Items.PrimitiveMesh(PrimitiveType.Cube),
                Materials = new[] { mod.Items.GameMaterial("Crate wood", color: new Color(0.55f, 0.38f, 0.2f)) },
                Scale = new Vector3(0.4f, 0.3f, 0.4f),
                Colliders = { new ItemCollider { Size = Vector3.one } },
            },
        },
    };
    mod.Items.Build(spec, new Vector3(0f, 1f, 1.5f), Quaternion.identity);
};
```

A crate falls in front of the level's start.

## If it did not work

| You see | Do this |
| --- | --- |
| The lamp draws pink | A material is not from `mod.Items.GameMaterial`. Make every material with it. |
| The lamp does not stay on a rail | The sensor box must be under the attach point, and the attach point's y must point out of the rail. Keep the numbers of step 1, then change one at a time. |
| The log has a warning about the grab point of `Laser_Nstar` | The donor was not loaded. Keep the `Template(Donor).Wait()` line in `Spawn`. |

## Next

- [Code with a Unity mod](code-with-unity.md): items made in Unity, with code of your own beside them.
- [runtime-item.md](../recipes/runtime-item.md), [rail-attachment.md](../recipes/rail-attachment.md),
  [rail-light.md](../recipes/rail-light.md), and [material.md](../recipes/material.md): one complete mod each.
- [The items reference](../reference/items.md): every field of every part.
