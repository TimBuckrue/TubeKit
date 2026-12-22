<!-- kind: tutorial -->
# The wrist menu

Your settings on the wrist menu's MODS tab, and buttons of your own there.

## What you will make

My Mod's settings page on the wrist menu, where the player changes it in the middle of a run without walking to a
VendO, and a button **Say Hello** above it that runs your code. The page is there with no work of yours. The button
takes one small file.

## What you need

- [Your first code mod](code-first-mod.md), done to the end: `C:\MyMod` with its page in ConfiguR.
- Your headset and its VR app running, as for playing. The desktop has no wrist to turn.

## Steps

### Your page is already there

1. In RETUBED, press **Play** and wait for the Hub. Turn the inside of your wrist toward your face, as for the game's
   own wrist menu.

   The wrist menu opens, with the game's tabs and one more, **MODS**, at the left of them.

2. Press **MODS**.

   The MODS tab lists every mod's settings pages, five to a screen, with **Previous** and **Next** when there are
   more. **My Mod** is there.

3. Press **My Mod**.

   ![The wrist menu's MODS tab showing My Mod's page: Enabled at On and Speed at 100 percent, with Back under them](img/code-wrist-menu-page.jpg)

   The page shows the same rows as ConfiguR, here **Enabled** and **Speed**, each with its value at the left. A
   change here is saved at once, as in ConfiguR. **Back** returns to the list. The wrist menu closes when the wrist
   turns away: to drag a slider, press the primary button of the hand that has the menu to pin the menu in place
   first.

4. Close the game.

### Add a button of your own

5. Open `tubekit.json` in `C:\MyMod` with Notepad. Change the line `"tubekit": "0.1.0",` to this, and save.

   ```json
   "tubekit": "0.4.0",
   ```

   Buttons on the wrist menu came in TubeKit 0.4.0. With this line, a player whose TubeKit is older gets a clear line
   in the log instead of a mod that breaks.

6. Make a new file in `C:\MyMod\src` named `MyWristMenu.cs`: in File Explorer, right-click the folder `src`, choose
   **New > Text Document**, and name it `MyWristMenu.cs`, with no `.txt` at the end. Open it with Notepad, put this
   in it, and save.

   ```csharp
   // compile: file
   using TubeKit;

   namespace MyMod
   {
       // My Mod's own button on the wrist menu's MODS tab
       internal static class MyWristMenu
       {
           internal static void Add(TubeMod mod)
           {
               mod.WristMenu.AddButton(new WristButtonDefinition
               {
                   Id = "Hello",
                   Name = "Say Hello",
                   // true by default: the button shows in sandbox levels only. False: everywhere, the Hub too
                   SandboxOnly = false,
                   // the code that runs when the player presses it
                   Press = WristButtonAction.Run(press => mod.Log.Info("Hello from My Mod.")),
               });
           }
       }
   }
   ```

   `Id` is the button's own name for TubeKit: letters, digits, and underscores, and never changed later. `Name` is
   what the button says.

7. Open `src\MyMod.cs`. In `Awake`, under the line `Mod = TubeMod.Register(this);`, add this line, and save.

   ```csharp
   // compile: no
   MyWristMenu.Add(Mod);
   ```

8. Double-click `build.cmd`.

   The window says `0 errors` and `installed in C:\RETUBED\recompdata\mods\BepInEx\plugins\MyMod`.

9. Press **Play**, wait for the Hub, turn your wrist, and press **MODS**.

   ![The wrist menu's MODS tab, marked 1, listing My Mod's page, marked 2, under the button Say Hello, marked 3](img/code-wrist-menu-mods-tab.jpg)

   **MODS** (1 in the picture) shows its list. It starts with the mods' buttons, then their pages: **Say Hello** (3 in the picture), then **My Mod** (2 in
   the picture).

10. Press **Say Hello**.

    Nothing shows in the game: this button writes a line in the log. Your own button can spawn, change, or open
    anything your code can.

11. Close the game. Open `C:\RETUBED\recompdata\mods\BepInEx\LogOutput.log` with Notepad and search for `Hello`.

    ```text
    [Info   :    My Mod] Hello from My Mod.
    ```

## Two more switches for the wrist

Both go in `src\MyMod.cs`, where the page is made.

- **A page that stays off the wrist**, for a page that makes no sense away from a VendO. Give `AddPage` the option:

  ```csharp
  // compile: no
  var page = Mod.Settings.AddPage(ModInfo.Name, new SettingsPageOptions { OnWristMenu = false });
  ```

- **A row locked during Facility runs**, for a setting that would change how hard a run is. Keep the row and say where
  it can be changed. Elsewhere it is dimmed, and the wrist menu writes **Not during a run** on it:

  ```csharp
  // compile: no
  var speed = page.Slider(Speed, "Speed", new SliderOptions { Step = 0.1f, Format = v => Mathf.RoundToInt(v * 100f) + " %" });
  speed.AllowedIn = SettingsPlaces.Hub | SettingsPlaces.Sandbox;
  ```

## Check it worked

- The MODS tab lists **Say Hello**, then **My Mod**.
- Each press of **Say Hello** writes `Hello from My Mod.` in `LogOutput.log`.

## If it did not work

| You see | Do this |
| --- | --- |
| No **MODS** tab on the wrist | TubeKit did not load. Check that TubeKit is installed and has no problem written in its row on the Mods page. |
| **My Mod** is there, **Say Hello** is not | Check that `src\MyWristMenu.cs` ends in `.cs`, not `.txt`, and that `MyWristMenu.Add(Mod);` is in `Awake`. Then build again. |
| **Say Hello** is there in sandbox levels only | `SandboxOnly = false,` is missing from the file. A button shows in sandbox levels only unless it says false. |

## Next

- [A VendO item in code](code-vendo-item.md): an item of your own in the VendO.
- [wrist-menu.md](../recipes/wrist-menu.md): a button that opens a settings page, a row locked in runs, and a page
  kept off the wrist, in one complete mod.
- [The wrist menu reference](../reference/wristmenu.md): every call and option.
