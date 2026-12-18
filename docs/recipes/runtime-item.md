# A physical prop built at run time

An item made in code with the game's own components, so hands, physics, and bullets treat it as one of the game's
items: it can be picked up near or by distance grab, thrown, and shot. This one is a wooden crate that knocks when it
lands.

## The code

`src\Crate.cs`. Ship `knock.wav` beside the DLL.

```csharp
// compile: file
using System.Collections;
using System.IO;
using BepInEx;
using TubeKit;
using UnityEngine;

[BepInPlugin("yourname.crate", "Crate", "1.0.0")]
[BepInDependency(TubeKitInfo.Guid, "0.1.0")]
public class Crate : BaseUnityPlugin
{
    TubeMod mod;

    void Awake()
    {
        mod = TubeMod.Register(this);
        TubeGame.SceneLoaded += scene =>
        {
            if (scene.IsSandbox) mod.Run(Place(), "placing the crate");
        };
    }

    IEnumerator Place()
    {
        // The game item whose grab point the crate copies must be loaded first.
        var template = mod.Items.Template("LootItem_JuiceGlass");
        yield return template.Wait();

        BuiltItem crate = mod.Items.Build(MakeSpec(), new Vector3(0f, 1f, 1.5f), Quaternion.identity);
        if (crate == null) yield break;   // one error line is in the log

        crate.Root.AddComponent<CrateHeldLog>().Item = crate;
    }

    ItemSpec MakeSpec()
    {
        var wood = mod.Items.GameMaterial(new MaterialDescription
        {
            Name = "Crate wood",
            Color = new Color(0.55f, 0.38f, 0.2f),
            Roughness = 0.8f,
        });
        var spec = new ItemSpec
        {
            Name = "Crate",
            MassKg = 4f,
            Nodes =
            {
                new ItemNode
                {
                    Name = "Body",
                    Mesh = mod.Items.PrimitiveMesh(PrimitiveType.Cube),   // Unity's unit cube, shared
                    Materials = new[] { wood },
                    Scale = new Vector3(0.4f, 0.3f, 0.4f),
                    CastShadows = true,
                    // In the node's space: a unit cube scaled by the node.
                    Colliders = { new ItemCollider { Shape = ColliderShape.Box, Size = Vector3.one, Surface = "MildSteel_10mm" } },
                },
            },
            Grab = new GrabSpec
            {
                TwoHanded = true,
                GrabPoints =
                {
                    // The hold of a game item, on the crate's top edge. Both hands, the near grab only.
                    new GrabPointSpec { Name = "Top", CopyFrom = "LootItem_JuiceGlass", Position = new Vector3(0f, 0.15f, 0f), NearOnly = true },
                },
            },
        };
        string wav = mod.Paths.InPlugin("knock.wav");
        if (File.Exists(wav))
            spec.Sounds[ItemSounds.Impact] = mod.Items.Track(mod.Items.LoadWav(File.ReadAllBytes(wav), "Crate knock"));
        spec.SoundOptions = new SoundOptions { Volume = 0.8f, MaxDistance = 30f };
        return spec;
    }
}

// The mod's own behavior on the item: it reads the BuiltItem each frame.
public class CrateHeldLog : MonoBehaviour
{
    public BuiltItem Item;
    bool wasHeld;

    void Update()
    {
        if (Item == null || Item.IsHeld == wasHeld) return;
        wasHeld = Item.IsHeld;
        Debug.Log(wasHeld ? "Crate: picked up by the " + Item.HeldBy + " hand." : "Crate: let go.");
    }
}
```

## What you see

In every sandbox level, a brown crate sits in front of the spawn and falls to the floor. Take it with one hand or both,
by its top or anywhere on it, near or by distance grab. Throw it, and it knocks when it lands. Shoot it, and the
bullet hits it as steel. The Unity log has a line each time it is picked up and let go.

## Notes

- **Nodes.** An item is a tree of named nodes. Each has a local transform, and may draw a mesh, carry colliders, and
  have a role. `Parent` names another node, or null for the root. `ItemSpec.Visuals` and `Colliders` are a short form
  for parts directly on the root.
- **Grab points** copy the hold of a game item by its ID. Load that item first with `mod.Items.Template(id)` and
  `Wait()`, or the grab point is left out with a warning. No grab points means the hand holds the item where it took it.
- **Surfaces** name one of the game's surfaces by ID. Null is the game's default.
- **Materials.** Use `GameMaterial`. A primitive's default material and Unity's built-in shaders draw pink in this
  game. `GameMaterial` returns null when the game's standard shader is not loaded in the scene, such as at a menu.
  Build items in a level.
- **Simple shapes.** `mod.Items.PrimitiveMesh(PrimitiveType.Cube)` gives Unity's unit cube, sphere, cylinder, capsule,
  or quad. It is shared and never destroyed: size it with the node's `Scale`, and do not pass it to `Track`.
- **Assets.** Pass meshes, textures, and clips you make to `mod.Items.Track`, so they go with the scene.
- **Saves.** Items built by TubeKit are not saved in vault scenes.
- **Inert copies.** `mod.Items.Build(spec, position, rotation, ItemMode.Inert)` or `mod.Items.MakeInert(root)` gives
  the same look with no physics, colliders, or behavior, for pictures and displays.
- **In the VendO.** Call `mod.Items.Build` from a VendO item's spawn routine. See [vendo-item.md](vendo-item.md).

See [reference/items.md](../reference/items.md).
