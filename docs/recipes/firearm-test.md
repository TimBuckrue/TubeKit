# Fire a gun in a self-test

A suite that fires a gun on the desktop, with no headset and no hands: it spawns the game's G17, holds it still, fills
and seats a magazine, chambers a round, fires five shots, and checks what the gun did. The same calls fire a gun of
your own and check your own magazines and rounds. Start with [self-test.md](self-test.md) if you have not written a
suite yet.

## The code

`src\Range.cs`, the plugin. The `#if` keeps the suite out of the release build.

```csharp
// compile: file range
using BepInEx;
using TubeKit;

[BepInPlugin("yourname.range", "Range", "1.0.0")]
[BepInDependency(TubeKitInfo.Guid, "1.0.0")]
public partial class Range : BaseUnityPlugin
{
    internal TubeMod Mod;

    void Awake()
    {
        Mod = TubeMod.Register(this);
#if !RELEASE
        AddSelfTests();
#endif
    }
}
```

`src\SelfTestRange.cs`, the suite. The release build leaves out every `SelfTest*.cs` file.

```csharp
// compile: file range
using System.Collections;
using TubeKit;
using UnityEngine;

public partial class Range
{
    const string IndoorRange = "extref://footlong.base/Scene/Sandbox_IndoorRange";

    void AddSelfTests()
    {
        Mod.SelfTest.Suite("fire", Fire, new SelfTestOptions { TimeLimitSeconds = 600 });
    }

    IEnumerator Fire(SelfTestRun run)
    {
        run.Stage("loading the Indoor Range", 300);
        yield return run.LoadLevel(IndoorRange);

        run.Stage("a gun and a magazine", 90);
        var arms = run.Arms;
        // the game's own magazine and round for the G17, from its item definitions
        string magId = arms.MagazineFor("G17Gen3");
        string roundId = arms.RoundFor("G17Gen3");
        if (!run.Check("a magazine and a round for the G17", magId != null && roundId != null, magId + ", " + roundId)) yield break;
        var head = Camera.main != null ? Camera.main.transform : null;
        Vector3 ahead = head != null ? Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized : Vector3.forward;
        Vector3 spot = (head != null ? head.position : new Vector3(0f, 1.5f, 0f)) + ahead * 0.8f + Vector3.down * 0.25f;
        GameObject gun = null, mag = null;
        yield return run.Spawn("G17Gen3", spot, g => gun = g);
        yield return run.Spawn(magId, spot + Vector3.right * 0.25f, m => mag = m);
        if (!run.Check("the gun and the magazine spawned", gun != null && mag != null)) yield break;
        gun.transform.rotation = Quaternion.LookRotation(ahead, Vector3.up);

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

        yield return run.Picture("gun", gun.transform.position + gun.transform.right * 0.4f, gun.transform.position, 40f);
    }
}
```

A gun that does not load itself is worked as a hand works it. This suite, in the same class, loads the game's M24A1
bolt action, fires it, and works its bolt after the shot. Add `Mod.SelfTest.Suite("bolt", Bolt);` to `AddSelfTests`
to run it.

```csharp
// compile: file range
using System.Collections;
using TubeKit;
using UnityEngine;

public partial class Range
{
    IEnumerator Bolt(SelfTestRun run)
    {
        run.Stage("loading the Indoor Range", 300);
        yield return run.LoadLevel(IndoorRange);
        var arms = run.Arms;
        string roundId = arms.RoundFor("M24A1");
        var head = Camera.main != null ? Camera.main.transform : null;
        Vector3 ahead = head != null ? Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized : Vector3.forward;
        Vector3 spot = (head != null ? head.position : new Vector3(0f, 1.5f, 0f)) + ahead * 1.0f + Vector3.down * 0.25f;
        GameObject gun = null;
        yield return run.Spawn("M24A1", spot, g => gun = g);
        if (!run.Check("the rifle spawned", gun != null && roundId != null, roundId)) yield break;
        gun.transform.rotation = Quaternion.LookRotation(ahead, Vector3.up);
        arms.Steady(gun);
        run.Check("it is a bolt action", arms.ActionKind(gun) == "boltAction", arms.ActionKind(gun));

        // the bolt up and back, five rounds into its magazine, the bolt forward and down: it feeds the first
        bool open = false, closed = false, safeOff = false;
        int loaded = 0;
        yield return arms.OpenAction(gun, ok => open = ok);
        yield return arms.LoadRounds(gun, roundId, 5, n => loaded = n);
        yield return arms.CloseAction(gun, ok => closed = ok);
        yield return arms.Selector(gun, SelfTestFireMode.Semi, ok => safeOff = ok);
        run.Check("loaded and closed", open && closed && safeOff && loaded == 5, loaded + " rounds");

        ShotReport shot = null;
        yield return arms.Fire(gun, 1, r => shot = r);
        run.Check("one shot", shot.ShotsFired == 1 && shot.MeanVelocity > 0f, shot.ToString());
        ActionReport worked = null;
        yield return arms.Cycle(gun, r => worked = r);
        run.Check("the case leaves and the next round feeds", worked.CasesOut == 1 && worked.Chambered, worked.ToString());
    }
}
```

