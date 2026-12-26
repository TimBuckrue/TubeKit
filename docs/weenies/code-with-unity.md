# Code with a Unity mod

Your own code in a mod whose items you made in Unity.

A mod made in Unity has no code of yours: at each build TubeKit writes a small plugin that lists the items in the VendO.
When the mod needs more, such as a settings page, a button, or a patch, you switch the profile to **Own Source** and
write the plugin yourself, in a folder of `.cs` files beside the Unity project. TubeKit for Unity still exports the
items and builds the mod. Your plugin loads the items.

## What you need

- [Your first mod, start to finish](start-first-mod.md), done: the Unity project `C:\RailKit` with **Rail Kit**.
- [Your first code mod](code-first-mod.md), read, so the plugin file below is familiar.

## Switch the mod to Own Source

1. In File Explorer, make the folder `C:\RailKit\ModSource\RailKit`. It is in the project's folder, beside `Assets`,
   not inside it: Unity compiles every `.cs` file inside `Assets` with its own compiler, which knows nothing of the
   game.

2. Make the file `RailKit.cs` in that folder, with this in it, and save.

   ```csharp
   // compile: file railkit
   using BepInEx;
   using BepInEx.Configuration;
   using TubeKit;

   namespace RailKit
   {
       [BepInPlugin(ModInfo.Guid, ModInfo.Name, ModInfo.Version)]
       [BepInDependency(TubeKitInfo.Guid, ModInfo.TubeKit)]
       public class RailKitPlugin : BaseUnityPlugin
       {
           void Awake()
           {
               var mod = TubeMod.Register(this);

               // the items you made in Unity: the build exports them to items\items.json beside the DLL
               var pack = mod.Items.LoadPackage("items");
               if (!pack.Status.IsAvailable)
               {
                   mod.Log.Error(ModInfo.Name + " cannot read its items: " + pack.Status.Reason);
                   return;
               }
               var listed = mod.Vendo.AddPackage(pack);
               mod.Log.Info(ModInfo.Name + ": " + listed.Count + " items in the VendO.");

               // your own code from here, such as a settings page on the wrist menu
               var lights = Config.Bind("General", "Lights", true, "Rail lights start switched on.");
               mod.Settings.AddPage(ModInfo.Name).Toggle(lights, "Lights");

   #if !RELEASE
               // the self-test of step 5, in SelfTestRailKit.cs: left out of the players' build
               SelfTests.Add(mod);
   #endif
           }
       }
   }
   ```

   The first part does what the generated plugin did: it loads the item package and lists every item in the VendO.
   `ModInfo` holds the profile's GUID, name, version, author, and TubeKit version, written at each build. The rest is
   yours, as on the other code pages. `SelfTests.Add(mod)` adds your self-test, the file of step 5.

   ![The Rail Kit profile's last fields: Code set to Own Source marked 1, Source Folder marked 2, and Test Suite marked 3](img/code-with-unity-profile.png)

3. In Unity, open the TubeKit window on **Rail Kit**. Near the end of its **Mod** group, set **Code** to **Own Source**
   (1 in the picture).

   Two fields show under it, **Source Folder** and **Test Suite**. Until **Source Folder** is filled in, an error under
   it says `Own Source needs the folder of your .cs files. Choose it in the profile.`

4. Set **Source Folder** (2 in the picture) to `ModSource/RailKit`.

   The path is from the project's folder, with `/` between folders. The error goes away.

5. Leave **Test Suite** (3 in the picture) empty, and make the file `SelfTestRailKit.cs` in `ModSource\RailKit`, with
   this in it, and save.

   ```csharp
   // compile: file railkit
   using System.Collections;
   using TubeKit;

   namespace RailKit
   {
       internal static class SelfTests
       {
           internal static void Add(TubeMod mod)
           {
               mod.SelfTest.Suite("main", Main, new SelfTestOptions { TimeLimitSeconds = 120 });
           }

           static IEnumerator Main(SelfTestRun run)
           {
               run.Stage("the plugin", 30);
               run.Check("the plugin made its settings page", run.Mod.Settings.Pages.Count == 1,
                         run.Mod.Settings.Pages.Count + " page(s)");
               yield return null;
           }
       }
   }
   ```

   **Test in Game** runs your own self-test now: the suite named in **Test Suite**, or the mod's only suite when it is
   empty, here `main`. The generated test of your items is not built with Own Source. A file whose name starts with
   `SelfTest` is left out of the players' build. [A self-test in code](test-self-test.md) shows more checks.

6. Press **Build and Install**.

   The build copies every `.cs` file of `ModSource\RailKit` into the build folder's `src`, exports the items, and
   compiles the mod with RETUBED's compiler. A mistake in your code shows in the Output with its file and line.

7. Close the game, if it runs, and press **Test in Game**.

   The game starts on the desktop, runs your suite, and closes. The Output lists your check:

   ```text
   PASS the plugin made its settings page: 1 page(s)
   ```

## What changes, and what does not

| | Generated | Own Source |
| --- | --- | --- |
| The plugin | Written by TubeKit at each build | Yours, in **Source Folder** |
| Items, `items.json`, `tubekit.json` | Exported from the profile | Exported from the profile, the same |
| `ModInfo` | Written from the profile | Written from the profile, the same |
| VendO buttons of the profile | Made by the generated code | Not made: add them in your code, as [VendO buttons](code-vendo-buttons.md) shows. A warning says so. |
| Sound replacements of the profile | Read by TubeKit by itself | Read by TubeKit by itself, the same |
| **Test in Game** | The generated test of every item | Your own suite, named in **Test Suite** |

Do not edit the files in `TubeKitBuild\RailKit\src`: the next build writes them again. Edit those in **Source
Folder**.

## If it did not work

| You see | Do this |
| --- | --- |
| `The source folder ModSource/RailKit is inside Assets, so Unity would compile it. Move it outside Assets.` | Move the folder next to `Assets`, as step 1 says, and set **Source Folder** again. |
| `The source folder ModSource/RailKit holds no .cs files.` | Check that the file ends in `.cs`, not `.txt`. |
| The Rail Kit items are gone from the VendO | The plugin must load the package and add it, as the first part of step 2 does. |

## Next

- [Your own code](../UNITY.md#your-own-code) in TubeKit for Unity's manual.
- [items.md](../reference/items.md#itempackage): what a mod's code can do with its item package, such as change an
  item before it is built.
- [The code pages](README.md#write-code): settings pages, the wrist menu, buttons, levels, and the rest, all usable here.
