# The level's checks and their fixes

Every message TubeKit gives about a level made in Unity, what it means, and the button that fixes it.

![The TubeKit Level inspector of a level with problems: the error about the missing Player Start with its button Add a player start marked 1, and the warning about the missing picture with its button Take Picture marked 2](img/level-checks-problems.png)

## Where the checks run

- **In the TubeKit Level's inspector**, at its bottom, while the level's scene is open. They run again as you change
  the scene. **Check** on the TubeKit Level runs them at once.
- **In the TubeKit window**, with every **Check**, **Build**, **Build and Install**, **Make Zip**, and **Test in
  Game**, for each scene of the profile's **Levels** list. A scene that is not open is opened beside the others for
  the check and closed again. The **Problems** list names the level by its ID.

Errors, with a red sign, stop a build. Warnings, with a yellow sign, ask once before a build. Notes are for your
information. A button on a line fixes it for you (1 and 2 in the picture). Where a message below shows `...`, it holds
your own names or numbers.

## The level itself

| You see | Kind | Do this |
| --- | --- | --- |
| `The scene ... has no TubeKit Level. Add one to an empty GameObject, or make the level with TubeKit > Create > Level.` | Error | Press **Add a TubeKit Level**. It adds a GameObject **Level** with one, named after the scene. |
| `The scene has ... TubeKit Levels. A scene is one level. Remove all but one.` | Error | Remove the other TubeKit Level components. |
| `The level has no ID. Set one with letters, digits, and underscores, and keep it between releases.` | Error | Press **Make an ID from the name**. |
| `The ID ... may hold only letters, digits, and underscores. Change it.` | Error | Press **Fix the ID**. |
| `The level has no name. Set the name the Hub's panel shows.` | Error | Press **Use the scene's name**, or type a **Display Name**. |
| `The content ID ... must be a full content ID that starts with extref://. Leave it empty for the default.` | Error | Empty **Content ID**. It is only for keeping the ID of an earlier release. |
| `The scene ID ... must be 32 hex digits. Leave it empty for one made from the content ID.` | Error | Empty **Scene ID**. |
| `The scene ID is the Indoor Range's own. Leave it empty, or give the level its own.` | Error | Empty **Scene ID**. |
| `The level has no picture, so the Hub's panel shows it without one. Frame the level in the Scene view and take one.` | Warning | Frame the level in the Scene view and press **Take Picture**. |
| `The picture ... must be a PNG or JPG file.` | Error | Choose a `.png` or `.jpg` picture for **Picture**, or press **Take Picture**. |
| `The levels ... and ... both use the ID .... Give each its own ID.` | Error | Change the **ID** of one level. |
| `The mod has levels, which need TubeKit 1.0.0 or newer. Set TubeKit Version to 1.0.0, or an older TubeKit leaves them out.` | Warning | In the TubeKit window's **Mod**, set **TubeKit Version** to `1.0.0`. |

## The start and the VendO

| You see | Kind | Do this |
| --- | --- | --- |
| `The level has no TubeKit Player Start. Add one where the player stands when the level loads.` | Error | Press **Add a player start**, then move it. |
| `The level has ... TubeKit Player Starts. Keep one.` | Error | Delete the others. |
| `Nothing below the TubeKit Player Start holds the player: ...` | Error | Move it over a floor with a collider, or press **Add a floor under the start**. |
| `The TubeKit Player Start is ... m above the floor. ...` | Warning | Move it down onto the floor. |
| `The level has no TubeKit VendO Place, so the VendO stands where the Indoor Range has it, ...` | Warning | Press **Add a VendO place**, then move it. |
| `The level has ... TubeKit VendO Places. The level has one VendO. Keep one.` | Error | Delete the others. |
| `The TubeKit VendO Place is tilted. ...` | Warning | Set its **Rotation** X and Z to `0`. |

See [Where the player starts and the VendO stands](level-start-and-vendo.md).

## Parts, materials, and colliders

