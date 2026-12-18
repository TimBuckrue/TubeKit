# A round on a game template, in the Unity editor

A hot 9x19 load of your own look, 10 % faster than the game's 115 grain round, with no code. It is a new load of the
game's 9x19 caliber, so every magazine and gun that takes 9x19 takes it. The game's round does the work: its caliber,
its ballistics, and the spent case. You bring the model and the numbers.

You need a project made and set up as [UNITY.md](../UNITY.md#make-a-project) says, with the RETUBED folder chosen in
the TubeKit window and the game content list refreshed.

## The steps

1. **Make the round.** Choose **GameObject > TubeKit > Round**. It is made of Unity's shapes on the template
   `Round_9x19mm_FMJ_115gr`: a `Case` and a `Bullet`. The root is the case head, and +z points toward the bullet. It is
   saved in the `Items` folder beside the open profile and added to it.
2. **Read the template.** Press **Make Sheets** in the TubeKit window, with the game closed. Select the round: the
   Scene view draws the box of the game's live round.
3. **Bring in your model.** Put your model's parts under the root, the case head at the root and the bullet along +z,
   the size of the box. Each drawn part has a mesh of one submesh, or one of Unity's built-in meshes, and one material.
4. **Choose what a spent case draws.** Leave **Live Nodes** and **Spent Nodes** empty to draw every part on a live
   round and the game's spent case after a shot. For a spent case of your own, put its parts in **Spent Nodes** and the
   live round's in **Live Nodes**.
5. **Set the numbers.** On TubeKit Round, turn on **Velocity Scale** and set 1.1. For a heavier bullet, turn on **Own
   Projectile** and set its **Mass** in kilograms. **Pressure Scale** changes how gas guns cycle, **Recoil Scale** the
   kick. Every value left off is the game round's.
6. **Name and list it.** On TubeKit Item, set **ID**, **Display Name**, and a **Description**. With no **Folders**, the
   VendO lists it in the game round's folder.
7. **Check it.** Press **Check** on the item, and fix every error. With a sheet, a round far from its template's size
   is a warning.
8. **Test it.** Press **Test in Game** in the TubeKit window, with the game closed.

## What you see

**Test in Game** fires the round from a gun of its caliber, the mod's own first, else a game gun, and then the game's
115 grain round from the same gun. For a round with the ID `Hot9`:

```text
PASS Hot9: spawns through the VendO's spawning, made from Round_9x19mm_FMJ_115gr: ...
PASS Hot9: a gun of its caliber and a magazine for it: gun G17Gen3, magazine GPistol_9mm_17rd_Magazine
PASS Hot9: fired from G17Gen3, a projectile leaves faster than 0 m/s: 3 of 3 shots, ...
PASS Hot9: a gun and a magazine for its template round Round_9x19mm_FMJ_115gr: ...
PASS Hot9: the muzzle velocity is 1.1 times its template's within 5 %: 371.0 m/s, expected 370.6 from Round_9x19mm_FMJ_115gr at 336.9 m/s
```

The gun, the magazine, and the numbers are the ones of your game. `items_Hot9.png` shows the round as the game draws
it, held still where it spawned.

## Notes

- **Velocity or Velocity Scale,** not both. Velocity is the base muzzle velocity in m/s, before the barrel changes it.
  The test then expects the template round's speed times Velocity over the template's base velocity.
- **A blank.** **Projectiles** 0 fires nothing. The test looks for a projectile, so a blank fails its check.
- **In magazines and chambers** the game draws the round with your model, and ejects your spent case.
- **Saves.** A round of yours in a game magazine or chamber is saved as the game round it was made from.
- **A caliber of its own,** so only your gun takes the round: see [unity-own-cartridge.md](unity-own-cartridge.md).

See [UNITY.md](../UNITY.md#a-round).
