# Dynamic shooting courses: the design

For developers of TubeKit. A maker's guide is `docs\weenies\level-course.md`. The fields are in `docs\LEVEL_PACKAGE.md`,
"A course".

## What a course is

A course is a level with one more block, `course`, and targets that are spawns of the kind `courseTarget`. In Unity it
is a scene with `TubeKit Level` and `TubeKit Course` on its root. Everything a sandbox level has works in a course,
except enemies and navigation.

| Part | Where |
| --- | --- |
| Reading | `src\Levels\Features\Course\CourseFeature.cs`, `CourseTargetKind.cs`, `CourseLayout.cs`, and `python\tubekit_py\levelfeatures\course.py`, `spawnkinds\coursetarget.py`. Vectors in `tests\levels\features\course\cases.py` |
| The game, long lived | `CourseSystem.Game.cs`: the courses, the picker, the start, the end. `CourseGame.Game.cs`: every game type, the patches, the templates, the shell. `CourseBoard.Game.cs`: the local board |
| The game, one build | `CourseFeature.Game.cs`: the shell, the areas, the lattice, the look of the stage, the fall watch. `CourseTargetKind.Game.cs`: the targets |
| The seam | `LevelBuilder.BeginAt` and `TearDown`: a level built on a stage of a scene that stays |
| The self-test | `tests\levels\mod\SelfTestLevelCourse.cs`, the suite `levels-course`, on `package_course` and `package_course_fail` (`make_package_course.py`) |

## The life of a course

1. **Listed.** `CourseFeature.Define` takes the level out of the Hub's sandbox panel (`ListedInHub`), turns its
   navigation off, and hands it to `CourseSystem`. In the Dynamic Shooting scene, the first time the picker or the
   manager asks, `CourseScene` finds the game's templates by name (the smallest course, `IPSCOnboarding1`, and each
   element) and makes one runtime `ChallengeDefinition` per usable course: term `TubeKit/<mod guid>/<level id>`, bay
   type 100 and up, the medals, the kit, the picture. The picker's pack asset is copied with one pack per mod GUID and
   pack name appended. The game's asset is never written. When the shell or the paper target is missing after a game
   update, mod courses are off in that scene with one warning, and the game's courses are untouched.
2. **Started.** The prefix on `Challenge_Manager.StartChallenge()` sees a mod course whose stage does not stand. It
   builds the level with `LevelBuilder.BeginAt` at `CourseSystem.StageOrigin` (0, 150, 40), the view held black, and
   returns false. When the build is done, it calls `StartChallenge()` again, and the game teleports the player to the
   shell's bay and sets it up. A stage stays until another mod course starts or the scene ends. A second start of the
   same course builds nothing.
3. **Built.** The course feature (order 700) copies the shell under an inactive holder before the nodes, the spawns
   feature places the targets into it, the course feature adds the stop buttons and the areas after the nodes and wakes
   the shell, and in the Lighting phase it adds the lattice, the stage's fog, and the switch of the look. The shell and
   the targets of paper, the animated targets, the plinths, and the climb handles are copied from the game's live scene,
   whose objects may be in the middle of a clip at that moment. Every such copy is made inactive with its Animators off
   (`CourseGame.CopyOff`), each Animator is set to its clips' start, and only then is it bound (`CopyAtRest`, or
   `CopyElement` for the targets). An object its own Animator turns, the animated target, sits in a wrapper of ours
   that carries the place and heading, with the object at the wrapper's origin, unturned, when its Animator binds: the
   default the Animator writes back is then square, not the turn the game's object had in its course. A new copy of
   the game's scene must go through these too.
4. **Run.** The game's own `PracticalShootingChallenge` runs it. Postfixes on its `Setup`, `StartChallenge`, and
   `EndChallenge` put the level's moving parts back, place its items again, start animated targets, send `run started`
   and `run ended`, and read the run's tallies for the board.
5. **Ended.** The prefix on `Challenge_Manager.CompleteChallenge` shows the game's card and starts the game's teleport
   after it. The game's save, its online board, its XP, its toast, and its work order are left out.
6. **Gone.** `CourseRun.TearDown` calls `LevelBuilder.TearDown` when another mod course starts: the Leaving and AfterHub
   phases at once, the bay out of the manager's list, the probe scenes unloaded, the scene's probes made whole again.
   When the scene ends, the stage goes as any level does.

## The stage

- The stage is the level's own space put at (0, 150, 40): x and z from -80 to 80, y from -4 to 36. It is far above the
  hall's roof (60 to 65 m), so it never shows the game's bays and they never show it.
- The bullets' box grows over it: outside the box no hit counts.
- The scene's 4442 light probes give black up there. A level without light probes of its own gets a lattice: one load
  of the game's probe scene, 200 probes in two layers of 10 x 10 over the level's box, each with the level's ambient
  light. The lighting feature keeps the scene's own probes and lightmaps (`LightingOptions`), and its environment probe
  covers the stage only (`EnvironmentBox`), so it never reaches into the hall.
