<!-- kind: tutorial -->
# A prop from your own model

Your model turned into an item you can pick up and throw.

## What you will make

A mug, made from a model file, added to **Rail Kit** as a prop: an item to pick up, carry, and throw. TubeKit wraps
the model in an item, gives it a collider and a mass, and you build it into the game as the crate of
[Your first mod](start-first-mod.md). Any model of a thing you hold goes the same way.

## What you need

- [Your first mod, start to finish](start-first-mod.md), done once: you know how to build and install.
- A model file of your own, such as an `.fbx` or an `.obj` file, in meters, with its textures if it has any. The
  pictures of this page use a mug of two parts, **Body** and **Handle**.
- The game closed, for the build at the end.

## Steps

### Bring in the model

1. Drag the model file from Windows' File Explorer into the Project window, onto `Assets > Rail Kit`. Drag its
   textures with it.

   Unity imports it. The model shows in the Project window with a small arrow that opens its parts.

2. Drag the model from the Project window into the Scene view.

   The model stands in the scene, and the Hierarchy has a new line with its name, **Mug**, in blue: a copy of the model
   file. Click it, and look at its size in the Scene view. Unity's grid squares are 1 m across, so a mug is a small
   object near the grid's middle. A mug 100 times too large comes from a model saved in centimeters: see
   [If it did not work](#if-it-did-not-work).

3. Click **Mug** in the Hierarchy, so it is selected.

   The Inspector shows **Mug**. TubeKit makes the next item around what is selected, so the item is made of your
   model, not of Unity's shapes.

### Make the item

4. Choose **GameObject > TubeKit > Prop** in Unity's menu.

   The model moves under a new object, also named **Mug**, the item's root. In the Project window, `Assets > Rail Kit >
   Items` has a new prefab, **Mug**, selected, and the TubeKit window lists it under **Items**: `Mug   Mug`.

   What TubeKit did:

   | What | Where |
   | --- | --- |
   | A **TubeKit Item**, with the ID `Mug` and the display name `Mug` | On the new root |
   | Your model, its parts and materials as they were | Under the root |
   | A **Box Collider** around the first part that draws a mesh, when the model had no collider | On that part, **Body** here |
   | A mass guessed from the model's size, about half a kilogram for the mug | **Mass** in the **Physics** group |

   ![The Scene view on the mug, its Body selected, with the green outline of its Box Collider marked 1](img/item-prop-from-model-wrapped.png)

5. Look at the green box in the Scene view (1 in the picture).

   It is the Box Collider: the shape the game feels for the mug. Hands find the mug inside it, and it rests on the floor
   by it. A box around the body leaves the handle out, so a hand cannot take the mug by its handle yet.
   [Colliders and surfaces](item-colliders-surfaces.md) fits the colliders better.

### Set it up

6. Click the **Mug** prefab in the Project window.

   The Inspector shows the prefab's **TubeKit Item**. Change the item here, with the prefab selected, never on the blue
   copy in the Hierarchy.

   ![The TubeKit Item inspector of the mug, with the ID marked 1, Mass marked 2, and Default Surface with its search button marked 3](img/item-prop-from-model-inspector.png)

7. Check the **ID** (1 in the picture).

   It says `Mug`, made from the model's name. The game and its saves know the item by its ID: letters, digits, and
   underscores, the same in every version you release. Change it now if you want another, then never again.

8. Set **Mass** (2 in the picture) to the item's weight in kilograms, such as `0.35` for a mug.

   The guess comes from the size of the box around the model, so it is often too heavy.

9. Press the search button beside **Default Surface** (3 in the picture), and choose a surface, such as
   `MildSteel_10mm` for metal.

   The surface decides the sound of an impact and how bullets treat the mug. Without one, the game uses its default.
   [Colliders and surfaces](item-colliders-surfaces.md) explains them.

10. Look at the bottom of the inspector.

    No line is there when the item is ready. A line names what to fix, and a button on the line fixes some of them for
    you. [Checks and how to fix them](item-checks.md) explains each.

### Build and see it

11. Close the game, if it runs, and press **Build and Install** in the TubeKit window.

    The Output ends with `Done.`, as in [Your first mod](start-first-mod.md#build-and-install-the-mod).

12. Press **Play** in RETUBED, go to the Indoor Range, and take the mug from the VendO's folder **Tools and Toys**.

    The mug looks as it does in Unity, and you can pick it up and throw it.

## Check it worked

- The TubeKit window lists `Mug   Mug` under **Items**, with a green check mark before it.
- **Test in Game** in the TubeKit window passes the mug's checks without a headset, such as `PASS Mug: comes to rest
  within 6 s: ...`, and its picture under the test's line shows the mug lying on the ground as the game draws it.

## If it did not work

| You see | Do this |
| --- | --- |
| The model is huge in the scene, and **Problems** says `The item's colliders are ... m across, far larger than a hand-held item. Check the model's units and the scale.` | The model was saved in centimeters. Select the model file in the Project window, change **Scale Factor** in the Inspector's **Model** tab until it is the right size, such as `0.01`, and press **Apply**. Never scale the item's root. |
| `<name> is inside a prefab. Unpack the prefab first, or select nothing to make the item from shapes.` | You selected a part of the model, not the whole model. Select its top line in the Hierarchy, and try step 4 again. |
| A gray box, not your model, is the item | Nothing was selected at step 4. Delete the new prefab, select the model in the Hierarchy, and try again. |

[My item looks or acts wrong](fix-item-looks-wrong.md) has the rest.

## Next

- [Materials and textures](item-materials.md): your model's colors and textures as the game draws them.
- [Colliders and surfaces](item-colliders-surfaces.md): a collider for the handle too.
- [Grab points](item-grab-points.md): the hand takes the mug by its handle.
- [An item prefab](../UNITY.md#an-item-prefab) in TubeKit for Unity's manual: every part of a prefab and what the
  game makes of it.
