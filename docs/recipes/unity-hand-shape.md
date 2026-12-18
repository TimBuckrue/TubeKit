# Hand shapes on a prop, in the Unity editor

A handle whose grab point copies the hold of the game's N-Star laser, with the right hand's fingers closed around it and
the left hand mirrored from the right, shaped on the game's own hand in the Scene view with no code. The package holds
only what you changed, and the game supplies the hand. A gun's grips and its states are in
[unity-gun-hand-shapes.md](unity-gun-hand-shapes.md), and the same shapes written by hand in
[hand-shapes-by-hand.md](hand-shapes-by-hand.md).

You need a project made and set up as [UNITY.md](../UNITY.md#make-a-project) says, with the RETUBED folder chosen in
the TubeKit window.

## The steps

1. **Make the item.** Select nothing and choose **GameObject > TubeKit > Prop**. Select its `Body` and set its scale to
   0.03, 0.03, 0.12, a handle a hand closes around. On TubeKit Item, set **ID** to `Handle` and **Display Name** to
   `Handle`.
2. **Add the grab point.** Press **Add Grab Point** on TubeKit Item. Select the new `Grip` child, set **Copy From** to
   `Laser_Nstar` and **Copy Point** to `_MainGrip`, and leave it at the handle's middle.
3. **Add the hand shapes.** Press **Shape Hands** in the grab point's inspector. A TubeKit Hand Shapes is added to
   `Grip` and selected.
4. **Read the hands.** The inspector says `No hand sheet in this project.` Press **Read Hands**, with the game closed.
   The game starts on the desktop for a minute or two and reads the hand, the gloves your hands wear, and the laser's
   grab points into `UserSettings\TubeKit\hands`. The Scene view then draws the right hand on the grip, in the laser's
   hold.
5. **Choose what is drawn.** Keep **Right** above. Set **Model** to **Bare Hand** to see the fingers plainly, or keep
   **Gloves Worn**. Turn on **See Through** while the hand hides the handle.
6. **Close the fingers.** With **Main** marked under **Shapes** and its list on **Game**, drag the **Curl** sliders of
   Middle, Ring, and Little to the right until each finger lies on the handle. Or press **Wrap** in the **Hand** row:
   every finger closes until it touches the handle, and a line names a finger that closed without touching.
7. **Place the hand.** Click the blue square on the wrist and move the hand along the grip with the move handle. Press
   Escape to put the handle away.
8. **Fine work.** Point at a finger to see rings on its joints. Drag a red ring to close or open one joint, or the green
   ring on the knuckle to turn the finger sideways. Drag a yellow fingertip dot, and the finger follows it.
9. **Mirror.** Press **Mirror All to Left**. Choose **Left** above and look at the left hand: the game's left and right
   shapes differ, so change the left where it needs it.
10. **Read the changes.** **Changes** at the bottom says what each hand changed: how many joints, and how far the wrist
    moved and turned.
11. **Set the TubeKit version.** Select the profile and set **TubeKit Version** to 0.2.0.
12. **Check it.** Press **Check** on the item, and fix every error.
13. **Test it.** Press **Test in Game** in the TubeKit window, with the game closed.

## What you see

The test starts in the Hub. It puts the handle 1.2 m above the floor in front of the player, puts each hand on its
grip, and takes the pictures, before it goes to the Indoor Range for the item's other checks:

```text
PASS the feature Items.Hands is available for the package's hand shapes: ...
PASS Handle: spawns for its hand shapes: ...
PASS Handle Grip, right hand: the hand is on the grab point at its shape
PASS Handle Grip, right hand: the picture Handle_Grip_right_from_right shows the wrist and the index fingertip, with nothing of the level in front of them
PASS Handle Grip, right hand: the picture Handle_Grip_right_from_right is not black: brightness ...
PASS Handle Grip, left hand: the hand is on the grab point at its shape
```

The pictures under the test's line are the hands as players will see them: `items_Handle_Grip_right_from_right.png`
and `_from_left.png`, then the same for the left hand. Look at each for a finger in the handle or off it.

## Notes

- **The base.** **Game** starts the hand from the shape the laser's grab point has. **Open Hand** starts from the game's
  open hand, for a hold made from nothing.
- **Clear** takes the marked hand back to the laser's own shape. **Edit > Undo** takes back one change at a time.
- **States.** The laser's grab point has none, so **Shapes** lists only Main. A gun's grips have states, such as the
  trigger pressed: see [unity-gun-hand-shapes.md](unity-gun-hand-shapes.md).
- **Joint Limits** keeps the sliders and handles from bending a finger the wrong way. Turn it off for an odd grip.
- **Another glove.** Read it once in the project's folder with `tubekit.py hands --gloves <ID>`, then choose it in
  **Model**.
- **Nothing of the game ships.** The package holds your changes. The hand sheet stays in the project's `UserSettings`
  folder, and the zip refuses its files.

See [UNITY.md](../UNITY.md#hand-shapes).
