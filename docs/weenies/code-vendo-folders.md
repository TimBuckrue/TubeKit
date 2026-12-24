# VendO folders

A folder of your own in the VendO, and where else an item can be listed.

The VendO's item spawner, SPAWNR, shows the game's items in folders, such as **Tools and Toys** and **Firearms**, with
folders inside folders. Your items can go into any of them, or into a folder of your own inside one of them. This page
puts My Mod's **Target Plate** into a folder **My Mod** inside **Tools and Toys**.

## What you need

- [A VendO item in code](code-vendo-item.md), done: `src\MyVendoItem.cs` with the Target Plate.
- The game closed.

## Make the folder

1. Make a new file `MyVendoFolder.cs` in `C:\MyMod\src`, with this in it, and save.

   ```csharp
   // compile: file
   using TubeKit;

   namespace MyMod
   {
       // a folder of My Mod's own, inside the game's folder Tools and Toys
       internal static class MyVendoFolder
       {
           internal static void Add(TubeMod mod)
           {
               mod.Vendo.AddFolder(new VendoFolderDefinition
               {
                   Id = "MyMod",
                   Name = "My Mod",
                   Parent = VendoFolderRef.Game("ToolsAndToys"),
               });
           }
       }
   }
   ```

   `Id` is the folder's name in your code: letters, digits, and underscores. `Name` is what SPAWNR shows. `Parent` is
   the folder it goes into. `ToolsAndToys` is the ID of the game's folder **Tools and Toys**.

2. Open `src\MyVendoItem.cs`. Under the line `Name = "Target Plate",`, add this line, and save.

   ```csharp
   // compile: no
   Folders = { VendoFolderRef.Own("MyMod") },
   ```

   `VendoFolderRef.Own("MyMod")` is the folder of step 1, by its `Id`.

3. Open `src\MyMod.cs`. In `Awake`, above the line `MyVendoItem.Add(Mod);`, add this line, and save.

   ```csharp
   // compile: no
   MyVendoFolder.Add(Mod);
   ```

4. Close the game and double-click `build.cmd`.

   The window says `0 errors` and `installed in C:\RETUBED\recompdata\mods\BepInEx\plugins\MyMod`.

## See it

1. Press **Play** in RETUBED, go to the Indoor Range, and press **SPAWNR** on the VendO, then **Tools and Toys**.

   ![The folder Tools and Toys in SPAWNR, with the folder My Mod marked 1 among its folders](img/code-vendo-folders-folder.jpg)

   The folders of **Tools and Toys** come first in its list, and **My Mod** (1 in the picture) is one of them.

2. Press **My Mod**.

   ![The folder My Mod open in SPAWNR, with the Target Plate's tile marked 1](img/code-vendo-folders-inside.jpg)

   The folder holds **Target Plate** (1 in the picture). It is no longer at the end of **Tools and Toys**.

`LogOutput.log` says where the item is listed:

```text
[Info   :    My Mod] Target Plate is in the VendO in sandbox levels (Tools and Toys > My Mod). Picture: not drawn yet (it is drawn when the Hub or a sandbox level loads, or when the VendO first shows the item).
```

## Where else an item can go

`Folders` takes one place or several, each written one of these ways. The same ways name a folder's `Parent`.

| In code | The place |
| --- | --- |
| `VendoFolderRef.Game("ToolsAndToys")` | A folder of the game, by its ID. |
| `VendoFolderRef.OfGameItem("G17Gen3")` | Every folder a game item is in, by the item's ID, so your item stands beside it. |
| `VendoFolderRef.Own("MyMod")` | A folder of your mod, by its `Id`. |
| `VendoFolderRef.Path("Tools and Toys/My Mod")` | Folders by the names SPAWNR shows, made as folders of your mod where they are missing. |
| `VendoFolderRef.FirstOf(VendoFolderRef.Game("Props/Target"), VendoFolderRef.Game("ToolsAndToys"))` | The first of these that this game build has. |

No `Folders` line means **Tools and Toys**. Folder IDs are names in the game's content, not in its code. Use one these
pages name, or `OfGameItem` with the ID of an item that sits in the folder you want. The IDs of the game's items are
in its content list: `tubekit.py content` writes it, as [TubeKit's tools](../../tools/README.md#content) explain.

## If it did not work

| You see | Do this |
| --- | --- |
| No folder **My Mod**, and the plate is still at the end of **Tools and Toys** | Check that `MyVendoFolder.Add(Mod);` is in `Awake` and the `Folders` line is in `MyVendoItem.cs`, then build again. |
| The log says `Target Plate is not in the VendO: none of its folders exists in this game build` | A folder ID is misspelled, or not in this game build. Check the IDs, or use `FirstOf` with a second place that is there. |

## Next

- [VendO buttons](code-vendo-buttons.md): a button on the VendO's first page that opens this folder.
- [vendo-folders.md](../recipes/vendo-folders.md): a game folder shown under another name while a setting is on, and
  the text form `game:`, `item:`, `own:`, and `path:` that item packages use.
