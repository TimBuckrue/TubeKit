# Convert on the player's PC

First-game content converted from the player's own files.

## Why

You may ship only what is yours, or what you have permission to ship. The first game's own levels and items belong to
its makers, and so does another author's mod. A mod that brings such content to RETUBED therefore ships none of it. It
ships a recipe that names what to read and what it becomes, and at the first start TubeKit runs its converter on the
player's own copy of H3VR, in the background. The result stays in the player's cache folder and never leaves their PC.

For first-game content that is your own, convert it once on your own PC and ship the result in your mod, as an item
package. [Converting your own H3VR mod](../PORTING_H3VR.md) explains that, and TubeKit for Unity opens such a mod as
prefabs.

## The three parts

| Part | What it is |
| --- | --- |
| `recipe.json` | Data: the first game's files to read, the objects to take from them, and the items they become. It ships with the mod. |
| `tools\convert.py` | A Python script of three lines that runs TubeKit's converter on the recipe. It ships with the mod. TubeKit runs it on RETUBED's own Python. |
| The task | Code in the mod that runs the script at the first start, as [Work at first start](code-first-start-task.md) runs its work, and loads the converted item package when it is done. |

## The code

`src\MyOldCrates.cs`, with the line `MyOldCrates.Add(Mod, Config);` in `Awake` of `src\MyMod.cs`:

```csharp
// compile: file
using System.Collections.Generic;
using BepInEx.Configuration;
using TubeKit;

namespace MyMod
{
    // crates converted from the player's own H3VR at the first start, then listed in the VendO
    internal static class MyOldCrates
    {
        internal static void Add(TubeMod mod, ConfigFile config)
        {
            // a setting whose key ends in "Path" gets a Browse... button on the Mods page
            var h3vrPath = config.Bind("General", "H3VRPath", "", "H3VR's folder. Empty means it is found through Steam.");

            // BepInEx\cache\MyOldCrates. Raise MinProducer with the recipe's producerVersion when the recipe changes
            CacheFolder cache = mod.Tasks.Cache("MyOldCrates", new CacheOptions { Format = 1, MinProducer = "1.0.0" });
            if (cache.IsGood)
            {
                List(mod, cache);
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
                Name = "My old crates",
                Cache = cache,
                Python = new PythonRun
                {
                    Script = "tools\\convert.py",
                    Arguments = args,
                    ExitMessages = new Dictionary<int, string>
                    {
                        [2] = "H3VR was not found. Install it from Steam, or set General.H3VRPath on the Mods page.",
                    },
                },
                OnSucceeded = task => List(mod, cache),
                OnFailed = task => mod.Log.Error("My Mod could not convert the crates: " + task.FailReason),
            });
        }

        // the converted item package is the cache folder itself
        static void List(TubeMod mod, CacheFolder cache)
        {
            ItemPackage pack = mod.Items.LoadPackage(cache.Path);
            if (!pack.Status.IsAvailable)
            {
                mod.Log.Error("The converted crates cannot be read: " + pack.Status.Reason
                    + " Close the game, delete " + cache.Path + ", and start it again.");
                return;
            }
            mod.Vendo.AddPackage(pack);
        }
    }
}
```

`tools\convert.py`, beside `src`:

```python
import os
import sys

from tubekit_py import cli

HERE = os.path.dirname(os.path.abspath(__file__))

if __name__ == "__main__":
    sys.exit(cli.main(["convert", os.path.join(HERE, "recipe.json"), "--progress"] + sys.argv[1:]))
```

TubeKit adds `--out <a new folder>` and `--parent-pid <the game>` when it runs the script, and the converter writes
the item package and its manifest into that folder. `recipe.json` goes in `tools` beside it. Its format and an example
are in [port-from-h3vr.md](../recipes/port-from-h3vr.md): each source the first game owns says `"own": false`.

Ship both files: in `tubekit.json`, list them under `package.files`, such as
`"files": ["README.md", "LICENSE", "tools/convert.py", "tools/recipe.json"]`. For a try with `build.cmd`, which does
not install `package.files`, copy the folder `tools` into `C:\RETUBED\recompdata\mods\BepInEx\plugins\MyMod` by hand.

## What the player sees

At the first start, progress lines in the log, such as `My old crates: reading H3VR's files, 40%, 25 s`, then the
crates in the VendO of every sandbox level. Later starts read the cache at once. When H3VR is not found, one error
line with the message of exit code 2, and the game goes on without the crates.

## The rules TubeKit keeps

- The converter writes `tubekit.origin.json` with `"shippable": false` into what it converts from a source that is not
  yours, and `package.cmd` refuses a zip that holds such a folder, or anything under a `cache` folder.
- The cache is in `C:\RETUBED\recompdata\mods\BepInEx\cache`. It survives an update or removal of the mod and is made
  again when it fails its check.

## Next

- [port-from-h3vr.md](../recipes/port-from-h3vr.md): the whole mod, with its recipe.
- [PORTING_H3VR.md](../PORTING_H3VR.md): the converter, its recipe format, and what it converts.
- [Work at first start](code-first-start-task.md): tasks and caches in detail.
