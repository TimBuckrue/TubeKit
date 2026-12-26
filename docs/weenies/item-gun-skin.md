<!-- kind: tutorial -->
# A gun skin

Your own paint on one of the game's guns, on every copy of it.

![A Glock 17 with the Red Stripe skin in the Indoor Range, a stripe of the author's own over the game's texture](img/item-gun-skin-in-game.jpg)

## What you will make

A skin for **Rail Kit** named **Red Stripe** on the game's Glock 17, `G17Gen3`. A skin is not a new item. The game's
gun stays the game's: its mesh, how it works, and where it is found. Your skin changes how it looks. With Rail Kit
installed, every Glock 17 has the stripe, the one from the VendO, the one found in the Facility, and the one a save
brings back.

Five things to know before you paint:

- Paint only your own parts, on a clear layer. In **Overlay** mode, the default, your texture is laid over the game's
  texture: where it is clear the game's texture shows, and where it is solid your paint does. Your mod then holds only
  your paint.
- Never save the game's texture into your skin. TubeKit refuses a Base Map that is mostly the game's own texture,
  because a mod may not ship the game's art.
- A skin is for one item, not for a texture. Some guns share their textures, such as G17Gen3, G22Gen3, and G31Gen3. A
  skin for `G17Gen3` changes the Glock 17 only. Add the others to **Items** to skin them too.
- Enemies' guns are other items. A skin of the player's Glock 17 does not show on an enemy's gun.
- The player chooses. With several skins of one gun installed, the player picks one, or **Default**, on the **Skins**
  page of the wrist menu's **RETUBED** tab.

## What you need

- [Make a Unity project for your mod](start-unity-project.md), done once. The project is open in Unity, and the
  TubeKit window shows **Rail Kit**.
- A paint program that works with layers and saves PNG files with transparency.
- The game closed.

## Steps

### Make the skin

1. Click an empty part of the Hierarchy, then choose **GameObject > TubeKit > Skin**.

   The folder `Assets > Rail Kit > Items` has a new prefab, **Skin**, selected. Its **TubeKit Skin** says **Items**
   `G17Gen3`, and its **Item Sheet** group says `No item sheet of G17Gen3 yet.` The TubeKit window lists it with
   `(skin)` after its name.

2. Set **ID** to `RedStripe` and **Name** to `Red Stripe`.

   ![The TubeKit Skin inspector of Red Stripe, with Read Item marked 1, the G17Gen3 line of Materials marked 2, and Write UV Layout marked 3](img/item-gun-skin-inspector.png)

### Read the gun from your game

3. Press **Read Item** (1 in the picture), then **Read Item** in the box that asks.

   The game starts on the desktop and closes again. The **Materials** list fills itself with the Glock 17's
   materials, each `unchanged`, and the **Preview** draws the gun. The item sheet is drawn from your own game, so it
   stays in `C:\RailKit\UserSettings\TubeKit\items`, on your PC, out of the mod.

4. Press **Write UV Layout** (3 in the picture).

   A File Explorer window opens on `C:\RailKit\UserSettings\TubeKit`, which holds a picture for each texture of the
   gun, such as `UV Layout G17Gen3 G17Gen3.png`: where each part of the gun lands on that texture, as black lines on a
   clear background, at the game's size.

### Paint

5. Open the layout in your paint program, add a new clear layer under the lines, and paint your stripe on it.

   The lines show where the slide, the frame, and the grip land. You may open the item sheet's picture of the game's
   texture, `G17Gen3.G17Gen3_BC.item.png` in `C:\RailKit\UserSettings\TubeKit\items`, as a guide layer while you
   paint.

6. Hide every layer but your own, and save your paint as a PNG with transparency in your project, such as
   `Assets\Rail Kit\Textures\Red Stripe.png`.

   Unity's Project window shows **Red Stripe** in `Assets > Rail Kit > Textures`. The guide layer and the lines are not
   in it.

7. In **Materials**, open the line of the material your paint is for, `G17Gen3` (2 in the picture), and drag your
   texture from the Project window onto its **Base Map**.

   The **Preview** draws the gun with your stripe laid over the game's texture. Drag in it to turn the gun. **Mode**
   stays **Overlay**. Leave the other materials unchanged: the game keeps them as they are.

### Test it

8. Close the game, if it runs, and press **Test in Game**.

   The test spawns a Glock 17, checks that its material draws your skin, and takes a picture of it.

## Check it worked

The Output has these lines among its checks:

```text
PASS no skin was left out of the package
PASS G17Gen3: spawns through the VendO's spawning
PASS G17Gen3: its material G17Gen3 draws the skin Red Stripe
```

The picture `items_G17Gen3_RedStripe` shows the gun with your stripe. In the game, every Glock 17 has it. The
**Skins** page of the wrist menu's **RETUBED** tab has a row **Glock 17** with **Default** and **Red Stripe**: **Default** puts the game's look back on
every Glock 17 at once.

## If it did not work

| You see | Do this |
| --- | --- |
| `No item sheet of G17Gen3 yet. Press Read Item, or run: python tubekit.py items --ids G17Gen3` | Do step 3 with the game closed. |
| `The Base Map of G17Gen3 is mostly the game's own texture where it is solid. A mod may not ship the game's art. Save only your own paint on a clear layer.` | Hide the guide layer and the game's texture, and save only your own paint, as in step 6. |
| `G17Gen3 has no material ... Its materials: ...` | The line names a material the gun does not have. Remove the line, or read the item again after a game update. |
| `The material ... of G17Gen3 has no base map, so a skin can only tint it. Keep only the Tint and the Normal Strength.` | Press **Keep only the Tint**. That material takes a color, never a texture. |
| The stripe lands in the wrong place | Paint on the layout of the texture you chose for that material: each texture has a picture of its own. |
| The gun keeps the game's look in the game | Open the **Skins** page on the wrist menu's **RETUBED** tab and choose **Red Stripe** for the Glock 17. |

[Unity says something is wrong](fix-unity-messages.md) has the other messages.

## Next

- [Use a game part in your item](item-game-part.md): a part of a game item, such as a slide, on an item of your own.
- [Skins](../UNITY.md#skins) in TubeKit for Unity's manual, [Skins](../ITEM_PACKAGE.md#skins) in the item package
  format, and [the item sheet format](../ITEM_SHEET.md), for every field and check.
