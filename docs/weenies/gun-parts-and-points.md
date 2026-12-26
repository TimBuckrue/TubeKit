# Parts and points

Which of your parts moves as the slide, where the muzzle is, and a rail of the gun's own.

A gun of yours is your model on a game gun, its template. Two components tie them together. A **TubeKit Part** on a
part of your model makes it move as a part of the template: the slide, the bolt, the cylinder. A **TubeKit Point** on
an empty child moves a point of the template to it: the muzzle, the chamber, a rail. **Parts and Points**, at the end
of **TubeKit Firearm**, lists both, each a line you click to select it.

## TubeKit Part

Add it to a part of your model with **Add Component > TubeKit > TubeKit Part** in the Inspector.

| Field | What it does |
| --- | --- |
| **Role** | The part of the template it moves as. TubeKit finds the template's part of that role. |
| **Object Name** | Shown when **Role** is **Object Name**: the template's part by its own name, for a part that has no role, such as a second hammer. With a sheet, its search button lists the template's parts. |
| **Pivot** | Off: your part turns about the template's own pin. Leave it off for a model built on the template's layout. On: the template's part is first moved to your node's origin, so it turns where your model has its pin. For a trigger, a hammer, or a lever of a layout of your own. |
| **Own Motion** | Off: your part moves as the template's part moves. On: it moves by the values under it instead. For a **Trigger**, **Hammer**, **Safety**, **Selector**, **Slide Stop**, or **Magazine Catch** that turns or slides another way than the template's. See [Own Motion](#own-motion). |

Your part keeps the place you put it in the gun's frame, and from then on moves with the template's part, with
everything under it. A part without a TubeKit Part is fixed to the frame.

With a sheet, the inspector says which part of the template yours stands for, such as `Stands for the template's ...`.
When **Pivot** is off and the template's pin is more than 5 mm from your node, a line says how far. **Pivot** is not
shown for **Slide**, **Bolt**, **Barrel**, **Breech Block**, **Cylinder**, and **Crane**: the Action point places those.

### Own Motion

Your part moves exactly as the template's part moves. The M1911A1's thumb safety turns 11 degrees from safe to fire, so
a safety of yours on the M1911A1 turns 11 degrees the same way, even when yours should turn 22 degrees the other way.
Turn on **Own Motion** and the game moves your part by your values instead.

| Field | What it does |
| --- | --- |
| **Type** | **Rotation**: your part turns, in degrees. **Linear**: it slides, in meters. |
| **Axis** | Your part's own axis it turns about or slides along. Select the part and look at its arrows with the Move tool set to **Local**. |
| One field for each position | How far your part is turned or slid at that position, from the pose you modeled it in. Each label ends in its unit, such as **Rest (°)** or **Rest (m)**. A trigger has **Rest** and **Pulled**, a hammer **Down** and **Back**, a safety **Fire** and **Safe**, a selector **Safe**, **Semi**, **Burst**, and **Auto**, a slide stop **Down** and **Up**, and a magazine catch **Rest** and **Pressed**. |

![The TubeKit Part inspector of a pistol's trigger: Own Motion marked 1, Type and Axis marked 2, Rest and Pulled marked 3, and the line with the template's own motion marked 4](img/gun-parts-own-motion.png)

Model the part at one of its positions and give that one 0. A safety modeled on fire that turns 22 degrees up to safe
is **Rotation**, **X**, **Fire** 0, **Safe** 22. A trigger that slides 10 mm back is **Linear**, **Z**, **Rest** 0,
**Pulled** -0.01. A position you leave at 0 is the pose you modeled.

With a sheet, a line under the fields says how the template moves the part, such as
`Template: turns 11° about X from safe to fire.` Your gun shows the position it is in from the start, so a gun that
starts on safe shows your safety on safe. A gun converted from the first game gets its parts' own motion from the
first game's values. The hand tool draws a trigger with Own Motion pulled by its own values, with no sheet needed:
[Shape the hand on a gun](hand-shape-gun.md).

### The roles of each kind

Each kind of action has its own roles. Its sheet says which of them a template has.

| Kind | Roles |
| --- | --- |
| Self-loading, pump | **Frame**, **Slide** (a pump's fore-end and carrier), **Bolt**, **Barrel**, **Trigger**, **Hammer**, **Safety**, **Selector**, **Slide Stop**, **Magazine Catch**, **Charging Handle**, **Dust Cover**, **Stock** (the part that folds, on a folding stock), **Recoil Spring**, **Extractor**, **Action Lock** (the action lock's lever), **Pump** (a pump that slides apart from the bolt, such as the SPAS-12's) |
| Bolt action | **Frame**, **Bolt** (it slides), **Bolt Handle** (when it turns apart from the bolt), **Trigger**, **Hammer** (the cocking piece), **Safety**, **Magazine Catch**, **Stock** |
| Break action | **Frame**, **Barrel** (the barrels on their hinge), **Latch** (the top lever), **Ejector**, **Trigger**, **Hammer** (the first hammer), **Safety**, **Stock** |
| Rolling block | **Frame**, **Breech Block**, **Ejector**, **Trigger**, **Hammer**, **Safety**, **Stock** |
| Revolver | **Frame**, **Cylinder** (it turns with every shot), **Crane** (it swings the cylinder out), **Latch**, **Ejector** (the rod), **Trigger**, **Hammer**, **Stock** |

A part of yours bound to a moving part keeps its place against it as it moves: under the barrels it breaks open with
them, under the cylinder it turns and swings out with it.

The rules the checks hold you to:

- One part of yours per role. Put a second piece under the first, with no TubeKit Part of its own.
- A part with a TubeKit Part is never under another part with one: `... is bound to a part, and it is under ..., which
  is bound to a part too, so the binding would move it twice.`
- A role the template does not have: `... is bound to the ..., which the template ... does not have, so it is drawn on
  the frame.` Choose another role, or **Object Name** and one of the template's parts.

## TubeKit Point

Add it to an empty child: right-click the gun in the Hierarchy, choose **Create Empty**, and choose **Add Component >
TubeKit > TubeKit Point** on the new GameObject. Its position and its axes are the point. **Add Point**, under **Parts
and Points**, makes a child **Muzzle** with a TubeKit Point at the template's muzzle when there is a sheet.

| Role | What moves to it |
| --- | --- |
| **Muzzle** | The muzzle and its mount, where the shots leave and muzzle devices go. Its blue z axis points along the bore. The mount keeps its place against the muzzle as the template has it, so a device ends at the point. When your gun hides all of the template's model, a device sits on your muzzle with no gap, and it stays still while the slide moves unless one of your parts is the **Barrel**. A mount TubeKit builds, for a template with none, sits at the point. Which devices go on: [Muzzle devices and thread protectors](gun-muzzle-devices.md). |
| **Action** | The chamber, and with it what feeds it. Add one only when your chamber is somewhere else than the template's. |
| **Main Grip**, **Fore Grip** | The template's grab point of that meaning: where the hand holds the gun. |
| **Stock** | The template's stock point. |
| **Rail** | The template's mount named in **Rail Name**, or with **Own Rail** a rail of the gun's own. |
| **Well** | The magazine well: where the magazine's root sits when it is in, turned as this point. Only on a gun that takes a magazine. |
| **Well Entry** | Where the magazine's root is as it starts into the well. It slides from here to the Well point. |

With a sheet, the inspector of a point says where the template's point is, how it is turned, and how far from yours,
such as `The template's is at 0, 0.028, 0.096, turned 0, 0, 0, 12 mm and 0 degrees from here.`

### The template's numbers

**Template's Points and Parts**, a foldout under **Parts and Points** on TubeKit Firearm, lists every point of the
template (1 in the picture) and every part by its role (2 in the picture), each with its position in meters and its
rotation in degrees, in the gun's frame, where the game puts them once your points move them. **Copy** copies a row's
numbers. **Add Point** on a point's row makes a TubeKit Point of that role exactly there, so you start from the
template's place and turn and move it from there. It is grayed out when the gun has that point already.

![TubeKit Firearm's inspector with Template's Points and Parts open on the pistol: the points' rows marked 1, the parts' rows marked 2, and a row's Copy and Add Point marked 3](img/gun-parts-points-template-list.png)

### What the Action point moves

| Kind | With the chamber, the Action point moves |
| --- | --- |
| Self-loading, pump | The slide or bolt, the barrel, and the well, so the template's magazines still feed. |
| Bolt action | The bolt, its magazine, and its clip guide. |
| Break action | The chambers, inside the barrels. The hinge stays the template's. |
| Rolling block | The block and its ejector. |
| Revolver | It is the chamber in line with the barrel. The cylinder with its crane, and the speedloader's place, move with it. |

### Rails

A **Rail** point with **Own Rail** off moves the template's mount named in **Rail Name**. Its search button lists the
template's rails. Move the template's muzzle mount with a Muzzle point instead: the inspector warns when a Rail point
names it.

With **Own Rail** on, the point is a rail the game builds on your gun, which the template does not have:

- Its middle is at the point, along its z axis, with attachments on its +y side. Turn a rail under the gun so +y points
  down.
- **Rail Length** is its length in meters, centered on the point. An attachment snaps every 10 mm along it.
- **Mount Type** is empty for a Picatinny rail, or names another mount type.
- **Rail Name** names it. Empty, it is the GameObject's name.
- Put it under a part, such as the slide, and it moves with the part.

The Scene view draws it with its length, its 10 mm places, and its side. The checks warn when the template has a mount
of that name already, or one within 15 mm: move the template's rail instead, with **Own Rail** off.

### The well's path

A gun whose well is not where the template's is gets a **Well** point at the model's well, and a **Well Entry** point
where the magazine starts in. The line between them is the path a magazine slides along.

![The Scene view on the pistol with a Well point and a Well Entry point below it: the Well Entry's axes marked 1, the path between them with its ticks and its length marked 2, and the Well point's axes marked 3](img/gun-parts-points-well.png)

While either point is selected, the Scene view draws the path from the Well Entry (1 in the picture) to the Well
(3 in the picture), with a tick every 10 mm, its length, and its angle from the well's y axis (2 in the picture). The
point's inspector says the same, such as `The well's path: 32 mm, 0.0 degrees from the well's y axis. The Scene view draws it
from the entry to the well.` A Well Entry needs a Well point on the gun.

#### See your magazine in the well

Before you drag the Well point, turn on **Preview Magazine** in the point's inspector, or at the end of **TubeKit
Firearm**. The Scene view then draws your magazine where the game seats it: its root on the Well point, turned as the
point (1 in the picture), with its top round (2 in the picture). With a Well Entry, the same magazine is drawn faint at
the path's start (3 in the picture), so you see the angle it slides in at.

![The Scene view on the pistol with Preview Magazine on: the magazine seated in the well marked 1, its top round under the slide marked 2, and the same magazine faint at the Well Entry marked 3](img/gun-parts-points-magazine.png)

The magazine is the mod's own magazine the gun takes. With several, **Magazine** chooses one. With none, it is the
game's magazine of the gun's fit, drawn from its sheets. Move the Well point until the magazine's top sits under the
slide, where the template's magazine sits. If the magazine reaches above the gun, the inspector says
`The magazine's top is ... mm above the gun's top.` Change the magazine's model or its tilt, or move the Well point
down. A change to the magazine's prefab shows once you save it.

## One hand or both

A real gun may have a control only one hand reaches, such as a safety on the left side that only a right thumb works.
**Hands** on TubeKit Firearm sets that for each control the template has: the **Magazine Release**, **Slide Release**,
**Slide Lock**, **Carrier Release**, **Safety**, **Selector**, **Action Lock**, and a revolver's **Cylinder Release**, **Ejector**, and
**Hammer**. Each row is one of these:

- **Right hand only**: the control works while the right hand holds the gun. Held in the left hand, its button does
  nothing.
- **Left hand only**: the same for the left hand.
- **Either hand** works it, and **No hand** turns its button off.
- **As the template** keeps the template's, and shows it, such as `As the template (either hand)`.

![The end of the TubeKit Firearm inspector of the pistol: Hands marked 1, and a row's As the template with the template's own marked 2](img/gun-parts-hands.png)

The rows are under **Hands** (1 in the picture), after **Muzzle Mounts**. Each starts on **As the template** (2 in the
picture).

A hand pose is only a look. A gun whose left hand shows no pose for the safety still lets that hand work it. **Hands**
is what decides which hand works a control. The hand is the one holding the gun.

A row set for a control the template does not have gives the warning
`The template ... has no ..., so Hands: ... is not used. Set it to As the template.` Press **Set ... to As the template** on the line. See
[Hands](../UNITY.md#hands) in the manual for every row.

## Next

- [Your first pistol](gun-first-pistol.md): a Slide part and a Muzzle point in practice.
- [Muzzle devices and thread protectors](gun-muzzle-devices.md): the muzzle devices the gun takes, and a part that hides while one is on.
- [Shape the hand on a gun](hand-shape-gun.md): the hand on the grip the Main Grip point places.
- [A gun](../UNITY.md#a-gun) in TubeKit for Unity's manual, and
  [Rails of a gun's own](../ITEM_PACKAGE.md#rails-of-a-guns-own) for every rule of a rail.
