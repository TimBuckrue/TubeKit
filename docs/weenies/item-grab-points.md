<!-- kind: tutorial -->
# Grab points

Where hands hold the item, copied from a game item's hold.

This page is for props and attachments. A gun, a magazine, or a round made from a template keeps the template's grab
points: see [Shape the hand on a gun](hand-shape-gun.md). A TubeKit Grab Point on one of them is left out, and its
inspector says so at once. Press **Replace With Hand Shapes** there to shape the hand on one of the template's grips. On
a gun, **Replace With Fore Grip Point** or **Replace With Main Grip Point** moves that grip to the grab point's place
instead. A glove skin has no grab points: press **Remove Grab Point**.

![The inspector of a TubeKit Grab Point on the pistol: the box that says the gun keeps the template's grab points marked 1, Replace With Hand Shapes marked 2, and Replace With Fore Grip Point marked 3](img/hand-shape-gun-grab-point.png)

## What you will make

A grab point on the handle of the mug of [A prop from your own model](item-prop-from-model.md). A hand that reaches
for the mug then closes on the handle in the hold of a game item, instead of anywhere it touches. TubeKit never makes a
hold from nothing: each grab point copies how the hand sits on a grab point of one of the game's items. You choose a
game item whose hold looks right, then place and turn the point as that item has its own.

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

   ![The TubeKit Grab Point inspector of the mug's Grip, with Copy From and its search button marked 1, Copy Point marked 2, Shape marked 3, and the game's grab point with Copy and Turn as the Game's marked 4](img/item-grab-points-inspector.png)

3. Press the search button beside **Copy From** (1 in the picture), type `Mug`, and choose `LootItem_CoffeeMug`.

   **Copy From** holds `LootItem_CoffeeMug`, the game's coffee mug: a hand with its fingers through a mug's handle. The
   line in **Problems** goes.

4. Leave **Copy Point** (2 in the picture) empty.

   Empty copies the game item's first grab point. A game item with several, such as a gun's main grip and its fore
   grip, takes the name of the one you want here.

5. Leave **Shape** (3 in the picture) on **Point**.

   A **Point** is one place to hold. An **Edge** is a line along the grab point's blue z axis, **Edge Length** long,
   that the hand can take anywhere on, as on a long handle or a rod.

### Place it

6. With **Grip** selected, set its **Position** to `-0.05`, `0`, `0`, the middle of the handle's outer side.

   The Prop starter put the mug's root at the middle of the model, so the handle's outer side is 5 cm to its -x side,
   at the root's height. For a mug of your own, put the point in the middle of the handle's outer side the same way,
   with the handle on the mug's -x side, as on this one.

7. Under the fields, the inspector says `No hand sheet of LootItem_CoffeeMug yet. Read Hands reads it.` Close the game,
   if it runs, press **Read Hands** beside the line, and wait until the game closes. Then press **Turn as the Game's**
   (4 in the picture of step 2).

   The game's coffee mug turns its grip so the fingers go through the handle. **Copy From** copies the hold but not the
   turn, so the button turns **Grip** as the game turns its own. The line above it gives the game's place and turn,
   and **Copy** copies them. Once **Grip** is turned as the game's, the button is grayed out, as in the picture. To see the hand on the handle in Unity, press **Shape Hands** on the grab point, as
   [Shape the hand on a prop](hand-shape-prop.md) shows.

   ![The Scene view on the mug with its Grip selected, the pink rings of the grab point marked 1, and its name marked 2](img/item-grab-points-scene.png)

   The Scene view draws the grab point as two pink rings (1 in the picture), a short pink line along its z axis, and its
   name (2 in the picture). The hand sits at the rings and turns with them.

8. Click the **Mug** root in the Hierarchy, open the **Grab** group, and check **Show Hand Size**.

   A sphere of 9 cm, the size of a hand, is drawn at each grab point. Use it to see that a hand fits where you put it.

9. Press the left arrow at the top left of the Hierarchy, and **Save** when Unity asks.

### See the hold

10. Build and install the mod, and pick up the mug in the game with a headset.

    The hand closes on the handle in the coffee mug's hold, its fingers through the handle. To shape the fingers
    themselves, see [Shape the hand on a prop](hand-shape-prop.md).

## Check it worked

- **Problems** has no line about **Grip**.
- In the game, a hand that reaches for the mug takes it by the handle, wherever it touched the mug.

## If it did not work

| You see | Do this |
| --- | --- |
| `The grab point Grip copies no game item. Set Copy From to a game item's ID, such as Laser_Nstar.` | Do step 3. |
| The hand sits off the handle, or closes on the side of the mug | Set the **Position** of **Grip** as in step 6, and press **Turn as the Game's** as in step 7. **Copy From** copies the hold, not the turn. |
| `A grab point's GameObject holds nothing else. Move its mesh, colliders, light, and children to another GameObject.` | A grab point is an empty child. Move what is on it, or under it, to another child of the item. |
| `The grab point Grip has a scale of .... A grab point's scale must be 1.` | Press **Set the scale to 1** on the line. |
| `The item is not grabbable, so its grab points are left out. Turn on Grabbable, or remove them.` | Check **Grabbable** in the **Grab** group of TubeKit Item. |
| `A gun keeps the template's grab points, so the TubeKit Grab Point ... is left out.` | The item is a gun, a magazine, or a round. Press **Replace With Hand Shapes** on the line, and shape the hand as [Shape the hand on a gun](hand-shape-gun.md) does. |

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
