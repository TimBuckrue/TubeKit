# What a level cannot have yet

What a level made in the Unity editor cannot have in TubeKit 1.0.0, and what to do meanwhile.

| A level cannot have | Meanwhile |
| --- | --- |
| Baked lighting: lightmaps, light probes, and reflection probes | Light it in real time: a sun, the ambient light, and up to 24 point and spot lights. See [Light, sky, and fog](level-light-sky-fog.md). |
| Shadows of its lights, and reflections of the level | Darker colors under overhangs and in corners, painted into the textures, read as shade. |
| Enemies, navigation for them, targets, and spawners | Spawn targets and items from the VendO. To change the enemies of the game's Facility levels, see [A stage's enemies](campaign-enemies.md). |
| Scripted events, moving or animated parts, triggers, doors, and sounds of its own | A level built in code can add behavior of your own. See [A sandbox level](code-sandbox-level.md). |
| Water, decals, terrain, particle systems, and skinned meshes | Make the ground a mesh with a Mesh Collider. |
| A sky other than one color | Pick a color, and a fog of the same color, so the level fades into the sky. |
| A base scene other than the Indoor Range | None. Every mod level, made in Unity or in code, is built on the Indoor Range. |

TubeKit leaves out what the game would not use, with a note on the TubeKit Level: rigidbodies, cameras, audio sources,
animators, particle systems, and scripts that are not TubeKit's. See [The level's checks and their fixes](level-checks.md).

## Next

- [Not yet](not-yet.md): everything else TubeKit cannot do yet.
- [What a level cannot have yet](../UNITY.md#what-a-level-cannot-have-yet) in TubeKit for Unity's manual.
