# The hand sheet format, version 1

You shape the hand on an item's grip in TubeKit for Unity, on the game's own hand model. A package and a mod hold
nothing of the game, so the hand comes from your own game: the **hand sheet**. It holds the hand's joints and their rest
places, the hand models (the bare hand and gloves) as meshes with their bone weights and their maps, and, for the game
items you name,
every grab point with its hand shapes.

A hand sheet describes your own game, so it stays on your PC. Never commit it, and never ship it: the packagers refuse a
mod with any of its files in it.

## Making the sheet

```text
tubekit.py hands
tubekit.py hands --items G17Gen3,Laser_Nstar --gloves Gloves_Camo_1
tubekit.py hands --for items --gloves all
```

The command starts the game on the desktop for a minute or two, writes the sheet, and closes the game. It always reads
the joints, the bare hand (what an empty glove slot wears), and the gloves your hands wear in a new save. The game
dresses both hands from one filled glove slot, and each hand from its own slot when both are filled, so one glove item
worn on both hands is one model. Then:

| Option | What it adds |
| --- | --- |
| `--gloves <ID>,<ID>` | Those glove items as hand models. `all` reads every glove item of the game. |
| `--items <ID>,<ID>` | Those game items' grab points and hand shapes. |
| `--for <package folder>` | The game items a package's `items.json` copies a hold from (`grab.points[].copyFrom`) or makes an item from (a `template`). |
| `--no-textures` | Leaves the maps out. Faster, and the models draw in their colors only. |

The files go to `--out`, or by default to `UserSettings\TubeKit\hands` in a Unity project (Unity keeps that folder out
of a repository), and anywhere else to `TubeKit\hands\<RETUBED version>_<game build>` in your user folder. An ID that
is not in the game, or is not a glove item for `--gloves`, gets one line in the sheet's problems, and the others are
written. The exit status is 0 only when nothing has a problem. Make the sheet again after a game update.

| File | What it is |
| --- | --- |
| `hand.json` | The joints with their rest places, the mirror rule, the list of hand models, the list of items, and the problems. Written last. |
| `<model>.handmesh` | One hand model's meshes, both hands, in a binary format of TubeKit's own. `bare.handmesh` is the bare hand. |
| `<texture>.hand.png` | A map of a model's material: its color map, normal map, or packed map. Each texture is written once. |
| `<item>.handitem.json` | One game item's grab points with their settings and hand shapes. |
| `hand.md` | The joints, the hand models, and the items as tables, for authors who do not use Unity. |
| `<item>.hand.md` | One item's grab points, blend IDs, and which of its shapes are mirrors, as tables. |

## Units and frames

- Meters and degrees. Vectors are `[x, y, z]`. Rotations are quaternions `[x, y, z, w]` in Unity's space.
- A grab point's place is in the item's root frame. x is right, y is up, and z is forward.
- A hand shape gives each joint's place relative to its parent joint. The wrist has no parent joint: its place is in
  the grab point's frame, so a shape also says where the hand sits on the grip.

## The joints

The hand has 26 joints. A joint's index is the game's own joint index, and every file names joints by TubeKit's names.

| Index | Joint | The game's joint | Parent | Finger |
| --- | --- | --- | --- | --- |
| 0 | `palm` | Palm | `wrist` | palm |
| 1 | `wrist` | Wrist | the grab point | palm |
| 2 | `thumb1` | ThumbMetacarpal | `wrist` | thumb |
| 3 | `thumb2` | ThumbProximal | `thumb1` | thumb |
| 4 | `thumb3` | ThumbDistal | `thumb2` | thumb |
| 5 | `thumb4` | ThumbTip | `thumb3` | thumb |
| 6 | `index1` | IndexMetacarpal | `wrist` | index |
| 7 | `index2` | IndexProximal | `index1` | index |
| 8 | `index3` | IndexIntermediate | `index2` | index |
| 9 | `index4` | IndexDistal | `index3` | index |
| 10 | `index5` | IndexTip | `index4` | index |
| 11 | `middle1` | MiddleMetacarpal | `wrist` | middle |
| 12 | `middle2` | MiddleProximal | `middle1` | middle |
| 13 | `middle3` | MiddleIntermediate | `middle2` | middle |
| 14 | `middle4` | MiddleDistal | `middle3` | middle |
| 15 | `middle5` | MiddleTip | `middle4` | middle |
| 16 | `ring1` | RingMetacarpal | `wrist` | ring |
| 17 | `ring2` | RingProximal | `ring1` | ring |
| 18 | `ring3` | RingIntermediate | `ring2` | ring |
| 19 | `ring4` | RingDistal | `ring3` | ring |
| 20 | `ring5` | RingTip | `ring4` | ring |
| 21 | `little1` | LittleMetacarpal | `wrist` | little |
| 22 | `little2` | LittleProximal | `little1` | little |
| 23 | `little3` | LittleIntermediate | `little2` | little |
| 24 | `little4` | LittleDistal | `little3` | little |
| 25 | `little5` | LittleTip | `little4` | little |

