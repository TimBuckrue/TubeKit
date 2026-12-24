# Where enemies can walk

**Enemy Navigation** on the TubeKit Level: the game works out where enemies can walk in your level, from its colliders,
each time the level loads.

## What it does

The game's enemies walk only on a navigation mesh: the floors, ramps, and steps they can reach. With **Enemy
Navigation** on, the game builds one for your level while the view is still black, before the player can move. Then
the enemies the VendO's Sosig spawner makes walk and chase in your level as in the game's own.

It is on in every new level, and in every level made before TubeKit 1.2.0. You set nothing else.

## What counts as ground

| In your level | For enemies |
| --- | --- |
| A collider of the level with a flat or sloped top | Ground, up to a slope of 45 degrees |
| A step up to 0.55 m high | Climbed |
| A gap, a ladder, a door, or a step higher than 0.55 m | Not crossed. Enemies go around, or stay on their side |
| A wall or a box | Walked around, with 0.4 m to spare |
| A space lower than 1.7 m | Not walked under |
| A collider marked Is Trigger | Not ground. The export leaves it out anyway |
| A mesh without a collider | Not ground. Only colliders count |

Make every floor enemies should reach one connected walkable area: a ramp or low steps between levels of floor.

## See where enemies can walk

1. Click the GameObject with the **TubeKit Level** in the Hierarchy.
2. In the **Game** group, under **Enemy Navigation**, check **Show Enemy Navigation**.

   The Scene view shows the walkable ground in translucent blue, with its edge, worked out as the game works it out
   when the level loads. The line under the checkbox counts its triangles. It follows every change of your colliders.

![The Scene view of Yard with Show Enemy Navigation on: the floor covered in translucent blue, cut out 0.4 m around the two walls, the pillar, and a crate, and the crate's top blue too](img/level-navigation-overlay.jpg)

The blue stops 0.4 m short of every wall: an enemy is that round. A top too small, too steep, or too high to reach
stays clear. The enemy spawns' checks use the same ground: a spawn or a patrol point more than 1 m from it gets a
warning with the button **Move it onto the nearest walkable point**. See [Enemies in a level](level-enemies.md).

Inside a large solid object taller than an enemy, such as a 2 x 2 m pillar, the game's build also makes a small patch
of ground no enemy can reach, as Unity's own does. It harms nothing in the game. The overlay hides it behind the
object's own faces, and the checks never count it: a spawn on it gets a warning.

**Show Enemy Navigation** is for the editor only, and it is off again the next time Unity starts.

## Turn it off

1. Click the GameObject with the **TubeKit Level** in the Hierarchy.
2. In the **Game** group, clear **Enemy Navigation**.

   The level's problems show a note: `Enemy Navigation is off, so enemies cannot walk in this level, and the VendO's
   Sosig spawner does nothing in it.` Its button **Turn on Enemy Navigation** turns it on again.

Turn it off only for a level where enemies have no place, such as a gallery of targets. It costs little: about 10 ms
for an arena, and less than 0.2 s for a level 200 m wide, while the view is black.

## A level built in code

`LevelDefinition.Navigation` is the same switch, on by default. The game builds the navigation from the colliders under
`LevelBuildContext.Root`, after your Build routine. Colliders outside the root, triggers, and mesh colliders whose
mesh cannot be read are left out.

## Next

- [Parts that move](level-moving-parts.md): doors, lifts, and targets on rails.
- [Enemies in a level](level-enemies.md): enemies that guard, wander, or patrol in your level.
- [The level's checks and their fixes](level-checks.md): every message about a level.
