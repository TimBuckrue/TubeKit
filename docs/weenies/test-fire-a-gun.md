# Fire a gun in a test

A test that loads, fires, and checks a gun with no hands.

On the desktop there are no hands to hold a gun. TubeKit's test calls for guns, `run.Arms`, do what hands do: hold the
gun still, fill a magazine, seat it, chamber a round, set the fire mode, and pull the trigger through the gun's own
parts. Each call reports what the gun did, so your checks can compare it with what it should do. This page fires the
game's G17 pistol from My Mod's self-test. The same calls fire a gun of your own.

## What you need

- [A self-test in code](test-self-test.md), done: `C:\MyMod` with its suite `main`.
- The game closed. No headset is needed.

## The suite

1. Make a new file `SelfTestFire.cs` in `C:\MyMod\src`, with this in it, and save. Its name starts with `SelfTest`, so
   the players' build leaves it out.

   ```csharp
   // compile: file
   using System.Collections;
   using TubeKit;
   using UnityEngine;

   namespace MyMod
   {
       // the suite "fire": the game's G17 loaded and fired five times in the Indoor Range, on the desktop
       internal static class SelfTestFire
       {
           const string IndoorRange = "extref://footlong.base/Scene/Sandbox_IndoorRange";

           internal static void Add(TubeMod mod)
           {
               mod.SelfTest.Suite("fire", Fire, new SelfTestOptions { TimeLimitSeconds = 600 });
           }

           static IEnumerator Fire(SelfTestRun run)
           {
               run.Stage("loading the Indoor Range", 300);
               yield return run.LoadLevel(IndoorRange);

               run.Stage("a gun and a magazine", 90);
               var arms = run.Arms;
               // the game's own magazine and round for the G17, found from its item definitions
               string magId = arms.MagazineFor("G17Gen3");
               string roundId = arms.RoundFor("G17Gen3");
               if (!run.Check("a magazine and a round for the G17", magId != null && roundId != null, magId + ", " + roundId)) yield break;
               // a spot 0.8 m in front of the player's head, a little lower
               var head = Camera.main != null ? Camera.main.transform : null;
               Vector3 ahead = head != null ? Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized : Vector3.forward;
               Vector3 spot = (head != null ? head.position : new Vector3(0f, 1.5f, 0f)) + ahead * 0.8f + Vector3.down * 0.25f;
               GameObject gun = null, mag = null;
               yield return run.Spawn("G17Gen3", spot, g => gun = g);
               yield return run.Spawn(magId, spot + Vector3.right * 0.25f, m => mag = m);
               if (!run.Check("the gun and the magazine spawned", gun != null && mag != null)) yield break;
               gun.transform.rotation = Quaternion.LookRotation(ahead, Vector3.up);

               // what hands would do: hold it, fill and seat the magazine, chamber a round, set single shots
               run.Check("the gun is held still", arms.Steady(gun));
               int held = arms.Fill(mag, roundId, 17);
               run.Check("the magazine holds 17 rounds", held == 17, held + " rounds");
               bool seated = false, chambered = false, semi = false;
               yield return arms.Insert(gun, mag, ok => seated = ok);
               run.Check("the magazine is seated", seated);
               yield return arms.Chamber(gun, ok => chambered = ok);
               run.Check("a round is chambered", chambered);
               yield return arms.Selector(gun, SelfTestFireMode.Semi, ok => semi = ok);
               run.Check("the gun is ready to fire", semi);

               // five pulls of the trigger, and what the gun did
               run.Stage("five shots", 60);
               ShotReport shots = null;
               yield return arms.Fire(gun, 5, r => shots = r);
               run.Check("five shots fired", shots.ShotsFired == 5 && shots.Problem == null, shots.ToString());
               run.Check("a case ejected for each", shots.CasesEjected == 5, shots.CasesEjected + " cases");
               run.Check("11 rounds left in the magazine", shots.RoundsLeft == 11, shots.RoundsLeft + " left");
               run.Check("the muzzle velocity is a 9 mm pistol's", shots.MeanVelocity > 300f && shots.MeanVelocity < 380f,
                         shots.MeanVelocity.ToString("F1") + " m/s");
               run.Check("the slide went all the way back", shots.BoltPeakTravel > 0.9f, shots.BoltPeakTravel.ToString("F3"));
               run.Check("the gun stayed where it was", shots.MaxDriftMeters < 0.005f, (shots.MaxDriftMeters * 1000f).ToString("F1") + " mm at most");

               // a picture of the gun from its right side, in selftest_out
               yield return run.Picture("gun", gun.transform.position + gun.transform.right * 0.4f, gun.transform.position, 40f);
           }
       }
   }
   ```

