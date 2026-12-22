# First-start work in the background, with progress and a cache

Slow work that a mod does once, such as converting content, runs in the background while the game starts. TubeKit
writes progress lines to the log, shows a tile in the Hub's sandbox panel, and keeps the result in a cache folder that
survives updates. A second copy of the game waits for the first one. A cache that is complete loads at once at the next
start.

The work here is a Python script run on RETUBED's own Python, the way a mod converts first-game levels on the
player's PC.

## The code

`src\SlowBake.cs`:

```csharp
// compile: file
using System.Collections.Generic;
using System.IO;
using BepInEx;
using TubeKit;

[BepInPlugin("yourname.slowbake", "Slow Bake", "1.0.0")]
[BepInDependency(TubeKitInfo.Guid, "0.1.0")]
public class SlowBake : BaseUnityPlugin
{
    TubeMod mod;
    CacheFolder cache;

    void Awake()
    {
        mod = TubeMod.Register(this);

        // BepInEx\cache\SlowBake. Raise Format when the files' layout changes, and MinProducer when the script changes.
        cache = mod.Tasks.Cache(null, new CacheOptions { Format = 1, MinProducer = "1.0.0" });

        string why = cache.Check();
        if (why == null)
        {
            Use();   // made at an earlier start
            return;
        }
        mod.Log.Info("Slow Bake is preparing its files (" + why + "). This happens once.");
        mod.Tasks.Start(new TaskDefinition
        {
            Name = "Slow Bake",
            Cache = cache,
            HubTileText = "Slow Bake preparing,\nplease wait...",
            Python = new PythonRun
            {
                Script = "tools\\bake.py",   // beside the DLL
                ExitMessages = new Dictionary<int, string> { [2] = "The source files were not found. Reinstall Slow Bake." },
            },
            OnSucceeded = task => Use(),
            OnFailed = task => mod.Log.Error("Slow Bake could not prepare its files: " + task.FailReason),
        });
    }

    void Use()
    {
        string text = File.ReadAllText(Path.Combine(cache.Path, "baked.txt"));
        mod.Log.Info("Slow Bake is ready (" + text.Length + " characters baked).");
    }
}
```

`tools\bake.py`, shipped beside the DLL. TubeKit runs it with `--out <a new folder>` and `--parent-pid <the game>`.
Lines that start with `@@TK ` are for the player. Every other line goes to the task's log file only.

```python
"""Slow Bake's first-start work. Writes baked.txt and manifest.json into --out."""
import argparse
import json
import os
import sys
import time

from tubekit_py.progress import watch_parent

TAG = "@@TK "


def tell(line):
    print(TAG + line, flush=True)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", required=True)
    ap.add_argument("--parent-pid", type=int)
    a = ap.parse_args()
    if a.parent_pid:
        watch_parent(a.parent_pid)          # ends this script when the game ends
    start = time.time()

    tell("stage 0 60 20 baking")            # from 0% to 60%, usually 20 seconds
    lines = []
    for i in range(200):
        lines.append("line %d" % i)
        time.sleep(0.1)
        print("baked line", i)               # detail: the task's log file only
    tell("stage 60 100 2 writing")
    os.makedirs(a.out, exist_ok=True)
    path = os.path.join(a.out, "baked.txt")
    with open(path, "w", encoding="utf-8") as f:
        f.write("\n".join(lines))

    # The manifest is written last. The cache check reads it.
    manifest = {"complete": True, "format": 1, "extractor": "1.0.0",
                "files": {"baked.txt": {"size": os.path.getsize(path)}}}
    with open(os.path.join(a.out, "manifest.json"), "w", encoding="utf-8") as f:
        json.dump(manifest, f)
    tell("done %.1f" % (time.time() - start))
    return 0


if __name__ == "__main__":
    sys.exit(main())
```

In `tubekit.json`, list the script so the zip has it: `"package": {"name": "Slow_Bake", "files": ["README.md",
"LICENSE", "tools/bake.py"]}`. `package.files` go into the zip only: to try the mod with `build --install`, copy the
folder `tools` beside the installed DLL by hand.

## What you see

At the first start, the log has `Slow Bake is preparing its files`, then progress lines such as
`Slow Bake: baking, 34%, 0:07`, at most every 2 seconds and at least every 10. The Hub's sandbox panel shows the tile
until the work is done, then `Slow Bake is ready`. At the next start the cache is good, and `Use` runs at once.

When the script fails, the log has one error line with the reason (its `fail` line, else the exit message, else the
exit code) and where its log file is: `BepInEx\cache\SlowBake.task_log.txt`. The game goes on without the mod's files.

## Notes

- **The protocol.** `say <text>`, `warn <text>`, `stage <from> <to> <seconds> <name>`, `fail <reason>`, and
  `done <seconds>`, each after the tag. `PythonRun.Tag` changes the tag.
- **The cache.** TubeKit takes the lock `<cache>.lock`, deletes leftovers, gives the script a new folder, and puts it in
  the cache's place only when the script succeeded. A failed run leaves the old cache as it was.
- **Good or not.** `cache.Check()` returns null when `manifest.json` says complete, has the format, a producer
  (`extractor`) no older than `MinProducer`, and every listed file at its size. Otherwise it says why.
- **Files written at run time.** Pictures and other files the mod writes into its cache while the game runs are not in
  the manifest. Name them in `CacheOptions.RunTimeFiles` (default `vendo_*.png` and `runtime/*`).
- **A folder the player chose.** Pass it as `CacheOptions.FolderOverride`. A folder that holds other files is never
  replaced. The task fails and says so.
- **Python.** `-E -s -B -u -X utf8`, below-normal priority, no window. The player's own Python setup is kept out.
  `tubekit_py` is on the path. Never `pip install` anything: use what RETUBED's Python has.
- **Work in C# instead.** Set `TaskDefinition.Work` instead of `Python`. It runs on a worker thread, reports through
  `TaskProgress` (`Stage`, `Say`, `Warn`, `Detail`), and must not touch Unity objects. Throw to fail.

See [reference/tasks.md](../reference/tasks.md).
