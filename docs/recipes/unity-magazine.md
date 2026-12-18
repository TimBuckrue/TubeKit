# A magazine on a game template, in the Unity editor

A 33-round pistol magazine of your own look on the fit of the game's 17-round G-pistol magazine, with no code. The
game's magazine does the work: its fit in the well, its feed, its follower, and the hands' hold. You bring the model
and the capacity. Every G17 and every gun of the same fit takes it.

You need a project made and set up as [UNITY.md](../UNITY.md#make-a-project) says, with the RETUBED folder chosen in
the TubeKit window and the game content list refreshed.

## The steps

1. **Make the magazine.** Choose **GameObject > TubeKit > Magazine**. It is made of Unity's shapes on the template
   `GPistol_9mm_17rd_Magazine`: a `Body` and a `Base`. The root is the point that meets the well, and the body hangs
   below it. It is saved in the `Items` folder beside the open profile and added to it.
2. **Read the template.** Press **Make Sheets** in the TubeKit window, with the game closed. Select the magazine: the
   Scene view draws the game's magazine behind it, its top round, and the line of its stack.
3. **Bring in your model.** Put your model's parts under the root so its top sits where the game's does. Do not move
   the root. Delete the shapes your model replaces.
4. **Set the capacity.** On TubeKit Magazine, turn on **Capacity** and set 33. The game's stack is lengthened to it.
   Turn on **Mass** for the empty magazine's mass in kilograms.
5. **Hide the game's magazine.** **Hide Template** Auto hides the game's body once a part of yours draws, and keeps its
   follower, spring, and rounds. All hides those too.
6. **Choose the colliders.** **Colliders** Template keeps the game's, which fit the well. Auto or Nodes uses the
   colliders on your parts instead.
7. **Shape the stack, when it needs it.** Leave **Own Stack** off for the game's stack. Turn it on for a stack of your
   own: **Spacing** between rounds, **Straight** before it curves, and **Curve** Radius with **Curve Radius** for a
   curved one. **Visible Rounds** sets how many rounds are drawn from the top.
8. **Name and list it.** On TubeKit Item, set **ID**, **Display Name**, and a **Description**.
9. **Check it.** Press **Check** on the item, and fix every error.
10. **Test it.** Press **Test in Game** in the TubeKit window, with the game closed.

## What you see

**Test in Game** fills the magazine, seats it in a gun of its fit, fires two shots, and takes it out again. The gun is
one of the mod's own when it takes the magazine, else a game gun. For a magazine with the ID `Mag33`:

```text
PASS Mag33: spawns through the VendO's spawning, made from GPistol_9mm_17rd_Magazine: ...
PASS Mag33: a gun that takes it and a round it holds: gun G17Gen3, round Round_9x19mm_FMJ_115gr
PASS Mag33: filled, it holds its capacity of 33: it holds 33
PASS Mag33: it seats and locks in G17Gen3
PASS Mag33: it feeds two shots: 2 of 2 shots, ...
PASS Mag33: it comes out of the gun: ...
```

The gun and round named are the ones the test found in your game. `items_Mag33.png` shows the magazine at rest as the
game draws it.

## Notes

- **The top round's place** is the game magazine's and cannot change: the gun's bolt is set for it. Line your model up
  with the top round the Scene view draws.
- **A follower of your own.** Set **Follower** to the part drawn as the follower. **Spring** off drops the game's
  spring. With no follower set, the spring is kept.
- **A drum.** Own Stack's **Per Round Rotation** turns each round below the top once more, and **Per Round Position**
  moves it.
- **Its own rounds.** **Calibers** empty takes the game magazine's calibers. A round of yours of the same caliber fits.
  See [unity-round.md](unity-round.md).
- **Saves.** The magazine is not written into saves.

See [UNITY.md](../UNITY.md#a-magazine).