**The mirror rule.** The game makes one hand from the other, joint by joint: the same joint, its position's x negated,
and its rotation's y and z negated. In numbers, the position times `[-1, 1, 1]` and the rotation times `[1, -1, -1, 1]`.
About half of the game's shapes are not mirrors, so a shape keeps both hands.

## `hand.json`

A field not marked required has the default shown. `null` is the same as a missing field.

| Field | Rule |
| --- | --- |
| `format` | Required. Exactly `"tubekit.hand"`. |
| `version` | Required. A whole number, 1 or more. |
| `minReader` | A whole number, 1 or more. Default 1. A reader refuses a sheet whose `minReader` is above its own version. |
| `complete` | Required. `true`. The game writes it last, so a sheet without it was not finished. |
| `tubekit`, `retubed`, `game`, `unity`, `written` | Text or null: the TubeKit, RETUBED, game build, and Unity the sheet was read with, and when (UTC). |
| `skeleton` | Required. The joints, their rest places, and the mirror rule. |
| `models` | A list of hand models. Default empty. |
| `items` | A list of the items that have a file. Default empty. |
| `problems` | A list of text: one line for each ID or part that could not be read. Default empty. |

Fields a reader does not know are ignored, such as `asked`, what the command asked for.

### `skeleton`

| Field | Rule |
| --- | --- |
| `joints` | Required. 26 joints in index order, each `{ "name", "game", "parent", "finger" }` as the table above. `name`, `parent` (null for the wrist), and `finger` must be exactly TubeKit's. `game` is text or null. |
| `rest` | Required. `left` and `right`, each a hand: each joint's place when nothing bends it. |
| `mirror` | Required. `pos`, 3 numbers, and `rot`, 4 numbers, each 1 or -1: the mirror rule. |

A **hand** is `{ "pos": [...], "rot": [...] }`: 26 positions of 3 numbers and 26 rotations of 4 numbers of length 1
(within 0.01), in joint index order.

### A model

| Field | Rule |
| --- | --- |
| `id` | Required. Unique. `bare` for the bare hand, else the glove item's ID. |
| `name` | The name the game shows, or null. |
| `item` | The glove item's content ID, or null for the bare hand. |
| `bare` | True or false: the bare hand. Default false. |
| `worn` | `left`, `right`, or `both` when the game's hands wear it, else null. |
| `file` | Required. Its `.handmesh` file's name, in the same folder. |
| `left`, `right` | Each hand's mesh as below, or null. At least one is required. |

A model's hand describes its part of the `.handmesh` file, and must match it:

| Field | Rule |
| --- | --- |
| `mesh` | The game's mesh name, or null. |
| `vertices` | Required. A whole number, 1 or more. |
| `triangles` | Required. A whole number, 0 or more: the triangles of every submesh. |
| `submeshes` | Required. A whole number, 1 or more. |
| `bones` | Required. Per bone of the mesh, in the file's bone order: the joint it is, or null for a bone that is no joint. Each joint at most once. |
| `rootScale` | The glove's root scale, 3 numbers. Default `[1, 1, 1]`. |
| `jointScales` | 26 scales of 3 numbers, or null when every joint's is `[1, 1, 1]`. |
| `materials` | A list of materials, one per submesh in order, as below. Default empty. |
| `read` | Text or null: how the mesh was read. |

A material:

| Field | Rule |
| --- | --- |
| `name`, `shader` | Text or null. |
| `color` | `[r, g, b, a]`, or null. |
| `metallic`, `smoothness` | Numbers, or null when the shader has no such number. The game's hands have none: their packed map holds them. |
| `texture` | The color map's texture name in the game, or null. |
| `baseMap` | The color map's PNG file in the same folder, or null. Its colors are as the texture holds them (sRGB). |
| `normalMap` | The normal map's PNG file, or null. It is written plain: x in red, y in green, and z in blue, each 0 to 1 for -1 to 1. |
| `normalScale` | The normal map's strength, or null. |
| `normalFrom` | Text or null: the game's normal map format, and where its x and y were read from. The game's normal maps keep x in alpha and y in green. |
| `packedMap` | The packed map's PNG file as the game has it, or null. |
| `packedChannels` | What the packed map's red, green, blue, and alpha hold: 4 of `occlusion`, `roughness`, `smoothness`, `metal`, or null. Null without a packed map. The game's is `["occlusion", "roughness", "metal", null]`. |
| `packedScale` | The game's multiplier of the packed map's channels, `[r, g, b, a]`, or null. |
| `properties` | An object from each value above to the shader property it was read from, such as `"color": "_BaseColor"`. Default empty. |

