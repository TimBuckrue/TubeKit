<!-- kind: tutorial -->
# Your first campaign

A three stage campaign written in campaigns.json, on the Hub's Facility panel.

![The campaign screen of the Hub's Facility panel with the row Deep Shift marked 1 under the game's campaign](img/campaign-first-row.jpg)

## What you will make

**Deep Shift**, a campaign of your mod **My Mod**, in three stages: Upper Reach on the same floor every run, with a key
card door that skips ahead, then the Offices with no way home, then the Habs, whose gate lets the player take home
everything they carry. It has two loadouts: **Breacher**, your own, for 1,500 Money, and the game's Scavenger.

## What you need

- [Your first code mod](code-first-mod.md), done: `C:\MyMod`.
- TubeKit 1.0.0 or newer installed in RETUBED.
- [What a custom campaign is](campaign-about.md), read once.
- The game closed, for step 7.
- For steps 8 to 13: your headset and its VR app running, as for playing.

## Steps

### Write the campaign

1. Open Notepad and paste this into it:

   ```json
   {
     "format": "tubekit.campaigns",
     "version": 1,
     "gameBuild": "v200599",
     "campaigns": [
       {
         "id": "DeepShift",
         "name": "Deep Shift",
         "description": "Three floors down. One way home.",
         "loadouts": [
           {
             "id": "Breacher",
             "name": "Breacher",
             "description": "A shotgun and a belt.",
             "price": 1500,
             "items": [
               { "item": "Item/Belt_Civ_Machinist" },
               { "item": "LootTable/FLoadout_1_ShotgunTable" }
             ]
           },
           { "game": "FLoadout_0_Scavenger" }
         ],
         "stages": [
           { "level": "FLevel_Bunker1_UpperReach", "seed": 1804289383, "keycardDoor": { "to": 3, "card": "L2" } },
           { "level": "FLevel_Bunker2_Offices", "extract": "none" },
           { "level": "FLevel_Bunker4_Habs", "extract": "everything", "label": "The Last Floor" }
         ]
       }
     ]
   }
   ```

   What each part says:

   - `gameBuild` is the game build the fixed floor of stage 1 was set on.
   - `id` is the campaign's ID: letters, digits, and underscores. Keep it in every version you release. `name` and
     `description` are what its row shows.
   - The loadout **Breacher** costs 1,500 Money and holds the game's machinist belt and a pick from the game's shotgun
     loadout table. `{ "game": "FLoadout_0_Scavenger" }` is the game's own Scavenger, at the game's price.
   - Stage 1 plays Upper Reach on the floor of seed `1804289383`, every run. Its key card door leads to stage 3 and
     opens with an L2 card or higher. It keeps the game's extract rule.
   - Stage 2 plays the Offices with `extract` `none`: no exit to the Hub.
   - Stage 3 plays the Habs with `extract` `everything`, and its title card reads `The Last Floor`.

2. Choose **File > Save as** in Notepad. Set **Save as type** to **All files (\*.\*)**, go to `C:\MyMod`, name the file
   `campaigns.json`, and press **Save**.

   `C:\MyMod` holds `campaigns.json` beside `tubekit.json`.

3. Check the file. In PowerShell, run:

   ```powershell
   C:\RETUBED\app\python\python.exe C:\RETUBED\recompdata\mods\BepInEx\plugins\H3VR2-TubeKit\tools\tubekit.py campaigns C:\MyMod\campaigns.json
   ```

   ```text
   1 campaign(s) read: DeepShift
   ```

   The checker reads the file exactly as TubeKit does in the game. An `error:` line names the campaign, the stage or
   loadout, and what to fix. [Check a campaign and fix its floors](campaign-check-and-bake.md) shows the messages.

### Ship it with the mod

4. Open `C:\MyMod\tubekit.json` with Notepad. Change the line `"bundles": [],` to this:

   ```json
   "bundles": ["campaigns.json"],
   ```

   `bundles` lists files that go beside the DLL, when `build.cmd` installs the mod and in the players' zip.

5. In the same file, change `"tubekit": "0.1.0",` to `"tubekit": "1.0.0",` and save.

   This is the oldest TubeKit your mod runs on. Campaigns, and their loot and enemies, need TubeKit 1.0.0. With an
   older TubeKit, BepInEx does not load your mod, and its log says why.

