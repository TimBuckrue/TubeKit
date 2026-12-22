# A sandbox level built in code

A new level in the Hub's sandbox panel. TubeKit loads a game scene for it (the Indoor Range), keeps the player, the
VendO, and the game's systems, switches off the scene's walls and decoration, and runs your build routine while the
view is black. Your routine makes the level.

## The code

`src\FlatRange.cs`:

```csharp
// compile: file
using System.Collections;
using BepInEx;
using TubeKit;
using UnityEngine;

[BepInPlugin("yourname.flatrange", "Flat Range", "1.0.0")]
[BepInDependency(TubeKitInfo.Guid, "0.1.0")]
public class FlatRange : BaseUnityPlugin
{
    TubeMod mod;

    void Awake()
    {
        mod = TubeMod.Register(this);
        var level = mod.Levels.Add(new LevelDefinition
        {
            Id = "FlatRange",
            Name = "Flat Range",
            Description = "A wide flat field with a few posts.",
            ThumbnailFile = mod.Paths.InPlugin("flat_range.png"),
            DrawDistance = 1500f,
            Sound = new LevelSound { Tail = "OutsideForest", Reverb = "Forest", Ambience = "Forest1" },
            Build = Build,
        });
        level.Built += l => mod.Log.Info("Flat Range is ready.");
    }

    // The layer the player walks on. On Unity's Default layer the player falls through.
    const int EnvironmentLayer = 3;

    IEnumerator Build(LevelBuildContext ctx)
    {
        // Materials on the game's own shader. Unity's built-in shaders, and a primitive's default material, draw pink.
        var grass = mod.Items.GameMaterial("FlatRange_Ground", color: new Color(0.35f, 0.42f, 0.25f));
        var wood = mod.Items.GameMaterial("FlatRange_Post", color: new Color(0.45f, 0.33f, 0.2f));
        if (grass == null || wood == null)
        {
            ctx.Fail("making materials", "the game's standard shader is not loaded");
            yield break;
        }

        // A ground plane, 400 m wide, on the Environment layer.
        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Ground";
        ground.layer = EnvironmentLayer;
        ground.transform.SetParent(ctx.Root, false);
        ground.transform.localScale = new Vector3(40f, 1f, 40f);
        ground.GetComponent<Renderer>().sharedMaterial = grass;
        yield return null;

        // Posts every 10 m. Yield when the step has used its time, so the game keeps drawing frames.
        for (int i = 0; i < 20; i++)
        {
            var post = GameObject.CreatePrimitive(PrimitiveType.Cube);
            post.name = "Post " + i;
            post.layer = EnvironmentLayer;
            post.transform.SetParent(ctx.Root, false);
            post.transform.localPosition = new Vector3(0f, 1f, 10f + i * 10f);
            post.transform.localScale = new Vector3(0.3f, 2f, 0.3f);
            post.GetComponent<Renderer>().sharedMaterial = wood;
            if (ctx.TimeUp) yield return null;
        }

        // A sun.
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.transform.SetParent(ctx.Root, false);
        sun.type = LightType.Directional;
        sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

        ctx.SetSpawn(new Vector3(0f, 0f, -3f), Quaternion.identity);

        if (ctx.UnknownRoots.Count > 0)
            mod.Log.Warning("The base scene has objects TubeKit does not know: " + string.Join(", ", ctx.UnknownRoots));
    }
}
```

Ship `flat_range.png` beside the DLL: list it in `tubekit.json` under `bundles`, so `build --install` installs it
beside the DLL and the zip has it there.

## What you see

**Flat Range** is in the Hub's sandbox panel with its picture and "Sandbox Scene" under its name. Pick it. The view
stays black while the base scene loads and your routine runs, then fades in. You stand at the spawn point on a green
plane with a row of posts. The VendO is where the Indoor Range has it. **Return To Hub** is in the pause menu.

## Notes

- **Ground.** Put every collider the player stands on, on a layer the player walks on, such as the game's Environment
  layer (3). On Unity's Default layer the player falls through. TubeKit looks for such ground below the spawn point
  (from 3 m above it to 20 m below) when the build ends. When there is none, the build fails with that reason and the
  player goes back to the Hub.
- **Materials.** Unity's built-in shaders and a primitive's default material draw pink in this game, and `Shader.Find`
  returns null for lit shaders. Use `mod.Items.GameMaterial`, or a material on
  `mod.Bundles.GameShader("Shader Graphs/Footlong Standard")`, or a shader from your own bundle. Materials from
  `GameMaterial` go with the scene by themselves.
- **When it is listed.** Register in `Awake`. TubeKit lists the level when the game's content is up, and again after
  every content initialization. A level added later appears in an open panel too.
- **The build routine.** It runs on the main thread, one step per `yield return null`. Keep each step under
  `ctx.SliceMilliseconds` (30 by default) and check `ctx.TimeUp` in long loops.
- **Failure.** An exception or `ctx.Fail(step, reason)` ends the build. The player goes back to the Hub, and one error
  line names the step. The player is never left in a black void.
- **Assets.** Objects under `ctx.Root` go with the scene. Pass textures, meshes, and materials you make to
  `ctx.Track`, so they are destroyed when the level unloads.
- **IDs.** The content ID is `extref://yourname.flatrange/Scene/FlatRange`. The scene ID is made from it. Vault scenes
  saved in the level refer to them, so never change `Id`, `ContentId`, or `SceneGuid` after a release.
- **Slow preparation.** Read big files in `OnPicked`, on a worker thread, while the base scene loads. For work at first
  start, see [first-start-task.md](first-start-task.md) and [level-placeholder.md](level-placeholder.md).
- **Sounds.** `LevelSound` takes the game's own sound class names. Look them up with [gameapi](find-game-api.md).

See [reference/levels.md](../reference/levels.md).
