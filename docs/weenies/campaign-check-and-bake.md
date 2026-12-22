<!-- kind: tutorial -->
# Check a campaign and fix its floors

The offline check of campaigns.json, its messages, and a fixed floor for every stage.

## What you will make

Deep Shift with every stage on a fixed floor, baked from one campaign seed, and checked with no game running. On the
way you learn what the checker says, how a mistake leaves out a stage's block, a loadout, or the whole campaign, and how
a fixed floor shows in free play.

## What you need

- [Your first campaign](campaign-first.md), done: `C:\MyMod\campaigns.json` with Deep Shift.

## Fixed floors and random floors

- A stage with a number in `seed` plays the same floor every run: the same rooms, the same level when `level` is a
  list, the same weather, loot, and enemies where they spawn, its `loot` and `enemies` blocks included, and the same
  starting kit for a randomized loadout. Enemies' moves, physics, the player, and late spawns are never fixed.
- A stage without `seed`, or with `"random"`, is new every run.
- A fixed floor holds for the game build it was set on. A game update that changes a level may change the floor a seed
  makes. Keep `gameBuild` in the file: TubeKit says in one log line when the running build differs.
- Two stages of one level with one seed are the same floor. The checker says so, as information.

## Steps

### Check the file

1. Run the checker on the file:

   ```powershell
   C:\RETUBED\app\python\python.exe C:\RETUBED\recompdata\mods\BepInEx\plugins\H3VR2-TubeKit\tools\tubekit.py campaigns C:\MyMod\campaigns.json
   ```

   ```text
   1 campaign(s) read: DeepShift
   ```

   The checker reads the file exactly as TubeKit does in the game, with the same messages, and needs no game. Each
   message starts with `error:`, `warning:`, or `info:`, then the campaign, the stage or loadout, and what to do.

2. To see a message, change stage 2's level in `campaigns.json` to `FLevel_Bunker2_Office`, save, and run the checker
   again.

   ```text
   error: campaign DeepShift, stage 2: FLevel_Bunker2_Office is not a Facility level of this game.
   0 campaign(s) read: none. Left out: DeepShift
   ```

   A mistake in a stage leaves the whole campaign off the panel. Put the name back to `FLevel_Bunker2_Offices` and save.

   What a mistake leaves out:

   | A mistake in | Leaves out |
   | --- | --- |
   | The top of the file, such as a comma too many | Every campaign of the file |
   | A campaign or a stage | That campaign |
   | A loadout | That loadout. The campaign stays |
   | A field of a `loot` or `enemies` block | That block. The stage keeps the game's loot or enemies |
   | One entry of `remove`, `weights`, `add`, or `replace` | That entry |

   Warnings keep what they name. In the game, each message is one line in your mod's log.

### Fix every floor

3. Bake a campaign seed into the stages, and look at what it gives first:

   ```powershell
   C:\RETUBED\app\python\python.exe C:\RETUBED\recompdata\mods\BepInEx\plugins\H3VR2-TubeKit\tools\tubekit.py campaigns bake C:\MyMod\campaigns.json --campaign DeepShift --seed 77 --only-random
   ```

   ```text
   campaign DeepShift, seed 77:
     stage 1: 1804289383
     stage 2: 1964620492
     stage 3: 138303424
   ```

   Each stage gets a number of its own from the campaign seed `77` and its place. `--only-random` keeps the stages
   already fixed: stage 1 keeps `1804289383`. Without `--write`, nothing is written.

4. Run it again with `--write` at the end.

   ```text
   Written to C:\MyMod\campaigns.json.
   ```

   Every stage has its `seed`, and the campaign keeps the campaign seed as its own `seed`, a record for you that the
   game never reads. A stage that had no `seed`, and the campaign, get it as their last field. A stage whose `seed`
   was `"random"` gets its number in the same place.

   The checker writes the whole file again in its own layout: two spaces of indent, and every field and every entry of
   a list on a line of its own, so `{ "game": "FLoadout_0_Scavenger" }` takes three lines. The order of the fields
   stays. A number is written in its shortest form, such as `1.5` for `1.50`, and an escape such as `\u00e9` as the
   letter `é` it stands for. Nothing else changes. Keep a copy of the file first if its layout matters to you.

5. Check the file again, close the game, and double-click `build.cmd`.

   `--seed random` instead of a number picks a campaign seed for you. Since each stage's number comes from the
   campaign seed and the stage's place, moving a stage later changes no floor already baked.

## Check it worked

On the Facility panel's **Free Play** screen, pick **Deep Shift** under **Select Campaign**, and its first stage,
**1 Upper Reach**, under **Select Level**. A stage is open in free play when its level is open
for you in the game's campaign.

![The Free Play screen on Deep Shift's first stage, 1 Upper Reach, with Level Seed marked 1, showing 1804289383 and locked](img/campaign-check-seed-locked.jpg)

**Level Seed** (1 in the picture) shows the stage's seed and is locked: the keypad does not open. A stage without a seed
takes your own seed text, as the game's free play does.

## If it did not work

| You see | Do this |
| --- | --- |
| `error: campaign DeepShift, stage 1: seed must be a whole number from 0 to 2147483646, or random.` | Write the seed as a number without quotes, or as `"random"`. |
| `error: campaign DeepShift, stage 2: extract none with next end leaves no way home.` | A stage with `extract` `none` must lead on to another stage. |
| `error: campaign DeepShift, loadout Breacher: price is Money only, like the game's own loadouts, so Meat, Mustard, and Metal cannot be part of it. ...` | Write the price as one number of Money, such as `"price": 1500`. |
| `warning: campaign DeepShift: stage 3 can never be reached.` | No next level exit or key card door leads to it. Check `next` and `keycardDoor` of the stages before it. |
| `No campaign DeepShift with stages in ...` | `--campaign` names a campaign's `id`, spelled as in the file. |

## Next

- [Find the game's names for a campaign](campaign-game-names.md): check the loot and enemies names too, with
  `--content`.
- [CAMPAIGNS.md, Checking a file](../CAMPAIGNS.md#checking-a-file): more of the messages.
- [Make the players' zip](release-make-zip.md): ship the campaign.
