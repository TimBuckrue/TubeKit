# What a level cannot have yet

What a level made in the Unity editor cannot have in TubeKit 1.2.0, why, and what to do instead.

| A level cannot have | Why, and what to do instead |
| --- | --- |
| Shadows of lights in real time | The game's shaders draw none, in its own levels too. Set the light to Baked and bake: its shadows are in the lightmaps. See [Light, sky, and fog](level-light-sky-fog.md#bake-the-lighting). |
| Shadows of items, hands, and enemies | The game draws none. Moving things are lit by light probes, without shadows. |
| Shadowmask or Subtractive lighting, Realtime Global Illumination, and Adaptive Probe Volumes | The game's shaders have none of them. Bake with Lighting Mode Baked Indirect and Light Probe Groups. |
| A base scene of its own | Every level is built in the game's Indoor Range, which brings the player, the VendO, and the game's systems. Everything of the Indoor Range you would see is switched off. |
| Squads of enemies that call each other, alarms, Facility encounters, rolled loot, Weenies, and turrets | These are the Facility's own systems. Place enemies and items with TubeKit Spawn: see [Enemies in a level](level-enemies.md). For the Facility's levels, see [A stage's enemies](campaign-enemies.md). |
| Enemies that jump gaps, climb ladders, or open doors | The game's enemies do none of these. Join floors with ramps and steps up to 0.55 m: see [Where enemies can walk](level-enemy-navigation.md). |
| Logic in its signals: counters, conditions, random choices, and scores | A level runs no code. Signals make doors, buttons, lifts, and alarms: see [Doors, buttons, and signals](level-signals.md). For logic, build the level in code: see [A sandbox level](code-sandbox-level.md). |
| A floor that carries the player sideways or turns them | The game's own movement does not ride it, so it slides away under the player. Floors carry the player straight up and down, at most 1 m/s. See [Parts that move](level-moving-parts.md#floors-that-move). |
| A door pushed open by hand on a hinge | A loose hinged door jitters and flings the player's hands and items, and the game has none. Open doors with a zone, a button, or a shot. |
| Bullet holes on moving parts | A hole would hang in the air when the part moves on. The impact sound still plays. |
| The game's reverb on a level's own sounds | The game adds none to them. Bake the room's sound into the sound file. |
| Water | A see-through plane reads as a faint tint in the game, bullets pass through it, and there is no swimming, so it is not built. A lit transparent plane over a floor gives a puddle's look, and only its look. |
| A terrain's painted layers drawn blended, its grass, and its details | The game's shader cannot blend layers and has no grass shader. Use one ground texture, **Tint From Layers**, and meshes for paths and patches. See [Terrain in a level](level-terrain.md). |
| A skinned mesh that moves | A level plays no bones. Pose it in the scene: it is drawn in that pose. See [Floors, walls, and what bullets hit](level-floors-colliders.md#skinned-meshes). |
| Particle lights, triggers, external forces, and custom data | Each would be a real light or a script. The modules are left out: see [Particle systems](level-particles.md). |
| A decal on a moving part | A decal is a mesh laid on its surface when the level is built. See [Decals](level-decals.md). |
| In a dynamic shooting course: scoring numbers of its own | The game's runner scores every course with its fixed numbers: A 5, C 4, D 2, 5 a steel, 10 a penalty. See [Make a dynamic shooting course](level-course.md). |
| In a dynamic shooting course: enemies | The scoring has no rule for them, and a hit on the player fails the run. Make a sandbox level for them. |
| In a dynamic shooting course: steel or spinners on a moving part | Steel hangs on the world with hinges. Put paper on the moving part: see [Every course target](level-course-targets.md). |
| In a dynamic shooting course: a kit of its own | The game has six kits. Choose one, let the player bring their own in the Open mode, or put guns on a table with Item spawns. |
| In a dynamic shooting course: the pop-up motion | No course of the game plays it, so how to start it is unknown. Use Slide Up, Slide Left, Slide Right, Swing Left, or Swing Right. |

TubeKit leaves out what the game would not use, with a note on the TubeKit Level: rigidbodies, cameras, and scripts
that are not TubeKit's. See [The level's checks and their fixes](level-checks.md).

## Next

- [Not yet](not-yet.md): everything else TubeKit cannot do yet.
- [What a level cannot have yet](../UNITY.md#what-a-level-cannot-have-yet) in TubeKit for Unity's manual.
