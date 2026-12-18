# Hand shapes on a gun, in the Unity editor

The hands shaped on a pistol made from the game's G17: the main grip closed a little tighter, which every state of the
grip follows, the trigger finger's press given a shape of its own, and the left hand mirrored from the right. No code.
The package holds only what you changed, and the game supplies the hand and the states. A prop is in
[unity-hand-shape.md](unity-hand-shape.md).

You need a pistol made as [unity-first-gun.md](unity-first-gun.md) says, with the template `G17Gen3`. Its ID here is
`Pistol`.

## The steps

1. **Add the hand shapes.** Select the pistol's root and right click the header of **TubeKit Firearm**. Choose **Shape
   Hands**. A child `Hands MainGrip` is made with a TubeKit Hand Shapes on it, and selected. Its **Grab Point** is
   `_MainGrip`.
2. **Read the hands.** The inspector says `No hand sheet in this project.` or `No hand sheet of G17Gen3 in this
   project.` Press **Read Hands**, with the game closed. The game starts on the desktop for a minute or two and reads
   the hand, the gloves your hands wear, and the G17's grab points with their states. **Grab Point** now lists them,
   with `_MainGrip (main grip)` first. The Scene view draws the right hand on the grip, where the G17's grip is, moved
   with your TubeKit Points.
3. **Shape the main grip.** With **Main** marked under **Shapes** and its list on **Game**, drag the **Curl** sliders of
   Middle, Ring, and Little a little to the right, or press **Wrap** beside each, until they lie on your grip. Drag the
   yellow dot on the thumb's tip to where the thumb rests. Click the blue square on the wrist to move the hand on the
   grip, and press Escape when it sits right.
4. **See the states follow.** Under Main, each state of the grip has a line: `TRIGGER_TOUCH`, `TRIGGER_PRESS`,
   `TWOHANDED`, `MAGRELEASE_TOUCH`, and more. Each says **follows**: it takes the main shape's changes. Drag the slider
   of `TRIGGER_PRESS` to 1. The hand closes on the trigger as the game draws it, with your grip.
5. **Shape the trigger press.** Mark `TRIGGER_PRESS`. A line says `TRIGGER_PRESS moves the index finger.`, and only the
   index finger has handles. Point at the index finger and drag its red rings until the finger lies on your trigger
   pressed. The mark becomes **own**: the state keeps its changes, and the main shape's no longer reach it. **Drop**
   makes it follow again.
6. **Mirror.** Press **Mirror All to Left**. Choose **Left** above and look at the main shape and `TRIGGER_PRESS` on the
   left hand. Change what needs it: the game's left and right shapes are not always mirrors.
7. **The other grips.** For the support hand or the hand on the slide, make an empty child of the root, choose **Add
   Component > TubeKit > TubeKit Hand Shapes** on it, and choose its **Grab Point**, such as `_OffhandGrip` or
   `_SlideGrab_RearPalm`. One TubeKit Hand Shapes per grab point.
8. **Read the changes.** **Changes** at the bottom lists each shape and each hand.
9. **Check it.** Press **Check** on the item. A state the grab point does not have is a warning that names the states
   it has.
10. **Test it.** Press **Test in Game** in the TubeKit window, with the game closed.

## What you see

The test starts in the Hub. It puts the pistol 1.2 m above the floor in front of the player and shows each hand on the
main grip: two pictures from the sides, then `TRIGGER_PRESS` held at 1 and one more picture. Then it goes to the
Indoor Range, checks the pistol as every item, and fires it as [unity-first-gun.md](unity-first-gun.md) says:

```text
PASS the feature Items.Hands is available for the package's hand shapes: ...
PASS Pistol _MainGrip, right hand: the hand is on the grab point at its shape
PASS Pistol _MainGrip, right hand: the picture Pistol__MainGrip_right_from_right shows the wrist and the index fingertip, with nothing of the level in front of them
PASS Pistol _MainGrip, right hand: TRIGGER_PRESS is held at 1
PASS Pistol _MainGrip, right hand in TRIGGER_PRESS: the picture Pistol__MainGrip_right_TRIGGER_PRESS shows the wrist and the index fingertip, with nothing of the level in front of them
PASS Pistol: three pulls fire three shots out of the muzzle: 3 of 3 shots, ...
```

The pictures are `items_Pistol__MainGrip_right_from_right.png`, `_from_left.png`, and
`items_Pistol__MainGrip_right_TRIGGER_PRESS.png`, then the same for the left hand. In the trigger picture the index
finger is where your `TRIGGER_PRESS` puts it.

## Notes

- **States are the G17's.** The grip's states are the blend IDs its scripts set. You shape them, and you cannot add
  one. The hand sheet's `G17Gen3.hand.md`, in `UserSettings\TubeKit\hands`, lists every grab point with its states.
- **follows, own, game's.** A state with no changes of its own takes the main shape's, as long as the main shape starts
  from **Game**. One with **Open Hand** as its base gives its changes to no state: each state then is the game's until
  you give it its own.
- **A state's slider** only previews the mix. In the game the item's scripts set each state from the controller.
- **Where the grip is.** The hand is drawn where the G17's grab point is, moved by your **Main Grip** or **Fore Grip**
  TubeKit Point when you have one. The child `Hands MainGrip` can be anywhere: its place is not exported.
- **Wrap** touches your own parts only. The G17's model is not in the project.
- **Magazines and rounds.** **Shape Hands** is also in the menu of TubeKit Magazine and TubeKit Round. A round's grab
  point is on its root, named `(root)`.

See [UNITY.md](../UNITY.md#hand-shapes).
