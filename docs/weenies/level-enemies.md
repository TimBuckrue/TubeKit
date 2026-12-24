<!-- kind: tutorial -->
# Enemies in a level

The game's enemies in your level: a guard at a door, a group that wanders a yard, a patrol along a wall, and enemies
that come back a while after they die.

## What you will make

Three groups of enemies in Yard: a Greydog that guards behind the concrete wall, three that wander the far corner, and
a SoSec guard that patrols along the walls. On the way you learn the enemy fields of **TubeKit Spawn**, the drawings
that show what each group does, and how the game keeps level enemies out of vault scenes.

![The Scene view of Yard from above: a purple figure behind the concrete wall with its view drawn as a wedge, a purple figure with a ring and a large circle in the far corner labeled 3 x Greydog, and a red figure with a yellow route of three numbered points along the walls](img/level-enemies-scene.jpg)

## What you need

- [Your first level](level-first.md), done: the scene **Level** open, with **Enemy Navigation** on (it is on by
  default). See [Where enemies can walk](level-enemy-navigation.md).
- The game content list in your project, from TubeKit 1.2.0 or newer. In the TubeKit window, press **Refresh** beside
  **Game content list**.

## The enemy fields

A **TubeKit Spawn** of the **Kind** Enemy places enemies of one kind where its GameObject stands, facing its blue
arrow. The game places them a moment after the view fades in.

| Field | What it does |
| --- | --- |
| **Enemy** | The kind of enemy: one of the game's Sosig profiles, from the search list. The game's own Sosig spawner's enemies come first |
| **Team** | **Auto** gives Greydogs the Infected team, the Hub's people Friendly, and the rest Hostile. Teams fight each other, as in the game |
| **Behavior** | **Guard** stands at the spawn and looks around. **Wander** walks about inside a circle of **Radius**. **Patrol** walks along the spawn's child objects, in their order, round in a **Loop** or **Back And Forth** |
| **Count** | 1 to 8 of them. The first stands at the spawn, the others around it |
| **Respawn** | 0: an enemy that dies stays dead. 5 to 3600: seconds after one dies, another comes, but only while the player is 15 m or more from the spawn |
| **Neutral Security** | For SoSec enemies: they leave the player alone until shot at |
| **No Loot** | Only the weapon in hand, nothing to take from its pockets |
| **Starts** | **When The Level Loads**, or **Waits For A Signal** of your level |

Every enemy sees the player once it has a clear view, and fights as the game's own enemies do. A player who dies
comes back at the Player Start, with the enemies where they are.

## Steps

### A guard behind the wall

1. Choose **GameObject > TubeKit > Enemy Spawn**, rename it `Guard`, and set **Position** X `-3`, Y `0`, Z `14`, and
   **Rotation** Y `180`, so it faces the start from behind the concrete wall.

   A red figure stands behind the wall, named **No enemy**: the spawn names nothing yet.

2. In its **TubeKit Spawn**, press the search button beside **Enemy**, type `greydog`, and choose
   **SProfile_Greydog_Basic_Melee**.

   ![The search list of the Enemy field, filtered by the typed name: the Greydog profiles, each with its shown name, family, and role, and SProfile_Greydog_Basic_Melee marked 1](img/level-enemies-search.png)

   **SProfile_Greydog_Basic_Melee** is the second row (1 in the picture).

   The figure turns purple, the Infected team's color, with the enemy's name above it. A purple wedge in front of it is
   where a guard looks.

### A group that wanders

3. Make an Enemy Spawn named `Wanderers` at **Position** X `8`, Y `0`, Z `10` with the same enemy, and set
   **Behavior** to **Wander**, **Radius** to `4`, and **Count** to `3`.

   A ring shows where the three stand at first, and a circle of 4 m where they wander. The label reads
   **3 x Greydog**.

### A patrol along the walls

4. Make an Enemy Spawn named `Patrol` at **Position** X `-6`, Y `0`, Z `9`, choose **SProfile_SoSecGuard_T0**, and set
   **Behavior** to **Patrol**.

   The problems show: `The enemy spawn Patrol patrols, but it has no points. A patrol needs at least 2: the spawn's
   child objects, in order.`

5. Press **Add points from the spawn**, then **Add Point** (1 in the picture) in the inspector once more.

   ![The TubeKit Spawn inspector of the spawn Patrol: Kind Enemy, the Enemy field with the line SoSec Guard T0, SoSec, Guard under it, Team Auto, Behavior Patrol, Loop Loop, 3 points with the Add Point button marked 1, Count 1, Respawn 0 marked 2, Neutral Security, No Loot, and Starts When The Level Loads](img/level-enemies-spawn-inspector.png)

   Three child objects, **Point 1**, **Point 2**, and **Point 3**, stand 3 m apart on the floor, and a yellow route
   with arrows joins them. Move them where the patrol goes: along the walls, around the pillar.

6. Select the Wanderers and set their **Respawn** (2 in the picture) to `30`: 30 s after one of them dies, another
   comes, while you are 15 m or more away.

### See where they can walk

7. Click the GameObject with the **TubeKit Level**, and in its **Game** group check **Show Enemy Navigation**.

   The ground enemies can walk on shows in translucent blue. A spawn or a patrol point off it gets a warning with a
   button that moves it onto it. See [Where enemies can walk](level-enemy-navigation.md).

## Check it worked

- The problems say nothing about the three spawns, and no figure is red.
- Press **Test in Game**, then load the level. The Greydog stands behind the wall and comes for you once it sees you.
  The three wander the far corner, and the SoSec guard walks its route.

![Inside Yard: the walls and the steel targets, Greydogs wandering in the far corner, and the SoSec guard walking its route, under the blue sky](img/level-enemies-in-game.jpg)

## If it did not work

| You see | Do this |
| --- | --- |
| A figure is red | The level's **Enemy Navigation** is off, the spawn names no enemy, or it is not on walkable ground. The problems say which. |
| `... is not on walkable ground: the nearest is ... m away. ...` | Press **Move it onto the nearest walkable point**. |
| `... places enemies, but the level's Enemy Navigation is off, so they cannot walk. Turn it on.` | Press **Turn on Enemy Navigation**. |
| `... stands ... m from the Player Start with nothing between. ...` | Move the spawn farther away, or behind a wall: a player who dies comes back at the start, beside it. |
| `The level has ... enemies, counted with Count. ...` | Each enemy costs the game much. Above 24 a level may run slowly, and a level has at most 64. |
| `... which the game's own Sosig spawner does not offer: a test or Hub profile. ...` | Choose an enemy from the first rows of the search list. |
| The enemies stand still in the game | They walk only on walkable ground. Check with **Show Enemy Navigation**. |

Every other message is on [The level's checks and their fixes](level-checks.md).

## What the game does with them

- **Vault scenes.** A vault scene saved in the level never holds its enemies or what they carry. Loading a vault scene
  removes every enemy, as the game does, then the level's enemies come back as when it loaded. Enemies spawned from
  the VendO are saved, as in the game's own levels.
- **Leaving.** The enemies and their timers go with the level. Nothing of them is left in the Hub.
- **What they cannot do.** Enemies do not jump gaps, climb ladders, or open doors. They do not call others when they
  see you, and they carry no rolled loot. Squads, alarms, and Facility encounters are the campaign's: see
  [A stage's enemies](campaign-enemies.md).

## Next

- [Where enemies can walk](level-enemy-navigation.md): the ground they walk on, and how to see it.
- [Targets and items in a level](level-items.md): steel targets, guns, and crates placed in the level.
