# A gun on a game template, in the Unity editor

A pistol of your own look on the game's G17, from Unity to the game's VendO, with no code. The game's own G17 does the
work: its action, trigger, feed, recoil, sounds, and the hands' hold. You bring the model and a few numbers. It takes
the G17's magazines and rounds. The same gun written by hand as a package is [gun-from-template.md](gun-from-template.md).

You need a project made and set up as [UNITY.md](../UNITY.md#make-a-project) says, with the RETUBED folder chosen in
the TubeKit window and the game content list refreshed.

## The steps

1. **Make the gun.** Choose **GameObject > TubeKit > Pistol**. It is made of Unity's shapes on the template `G17Gen3`,
   in the template's frame, saved in the `Items` folder beside the open profile and added to it:

   | Child | Component | What it is |
   | --- | --- | --- |
   | `Frame` | Box Collider, TubeKit Part (Role Frame) | The frame, fixed to the template's |
   | `Grip` | Box Collider | The grip, on the frame |
   | `Slide` | Box Collider, TubeKit Part (Role Slide) | The slide: it moves as the G17's slide moves |
   | `Muzzle` | TubeKit Point (Role Muzzle) | Where the shots leave, +z along the bore |

   TubeKit Firearm on the root has **Template** `G17Gen3`. The profile's **TubeKit Version** becomes 0.2.0.
2. **Read the template.** Press **Make Sheets** in the TubeKit window, with the game closed. The game starts on the
   desktop for a minute or two. Select the gun: the Scene view draws the G17 behind it as wire boxes, green where a
   part of yours replaces it, gray where it is hidden, orange where the G17 still draws it, and its points as small
   axes.
3. **Bring in your model.** Put your model's parts under the gun's root, built in the same frame: the grip over the
   G17's grip, the well over its well, the bore on its bore. Do not move or turn the root. Delete the shapes your model
   replaces, or keep them hidden under your parts while you line them up.
4. **Bind the moving parts.** Add a **TubeKit Part** to the part of yours that is the slide, with **Role** Slide. Do the
   same for the frame, the trigger, the slide stop, and any other part that moves, with its Role. A part without a
   TubeKit Part is fixed to the frame. When a part of the G17 has no role, set **Role** to Object Name and choose its
   **Object Name** with the search button. TubeKit Firearm's **Parts and Points** lists every binding, and says when
   the G17 has no such part. Leave **Pivot** off when your trigger or lever sits where the G17's does. When yours is
   elsewhere, put the node's origin where it should turn and turn **Pivot** on: the G17's part is moved there. The
   inspector says how far the G17's pivot is from the node.
5. **Hide the G17.** **Hide Template** All hides every renderer of the G17. Bound hides only the parts you bound, so the
   G17 draws the rest.
6. **Fit the colliders.** Put Box, Sphere, or Capsule Colliders on your parts. With **Colliders** Auto or Nodes, they
   replace the G17's, each moving with the part it is bound to. Template keeps the G17's.
7. **Place the muzzle.** Move the `Muzzle` child to your muzzle's end, its z axis along the bore. Its inspector says how
   far it is from the G17's. Add a TubeKit Point with **Role** Action only when your chamber is elsewhere: the slide, the
   barrel, and the well move with it.
8. **Set the numbers.** On TubeKit Firearm, turn on **Mass** and set it in kilograms. Turn on **Slide Travel** when your
   slide is drawn longer or shorter than the G17's. Every value left off is the G17's.
9. **Name and list it.** On TubeKit Item, set **ID**, **Display Name**, and a **Description** in the VendO group.
10. **Check it.** Press **Check** on the item. Fix every error. A warning about a part the G17 does not have means the
    binding finds nothing.
11. **Test it.** Press **Test in Game** in the TubeKit window, with the game closed.
12. **Hold it.** Set the Build button to **Build and Install**, press it, then press **Play** in RETUBED and spawn the gun
    from the VendO.

## What you see

**Test in Game** fires the gun with a game magazine and round of the G17, held still in front of the player. For a gun
with the ID `Pistol`:

```text
PASS Pistol: spawns through the VendO's spawning, made from G17Gen3: ...
PASS Pistol: stays above the ground: ...
PASS Pistol: comes to rest within 6 s: ...
PASS Pistol: its picture is not black: ...
PASS Pistol: a magazine it takes and a round that magazine holds: magazine GPistol_9mm_17rd_Magazine, round Round_9x19mm_FMJ_115gr
PASS Pistol with GPistol_9mm_17rd_Magazine and Round_9x19mm_FMJ_115gr: ready to fire: ...
PASS Pistol: three pulls fire three shots out of the muzzle: 3 of 3 shots, ...
PASS Pistol: three cases come out: ...
PASS Pistol: it stays where it was while firing (5 mm at most): ...
```

The magazine and round named are the ones the test found in your game. The pictures under the test's line are
`items_Pistol.png`, the gun at rest, and `items_Pistol_fired.png`, after the shots. Look at the second for the slide:
it is where your model puts it, and it moved with the G17's.

In the game, the VendO lists the pistol with the G17's magazines and rounds beside it.

## Notes

- **A rifle.** **GameObject > TubeKit > Rifle** starts one on `M4A1`: Receiver bound as the frame, Handguard, Barrel,
  Stock, and Grip. Bind the stock with Role Stock and the carrier with Role Bolt. The test also fires a short held pull
  in automatic, which must fire more than one shot.
- **Other templates.** **Template** takes any gun of class `SelfLoadingFirearm`: a handgun with a slide, a closed-bolt
  rifle or submachine gun, or a blowback gun. Its sheet tells you its frame.
- **Its own magazines and rounds.** A magazine and a round made on the G17's fit and caliber fit this gun and every
  G17. See [unity-magazine.md](unity-magazine.md) and [unity-round.md](unity-round.md). For a cartridge that only this
  gun takes, see [unity-own-cartridge.md](unity-own-cartridge.md).
- **Sounds.** The gun sounds as the G17. **Shot Sound From** takes the shot sound of another game gun. Sounds of your
  own on a gun's events are not in this version.
- **Saves.** The gun is not written into saves.
- **Grab points, physics, and toggles** are the G17's. TubeKit Item's grab and physics fields are not used.

See [UNITY.md](../UNITY.md#a-gun).
