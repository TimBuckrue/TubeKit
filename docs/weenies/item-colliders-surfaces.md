<!-- kind: tutorial -->
# Colliders and surfaces

The shape the game feels, and what bullets and hands hit.

## What you will make

Colliders that follow the mug of [A prop from your own model](item-prop-from-model.md): one for its body and one for
its handle, so it rests on the floor by its true shape and a hand finds it by its handle. Then the surface each
collider is made of, which decides how impacts sound and how bullets treat it.

## What you need

- [A prop from your own model](item-prop-from-model.md), done: the **Mug** prefab, with the Box Collider TubeKit put
  on its **Body**.
- A game content list in your project, for the surface search button: [Make a Unity project for your
  mod](start-unity-project.md) reads it with **Refresh**.

## Steps

### Fit the colliders

1. Double-click the **Mug** prefab in `Assets > Rail Kit > Items`, and click **Body** in the Hierarchy.

   The Inspector shows **Body**'s parts, with its **Box Collider**. The Scene view draws the collider as a green box.

2. On the **Box Collider**, press the button beside **Edit Collider**, and drag the green dots in the Scene view until
   the box fits the mug's body. Press the button again when you are done.

   **Center** and **Size** change as you drag. You can also type them.

3. Click **Handle** in the Hierarchy, press **Add Component** in the Inspector, and choose **Physics > Box Collider**.

   A Box Collider around the handle is added, sized to its mesh.

   The game takes these colliders:

   | Collider | Use it for |
   | --- | --- |
   | **Box Collider** | Boxes, blocks, and most parts. The cheapest. |
   | **Sphere Collider** | Balls and round ends. |
   | **Capsule Collider** | Handles, tubes, and grips. |
   | **Mesh Collider** with **Convex** checked | An odd shape the others do not fit. |

   A Mesh Collider with **Convex** unchecked, a Wheel Collider, and a Terrain Collider are errors. A collider with
   **Is Trigger** checked is left out, with a warning, as only a mount sensor's colliders are triggers.

4. Press the left arrow at the top left of the Hierarchy, and **Save** when Unity asks.

   The prefab closes with its colliders saved.

### Choose the surfaces

5. Click the **Mug** prefab in the Project window, and open the **Physics** group of its **TubeKit Item**.

   ![The Physics group of a TubeKit Item, with Default Surface and its search button marked 1](img/item-colliders-surfaces-physics.png)

6. Press the search button at the right end of **Default Surface** (1 in the picture).

   A list of the game's surfaces opens, each with its ID, such as `MildSteel_10mm`. Type in the box at its top to
   narrow it.

7. Choose a surface for the whole mug, and press Enter or click it.

   **Default Surface** holds its ID. Every collider of the item hits as this surface, unless it has a surface of its
   own.

8. For a part made of something else, double-click the prefab, select the part, press **Add Component**, and choose
   **TubeKit > TubeKit Surface**. Choose its **Surface** with its own search button.

   Every collider on that GameObject hits as this surface. A TubeKit Surface on a GameObject with no collider does
   nothing, and its inspector says so.

## Check it worked

- The Scene view draws a green outline around each part when you select it in the open prefab, close around the
  model.
- **Problems** has no line about colliders. **Test in Game** passes `PASS Mug: stays above the ground: ...` and
  `PASS Mug: comes to rest within 6 s: ...`.

## If it did not work

| You see | Do this |
| --- | --- |
| `The item has no colliders, so it falls through the floor and hands cannot find it. ...` | Add a collider to a part, as in step 3. |
| `... has a Mesh Collider that is not convex, which TubeKit cannot export. Turn on Convex, or use box, sphere, and capsule colliders.` | Check **Convex** on the Mesh Collider. |
| `The item's colliders are ... mm across, far smaller than a hand-held item. Check the model's units and the scale.` | The model is too small: see [A prop from your own model](item-prop-from-model.md#if-it-did-not-work). |
| The search button beside **Default Surface** is gray | The project has no game content list. Press **Refresh** in the TubeKit window's checklist, or type the ID. |

## Next

- [Grab points](item-grab-points.md): where the hand holds the mug.
- [Colliders and surfaces](../UNITY.md#colliders-and-surfaces) in TubeKit for Unity's manual.
