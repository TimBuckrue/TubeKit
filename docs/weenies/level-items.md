<!-- kind: tutorial -->
# Targets and items in a level

Steel targets, a gun on a table, or a crate of your own, placed in your level and there each time it loads.

## What you will make

A shooting table in Yard with an AK-74 and a magazine on it, and two steel targets downrange, before the walls. On
the way you learn how **TubeKit Spawn** places any game item or an item of your mod, how its box shows the item's size in the Scene
view, and what the game does with the items once the level has loaded.

![The Scene view of Yard from behind the table and above: the table with two light blue boxes on it named AK74 and AK74Magazine_545x39_Bakelite30rd, and two light blue boxes downrange, named Target_PopSteelClassicNoReset and Target_PopSteelPlate20cm](img/level-items-scene.jpg)

## What you need

- [Your first level](level-first.md), done: the scene **Level** open.
- The game content list in your project, from TubeKit 1.2.0 or newer, so the search list offers the game's items and
  their boxes have the items' sizes. In the TubeKit window, press **Refresh** beside **Game content list** (or choose
  **TubeKit > Refresh Game Content List**). It starts the game on the desktop for a minute or two.

## What a spawn places

**TubeKit Spawn** is one component on an empty GameObject. Its **Kind** says what it places:

| Kind | What it places |
| --- | --- |
| **Item** | One item: a game item, such as a target, a gun, a magazine, or a crate, or an item of your mod |
| **Enemy** | The game's enemies. See [Enemies in a level](level-enemies.md) |

An item stands where the spawn's GameObject stands, turned as it is turned. Its box in the Scene view is the item's
size, so you see at a glance whether it rests on the table. The game places every item while the view is still black,
before the player can move, and the items settle on what is under them.

From then on each is a normal item of the game: the player picks it up, shoots it, and carries it away. **Clear
Everything** removes it until the level is loaded again. The next time the level loads, every spawn places its item
again.

**After a vault scene loads**, each placed item is there once, never twice. The vault scene keeps the game's items it
saved. It keeps an item of your mod only when the player's TubeKit saves mod items in vault scenes. The level places
again what the vault scene did not keep.

## Steps

### A table

1. Choose **GameObject > 3D Object > Cube**, name it `Table`, and set **Position** X `0`, Y `0.45`, Z `2`, and
   **Scale** X `1.6`, Y `0.9`, Z `0.8`.

   A table stands 2 m ahead of the Player Start, its top 0.9 m above the floor.

### A gun on the table

2. Choose **GameObject > TubeKit > Item Spawn**, rename it `AK74`, and set **Position** X `-0.3`, Y `1`, Z `2.2`,
   and **Rotation** Z `90`.

   A light blue box of 0.3 m stands on the table, named **No item** in red: the spawn names nothing yet.

3. In its **TubeKit Spawn**, press the search button beside **Item**, type `ak74`, and choose **AK74**.

   ![The TubeKit Spawn inspector of the spawn AK74: Kind Item, Item extref://footlong.base/AK74 with its search button marked 1, the line under it with the item's name and size marked 2, and Starts When The Level Loads](img/level-items-spawn-inspector.png)

   The search button is 1 in the picture. The box takes the rifle's size and lies on its side above the table, and
   its name shows above it. The line under **Item** (2 in the picture) says the item's name and size. A box a little
   above the table is right: the item drops onto it when the level loads. Only a box inside the table, or more than
   5 m above the ground, gets a warning.

4. Make one more Item Spawn, rename it `Magazine`, set **Position** X `0.4`, Y `1`, Z `1.8`, and **Rotation** Z
   `90`, and choose **AK74Magazine_545x39_Bakelite30rd** in its search list.

### Steel targets downrange

5. Make an Item Spawn named `Steel 1` at **Position** X `-1.5`, Y `0`, Z `7.5` with **Rotation** Y `180`, with the
   walls behind it. Press the search button and type `target_`.

   ![The search list of the Item field, filtered by target_: the game's targets, such as Target_PopSteelClassicMini, Target_PopSteelClassicNoReset, and Target_PopSteelPepper, each marked Target, with Target_PopSteelClassicNoReset marked 1](img/level-items-search.png)

   The list shows your mod's items first, marked **This mod**, then every game item. Targets are marked **Target**.
   Choose **Target_PopSteelClassicNoReset** (1 in the picture), the classic popper.

   Its box shows a thick yellow arrow from its front, the side to shoot it from. At **Rotation** Y `180` it points
   at the table.

   ![The classic popper's light blue box from the side, with a thick yellow arrow from its front, pointing left toward the table](img/level-items-popper.jpg)

6. Make one more the same way: `Steel 2` at X `2.5`, Z `9`, turned Y `180`, with **Target_PopSteelPlate20cm**.

### What steel does when it is placed as an item

The game's steel works as a target only in its own ranges and courses. Placed by an Item spawn, it is a normal item:

- **The classic popper** (Target_PopSteelClassicNoReset) falls to one hit on its front, and only then. A hit on its
  back does not drop it. Its arrow in the Scene view shows its front.
- **Plates, minis, and the pepper popper** are loose props. They count no hits and never fall: a plate shot swings
  a little and stands back up, and a player can pick it up.

For steel that falls and scores in every case, make the level a course and use course targets: see
[Every course target](level-course-targets.md).

### An item of your mod

7. To place an item of your mod, such as Rail Kit's **Crate**, make an Item Spawn and choose the item in the list's
   first rows, marked **This mod**. The level must be in the same profile's **Levels** list as the item.

   An item of your mod is placed only when the VendO lists it. Leave **Listed** on in its VendO part.

### Later, on a signal

8. A spawn's **Starts** is **When The Level Loads** by default. **Waits For A Signal** places its item only when a
   signal of your level starts it, once: a crate that drops in when the player presses a button.

9. To start it, add a **TubeKit On Signal** to the spawn's GameObject, name the signal, and set **Do** to **Spawn**.
   A **TubeKit Trigger** sends the signal: see [Doors, buttons, and signals](level-signals.md).

## Check it worked

- The TubeKit Level's problems say nothing about the spawns, and each box sits on the table or the floor.
- Press **Test in Game** in the TubeKit window, then load the level from the Hub's sandbox panel. The gun and the
  magazine lie on the table, and the two targets stand downrange. Shoot the popper on its front: it falls.

![Inside Yard from behind the table: the AK-74 and its magazine on the table, sharp, and the two steel targets downrange, out of focus](img/level-items-in-game.jpg)

## If it did not work

| You see | Do this |
| --- | --- |
| The search button is gray | No game content list in the project. Press **Refresh** beside **Game content list** in the TubeKit window. |
| A box of 0.3 m that does not match the item | The content list is older than TubeKit 1.2.0 and has no sizes. Refresh it. |
| `... has no ground within 5 m below it, ...` or `... stands inside ...` | Press **Lift it onto the ground below**. |
| `... names ..., which the game content list does not have. The game's item of that name is ....` | Press the button **Use ...**: the game's item has another path, such as `Item/` before its name. |
| `... places ..., which the VendO does not list, so the game cannot place it. ...` | Press **List it in the VendO**. |
| The item is not in the game, and the log says `the game has no item ...` | The ID is wrong for your game build. Choose the item again in the search list. |

Every other message is on [The level's checks and their fixes](level-checks.md).

## Next

- [Enemies in a level](level-enemies.md): enemies that guard, wander, or patrol, and come back after a while.
- [Where enemies can walk](level-enemy-navigation.md): the ground the game's enemies walk on.
