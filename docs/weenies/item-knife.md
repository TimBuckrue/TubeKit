<!-- kind: tutorial -->
# A knife

A knife of your own look that cuts, stabs, and throws as the game's kitchen knife does.

![The Rail Kit knife in the Indoor Range, its handle and its blade plain boxes on the game's KitchenKnife](img/item-knife-in-game.jpg)

## What you will make

A knife for **Rail Kit**, made on the game's `KitchenKnife`. The kitchen knife does the work: how it is held, how it
cuts and stabs, how it flies when thrown, and its sounds. You make the look. The same works for an axe, a hammer, a
crowbar, a pipe wrench, a nightstick, or brass knuckles: choose another template.

## What you need

- [Your first mod](start-first-mod.md), done once: this page does not explain the TubeKit window or Build and Install.
- TubeKit 1.4.0 or newer, installed on RETUBED's Mods page.
- The game closed.

## Steps

### Make the knife

1. Click an empty part of the Hierarchy, then choose **GameObject > TubeKit > Knife**.

   A new prefab appears in `Assets > Rail Kit > Items`, named **Knife**. It has a handle and a blade of shapes on the
   kitchen knife, and it works in the game as it is.

2. Press **Make Sheets** in the **Template Sheet** group at the end of **TubeKit Melee**, then **Make Sheets** in the
   box, and wait until the game closes.

   The Output's last line names `KitchenKnife.md` among the sheets it wrote.

   ![The TubeKit Melee inspector of the knife: Template on KitchenKnife marked 1](img/item-knife-inspector.png)

   **Template** says `KitchenKnife` (1 in the picture). Every value under it is off, so each is the template's.

### Give it your look

3. Double-click the **Knife** prefab and look at the Scene view.

   ![The Scene view on the knife's prefab: the template's blade as an arrow, marked 1, along the knife's own blade](img/item-knife-scene.png)

   The arrow (1 in the picture) is the template's blade: it cuts from the arrow's start, along it, for its length. The
   knife's **Blade** sits on it.

4. Put your handle's model under **Knife** in place of **Handle**, and your blade's model under **Blade** in place of
   **BladeShape**. Give each a collider, as the shapes have.

   Keep the blade's edge along the arrow. A blade longer than the template's cuts only as far as the template's, unless
   you turn on **Length** on **Blade**'s **TubeKit Blade** and set how far it reaches.

### Finish and test

5. Press **Check** in the TubeKit window.

   The Output says `Check: no errors or warnings.`

6. Close the game, if it runs, and press **Test in Game**.

7. Choose **Build and Install** with the arrow beside the big button, and press it.

   The Output ends with `Done.`

## Check it worked

The Output has these lines among its checks, each followed by what the test measured:

```text
PASS Knife: spawns through the VendO's spawning, made from KitchenKnife
PASS Knife: stays above the ground
PASS Knife: comes to rest within 6 s
PASS Knife: its picture is not black
PASS Knife: is a melee weapon with its blades
```

The picture `items_Knife` shows the knife at rest as the game draws it. In the headset, take it from the VendO, cut a
Sosig with it, and throw it point first.

## If it did not work

| You see | Do this |
| --- | --- |
| `Blade needs Colliders From This Node: ...` | Press the fix's button, or turn on **Colliders From This Node** on **Blade**'s **TubeKit Blade**. The knife takes its colliders from your models, so the blade cuts with the colliders under **Blade**. |
| `The template ... cannot be a melee weapon's template: ...` | The enemies' weapons and the bayonets are not templates. Choose another melee item with the search button beside **Template**. |
| The blade does not cut where your model's edge is | Move your blade's model so its edge runs along the arrow, or move **Blade** to your edge and turn on **Length**. |

## Next

- [A melee weapon](../ITEM_PACKAGE.md#a-melee-weapon) in the format page: every field, and what a template refuses.
- [Hand shapes on a gun](hand-shape-gun.md): the same works on a knife's grab point, and it is how brass knuckles are held.