`LoadRounds` puts loose rounds in one at a time through the game's own loading: into a tube or a bolt action's
magazine, else into the chambers. `OpenAction`, `CloseAction`, and `Cycle` work the bolt, a pump's fore-end, a break
action's barrels, a rolling block's block, or a revolver's cylinder. `Cock` thumbs a hammer back, and `Unload` takes
what is in the open chambers out, as a hand plucks a case from a break action or pushes a revolver's ejector rod.
`ActionReport` says how many cases and live rounds left the gun, and whether a round is chambered.

## What you see

The game opens in a window, goes to the Hub, loads the Indoor Range, and fires five shots at the far wall. The mod's
log has one line per check.

```text
stage: five shots (limit 60 s)
check 09 PASS five shots fired: 5 of 5 shots, 0 dry, 337.4 m/s mean of 5, 5 cases, 11 left, bolt 0.999, closed, moved 0 mm, drift at most 0.0 mm
check 10 PASS a case ejected for each: 5 cases
self-test yourname.range:fire: 14 passed, 0 failed
```

## Notes

- **Steady.** An unheld gun is thrown meters by the recoil of a magazine's worth of shots. `Steady` holds it where it
  is, and the gun still fires, cycles, and ejects. A gun and its seated magazine move as one body, so steady the gun
  before or after inserting. `MaxDriftMeters` in the report says how far it ever went. The hold ends with the suite.
- **The trigger.** `Fire` pulls the trigger through the gun's own fire control, so the sear, the hammer, the bolt, and
  the feed run as in a hand. It waits for the action between pulls. Ask for more pulls than the gun holds to fire it
  empty: then `ShotsFired` is the rounds it had, `DryPulls` the pulls after it was empty, and `BoltHeldOpen` says
  whether the slide locked back.
- **Automatic.** Set the selector with `arms.Selector(gun, SelfTestFireMode.Auto)`, then `arms.FireAutomatic(gun, 0.5f,
  r => ...)` holds the trigger for half a second. `RoundsPerMinute` is the rate.
- **Your own items.** The calls take any gun, magazine, and round: the game's and a mod's. Item IDs are content IDs, such
  as your own `PackageItem.ContentId`, or the game's item names. Compare a gun of yours with the game gun it is made
  from: the same shots, a velocity within a few percent, and the same hold-open.
- **What goes with what.** `MagazineFor(gun)`, `RoundFor(gun or magazine)`, and `GunFor(magazine or round)` find a
  match by the game's item definitions and return its content ID. Give a package as the second argument, and its own
  items come first. `MagazineFor(gun, null, roundId)` finds a magazine that also holds that round. `HasMode(gun,
  SelfTestFireMode.Auto)` says whether a gun has an automatic mode, `Capacity(magazine)` how many rounds a magazine
  holds, and `BaseVelocity(round)` a round's base muzzle velocity. Each returns null, false, -1, or 0 with one log line
  that says why when it finds nothing.
- **The package's numbers.** `PackageItem.Round`, `Magazine`, and `Firearm` say what the package gives: a round's
  `Velocity`, `VelocityScale`, `Projectiles`, and `Caliber`, a magazine's `Capacity`, `Fit`, and `Calibers`, and a gun's
  `Calibers` and `Fits`. Null or empty means the template's. Compare what a gun did with them.
- **The report.** A shot is a pull after which a projectile left the gun. `Problem` is null when every pull was made and
  measured. A pull that does not fire is not a problem: check `ShotsFired` and `DryPulls`. When a hook TubeKit needs
  is not there on a game build, `Problem` says which, and `run.Arms.Hooks` lists each hook's feature.
- **A magazine back in.** A magazine just taken out is refused by every well for a moment, as in the game. `Insert`
  waits that out, so `Release`, `Fill`, and `Insert` again tops a gun up to a full magazine and one in the chamber.
- **Guns that do not load themselves.** A pump gun, a bolt action, a break action, a rolling block, and a revolver
  fire one shot a pull on a closed action, and then dry until the action is worked with `Cycle`. `Chamber` and `Feed`
  are for self-loading guns. A pump gun's fore-end is locked while its hammer is cocked: pull the trigger once on the
  empty chamber first, as a hand presses the release. A revolver fires double action: its hammer stays back only under
  a thumb, so `Cock` says so for a revolver. `ActionPosition` says how far an action is open, `IsCocked` whether the
  hammer is back, and `IsChambered` whether a live round is in the chamber, for a check's detail.
- **A headset's pace.** On the desktop the game can run at a thousand frames a second, and a gun worked by hand was
  made for a headset's 72 to 120. Give its suite `new SelfTestOptions { FrameRate = 90 }`: the run holds that pace for
  the suite, puts it back after, and fails the first check when the pace is more than 10 % off.
- **Only in a self-test.** Outside a self-test run each call does nothing and logs one line.
