<!-- kind: tutorial -->
# Grab points

Where hands hold the item, copied from a game item's hold.

## What you will make

A grab point on the handle of the mug of [A prop from your own model](item-prop-from-model.md). A hand that reaches
for the mug then closes on the handle in the hold of a game item, instead of anywhere it touches. TubeKit never makes a
hold from nothing: each grab point copies how the hand sits on a grab point of one of the game's items. You choose a
game item whose hold looks right, and place the point where the hand goes.

## What you need

- [Colliders and surfaces](item-colliders-surfaces.md), done: the mug has a collider on its handle, so a hand finds
  it there.
- A game content list in your project, for the search button.

## Steps

### Add the grab point

1. Click the **Mug** prefab in `Assets > Rail Kit > Items`, and press **Add Grab Point** under the groups of its
   **TubeKit Item**.

   A child named **Grip** is added at the middle of the mug, with a **TubeKit Grab Point**. **Problems** says
   `The grab point Grip copies no game item. Set Copy From to a game item's ID, such as Laser_Nstar.`

   On an attachment, **Add Grab Point** fills in **Copy From** with `Laser_Nstar`, the game's N-Star laser, whose
   hold suits a small item on a rail.

2. Double-click the **Mug** prefab, and click **Grip** in the Hierarchy.

   The Inspector shows **TubeKit Grab Point**.

   ![The TubeKit Grab Point inspector of the mug's Grip, with Copy From and its search button marked 1, Copy Point marked 2, and Shape marked 3](img/item-grab-points-inspector.png)

3. Press the search button beside **Copy From** (1 in the picture), type `Foregrip`, and choose
   `Foregrip_KVertForegrip`.

   **Copy From** holds `Foregrip_KVertForegrip`, the game's vertical foregrip: a hand closed around an upright post,
   as around a mug's handle. The line in **Problems** goes.

4. Leave **Copy Point** (2 in the picture) empty.

   Empty copies the game item's first grab point. A game item with several, such as a gun's main grip and its fore
   grip, takes the name of the one you want here.

5. Leave **Shape** (3 in the picture) on **Point**.

   A **Point** is one place to hold. An **Edge** is a line along the grab point's blue z axis, **Edge Length** long,
   that the hand can take anywhere on, as on a long handle or a rod.

### Place it

6. With **Grip** selected, drag the arrows of the move handle in the Scene view until the grab point sits in the
   middle of the handle.

   ![The Scene view on the mug with its Grip selected, the pink rings of the grab point marked 1, and its name marked 2](img/item-grab-points-scene.png)

   The Scene view draws the grab point as two pink rings (1 in the picture), a short pink line along its z axis, and its
   name (2 in the picture). The hand sits at the rings, turned as the game item's hold is turned on its own grab point.

7. Click the **Mug** root in the Hierarchy, open the **Grab** group, and check **Show Hand Size**.

   A sphere of 9 cm, the size of a hand, is drawn at each grab point. Use it to see that a hand fits where you put it.

8. Press the left arrow at the top left of the Hierarchy, and **Save** when Unity asks.

### See the hold

9. Build and install the mod, and pick up the mug in the game with a headset.

   The hand closes on the handle in the foregrip's hold. Turn **Grip** with Unity's rotate tool when the hand sits at
   the wrong angle, build again, and look again. To shape the fingers themselves, see
   [Shape the hand on a prop](hand-shape-prop.md).

## Check it worked

- **Problems** has no line about **Grip**.
- In the game, a hand that reaches for the mug takes it by the handle, wherever it touched the mug.

## If it did not work

| You see | Do this |
| --- | --- |
| `The grab point Grip copies no game item. Set Copy From to a game item's ID, such as Laser_Nstar.` | Do step 3. |
| `A grab point's GameObject holds nothing else. Move its mesh, colliders, light, and children to another GameObject.` | A grab point is an empty child. Move what is on it, or under it, to another child of the item. |
| `The grab point Grip has a scale of .... A grab point's scale must be 1.` | Press **Set the scale to 1** on the line. |
| `The item is not grabbable, so its grab points are left out. Turn on Grabbable, or remove them.` | Check **Grabbable** in the **Grab** group of TubeKit Item. |

## The other fields

| Field | What it is |
| --- | --- |
| **Point Name** | The grab point's own name, unique in the item. Empty: the GameObject's name. |
| **Slide** | The hand slides along an edge as it holds. |
| **Near Only** | Only a hand close to the item takes it here, not a distance grab. |
| **Hands** | **Both**, **Left**, or **Right**: which hands may hold it here. |
| **Copies Around** | Copies of the grab point turned about **Copies Axis**, up to 64: a hold all around a round handle. |

## Next

- [Shape the hand on a prop](hand-shape-prop.md): fingers that close around your own grip.
- [Grab points](../UNITY.md#grab-points) in TubeKit for Unity's manual.
