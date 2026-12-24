# Every course target

Each element of the game's own courses that a course of yours can have, and how to place it.

A course target is a **TubeKit Spawn** of the **Kind** **Course Target**, made with **GameObject > TubeKit > Course
Target**. Its **Type** says what it is, its **Shape** which one. Its white arrow is its front, the side the shooter
sees: point it at where the shooter stands. Each is drawn in the Scene view at the game's true size.

![The Scene view of one target of each type in four rows, each with its label and its white front arrow: paper, paper with a hard cover, a tuxedo, a no-shoot, animated paper with its path, a popper, a plate, a Texas star, a plate rack, a hand plinth, and a climb handle](img/level-course-targets.jpg)

## Paper

| Type | Shapes | What it does |
| --- | --- | --- |
| **Paper** | **Full**, **Hard Cover** (**Left Half**, **Right Half**, **Upper Half**, **Diagonal Left**, or **Diagonal Right**), **Tuxedo** | Two hits count: A 5, C 4, D 2. A hit on a hard cover does not count. A **Tuxedo** is paper with a no-shoot over it. Each hit short of two costs 10. |
| **No-Shoot** | | Every hit costs 10. |
| **Animated Paper** | | A paper target that moves once: **Slide Up** (1 m up), **Slide Left** or **Slide Right** (1 m to the shooter's left or right), **Swing Left** or **Swing Right** (to the shooter's side, ending 0.6 m to the side and 0.6 m lower). The Scene view draws its path. It starts with the run, or when its **Starts On Signal** arrives, such as a steel's **Sends When Down**. |

Place paper where its middle should be. Paper may ride a part that moves: put it under a GameObject that a
**TubeKit Motion** or an Animator moves, and it goes along and scores where it is.

## Steel

| Type | Shapes | What it does |
| --- | --- | --- |
| **Steel** | **Popper**, **Mini Popper**, **Plate, 20 cm**, **Plate, 30 cm**, **Pepper Popper**, **Mini Pepper Popper** | 5 points when it falls, 10 off when it stands at the end. **Sends When Down** sends a signal when it falls. |
| **Spinner** | **Texas Star** (3, 4, 5, or 6 Plates), **Plate Rack Spinner** (4, 6, or 8 Plates) | 5 points for each plate shot off. |
| **Plate Rack** | **Stand** | 5 points for each plate down. |

Place steel on the ground, where its foot stands. Steel cannot ride a moving part: it hangs on the world with hinges.

Point a plate's white arrow at the shooter, as every other target's. In the game, a steel plate stands with its back
to the shooter, so it falls away from a hit, as on the game's own courses: TubeKit turns it so for you. Poppers,
spinners, and plate racks face the shooter.

## For the shooter

| Type | Shapes | What it does |
| --- | --- | --- |
| **Hand Plinth** | **Left Hand**, **Right Hand** | The player holds one hand on it. **Sends While Held** sends a signal when the hold is done, **Sends When Let Go** when the hand comes off. A **TubeKit On Signal** shows or hides a blocker with them, as the game's own courses do. |
| **Climb Handle** | **0.8 m**, **0.2 m** | A handle the player climbs on. |

## Not a target

- The start panel stands in front of the **Player Start**. The stop buttons are **TubeKit Course**'s **Stop Button**
  and **Second Stop Button**.
- The areas the player shoots from are **TubeKit Course Area** boxes. Their fault line shows on the floor.
- A gun or a magazine on a table is an **Item** spawn. In a course the game places it again at each start of a run,
  because the start of a run takes away every gun.

## Next

- [A whole level](level-showcase.md): every level feature at once, and the page that teaches each.
- [Make a dynamic shooting course](level-course.md): a course from the start.
- [What a level cannot have yet](level-cannot-have.md): what a course cannot have, and why.
- [The level's checks and their fixes](level-checks.md): what the build says about a course.
