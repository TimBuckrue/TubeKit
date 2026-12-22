<!-- kind: tutorial -->
# A stage's enemies

Which enemies one stage spawns: bigger packs, more of them, faster ones, and none coming back.

## What you will make

The last stage of Deep Shift, the Habs, with enemies of its own: every room that spawns enemies spawns the game's large
Greydog packs, a quarter more of them in rooms and halls, the basic melee Greydogs swapped for fast ones, and no
repopulation once they are dead. The game's own Habs keep their enemies exactly.

## What you need

- [Your first campaign](campaign-first.md), done: `C:\MyMod\campaigns.json` with Deep Shift.
- [Find the game's names for a campaign](campaign-game-names.md), read once. The names on this page are the game's.

## How the game spawns enemies

A Facility level spawns enemies in groups called encounters: in its rooms, by a chance per room, and as patrols in its
halls. Each encounter is a set of Sosigs, the game's enemies, each of a Sosig profile, such as a Greydog that fights in
melee. When an alarm goes off, the level calls in more from a pool. Some levels bring enemies back after a
while: repopulation.

A stage's `enemies` block changes these for that stage only. Each field you leave out keeps the level's own:

| Field | What it changes |
| --- | --- |
| `rooms` | `chance`, 0 to 1: how likely a room spawns an encounter. `encounters`: the game's encounters a room picks from, by weight, in place of the level's own |
| `halls` | `density`, `min`, and `max`: how many patrols. `encounters`: as for rooms |
| `countTimes` | The room chance and the hall density times this, 0 to 10 |
| `replace` | Swaps: each Sosig of the profile `from` is one of the profiles `to`, picked by weight |
| `civilians` | `false`: no civilians |
| `boss` | `false`: no boss squad. Only the Warehouses have one |
| `alert` | `pool` and `first`: who an alarm calls in, and how many at the first alarm |
| `repopulate` | `false`: nothing comes back |

The difficulty never changes which enemies spawn, in the game or here.

## Steps

1. Open `C:\MyMod\campaigns.json` with Notepad and find stage 3:

   ```json
   { "level": "FLevel_Bunker4_Habs", "extract": "everything", "label": "The Last Floor" }
   ```

2. Replace that line with this, and save:

   ```json
   {
     "level": "FLevel_Bunker4_Habs",
     "extract": "everything",
     "label": "The Last Floor",
     "enemies": {
       "rooms": { "encounters": [ { "id": "EE_Bunker_GreyDogLargeMix" } ] },
       "countTimes": 1.25,
       "replace": [
         { "from": "SProfile_Greydog_Basic_Melee", "to": [ { "id": "SProfile_Greydog_Fast" } ] }
       ],
       "repopulate": false
     }
   }
   ```

   - `rooms` `encounters`: every room that spawns an encounter spawns the large Greydog mix.
   - `countTimes` `1.25`: rooms spawn a quarter more often, and halls get a quarter more patrols.
   - `replace`: each basic melee Greydog the rooms and halls spawn, or repopulation brings back, is a fast Greydog.
   - `repopulate` `false`: nothing comes back once it is dead.

3. Check the file:

   ```powershell
   C:\RETUBED\app\python\python.exe C:\RETUBED\recompdata\mods\BepInEx\plugins\H3VR2-TubeKit\tools\tubekit.py campaigns C:\MyMod\campaigns.json
   ```

   ```text
   1 campaign(s) read: DeepShift
   ```

   With `--content` and your listing, as in [A stage's loot](campaign-loot.md), the checker also warns about an
   encounter or a profile your game does not have, such as `warning: campaign DeepShift, stage 3, enemies:
   replace[0].to SProfile_Nope is not a Sosig profile of this game, so it is left out.`

4. Close the game and double-click `build.cmd` in `C:\MyMod`.

## Check it worked

Play Deep Shift to the Habs: the rooms hold large Greydog packs, fast ones among them, and a cleared room stays empty.
Play the game's own campaign to the Habs: its enemies are the game's, as before.

## If it did not work

| You see | Do this |
| --- | --- |
| `error: campaign DeepShift, stage 3, enemies: countTimes must be a number from 0 to 10. The enemies block is left out, so the stage keeps the game's enemies.` | Set `countTimes` from 0 to 10. |
| Some rooms of the stage still have the level's enemies | A few rooms the game always fills, or never, keep their rule. A room spawns an encounter that fits its spawn points: one that does not fit is weighed down or left out. |
| `... boss false takes out the Warehouses boss and the WRH key card it carries. ...` | On a Warehouses stage without its boss, nobody carries the WRH card. Give it another way, such as an `add` entry of `SecCard_WRH` in `security` rooms. |

## Next

- [Check a campaign and fix its floors](campaign-check-and-bake.md): every message, and the same enemies every run.
- [CAMPAIGNS.md, Enemies](../CAMPAIGNS.md#enemies): every field, and the rules of room fit, teams, and key cards.
