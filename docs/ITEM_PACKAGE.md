# The item package format, version 10

An item package is a folder that describes items as data: `items.json`, and the converted meshes, textures, sounds,
and pictures it names. TubeKit's converter writes one from a first-game mod. A mod ships it beside its DLL, or makes it
in its cache at first start, and lists it with two lines (see [item-package.md](recipes/item-package.md)).

Format 2 adds rounds, magazines, and guns made from a game item as a template: the package draws the item and changes
a few values, and the game's item supplies the rest. See [Items made from a template](#items-made-from-a-template).
Everything of format 1 is unchanged.

Format 3 adds hand shapes: how the hand sits and closes on an item's grab points, for both hands, in the main shape and
in each state the item's scripts blend in. The package holds only the author's changes, and the game supplies the hand.
See [Hand shapes](#hand-shapes). Everything of formats 1 and 2 is unchanged.

Format 4 adds three fields of the kinds made from a template: a magazine's `stack.topSteps`, which draws the rounds just
under the top one at steps of the package's own, so a model's witness holes read right, a gun's `rails`, rails of its
own that its template does not have, and a gun's `points.wellEntry`, the start of the path a magazine slides in along.
Everything of formats 1 to 3 is unchanged.

Format 5 adds an item's `hub` part: an item of any kind sold in the Hub and the Facility, with its price in
Meat, Mustard, and Metal, the player level that unlocks it, and the Facility levels whose VendOs can carry it on a chip.
See [The Hub and the Facility](#the-hub-and-the-facility). Everything of formats 1 to 4 is unchanged.

Format 6 adds working parts on the nodes of props and attachments, each the game's own copied from a game item: a
[laser](#a-laser), a [reflex or holographic sight](#a-reflex-sight), a [scope](#a-scope) with its zoom ring, and a
[mount](#a-mount) other attachments go on. It adds mount types of the package's own, a mountType in
[Definitions](#definitions). Everything of formats 1 to 5 is unchanged.

Format 7 adds the kind `gloves`: a glove skin made from a game glove as its template, the game's hand mesh drawn with
the package's own maps, which the player wears on both hands. See [Gloves](#gloves). Everything of formats 1 to 6 is
unchanged.

Format 8 adds skins on the game's own items: a list `skins` beside `items` that changes how a game item looks, so every
copy of it draws with the skin, the ones a player finds in the Facility too. See [Skins](#skins). It also adds game
parts: a node of any item may draw a part of a game item, which the game supplies when it runs. See
[Game parts](#game-parts). And it adds a gun's choice of the muzzle devices it takes, and parts of its model that hide
or show while something is mounted, such as a thread protector. See [Muzzle mounts](#muzzle-mounts). And a gun may
say which hand works each of its controls, for a gun that is not ambidextrous. See [Hands](#hands). Everything of
formats 1 to 7 is unchanged.

Format 9 adds four fields of a material. `lit` draws a transparent material lit, as glass, a visor, or a sticker, where
before it was only an unlit glow. `vertexColors` tints a surface by its mesh's vertex colors. `decal` gives a decal its
draw order. `particle` makes a material for a level's particle system. See [A material](#a-material). It lets a
magazine's `stack.top` move the top round on the template's fit too, and adds `stack.lean`, which leans the stack's
line. See [The top round](#the-top-round). Everything else of formats 1 to 8 is unchanged.

Format 10 adds the kind `melee`: a knife, a club, a tool, or brass knuckles made from a game melee item, with its blades
where the package puts them. See [A melee weapon](#a-melee-weapon). It adds the kind `muzzleDevice`: a flash hider, a
brake, a suppressor, or a rail adapter made from a game muzzle device. See [A muzzle device](#a-muzzle-device).
Everything of formats 1 to 9 is unchanged.

This page is for converter authors and mod authors who write or check a package. The JSON schema is
[schemas/tubekit.items.v10.json](schemas/tubekit.items.v10.json). Format 9's is
[schemas/tubekit.items.v9.json](schemas/tubekit.items.v9.json), format 8's is
[schemas/tubekit.items.v8.json](schemas/tubekit.items.v8.json), format 7's is
[schemas/tubekit.items.v7.json](schemas/tubekit.items.v7.json), format 6's is
[schemas/tubekit.items.v6.json](schemas/tubekit.items.v6.json), format 5's is
[schemas/tubekit.items.v5.json](schemas/tubekit.items.v5.json), format 4's is
[schemas/tubekit.items.v4.json](schemas/tubekit.items.v4.json), format 3's is
[schemas/tubekit.items.v3.json](schemas/tubekit.items.v3.json), format 2's is
[schemas/tubekit.items.v2.json](schemas/tubekit.items.v2.json), and format 1's is
[schemas/tubekit.items.v1.json](schemas/tubekit.items.v1.json).

## From Unity

TubeKit for Unity writes this format from prefabs in the Unity editor: each component maps to a field of this page,
and the editor runs TubeKit's reader on what it wrote, so a package it accepts is one the game reads. It also imports
a package as prefabs, and exporting them again gives the same package. See [UNITY.md](UNITY.md).

## The folder

```text
items\
  items.json          the description
  meshes.bin          mesh data, back to back, each mesh starting at a multiple of 16 bytes
  tex\<name>.f45t     textures in TubeKit's texture format
  sfx\<name>.wav      sounds
  icons\<id>.png      VendO pictures, 1024 x 512 in the game's squeezed form (optional)
```

Only `items.json` is required. The other files are what it names. A package built only of Unity's built-in shapes
(`primitive`) and plain materials needs no other file: [rail-light.md](recipes/rail-light.md) has one.

Paths in `items.json` are relative to the folder, with forward slashes, and never leave it.

## Units

- Meters, kilograms, and degrees.
- Vectors are `[x, y, z]`. Rotations are quaternions `[x, y, z, w]` in Unity's space.
- Colors are `[r, g, b]` or `[r, g, b, a]`, from 0 to 1. Emission may go above 1.
- Numbers are JSON numbers. TubeKit's writers (TubeKit for Unity and the converter) write them as people do, `80`,
  `1500`, `0.025`, with the fewest digits that read back as the same value, and use an exponent only below 1e-7 or from
  1e15 in size. A reader takes any JSON number.

## A complete example

A made-up package with two items: a canteen to pick up, and a cover for a Picatinny rail.

```json
{
  "format": "tubekit.items",
  "version": 1,
  "minReader": 1,
  "producer": "tubekit_py 1.0.0",
  "source": "Field Kit 2.0 by yourname",
  "materials": [
    { "id": "Canvas", "base": "tex/canvas.f45t", "normal": "tex/canvas_n.f45t", "packed": null, "emissionMap": null,
      "color": [1, 1, 1, 1], "normalScale": 1.0, "roughness": 0.85, "metal": 0.0, "emission": [0, 0, 0],
      "cutout": 0.0, "twoSided": false, "blend": "opaque", "tiling": [1, 1], "offset": [0, 0] },
    { "id": "Steel", "base": null, "color": [0.4, 0.4, 0.42], "roughness": 0.35, "metal": 1.0 },
    { "id": "Polymer", "base": "tex/polymer.f45t", "normal": "tex/polymer_n.f45t", "roughness": 0.6 }
  ],
  "meshes": [
    { "id": 0, "name": "CanteenBody", "off": 0, "len": 24576, "v": 512, "i": 2880, "flags": 7,
      "sub": [[0, 2880]], "bounds": [-0.05, 0.0, -0.035, 0.05, 0.2, 0.035] },
    { "id": 1, "name": "CanteenCap", "off": 24576, "len": 3328, "v": 64, "i": 384, "flags": 7,
      "sub": [[0, 384]], "bounds": [-0.015, 0.0, -0.015, 0.015, 0.02, 0.015] },
    { "id": 2, "name": "RailCover", "off": 27904, "len": 7424, "v": 160, "i": 720, "flags": 7,
      "sub": [[0, 720]], "bounds": [-0.011, 0.0, -0.04, 0.011, 0.012, 0.04] }
  ],
  "sounds": [
    { "id": "thud", "file": "sfx/thud.wav" },
    { "id": "snap", "file": "sfx/snap.wav" }
  ],
  "items": [
    {
      "id": "Canteen",
      "kind": "prop",
      "name": "Canteen",
      "mass": 1.1,
      "drag": 0.05,
      "nodes": [
        { "name": "Body", "mesh": 0, "materials": ["Canvas"], "castShadows": true,
          "colliders": [ { "shape": "capsule", "center": [0, 0.1, 0], "radius": 0.045, "height": 0.2, "axis": 1 } ] },
        { "name": "Cap", "parent": "Body", "pos": [0, 0.2, 0], "mesh": 1, "materials": ["Steel"],
          "colliders": [ { "shape": "sphere", "radius": 0.015, "surface": "MildSteel_10mm" } ] }
      ],
      "grab": { "distance": true,
                "points": [ { "name": "Neck", "node": "Cap", "copyFrom": "LootItem_JuiceGlass", "pos": [0, -0.03, 0] } ] },
      "sounds": { "impact": "thud" },
      "vendo": { "name": "Canteen", "type": "misc", "folders": ["game:ToolsAndToys"],
                 "description": "A field canteen. Ported from H3VR.", "icon": null }
    },
    {
      "id": "RailCover",
      "contentId": "extref://yourname.fieldkit/Item/RailCover",
      "kind": "attachment",
      "name": "Rail Cover",
      "mass": 0.03,
      "nodes": [
        { "name": "Body", "mesh": 2, "materials": ["Polymer"],
          "colliders": [ { "shape": "box", "center": [0, 0.006, 0], "size": [0.022, 0.012, 0.08] } ] },
        { "name": "RailPoint", "role": "attachPoint" },
        { "name": "Sensor", "role": "mountTrigger", "pos": [0, 0.002, 0],
          "colliders": [ { "shape": "box", "size": [0.02, 0.008, 0.07] } ] }
      ],
      "grab": { "points": [ { "node": "Body", "copyFrom": "Laser_Nstar", "copyPoint": "_MainGrip" } ] },
      "attachment": { "kind": "other", "mounts": ["extref://footlong.base/1913Rail"],
                      "railFootprint": [-0.04, 0.04], "allowDirectGrab": true, "railSoundsFrom": "Laser_Nstar" },
      "sounds": { "attach": "snap" },
      "vendo": { "type": "attachment", "folders": ["item:Laser_Nstar", "game:ToolsAndToys"],
                 "icon": "icons/RailCover.png" }
    }
  ]
}
```

`Canteen` has a drawn picture (`icon` null). `RailCover` keeps a content ID from an earlier release. The package uses
nothing of format 2, so it keeps `"version": 1`. The kinds made from a template have their own examples below.

## Versions

- `version` is the format version the writer used.
- `minReader` (default 1) is the oldest reader that may read the file. A writer raises it only when an older reader
  would build items wrongly. A reader refuses a file whose `minReader` is above its own version: "This package needs a
  newer TubeKit (item package format N)." Any other file is read, newer or not.
- Fields a reader does not know are ignored. Items of kinds it does not know are skipped.
- A package with a round, a magazine, or a `firearm_from_template` sets `"version": 2` and keeps `minReader` 1. A reader
  of format 1 reads it: it skips each of those items with "Kind round is reserved. This kind is not supported by this TubeKit
  version." and reads the props and attachments as before.
- A package with `definitions` sets `minReader` 2. A reader of format 1 refuses it whole with "This package needs a newer
  TubeKit (item package format 2)."
- A package with `handShapes` sets `"version": 3` and keeps its `minReader`. A reader of format 2 ignores the field and
  builds the items with the game's hands. A package of version 1 or 2 with `handShapes` is read, and each item's hand
  shapes are ignored with a warning.
- A package with `magazine.stack.topSteps`, `firearm.rails`, or `firearm.points.wellEntry` sets `"version": 4` and keeps
  its `minReader`. A reader of format 3 ignores them: the magazine draws the game's stack, the gun has no rail of its
  own, and the well keeps the template's path (an older reader names `wellEntry` an unknown point in a warning). A
  package of version 1 to 3 with them is read, and each is ignored with a warning.
- A package with a `hub` part sets `"version": 5` and keeps its `minReader`. A reader of format 4 ignores the field, so
  the item stays sandbox only. A package of version 1 to 4 with `hub` is read, and each item's `hub` is ignored with a
  warning. A package with no `hub` part writes the lowest version its other fields need, as before.
- A package with a node's `laser`, `reflex`, `scope`, or `mount` sets `"version": 6` and keeps its `minReader`. A reader
  of format 5 ignores them: the item is built with no working part. A package of version 1 to 5 with them is read,
  and each is ignored with a warning.
- A package with a `mountType` definition sets `minReader` 6. A reader of format 5 refuses it whole with "This package
  needs a newer TubeKit (item package format 6)." From version 6, every `own:<id>` mount type names a `mountType`
  definition of the package. In an older version `own:<id>` is kept and fits nothing, as before.
- A package with a glove sets `"version": 7` and keeps its `minReader`. A reader of format 6 skips each glove with
  "Kind 'gloves' is unknown. This kind is not supported by this TubeKit version." and reads the other items as before.
  A glove in a package of version 6 or less is skipped with `kind: the kind gloves needs "version": 7 or more.`
- A package with skins sets `"version": 8` and keeps its `minReader`. A reader of format 7 ignores the `skins` list and
  reads the items as before, so a package of skins alone, with its empty `items` list, gives it nothing. A mod with
  skins sets its TubeKit Version to 1.2.0 or later, so an older TubeKit does not load the mod at all and RETUBED's Mods
  page says which TubeKit it needs. The `skins` of a package of version 7 or less are ignored with one warning.
- A package with a node's `gamePart` sets `"version": 8` and `minReader` 8. A reader of format 7 refuses it whole
  with "This package needs a newer TubeKit (item package format 8)." A reader that missed the skins only leaves the
  game's look as it is, but one that missed a game part would build the item with a hole where the part goes, so it
  must not read the package at all. A package with a game part and a `minReader` below 8 is refused with
  `items.json: minReader: must be 8 or more in a package with a game part.`
- A package with a gun's `muzzleMounts` or `muzzleThreadLength`, or a node's `mountCover`, sets `"version": 8` and
  keeps its `minReader`. A reader of format 7 ignores them: the gun takes the template's muzzle devices, and a cover
  part is always drawn. That gun works, so no `minReader` is needed. A mod with them sets its TubeKit Version to
  1.2.0 or later, as one with skins does. In a package of version 7 or less they are ignored with a warning.
- A package with a gun's `hands` sets `"version": 8` and keeps its `minReader`. A reader of format 7 ignores them, and
  the gun's controls work as the template's do. A mod with them sets its TubeKit Version to 1.2.0 or later. In a
  package of version 7 or less they are ignored with a warning.
- A package with a part's `motion` sets `"version": 8` and keeps its `minReader`. A reader of format 7 ignores it,
  and the part moves as the template's does. A mod with one sets its TubeKit Version to 1.2.0 or later. In a package
  of version 7 or less it is ignored with a warning.
- A package with a material's `lit`, `vertexColors`, `decal`, or `particle` sets `"version": 9` and keeps its
  `minReader`. An older TubeKit ignores them: a lit transparent material is drawn as an unlit glow, vertex colors do
  not tint, a decal draws in the order of other transparent surfaces, and a particle material is drawn as a glow. A mod
  with them sets its TubeKit Version to 1.2.0 or later. In a package of version 8 or less each is ignored with a
  warning, so a package written for an older format keeps its look.
- A package with a magazine's `stack.lean`, or its `stack.top` on a fit that is not the package's own, sets
  `"version": 9` and keeps its `minReader`. An older TubeKit ignores them, and the magazine draws and feeds the
  template's top round and stack line. A mod with them sets its TubeKit Version to 1.2.0 or later. In a package of
  version 8 or less, `stack.lean` is ignored with a warning, and `stack.top` on the template's fit is ignored with a
  warning as before.
- A `stack.lean` past 20 degrees either way keeps `"version": 9`: TubeKit 1.2.0 reads the same field with a limit of
  20, and skips such a magazine with `magazine.stack.lean: must be from -20 to 20.` A mod with one sets its TubeKit
  Version to 1.2.1 or later, so TubeKit 1.2.0 does not load the mod at all.
- A package with a melee weapon or a muzzle device sets `"version": 10` and keeps its `minReader`. A reader of format 9 skips each melee
  weapon with "Kind 'melee' is unknown. This kind is not supported by this TubeKit version." and reads the other items
  as before. A melee weapon in a package of version 9 or less is skipped with `kind: the kind melee needs "version": 10
  or more.` A muzzle device is skipped the same way. The export asks for the TubeKit that reads format 10.
- TubeKit 1.0.0 reads formats 1 to 6. TubeKit 1.1.0 and 1.1.1 read formats 1 to 7. TubeKit 1.2.0 reads formats 1 to
  9. No TubeKit was released that reads format 8 and not 9.

## Every field

Every field not marked required has the default shown. `null` is the same as a missing field, except for `grab`.

### The top level

| Field | Rule |
| --- | --- |
| `format` | Required. Exactly `"tubekit.items"`. |
| `version` | Required. A whole number, 1 or more. |
| `minReader` | A whole number, 1 or more. Default 1. |
| `producer`, `source` | Text, for the log. |
| `materials`, `meshes`, `sounds` | Lists. Default empty. |
| `definitions` | A list of calibers and magazine fits of the package's own. Default empty. A package with any sets `minReader` 2. See [Definitions](#definitions). |
| `items` | Required. A list. A package of skins alone has an empty list. |
| `skins` | A list of skins on the game's items. Default empty. Format 8. See [Skins](#skins). |

### A material

The same values as `MaterialDescription` in C#, turned into a material on the game's standard shader by the same rules.
See [material.md](recipes/material.md).

| Field | Rule |
| --- | --- |
| `id` | Required. Text, unique among materials. |
| `base`, `normal`, `packed`, `emissionMap` | A path to a `.f45t` file, or null. |
| `color` | 3 or 4 numbers from 0 to 1. Default white. |
| `normalScale` | A number. Default 1. |
| `roughness`, `metal` | Numbers from 0 to 1. Defaults 0.6 and 0. Used when there is no `packed` map. |
| `emission` | 3 or 4 numbers, 0 or more. Default black. |
| `cutout` | A number from 0 to 1. Default 0, opaque. |
| `twoSided` | True or false. Default false. |
| `blend` | `opaque`, `transparent`, or `additive`. Default `opaque`. |
| `tiling`, `offset` | 2 numbers each. Defaults `[1, 1]` and `[0, 0]`. |
| `lit` | True or false. Default false. Format 9. With `blend` `transparent`: lit by the level as an opaque surface is, with the base map's alpha times the color's alpha as how much of it shows. Without it, `transparent` is an unlit glow. |
| `vertexColors` | A number from 0 to 1. Default 0. Format 9. How much the mesh's vertex colors tint an opaque, cut-out, or lit transparent surface. |
| `decal` | A whole number from 0 to 30, or null. Default null. Format 9. A transparent or additive material drawn as a decal: after the opaque surfaces and before the other transparent ones, a higher number over a lower one. |
| `particle` | An object, or null. Default null. Format 9. A material of a level's particle system, on the game's particle shader. See below. |

What the game makes of each kind:

| Kind | Fields used | Drawn |
| --- | --- | --- |
| Opaque (`blend` `opaque`, `cutout` 0) | every field but `decal` | Lit, on the game's standard shader. |
| Cut out (`cutout` above 0) | as opaque. Emission is dropped, the game has no such variant | Lit, pixels below the cutout alpha cut away. |
| Glow (`blend` `transparent` or `additive`) | `base`, `color`, `twoSided`, `tiling`, `offset`, `decal` | Unlit, on the game's particle shader. Transparent lets the view through by its alpha, additive adds its light. |
| Lit transparent (`blend` `transparent`, `lit` true) | every field but `emission`, `emissionMap`, and `cutout` | Lit, on the game's standard shader, as the game's own see-through gun parts: its shine shows also where it is clear, as glass. Writes no depth. |
| Lit decal (`lit` true and a `decal`) | `base`, `color`, `roughness`, `metal`, `twoSided`, `tiling`, `offset`, `vertexColors`, `decal` | Lit, blended by its alpha alone: where its base map is clear, nothing of it shows. `roughness` and `metal` set how matte or shiny it is: 1 and 0 for paint, low roughness for a wet or glossy mark. The base map's alpha scales its roughness. No normal or packed map. |
| Particle (`particle` set) | `base`, `color`, `emission`, `emissionMap`, `cutout`, `twoSided`, `blend`, `tiling`, `offset` | Unlit, on the game's particle shader, as the game's own particle materials. |

A field that does not apply to the material's kind is ignored with a warning: `lit` on a material that is not
`transparent` or that has a `particle`, `decal` on an opaque or particle material, and `vertexColors` on a glow or a
particle material (both take the vertex colors as they are).

A material's `particle` object:

| Field | Rule |
| --- | --- |
| `flipbookBlending` | True or false. Default false. Blends each frame of a texture sheet animation into the next. The particle system must send the second UV and the blend to the shader. |
| `cameraFade` | `[near, far]` in meters, or null. Default null. Fades particles out nearer to the camera than `near`, whole from `far`. `near` 0 or more, `far` beyond it. |

The particle shader's modes come from the material's own fields: `blend` `opaque`, `transparent` (alpha), or
`additive`, `cutout` for alpha clipping in any of them, and `emission` with `emissionMap`. A decal's draw order, soft
particles, and the blends Premultiply and Multiply are not offered: the game draws the last two wrongly, and it has no
depth texture for soft particles.

```json
{ "id": "Glass", "color": [0.6, 0.8, 1, 0.35], "roughness": 0.1, "blend": "transparent", "lit": true },
{ "id": "Ground", "base": "tex/ground.f45t", "vertexColors": 1 },
{ "id": "Arrow", "base": "tex/arrow.f45t", "blend": "transparent", "lit": true, "decal": 3 },
{ "id": "Spark", "base": "tex/spark.f45t", "emission": [2, 1, 0.2], "blend": "additive",
  "particle": { "flipbookBlending": true, "cameraFade": [0.2, 1.5] } }
```

Texture layouts: a normal map has y in RGB and x in alpha. A packed map has occlusion in red, roughness in green, and
metal in blue.

### A mesh

| Field | Rule |
| --- | --- |
| `id` | Required. A whole number, 0 or more, unique among meshes. |
| `name` | Text. Default "Mesh". |
| `off`, `len` | Required. Where the mesh is in `meshes.bin`. `off` is a multiple of 16. `len` is at least what the layout needs. |
| `v`, `i` | Required. The vertex and index counts, 1 or more. `v` is at most 65,536 unless `flags` has 16. |
| `flags` | Required. What the mesh holds: 1 normals, 2 tangents, 4 uv0, 8 uv1, 16 32-bit indices, 32 colors, 64 tangents to compute. 128 is reserved for skinned meshes, which format 1 does not have. |
| `sub` | Required. A list of `[first index, index count]`, one per submesh. Each count is a multiple of 3, inside `i`. |
| `bounds` | Required. 6 numbers: min x, y, z, then max x, y, z. Each max is at least its min. |

A mesh's bytes are, in this order, as its flags say: positions (12 bytes a vertex), normals (4), tangents (4), uv0 (8),
uv1 (8), colors (4), then the indices (2 or 4 bytes each). Each section starts at a multiple of 4 bytes. Colors are
red, green, blue, and alpha, a byte each. A material's `vertexColors` tints by them.

### A sound

| Field | Rule |
| --- | --- |
| `id` | Required. Text, unique among sounds. |
| `file` | Required. A path to a `.wav` file. |

### An item

| Field | Rule |
| --- | --- |
| `id` | Required. Letters, digits, and underscores, unique among items. Keep it between releases. |
| `contentId` | A full content ID (`extref://...`) to keep from an earlier release. Default `extref://<the mod's ContentModule>/Item/<id>`. |
| `kind` | Required. `prop`, `attachment`, `round`, `magazine`, `firearm_from_template`, or `gloves`. `round`, `magazine`, and `firearm_from_template` need `"version": 2`, and `gloves` needs `"version": 7`. |
| `name` | Required. Text that is not empty. |
| `mass` | A number above 0. Default 1, or the template's for a kind made from a template. |
| `recoilMass` | A number above 0: the mass a gun feels when the item is mounted. Null means `mass`. |
| `drag`, `angularDrag` | Numbers, 0 or more. Defaults 0 and 0.05. |
| `gravity`, `kinematic` | True or false. Defaults true and false. |
| `nodes` | Required. A list with at least one node. A glove may leave it out or give an empty list. |
| `toggles` | A list of switches the holding hand flips with a button. Default empty. See [A toggle](#a-toggle). |
| `grab` | An object, or null for an item no hand can take. Missing means an object with the defaults. |
| `attachment` | Required for an attachment. Ignored with a warning on a prop. |
| `sounds` | An object from event names to sound `id`s. Format 1 knows `attach`, `detach`, and `impact`. Other names are ignored with a warning. `impact` plays in place of the game's impact, on every kind. Without it a round, a magazine, or a gun lands as its template, and an item with a grab point lands, holsters, and unholsters as the game item its first grab point copies. |
| `vendo` | An object, or null for an item the VendO does not list. The mod's code can still build it. |
| `round`, `magazine`, `firearm`, `gloves` | The object of a kind made from a template, required for that kind: `round` for a round, `magazine` for a magazine, `firearm` for a `firearm_from_template`, `gloves` for a glove. |
| `handShapes` | A list of hand shapes on the item's grab points, any kind. Needs `"version": 3`. Default empty: the game's hands. See [Hand shapes](#hand-shapes). |
| `hub` | The item in the Hub and the Facility: an item of any kind with a `vendo` part. A prop or an attachment needs a price. Needs `"version": 5`. Default none: sandbox only. See [The Hub and the Facility](#the-hub-and-the-facility). |

A kind made from a template ignores `recoilMass`, `drag`, `angularDrag`, `gravity`, `kinematic`, `toggles`, `grab`,
and `attachment` with a warning each. See [Items made from a template](#items-made-from-a-template).

### A node

An item is a tree of named nodes. Each node has a local transform and may draw a mesh, carry colliders, and have a
role. Node names come from the source model, so later kinds can bind parts by name.

| Field | Rule |
| --- | --- |
| `name` | Required. Text, unique in the item. |
| `parent` | The name of another node of the item, or null for the item's root. No loops. |
| `pos`, `rot`, `scale` | The local transform. Defaults `[0, 0, 0]`, `[0, 0, 0, 1]`, `[1, 1, 1]`. `rot` has length 1, within 0.01. `scale` has no 0. |
| `mesh` | A mesh's `id`, or null. |
| `primitive` | Instead of `mesh`: one of Unity's built-in shapes, `sphere`, `cube`, `cylinder`, `quad`, or `capsule`, a unit shape sized by `scale`, at the sizes the Unity editor gives them: a cube and a sphere 1 across, a cylinder and a capsule 1 across and 2 long along y, a quad 1 by 1. A node has a mesh or a primitive, not both. |
| `materials` | With a mesh, required: one material `id` per submesh of the mesh. With a primitive, exactly one. |
| `castShadows` | True or false. Default false. |
| `colliders` | A list, in the node's space. Default empty. |
| `light` | A light on the node, shining along its z axis, or null. Live items only. See [A light](#a-light). |
| `showWhen` | The name of a toggle of the item. The node and everything under it are shown only while it is on. Default null, always shown. |
| `gamePart` | Format 8: a part of a game item the node draws, in place of a mesh or a primitive of its own. See [Game parts](#game-parts). |
| `mountCover` | Format 8, a gun on a template only: the node is drawn or not by whether something is on a mount of the gun. See [Mount covers](#mount-covers). |
| `laser`, `reflex`, `scope`, `mount` | Format 6, props and attachments only: a [laser](#a-laser), a [reflex sight](#a-reflex-sight), a [scope](#a-scope), or a [mount](#a-mount) on the node. At most one of the four per node, and one sight (`reflex` or `scope`) per item. Live items only. |
| `role` | `attachPoint`, `mountTrigger`, `muzzle`, `magazine`, `ejection`, or null. At most one node per role. |

Roles:

- `attachPoint`: the point that sits on a mount, y out of the mount and z along it. Attachments only.
- `mountTrigger`: its box colliders are the trigger that finds a mount. Attachments only. It needs a box collider.
- `muzzle`, `magazine`, `ejection`: TubeKit uses them for nothing. A gun made from a template names its points in
  `firearm.points`.
- An unknown role is ignored with a warning.

### A light

| Field | Rule |
| --- | --- |
| `type` | Required. `spot` or `point`. |
| `color` | 3 or 4 numbers, 0 or more. Above 1 for a strong light. Default white. |
| `intensity` | A number, 0 or more. Default 1. |
| `range` | Meters, above 0. Default 10. |
| `spotAngle` | A spot's full angle in degrees, above 0, at most 179. Default 30. |
| `innerAngle` | A spot's inner angle, from 0 to `spotAngle`, or null for 0.6 of `spotAngle`. |
| `shadows` | True or false. Default false. |

### A laser

Format 6. The game's own laser, copied from a game laser: its beam leaves the node's origin along the node's +z, a dot
sits where it meets the world, and the hand that holds the item by its first grab point switches it with B or Y, as
the game's lasers. The item needs a grab point: without one the laser is ignored with a warning. See
[laser.md](recipes/laser.md).

| Field | Rule |
| --- | --- |
| `copyFrom` | A game laser's item ID, whose beam, dot, what the beam stops on, and switch sounds are copied. Default `"Laser_Nstar"`. |
| `color` | 3 or 4 numbers, 0 or more, above 1 for a brighter beam. Default null, the game laser's. |
| `range` | Meters, above 0. Default null, the game laser's. |
| `on` | True or false: on when built. Default false. |

### A reflex sight

Format 6. The game's own reflex or holographic sight, copied from a game sight. The node draws the lens (it needs a
mesh or a primitive), in its x and y plane, with its z axis pointing from the eye to the target. The game's lens
material replaces the node's in the game, and draws the reticle far ahead on that line. See
[reflex-sight.md](recipes/reflex-sight.md).

| Field | Rule |
| --- | --- |
| `copyFrom` | A game reflex or holographic sight's item ID. Default `"Reflex_MicroT2"`. |
| `holographic` | True, false, or null for the game sight's. |
| `distance` | Meters ahead the reticle is drawn, above 0. Default null, the game sight's. |
| `reticle` | A path to a `.f45t` picture of the package's own reticle: white where the reticle is, black or clear elsewhere, the aim point in its middle. Default null, the game sight's reticles. A missing file is a mistake. |
| `reticleSize` | The picture's width as seen, in degrees, above 0. Default 1. |
| `colors` | A list of at least one color (3 or 4 numbers from 0 to 1) the player picks from, the first at the start. Default null, the game sight's. |
| `brightness` | A list of at least one brightness step above 0. The sight starts at the middle one. Default null, the game sight's. |

### A scope

Format 6. The game's own magnified scope, copied from a game scope. The node draws the eyepiece (it needs a mesh or a
primitive) in its x and y plane, facing the eye, with its z axis toward the target. The game's scope camera draws the
magnified picture in it, and the gun's eye relief and the game's sight settings menu work on it. See
[scope.md](recipes/scope.md).

| Field | Rule |
| --- | --- |
| `copyFrom` | A game scope's item ID. Default `"Scope_VRZ_1_6x24mm"`. |
| `objective` | Another node of the item that draws the front lens, or null. |
| `zoom` | `[lowest, highest]`, the lowest above 0 and the highest at least the lowest. Default null, the game scope's. |
| `fieldOfView` | What is seen at the lowest zoom, in degrees, above 0 and below 90. Default null: the picture fills the eyepiece as the game scope's does. |
| `ring` | Another node of the item, the zoom ring the hand twists, turning about its z axis. Default null, no ring. On an item no hand can take, it is ignored with a warning. |
| `ringTurn` | Degrees the ring turns from the lowest zoom to the highest, not 0. Default null, the game scope's. |
| `reticle`, `reticleSize` | As for a reflex sight. Default null and 1: the game scope's reticles. |

### A mount

Format 6. A mount other attachments go on, such as an adapter's or a riser's: a rail at the node's origin that runs
along its +z, with attachments on its +y side, as a gun's rail.

| Field | Rule |
| --- | --- |
| `type` | The mount type: a full content ID, such as `"extref://footlong.base/1913Rail"`, or `own:<id>` for a `mountType` of the package's definitions. Default the Picatinny rail. |
| `length` | Required. Meters along the rail, 0 or more, centered on the node. An attachment snaps every 10 mm. 0 is one place. |

### A toggle

A switch of the item. The hand that holds the item by its own grab (one of its grab points, or the item itself when it
has none, mounted or not) presses the button, and letting go within `maxPress` flips it. A hand that holds only the gun
the item sits on does not. Nodes with `showWhen` follow it.

| Field | Rule |
| --- | --- |
| `name` | Required. Text, unique among the item's toggles. |
| `button` | `secondary` (B or Y), `primary` (A or X), or `trigger`. Default `secondary`. On an attachment, Primary also takes a held attachment off its mount, so use Secondary or Trigger. |
| `on` | True or false: its state when built. Default false. |
| `whileAttached` | True or false: it works while the item is mounted. Default true. |
| `maxPress` | Seconds, above 0. A longer press does not flip it. Default 0.6. |
| `soundOn`, `soundOff` | A sound's `id`, or null. |

### A collider

| Field | Rule |
| --- | --- |
| `shape` | Required. `box`, `sphere`, `capsule`, or `convexMesh`. |
| `center` | 3 numbers. Default `[0, 0, 0]`. |
| `size` | A box's. Required, 3 numbers above 0. |
| `radius` | A sphere's or capsule's. Required, above 0. |
| `height` | A capsule's. Required, 0 or more. |
| `axis` | A capsule's: 0, 1, or 2. Default 1. |
| `mesh` | A convex mesh's. Required, a mesh's `id`. |
| `surface` | A game surface's ID, such as `"MildSteel_10mm"`, or null for the game's default. |

### Grabbing

| Field | Rule |
| --- | --- |
| `distance` | True or false. A distance grab can take it. Default true. |
| `distanceWhileKinematic` | True or false. Default false. |
| `twoHanded` | True or false. Default false. |
| `volume` | True or false. A trigger box lets hands hover the item. Default true. |
| `pullToPalm` | True or false. A distance grab with no grab point brings the nearest point into the palm. Default true. |
| `points` | A list of grab points. Default empty: the hand holds the item where it took it. |

A grab point copies the hold of a game item:

| Field | Rule |
| --- | --- |
| `name` | Text, unique among the item's grab points. Default "Grip", then "Grip2" and on. |
| `node` | The node it hangs on, or null for the root. |
| `copyFrom` | Required. A game item's ID, such as `"Laser_Nstar"`. |
| `copyPoint` | The name of that item's grab point, or null for its first one. |
| `pos`, `rot` | In the node's space. Defaults `[0, 0, 0]` and `[0, 0, 0, 1]`. |
| `shape` | `point` or `edge`. Default `point`. |
| `edgeLength` | An edge's length, above 0 for an edge. |
| `slide`, `nearOnly` | True or false. Default false. |
| `hands` | `both`, `left`, or `right`. Default `both`. |
| `distanceMultiplier` | A number above 0. Default 1. |
| `copiesAround` | A whole number from 0 to 64: copies turned about `copiesAxis`. Default 0. |
| `copiesAxis` | 3 numbers, not all 0. Default `[0, 1, 0]`. |

The item goes into pockets, quick belt slots, and storage grids as the game item its first grab point copies: a light
that copies `Laser_Nstar` fits where the game's laser fits and is taken out by its grip. An item with no grab point, or
one that copies a game item the game does not store, is not stored. It cannot be spawn locked on its own. A stored
item, and one in the hands, is kept across a level change and a restart only while the player's TubeKit keeps mod items
in saves, as the next paragraph says. Otherwise it is gone after the level is left or reloaded, as a loose one is.

**Saves.** An item the VendO spawns carries the game's save component, switched off: the game's own save files leave
it out as before, and the RecyclR reads it. With `[Saves] ModItemsInVault = true` in the player's
`BepInEx\config\retubed.tubekit.cfg`, TubeKit keeps it in files of its own beside the game's saves: in the hands, in
pockets and quick belt slots, in the InVentO, in the vault, and on a gun's rail, across a level change, a Facility run,
and a restart. With it off, the default, none of that is kept, and the item is sandbox only. An item a mod builds in
its own code (`mod.Items.Build`) is never kept. A toggle, such as a light's switch, is not kept: it comes back as the
item starts.

### An attachment

| Field | Rule |
| --- | --- |
| `kind` | `laserlight`, `optic`, `grip`, `muzzle`, or `other`. Default `other`. The game sorts attachments by it. `muzzle` does not make the item a muzzle device: it does not thread onto a muzzle, and a shot does not leave from it. |
| `mounts` | A list of mount type IDs, at least one: a full content ID such as `"extref://footlong.base/1913Rail"`, or `own:<id>` for a mount type of the mod. Default the Picatinny rail. |
| `railFootprint` | `[from, to]` along the rail, from at most to, or null for the drawn length. |
| `allowDirectGrab` | True or false. Its grab points stay usable while mounted. Default true. |
| `railSoundsFrom` | A game item's ID whose rail clicks it uses, or null for none. |

A mount that is not in the game's content is left out with one warning, and the item fits the mounts that exist. An
`own:<id>` mount is a mount type of the package's own, a `mountType` in [Definitions](#definitions): the item fits
the package's mounts of it, and nothing else does. See [mount-type.md](recipes/mount-type.md).

A grab point that copies a game foregrip's grip (such as `Foregrip_KVertForegrip`) makes the attachment a foregrip: on
a gun, the second hand on it aims the gun as the game's foregrips do.

### The VendO part

| Field | Rule |
| --- | --- |
| `name` | Text. Default the item's `name`. |
| `type` | `firearm`, `magazine`, `round`, `attachment`, `explosive`, `melee`, `tool`, or `misc`. Default the kind's: `attachment`, `round`, `magazine`, or `firearm` for a `firearm_from_template`, else `misc`, a glove's too. |
| `folders` | A list of `game:<id>`, `item:<game item id>`, `own:<mod folder id>`, or `path:<names>` (such as `path:Tools and Toys/My Mod`, made where missing), as `VendoFolderRef.Parse` reads them, one folder each. They are tried in order, and the item is listed in the first that exists. Default the game's Tools and Toys folder, and for a glove the game's Gloves folder (`game:Wearables/Gloves`). |
| `related` | A list of item IDs or full content IDs the VendO shows beside the item, such as a gun's magazines and rounds, as `VendoItemDefinition.RelatedItems`. Default empty. |
| `description` | Text. Default empty. |
| `icon` | A path to a `.png` file, or null for a picture TubeKit draws from the item (the side view for an attachment, the worn gloves with their skin for a glove). |

## Items made from a template

A round, a magazine, and a `firearm_from_template` are each made from a game item of the same kind, the **template**.
At run time TubeKit copies the template from the player's game, draws the copy with the package's nodes, gives it the
values the package changes and an item definition of its own, and lists it in the VendO.

- **The template supplies** everything the package does not change: the action, the fire control, recoil, the sounds,
  the effects, the physics, the grab points, the caliber, and the magazine fit. A value the template has and the
  package leaves out keeps the template's value.
- **The package changes** the look (its nodes), the mass, and the fields of the kind's own object below.
- **The package names the template by ID and carries nothing of the game:** no mesh, texture, sound, or value copied
  from it. A template that is missing from the game, or is of another class, makes the item unavailable with a reason.
- **Saves.** The game's own save files never hold these items. A game magazine or chamber that holds the mod's
  rounds saves them as the template's round, and a save made with the mod loads the same without it. With the
  player's `[Saves] ModItemsInVault` on, TubeKit keeps the items in files of its own beside the saves.
- **Fields that do not apply** are ignored with a warning: `recoilMass`, `drag`, `angularDrag`, `gravity`,
  `kinematic`, `toggles`, `grab`, `attachment`, and a node's `showWhen`. The common fields keep their meaning: `id`,
  `contentId`, `kind`, `name`, `mass`, `nodes`, `sounds`, and `vendo`, and in format 3 `handShapes`, which shapes the
  template's own grab points.
- **An item of these kinds needs `"version": 2`.** In a package of version 1 it is skipped.

The examples name meshes and materials of a package. A number left out keeps the template's.

### A round

A new load of a caliber the game has. `mass` is the live round's mass. `vendo.type` defaults to `round`. With no
`vendo.folders`, the VendO lists it in Tools and Toys, as any item: name the caliber's folder to list it there.

| Field | Rule |
| --- | --- |
| `round.template` | Required. A game round's ID, such as `"Round_9x19mm_FMJ_115gr"`. |
| `round.caliber` | `template`, or `own:<id>` for a caliber of the package's [definitions](#definitions). Default `template`. |
| `round.liveNodes` | Names of the nodes drawn on a live round. Default every node not in `spentNodes`. |
| `round.spentNodes` | Names of the nodes drawn on a spent case, none of them in `liveNodes`. Default the template's spent case. |
| `round.projectiles` | A whole number, 0 or more. 0 is a blank. |
| `round.velocity` | The base muzzle velocity in m/s, above 0. Not with `velocityScale`. |
| `round.velocityScale` | A factor on the template's velocity, above 0. Default 1. |
| `round.pressureScale` | A factor on the template's peak pressure, above 0. Default 1. It changes how gas guns cycle. |
| `round.recoilScale` | A factor, above 0. |
| `round.spread` | The pattern's spread in MOA, 0 or more. |
| `round.inaccuracy` | MOA added to the gun's. It may be negative. |
| `round.projectile` | An object, or null to share the template's projectile. |
| `round.projectile.mass` | Kilograms, above 0. |
| `round.projectile.diameter`, `.length` | Meters, above 0. |
| `round.projectile.damageScale`, `.dragScale` | Factors, above 0. Default 1. |
| `round.inLoot` | True or false. The load may turn up as loot. Default false. |

A round's parts may be placed and scaled like any node, with the round's origin at the case head and +z toward the
bullet. A node in `liveNodes` or `spentNodes` draws a mesh or a primitive, and a node's mesh has one submesh, with one
material.

A hot 9 mm load:

```json
{
  "id": "Hot9",
  "kind": "round",
  "name": "9x19 +P 124gr",
  "mass": 0.0123,
  "nodes": [
    { "name": "Case", "mesh": 3, "materials": ["Brass"] },
    { "name": "Bullet", "mesh": 4, "materials": ["Copper"] },
    { "name": "SpentCase", "mesh": 5, "materials": ["Brass"] }
  ],
  "round": {
    "template": "Round_9x19mm_FMJ_115gr",
    "liveNodes": ["Case", "Bullet"],
    "spentNodes": ["SpentCase"],
    "velocityScale": 1.08,
    "pressureScale": 1.12,
    "recoilScale": 1.1,
    "projectile": { "mass": 0.00804 }
  },
  "vendo": { "description": "A hot 9 mm load." }
}
```

### A magazine

A magazine with the fit of a game magazine, and its own look, capacity, and stack. `mass` is the empty mass. The
item's root is the point that meets the well: the model is placed so its root sits on the template's root. The
template's grab points are used. `vendo.type` defaults to `magazine`. It goes into the player's pockets and quick belt
slots as its template does, and spawn locks and harnesses as its template does: a locked slot hands out the mod's
magazine with the same rounds. A gun or a glove made on a template has no spawn lock.

| Field | Rule |
| --- | --- |
| `magazine.template` | Required. A game magazine's ID, such as `"GPistol_9mm_17rd_Magazine"`. Not an internal magazine, a clip, a speedloader, or a coupled magazine. |
| `magazine.fit` | `template`, or `own:<id>` for a magazine fit of the package's [definitions](#definitions). Default `template`. |
| `magazine.capacity` | A whole number, 1 or more. |
| `magazine.visibleRounds` | A whole number from 0 to the capacity: the rounds drawn, from the top. Left out: the template's, or every round when the template draws every round it holds. |
| `magazine.hideTemplate` | `body` (every renderer of the template but the follower, the spring, and the rounds), `all` (the template's body, follower, and spring), `none`, or a list of the template's object names. Default `body` when the item has nodes that draw, else `none`. |
| `magazine.follower` | The name of the node drawn as the follower, or null for the template's. |
| `magazine.spring` | True keeps the template's spring. Default true when `follower` is null. |
| `magazine.stack` | An object, or null for the template's stack, lengthened to the capacity. |
| `magazine.stack.spacing` | Meters between rounds, above 0. |
| `magazine.stack.straight` | Meters of straight stack before it curves, 0 or more. |
| `magazine.stack.curveRadius` | Meters, above 0. Null is a straight stack. Left out keeps the template's. |
| `magazine.stack.top` | `{ "pos": [x, y, z], "rot": [x, y, z, w] }`: the top round's place in the magazine's own frame. Either part may be left out. The template's stack, follower, and spring move and turn with it, so a turn of the top round also turns the direction the stack runs. On any fit from format 9. In a package of version 8 or less it is used only on a fit of the package's own, and on the template's fit it is ignored with a warning. See [The top round](#the-top-round). |
| `magazine.stack.lean` | Format 9. Degrees from -45 to 45: the stack's line leans toward the top round's forward (its +z) by this much, about the top round, and away from it below 0. The rounds keep their turn, and the follower, the spring, and the dummy rounds travel the leaned line. Left out: the template's line. On a stack that runs along the top round it is left out with a warning. |
| `magazine.stack.perRound` | `{ "pos": [x, y, z], "rot": [x, y, z, w] }` added once per round below the top. A rotation lays a drum. |
| `magazine.stack.topSteps` | Format 4. A list of meters, each above 0, at most the capacity less 1: the step along the stack from the top round to the next, then from that one to the next, and on. The rounds they reach are drawn there, and the rounds below keep the game's steps from the last of them. Left out: the game's steps. See [Top steps](#top-steps). |
| `magazine.colliders` | `nodes` (the nodes' colliders replace the template's solid ones) or `template`. Default `nodes` when a node has a collider. |
| `magazine.calibers` | The calibers it takes, a list of at least one: `template` (the template's), `own:<id>` for a caliber of the package's [definitions](#definitions), or a game caliber's ID or full content ID. Null for the template's. |
| `magazine.inLoot` | True or false. Default false. |

#### The top round

Every gun reads the magazine's top round where it is when the magazine locks: the slide picks the round up where its
face passes the round's base, and the round rides from its place in the magazine into the chamber by the game's own
blend. So `stack.top` moves the round the player sees and the round the gun feeds together, with no jump. From format
9 it works on the template's fit too, so a magazine for the game's guns can match a model whose feed lips sit higher,
lower, or further forward than the template's. The rounds below, the follower, and the spring move and turn with it.

- A game gun of the template's fit feeds the moved round from its new place too. Its slide may cover a round moved far
  up. TubeKit for Unity warns past 5 mm or 10 degrees from the template's top round.
- When a slide could not reach behind the moved round, TubeKit moves its pick-up inside the slide's travel, on the
  game's guns as on the package's, only while that magazine is seated. A game gun with any other magazine is left as
  it is.
- A round drawn somewhere other than where the gun feeds it is not possible: it would jump at the pick-up. A top round
  turned without the stack is not either: the game turns the stack with the top round. `stack.lean` turns the stack
  back.

A 33-round pistol magazine:

```json
{
  "id": "Mag33",
  "kind": "magazine",
  "name": "Pistol Magazine 33",
  "mass": 0.11,
  "nodes": [
    { "name": "Body", "mesh": 6, "materials": ["Polymer"],
      "colliders": [ { "shape": "box", "center": [0, -0.1, 0.01], "size": [0.024, 0.2, 0.034] } ] },
    { "name": "Follower", "parent": "Body", "mesh": 7, "materials": ["Polymer"], "pos": [0, -0.012, 0.004] }
  ],
  "magazine": {
    "template": "GPistol_9mm_17rd_Magazine",
    "capacity": 33,
    "follower": "Follower",
    "stack": { "spacing": 0.0094 }
  },
  "vendo": { "related": ["Hot9"] }
}
```

#### Top steps

The game draws a stack of two columns that feeds from the middle with its first rounds further apart than the rest: a
whole `spacing` under the top round, then a blend into the two columns, then the columns' own step. A model whose
witness holes were cut for a stack that starts closer under its top round reads high through them. `stack.topSteps`
draws those first rounds where the model has them. The top round never moves, so the gun feeds from where it did. The
follower and the template's dummy rounds ride under the last round as before. Only drawing changes: how many rounds the
magazine holds, and how it feeds, are the game's.

- The steps take a straight stack of one column, or of two that feed from the middle: no curve (`curveRadius` null on a
  template that curves), no turn in `perRound`, rounds spaced by `spacing`. On another stack they are left out with a
  warning that says why.
- A step may be shorter than a round is wide. Rounds drawn closer than that overlap, under the feed lips where the
  model hides them.
- The converter writes them from the model's witness holes. See [PORTING_H3VR.md](PORTING_H3VR.md).

A magazine of 18 whose four rounds under the top one are drawn at a model's steps, its columns spaced for its holes:

```json
{
  "id": "Mag18",
  "kind": "magazine",
  "name": "Pistol Magazine 18",
  "nodes": [ { "name": "Body", "mesh": 6, "materials": ["Polymer"] } ],
  "magazine": {
    "template": "GPistol_9mm_17rd_Magazine",
    "capacity": 18,
    "stack": { "spacing": 0.00916, "curveRadius": null, "topSteps": [0.00186, 0.00186, 0.00186, 0.00354] }
  }
}
```

### A gun on a template

A gun of kind `firearm_from_template`, made from a game gun. It takes the template's magazines and calibers. The item's
root is the template's root: the model is built in the template's frame, so the grip, the magazine well, and the
chamber line up with the template's. `mass` is the gun's mass. `vendo.type` defaults to `firearm`.

The template is a gun of one of these kinds of action. A template sheet says its kind in `firearm.kind`.

| Kind | The game's class | Game guns |
| --- | --- | --- |
| `selfLoading` | `SelfLoadingFirearm` | A handgun with a slide, a closed-bolt rifle or submachine gun, or a blowback gun, such as `G17Gen3`, `M4A1`, `AKS74U`, and `CivFlattopAR15`. The `SPAS12` too: its pump is a mode of its own |
| `pump` | `SelfLoadingFirearm` worked by its fore-end | `Model37`, `Model37_Extended`, `Model37_Stakeout` |
| `boltAction` | `BoltActionFirearm` | `M24A1`, `M24A2`, `Mosin9130` |
| `breakAction` | `BreachLoadingFirearm`, a break action or a derringer | `ThrowbackSingleShotgun_12Gauge`, `CoachGun12g`, `CoachGun12g_Full`, `CoachGun12g_SawedOff`, `CortariShotgun_12Gauge`, `ContenderG2`, the derringers |
| `rollingBlock` | `BreachLoadingFirearm`, a rolling block | `RollingBlockRifle8x50`, `RollingBlockCreedmoor`, `RollingBlock1867Pistol` |
| `revolver` | `Revolver` | `PythonRevolver`, `Model442Revolver` |

Any other gun is left out with a reason: the game's falling block (`MartiniHenry`), its trapdoor rifle
(`Trapdoor1884`), and its air guns. The game has no lever action. A reader before TubeKit 1.0.0 takes only a
`selfLoading` or `pump` template and leaves a gun on another out with its reason, and ignores the roles of the other
kinds with a warning.

| Field | Rule |
| --- | --- |
| `firearm.template` | Required. A game gun's ID, such as `"G17Gen3"`, `"M24A1"`, or `"PythonRevolver"`, of a kind of the table above. |
| `firearm.parts` | A list of bindings: which node is drawn as which part of the template. |
| `firearm.parts[].part` | The name of the template's object, such as `"G17Gen3_Slide"`. Give `part` or `role`, not both. |
| `firearm.parts[].role` | A role of the template's kind (the table below): TubeKit finds the object the template's own data names for it. An unknown role is ignored with a warning, and so is a role the template does not have. |
| `firearm.parts[].node` | Required. The mod's node, bound once at most. It is moved under the part, keeps where it was put in the gun's frame, and from then on moves with the part. Its children go with it. |
| `firearm.parts[].pivot` | True or false. Default false: the part turns and slides about the template's own pivot. True: the template's part is first moved to the node's origin, keeping its own direction, so it turns about the node's origin. A `slide`, `bolt`, `barrel`, `breechBlock`, `cylinder`, or `crane` role ignores it with a warning, since the `action` point places those or they hold the action's parts. |
| `firearm.parts[].motion` | Format 8. How the node moves of its own, in place of the template part's: a turn about one of its own axes or a move along it, with a value at each position of its role. Null: it moves as the template's part. For a `trigger`, `hammer`, `safety`, `selector`, `slideStop`, or `magazineCatch` bound by role. See [A part's own motion](#a-parts-own-motion). |
| `firearm.hideTemplate` | `all` (every renderer of the template), `bound` (only the parts that have a binding), or a list of the template's object names. Default `all`. |
| `firearm.colliders` | `nodes` (the nodes' colliders replace the template's solid ones, each moving with the part its node is bound to) or `template`. Default `nodes` when a node has a collider. |
| `firearm.points` | An object from a point's name to a node's name. The template's point moves to the node. An unknown point is ignored with a warning. |
| `firearm.points.muzzle` | The muzzle and its mount, +z along the bore. The mount, where muzzle devices thread on, keeps its place against the muzzle as the template has it: on the M4A1 it sits 38 mm behind the muzzle, under the flash hider, so a device ends at the node as on the game's gun. A template whose mount is ahead of its muzzle (the M1911A1 by 4 mm, the G17Gen3 by 6 mm) draws a piece of threaded barrel up to it when a device goes on. With `hideTemplate` `all` that piece is not drawn, so the mount sits at the node. With `hideTemplate` `all` and no part bound as the barrel, a mount on the template's moving barrel stands still with the gun. |
| `firearm.points.action` | The chamber: where the case head of a chambered round sits. The slide or bolt, the barrel, and the magazine well move with it by the same offset, so the template's magazines still feed. With a `well` point the magazine stays at the model's well, so its top round must sit inside the slide's travel behind this point, or the slide takes the round only as it closes. On a bolt action the bolt, its frame of motion, its own magazine, and its clip guide move with it. On a break action the chambers move inside the barrels, whose hinge stays the template's. On a rolling block the block, its ejector, and its handle move with it. On a revolver the point is the cylinder's chamber in line with the barrel, and the crane (or the cylinder), the speedloader place, and the ejector's triggers move with it. On every kind the round load triggers, where a hand puts a loose round in, move with it too. |
| `firearm.points.well` | The magazine well: the node's place and direction become the well's, so a magazine goes in along the model's own well. Use it for a model whose well is not where the template's is. Without it the well moves with `action` and keeps the template's direction. A template with no well, such as a revolver, ignores it with a warning. |
| `firearm.points.wellEntry` | Format 4. Where the magazine's root is as it starts into the well: a magazine slides from it to the well, turned as the well all the way, so the line between the two is the well's path and their distance its length. The well's triggers, which catch a magazine at the mouth, turn and move with the path. For a template whose well puts a magazine in along a path, as the game's self-loading guns do. Without it the path is the template's. In a package of version 3 or less it is ignored with a warning. |
| `firearm.points.mainGrip`, `.foreGrip`, `.stock` | The template's grab point or stock point of that meaning. |
| `firearm.points.foreGrip2` to `.foreGrip9` | TubeKit 1.4.0. Each an extra hold of the template's fore grip at its node: the support hand takes the nearest hold, and the gun aims between the hands as with the first. Controls on the template's fore grip, such as a magazine release, stay on the first. Used only with `foreGrip`, else ignored with a warning. Not on a pistol's support hold, which goes with its main grip one to one: there it is left out with a warning. A hand shape of the template's fore grip shapes each extra hold too, unless a hand shape names the extra hold, such as `_HandguardGrab_foreGrip2`. An older TubeKit ignores these points with a warning. |
| `firearm.points["rail:<name>"]` | The template's attachment mount of that object name. |
| `firearm.rails` | Format 4. A list of rails of the gun's own, which the template does not have. See [Rails of a gun's own](#rails-of-a-guns-own). Default empty. |
| `firearm.slideTravel` | Meters, 0 or more: the drawn travel of the slide or carrier. The simulated travel stays the template's. A `selfLoading` or `pump` template only: another kind ignores it with a warning. |
| `firearm.recoilFactor` | A number above 0. |
| `firearm.inaccuracyMOA` | A number, 0 or more. |
| `firearm.shotSoundFrom` | A game gun's ID whose shot sound is used. For sound files of your own on any of the gun's sounds, its shot included, write a `sounds.json` with `"items": ["own:<id>"]` beside `items.json`: see [SOUNDS.md](SOUNDS.md). |
| `firearm.keepTags` | True copies the template's classification tags, so goals that ask for its action count this gun. Default false. |
| `firearm.calibers` | The calibers its chamber takes, a list of at least one: `template`, `own:<id>` for a caliber of the package's [definitions](#definitions), or a game caliber's ID or full content ID. Null for the template's. |
| `firearm.fits` | The magazine fits its well takes, a list of at least one: `template`, `own:<id>` for a fit of the package's definitions, or a game fit's ID or full content ID. Null for the template's. A bolt action's clip guide and a revolver's speedloader place take the same list. |
| `firearm.muzzleMounts` | Format 8. The mount types its muzzle takes, which decide the muzzle devices that go on: `template`, a game mount type's ID, such as `"MuzzleThreaded_Narrow"`, or its full content ID. Null for the template's. An empty list: no muzzle device goes on. See [Muzzle mounts](#muzzle-mounts). |
| `firearm.muzzleThreadLength` | Format 8. Meters, above 0 and at most 0.1: the length of each thread of the muzzle mount. Null for the template's, or 15.75 mm on a thread the template does not have. |
| `firearm.hands` | Format 8. Which hand works each control: an object of controls, each `both`, `left`, `right`, or `none`. A control left out or null works as the template's. Null for all of them the template's. See [Hands](#hands). |

The roles of each kind:

| Kind | Roles |
| --- | --- |
| `selfLoading`, `pump` | `frame`, `slide` (a pump's fore-end and carrier), `bolt`, `barrel`, `trigger`, `hammer`, `safety`, `selector`, `slideStop`, `magazineCatch`, `chargingHandle`, `dustCover`, `stock` (the part that folds, on a folding stock), `recoilSpring`, `extractor`, `actionLock` (the action lock's lever), `pump` (a pump that slides apart from the bolt, such as the SPAS-12's) |
| `boltAction` | `frame`, `bolt` (the part that slides), `boltHandle` (the handle, when it turns apart from the bolt), `trigger`, `hammer` (the cocking piece), `safety`, `magazineCatch`, `stock` |
| `breakAction` | `frame`, `barrel` (the barrels on their hinge), `latch` (the top lever), `ejector`, `trigger`, `hammer` (the first), `safety`, `stock` |
| `rollingBlock` | `frame`, `breechBlock`, `ejector`, `trigger`, `hammer`, `safety`, `stock` |
| `revolver` | `frame`, `cylinder` (it turns with every shot), `crane` (it swings the cylinder out), `latch`, `ejector` (the rod), `trigger`, `hammer`, `stock` |

A node bound to a moving part keeps its place against that part as it moves: under the barrels it breaks open with
them, under the cylinder it turns and swings out with it. A part of the template with no role, such as a coach gun's
second hammer, is bound by its object name with `part`.

Leave `pivot` off for a model built on the template's layout, and turn it on for a part of a model with a layout of its own, such as a converted gun, so a trigger or hammer turns where the model has it. Nodes that no binding names are drawn fixed to the frame. The gun's magazines and rounds in the VendO are the
template's, and the package's own magazines and rounds of the same fit and caliber.

A pistol on G17Gen3 with a frame, a slide, and a muzzle point:

```json
{
  "id": "Pistol",
  "kind": "firearm_from_template",
  "name": "Pistol",
  "mass": 0.68,
  "nodes": [
    { "name": "Frame", "mesh": 8, "materials": ["Polymer"],
      "colliders": [ { "shape": "box", "center": [0, -0.03, -0.01], "size": [0.03, 0.12, 0.18] } ] },
    { "name": "Slide", "mesh": 9, "materials": ["Steel"],
      "colliders": [ { "shape": "box", "center": [0, 0.035, 0], "size": [0.026, 0.03, 0.19] } ] },
    { "name": "Muzzle", "pos": [0, 0.03, 0.098] }
  ],
  "firearm": {
    "template": "G17Gen3",
    "parts": [ { "role": "frame", "node": "Frame" }, { "role": "slide", "node": "Slide" } ],
    "points": { "muzzle": "Muzzle" }
  },
  "vendo": { "related": ["Mag33", "Hot9"] }
}
```

A revolver on the Python, its cylinder, crane, and hammer drawn by nodes of the mod's own:

```json
{
  "id": "Revolver",
  "kind": "firearm_from_template",
  "name": "Revolver",
  "nodes": [
    { "name": "Frame", "mesh": 10, "materials": ["Steel"] },
    { "name": "Crane", "mesh": 11, "materials": ["Steel"] },
    { "name": "Cylinder", "mesh": 12, "materials": ["Steel"] },
    { "name": "Hammer", "mesh": 13, "materials": ["Steel"] }
  ],
  "firearm": {
    "template": "PythonRevolver",
    "parts": [
      { "role": "frame", "node": "Frame" },
      { "role": "crane", "node": "Crane" },
      { "role": "cylinder", "node": "Cylinder" },
      { "role": "hammer", "node": "Hammer" }
    ]
  }
}
```

The cylinder's node turns with the cylinder and swings out with the crane: bind the crane and the cylinder each to a node
of its own, the cylinder's not under the crane's.

#### Rails of a gun's own

A template's rail moves with a `rail:<name>` point. A gun whose template has no rail where the model has one, such as
a pistol on the M1911A1, gets one of its own: a rail-shaped attachment mount, built on the copy as a game gun's rail is,
which the game's lights, lasers, and sights go on and come off as on any rail.

| Field | Rule |
| --- | --- |
| `rails[].node` | Required. The node it sits on, one rail per node: the rail's middle is the node's origin, it runs along the node's +z, and attachments sit on its +y side, out of the rail. A rail under a gun has its node turned so +y points down. |
| `rails[].name` | The mount's object name, unique among the rails. Default the node's name. A template's mount of the same name keeps the rail out, with a warning: move the template's with `rail:<name>` instead. |
| `rails[].length` | Required. Meters along the rail, 0 or more, centered on the node. An attachment snaps every 10 mm, as on the game's rails. 0 is one place. |
| `rails[].type` | The mount type: a full content ID, such as `"extref://footlong.base/1913Rail"`, or `own:<id>`. Default the Picatinny rail. A type the game does not have keeps the rail out, with a warning. |

A rail on a node bound to a moving part, such as the slide, moves with it. The gun's body carries what is on its rails:
its mass counts toward the gun's, and the gun goes into the player's storage with it on. The rail is listed in the
gun's save component, so a save of the gun would write what is on it. Guns of these kinds are not saved in this version.

A pistol on the M1911A1 with a rail under its frame and a short one on its slide:

```json
{
  "id": "RailPistol",
  "kind": "firearm_from_template",
  "name": "Rail Pistol",
  "nodes": [
    { "name": "Frame", "mesh": 8, "materials": ["Polymer"] },
    { "name": "Slide", "mesh": 9, "materials": ["Steel"] },
    { "name": "UnderRail", "pos": [0, -0.025, 0.08], "rot": [0, 0, 1, 0] },
    { "name": "SlideRail", "parent": "Slide", "pos": [0, 0.045, 0.005] }
  ],
  "firearm": {
    "template": "M1911A1",
    "parts": [ { "role": "frame", "node": "Frame" }, { "role": "slide", "node": "Slide" } ],
    "rails": [ { "node": "UnderRail", "length": 0.04 }, { "name": "OpticRail", "node": "SlideRail", "length": 0.02 } ]
  }
}
```

#### Muzzle mounts

A gun takes the muzzle devices of the mount types its muzzle mount has. Left out, those are the template's: a Glock
takes what goes on the narrow thread, and a revolver has no muzzle mount and takes none. `firearm.muzzleMounts` names
the types itself:

- The game's muzzle mount types are the threads `MuzzleThreaded_Narrow`, `MuzzleThreaded_Medium`,
  `MuzzleThreaded_LargePistol`, `MountType_AKMuzzleThread`, `MountType_AK74MuzzleThread`,
  `MuzzleThreaded_Shotgun_12Gauge`, and `MuzzleThreaded_Shotgun_20Gauge`, and the quick-detach mounts
  `MountType_QDMuzzle_M16Birdcage`, `MountType_QDMuzzle_51T`, `MountType_QDMuzzle_KM4QD`, `MountType_QDMuzzle_SFQD`,
  `MountType_QDMuzzle_P90FlashHider`, and `MountType_P90MuzzleAdapter`. A content list names them with their shown
  names (`tubekit.py content`).
- A suppressor goes on a flash hider's own quick-detach mount, so a gun that takes the narrow thread takes the flash
  hiders and, on them, their suppressors. A thread-on suppressor goes on the thread itself.
- On a template with a muzzle mount, the mount gets the types. On one without, such as a revolver, a muzzle mount is
  built at the `muzzle` point, pointing along it, with the barrel's shot leaving from the muzzle of what is on it. A
  template with more than one barrel has the first one's muzzle changed, with a warning.
- A type the game does not have, or a rail type, is left out with a warning. TubeKit for Unity also warns of a type
  that is not one of the game's muzzle mount types.

A device on a muzzle mount works as on the game's guns: the shot leaves from its muzzle, it changes the sound and the
flash, and its mass counts toward the gun's.

#### Mount covers

A node of a gun with a `mountCover` is drawn or not by whether something is on a mount of the gun, such as a thread
protector that is gone while a muzzle device is on. The node and everything under it are drawn or not. Its colliders
stay.

| Field | Rule |
| --- | --- |
| `mountCover.mount` | `muzzle` for the gun's muzzle mount, or `rail:<name>` for the mount of that object name, the template's or a rail of the gun's own. Default `muzzle`. A mount the gun does not have leaves the node drawn, with a warning. |
| `mountCover.whileMounted` | `hide`: the node hides while something is on the mount, as a thread protector does. `show`: it shows only then, such as bare threads under a device. Default `hide`. |

A device mounted on another, such as a suppressor on a flash hider, leaves the muzzle mount taken by the flash hider,
so the mount counts as taken. A mount cover on any other kind of item is ignored with a warning.

A pistol on the HPoint380, which has no muzzle mount, that takes what goes on the narrow thread and the large pistol
thread, with a thread protector:

```json
{
  "id": "ThreadedPistol",
  "kind": "firearm_from_template",
  "name": "Threaded Pistol",
  "nodes": [
    { "name": "Frame", "mesh": 8, "materials": ["Polymer"] },
    { "name": "Slide", "mesh": 9, "materials": ["Steel"] },
    { "name": "Muzzle", "pos": [0, 0.03, 0.1] },
    { "name": "Protector", "pos": [0, 0.03, 0.105], "mesh": 10, "materials": ["Steel"], "mountCover": { "mount": "muzzle" } }
  ],
  "firearm": {
    "template": "HPoint380",
    "parts": [ { "role": "frame", "node": "Frame" }, { "role": "slide", "node": "Slide" } ],
    "points": { "muzzle": "Muzzle" },
    "muzzleMounts": ["MuzzleThreaded_Narrow", "MuzzleThreaded_LargePistol"]
  }
}
```

#### Hands

A game gun's controls that a hand works by a button, such as the magazine release, may each be limited to one hand.
`firearm.hands` sets this for a gun that is not ambidextrous, such as a pistol whose safety only a right thumb reaches.

The hand is the player's left or right hand that holds the gun where the control is worked from. That is the main
grip for most controls. So `right` means the control works while the right hand holds the gun. Held in the left hand,
the button does nothing for that control, and the hand shows no pose for it.

| Value | Rule |
| --- | --- |
| `both` | Either hand works it. |
| `left` | Only the left hand works it. |
| `right` | Only the right hand works it. |
| `none` | No hand works it by its button. |

| Control | What it is |
| --- | --- |
| `magazineRelease` | The magazine release. |
| `slideRelease` | Dropping the slide or bolt from its catch. |
| `slideLock` | Locking the slide or bolt back on its catch. |
| `carrierRelease` | Letting a pump gun's round carrier down from where it is held up, such as the SPAS-12's. |
| `safety` | A selector with a safe position and one way to fire, such as the M1911A1's thumb safety. |
| `selector` | Any other fire selector, such as the M4A1's. |
| `actionLock` | An action lock worked by a button, such as the SPAS-12's. |
| `cylinderRelease` | A revolver's cylinder release. |
| `ejector` | A revolver's ejector worked by a button. |
| `hammer` | A revolver's hammer cocked by a button. |

- A control left out, or null, works as the template's. The template sheet lists what each of its controls is set to.
- A template with more than one part for a control, such as a release on each side, keeps the parts that already
  allow the hand asked for, each for its own hand. Otherwise every part takes the value.
- A control the template does not have is not used, with a warning. A control TubeKit does not know is ignored with a
  warning.
- A hand shape or a hand pose is only a look. This setting is what decides which hand works a control. Racking the
  slide by hand, and taking a magazine out by hand where the template allows it, are not changed.

A pistol on the M1911A1 for the right hand, whose magazine release, slide stop, and safety only the right thumb works:

```json
{
  "id": "RightHandPistol",
  "kind": "firearm_from_template",
  "name": "Right Hand Pistol",
  "nodes": [
    { "name": "Frame", "mesh": 8, "materials": ["Polymer"] },
    { "name": "Slide", "mesh": 9, "materials": ["Steel"] }
  ],
  "firearm": {
    "template": "M1911A1",
    "parts": [ { "role": "frame", "node": "Frame" }, { "role": "slide", "node": "Slide" } ],
    "hands": { "magazineRelease": "right", "slideRelease": "right", "safety": "right" }
  }
}
```

#### A part's own motion

A node bound to a part moves exactly as the template's part moves. The M1911A1's thumb safety turns 11 degrees from
safe to fire, so a safety bound to it turns 11 degrees the same way, wherever the model's own safety should go.
`motion` gives a bound node its own motion instead: the game then moves the node, not the template's part, at each of
the control's positions.

| Field | Rule |
| --- | --- |
| `type` | Required. `rotation`: the node turns about one of its own axes, in degrees. `linear`: it moves along one of its own axes, in meters. |
| `axis` | Required. `x`, `y`, or `z`: the node's own axis. |
| `at` | Required. An object from a position of the role to the node's turn or move at it, measured from the node's own pose as modeled. A position left out is 0, the node's own pose. A turn is from -360 to 360 degrees, a move from -0.5 to 0.5 meters. |

The positions of each role:

| Role | Positions |
| --- | --- |
| `trigger` | `rest`, `pulled` (the trigger pulled through) |
| `hammer` | `down`, `back` (fully back. A hammer that rests cocked sits a little short of it, where the template's rests) |
| `safety` | `fire`, `safe` |
| `selector` | `safe`, `semi`, `burst`, `auto`. Each position of the template's selector takes the value of its kind |
| `slideStop` | `down`, `up` (up holds the slide open) |
| `magazineCatch` | `rest`, `pressed` |

- The node shows the position the gun is in from the start, before anyone touches the control. A gun that starts on
  safe shows its safety at `safe`.
- The game moves the node between the positions as it moves the template's part, at the same speed. It moves nothing
  else: the template's part stays still, hidden or not.
- `pivot` does not matter to a node with a motion of its own, since the node turns about its own origin.
- A motion on another role, or on a part bound by `part`, is ignored with a warning. So is a position the role does
  not have, such as `semi` on a trigger. A template that does not move the part leaves the node still, with a warning.
- A package with a motion sets `"version": 8`. In a package of version 7 or less it is ignored with a warning.

The template sheet lists how the game moves each of these parts of a template, under `firearm.motions`
([TEMPLATE_SHEET.md](TEMPLATE_SHEET.md#a-motion)).

A pistol on the M1911A1 whose safety turns 22 degrees about its own X axis from fire to safe, and whose trigger slides
9.6 mm back along its own Z axis when pulled:

```json
{
  "id": "OwnMotionPistol",
  "kind": "firearm_from_template",
  "name": "Own Motion Pistol",
  "nodes": [
    { "name": "Frame", "mesh": 8, "materials": ["Polymer"] },
    { "name": "Slide", "mesh": 9, "materials": ["Steel"] },
    { "name": "Safety", "mesh": 10, "materials": ["Steel"], "pos": [-0.012, 0.012, -0.03] },
    { "name": "Trigger", "mesh": 11, "materials": ["Steel"], "pos": [0, -0.01, 0.05] }
  ],
  "firearm": {
    "template": "M1911A1",
    "parts": [
      { "role": "frame", "node": "Frame" },
      { "role": "slide", "node": "Slide" },
      { "role": "safety", "node": "Safety", "pivot": true,
        "motion": { "type": "rotation", "axis": "x", "at": { "fire": 0, "safe": 22 } } },
      { "role": "trigger", "node": "Trigger", "pivot": true,
        "motion": { "type": "linear", "axis": "z", "at": { "rest": 0, "pulled": -0.0096 } } }
    ]
  }
}
```

### Definitions

A top-level list of calibers and magazine fits of the package's own, each a copy of one of the game's. A round has a
caliber of the package with `own:<id>` in `round.caliber`, and a magazine has a fit of the package with `own:<id>` in
`magazine.fit`. A magazine takes the caliber when `magazine.calibers` lists it, and a gun takes the caliber and the fit
when `firearm.calibers` and `firearm.fits` list them. Format 6 adds mount types of the package's own: an
attachment fits one with `own:<id>` in `attachment.mounts`, and a node's `mount` or a gun's `rails` has one with
`own:<id>` in its `type` (see [mount-type.md](recipes/mount-type.md)). A package with definitions sets `minReader` 2, and one
with a `mountType` sets it 6.

| Field | Rule |
| --- | --- |
| `kind` | Required. `caliber`, `magazineFit`, or `mountType` (format 6). |
| `id` | Required. Letters, digits, and underscores, unique among definitions. |
| `name` | Required. Text that is not empty. |
| `template` | Required. The game's caliber, magazine fit, or mount type that is copied, by its ID, such as `"RoundType_9x19mmParabellum"` for a caliber, `"RC_Magazine_GPistol_9mm_FullSize"` for a fit, or `"1913Rail"` for a mount type (its fit, a rail that slides and snaps, is copied), or by its full content ID. |
| `contentId` | A full content ID (`extref://...`) to keep from an earlier release. |

A definition that nothing in the package could use is named in a warning: a caliber that no round has or no gun lists
in `firearm.calibers`, a magazine fit that no magazine has or no gun lists in `firearm.fits`, and a mount type that no
attachment, mount, or rail of the package has.

A mod with its own cartridge: a caliber and a fit copied from the game's 9 mm, a round of the caliber, a magazine of
the fit that takes it, and a pistol that takes both and nothing else. It draws only Unity's built-in shapes, so it
needs no other file:

```json
{
  "format": "tubekit.items",
  "version": 2,
  "minReader": 2,
  "definitions": [
    { "kind": "caliber", "id": "Long9", "name": "9x21 Test", "template": "RoundType_9x19mmParabellum" },
    { "kind": "magazineFit", "id": "Long9Fit", "name": "9x21 Test Magazine", "template": "RC_Magazine_GPistol_9mm_FullSize" }
  ],
  "materials": [
    { "id": "Brass", "color": [0.78, 0.6, 0.3], "roughness": 0.3, "metal": 1 },
    { "id": "Polymer", "color": [0.08, 0.08, 0.09], "roughness": 0.7 },
    { "id": "Steel", "color": [0.3, 0.3, 0.32], "roughness": 0.4, "metal": 0.9 }
  ],
  "items": [
    {
      "id": "Long9Round",
      "kind": "round",
      "name": "9x21 Test",
      "nodes": [
        { "name": "Cartridge", "primitive": "capsule", "materials": ["Brass"],
          "pos": [0, 0, 0.0145], "rot": [0.7071068, 0, 0, 0.7071068], "scale": [0.0099, 0.0145, 0.0099] }
      ],
      "round": { "template": "Round_9x19mm_FMJ_115gr", "caliber": "own:Long9" }
    },
    {
      "id": "Long9Mag",
      "kind": "magazine",
      "name": "9x21 Test Magazine",
      "nodes": [
        { "name": "Body", "primitive": "cube", "materials": ["Polymer"],
          "pos": [0, -0.031, 0.001], "scale": [0.024, 0.124, 0.034] }
      ],
      "magazine": {
        "template": "GPistol_9mm_17rd_Magazine",
        "fit": "own:Long9Fit",
        "calibers": ["own:Long9"]
      }
    },
    {
      "id": "Long9Pistol",
      "kind": "firearm_from_template",
      "name": "9x21 Test Pistol",
      "nodes": [
        { "name": "Slide", "primitive": "cube", "materials": ["Steel"],
          "pos": [0, 0.0082, 0.092], "scale": [0.0255, 0.035, 0.184] }
      ],
      "firearm": {
        "template": "G17Gen3",
        "parts": [ { "role": "slide", "node": "Slide" } ],
        "hideTemplate": "bound",
        "calibers": ["own:Long9"],
        "fits": ["own:Long9Fit"]
      },
      "vendo": { "related": ["Long9Mag", "Long9Round"] }
    }
  ]
}
```

## Hand shapes

A hand shape says how one hand sits and closes on one grab point, in the main shape or in one state the item's scripts
blend in. The game holds a grab point's shapes as a main shape and a list of alternates, each alternate with a blend ID
such as `TRIGGER_PRESS` or `MAGRELEASE_TOUCH` that the item's own scripts set from 0 to 1. The package names a shape by
its grab point and by `main` or a blend ID. It holds only what the author changed, never a game shape or a bone length.
When an item is built, each shaped grab point gets copies of the game's shapes with the changes made, for both hands.

- **On a prop or an attachment** a shape names one of the item's own grab points by its `name`. Its game shapes are
  those of the game item's grab point it copies (`copyFrom`, `copyPoint`).
- **On a round, a magazine, or a gun made from a template** a shape names one of the template's grab points by its
  object's name, such as `"_MainGrip"`, or by its path under the item's root, such as
  `"G17Gen3_Slide/_SlideGrab_RearPalm"`. A grab point on the item's root object, as a round has, is `"(root)"`. A
  template sheet lists the objects, and a hand sheet lists the grab points with their blend IDs.
- **A grab point or blend ID the item does not have** is skipped with one warning that names it. On a prop or an
  attachment the reader knows the grab points, and warns when the package is read. On a template kind the game does,
  when the item is built.
- **Every built item's grab points have blend settings of their own**, shaped or not, so a blend set on one copy of an
  item never moves another copy or the game's own item.

| Field | Rule |
| --- | --- |
| `grabPoint` | Required. The grab point's name, or for a template kind its object's name or path. |
| `shape` | `main`, or a blend ID of the grab point's alternates: letters, digits, `_`, `.`, and `-`. Default `main`. A blend ID shapes every alternate of that ID on the grab point. One shape per grab point and `shape`. |
| `left`, `right` | The hand's changes, or null. At least one of the two. |

A hand:

| Field | Rule |
| --- | --- |
| `base` | `game`: the shape the grab point has from the game (for an alternate, that alternate's shape). `rest`: the game's rest shape, the open hand, for a shape made from nothing. Default `game`. |
| `joints` | An object from a joint's name to its change, a rotation. Only the joints the author changed. The wrist is not one of them. Default none. |
| `wrist` | The wrist's change, `{ "move": [x, y, z], "turn": [x, y, z, w] }`, each in the grab point's frame and each optional. Null or missing: the wrist stays where the base has it. |

### The change

A change is what the author turned and moved, the same numbers whatever the base's own numbers are:

- **A joint:** drawn rotation = base rotation * change. The change turns the joint in its own frame, after the base's
  rotation, so a bend about the joint's hinge stays a bend about that hinge on any base. In a finger's or the thumb's
  own frame, x is the bend (a positive turn closes it), y the spread, and z the twist. A joint's place, the bone's
  length, is always the base's.
- **The wrist:** drawn place = base place + `move`, and drawn rotation = `turn` * base rotation. The wrist's place and
  rotation are in the grab point's frame, and so are the move and the turn. The turn is about the wrist's own place.
- A rotation is a quaternion `[x, y, z, w]` in Unity's space, of length 1 within 0.01. `*` is Unity's quaternion product,
  `a * b` in C#: `b` first, then `a`.
- A joint left out, and a wrist with no `move` or `turn`, is the base's.

To find a change from a hand the author shaped: change = inverse(base rotation) * drawn rotation, `move` = drawn place
- base place, and `turn` = drawn rotation * inverse(base rotation). TubeKit for Unity does this. Its rule is
`HandChange` in `src\Items\Backend\Hands\HandChange.cs`, and `tubekit_py.itempkg` has the same as `hand_joint`,
`hand_joint_change`, `hand_wrist`, and `hand_wrist_change`.

### Alternates follow the main shape

An alternate with no hand of its own in the package follows the main shape: per hand, the alternate's game shape with the
main shape's changes. So reshaping the grip once carries through the trigger, the magazine release, and every other
state. In full, for each grab point and each hand:

- **The main shape:** with a `main` hand in the package, its base with its changes. Else the game's main shape.
- **An alternate** with a hand of its own in the package: its base with its own changes, and nothing of the main
  shape's. A hand with only `"base": "game"` keeps the game's alternate and does not follow.
- **An alternate** with no hand of its own, when the `main` hand's base is `game`: the alternate's game shape with the
  main hand's changes, joints and wrist.
- **An alternate** with no hand of its own, when the `main` hand's base is `rest` or there is no `main` hand: the game's
  alternate. Give a hand made from nothing the alternates it needs.

The game blends an alternate into the main shape only on the fingers its blend settings name, so a change of a finger
an alternate does not name shows only in the main shape.

### The joints

A joint is named by TubeKit's own names, in the game's joint order. Each joint's place and rotation are relative to its
parent. The wrist's are relative to the grab point. The thumb has four joints and each finger five, the tip last.

| Joint | Parent | Joint | Parent |
| --- | --- | --- | --- |
| `palm` | `wrist` | `wrist` | the grab point |
| `thumb1` | `wrist` | `thumb2`, `thumb3`, `thumb4` | the one before |
| `index1` | `wrist` | `index2` to `index5` | the one before |
| `middle1` | `wrist` | `middle2` to `middle5` | the one before |
| `ring1` | `wrist` | `ring2` to `ring5` | the one before |
| `little1` | `wrist` | `little2` to `little5` | the one before |

### Examples

A canteen whose neck grip copies the juice glass's hold: the right hand's index finger closed 12 degrees and its
middle finger 8 degrees, the wrist moved 4 mm and turned 5 degrees, and the left hand made from the rest shape with its
thumb spread 15 degrees. The trigger state, if the
copied hold has one, follows the right hand's changes.

```json
{
  "id": "Canteen",
  "kind": "prop",
  "name": "Canteen",
  "nodes": [ { "name": "Body", "primitive": "cylinder", "materials": ["Canvas"], "scale": [0.09, 0.1, 0.09] } ],
  "grab": { "points": [ { "name": "Neck", "node": "Body", "copyFrom": "LootItem_JuiceGlass", "pos": [0, 0.08, 0] } ] },
  "handShapes": [
    { "grabPoint": "Neck",
      "right": { "joints": { "index2": [0.1045285, 0, 0, 0.9945219], "middle2": [0.0697565, 0, 0, 0.9975641] },
                 "wrist": { "move": [0, 0.004, 0], "turn": [0.0436194, 0, 0, 0.9990482] } },
      "left": { "base": "rest", "joints": { "thumb2": [0, 0.1305262, 0, 0.9914449] } } }
  ]
}
```

A pistol on G17Gen3: the main grip's ring and little fingers closed 10 degrees more in the main shape, which every
alternate of the grip follows, the trigger state's index finger bent 18 degrees more of its own, and the left hand's
grip on the slide kept as the game's.

```json
{
  "id": "ShapedPistol",
  "kind": "firearm_from_template",
  "name": "Shaped Pistol",
  "nodes": [ { "name": "Slide", "primitive": "cube", "materials": ["Steel"], "pos": [0, 0.0082, 0.092], "scale": [0.0255, 0.035, 0.184] } ],
  "firearm": { "template": "G17Gen3", "parts": [ { "role": "slide", "node": "Slide" } ], "hideTemplate": "bound" },
  "handShapes": [
    { "grabPoint": "_MainGrip",
      "right": { "joints": { "ring2": [0.0871557, 0, 0, 0.9961947], "little2": [0.0871557, 0, 0, 0.9961947] } } },
    { "grabPoint": "_MainGrip", "shape": "TRIGGER_PRESS",
      "right": { "joints": { "index2": [0.1564345, 0, 0, 0.9876883] } } }
  ]
}
```

### Mistakes in hand shapes

A mistake in a hand shape skips the item, as any mistake in an item does, such as
`handShapes[0].right.joints.IndexProximal: is not a joint's name: palm, thumb1 to thumb4, index1 to index5, middle1 to
middle5, ring1 to ring5, or little1 to little5.` A shape for a grab point the item does not have is ignored with a
warning, and the item is read.

## Gloves

A glove is a skin: a game glove, its **template**, drawn with the package's own maps. The hand mesh, its bones, its
grip sounds, and how it is worn are the template's. The package brings the look.

- **Worn** from the wrist menu's glove slots, as the game's gloves are. One glove in either slot dresses both hands.
  Two gloves, one in each slot, dress each hand with its own. The Hub's mirror and the wrist menu show it too.
- **One texture for both hands.** The left and the right hand are mirror images on one UV layout, so text in the
  texture reads mirrored on one hand.
- **The base map is the whole color.** The game's colorway gloves (`Gloves_Camo_1` to `Gloves_Utility_8`) take their
  colors from a tint map of their own over a blank base map. A skin turns that tint map off, so on a colorway glove the
  skin replaces its colors entirely, as on the named gloves (`Tactical Gloves` and the others), which have none.
- **The UV layout** is the template's. `tubekit.py hands --gloves <ID>` reads the glove's mesh from the author's own
  game into the hand sheet, and TubeKit for Unity draws its layout as wire lines (see [UNITY.md](UNITY.md)). Paint the
  texture on that layout. A texture painted over the game's own glove texture is the game's art, and may not be shipped.
- **The pickup object**, which the VendO spawns and the player puts on the wrist, is the template's as it is. Nodes
  that draw replace its look, and nodes with colliders its colliders.
- **The VendO** lists a glove in the game's Gloves folder unless `vendo.folders` names another, and draws its picture
  from the worn gloves with their skin.
- **Saves.** The game's own save files never hold a mod glove. A worn mod glove is put on again at every level change
  and after a restart, from a file of TubeKit's own per profile, `TubeKit\Saves\SaveData\Profile<N>\tubekit\Gloves.json`
  in the game's data folder. A glove whose mod is gone leaves the hand bare, with no error, and comes back with its mod.
- **A glove needs `"version": 7`.** In a package of version 6 or less it is skipped.

| Field | Rule |
| --- | --- |
| `gloves.template` | Required. A game glove's ID, such as `"Gloves_Tactical_1"`. Its material must be on the game's standard shader, `Shader Graphs/Footlong Standard`, as every glove's is but Wireframe Hands'. |
| `gloves.material` | Required. An object: the maps and values that replace the template's. |
| `gloves.material.base` | Required. The color map, a `.f45t` file of the package, drawn on the template's UV layout. |
| `gloves.material.normal` | A normal map in the game's layout (y in RGB, x in alpha), a linear `.f45t`. Default the template's. |
| `gloves.material.packed` | A packed map, occlusion in red, roughness in green, and metal in blue, a linear `.f45t`. Default the template's. |
| `gloves.material.color` | The tint, 3 or 4 numbers from 0 to 1: the base map is multiplied by it. Default the template's, which is white on every game glove but `Shooting Gloves` (0.906 gray). |
| `gloves.material.normalScale` | The normal map's strength. Default the template's. |

The other fields of a format 1 material, `emissionMap`, `roughness`, `metal`, `emission`, `cutout`, `twoSided`,
`blend`, `tiling`, and `offset`, are ignored with a warning: a glove keeps its template's. Of an item's own fields a
glove uses `id`, `contentId`, `kind`, `name`, `mass` (the pickup object's), `nodes`, `sounds`, `vendo`, `hub`, and
`handShapes` (the pickup object's grab points), and ignores the rest with a warning, as every kind made from a template.

Work gloves of a grid texture of the package's own, with a softer normal map:

```json
{
  "id": "GridGloves",
  "kind": "gloves",
  "name": "Grid Gloves",
  "gloves": {
    "template": "Gloves_Tactical_1",
    "material": { "base": "tex/grid_gloves.f45t", "normal": "tex/grid_gloves_n.f45t", "normalScale": 0.8 }
  },
  "vendo": { "description": "Work gloves with a grid of four colors." }
}
```

### Mistakes in a glove

A mistake skips the glove, as any mistake in an item does, such as `gloves.material.base: is required.`,
`gloves.material.normal: the file tex/grid_gloves_n.f45t is missing.`, `gloves.material.base: must be a .f45t file.`,
or `gloves.material.color: must be numbers from 0 to 1.`

When the game's content is up, the template is checked, and a glove that cannot be made is unavailable, with one line
in the mod's log, `<id> (gloves on <template>) is unavailable: <why>.`, where the reason is one of:

- `the game has no item <template>. Name a game item's ID as the template`
- `<template> is not a glove item. Choose a game glove, such as Gloves_Tactical_1, as the template`
- `the material of <template> is on the shader <shader>, not the game's standard shader (Shader Graphs/Footlong
  Standard), so a skin cannot replace its maps. Choose another game glove as the template`

A map of the wrong kind is drawn as it is, with one warning that says what to fix, such as `gloves.material.base:
tex/grid_gloves.f45t is a linear map, such as a normal or packed map, and the base map is a color map. Export it as a
color texture.`

## A melee weapon

A melee weapon is made from a game melee item, its **template**: a knife, an axe, a hammer, a crowbar, a pipe wrench, a
nightstick, or brass knuckles. The copy keeps the template's swing, cut, stab, throw, hold, and sounds. The package
brings the look, where each blade cuts, and a few numbers.

- **The template** is a game item with a `MeleeWeapon` on its root. The enemies' weapons (`SosigMelee_*`) and the
  bayonets, which are attachments as well, cannot be templates. The game content list marks the melee items it can.
- **Its blades.** A template has its blades in an order, which its template sheet lists by `index`. A blade cuts and
  stabs from its frame: its origin, along its own axes, for its length. A blade the package leaves out keeps the
  template's frame and numbers, so a model of the template's size needs no binding at all.
- **Its colliders.** With the template's colliders the item is as solid as the template, and its blades cut with the
  template's colliders, so the model keeps about the template's shape. With the colliders from its nodes, each blade
  names the node whose colliders it cuts with, with those of the nodes under it, and the blunt parts take every other
  node collider.
- **Its hold.** The template's grab points stay where they are, or move together with `points.grip`. Brass knuckles
  have their grab point on their root: hand shapes say how they are held.
- The definition's handedness, type, and damage type are the template's.

| Field | Rule |
| --- | --- |
| `melee.template` | Required. The game melee item, by ID. |
| `melee.hideTemplate` | `all` (the template's renderers are hidden) or `none`. Default `all` when a node draws, else `none`. |
| `melee.colliders` | `template` or `nodes`. Default `nodes` when a node has a collider, else `template`. |
| `melee.blades` | A list, each one of the template's blades. |
| `melee.blades[].index` | Required. The template's blade, as its sheet numbers it, from 0. A blade the template does not have is ignored with a warning. |
| `melee.blades[].node` | The node whose place and turn are the blade's frame. Null for the template's. |
| `melee.blades[].length`, `melee.blades[].width` | Meters, above 0. Null for the template's. |
| `melee.blades[].sharpness` | 0 or more. Null for the template's. |
| `melee.blades[].colliders` | The node whose colliders, and those of the nodes under it, the blade cuts with. Required with `colliders` `nodes`, ignored with a warning otherwise. |
| `melee.bluntDamage` | The blunt damage multiplier, 0 or more. Null for the template's. |
| `melee.points.grip` | A node: the template's grab points move together so the first one sits there. Null for the template's. |

A knife with a longer blade of its own:

```json
{
  "id": "Bowie",
  "kind": "melee",
  "name": "Bowie Knife",
  "nodes": [
    { "name": "Handle", "mesh": 0, "materials": ["Wood"], "colliders": [{ "shape": "box", "size": [0.025, 0.03, 0.12] }] },
    { "name": "Blade", "pos": [0, 0, 0.04] },
    { "name": "Steel", "parent": "Blade", "mesh": 1, "materials": ["Steel"], "colliders": [{ "shape": "box", "center": [0, 0, 0.1], "size": [0.004, 0.035, 0.2] }] }
  ],
  "melee": {
    "template": "KitchenKnife",
    "blades": [{ "index": 0, "node": "Blade", "length": 0.2, "colliders": "Steel" }]
  },
  "vendo": { "description": "A long knife." }
}
```

### Mistakes in a melee weapon

A mistake skips the item, such as `melee.template: is required.`, `melee.blades[0].colliders: is required while the
item takes its colliders from its nodes: name the node with the blade's colliders.`, or
`melee.blades[1].index: another blade already has the index 0.`

When the game's content is up, the template is checked, and a melee weapon that cannot be made is unavailable, with one
line in the mod's log, `<id> (melee weapon on <template>) is unavailable: <why>.`, where the reason is one of:

- `the game has no item <template>. Name a game item's ID as the template`
- `<template> is an enemy's weapon, which a player cannot hold. Choose a melee item from the VendO, such as KitchenKnife`
- `the template <template> has no MeleeWeapon on its root, so it is not a melee item`
- `the template <template> is also an attachment (a bayonet), which this TubeKit version does not make`

## A muzzle device

A muzzle device is made from a game muzzle device, its **template**: a flash hider, a brake, a suppressor, or one of
the rail adapters. The copy keeps the template's thread, how it screws on and comes off, its suppression, and its
mounts. The package brings the look, where the shot leaves, a few numbers, and rails of its own.

- **The template** is a game item with a muzzle device definition. The thread protector cannot be one: a gun's
  [mount cover](#mount-covers) does that. The game content list marks the muzzle devices it can.
- **It threads on where the template does.** Its root is the end of the thread: build the model on the template's
  layout, as its sheet draws it. Its thread's mount types and its bore are the template's, so it goes on every gun
  whose muzzle takes the template, game guns and guns of mods alike, and the VendO lists it with them. A gun's
  thread protector hides while it is on.
- **Its muzzle** is where the shot and the flash leave while it is on a gun. `points.muzzle` moves it.
- **Its mounts.** The template's own, such as a rail adapter's rail or a flash hider's mount for a suppressor, move
  with `points["rail:<name>"]`. A node's `mount` adds a rail of the device's own, where attachments go. A mount of a
  muzzle thread type is left out with a warning: a device makes no thread of its own.
- **One look on every gun.** A template that draws another mesh on another gun draws the package's model on all of
  them.

| Field | Rule |
| --- | --- |
| `muzzleDevice.template` | Required. The game muzzle device, by ID. |
| `muzzleDevice.hideTemplate` | `all` (the template's renderers are hidden) or `none`. Default `all` when a node draws, else `none`. |
| `muzzleDevice.colliders` | `template` or `nodes`. Default `nodes` when a node has a collider, else `template`. |
| `muzzleDevice.points.muzzle` | A node: where the shot and the flash leave. Null for the template's. |
| `muzzleDevice.points["rail:<name>"]` | A node: the template's mount of that object name moves there. |
| `muzzleDevice.suppressed` | True or false: whether it is a suppressor. Null for the template's. |
| `muzzleDevice.flashSuppression`, `muzzleDevice.smokeSuppression` | From 0 to 1: how much of the flash and of the smoke it takes away. Null for the template's. |
| `muzzleDevice.inaccuracyMOA` | 0 or more: the inaccuracy it adds. Null for the template's. |

The other numbers of a muzzle device, its velocity, gas, recoil, and choke, are the template's.

A longer flash hider with a short rail on top:

```json
{
  "id": "LongHider",
  "kind": "muzzleDevice",
  "name": "Long Flash Hider",
  "nodes": [
    { "name": "Body", "mesh": 0, "materials": ["Steel"] },
    { "name": "Muzzle", "pos": [0, 0, 0.06] },
    { "name": "TopRail", "pos": [0, 0.013, 0.03], "mount": { "length": 0.03 } }
  ],
  "muzzleDevice": {
    "template": "MuzzleDevice_A2FlashHider",
    "points": { "muzzle": "Muzzle" },
    "flashSuppression": 0.9
  },
  "vendo": { "description": "A longer flash hider with a rail." }
}
```

### Mistakes in a muzzle device

A mistake skips the item, such as `muzzleDevice.template: is required.`, `muzzleDevice.flashSuppression: must be from
0 to 1.`, or `muzzleDevice.points.muzzle: no node of the item is named Tip.`

When the game's content is up, the template is checked, and a muzzle device that cannot be made is unavailable, with
one line in the mod's log, `<id> (muzzle device on <template>) is unavailable: <why>.`, where the reason is one of:

- `the game has no item <template>. Name a game item's ID as the template`
- `<template> is not a muzzle device. Choose a game muzzle device, such as MuzzleDevice_A2FlashHider`
- `<template> is a thread protector, which a gun's mount cover makes. Choose a flash hider, a brake, a suppressor, or a rail adapter`

## Skins

A skin changes how a game item looks. It is not an item of its own: every copy of each item it names draws with it,
the one from the VendO, the one found in the Facility, and the one a save brings back. The item's mesh, its UV layout,
and everything it does stay the game's. The package brings the look.

- **By the game's material names.** A skin names some of the item's materials, such as `"G17Gen3"`, and changes their
  maps and values. A material it does not name stays the game's. TubeKit for Unity reads an item's materials and their
  names from the author's own game (see [UNITY.md](UNITY.md)).
- **Overlay is the default.** In `overlay` mode the skin's base map is laid over the game's base map by its alpha:
  where it is clear the game's texture shows, where it is solid the skin's color does. A skin then holds only its
  author's own paint. In `replace` mode the skin's base map takes the game's place. A base map made from the game's own
  texture is the game's art, and may not be shipped.
- **For one item, not for a texture.** Some items share their textures, such as G17Gen3, G22Gen3, and G31Gen3. A skin
  for `G17Gen3` changes G17Gen3 only. To skin them all, name them all in `items`.
- **Enemies' guns are other items.** An enemy's gun is an item of its own, such as `SosigGun_M9`, so a skin for a
  player's gun does not show on it.
- **The player chooses.** With one skin for an item installed, the item has it. With several, the player picks one,
  or `Default`, the game's own look, on the `Skins` page of the wrist menu's RETUBED tab. The choice is kept in TubeKit's own settings,
  `BepInEx\config\retubed.tubekit.cfg`, not in a save.
- **Nothing is saved.** The game's saves never name a skin. With the mod gone, the item is the game's again.
- **What it costs.** A skin that replaces maps adds only its own textures. An overlay makes one new base map for each
  game base map it covers, uncompressed, when the first copy of the item spawns: about 21 MB for a 2048 x 2048 map. At
  each level change and each change of choice, what no item draws with any more is freed.
- **A skin needs `"version": 8`.** In a package of version 7 or less, `skins` is ignored with a warning.

| Field | Rule |
| --- | --- |
| `id` | Required. Letters, digits, and underscores, unique among the package's skins. |
| `name` | Required. Text: what the player sees on the Skins page. |
| `items` | Required. A list of one or more game items by ID, such as `"G17Gen3"`, or by full content ID. Items that share a UV layout can share a skin. |
| `materials` | Required. A list of one or more entries, each naming one of the item's materials. |
| `materials[].material` | Required. The game's name of the material, such as `"G17Gen3"`. Once in a skin. |
| `materials[].mode` | `overlay` or `replace`. Default `overlay`. It says what `base` does. |
| `materials[].base` | A color map, a `.f45t` file of the package, on the item's UV layout. In `overlay` mode it is laid over the game's base map by its alpha, and in `replace` mode it is the base map. Default the game's. |
| `materials[].normal` | A normal map in the game's layout (y in RGB, x in alpha), a linear `.f45t`. Default the game's. |
| `materials[].packed` | A packed map, occlusion in red, roughness in green, and metal in blue, a linear `.f45t`. Used only in `replace` mode. Default the game's. |
| `materials[].color` | The tint, 3 or 4 numbers from 0 to 1: the base map is multiplied by it. Default the game's. |
| `materials[].normalScale` | The normal map's strength. Default the game's. |

An entry gives at least one of `base`, `normal`, `packed`, `color`, and `normalScale`. An entry with only `color` tints
the material, also one that has no base map at all, which a skin can only tint.

A package of skins alone has an empty `items` list. A Glock 17 with a stripe painted over the game's texture, and its
striker tinted red:

```json
{
  "format": "tubekit.items",
  "version": 8,
  "items": [],
  "skins": [
    {
      "id": "RedStripe",
      "name": "Red Stripe",
      "items": ["G17Gen3"],
      "materials": [
        { "material": "G17Gen3", "base": "tex/red_stripe.f45t" },
        { "material": "FootlongStandard_Metal_Black", "color": [0.8, 0.2, 0.2] }
      ]
    }
  ]
}
```

### Mistakes in a skin

A mistake skips the skin, and the rest of the package loads, such as `items: must name at least one game item.`,
`materials[0]: must give at least one of base, normal, packed, color, and normalScale.`, `materials[0].base: the file
tex/red_stripe.f45t is missing.`, or `materials[1].mode: must be one of overlay or replace.` A skipped skin is one line
in the mod's log, `Item package <folder>: skin <id> skipped: <why>`.

A `packed` map in `overlay` mode is ignored with a warning, and the skin is read.

When the game's content is up, each item of each skin is looked for in the game, and when the item's first copy spawns,
each material the skin names is looked for on it. A skin that cannot be put on an item is left out on that item, and
the next skin is used there, with one line in the mod's log, `Skin <id> is left out on <item>: <why>.`, where the reason
is one of:

- `the game has no item <item>. Name a game item's ID, such as G17Gen3`
- `<item> is a mod's item. A skin is for the game's own items`
- `<item> has no material <material>. Its materials: <names>`
- `the material <material> of <item> is on the shader <shader>, not the game's standard shader (Shader Graphs/Footlong
  Standard), so a skin cannot change its maps`
- `the material <material> of <item> has no base map, so a skin can only tint it. Give it only a color`

A map of the wrong kind is drawn as it is, with one warning that says what to fix, as a glove's.

## Game parts

A node of any item may draw a part of a game item in place of a mesh of its own: a slide, a sight, a whole magazine.
The package holds only the reference. The game supplies the meshes and materials when it runs, so nothing of the game
is in the mod.

- **What comes.** The part's drawing objects, its meshes and their materials, the game's own, in the pose the item's
  prefab has them under the part. The part's own place in the prefab is ignored: the node's transform places it. None
  of the game item's scripts come, and nothing moves.
- **Colliders.** With `colliders` true, the part's plain colliders come too: boxes, spheres, capsules, and mesh
  colliders, a mesh collider made convex. Default false: the node's own `colliders` are the item's. An item made from a
  template takes its colliders from its nodes or its template, never from a game part.
- **Kept loaded.** The game item a part comes from stays loaded from the first build of the mod's item to the end of
  the session, so the part keeps its meshes and materials whatever the game unloads.
- **Skinned meshes are left out.** A part's skinned mesh is not drawn, with one warning.
- **The game's look.** A skin the player chose for the game item does not show on its part in a mod's item.
- **A game part needs `minReader` 8.** See [Versions](#versions).

| Field | Rule |
| --- | --- |
| `gamePart.item` | Required. A game item by ID, such as `"G17Gen3"`, or by full content ID. |
| `gamePart.part` | The path of an object below the item's root, with forward slashes, such as `"G17Gen3_Slide"`. Empty or left out: the whole item. |
| `gamePart.colliders` | True or false. Default false. |

A node with a game part has no `mesh`, `primitive`, or `materials`: its `materials` are ignored with a warning.

A box with the slide of a Glock 17 on top. The rest of the package is as any prop's:

```json
{
  "id": "SlideOnABox",
  "kind": "prop",
  "name": "Slide on a Box",
  "nodes": [
    { "name": "Box", "primitive": "cube", "materials": ["Gray"], "scale": [0.1, 0.04, 0.2],
      "colliders": [ { "shape": "box", "size": [0.1, 0.04, 0.2] } ] },
    { "name": "Slide", "pos": [0, 0.04, 0], "gamePart": { "item": "G17Gen3", "part": "G17Gen3_Slide" } }
  ]
}
```

### Mistakes in a game part

A mistake in the field skips the item, such as `nodes[1].gamePart.item: is required.` or `nodes[1].gamePart: a node
draws a mesh of its own, a primitive, or a game part, only one.`

When the item is built, the part is looked for in the game. A part that cannot be drawn is left out, the item is built
without it, and one line goes to the mod's log, `Item <id>: the game part of node <node> is left out: <why>.`, where the
reason is one of:

- `the game has no item <item>. Name a game item's ID, such as G17Gen3`
- `<item> has no object <part>. Its objects that draw: <paths>`
- `the part <part> of <item> draws nothing`

## The Hub and the Facility

An item without a `hub` part is in the sandbox VendOs only, free there as every item is. With one, it is also sold in
the Hub's VendO and in the VendOs of Facility runs, at its price, from its unlock level, and on a chip in the Facility
levels it names. In the sandbox it stays free.

Every kind can be sold: rounds, magazines, guns, and gloves made from a game item, and props and attachments. A glove's
price left out is its template's: the game's gloves have one from game build v200609, and none before it, so there each
resource left out is 0. A prop or an
attachment has no template to take a price from, so its `hub` part needs `price` with at least one of `meat`,
`mustard`, and `metal`, and each one it leaves out is 0. The item needs its `vendo` part, since the VendO lists it
from there.

The `hub` part works only while the player's TubeKit keeps mod items in saves (**Mod Items in Hub and Facility** on
the **TubeKit** page of the wrist menu's **RETUBED** tab, or `[Saves] ModItemsInVault = true` in
`BepInEx\config\retubed.tubekit.cfg`, from the next start of the game). With that off the item stays sandbox only, a round, magazine, or gun costs
its template's price, a prop or an attachment has no price, and one line in the mod's log says why. Without the
setting a player could pay for an item a restart takes away.

| Field | Rule |
| --- | --- |
| `hub.price.meat`, `hub.price.mustard`, `hub.price.metal` | Whole numbers from 0 to 30000. Each one left out is the template's, or 0 on a prop or an attachment, which needs at least one. 0, 0, 0 is free. Above 5000 is more than a Facility VendO holds: a warning, and the item can be bought only in the Hub. |
| `hub.unlockLevel` | A whole number from 1 to 30: the player level from which the Hub's VendO and the Facility's VendOs list and sell the item. 1 is from the start, for every player. Left out: no level unlock. |
| `hub.chip.levels` | A list of Facility levels by asset name, such as `"FLevel_Bunker2_Offices"`, or by full content ID, or `["all"]` for every campaign level with a VendO. Left out or empty: no chip. |
| `hub.chip.chance` | A number above 0 and at most 1: the chance that one VendO of a named level carries the item. Default 0.25. |

The campaign's levels: `FLevel_Bunker1_UpperReach` and `FLevel_Bunker1_InfectedReach` (stage 1, one VendO, the second
can take the first's place), `FLevel_Bunker2_Offices` (two or three VendOs), `FLevel_Bunker3_Warehouses` (two or three
in each of two parts), `FLevel_Bunker4_Habs` (one or two), `FLevel_Bunker5_Stilts` (one to three), and
`FLevel_Bunker6_Bridge`, which has no VendO. In code they are the constants of `FacilityLevels`.

A magazine at 60 Meat, 15 Mustard, and 70 Metal from level 6, and on a chip in three of ten VendOs of the first two
stages:

```json
{
  "id": "Hot9Mag",
  "kind": "magazine",
  "name": "Hot 9 Magazine",
  "nodes": [{ "name": "Body", "primitive": "cube", "materials": ["Gray"], "scale": [0.024, 0.124, 0.034] }],
  "magazine": { "template": "GPistol_9mm_17rd_Magazine" },
  "vendo": { "folders": ["item:GPistol_9mm_17rd_Magazine"] },
  "hub": {
    "price": { "meat": 60, "mustard": 15, "metal": 70 },
    "unlockLevel": 6,
    "chip": { "levels": ["FLevel_Bunker1_UpperReach", "FLevel_Bunker1_InfectedReach", "FLevel_Bunker2_Offices"], "chance": 0.3 }
  }
}
```

A rail light at 90 Meat, 150 Mustard, and 60 Metal from level 5, and on a chip in half the VendOs of Offices. The
fields the example leaves out are those of [An attachment](#an-attachment):

```json
{
  "id": "WorkLight",
  "kind": "attachment",
  "name": "Work Light",
  "mass": 0.12,
  "nodes": [
    { "name": "Hull", "colliders": [ { "shape": "box", "center": [0, 0.016, 0], "size": [0.032, 0.032, 0.11] } ] },
    { "name": "Body", "primitive": "cylinder", "materials": ["Gray"], "pos": [0, 0.016, 0], "rot": [0.70711, 0, 0, 0.70711], "scale": [0.03, 0.05, 0.03] },
    { "name": "RailPoint", "role": "attachPoint" }
  ],
  "grab": { "points": [ { "node": "Hull", "copyFrom": "Laser_Nstar" } ] },
  "attachment": { "kind": "laserlight", "railFootprint": [-0.04, 0.04] },
  "vendo": { "type": "attachment", "folders": ["item:Laser_Nstar"] },
  "hub": {
    "price": { "meat": 90, "mustard": 150, "metal": 60 },
    "unlockLevel": 5,
    "chip": { "levels": ["FLevel_Bunker2_Offices"], "chance": 0.5 }
  }
}
```

### How the game uses it

- **The price** is the game's own price of the item, `ItemVendableDef`. The VendO shows it and charges it, from the
  player's resources in the Hub and from the run's wallet in the Facility, and the Facility's loot counts it.
- **The recycle value follows the price** by the game's own rule: the RecyclR pays the price, plus the price of every
  unfired round loaded in the item, each resource times the recycler efficiency (13.5 % before any upgrade, 50 % at the
  last) and cut down to a whole number. A magazine at 60, 15, 70 with 10 rounds of 0, 1, 1 recycles for 8, 3, 10 at
  the start. There is no recycle value to set. An item made from a template with no price keeps recycling at its
  template's price, as before. A prop or an attachment with no `hub` part has no price: the RecyclR takes it for
  nothing, as it takes the game's unpriced items. On a gun, an attachment is paid on its own beside the gun, each cut
  down to a whole number apart. An item a mod built in its own code is taken for nothing too, and never left in the
  chute.
- **The unlock level** adds the item to the game's own level rewards from that level on, so every VendO that charges
  lists it as it lists the game's rewards. The game's level-up panel shows it at exactly that level, and hands one
  over in its box, as it does the game's rewards. A prop or an attachment the game would not store (its first grab
  point copies a game item the game does not store) is left off the panel, with one line in the mod's log, and the
  VendOs list it all the same. Nothing is saved: it follows from the player's experience.
- **The chip** is a roll of TubeKit's own, once per item and VendO, on top of the game's loot. The game's chips, their
  odds, and its loot budget are the same with and without it, and the same run seed gives the same chips. The items that
  win go onto one chip of the game's own item in a free socket, or onto the VendO's last chip when every socket is taken.
  With chance 0.25, Upper Reach (one VendO) carries the item in a quarter of runs, and Offices (two or three) in about
  half. In free play there is no roll. A chip's items can be bought in that VendO, and uploaded with the ChipR in the
  Hub, from where the Hub's VendO sells them.
- **Saves.** The game's own save files never name a mod item: not on a chip, not in the uploads, and not in the
  player's hands, pockets, or InVentO. A bought item, a prop or an attachment too, is kept in TubeKit's own files
  beside them, and comes back after a level change, a Facility run, and a restart. An uploaded mod item is kept in
  TubeKit's own record of the profile's uploads, even while its mod is missing, so it comes back with the mod. The game
  without TubeKit loads every save with no error.

### Mistakes in the hub part

A mistake leaves only the `hub` part out, with a warning, and the item is read as an item of the sandbox:
`hub.price.meat: must be a whole number, 0 or more.`, `hub.price.metal: is above 30000, more than a player can ever
hold, so the item could never be bought.`, `hub.unlockLevel: must be a whole number from 1 to 30.`,
`hub.chip.levels[0]: must be a Facility level's asset name, its full content ID, or all.`, and
`hub.chip.chance: must be above 0 and at most 1.`, and on a prop or an attachment with no price `hub.price: is
required for a prop or an attachment, with at least one of meat, mustard, and metal.`, each followed by `The item stays
out of the Hub and the Facility.`

Warnings that keep the part: a price above 5000, and `hub: it has no unlockLevel and no chip.levels, so the item can
never be bought.` When the game's content is up, each level of `chip.levels` is checked against the game's Facility
levels, and one that is not a Facility level of this game, has no VendO, or is not in the campaign is named in a
warning in the mod's log.

## Mistakes

- A mistake in the top level, in a material, a mesh, a sound, or a definition, or two of them with one ID, makes the
  whole package unavailable. Its `Status` says where and what in one sentence, such as `items.json: meshes[2].sub[0]:
  the index count must be a multiple of 3.` A package with definitions and a `minReader` below 2 is refused with
  `items.json: minReader: must be 2 or more in a package with definitions.`
- A mistake in an item skips only that item. `Skipped[id]` says where and what, such as
  `nodes[1].colliders[0].size: must be 3 numbers above 0.` or `round.velocityScale: give velocity or velocityScale,
  not both.` An item with no usable ID is skipped as `items[N]`.
- A mistake in a skin skips only that skin, as [Mistakes in a skin](#mistakes-in-a-skin) says. A skin with no usable
  ID is skipped as `skins[N]`. `skins` that is not a list is a mistake of the top level.
- A file that is missing is found when the package is loaded. The items that use it are skipped, with the file's name.
- An unknown kind is skipped with `Kind '<kind>' is unknown. This kind is not supported by this TubeKit version.` A
  round, a magazine, or a `firearm_from_template` in a package of version 1 is skipped with `kind: the kind round
  needs "version": 2 or more.`, and a glove in a package of version 6 or less with `kind: the kind gloves needs
  "version": 7 or more.`
- A field a kind does not use, an unknown role or point of a gun, and an unknown node role are ignored with a warning
  that names the item and the field. A definition nothing in the package could use gives a warning that names it.
- A file that is not valid JSON, or has a key twice in one object, is a mistake of the top level.
- One line in the mod's log names the package and how many items were read and skipped. Each skip is one more line.

## Rules

- A package carries nothing of the game. It names the game's items, templates, surfaces, and mount types by ID.
- Ship a package only of your own work. Content that is not yours is converted on the player's PC into the mod's cache.
  See [PORTING_H3VR.md](PORTING_H3VR.md).
- A package that lives in a cache lists its files in the cache's `manifest.json`, so the cache check covers it.

## The file formats

- **Textures (`.f45t`).** A 28-byte header: the magic `F45T`, a version, flags (1 means linear), width, height, Unity's
  texture format number, the mip count, and the data length. Then Unity's raw data, largest mip first.
- **Meshes (`meshes.bin`).** As in the mesh table above.
- **Sounds.** WAV files, 8, 16, 24, or 32 bit, or float.
- **Pictures.** PNG, 1024 x 512, drawn 1.5 times narrower than true, as the game's VendO pictures.

The converter writes all of these. `tubekit.py verify <folder>` checks a package with TubeKit's reference validator,
`python\tubekit_py\itempkg.py`, which reads and checks it by the same rules and with the same messages as the C#
reader. The C# readers are in
[reference/import.md](reference/import.md).
