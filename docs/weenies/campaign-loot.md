<!-- kind: tutorial -->
# A stage's loot

What the VendOs and rooms of one stage hold: more ammunition, fewer revolvers, and a pistol in every VendO.

## What you will make

The Offices stage of Deep Shift with loot of its own: twice the weight on ammunition, revolvers on the floor half as
often, a G17 pistol with its magazines among what the VendOs offer, and health capsules among the powerups. The game's
own Offices, in its campaign, free play, and daily run, keep their loot exactly.

## What you need

- [Your first campaign](campaign-first.md), done: `C:\MyMod\campaigns.json` with Deep Shift.
- [Find the game's names for a campaign](campaign-game-names.md), read once. The names on this page are the game's.

## How the game decides loot

The game decides a level's loot from one loot table per level. A table is a list of entries. Each entry has a class
(where it may roll: a VendO, or rooms that take firearms, ammunition, powerups, and so on), a loot asset (one item, a
loot table, or a pattern such as a gun with its magazines and rounds), a weight, and a budget. While the level
generates, each VendO and each room rolls entries its class takes, by weight, until the level's budget is spent.

A stage's `loot` block makes a table of the stage's own, from the game's table for its level, and TubeKit hands it to
the game while that stage generates. The steps run in this order:

| Step | Field | What it does |
| --- | --- | --- |
| 1 | `base` | `game`, the default: start from the game's table for the stage's level. `none`: start from no entry |
| 2 | `weather` | The run's weather adds its loot, as the game does, unless `false` |
| 3 | `presets` | Ready-made changes by class: `moreAmmo`, `fewerGuns`, `noExplosives`, `noPowerups`, `meleeOnly`, `rich`, and `lean` |
| 4 | `remove` | Take out every game entry a rule matches |
| 5 | `weights` | Give every game entry a rule matches a new weight |
| 6 | `add` | Add entries of the stage's own |
| | `budget` | How much the level may spend, in all and per roll |

A rule of `remove` or `weights` matches an entry by its loot asset, `loot`, and also by its item source, `items`, and
by where it rolls, `place`, when you give them. An entry of `add` has a `place`, and one `item`, a list of `items` to
pick from by weight, or a game `loot` asset. [CAMPAIGNS.md](../CAMPAIGNS.md#loot) has every field and every place word.

## Steps

1. Open `C:\MyMod\campaigns.json` with Notepad and find stage 2:

   ```json
   { "level": "FLevel_Bunker2_Offices", "extract": "none" },
   ```

2. Replace that line with this, and save:

   ```json
   {
     "level": "FLevel_Bunker2_Offices",
     "extract": "none",
     "loot": {
       "presets": ["moreAmmo"],
       "weights": [
         { "place": "firearm", "loot": "LP_FIrearmBase_2-6_Sparse", "items": "LF_Revolvers", "weight": 0.5 }
       ],
       "add": [
         { "place": "vendo", "loot": "LP_FIrearmBase_2-6_Sparse", "items": [ { "id": "G17Gen3" } ] },
         { "place": "powerup", "item": "PowerupCapsule_Health", "weight": 0.5 }
       ]
     }
   },
   ```

   - `presets` `moreAmmo` doubles the weights of the game's ammunition entries.
   - The rule of `weights` finds the game's entry that rolls a gun pattern from the revolvers, `LF_Revolvers`, in rooms
     that take firearms, and sets its weight to 0.5.
   - The first entry of `add` lets every VendO roll the game's gun pattern with the G17 as its gun: a G17 with its
     magazines and rounds.
   - The second lets rooms that take powerups roll a health capsule, at half the weight of a plain entry.

3. Check the file:

   ```powershell
   C:\RETUBED\app\python\python.exe C:\RETUBED\recompdata\mods\BepInEx\plugins\H3VR2-TubeKit\tools\tubekit.py campaigns C:\MyMod\campaigns.json
   ```

   ```text
   1 campaign(s) read: DeepShift
   ```

4. Check the names against your own game, with your content listing:

   ```powershell
   C:\RETUBED\app\python\python.exe C:\RETUBED\recompdata\mods\BepInEx\plugins\H3VR2-TubeKit\tools\tubekit.py campaigns C:\MyMod\campaigns.json --content $env:USERPROFILE\TubeKit\content\0.2.20_v200599
   ```

   The last part is the folder `tubekit.py content` wrote, as in
   [Find the game's names for a campaign](campaign-game-names.md). A name your game does not have is a warning, such
   as `warning: campaign DeepShift, stage 2, loot: add[0].loot LP_Nope is not a loot asset of this game, so the entry
   is left out.` A rule that matches no entry of the Offices' table is a warning too: `... weights[0] matches no entry of
   the loot table of Offices, so it does nothing.`

5. Close the game and double-click `build.cmd` in `C:\MyMod`.

## Check it worked

Play Deep Shift to the Offices. Its VendOs can offer a G17 with its magazines, and ammunition turns up more often than
in the game's Offices. In the log, no warning under **My Mod** names stage 2.

## If it did not work

| You see | Do this |
| --- | --- |
| `error: campaign DeepShift, stage 2, loot: add[1] has item and loot. Write one of them. The entry is left out.` | An entry of `add` has `item`, `items`, or `loot`, with `items` beside `loot` only. |
| `error: campaign DeepShift, stage 2, loot: add[1].place must be any, vendo, firearm, ...` | A place word is misspelled. The list in the message has every word. |
| `error: campaign DeepShift, stage 2, loot: budget has total and totalTimes. Write one of them. ...` | Keep one of the two. The whole block is left out, and the stage keeps the game's loot, until it is fixed. |
| In the game's log, `... costs ..., more than a roll's budget of ... in Offices, so it never spawns. A budgetTimes of ... lets it.` | Give that entry the `budgetTimes` the line names. |

## Next

- [A stage's enemies](campaign-enemies.md): which enemies a stage spawns.
- [Check a campaign and fix its floors](campaign-check-and-bake.md): every message, and fixed floors.
- [CAMPAIGNS.md, Loot](../CAMPAIGNS.md#loot): every field, every place word, and the budget rules.
