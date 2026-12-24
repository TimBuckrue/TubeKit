# The item sheet format, version 1

A skin, the template behind a gun, and a game part all need to see a game item: its meshes, its materials, and its
textures. A package and a mod hold nothing of the game, so the item comes from your own game: the **item sheet**. It
holds one game item's objects, each renderer's mesh with its UVs, each material by its name with its shader, and each
base map as a picture.

An item sheet describes your own game and holds its art, so it stays on your PC. Never commit it, and never ship it:
the packagers refuse a mod with any of its files in it. TubeKit for Unity keeps it in the project's
`UserSettings\TubeKit\items`, which Unity keeps out of a repository, and never writes any of it into `Assets`.

## Making the sheet

```text
tubekit.py items --ids G17Gen3,M4A1
tubekit.py items --for items
tubekit.py templates --ids G17Gen3 --item-sheets
tubekit.py hands --items G17Gen3 --item-sheets
```

`tubekit.py items` starts the game on the desktop for a minute or two, writes the sheet of each item, and closes the
game. `--ids` takes game item IDs, separated by commas. `--for` takes a package folder and reads every game item its
`items.json` names: the items of its skins, the items of its game parts, and its templates. `--no-textures` leaves the
pictures out.

`tubekit.py templates` and `tubekit.py hands` read items too. With `--item-sheets` they also write the item sheet of
each item they read, in the same start of the game. TubeKit for Unity always asks for it.

The files go to `--items-out` for `templates` and `hands`, and to `--out` for `items`. By default they go to
`UserSettings\TubeKit\items` in a Unity project, and anywhere else to `TubeKit\items\<RETUBED version>_<game build>` in
your user folder. An ID that is not in the game, or is a mod's item, gets one line in the run's problems, and the others
are written. The exit status is 0 only when nothing has a problem. Make the sheet again after a game update.

| File | What it is |
| --- | --- |
| `itemsheet.json` | The run: the items written and the problems. Written last. |
| `<ID>.item.json` | One item: its objects, its renderers, and its materials. |
| `<ID>.<N>.itemmesh` | One renderer's mesh, N counting from 0, in the hand sheet's mesh format (below). |
| `<ID>.<texture>.item.png` | One base map as the texture holds it (sRGB), at most 2048 pixels on a side. |
| `<ID>.item.md` | The item's materials, renderers, and parts as tables, for authors who do not use Unity. |

## Units and frames

- Meters and degrees. Vectors are `[x, y, z]`. Rotations are quaternions `[x, y, z, w]` in Unity's space.
- Every place is in the item's root frame: x is right, y is up, and z is forward.
- A renderer's mesh is in its object's own frame. Place it with the object's `pos`, `rot`, and `scale`.

## An example

A made-up pistol, cut down to a frame, a slide, and a sight that is an item of its own:

```json
{
  "format": "tubekit.item",
  "version": 1,
  "id": "SamplePistol",
  "contentId": "extref://footlong.base/SamplePistol",
  "name": "Sample Pistol",
  "tubekit": "1.2.0",
  "retubed": "0.2.20",
  "game": "v000000",
  "unity": "6000.3.3f1",
  "written": "2026-12-22T00:00:00Z",
  "objects": [
    { "name": "SamplePistol", "path": "", "parent": null },
    { "name": "Frame", "path": "Frame", "parent": "" },
    { "name": "Slide", "path": "Slide", "parent": "", "pos": [0, 0.03, 0.02] },
    { "name": "Sight", "path": "Slide/Sight", "parent": "Slide", "pos": [0, 0.045, 0.02], "item": true }
  ],
  "renderers": [
    { "path": "Frame", "file": "SamplePistol.0.itemmesh", "mesh": "SampleFrame", "vertices": 4, "triangles": 2,
      "submeshes": 1, "materials": ["SamplePistol"] },
    { "path": "Slide", "file": "SamplePistol.1.itemmesh", "mesh": "SampleSlide", "vertices": 4, "triangles": 2,
      "submeshes": 2, "materials": ["SamplePistol", "SampleMetal"] },
    { "path": "Slide/Sight", "file": "SamplePistol.2.itemmesh", "mesh": "SampleSight", "vertices": 3, "triangles": 1,
      "submeshes": 1, "materials": ["SampleSight"] }
  ],
  "materials": [
    { "name": "SamplePistol", "shader": "Shader Graphs/Footlong Standard", "texture": "SamplePistol_BC",
      "size": [2048, 2048], "baseMap": "SamplePistol.SamplePistol_BC.item.png", "color": [1, 1, 1, 1] },
    { "name": "SampleMetal", "shader": "Shader Graphs/Footlong Standard", "color": [0.2, 0.2, 0.2, 1] },
    { "name": "SampleSight", "shader": "Shader Graphs/Footlong Standard", "texture": "SampleSight_BC",
      "size": [512, 512], "baseMap": "SamplePistol.SampleSight_BC.item.png" }
  ],
  "problems": []
}
```

A skin of this pistol names the materials `SamplePistol` and `SampleMetal`. `SampleSight` is drawn by the sight, an item
of its own, so a skin of the pistol does not change it. A game part names `Slide` for the slide with its sight, and an
empty part for the whole pistol.

## `itemsheet.json`

