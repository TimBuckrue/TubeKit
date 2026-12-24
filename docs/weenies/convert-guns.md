<!-- kind: tutorial -->
# Converted guns

The rows of converted rounds, magazines, and guns, their templates, and Convert Again.

## What you will make

Your first-game pistol, its magazine, and its round, each made from one of the game's own as its template, lined up
with that template's sheet and converted again, ready to test. A converted gun looks like your model and works like
its template: the template gives the action, the trigger, recoil, and the effects. Your gun's own sounds replace the
template's where the template has a counterpart. The converter chooses each template and binds your gun's parts to the
template's. You check its choices here and change one when it is wrong.

The example is the first-game mod **OldPistol**, a pistol you made, with its magazine and its round.

## What you need

- [Open an H3VR mod in Unity](convert-h3vr-mod.md), done with your gun mod: the TubeKit window shows **Converted:**
  under its checklist.
- [How guns are made: templates](gun-templates.md), read: what a template is, and what its
  sheet shows.
- The game closed. Make Sheets starts it on the desktop.

## Steps

### Read the rows

1. Look at the part headed **Converted:** in the TubeKit window, under the checklist.

   ![The Converted part of the TubeKit window, with the heading and Hide marked 1, a row marked 2, the counts N bound, M not marked 3, the No sheet line and Make Sheets marked 4, and Hand Work and Convert Again marked 5](img/convert-guns-rows.png)

   The heading names the mod, such as `Converted: OldPistol` (1 in the picture). Under it, one row per converted
   round, magazine, and gun (2 in the picture): its ID, its kind (`round`, `magazine`, or `gun`), the template the
   converter chose, and a search button.

2. Point at a row's ID.

   Its tooltip says why the converter chose that template, and lists each part it bound, each part it did not, and
   what to check in the game. Click the ID to select the item's prefab.

3. Read the counts at the end of the gun's row (3 in the picture), such as `4 bound, 1 not`.

   `bound` counts your gun's parts that move as the template's parts of the same role: the slide, the trigger, the
   magazine release. `not` counts first-game parts with no part of the template. Those stay still on the frame, and
   the tooltip names them.

4. Read the lines under the rows.

   A line `Not converted:` names an item the converter left out, with the reason, such as a lever action, which the
   game has no gun of to build on.

   A pump gun, a bolt action, a break action, a derringer, a rolling block, or a revolver converts on a game gun of
   its kind of action. Its moving parts are drawn fixed to the frame at first: the hand work file says so for each,
   and names the parts to bind, such as the bolt and its handle. Bind them with a TubeKit Part, as the gun's page
   says: [How guns are made: templates](gun-templates.md) links the page of each kind. A single-action revolver
   converts on a game revolver, which fires double action.

### Choose another template

5. When a template is wrong for an item, press the search button at the end of its row, and choose another of the
   game's guns, magazines, or rounds.

   The row says `changed` in place of its counts. **Convert Again** uses the new template. You can also type an ID into
   the row's field.

### Line the models up with their templates

6. On the line `No sheet of` and the templates' IDs (4 in the picture), press **Make Sheets**.

   A box named **Make Sheets** says the game starts on the desktop for a minute or two to read those templates, and
   that the sheets stay in your project's UserSettings folder.

7. Press **Make Sheets** in the box, and wait until the game closes.

   The Output ends with the sheets made. A box named **Convert Again** asks: "The sheets are made. Convert OldPistol
   again, so its models line up with their templates?"

8. Press **Convert Again** in the box.

   The converter runs again with the sheets, and replaces the items in place: your scenes and the profile keep
   pointing at them. Changes you made by hand to these prefabs are replaced too, so convert again before you change
   them.

### Read the hand work, then test

9. Press **Hand Work** (5 in the picture).

   `HANDWORK.md` opens: for each item, what was bound, what was dropped, and what to check in the game. **Convert
   Again**, beside it, runs the conversion again at any time, with the rows' templates and the project's sheets.

   It also says what your gun took from the first game:

   - **Each part's motion.** A bound trigger, hammer, safety, selector, slide stop, or magazine release moves by the
     first game's own values where your gun gives them. Its TubeKit Part has **Own Motion** on with those values, see
     [Own Motion](gun-parts-and-points.md#own-motion). The file says for each part what it takes.
   - **The sounds.** Each of your gun's sounds that the template has a counterpart for, such as the shot, the slide,
     the hammer, the safety, and the magazine, plays in place of the template's, for this gun and its magazines only.
     They are lines in the profile's **Sound Replacements**, and converting again replaces those lines. They need the
     template's sheet. The file says which sound went where.
   - **The main grip and the well.** The hand sits where the template's hand sits on your grip, turned as the
     template's is, and a magazine starts into the well along your model's own grip.

10. Close the game, if it runs, and press **Test in Game**.

    The test loads, fires, and checks each gun, magazine, and round, as for a gun you made in Unity.

11. When the rows are no longer needed, press **Hide**, at the end of the heading.

    The rows go. The next import of a first-game mod shows its own.

## Check it worked

- The rows show your templates, with no `changed` left after **Convert Again**, and the `No sheet of` line is gone.
- The test's Output passes the gun's shots: three pulls fire three shots out of the muzzle.
- In the game, check what the hand work file lists: the hand holds the gun at its grip, a magazine goes in along your
  model's well, and each bound part moves.

What does not carry over: recoil tuning, which is the template's, sounds the template has no counterpart for, fire
modes the template does not have, and behavior of the first game's script libraries.

## If it did not work

| You see | Do this |
| --- | --- |
| The **Converted:** part is gone | It shows after an import of a mod with rounds, magazines, or guns, until **Hide**. Import the mod again to see it. |
| `The mod is no longer at ... Import it again with TubeKit > Import > H3VR Mod.` after **Convert Again** | The mod's file or folder moved. Import it again from its new place. |
| `Not converted:` with a lever action, a falling block, an air gun, or a launcher | The game has no gun of that action that TubeKit builds on. See [Not yet](not-yet.md). |
| A converted bolt, barrel, block, or cylinder does not move in the game | The converter leaves the moving parts of these kinds unbound. Add a TubeKit Part to each, with its **Role**, as [Parts and points](gun-parts-and-points.md) lists them. |

## Next

- [Parts and points](gun-parts-and-points.md): the TubeKit Parts and Points the converter set,
  which you can change.
- [Shape the hand on a gun](hand-shape-gun.md): the hands on your converted grip.
- [Rounds, magazines, and guns](../PORTING_H3VR.md#rounds-magazines-and-guns) in the porting guide: every choice the
  converter makes, and [The conversion rows](../UNITY.md#importing-an-h3vr-mod) in TubeKit for Unity's manual.
