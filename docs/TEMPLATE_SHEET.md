# The template sheet format, version 1

A round, a magazine, or a gun of an item package is made from a game item, its template (see
[Items made from a template](ITEM_PACKAGE.md#items-made-from-a-template)). You build the model in your own tool and bind
its nodes to the template's parts and points, but you cannot see the template: a package and a mod hold nothing of the
game. A **template sheet** tells you where the template's parts and points are, in numbers, read from your own game.

A sheet holds boxes and numbers only: no mesh, no texture, and no sound. It describes your own game, so it stays on your
PC. Never commit it, and never ship it: the packagers refuse a mod with a sheet in it.

## Making sheets

```text
tubekit.py templates --ids G17Gen3,GPistol_9mm_17rd_Magazine
tubekit.py templates --for items
```

The command starts the game on the desktop for a minute or two, writes the sheets, and closes the game. `--ids` takes
game item IDs, separated by commas. `--for` takes a package folder and makes a sheet for every template its
`items.json` names. Both may be given.

Each template gets two files:

| File | What it is |
| --- | --- |
| `<ID>.template.json` | The sheet, in the format below. TubeKit for Unity draws it behind your model. |
| `<ID>.md` | The same as tables, for authors who do not use Unity: the parts with their roles and boxes, the points, and the values. |

They go to `--out`, or by default to `UserSettings\TubeKit\templates` in a Unity project (Unity keeps that folder out
of a repository), and anywhere else to `TubeKit\templates\<RETUBED version>_<game build>` in your user folder, beside the
content listing. An ID that is not in the game, or is not a gun, a magazine, or a round, gets no sheet and one line
that says why. The others are written. The exit status is 0 only when every ID got its sheet.

The roles and points of a sheet are found by the same code that binds a package's nodes in the game, so a sheet cannot
disagree with what a binding finds. Make the sheets again after a game update.

## Units and frames

- Meters, kilograms, and degrees. MOA for accuracy.
- Vectors are `[x, y, z]`. Rotations are quaternions `[x, y, z, w]` in Unity's space.
- Every place is in the template's root frame: the item's own frame, where a package's nodes are built. x is right,
  y is up, and z is forward (the muzzle of a gun, the bullet of a round).
- An object's `box` is its drawn mesh's bounds in the object's own frame. Place it with the object's `pos`, `rot`, and
  `scale` to draw it as a turned box.

## An example

A made-up pistol, cut down to a few objects:

```json
{
  "format": "tubekit.template",
  "version": 1,
  "id": "SamplePistol",
  "contentId": "extref://footlong.base/SamplePistol",
  "kind": "firearm",
  "name": "Sample Pistol",
  "tubekit": "1.0.0",
  "retubed": "0.2.20",
  "game": "v000000",
  "unity": "6000.3.3f1",
  "written": "2026-12-16T00:00:00Z",
  "objects": [
    { "name": "SamplePistol", "path": "", "parent": null },
    { "name": "Slide", "path": "Slide", "parent": "", "pos": [0, 0.03, 0.02], "drawn": true,
      "box": { "center": [0, 0, 0], "size": [0.026, 0.03, 0.19] } },
    { "name": "_Muzzle", "path": "_Muzzle", "parent": "", "pos": [0, 0.028, 0.096] },
    { "name": "_Phys", "path": "_Phys", "parent": "",
      "colliders": [ { "shape": "box", "center": [0, 0.01, 0.01], "size": [0.03, 0.04, 0.2] } ] }
  ],
  "roles": { "frame": "", "slide": "Slide" },
  "points": {
    "muzzle": { "path": "_Muzzle", "pos": [0, 0.028, 0.096], "rot": [0, 0, 0, 1], "bindable": true }
  },
  "values": { "mass": 0.7, "firearm.slideTravel": 0.03, "firearm.recoilFactor": 1, "firearm.inaccuracyMOA": 1.5 },
  "firearm": {
    "class": "SelfLoadingFirearm",
    "action": "ShortRecoil",
    "kind": "selfLoading",
    "fireModes": ["SemiAuto", "Safe"],
    "calibers": ["extref://footlong.base/RoundType_Sample9"],
    "fits": ["extref://footlong.base/RC_Magazine_Sample"]
  },
  "problems": []
}
```

The package binds a node to the slide with `{ "role": "slide", "node": "MySlide" }` or `{ "part": "Slide", ... }`,
and moves the muzzle with `"points": { "muzzle": "MyMuzzle" }`.

## Every field

A field not marked required has the default shown. `null` is the same as a missing field.

### The top level

| Field | Rule |
| --- | --- |
| `format` | Required. Exactly `"tubekit.template"`. |
| `version` | Required. A whole number, 1 or more. |
| `minReader` | A whole number, 1 or more. Default 1. A reader refuses a sheet whose `minReader` is above its own version. |
| `id` | Required. The template's item ID, as a package's `template` field names it. |
| `contentId` | Required. Its full content ID. |
| `kind` | Required. `firearm`, `magazine`, `round`, `melee`, or `muzzleDevice`. |
| `name` | The name the game shows. Default empty. |
| `tubekit`, `retubed`, `game`, `unity`, `written` | Text or null: the TubeKit, RETUBED, game build, and Unity the sheet was read with, and when (UTC). |
| `objects` | Required. Every object of the template, the root first. |
| `roles` | An object from a role to an object's `path`. Default empty. |
| `points` | An object from a point's name to a point. Default empty. |
| `values` | An object from a package field to its present value in the template, or null when the template has none. Default empty. |
| `firearm`, `magazine`, `round`, `melee`, `muzzleDevice` | The kind's own object, required for that kind. |
| `sounds` | A gun's or magazine's sound sets, each a sound. Default empty, as in a sheet of TubeKit 1.1.1 or older. |
| `problems` | A list of text: what TubeKit could not read on this template. Default empty. |

Fields a reader does not know are ignored, and so are the objects of the other kinds.

### An object

| Field | Rule |
| --- | --- |
| `name` | Required. The object's name. A package's `firearm.parts[].part` names an object by it. |
| `path` | Required. Unique. `""` for the root, then the names from the root down, such as `"Slide/Extractor"`. A second sibling of one name gets `#2` after its name in the path, a third `#3`. |
| `parent` | The parent's `path`. Null for the root, required for every other object, and listed before it. |
| `pos`, `rot`, `scale` | The place in the root's frame. Defaults `[0, 0, 0]`, `[0, 0, 0, 1]`, and `[1, 1, 1]`. `rot` has length 1, within 0.01. |
| `active` | True or false: the object is switched on in the template. Default true. |
| `drawn` | True or false: the object draws, switched on with its parents. Default false. |
| `byName` | True or false: a binding by this object's name finds this object. False when another object of the same name comes first, so bind that part by its role. Default true. |
| `box` | The drawn mesh's bounds in the object's own frame, or null: `center` and `size`, 3 numbers each, the size 0 or more. |
| `colliders` | A list, in the object's own frame. Default empty. |

### A collider

| Field | Rule |
| --- | --- |
| `shape` | Required. `box`, `sphere`, `capsule`, or `mesh`. |
| `center` | 3 numbers. Default `[0, 0, 0]`. |
| `size` | A box's. Required, 3 numbers, 0 or more. |
| `radius` | A sphere's or capsule's. Required, 0 or more. |
| `height` | A capsule's. Required, 0 or more. |
| `axis` | A capsule's: 0, 1, or 2 for x, y, or z. Default 1. |
| `box` | A mesh's: its bounds, as an object's `box`, or null. |
| `convex` | A mesh's: true or false. Default false. |
| `trigger` | True for a trigger, false for a solid collider. Default false. |
| `enabled` | True or false. Default true. |

### Roles and points

`roles` names the object each role of `firearm.parts[].role` finds: `frame`, `slide`, `bolt`, `barrel`, `trigger`,
`hammer`, `safety`, `selector`, `slideStop`, `magazineCatch`, `chargingHandle`, `dustCover`, `stock`, `recoilSpring`,
`extractor`, `boltHandle`, `latch`, `ejector`, `breechBlock`, `cylinder`, `crane`, `actionLock`, and `pump`. Each kind of action has its own
(see [ITEM_PACKAGE.md](ITEM_PACKAGE.md#a-gun-on-a-template)). A role the template does not have is left out. One object
may have two roles.

A point:

| Field | Rule |
| --- | --- |
| `path` | The object at the point, or null. |
| `pos`, `rot` | Required `pos`, and `rot` with the default `[0, 0, 0, 1]`, in the root's frame. |
| `bindable` | True when a package's `firearm.points` can move it. Default false. |

A gun's points are `muzzle`, `action` (the chamber), `mainGrip`, `foreGrip`, `stock`, and `rail:<name>` for each
attachment mount, all bindable, and `well`, the magazine well, which moves with `action` and cannot be bound itself. A
revolver's `action` is its cylinder's chamber in line with the barrel. A gun of a kind TubeKit does not build on gets
its objects, no roles or points, and a line in `problems` that says so. A magazine's and a round's sheets have no
points: a magazine's top round is in `magazine.topRound`.

### Values

Each key is the package field it is for, and each value the template's number now: what a package that leaves the field
out keeps.

| Kind | Fields |
| --- | --- |
| Every kind | `mass` |
| A gun | `firearm.slideTravel`, `firearm.recoilFactor`, `firearm.inaccuracyMOA` |
| A magazine | `magazine.capacity`, `magazine.visibleRounds`, `magazine.stack.spacing`, `magazine.stack.straight`, `magazine.stack.curveRadius` (null for a straight stack) |
| A round | `round.projectiles`, `round.velocity`, `round.spread`, `round.inaccuracy`, `round.projectile.mass`, `round.projectile.diameter`, `round.projectile.length` |

A field that is a factor, such as `round.pressureScale`, multiplies a number of the kind's own object below.

### `firearm`

| Field | Rule |
| --- | --- |
| `class` | The gun's class: `SelfLoadingFirearm`, `BoltActionFirearm`, `BreachLoadingFirearm`, or `Revolver` for a template. |
| `action` | The gun's action as its definition tags it, such as `ShortRecoil` or `BoltAction`, or null. |
| `kind` | TubeKit's kind of the gun's action, or null: `selfLoading`, `pump`, `boltAction`, `breakAction`, `rollingBlock`, or `revolver`, which a gun can be built on, or the word for one it cannot, such as `fallingBlock`, `trapdoor`, or `airgun`. A sheet of an older TubeKit has none. |
| `fireModes` | The gun's firing modes, then its selector's other positions, such as `SemiAuto`, `FullAuto`, and `Safe`. A gun with no selector lists its definition's modes only. |
| `calibers`, `fits` | The calibers its chamber takes and the magazine fits its well takes, as full content IDs. |
| `actionMoves` | The paths the `action` point moves by its offset, each with all below it: the chamber, the slide or bolt, the moving barrels, every magazine well with its triggers and releases, and the muzzle with its mount. On the other kinds, what [ITEM_PACKAGE.md](ITEM_PACKAGE.md#a-gun-on-a-template) says `action` moves. Only the topmost of them are listed. When the package also has a `muzzle` point, the muzzle and its mount go to that point instead. Default empty. |
| `muzzleMoves` | The paths the `muzzle` point moves: the muzzle, then its mount. A mount below the muzzle goes with it, and one elsewhere keeps its place against the muzzle. Default empty. |
| `muzzleMounts` | The mount types of the first barrel's muzzle mount, as full content IDs: what a package's `firearm.muzzleMounts` keeps when it leaves them out. Empty for a gun with no muzzle mount. A sheet of TubeKit 1.1 or older has none. |
| `motions` | An object from a role to a list of motions: how the game moves that role's objects (below). This TubeKit writes `trigger`, `hammer`, `safety`, `selector`, `slideStop`, and `magazineCatch`, the roles a package's part may give a motion of its own, each an empty list when the gun does not move it. A sheet made by a test build of TubeKit 1.2.0 may have `trigger` only. Null in a sheet of TubeKit 1.1.1 or older. |
| `hands` | Each control of the template that a hand works by a button, to the hand that may work it: `both`, `left`, `right`, or `none`. What a package's `firearm.hands` keeps for a control it leaves out. A control the template does not have is not listed. The controls are those of [ITEM_PACKAGE.md](ITEM_PACKAGE.md#hands). A sheet of TubeKit 1.1 or older has none. |

### A motion

One way the game moves an object of a part over the part's travel, from 0 to 1. The first motion of a role moves the
object of that role. Each motion names its positions in `positions`, evenly spaced from 0 to 1, by the names a
package's part motion gives them ([ITEM_PACKAGE.md](ITEM_PACKAGE.md#a-parts-own-motion)):

| Role | 0 | 1 |
| --- | --- | --- |
| `trigger` | `rest` | `pulled`, the trigger pulled through. A hand's `TRIGGER_PRESS` state follows the same travel |
| `hammer` | `down` | `back`, fully back |
| `safety` | `safe` | `fire`, for a trigger safety and a safety lever. A thumb safety that is a selector of its own lists its positions in its order instead, such as the M1911A1's `safe`, `fire` |
| `selector` | its first position | its last position, with one point for each position in between, in the selector's order, such as the M4A1's `safe`, `semi`, `auto` |
| `slideStop` | `down` | `up`, holding the slide open |
| `magazineCatch` | `rest` | `pressed` |

TubeKit for Unity draws the gun's own trigger pulled by the `trigger` motions while you shape that state, and shows a
role's first motion beside a TubeKit Part's own. A trigger node with Own Motion on is drawn by its own motion instead,
with no sheet.

| Field | Rule |
| --- | --- |
| `path` | Required. The object it moves. |
| `type` | Required. `rotation`: degrees about the object's own axes, as Unity's Euler angles. `linear`: meters along its parent's axes. `scale`: the object's scale at the end, from its own at rest. |
| `end` | Required. 3 numbers: the motion at the end of the travel. |
| `keys` | Points in between, each `at` (0 to 1) and `move` (3 numbers). Default empty. Between two points, and from 0 (no motion) to the first point and from the last to `end`, the motion goes in a straight line. |
| `additive` | True when the game adds the motion to the object's place as it is, false when it sets the place from its rest. Default false. The two are the same unless something else moves the object too. |
| `positions` | The names of the part's positions, two or more, evenly spaced from 0 to 1 (above). Null in a sheet that does not name them. |

### `magazine`

| Field | Rule |
| --- | --- |
| `fit`, `calibers` | Its magazine fit and the calibers it takes, as full content IDs. |
| `container`, `arrangement` | What kind of container it is, and how its rounds stack. |
| `containers` | How many round lists it has. The values are the first one's. Default 1. |
| `topRound` | The top round's place, `pos` and `rot`, or null. A magazine keeps it unless its `stack.top` moves it. TubeKit for Unity's Top Position and Top Rotation start from it. |
| `perRound` | The place added once per round below the top, as `magazine.stack.perRound` sets it, or null. |
| `follower`, `spring` | The paths of the follower and the spring, or null. |
| `shownRounds` | The paths of the rounds the template draws in the magazine itself (not loaded rounds, and not part of its body). Default empty. |
| `stacks` | One list per round list: the places of its first rounds, top first, as the game places them in a magazine that holds 6 rounds (or its capacity, when that is less). Each place is `pos` and `rot`. Default empty. |
| `column` | The first round list's numbers that place its rounds and its follower, below. TubeKit for Unity's round preview places every round from them. Null in a sheet of TubeKit 1.1 or older. |

`column`, each field with the game's default when it is missing:

| Field | Rule |
| --- | --- |
| `spacing` | Meters from one round to the next. |
| `axis`, `curveAxis` | The direction the stack runs from the top round, default `[0, -1, 0]`, and the direction it bends toward, default `[0, 0, 1]`. Two columns step to the sides, square to both. |
| `curvature` | 1 divided by the bend's radius in meters, its sign the side. 0 for a straight stack. |
| `straight` | Meters of straight stack before it bends. |
| `roundLength` | True when the game spaces the rounds by their own length. |
| `doubleAngle` | Degrees between two columns. |
| `startSide` | The side of the top round on two columns. |
| `straightRounds`, `blendRounds` | On two columns that feed from the middle: the rounds below the top one kept in line, then the rounds it takes to reach the full angle. Default 0 and 1. |
| `capacity`, `visibleRounds` | Rounds it holds, and rounds drawn from the top. |
| `followerMoves` | True when the follower moves along the stack. |
| `followerRest` | The follower's pose in its parent at rest, or null when there is no follower. |
| `followerParent` | The follower's parent in the magazine's frame, or null when it is the root. |
| `followerOffset` | Meters along the stack added to the follower's travel. |
| `followerPose` | The pose added to the follower's rest once a round is loaded. Default no change. |
| `followerByLastRound` | True when the follower travels one more round's length. |
| `dummies`, `dummyStart` | The rounds the follower carries, drawn under the last round, and the count of rounds they are placed for at least. |

### `round`

| Field | Rule |
| --- | --- |
| `caliber`, `projectile` | Its caliber and its projectile, as full content IDs, or null. |
| `live`, `spent` | The paths of the objects drawn on a live round and on a spent case. |
| `liveBox`, `spentBox` | The box around all that the live round, or the spent case, draws, in the root's frame, or null. |
| `pressurePSI` | The peak pressure that `round.pressureScale` multiplies, or null. |
| `recoilMultiplier` | The number that `round.recoilScale` multiplies, or null. |
| `damageMultiplier`, `dragMultiplier` | The projectile's numbers that `round.projectile.damageScale` and `.dragScale` multiply, or null. |

### `melee`

A melee weapon's sheet also has the point `grip` (its first grab point, unless its grab point is its root) and the value
`melee.bluntDamage`.

| Field | Rule |
| --- | --- |
| `blades` | Its blades, each with `index` (a package's `melee.blades[].index`), `path` (its object, or null), `pos` and `rot` (its frame in the root's frame: the cut runs from its origin along its +z), `length`, `width`, and `sharpness` (numbers or null), `point` (true when it stabs), and `colliders` (the paths of the colliders it cuts with). |
| `grabPoints` | The paths of its grab points, the root's left out. |
| `gripOnRoot` | True when its only grab point is its root, as on brass knuckles. |
| `blunts` | For each blunt part, the paths of the colliders it hits with. |

### `muzzleDevice`

A muzzle device's sheet also has the point `muzzle` (where the shot and the flash leave), a point `rail:<name>` for each
of its mounts, and the values `muzzleDevice.flashSuppression`, `muzzleDevice.smokeSuppression`, and
`muzzleDevice.inaccuracyMOA`. It threads on where its root is.

| Field | Rule |
| --- | --- |
| `mountTypes` | The mount types its thread fits, as full content IDs. |
| `bore` | Its bore in millimeters, or null. |
| `mounts` | Its mounts' object names, each also a point `rail:<name>`. |
| `suppressed` | True when it is a suppressor. |

### A sound

One of the game's sound sets that a component of the template names, and the sound each of its fields plays. TubeKit's
converter reads them to give a converted gun its own sounds ([PORTING_H3VR.md](PORTING_H3VR.md)).

| Field | Rule |
| --- | --- |
| `path` | The path of the object whose component names it. |
| `component` | The component's class, such as `SelfLoadingFirearm`. |
| `field` | The field that names it, from the component, such as `fireControlGroup.triggerAudio`. |
| `kind` | The sound set's class, such as `AudioProfileGunTrigger`. |
| `profile` | The sound set's name in the game, or empty. |
| `events` | An object from each field of the sound set to the sound it plays: `event:/` and the rest, or its ID in braces when the game had no names loaded. A sound replacement takes either. |

## Mistakes

A reader refuses a sheet with its first mistake, in one sentence that says where and what, such as
`objects[3].parent: must name an object listed before it.` or `values.mass: must be a number or null.` Text that is
not valid JSON, or has a key twice in one object, is a mistake of the whole file.

## Readers

- `python -m tubekit_py.sheet <file>` checks a sheet with `python\tubekit_py\sheet.py`, which TubeKit's tools use too.
- TubeKit for Unity reads it with the same rules and messages.
- The JSON schema is [schemas/tubekit.template.v1.json](schemas/tubekit.template.v1.json).
