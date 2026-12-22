# Find the game's names for a campaign

The names of the game's levels, loadouts, loot, encounters, and Sosigs, listed from your own game.

A campaign names the game's own things: a Facility level, a game loadout, a loot asset, an encounter, a Sosig profile.
TubeKit's pages use a few names as examples. Every name your game has is in your own content listing, which TubeKit
writes from your game on your PC.

## List your game's content

1. Close the game.

2. In PowerShell, run:

   ```powershell
   C:\RETUBED\app\python\python.exe C:\RETUBED\recompdata\mods\BepInEx\plugins\H3VR2-TubeKit\tools\tubekit.py content
   ```

   The game starts on the desktop, without sound, reads its content, and closes. The last line names the folder it
   wrote, in your user folder, such as `C:\Users\<you>\TubeKit\content\0.2.20_v200599`: RETUBED's version and the
   game build.

3. Open `index.md` in that folder with Notepad, or with any program that shows Markdown.

   It lists each kind of name, with a page each. The pages describe your own game: keep them on your PC, and never put
   them in a mod or on the web.

List again after each game update. A game update may rename or change what a campaign names.

## Which page for which field

| Page | What is on it | For |
| --- | --- | --- |
| **Facility levels** | Each level's asset name, its loot table, its room and hall encounters, whether it has civilians, its boss, its alert pool, and whether it repopulates | A stage's `level`, and what its `loot` and `enemies` start from |
| **Loot tables** | Each table's budget, its budget per roll, and its entries: the class, the loot asset, the item source, the weight, and the budget multiplier | What a `remove` or `weights` rule matches |
| **Loot assets** | Patterns, loot tables, loot groups, and money, with the item levels of each pattern | An `add` entry's `loot`, and a loadout item such as `LootTable/FLoadout_1_ShotgunTable` |
| **Item sources** | The lists of items a pattern picks from | `items` beside `loot`, such as `LF_Revolvers` |
| **Enemy encounters** | Each encounter's Sosig types and weenies | `rooms` and `halls` `encounters` |
| **Sosig profiles** | Each profile and its kill points | `replace` `from` and `to` |
| **Sosig profile pools** | The pools an alarm calls in from | `alert` `pool` |
| **Items** | Every item's ID | A loadout's `item`, and an `add` entry's `item` or `items` |

The game's loadouts, such as `FLoadout_0_Scavenger`, and the seven Facility levels are in
[CAMPAIGNS.md](../CAMPAIGNS.md#stages).

## Check a file against the listing

Give the checker the listing's folder with `--content`:

```powershell
C:\RETUBED\app\python\python.exe C:\RETUBED\recompdata\mods\BepInEx\plugins\H3VR2-TubeKit\tools\tubekit.py campaigns C:\MyMod\campaigns.json --content $env:USERPROFILE\TubeKit\content\0.2.20_v200599
```

It warns about each name of a stage's `loot` and `enemies` blocks that your game does not have, and each `remove` or
`weights` rule that matches no entry of its level's table, in the words TubeKit uses in the game. A listing that an
older TubeKit wrote names no loot or enemies: the checker says so, and you list again.

## Next

- [A stage's loot](campaign-loot.md) and [A stage's enemies](campaign-enemies.md): the names at work.
- [Game IDs](ref-game-ids.md): the listing's other pages, and the IDs of items, surfaces, and levels.
