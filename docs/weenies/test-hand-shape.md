# Check a hand shape in a test

A test that shows the hand on a grip and takes its picture.

A hand shape is how the player's fingers close on your item's grip. On the desktop there are no hands, so TubeKit's
test calls for hands, `run.Hands`, put the game's own hand on a grab point of an item, as it draws a hand that holds
it, read every joint of it, hold a state such as the trigger pressed, and take pictures. This page checks a pistol's
grip against the game gun it is made from.

A mod made in Unity needs none of this: **Test in Game** shows and pictures the hands on every shaped grip by itself.
See [Testing in the game](../UNITY.md#testing-in-the-game). This page is for a code mod whose item package was written
by hand.

## What you need

- [A self-test in code](test-self-test.md), done: `C:\MyMod` with its suite `main`.
- In My Mod, an item package in `items` with a pistol `MyPistol` made on the game's `G17Gen3`, whose main grip has
  hand shapes, and a plugin that loads the package and lists it in the VendO.
  [gun-from-template.md](../recipes/gun-from-template.md) and
  [hand-shapes-by-hand.md](../recipes/hand-shapes-by-hand.md) show such a package. This page's pistol closes the right
  hand's ring finger 10 degrees more than the game's G17, and bends the index finger 18 degrees more in the trigger
  state:

  ```json
  "handShapes": [
    { "grabPoint": "_MainGrip",
      "right": { "joints": { "ring2": [0.0871557, 0, 0, 0.9961947] } } },
    { "grabPoint": "_MainGrip", "shape": "TRIGGER_PRESS",
      "right": { "joints": { "index2": [0.1564345, 0, 0, 0.9876883] } } }
  ]
  ```

- The game closed. No headset is needed.

## The suite

1. Make a new file `SelfTestGrip.cs` in `C:\MyMod\src`, with this in it, and save.

   ```csharp
   // compile: file
   using System.Collections;
   using TubeKit;
   using UnityEngine;

   namespace MyMod
   {
       // the suite "grip": the right hand on the game's G17 and on My Mod's pistol, compared joint by joint
       internal static class SelfTestGrip
       {
           internal static void Add(TubeMod mod)
           {
               mod.SelfTest.Suite("grip", Grip, new SelfTestOptions { TimeLimitSeconds = 600 });
           }

           static IEnumerator Grip(SelfTestRun run)
           {
               run.Stage("the game's pistol and mine", 90);
               run.Check("hand shapes work on this game build", ItemFeatures.Hands.IsAvailable, ItemFeatures.Hands.ToString());
               // the content ID of the package's item MyPistol
               string myPistol = "extref://" + run.Mod.ContentModule + "/Item/MyPistol";
               var head = Camera.main != null ? Camera.main.transform : null;
               Vector3 ahead = head != null ? Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized : Vector3.forward;
               // mine 1.2 m above the floor in front of the player, the game's farther ahead. On the desktop the head
               // is at the floor, so the floor is found by a ray down from above it
               Vector3 under = head != null ? head.position : Vector3.zero;
               float floor = Physics.Raycast(under + Vector3.up * 2f, Vector3.down, out RaycastHit hit, 12f, ~0, QueryTriggerInteraction.Ignore) ? hit.point.y : under.y;
               Vector3 spot = new Vector3(under.x, floor + 1.2f, under.z) + ahead * 0.45f;
               GameObject game = null, mine = null;
               yield return run.Spawn("G17Gen3", spot + ahead * 0.5f, g => game = g);
               yield return run.Spawn(myPistol, spot, g => mine = g);
               if (!run.Check("both pistols spawned", game != null && mine != null)) yield break;
               game.transform.rotation = mine.transform.rotation = Quaternion.LookRotation(ahead, Vector3.up);
               run.Arms.Steady(game);
               run.Arms.Steady(mine);

               // the right hand on each main grip, read joint by joint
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

               // the trigger state held, as when the player pulls the trigger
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
   }
   ```

2. Open `src\SelfTestMyMod.cs`. In `Add`, under the line that names the suite `main`, add the line
   `SelfTestGrip.Add(mod);`, and save.

3. In PowerShell, run the suite `grip`:

   ```powershell
   cd C:\MyMod
   .\tools.cmd test --suite grip
   ```

   The game starts in a window and goes to the Hub. The right hand appears on the game's pistol, then on yours, then
   pulls your pistol's trigger. The window ends like this:

   ```text
   self-test yourname.mymod:grip: 9 passed, 0 failed
   PASS yourname.mymod:grip: 9 passed (60 s)
   ```

4. Open `C:\MyMod\selftest_out\yourname.mymod.grip`.

   `grip_grip.png` shows your pistol from its right with the hand on its grip, and `grip_trigger.png` from its left
   with the trigger pressed. Look at both: a check sees that the hand is in the picture, not that it looks right.

## The calls

| Call | What it does |
| --- | --- |
| `run.Hands.Show(item, grabPoint, hand)` | Puts the game's hand on the grab point, at the item's shape. `_MainGrip` is a gun's main grip. Hold the item still with `run.Arms.Steady` first, or it falls. |
| `run.Hands.Read()` | Every joint of the shown hand, by its name, such as `index2` and `ring2`, from the wrist out. |
| `run.Hands.Blend(state, value)` | Holds a state of the hand, such as `TRIGGER_PRESS`, at a value from 0 to 1. |
| `run.Hands.Picture(name, side)` | A picture of the hand and its item from that side. True when the wrist and the index fingertip are in it, with nothing of the level in front of them. |
| `run.Hands.Clear()` | Takes the hand away. The end of the suite does it too. |

One hand at a time: a second `Show` takes the first hand away.

## Read the result

A shape made from the game's starts from the game's numbers, so compare your grip with the game item's. A joint you
changed reads as the game's turn plus your change, and a joint you did not change reads as the game's, within a
fraction of a degree. That is what the checks above test: 10 degrees more on `ring2`, nothing on `middle2`.

## If it did not work

| You see | Do this |
| --- | --- |
| `FAIL ... both pistols spawned` | The package or `MyPistol` was not loaded. Look in `LogOutput.log` beside the results for the package's line and its skipped items. |
| `FAIL ... the ring finger closes 10 degrees more` with another number | The package's `handShapes` give another turn, or name another grab point. Check the joint and `grabPoint` in `items.json`. |
| `FAIL hand shapes work on this game build` | TubeKit's hand shapes are off on this game build. The detail says why. TubeKit has to change for it: report it. |

## Next

- [hand-shape-test.md](../recipes/hand-shape-test.md): the same suite as a complete mod, and more on readings and
  states.
- [Test in Game from Unity](test-in-game-unity.md): the generated test, which pictures every shaped grip.
- [The testing reference](../reference/testing.md#selftesthands): every call of `run.Hands`.
