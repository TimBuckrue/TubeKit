# Check a hand shape in a self-test

A suite that puts the player's hand on your gun's grip on the desktop, with no headset, and checks the shape your item
package gives it against the game gun it is made from. It reads the drawn hand on both guns, holds the trigger state,
and takes pictures. Start with [self-test.md](self-test.md) if you have not written a suite yet, and see
[hand-shapes-by-hand.md](hand-shapes-by-hand.md) for the package's `handShapes`. A mod made in the Unity editor gets a
test of every shaped grip written for it: see [UNITY.md](../UNITY.md#testing-in-the-game).

The package here has a pistol on G17Gen3, `MyPistol`, whose main grip closes the right hand's ring finger 10 degrees
more than the game's and bends its index finger 18 degrees more in the trigger state:

```json
"handShapes": [
  { "grabPoint": "_MainGrip",
    "right": { "joints": { "ring2": [0.0871557, 0, 0, 0.9961947] } } },
  { "grabPoint": "_MainGrip", "shape": "TRIGGER_PRESS",
    "right": { "joints": { "index2": [0.1564345, 0, 0, 0.9876883] } } }
]
```

## The code

`src\Grips.cs`, the plugin. The `#if` keeps the suite out of the release build.

```csharp
// compile: file grips
using BepInEx;
using TubeKit;

[BepInPlugin("yourname.grips", "Grips", "1.0.0")]
[BepInDependency(TubeKitInfo.Guid, "1.0.0")]
public partial class Grips : BaseUnityPlugin
{
    internal TubeMod Mod;
    internal ItemPackage Package;

    void Awake()
    {
        Mod = TubeMod.Register(this);
        Package = Mod.Items.LoadPackage("items");
        Mod.Vendo.AddPackage(Package);
#if !RELEASE
        AddSelfTests();
#endif
    }
}
```

`src\SelfTestGrips.cs`, the suite. The release build leaves out every `SelfTest*.cs` file.

```csharp
// compile: file grips
using System.Collections;
using TubeKit;
using UnityEngine;

public partial class Grips
{
    void AddSelfTests()
    {
        Mod.SelfTest.Suite("grip", Grip, new SelfTestOptions { TimeLimitSeconds = 600 });
    }

    IEnumerator Grip(SelfTestRun run)
    {
        run.Stage("the game's pistol and mine", 90);
        run.Check("hand shapes work on this game build", ItemFeatures.Hands.IsAvailable, ItemFeatures.Hands.ToString());
        var head = Camera.main != null ? Camera.main.transform : null;
        Vector3 ahead = head != null ? Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized : Vector3.forward;
        // yours 1.2 m above the floor in front of you, the game's farther ahead, out of the pictures' way. On the desktop
        // the head is at floor height, so the floor is found by a ray down from above it
        Vector3 under = head != null ? head.position : Vector3.zero;
        float floor = Physics.Raycast(under + Vector3.up * 2f, Vector3.down, out RaycastHit hit, 12f, ~0, QueryTriggerInteraction.Ignore) ? hit.point.y : under.y;
        Vector3 spot = new Vector3(under.x, floor + 1.2f, under.z) + ahead * 0.45f;
        GameObject game = null, mine = null;
        yield return run.Spawn("G17Gen3", spot + ahead * 0.5f, g => game = g);
        yield return run.Spawn(Package.Item("MyPistol").ContentId, spot, g => mine = g);
        if (!run.Check("both pistols spawned", game != null && mine != null)) yield break;
        game.transform.rotation = mine.transform.rotation = Quaternion.LookRotation(ahead, Vector3.up);
        run.Arms.Steady(game);
        run.Arms.Steady(mine);

        run.Stage("the grip", 60);
        bool shown = false;
        yield return run.Hands.Show(game, "_MainGrip", HandSide.Right, ok => shown = ok);
        HandReading before = run.Hands.Read();
        yield return run.Hands.Show(mine, "_MainGrip", HandSide.Right, ok => shown = ok);
        HandReading after = run.Hands.Read();
        if (!run.Check("the hand is on both grips", shown && before != null && after != null)) yield break;
        float ring = Quaternion.Angle(before.Joints["ring2"], after.Joints["ring2"]);
        run.Check("the ring finger closes 10 degrees more", Mathf.Abs(ring - 10f) < 1f, ring.ToString("F1") + " degrees");
        float middle = Quaternion.Angle(before.Joints["middle2"], after.Joints["middle2"]);
        run.Check("the middle finger is the game's", middle < 1f, middle.ToString("F1") + " degrees");
        bool seen = false;
        yield return run.Hands.Picture("grip", HandSide.Right, ok => seen = ok);
        run.Check("the picture shows the hand", seen);

        run.Stage("the trigger", 60);
        bool held = false;
        yield return run.Hands.Blend("TRIGGER_PRESS", 1f, ok => held = ok);
        HandReading pressed = run.Hands.Read();
        if (!run.Check("the trigger state is held", held && pressed != null)) yield break;
        float index = Quaternion.Angle(after.Joints["index2"], pressed.Joints["index2"]);
        run.Check("the trigger bends the index finger", index > 5f, index.ToString("F1") + " degrees");
        yield return run.Hands.Picture("trigger", HandSide.Left, ok => seen = ok);
        run.Check("the picture of the trigger shows the hand", seen);
        run.Hands.Clear();
    }
}
```

## What you see

The game opens in a window and goes to the Hub, where the suite runs. The right hand appears on the game's pistol, then
on yours, then pulls your pistol's trigger. The mod's log has one line per check, and the output folder holds two
pictures of your pistol with the hand on its grip, `grip_grip.png` from its right and `grip_trigger.png` from its
left (`<suite>_<name>.png`).

```text
stage: the grip (limit 60 s)
check 04 PASS the ring finger closes 10 degrees more: 10.0 degrees
check 05 PASS the middle finger is the game's: 0.0 degrees
self-test yourname.grips:grip: 9 passed, 0 failed
```

## Notes

- **Show.** `Show(item, grabPoint, hand)` gives the grab point to the game's own hand code, which draws the hand as it
  draws a hand that holds the item, with every state the item's scripts blend in. On the desktop the game keeps the
  hands switched off, so Show switches them on while a hand is shown. The grab point is named as a package names it: an
  object name such as `_MainGrip`, a path under the item, or your own grab point's `name`. Null takes a gun's main grip.
  Hold the item still with `run.Arms.Steady` first, or it falls while the hand is drawn on it.
- **Picture.** `run.Hands.Picture(name, side)` frames the shown hand and its item from that side, at a distance that
  shows both, and gives true only when the wrist and the index fingertip are inside the picture with nothing of the
  level in front of them. When the level is between, it lifts the camera first and says so in the log. Keep the item
  clear: place it above the floor, since the head is at floor height on the desktop, with other items farther ahead.
- **One hand at a time.** A second Show takes the first hand away. `Clear` takes the hand away and puts back what Show
  switched on. The suite's end does the same.
- **Read.** `Joints` holds each joint's drawn rotation by TubeKit's joint name, relative to its parent joint, the
  wrist's relative to the grab point. `WristPosition` is the wrist's place in the grab point's frame. These are the
  numbers a package's change is made on, so a changed joint reads as the game's rotation times your change:
  `before.Joints["ring2"] * change` is `after.Joints["ring2"]` within a fraction of a degree.
- **States.** `Blend(id, value)` holds every alternate of that blend ID at the value, against the item's own scripts,
  which otherwise set the trigger's states back to 0 while no hand holds the gun. A state with no change of its own in
  your package follows your main shape's changes. Hold it to see them carried through.
- **Compare with the game.** A shape made from the game's starts from the game's numbers, so read the game item's grip
  beside yours and check what you changed and what you did not.
- **Only in a self-test.** Outside a self-test run each call does nothing and logs one line.
