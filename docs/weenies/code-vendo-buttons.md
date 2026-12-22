<!-- kind: tutorial -->
# VendO buttons

Buttons on the VendO's main page, made in code, or in Unity with no code.

## What you will make

Two buttons of My Mod's own on the VendO's first page, after the game's **SPAWNR**, **HIFIVR**, **CONFIGUR**,
**WIENRPEDIA**, and **RECYCLR**: **MY MOD** opens My Mod's folder in SPAWNR, and **MY SETTINGS** opens My Mod's page in
ConfiguR. A button can also run code of your own.

## What you need

- [VendO folders](code-vendo-folders.md), done: My Mod's folder with the Target Plate in it.
- The game closed.
- For steps 5 to 7: your headset and its VR app running, as for playing.

## Steps

1. Open `tubekit.json` in `C:\MyMod`. When its `tubekit` line says `"0.1.0"` or `"0.2.0"`, change it to this, and
   save. When it says `"0.4.0"`, from [The wrist menu](code-wrist-menu.md), leave it.

   ```json
   "tubekit": "0.3.0",
   ```

   VendO buttons came in TubeKit 0.3.0.

2. Make a new file `MyVendoButtons.cs` in `C:\MyMod\src`, with this in it, and save.

   ```csharp
   // compile: file
   using TubeKit;
   using UnityEngine;

   namespace MyMod
   {
       // buttons of My Mod's own on the VendO's first page, after the game's
       internal static class MyVendoButtons
       {
           internal static void Add(TubeMod mod)
           {
               // opens My Mod's folder in SPAWNR. Sandbox Only is true by default: the Hub's VendO lists no mod items
               mod.Vendo.AddButton(new VendoButtonDefinition
               {
                   Id = "MyMod",
                   Name = "MY MOD",
                   Color = new Color32(214, 118, 38, 255),
                   Press = VendoButtonAction.OpenFolder(VendoFolderRef.Own("MyMod")),
               });

               // opens My Mod's settings page in ConfiguR, on every VendO, the Hub's too
               mod.Vendo.AddButton(new VendoButtonDefinition
               {
                   Id = "MySettings",
                   Name = "MY SETTINGS",
                   Order = 1,
                   SandboxOnly = false,
                   Press = VendoButtonAction.OpenSettings(mod.Settings.Pages[0]),
               });
           }
       }
   }
   ```

   - `Id` is the button's name in your code: letters, digits, and underscores, unique in the mod.
   - `Name` is written on the button in the VendO's own letters, as the game's buttons look.
   - `Color` is the button's color, as red, green, blue, and opacity from 0 to 255. Left out, the button is a gray blue, near the
     game's own buttons.
   - `Order` puts the buttons of your mod in order, lower first.
   - `Press` says what a press does. `OpenFolder` opens a folder in SPAWNR, and `OpenSettings` a settings page.
     `mod.Settings.Pages[0]` is the first page the mod made, My Mod's page.
   - `SandboxOnly` is true unless you say false: the button shows only on the VendOs of sandbox levels. False shows it
     on every VendO, in the Hub and in Facility runs too.

3. Open `src\MyMod.cs`. In `Awake`, find the line that starts with `Enabled.SettingChanged`. Under it, add this line,
   and save.

   ```csharp
   // compile: no
   MyVendoButtons.Add(Mod);
   ```

   It goes after the page is made, so `Pages[0]` is there.

4. Double-click `build.cmd`.

   The window says `0 errors` and `installed in C:\RETUBED\recompdata\mods\BepInEx\plugins\MyMod`.

5. In RETUBED, press **Play**, go to the Indoor Range, and look at the VendO's first page.

   ![The VendO's first page in the Indoor Range: the game's five app buttons, then MY MOD marked 1 and MY SETTINGS marked 2](img/code-vendo-buttons-main-page.jpg)

   After the game's buttons are **MY MOD** (1 in the picture), in orange, and **MY SETTINGS** (2 in the picture).

6. Press **MY MOD**.

   SPAWNR opens on the folder **My Mod**, with the Target Plate in it.

7. Go back to the VendO's first page with the buttons in its header, and press **MY SETTINGS**.

   ConfiguR opens on the tab **My Mod**.

## Check it worked

- Both buttons show on the Indoor Range's VendO, and each opens its place.
- In the Hub, the VendO shows **MY SETTINGS** and not **MY MOD**.

## If it did not work

| You see | Do this |
| --- | --- |
| No button after the game's | Check that `MyVendoButtons.Add(Mod);` is in `Awake`, under the page lines, then build again. Look in `LogOutput.log` for a line from **My Mod** about the button. |
| The build stops at `MyVendoButtons.cs` with `Pages` in the error | Check that `MyMod.cs` makes its page with `Mod.Settings.AddPage`, as the template does. |
| **MY MOD** opens an empty folder | You are in the Hub, or the folder has no items. Use a sandbox level, and do [VendO folders](code-vendo-folders.md) first. |

## A button that runs your code

`VendoButtonAction.Run` runs your code on a press. The press says which VendO was pressed and where it puts items:

```csharp
// compile: page
mod.Vendo.AddButton(new VendoButtonDefinition
{
    Id = "Hello",
    Name = "HELLO",
    Order = 2,
    Press = VendoButtonAction.Run(press => mod.Log.Info("Hello from the VendO, in the " + press.Place + ".")),
});
```

A button with a picture of its own takes a PNG of 1024 x 256 with its name drawn in it, as the game's buttons have.
[vendo-button.md](../recipes/vendo-button.md) shows one, and a button that spawns an item in front of the VendO.

## A button made in Unity

A mod made in Unity gets its buttons from its profile, with no code of yours. These steps give Rail Kit, from
[Your first mod, start to finish](start-first-mod.md), a button **CRATES** that opens the Crate's page in SPAWNR.

1. In Unity, open the TubeKit window on **Rail Kit**. In its **Mod** group, find **VendO Buttons** and press **+**
   under it.

2. On the new line, set **ID** to `Crates` and **Name** to `CRATES`. Leave **Color** and **Picture** as they are.

   With no picture, the VendO writes the name on the button in its own letters.

3. Leave **Opens** on **Item**, and set **Item** to the **Crate** prefab.

   The item must be one of the profile's items, listed in the VendO.

4. Leave **Sandbox Only** on.

   The button then shows only on the VendOs of sandbox levels, where the Crate is listed.

5. Press **Check** in the TubeKit window.

   When the profile's **TubeKit Version** is below 0.3.0, **Problems** says `VendO buttons need TubeKit 0.3.0 or
   newer. ...`. Press **Set TubeKit Version to 0.3.0** on that line, then press **Check** again.

6. Close the game, if it runs, and press **Test in Game**.

   The test looks for the button on the Hub's VendO, where Sandbox Only keeps it off, loads the Indoor Range, finds
   the button on the VendO's main page, and presses it.

The Output has these lines among its checks, each followed by what the test saw:

```text
PASS the VendO button CRATES is not in the Hub, as Sandbox Only says
PASS the VendO button CRATES is on the VendO's main page
PASS the VendO button CRATES did what it says
PASS the VendO button CRATES opens SPAWNR
```

In the game, **CRATES** shows on the Indoor Range's VendO after the game's buttons, and opens SPAWNR on the Crate's
page.

## Next

- [Items built in code](code-runtime-item.md): every part of an `ItemSpec`.
- [vendo-button.md](../recipes/vendo-button.md): pictures, the places a button shows in, a button that opens an item's
  page, and how a self-test presses a button.
