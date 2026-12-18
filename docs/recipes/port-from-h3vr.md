# Convert first-game content on the player's PC

Some content may not be shared: the first game's own levels and items belong to its makers. A mod then ships no
content at all. It ships a conversion script, and at first start TubeKit runs it in the background on the player's own
copy of H3VR. The result is an item package in the mod's cache, which the mod lists in the VendO. F45-Redux brings the
first game's levels and flashlights this way.

For your own first-game mod, convert on your own PC and ship the result instead. See
[PORTING_H3VR.md](../PORTING_H3VR.md).

## The code

`src\OldCrates.cs`:

```csharp
// compile: file
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using TubeKit;

[BepInPlugin("yourname.oldcrates", "Old Crates", "1.0.0")]
[BepInDependency(TubeKitInfo.Guid, "0.1.0")]
public class OldCrates : BaseUnityPlugin
{
    TubeMod mod;
    CacheFolder cache;

    void Awake()
    {
        mod = TubeMod.Register(this);

        // A key that ends in "Path" gets a Browse... button on the Mods page.
        var h3vrPath = Config.Bind("General", "H3VRPath", "", "H3VR's folder. Empty means it is found through Steam.");

        // Raise MinProducer when the script changes, so every player's cache is made again.
        cache = mod.Tasks.Cache(null, new CacheOptions { Format = 1, MinProducer = "1.0.0" });
        if (cache.IsGood)
        {
            List();
            return;
        }

        var args = new List<string>();
        if (!string.IsNullOrEmpty(h3vrPath.Value))
        {
            args.Add("--h3vr");
            args.Add(h3vrPath.Value);
        }
        mod.Tasks.Start(new TaskDefinition
        {
            Name = "Old Crates",
            Cache = cache,
            Python = new PythonRun
            {
                Script = "tools\\convert_crates.py",
                Arguments = args,
                ExitMessages = new Dictionary<int, string>
                {
                    [2] = "H3VR was not found. Install it from Steam, or set General.H3VRPath on the Mods page.",
                    [3] = "Not enough free disk space. Free 500 MB and start the game again.",
                },
            },
            OnSucceeded = task => List(),
            OnFailed = task => mod.Log.Error("Old Crates could not convert the crates: " + task.FailReason),
        });
    }

    void List()
    {
        // The converted item package is the cache folder itself.
        ItemPackage pack = mod.Items.LoadPackage(cache.Path);
        if (!pack.Status.IsAvailable)
        {
            mod.Log.Error("Old Crates' converted files cannot be read: " + pack.Status.Reason
                + " Close the game, delete " + cache.Path + ", and start it again.");
            return;
        }
        mod.Vendo.AddPackage(pack);
        mod.Log.Info("Old Crates is ready: " + pack.Items.Count + " crates in the VendO.");
    }
}
```

`tools\convert_crates.py`, shipped beside the DLL with `recipe.json`. TubeKit runs it on RETUBED's Python with
`tubekit_py` on the path, and adds `--out <a new folder>` and `--parent-pid <the game>`.

```python
"""Old Crates' first start: converts the crates from the player's own H3VR into an item package."""
import os
import sys

from tubekit_py import cli

HERE = os.path.dirname(os.path.abspath(__file__))

if __name__ == "__main__":
    # convert reads the recipe, finds H3VR (--h3vr, else Steam), writes the item package and its manifest into --out,
    # and reports progress to TubeKit with --progress.
    sys.exit(cli.main(["convert", os.path.join(HERE, "recipe.json"), "--progress"] + sys.argv[1:]))
```

`recipe.json` names the first game's files to read, the objects to take, and the items they become. The file and
prefab names below are made up. Name the real ones from your own H3VR install, found with `python -m tubekit_py
inspect`.

```json
{
  "format": "tubekit.recipe",
  "version": 1,
  "name": "Old Crates",
  "producerVersion": "1.0.0",
  "cacheFormat": 1,
  "contentModule": "yourname.oldcrates",
  "sources": [
    { "id": "game", "h3vr": "StreamingAssets/example_crates_bundle", "own": false }
  ],
  "defaults": { "surface": "MildSteel_10mm", "vendo": { "description": "From H3VR, converted on your PC." } },
  "items": [
    { "source": "game", "prefab": "ExampleCrateSmall", "id": "CrateSmall", "name": "Small Crate", "kind": "prop" },
    { "source": "game", "prefab": "ExampleCrateLarge", "id": "CrateLarge", "name": "Large Crate", "kind": "prop" }
  ]
}
```

- `"own": false` is required for the first game's files. The converter writes `tubekit.origin.json` with
  `"shippable": false`, and TubeKit's packager refuses a zip that holds such a folder.
- `producerVersion` and `cacheFormat` go into the cache's manifest. Keep them equal to `CacheOptions.MinProducer` and
  `CacheOptions.Format`, and raise both together.
- The recipe format is the same one an author uses on their own mod. See [PORTING_H3VR.md](../PORTING_H3VR.md).

## What you see

At the first start, progress lines in the log, such as `Old Crates: reading H3VR's files, 40%, 0:25`. When it is done,
`Old Crates is ready: 3 crates in the VendO`, and the crates are in the VendO of every sandbox level. Later starts read
the cache at once.

When H3VR is missing, one error line: `Old Crates could not convert the crates: H3VR was not found. Install it from
Steam, or set General.H3VRPath on the Mods page.` The game goes on without the crates.

## Notes

- **Where the files go.** `BepInEx\cache\OldCrates`. It survives updates and removal of the mod. The converted content
  stays on the player's PC. Never put it in a zip.
- **Again.** A cache that fails its check (incomplete, an older format or producer, a file missing or the wrong size) is
  made again at the next start. Players can delete the folder to convert again.
- **A second game.** It waits for the first one's lock, then reads the finished cache.
- **The task's log.** `BepInEx\cache\OldCrates.task_log.txt` holds every line the script printed.
- **The rights rule.** Only content the player owns is read, on the player's PC. The mod's zip holds code, the script,
  and the recipe, nothing of the first game.

See [first-start-task.md](first-start-task.md) for the task and cache in detail, and
[item-package.md](item-package.md) for using a package.
