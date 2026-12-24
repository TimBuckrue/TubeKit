# A whole level

Every feature of a level at once, in one small place: a training yard at golden hour. This page shows what such a
level looks like, and points to the page that teaches each of its parts.

The showcase is a reference for this guide, not a download. TubeKit's own tests build it, bake it, and check it in the
game. To make the same in your level, follow the pages the table below names, one feature at a time.

![The Training Yard in the game from the gate's side: the range house on its pad under a golden sky, the low sun's baked light and shadows on its walls, and the flag on its pole](img/level-showcase-yard.jpg)

## What the level is

**Training Yard** is a yard on a grassy rise ringed with pines. A soil path leads from the start to the range house and
to a shooting bay. A low wall with a gate closes the yard to the west. Everything in it is made of Unity's own tools:
plain box meshes, Unity's Terrain, lights, Light Probe Groups, a Reflection Probe, the Animation window, Audio Sources,
URP Decal Projectors, Particle Systems, and a skinned mesh. The TubeKit components it adds are **TubeKit Level**,
**TubeKit Player Start**, **TubeKit VendO Place**, **TubeKit Terrain**, **TubeKit Spawn**, **TubeKit Motion**,
**TubeKit Trigger**, and **TubeKit On Signal**.

![The Scene view of the Training Yard from the south-east and above: the range house with its lift and flag, the shooting bay with its canopy and backstop, the barrel fire, the west wall with its gate, and the pines on the hills around](img/level-showcase-scene.jpg)

## What is in it

| In the level | How it is made | Taught on |
| --- | --- | --- |
| A golden sky | A Skybox/Procedural material in the Lighting window, Sky on Skybox, Ambient on Environment | [A skybox](level-light-sky-fog.md#a-skybox) |
| The sun and six lamps, with soft shadows | Lights on Baked, baked Directional in the Lighting window | [Bake the lighting](level-light-sky-fog.md#bake-the-lighting) |
| Light on the player's hands, items, and enemies | A Light Probe Group over the yard, closer in the house | [Bake the lighting](level-light-sky-fog.md#bake-the-lighting) |
| A chrome ball that mirrors the room | A Reflection Probe around the room, with Box Projection | [Reflections](level-light-sky-fog.md#reflections) |
| The ground, the soil path, and the pines | A Terrain with three painted layers, Tint From Layers on, and trees at its edge | [Terrain in a level](level-terrain.md) |
| The house, the bay, and the wall | Box meshes with Box Colliders and TubeKit Surfaces, every wall with a thickness | [Floors, walls, and what bullets hit](level-floors-colliders.md) |
| A desk lamp in real time | A Point Light on Realtime under the lamp, beside the baked light | [A lamp](level-light-sky-fog.md#a-lamp) |
| A door that opens as you walk up | A clip that slides it, a zone in front with two triggers | [Doors, buttons, and signals](level-signals.md) |
| A lift to the roof | A clip straight up at under 1 m/s, a zone on it, Toggle Direction | [Floors that move](level-moving-parts.md#floors-that-move) |
| A target on a rail | A clip along the rail, Plays Ping Pong | [Parts that move](level-moving-parts.md) |
| A light switch | A Trigger on A Hand Touches It, the lamp on Toggle Shown | [The seven examples](level-signals.md#the-seven-examples) |
| A gate button that lets the enemies in | One signal, `gate`: the gate rolls open, its sound plays, and two spawns start | [Doors, buttons, and signals](level-signals.md) |
| A pistol, magazines, and a rifle on a bench | Item spawns of the game's items | [Targets and items in a level](level-items.md) |
| A popper and a plate downrange | Item spawns of the game's steel, their fronts to the bench: the popper falls to a shot, the plate swings | [What steel does when it is placed as an item](level-items.md#what-steel-does-when-it-is-placed-as-an-item) |
| Greydogs that wander and patrol | Enemy spawns that wait for a signal | [Enemies in a level](level-enemies.md), [Later, on a signal](level-items.md#later-on-a-signal) |
| Ground the enemies walk on | Enemy Navigation, on by default | [Where enemies can walk](level-enemy-navigation.md) |
| Lane numbers and a sign | URP Decal Projectors | [Decals](level-decals.md) |
| A barrel fire and chimney smoke | Particle Systems on **Universal Render Pipeline > Particles > Unlit** | [Particle systems](level-particles.md) |
| A generator's hum and the gate's roll | Audio Sources: one that plays from the start, one on a signal | [Sounds of your level](level-sounds.md) |
| A flag bent in the wind | A skinned mesh, its second bone turned | [Skinned meshes](level-floors-colliders.md#skinned-meshes) |
| The start and the VendO | The two markers on the soil path | [Where the player starts and the VendO stands](level-start-and-vendo.md) |

![The front of the range house with its door slid aside beside the open doorway, the lamp over it, and the room's light inside](img/level-showcase-door.jpg)

![The open gate seen from inside the yard, the red button on its post and the lamp, and the Greydogs on the grass beyond after the button was pressed](img/level-showcase-enemies.jpg)

![The barrel fire's flames over the rusty barrel, beside the shooting bay's wooden wall, with the bay's target beyond](img/level-showcase-fire.jpg)

## The bay as a course

**Training Yard Bay** is the same shooting bay as a dynamic shooting course in the pack **TubeKit Showcase**: two
papers, a no-shoot, a popper that starts a runner when it falls, the target on its rail, and a stop button on the bench.
It is baked Non-Directional, as a course must be. See [Make a dynamic shooting course](level-course.md) and [Every
course target](level-course-targets.md).

![The course Training Yard Bay at its start: the bench and the red stop button, the lane numbers, and the targets downrange before the backstop](img/level-showcase-course.jpg)

## What its checks say

The level exports with no error and no warning. Two notes stay, and both are fine:

- `Flag is a skinned mesh. It is drawn in the pose it has in the scene. It does not move.`
- `Bullets leave no holes on moving parts, such as Door, so none is left hanging in the air when the part moves on. Their surface still gives the impact sound.`

## Next

- [The level's checks and their fixes](level-checks.md): every message about a level, word for word.
- [What a level cannot have yet](level-cannot-have.md): what no level can have yet, and what to do instead.