A map is at most 2048 pixels on a side. When TubeKit finds no color or no metal and smoothness on a material's shader,
the sheet's problems list that shader's properties, so the names can be learned.

### An item

| Field | Rule |
| --- | --- |
| `id` | Required. Unique. The item ID as you asked for it. |
| `contentId` | Its full content ID, or null. |
| `name` | The name the game shows. Default empty. |
| `file` | Required. Its `.handitem.json` file's name, in the same folder. |
| `grabPoints`, `alternates` | Whole numbers, 0 or more: how many the file holds. Default 0. |

## `<item>.handitem.json`

A made-up pistol cut down to one grab point. A real file has a `main` shape and a shape for each alternate, each with
both hands' 26 joints.

```json
{
  "format": "tubekit.handitem",
  "version": 1,
  "id": "SamplePistol",
  "contentId": "extref://footlong.base/SamplePistol",
  "name": "Sample Pistol",
  "grabPoints": [
    { "name": "_MainGrip", "path": "_MainGrip", "pos": [0, -0.02, -0.03], "rot": [0.130526, 0, 0, 0.991445],
      "mainGrip": true,
      "settings": { "shape": "Point", "hands": "both", "poseMatching": "Wrist", "holdPoseInfluence": 1 },
      "main": null,
      "alternates": [
        { "blend": { "id": "TRIGGER_PRESS", "type": "Custom", "inputKey": "Primary", "smoothing": 0.02, "mask": ["index"] },
          "subposes": [], "shape": null }
      ] }
  ],
  "problems": []
}
```

| Field | Rule |
| --- | --- |
| `format` | Required. Exactly `"tubekit.handitem"`. |
| `version`, `minReader` | As in `hand.json`. |
| `id`, `contentId` | Required. Text that is not empty. |
| `name` | Text. Default empty. |
| `tubekit`, `retubed`, `game`, `unity`, `written` | As in `hand.json`. |
| `grabPoints` | A list of the item's grab points. Default empty. |
| `problems` | A list of text: what TubeKit could not read on this item. Default empty. |

### A grab point

| Field | Rule |
| --- | --- |
| `name` | Required. The grab point's object name, as `grab.points[].copyPoint` names it. |
| `path` | Required. Unique. Its object's path from the item's root, as a template sheet writes paths: `""` for the root, then names down, and `#2` after the name of a second sibling of the same name. |
| `pos`, `rot`, `scale` | Its place in the root's frame. Defaults `[0, 0, 0]`, `[0, 0, 0, 1]`, and `[1, 1, 1]`. |
| `active`, `enabled` | True or false: its object is switched on, and the grab point itself is. Default true. |
| `mainGrip` | True for a gun's main grip. Default false. |
| `settings` | The grab point's own settings as the game holds them, or null: `shape`, `length`, `allowFlip`, `flipAxis`, `allowSliding`, `rotationRounding`, `boxSize`, `boxMargin`, `hands`, `poseMatching`, `holdPoseInfluence`, `controllerReference`, `controllerOffsetLeft` and `controllerOffsetRight` (each `pos` and `rot`), `twoHanded`, `advancedEaseIn`, `rotationWeighting`, `grabDistanceMul`, `useGrabVolume`, `grabVolumeFilter`, and `isolateInteraction`. A value is null when it could not be read. Readers keep the object as it is. |
| `main` | The main shape, or null. |
| `alternates` | A list. Default empty. |
| `palm` | A magazine's palming on this grab point, or null: see [A palm grip](#a-palm-grip). Written by TubeKit 1.2.0 and newer. |
| `attach` | On an attachment, the grab point's place from the attachment's attach point, `{ "pos", "rot" }`, each required. Null on an item of another kind. Missing in a sheet written before it, so a reader cannot tell an attachment there. TubeKit for Unity's **Turn as the Game's** uses it. |

### A shape

