# Items from an item package

An item package is a folder of data: `items.json` and the converted meshes, textures, sounds, and pictures it names.
TubeKit's converter writes one from a first-game mod, and a mod ships it beside its DLL. Two lines list every item in
the VendO and build each one when it is spawned.

## The code

`src\Attachments.cs`, with the package in `items\` beside the DLL. In `tubekit.json`, set `"items": "items"` so the
build and the packager ship it.

```csharp
// compile: file
using System.Collections.Generic;
using BepInEx;
using TubeKit;
using UnityEngine;

[BepInPlugin("yourname.attachments", "My Attachments", "1.0.0")]
[BepInDependency(TubeKitInfo.Guid, "0.1.0")]
public class Attachments : BaseUnityPlugin
{
    void Awake()
    {
        var mod = TubeMod.Register(this);

        // BepInEx\plugins\<the mod>\items\items.json
        ItemPackage pack = mod.Items.LoadPackage("items");
        if (!pack.Status.IsAvailable)
        {
            mod.Log.Error("My Attachments cannot read its items: " + pack.Status.Reason + " Install the mod again.");
            return;
        }

        // Every item with a "vendo" part, listed in its folders and built when spawned.
        IReadOnlyList<VendoItem> listed = mod.Vendo.AddPackage(pack);
        mod.Log.Info("My Attachments: " + listed.Count + " items in the VendO.");

        // Items the package could not use, each with the reason.
        foreach (var skipped in pack.Skipped)
            mod.Log.Warning("Item " + skipped.Key + " was left out: " + skipped.Value);

        // An item without a VendO part is built by the mod's own code.
        PackageItem stand = pack.Item("DisplayStand");
        if (stand != null)
            TubeGame.SceneLoaded += scene =>
            {
                ItemSpec spec = scene.IsSandbox ? stand.Spec() : null;
                if (spec != null) mod.Items.Build(spec, new Vector3(1f, 0f, 2f), Quaternion.identity);
            };
    }
}
```

## What you see

In a sandbox level's VendO, each packaged item is in the folders `items.json` names, with its picture, or one TubeKit
drew from the item. Each spawns as the package describes it: its meshes and materials, colliders and surfaces, mass,
grab points copied from game items, and for an attachment, its mount points and rails. The log has one line that
names the package and how many items were read and skipped, and one line per skipped item.

## Notes

- **The format** is in [ITEM_PACKAGE.md](../ITEM_PACKAGE.md). It is data, versioned on its own, and carries nothing of
  the game: it names game items, surfaces, and mounts by ID.
- **Mistakes.** A broken top level, material, mesh, or sound makes the whole package unavailable, and its `Status`
  says where. A broken item is skipped alone, with the JSON path in `Skipped`.
- **Lights and switches.** A package can give nodes lights and switch them with toggles, as
  [rail-light.md](rail-light.md) shows.
- **Kinds.** TubeKit builds `prop` and `attachment`, and from 0.2 also `round`, `magazine`, and
  `firearm_from_template`, each made from a game item as its template. See
  [gun-from-template.md](gun-from-template.md). TubeKit 0.1 skips those three with a reason.
- **Loading.** `LoadPackage` reads `items.json` at once. Meshes and textures are read the first time an item's spec is
  asked for.
- **Content IDs** are `extref://<ContentModule>/Item/<id>`, or the item's `contentId`. Keep item IDs between releases.
- **From the cache.** A package made on the player's PC at first start is loaded by its full path:
  `mod.Items.LoadPackage(cache.Path)`. See [port-from-h3vr.md](port-from-h3vr.md).
- **Changing an item in code.** `pack.Item(id).Spec()` makes the `ItemSpec` on the first call, on the main thread, and
  keeps it until the scene goes. It is null, with one warning, when a file is missing or damaged. Add the mod's own
  behavior in its `OnBuilt` before building.

See [reference/items.md](../reference/items.md#itempackage).
