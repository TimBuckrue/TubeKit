# Decals

A decal lays a picture on the surfaces of your level: a sign on a wall, a stain or a crack on the floor, a painted
arrow, a path across the ground. Make it with Unity's own **URP Decal Projector**. TubeKit turns each one into a piece
of mesh that lies on the surfaces it covers, and the game draws it lit, as the surface under it.

![The Scene view on Yard: the yellow arrow on the floor and the caution sign on the concrete wall, each drawn by a Decal Projector](img/level-decals-scene.jpg)

## Add a decal

1. Make a picture for it: a PNG with a transparent background. In its import settings, check **Alpha Is
   Transparency** and set **Wrap Mode** to **Clamp**.
2. In the Project window, right-click and choose **Create > Material**. Set its **Shader** to **Shader Graphs/Decal**,
   and drag your picture onto **Base Map**. A decal has no normal map: the game draws its picture and color only.

   ![The Inspector of the arrow's Decal Projector: its Material marked 1, Width, Height, and Projection Depth marked 2, and Opacity marked 3](img/level-decals-projector.png)

3. Choose **GameObject > Rendering > URP Decal Projector**. Drag the material onto its **Material** (1 in the
   picture).
4. Move and turn the projector so its blue arrow points at the surface, through the picture. Its box shows what it
   covers: set **Width** and **Height** for the picture's size and **Projection Depth** (2 in the picture) a little
   deeper than the surface's bumps. The box must reach into the surface: a box that only touches it covers nothing.
5. Lower **Opacity** (3 in the picture) for a faded decal.

In Unity's Scene view a projector draws only when your URP renderer has the **Decal** renderer feature. The level's
problems say so with a note and a button **Select the URP Renderer**: press it, then **Add Renderer Feature** and
**Decal** in the Inspector. The game draws your decals either way.

## What the game draws

![Inside Yard in the game: the yellow arrow on the floor ahead, pointing at the walls, and the caution sign on the concrete wall](img/level-decals-in-game.jpg)

| On the Decal Projector | In the game |
| --- | --- |
| The box: **Width**, **Height**, **Projection Depth**, and **Pivot** | The level's surfaces inside the box that face the projector within 80 degrees are covered |
| **Tiling** and **Offset** | Repeat and shift the picture, as in Unity |
| **Opacity** | How much of the decal shows |
| The material's **Base Map** | The picture, lit by the level's lights as the surface under it. Where it is clear, the surface shows exactly as it is |
| The material's **Normal Map** | Left out, with a note: a decal is drawn without bumps |
| How shiny it is | Matte at every angle, as paint or a sticker. A decal Shader Graph of your own with a **Smoothness** float makes a wet or glossy mark, and a **Metallic** float a metal one |
| The material's **Priority** | The draw order where decals overlap: a higher one draws over a lower one, from 0 to 30 |
| **Angle Fade**, **Rendering Layers** | Left out, with a note |

The decal is lifted a hair off the surface, 2 mm near the Player Start and up to 10 mm far away, so it never flickers.
Close up it lies flat on the surface.

![The arrow on the floor from close by: crisp, flat on the floor, with no flicker](img/level-decals-close.jpg)

## Good to know

- **A decal does not move.** A projector on an animated part, or a box that reaches one, leaves that part out, with a
  warning.
- **Each decal is a mesh.** A box over a detailed mesh makes a big decal. Above 20,000 triangles the export stops with
  an error. Keep boxes small, and at most 512 projectors in a level.
- **Only meshes of the level.** A decal lies on the level's own opaque and cut-out meshes, not on glass, not on other
  decals, and not on the player or items.
- **Paths and roads** are long thin boxes. Several boxes in a row follow a winding path.
- **A decal of your own mesh.** A quad on TubeKit/Item Preview with **Blend** set to **Lit Transparent** and a **Decal
  Order** of 0 or more is drawn the same way. Keep it 2 mm off its surface: the check warns when nothing lies within
  5 cm of it. Its **Roughness** and **Metal** set how shiny it is.

## Next

- [Particle systems](level-particles.md): fire, smoke, and sparks.
- [The level's checks and their fixes](level-checks.md#decals): every message about decals.
- [Item materials](item-materials.md): the Lit Transparent blend.
