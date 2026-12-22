# A campaign stage's loot and enemies

Offices with more ammunition, the mod's own pistol in its VendOs, and fewer revolvers on the floor, then the Habs with
bigger Greydog packs and no repopulation. The campaign itself is [custom-campaign.md](custom-campaign.md). The fields
are [CAMPAIGNS.md, Loot](../CAMPAIGNS.md#loot) and [Enemies](../CAMPAIGNS.md#enemies).

## Find the names

Loot and enemies name the game's own assets. List them from your own game once:

```text
python tubekit.py content
```

It writes pages in `%USERPROFILE%\TubeKit\content\<RETUBED version>_<game build>`. **Facility levels** shows each
level's loot table, encounters, civilians, boss, and alert pool. **Loot tables** shows each table's entries: the class,
the loot asset, the item source, the weight, and the budget multiplier. **Loot assets** shows the patterns with their
item levels, **Enemy encounters** their Sosig types, and **Sosig profiles** and **Sosig profile pools** the rest. These
pages describe your game: keep them on your PC.

## The stages

In `items\campaigns.json`:

```json
"stages": [
  {
    "level": "FLevel_Bunker2_Offices",
    "seed": 1804289383,
    "loot": {
      "presets": ["moreAmmo"],
      "weights": [ { "place": "firearm", "loot": "LP_FIrearmBase_2-6_Sparse", "items": "LF_Revolvers", "weight": 0.5 } ],
      "add": [
        { "place": "vendo", "loot": "LP_FIrearmBase_2-6_Sparse", "weight": 1.5,
          "items": [ { "id": "own:Hot9", "weight": 2 }, { "id": "G17Gen3" } ] },
        { "place": "ammunition", "item": "own:Hot9Mag" }
      ]
    }
  },
  {
    "level": "FLevel_Bunker4_Habs",
    "enemies": {
      "rooms": { "encounters": [ { "id": "EE_Bunker_GreyDogLargeMix" } ] },
      "countTimes": 1.25,
      "repopulate": false
    }
  }
]
```

- **Offices** starts from the game's table for Offices. `moreAmmo` doubles the weights of the ammunition entries, the rule
  of `weights` gives the revolvers of the rooms that take firearms a weight of 0.5, and two entries are added: in the VendOs, a pistol
  with its magazines, the mod's Hot9 twice as often as the G17, and in the rooms that take ammunition, the Hot9's
  magazine.
- **The Habs** fill every room that spawns enemies with the large Greydog packs, a quarter more of them in rooms and
  halls, and nothing comes back once they are dead.

The game's own campaign never changes: these tables and groups exist only while the stage generates.

## Check it

```text
python tubekit.py campaigns items\campaigns.json --content %USERPROFILE%\TubeKit\content\<the folder>
```

The checker names each mistake as TubeKit will. With the listing, it also warns about a name your game does not have,
and a `remove` or `weights` rule that matches no entry of the level's table. In the game, TubeKit also warns about an
item that costs more than a roll's budget (with the `budgetTimes` that lets it), and one outside its pattern's item
levels:

```text
warning: campaign HabsGauntlet, stage 1, loot: own:Hot9 has item level 9, outside the pattern's 2 to 6, so it never spawns.
```

## Notes

- **Mod items** in loot need `[Saves] ModItemsInVault = true`, as every mod item in the Facility does. Without it they
  are left out with one log line, and the stage keeps the rest.
- **A table of your own.** `"base": "none"` starts from no entry: give at least one `vendo` entry and one for the rooms,
  or the checker says the VendOs or the rooms stay empty. The weather still adds its own loot unless `"weather": false`.
- **The same level twice.** Two stages of one level each have their own loot and enemies: TubeKit goes by the stage,
  never by the level.
- **Rooms the game always fills.** `"rooms": { "chance": 0 }` empties most rooms, not those the game always fills. No
  hall patrols takes `"halls": { "min": 0, "max": 0 }`, since `min` patrols come even at density 0.
- **The Warehouses boss.** `"boss": false` takes the WRH key card away with the boss. Give it back with a
  `security` loot entry, or the end room stays locked.
- **In code**, the same stage is `CampaignStage.Loot` (`StageLoot`) and `CampaignStage.Enemies` (`StageEnemies`). See the
  [reference](../reference/campaigns.md).
