<!-- kind: tutorial -->
# A sandbox level

A level of your own in the Hub's sandbox panel.

![My Range from its start: a green field with a row of wooden posts](img/code-sandbox-level-inside.jpg)

## What you will make

**My Range**, a wide green field with a row of posts, picked from the Hub's sandbox panel like the game's own levels.
TubeKit loads the game's Indoor Range for it, keeps its player, its VendO, and the game's systems, switches off its
walls and decoration, and runs your code while the view is black. Your code makes the field. The level starts with a
light blue sky, a neutral gray light from every side, and TubeKit's sound, and your code may set its own.

A level needs no code: [Your first level](level-first.md) makes one in the Unity editor, of your own models, with its
sky, light, start, and VendO set in the inspector. Write a level in code when it must do something of its own while it is
built, or when your mod has no Unity project.

## What you need

- [Your first code mod](code-first-mod.md), done: `C:\MyMod`.
- The game closed.
- For steps 4 to 7: your headset and its VR app running, as for playing.

## Steps

1. Make a new file `MyLevel.cs` in `C:\MyMod\src`, with this in it, and save.

   ```csharp
   // compile: file
   using System.Collections;
   using TubeKit;
   using UnityEngine;

   namespace MyMod
   {
       // My Range: a level in the Hub's sandbox panel, built on the game's Indoor Range
       internal static class MyLevel
       {
           // the layer the player walks on: on Unity's Default layer the player falls through
           const int EnvironmentLayer = 3;

           internal static void Add(TubeMod mod)
           {
               mod.Levels.Add(new LevelDefinition
               {
                   Id = "MyRange",
                   Name = "My Range",
                   Description = "A wide green field with a row of posts.",
                   Build = context => Build(mod, context),
               });
           }

           // runs while the view is black. Everything made under context.Root goes when the player leaves
           static IEnumerator Build(TubeMod mod, LevelBuildContext context)
           {
               // materials on the game's own shader: Unity's own shaders draw pink in this game
               var grass = mod.Items.GameMaterial("MyRange ground", color: new Color(0.35f, 0.42f, 0.25f));
               var wood = mod.Items.GameMaterial("MyRange post", color: new Color(0.45f, 0.33f, 0.2f));
               if (grass == null || wood == null)
               {
                   context.Fail("making materials", "the game's standard shader is not loaded");
                   yield break;
               }

               // the ground: Unity's plane, 400 m wide
               var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
               ground.name = "Ground";
               ground.layer = EnvironmentLayer;
               ground.transform.SetParent(context.Root, false);
               ground.transform.localScale = new Vector3(40f, 1f, 40f);
               ground.GetComponent<Renderer>().sharedMaterial = grass;
               yield return null;

               // a post every 10 m, 2 m tall. When a step has used its time, wait a frame, so the game keeps drawing
               for (int i = 0; i < 20; i++)
               {
                   var post = GameObject.CreatePrimitive(PrimitiveType.Cube);
                   post.name = "Post " + i;
                   post.layer = EnvironmentLayer;
                   post.transform.SetParent(context.Root, false);
                   post.transform.localPosition = new Vector3(0f, 1f, 10f + i * 10f);
                   post.transform.localScale = new Vector3(0.3f, 2f, 0.3f);
                   post.GetComponent<Renderer>().sharedMaterial = wood;
                   if (context.TimeUp) yield return null;
               }

               // a sun
               var sun = new GameObject("Sun").AddComponent<Light>();
               sun.transform.SetParent(context.Root, false);
               sun.type = LightType.Directional;
               sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

               // where the player starts: 13 m before the first post, facing the row
               context.SetSpawn(new Vector3(0f, 0f, -3f), Quaternion.identity);
           }
       }
   }
   ```

   - `Id` is the level's name for the game and its saves: letters, digits, and underscores. Never change it after you
     share the mod. `Name` and `Description` are what the panel shows.
   - `Build` is your code that makes the level. Each `yield return null` lets the game draw a frame before it goes on.
   - Everything the player stands on must be on the layer the player walks on, here `EnvironmentLayer`. After your code
     ends, TubeKit looks for ground under the start point, and sends the player back to the Hub when there is none.

2. Open `src\MyMod.cs`. In `Awake`, under the line `Mod = TubeMod.Register(this);`, add the line `MyLevel.Add(Mod);`,
   and save.

3. Double-click `build.cmd`.

   The window says `0 errors` and `installed in C:\RETUBED\recompdata\mods\BepInEx\plugins\MyMod`.

4. In RETUBED, press **Play**, wait for the Hub, and open the sandbox panel.

   ![The Hub's sandbox panel with the tile My Range marked 1 after the game's levels](img/code-sandbox-level-tile.jpg)

   After the game's levels is **My Range** (1 in the picture), with `Sandbox Scene` under its name, as the game's
   levels have. Its picture is empty: a level of yours can have one, see [Next](#next).

5. Pick **My Range** as you pick the game's levels.

   The view stays black while the Indoor Range loads and your code runs, then it fades in.

6. Look around.

   You stand on a green field, facing a row of posts that goes far into the distance, as in the picture at the top of
   this page. The Indoor Range's VendO stands where it stands in the Indoor Range, with every mod item in it.

7. Open the pause menu and press **Return To Hub**.

   You are back in the Hub. Everything your code made is gone.

## Check it worked

`C:\RETUBED\recompdata\mods\BepInEx\LogOutput.log` has no error under **My Mod**, and you stood on the field.

## If it did not work

| You see | Do this |
| --- | --- |
| No **My Range** in the panel | Check that `MyLevel.Add(Mod);` is in `Awake` and that the build said `installed in`. The log says why when the level could not be listed. |
| The view goes black, then you are back in the Hub | The log has one error line under **My Mod** that names the step that failed. With no ground under the start point, it says so: check `ground.layer = EnvironmentLayer;`. |
| The field or the posts are pink | A material is not from `mod.Items.GameMaterial`. |

## Next

- A picture for the tile: set `ThumbnailFile = mod.Paths.InPlugin("my_range.png")` in the `LevelDefinition`, and list
  `my_range.png` in `bundles` of `tubekit.json`, so `build.cmd` installs it beside the DLL.
- [Your first level](level-first.md): a level made in the Unity editor, with no code.
- [Work at first start](code-first-start-task.md): slow work done once, with a tile in this panel while it runs.
- [sandbox-level.md](../recipes/sandbox-level.md): the level's sounds, its draw distance, and the rest of its options.
- [The levels reference](../reference/levels.md): every call and option.
