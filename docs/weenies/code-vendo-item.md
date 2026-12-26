<!-- kind: tutorial -->
# A VendO item in code

An item the VendO lists and spawns, with a picture.

![The Target Plate standing in front of the Indoor Range's VendO after Spawn](img/code-vendo-item-spawned.jpg)

## What you will make

**Target Plate**, a steel plate on a stand, in the VendO of every sandbox level. Your code describes the item, TubeKit
lists it in the VendO's folder **Tools and Toys** and draws its picture, and your code builds the plate when a player
presses **Spawn**. Hands, physics, and bullets treat it as one of the game's items.

## What you need

- [Your first code mod](code-first-mod.md), done: `C:\MyMod`.
- The game closed.
- For steps 4 to 9: your headset and its VR app running, as for playing.

## Steps

1. Make a new file `MyVendoItem.cs` in `C:\MyMod\src`, as [Settings on the wrist menu](code-wrist-menu.md) made one: right-click
   `src`, **New > Text Document**, and the name with `.cs` at its end. Put this in it, and save.

   ```csharp
   // compile: file
   using System.Collections;
   using TubeKit;
   using UnityEngine;

   namespace MyMod
   {
       // My Mod's item in the VendO: a steel plate on a stand, made of Unity's cube
       internal static class MyVendoItem
       {
           internal static VendoItem Plate;

           internal static void Add(TubeMod mod)
           {
               Plate = mod.Vendo.Add(new VendoItemDefinition
               {
                   Id = "TargetPlate",
                   Name = "Target Plate",
                   Description = "A steel plate on a stand, to shoot at.",
                   Type = VendoItemType.Misc,
                   MassKg = 12f,
                   // its size around its base, for the place it lands
                   Bounds = new Bounds(new Vector3(0f, 0.5f, 0f), new Vector3(0.4f, 1f, 0.4f)),
                   // the picture: TubeKit draws a copy of the plate and keeps it
                   Icon = VendoIcon.Drawn(() => Build(mod, Vector3.zero, Quaternion.identity, ItemMode.Inert)?.Root),
                   // a large item: it stands on the ground in front of the VendO
                   Placement = VendoPlacement.InFrontOfVendo,
                   Spawn = request => Spawn(mod, request),
               });
           }

           // runs when the player presses Spawn: build the plate, then say it is done
           static IEnumerator Spawn(TubeMod mod, VendoSpawnRequest request)
           {
               BuiltItem plate = Build(mod, request.Position, request.Rotation, ItemMode.Live);
               if (plate == null) request.Fail("the target plate could not be built");
               else request.Done(plate.Root);
               yield break;
           }

           // the plate, its stand, and its foot: Unity's cube, sized by each part's Scale
           internal static BuiltItem Build(TubeMod mod, Vector3 position, Quaternion rotation, ItemMode mode)
           {
               var steel = mod.Items.GameMaterial(new MaterialDescription
               {
                   Name = "Target Plate steel",
                   Color = new Color(0.3f, 0.3f, 0.32f),
                   Metal = 1f,
                   Roughness = 0.5f,
               });
               var cube = mod.Items.PrimitiveMesh(PrimitiveType.Cube);
               var spec = new ItemSpec
               {
                   Name = "Target Plate",
                   MassKg = 12f,
                   Nodes =
                   {
                       new ItemNode
                       {
                           Name = "Plate", Mesh = cube, Materials = new[] { steel },
                           Position = new Vector3(0f, 0.85f, 0f), Scale = new Vector3(0.3f, 0.3f, 0.01f),
                           Colliders = { new ItemCollider { Size = Vector3.one, Surface = "MildSteel_10mm" } },
                       },
                       new ItemNode
                       {
                           Name = "Stand", Mesh = cube, Materials = new[] { steel },
                           Position = new Vector3(0f, 0.35f, 0f), Scale = new Vector3(0.04f, 0.7f, 0.04f),
                           Colliders = { new ItemCollider { Size = Vector3.one, Surface = "MildSteel_10mm" } },
                       },
                       new ItemNode
                       {
                           Name = "Foot", Mesh = cube, Materials = new[] { steel },
                           Position = new Vector3(0f, 0.01f, 0f), Scale = new Vector3(0.4f, 0.02f, 0.4f),
                           Colliders = { new ItemCollider { Size = Vector3.one } },
                       },
                   },
               };
               return mod.Items.Build(spec, position, rotation, mode);
           }
       }
   }
   ```

   The parts of it:

   - `Id` is the item's name for the game and its saves: letters, digits, and underscores. Never change it after you
     share the mod. `Name` and `Description` are what the VendO shows.
   - No `Folders` line: the item goes into the game's folder **Tools and Toys**. [VendO folders](code-vendo-folders.md)
     puts it elsewhere.
   - `Build` makes the item from an `ItemSpec`: parts with a mesh, a material, a place, a size, and colliders, the
     shapes the game feels and bullets hit. `Surface` names one of the game's surfaces, so bullets hit it as steel.
     [Items built in code](code-runtime-item.md) explains every part.
   - `GameMaterial` makes a material on the game's own shader. Unity's own shaders draw pink in this game.

2. Open `src\MyMod.cs`. In `Awake`, under the line `Mod = TubeMod.Register(this);`, add this line, and save.

   ```csharp
   // compile: no
   MyVendoItem.Add(Mod);
   ```

3. Double-click `build.cmd`.

   The window says `0 errors` and `installed in C:\RETUBED\recompdata\mods\BepInEx\plugins\MyMod`.

4. In RETUBED, press **Play**. In the Hub, open the sandbox panel and pick **Indoor Range**.

   Mod items are in the VendOs of sandbox levels. The Hub's VendO lists no mod items.

5. At the VendO, press **SPAWNR**, then the folder **Tools and Toys**.

6. Scroll to the end of the folder and press **Target Plate**.

   ![The Target Plate's page in SPAWNR: its picture drawn by TubeKit marked 1, its name and description marked 2, and Spawn marked 3](img/code-vendo-item-page.jpg)

   The item's page opens. The picture (1 in the picture) is the one TubeKit drew from the plate. The first time, the
   page may show a blank card for a moment before it. The name and the description (2 in the picture) are yours.

7. Press **Spawn** (3 in the picture).

   The plate stands on the ground in front of the VendO, as in the picture at the top of this page.

8. Shoot it, push it, and pick it up.

   It has the weight you gave it, 12 kg, it moves as the game's own items do, and bullets hit it as steel.

9. Close the game.

## Check it worked

`C:\RETUBED\recompdata\mods\BepInEx\LogOutput.log` has this line, and the plate is in the VendO:

```text
[Info   :    My Mod] Target Plate is in the VendO in sandbox levels (Tools and Toys). Picture: not drawn yet (it is drawn when the Hub or a sandbox level loads, or when the VendO first shows the item).
```

A few seconds after the Indoor Range loads, TubeKit draws the plate's picture and keeps it as
`C:\RETUBED\recompdata\mods\BepInEx\cache\MyMod\vendo_TargetPlate.png`, so later starts show it at once. Delete that
file to have it drawn again after you change the plate.

## If it did not work

| You see | Do this |
| --- | --- |
| No **Target Plate** in **Tools and Toys** | Look in a sandbox level, not the Hub. Then check that `MyVendoItem.Add(Mod);` is in `Awake` and the build said `installed in`. |
| The log says `Target Plate is not in the VendO:` and a reason | Do what the reason says. The usual one is an `Id` with a space or another sign in it. |
| The page shows a blank card and never the plate | The log has a line `The VendO picture of Target Plate could not be drawn:` with the reason. |

## Next

- [VendO folders](code-vendo-folders.md): a folder of your own for the plate.
- [VendO buttons](code-vendo-buttons.md): a button on the VendO's first page.
- [vendo-item.md](../recipes/vendo-item.md): a picture of your own from a file instead of a drawn one, and the rest of
  the item's options.
- [The VendO reference](../reference/vendo.md): every call and option.
