<!-- kind: tutorial -->
# Settings on the wrist menu

Every row kind on the wrist menu's RETUBED tab, a row that hides, a row locked in runs, and a button of your own.

## What you will make

My Mod's page on the wrist menu's **RETUBED** tab, where the player changes it anywhere, in the middle of a run too,
without walking to a VendO. It gets one row of every kind: a switch, a slider, a choice, a button, and a line of text.
Then a line that shows only while a switch is on, a slider that dims while **Enabled** is off, and a switch that is
locked during Facility runs. Last, a button **Say Hello** of your own on the tab's list, which runs your code.

The wrist menu is where settings belong. The VendO's ConfiguR app stays short for everyone:
[A page in ConfiguR too](code-settings-page.md) is the exception.

## What you need

- [Your first code mod](code-first-mod.md), done to the end: `C:\MyMod` with **Enabled** and **Speed** on its page.
- TubeKit 1.4.0 or newer, installed on RETUBED's Mods page: `ShownWhen` and pages on the wrist only by default are
  new in it.
- Your headset and its VR app running, as for playing. The desktop has no wrist to turn.

## Steps

### Your page is already there

1. In RETUBED, press **Play** and wait for the Hub. Turn the inside of your wrist toward your face, as for the game's
   own wrist menu.

   The wrist menu opens, with the game's tabs and one more, **RETUBED**.

2. Press **RETUBED**.

   Its list shows the mods' buttons, then every mod's settings page, five to a screen, with **Previous** and **Next**
   when there are more. **My Mod** is there, and **TubeKit**, TubeKit's own page.

3. Press **My Mod**.

   ![The wrist menu's RETUBED tab showing My Mod's page: Enabled at On and Speed at 100 percent, with Back under them](img/code-wrist-menu-page.jpg)

   The page shows **Enabled** and **Speed**, each with its value. A change here is saved at once. **Back** returns to
   the list. The wrist menu closes when the wrist turns away: to drag a slider, press the primary button of the hand
   that has the menu to pin the menu in place first.

4. Close the game.

### Every row kind

5. Open `src\MyMod.cs` with Notepad, select everything, and replace it with this. Save.

   ```csharp
   // compile: file
   using BepInEx;
   using BepInEx.Configuration;
   using TubeKit;
   using UnityEngine;

   namespace MyMod
   {
       // the choices of the setting Style: the row shows their names
       public enum Look { Plain, Bright, Dark }

       [BepInPlugin(ModInfo.Guid, ModInfo.Name, ModInfo.Version)]
       [BepInDependency(TubeKitInfo.Guid, ModInfo.TubeKit)]
       public class MyModPlugin : BaseUnityPlugin
       {
           internal static TubeMod Mod;
           internal static ConfigEntry<bool> Enabled, ShowTips, GodMode;
           internal static ConfigEntry<float> Speed;
           internal static ConfigEntry<Look> Style;

           void Awake()
           {
               // first: TubeKit knows the mod from here on (its log, its folders, its settings, its self-test)
               Mod = TubeMod.Register(this);

               // the settings, saved in BepInEx\config\<GUID>.cfg
               Enabled = Config.Bind("General", "Enabled", true, "Turns the mod's feature on or off.");
               Speed = Config.Bind("General", "Speed", 1f, new ConfigDescription("How fast the feature runs.",
                   new AcceptableValueRange<float>(0.5f, 2f)));
               Style = Config.Bind("General", "Style", Look.Plain, "How the feature looks.");
               ShowTips = Config.Bind("General", "Show Tips", false, "Shows a tip on the page.");
               GodMode = Config.Bind("Cheats", "God Mode", false, "Nothing hurts you.");

               // the page on the wrist menu's RETUBED tab, one row under the other
               var page = Mod.Settings.AddPage(ModInfo.Name);
               page.Toggle(Enabled, "Enabled");
               var speed = page.Slider(Speed, "Speed", new SliderOptions { Step = 0.1f, Format = v => Mathf.RoundToInt(v * 100f) + " %" });
               page.Choice(Style, "Style");
               page.Button("Reset Speed", () => Speed.Value = (float)Speed.DefaultValue);
               page.Toggle(ShowTips, "Show Tips");
               var tip = page.Label("Pin the menu to drag a slider");
               var god = page.Toggle(GodMode, "God Mode");
               page.Label("Changes apply at once");

               // Speed is dimmed while Enabled is off
               speed.EnabledWhen = () => Enabled.Value;
               // the tip shows only while Show Tips is on
               tip.ShownWhen = () => ShowTips.Value;
               // God Mode is locked during Facility runs: it would change how hard a run is
               god.AllowedIn = SettingsPlaces.Hub | SettingsPlaces.Sandbox;

               Enabled.SettingChanged += (sender, args) => Mod.Log.Info("Enabled is now " + Enabled.Value);

   #if !RELEASE
               // the desktop self-test: src\SelfTestMyMod.cs, left out of the players' build
               SelfTests.Add(Mod);
   #endif
               Mod.Log.Info($"{ModInfo.Name} {ModInfo.Version} is ready. Enabled: {Enabled.Value}");
           }
       }
   }
   ```

   What each row is:

   - `page.Toggle` is a switch, Off and On.
   - `page.Slider` is a slider in steps, here of 0.1, its value shown as a percent.
   - `page.Choice` shows the names of `Look`, one of them chosen. A setting with a list of words works the same way.
   - `page.Button` runs the code after `=>` when the player presses it. A button stores nothing.
   - `page.Label` is a line of text. Keep it short: the wrist has no room for a paragraph.

   And what each line under the rows does:

   - `EnabledWhen` is asked again whenever a setting of the page changes. While it says false, the row is dimmed and
     takes no change.
   - `ShownWhen` is asked the same way. While it says false, the row is hidden and the rows under it move up.
   - `AllowedIn` names where the row can be changed. Elsewhere it is dimmed and says **Not during a run**. Its value
     stays as it is.

