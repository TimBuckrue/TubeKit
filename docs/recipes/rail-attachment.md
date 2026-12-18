# A rail attachment built at run time

An item that snaps onto the game's Picatinny rails, slides along them, and comes off again, with the game's rail
clicks. This one is a small rail block, listed in the VendO beside the game's lasers and lights.

## The code

`src\RailBlock.cs`:

```csharp
// compile: file
using System.Collections;
using System.Collections.Generic;
using BepInEx;
using TubeKit;
using UnityEngine;

[BepInPlugin("yourname.railblock", "Rail Block", "1.0.0")]
[BepInDependency(TubeKitInfo.Guid, "0.1.0")]
public class RailBlock : BaseUnityPlugin
{
    const string Donor = "Laser_Nstar";   // the game item whose hold and rail clicks the block copies
    TubeMod mod;

    void Awake()
    {
        mod = TubeMod.Register(this);
        mod.Vendo.Add(new VendoItemDefinition
        {
            Id = "RailBlock",
            Name = "Rail Block",
            Description = "A plain block for any Picatinny rail.",
            Type = VendoItemType.Attachment,
            MassKg = 0.08f,
            Folders = { VendoFolderRef.OfGameItem(Donor) },
            Icon = VendoIcon.Drawn(r => DrawModel(r), new DrawnIconOptions { View = IconView.Side }),
            Spawn = Spawn,
        });
    }

    IEnumerator Spawn(VendoSpawnRequest request)
    {
        var template = mod.Items.Template(Donor);
        if (!request.MustFinishNow)
            yield return template.Wait();
        BuiltItem block = mod.Items.Build(MakeSpec(), request.Position, request.Rotation);
        if (block == null)
        {
            request.Fail("the rail block could not be built");
            yield break;
        }
        block.Attached += (item, mount) => mod.Log.Debug("Rail Block on " + mount.name);
        block.Detached += item => mod.Log.Debug("Rail Block off");
        request.Done(block.Root);
    }

    IEnumerator DrawModel(IconModelRequest request)
    {
        BuiltItem model = mod.Items.Build(MakeSpec(), Vector3.zero, Quaternion.identity, ItemMode.Inert);
        if (model == null) request.Fail("the rail block could not be built");
        else request.Done(model.Root);
        yield break;
    }

    ItemSpec MakeSpec()
    {
        var steel = mod.Items.GameMaterial(new MaterialDescription
        {
            Name = "Rail Block steel",
            Color = new Color(0.12f, 0.12f, 0.13f),
            Roughness = 0.45f,
            Metal = 1f,
        });
        return new ItemSpec
        {
            Name = "Rail Block",
            MassKg = 0.08f,
            Nodes =
            {
                // The body sits above the rail. Its origin is the rail's top.
                new ItemNode
                {
                    Name = "Body",
                    Mesh = mod.Items.PrimitiveMesh(PrimitiveType.Cube),
                    Materials = new[] { steel },
                    Position = new Vector3(0f, 0.012f, 0f),
                    Scale = new Vector3(0.025f, 0.024f, 0.06f),
                    Colliders = { new ItemCollider { Shape = ColliderShape.Box, Size = Vector3.one, Surface = "MildSteel_10mm" } },
                },
                // The point that sits on the rail: y out of the rail, z along it.
                new ItemNode { Name = "RailPoint", Role = ItemRoles.AttachPoint },
                // The trigger that finds a rail: a thin box under the body.
                new ItemNode
                {
                    Name = "Sensor",
                    Role = ItemRoles.MountTrigger,
                    Position = new Vector3(0f, 0.002f, 0f),
                    Colliders = { new ItemCollider { Shape = ColliderShape.Box, Size = new Vector3(0.02f, 0.01f, 0.05f) } },
                },
            },
            Grab = new GrabSpec
            {
                GrabPoints = { new GrabPointSpec { Node = "Body", CopyFrom = Donor, CopyGrabPoint = "_MainGrip" } },
            },
            Attachment = new AttachmentSpec
            {
                Kind = AttachmentKind.Other,
                Mounts = new List<string> { MountTypes.Picatinny },   // the default, written out
                RailFootprint = new Vector2(-0.03f, 0.03f),
                RailSoundsFrom = Donor,
                AllowDirectGrab = true,
            },
        };
    }
}
```

## What you see

In a sandbox level's VendO, **Rail Block** is in the folders of the game's N-Star laser, with a side-view picture drawn
by TubeKit. Spawn it and bring it to a gun's top rail. It snaps on with a click, slides along the rail, and comes off
when you pull it. Held, it sits in the hand as the laser does. Clear Everything removes it unless a hand holds it or the
gun it is on.

## Notes

- **Roles.** The node with `ItemRoles.AttachPoint` is the point that sits on the mount. The box colliders of the node
  with `ItemRoles.MountTrigger` find the mount. Without these nodes, `AttachmentSpec.Point`, `PointRotation`, and
  `MountTrigger` do the same, and without those, TubeKit puts a box under the item's colliders.
- **Mounts** are the game's mount type IDs. `MountTypes.Picatinny` is the 1913 rail. A mount that is not in the game is
  left out with one warning.
- **The footprint** is the stretch along the rail the block covers, in meters, from the attach point.
- **Rail clicks** come from a game attachment named in `RailSoundsFrom`. Your own attach and detach sounds go in
  `ItemSpec.Sounds` with `ItemSounds.Attach` and `ItemSounds.Detach`.
- **A light with a switch.** Nodes can carry a light and show only while a toggle is on. See
  [rail-light.md](rail-light.md).
- **Saves.** A gun saved with the block on it loads without it.
- **`MustFinishNow`.** When the game asks for the item at once, the routine builds it without waiting. A grab point
  whose donor is not loaded yet is then left out of that one copy.

See [reference/items.md](../reference/items.md#attachmentspec).
