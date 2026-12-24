<!-- kind: tutorial -->
# Terrain in a level

Hills, valleys, holes, and trees made with Unity's Terrain tools, walked on and shot at in the game.

![Unity's Scene view of a terrain with hills, a rock patch, and a stand of pines](img/level-terrain-scene.jpg)

![The same terrain in the game from the same place: the hills, the pines, and the ground drawn in one grass texture](img/level-terrain-in-game.jpg)

## What you will make

A terrain with hills and a few trees in Yard, that the player walks on and enemies walk on, with grass that hits as
sand and a rock patch that hits as concrete. On the way you learn what of Unity's terrain the game draws, and what it
does not.

## What works, and what does not

The game draws a level with its own shaders, and its shader has no way to blend painted layers. So the game draws
the shape of your terrain exactly, and its look in one material.

| On your terrain | In the game |
| --- | --- |
| Its shape: sculpted heights, raised, lowered, smoothed | The same shape, as meshes in squares of 64 x 64 height samples |
| Holes painted with **Paint Holes** | Real holes: the player and bullets fall through |
| The Terrain Collider | Solid ground. Without one, the player and bullets pass through, as in Unity |
| Painted terrain layers | Where each layer is painted most, bullets hit as that layer's surface. The layers are not drawn, but **Tint From Layers** tints the ground with their colors |
| The terrain's look | One material for the whole terrain: the first layer's textures, or a **Ground Material** of your own |
| Trees painted with **Paint Trees** | Each tree as its prefab's meshes and colliders, up to 2,000 |
| Neighbor terrains | Joined along their edges, with no crack between them |
| Baked lighting | The terrain's lightmap from the Lighting window, with its shadows. Trees are lit by light probes, as in Unity: Unity bakes one for each tree, and they count toward a level's 4,604 light probes. See [Light, sky, and fog](level-light-sky-fog.md#bake-the-lighting) |
| Grass and details | Left out. The game has no grass shader |
| Tree wind, tree billboards, and SpeedTree shaders | Left out. Trees stand still, drawn at their first level of detail |

What to do in place of painted layers:

- Pick one ground texture that reads well up close, such as grass or dirt, as the first terrain layer or the **Ground
  Material**. Every square meter of the ground is drawn with it, sharp under the player's feet.
- A path, a road, or a patch of rock: a mesh of its own laid on the ground, such as a flat strip with a road texture,
  a few centimeters above it.
- Paint the other layers anyway where they matter for shooting: a rock patch then hits as rock.
- Turn on **Tint From Layers**: the ground texture takes the painted layers' colors, greener here and browner there.
  See [Tint the ground with its layers](#tint-the-ground-with-its-layers).

A terrain needs no TubeKit component. **TubeKit Terrain** is for the few settings Unity's terrain has no field for.

## What you need

- [Your first level](level-first.md), done: the scene **Level** open.
- [Floors, walls, and what bullets hit](level-floors-colliders.md), read: how colliders and surfaces work in a level.

## Steps

### The terrain

1. Choose **GameObject > 3D Object > Terrain** in Unity's menu.

   A **Terrain** is in the Hierarchy, 1000 m wide, with a Terrain Collider. It is too big for a first try.

2. In the Inspector, press the gear of the Terrain (**Terrain Settings**), and under **Mesh Resolution** set
   **Terrain Width** and **Terrain Length** to `128`. Under **Texture Resolutions**, set **Heightmap Resolution** to
   `129`.

   The terrain is 128 m on a side, a height sample every meter.

3. Set its Transform **Position** to X `-64`, Y `0`, Z `-64`, so its middle is under the Player Start. Delete the
   starter's **Floor**, as the terrain is the ground now.

4. Choose **Raise or Lower Terrain** in the Terrain's tools and paint a few hills away from the Player Start.

5. Choose **Paint Texture**, press **Edit Terrain Layers**, and create a layer with a grass texture. Add a second
   layer with a rock texture and paint it on a hill.

   The first layer covers the terrain. In the game the whole terrain is drawn with it.

6. Look at the problems at the bottom of **Level**'s TubeKit Level.

   A note says `Terrain: only the ground material is drawn. Painted layers set the surfaces, and with Tint From Layers
   their colors.` Nothing else about the terrain: it exports as it is.

### Its surfaces

7. Select the **Terrain**, press **Add Component**, and choose **TubeKit > TubeKit Terrain**.

   ![The TubeKit Terrain inspector with Mesh Detail marked 1, Ground Material marked 2, Tint From Layers marked 3, a surface row for each of the four terrain layers marked 4, and Trees marked 5](img/level-terrain-inspector.png)

8. Under **Surfaces** (4 in the picture), each terrain layer has a row with its name. Press the search button on the
   grass layer's row and pick `Sand_Solid`, then pick `Concrete_Solid` on the rock layer's row.

   Bullets now hit the grass as sand and the rock patch as concrete, each with its own sound. A row left empty, as the
   picture's Dry Soil and Moss, hits as the level's **Default Surface**. A layer you add later gets an empty row.

### Trees

9. Choose **Paint Trees**, press **Edit Trees > Add Tree**, and pick a tree prefab whose materials are URP Lit. Paint
   a few trees.

   A tree needs a Mesh Renderer on its root or a LOD Group, as Unity's terrain needs. The game draws its first level
   of detail, and its root's colliders make it solid. Give a tree's leaves **Alpha Clipping** on URP Lit.

   ![A stand of pines on the terrain in the game, from the yard at standing eye height](img/level-terrain-trees.jpg)

10. Press **Take Picture**, then Ctrl+S.

11. In the TubeKit window, press **Test in Game**, with the game closed.

    The test's picture `levels_Yard_view` shows the hills and the trees as the game draws them.

## Check it worked

Build and install, pick **Yard** in the game, and walk over the hills. Shoot the grass and the rock: each sounds as its
surface. Spawn an enemy from the VendO: it walks over the terrain to you.

## Tint the ground with its layers

**Tint From Layers** on TubeKit Terrain (3 in the inspector's picture) gives the ground the colors of the painted
layers. Each layer tints the ground texture by how its own color differs from the first layer's. Where the first layer
is painted alone, the ground is as without the tint. The tint softens over about a meter.

The tint can only darken. In each of red, green, and blue, a layer darker than the first layer darkens the ground
there, and a layer lighter than the first adds nothing in that color. So make the first layer the lightest, such as a
light grass, and paint darker layers over it: dry soil turns the grass brown, moss turns it deep green, and dark rock
turns it gray-brown. A painted layer lighter than the first gets a warning, with a button that makes it the first
layer. Its paint stays where it is. Without a **Ground Material**, the first layer is also the ground's texture.

![A hill in the game with Tint From Layers off: the whole hill in one soft grass texture](img/level-terrain-tint-off.jpg)

![The same hill with Tint From Layers on: the grass darker and gray-brown on the rock, brown along a path of dry soil, and deep green on a patch of moss](img/level-terrain-tint-on.jpg)

It is a color only: the texture stays the ground texture, so a rock layer reads as tinted grass, not as rock. It
costs 4 bytes for each vertex of the terrain.

## How big a terrain can be

A level's terrains have at most 1,500,000 triangles together, and a level has at most 16 terrains. A terrain is two
triangles for every square of its height samples:

| Heightmap Resolution | Mesh Detail Full | Half | Quarter |
| --- | --- | --- | --- |
| 129 | 32,768 | 8,192 | 2,048 |
| 257 | 131,072 | 32,768 | 8,192 |
| 513 | 524,288 | 131,072 | 32,768 |
| 1025 | 2,097,152, too many | 524,288 | 131,072 |

**Mesh Detail** on TubeKit Terrain chooses how many height samples the game uses: every one, every second, or every
fourth. Half follows gentle hills as well as Full, at a quarter of the triangles. Holes follow the coarser squares too.
Above the budget the problems show an error with a button that sets Half for you.

![The problems of a level with a terrain over the budget, with the button Set Mesh Detail to Half marked 1](img/level-terrain-budget.png)

A level has at most 2,000 trees, warned above 500, and 1,500,000 triangles of trees. Every tree of one kind shares
one mesh and one material in the game, so many trees of few kinds cost little memory.

## If it did not work

| You see | Do this |
| --- | --- |
| `... has no Terrain Collider, so the player and bullets pass through it. ...` | Press **Add a Terrain Collider**. |
| `... has ... triangles at Mesh Detail Full. ...` | Press **Set Mesh Detail to Half**, or make the terrain smaller. |
| `... and ... do not meet along their shared edge: ...` | Two terrains side by side have different heights along their edge. The game joins them halfway. Smooth the edge with **Smooth Height**. |
| `The material ... of the tree ... uses the shader ..., which the game does not have. ...` | Change the tree's material to **Universal Render Pipeline > Lit** with **Alpha Clipping** on. |
| The terrain draws gray in the game | It has no terrain layer. Paint a layer, or set a **Ground Material**. |
| `... has Tint From Layers on, but no layer but the first is painted, ...` | Paint a second layer, or turn off **Tint From Layers**. |
| `The terrain layer ... of ... is lighter than the first layer, ...` | Press **Make ... the first layer**, or give that layer a darker color. The tint can only darken. |

![The problems of a level whose terrain has no Terrain Collider, with the button Add a Terrain Collider marked 1](img/level-terrain-collider.png)

## Next

- [Make a dynamic shooting course](level-course.md): a timed course with a score.
- [The level's checks and their fixes](level-checks.md): every message about a terrain.
- [Where enemies can walk](level-enemy-navigation.md): enemies walk on the terrain as on any floor.
- [Terrain](../UNITY.md#terrain) in TubeKit for Unity's manual.
