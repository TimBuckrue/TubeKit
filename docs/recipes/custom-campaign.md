# A custom Facility campaign

A campaign of three stages on the Hub's Facility panel, after the game's own: Upper Reach on a fixed floor with a key
card door, then the Habs twice, the first with no way home and the last sending the player home with everything they
carry. Two loadouts: one of the mod's own with a price in Money, and the game's Scavenger. The file format is
[CAMPAIGNS.md](../CAMPAIGNS.md).

## The file

`items\campaigns.json`, beside the item package's `items.json` and the pictures. This mod has an item package, for
its own magazine `Hot9Mag`. A mod without one keeps the same layout, an `items` folder named in `tubekit.json` that
holds only `campaigns.json` and the pictures, and `tubekit.py package` ships it: see
[CAMPAIGNS.md, The file](../CAMPAIGNS.md#the-file).

```json
{
  "format": "tubekit.campaigns",
  "version": 1,
  "gameBuild": "v200599",
  "campaigns": [
    {
      "id": "HabsGauntlet",
      "name": "Habs Gauntlet",
      "description": "Three trips down. Only the last one sends you home with everything.",
      "banner": "habs_gauntlet.png",
      "loadouts": [
        {
          "id": "Breacher",
          "name": "Breacher",
          "description": "A shotgun and a pocket full of slugs.",
          "picture": "breacher.png",
          "price": 1500,
          "items": [
            { "item": "Item/Belt_Civ_Machinist" },
            { "item": "LootTable/FLoadout_1_ShotgunTable" },
            { "item": "own:Hot9Mag", "count": 2 }
          ]
        },
        { "game": "FLoadout_0_Scavenger" }
      ],
      "stages": [
        { "level": "FLevel_Bunker1_UpperReach", "seed": 1804289383, "keycardDoor": { "to": 3, "card": "L2" } },
        { "level": "FLevel_Bunker4_Habs", "extract": "none" },
        { "level": "FLevel_Bunker4_Habs", "extract": "everything", "label": "The Last Habs" }
      ]
    }
  ]
}
```

Check it before starting the game:

```text
python tubekit.py campaigns items\campaigns.json
```

## The code

`src\HabsGauntlet.cs`:

```csharp
// compile: file
using BepInEx;
using TubeKit;

[BepInPlugin("yourname.habsgauntlet", "Habs Gauntlet", "1.0.0")]
[BepInDependency(TubeKitInfo.Guid, "1.0.0")]
public class HabsGauntlet : BaseUnityPlugin
{
    void Awake()
    {
        var mod = TubeMod.Register(this);
        ItemPackage pack = mod.Items.LoadPackage("items");
        mod.Vendo.AddPackage(pack);

        foreach (CampaignHandle c in mod.Campaigns.LoadFile("items/campaigns.json"))
            c.Status.Changed += f => mod.Log.Info(c + ": " + f);
    }
}
```

The same campaign in code, with no file:

```csharp
// compile: file
using BepInEx;
using TubeKit;

[BepInPlugin("yourname.habsgauntletcode", "Habs Gauntlet in Code", "1.0.0")]
[BepInDependency(TubeKitInfo.Guid, "1.0.0")]
public class HabsGauntletCode : BaseUnityPlugin
{
    void Awake()
    {
        var mod = TubeMod.Register(this);
        var gauntlet = new CampaignDefinition
        {
            Id = "HabsGauntlet",
            Name = "Habs Gauntlet",
            Description = "Three trips down. Only the last one sends you home with everything.",
            BannerFile = "items/habs_gauntlet.png",
            GameBuild = "v200599",
            OnRunFinished = run => mod.Log.Info($"Habs Gauntlet ended at stage {run.Stage}, died {run.Died}"),
        };
        var breacher = new CampaignLoadout
        {
            Id = "Breacher",
            Name = "Breacher",
            PictureFile = "items/breacher.png",
            Price = 1500,
        };
        breacher.Items.Add(LoadoutItem.Game("Item/Belt_Civ_Machinist"));
        breacher.Items.Add(LoadoutItem.Game("LootTable/FLoadout_1_ShotgunTable"));
        breacher.Items.Add(LoadoutItem.Own("Hot9Mag", 2));
        gauntlet.Loadouts.Add(breacher);
        gauntlet.Loadouts.Add(CampaignLoadout.Game("FLoadout_0_Scavenger"));
        gauntlet.Stages.Add(new CampaignStage
        {
            Level = FacilityLevels.UpperReach,
            Seed = 1804289383,
            KeycardDoor = new KeycardDoor { To = 3, Card = Keycard.L2 },
        });
        gauntlet.Stages.Add(new CampaignStage { Level = FacilityLevels.Habs, Extract = ExtractRule.None });
        gauntlet.Stages.Add(new CampaignStage { Level = FacilityLevels.Habs, Extract = ExtractRule.Everything, Label = "The Last Habs" });
        mod.Campaigns.Add(gauntlet);
    }
}
```

## What you see

On the Hub's Facility panel, the campaign screen lists the game's campaign first, as always, and Habs Gauntlet under it
with its banner. Picking it lists Breacher, its tile showing 1,500 in the game's own cost line, and the game's
Scavenger. The lever stays back until the player has 1,500 Money, and pulling it charges the price and starts the run,
the player's Hub kit coming along. Upper Reach is the same floor every run. Its extraction room has the game's Hub exit with its gate, the next exit
to the Habs, and the key card door straight to the last Habs, opened by an L2 card or higher. The first Habs has no Hub
exit. The last one's gate lets the player take home everything they carry, and its title card reads "The Last Habs".

In free play, Habs Gauntlet is listed too, with its stages as the level choices. Stage 1 plays its fixed floor, and the
seed box shows that seed and cannot be changed. The Habs stages take the player's own seed, or a random one.

## Notes

- **TubeKit version.** Campaigns need TubeKit 1.0.0 or newer, so the mod depends on 1.0.0. A stage's `loot` and
  `enemies` blocks need the release that added them, as [CHANGES.md](../CHANGES.md) lists: depend on that one when the
  file uses them.
- **Seeds.** A stage without `seed` is random every run. To fix every stage at once, bake a campaign seed into the
  stages: `python tubekit.py campaigns bake items\campaigns.json --campaign HabsGauntlet --seed random --write`. In
  code, `gauntlet.BakeSeeds(1234)`. A fixed floor holds for one game build, so keep `gameBuild` with the file.
- **Prices.** A loadout costs Money only, like the game's own loadouts, and the game's own code shows it and charges it.
  A restart from the scoreboard charges again. Without `price`, an own loadout is free. Free play is always free.
- **Mod items.** `own:Hot9Mag` needs the player's `[Saves] ModItemsInVault = true`, as every mod item in the Hub and
  the Facility does. Without it the item is left out of the loadout and one log line says why.
- **Progress.** A custom run gives experience and counts in Facility work orders. It unlocks no level, counts in no
  statistics or run history, and cannot be saved and quit.
- **Pictures.** The banner shows whole at 1024 x 228. Without one, the row gets TubeKit's plain banner. A loadout's
  picture is square, 512 x 512.
- **Loot and enemies.** A stage's `loot` and `enemies` blocks change what its VendOs and rooms hold and which enemies
  it spawns: [campaign-loot-and-enemies.md](campaign-loot-and-enemies.md).
