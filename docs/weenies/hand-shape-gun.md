<!-- kind: tutorial -->
# Shape the hand on a gun

The grip, the trigger finger, and both hands.

![The Scene view from the sample pistol's left side, with the game's bare right hand closed on its grip](img/hand-shape-gun-scene.png)

## What you will make

The hands on your pistol's main grip: the grip closed tighter around your model, the trigger finger's press shaped
on your own trigger, and the left hand mirrored from the right. A gun's grip has states, hand shapes the game blends
in as the player touches the trigger, presses it, or holds the gun with two hands. A state follows your grip by
itself, so one change to the grip carries through all of them, and you shape a state of its own only where it needs
it.

> **How hands work on a gun.** A gun's grips come from its template, and it cannot take new ones. Each grip gets one
> hands object, a TubeKit Hand Shapes, and its main shape and states live inside it. A TubeKit Point with Role
> **Main Grip** or **Fore Grip** moves a grip to another place. TubeKit Grab Point is for props and attachments only:
> on a gun it is left out.

![The inspector of a TubeKit Grab Point on the pistol: the box that says the gun keeps the template's grab points marked 1, Replace With Hand Shapes marked 2, and Replace With Fore Grip Point marked 3](img/hand-shape-gun-grab-point.png)

A TubeKit Grab Point put on a gun says so at the top of its inspector (1 in the picture). **Replace With Hand Shapes**
(2 in the picture) puts hand shapes in its place, and **Replace With Fore Grip Point** (3 in the picture) moves the fore
grip there instead.

## What you need

- [Your first pistol](gun-first-pistol.md), built: the pistol `Pistol` of **Rail Kit**, made
  from the game's `G17Gen3`. A gun of your own with another template works the same.
- [Read the hands from your game](hand-read-hands.md), done once.
- [Shape the hand on a prop](hand-shape-prop.md), for the sliders, **Wrap**, and the handles. This page uses them
  again.
- The game closed, for the test at the end.

## Steps

### Add the hand shapes

1. In the Project window, double-click the **Pistol** prefab in `Assets > Rail Kit > Items`, then click **Pistol** at
   the top of the Hierarchy.

   The Inspector shows the pistol's components, among them **TubeKit Firearm**.

2. Press **Shape Hands** at the end of **TubeKit Firearm**. The same is in the menu of its header, the bar with its
   name, on a right-click.

   A new child, **Hands MainGrip**, appears under **Pistol** in the Hierarchy and is selected. It holds a TubeKit
   Hand Shapes for the template's main grip. Where the child sits does not matter: the hand is drawn where the
   G17Gen3's grip is, moved with your pistol's TubeKit Points.

3. When the inspector says `No hand sheet of G17Gen3 in this project.`, press **Read Hands**, then **Read Hands** in
   the box, and wait until the game closes.

   The G17Gen3's grips are read into the hand sheet. The Scene view draws the right hand on your grip as the game
   holds the G17Gen3: the fingers closed around the grip and the index finger along the frame. Look from the pistol's
   left side to see the curled fingertips. From the right side, the bare hand's long fingers hide the curl.

   ![The TubeKit Hand Shapes inspector of Hands MainGrip, with Grip marked 1, Main marked 2, TRIGGER_PRESS and its slider marked 3, the state's mark marked 4, the Own or Reset button marked 5, Add Another Grip marked 6, Same as Main marked 7, and the options buttons marked 8](img/hand-shape-gun-shapes.png)

4. Look at **Grip** (1 in the picture).

   It says `_MainGrip (main grip)`. Its list holds every grab point of the G17Gen3, the main grip marked. Leave it on
   the main grip.

### Shape the main grip

5. With **Main** marked (2 in the picture), set **Model** to **Bare Hand**, and press **Wrap** at the end of the
   **Middle**, **Ring**, and **Little** rows.

   Each of those fingers closes until it touches your grip. A finger that touches your model already stays as it
   is. On a gun, **Wrap** touches only your own parts: the G17Gen3's model is not in your project.

6. Drag the yellow dot on the thumb's tip to where the thumb rests, and use the blue square on the wrist to move the
   hand on the grip until it sits right.

   The handles work as on a prop. **Changes**, at the bottom, now names the main shape's right hand.

7. When you let go of the blue square's handle, read the window named **Moving the hand**.

   The hand has one place on a grip, so moving it changes every pose of that grip, the states too. Tick
   `I understand that moving the hand changes every pose` and press **OK** to keep the move, or press **Undo** to take
   it back. Tick **Do not remind me again in this project** as well, and the window no longer comes. Set the hand's
   place once on **Main**, then change only the fingers.

   A hand moved far, 2 cm or more, or turned 20 degrees or more, gets a line under **Main**, such as
   `The right hand is moved 30 cm off its grip.` The game holds the gun at the grip, not at the hand, so in the headset
   that hand would float off the player's own. Press **Move Grip to Hand** beside the line. It moves the grip to the
   hand, with a TubeKit Point of **Role** **Main Grip** or **Fore Grip**, and the hand stays where it is drawn. Press
   it for the right hand, and step 14 mirrors the left hand to it. On a rifle whose fore grip is far from the M4A1's, as
   on a bullpup, this puts the fore grip under your hand.

### The states

8. Look at the lines under **Main**.

   Each state of the grip has a line: its name, such as `TRIGGER_PRESS` (3 in the picture), a slider, and a mark (4 in
   the picture). The marks say **follows**: each state takes the main shape's changes, so your grip carries through
   the trigger, the safety, and every other state.

9. Drag the slider of `TRIGGER_PRESS` to the right end.

   The Scene view shows the hand as the game mixes it with the trigger pressed: your grip, with the index finger on
   the G17Gen3's trigger press, and your trigger drawn pulled as far as the slider. The slider only previews. In the
   game, the gun sets each state from the controller.

10. Click the name `TRIGGER_PRESS` to mark it.

    A line says `TRIGGER_PRESS moves the index finger.` Only the index finger has handles and sliders now: a state
    moves only some fingers.

    The Scene view draws your trigger pulled through while the state is marked, where the game moves it, so the finger
    has the pulled trigger to lie on. The trigger at rest is hidden meanwhile. Nothing of your model moves: the pulled
    trigger is only drawn. A trigger whose TubeKit Part has **Own Motion** on is drawn by its own motion, any other
    trigger as the template's sheet moves it. When it is not drawn, a line says why, such as
    `The template's sheet is older than the pulled trigger. Make Sheets again.`: press **Make Sheets** in the TubeKit
    window. The pistol of [Your first pistol](gun-first-pistol.md) has no trigger of its own, so its line says
    `No node is bound to the trigger.` Give your trigger an object of its own with a TubeKit Part of Role **Trigger**,
    as [Parts and points](gun-parts-and-points.md) shows, and it is drawn pulled. **Pulled Trigger**, under **Joint Limits**, turns the drawing off. See
    [Own Motion](gun-parts-and-points.md#own-motion) for a trigger that moves another way than the template's.

    ![Close on the pistol's trigger from its left side with TRIGGER_TOUCH marked: the trigger at rest under the index finger](img/hand-shape-gun-trigger-rest.png)

    ![The same view with TRIGGER_PRESS marked: the trigger drawn pulled back, the index finger on it](img/hand-shape-gun-pulled-trigger.png)

11. Point at the index finger and drag its red rings until the finger lies on your trigger, pressed.

    The mark becomes **own**: the state keeps its own changes, and the main shape's no longer reach it. **Reset** (5 in
    the picture of step 3) takes them away, and the state follows the main shape again. **Own** gives a state that
    follows changes of its own, starting from the hand drawn.

    The options button at the end of a row (8 in the picture of step 3) opens **Copy Pose**, **Paste Pose**, and
    **Reset Both Hands**. Copy a state's pose and paste it on another state, another grip, or another gun: the pasted
    hand sits on that grip as the copied hand sat on its own.

    A mark **game's** says the state is the game's: the main shape has no changes for it to follow, or its list is on
    **Open Hand**.

12. When your gun has no control for one of the states, such as no magazine release, mark that state and press
    **Same as Main** (7 in the picture of step 3).

    The state gets a shape of its own, equal to the main shape on the fingers it moves, for the hands shown. The game
    still plays the state, and the hand no longer moves when it does. A state the game mixes into it, such as
    `TRIGGER_TOUCH` under `TRIGGER_PRESS`, is made the same as Main too, and a line names it. **Reset** makes a state
    follow the main shape again. A state cannot be removed: the game plays every state of the grip.

13. Click **Main** to mark it again.

### Both hands, and the other grips

14. Press **Mirror All to Left**.

    Every shape of the grip, the main shape and `TRIGGER_PRESS`, gets its left hand from the right by the game's own
    mirror rule.

15. Press **Left** at the top, and look at the main shape and `TRIGGER_PRESS` on the left hand.

    Change what needs it: the game's left and right shapes are not always mirrors.

16. For another grip, such as the slide, press **Add Another Grip** under **Grip** and choose the grab point.

    A new child with its own TubeKit Hand Shapes appears and is selected. A grab point has one TubeKit Hand Shapes, and
    the list names each grab point of the G17Gen3 that has none yet.

    Do not change **Grip** on hand shapes you have shaped: their poses belong to their grab point. A change that would
    leave poses behind asks **Change the grip?** first. **Add Another Grip** keeps these hand shapes and makes new ones
    for the grip you chose, **Cancel** changes nothing, and **Change Anyway** changes **Grip**.

17. Press the left arrow at the top of the Hierarchy, and press **Check** in the TubeKit window.

    The Output says `Check: no errors or warnings.` A state the grab point does not have is a warning that names the
    states it has.

18. Close the game, if it runs, and press **Test in Game**.

    In the Hub, the test shows each hand on the main grip from both sides, then with `TRIGGER_PRESS` held at 1. Then
    it fires the pistol in the Indoor Range, as for every gun.

## Check it worked

The Output has these lines for each hand, with the right hand first:

```text
PASS Pistol _MainGrip, right hand: the hand is on the grab point at its shape
PASS Pistol _MainGrip, right hand: TRIGGER_PRESS is held at 1
```

The pictures under the test's line include `Pistol__MainGrip_right_from_right`, `Pistol__MainGrip_right_from_left`,
and `Pistol__MainGrip_right_TRIGGER_PRESS`, then the same for the left hand. In the `TRIGGER_PRESS` picture the index
finger lies where your shape puts it.

**Magazines and rounds.** **Shape Hands** is also the button at the end of **TubeKit Magazine** and **TubeKit
Round**. A round's grab point is on its root, and its list shows it as `(root)`.

**A magazine held with a second one.** The game lets a hand hold two magazines, to reload with the second right after
the first. The hand holds the first by its palm grip, `_MagPalm_Grab` on `GPistol_9mm_17rd_Magazine`. Press **Add
Another Grip** on your magazine's hand shapes and choose it. **Palmed Magazine** then draws the second magazine in the
hand where the game puts it: **Yours** your own model, **Template's** the template's, or **Off**. Shape the fingers
around both. The second magazine's place is the template's and cannot be moved yet, so keep your model close to the
template's outline where the two meet.

![The Scene view on a magazine's palm grip: the bare right hand holding the magazine, and the second one beside it, drawn where the game puts it, marked 1](img/hand-shape-gun-palmed-magazine.png)

## If it did not work

| You see | Do this |
| --- | --- |
| You do not find **Shape Hands** | It is the button at the end of **TubeKit Firearm**, on the gun's top object. Select the top object in the Hierarchy first, not a part under it. |
| `Choose one of the template's grab points in Grip.` | Choose one in **Grip**. |
| `A gun keeps the template's grab points, so the TubeKit Grab Point ... is left out.` in **Problems** | You added TubeKit Grab Point, which is for props and attachments. Press **Replace With Hand Shapes** to shape the hand on one of the gun's grips, or **Replace With Fore Grip Point** to move the fore grip there. The GameObject and its children stay, and one undo takes it back. The grab point's inspector has the same buttons, and **Replace With Main Grip Point**. |
| `The hand shapes on ... hold poses of ..., and their Grip is ...` in **Problems** | **Grip** was changed with the poses still on the hand shapes. Press **Set Grip to ...** to put it back, then **Add Another Grip** for the grip you wanted. |
| `The hand shapes on ... are both for the grab point ...` in **Problems** | Two TubeKit Hand Shapes name the same grab point. Remove one of them. |
| A window named **Moving the hand** after each move of the hand | Set the hand's place once on **Main**. Tick **Do not remind me again in this project** to stop the window. |
| In the headset the hand floats off the grip | The hand was moved far in its shape. Press **Move Grip to Hand** under **Main**, as in step 7. |
| `The hand sheet is older than Palmed Magazine. Read Hands again.` | Press **Read Hands**. A sheet read before TubeKit 1.2.0 has no palming. |
| The two magazines of **Palmed Magazine** cut into each other | The second magazine sits where the template's palming puts it, which cannot be moved yet. Keep your model close to the template's outline where the two meet. |

[Unity says something is wrong](fix-unity-messages.md#hand-shapes) has every message of the hand tool.

## Next

- [The main shape and the states](../UNITY.md#the-main-shape-and-the-states) in TubeKit for Unity's manual: follows,
  own, and game's in every detail.
- [Test in Game from Unity](test-in-game-unity.md): what the test checks and where its pictures are.
- [Hand shapes written by hand](../recipes/hand-shapes-by-hand.md): the same shapes in an item package, for a mod
  made in code.
