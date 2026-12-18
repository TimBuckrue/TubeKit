# Load a shader bundle and use a shader from it

Your own shaders come in an AssetBundle you build in Unity and ship beside the DLL. TubeKit loads it once, checks that
the shaders you need can run on this PC, and says why in one line when they cannot.

## Build the bundle

Follow RETUBED's modding guide, section
[Shaders and asset bundles](https://github.com/TimBuckrue/RETUBED/blob/main/docs/MODDING.md#shaders-and-asset-bundles).
It has a Unity project of four files, a shader, and a build script that counts the variants that survive. The rules,
in short:

- Unity 6000.3.3f1, target StandaloneWindows64, Vulkan in the graphics APIs.
- Shaders written for URP 17.3, with URP's shader library.
- No `LightMode` tag and no `RenderPipeline` tag. Shader Graph strips every pass with a `LightMode` tag in a project
  without a render pipeline asset.
- `multi_compile` or `multi_compile_local` for each keyword your code sets.

The guide's script writes `Bundles\myshaders.bundle` with the shader `Hidden/MyMod/Glow`.

## The code

`src\GlowCube.cs`:

```csharp
// compile: file
using BepInEx;
using TubeKit;
using UnityEngine;

[BepInPlugin("yourname.glowcube", "Glow Cube", "1.0.0")]
[BepInDependency(TubeKitInfo.Guid, "0.1.0")]
public class GlowCube : BaseUnityPlugin
{
    TubeMod mod;
    ModBundle shaders;
    Material glow;

    void Awake()
    {
        mod = TubeMod.Register(this);

        // A file name beside the DLL. The shader named here is required: without it the bundle is unavailable.
        shaders = mod.Bundles.Load("myshaders.bundle", "Hidden/MyMod/Glow");
        if (!shaders.Status.IsAvailable)
        {
            // One line with the reason is already in the log. Run without the glow.
            return;
        }
        glow = new Material(shaders.Shader("Hidden/MyMod/Glow")) { name = "MyMod Glow" };
        glow.SetColor("_Color", new Color(1f, 0.6f, 0.1f, 1f));

        TubeGame.SceneLoaded += scene =>
        {
            if (!scene.IsSandbox) return;
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.transform.position = new Vector3(0f, 1.5f, 2f);
            cube.transform.localScale = Vector3.one * 0.3f;
            Destroy(cube.GetComponent<Collider>());
            cube.GetComponent<Renderer>().sharedMaterial = glow;
        };
    }
}
```

Ship the bundle beside the DLL. With TubeKit's tools, name it in `tubekit.json` under `bundles`, and `build --install`
and `package` copy it.

```json
"bundles": ["Bundles/myshaders.bundle"]
```

## What you see

In every sandbox level, an orange cube floats in front of the spawn. When the bundle cannot be used, the log has one
line from the mod that names the file, the reason (missing, built for another Unity, a shader missing or not supported
on this PC), and the shaders. The mod goes on without the glow.

## Notes

- **Once per session.** `Load` keeps the bundle loaded. A second call with the same file returns the same bundle.
- **`Shader(name)`** returns null for a shader that is absent or cannot run here. `UnsupportedShaders` lists those.
- **Other assets.** `shaders.Asset<Mesh>("Assets/MyMod/Lamp.fbx")` takes any asset by name or path.
- **Settings that need the bundle.** Dim their rows with `row.EnabledWhen = () => shaders.Status.IsAvailable`.
- **The first game's bundles** were built with Unity 5.6 for the old pipeline. They do not load here. See
  [PORTING_H3VR.md](../PORTING_H3VR.md).

See [reference/bundles.md](../reference/bundles.md).
