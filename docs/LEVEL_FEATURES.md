# Adding a level feature

For developers of TubeKit. A level feature is one named part of a level, such as navigation for enemies, lightmaps,
or moving parts. It lives in files of its own and is added with one line on each side. The feature `navigation` is the
worked example: read its files beside this page.

## The checklist

Replace `Name` with the feature's name in Pascal case and `name` with it in lower camel case.

| # | File | What it holds |
| --- | --- | --- |
| 1 | `src\Levels\Features\Name\NameFeature.cs` | `internal sealed partial class NameFeature : LevelFeature`: `Name`, `Order`, the reading of its fields, its rules and messages, `MinReader`, `Budget`, `Digest`. Unity-free: no `UnityEngine`, no game type. |
| 2 | `src\Levels\Features\Name\NameFeature.Game.cs` | The same partial class: `Define`, `Steps`, `Probe`, `StepSeconds`. Every game member and game assembly it uses, in methods of their own marked `NoInlining`. |
| 3 | `src\Levels\Backend\LevelFeatureList.cs` | One line `new NameFeature(),` in the list, sorted by name. Take the feature's `Order` from the table there. |
| 4 | `python\tubekit_py\levelfeatures\name.py` | `NAME`, `ORDER`, and `read_level`, `read_node`, `check_level`, `digest`, `digest_node` as needed, rule by rule as file 1, with the same messages. |
| 5 | `python\tubekit_py\levelfeatures\__init__.py` | One line `"name",` in `NAMES`, sorted by name. |
| 6 | `unity\com.retubed.tubekit\Editor\Levels\Features\NameFeature.Editor.cs` and `.meta` | The same partial class, in the namespace `TubeKit.Backend`: `IsContent`, `Handles`, `ExportNode`, `Export` with its checks and fix buttons, `Write`, `WriteNode`, `InspectorGroup`, `Inspector`, `SceneGui`, `Since`, `OlderTubeKit`. |
| 7 | `unity\com.retubed.tubekit\Runtime\TubeKitLevel.Name.cs` and `.meta` | Only for fields on the TubeKit Level: the partial class `TubeKitLevel` with them, each with a `Tooltip`. A new component of its own instead has its own file, named as the component. |
| 8 | `tests\levels\features\name\cases.py` | `CASES`, as in `tests\levels\make_vectors.py`: good and broken levels with their expected skips and warnings. |
| 9 | `tests\levels\mod\SelfTestLevelName.cs` | A partial of `LevelsTestMod` with `void AddFeatureSuites_Name()`, which adds the suite `levels-name` with `Mod.SelfTest.Suite("levels-name", ...)`. Found by itself. |
| 10 | `unity\DevProject\Assets\TubeKitTests\Editor\NameTests.cs` and `.meta` | `[TkTest]` tests: the export writes and reads back the field, each check fires and its fix works. |
| 11 | `docs\weenies\level-<what>.md` | The maker's page, with its line in `docs\weenies\README.md`, and the feature's rows in `docs\LEVEL_PACKAGE.md`, the Levels part of `docs\UNITY.md`, `docs\weenies\level-checks.md`, and `docs\CHANGES.md`. |

Then run, from the repository:

```powershell
python tools\sync_unity_shared.py
python tests\levels\make_vectors.py
python tools\docs\gen_weenies_ref.py
```

`sync_unity_shared.py` copies file 1 into `Editor\Shared` with its `.meta`, by itself. `make_vectors.py` writes the
cases of file 8 into `tests\levels\vectors\name`. A public member for code levels (as `LevelDefinition.Navigation`)
also needs `python tests\test_api.py --update` and `python tools\gen_reference.py`.

`tests\levels\test_levels.py` then checks that the feature has its line in both lists, its cases, the same name and
order in C# and Python, and that all three readers read its vectors the same, digest included.

The only shared lines a feature adds are 3 and 5. Everything else is files of its own, and its rows in the docs.

