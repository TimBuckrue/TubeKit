# A button on the VendO's main page

Buttons of the mod's own on the VendO's main page, beside the game's SPAWNR, CONFIGUR, and RECYCLR. One runs the mod's
code, one opens the mod's settings page, one opens the mod's folder in the item spawner, and one opens an item's page.

## The code

`src\Targets.cs`:

```csharp
// compile: file
using System.Collections;
using BepInEx;
using BepInEx.Configuration;
using TubeKit;
using UnityEngine;

[BepInPlugin("yourname.targets", "Targets", "1.0.0")]
[BepInDependency(TubeKitInfo.Guid, "1.0.0")]
public class Targets : BaseUnityPlugin
{
    TubeMod mod;
    ConfigEntry<float> distance;

    void Awake()
    {
        mod = TubeMod.Register(this);

        // A setting, a folder, and an item, as in the other recipes.
        distance = Config.Bind("General", "Distance", 2f, new ConfigDescription("How far in front of the VendO a target lands, in meters.",
            new AcceptableValueRange<float>(1f, 10f)));
        var page = mod.Settings.AddPage("Targets");
        page.Slider(distance, "Distance");
        mod.Vendo.AddFolder(new VendoFolderDefinition
        {
            Id = "Targets",
            Name = "Targets",
            Parent = VendoFolderRef.Game("ToolsAndToys"),
        });
        var plate = mod.Vendo.Add(new VendoItemDefinition
        {
            Id = "Plate",
            Name = "Target Plate",
            Folders = { VendoFolderRef.Own("Targets") },
            Spawn = SpawnPlate,
        });

        // A button that runs the mod's code: a plate lands in front of the VendO that was pressed. Sandbox Only is
        // off, so it shows on every VendO, the Hub's too.
        mod.Vendo.AddButton(new VendoButtonDefinition
        {
            Id = "Targets",
            Name = "TARGETS",
            Color = new Color32(214, 118, 38, 255),
            PictureFile = mod.Paths.InPlugin("targets_button.png"),
            SandboxOnly = false,
            Press = VendoButtonAction.Run(press =>
            {
                var at = press.SpawnPosition + press.SpawnRotation * Vector3.forward * distance.Value;
                var built = mod.Items.Build(PlateSpec(), at, press.SpawnRotation);
                if (built == null) mod.Log.Warning("The target could not be built.");
            }),
        });

        // Buttons that open things, with no code of their own. Sandbox Only is on by default, so they show in
        // sandbox levels only.
        mod.Vendo.AddButton(new VendoButtonDefinition
        {
            Id = "TargetSetup", Name = "TARGET SETUP", Order = 1,
            Press = VendoButtonAction.OpenSettings(page),
        });
        mod.Vendo.AddButton(new VendoButtonDefinition
        {
            Id = "TargetShop", Name = "TARGET SHOP", Order = 2,
            Press = VendoButtonAction.OpenFolder(VendoFolderRef.Own("Targets")),
        });
        mod.Vendo.AddButton(new VendoButtonDefinition
        {
            Id = "TargetPlate", Name = "PLATE", Order = 3,
            Press = VendoButtonAction.OpenItem(plate),
        });
    }

    ItemSpec PlateSpec() => new ItemSpec
    {
        Name = "Target Plate",
        MassKg = 10f,
        Nodes =
        {
            new ItemNode
            {
                Name = "Plate",
                Mesh = mod.Items.PrimitiveMesh(PrimitiveType.Cube),
                Materials = new[] { mod.Items.GameMaterial("Target steel", color: new Color(0.3f, 0.3f, 0.32f)) },
                Scale = new Vector3(0.4f, 0.4f, 0.01f),
                Colliders = { new ItemCollider { Size = Vector3.one, Surface = "MildSteel_10mm" } },
            },
        },
    };

    IEnumerator SpawnPlate(VendoSpawnRequest request)
    {
        var built = mod.Items.Build(PlateSpec(), request.Position, request.Rotation);
        if (built == null) request.Fail("the plate could not be built");
        else request.Done(built.Root);
        yield break;
    }
}
```