| Field | Rule |
| --- | --- |
| `asset` | The game's shape asset name, or null. Grab points that share an asset share a name. |
| `left`, `right` | Each a hand as in `skeleton.rest`, or null when the game's shape of that hand is not whole. |

### An alternate

| Field | Rule |
| --- | --- |
| `blend` | Its blend settings, or null. |
| `subpose` | True or false: the game blends it only through another alternate. Default false. |
| `subposes` | The indices of the other alternates of this grab point that it blends in, each from 0. Default empty. |
| `shape` | Its shape, or null. |

A blend:

| Field | Rule |
| --- | --- |
| `id` | Required. Text: the blend ID the item's scripts set, such as `TRIGGER_PRESS`. |
| `enabled` | True or false. Default true. |
| `hands` | `both`, `left`, `right`, or `none`. Default `both`. |
| `type`, `inputKey` | The game's blend type and input key, as text or null. |
| `value`, `influence`, `smoothing`, `holdPoseInfluence`, `holdPoseSmoothing` | Numbers. Defaults 0, 1, 0, 0, and 0. |
| `mask` | The fingers the blend changes, from `palm` (with the wrist), `thumb`, `index`, `middle`, `ring`, and `little`, each once. Null: every joint. |

### A palm grip

The game lets a hand hold two magazines. It holds the first by a palm grip, such as `_MagPalm_Grab` of
`GPistol_9mm_17rd_Magazine`, and puts the second where the magazine's palming points say. Each point is in the frame of
the magazine's palming component, which may not be the magazine's root: the second magazine's component sits at the
first one's component times the first one's `secondary` point times the inverse of the second one's `reference` point.
Both magazines of one kind have the same points, so the second magazine's root, in the first one's root frame, is
`frame * secondary * inverse(reference) * inverse(frame)`, for the hand that holds them.

| Field | Rule |
| --- | --- |
| `frame` | Required. The palming component's place in the root's frame: `{ "pos", "rot" }`, each required. |
| `reference`, `secondary` | Required. Each `{ "left", "right" }`, each a place as `frame` is, in the component's frame. |

A reader refuses a `palm` with a missing or wrong place, such as `grabPoints[4].palm.secondary.left: must be an object.`

## `<model>.handmesh`

Little-endian. A file holds one or two hands, each its skinned mesh as bound: the vertices in the mesh's own space
before any bone moves them.

| Part | What it is |
| --- | --- |
| Header | `TKHM`, then the format version (uint32, 1), then the number of hands (uint32, 1 or 2). |
| A hand's counts | Its side (uint32, 0 left, 1 right), vertices (1 to 1,000,000), bones (1 to 256), submeshes (1 to 64), and flags (bit 0: normals, bit 1: UVs), each a uint32. |
| Bones | Per bone, its joint index (int32, 0 to 25, or -1 for a bone that is no joint, each joint at most once). |
| Bind poses | Per bone, 16 floats, row by row. |
| Positions | Per vertex, 3 floats. |
| Normals | With flag bit 0: per vertex, 3 floats. |
| UVs | With flag bit 1: per vertex, 2 floats (UV channel 0). |
| Bone indices | Per vertex, 4 uint16, each below the bone count. |
| Weights | Per vertex, 4 floats from 0 to 1. |
| Submeshes | Per submesh, its index count (uint32, a multiple of 3), then that many uint32 indices, each below the vertex count. |

Nothing follows the last hand. Every float is finite. Draw a hand with a skinned mesh whose bones are the joints in the
file's bone order, each joint placed by a shape or the rest places.

## Mistakes

A reader refuses a file with its first mistake, in one sentence that says where and what, such as
`skeleton.joints[7].parent: must be "index1".`, `grabPoints[0].alternates[1].blend.hands: must be both, left, right,
or none.`, or `hands[0].weights: must be numbers from 0 to 1.` Text that is not valid JSON, or has a key twice in one
object, is a mistake of the whole file. A model whose entry does not match its file is a mistake such as
`models[0].left.vertices: does not match its file.`

## Readers

- `python python\tubekit_py\handsheet.py <file>`, run in TubeKit's folder, checks `hand.json`, a `.handitem.json`, or a
  `.handmesh`. TubeKit's tools use the same reader.
- TubeKit for Unity reads them with the same rules and messages. It makes a Unity mesh with its bone weights and bind
  poses from a hand of a model, and a URP Lit material from a model's material and its maps.
- The JSON schemas are [schemas/tubekit.hand.v1.json](schemas/tubekit.hand.v1.json) and
  [schemas/tubekit.handitem.v1.json](schemas/tubekit.handitem.v1.json).
