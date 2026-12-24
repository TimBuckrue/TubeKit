# A material on the game's own shader

The game draws its items with one standard lit shader, which a mod cannot find with `Shader.Find`. TubeKit makes
materials on it from a short description, with the keyword sets and render settings the game's own materials use, so a
mod's items are lit as the game's are.

## The code

`src\Paint.cs`. Ship `panel_base.png` and `panel_normal.png` beside the DLL.

```csharp
// compile: file
using System.IO;
using BepInEx;
using TubeKit;
using UnityEngine;

[BepInPlugin("yourname.paint", "Paint", "1.0.0")]
[BepInDependency(TubeKitInfo.Guid, "1.0.0")]
public class Paint : BaseUnityPlugin
{
    TubeMod mod;

    void Awake()
    {
        mod = TubeMod.Register(this);
        TubeGame.SceneLoaded += scene => { if (scene.IsSandbox) ShowSwatches(); };
    }

    void ShowSwatches()
    {
        var swatches = new[]
        {
            // Plain values: no textures needed.
            new MaterialDescription { Name = "Paint red", Color = new Color(0.6f, 0.08f, 0.06f), Roughness = 0.4f },
            new MaterialDescription { Name = "Paint steel", Color = new Color(0.55f, 0.55f, 0.57f), Metal = 1f, Roughness = 0.3f },
            new MaterialDescription { Name = "Paint glow", Color = Color.black, Emission = new Color(0f, 2f, 1.5f) },
            // Textures from files, in the game's layout. See the notes.
            new MaterialDescription
            {
                Name = "Paint panel",
                BaseMap = LoadTexture("panel_base.png", linear: false),
                NormalMap = LoadTexture("panel_normal.png", linear: true),
                Tiling = new Vector2(2f, 2f),
                Roughness = 0.7f,
            },
            // A lens: an unlit, see-through glow.
            new MaterialDescription { Name = "Paint lens", Color = new Color(1f, 0.9f, 0.6f, 0.4f), Blend = MaterialBlend.Additive },
        };
        for (int i = 0; i < swatches.Length; i++)
        {
            Material m = mod.Items.GameMaterial(swatches[i]);
            if (m == null)
            {
                mod.Log.WarningOnce("shader", "The game's standard shader is not loaded here. The swatches are left out.");
                return;
            }
            var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(ball.GetComponent<Collider>());
            ball.transform.position = new Vector3(-1f + i * 0.5f, 1.4f, 2f);
            ball.transform.localScale = Vector3.one * 0.3f;
            ball.GetComponent<Renderer>().sharedMaterial = m;
        }
    }

    Texture2D LoadTexture(string file, bool linear)
    {
        string path = mod.Paths.InPlugin(file);
        if (!File.Exists(path)) return null;
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true, linear) { name = file };
        tex.LoadImage(File.ReadAllBytes(path));
        return mod.Items.Track(tex);
    }
}
```

## What you see

In every sandbox level, five balls in a row in front of the spawn: red paint, bright steel, a cyan glow, a textured
panel, and a faint see-through lens. Each is lit by the level's lights as the game's items are.

## Notes

- **The textures' layout.** A normal map has y in RGB and x in alpha, as the game's normal maps do. A packed map has
  occlusion in red, roughness in green, and metal in blue. Without a packed map, `Roughness` and `Metal` make one.
  Without a normal map, a flat one is used.
- **Cutout and two-sided.** `Cutout` above 0 cuts away where the base map's alpha is below it. `TwoSided` draws both
  faces, for leaves and thin sheets.
- **Emission** above 1 glows brighter. The game has no cutout variant with emission: a material with both loses the
  emission, with one warning.
- **Blend.** `Transparent` and `Additive` make an unlit glow for lenses and light cones. They take no light.
  `LitTransparent` makes lit glass, a visor, or a sticker: the base map's alpha times the color's alpha is how much of it
  shows. It has no emission and no cutout.
- **Vertex colors.** `VertexColors` from 0 to 1 tints an opaque, cut-out, or lit transparent surface by its mesh's
  vertex colors.
- **Null.** `GameMaterial` returns null when the game's shader is not loaded in this scene. Make materials in a level.
- **Short form.** `mod.Items.GameMaterial(name, baseMap, normalMap, packedMap, color)` for the common case.
- **The converter** turns the first game's materials into the same description, by the same rules.

See [reference/items.md](../reference/items.md#materialdescription).