6. Open `src\MyMod.cs` with Notepad. In `Awake`, under the line `Mod = TubeMod.Register(this);`, add this line, and
   save:

   ```csharp
   // compile: no
   Mod.Campaigns.LoadFile("campaigns.json");
   ```

   It reads the file beside your DLL and puts each campaign in it on the Facility panel. A mistake in the file is one
   line in the log under **My Mod**, and the game runs on.

7. Close the game, if it runs, and double-click `build.cmd` in `C:\MyMod`.

   The window ends with `installed in C:\RETUBED\recompdata\mods\BepInEx\plugins\MyMod`. `campaigns.json` is there
   beside `MyMod.dll`.

### Play it

8. In RETUBED, press **Play**, put on your headset, and wait for the Hub.

9. Go to the Hub's Facility panel, the panel you start the game's campaign from, and open its campaign screen.

   The screen is titled **Campaign**, with **Select Campaign** over the list. The game's campaign, **Facility**, is first and picked, as always.
   **Deep Shift** is under it (1 in the picture at the top of this page), with its description, on TubeKit's plain
   banner.

10. Pick **Deep Shift**, then press the loadout under **Select Loadout**, as for the game's campaign.

    ![The loadout tiles of Deep Shift, with Breacher and its price 1,500 marked 1, and the game's Scavenger marked 2](img/campaign-first-loadouts.jpg)

    **Breacher** shows **Cost 1,500** in the game's own cost line (1 in the picture). The game's **Scavenger** (2 in
    the picture) shows no cost: it is free, as in the game's campaign. **Your Money** at the top shows what you have. Breacher's tile shows the game's sign
    for a missing picture, as it has none of its own: see [Next](#next) for one.

11. Pick **Breacher**.

    The panel says **Pull Lever To Begin**. The lever stays back until you have 1,500 Money, as for the game's own
    loadouts.

12. Pull the lever.

    The game takes 1,500 Money and starts the run. You bring your Hub kit, as in the game's campaign, and find the
    belt and a shotgun in the container. Upper Reach is the same floor every time you play Deep Shift.

13. Play to Upper Reach's extraction room.

    It has the game's exit to the Hub with its gate, the next level exit to the Offices, and the key card door
    straight to the third stage, which an L2 card or higher opens. In the Offices, there is no exit to the Hub. The
    Habs' title card reads `The Last Floor`, and its gate lets you take home everything you carry.

## Check it worked

- The Facility panel lists **Deep Shift** under the game's campaign, and in free play too.
- `C:\RETUBED\recompdata\mods\BepInEx\LogOutput.log` has no warning or error under **My Mod** about the campaign.

## If it did not work

| You see | Do this |
| --- | --- |
| The checker prints a line such as `campaigns.json: Expecting property name enclosed in double quotes: line 3 column 16 (char 50)` | A typing mistake at that line and column: a comma or a quote too many or too few. Copy the file from step 1 again. |
| The checker prints `error: campaign DeepShift, stage 2: FLevel_Bunker2_Office is not a Facility level of this game.` | A level's name is misspelled. The table of the seven levels is in [CAMPAIGNS.md](../CAMPAIGNS.md#stages). |
| No **Deep Shift** on the panel | Check that `campaigns.json` is beside `MyMod.dll` in the installed folder, and read the log under **My Mod**: each mistake is one line there. |
| `build.cmd` says `tubekit.json "bundles": campaigns.json was not found.` | The file is not in `C:\MyMod`, or it was saved as `campaigns.json.txt`. Save it again as in step 2. |

## Next

- [A stage's loot](campaign-loot.md): what the Offices' VendOs and rooms hold.
- [A stage's enemies](campaign-enemies.md): bigger packs in the Habs.
- [Check a campaign and fix its floors](campaign-check-and-bake.md): every stage on a fixed floor at once.
- A banner and pictures: a PNG or JPG beside `campaigns.json`, named in the campaign's `banner` (1024 x 228 shows
  whole) and a loadout's `picture` (square, 512 x 512), and listed in `bundles` too. With many pictures, move
  `campaigns.json` and the pictures into a folder `items`, set `"items": "items"` in `tubekit.json` in place of the
  `bundles` line, and read `items/campaigns.json`. See [CAMPAIGNS.md](../CAMPAIGNS.md#the-file).
- Your own items in a loadout: `own:<ID>`, with an item package. See [custom-campaign.md](../recipes/custom-campaign.md).
