# A gun, a magazine, and a round on game templates, written by hand

A pistol on the game's G17, a 33-round magazine of the G17's fit, and a 9x19 load 10 % faster than the game's, as an
item package you write yourself, with a plugin that lists them and a suite that fires them. The game's own G17, its
magazine, and its round do the work. The package brings the look and the numbers. The same items made in the Unity
editor are [Your first pistol](../weenies/gun-first-pistol.md), [A magazine](../weenies/gun-magazine.md), and
[A round](../weenies/gun-round.md).

The format is in [ITEM_PACKAGE.md](../ITEM_PACKAGE.md#items-made-from-a-template). Start with
[item-package.md](item-package.md) if you have not loaded a package yet, and [firearm-test.md](firearm-test.md) for the
test calls.

## Read the templates first

You build each model in its template's frame, which you cannot see. A template sheet gives its parts and points in
numbers, read from your own game. In the mod's folder:

```powershell
& $py "$TK\tools\tubekit.py" templates --ids G17Gen3,GPistol_9mm_17rd_Magazine,Round_9x19mm_FMJ_115gr
```

The game starts on the desktop for a minute or two. Each template gets `<ID>.template.json` and `<ID>.md`: the objects
with their roles and boxes, the points, and the values a package can change. Read the `.md` tables. See
[TEMPLATE_SHEET.md](../TEMPLATE_SHEET.md). A sheet describes your own game: never ship it.

## The package

`items\items.json`. Every part is one of Unity's built-in shapes, so the package needs no other file.

```json
{
  "format": "tubekit.items",
  "version": 2,
  "minReader": 1,
  "materials": [
    { "id": "Brass", "color": [0.85, 0.65, 0.25], "roughness": 0.35, "metal": 1 },
    { "id": "Teal", "color": [0.1, 0.55, 0.55], "roughness": 0.6 },
    { "id": "Slate", "color": [0.2, 0.22, 0.26], "roughness": 0.5, "metal": 0.6 },
    { "id": "Orange", "color": [0.95, 0.45, 0.1], "roughness": 0.6 }
  ],
  "items": [
    {
      "id": "Sidearm9",
      "kind": "round",
      "name": "Sidearm 9x19 +P",
      "nodes": [
        { "name": "Cartridge", "primitive": "capsule", "materials": ["Brass"],
          "pos": [0, 0, 0.01485], "rot": [0.7071068, 0, 0, 0.7071068], "scale": [0.0099, 0.01485, 0.0099] }
      ],
      "round": { "template": "Round_9x19mm_FMJ_115gr", "velocityScale": 1.1 },
      "vendo": { "description": "A 9x19 load 10 % faster than the game's 115 grain." }
    },
    {
      "id": "Sidearm33",
      "kind": "magazine",
      "name": "Sidearm 33-round magazine",
      "mass": 0.12,
      "nodes": [
        { "name": "Body", "primitive": "cube", "materials": ["Teal"],
          "pos": [0, -0.08, 0], "scale": [0.028, 0.21, 0.038] }
      ],
      "magazine": { "template": "GPistol_9mm_17rd_Magazine", "capacity": 33, "colliders": "template" },
      "vendo": { "description": "A 33-round magazine of the G-pistol fit.", "related": ["Sidearm9"] }
    },
    {
      "id": "SidearmPistol",
      "kind": "firearm_from_template",
      "name": "Sidearm pistol",
      "mass": 0.9,
      "nodes": [
        { "name": "Frame", "primitive": "cube", "materials": ["Slate"],
          "pos": [0, -0.035, 0.085], "scale": [0.028, 0.03, 0.19],
          "colliders": [ { "shape": "box", "size": [1, 1, 1] } ] },
        { "name": "Grip", "primitive": "cube", "materials": ["Slate"],
          "pos": [0, -0.085, 0.035], "rot": [0.1564345, 0, 0, 0.9876884], "scale": [0.032, 0.1, 0.05],
          "colliders": [ { "shape": "box", "size": [1, 1, 1] } ] },
        { "name": "Slide", "primitive": "cube", "materials": ["Orange"],
          "pos": [0, 0.0082, 0.092], "scale": [0.0255, 0.035, 0.184],
          "colliders": [ { "shape": "box", "size": [1, 1, 1] } ] },
        { "name": "Muzzle", "pos": [0, 0.0115, 0.18] }
      ],
      "firearm": {
        "template": "G17Gen3",
        "parts": [ { "role": "frame", "node": "Frame" }, { "role": "slide", "node": "Slide" } ],
        "hideTemplate": "all",
        "colliders": "nodes",
        "points": { "muzzle": "Muzzle" }
      },
      "vendo": { "description": "A pistol on the G17, drawn by boxes.", "related": ["Sidearm33", "Sidearm9"] }
    }
  ]
}
```

What each item does:

- **The round** is the case head at its origin, +z toward the bullet. With no `liveNodes` and `spentNodes`, its one part
  is drawn on a live round, and a spent case is the game's.
- **The magazine's** root is the point that meets the well. Its body hangs below it, where the game magazine's does.
  `colliders` `template` keeps the game magazine's colliders, which fit the well.
- **The pistol** is built in the G17's frame. `Frame` and `Slide` are bound by role, so the slide moves as the G17's
  slide. `Grip` has no binding, so it is fixed to the frame. `hideTemplate` `all` hides every renderer of the G17, and
  the nodes' box colliders replace the G17's. The muzzle point moves the G17's muzzle to the end of the slide.

## The code

`src\Sidearm.cs`, the plugin. It reads the package and lists its items in the VendO.

```csharp
// compile: file sidearm
using BepInEx;
using TubeKit;

[BepInPlugin("yourname.sidearm", "Sidearm", "1.0.0")]
[BepInDependency(TubeKitInfo.Guid, "1.0.0")]
public partial class Sidearm : BaseUnityPlugin
{
    internal TubeMod Mod;
    internal ItemPackage Package;

    void Awake()
    {
        Mod = TubeMod.Register(this);
        Package = Mod.Items.LoadPackage("items");
        if (!Package.Status.IsAvailable)
        {
            Mod.Log.Error("Sidearm cannot read its items: " + Package.Status.Reason);
            return;
        }
        Mod.Vendo.AddPackage(Package);
        foreach (var skipped in Package.Skipped)
            Mod.Log.Warning("Item " + skipped.Key + " was left out: " + skipped.Value);
#if !RELEASE
        AddSelfTests();
#endif
    }
}
```

`src\SelfTestSidearm.cs`, the suite. It builds the three items with `mod.Items.Build`, fills the magazine with the
round, seats it, chambers, and fires. The release build leaves out every `SelfTest*.cs` file.

```csharp
// compile: file sidearm
using System.Collections;
using TubeKit;
using UnityEngine;

public partial class Sidearm
{
    const string IndoorRange = "extref://footlong.base/Scene/Sandbox_IndoorRange";

    void AddSelfTests()
    {
        Mod.SelfTest.Suite("sidearm", Fire, new SelfTestOptions { TimeLimitSeconds = 900 });
    }

    IEnumerator Fire(SelfTestRun run)
    {
        run.Stage("the package", 30);
        foreach (var f in new[] { ItemFeatures.Rounds, ItemFeatures.Magazines, ItemFeatures.Firearms })
            if (!run.Check("the feature " + f.Name + " is available", f.IsAvailable, f.ToString())) yield break;
        var round = Package.Item("Sidearm9");
        var mag = Package.Item("Sidearm33");
        var pistol = Package.Item("SidearmPistol");
        if (!run.Check("the three items were read", round != null && mag != null && pistol != null)) yield break;

        run.Stage("loading the Indoor Range", 300);
        yield return run.LoadLevel(IndoorRange);

        run.Stage("ready to fire", 120);
        var head = Camera.main != null ? Camera.main.transform : null;
        Vector3 ahead = head != null ? Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized : Vector3.forward;
        Vector3 spot = (head != null ? head.position : new Vector3(0f, 1.5f, 0f)) + ahead * 0.9f + Vector3.down * 0.3f;
        var facing = Quaternion.LookRotation(ahead, Vector3.up);
        var gun = Mod.Items.Build(pistol, spot, facing);
        var magazine = Mod.Items.Build(mag, spot + Vector3.right * 0.25f, facing);
        if (!run.Check("the pistol and the magazine were built", gun != null && magazine != null)) yield break;

        var arms = run.Arms;
        // what goes with what, by the game's item definitions, the package's own items first
        run.Check("the pistol takes the package's magazine", arms.MagazineFor(pistol.ContentId, Package) == mag.ContentId);
        run.Check("the pistol fires the package's round", arms.RoundFor(pistol.ContentId, Package) == round.ContentId);
        arms.Steady(gun.Root);
        int capacity = mag.Magazine.Capacity ?? arms.Capacity(mag.ContentId);
        int held = arms.Fill(magazine.Root, round.ContentId, capacity);
        run.Check("the magazine holds its capacity of " + capacity, held == capacity, held + " rounds");
        bool seated = false, chambered = false, semi = false;
        yield return arms.Insert(gun.Root, magazine.Root, ok => seated = ok);
        yield return arms.Chamber(gun.Root, ok => chambered = ok);
        yield return arms.Selector(gun.Root, SelfTestFireMode.Semi, ok => semi = ok);
        if (!run.Check("the pistol is ready to fire", seated && chambered && semi, $"seated {seated}, chambered {chambered}, semi {semi}")) yield break;

        run.Stage("five shots", 60);
        ShotReport shots = null;
        yield return arms.Fire(gun.Root, 5, r => shots = r);
        run.Check("five shots fired", shots.ShotsFired == 5 && shots.Problem == null, shots.ToString());
        run.Check("a case ejected for each", shots.CasesEjected == 5, shots.CasesEjected + " cases");
        run.Check("27 rounds left in the magazine", shots.RoundsLeft == 27, shots.RoundsLeft + " left");
        // the game's 9x19 leaves a G17 at about 337 m/s: this load is VelocityScale times that
        float expect = 337f * (round.Round.VelocityScale ?? 1f);
        run.Check("the muzzle velocity is " + expect.ToString("F0") + " m/s within 5 %", Mathf.Abs(shots.MeanVelocity - expect) <= 0.05f * expect,
                  shots.MeanVelocity.ToString("F1") + " m/s");
        run.Check("the pistol stayed where it was", shots.MaxDriftMeters < 0.005f, (shots.MaxDriftMeters * 1000f).ToString("F1") + " mm at most");
        yield return run.Picture("sidearm", gun.Root.transform.position + gun.Root.transform.right * 0.4f, gun.Root.transform.position, 40f);
    }
}
```

## What you see

The VendO lists the pistol with the magazine, the round, and the G17's own magazines and rounds beside it.
`tubekit.py test --suite sidearm` fires five shots at the far wall of the Indoor Range:

```text
stage: five shots (limit 60 s)
check 10 PASS five shots fired: 5 of 5 shots, 0 dry, 371.2 m/s mean of 5, 5 cases, 27 left, bolt 0.998, closed, moved 0 mm, drift at most 0.0 mm
check 11 PASS a case ejected for each: 5 cases
```

The numbers are those of your game.

## Notes

- **The template does the work.** The action, the trigger, the feed, recoil, the sounds, the effects, the hands' hold,
  and the physics are the G17's. A value the package leaves out is the template's.
- **Bindings.** A `role` finds the template's object from its own data. `part` names an object of the sheet, such as
  `G17Gen3_Slide`. A role the template does not have is skipped with a warning in the log. Add `"pivot": true` to a
  binding whose node is not where the template's part is, such as a trigger of a layout of your own: the template's
  part is moved to the node's origin and turns there. The slide, the bolt, and the barrel do not take it.
- **Points.** `action` moves the chamber, and the slide, the barrel, and the well with it. `mainGrip`, `foreGrip`,
  `stock`, and `rail:<name>` move those points of the template. `foreGrip2` to `foreGrip9` (TubeKit 1.4.0) add extra
  holds of the template's fore grip, each at its node.
- **A mod's code may build them** with `mod.Items.Build(packageItem, position, rotation)`, as the suite does. It returns
  null, with a line in the log that names the template and what is wrong, when one cannot be built.
- **Features.** `ItemFeatures.Rounds`, `Magazines`, and `Firearms` say whether this game build lets TubeKit make each
  kind. An item of an unavailable kind is not listed.
- **Other kinds of action.** A pump gun, a bolt action, a break action, a rolling block, and a revolver are
  templates too, each with roles of its own, such as `bolt`, `barrel`, `breechBlock`, or `cylinder`. See
  [ITEM_PACKAGE.md](../ITEM_PACKAGE.md#a-gun-on-a-template).
- **Sounds** are the template's. `firearm.shotSoundFrom` takes the shot sound of another game gun.
- **Saves.** These items are not written into saves. A round of yours in a game magazine or chamber is saved as the
  game round it was made from.
- **A cartridge of its own.** `definitions` adds a caliber or a magazine fit of the mod's own. See
  [ITEM_PACKAGE.md](../ITEM_PACKAGE.md#definitions).
