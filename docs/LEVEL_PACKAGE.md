# The level file, format 1

A level file, `levels.json`, describes sandbox levels as data. It lives in an [item package](ITEM_PACKAGE.md), beside
`items.json`, and its levels are drawn with that package's meshes and materials. TubeKit for Unity writes it from level
scenes (see [UNITY.md](UNITY.md#levels)). A mod adds its levels with one line:

```csharp
// compile: page
var items = mod.Items.LoadPackage("items");
var levels = mod.Levels.AddPackage(items);
```

Each level is then a level of [ModLevels](reference/levels.md): listed in the Hub's sandbox panel, built in the Indoor
Range's scene while the view is black, and taken down when the player leaves, by the same rules as a level built in
code. TubeKit builds it from the file: no code of the mod's own runs.

This page is for tool authors and mod authors who write or check a level file. Three readers follow it rule by rule
with the same messages: TubeKit's own (`src\Levels\Backend\LevelReader.cs`, which the game and TubeKit for Unity run),
and the Python reference validator (`python\tubekit_py\levelpkg.py`, which the converter's package check runs). The
vectors in `tests\levels\vectors` hold all three to it.

## The folder

```text
items\
  items.json          the materials and meshes the levels draw with, and the mod's items (the list may be empty)
  meshes.bin          mesh data, as items.json says
  tex\<name>.f45t     textures
  levels.json         the levels
  levels\<id>.png     the levels' pictures in the Hub's panel (optional)
```

Paths in `levels.json` are relative to the folder, with forward slashes, and never leave it. Units are those of the
item package: meters and degrees, vectors `[x, y, z]`, rotations `[x, y, z, w]` in Unity's space, colors `[r, g, b]`
from 0 to 1. A color is as Unity's color fields and color picker write it (sRGB, gamma space): the sky, the ambient
light, the fog, and the lights take it as Unity's Camera, RenderSettings, and Light do, and convert it to the game's
linear lighting themselves.

## A complete example

A made-up yard: a floor, a wall of steel, a sun, and a lamp, on materials `Ground` and `Steel` of `items.json`.

```json
{
  "format": "tubekit.levels",
  "version": 1,
  "minReader": 1,
  "producer": "TubeKit for Unity 1.0.0",
  "levels": [
    {
      "id": "Yard",
      "name": "Yard",
      "description": "A yard with a steel wall.",
      "picture": "levels/Yard.png",
      "spawn": { "pos": [0, 0, 0], "rot": [0, 0, 0, 1] },
      "vendo": { "pos": [-2.5, 0, 2.5], "rot": [0, 0.9238795, 0, -0.3826834] },
      "drawDistance": 1000,
      "sky": { "color": [0.45, 0.62, 0.85] },
      "ambient": { "color": [0.5, 0.5, 0.55], "intensity": 1 },
      "fog": { "color": [0.75, 0.8, 0.85], "density": 0.005 },
      "surface": "Concrete_Solid",
      "nodes": [
        { "name": "Floor", "pos": [0, -0.5, 0], "scale": [30, 1, 30], "primitive": "cube", "materials": ["Ground"],
          "colliders": [ { "shape": "box", "size": [1, 1, 1] } ] },
        { "name": "Steel Wall", "pos": [3, 2, 12], "scale": [5, 4, 0.5], "primitive": "cube", "materials": ["Steel"],
          "colliders": [ { "shape": "box", "size": [1, 1, 1] } ], "surface": "MildSteel_10mm" },
        { "name": "Sun", "rot": [0.3696438, -0.2391176, 0.0990458, 0.8923991],
          "light": { "type": "directional", "color": [1, 0.96, 0.9], "intensity": 1.1 } },
        { "name": "Lamp", "parent": 1, "pos": [0, 0.6, -2], "light": { "type": "point", "intensity": 2, "range": 10 } }
      ]
    }
  ]
}
```

## Versions

- `version` is the format version the writer used. TubeKit 1.0.0 reads format 1.
- `minReader` (default 1) is the oldest reader that may read the file. A reader refuses a file whose `minReader` is
  above its own version: "This level file needs a newer TubeKit (level file format N)." Any other file is read, and
  fields a reader does not know are ignored.
- A TubeKit older than 1.0.0 does not know the file and lists no level from it. Set the mod's oldest TubeKit to 1.0.0.

## Every field

Every field not marked required has the default shown. `null` is the same as a missing field.

### The top level

| Field | Rule |
| --- | --- |
| `format` | Required. Exactly `"tubekit.levels"`. |
| `version` | Required. A whole number, 1 or more. |
| `minReader` | A whole number, 1 or more. Default 1. |
| `producer` | Text, for the log. |
| `levels` | Required. A list. |

`items.json` beside it must be read without an error, or no level is: "the levels need items.json beside them, read
without an error."

### A level

| Field | Rule |
| --- | --- |
| `id` | Required. Letters, digits, and underscores, unique among the levels. Keep it between releases. |
| `contentId` | A full content ID (`extref://...`) to keep from an earlier release. Default `extref://<the mod's ContentModule>/Scene/<id>`. |
| `sceneGuid` | 32 hex digits, not the Indoor Range's own. Default the MD5 of the content ID. Vault scenes saved in the level name it: keep it between releases. |
| `name` | Required. Text that is not empty: the name in the Hub's panel. |
| `description` | Text: the level's own page in the panel. Default empty. |
| `gridDescription` | Text under the name in the panel's grid. Default `"Sandbox Scene"`, as the game's levels. |
| `picture` | A path to a `.png` or `.jpg` file, or null for none. A missing file is a warning, and the level is listed without a picture. |
| `spawn` | Required. `pos` (required, 3 numbers) and `rot` (a rotation, default none): where the player stands and faces, and where the game's reset puts them. TubeKit puts the player on the ground below `pos`. |
| `vendo` | `pos` (required) and `rot`: where the VendO stands, its screen facing the rotation's z axis. Null leaves it where the Indoor Range has it. |
| `drawDistance` | Meters, 0 or more: the head camera's far clip. 0 leaves the Indoor Range's. Default 0. |
| `returnToHub` | True or false: Return To Hub in the pause menu. Default true. |
| `sound` | `tail`, `reverb`, and `ambience`: the game's sound class names, as `LevelSound` takes them. Each null leaves the Indoor Range's. |
| `sky` | `color` (required, 3 or 4 numbers from 0 to 1): the sky, one color. Null leaves the Indoor Range's. |
| `ambient` | `color` (required) and `intensity` (0 to 8, default 1): the light from every side, on the level and on everything in it. The light is the color times the intensity, then converted to linear, as Unity's Flat ambient light takes a color, so 2 is brighter than twice as bright. Null leaves the Indoor Range's. |
| `fog` | `color` (required) and `density` (required, 0 to 1, 0 is no fog): the game's exponential fog. Null leaves the Indoor Range's. |
| `surface` | A game surface's ID, such as `"Concrete_Solid"`: the surface of every node's colliders without a surface of their own. Null: the game's default. |
| `nodes` | Required. A list with at least one node. |

A mistake in a level leaves out that level only, with the reason: "Level Yard of package items was left out: nodes[1].
materials[0]: items.json has no material Glass."

### A node

A level is a tree of nodes, in the order of the list: a node's parent comes before it.

| Field | Rule |
| --- | --- |
| `name` | Text. Default "Node". Names need not be unique. |
| `parent` | The index of an earlier node, or null for the level's root. |
| `pos`, `rot`, `scale` | The local transform, as an item's node. `scale` has no 0. |
| `mesh` | A mesh's `id` in `items.json`, or null. |
| `primitive` | Instead of `mesh`: `sphere`, `cube`, `cylinder`, `quad`, or `capsule`, Unity's own shape. Not both. |
| `materials` | With a mesh, one material `id` of `items.json` per submesh. With a primitive, exactly one. Without either, none. |
| `castShadows` | True or false. Default false. |
| `colliders` | A list, in the node's space. Default empty. |
| `surface` | A game surface's ID for the node's colliders, or null for the level's `surface`. |
| `light` | A light on the node, or null. |

### A collider

| Field | Rule |
| --- | --- |
| `shape` | Required. `box`, `sphere`, `capsule`, `convexMesh`, or `mesh`. `mesh` is a mesh collider that is not convex: a level's walls and ground may have it, an item may not. |
| `center` | 3 numbers. Default `[0, 0, 0]`. |
| `size` | A box's. Required, 3 numbers above 0. |
| `radius` | A sphere's or capsule's. Required, above 0. |
| `height` | A capsule's. Required, 0 or more. |
| `axis` | A capsule's: 0, 1, or 2. Default 1. |
| `mesh` | A `convexMesh`'s or `mesh`'s. Required, a mesh's `id` in `items.json`. |

### A light

| Field | Rule |
| --- | --- |
| `type` | Required. `point`, `spot`, or `directional`. A level has at most one directional light: it is the sun. |
| `color` | 3 or 4 numbers, 0 or more. Default white. |
| `intensity` | A number, 0 or more. Default 1. |
| `range` | Meters, above 0. Default 10. Not for a directional light. |
| `spotAngle` | A spot's full angle, above 0, at most 179. Default 30. |
| `innerAngle` | A spot's inner angle, from 0 to `spotAngle`, or null for 0.6 of `spotAngle`. |

A light casts no shadow in the game: the game's shaders have no shadow pass for a level's lights.

The game draws at most 32 point and spot lights at once (URP Forward+, with its lit shaders compiled for 32), and its
own lights are among them: muzzle flashes, lights on items the player carries, and the VendO's. Past 32, the farthest
go dark. Keep a level to 24 point and spot lights or fewer, so 8 stay free for the game's. TubeKit for Unity warns
above 24. The reader does not limit them.

## What TubeKit does with a level

- **Listing.** As a level of `ModLevels.Add`: in the Hub's sandbox panel with its name, grid text, and picture.
- **Building.** In the Indoor Range's scene, its own walls and lights switched off, the view black: every node a
  GameObject under the level's root, on the layer the player walks on (Environment, 3). Its meshes and materials are
  made from `items.json` on the game's standard shader, as an item's are. Each collider hits as its surface: bullet
  impacts, holes, and their sounds follow it. A surface the game does not have is one warning, and the game's default.
- **Light.** The sun is the scene's sun. The ambient light is also put into the scene's light probes, so items, hands,
  and the VendO are lit as the level. The sky is the head camera's background color. The fog is the game's own fog
  volume, above every fog of the Indoor Range.
- **The player and the VendO.** The player stands on the ground below `spawn.pos`. With no ground there, the build
  fails with that reason and the player goes back to the Hub. The VendO moves to `vendo`.
- **Bullets.** Bullets vanish outside a box the Indoor Range sets. TubeKit widens it to hold the level's colliders, 50 m
  around them, and puts it back when the player leaves.
- **Leaving.** The head camera's background and the bullets' box go back. Every mesh, texture, and material the level
  made is destroyed ten frames after the next scene has loaded, as `LevelTeardown` says for every level.

## What a level cannot have in format 1

- Baked lighting: lightmaps, light probes, and reflection probes of its own. The level is lit in real time.
- Shadows of its lights, and reflections: shiny metal looks darker than in Unity.
- Enemies and navigation, scripted events, moving parts, triggers, sounds of its own, water, decals, and terrain.
- A base scene other than the Indoor Range, and a sky other than one color.
