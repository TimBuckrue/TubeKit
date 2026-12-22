# Get the game's own shader

`Shader.Find` does not find the game's shaders, not even in the Hub. They live in the game's content files, not in its
build. TubeKit finds them where the game keeps them.

## The code

`src\SkyBox.cs`:

```csharp
// compile: file
using BepInEx;
using TubeKit;
using UnityEngine;

[BepInPlugin("yourname.skybox", "Sky Box", "1.0.0")]
[BepInDependency(TubeKitInfo.Guid, "1.0.0")]
public class SkyBox : BaseUnityPlugin
{
    TubeMod mod;
    GameShaderHold sky;

    void Awake()
    {
        mod = TubeMod.Register(this);
        TubeGame.SceneLoaded += OnSceneLoaded;
        TubeGame.SceneLeaving += scene => { sky?.Release(); sky = null; };
    }

    void OnSceneLoaded(SceneInfo scene)
    {
        if (!scene.IsSandbox) return;

        // The game's standard lit shader. Null when no loaded content has it.
        Shader standard = mod.Bundles.GameShader("Shader Graphs/Footlong Standard");
        mod.Log.Info("Footlong Standard: " + (standard != null ? "found" : "not loaded here"));

        // A shader only one of the game's content bundles has. TubeKit loads that bundle through the game and holds it.
        sky = mod.Bundles.HoldGameShader("Skybox/Cubemap");
        if (sky.Shader == null)
        {
            mod.Log.Warning("The sky shader was not found. The level keeps its own sky.");
            return;
        }
        var material = new Material(sky.Shader) { name = "Sky Box sky" };
        material.SetColor("_Tint", new Color(0.5f, 0.55f, 0.6f, 1f));
        RenderSettings.skybox = material;
    }
}
```

## What you see

In every sandbox level, the log says whether the standard shader was found, and the sky turns to a flat blue gray. The
hold is released when the player leaves, so the game can unload the content bundle.

## Notes

- **`GameShader(name)`** looks at loaded objects, then at the places TubeKit knows the game keeps the shader.
- **`HoldGameShader(name)`** loads the content bundle that has the shader through the game's own loading, and keeps it
  until `Release` or until the scene goes. Release it when you are done.
- **`ShaderOf(gameObject)`** gives the shader a loaded object draws with, for a material of yours that should match it.
- **For an item's material,** use `mod.Items.GameMaterial`. It also picks a keyword set the game's content has and adds
  a flat normal map when you give none. See [material.md](material.md).
- **Found by `Shader.Find`:** `Sprites/Default`, `UI/Default`, `Skybox/Procedural`, and a few others in the game's build.
  RETUBED's modding guide lists them.

See [reference/bundles.md](../reference/bundles.md#modbundlesgameshader).
