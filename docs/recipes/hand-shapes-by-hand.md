# Hand shapes written by hand

How the hands sit and close on an item's grab points, written into an item package yourself: a handle that copies the
hold of the game's N-Star laser, with its fingers closed tighter, and a pistol on the G17 whose grip and trigger press
are shaped. Every number in `handShapes` is a change, a turn or a move you add to the game's own shape, never a shape.
The game supplies the hand. The same done in the Unity editor, on the game's hand in the Scene view, is
[Shape the hand on a prop](../weenies/hand-shape-prop.md) and
[Shape the hand on a gun](../weenies/hand-shape-gun.md).

The format is in [ITEM_PACKAGE.md](../ITEM_PACKAGE.md#hand-shapes). Start with [item-package.md](item-package.md) if you
have not loaded a package yet, and [gun-from-template.md](gun-from-template.md) for a gun on a template.

## Read the grab points first

A shape names a grab point and a state by the game's names. Read them from your own game, in the mod's folder:

```powershell
& $py "$TK\tools\tubekit.py" hands --items Laser_Nstar,G17Gen3
```

The game starts on the desktop for a minute or two. `<item>.hand.md` lists each grab point of the item with its
states, the blend IDs its scripts set, such as `TRIGGER_PRESS`, and which fingers each state moves. See
[HAND_SHEET.md](../HAND_SHEET.md). A hand sheet describes your own game: never ship it.

## Writing a change

A change turns a joint in the joint's own frame, after the game's rotation: drawn = game's rotation * change. In each
finger joint's frame the bone runs along z and the palm is on the -y side, so:

| Turn about | Does | Quaternion for an angle a |
| --- | --- | --- |
| x | Bends the joint. Positive closes it toward the palm, on either hand. | `[sin(a/2), 0, 0, cos(a/2)]` |
| y | Turns a knuckle sideways. Positive is toward the little finger on the right hand, the other way on the left. | `[0, sin(a/2), 0, cos(a/2)]` |
| z | Twists the joint along its bone. | `[0, 0, sin(a/2), cos(a/2)]` |

Bends worked out:

| Bend | Change |
| --- | --- |
| 5 degrees | `[0.0436194, 0, 0, 0.9990482]` |
| 10 degrees | `[0.0871557, 0, 0, 0.9961947]` |
| 15 degrees | `[0.1305262, 0, 0, 0.9914449]` |
| 18 degrees | `[0.1564345, 0, 0, 0.9876883]` |
| -10 degrees, opened | `[-0.0871557, 0, 0, 0.9961947]` |

The joints are `thumb1` to `thumb4`, `index1` to `index5`, `middle1` to `middle5`, `ring1` to `ring5`, `little1` to
`little5`, and `palm`. The knuckle is `index2`, `middle2`, `ring2`, and `little2`, and the thumb's is `thumb2`. The tip
joints (`thumb4`, `index5`, and so on) do not bend.

The wrist is not a joint of `joints`. `wrist.move` moves the hand in meters and `wrist.turn` turns it about the wrist,
both in the grab point's frame: x right, y up, and z forward.

## The package

`items\items.json`. Every part is one of Unity's built-in shapes, so the package needs no other file.

```json
{
  "format": "tubekit.items",
  "version": 3,
  "minReader": 1,
  "materials": [
    { "id": "Teal", "color": [0.1, 0.55, 0.55], "roughness": 0.5 },
    { "id": "Orange", "color": [0.95, 0.45, 0.1], "roughness": 0.6 }
  ],
  "items": [
    {
      "id": "Handle",
      "kind": "prop",
      "name": "Handle",
      "mass": 0.3,
      "nodes": [
        { "name": "Body", "primitive": "cube", "materials": ["Teal"], "scale": [0.03, 0.03, 0.12],
          "colliders": [ { "shape": "box", "size": [1, 1, 1] } ] }
      ],
      "grab": { "points": [ { "name": "Grip", "node": "Body", "copyFrom": "Laser_Nstar", "copyPoint": "_MainGrip" } ] },
      "handShapes": [
        { "grabPoint": "Grip",
          "right": { "joints": { "middle2": [0.1305262, 0, 0, 0.9914449], "ring2": [0.1305262, 0, 0, 0.9914449],
                                 "little2": [0.1305262, 0, 0, 0.9914449] },
                     "wrist": { "move": [0, 0, 0.005] } },
          "left": { "joints": { "thumb2": [0.0871557, 0, 0, 0.9961947] } } }
      ],
      "vendo": { "description": "A handle with the hand shaped on it." }
    },
    {
      "id": "ShapedPistol",
      "kind": "firearm_from_template",
      "name": "Shaped Pistol",
      "nodes": [
        { "name": "Slide", "primitive": "cube", "materials": ["Orange"],
          "pos": [0, 0.0082, 0.092], "scale": [0.0255, 0.035, 0.184] }
      ],
      "firearm": { "template": "G17Gen3", "parts": [ { "role": "slide", "node": "Slide" } ], "hideTemplate": "bound" },
      "handShapes": [
        { "grabPoint": "_MainGrip",
          "right": { "joints": { "ring2": [0.0871557, 0, 0, 0.9961947], "little2": [0.0871557, 0, 0, 0.9961947] },
                     "wrist": { "turn": [0.0436194, 0, 0, 0.9990482] } },
          "left": { "joints": { "middle2": [0.0871557, 0, 0, 0.9961947] } } },
        { "grabPoint": "_MainGrip", "shape": "TRIGGER_PRESS",
          "right": { "joints": { "index2": [0.1564345, 0, 0, 0.9876883] } } }
      ],
      "vendo": { "description": "A pistol on the G17 with the hands shaped on its grip." }
    }
  ]
}
```

What each shape does:

- **The handle's grip** names the grab point by its `name`, `Grip`. Its right hand closes the middle, ring, and little
  fingers 15 degrees more than the laser's hold and sits 5 mm further forward. Its left hand bends the thumb's knuckle
  10 degrees.
- **The pistol's main grip** names the G17's grab point by its object's name, `_MainGrip`. The right hand closes the
  ring and little fingers 10 degrees more and turns 5 degrees about the grab point's x axis. The left hand closes its
  middle finger 10 degrees.
- **`TRIGGER_PRESS`** gives the right hand's trigger press a change of its own: the index finger bends 18 degrees more
  than the G17's press. That state no longer takes the main shape's changes. Its left hand has none of its own, so it
  follows the main shape: the G17's press with the left hand's main change.
- **Every other state** of the main grip, such as `TWOHANDED`, follows the main shape on both hands.

A hand starts from the game's shape of that grab point and state. `"base": "rest"` starts it from the game's open hand
instead, for a hold made from nothing. A state then does not follow it: give the states the hand needs their own.

## The code

`src\ShapedGrips.cs`, the plugin. It reads the package and lists its items in the VendO.

```csharp
// compile: file
using BepInEx;
using TubeKit;

[BepInPlugin("yourname.shapedgrips", "Shaped Grips", "1.0.0")]
[BepInDependency(TubeKitInfo.Guid, "1.0.0")]
public class ShapedGrips : BaseUnityPlugin
{
    void Awake()
    {
        var mod = TubeMod.Register(this);
        var pack = mod.Items.LoadPackage("items");
        if (!pack.Status.IsAvailable)
        {
            mod.Log.Error("Shaped Grips cannot read its items: " + pack.Status.Reason);
            return;
        }
        mod.Vendo.AddPackage(pack);
        // on a game build where TubeKit cannot shape hands, the items are built with the game's hands
        if (!ItemFeatures.Hands.IsAvailable)
            mod.Log.Info("The items have the game's hands: " + ItemFeatures.Hands.Reason);
        foreach (var skipped in pack.Skipped)
            mod.Log.Warning("Item " + skipped.Key + " was left out: " + skipped.Value);
    }
}
```

## What you see

The VendO lists the handle and the pistol. Held in a headset, the fingers sit where the changes put them, and a pulled
trigger bends the index finger further than the G17's. To see it without a headset, write a suite with `run.Hands` as
[hand-shape-test.md](hand-shape-test.md) shows: it puts a hand on each grip, holds `TRIGGER_PRESS`, reads the drawn
joints against the game's, and takes pictures.

## Notes

- **Names.** On a prop or an attachment a shape names the item's own grab point by its `name`. On a round, a magazine,
  or a gun it names the template's grab point by its object's name or its path, such as
  `G17Gen3_Slide/_SlideGrab_RearPalm`, and `(root)` for a grab point on the root, as a round has.
- **Mistakes.** A joint name the format does not know, or a change that is not a rotation of length 1 within 0.01,
  skips the item, with the reason in the log. A grab point or a state the item does not have is skipped with one
  warning that names it.
- **Version.** A package with `handShapes` sets `"version": 3` and keeps its `minReader`. A reader of format 2 ignores
  the shapes and builds the items with the game's hands.
- **Check it** before the game with `& $py -m tubekit_py verify items`, with `PYTHONPATH` set as
  [LLM.md](../LLM.md#convert-first-game-content) says. It reads the package with the game's rules.
- **The left hand.** Write it yourself. The game's left and right shapes are often not mirrors, so a right hand's change
  copied to the left does not always look the same. The editor's **Mirror** works it out from the game's shapes.
- **Not in this version.** No new states: a shape names the states the item's scripts set. No finger tracking. Nothing
  of the game's hand or gloves goes into the package or the zip.
