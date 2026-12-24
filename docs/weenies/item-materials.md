<!-- kind: tutorial -->
# Materials and textures

Colors, textures, metal, roughness, glow, and see-through parts that look right in the game.

## What you will make

A material with your textures on the mug of [A prop from your own model](item-prop-from-model.md), as the game draws
it. The game draws every item with its own standard shader. TubeKit turns your Unity materials into that shader's
values when it builds, so you make ordinary URP materials and the game shows them as close as it can.

## What you need

- [A prop from your own model](item-prop-from-model.md), done: the **Mug** prefab in `Assets > Rail Kit > Items`.
  Any item of yours works the same way.
- Your textures as image files, such as `.png`: a color map, and if you have them a normal map, a metallic map, and an
  occlusion map.

## Steps

### Make a material

1. In the Project window, open `Assets > Rail Kit`, right-click an empty part of the folder, and choose
   **Create > Material**. Type `Mug Glaze` and press Enter.

   A new material, **Mug Glaze**, is selected. The Inspector shows its **Shader**: `Universal Render Pipeline/Lit`,
   URP Lit for short. TubeKit exports URP Lit, URP Simple Lit, URP Unlit, and TubeKit/Item Preview. Any other shader
   is an error at the check.

   ![The Inspector of a URP Lit material, with Base Map marked 1, Metallic Map and Smoothness marked 2, Normal Map marked 3, and Emission marked 4](img/item-materials-urp-lit.png)

2. Drag your color texture from the Project window onto the small square beside **Base Map** (1 in the picture). Click
   the color beside it to tint the texture, or set only the color for a plain material.

   The ball at the bottom of the Inspector shows the texture.

3. For metal and shine, set **Metallic Map** and **Smoothness** (2 in the picture): drag a metallic map onto
   **Metallic Map**, or leave it empty and drag the sliders. Smoothness is the opposite of roughness: 1 is a mirror,
   0 is chalk.

   The game takes metal, roughness, and occlusion from one packed map. TubeKit packs **Metallic Map**, **Occlusion
   Map**, and the smoothness for you when it builds.

4. For a normal map, select the normal map texture in the Project window first, set **Texture Type** to **Normal
   map** in its Inspector, and press **Apply**. Then drag it onto **Normal Map** (3 in the picture).

   TubeKit turns the normal map into the game's own layout when it builds.

5. For a glowing part, such as a lamp's lens, check **Emission** (4 in the picture) and set its color, with an
   emission map when only some of the texture glows.

   A color above 1 glows brighter.

### Put it on the mug

6. Double-click the **Mug** prefab in `Assets > Rail Kit > Items`.

   The prefab opens on its own in the Scene view, and the Hierarchy lists its parts: **Mug**, the model under it, and
   **Body** and **Handle** under the model.

7. Drag **Mug Glaze** from the Project window onto **Body** in the Hierarchy, then onto **Handle**.

   The parts show the new material. A part with several materials has a list of them under **Materials** on its
   **Mesh Renderer**: drag the material onto the line you want, such as **Element 0**.

8. Press the left arrow at the top left of the Hierarchy.

   The prefab closes. When Unity asks whether to save, press **Save**.

### See-through, cut out, and two-sided parts

9. For glass, set **Surface Type** to **Transparent** at the top of the material, under **Surface Options**.

   The game lights it as Unity does. The base map's alpha times the color's alpha is how much of it shows: lower
   the color's alpha for clearer glass. A transparent part does not glow and is not cut out.

   For a glowing see-through part, such as a lamp's lens, use the shader **Universal Render Pipeline/Unlit** with
   Surface Type **Transparent** instead. The game draws it as an unlit glow.

10. For a part with holes in its texture, such as a grate, check **Alpha Clipping** under **Surface Options** and set
    its **Threshold**.

    Pixels with an alpha below the threshold are cut away. A material that is cut out and emissive does not glow in the
    game: the check warns.

11. For a thin part seen from both sides, such as a sheet, set **Render Face** to **Both**.

    **Back** alone is not drawn by the game, and the check warns.

## Check it worked

- **Problems** in the TubeKit window shows no line about **Mug Glaze**.
- After **Test in Game**, the mug's picture under the test's line shows it in its new colors, as the game draws them.
  The game's light differs from Unity's, so compare it with the picture, not with the Scene view.

## If it did not work

| You see | Do this |
| --- | --- |
| `The material ... uses the shader ..., which TubeKit cannot export. Change it to URP Lit, Simple Lit, or Unlit, or to TubeKit/Item Preview.` | Select the material and change its **Shader** to **Universal Render Pipeline > Lit**. |
| `The texture ... on the material ... is not imported as a normal map. Set its Texture Type to Normal map.` | Do step 4 for that texture. |
| `The material ... uses the specular workflow. Set its Workflow Mode to Metallic.` | Set **Workflow Mode** to **Metallic** at the top of the material. |

A texture above 4096 pixels on a side gets a warning: make it smaller. Detail maps and height maps are left out, with
a note. [My item looks or acts wrong](fix-item-looks-wrong.md#how-it-looks) has more.

## TubeKit/Item Preview

Items you import, from an item package or from a first-game mod, come with materials on the shader
**TubeKit/Item Preview**. It shows the game's own material values as they are, in the game's own texture layout.

![The Inspector of a TubeKit/Item Preview material, with Base Map marked 1, Normal Map (game layout) marked 2, Packed Map marked 3, and Emission marked 4](img/item-materials-preview-gui.png)

| Field | What it is |
| --- | --- |
| **Base Map** (1 in the picture) | The color texture, with the color beside it. Its alpha cuts out and makes see-through. |
| **Normal Map (game layout)** (2 in the picture) | A normal map already in the game's layout: y in the color channels, x in alpha. Its scale shows beside it once a map is set. |
| **Packed Map (occlusion, roughness, metal)** (3 in the picture) | Occlusion in red, roughness in green, metal in blue. Without it, **Roughness** and **Metal** set the values. |
| **Emission** (4 in the picture) | The glow, a map and a color. |
| **Cutout**, **Two Sided**, **Blend** | Cut away below this alpha (0 is off), drawn from both sides, and **Opaque**, **Transparent**, **Additive**, or **Lit Transparent**. Transparent and Additive are unlit glows. Lit Transparent is lit, as glass. |
| **Vertex Colors** | How much the mesh's vertex colors tint the surface, 0 to 1. Opaque and Lit Transparent only. |
| **Decal Order** | -1 for a part that is not a decal. 0 to 30: a see-through part drawn after the solid ones, a higher order over a lower one. |

Use it to change an imported material, not for your own textures: ordinary normal maps and metallic maps belong on
URP Lit, which converts them.

## Next

- [Colliders and surfaces](item-colliders-surfaces.md): the shape the game feels and what it is made of.
- [Materials and textures](../UNITY.md#materials-and-textures) in TubeKit for Unity's manual: every value the export
  takes, and what it leaves out.