- The sky, the ambient light, the reflections, the sun, and the head camera's background are switched each frame by
  where the head is. The fog is a fog volume over the stage, the level's or one of nothing.
- A player 5 m below the stage's lowest collider is put back at the start, and a run that was on fails.
- The other features of a level work on a stage as in any level: moving parts and signals, particle systems,
  decals, and terrain (the suites levels-course-links and levels-course-stuff check them there).

## The board

`TubeKit\Saves\SaveData\Profile<N>\tubekit\Courses.json.gz`. The file's form is at the head of `CourseBoard.Game.cs`.
A board is one list per mod GUID and course ID, layout hash, and mode (0 Open, 1 Predefined), keeping the best 50 and
the last 20 runs. The game's score panel shows the best 10 under its first heading and the last 10 under its second.
The picker's best score is the board's. A write goes to a temporary file that replaces the file, and the file before
it is kept as `.bak`. A broken file is read from `.bak`, or kept aside as `.broken` while a new board starts.

## The layout hash

The board's key. Every reader computes it the same way, and so must any writer that wants to know which board a
course keeps. It is the first 12 hex digits (lowercase) of the SHA-256 of this text in UTF-8, its lines joined with a
line feed and no line feed at the end:

```
course 1
kit <kit>
start <x> <y> <z> <yaw>
stop <x> <y> <z> <yaw>                                         one per stop button, in the file's order
area <x> <y> <z> <yaw> <sx> <sy> <sz>                          one per area
target <type> <variant> <motion> <x> <y> <z> <qx> <qy> <qz> <qw> <rides>   one per courseTarget spawn, in order
item <id> <x> <y> <z> <qx> <qy> <qz> <qw>                      one per item spawn, in the file's order
node <parent> <x> <y> <z> <qx> <qy> <qz> <qw> <sx> <sy> <sz>   one per node, in the file's order
collider <shape> <cx> <cy> <cz> <numbers>                      one per collider, after its node
```

- `motion` is `-` for every type but `animated`, `rides` is `-` for a target that rides nothing, `parent` is `-` for a
  node at the top.
- A collider's numbers after its center: `box` its size (3), `sphere` its radius, `capsule` its radius, height, and
  axis, `convexMesh` and `mesh` the mesh's vertex count and index count, then its 6 bounds numbers from `items.json`
  (`0 0` when `items.json` has no such mesh).
- A number is the 32-bit float the file holds, rounded to 3 places, with no trailing zeros and no `-0`: `1.5`,
  `-0.25`, `0`. Positions are then exact to a millimeter, and yaws to a thousandth of a degree.
- What changes it: anything about what is shot, from where, and what blocks a shot or a step. What does not: names,
  texts, pictures, the pack, the medals, materials, lights, sounds, and the sky.

The vector `tests\levels\vectors\course\ok_layout` holds every kind of line, and the readers' digests of it compare the
hash.

## What a course editor would write

A future editor, as easy as Portal 2's, needs no change to the format. A course is plain data with no Unity objects,
references, or hierarchy:

- The level's `name`, `description`, `picture`, `spawn` (the course's start), and its `nodes`: the stage's floor,
  walls, barricades, and tables as boxes of the package's materials, each with a `box` collider.
- The `course` block: `pack`, `medals`, `kit`, `start`, `stops`, and `areas`, each a position, a yaw, and for an area a
  size.
- One `courseTarget` spawn per element: `type`, `variant`, a position, a rotation that is a turn about the vertical,
  and the options its type has (`motion`, `on`, `send`, `sendOff`, `rides`).
- `item` spawns for the guns and magazines on its tables.

Positions snapped to 0.25 m and yaws snapped to 15 degrees are exact in the file and in the hash. An editor writes
`minReader` 2. It computes the layout hash as above to show a course's best score before the player runs it. Room is
kept for a later `props` list (the game's props by name, each with a position and a yaw), so an editor never makes a
mesh.

## What a course cannot have

| What | Why |
| --- | --- |
| Scoring numbers of the maker's own | The game's card is written with fixed values (10 a penalty, 5 a steel). Every course of the game uses A 5, C 4, D 2. |
| Enemies | No game course has them, the scoring has no rule for them, and a hit on the player fails the run. |
| Steel or spinners on a moving part | They hang on the world with hinges and joints. Paper rides a moving part. |
| Kits of the maker's own | A kit is a saved player state of the game's. The game's six kits, the Open mode, and items on tables cover every game course. |
| The pop-up motion | The game has the clip, but no course of the game fires it, so its trigger is unknown. |
| The game's XP, medals, and work orders | A mod course is easy to make. The game's progress stays the game's. |