6. Close the game, if it runs, and double-click `build.cmd`.

   The window says `0 errors` and `installed in C:\RETUBED\recompdata\mods\BepInEx\plugins\MyMod`.

7. Press **Play**, wait for the Hub, turn your wrist, and press **RETUBED**, then **My Mod**.

   ![My Mod's page on the wrist menu, its first screen: Enabled at On, Speed at 100 percent, and Style at Plain, with Next and 1/2 under them](img/code-wrist-menu-rows.jpg)

   The page shows the rows in their order. A page longer than the menu goes on over screens, with **Previous**,
   **Next**, and a counter.

8. Drag **Enabled** to **Off**.

   **Speed** is dimmed and takes no change. Drag **Enabled** back to **On**, and it is not.

9. Drag **Speed** to `150 %`, then press **Reset Speed**.

   **Speed** goes back to `100 %`.

10. Drag **Show Tips** to **On**.

    ![My Mod's page on the wrist menu with Show Tips at On and the line Pin the menu to drag a slider under it](img/code-wrist-menu-tip.jpg)

    The line `Pin the menu to drag a slider` shows under **Show Tips**. Drag it back to **Off**, and the line is gone.

11. Press **Next** to see the last rows, and drag **God Mode** to **On**.

    In the Hub and in sandbox levels it works. In a Facility run it looks like this:

    ![My Mod's page on the wrist menu in a Facility run: God Mode dimmed, with Not during a run in place of its value](img/code-wrist-menu-locked.jpg)

### Add a button of your own

12. Make a new file in `C:\MyMod\src` named `MyWristMenu.cs`: in File Explorer, right-click the folder `src`, choose
    **New > Text Document**, and name it `MyWristMenu.cs`, with no `.txt` at the end. Open it with Notepad, put this
    in it, and save.

    ```csharp
    // compile: file
    using TubeKit;

    namespace MyMod
    {
        // My Mod's own button on the wrist menu's RETUBED tab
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

13. Open `src\MyMod.cs`. In `Awake`, under the line `Mod = TubeMod.Register(this);`, add this line, and save.

    ```csharp
    // compile: no
    MyWristMenu.Add(Mod);
    ```

14. Double-click `build.cmd`.

    The window says `0 errors` and `installed in C:\RETUBED\recompdata\mods\BepInEx\plugins\MyMod`.

15. Press **Play**, wait for the Hub, turn your wrist, and press **RETUBED**.

    ![The wrist menu's RETUBED tab, marked 1, listing My Mod's page, marked 2, under the button Say Hello, marked 3](img/code-wrist-menu-mods-tab.jpg)

    **RETUBED** (1 in the picture) shows its list: the mods' buttons, such as **Say Hello** (3 in the picture), then
    the pages, such as **My Mod** (2 in the picture).

16. Press **Say Hello**.

    Nothing shows in the game: this button writes a line in the log. Your own button can spawn, change, or open
    anything your code can.

17. Close the game. Open `C:\RETUBED\recompdata\mods\BepInEx\LogOutput.log` with Notepad and search for `Hello`.

    ```text
    [Info   :    My Mod] Hello from My Mod.
    ```

## With and without RETUBED's own wrist page

RETUBED 0.3.1 and newer draw the **RETUBED** tab themselves, with RETUBED's own settings on it. TubeKit then puts your
page and your button on RETUBED's tab and draws no tab of its own. On RETUBED 0.3.0, TubeKit draws the tab. Your code
is the same for both, and so are the rows.

| | RETUBED 0.3.0 | RETUBED 0.3.1 or newer |
| --- | --- | --- |
| Who draws the tab | TubeKit | RETUBED |
| The list | The mods' buttons, then the mods' pages, **TubeKit** last | RETUBED's sections, such as **Graphics**, then the mods' buttons, then the mods' pages in the order of their titles |
| Your page and button | On the list | On the list |

![The wrist menu's RETUBED tab drawn by RETUBED: its list's first screen, RETUBED's sections Graphics, Spectator, Spectator Effects, and Desktop, then Say Hello](img/code-wrist-menu-retubed.jpg)

The list's first screen holds RETUBED's own sections, then **Say Hello**. **My Mod** and **TubeKit** follow on the next
screen, after **Next**.

## Two more options for the page

Both go in `src\MyMod.cs`, where the page is made.

- **A page in ConfiguR too**, for a page that belongs at a VendO as well. See [A page in ConfiguR too](code-settings-page.md):

  ```csharp
  // compile: no
  var page = Mod.Settings.AddPage(ModInfo.Name, new SettingsPageOptions { OnConfiguR = true });
  ```

- **A page that stays off the wrist**, for a page that makes no sense away from a VendO. It is in ConfiguR only:

  ```csharp
  // compile: no
  var page = Mod.Settings.AddPage(ModInfo.Name, new SettingsPageOptions { OnWristMenu = false });
  ```

One page a mod is best. Put a second page on the wrist only when the first would run over many screens.

## Check it worked

- The RETUBED tab lists **Say Hello** and **My Mod**.
- **My Mod**'s page shows **Enabled**, **Speed**, **Style**, **Reset Speed**, **Show Tips**, **God Mode**, and the
  line `Changes apply at once`.
- **Speed** dims while **Enabled** is off, and the tip shows only while **Show Tips** is on.
- In a Facility run, **God Mode** says **Not during a run**.
- Each press of **Say Hello** writes `Hello from My Mod.` in `LogOutput.log`.

## If it did not work

| You see | Do this |
| --- | --- |
| No **RETUBED** tab on the wrist | TubeKit did not load. Check that TubeKit is installed and has no problem written in its row on the Mods page. |
| **My Mod** has its old two rows | The build failed, or the game ran while you built. Read the window of `build.cmd`: its last lines must say `installed in`. Then start the game again. |
| `build.cmd` stops with an error that names `src\MyMod.cs` and a line | A line is missing or misspelled near that line. Copy the whole file from step 5 again. |
| **My Mod** is there, **Say Hello** is not | Check that `src\MyWristMenu.cs` ends in `.cs`, not `.txt`, and that `MyWristMenu.Add(Mod);` is in `Awake`. Then build again. |
| **Say Hello** is there in sandbox levels only | `SandboxOnly = false,` is missing from the file. A button shows in sandbox levels only unless it says false. |

## Next

- [A VendO item in code](code-vendo-item.md): an item of your own in the VendO.
- [A page in ConfiguR too](code-settings-page.md): the same page as a tab of the VendO's ConfiguR app.
- [wrist-menu.md](../recipes/wrist-menu.md): a button that opens a settings page, a row locked in runs, and a page
  kept off the wrist, in one complete mod.
- [The wrist menu reference](../reference/wristmenu.md): every call and option.
