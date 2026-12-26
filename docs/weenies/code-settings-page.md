<!-- kind: tutorial -->
# A page in ConfiguR too

Your page as a tab of the VendO's ConfiguR app, besides the wrist menu.

## What you will make

My Mod's page as a tab in ConfiguR, the VendO's settings app, as well as on the wrist menu, with one row of every
kind: the switch **Enabled**, the slider **Speed**, the choice **Style**, the button **Reset Speed**, and a line of
text. **Speed** dims while **Enabled** is off.

Most pages belong on the wrist menu only, where the player reaches them anywhere, and ConfiguR stays short for
everyone. Put a page in ConfiguR too only when it belongs at a VendO, such as settings a VendO button of yours opens.
[Settings on the wrist menu](code-wrist-menu.md) is the main page for settings.

## What you need

- [Your first code mod](code-first-mod.md), done to the end: `C:\MyMod` with **Enabled** and **Speed** on its page.
- The game closed.
- For steps 5 to 8: your headset and its VR app running, as for playing.

## Steps

1. Open `src\MyMod.cs` with Notepad and find the lines in `Awake` that make the page. With the option
   `OnConfiguR = true`, they make this tab in ConfiguR:

   ![ConfiguR on the tab My Mod, with the tab marked 1, the Enabled switch marked 2, and the Speed slider marked 3](img/code-settings-page-configur.jpg)

   The tab (1 in the picture), the switch (2 in the picture), and the slider (3 in the picture):

   ```csharp
   // compile: no
   Enabled = Config.Bind("General", "Enabled", true, "Turns the mod's feature on or off.");
   Speed = Config.Bind("General", "Speed", 1f, new ConfigDescription("How fast the feature runs.",
       new AcceptableValueRange<float>(0.5f, 2f)));
   var page = Mod.Settings.AddPage(ModInfo.Name, new SettingsPageOptions { OnConfiguR = true });
   page.Toggle(Enabled, "Enabled");
   page.Slider(Speed, "Speed", new SliderOptions { Step = 0.1f, Format = v => Mathf.RoundToInt(v * 100f) + " %" });
   ```

   Each row has two parts. `Config.Bind` makes the setting: its section, its key, its starting value, and a
   description. `Mod.Settings.AddPage` makes the page, here with its tab in ConfiguR. `page.Toggle` and `page.Slider`
   put a row for a setting on it, with the text the row shows. The rows are the same on the wrist menu.

2. Select everything in `src\MyMod.cs` and replace it with this. Save.

   ```csharp
   // compile: file
   using BepInEx;
   using BepInEx.Configuration;
   using TubeKit;
   using UnityEngine;

   namespace MyMod
   {
       // the choices of the setting Style: the page shows their names
       public enum Look { Plain, Bright, Dark }

       [BepInPlugin(ModInfo.Guid, ModInfo.Name, ModInfo.Version)]
       [BepInDependency(TubeKitInfo.Guid, ModInfo.TubeKit)]
       public class MyModPlugin : BaseUnityPlugin
       {
           internal static TubeMod Mod;
           internal static ConfigEntry<bool> Enabled;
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

               // the page on the wrist menu, and as a tab in the game's ConfiguR app too, one row under the other
               var page = Mod.Settings.AddPage(ModInfo.Name, new SettingsPageOptions { OnConfiguR = true });
               page.Toggle(Enabled, "Enabled");
               var speed = page.Slider(Speed, "Speed", new SliderOptions { Step = 0.1f, Format = v => Mathf.RoundToInt(v * 100f) + " %" });
               page.Choice(Style, "Style");
               page.Button("Reset Speed", () => Speed.Value = (float)Speed.DefaultValue);
               page.Label("Changes apply at once.");

               // Speed is dimmed while Enabled is off
               speed.EnabledWhen = () => Enabled.Value;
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

   What is new:

   - `enum Look` lists the choices. `Config.Bind` with `Look.Plain` makes a setting that holds one of them, and
     `page.Choice` shows a row with each name under it.
   - `page.Button` shows a button. The code after `=>` runs when the player presses it: here it puts **Speed** back to
     its starting value. A button stores nothing.
   - `page.Label` shows a line of text.
   - `var speed` keeps the slider's row. Its `EnabledWhen` is asked again each time a setting of the page changes.
     While it says false, the row is dimmed and ignores the pointer.

3. Close the game, if it runs.

4. Double-click `build.cmd` in `C:\MyMod`.

   The window says `0 errors` and `installed in C:\RETUBED\recompdata\mods\BepInEx\plugins\MyMod`.

5. In RETUBED, press **Play**. In the Hub, open the sandbox panel and pick **Indoor Range**.

6. At the VendO, press **CONFIGUR**, scroll the list of tabs to its end, and press **My Mod**.

   ![ConfiguR on the tab My Mod with five rows: Enabled, Speed, the choice Style marked 1, the button Reset Speed marked 2, and the line Changes apply at once marked 3](img/code-settings-page-rows.jpg)

   The page has five rows. **Style** (1 in the picture) shows **Plain**, **Bright**, and **Dark**, with **Plain**
   chosen. **Reset Speed** (2 in the picture) is a button. `Changes apply at once.` (3 in the picture) is the line of
   text.

7. Press **Off** on **Enabled**.

   **Speed** is dimmed. Press **On** again, and it is not.

8. Drag **Speed** to `150 %`, then press **Reset Speed**.

   The slider goes back to `100 %`.

## Without OnConfiguR

Without the option the page is on the wrist menu only. It is a tab in ConfiguR anyway when a VendO button of yours
opens it ([VendO buttons](code-vendo-buttons.md)), and when the wrist menu cannot show it, for example on a game build
whose wrist menu TubeKit does not know. So no player loses the page.

## Check it worked

- The page shows the five rows of step 6.
- Close the game and open `C:\RETUBED\recompdata\mods\BepInEx\config\yourname.mymod.cfg` with Notepad. It has
  `Enabled`, `Speed`, and `Style` under `[General]`, each with its description and the value you left it at. The
  Mods page's settings for **My Mod** show the same.

## If it did not work

| You see | Do this |
| --- | --- |
| `build.cmd` stops with an error that names `src\MyMod.cs` and a line, such as `error CS0103: The name 'speed' does not exist in the current context` | A line is missing or misspelled near that line. Copy the whole file from step 2 again. |
| The page still has two rows | The build failed, or the game ran while you built. Read the window of `build.cmd`: its last lines must say `installed in`. Then start the game again. |
| ConfiguR has no tab **My Mod** | Look in `C:\RETUBED\recompdata\mods\BepInEx\LogOutput.log` for `My Mod`. An error under it says what stopped the mod. |

## Next

- [Settings on the wrist menu](code-wrist-menu.md): every row kind on the wrist, a row that hides, a row locked in
  runs, and a button of your own.
- [settings-page.md](../recipes/settings-page.md): a whole mod with every kind of row, choices from a list of words,
  sliders of whole numbers, and the options of each row.
- [The settings reference](../reference/settings.md): every call and option.
