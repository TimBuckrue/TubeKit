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

Your part keeps the place you put it in the gun's frame, and from then on moves with the template's part, with
everything under it. A part without a TubeKit Part is fixed to the frame.

With a sheet, the inspector says which part of the template yours stands for, such as `Stands for the template's ...`.
When **Pivot** is off and the template's pin is more than 5 mm from your node, a line says how far. **Pivot** is not
shown for **Slide**, **Bolt**, **Barrel**, **Breech Block**, **Cylinder**, and **Crane**: the Action point places those.

### The roles of each kind

Each kind of action has its own roles. Its sheet says which of them a template has.

| Kind | Roles |
| --- | --- |
| Self-loading, pump | **Frame**, **Slide** (a pump's fore-end and carrier), **Bolt**, **Barrel**, **Trigger**, **Hammer**, **Safety**, **Selector**, **Slide Stop**, **Magazine Catch**, **Charging Handle**, **Dust Cover**, **Stock**, **Recoil Spring**, **Extractor** |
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
| **Muzzle** | The muzzle and its mount, where the shots leave and muzzle devices go. Its blue z axis points along the bore. The mount keeps its place against the muzzle as the template has it, so a device ends at the point. |
| **Action** | The chamber, and with it what feeds it. Add one only when your chamber is somewhere else than the template's. |
| **Main Grip**, **Fore Grip** | The template's grab point of that meaning: where the hand holds the gun. |
| **Stock** | The template's stock point. |
| **Rail** | The template's mount named in **Rail Name**, or with **Own Rail** a rail of the gun's own. |
| **Well** | The magazine well: where the magazine's root sits when it is in, turned as this point. Only on a gun that takes a magazine. |
| **Well Entry** | Where the magazine's root is as it starts into the well. It slides from here to the Well point. |

With a sheet, the inspector of a point says where the template's point is, and how far from yours.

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

## Next

- [Your first pistol](gun-first-pistol.md): a Slide part and a Muzzle point in practice.
- [Shape the hand on a gun](hand-shape-gun.md): the hand on the grip the Main Grip point places.
- [A gun](../UNITY.md#a-gun) in TubeKit for Unity's manual, and
  [Rails of a gun's own](../ITEM_PACKAGE.md#rails-of-a-guns-own) for every rule of a rail.
