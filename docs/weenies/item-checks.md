<!-- kind: tutorial -->
# Checks and how to fix them

What the Problems list says, and the buttons that fix it for you.

## What you will make

A mistake made on purpose, the crate without its ID, found by TubeKit's checks and fixed with one button. On the way,
where the checks speak, what errors, warnings, and notes mean, and the **Check** button that runs the game's own
reader on your items before you build.

## What you need

- [Your first mod, start to finish](start-first-mod.md), done: the **Crate** prefab in `Assets > Rail Kit > Items`.
- The TubeKit window open, with **TubeKit > TubeKit Window**.

## Steps

### Make a mistake

1. Click the **Crate** prefab in the Project window, select the text of its **ID** in the **Identity** group, delete
   it, and press Enter.

   The ID is empty. A button **Set from name** shows beside it.

2. Look at the TubeKit window.

   ![The TubeKit window on Rail Kit, with the crate's row in Items marked 1, the error in Problems marked 2, and its fix button Make an ID from the name marked 3](img/item-checks-problems.png)

   The crate's row under **Items** (1 in the picture) reads `(no ID)   Crate`, with a red mark before it. **Problems**
   has a line with a red mark (2 in the picture):

   ```text
   The item has no ID. Set one with letters, digits, and underscores, and keep it between releases.
   ```

   The same line shows at the bottom of the crate's inspector.

### Read the list

3. Click the line in **Problems**.

   Unity selects what the line is about, here the crate's prefab. Each line names fields as the inspector shows them.

4. Look at the marks before the lines.

   | Mark | Kind | What it does |
   | --- | --- | --- |
   | Unity's red error sign | Error | Stops **Build**, **Build and Install**, **Make Zip**, and **Test in Game**. The Output says how many. |
   | Unity's yellow warning sign | Warning | Asks once, in a box with **Continue** and **Cancel**, before a step goes on. |
   | Unity's info sign, an **i** | Note | For your information: something TubeKit leaves out, or does in its own way. |

   Errors come first, then warnings, then notes. With notes only, the heading says **Notes**. Click an item's row under
   **Items** to see only its lines: the heading names it, and **Show All** goes back to every item.

### Fix it

5. Press **Make an ID from the name** (3 in the picture), at the right of the line.

   The crate's ID is `Crate` again, made from its display name, and the line goes. The row under **Items** has its
   green mark back.

   Every fix button an item's line can have:

   | Button | What it does |
   | --- | --- |
   | **Make an ID from the name** | Fills an empty **ID** from the display name. |
   | **Fix the ID** | Drops spaces, hyphens, and dots from the ID, and turns any other character it may not hold into `_`. |
   | **Use the GameObject's name** | Fills an empty **Display Name**. |
   | **Move the scale into the children** | Sets the root's scale to 1 and scales its children instead. |
   | **Make names unique** | Renames the parts that share a name. |
   | **Set the scale to 1** | On a grab point with another scale. |
   | **Add Grab Point** | On an item with a laser and no grab point. |
   | **Align With Rail** | Turns a laser or a sight to the attach point's z axis. |
   | **Declare Mount Type** | Adds a mount type the item names to the profile's **Mount Types**. |
   | **Turn on Listed** | For an item sold in the Hub that the VendO does not list. |
   | **Turn on the three prices** | For a prop or an attachment sold in the Hub with no price. |
   | **Set it to 0**, **Lower it to 30000** | A price outside its range. |
   | **Clear Grip** | On hand shapes of a prop or an attachment that name a grab point of a template. |
   | **Set Grip to ...** | On hand shapes whose **Grip** was changed with the poses of another grip still on them: sets it back. |
   | **Set ... to As the template** | On a row of **Hands** for a control the template does not have. |
   | **Turn Own Motion off** | On a TubeKit Part whose role takes no own motion. |
   | **Turn Pivot off** | On a TubeKit Part that the Action point places, such as the slide, where Pivot is ignored. |
   | **Turn Slide Travel off** | On a gun whose template has no slide travel to draw. |
   | **Move the model onto the template's round** | On a round whose model is off the template's live round. |
   | **Read Item** | On a skin or a game part whose game item has no item sheet in the project yet. |
   | **Keep only the Tint**, **Remove the Packed Map**, **Import as a normal map**, **Turn off sRGB** | On a skin's or a glove's maps. |
   | **Set TubeKit Version to ...** | When a feature the mod uses needs a newer TubeKit than the profile's **TubeKit Version**. |
   | **Replace With Hand Shapes**, **Replace With Fore Grip Point** | On a TubeKit Grab Point of a gun, a magazine, or a round, which keeps the template's grab points. |
   | **Remove Grab Point** | On a TubeKit Grab Point of a glove skin. |
   | **Apply to Prefab**, **Revert** | A copy of the item in the scene has changes its prefab does not have: keep them, or drop them. |

### Check with the game's reader

6. Press **Check** under the big button of the TubeKit window.

   The Output ends with a count, such as `Check: no errors or warnings.` **Check** runs every check, then makes your
   item package in memory and reads it with TubeKit's own reader, the one the game uses. It writes nothing.

7. Read the lines **Check** added to **Problems**, if any.

   The game's reader's lines start with one of these:

   | Start | Means |
   | --- | --- |
   | `The game cannot read the package.` | The whole mod would be unavailable in the game. Fix this first. |
   | `The game skips this item.` | The game would leave this item out. The rest of the line says why. |
   | `The game's check:` | A warning the game would write in its log. |

   To check only the items you selected in the Project window, choose **TubeKit > Check Selected Item** instead. The
   result shows in the TubeKit window.

## Check it worked

- **Problems** is gone from the TubeKit window, or shows only notes.
- The Output's last **Check** line says `Check: no errors or warnings.`

## If it did not work

| You see | Do this |
| --- | --- |
| A line has no button | Do what the line says by hand. [Unity says something is wrong](fix-unity-messages.md#an-item) has the common ones. |
| `The scene copy of Crate has changes its prefab does not have. Only the prefab goes into the mod.` | You changed the blue copy in the Hierarchy, not the prefab. Press **Apply to Prefab** to keep the change, or **Revert** to drop it. |
| A box with **Continue** and **Cancel** at every build | Fix the warnings in **Problems**. Each step asks while there are any. |

## Next

- [Unity says something is wrong](fix-unity-messages.md): every message, and what to do.
- [Checks](../UNITY.md#checks) in TubeKit for Unity's manual.
