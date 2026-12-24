<!-- kind: tutorial -->
# Your first pistol

A pistol of your own look that fires in the game.

![The Rail Kit pistol held still in the Indoor Range after Test in Game fired it, seen from its right side](img/gun-first-pistol-fired.jpg)

## What you will make

A pistol for **Rail Kit**, made on the game's G17, its template. The G17 does the work: its action, trigger, feed,
recoil, sounds, and the hands' hold. You bring the look and a few numbers. The pistol takes the G17's magazines and
rounds, and the VendO lists it beside the G17. It sounds as the G17: [A sound for one gun only](sound-one-gun.md) gives it
a shot of its own.

This page uses the shapes the Pistol starter makes. With a model of your own, the steps are the same: section
[Your own model](#your-own-model) says what changes.

## What you need

- [Your first mod, start to finish](start-first-mod.md), done once. The project is open in Unity, and the TubeKit
  window shows **Rail Kit**.
- [How guns are made: templates](gun-templates.md), read: what a template is, and what its sheet shows.
- The game closed. **Make Sheets** and **Test in Game** start it on the desktop.

## Steps

### Make the pistol

1. Click an empty part of the Hierarchy, below its last line.

   Nothing is selected.

2. Choose **GameObject > TubeKit > Pistol** in Unity's menu.

   A pistol of gray and dark boxes appears in the Scene view. The folder `Assets > Rail Kit > Items` has a new prefab,
   **Pistol**, selected, and the TubeKit window lists `Pistol   Pistol` under **Items**. The Inspector shows **TubeKit
   Item** and **TubeKit Firearm**.

3. Look at **TubeKit Firearm**.

   **Template** says `G17Gen3`. The search button at its end lists the game's guns that can be a template. **Parts and
   Points**, under the numbers, lists what the starter set up: `Frame: frame`, `Slide: slide`, and `Muzzle: muzzle
   point`. Click a line to select that part. The **Template Sheet** group, at the end, says `No sheet of G17Gen3 in this
   project.`

### Read the template

4. Press **Make Sheets** in the **Template Sheet** group.

   A box named **Make Sheets** says the game starts on the desktop for a minute or two to read G17Gen3, and that the
   sheets stay in your project's UserSettings folder.

5. Press **Make Sheets** in the box, and wait until the game closes.

   The TubeKit window's Output ends like this:

   ```text
   1 sheet in C:\RailKit\UserSettings\TubeKit\templates: G17Gen3.md. They describe your own game: keep them on your PC.
   ```

   ![The top of the TubeKit Firearm inspector of the pistol after Make Sheets: Template with its search button marked 1, and Mass with the G17's own number marked 2](img/gun-first-pistol-firearm.png)

   **TubeKit Firearm** now shows the G17's own numbers beside each value left off, such as `template's: 0.625 kg` for
   **Mass** (2 in the picture). **Template** (1 in the picture) is unchanged.

   ![The end of the pistol's TubeKit Firearm inspector: Parts and Points naming the G17Gen3's parts marked 1, and the Template Sheet group with the game build and Make Sheets marked 2](img/gun-first-pistol-sheet.png)

   At the end of the inspector, each part's line in **Parts and Points** (1 in the picture) names, in brackets, the
   part of the G17 it stands for, such as `Slide: slide (G17Gen3_Slide)`. The **Template Sheet** group (2 in the
   picture) says the game build and the date it was read.

6. Double-click the **Pistol** prefab in the Project window.

   The prefab opens on its own in the Scene view. The G17 is drawn behind your boxes as wire boxes.

   ![The Scene view on the pistol with the G17Gen3 drawn behind it: a green box marked 1 where the pistol's slide replaces the template's, a gray box marked 2 where a part of the template is hidden, and the Muzzle point's axes marked 3](img/gun-templates-sheet-in-scene.png)

7. Look at the colors.

   Green (1 in the picture) is a part of the G17 that a part of yours replaces. Gray (2 in the picture) is a part of
   the G17 that the game hides: **Hide Template** is on **All**, the starter's choice, so every part of the G17 is
   hidden and only your model is drawn. The axes named `muzzle` (3 in the picture) are where the shots leave.

### The moving parts

8. In the Hierarchy, click **Slide**, under **Pistol**.

   ![The TubeKit Part inspector of the pistol's Slide: Role marked 1, and the line that names the template's part marked 2](img/gun-first-pistol-part.png)

   Its **TubeKit Part** says **Role** **Slide** (1 in the picture), and a line under it names the G17's slide it stands
   for (2 in the picture). In the game, your slide moves as the G17's moves. A part without a TubeKit Part, such as
   **Grip**, stays fixed to the frame.

9. Press the left arrow at the top of the Hierarchy.

   The prefab closes, and the Scene view shows the scene again.

### Set the numbers and the VendO entry

10. Click the **Pistol** prefab in the Project window. On **TubeKit Firearm**, turn on the switch before **Mass**, and
    set it to `0.7`.

    The pistol weighs 0.7 kg. Each value left off keeps the G17's.

11. On **TubeKit Item**, open the **VendO** group. Press **+** under **Folders**. On the new line, choose **Item's
    folder** in the list at its start, then type `G17Gen3` in the field beside it and press Enter.

    The line under the list says the pistol is listed in the folder of the G17, in sandbox levels. The search button at
    the end of the line lists the game's items, if you prefer to pick the G17 there.

12. Press **Check** in the TubeKit window.

    The Output says `Check: no errors or warnings.`

### Test it

13. Close the game, if it runs, and press **Test in Game** in the TubeKit window.

    The game starts in a window on the desktop, without sound. It spawns the pistol, fills a G17 magazine, seats it,
    and fires the pistol, held still in front of the player. The test takes a few minutes.

14. Wait until the line under the buttons says `Test`, the date and time, and the counts.

    Every check passes. The pictures of your items show under the line. `items_Pistol_fired` is the pistol after its
    shots: the slide is where your model puts it.

15. Choose **Build and Install** with the arrow beside the big button, and press it.

    The Output ends with `Done.`, and the pistol is in your installed mod.

### Your own model

A model of your own goes into the pistol the same way, with these changes.

- Put your model's parts under the pistol's root, in the G17's frame: the grip over the G17's grip, the well over its
  well, the bore on its bore. Never move or turn the root. The wire boxes show where the G17's parts are, and
  `UserSettings\TubeKit\templates\G17Gen3.md` lists them in numbers.
- Delete the starter's boxes your model replaces.
- On the part of yours that is the slide, choose **Add Component > TubeKit > TubeKit Part** in the Inspector, and set
  **Role** to **Slide**. The same for the frame (**Frame**), the trigger (**Trigger**), and any other part that moves.
  [Parts and points](gun-parts-and-points.md) lists every role.
- Move **Muzzle** to the end of your bore, its blue z axis along the bore. Its inspector says how far it is from the
  G17's muzzle.
- Put a Box, Sphere, or Capsule Collider on your parts. With **Colliders** on **Auto**, they replace the G17's, each
  moving with the part it is on.

## Check it worked

The Output lists every check with `PASS` before it. These are the pistol's, each followed by what the test measured:

```text
PASS Pistol: spawns through the VendO's spawning, made from G17Gen3
PASS Pistol: its kind of action can be read
PASS Pistol: a magazine it takes and a round that magazine holds
PASS Pistol: three pulls fire three shots out of the muzzle
PASS Pistol: three cases come out
PASS Pistol: it stays where it was while firing (5 mm at most)
```

Between them are the checks of the feed, of each muzzle device the VendO lists with the G17, and of the picture.

In the game, in a sandbox level such as the Indoor Range, SPAWNR lists the pistol beside the game's G17.

![SPAWNR open on the Rail Kit pistol's page in the Indoor Range, with the page marked 1 and Spawn marked 2](img/gun-first-pistol-page.jpg)

## If it did not work

| You see | Do this |
| --- | --- |
| `Pistol: three pulls fire three shots out of the muzzle` fails | Look at `items_Pistol_fired`. Move **Muzzle** to the end of the bore, its z axis along it, and keep the root where the starter put it. |
| A warning `... is bound to the slide, which the template ... does not have, so it is drawn on the frame.` | The template has no part of that role. Choose another **Role**, or **Object Name** and one of the template's parts in its list. |
| **Make Sheets** is gray | TubeKit's tools are not found. Choose the RETUBED folder in the TubeKit window's checklist. See [Make a Unity project for your mod](start-unity-project.md). |

[The test failed](fix-test-failed.md) explains every FAIL line.

## Next

- [A magazine](gun-magazine.md) and [A round](gun-round.md): your own magazine and round for the pistol.
- [Shape the hand on a gun](hand-shape-gun.md): the grip and the trigger finger on your model.
- [A gun](../UNITY.md#a-gun) in TubeKit for Unity's manual: every field of TubeKit Firearm.
