# The level file, format 2

A level file, `levels.json`, describes sandbox levels as data. It lives in an [item package](ITEM_PACKAGE.md), beside
`items.json`, and its levels are drawn with that package's meshes and materials. TubeKit for Unity writes it from level
scenes (see [UNITY.md](UNITY.md#levels)). A mod adds its levels with one line:

```csharp
// compile: page
var items = mod.Items.LoadPackage("items");
var levels = mod.Levels.AddPackage(items);
```

Each level is then a level of [ModLevels](reference/levels.md): listed in the Hub's sandbox panel, built in an empty
base (the game's player, VendO, and systems) while the view is black, and taken down when the player leaves, by the same rules as a level built in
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
  light\              a level's lightmaps, sky, and light probes (optional, see Lighting below)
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
  "version": 2,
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

- `version` is the format version the writer used. TubeKit 1.0.0 to 1.1.1 read format 1. TubeKit 1.2.0 reads format 2,
  and reads every format 1 file as before.
- `minReader` (default 1) is the oldest reader that may read the file. A reader refuses a file whose `minReader` is
  above its own version: "This level file needs a newer TubeKit (level file format N)." Any other file is read, and
  fields a reader does not know are ignored.
- A writer sets `minReader` to the oldest format that shows every level of the file as meant. A field an older reader
  may ignore, with the level still right without it, leaves it at 1. A field without which the level is wrong (its
  light, its floor, or what the player must see) raises it to the format that brought the field.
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
| `vendo` | `pos` (required) and `rot`: where the VendO stands, its screen facing the rotation's z axis. Null leaves it where the game puts it. |
| `drawDistance` | Meters, 0 or more: the head camera's far clip. 0 keeps the game's. Default 0. |
| `returnToHub` | True or false: Return To Hub in the pause menu. Default true. |
| `lighting` | Baked lighting and the sky, made with Unity's Lighting window: see [Lighting](#lighting). Null: none of it. Every level gets the environment probe all the same. |
| `navigation` | True or false: build where enemies walk, from the level's colliders, when it loads. Default true, so a level of format 1 has it. It needs no newer reader: an older TubeKit builds no navigation. |
| `spawns` | A list of at most 256 [spawns](#a-spawn): items and enemies the game places in the level. Default empty. It needs no newer reader: an older TubeKit builds the level without them. |
| `sound` | `tail`, `reverb`, and `ambience`: the game's sound class names, as `LevelSound` takes them. Each null is TubeKit's default: tail `OutsideOpen`, reverb `None`, ambience `None`. |
| `sky` | `color` (required, 3 or 4 numbers from 0 to 1): the sky, one color. Null is TubeKit's default, `[0.45, 0.62, 0.85]`. |
| `ambient` | `color` (required) and `intensity` (0 to 8, default 1): the light from every side, on the level and on everything in it. The light is the color times the intensity, then converted to linear, as Unity's Flat ambient light takes a color, so 2 is brighter than twice as bright. Null is TubeKit's default, `[0.5, 0.5, 0.5]` at intensity 1. |
| `fog` | `color` (required) and `density` (required, 0 to 1, 0 is no fog): the game's exponential fog. Null sets no fog of the level's own. |
| `surface` | A game surface's ID, such as `"Concrete_Solid"`: the surface of every node's colliders without a surface of their own. Null: the game's default. |
| `motions`, `triggers`, `listeners`, `sounds` | Moving parts, signals, and sounds of its own. See [Moving parts, signals, and sounds](#moving-parts-signals-and-sounds). Default none. |
| `course` | A dynamic shooting course: see [A course](#a-course). The level is then a course, not a sandbox level. Null: a sandbox level. |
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
| `lightmap` | The node's place in the level's lightmaps: `index` (required, of `lighting.lightmaps.maps`) and `scaleOffset` (required, 4 numbers, Unity's `lightmapScaleOffset`). The node needs a mesh with second UVs (uv1, flag 8 of its mesh): "a lightmapped node needs a mesh with its second UVs (uv1)." Null: not lightmapped. |
| `hidden` | True or false: the node starts switched off, with what is under it, until a signal or its clip shows it. Default false. A level with a hidden node needs a reader of format 2. |
| `particles` | A particle system on the node, or null. Format 2. See [A particle system](#a-particle-system). |

A decal has no field of its own: it is a node with a mesh and a material of `items.json` that is lit transparent with a
decal draw order (item package format 9's `lit` and `decal`), lifted 2 to 10 mm off the surface it lies on. TubeKit for
Unity makes one from each URP Decal Projector.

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

A light casts no shadow in the game: the game's shaders have no shadow pass and no shadow receiving at all, for a
level's lights and for the game's own. Shadows come from a bake: see [Lighting](#lighting). A Baked light is not
written as a light: its light is in the lightmaps.

### A spawn

What the game places in the level: an item or enemies. Each spawn has these fields, and its kind's.

| Field | Rule |
| --- | --- |
| `kind` | Required. `item` or `enemy`. A kind this TubeKit does not know is a warning, and only that spawn is left out, so a newer writer's level loads. |
| `pos` | Required. 3 numbers, level space. |
| `rot` | A rotation. Default none. An enemy takes only its turn about the vertical. |
| `starts` | `load` (default): placed when the level loads. `signal`: placed when a listener with `do` `spawn` on its node hears its signal, once. Without the motion feature, such a spawn never starts, with one warning in the log. |
| `node` | The index of the node of the spawn's object, which a signal names. Required with `signal`. |

The kind `item`:

| Field | Rule |
| --- | --- |
| `id` | Required. A game item's full content ID, such as `"extref://footlong.base/Item/Target_PopSteelPlate20cm"`, or the `id` of an item in `items.json` beside the level. An item that `items.json` does not have is a warning, and the spawn is left out. |

The kind `enemy`:

| Field | Rule |
| --- | --- |
| `id` | Required. A Sosig profile's full content ID, such as `"extref://footlong.base/SosigProfile/SProfile_Greydog_Basic_Melee"`. |
| `team` | `auto` (default: Infected for the Greydog family, Friendly for the Hub's, Hostile for the rest), `hostile`, `friendly`, or `infected`. |
| `behavior` | `guard` (default), `wander`, or `patrol`. |
| `count` | 1 to 8. Default 1. |
| `radius` | A Wander's circle, 1 to 50 m. Default 5. |
| `loop` | A Patrol's: `loop` (default) or `pingpong`. |
| `points` | A Patrol's route: 2 to 32 points, each 3 numbers in level space, in order. Required with `patrol`. |
| `respawn` | 0 (default, never), or 5 to 3600: seconds after one dies until another comes, while the player is 15 m or more away. |
| `neutral` | True or false. Default false: SoSec enemies leave the player alone until shot at. |
| `noLoot` | True or false. Default false: only the held weapon, no inventory. |

A level has at most 64 enemies, counted with `count`.

The game draws at most 32 point and spot lights at once (URP Forward+, with its lit shaders compiled for 32), and its
own lights are among them: muzzle flashes, lights on items the player carries, and the VendO's. Past 32, the farthest
go dark. Keep a level to 24 point and spot lights or fewer, so 8 stay free for the game's. TubeKit for Unity warns
above 24. The reader does not limit them.

### Lighting

`lighting` is an object of up to five parts. Each is written by TubeKit for Unity from the scene's own lighting: a
tool that writes one by hand follows the same rules.

| Field | Rule |
| --- | --- |
| `reflections` | A list of at most 64 reflection probes: `pos` (required), `rot`, `size` (required, 3 numbers above 0), `center`, `boxProjection` (default false), `blendDistance` (0 or more, default 1), `importance` (0 to 1000, default 1), `intensity` (0 or more, default 1), `resolution` (16, 32, 64, 128, 256, 512, or 1024, default 128), `near` (above 0, default 0.3), `far` (above `near`, default 1000), and `background` (a color the probe clears to, or null for the level's sky). No picture is carried: the game renders each probe once, from its place, while the level loads. |
| `sky` | `cubemap` (required, a `.f45c` file of the package), `exposure` (0 to 8, default 1), `rotation` (0 to 360, default 0), and `tint` (a color, default `[0.5, 0.5, 0.5]`, neutral as Unity's): the sky, drawn by the game's own cubemap sky shader. The level's `sky.color` stays beside it, for a TubeKit without it and for a file that is missing. |
| `ambient` | `probe` (required, 27 numbers): the light from every side as Unity computed it, Unity's `SphericalHarmonicsL2`, 9 coefficients of red, then green, then blue. The level's `ambient.color` stays beside it the same way. |
| `lightmaps` | `mode` (`nonDirectional`, the default, or `directional`) and `maps` (required, at most 32), each `color` (required, a `.f45t` file of full HDR light: BC6H) and, in directional mode, `dir` (required, a `.f45t` file: BC7). |
| `probes` | `file` (required, a `.bin` file of the package) and `count` (required, 1 to 4604): the level's light probes. |

The rules a mistake breaks decide what the reader does with it:

- `reflections`, `sky`, `ambient`, and `probes` are extras: the level is right without them. A mistake in one is a
  warning, and that part is left out, such as "lighting.reflections[2].size: must be 3 numbers above 0. The level
  loads without this reflection probe." or "lighting.sky.cubemap: the file light/sky.f45c is missing. The level shows
  its sky color instead." They leave `minReader` at 1.
- `lightmaps` are not: a level's Baked lights are in them alone, so without them the level is dark. A mistake leaves
  the level out, and a level with lightmaps sets `minReader` to 2.

The light probes file holds, all little-endian: `TKLP`, its version (a 32-bit whole number, 1), the count (32-bit),
then for each probe 30 32-bit floats: its place in the level (3), and its light (27, as `ambient.probe`). Its size is
12 + 120 bytes a probe. A file of another size is a warning: "lighting.probes.file: is 252 bytes, and 3 probes take
372. Moving things take the ambient light instead."

### Moving parts, signals, and sounds

A level's `motions` play moving parts, its `triggers` send signals, its `listeners` act on them, and its `sounds` are
its own sounds. A level with a motion, a trigger, or a listener sets `minReader` 2: without them it would be wrong, a
door that never opens. Sounds alone keep `minReader` 1, as the level is fine without them.

**A motion** is one clip on one node, with a track for each node it moves:

| Field | Rule |
| --- | --- |
| `node` | Required. The node the clip is on. A node has at most one motion. |
| `length` | Required. Seconds, 0.01 to 600. |
| `starts` | `load` (when the level is shown, the default) or `signal` (it waits at its start). |
| `plays` | `once` (the default: to the end, and it stays), `thereAndBack`, `loop`, or `pingPong`. |
| `speed` | 0.05 to 20. Default 1. |
| `tracks` | Required, 1 to 256: `{ node, pos, rot, scale, active, lightOn, lightIntensity, lightColor }`. `node` is the motion's node or a node under it, and a node is in one track of the level at most. Each channel is a list of keys, each a time then its values: `pos` and `scale` `[t, x, y, z]` in the node's local space, `rot` `[t, x, y, z, w]` (length 1 within 0.001), `active` and `lightOn` `[t, 0 or 1]`, `lightIntensity` `[t, v]`, `lightColor` `[t, r, g, b]`. Times rise, from 0 to `length`. A channel left out is the node's own value. The light channels need a light on the node. |
| `sweep` | 6 numbers, the lowest corner then the highest, in the level's space: where the motion's colliders reach over the clip. Bullets fly there too. Without it, TubeKit works it out at load. |

Between keys a position, scale, light intensity, or color is linear and a rotation turns the shortest way. `active` and
`lightOn` hold until the next key. Before the first key a channel has its first key's value. A level has at most 200
motions and 200,000 keys in all.

**A trigger** sends a signal: `{ node, when, in, send, delay, repeat, once, zone }`. `when` is `enter` or `leave` (the
player's head or feet in the zone, the feet tested 0.15 m above the ground and a player in it out only 0.1 m past it), `touch` (a hand's poke point within 1.5 cm of the node's colliders), `shot` (a
bullet hits them), `load`, `signal` (the signal `in` arrives, then `in` is required), `end` or `start` (the node's
motion reaches its end or its start). `send` is required. `delay` is 0 to 3600 seconds. `repeat`, only for `load` and
`signal`, is 0 or 0.1 to 3600 seconds. `once` sends only the first time. Without it, `enter`, `leave`, `touch`, and
`shot` rest 0.5 s between sends. `zone`, required for `enter` and `leave`, is in the node's space: `{ shape: box,
center, size }`, `{ shape: sphere, center, radius }`, or `{ shape: capsule, center, radius, height, axis }`. `touch`
and `shot` need a collider on the node or under it, `end` and `start` a motion on the node. At most 256.

**A listener** does one thing on its node when a signal arrives: `{ node, signal, do }`. `do` is `play`, `reverse`,
`toggle`, `stop` (the node's motion, which it needs), `show`, `hide`, `toggleShown`, `teleport` (the player to the
node, facing its z axis), `playSound`, or `stopSound` (the node's sound, which it needs), or an action word another
level feature carries out: `spawn` starts the spawns that wait for a signal on the node (see [A spawn](#a-spawn)), and
`playParticles` and `stopParticles` play and stop the node's particle system (see [A particle system](#a-particle-system)). A word this TubeKit does not know is a warning, and that listener is left out. At most 512.

A signal's name is 1 to 40 letters, digits, spaces, hyphens, and underscores, with no space at either end. Names are
compared without case. A signal arrives the frame after it is sent.

**A sound** is a sound of the level's own on its node: `{ node, file, playOnLoad, loop, volume, pitch, spatial,
minDistance, maxDistance, rolloff, spread }`. `file` is required, a `.wav` or `.ogg` file inside the package, such as
`snd/Alarm.wav`. `playOnLoad` (default false) plays it when the level is shown and whenever its node is shown. `loop`
default false, `volume` 0 to 1 (default 1), `pitch` 0.1 to 3 (default 1), `spatial` 0 to 1 (default 1, Unity's
Spatial Blend), `minDistance` above 0 (default 1), `maxDistance` above `minDistance` (default 500), `rolloff`
`logarithmic` (default) or `linear`, `spread` 0 to 360 (default 0). A node has at most one sound, a level 64. A missing
file, or one larger than 160 MB, is a warning, and that sound is left out.

### A particle system

A node's `particles` is an object of modules, each an object of fields. Modules and fields have Unity's names, as the
ParticleSystem's properties have them: `main`, `emission`, `shape`, `velocityOverLifetime`,
`limitVelocityOverLifetime`, `inheritVelocity`, `lifetimeByEmitterSpeed`, `forceOverLifetime`, `colorOverLifetime`,
`colorBySpeed`, `sizeOverLifetime`, `sizeBySpeed`, `rotationOverLifetime`, `rotationBySpeed`, `noise`, `collision`,
`subEmitters`, `textureSheetAnimation`, `trails`, and `renderer`. `main` and `renderer` are required. Another module
is there only when it is on. A field left out keeps the value of a new ParticleSystem. Enum values are the Unity enum's
member names, such as `"Cone"`. Rotations are in radians. The one list of every field, with its rule, is
`python\tubekit_py\levelfeatures\particles_spec.py`.

| Kind | Written as |
| --- | --- |
| A curve (MinMaxCurve) | `{"c": 1.5}` a constant, `{"c2": [min, max]}` two constants, `{"k": keys, "x": multiplier}` a curve, `{"k2": [keys, keys], "x": multiplier}` two curves. A key is `[time, value, inTangent, outTangent, inWeight, outWeight, weightedMode]`, at most 64 keys. A step's infinite tangent is written as 1,000,000. |
| A gradient (MinMaxGradient) | `{"color": [r, g, b, a]}`, `{"color2": [color, color]}`, `{"gradient": G}`, `{"gradient2": [G, G]}`, or `{"random": G}`. G is `{"mode": "Blend", "colors": [[time, r, g, b], ...], "alphas": [[time, a], ...]}`, 1 to 8 keys each. |
| `emission.bursts` | At most 32 of `{"time", "count" (a curve), "cycles" (0 is forever, default 1), "interval" (default 0.01), "probability" (default 1)}`. |
| `subEmitters` | A list, not an object: `{"node", "type" (Birth, Collision, or Death), "inherit" (Color, Size, Rotation, Lifetime, Duration), "probability"}`. The node is another node of the level with a particle system. |
| `renderer.material`, `renderer.trailMaterial` | A material of `items.json` with a `particle` object. The trail material is required with `trails`. |
| `shape.mesh`, `renderer.mesh` | A mesh of `items.json`, required with the shape or render mode `Mesh`. |
| `renderer.activeVertexStreams` | A list of vertex stream names, such as `["Position", "Color", "UV", "UV2", "AnimBlend"]`. |

The modules `lights`, `trigger`, `externalForces`, and `customData` cannot be carried: a system with one is left out
with a warning. A mistake inside a system leaves that system out, with a warning that ends "The particle system is left
out.", and the level is read. These limits leave the whole level out: more than 64 systems, more than 10,000 particles
in all (the systems' `maxParticles` added up, 1,000 each at most), more than 16 systems with trails or with collision,
and more than 32 sub emitters. A level with particle systems keeps `minReader` 1: an older TubeKit shows it without
them.

The game sets every field the file has, then what a level's system always is: collision of the type World in 3D with
the level's colliders only and no messages, the texture sheet's mode Grid, no shadows, no light probes, and no trails'
lighting data. A system with Play On Awake plays when the view fades in.

```json
{ "name": "Fountain", "pos": [-3, 0, 5], "rot": [-0.7071068, 0, 0, 0.7071068],
  "particles": {
    "main": { "startLifetime": { "c": 2 }, "startSpeed": { "c": 5 }, "startSize": { "c": 0.15 }, "gravityModifier": { "c": 1 },
              "startColor": { "color": [0.3, 0.6, 1, 1] }, "simulationSpace": "World", "maxParticles": 400 },
    "emission": { "rateOverTime": { "c": 80 } },
    "shape": { "shapeType": "Cone", "angle": 12, "radius": 0.05 },
    "renderer": { "renderMode": "Billboard", "material": "particle:Water" } } }
```

### A course

A level with `course` is a dynamic shooting course. It is not in the Hub's sandbox panel: the course picker of the
game's Dynamic Shooting scene lists it, in a pack of its mod's own. Its `name`, `description`, and `picture` are the
course's. Every position is in the level's own space, which the game puts on a stage above the hall: x and z from -80
to 80, y from -4 to 36. A level with `course` sets `minReader` to 2.

| Field | Rule |
| --- | --- |
| `pack` | Text of 1 to 64 characters: the pack the course is listed in. Default the mod's name. Courses of one mod with one pack name share a pack. |
| `packPicture` | A path to a `.png` or `.jpg` file: the pack's cover in the picker (600 x 900 looks as the game's). Default the game's own cover. A missing file is a warning. |
| `medals` | Required. 3 whole numbers, 1 to 10000000, rising: the scores of bronze, silver, and gold. A score is the game's, the hit factor times 1000. |
| `kit` | The kit of the Predefined mode: `none`, `glock` (default), `modern1911`, `modern1911Climbing`, `modern1911Light`, `mosinNagant`, or `python`. `none` gives eye protection, gloves, and the outfit only. |
| `start` | Required. `pos` (required, 3 numbers on the stage) and `yaw` (degrees, -360 to 360, default 0): where the player stands at the start, and the way they face. The start panel stands in front of it. |
| `stops` | Required. 1 or 2 stop buttons, each `pos` and `yaw` as `start`, `pos` at the top of the button. A press or a shot ends the run. |
| `areas` | Required. 1 to 16 boxes the player shoots from: `pos` (the box's center), `yaw`, and `size` (3 numbers above 0). A shot fired while the head is outside every area costs 10 points, the game's rule. |

The course's targets are spawns of the kind `courseTarget`. Their `pos` and `rot` place them, the front (+z) facing
the shooter. A `courseTarget` in a level without `course` is a warning, and it is left out. An `enemy` spawn in a
course is a warning, and it is left out: the game's scoring has no rule for enemies. An `item` spawn in a course is
placed again at each start of a run, as the game's courses place their guns on tables.

| Field | Rule |
| --- | --- |
| `type` | Required. `paper`, `noShoot`, `animated`, `steel`, `spinner`, `plateRack`, `plinth`, or `climb`. |
| `variant` | The type's shape, its first the default. `paper`: `full`, `diagonalLeft`, `diagonalRight`, `halfLeft`, `halfRight`, `halfUp`, `tuxedo`. `noShoot`, `animated`: `full`. `steel`: `popper`, `popperMini`, `plate20`, `plate30`, `pepper`, `pepperMini`. `spinner`: `texasStar4`, `texasStar3`, `texasStar5`, `texasStar6`, `plateRack4`, `plateRack6`, `plateRack8`. `plateRack`: `stand`. `plinth`: `left`, `right`. `climb`: `long` (0.8 m), `short` (0.2 m). |
| `motion` | `animated` only: `slideUp` (default), `slideLeft`, `slideRight`, `swingLeft`, or `swingRight`: up 1 m, 1 m to the shooter's left or right, or a swing to the shooter's left or right that ends 0.6 m to the side and 0.6 m lower. |
| `on` | `animated` only: the signal that starts its motion, a signal's name. Default: it starts with the run. |
| `send` | `steel`: the signal it sends when it falls. `plinth`: the signal it sends while a hand holds it. A signal's name. |
| `sendOff` | `plinth` only: the signal it sends when the hand lets go. |
| `rides` | `paper`, `noShoot`, and `animated`: the index of the node of a moving part it rides. It follows that node, and scores as any paper. |

A field the type does not use is a warning, and it is ignored. A `courseTarget` with `starts` `signal` is a warning:
it is placed when the course is built. The course sends the signals `run started` and `run ended` too, which the
level's listeners may hear.

The board of a course is keyed by its layout hash: the first 12 hex digits of the SHA-256 of a text of the course's
layout, so a course whose layout changed starts a new board. Names, texts, pictures, the pack, the medals, materials,
lights, sounds, and the sky do not change it. `docs\COURSES.md` gives the text line by line, for a writer that wants to
know it.

## What TubeKit does with a level

- **Listing.** As a level of `ModLevels.Add`: in the Hub's sandbox panel with its name, grid text, and picture.
- **Building.** In an empty base, the view black: the game loads the Indoor Range for its player, VendO, and systems,
  and switches everything else of it off, a top-level object TubeKit does not know too (an object another mod put
  there stays). Every node is a
  GameObject under the level's root, on the layer the player walks on (Environment, 3). Its meshes and materials are
  made from `items.json` on the game's standard shader, as an item's are. Each collider hits as its surface: bullet
  impacts, holes, and their sounds follow it. A surface the game does not have is one warning, and the game's default.
- **Light.** The sun is the scene's sun. The ambient light is also put into the scene's light probes, so items, hands,
  and the VendO are lit as the level. The sky is the head camera's background color. The fog is the game's own fog
  volume, above every other. A level without `sky` or `ambient` gets TubeKit's defaults, never what the Indoor Range
  leaves behind.
- **Lighting.** While the view is black, after the nodes and the sun, sky, ambient light, and fog: the cubemap sky on
  the game's own sky shader (the sky is never fogged: that shader has no fog), the ambient probe, the lightmaps after
  the base scene's own (a directional bake sets the game's directional mode), the light probes (the game's own probe
  sets moved to the level's places, as many as it needs, at most 4604), and last the reflection probes. Every level,
  a level of format 1 and a level built in code too, gets one more reflection probe, the environment probe: at the
  player's start, around the whole level, with the lowest importance, so shiny metal never reflects black. The
  probes render once, with the game's setting for realtime reflection probes on while the level stands. When the level
  goes, the setting goes back, and the lightmaps are taken out of the next scene should it still have them.
- **Sound.** The gunshot tail, the reverb, and the ambience are the level's, or TubeKit's defaults.
- **Terrain and skinned meshes.** They have no fields of their own: TubeKit for Unity writes them as ordinary nodes. A
  skinned mesh is a node with its mesh baked in its scene pose. A terrain is a node at its corner with chunk nodes under
  it (`<terrain> Chunk <x> <z>`, each a mesh of up to 64 x 64 quads with a `mesh` collider of the same mesh, or collider
  nodes of their own per surface under it) and a `<terrain> Trees` node with a node per tree. Every tree of a
  prototype names the same mesh and material. A chunk's uv1 is 0 to 1 over the whole terrain. A terrain with Tint From
  Layers has vertex colors in its chunks and a copy of its ground material named `<material> Tinted` with
  `vertexColors` 1, which makes the item package format 9.
- **Particle systems.** Each is built on its node while the view is black, on the game's particle shader, and plays
  when the view fades in. Its materials and meshes go with the level.
- **Navigation.** With `navigation` on, where enemies walk is built from the level's colliders while the view is black,
  for the game's enemies and the VendO's Sosig spawner. It goes with the level.
- **Spawns.** Items are spawned through the game's own spawning while the view is black, after the navigation, and are
  normal items from then on. After a vault scene restore each is there once: a game item, and an item of the package
while TubeKit's vault part is on (`[Saves] ModItemsInVault`), come back with the vault scene, and the level places the
others again. An item of the package is
  known to the game only when the VendO lists it (`mod.Vendo.AddPackage`). Enemies are placed after the fade-in with
  the game's own idle behaviors, never saved in vault scenes, and placed again after a vault scene restore. Their
  respawn timers go with the level. An ID the game does not have is one warning, and the rest are placed.
- **Moving parts, signals, and sounds.** Motions play on the game's clock from the fade-in, so slow motion slows them
  and the pause stops them. A track's node with colliders under it is a kinematic body moved in the physics step: it
  carries what rests on it, and the player on a floor that moves straight up or down. Moving parts give their surface's
  impact sound but leave no holes, are left out of the navigation, and widen the bullets' box by their sweep. Hidden
  nodes are switched off. Zones and poke points are checked each frame. Sounds play through the game's sound system
  under its sound effects volume. Everything goes with the level.
- **Courses.** A course is built on a stage above the Dynamic Shooting hall when the player starts it, in a copy of
  the game's smallest course, and the game's own runner runs it. The scene's light probes and lightmaps stay its own:
  the level's are added beside them, and a level without light probes gets a lattice of the game's probes over the
  stage with its ambient light. The sky, ambient light, and fog are the level's while the head is on the stage. Each
  run ends on the game's card and on TubeKit's board of the profile, never in the game's save or online.
- **The player and the VendO.** The player stands on the ground below `spawn.pos`. With no ground there, the build
  fails with that reason and the player goes back to the Hub. The VendO moves to `vendo`.
- **Bullets.** Bullets vanish outside a box the base scene sets. TubeKit widens it to hold the level's colliders, 50 m
  around them, and puts it back when the player leaves.
- **Leaving.** The head camera's background and the bullets' box go back. Every mesh, texture, and material the level
  made is destroyed ten frames after the next scene has loaded, as `LevelTeardown` says for every level.

## What a level cannot have yet

- Realtime shadows: the game's shaders draw none. Bake the lights: their shadows are in the lightmaps.
- Shadowmask and Subtractive lighting, Realtime Global Illumination, and Adaptive Probe Volumes: the game's shaders
  have none of them.
- Water. Logic in its signals: counters, conditions, and random choices. A terrain's painted layers blended,
  its grass and details, and a skinned mesh that moves.
