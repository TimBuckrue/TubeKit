<!-- kind: tutorial -->
# Your first level

A level of your own in the Hub's sandbox panel, made in the Unity editor with no code.

![Yard from the player's start: a gray floor, a concrete wall and a steel wall ahead under a blue sky, and the VendO at the left](img/level-first-in-game.jpg)

## What you will make

**Yard**, a level of your mod **Rail Kit**: a floor, a concrete wall, a steel wall, and a pillar under a blue sky, with
the VendO beside the place you start. You pick it in the Hub's sandbox panel, as you pick the game's Indoor Range. A
level starts empty, with the game's player, VendO, and systems: the game loads the Indoor Range for them, switches
everything else of it off, and builds your level there while the view is black.

A level is a scene. Three TubeKit components make a scene a level: **TubeKit Level** names it and sets its sky and
light, **TubeKit Player Start** marks where the player stands, and **TubeKit VendO Place** marks where the VendO
stands. Everything else in the scene that draws, collides, or shines becomes a part of the level.

## What you need

- [Your first mod, start to finish](start-first-mod.md), done: the project `C:\RailKit` with **Rail Kit** open in the
  TubeKit window.
- TubeKit 1.0.0 or newer, in RETUBED and in your project. Levels made in Unity need it. The level features of the
  next pages, such as baked light, enemies, and moving parts, need 1.2.0: the TubeKit window says so when a level
  uses one, with a button that sets **TubeKit Version**.
- The game closed, for steps 13 to 16.
- For steps 17 to 20: your headset and its VR app running, as for playing. Without a headset, step 15 shows the level
  on the desktop.

## Steps

### Make the level

1. Choose **TubeKit > Create > Level** in Unity's menu.

   When the open scene has changes, Unity asks whether to save them first. **Save** keeps them. **Don't Save** drops
   them. Your items are in their prefabs either way.

   A new scene opens with the yard in the Scene view: a large gray floor, two walls, and a pillar. The Hierarchy lists
   **Level**, **Floor**, **Concrete Wall**, **Steel Wall**, **Pillar**, **Sun**, **Player Start**, and **VendO Place**.
   In the Project window, the folder `Assets > Rail Kit > Levels` holds the scene **Level** and the folder
   `Level Materials` with its three materials.

   ![The Scene view on the new level: the floor, the two walls, the pillar, the green figure of the Player Start marked 1, and the orange box of the VendO Place marked 2](img/level-first-scene.png)

   The green figure (1 in the picture) is the **Player Start**: the player stands there, facing its blue arrow. The
   orange box (2 in the picture) is the **VendO Place**: the VendO stands there, its screen facing its blue arrow. The
   Scene view draws both, and the game never shows them.

2. Click **Level** in the Hierarchy.

   The Inspector shows its **TubeKit Level**, with the groups **Identity**, **Sky and Light**, **Surfaces**, and
   **Game**, the buttons **Check** and **Take Picture**, and the level's problems at the bottom.

   ![The TubeKit Level inspector of Yard, with ID marked 1, Display Name marked 2, Description marked 3, Picture marked 4, Take Picture marked 5, and the line No problems marked 6](img/level-first-inspector.png)

3. In the **Identity** group, set **ID** (1 in the picture) to `Yard`.

   The ID is the level's name for the game and its saves: letters, digits, and underscores. Keep it the same in every
   version of your mod you release.

4. Set **Display Name** (2 in the picture) to `Yard`.

   The display name is what the Hub's sandbox panel shows.

5. Set **Description** (3 in the picture) to `A yard with a concrete wall and a steel wall.`

   The description is the text of the level's own page in the panel.

### Give it a picture

6. In the Scene view, move the view until the yard fills it, the way the panel should show it: hold the right mouse
   button and press W, A, S, and D to fly, and scroll to come closer.

7. Press **Take Picture** (5 in the picture).

   **Picture** (4 in the picture) shows `Level Picture`. TubeKit drew the Scene view as it looks now, 512 x 256, with
   the level's sky behind it, and saved it beside the scene as `Level Picture.png`. The panel shows it on the level's
   tile.

8. Look at the bottom of the inspector.

   It says "No problems. Test in Game in the TubeKit window loads the level in the game." (6 in the picture). Before
   step 7, it said that the level has no picture. [The level's checks and their fixes](level-checks.md) lists every
   other message.

9. Press Ctrl+S.

   The scene is saved. The build reads the saved scene. A scene with changes that are not saved is built as it is,
   with a warning.

### Put it in the mod

10. In the TubeKit window, open the **Mod** group and look at **Levels**.

    ![The TubeKit window's Mod group with TubeKit Version marked 1, the Levels list with Level 1 marked 2, and the New Level button marked 3](img/level-first-levels-list.png)

    **Level 1** (2 in the picture) is the scene **Level**: **TubeKit > Create > Level** added it to the mod shown in
    the profile row. **New Level** (3 in the picture) makes one more the same way. **Add Scene** adds a line for a
    scene you made yourself, and **-** takes a level out of the mod, keeping its scene.

11. Set **TubeKit Version** (1 in the picture) to `1.0.0`.

    A mod with levels needs TubeKit 1.0.0 or newer. With an older number, the build warns that an older TubeKit leaves
    the levels out.

12. Press **Check** in the TubeKit window.

    The **Problems** list has no line about the level. **Check** also writes the level file and reads it back with
    TubeKit's own reader, the same reader the game uses. Its messages start with `The game cannot read the levels.`,
    `The game leaves this level out.`, or `The game's check:`.

### Try it

13. Close the game, if it runs.

14. Press **Test in Game** in the TubeKit window.

    The game starts in a window on the desktop, without sound. It goes to the Hub, finds Yard in the sandbox panel,
    loads it, checks that the player stands on its floor and the VendO on the level, takes two pictures, goes back to
    the Hub, then tests your items. It changes nothing in your own game.

15. Wait until the line under the buttons says `Test`, the date and time, and `0 failed.`

    ![The TubeKit window after Test in Game, with the test's line marked 1 and the picture levels_Yard_view marked 2](img/level-first-test.png)

    The test's line (1 in the picture) gives the count. The Output lists one line per check, such as these:

    ```text
    PASS Yard: loads and is built: built
    PASS Yard: the player stands on the level's ground: on Floor
    ```

    Under the line are the test's pictures. `levels_Yard_view` (2 in the picture) is the level from the player's head
    as the game draws it, and `levels_Yard_sky` is its sky. Click one to open it.

16. Press the arrow beside the big button, choose **Build and Install**, and press **Build and Install**.

    The line under the buttons ends with `installed.`

17. In RETUBED, press **Play**, put on your headset, and wait for the Hub.

18. Open the Hub's sandbox panel.

    ![The Hub's sandbox panel with the tile Yard marked 1 after the game's levels](img/level-first-tile.jpg)

    After the game's levels is **Yard** (1 in the picture), with its picture and `Sandbox Scene` under its name.

19. Pick **Yard** as you pick the game's levels.

    The view stays black while the level is built, then it fades in. You stand at the Player Start, facing the walls,
    with the VendO at your left, as in the picture at the top of this page. Its SPAWNR lists every mod item, as in the
    game's own sandbox levels.

20. Open the pause menu and press **Return To Hub**.

    You are back in the Hub. Everything of the level is gone.

## Check it worked

- The sandbox panel lists **Yard** with its picture, and you stood in it.
- `C:\RETUBED\recompdata\mods\BepInEx\LogOutput.log` has the line of your mod's level file under **Rail Kit**. It says
  `1 level(s) read, 0 left out`.
- **Test in Game** ended with `0 failed.`

## If it did not work

| You see | Do this |
| --- | --- |
| No **Yard** in the panel | Check that **Levels** lists the scene and that **TubeKit Version** is `1.0.0`. Then build and install again. The log says why when the level could not be read. |
| The view goes black, then you are back in the Hub | The log has one error line that names the step that failed. With no floor under the Player Start, it says so: the level's checks show the same as an error, with the fix **Add a floor under the start**. |
| The level's checks show an error | [The level's checks and their fixes](level-checks.md) has every message and what to do. |
| The Output says `Build and Install stopped: 1 error. Fix them and try again.` | The **Problems** list names the level by its ID. Click the line to select what it is about. |

## Next

Make the yard your own, in this order:

- [Floors, walls, and what bullets hit](level-floors-colliders.md): your own models, ramps, and walls.
- [Where the player starts and the VendO stands](level-start-and-vendo.md): the two markers.
- [Light, sky, and fog](level-light-sky-fog.md): a sunset, a dark night, lamps with soft shadows, and reflections.

Then give it life:

- [Targets and items in a level](level-items.md) and [Enemies in a level](level-enemies.md): steel, guns on a table,
  and enemies that guard, wander, or patrol.
- [Parts that move](level-moving-parts.md) and [Doors, buttons, and signals](level-signals.md): doors, lifts, pop-up
  targets, and alarms, with [Sounds of your level](level-sounds.md).
- [Decals](level-decals.md), [Particle systems](level-particles.md), and [Terrain in a level](level-terrain.md):
  signs, fire, hills, and trees.
- [Make a dynamic shooting course](level-course.md): a timed course with a score.
- [A whole level](level-showcase.md): all of it together in one training yard, to see what each feature looks like.

[Levels](../UNITY.md#levels) in TubeKit for Unity's manual has every rule, for every detail.
