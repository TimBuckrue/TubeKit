# How guns are made: templates

Why a gun starts from one of the game's guns, and the template sheet that shows where its parts are.

![The Scene view on the sample pistol with the G17Gen3 drawn behind it in wire boxes: a green box marked 1 where the pistol's own slide replaces the template's, a gray box marked 2 where a part of the template is hidden, and the Muzzle point's axes marked 3](img/gun-templates-sheet-in-scene.png)

## The template does the work

A round, a magazine, or a gun of your mod is made from one of the game's own of the same kind: its **template**. In
the game, TubeKit copies the template, draws the copy with your model, gives it the numbers you set, and lists it in
the VendO as an item of its own.

The template brings everything that makes it work: the action, the trigger, the feed, recoil, the sounds, the
effects, the hands' hold, and the physics. You bring the look and the numbers. Your mod holds nothing of the game: it
names the template by its ID, and the player's own game supplies it.

| You make | Its component | A template such as | Starter |
| --- | --- | --- | --- |
| A round | TubeKit Round | `Round_9x19mm_FMJ_115gr` | **GameObject > TubeKit > Round** |
| A magazine | TubeKit Magazine | `GPistol_9mm_17rd_Magazine` | **GameObject > TubeKit > Magazine** |
| A gun | TubeKit Firearm | `G17Gen3`, `M4A1`, or one of the guns in the next table | **GameObject > TubeKit > Pistol**, **GameObject > TubeKit > Rifle** |

A starter makes the item of Unity's shapes, already lined up with its template, in your mod's `Items` folder. The
Pistol starter is on `G17Gen3`, the Rifle starter on `M4A1`, the Magazine starter on `GPistol_9mm_17rd_Magazine`, and
the Round starter on `Round_9x19mm_FMJ_115gr`. You then change **Template** to any template of the same kind.

## Which game guns can be templates

A gun's template is a game gun of one of these kinds of action. The kind decides how a hand works the gun, which
parts of yours can move as its parts, and what **Test in Game** does with it.

| Kind | Game guns you can use | How a hand works it | Page |
| --- | --- | --- | --- |
| Self-loading | `G17Gen3`, `M1911A1`, `M4A1`, `AKM`, `SCARL`, `P90_USG`, `SterlingMk4`, `AKMS`, `AKS74`, `AKS74U`, `CivFlattopAR15`, `SPAS12` (it pumps too, see [A SPAS-12](gun-spas12.md)), and the game's other pistols, rifles, and submachine guns that load themselves | It loads the next round itself as it fires | [Your first pistol](gun-first-pistol.md), [A rifle](gun-rifle.md) |
| Pump | `Model37`, `Model37_Extended`, `Model37_Stakeout` | The fore-end back and forward between shots | [A pump shotgun](gun-pump.md) |
| Bolt action | `M24A1`, `M24A2`, `Mosin9130` | The bolt up, back, forward, and down between shots | [A bolt-action rifle](gun-bolt-action.md) |
| Break action | `ThrowbackSingleShotgun_12Gauge`, `CoachGun12g`, `CoachGun12g_Full`, `CoachGun12g_SawedOff`, and `CortariShotgun_12Gauge` (two barrels each), `ContenderG2`, and the derringers that break open | The barrels broken open to load and to take the cases out | [A break-action shotgun](gun-break-action.md) |
| Rolling block | `RollingBlockRifle8x50`, `RollingBlockCreedmoor`, `RollingBlock1867Pistol` | The hammer cocked, the block rolled back to load, and forward again | [A rolling-block rifle](gun-rolling-block.md) |
| Revolver | `PythonRevolver`, `Model442Revolver` | The cylinder swung out to load and to push the cases out | [A revolver](gun-revolver.md) |

A gun on a bolt action, a break action, a rolling block, or a revolver needs TubeKit 1.0.0 or newer, in your project
and in your players' game: the check asks you to set the profile's **TubeKit Version** to 1.0.0. A pump gun loads in
an older TubeKit too, and **Test in Game** works it from 1.0.0 on.

**What the game does not have.** The game has no lever action and no single-action revolver, so there is no template
for either.

**What the game has and TubeKit refuses for now.** A falling block (`MartiniHenry`), a trapdoor rifle
(`Trapdoor1884`), an air gun, and a derringer with a sliding barrel. **Template**'s search list leaves them out, and a
template typed in by hand gets a warning that says which kind it is.

## Choose a template

**Template**, on TubeKit Round, TubeKit Magazine, or TubeKit Firearm, has a search button at its end. It lists the
game's rounds, magazines, or guns from your project's game content list, only those that can be a template, each with
its name. The game content list says of each item whether it can be one, and why not when it cannot. You can also
type an ID into the field.

When the content list is older than your TubeKit, a blue line under **Template** says `The content list is older than
this TubeKit. Refresh it in the TubeKit window to see which items can be templates.` Press **Refresh** on the game
content list's line in the TubeKit window's checklist, with the game closed.

## A value left off

Most numbers on the three components have a switch before them, such as **Mass**, **Capacity**, and **Velocity
Scale**. Off, the line says `template's`, and the item keeps the template's number. On, the item uses the number
beside it. With a template sheet in the project, the line shows the template's own number while the switch is off.

## The template sheet

You cannot see the template in Unity: your project holds nothing of the game. A **template sheet** says where the
template's parts and points are, in numbers read from your own game.

- **Make Sheets**, in the TubeKit window or in the **Template Sheet** group at the end of the component, starts the
  game on the desktop for a minute or two and reads a sheet of each template your mod's items name. The game must be
  closed.
- The sheets go to `UserSettings\TubeKit\templates` in your project, a `.template.json` file and a `.md` page for
  each template. The page lists every part with its role, its place, and its size, in meters, in the template's own
  frame.
- They describe your own game, so they stay on your PC. **Make Zip** refuses a mod with a sheet in it.
- Make them again after a game update.

## The template drawn in the Scene view

With a sheet, the Scene view draws the template behind your model while the item is selected or its prefab is open.

- Each part the template draws is a wire box: **green** where a part of yours replaces it, **gray** where it is hidden,
  and **orange** where the template still draws it.
- Each point is small axes with its name, such as `muzzle`.
- A magazine shows its top round and the line of its stack. A round shows the box of its live round.

The template is drawn where your points put it: move your Muzzle point, and the template's muzzle moves with it.
**Show in Scene View**, in the **Template Sheet** group, turns the drawing off and on.

With a sheet, the checks also warn about a part, a rail, or a point the template does not have, a round far from its
template's size, and a magazine that does not reach the template's body.

## Next

- [Your first pistol](gun-first-pistol.md): a gun from the Pistol starter, start to finish.
- [Parts and points](gun-parts-and-points.md): which of your parts moves as which part of the template.
- [The template and its sheet](../UNITY.md#the-template-and-its-sheet) in TubeKit for Unity's manual, and
  [TEMPLATE_SHEET.md](../TEMPLATE_SHEET.md) for the sheet's format.
