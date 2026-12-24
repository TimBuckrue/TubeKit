# The level's checks and their fixes

Every message TubeKit gives about a level made in Unity, word for word, what it means, and the button that fixes it.

![The TubeKit Level inspector of a level with problems: the error about the missing Player Start with its button Add a player start marked 1, and the warning about the missing picture with its button Take Picture marked 2](img/level-checks-problems.png)

## Where the checks run

- **In the TubeKit Level's inspector**, at its bottom, while the level's scene is open. They run again a moment after
  you stop changing the scene, so the list follows a change about half a second later. **Check** on the TubeKit Level
  runs them again.
- **In the TubeKit window**, with every **Check**, **Build**, **Build and Install**, **Make Zip**, and **Test in
  Game**, for each scene of the profile's **Levels** list. A scene that is not open is opened beside the others for
  the check and closed again. The **Problems** list names the level by its ID.

Errors, with a red sign, stop a build. Warnings, with a yellow sign, ask once before a build. Notes are for your
information. A button on a line fixes it for you (1 and 2 in the picture). Where a message below shows `...`, it holds
your own names or numbers, or the words that fit the case.

Find a message with your browser's search: search for its words without the names and numbers.


## The level itself

| You see | Kind | Do this |
| --- | --- | --- |
| `The level feature ... stopped on an unexpected problem ...: .... See the Console for details.` | Error | Read the Console's error, and [report a bug](fix-report-a-bug.md) with it. |
| `The level's scene is not loaded, so it cannot be checked.` | Error | Open the scene, or press **Check** in the TubeKit window, which opens it. |
| `The TubeKit Level is on an inactive GameObject or one tagged EditorOnly. It still names the level, and nothing under it is exported.` | Warning | Turn the GameObject on and set its tag to Untagged. |
| `The draw distance must be 0 or more. 0 keeps the game's.` | Error | Set **Draw Distance** to 0 or more. |
| `The picture ... could not be read: ...` | Error | Press **Take Picture** again, or choose another picture. |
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

## The start and the VendO

| You see | Kind | Do this |
| --- | --- | --- |
| `The level has no TubeKit Player Start. Add one where the player stands when the level loads.` | Error | Press **Add a player start**, then move it. |
| `The level has ... TubeKit Player Starts. Keep one.` | Error | Delete the others. |
| `The level has no TubeKit VendO Place, so the VendO stands where the game puts it, which may be outside the level. Add one.` | Warning | Press **Add a VendO place**, then move it. |
| `The level has ... TubeKit VendO Places. The level has one VendO. Keep one.` | Error | Delete the others. |
| `The TubeKit VendO Place is tilted. The VendO stands upright, so it is tilted too. Turn it about the vertical only.` | Warning | Set its **Rotation** X and Z to `0`. |
| `Nothing below the TubeKit Player Start holds the player: no collider of the level is under it, from 3 m above it to 20 m below. Put a floor with a collider under it.` | Error | Move it over a floor with a collider, or press **Add a floor under the start**. |
| `The TubeKit Player Start is ... m above the floor. The player is put on the floor below it. Move it down to the floor.` | Warning | Move it down onto the floor. |

See [Where the player starts and the VendO stands](level-start-and-vendo.md).

## Parts, materials, and colliders

