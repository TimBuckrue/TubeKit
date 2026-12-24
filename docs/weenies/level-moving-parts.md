<!-- kind: tutorial -->
# Parts that move

A door that slides, a target that runs along a rail, a lift, a lamp that blinks: animated in Unity's Animation window,
played by the game.

![A sliding door of a level standing half open in the game](img/level-motion-door-in-game.jpg)

## What you will make

A door that slides open in half a second. You animate it with Unity's own Animation window, and a **TubeKit Motion**
says when it plays and how. The same steps make any part that moves, turns, grows, shows and hides, or changes a
light. To open the door when the player walks up, read [Doors, buttons, and signals](level-signals.md) next.

## What you need

- [Your first level](level-first.md), done: a level scene open in Unity.
- The game closed.

## Steps

1. In the Hierarchy, make a cube for the door: right-click an empty spot, choose **3D Object > Cube**, and name it
   `Door`. Set its **Position** to `0`, `1.25`, `8` and its **Scale** to `2`, `2.5`, `0.2`.

   A gray slab stands in the yard, with a Box Collider of its own.

2. With `Door` selected, choose **Window > Animation > Animation**.

   The Animation window opens and says `To begin animating Door, create an Animator and an Animation Clip.`

3. Press **Create** in the Animation window and save the clip as `Door Open` in your mod's folder.

   `Door` gets an **Animator**. The Animation window shows an empty timeline.

4. Press the red record button. Drag the time line to `0:30` (half a second) and set the door's **Position** X to `2`.

   ![The Animation window with the clip Door Open: the two keys of the door's position, at 0:00 and 0:30, marked 1](img/level-motion-animation.png)

   Two keys appear on the timeline (1 in the picture): the door at the start, and the door moved 2 m to the side at
   0:30.

5. Press the red record button again to stop recording. Select the clip `Door Open` in your Project window and clear
   **Loop Time** in the Inspector.

   A door opens once and stays open. A clip with **Loop Time** on plays again and again.

6. With `Door` selected, press **Add Component**, type `TubeKit Motion`, and add it. Set **Starts** to
   `Waits For A Signal`.

   ![The TubeKit Motion inspector: Clip Door Open, 0.5 s, Starts Waits For A Signal marked 1, Plays As The Clip Says marked 2, and Speed marked 3](img/level-motion-inspector.png)

   **Starts** is 1 in the picture. The inspector shows the clip it plays: **Clip** `Door Open, 0.5 s`. **Plays** (2 in
   the picture) is `As The Clip Says`, and the line under it says `Once, as Loop Time is off`. **Speed** (3 in the
   picture) stays `1`.

7. Press **Check** on the TubeKit Level.

   No problem about the door. A door that waits for a signal stands still until a signal plays it.

## Check it worked

Set **Starts** to `When The Level Loads` for a moment, and test the level in the game: the door slides open as the
view fades in. Set it back to `Waits For A Signal` when you add the signal that opens it.

## What a TubeKit Motion sets

| Field | Choices |
| --- | --- |
| **Starts** | `When The Level Loads`, or `Waits For A Signal` |
| **Plays** | `As The Clip Says` (Loop when Loop Time is on, Once when it is off), `Once`, `There And Back` (a button that goes in and comes back), `Loop`, `Ping Pong` (a target on a rail) |
| **Speed** | `0.05` to `20`. `1` is the speed the clip was made at |

An object with an Animator and no TubeKit Motion plays its clip when the level loads, as **Plays** `As The Clip
Says`.

![A target on its rail in the game, partway along](img/level-motion-rail-in-game.jpg)

## What a clip may animate

| In the clip | In the game |
| --- | --- |
| Position, Rotation, and Scale of the object and of objects under it | Played exactly, at any depth |
| The object's active box (the check box beside its name) | Shown and hidden |
| A Light's Enabled, Intensity, and Color | Played: blinking alarm lights cost nothing extra |
| Anything else, such as a material's color or a renderer's Enabled | Left out, with a warning that names it |

TubeKit plays the clip in its Animator's default state, on the first layer. Transitions, parameters, Blend Trees,
Animation Events, and Timeline are not played: a level runs no code. To turn a glowing part on and off, show and hide
it.

## Floors that move

The player rides a floor that moves straight up and down, at most 1 m/s. A floor that moves sideways or turns slides
away under the player, who stays where they stand. Items resting on a moving floor ride along with it.

| Check | What it says |
| --- | --- |
| A part the player can stand on moves up or down faster than 1 m/s | `A lift may move at most 1 m/s.` Make its clip longer, or set its keys' tangents to Linear |
| A part the player can stand on moves sideways or turns | `The player is not carried sideways or turned: the part slides away under them.` |
| A lift starts or stops at once | Items resting on it may hop there. Ease its keys |

Bullets leave no holes on moving parts, so none is left hanging in the air when a part moves on. The impact sound
still plays. A bullet that hits a moving part still counts as a hit for **It Is Shot**.

## If it did not work

| You see | Do this |
| --- | --- |
| `Door has an Animator with no Controller, so it does not move.` | Select the object and press **Create** in the Animation window, or remove the Animator. |
| `The clip Door Open animates Mesh Renderer m_Enabled of Door, which a level cannot play, so it is left out.` | Show and hide the object instead: record its active box. |
| `The Animation window is previewing or recording, so the level's clips cannot be read.` | Turn off the record button and **Preview** in the Animation window, then build again. |

## Next

- [Doors, buttons, and signals](level-signals.md): open the door when the player walks up, or presses a button.
- [The level's checks and their fixes](level-checks.md): every message about moving parts.
- [Moving parts](../UNITY.md#moving-parts-signals-and-sounds) in TubeKit for Unity's manual.
