# A mount type of your own

A dovetail mount for a mod's own sights. The mod declares a mount type, puts mounts of it on its own items or guns,
and makes attachments of it. They fit each other and nothing else: no game attachment goes on the mod's mount, and the
mod's attachment goes on no game rail. Another mod's mount type of the same ID is another type. Here a riser carries
the dovetail on top of a Picatinny rail, and a small sight fits the dovetail.

## As data only

The package declares the type in `definitions`, names it `own:Dovetail` on the riser's mount and in the sight's
`attachment.mounts`, and sets `minReader` 6.

```json
{
  "format": "tubekit.items",
  "version": 6,
  "minReader": 6,
  "producer": "written by hand",
  "definitions": [
    { "kind": "mountType", "id": "Dovetail", "name": "Dovetail", "template": "1913Rail" }
  ],
  "materials": [ { "id": "Body", "color": [0.1, 0.1, 0.11], "metal": 1.0, "roughness": 0.45 } ],
  "items": [
    {
      "id": "DovetailRiser",
      "kind": "attachment",
      "name": "Dovetail Riser",
      "mass": 0.08,
      "nodes": [
        { "name": "Hull", "colliders": [ { "shape": "box", "center": [0, 0.01, 0], "size": [0.025, 0.02, 0.06] } ] },
        { "name": "Body", "primitive": "cube", "materials": ["Body"], "pos": [0, 0.01, 0], "scale": [0.025, 0.02, 0.06] },
        { "name": "Top", "pos": [0, 0.02, 0], "mount": { "type": "own:Dovetail", "length": 0.04 } },
        { "name": "RailPoint", "role": "attachPoint" }
      ],
      "grab": { "points": [ { "node": "Hull", "copyFrom": "Laser_Nstar", "copyPoint": "_MainGrip" } ] },
      "attachment": { "kind": "other", "railFootprint": [-0.03, 0.03], "railSoundsFrom": "Laser_Nstar" },
      "vendo": { "type": "attachment", "description": "Puts a dovetail on a Picatinny rail." }
    },
    {
      "id": "DovetailBlock",
      "kind": "attachment",
      "name": "Dovetail Block",
      "mass": 0.05,
      "nodes": [
        { "name": "Hull", "colliders": [ { "shape": "box", "center": [0, 0.01, 0], "size": [0.02, 0.02, 0.03] } ] },
        { "name": "Body", "primitive": "cube", "materials": ["Body"], "pos": [0, 0.01, 0], "scale": [0.02, 0.02, 0.03] },
        { "name": "RailPoint", "role": "attachPoint" }
      ],
      "grab": { "points": [ { "node": "Hull", "copyFrom": "Laser_Nstar", "copyPoint": "_MainGrip" } ] },
      "attachment": { "kind": "other", "mounts": ["own:Dovetail"], "railFootprint": [-0.015, 0.015], "railSoundsFrom": "Laser_Nstar" },
      "vendo": { "type": "attachment", "description": "Fits only a dovetail." }
    }
  ]
}
```

A gun of the package takes the dovetail too: `"rails": [ { "node": "TopRail", "length": 0.05, "type": "own:Dovetail" } ]`
in its `firearm` part (see [Rails of a gun's own](../ITEM_PACKAGE.md#rails-of-a-guns-own)).

## In code

Declare the type once, before building the items that name it, then name it as `own:<ID>`.

```csharp
// compile: page
string dovetail = mod.Items.AddMountType("Dovetail", "Dovetail");   // a copy of the Picatinny rail's fit
var top = new ItemNode { Name = "Top", Position = new Vector3(0f, 0.02f, 0f), Mount = new ItemMount { Type = "own:Dovetail", Length = 0.04f } };
var fits = new AttachmentSpec { Mounts = new List<string> { "own:Dovetail" } };
mod.Log.Info("The dovetail is " + dovetail);
```

## What you see

Snap **Dovetail Riser** to a gun's top rail, then bring **Dovetail Block** to the riser's top: it snaps on. The block
does not go on any of the gun's rails, and the game's lasers and sights do not go on the riser's top.

## Notes

- **The template.** A mount type of your own copies a game mount type's fit: `1913Rail` slides and snaps like a
  Picatinny rail. Only the type is new, so only your attachments and mounts that name it fit each other.
- **The content ID.** It is `extref://<the mod's ContentModule>/MountType/<id>`, so two mods never share a type, and a
  `contentId` in the definition keeps one from an earlier release. Keep the ID between releases.
- **A mount on an item** sits at its node's origin, runs along its z axis, and takes attachments on its +y side, as a
  gun's rail does. `length` is meters along it, and an attachment snaps every 10 mm.
- **Mistakes.** In a package, every `own:<id>` must be a `mountType` of its definitions, or the item is skipped with
  "no mount type of the package's definitions has the id <id>." A type nothing uses is named in a warning. In code, a
  name the mod never declared is left out of the item with one warning.
- **The game build.** When a game update moves something mount types need, `ItemFeatures.MountTypes` is unavailable
  with the reason, and an `own:` mount fits nothing.

See [ITEM_PACKAGE.md](../ITEM_PACKAGE.md#definitions) and [reference/items.md](../reference/items.md#moditemsaddmounttype).