| You see | Kind | Do this |
| --- | --- | --- |
| `... has a disabled Mesh Renderer, so its mesh is left out.` | Note | Enable the Mesh Renderer to export it. |
| `... has ... for .... Give its Mesh Renderer exactly ....` | Error | Give its Mesh Renderer one material for each submesh. |
| `... has no vertex colors, so Vertex Colors on the material ... has nothing to tint with. Use a mesh with vertex colors, or set Vertex Colors to 0.` | Warning | Use a mesh with vertex colors, or set **Vertex Colors** to 0 on the material. |
| `... has a ..., which a level cannot have. Use box, sphere, capsule, or mesh colliders.` | Error | Use a Box, Sphere, Capsule, or Mesh Collider. |
| `... has a disabled ..., so it is left out.` | Note | Enable the collider to export it. |
| `... has a Sphere Collider with a radius of 0. Set its radius above 0.` | Error | Set its **Radius** above 0. |
| `... has a Capsule Collider with a radius of 0. Set its radius above 0.` | Error | Set its **Radius** above 0. |
| `... no surface, such as .... Bullets hit them as the game's default. Set the level's Default Surface, or add a TubeKit Surface.` | Warning | Press **Use Concrete_Solid as the default**, or add a TubeKit Surface. |
| `The package's meshes take ... MB, and an item package holds at most 2 GB of them. Use simpler meshes.` | Error | Use simpler meshes. |
| `... The level may load slowly or not hold the frame rate in a headset.` | Warning | The start of the line names what costs the most. Use less of it. |
| `Left out, as the game's levels do not take them from a mod: ....` | Note | Rigidbodies, cameras, audio listeners, other renderers such as a Line Renderer, and scripts are left out. Nothing to fix. |
| `The level has nothing to draw or stand on. Add a floor with a collider, such as with TubeKit > Create > Level.` | Error | Add a floor with a collider. |
| `... has a scale of 0 on an axis. Give every axis a scale other than 0.` | Error | Give it a **Scale** other than 0 on every axis. |
| `... has a Mesh Renderer but no mesh. Set the mesh on its Mesh Filter, or remove the Mesh Renderer.` | Error | Set the mesh on its Mesh Filter, or remove the Mesh Renderer. |
| `... has an empty material slot (Element ...). Set a material in it.` | Error | Set a material in the slot. |
| `The material ... uses the shader ..., which TubeKit cannot export. Change it to URP Lit, Simple Lit, or Unlit, or to ....` | Error | Change the material's **Shader** to **Universal Render Pipeline > Lit**. |
| `The material ... uses the shader (none), which TubeKit cannot export. Change it to URP Lit, Simple Lit, or Unlit, or to ....` | Error | Change the material's **Shader** to **Universal Render Pipeline > Lit**. |
| `... has a ... marked Is Trigger, so it is left out. A level's colliders are solid. Turn off Is Trigger, or remove it.` | Warning | Turn off **Is Trigger**, or remove the collider. |
| `... has a Box Collider with a size of 0 on an axis. Give it a size above 0 on every axis.` | Error | Give it a size above 0 on every axis. |
| `... has a Mesh Collider with no mesh. Set its mesh, or remove it.` | Error | Set its mesh, or remove it. |
| `...'s Mesh Collider has faces both ways at the same place (... pairs). The game's bullets go through such faces now and then. Give the wall a thickness: a Box Collider, or a mesh closed all round.` | Warning | Give the wall a thickness: a Box Collider, or a mesh closed all round. For a flat rectangle, press **Use a Box Collider**. See [Floors, walls, and what bullets hit](level-floors-colliders.md#steps). |
| `...'s Mesh Collider is a flat wall of one face. It stops shots on its face only. If the player can get behind it, give it a thickness: a Box Collider, or a mesh closed all round.` | Note | If the player can get behind it, give it a thickness. For a flat rectangle, press **Use a Box Collider**. |
| `... has a TubeKit Surface with no surface ID, so the level's default surface is used. Set one, such as MildSteel_10mm.` | Warning | Pick a surface with its search button. |
| `The level has ... triangles. Above ... it loads slowly and may not hold the frame rate in a headset. Use simpler meshes.` | Warning | Use simpler meshes. Above 3,000,000 a level loads slowly and may not hold the frame rate in a headset. |
| `The package's meshes take ... MB, so the level loads slowly. Use simpler meshes.` | Warning | Use simpler meshes. Above 256 MB a level loads slowly. |
| `... reaches more than 5 km from the scene's middle. There, positions lose precision and held items shake. Keep the level within 5 km.` | Warning | Keep the level within 5 km of the scene's middle. |
| `... has a disabled Skinned Mesh Renderer, so its mesh is left out.` | Note | Enable the Skinned Mesh Renderer to export it. |
| `... has a Skinned Mesh Renderer but no mesh. Set its mesh, or remove the Skinned Mesh Renderer.` | Error | Set its mesh, or remove the Skinned Mesh Renderer. |
| `...'s Skinned Mesh Renderer is missing ..., so its pose cannot be baked. Assign its bones again, or put its model back in the scene.` | Error | Assign its bones again, or put its model back in the scene. |
| `... is a skinned mesh. It is drawn in the pose it has in the scene, with its blend shapes as they are set. It does not move.` | Note | Pose it in the scene as it should stand. Nothing to fix. |
| `... is a skinned mesh. It is drawn in the pose it has in the scene. It does not move.` | Note | Pose it in the scene as it should stand. Nothing to fix. |
| `...'s skinned mesh could not be baked in its pose. See the Console for details.` | Error | Read the Console's error. Import the model again. |
| `... has ... for .... Give its ... exactly ....` | Error | Give its Skinned Mesh Renderer one material for each submesh. |

See [Floors, walls, and what bullets hit](level-floors-colliders.md).

## Terrain

| You see | Kind | Do this |
| --- | --- | --- |
| `The level has ... terrains. A level has at most .... Join some into one, or make the rest meshes.` | Error | Join some into one, or make the rest meshes. |
| `... and ... meet, but their height samples do not line up along the edge, so a gap can show between them. Give both the same size, Heightmap Resolution, and Mesh Detail.` | Warning | Give both the same size, **Heightmap Resolution**, and **Mesh Detail**. |
| `... and ... do not meet along their shared edge: their heights there are up to ... m apart. The game joins them halfway, so the edge looks different from Unity. Smooth the edge with the terrain tools.` | Warning | Smooth the edge with the terrain tools. The game joins them halfway. |
| `... has ... triangles at Mesh Detail .... A level's terrains have at most .... Set Mesh Detail to Half or Quarter, or make the terrain smaller.` | Error | Press **Set Mesh Detail to Half** (or **Quarter**), or make the terrain smaller. |
| `... has a disabled Terrain, so it is left out.` | Note | Enable the Terrain to export it. |
| `... has a Terrain with no Terrain Data. Set its Terrain Data, or remove the Terrain.` | Error | Set its **Terrain Data**, or remove the Terrain. |
| `...: only the ground material is drawn. Painted layers set the surfaces, and with Tint From Layers their colors.` | Note | Press **Turn on Tint From Layers** to tint the ground with the layers' colors, or leave it. See [Terrain in a level](level-terrain.md). |
| `... has Tint From Layers on, but no layer but the first is painted, so the ground is not tinted.` | Note | Paint a second layer, or turn off **Tint From Layers**. |
| `The terrain layer ... of ... is lighter than the first layer, ..., in .... Tint From Layers can only darken the ground, so ... adds nothing in that color. Make the lightest layer the first, or give ... a darker color.` | Warning | Press **Make ... the first layer**: it moves to the first place with its paint and surface. Or give the layer a darker color. |
| `...: grass and details are left out. The game has no grass shader.` | Note | Nothing to fix. |
| `... has no Terrain Collider, so the player and bullets pass through it. Add a Terrain Collider to make it solid.` | Note | Press **Add a Terrain Collider**. |
| `... is under parents that turn and scale it unevenly at once, and a terrain is always drawn unturned and unscaled. Reset the rotation or the scale of its parents.` | Error | Reset the rotation or the scale of its parents. |
| `The color of the terrain layer ... of ... could not be read for Tint From Layers (...), so it tints nothing.` | Warning | Give the layer a color texture Unity can read. |
| `... has no terrain layer and no Ground Material, so the game draws it plain gray. Paint a terrain layer, or set a Ground Material on its TubeKit Terrain.` | Warning | Paint a terrain layer, or set a **Ground Material** on its TubeKit Terrain. |
| `The level has ... trees. A level has at most .... Remove some, or turn off Trees on a terrain's TubeKit Terrain.` | Error | Press **Turn off Trees on ...**, or remove trees. |
| `The level has ... trees. Above ... it loads more slowly and may not hold the frame rate in a headset. Use fewer trees.` | Warning | Use fewer trees. |
| `The level's trees have ... triangles. A level's trees have at most .... Use simpler tree models, or fewer trees.` | Error | Use simpler tree models, or fewer trees. |
| `Tree ... of ... has no prefab, so its trees are left out. Set its prefab in the terrain's tree list.` | Warning | Set its prefab in the terrain's tree list. |
| `The tree ... is drawn at its first level of detail at every distance. Its other levels and billboards are left out.` | Note | Nothing to fix. |
| `The tree ... has no Mesh Renderer on its root and no LOD Group, so its trees are left out. Unity's terrain draws only those.` | Warning | Give the prefab a Mesh Renderer on its root, or a LOD Group. |
| `The tree ... has ... under parents that turn and scale it unevenly at once, which a level cannot place. Reset the rotation or the scale of its parents.` | Error | Reset the rotation or the scale of the prefab's parts. |
| `The tree ... has a Mesh Renderer with no mesh on .... Set its mesh.` | Error | Set the mesh in the tree's prefab. |
| `The material ... of the tree ... uses the shader ..., which the game does not have. Change it to URP Lit with Alpha Clipping.` | Error | Change the material to **Universal Render Pipeline > Lit** with **Alpha Clipping**. |
| `...: its ... left out, as Trees is off on its TubeKit Terrain.` | Note | Turn on **Trees** on its TubeKit Terrain and **Draw Trees** on its Terrain, or leave them out. |
| `...: its ... left out, as Draw Trees is off on its Terrain.` | Note | Turn on **Trees** on its TubeKit Terrain and **Draw Trees** on its Terrain, or leave them out. |

See [Terrain in a level](level-terrain.md).

## Lights

| You see | Kind | Do this |
| --- | --- | --- |
| `The light on ... is off, so it is left out.` | Note | Turn the light on to export it. |
| `The light on ... is Baked, which the game does not load. Set its Mode to Realtime.` | Error | Press **Set to Realtime**, or bake: see [Bake the lighting](level-light-sky-fog.md#bake-the-lighting). |
| `The light on ... needs a spot angle above 0 and at most 179.` | Error | Set its **Spot Angle** from above 0 to 179. |
| `The light on ... has a range of 0. Set its range above 0.` | Error | Set its **Range** above 0. |
| `The level has ... point and spot lights. The game draws at most ... at once, and its own lights need room among them: muzzle flashes, lights on carried items, and the VendO. Above ..., those may go dark. Use fewer lights.` | Warning | Keep to 24 point and spot lights or fewer. Bake the rest. |
| `The ambient intensity must be from 0 to 8.` | Error | Set **Intensity** from 0 to 8. |
| `The fog's density must be above 0 and at most 1. Set Fog to None for no fog.` | Error | Set **Density** above 0, or **Fog** to **None**. |
| `The light on ... is an area light, which only baked lighting has, and the game has none. Use a Point, Spot, or Directional light.` | Error | Use a Point, Spot, or Directional light. |
| `The light on ... is Mixed. The game uses only its real-time part. Set its Mode to Realtime to see in Unity what the game shows.` | Warning | Before a bake only: press **Set to Realtime**, or bake. After a bake, a Mixed light is real time with its bounced light baked. |
| `The light on ... casts shadows. The game's shaders draw no shadows of a level's lights, so it shines without them.` | Note | The game draws no shadows of lights in real time. For shadows, set the light to Baked and bake. |
| `The level has ... directional lights. It has one sun. Keep one, and use point or spot lights for the rest.` | Error | Keep one Directional Light. |
| `The level has no directional light and little ambient light, so it is dark in the game. Add a Directional Light, or raise the ambient light.` | Warning | Add a Directional Light, or raise the ambient light. |

See [Light, sky, and fog](level-light-sky-fog.md).

## Baked lighting and the sky

| You see | Kind | Do this |
| --- | --- | --- |
| `... baked lightmaps, such as .... The game does not load them: it lights the level in real time with its lights and its ambient light. Turn off Baked Global Illumination to see in Unity what the game shows.` | Warning | Bake again, so the level's bake carries them, or turn off **Baked Global Illumination**. |
| `Light probe groups and reflection probes are left out: the game lights the level with its ambient light and reflects nothing of it.` | Note | Nothing to fix. |
| `... is lightmapped in a lightmap the scene no longer has: the bake is out of date. Bake the lighting again.` | Error | Press **Bake again**. |
| `... moves in the game (it has ... on ...), and its lightmap would stay where it was baked. Clear Contribute GI on it, so light probes light it, and bake again.` | Error | Press **Clear Contribute GI**, and bake again. Light probes light it. |
| `The mesh ... of ... has no second UVs, which its lightmap needs. Turn on Generate Lightmap UVs in its model's import settings, and bake again.` | Error | Press **Generate Lightmap UVs**. It turns the option on in the model's import settings and bakes again. |
| `The terrain ... is lightmapped in a lightmap the scene no longer has: the bake is out of date. Bake the lighting again.` | Error | Press **Bake again**. |
| `The terrain ... moves in the game (it has ... on ...), and its lightmap would stay where it was baked. Clear Contribute GI on it, so light probes light it, and bake again.` | Error | Press **Clear Contribute GI**, and bake again. Light probes light it. |
| `A shooting course is built beside the Dynamic Shooting scene's own lightmap, which has no direction map, so its lightmaps must be Non-Directional. Set Directional Mode to Non-Directional in the Lighting window, and bake again.` | Error | Press **Use Non-Directional and bake**. |
| `The level uses ... lightmaps, and a level has at most .... Raise Max Lightmap Size, or lower Lightmap Resolution, in the Lighting window, and bake again.` | Error | Raise **Max Lightmap Size**, or lower **Lightmap Resolution**, and bake again. |
| `Lightmap ... of the bake has no color map. Bake the lighting again.` | Error | Press **Generate Lighting** again. |
| `Lightmap ... is ... x .... The game takes lightmaps up to ... on a side. Set Max Lightmap Size to ... or less in the Lighting window, and bake again.` | Error | Set **Max Lightmap Size** to 4096 or less, and bake again. |
| `The lightmaps are not full HDR (...), and the game reads them so. Set Lightmap Encoding to High Quality in Project Settings, Player, for Windows, and bake again.` | Error | Press **Use High Quality and bake**. It sets Lightmap Encoding to High Quality for Windows. |
| `The bake has shadowmask textures, which the game's shaders do not draw. Set Lighting Mode to Baked Indirect in the Lighting window, and bake again.` | Error | Set **Lighting Mode** to Baked Indirect, and bake again. |
| `The lightmaps take ... in the game, above .... Lower Lightmap Resolution in the Lighting window, and bake again.` | Error | Lower **Lightmap Resolution**, and bake again. |
| `The lightmaps take ... in the game, and the level loads slowly. Lower Lightmap Resolution in the Lighting window, and bake again, unless the level needs them so sharp.` | Warning | Lower **Lightmap Resolution**, unless the level needs them so sharp. |
| `Lightmap ... could not be written: ....` | Error | Read the rest of the line. Bake again. |
| `Lightmap ... has no direction map, and the bake is Directional. Bake the lighting again.` | Error | Press **Generate Lighting** again. |
| `The direction map of lightmap ... could not be written: ....` | Error | Read the rest of the line. Bake again. |
| `The light on ... is Baked, and the scene has no bake yet, so the game shows nothing of it. Bake the lighting in the Lighting window (Generate Lighting), or set the light to Realtime.` | Warning | Press **Generate Lighting** in **Window > Rendering > Lighting**, or press **Set to Realtime**. |
| `The lighting is still baking. Wait until the bake is done, then build again.` | Error | Wait until the bake is done, then build again. |
| `The project's Color Space is Gamma, and the game draws in Linear, so the bake would look wrong. Set Color Space to Linear in Project Settings, Player, and bake again.` | Error | Press **Use Linear and bake**. |
| `Lighting Mode is ..., and the game's shaders draw only Baked Indirect. Set Lighting Mode to Baked Indirect in the Lighting window, and bake again.` | Error | Press **Use Baked Indirect and bake**. |
| `Realtime Global Illumination is on, and the game has no realtime GI. Turn it off in the Lighting window, and bake again.` | Error | Press **Turn it off and bake**. |
| `The project's URP asset uses Adaptive Probe Volumes, and the game uses Light Probe Groups. Set Light Probe System to Light Probe Groups in the URP asset, and bake again.` | Error | Press **Use Light Probe Groups**. |
| `The Light Probe Group on ... has no bake yet, so moving things in the game take the ambient light. Bake the lighting in the Lighting window (Generate Lighting).` | Warning | Press **Bake**. |
| `The bake's light probes do not match the level's Light Probe Groups: ... placed probe(s) are not in the bake, such as the one at ..., ... from the nearest baked probe. The bake is out of date. Bake the lighting again.` | Error | Press **Bake again**. |
| `The level has ... light probes, and a course has at most .... Place them farther apart, where the light changes.` | Error | Place them farther apart, where the light changes. |
| `The level has ... light probes, and a level has at most .... Place them farther apart, where the light changes.` | Error | Place them farther apart, where the light changes. |
| `The level has ... light probes (... of them Unity baked beside the Light Probe Groups, such as one for each tree of a terrain), and a level has at most .... Place them farther apart, where the light changes, or turn off Bake Light Probes For Trees on the terrain.` | Error | Place the probes farther apart, or turn off **Bake Light Probes For Trees** in the terrain's settings. Each tree's probe counts. |
| `Sky is Skybox, but the Lighting window's Environment has no Skybox Material. Set one there, or set Sky to Color.` | Error | Set a **Skybox Material**, or press **Use Color**. |
| `The skybox ... could not be drawn into the sky's cubemap: .... Set another Skybox Material, or set Sky to Color.` | Error | Set another **Skybox Material**, or set **Sky** to **Color**. |
| `The fog's color is far from the sky's at the horizon. The game never draws fog over the sky, so far things fade into a color the sky does not have. Use a fog color near the horizon's.` | Warning | Press **Use the horizon's color**. |
| `The sky's cubemap could not be written: ....` | Error | Read the rest of the line. Set another **Skybox Material**, or set **Sky** to **Color**. |
| `Ambient is Environment, and the Lighting window's Environment Lighting is black, so the level has no ambient light. Set its Source and Intensity Multiplier, or set Ambient to Color.` | Warning | Set its **Source** and **Intensity Multiplier**, or press **Use Color**. |
| `The Reflection Probe on ... is off, so it is left out.` | Note | Nothing to fix. |
| `The level has ... Reflection Probes, and a level has at most .... Remove ....` | Error | Remove the extra probes. |
| `The level has ... Reflection Probes. The game blends at most ... in view, and the level's environment probe is one of them. Where more are in view, some reflect nothing. Use fewer, larger probes.` | Warning | Use fewer, larger probes. |
| `The Reflection Probe on ... is Custom. Its own cubemap is not used: the game renders the probe from its place when the level loads.` | Note | Nothing to fix: the game renders the probe from its place. |
| `The Reflection Probe on ... refreshes every frame in Unity. The game renders it once, when the level loads, so moving things do not show in it.` | Note | Nothing to fix: the game renders it once, when the level loads. |
| `The Reflection Probe on ... has a size of 0 on an axis, so it covers nothing. Give its Box Size a size above 0 on every axis.` | Error | Press **Set Box Size to 10 m**, then size it to its part of the level. |
| `The Reflection Probe on ... has a resolution of ..., which takes ... in the game. Use 512 or less.` | Error | Press **Set Resolution to 512**. |
| `The Reflection Probe on ... has a resolution of ..., which takes ... in the game and slows the level's loading. 256 or 512 is sharp enough for most surfaces.` | Warning | Press **Set Resolution to 512**. |
| `The Reflection Probe on ... has an importance of .... Use 0 to ....` | Error | Press **Set Importance to 1**. |
| `The Reflection Probe on ... needs a Near Clip above 0 and a Far Clip above it.` | Error | Press **Use 0.3 and 1000**. |

See [Light, sky, and fog](level-light-sky-fog.md#bake-the-lighting).

## Decals

| You see | Kind | Do this |
| --- | --- | --- |
| `The level has more than ... Decal Projectors. Remove some, or make them into one larger decal.` | Error | Remove some, or make several into one larger decal. |
| `The Decal Projector ... has an Angle Fade, which is left out. The decal covers the surfaces that face it within 80 degrees.` | Note | The decal covers the surfaces that face it within 80 degrees. |
| `The Decal Projector ... has Rendering Layers, which are left out. The decal lies on every mesh in its box.` | Note | The decal lies on every mesh in its box. |
| `The Decal Projector ... moves with ..., and a decal does not move. It is left out. Put it outside the moving part.` | Warning | Put it outside the moving part. |
| `The Decal Projector ... reaches ..., which moves, and a decal does not move with it. The decal is left off ....` | Warning | Move the box off the moving part. |
| `The Decal Projector ... touches no surface of the level that faces it, so it is left out. Move it onto a surface, or make its box deeper.` | Warning | Move it onto a surface, or make its box deeper. |
| `The Decal Projector ... makes a decal of more than ... triangles. Make its box smaller, or put it on a simpler mesh.` | Error | Make its box smaller, or put it on a simpler mesh. |
| `The Decal Projector ... is disabled, so it is left out.` | Note | Enable it to export it. |
| `Unity draws Decal Projectors only with the Decal renderer feature, which the URP Renderer ... does not have. The game draws the decals either way. Select the renderer, then press Add Renderer Feature and Decal.` | Note | Press **Select the URP Renderer**, then **Add Renderer Feature** and **Decal**. The game draws decals either way. |
| `... is drawn as a decal, but no surface of the level lies within 5 cm of it. Move it onto a surface.` | Warning | Move the mesh onto a surface. |
| `The decal material ... has the Priority ..., drawn as .... A decal's draw order goes from 0 to ....` | Note | A decal's draw order goes from 0 to 30. Nothing to fix. |
| `The decal material ... affects only normals, which the game cannot draw. The decal is drawn with its color too.` | Note | Nothing to fix: the decal is drawn with its color too. |
| `The decal material ... has a Normal Map, which is left out. The game draws a decal with its picture and color only.` | Note | Nothing to fix. Take the bumps out of the picture, or leave the Normal Map empty. |

See [Decals](level-decals.md).

## Particle systems

| You see | Kind | Do this |
| --- | --- | --- |
| `The material ... uses the blending mode ..., which the game's particle shader draws wrongly. Use Alpha or Additive.` | Error | Set **Blending Mode** to **Alpha** or **Additive**. |
| `The material ... has a Color Mode other than Multiply. The game draws particle colors with Multiply.` | Warning | Set **Color Mode** to **Multiply**. |
| `The material ... has Distortion on, which is left out.` | Warning | Turn off **Distortion**. |
| `The material ... has Camera Fading with its far distance not beyond its near one, so Camera Fading is left out.` | Warning | Set **Far** beyond **Near** under **Camera Fading**, or turn it off. |
| `The game's gravity is 5 m/s2, about half of Unity's 9.81, so particles with gravity, such as those of ..., rise twice as high and fall half as fast in the game as Unity shows them. For the look of Unity's preview, set Gravity Modifier to about 2. To preview them as the game plays them, set the project's Gravity to -5 in Project Settings > Physics.` | Note | Set **Gravity Modifier** to about 2 for the look of Unity's preview, or set the project's **Gravity** Y to -5 to preview as the game plays. |
| `The level has more than ... Particle Systems. Remove some.` | Error | Remove some. |
| `The level's Particle Systems have more than ... particles in all (their Max Particles added up). Lower Max Particles.` | Error | Lower **Max Particles**. |
| `More than ... Particle Systems of the level have Trails. Turn some off.` | Error | Turn off **Trails** on some. |
| `More than ... Particle Systems of the level have Collision. Turn some off.` | Error | Turn off **Collision** on some. |
| `The level has more than ... sub emitters. Remove some.` | Error | Remove some. |
| `... has no Particle System Renderer. Add one.` | Error | Add a Particle System Renderer. |
| `... has the Lights module on. The game does not draw particle lights: each would be a real light. The module is left out.` | Warning | Press **Turn off the Lights module**. |
| `... has the Triggers module on. A level runs no scripts. The module is left out.` | Warning | Press **Turn off the Triggers module**. |
| `... has the External Forces module on. Force fields are not part of a level. The module is left out.` | Warning | Press **Turn off the External Forces module**. |
| `... has the Custom Data module on. The game's particle shader does not read custom data. The module is left out.` | Warning | Press **Turn off the Custom Data module**. |
| `... animates its texture sheet with Sprites. Use the mode Grid with one texture. The module is left out.` | Warning | Set the module's **Mode** to **Grid** with one texture. |
| `... collides with Planes. Use the type World: its particles then collide with the level. The module is left out.` | Warning | Set Collision's **Type** to **World**. |
| `... collides in 2D. Use 3D. The module is left out.` | Warning | Set Collision's **Mode** to **3D**. |
| `... has a Texture on its Shape, which is left out.` | Note | Nothing to fix. |
| `... uses Unscaled delta time. It is exported with Scaled, as the game's own particles.` | Warning | Press **Set Delta Time to Scaled**. |
| `... simulates in a Custom space. It is exported with Local.` | Warning | Set **Simulation Space** to Local or World. |
| `... has Max Particles ..., above the ... a level's Particle System may have.` | Error | Press **Set Max Particles to 1,000**. |
| `... has the Render Mode None, so it draws nothing. Set a Render Mode.` | Error | Set a **Render Mode**. |
| `... has no material. Give its Renderer a material on ....` | Error | Give its Renderer a material on **Universal Render Pipeline > Particles > Unlit**. |
| `... has Trails but no Trail Material. Give its Renderer a Trail Material on ....` | Error | Give its Renderer a **Trail Material**. |
| `... has the Shape Mesh but no mesh. Set its mesh.` | Error | Set the shape's mesh. |
| `... draws Meshes but has no mesh. Set the mesh on its Renderer.` | Error | Set the mesh on its Renderer. |
| `... may cover ... square meters with particles at once (Max Particles times Start Size squared), above .... Drawing them all costs much in VR. Lower Max Particles or Start Size.` | Warning | Lower **Max Particles** or **Start Size**. |
| `... uses the material ... on ..., which the game draws black. Use ....` | Error | Change the material's shader to **Universal Render Pipeline > Particles > Unlit**. |
| `... uses the material ... on the shader .... Use ....` | Error | Change the material's shader to **Universal Render Pipeline > Particles > Unlit**. |
| `... uses Flip-Book Blending, which needs the vertex streams UV2 and AnimBlend. Add them under Custom Vertex Streams on its Renderer.` | Warning | Press **Add UV2 and AnimBlend**. |
| `... has ... that is not a number. It is exported as 0.` | Warning | Set a number in the field the line names. |
| `... has ..., outside what the game takes. It is exported as ....` | Warning | Set a value the game takes, or leave it. |
| `... has ..., which the game cannot do. It is exported as ....` | Warning | Pick a value the game takes, such as Medium for Noise's and Collision's **Quality**. |
| `... has ... outside ... to ..., which the game cannot take. Those values are exported at the nearest it takes.` | Warning | Keep the curve's values within the range the line names. |
| `... has ... outside ... or more, which the game cannot take. Those values are exported at the nearest it takes.` | Warning | Keep the curve's values within the range the line names. |
| `... has a sub emitter of the type ..., which a level cannot start. It is left out.` | Warning | Use Birth, Collision, or Death. |
| `... has the sub emitter ..., which is not a part of the level. It is left out.` | Warning | Use a Particle System of the level as the sub emitter. |
| `The material ... has Soft Particles on. The game has no depth texture, so Soft Particles are left out.` | Warning | Turn off **Soft Particles**. |

See [Particle systems](level-particles.md).

## Spawns

| You see | Kind | Do this |
| --- | --- | --- |
| `... names no enemy. Choose one with the search button.` | Error | Press **Choose an enemy**: the spawn is selected and its search list opens. |
| `... names ..., which is not a full content ID of an enemy. The game has an enemy of that name.` | Error | Press **Use ...**. |
| `... names ..., which is not a full content ID of an enemy. Choose one with the search button.` | Error | Choose an enemy in the search list. |
| `... names ..., which is an item, not an enemy. Make it an Item Spawn.` | Error | Press **Make it an Item Spawn**. |
| `... names ..., which the game content list does not have. The game's enemy of that name is ....` | Warning | Press **Use ...**: the game's enemy has another path. |
| `... names ..., which the game content list does not have, so the game may not place it. Choose another, or refresh the list in the TubeKit window.` | Warning | Choose another, or press **Refresh** beside **Game content list** in the TubeKit window. |
| `... places enemies, but the level's Enemy Navigation is off, so they cannot walk. Turn it on.` | Error | Press **Turn on Enemy Navigation**. |
| `... respawns after ... s. Respawn is 0 for never, or from 5 to 3600 s.` | Error | Press **Set it to 5 s** or **Set it to 3600 s**, or set **Respawn** to 0. |
| `... patrols, but it has no points. A patrol needs at least 2: the spawn's child objects, in order.` | Error | Press **Add points from the spawn**, then move the points. |
| `... patrols, but it has 1 point. A patrol needs at least 2: the spawn's child objects, in order.` | Error | Press **Add points from the spawn**, or **Add Point** in the inspector. |
| `... has ... patrol points. A patrol has at most ....` | Error | Remove some of the spawn's points. |
| `... places ..., which the game's own Sosig spawner does not offer: a test or Hub profile. It may not fight or move as an enemy does.` | Note | Choose an enemy from the first rows of the search list. |
| `... stands in a level with no walkable ground, so its enemies cannot move. Enemies walk on the level's colliders: give the level floors with colliders.` | Warning | Give the level floors with colliders, and leave **Enemy Navigation** on. |
| `... stands inside a solid object, where no enemy can go: the nearest walkable ground is ... m away. Move it onto the nearest walkable point.` | Warning | Press **Move it onto the nearest walkable point**. |
| `... is not on walkable ground: the nearest is ... m away. Its enemies stand still there. Move it onto the nearest walkable point.` | Warning | Press **Move it onto the nearest walkable point**. |
| `... has a patrol point, ..., off walkable ground, so the patrol cannot reach it. Move it onto the nearest walkable point.` | Warning | Press **Move it onto the nearest walkable point**. |
| `... has ... patrol points off walkable ground, so the patrol cannot reach them. Move them onto the nearest walkable points.` | Warning | Press **Move them onto the nearest walkable points**. |
| `The enemy spawn ... stands ... m from the Player Start with nothing between. A player who dies comes back at the start, beside it. Move it farther, or behind cover.` | Warning | Move it farther, or behind a wall: a player who dies comes back at the start. |
| `The level has ... enemies, counted with Count. A level has at most ....` | Error | Above 24 the level may run slowly, and a level has at most 64. |
| `The level has ... enemies, counted with Count. Each one costs the game much: above ... the level may run slowly.` | Warning | Above 24 the level may run slowly, and a level has at most 64. |
| `... names no item. Choose one with the search button.` | Error | Press **Choose an item**: the spawn is selected and its search list opens. |
| `... names ..., which is not a content ID. Choose an item with the search button.` | Error | Choose an item in the search list. |
| `... names ..., which is an enemy, not an item. Make it an Enemy Spawn.` | Error | Press **Make it an Enemy Spawn**. |
| `... names ..., which the game content list does not have. The game's item of that name is ....` | Warning | Press **Use ...**: the game's item has another path, such as `Item/` before its name. |
| `... names ..., which is not one of this mod's items. The game has an item of that name.` | Error | Press **Use the game's ...**. |
| `... names ..., which is not one of this mod's items. Choose an item with the search button.` | Error | Choose an item in the search list. |
| `... places ..., which the VendO does not list, so the game cannot place it. Turn on Listed in its VendO part.` | Warning | Press **List it in the VendO**. |
| `... stands inside ..., so the item jumps out or falls through when the level loads. Lift it onto the ground below.` | Warning | Press **Lift it onto the ground below**. |
| `... has no ground within ... m below it, so the item falls when the level loads. Lift it onto the ground below.` | Warning | Press **Lift it onto the ground below**. |
| `Enemy Navigation is off, so enemies cannot walk in this level, and the VendO's Sosig spawner does nothing in it.` | Note | Press **Turn on Enemy Navigation**, or leave it off for a level with no place for enemies. See [Where enemies can walk](level-enemy-navigation.md). |
| `The level has ... TubeKit Spawns. A level has at most .... Remove some.` | Error | Remove some spawns. |
| `The TubeKit Spawn on ... has the kind "...", which this TubeKit does not know. Choose a kind.` | Error | Press **Make it an Item Spawn**, or choose the kind. |
| `The TubeKit Spawn on ... waits for a signal, but its object is not exported, so no signal can name it.` | Error | Turn its GameObject on and set its tag to Untagged. |

See [Targets and items in a level](level-items.md), [Enemies in a level](level-enemies.md), and [Where enemies can
walk](level-enemy-navigation.md).

## Moving parts

| You see | Kind | Do this |
| --- | --- | --- |
| `... has a TubeKit Motion but no animation to play. Animate it in the Animation window (Window > Animation > Animation), which adds an Animator with its clip.` | Warning | Make its clip in the Animation window. |
| `The level has ... animated objects. A level plays at most .... Animate fewer objects, or move parts together under one animated object.` | Error | Animate fewer objects, or move parts together under one animated object. |
| `The Animation window is previewing or recording, so the level's clips cannot be read. Turn off its preview (the red record button and Preview) and build again.` | Error | Turn off the record button and **Preview**, then build again. |
| `The level's clips have ... keys after TubeKit's reduction. A level has at most 200,000. Make the clips shorter or simpler.` | Error | Make the clips shorter or simpler. |
| `..., so it does not move. Make its clip in the Animation window, or remove the Animator.` | Warning | Make its clip in the Animation window, or remove the Animator. |
| `..., so it does not move. Make its clip in the Animation window, or remove the Animation.` | Warning | Make its clip in the Animation window, or remove the Animator. |
| `...'s Animator has more than its default state, a transition, a layer, or parameters. TubeKit plays the default state's clip only, ....` | Warning | Keep one state, or know that only its clip plays. |
| `...'s Animator applies root motion. The game plays its clip as it is, without root motion.` | Warning | Press **Turn off Apply Root Motion**. |
| `The clip ... has Animation Events. A level runs no code, so they are left out. Use a TubeKit Trigger set to Its Motion Reaches The End.` | Note | Use a TubeKit Trigger set to `Its Motion Reaches The End`. |
| `The clip ... of ... is ... s long. A level's clip is at most 600 s.` | Error | Make the clip 600 s or shorter. |
| `The clip ... animates ... of ..., which a level cannot play, so it is left out. A level plays position, rotation, scale, the active box, and a light's on state, intensity, and color.` | Warning | Animate position, rotation, scale, the active box, or a light instead. |
| `...'s Animator state has a speed of .... The game plays it at 1. Use Play Backward on a TubeKit On Signal to play it backward.` | Note | Set the state's **Speed** to 1. Use **Play Backward** on a TubeKit On Signal to play it backward. |
| `... plays at a speed of .... The game plays from 0.05 to 20, so it plays at ....` | Note | Set **Speed** on its TubeKit Motion from 0.05 to 20. |
| `The clip ... of ... animates ..., which is not there, so that part is left out. Rename the object back, or fix the clip's path in the Animation window.` | Warning | Rename the object back, or fix the clip's path in the Animation window. |
| `The clip ... animates ..., which is not part of the level (inactive or EditorOnly), so that part is left out.` | Warning | Turn the object on and set its tag to Untagged, or take it out of the clip. |
| `... is animated by two clips, ... and ... of .... A level part plays one clip. Animate it in one of them.` | Error | Animate it in one of the clips. |
| `The clip ... of ... animates ... objects. A clip of a level animates at most ....` | Error | Split the clip over more animated objects. |
| `The clip ... of ... changes nothing a level plays, so it is left out.` | Note | Nothing to fix. Remove the clip if it is not needed. |
| `The TubeKit Player Start is under a moving part, .... The player starts on still ground. Move it out from under the part.` | Error | Move it out from under the part. |
| `The TubeKit VendO Place is under a moving part, .... The VendO stands still. Move it out from under the part.` | Error | Move it out from under the part. |
| `... marked Static, such as .... Unity bakes and batches Static objects as if they stood still. Clear Static on them.` | Warning | Press **Clear Static on the moving parts**. |
| `Bullets leave no holes on moving parts, such as ..., so none is left hanging in the air when the part moves on. Their surface still gives the impact sound.` | Note | Nothing to fix. |
| `... moves or turns while the player can stand on it. The player is not carried sideways or turned: the part slides away under them. Only straight up and down carries the player.` | Warning | Only straight up and down carries the player. |
| `... moves while the player can stand on it. The player is not carried sideways or turned: the part slides away under them. Only straight up and down carries the player.` | Warning | Only straight up and down carries the player. |
| `... rises or sinks at up to ... m/s while the player can stand on it. A lift may move at most 1 m/s. Make its clip longer, or set its keys' tangents to Linear.` | Error | Make its clip longer, or set its keys' tangents to Linear. |
| `... starts or stops at once. Items resting on it may hop there. Ease its keys (Auto or Clamped Auto tangents).` | Note | Ease its keys. |
| `... moves at up to ... m/s. Items it hits can fly. Above ... m/s, slow it down.` | Warning | Slow it down below 10 m/s. |

See [Parts that move](level-moving-parts.md).

## Signals

| You see | Kind | Do this |
| --- | --- | --- |
| `The level has ... TubeKit Triggers. A level has at most ....` | Error | Use fewer triggers. |
| `The level has ... TubeKit On Signals. A level has at most ....` | Error | Use fewer On Signals. |
| `... sends the signal "...", which nothing listens for. Add a TubeKit On Signal for it, or check the name.` | Warning | Add a TubeKit On Signal for it, or use the **Names** menu to pick the same name. |
| `... waits for the signal "...", which nothing sends. Add a TubeKit Trigger that sends it, or check the name.` | Warning | Add a TubeKit Trigger that sends it, or check the name. |
| `... waits for a signal, but no TubeKit On Signal on it is set to ..., so it never starts. Add a TubeKit On Signal set to ..., and name its signal.` | Warning | Press **Add a TubeKit On Signal**. |
| `The TubeKit Trigger on ... sends no signal. Name the signal it sends.` | Error | Set **Send** to a signal's name. |
| `The TubeKit Trigger on ... sends "...", which is not a signal's name: 1 to 40 letters, digits, spaces, hyphens, or underscores.` | Error | Press **Fix the name**. |
| `The TubeKit Trigger on ... waits for a signal but names none, or not a signal's name. Name the signal it waits for.` | Error | Set **Signal In** to a signal's name. |
| `The TubeKit Trigger on ... has a delay of ... s. Set 0 to 3600.` | Error | Set **Delay** from 0 to 3600. |
| `The TubeKit Trigger on ... repeats every ... s. Set 0 for never, or 0.1 to 3600.` | Error | Set **Repeat Every** to 0, or from 0.1 to 3600. |
| `The TubeKit Trigger on ... waits for it to be touched, but it has no solid collider. Add a Box Collider without Is Trigger.` | Error | Add a Box Collider without **Is Trigger**. |
| `The TubeKit Trigger on ... waits for it to be shot, but it has no solid collider. Add a Box Collider without Is Trigger.` | Error | Add a Box Collider without **Is Trigger**. |
| `The TubeKit Trigger on ... waits for its motion, but it has no animation. Animate it in the Animation window, or choose another When.` | Error | Animate the object, or choose another **When**. |
| `The TubeKit Trigger on ... needs its zone: a Box, Sphere, or Capsule Collider with Is Trigger on the same object.` | Error | Press **Add a zone**. |
| `The zone of ... has a size of 0 on an axis. Give it a size above 0.` | Error | Give the zone a size above 0 on every axis. |
| `The zone of ... has a radius of 0. Set its radius above 0.` | Error | Set the zone's **Radius** above 0. |
| `The zone of ... is a Mesh Collider. A zone is a Box, Sphere, or Capsule Collider with Is Trigger.` | Error | Use a Box, Sphere, or Capsule Collider. |
| `The zone of ... is ... m tall. The player is in it when their head or feet are, so a low zone can be stepped over. Make it 1.8 m tall or more.` | Note | Make it 1.8 m tall or more. |
| `The TubeKit On Signal on ... names no signal. Name the signal it waits for.` | Error | Set **Signal** to a signal's name. |
| `The TubeKit On Signal on ... waits for "...", which is not a signal's name: 1 to 40 letters, digits, spaces, hyphens, or underscores.` | Error | Press **Fix the name**. |
| `The TubeKit On Signal on ... has no action. Choose what it does.` | Error | Choose an action in **Do**. |
| `The TubeKit On Signal on ... does ..., which this TubeKit does not know. Choose another action.` | Error | Choose another action in **Do**. |
| `The TubeKit On Signal on ... is set to ..., but it has no animation to play. Animate it in the Animation window, or choose another action.` | Error | Make its clip in the Animation window, or choose another action. |
| `The TubeKit On Signal on ... is set to ..., but it has no Audio Source. Add one with a .wav or .ogg clip, or choose another action.` | Error | Add an Audio Source with a `.wav` or `.ogg` clip, or choose another action. |
| `The TubeKit On Signal on ... is set to ..., which this object cannot do. Choose another action.` | Error | Choose another action in **Do**. |

See [Doors, buttons, and signals](level-signals.md).

## Sounds

| You see | Kind | Do this |
| --- | --- | --- |
| `The level has more than ... Audio Sources with a clip. A level plays at most .... Remove some.` | Error | Remove some. |
| `The Audio Source on ... is off, so it is left out.` | Note | Enable the Audio Source to export it. |
| `The Audio Source on ... is muted, so it is left out.` | Note | Clear **Mute** to export it. |
| `The Audio Source on ... has no clip, so it is left out. Set its Audio Generator to a .wav or .ogg clip.` | Warning | Drag a `.wav` or `.ogg` file onto its **Audio Generator**. |
| `The clip ... of ... is a ... file. The game plays .wav and .ogg files: save it as .wav or .ogg.` | Error | Save the sound as `.wav` or `.ogg`. |
| `The clip ... of ... is a generated file. The game plays .wav and .ogg files: save it as .wav or .ogg.` | Error | Use a `.wav` or `.ogg` file in place of the generator. |
| `The Audio Source on ... has a Max Distance of ..., not above its Min Distance. Raise it.` | Error | Raise **Max Distance** above **Min Distance**. |
| `The game plays the Audio Source on ... without .... It has no game reverb or Doppler either: bake room tone into the file.` | Note | Nothing to fix: those settings are not played. |
| `The clip ... is larger than 160 MB. Shorten it, or save it as .ogg.` | Error | Shorten it, or save it as `.ogg`. |
| `The clip ... could not be read: ...` | Error | Import the file again, or save it again as `.wav` or `.ogg`. |

See [Sounds of your level](level-sounds.md).

## A dynamic shooting course

| You see | Kind | Do this |
| --- | --- | --- |
| `The level has ... TubeKit Courses. A level is one course. Keep one.` | Error | Remove the other TubeKit Course components. |
| `TubeKit Course is on .... It belongs on the TubeKit Level's GameObject, where it is easy to find. It works where it is.` | Note | Nothing to fix. Move it to the TubeKit Level's GameObject to find it there. |
| `The course's pack name is ... characters long. It may have ....` | Error | Press **Cut it to 64**. |
| `The course's medals must rise: bronze below silver below gold, from 1 to .... They are ..., ..., and ....` | Error | Press **Sort the medals**, or use **Suggest Medals**. |
| `The TubeKit Player Start lies outside the course's stage. ...` | Error | Move it within 80 m of the level's origin sideways, and from 4 m below it to 36 m above it. |
| `The stop button ... is not in the level's scene.` | Error | Choose an object of the level's scene for **Stop Button**, or press **Create a stop button**. |
| `The stop button ... lies outside the course's stage. ...` | Error | Move it within the stage: 80 m of the level's origin sideways, from 4 m below it to 36 m above it. |
| `The course has no stop button. The run ends when the player presses or shoots it.` | Error | Press **Create a stop button**. |
| `The course area ... has no Box Collider that is on. Its box is the area.` | Error | Add a Box Collider with **Is Trigger** on, or turn its Box Collider on. |
| `The course area ...'s Box Collider is solid. Turn on Is Trigger, so the player and bullets pass through it.` | Error | Press **Turn on Is Trigger**. |
| `The course area ... is tilted. An area turns about the vertical only, so it exports upright.` | Warning | Turn it about the vertical only. |
| `The course area ... lies outside the course's stage. ...` | Error | Move it within the stage: 80 m of the level's origin sideways, from 4 m below it to 36 m above it. |
| `The course area ... has a size of 0 on an axis.` | Error | Give its Box Collider a size above 0 on every axis. |
| `The course has more than ... areas. Join some.` | Error | Join some into one larger box. |
| `The course has no TubeKit Course Area. A shot from outside every area costs 10 points.` | Error | Press **Add an area at the start**. |
| `The TubeKit Player Start stands outside every course area, so every shot from the start costs 10 points.` | Error | Press **Add an area at the start**, or move an area over it. |
| `A course has no VendO, so the TubeKit VendO Place ... does nothing.` | Note | Remove the VendO Place, or leave it. |
| `The pack picture ... must be a PNG or JPG file.` | Error | Choose a PNG or JPG. |
| `The pack picture ... could not be read: ...` | Error | Choose another picture for **Pack Picture**. |
| `... reaches outside the course's stage. ... Move or shrink it.` | Error | Keep the course within 80 m of the level's origin sideways, and from 4 m below it to 36 m above it. |
| `The enemy spawn ... is in a course. A course has no enemies: the game's scoring has no rule for them.` | Error | Press **Remove it**. |
| `The item spawn ... is placed again at each start of a run, as the game's courses place their guns on tables.` | Note | Nothing to fix. |
| `The course target ... is a ... under a moving part. It hangs on the world with hinges, so it cannot ride one. Only paper rides a moving part.` | Error | Only paper rides a moving part. Move steel, spinners, plate racks, and climb handles off it. |
| `No course area can see the course target ...: something stands between it and the eyes in every area.` | Warning | Move the target, or what stands between it and the areas. |
| `The course has ... targets. The game's largest course has about 60. Above ... the setup of each run takes long.` | Warning | Use fewer. |
| `The course has no targets. Add TubeKit Spawns of the kind Course Target.` | Warning | Add course targets: [Every course target](level-course-targets.md). |
| `Beyond an edge of the course area ... there is no floor and no wall, so a player who steps out there falls off the stage. TubeKit puts them back at the start, and the run fails. Give the stage a floor or a wall there.` | Warning | Give the stage a floor or a wall beyond the area. |
| `The course has no bake, no light, and a black ambient light, so its stage shows black. Raise the ambient light, add a light, or bake.` | Warning | Raise the ambient light, add a light, or bake. |
| `... has no type TubeKit knows ("..."). Choose one in its Type field.` | Error | Press **Make it paper**, or choose a **Type**. |
| `... has the shape "...", which a ... does not have, so it exports as ....` | Warning | Press **Use ...**, or choose a **Shape**. |
| `The course target ... is under a moving part, but nothing above it is exported, so it stands still.` | Warning | Animate a part above it, or move it out from under the part. |
| `The course target ...'s ... "..." is not a signal's name: 1 to 40 letters, digits, spaces, hyphens, or underscores.` | Error | Use 1 to 40 letters, digits, spaces, hyphens, and underscores. |
| `The level has ... course target, and it is no course, so they are left out. A level with TubeKit Course is a course.` | Warning | Press **Make It a Course**, or remove it. |
| `The level has ... course targets, and it is no course, so they are left out. A level with TubeKit Course is a course.` | Warning | Press **Make It a Course**, or remove them. |

See [Make a dynamic shooting course](level-course.md) and [Every course target](level-course-targets.md).

## The scene and the list

| You see | Kind | Do this |
| --- | --- | --- |
| `No level is selected. Select the GameObject with the TubeKit Level.` | Error | Click the GameObject with the TubeKit Level, then press **Check**. |
| `The check stopped on an unexpected problem: .... See the Console for details.` | Error | Read the Console's error, and [report a bug](fix-report-a-bug.md) with it. |
| `A level in the list is missing. Choose its scene, or remove the empty line.` | Error | Choose the scene in the line, or press **-** beside it. |
| `... is not a scene. The levels list takes scenes.` | Error | Choose a scene. |
| `... is in the levels list more than once, so it is exported once. Remove the other lines.` | Warning | Press **-** on the other lines. |
| `The scene ... has changes that are not saved. The export takes them as they are. Save the scene to keep them.` | Warning | Press **Save the scene**. |
| `The export of the level ... stopped on an unexpected problem: .... See the Console for details.` | Error | Read the Console's error, and [report a bug](fix-report-a-bug.md) with it. |
| `The levels ... and ... both use the ID .... Give each its own ID.` | Error | Change the **ID** of one level. |
| `The game cannot read the levels. ...` | Error | No level of the mod would load. The rest of the line says why. |
| `The game leaves this level out. ...` | Error | The game would leave this one level out. The rest of the line says why. |
| `The game's check: ...` | Warning | A warning the game would write in its log. The rest of the line says what. |
| `Line ... of the levels list is empty. Choose a scene or remove the line.` | Error | Choose a scene in the line, or press **-** beside it. |
| `Line ... of the levels list points to a scene that was deleted. Choose it again or remove the line.` | Error | Choose the scene again, or press **-** beside the line. |
| `... is listed twice. Remove one line.` | Error | Press **-** on one of the lines. |
| `The level ... uses ..., which needs TubeKit ... or newer. Set TubeKit Version to ..., or an older TubeKit ....` | Warning | Press **Set TubeKit Version to 1.2.0**. A level with baked light, spawns, moving parts, decals, particles, terrain, or a course needs TubeKit 1.2.0 or newer. |
| `Own Source adds no levels by itself. Call mod.Levels.AddPackage on the item package in your code, or the levels are not in the game.` | Warning | With **Code** on Own Source, call `mod.Levels.AddPackage` in your code. See [Code with a Unity mod](code-with-unity.md). |

**Check** in the TubeKit window, and every build, also write the level file and read it back with TubeKit's own
reader, the one the game uses. Its messages start with `The game cannot read the levels.`, `The game leaves this level
out.`, or `The game's check:`. A level the editor accepts is a level the game reads, with the same messages.

The TubeKit window also warns about **TubeKit Version**: `The mod has levels, which need TubeKit 1.0.0 or newer. Set
TubeKit Version to 1.0.0, or an older TubeKit leaves them out.` Set **TubeKit Version** in its **Mod** group to `1.0.0`
or newer, or press the line's button. See [Unity says something is wrong](fix-unity-messages.md).

## Next

- [What a level cannot have yet](level-cannot-have.md): what no check can fix.
- [Unity says something is wrong](fix-unity-messages.md): every other message in Unity.
- [The level's checks](../UNITY.md#the-levels-checks) in TubeKit for Unity's manual.