Ship `targets_button.png` beside the DLL: list it in `tubekit.json` under `bundles`, which `build --install` and the
zip both put beside the DLL. A mod made in Unity
defines its buttons in the profile instead: see [UNITY.md](../UNITY.md).

## What you see

In the Hub, the VendO's main page has a **TARGETS** button after the game's own buttons, in orange, with the picture.
Press it, and a steel plate lands two meters in front of the VendO. In a sandbox level the page also has **TARGET
SETUP**, which opens the Targets page in the ConfiguR app, **TARGET SHOP**, which opens the Targets folder in the item
spawner, and **PLATE**, which opens the plate's page there. Back and Home in the VendO's header return to the main page.

## Notes

- **The picture.** The game's buttons show a picture of 1024 x 256 with the app's name drawn in it, on a clear
  background, on a button of the app's color. Draw yours the same way, with the name in it. Without `Picture` or
  `PictureFile`, TubeKit writes `Name` on the button in the VendO's own font. A file that cannot be read is one warning
  in the mod's log, and the name shows instead.
- **Sandbox Only.** `SandboxOnly` is true by default: the button shows only on the VendOs of sandbox levels. Set it to
  false and the button shows on every VendO: the Hub's, sandbox levels', and Facility runs', where the game's items
  cost resources. A sandbox level of a mod counts as a sandbox level. The Hub's onboarding VendO, the first one a new
  player meets, never has mod buttons.
- **Other places.** `ShowIn` names the places one by one, such as `VendoButtonPlaces.Hub` alone. `SandboxOnly` sets
  it to `Sandbox` or `Everywhere`, so set one of the two, not both.
- **Changed.** A button used to show in the Hub and sandbox levels by default. A mod written for that builds as it is
  and now shows its buttons in sandbox levels only. Set `SandboxOnly = false` to show them everywhere.
- **The Hub and items.** The Hub's VendO lists only unlocked items, so a folder of mod items opens empty there. That is
  why the folder and item buttons above keep Sandbox Only on.
- **A full page.** The main page shows four rows of three buttons and scrolls when there are more. The game's buttons
  never move: the mods' buttons come after them, by `Order` and then in the order they were added, across every mod.
- **Each VendO.** Every VendO of a level shows the buttons, and so does a VendO that appears while a level runs. The
  press says which one in `press.Vendo`, `press.SpawnPosition`, and `press.Place`. A press can also open things in that
  VendO with `press.OpenSettings`, `press.OpenFolder`, `press.OpenItem`, and `press.GoHome`.
- **Showing and hiding.** `AvailableWhen` is read when a VendO starts and at `mod.Vendo.Refresh()`. Call `Refresh` after
  the condition changed. `TubeMod.Disable` takes the mod's buttons off every page.
- **Status.** `button.Status` is Available while VendOs can show it, Off while the mod is off or `AvailableWhen` says no,
  and Unavailable with the reason for a definition that cannot work, such as an ID with spaces. `button.ShownIn` counts
  the VendOs that show it now, and `button.Pressed` is raised after each press.
- **Nothing is saved.** A button is not one of the game's apps in any save, and a CHIP never carries it.
- **A self-test** presses the button as the player does with `run.PressVendoButton(button)`, which records one check:

```csharp
// compile: page
var button = mod.Vendo.AddButton(new VendoButtonDefinition { Id = "Ping", Name = "PING", SandboxOnly = false, Press = VendoButtonAction.Run(_ => { }) });
mod.SelfTest.Suite("buttons", run => Buttons(run, button));

static IEnumerator Buttons(SelfTestRun run, VendoButton button)
{
    yield return run.WaitForHub();
    run.Check("the button shows in the Hub", run.VendoButtonShown(button));
    yield return run.PressVendoButton(button);
    run.Check("one press", button.Presses == 1);
}
```

See [reference/vendo.md](../reference/vendo.md) and [self-test.md](self-test.md).
