# Work at first start

Slow work in the background with a progress bar, done once.

Some mods need work before they can run: converting content, reading large files, making levels. Done in `Awake`, it
would hold the game's start. TubeKit runs it in the background instead, while the game starts and the player walks to
the Hub. It writes progress lines in the log, shows a tile in the Hub's sandbox panel while it works, and keeps the
result in a cache folder, so the next start finds it done.

## What you need

- [Your first code mod](code-first-mod.md), done: `C:\MyMod`.
- The game closed.

## The work

1. Make a new file `MyFirstStart.cs` in `C:\MyMod\src`, with this in it, and save.

   ```csharp
   // compile: file
   using System.IO;
   using System.Threading;
   using TubeKit;

   namespace MyMod
   {
       // slow work done once: a file of 1000 lines in My Mod's cache, kept for later starts
       internal static class MyFirstStart
       {
           internal static void Add(TubeMod mod)
           {
               // BepInEx\cache\MyModFiles. Raise Format when what the work writes changes: every player's cache is made again
               CacheFolder cache = mod.Tasks.Cache("MyModFiles", new CacheOptions { Format = 1, MinProducer = "1.0.0" });
               string why = cache.Check();
               if (why == null)
               {
                   Use(mod, cache);   // made at an earlier start
                   return;
               }
               mod.Log.Info("My Mod is preparing its files (" + why + "). This happens once.");
               mod.Tasks.Start(new TaskDefinition
               {
                   Name = "My Mod files",
                   Cache = cache,
                   HubTileText = "My Mod preparing,\nplease wait...",
                   Work = Work,
                   OnSucceeded = task => Use(mod, cache),
                   OnFailed = task => mod.Log.Error("My Mod could not prepare its files: " + task.FailReason),
               });
           }

           // the work, on a thread of its own: it must not touch the game's objects
           static void Work(TaskProgress progress)
           {
               progress.Stage("writing the list", 0, 100, 10);
               string list = Path.Combine(progress.Folder, "list.txt");
               using (var writer = new StreamWriter(list))
               {
                   for (int i = 0; i < 1000; i++)
                   {
                       progress.Stop.ThrowIfCancellationRequested();   // the game is closing
                       writer.WriteLine("line " + i);
                       Thread.Sleep(10);   // stands in for slow work
                   }
               }
               long size = new FileInfo(list).Length;
               // last: the manifest, which the cache check reads at every start
               File.WriteAllText(Path.Combine(progress.Folder, "manifest.json"),
                   "{\"complete\": true, \"format\": 1, \"extractor\": \"1.0.0\", \"files\": {\"list.txt\": {\"size\": " + size + "}}}");
           }

           // on the game's main thread, once the files are there
           static void Use(TubeMod mod, CacheFolder cache)
           {
               int lines = File.ReadAllLines(Path.Combine(cache.Path, "list.txt")).Length;
               mod.Log.Info("My Mod is ready: " + lines + " lines prepared.");
           }
       }
   }
   ```

2. Open `src\MyMod.cs`. In `Awake`, under the line `Mod = TubeMod.Register(this);`, add the line
   `MyFirstStart.Add(Mod);`, and save.

3. Double-click `build.cmd`. Then press **Play** in RETUBED, walk to the Hub's sandbox panel, and look at its last
   tile.

   ![The Hub's sandbox panel with the tile My Mod preparing, please wait marked 1 after the levels](img/code-first-start-task-tile.jpg)

   While the work runs, the last tile says `My Mod preparing, please wait...` (1 in the picture). It cannot be
   picked. It goes when the work is done, about ten seconds after the game started.

4. Close the game and open `C:\RETUBED\recompdata\mods\BepInEx\LogOutput.log`.

   ```text
   [Info   :    My Mod] My Mod is preparing its files (there is no cache yet). This happens once.
   [Info   :    My Mod] My Mod files: writing the list, 41%, 4 s
   [Info   :    My Mod] My Mod files: done in 10 s. The cache takes 1 MB in C:\RETUBED\recompdata\mods\BepInEx\cache\MyModFiles.
   [Info   :    My Mod] My Mod is ready: 1000 lines prepared.
   ```

   The reason in the first line, the percents, and the seconds differ from start to start.

5. Start the game again.

   The log has `My Mod is ready: 1000 lines prepared.` at once, with no progress lines: the cache was good.

## How it works

- **The cache folder.** `mod.Tasks.Cache` names a folder in `C:\RETUBED\recompdata\mods\BepInEx\cache`. It stays when
  the mod is updated or removed, so the work is not done again for a new version. `cache.Check()` says why the cache
  is not good, or null when it is.
- **The manifest.** The work writes `manifest.json` last: `complete`, the `format` of `CacheOptions.Format`, the
  `extractor` version, at least `MinProducer`, and every file with its size. A cache whose manifest is missing,
  incomplete, older, or names a file that is missing or of another size is made again at the next start.
- **A fresh folder.** The work writes into `progress.Folder`, a new empty folder. Only when it succeeds does TubeKit
  put it in the cache's place. A failed run leaves the old cache as it was.
- **Progress.** `progress.Stage` says what runs, from which percent to which, and how long it usually takes. TubeKit
  moves the percent along by itself and writes a line at most every 2 seconds and at least every 10.
  `progress.Say` and `progress.Warn` write a line of your own. `progress.Detail` writes only to the task's own log
  file, `BepInEx\cache\MyModFiles.task_log.txt`.
- **Failing.** An exception in the work fails the task, with its message as the reason. `OnFailed` runs, and the game
  goes on without the mod's files. Leave the features that need them off there.
- **Two copies of the game.** The second waits for the first one's work, then uses its cache.
- **The tile.** `HubTileText` shows the tile while the task runs. A mod whose levels need the work adds them in
  `OnSucceeded`: they take the tile's place.

The work can also be a Python script run on RETUBED's own Python, such as a converter. See
[first-start-task.md](../recipes/first-start-task.md).

## If it did not work

| You see | Do this |
| --- | --- |
| `My Mod could not prepare its files:` and a reason | The reason says what went wrong in the work. The task's log file has every line of detail. |
| The work runs at every start | The manifest does not match: check that `format` in it is `CacheOptions.Format`, and that every file it lists has that size. |
| The game waits at its start | The work ran in `Awake` instead of in `Work`. Keep slow work in `Work`. |

## Next

- [Convert on the player's PC](code-convert-on-player-pc.md): a task that converts content the mod may not ship.
- [The tasks reference](../reference/tasks.md): every call and option.
