<!-- kind: tutorial -->
# Floors, walls, and what bullets hit

Your own shapes and models in a level, the colliders the player stands on, and the surfaces bullets hit.

## What you will make

A ramp and a steel plate in Yard: a slope the player walks up, and a plate that sparks when shot. On the way you learn
which parts of a scene become the level, which colliders the game takes, and how a collider's surface decides bullet
holes and impact sounds.

## What you need

- [Your first level](level-first.md), done: the scene **Level** open.
- For your own models: a model file, such as an `.fbx`, made in a 3D program. Unity's shapes work as well.

## What becomes the level

Every active GameObject in the scene that has a mesh to draw, a collider, or a light becomes a part of the level, with
its name, position, rotation, and scale, and so do the GameObjects above it. TubeKit puts every part on the layer the
player walks on, so Unity's layers in the scene do not matter. One unit in Unity is one meter in the game.

| In the scene | In the game |
| --- | --- |
| A Mesh Filter and a Mesh Renderer | What the part draws: the mesh and one material per submesh. Unity's built-in shapes are drawn with the game's own |
| A Box, Sphere, Capsule, or Mesh Collider | A collider the player stands on and bullets hit. A Mesh Collider may be convex or not |
| TubeKit Surface on the GameObject | The game surface of its colliders. Without one, the level's **Default Surface** |

Left out: GameObjects that are inactive or tagged `EditorOnly`, with everything under them, and GameObjects with
nothing to draw, collide, or shine below them. A note on the TubeKit Level lists what else is left out: rigidbodies,
cameras, audio listeners (the player hears through the game's own), renderers other than mesh, skinned mesh, and
particle renderers, and scripts that are not TubeKit's. Use `EditorOnly` for helpers you want in the editor only.

### Skinned meshes

A model with a Skinned Mesh Renderer, such as a character or a statue, is drawn in the pose it has in the scene: its
bones where you posed them, its blend shapes as set. It does not move in the game. A Mesh Collider on the same
GameObject that uses the same mesh takes the same pose. The level's problems show a note for each one:
`... is a skinned mesh. It is drawn in the pose it has in the scene. It does not move.`

Materials go by the same rules as an item's: URP Lit, Simple Lit, Unlit, or TubeKit/Item Preview. A level never draws
pink in the game, as the game draws it with its own shaders. See
[Materials and textures](item-materials.md).

## Steps

### A ramp of Unity's shapes

1. Choose **GameObject > 3D Object > Cube** in Unity's menu.

   A **Cube** is in the Hierarchy, selected, with a Box Collider and Unity's default material.

2. In the Inspector, rename it `Ramp` in the field at the top, and set its Transform: **Position** X `6`, Y `0.6`,
   Z `4`, **Rotation** X `-15`, and **Scale** X `2`, Y `0.2`, Z `5`.

   A slope rises from the floor toward the walls. Its Box Collider turns and scales with it: the player walks up it in
   the game.

3. Look at the problems at the bottom of **Level**'s TubeKit Level.

   They say nothing about the ramp. Its collider has no TubeKit Surface, so it hits as the level's **Default
   Surface**, `Concrete_Solid`, the value the starter set.

### A steel plate

4. Make one more cube the same way, name it `Steel Plate`, and set **Position** X `-3`, Y `1`, Z `8`, and **Scale** X
   `1`, Y `1`, Z `0.05`.

5. With **Steel Plate** selected, press **Add Component** in the Inspector and choose **TubeKit > TubeKit Surface**.

   ![The TubeKit Surface inspector, with the search button beside Surface marked 1 and the Surface field marked 2](img/level-floors-surface.png)

6. Press the search button beside **Surface** (1 in the picture), type `steel`, and pick `MildSteel_10mm`.

   **Surface** (2 in the picture) says `MildSteel_10mm`. Bullets hit the plate as the game's steel: sparks, a steel
   sound, and dents. The search list is your project's game content list, the surfaces of your own game. Without the
   list, type the ID by hand. The **Steel Wall** of the starter already has a TubeKit Surface of `MildSteel_10mm`.

### A model of your own

7. Drag your model file from File Explorer into the folder `Assets > Rail Kit > Levels` of the Project window.

   Unity imports it. It shows as a model with a small arrow, holding its meshes and materials.

8. Drag the model from the Project window into the Hierarchy.

   A copy of it is in the scene. Move it where you want it.

9. Select each part of it that the player stands on or shoots at, press **Add Component**, and choose **Mesh
   Collider**.

   The collider takes the part's own mesh. Leave **Convex** off for floors and walls: a level's mesh colliders may be
   concave, which an item's may not.

   Bullets stop at a mesh's faces, and a face stops shots on its front only: a shot from behind goes through it. A
   mesh with faces both ways at the same place does not fix that, as it lets a shot through now and then. Give a wall
   the player can get behind a thickness: a Box Collider, or a mesh closed all round. A floor of one face, facing up,
   is fine where nobody shoots it from below. The level's checks point out flat walls of one face, and faces both ways,
   and for a flat rectangle their button **Use a Box Collider** puts a box in its place.

10. Click **Level** and read its problems.

    A message names the part and what to change. The most common: a material on a shader the export does not know.
    Change that material's **Shader** to **Universal Render Pipeline > Lit**.

11. Press **Take Picture** again, then Ctrl+S.

12. In the TubeKit window, press **Test in Game**, with the game closed.

    The test's picture `levels_Yard_view` shows the ramp, the plate, and your model as the game draws them.

## Check it worked

Build and install, pick **Yard** in the game, walk up the ramp, and shoot the plate from the VendO's guns: it sparks
and rings as steel, and the walls and floor puff concrete dust.

## If it did not work

| You see | Do this |
| --- | --- |
| `... has a ... marked Is Trigger, so it is left out.` | A level's colliders are solid. Turn off **Is Trigger** on that collider, or remove it. |
| `... collider objects have no surface, such as ....` | The level's **Default Surface** is empty. Press **Use Concrete_Solid as the default** on the line, pick a surface with the search button beside **Default Surface**, or add a TubeKit Surface to each. |
| `... has a TubeKit Surface with no surface ID, so the level's default surface is used.` | Pick a surface with the search button, or remove the TubeKit Surface. |
| `... has a scale of 0 on an axis.` | Give the GameObject a **Scale** other than 0 on every axis. |
| The player falls through the model in the game | The part has no collider, or its collider is off. Add a **Mesh Collider** to it. |
| A shot goes through a wall | A face stops shots on its front only, and faces both ways at the same place let a shot through now and then. Give the wall a thickness: a Box Collider, or a mesh closed all round. |

## Next

- [Where the player starts and the VendO stands](level-start-and-vendo.md): the two markers.
- [The level's checks and their fixes](level-checks.md): every message about parts and colliders.
- [Colliders and surfaces](item-colliders-surfaces.md): the same colliders and surfaces on an item.
- [Colliders and surfaces](../UNITY.md#colliders-and-surfaces) in TubeKit for Unity's manual.
