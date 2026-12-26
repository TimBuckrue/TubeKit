# A VendO sub-category, and a renamed one

A folder of the mod's own inside one of the game's VendO folders, with the mod's items in it. And a game folder shown
under another name while a setting is on.

## The code

`src\TargetPack.cs`:

```csharp
// compile: file
using System.Collections;
using BepInEx;
using BepInEx.Configuration;
using TubeKit;
using UnityEngine;

[BepInPlugin("yourname.targetpack", "Target Pack", "1.0.0")]
[BepInDependency(TubeKitInfo.Guid, "1.0.0")]
public class TargetPack : BaseUnityPlugin
{
    TubeMod mod;
    ConfigEntry<bool> rename;

    void Awake()
    {
        mod = TubeMod.Register(this);

        // A folder inside the game's target props, or inside Tools and Toys when a game update removed that one.
        var folder = mod.Vendo.AddFolder(new VendoFolderDefinition
        {
            Id = "TargetPack",
            Name = "Target Pack",
            Parent = VendoFolderRef.FirstOf(VendoFolderRef.Game("Props/Target"), VendoFolderRef.Game("ToolsAndToys")),
        });

        // Two items in it.
        foreach (var size in new[] { 0.3f, 0.6f })
        {
            float s = size;
            mod.Vendo.Add(new VendoItemDefinition
            {
                Id = "Plate" + (int)(s * 100),
                Name = "Plate " + (int)(s * 100) + " cm",
                Description = "A plain square plate.",
                Type = VendoItemType.Misc,
                Folders = { VendoFolderRef.Own("TargetPack") },
                Spawn = request => SpawnPlate(request, s),
            });
        }

        // A game folder shown under another name while the setting is on. Put back when it turns off.
        rename = Config.Bind("VendO", "RenameToolsAndToys", false, "Shows Tools and Toys as Toolbox.");
        mod.Settings.AddPage("Target Pack").Toggle(rename, "Rename Tools and Toys");
        Feature renamed = mod.Vendo.RenameFolder(VendoFolderRef.Game("ToolsAndToys"), "Toolbox", () => rename.Value);
        renamed.Changed += f => mod.Log.Debug("Rename: " + f);
        rename.SettingChanged += (sender, args) => mod.Vendo.Refresh();

        folder.Status.Changed += f => { if (f.State == FeatureState.Unavailable) mod.Log.Warning("Target Pack's folder is not in the VendO: " + f.Reason); };
    }

    IEnumerator SpawnPlate(VendoSpawnRequest request, float size)
    {
        var spec = new ItemSpec
        {
            Name = "Plate",
            MassKg = 20f * size,
            Nodes =
            {
                new ItemNode
                {
                    Name = "Plate",
                    Mesh = mod.Items.PrimitiveMesh(PrimitiveType.Cube),
                    Materials = new[] { mod.Items.GameMaterial("Plate steel", color: new Color(0.3f, 0.3f, 0.32f)) },
                    Scale = new Vector3(size, size, 0.01f),
                    Colliders = { new ItemCollider { Size = Vector3.one, Surface = "MildSteel_10mm" } },
                },
            },
        };
        BuiltItem plate = mod.Items.Build(spec, request.Position, request.Rotation);
        if (plate == null) request.Fail("the plate could not be built");
        else request.Done(plate.Root);
        yield break;
    }
}
```

## What you see

In a sandbox level's VendO, the game's target props have a **Target Pack** folder with two plates. Turn **Rename Tools
and Toys** on, on the wrist menu's RETUBED tab, and the VendO shows that folder as **Toolbox**. Turn it off, and the game's name
comes back.

## Notes

- **Folder references.** `VendoFolderRef.Game(id)` is a game folder by its ID, such as `"ToolsAndToys"` or
  `"Props/Target"`. `OfGameItem(itemId)` is every folder a game item is in, so a new item stands beside it.
  `Own(id)` is a folder of the mod. `FirstOf(...)` takes the first that exists in this game build.
- **Folders by the names players see.** `VendoFolderRef.Path("Tools and Toys/My Mod")` looks each name up where it
  sits, and makes the ones that are missing as folders of the mod. It suits content ported from the first game, whose
  spawner entries name their own paths.
- **Folder IDs** are names in the game's content, not in its code, so gameapi does not list them. Use one named in
  these docs, or `OfGameItem` with the ID of an item that sits in the folder you want.
- **No folder** means the game's Tools and Toys folder.
- **Renaming** happens in memory only, and is put back when `whileTrue` turns false or the mod is disabled. Two mods
  cannot rename one folder: the second gets an unavailable feature that names the first.
- **The Hub.** The Hub's VendO lists only unlocked items in its resource modes. Mod items are for sandbox levels.
- **The text form.** `VendoFolderRef.Parse` reads `game:<id>`, `item:<game item id>`, `own:<mod folder id>`, and
  `path:<names>`, with `|` between choices for the first that exists, such as `"game:Props/Target|game:ToolsAndToys"`.
  Item packages use it, and a mod can read folders from its own config or data with it.
- **The plates** are items built with `mod.Items.Build`, so hands, physics, and bullets treat them as the game's own.
  See [runtime-item.md](runtime-item.md).

See [reference/vendo.md](../reference/vendo.md).