| Field | Rule |
| --- | --- |
| `format` | Required. Exactly `"tubekit.itemsheet"`. |
| `version` | Required. A whole number, 1 or more. |
| `minReader` | A whole number, 1 or more. Default 1. A reader refuses a sheet whose `minReader` is above its own version. |
| `complete` | Required. `true`. The game writes it last, so a run without it was not finished. |
| `tubekit`, `retubed`, `game`, `unity`, `written` | Text or null: the TubeKit, RETUBED, game build, and Unity the sheet was read with, and when (UTC). |
| `items` | A list of the items this run wrote, each `{ "id", "contentId", "name", "file" }`: `id` and `file` required, `file` the `.item.json` file's name in the same folder, `contentId` and `name` text or null. Default empty. |
| `problems` | A list of text: one line for each ID or part that could not be read. Default empty. |

Fields a reader does not know are ignored, such as `asked`, what the command asked for. A run lists only its own
items: the sheets of earlier runs stay in the folder, and a reader finds every item by its `.item.json` file.

## `<ID>.item.json`

A field not marked required has the default shown. `null` is the same as a missing field.

| Field | Rule |
| --- | --- |
| `format` | Required. Exactly `"tubekit.item"`. |
| `version`, `minReader` | As in `itemsheet.json`. |
| `id` | Required. Text that is not empty: the item's ID, the last part of its content ID. |
| `contentId` | Required. Text that is not empty. |
| `name` | The name the VendO shows. Default empty. |
| `tubekit`, `retubed`, `game`, `unity`, `written` | As in `itemsheet.json`. |
| `objects` | Required. Every object of the item's prefab, the root first, each listed after its parent. |
| `renderers` | A list of the renderers that were read. Default empty. |
| `materials` | A list of the materials the renderers name, each once. Default empty. |
| `problems` | A list of text: what TubeKit could not read on this item. Default empty. |

### An object

| Field | Rule |
| --- | --- |
| `name` | Required. Text. |
| `path` | Required. Unique. `""` for the root, then the names from the root down, such as `"Slide/Sight"`. A second sibling of one name gets `#2` after its name in the path, a third `#3`, as in a template sheet. |
| `parent` | The parent's `path`. Null for the root, required for every other object, and listed before it. |
| `pos`, `rot`, `scale` | The place in the root's frame. Defaults `[0, 0, 0]`, `[0, 0, 0, 1]`, and `[1, 1, 1]`. `rot` has length 1, within 0.01. |
| `active` | True or false: the object is switched on in the prefab. Default true. |
| `item` | True or false: the object is an item of its own, such as a sight that comes on a gun. The root is never one. Default false. |

A game part's `part` is an object's path. A path with `#` in it names an object the game cannot find by its path, so it
cannot be a game part.

### A renderer

| Field | Rule |
| --- | --- |
| `path` | Required. The `path` of the object it is on. |
| `file` | Required. Its `.itemmesh` file's name, in the same folder. Unique. |
| `mesh` | The game's mesh name, or null. |
| `skinned` | True or false: a skinned renderer. Its mesh is as bound, before any bone moves it. Default false. |
| `enabled` | True or false: the renderer is switched on. Default true. |
| `vertices` | Required. A whole number, 1 or more. |
| `triangles` | Required. A whole number, 0 or more: the triangles of every submesh. |
| `submeshes` | Required. A whole number, 1 or more. |
| `materials` | Required. One entry per submesh, in order: a material's `name`, or null for a submesh with no material. |

A renderer's own materials are those of the item. A renderer on an object that is an item of its own, or below one, is
that item's, and a skin of this item does not change it.

### A material

| Field | Rule |
| --- | --- |
| `name` | Required. Unique. Text that is not empty: the game's name of the material, as a skin names it. |
| `shader` | Text or null. The game's standard shader is `Shader Graphs/Footlong Standard`: a skin changes the maps of a material on it only. |
| `texture` | The base map's texture name in the game, or null when the material has no base map. |
| `size` | The base map's width and height in pixels, as the game has it, 2 whole numbers of 1 or more, or null. Required with `texture`. |
| `baseMap` | The base map's PNG file in the same folder, or null when the pictures were left out or it could not be read. |
| `color` | `[r, g, b, a]`, the material's tint, or null. |

Two materials of one name on an item are one entry: the first one read.

## `<ID>.<N>.itemmesh`

The hand sheet's `.handmesh` format (see [HAND_SHEET.md](HAND_SHEET.md#modelhandmesh)), used for one renderer's mesh:
one hand, its side 0, one bone that is no joint (-1) with the identity as its bind pose, and every vertex's first
weight 1 on that bone. A file must match its renderer's `vertices`, `triangles`, and `submeshes`.

## Mistakes

A reader refuses a file with its first mistake, in one sentence that says where and what, as the hand sheet's readers
do, such as `objects[2].parent: must be the path of an object listed before it.`, `renderers[0].materials: must have
one entry per submesh.`, or `materials[1].size: must be 2 whole numbers, 1 or more.` Text that is not valid JSON, or
has a key twice in one object, is a mistake of the whole file. A renderer whose entry does not match its file is a
mistake such as `renderers[1].vertices: does not match its file.`

## Readers

- `python python\tubekit_py\itemsheet.py <file>`, run in TubeKit's folder, checks `itemsheet.json`, an `.item.json`
  with its mesh files, or an `.itemmesh`. TubeKit's tools use the same reader.
- TubeKit for Unity reads them with the same rules and messages. It draws the item's meshes with the sheet's pictures
  behind a template, in a skin's preview, and for a game part.
