# Asset bundles and shaders

Your own bundles, and the game's own shaders.

An asset bundle is a file Unity builds from assets of a Unity project: shaders, meshes, textures, and the rest. A code
mod ships one beside its DLL and loads what it needs from it while the game runs. Most mods need no bundle: items made
in Unity go in an item package, and the materials of items made in code use the game's own shader. A bundle is for
what neither does, most often a shader of your own.

## What you need

- [Your first code mod](code-first-mod.md), done: `C:\MyMod`.
- A bundle built for this game. RETUBED's modding guide, section
  [Shaders and asset bundles](https://github.com/TimBuckrue/RETUBED/blob/main/docs/MODDING.md#shaders-and-asset-bundles),
  has a small Unity project and a build script that make one. In short: Unity 6000.3.3f1, the target
  StandaloneWindows64 with Vulkan, shaders written for URP 17.3, and no `LightMode` or `RenderPipeline` tag in them.
  This page uses the guide's bundle, `myshaders.bundle`, with the shader `Hidden/MyMod/Glow`.

## Ship the bundle

1. Put the bundle in `C:\MyMod\Bundles\myshaders.bundle`.

2. In `tubekit.json`, list it under `bundles`, and save:

   ```json
   "bundles": ["Bundles/myshaders.bundle"],
   ```

   `build.cmd` now installs it beside `MyMod.dll`, and `package.cmd` puts it in the players' zip.

## Load it and use a shader from it

3. Make a new file `MyGlow.cs` in `C:\MyMod\src`, with this in it, and save. Then add the line `MyGlow.Add(Mod);` in
   `Awake` of `src\MyMod.cs`, under `Mod = TubeMod.Register(this);`.

   ```csharp
   // compile: file
   using TubeKit;
   using UnityEngine;

   namespace MyMod
   {
       // a glowing cube in every sandbox level, drawn with a shader from My Mod's own bundle
       internal static class MyGlow
       {
           internal static void Add(TubeMod mod)
           {
               // the file beside the DLL, and the shader the mod needs from it
               ModBundle shaders = mod.Bundles.Load("myshaders.bundle", "Hidden/MyMod/Glow");
               if (!shaders.Status.IsAvailable)
                   return;   // TubeKit wrote one line with the reason in the log. The mod runs on without the glow

               var glow = new Material(shaders.Shader("Hidden/MyMod/Glow")) { name = "My Mod glow" };
               glow.SetColor("_Color", new Color(1f, 0.6f, 0.1f, 1f));

               TubeGame.SceneLoaded += scene =>
               {
                   if (!scene.IsSandbox) return;
                   var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                   cube.transform.position = new Vector3(0f, 1.5f, 2f);
                   cube.transform.localScale = Vector3.one * 0.3f;
                   Object.Destroy(cube.GetComponent<Collider>());
                   cube.GetComponent<Renderer>().sharedMaterial = glow;
               };
           }
       }
   }
   ```

4. Double-click `build.cmd`, press **Play** in RETUBED, and go to the Indoor Range.

   An orange cube floats in front of the start.

What TubeKit does for you:

- `Load` reads the bundle once a session. A second call with the same file returns the same bundle.
- It checks that each shader you name is in the bundle and can run on this PC. When one cannot, or the file is
  missing or was built with another Unity, the bundle's `Status` is unavailable, and one line in the log names the
  file, the reason, and the shaders.
- `Shader(name)` gives a shader of the bundle, or null. `Asset<Mesh>("Assets/MyMod/Lamp.fbx")` gives any other asset,
  by its name or its path in the Unity project.

A settings row that needs the bundle can be dimmed while it is missing: `row.EnabledWhen = () => shaders.Status.IsAvailable;`.

## The game's own shaders

`Shader.Find` does not find the game's shaders: they are in the game's content files, not in its program. TubeKit
finds them where the game keeps them.

```csharp
// compile: page
// the game's standard lit shader, or null when no content loaded here has it
Shader standard = mod.Bundles.GameShader("Shader Graphs/Footlong Standard");
mod.Log.Info("The standard shader is " + (standard != null ? "here" : "not loaded here"));
```

- `GameShader(name)` looks in what is loaded, then in the places TubeKit knows the game keeps that shader.
- `HoldGameShader(name)` loads the content that has the shader through the game, and holds it until you call
  `Release` on what it returned, or the level ends.
- For an item's material, use `mod.Items.GameMaterial`, as [Items built in code](code-runtime-item.md) does. It finds
  the game's shader and sets the material up as the game's own are.

## If it did not work

| You see | Do this |
| --- | --- |
| `tubekit.json "bundles": Bundles/myshaders.bundle was not found.` when you build | The file is not at that path from `C:\MyMod`. Put it there, or change the path. |
| The log says the bundle was built for another Unity | Build it again with Unity 6000.3.3f1, as RETUBED's guide says. |
| The log says a shader is not supported on this PC | The shader was stripped or written for another pipeline. Follow the rules of RETUBED's guide, and count the variants its script reports. |

## Next

- [shader-bundle.md](../recipes/shader-bundle.md) and [game-shader.md](../recipes/game-shader.md): one complete mod
  each.
- [The bundles reference](../reference/bundles.md): every call.
- [Work at first start](code-first-start-task.md): slow work done once, such as reading big files.