## Reading

- `ReadLevel` runs after the level's own fields, before its nodes. `ReadNode` after a node's own fields.
  `CheckLevel` after the last node, for indexes, counts, and limits. Each in the features' order.
- Use `LevelReader`'s value helpers (`OptBool`, `ReqNum`, `OptVec`, and the rest), and itempkg's in Python, so the
  messages are the same words as every other field's.
- Keep what you read in `l.Parts.Set(new NamePart { ... })` or `n.Parts.Set(...)`, a class of the feature's own. Read
  it back with `Parts.Get<NamePart>()`. Set a part even when the field is missing, with its default.
- Write `Digest` (and `DigestNode`) as the exact text Python's `digest` writes. The offline test compares them.

## minReader

A writer sets the file's `minReader` to the highest `MinReader` any feature returns for any level. The rule:

- Return 1 when a TubeKit that ignores the field still shows the level as meant. A missing extra, such as no
  navigation, no reflection probes, or a sky that falls back to its color.
- Return 2 when the level is wrong without the field: lightmaps (the level would be dark), a floor that moves, or
  anything the player must see or stand on.
- `LevelReader.ReaderVersion` is 2 for all of TubeKit 1.2.0. Never raise it in a feature's branch.
- For a level that returns 1 but plays worse with an older TubeKit, set `Since` and return a sentence from
  `OlderTubeKit`. The export then warns when the profile's TubeKit Version is older.

## Failure

- At read time, a mistake (a helper throws, or `throw new LevelReader.Mistake(path, what)`) leaves the level out
  with the message. Do so when the level would be wrong without the part. When the level is fine without it, call
  `r.Warn(path, what)` and leave the part out.
- In the game, a step that throws, or holds the view black longer than `StepSeconds` (default 10), is one error line
  naming the level and the feature. The feature's later steps and updates are skipped. The level loads without it.
  Its `Leaving` and `AfterHub` steps still run, so put back only what you changed.
- `Probe` runs once. A missing game member turns the feature off for every level, with one warning.
- In Unity, a feature that throws is one error naming it, and the other features still run.

## The game's steps

Add steps in `Steps(LevelSteps s)` with `s.Add(phase, step)`. A step is `Func<LevelContext, IEnumerator>` (yield
null for the next frame, or yield another `IEnumerator`), or `Action<LevelContext>`. Steps of a phase run in the
features' `Order`.

| Phase | When | The view |
| --- | --- | --- |
| `BeforeNodes` | After the strip and TubeKit's defaults, before the level's Build routine | Black, waited for |
| `AfterNodes` | Every node stands, the colliders are in place | Black, waited for |
| `Lighting` | The level's sun, sky, ambient, and fog are set | Black, waited for |
| `AfterFadeIn` | The view fades in, the player can move | Not waited for |
| `Leaving` | The player leaves (BeforeSceneExit) or the build failed. The level still stands. Reverse order, at once | |
| `AfterHub` | A few frames after the Hub loaded. The level is gone. Reverse order, at once | |

What the `LevelContext` gives a step:

