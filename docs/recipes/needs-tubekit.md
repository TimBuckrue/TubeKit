# State that a mod needs TubeKit

A mod that uses TubeKit says so with BepInEx's own attribute. BepInEx then loads TubeKit first, and refuses to load the
mod when TubeKit is missing or too old. RETUBED's Mods page reads the same attribute and tells the player.

## The code

`src\Needy.cs`:

```csharp
// compile: file
using BepInEx;
using TubeKit;

[BepInPlugin("yourname.needy", "Needy", "1.0.0")]
[BepInDependency(TubeKitInfo.Guid, "1.0.0")]   // TubeKit 1.0.0 or newer, or the mod does not load
public class Needy : BaseUnityPlugin
{
    void Awake()
    {
        var mod = TubeMod.Register(this);

        // A call newer than the minimum: check the module's feature instead of raising the minimum.
        if (TubeFeatures.Levels.IsAvailable)
            mod.Log.Info("Levels work here.");
        else
            mod.Log.Info("Needy runs without its level: " + TubeFeatures.Levels.Reason);

        // The game and RETUBED this runs on.
        if (!TubeGame.Info.IsKnownGameBuild)
            mod.Log.WarningOnce("build", "Needy was made for game build " + TubeKitInfo.BuiltForGameBuild
                + ". This is " + TubeGame.Info.GameBuild + ". Some parts may be off.");
    }
}
```

With TubeKit's template, the minimum comes from `tubekit.json`: `[BepInDependency(TubeKitInfo.Guid, ModInfo.TubeKit)]`.

`TubeKitInfo.Guid` is a constant, `"retubed.tubekit"`. It is compiled into the mod, so the mod's DLL names TubeKit even
when TubeKit is not installed.

## What players see

| The player has | BepInEx | RETUBED's Mods page |
| --- | --- | --- |
| TubeKit 1.0.0 or newer, on | Loads TubeKit, then the mod. | Nothing to fix. TubeKit's row counts the mods that use it. |
| No TubeKit | Does not load the mod. The log has a line like `Could not load [Needy 1.0.0] because it has missing dependencies: retubed.tubekit (v1.0.0 or newer)`. | The mod's row says what it needs. |
| An older TubeKit | The same. | The mod's row says it needs a newer TubeKit. |
| TubeKit turned off | The same. | The mod's row says what it needs. The page asks before TubeKit is turned off or uninstalled while mods need it. |

The mod never runs in those cases, so it needs no code for them. Say in the README that players install TubeKit first.

## Notes

- **The minimum.** Use the oldest TubeKit that has every call the mod makes. A call added later shows in the
  [reference](../reference/README.md) and in TubeKit's release notes.
- **Without a hard minimum.** Check `TubeFeatures.<Module>.IsAvailable` and the handle's `Status` at run time, as above.
- **A soft dependency** (`BepInDependency.DependencyFlags.SoftDependency`) loads the mod without TubeKit. Then the mod
  must not touch any TubeKit type when TubeKit is missing, or it fails to load. Use a hard dependency.

See [reference/core.md](../reference/core.md#tubekitinfo).