2. Open `src\SelfTestMyMod.cs`. In `Add`, under the line that names the suite `main`, add this line, and save.

   ```csharp
   // compile: no
   SelfTestFire.Add(mod);
   ```

3. In PowerShell, in the folder `C:\MyMod`, run the suite `fire`. `test.cmd` runs the suite `main`, so this uses
   `tools.cmd`, which runs any of TubeKit's tools on the mod:

   ```powershell
   cd C:\MyMod
   .\tools.cmd test --suite fire
   ```

   The game starts in a window, loads the Indoor Range, fires five shots at the far wall, and closes:

   ```text
   self-test yourname.mymod:fire: 14 passed, 0 failed
   PASS yourname.mymod:fire: 14 passed (75 s)
   ```

   `C:\MyMod\selftest_out\yourname.mymod.fire\yourname.mymod.fire.selftest.txt` has each check with what the gun
   did, such as `check 09 PASS five shots fired: 5 of 5 shots, 0 dry, 337.4 m/s mean of 5, 5 cases, 11 left, bolt
   0.999, closed, moved 0 mm, drift at most 0.0 mm`, and the folder has the picture `fire_gun.png`.

## The calls

| Call | What it does |
| --- | --- |
| `arms.Steady(gun)` | Holds the item where it is, as a hand would. The gun still fires, cycles, and ejects. Without it, a gun is thrown meters by its own recoil. |
| `arms.Fill(magazine, round, count)` | Fills a magazine with rounds, and returns how many it holds. |
| `arms.Insert(gun, magazine)` | Seats the magazine in the gun. |
| `arms.Chamber(gun)` | Works the action, so a round is in the chamber. |
| `arms.Selector(gun, mode)` | Sets the fire mode: `SelfTestFireMode.Semi` or `Auto`. |
| `arms.Fire(gun, pulls)` | Pulls the trigger that many times, waiting for the action between pulls. More pulls than rounds fires the gun empty. |
| `arms.FireAutomatic(gun, seconds)` | Holds the trigger for that long, in automatic mode. |
| `arms.MagazineFor`, `RoundFor`, `GunFor` | Find a magazine, a round, or a gun that goes with an item, from the game's item definitions. |

`Fire` gives a `ShotReport`: `ShotsFired`, `DryPulls` after the gun was empty, `CasesEjected`, `RoundsLeft`,
`MeanVelocity` in meters per second, `BoltPeakTravel` (1 is all the way back), `BoltHeldOpen`, `MaxDriftMeters`, and
`Problem`, which is null when every pull was made and measured.

## A gun of your own

Give your own item's content ID instead of `"G17Gen3"`. A mod with an item package gets it from the package:
`mod.Items.LoadPackage("items").Item("MyPistol").ContentId`. A mod made in Unity is tested this way by **Test in Game**
already: the build writes the suite for every gun, magazine, and round of the mod. Compare your gun with the game gun
it is made from: the same number of shots, a velocity within a few percent, and the same slide travel.

## If it did not work

| You see | Do this |
| --- | --- |
| `FAIL ... five shots fired` with a `Problem` in its detail | The detail names the part of the gun TubeKit could not find on this game build. TubeKit has to change for it: report it. |
| `the gun stayed where it was` fails | `arms.Steady(gun)` was left out, or called on another object. |
| `Give the suite with --suite <name>` | Run `.\tools.cmd test --suite fire` in `C:\MyMod`, as in step 3. |

## Next

- [Check a hand shape in a test](test-hand-shape.md): the hand on a grip.
- [firearm-test.md](../recipes/firearm-test.md): automatic fire, firing empty, and a magazine taken out and put back.
- [The testing reference](../reference/testing.md#selftestarms): every call of `run.Arms`.
