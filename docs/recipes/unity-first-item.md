# A prop from a model, in the Unity editor

A model of your own, from Unity to the game's VendO, with no code. The item is a prop: something to pick up, carry,
and throw. TubeKit for Unity checks it, exports it as an item package, writes the plugin, and builds, installs, and
tests the mod.

You need a project made and set up as [UNITY.md](../UNITY.md#make-a-project) says, with the RETUBED folder chosen in
the TubeKit window.

## The steps

1. **Bring in the model.** Put the model file, such as an `.fbx`, and its textures in `Assets`. Check its scale: one
   unit is one meter.
2. **Make materials.** Use URP Lit materials with your base, normal, metallic, and occlusion maps. Set each normal
   map's Texture Type to Normal map. The export converts them into the game's layout.
3. **Make the item.** Drag the model into the scene, select it, and choose **GameObject > TubeKit > Prop**. The model
   goes under a new root with a TubeKit Item. It gets a Box Collider when it had no collider, and a mass from its size.
   The prefab is saved in the `Items` folder beside the profile open in the TubeKit window, and added to that profile.
4. **Name it.** On the root's TubeKit Item, set **ID** (letters, digits, and underscores, kept between releases),
   **Display Name**, and **Mass** in kilograms.
5. **Fit the colliders.** Replace the one box with boxes, spheres, and capsules that follow the shape, on the parts
   they belong to. A Mesh Collider must have **Convex** on.
6. **Set the surface.** Choose **Default Surface** with the search button, such as `MildSteel_10mm` for metal. A part
   of another material gets a **TubeKit Surface** of its own.
7. **List it.** In the VendO group, add a line to **Folders** (a Game folder, an Item's folder, a Mod folder, or a
   Path) and write a **Description**. Leave **Icon** empty for a picture TubeKit draws, or take one: see
   [unity-vendo-picture.md](unity-vendo-picture.md).
8. **Check it.** Press **Check** on the item. Fix every error. A fix button repairs some.
9. **Test it.** In the TubeKit window, press **Test in Game**. The game must be closed.
10. **Hold it.** Set the Build button to **Build and Install**, press it, then press **Play** in RETUBED and spawn the
    item from the VendO.

## What you see

The TubeKit window's Items list shows the item with a green mark. **Test in Game** writes one line per check to the
output, each with its detail after the last colon, then `Passed: N checks.` For an item with the ID `Crate`:

```text
PASS Crate: in the VendO's list: ...
PASS Crate: spawns through the VendO's spawning: ...
PASS Crate: exists in the level as a TubeKit item: ...
PASS Crate: stays above the ground: ...
PASS Crate: comes to rest within 6 s: ...
PASS Crate: its picture is not black: ...
```

Under the test's line, the TubeKit window shows `items_Crate.png`: the crate at rest in the Indoor Range, as the game
draws it. Look at it for the materials, the size, and how it lies. A click opens the file.

After Build and Install, `LogOutput.log` has the plugin's line with the count of items in the VendO, and the VendO
lists the item in the first of its folders that exists.

## Notes

- **The Rigidbody** of a model is left out with a note. Mass, Drag, and Angular Drag are on TubeKit Item.
- **The root's scale** must be 1. Scale the model's GameObject below it.
- **One material per submesh.** A Mesh Renderer with more or fewer is an error.
- **Size.** A texture above 4096 pixels on a side, and an item above 100,000 triangles, get a warning.
- **Grab points.** Without one, the hand holds the item where it takes it. To copy the hold of a game item, press
  **Add Grab Point**: see [UNITY.md](../UNITY.md#grab-points).
- **Sounds.** Set **Impact Sound** in the Sounds group for the sound it makes when it hits something.
- **Unity's shapes.** With nothing selected, **GameObject > TubeKit > Prop** makes a box of Unity's own cube to start
  from.

See [UNITY.md](../UNITY.md#an-item-prefab).
