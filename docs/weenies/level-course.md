<!-- kind: tutorial -->
# Make a dynamic shooting course

A course of your own in the game's Dynamic Shooting picker: paper, steel, a start panel, a stop button, a score card,
and a board of your best runs.

![The game's course picker in Dynamic Shooting: the pack Rail Kit Courses, its course selected, with its picture, its medals, and its description](img/level-course-picker.jpg)

## What you will make

A short course in Yard: a box to shoot from, three paper targets, a steel plate that starts a moving target, and a stop
button. In the game it is in the Dynamic Shooting picker in a pack of your mod's own. The game's own course runner
runs it, and TubeKit keeps every run on a board on the player's PC.

A course is a level with one component more. Everything you know from your levels works in a course: floors, walls,
light, moving parts, and signals. Only enemies do not belong in a course.

## What you need

- [Your first level](level-first.md), done: the scene **Level** open.
- [Targets and items in a level](level-items.md), read once: a course target is a **TubeKit Spawn** too.

## Where a course stands

The game builds a course when the player starts it, on a stage of its own high above the Dynamic Shooting hall. The
level's own space is the stage: keep everything within 80 m of the level's origin sideways, and from 4 m below it to
36 m above it. The **TubeKit Course** draws that limit in gray while it is selected.

The game's own rules score it: 5 points for an A hit, 4 for a C, and 2 for a D, two hits a paper target, 5 for each
steel down, and 10 off for each miss, each hit on a no-shoot, and each shot fired from outside every area. The score
is the hit factor (points per second, up to the last shot) times 1000, as on the game's own courses.

## Steps

### Make the level a course

1. Select **Level** and, in its **TubeKit Level**, press **Make It a Course** under **Course**.

   **Level** gets a **TubeKit Course**. A green **Course Area** box stands around the **Player Start**, and a red
   **Stop Button** stands at hand height to its right. The Player Start is the course's start: the game's start panel
   stands in front of it, and the player holds both hands on it to start the run.

   ![The Scene view of Yard after Make It a Course: the Player Start labeled Course start, the green Course Area box around it with its fault line on the floor marked 1, and the red Stop Button beside it marked 2](img/level-course-made.jpg)

   The **Course Area** (1 in the picture) is where the player shoots from. The **Stop Button** (2 in the picture)
   ends the run.

2. In **TubeKit Course**, set **Pack** to `Rail Kit Courses` and leave **Kit** at **Glock**.

   The pack is the button the course is listed under in the picker. The kit is what the player gets in the
   Predefined mode. In the Open mode the player keeps their own items.

### Place the targets

3. Choose **GameObject > TubeKit > Course Target**, name it `Paper 1`, and set **Position** X `-2`, Y `1.3`, Z `8`,
   and **Rotation** Y `180`.

   A paper target of the game's true size stands 8 m ahead, its A, C, and D zones drawn on it. The white arrow shows
   its front, the side the shooter sees: it points at the Player Start. Point every course target's arrow at the
   shooter, steel too: see [Every course target](level-course-targets.md#steel).

4. Make two more: `Paper 2` at X `0` and `Paper 3` at X `2`. On `Paper 3`, set **Shape** to **Hard Cover, Left Half**.

   The covered half is drawn dark: shots there do not count.

5. Make a Course Target named `Plate` at X `-3.5`, Y `0`, Z `7`, Rotation Y `180`. Set **Type** to **Steel**,
   **Shape** to **Plate, 20 cm**, and **Sends When Down** to `plate down`.

6. Make a Course Target named `Slider` at X `3.5`, Y `1.3`, Z `9`, Rotation Y `180`. Set **Type** to **Animated
   Paper**, **Motion** to **Slide Up**, and **Starts On Signal** to `plate down`.

   An orange arrow shows where it goes. It waits until the plate falls, then slides up.

   ![The TubeKit Spawn inspector of Slider: Kind Course Target, Type Animated Paper marked 1, Motion Slide Up marked 2, and Starts On Signal plate down marked 3](img/level-course-slider.png)

   **Type** (1 in the picture) is what the target is, **Motion** (2 in the picture) how it moves, with a line under it
   that says so, and **Starts On Signal** (3 in the picture) the signal it waits for.

### Medals

7. Select **Level**. In **TubeKit Course**, type `8` in **Par Time** and press **Suggest Medals**.

   Gold is a run at the most points in 8 s, silver in about 11 s, bronze in 16 s. Under each medal you see its hit
   factor and the time it allows. The box at the bottom sums the course up: the targets, the fewest rounds, and the most
   points.

8. Press **Build and Install** in the TubeKit window.

   The build checks the course. Each problem is a line with a button that fixes it: see
   [The level's checks and their fixes](level-checks.md).

## Check it worked

1. Start the game, and in the Hub choose **Dynamic Shooting**.
2. At the picker, swipe past the game's packs to **Rail Kit Courses** and choose your course.

   Its name, picture, description, and medals show as the game's own do.

3. Press **Start Challenge**. The view goes black for a moment while the game builds the stage, then you stand at the
   start. Hold both hands on the start panel, shoot, and press or shoot the stop button.

   The game's score card shows your points, your time, and the hit factor. Back at the picker, the panel under the
   course is headed **Best** and **Latest**: your best runs and your newest runs, on this PC only. Nothing is sent
   anywhere, and the game's own save is not touched.

![The game's score card after a run of the course, with the points, the time, the A, C, and D hits, and the hit factor](img/level-course-card.jpg)

## If it did not work

| You see | Do this |
| --- | --- |
| The course is not in the picker | It is in a pack of its own: swipe to the end of the packs. The log names a course that was left out, and why. |
| A shot from the start costs 10 points | The head was outside every area. Make the **Course Area** box taller, or move it over the start. |
| You fall off the stage | TubeKit puts you back at the start, and the run fails. Give the stage a floor or walls beyond the areas: the check says where. |
| A shot goes through a wall | A mesh's face stops shots on its front only, and faces both ways at the same place let a shot through now and then. Give a wall a thickness: a Box Collider, or a mesh closed all round. |
| The log says "Mod courses are off" | A game update changed the Dynamic Shooting scene. The game's courses still work. Wait for a TubeKit that knows the new scene. |

## Next

- [Every course target](level-course-targets.md): paper, steel, spinners, plinths, and climb handles, with a picture
  each.
- [Parts that move](level-moving-parts.md) and [Doors, buttons, and signals](level-signals.md): a course hears
  `run started` and `run ended`, and paper may ride a moving part.
- [What a level cannot have yet](level-cannot-have.md): what a course cannot have, and why.
- [The full reference](../UNITY.md#dynamic-shooting-courses): every field.