| Member | What |
| --- | --- |
| `Definition`, `Level`, `Mod` | The level, as the mod or the package defined it |
| `Package`, `Items`, `Files` | The package's level as read (null for a level built in code), its items.json, the files items.json names (from `AfterNodes`) |
| `Material(id)`, `Mesh(id, readable)`, `Texture(file)` | A material, mesh, or texture of items.json by its ID, as the level's nodes have it: made once for the level and every feature, tracked and destroyed with the level (from `AfterNodes`, null for a level built in code or an ID items.json lacks). Ask here rather than import from `Files`, so a texture a node and a feature both use is made once. `readable` gives the copy whose data can be read, as a mesh collider's or a particle shape's |
| `PackageFolder`, `ReadFiles(paths)`, `WaitFiles(read, seconds, done)` | The package's folder, and the feature's own files: started on a worker from `BeforeNodes` on, waited for in a later step. Unsafe paths, missing files, and files above `LevelFiles`' limits are left out with a warning. A level built in code reads nothing |
| `Root`, `Scene`, `HeadCamera` | The level's root (everything goes under it and goes with the scene), the scene, the player's camera |
| `Node(i)`, `NodeCount` | The GameObject of a package node by its index (from `AfterNodes`) |
| `ColliderBounds()`, `RendererBounds()` | The box around the level's colliders or renderers |
| `AddToBulletBox(b)` | A box bullets must fly in, beside the colliders (a moving part's sweep), until the end of `Lighting` |
| `ViewIsBlack`, `Runner` | True during the build phases. The level's own MonoBehaviour |
| `OnUpdate`, `OnFixedUpdate`, `Start` | Work each frame, each physics step, or in a coroutine, guarded, until the leave |
| `OnLeaving`, `OnAfterHub` | Teardown, the last asked first |
| `Track(asset)` | An asset destroyed after the Hub loaded |
| `Provide<T>`, `Find<T>` | A typed service for the other features of the level, such as `NavigationExclusions` |
| `WaitFor(ready, seconds, done)` | Waits for one of the game's own systems |
| `Log` | Lines that start with the level's name and the feature's |

Never reach into another feature's fields. Offer a small service class with `Provide` in an early phase, and find it
with `Find`, which is null when that feature is off or absent. The worked example: navigation offers
`NavigationExclusions` in `BeforeNodes`, and a feature with a lower `Order` (motion, 150) calls
`c.Find<NavigationExclusions>()?.LeaveOut(go)` in its `AfterNodes` step, before navigation builds at 200.

`Define` copies what the feature read into a `LevelDefinition` field, when there is one for code levels, so the steps
read one place. Navigation sets `LevelDefinition.Navigation`.

## Limits and budgets

- Hard limits (at most N of a thing) are reading rules: a mistake in all three readers, with vectors, and the same
  number as an error in the Unity check.
- Costs go into `Budget(l, b)`: `b.Add(LevelBudget.Kind.Memory, bytes, "what")`, `Triangles`, or `LoadTime` in
  milliseconds of black view. TubeKit for Unity adds every feature's to the level's own, and warns when a total passes
  its limit (1 GB, 3,000,000 triangles, 10 s).

## TubeKit for Unity

- `IsContent(go)` makes a GameObject a node though it has no mesh, collider, or light. `Handles(c)` keeps a component
  out of the "left out" note.
- `ExportNode` runs in the walk for each node, `Export` once after it. Add checks with `e.Error`, `e.Warning`, and
  `e.Note`, each on the object it names, and give a fix with `issue.FixLabel` and `issue.Fix` (change objects through
  `ExportFix.Change`, so undo works). `e.Building` is false for the inspector's checks: then write nothing.
- `Write` and `WriteNode` add the fields to levels.json. Leave out what equals the reader's default.
- `InspectorGroup` names the group (`LevelInspector.Game`, `SkyAndLight`, `Surfaces`, `Identity`, or a new name for a
  group of its own after them). `Inspector(i)` draws the fields with `i.Prop("field", "Label")`. Show a field only
  when it applies. Prefer Unity's own tools over new fields: a component of its own only when Unity has nothing a
  level can read.
- `ExportsHidden(go)` exports an inactive GameObject, with what is under it, as a hidden node that the level switches
  on later. Inactive objects are left out otherwise.

## Motion and signals

The feature `motion` (order 150) plays a level's moving parts and its signals, and offers both to the other features
through one service, `LevelMotion`, provided in `BeforeNodes` for every level and bound to the nodes in its
`AfterNodes` step. Find it with `c.Find<LevelMotion>()`. It is null only when the feature is off.

| Member | What |
| --- | --- |
| `Moves(int node)`, `Moves(GameObject)` | True when a clip moves, turns, or scales the node or one above it. Answers from `BeforeNodes` (by index) and `AfterNodes` (by object) |
| `AnimatesLight(int node)` | True when a clip changes the node's light |
| `Send(name)` | Sends a signal. It arrives the next frame. Names compare without case |
| `Listen(name, handler)` | The handler runs each time the signal arrives, with the name as sent |
| `AddAction(word, handler)` | Carries out an action word of yours for a TubeKit On Signal: the handler gets the listener's node, its index, and the signal. Ask in `BeforeNodes` or `AfterNodes` |
| `Shot` | An event: a bullet hit a collider of a moving part or of a part with a shot trigger, with the hit's point, normal, velocity, energy, and mass (`LevelHit`) |
| `Reached` | An event: a motion reached its end or its start, by its node's index |
| `ResetAll()` | Puts the level back as it loaded: every motion at its start, every node shown or hidden as exported, queued signals and delays dropped, Only once triggers armed again, and the load triggers fired again |

To give TubeKit On Signal an action of your own, such as `spawn`:

1. Return it from `SignalWords` in your shared file (`internal override string[] SignalWords => new[] { "spawn" };`)
   and list it in your Python module as `SIGNAL_WORDS = ["spawn"]`. The motion feature's readers then accept it in a
   level's listeners. A word that no feature of the reading TubeKit knows is a warning, and that listener is left out.
2. In Unity, return its menu label from `SignalWordLabel(word)` (such as "Spawn") and say which objects can take it
   with `CanDo(word, go)` (such as objects with a TubeKit Spawn). The On Signal menu and its check use both.
3. In the game, call `c.Find<LevelMotion>()?.AddAction("spawn", (go, node, signal) => ...)` in an early step.
4. Signals your parts send or wait for because a maker set them (a steel target's signal, a spawn that waits) go to the
   Unity check of names through `SignalsSent(e)` and `SignalsHeard(e)`, so it does not warn that nothing sends or hears
   them. Signals your feature sends by itself, asked or not (a course's run started and run ended), go through
   `SignalsSentAnyway(e)`: they count as sent, and nobody is warned that nothing listens for them.

A feature that must bake, combine, or mark objects static asks the motion feature first: in Unity
`MotionFeature.Moves(go)` and `MotionFeature.AnimatesLight(light)`, in the game `LevelMotion.Moves`.

## Another base, another moment

Most levels are built when their scene loads, in the Indoor Range, stripped, with the view held black
(`LevelBuilder.Begin`). A feature that needs another base and another moment uses `LevelBuilder.BeginAt(entry, scene,
stage)` from its own patch, as the course feature does when the player starts a course in the Dynamic Shooting scene
(`CourseSystem.Game.cs`):

- `LevelStage` says where the level's root stands (`Origin`, `Rotation`), the level's space (`Box`, for the fog and the
  bullets), whether the view stays black while it builds (`Hold`), what the feature keeps with it (`Owner`), and who
  is told when the build ends (`Done`, true, or false with the step and the reason).
- A stage build skips the strip, the gameplay setup (vault scenes, sound classes, Return To Hub), TubeKit's default sky
  and ambient light, the fade-in, and the player's placement and ground check. The game moves the player. A package
  level on a stage places no VendO, writes its ambient light into the scene's settings only (never its light probes),
  and its fog covers its stage only. The bullets' box grows over it as for every level.
- The phases of every feature run as in any level. `LevelBuilder.OnStage` and `Stage` tell a feature where it is. A
  feature that must not run there returns early: navigation is off because the course feature's `Define` sets
  `LevelDefinition.Navigation` false, and `ListedInHub` false keeps the level out of the Hub's sandbox panel.
- A failure on a stage is one error line and `Done(false, ...)`. The player stays where they are: never a trip to the
  Hub.
- `LevelBuilder.TearDown()` takes a stage down while its scene stays: Leaving, then AfterHub, the tracked assets
  destroyed, the root and the builder gone, all at once. When the scene ends first, the stage goes as any level does.
