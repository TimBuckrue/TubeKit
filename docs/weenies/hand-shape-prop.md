<!-- kind: tutorial -->
# Shape the hand on a prop

Fingers that close around your item's grip.

## What you will make

The hand that holds the sample rail light when it is off the rail, closed around its body instead of in the laser's
hold it copies, with the left hand mirrored from the right. You shape the game's own hand in Unity's Scene view, with
sliders and handles, and see it in the game with **Test in Game**. The same works on any prop or attachment with a
grab point.

## What you need

- [Read the hands from your game](hand-read-hands.md), done: the rail light's **Grip** has a TubeKit Hand Shapes,
  and the project has a hand sheet.
- The game closed, for the test at the end.

## Steps

### Open the grip

1. In the Project window, double-click the **Rail Light** prefab in `Assets > Rail Kit > Items`, then click **Grip**
   in the Hierarchy.

   The Scene view draws the game's right hand on the grip. The Inspector shows **TubeKit Grab Point** and, under it,
   **TubeKit Hand Shapes**. Unity's move and turn handles are hidden while the grip is selected: the hand's own
   handles take their place.

   Shape the hand with the prefab open like this. A prefab selected in the Project window only lists its changes,
   with the line `Open the prefab, or put it in a scene, to shape the hands.`

   ![The TubeKit Hand Shapes inspector with Right, Left, and Both marked 1, Model marked 2, Main and its list Game marked 3, and Wrap in the Hand row marked 4](img/hand-shape-prop-inspector.png)

2. Check that **Right** is pressed in the row **Right**, **Left**, **Both** (1 in the picture).

   The Scene view draws the right hand. The sliders and the buttons below change the hand drawn.

3. Set **Model** (2 in the picture) to **Bare Hand**.

   The hand is drawn bare, so each finger shows plainly. **Gloves Worn** draws the gloves your hands wear in the game.
   Turn on **See Through** when the hand hides the item: the hand is then drawn clear.

4. Check that **Main** is marked under **Shapes**, with its list on **Game** (3 in the picture).

   **Main** is the hand on this grip. **Game** starts it from the hold the grab point copies. **Open Hand** would start
   it from the game's open hand, for a hold made from nothing.

### Close the fingers

5. Press **Wrap** in the **Hand** row, the last row of **Fingers** (4 in the picture).

   Every finger closes until it touches the rail light. A finger that closed all the way without touching it is named
   in a line under the rows, such as `Little closed without touching the item.`

   Wrap goes by what the item draws, never by its colliders. **Wrap** at the end of one finger's row closes that
   finger only.

6. For a finger the line names, drag its **Curl** slider to the right until the finger lies on the light.

   **Curl** closes a finger as a finger closes. **Spread** turns it sideways at the knuckle. The **Hand** row moves
   every finger at once. Hold Shift while you drag for a slower, finer change.

   ![The Scene view on the rail light with the hand wrapped, the blue wrist square marked 1, a yellow fingertip dot marked 2, and the rings on the index finger marked 3](img/hand-shape-prop-scene.png)

7. Click the blue square on the wrist (1 in the picture), and drag the arrows of the move handle that appears to slide
   the whole hand along the light.

   The hand moves, and the fingers keep their shape. Press W for the move handle and E for the turn handle. Click the
   square again, or press Escape, to put the handle away.

8. Drag a yellow fingertip dot (2 in the picture) to where that fingertip should rest.

   The finger follows the dot, its bones keeping their length. Hold Ctrl while you drag, and the tip settles on the
   light's surface under the pointer.

9. Point at a finger, then drag one of its rings (3 in the picture).

   A red ring closes or opens one joint. The green ring on the knuckle turns the finger sideways. The rings stay on the
   finger you touched last. Click a joint's small dot for Unity's own turn handle on that joint, with **Flex**,
   **Spread**, and **Twist** fields for it in the Inspector.

   **Joint Limits** keeps every slider and handle from bending a joint the way a finger cannot. Turn it off only for
   an odd grip. **Edit > Undo** takes back one change at a time, and **Clear** beside **Main** takes the hand drawn back
   to the game's hold.

### The left hand and the rest

10. Press **Mirror to Left**, under **Fingers**.

    The left hand of **Main** is filled from the right by the game's own mirror rule.

11. Press **Left** at the top of the inspector, and look at the left hand in the Scene view.

    The game's left and right holds are not always mirrors of each other. Change the left hand where it needs it, as
    in steps 5 to 9. The sliders, **Wrap**, and the mirror button now work on the left hand, which reads **Mirror to
    Right**.

12. Read **Changes**, at the bottom of the inspector.

    It says what each hand changed, such as `Main. Right: 12 joints, wrist moved 4 mm. Left: 12 joints.`

13. Press the left arrow at the top of the Hierarchy.

    The prefab closes. Unity saves it as you work while **Auto Save**, at the top right of the Scene view, is
    checked. When it is not, Unity asks whether to save: press **Save**.

### Build and test

14. Select the **Rail Kit** profile in `Assets > Rail Kit`, and look at **TubeKit Version** in the Inspector.

    Hand shapes need TubeKit 0.2.0 or newer. When it is lower, set it to `0.2.0`. Otherwise a warning in the TubeKit
    window's **Problems** says `The mod has hand shapes, which need TubeKit 0.2.0 or newer.`

15. Close the game, if it runs, and press **Test in Game** in the TubeKit window.

    The game starts on the desktop and opens in the Hub. It puts the rail light 1.2 m above the floor in front of the
    player, puts each hand on the grip in your shape, and takes pictures of it, before the item's other checks in the
    Indoor Range.

## Check it worked

The Output lists the hand checks, one hand after the other:

```text
PASS RailLight Grip, right hand: the hand is on the grab point at its shape
PASS RailLight Grip, left hand: the hand is on the grab point at its shape
```

The pictures under the line that starts `Test` include `RailLight_Grip_right_from_right`,
`RailLight_Grip_right_from_left`, and the same two for the left hand: the hand as players see it. Click one to open it,
and look for a finger inside the light or off it. They are in
`C:\RailKit\TubeKitBuild\RailKit\selftest_out\items` as `items_RailLight_Grip_right_from_right.png` and the rest.

## If it did not work

| You see | Do this |
| --- | --- |
| No hand in the Scene view, and the inspector says `No hand sheet of Laser_Nstar in this project.` | Press **Read Hands** in the inspector, with the game closed. See [Read the hands from your game](hand-read-hands.md). |
| The sliders are gray, and the line says `Open the prefab, or put it in a scene, to shape the hands.` | Double-click the prefab in the Project window, then select **Grip** in the Hierarchy, as in step 1. |
| The test's pictures show the game's laser hold, not yours | **TubeKit Version** on the profile is lower than 0.2.0. Set it as in step 14, and test again. |

[The test failed](fix-test-failed.md) explains a FAIL line, and
[Unity says something is wrong](fix-unity-messages.md#hand-shapes) every message of the hand tool.

## Next

- [Shape the hand on a gun](hand-shape-gun.md): a grip with states, such as the trigger pressed.
- [Hand shapes](../UNITY.md#hand-shapes) in TubeKit for Unity's manual: every field and handle.
- [Check a hand shape in a test](test-hand-shape.md): the test calls behind these pictures, for a test of your
  own.
