# When TubeKit has no call for it

Finding the game's classes and patching the game, small and safe.

TubeKit has calls for settings, the VendO, items, levels, and the rest of these pages. For anything else, a mod changes
the game's own code while it runs, with a patch: HarmonyX, which comes with BepInEx, runs your method before or after
one of the game's. This is beyond TubeKit. TubeKit cannot keep such a patch working: a game update that renames or
changes the method breaks it. So keep each patch small, alone in its own file, and written so that a broken patch
turns one feature off with one line in the log while the rest of the mod and the game run on.

Look in the [API reference](../reference/README.md) first. When TubeKit has a call for the task, use the call.

## What you need

- [Your first code mod](code-first-mod.md), done: `C:\MyMod`.

## 1. Find the game's method

TubeKit's tool gameapi lists the game's classes and their members from your own game files, signatures only. Build its
index once per RETUBED version and game build. In PowerShell:

```powershell
C:\RETUBED\app\python\python.exe C:\RETUBED\recompdata\mods\BepInEx\plugins\H3VR2-TubeKit\tools\gameapi\gameapi.py --retubed C:\RETUBED
```

```text
RETUBED 0.2.20, game build v200599
Index: C:\Users\<you>\TubeKit\gameapi\0.2.20_v200599
Generated from your own game files, for your own use. Do not publish.
```

Then search it by a word of your task. This page patches the moment the Hub starts its music, a class of the game
named `HubMusicController`:

```powershell
C:\RETUBED\app\python\python.exe C:\RETUBED\recompdata\mods\BepInEx\plugins\H3VR2-TubeKit\tools\gameapi\gameapi.py find Start --type HubMusicController --kind method --patch
```

```text
Footlong.HubMusicController  (Footlong)
    private void Start();  // Unity message
        patch: [HarmonyPatch(typeof(Footlong.HubMusicController), "Start", new Type[0])]
```

The class's full name is `Footlong.HubMusicController`, and `Start` takes nothing and returns nothing. Never publish
the index or share it: it is made from the game's files.

## 2. Write the patch in a file of its own

`src\MyHubGreeting.cs`:

```csharp
// compile: file
using System;
using System.Reflection;
using HarmonyLib;
using TubeKit;
using UnityEngine;

namespace MyMod
{
    // the only file of My Mod that knows the game's code: a line in the log each time the Hub starts
    internal static class MyHubGreeting
    {
        const string TargetType = "Footlong.HubMusicController";
        const string TargetMethod = "Start";
        static TubeMod mod;

        internal static void Add(TubeMod m)
        {
            mod = m;
            // TryPatch runs Apply. When Apply throws, the feature is off with one warning, and the mod runs on
            Feature greeting = mod.TryPatch("Hub greeting", Apply);
            if (greeting.IsAvailable) mod.Log.Info("The Hub greeting is on.");
        }

        // finds the game's method by its name, and throws when the game is not as the mod knows it
        static void Apply(Harmony harmony)
        {
            Type type = AccessTools.TypeByName(TargetType);
            if (type == null)
                throw new MissingMemberException(TargetType + " is not in this game build");
            MethodInfo target = AccessTools.DeclaredMethod(type, TargetMethod, Type.EmptyTypes);
            if (target == null || target.ReturnType != typeof(void))
                throw new MissingMethodException(TargetType, TargetMethod);
            harmony.Patch(target, postfix: new HarmonyMethod(typeof(MyHubGreeting), nameof(Postfix)));
        }

        // runs after the game's Start. Nothing may throw out of it: it runs inside the game's own code
        static void Postfix(object __instance)
        {
            try
            {
                var component = __instance as Component;
                mod.Log.Info("The Hub is loaded: " + (component != null ? component.gameObject.scene.name : "?"));
            }
            catch (Exception e)
            {
                mod.Log.WarningOnce("greeting", "The Hub greeting failed: " + e.GetType().Name + ": " + e.Message);
            }
        }
    }
}
```

Then add the line `MyHubGreeting.Add(Mod);` in `Awake` of `src\MyMod.cs`, under `Mod = TubeMod.Register(this);`, and
double-click `build.cmd`. Each time the Hub loads, `LogOutput.log` has `The Hub is loaded:` and the scene's name.

## The rules

1. **One file per patched feature.** Nothing else in the mod names the game's classes.
2. **Find the method by its name, as text.** `AccessTools.TypeByName` and `AccessTools.DeclaredMethod` find it while
   the game runs, so a missing one is a clear exception, not a mod that fails to load.
3. **Check it is the method you expect**: its parameters and its return type. Throw when it is not.
4. **Apply it through `mod.TryPatch`.** Each feature gets its own. A throw takes out that feature's patches only,
   writes one warning with the reason, and the rest of the mod goes on.
5. **Guard the patch's body** with `try` and `catch`. An exception there runs inside the game's own code.
6. **Prefer a postfix**, which runs after the game's method, to a prefix that skips it. Other mods may patch the same
   method, and a skip changes what their patches see.

After a game update that renamed the class, the log has one warning at the start, such as
`Hub greeting is off: this game build is not as the mod knows it (MissingMemberException: Footlong.HubMusicController
is not in this game build)`, and the game runs on.

## After each game update

Build gameapi's index again and compare it with the old one. `diff` writes what changed:

```powershell
C:\RETUBED\app\python\python.exe C:\RETUBED\recompdata\mods\BepInEx\plugins\H3VR2-TubeKit\tools\gameapi\gameapi.py diff <old index folder> <new index folder> --out C:\MyMod\changes.md
```

Check every member your mod patches in `changes.md`, and try every patch in the game. When many mods need the same
patch, it belongs in TubeKit: ask for a call on TubeKit's repository.

## Next

- [game-patch.md](../recipes/game-patch.md): methods the compiler made, iterators, and prefixes that skip the game's
  code.
- [find-game-api.md](../recipes/find-game-api.md) and [GAMEAPI.md](../GAMEAPI.md): every command of gameapi, and how to
  give its index to an LLM.
