# A placeholder while levels prepare

A tile in the Hub's sandbox panel that says the mod is preparing, for a mod whose levels need work first, such as a
conversion at first start. The tile cannot be picked. When the levels are added, they take its place.

## The code

`src\SlowRange.cs`:

```csharp
// compile: file
using System.Collections;
using BepInEx;
using TubeKit;
using UnityEngine;

[BepInPlugin("yourname.slowrange", "Slow Range", "1.0.0")]
[BepInDependency(TubeKitInfo.Guid, "0.1.0")]
public class SlowRange : BaseUnityPlugin
{
    TubeMod mod;

    void Awake()
    {
        mod = TubeMod.Register(this);
        mod.Run(Prepare(), "preparing the level");
    }

    IEnumerator Prepare()
    {
        var tile = mod.Levels.ShowPreparingTile("Slow Range preparing,\nplease wait...");

        // Stands in for real work, such as reading the mod's files.
        yield return new WaitForSeconds(20f);

        mod.Levels.Add(new LevelDefinition
        {
            Id = "SlowRange",
            Name = "Slow Range",
            Build = ctx => BuildLevel(ctx),
        });
        tile.Remove();   // in the same frame, so the level takes the tile's place
    }

    IEnumerator BuildLevel(LevelBuildContext ctx)
    {
        // The game's own shader: a primitive's default material draws pink in this game.
        var concrete = mod.Items.GameMaterial("SlowRange_Floor", color: new Color(0.5f, 0.5f, 0.48f));
        if (concrete == null)
        {
            ctx.Fail("making materials", "the game's standard shader is not loaded");
            yield break;
        }
        var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        floor.layer = 3;   // the Environment layer: the player walks on it, and falls through the Default layer
        floor.transform.SetParent(ctx.Root, false);
        floor.transform.localScale = new Vector3(10f, 1f, 10f);
        floor.GetComponent<Renderer>().sharedMaterial = concrete;
        ctx.SetSpawn(Vector3.zero, Quaternion.identity);
    }
}
```

## What you see

For the first 20 seconds the Hub's sandbox panel has a black tile with the text in the title's font. It ignores the
pointer. Then **Slow Range** stands in its place. A panel opened later shows the tile or the level, whichever is
current.

## Notes

- A background task shows the same tile by itself: set `TaskDefinition.HubTileText`. The tile goes when the task ends,
  in the frame `OnSucceeded` runs, so add the levels there. See [first-start-task.md](first-start-task.md).
- `mod.Run` runs the coroutine on TubeKit's host. An exception in it is one line in the mod's log.
- Call `Remove` on every path, the failure path too. A failed preparation should log one line that says what to do.

See [reference/levels.md](../reference/levels.md#modlevelsshowpreparingtile).
