# Patch the game directly when TubeKit has no call for it

Some mods change the game's own behavior, and TubeKit has no call for it. Then the mod patches a game method with
HarmonyX. Such a patch is the part of a mod most likely to break on a game update, and the one part that does not move
to another host with TubeKit. Keep it small, alone in one file, and defensive, so a game update turns one feature off
with a reason instead of crashing the game.

## The pattern

1. One class per patched feature, in its own file. Nothing else in the mod names the game's types.
2. Find the target at run time, with a check that it is the method you expect. Find an ordinary method by its type and
   name. Find a method the compiler made (a local function, a lambda, an iterator's or an async method's body) by its
   shape, as [Targets the compiler made](#targets-the-compiler-made) shows. Throw a clear exception when it is not
   there, or when more than one method fits.
3. Apply it through `mod.TryPatch`. It patches under a Harmony instance of its own, with the ID `<GUID>/<feature>`, such
   as `yourname.hubhello/Hub greeting`. A throw takes out every patch of that feature and nothing else of the mod,
   marks the feature unavailable with the reason, logs one warning, and the mod goes on.
4. Guard the patch body. An exception in a patch runs inside the game's own code.
5. Read the mod's setting inside the patch, so the player can switch it at run time.

## The code

This example patches `Start` of the Hub's music controller, the class RETUBED's modding guide uses in its own example.
It writes a line each time the Hub starts, when the setting is on.

`src\HubHello.cs`:

```csharp
// compile: file hubhello
using BepInEx;
using BepInEx.Configuration;
using TubeKit;

[BepInPlugin("yourname.hubhello", "Hub Hello", "1.0.0")]
[BepInDependency(TubeKitInfo.Guid, "0.1.0")]
public class HubHello : BaseUnityPlugin
{
    internal static TubeMod Mod;
    internal static ConfigEntry<bool> Greet;

    void Awake()
    {
        Mod = TubeMod.Register(this);
        Greet = Config.Bind("General", "Greet", true, "Writes a line each time the Hub starts.");
        Mod.Settings.AddPage("Hub Hello").Toggle(Greet, "Greet");

        Feature greeting = Mod.TryPatch("Hub greeting", HubGreetingPatch.Apply);
        if (greeting.IsAvailable)
            Mod.Log.Info("Hub Hello is loaded.");
        // Otherwise TryPatch has written one warning with the reason. The rest of the mod still works.
    }
}
```

`src\HubGreetingPatch.cs`, the only file that knows the game's code:

```csharp
// compile: file hubhello
using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

static class HubGreetingPatch
{
    const string TargetType = "Footlong.HubMusicController";
    const string TargetMethod = "Start";

    // Called by TryPatch. Throw when the game is not as the mod knows it.
    internal static void Apply(Harmony harmony)
    {
        Type type = AccessTools.TypeByName(TargetType);
        if (type == null)
            throw new MissingMemberException(TargetType + " is not in this game build");
        MethodInfo target = AccessTools.DeclaredMethod(type, TargetMethod, Type.EmptyTypes);
        if (target == null || target.ReturnType != typeof(void))
            throw new MissingMethodException(TargetType, TargetMethod);
        harmony.Patch(target, postfix: new HarmonyMethod(typeof(HubGreetingPatch), nameof(Postfix)));
    }

    static void Postfix(object __instance)
    {
        try
        {
            if (!HubHello.Greet.Value) return;
            var component = __instance as Component;
            HubHello.Mod.Log.Info("The Hub is loaded: " + (component != null ? component.gameObject.scene.name : "?"));
        }
        catch (Exception e)
        {
            HubHello.Mod.Log.WarningOnce("greeting", "Hub greeting failed: " + e.GetType().Name + ": " + e.Message);
        }
    }
}
```

## What you see

Each time the Hub loads, the log has `The Hub is loaded: <scene>`. With **Greet** off in the ConfiguR app, it has none.

After a game update that renamed the class, the log has one warning at start, such as
`Hub greeting is off: this game build is not as the mod knows it (MissingMemberException: Footlong.HubMusicController
is not in this game build)`. The game and the rest of the mod run on.

## Targets the compiler made

Some code you may want to patch has no name of its own in the source: a local function inside a method, a lambda, or
the body of an iterator or async method. The compiler makes a method for it and names it by rules of its own, such as
`<Spin>g__Helper|5_0` for a local function `Helper` inside `Spin`. Such a name is not portable:

- The numbers in it change when the outer method or its class changes, in any game update.
- RETUBED's converter renames these methods, such as `CG_Spin_g__Helper_5_0`, and the name can change between RETUBED
  releases. An official PC release of the game would keep the compiler's own name.

So find such a method by its shape: the name parts both forms share (`Spin` and `g__Helper`), static or not, the return
type, and the parameter types, and require exactly one match. The names below (`Acme.Garden.Sprinkler`, `Spin`,
`Helper`, `Nozzle`) are made up.

`src\SprinklerPatch.cs`:

```csharp
// compile: file
using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;

static class SprinklerPatch
{
    const string OuterType = "Acme.Garden.Sprinkler";
    const string ArgType = "Acme.Garden.Nozzle";

    // True for the compiler's name, <Spin>g__Helper|5_0, and for RETUBED's, CG_Spin_g__Helper_5_0.
    static bool NameFits(string name) =>
        name.IndexOf("Spin", StringComparison.Ordinal) >= 0 && name.IndexOf("g__Helper", StringComparison.Ordinal) >= 0;

    internal static MethodInfo Find()
    {
        Type outer = AccessTools.TypeByName(OuterType) ?? throw new MissingMemberException(OuterType + " is not in this game build");
        Type arg = AccessTools.TypeByName(ArgType) ?? throw new MissingMemberException(ArgType + " is not in this game build");
        var fits = AccessTools.GetDeclaredMethods(outer)
            .Where(m => NameFits(m.Name) && !m.IsStatic && m.ReturnType == typeof(void))
            .Where(m => { var p = m.GetParameters(); return p.Length >= 1 && p[0].ParameterType == arg; })
            .ToList();
        if (fits.Count != 1)
            throw new MissingMethodException(fits.Count == 0
                ? "Sprinkler.Spin has no local function Helper that takes a Nozzle"
                : fits.Count + " methods could be Sprinkler.Spin's Helper: " + string.Join(", ", fits.Select(m => m.Name)));
        return fits[0];
    }

    // An iterator's real body is the MoveNext of a class the compiler made. Harmony finds it from the method.
    internal static MethodInfo FindIteratorBody(Type outer, string iteratorName) =>
        AccessTools.EnumeratorMoveNext(AccessTools.DeclaredMethod(outer, iteratorName));

    internal static void Apply(Harmony harmony) =>
        harmony.Patch(Find(), prefix: new HarmonyMethod(typeof(SprinklerPatch), nameof(Prefix)));

    static bool Prefix() => true;
}
```

- **Captured variables.** A local function that uses the outer method's variables takes them as more parameters, often
  a struct by reference. Check the first parameters you know, and the count or kind of the rest.
- **Iterators and async methods.** Patching the method itself runs your patch once, when the state machine is made.
  The real body is `MoveNext`: `AccessTools.EnumeratorMoveNext` finds it for an iterator, and the method's
  `AsyncStateMachineAttribute` names the class for an async method.
- **What gameapi prints.** `find` and `show` hide these methods unless you add `--generated`. A method under a name
  RETUBED's converter made is labeled as a RETUBED name, and its `--patch` target already finds it by shape:
  `TargetMethod: AccessTools.FirstMethod(typeof(...), m => m.Name.Contains("Spin") && m.Name.Contains("g__Helper") &&
  ...)`. An iterator or async method gets a second target after `| MoveNext:` for its real body.

ShoulderTweaks patches a local function this way. See [EXAMPLES.md](../EXAMPLES.md).

## Notes

- **Find the target first.** Look it up in your own game files with [gameapi](find-game-api.md). `--patch` prints a
  Harmony target for each method.
- **Look it up by name, not by type.** `typeof(SomeGameClass)` in a patch class binds the DLL to that class. A string
  name and `AccessTools` keep the check in your hands.
- **A prefix that skips the game's code** returns `false`. Return `!setting.Value` to skip only while the setting is on.
  ShoulderTweaks does this. See [EXAMPLES.md](../EXAMPLES.md).
- **`TryPatchAll(feature, typeof(PatchClass))`** applies a `[HarmonyPatch]` class the same way, when the target can be
  named in an attribute.
- **Each feature its own `TryPatch`.** One missing method then turns off one feature, not the whole mod.
- **Several mods on one method.** Harmony runs every mod's patch. A prefix that skips the game's code changes what
  every other mod's patch on that method sees. Prefer a postfix where it does the job.
- **Ask for a call.** When many mods need the same patch, it belongs in TubeKit. Open an issue on TubeKit's repository.

See [reference/core.md](../reference/core.md#tubemodtrypatch), and RETUBED's modding guide,
[A minimal plugin](https://github.com/TimBuckrue/RETUBED/blob/main/docs/MODDING.md#a-minimal-plugin).