| You see | Kind | Do this |
| --- | --- | --- |
| `The level has nothing to draw or stand on. ...` | Error | Add a floor with a collider. |
| `... has a scale of 0 on an axis. ...` | Error | Give it a **Scale** other than 0 on every axis. |
| `The material ... uses the shader ..., which TubeKit cannot export. ...` | Error | Change the material's **Shader** to **Universal Render Pipeline > Lit**. |
| `... has ... materials for ... submeshes. ...` | Error | Give its Mesh Renderer one material per submesh. |
| `... has an empty material slot (Element ...). ...` | Error | Set a material in the slot. |
| `... has a Mesh Renderer but no mesh. ...` | Error | Set the mesh on its Mesh Filter, or remove the Mesh Renderer. |
| `... has a Skinned Mesh Renderer, which a level cannot have. ...` | Error | Use a Mesh Filter and a Mesh Renderer. |
| `... is a Terrain, which a level cannot have. ...` | Error | Make the ground a mesh with a Mesh Collider. |
| `... has a Terrain Collider, which a level cannot have. ...` | Error | Use box, sphere, capsule, or mesh colliders. |
| `... has a ... marked Is Trigger, so it is left out. ...` | Warning | Turn off **Is Trigger**, or remove the collider. |
| `... has a Box Collider with a size of 0 on an axis. ...` | Error | Give it a size above 0 on every axis. |
| `... has a Mesh Collider with no mesh. ...` | Error | Set its mesh, or remove it. |
| `... collider objects have no surface, such as .... ...` | Warning | Press **Use Concrete_Solid as the default**, or add a TubeKit Surface. |
| `... has a TubeKit Surface with no surface ID, so the level's default surface is used. ...` | Warning | Pick a surface with its search button. |
| `... reaches more than 5 km from the scene's middle. ...` | Warning | Keep the level within 5 km of the scene's middle. |
| `The level has ... triangles. ...` | Warning | Use simpler meshes. Above 3,000,000 a level loads slowly and may not hold the frame rate in a headset. |
| `The package's meshes take ... MB, so the level loads slowly. ...` | Warning | Use simpler meshes. Above 256 MB a level loads slowly. |
| `Left out, as the game's levels do not take them from a mod: ....` | Note | Rigidbodies, cameras, audio sources, animators, particle systems, and scripts are left out. Nothing to fix. |

See [Floors, walls, and what bullets hit](level-floors-colliders.md).

## Lights

| You see | Kind | Do this |
| --- | --- | --- |
| `The level has ... directional lights. It has one sun. ...` | Error | Keep one Directional Light. |
| `The light on ... is an area light, ...` | Error | Use a Point, Spot, or Directional light. |
| `The light on ... is Baked, which the game does not load. Set its Mode to Realtime.` | Error | Press **Set to Realtime**. |
| `The light on ... is Mixed. ...` | Warning | Press **Set to Realtime**. |
| `The light on ... casts shadows. ...` | Note | The game draws no shadows of a level's lights. Nothing to fix. |
| `The level has ... point and spot lights. The game draws at most 32 at once, ...` | Warning | Keep to 24 point and spot lights or fewer. |
| `The level has no directional light and little ambient light, so it is dark in the game. ...` | Warning | Add a Directional Light, or raise the ambient light. |
| `... objects use baked lightmaps, such as .... ...` | Warning | Clear the baked data in **Window > Rendering > Lighting**. |
| `Light probe groups and reflection probes are left out: ...` | Note | Nothing to fix. |
| `The ambient intensity must be from 0 to 8.` | Error | Set **Intensity** from 0 to 8. |
| `The fog's density must be above 0 and at most 1. Set Fog to None for no fog.` | Error | Set **Density** above 0, or **Fog** to **None**. |

See [Light, sky, and fog](level-light-sky-fog.md).

## The scene and the list

| You see | Kind | Do this |
| --- | --- | --- |
| `The scene ... has changes that are not saved. The export takes them as they are. Save the scene to keep them.` | Warning | Press **Save the scene**. |
| `Line ... of the levels list is empty. Choose a scene or remove the line.` | Error | Choose a scene in the line, or press **-** beside it. |
| `... is not a scene. The levels list takes scenes.` | Error | Choose a scene. |
| `... is listed twice. Remove one line.` | Error | Press **-** on one of the lines. |
| `Own Source adds no levels by itself. ...` | Warning | With **Code** on Own Source, call `mod.Levels.AddPackage` in your code. See [Code with a Unity mod](code-with-unity.md). |

## The game's own reader

**Check** in the TubeKit window, and every build, also write the level file and read it back with TubeKit's own
reader, the one the game uses. Its messages start with one of these:

- `The game cannot read the levels.` No level of the mod would load.
- `The game leaves this level out.` The game would leave this one level out, with the reason after it.
- `The game's check:` A warning the game would write in its log.

A level the editor accepts is a level the game reads, with the same messages.

## Next

- [What a level cannot have yet](level-cannot-have.md): what no check can fix.
- [Unity says something is wrong](fix-unity-messages.md): every other message in Unity.
- [The level's checks](../UNITY.md#the-levels-checks) in TubeKit for Unity's manual.
