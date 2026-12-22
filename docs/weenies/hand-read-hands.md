<!-- kind: tutorial -->
# Read the hands from your game

The hand sheet that lets Unity draw the game's hand.

## What you will make

The hand sheet of your project: the game's hand with its joints, the gloves your hands wear in the game, and the grab
points of the game items your hand shapes start from. TubeKit reads it from your own game, once, and Unity then draws
the game's hand on your items, so you can shape it.

The hand sheet is your own game's data. It stays in your project's `UserSettings\TubeKit\hands` folder, on your PC. It
never goes into your mod: **Make Zip** and `package.cmd` refuse a mod with any of its files. Your mod holds only the
changes you make to the hand, and the game supplies the hand itself.

## What you need

- [Make a Unity project for your mod](start-unity-project.md), done once. The project is open in Unity, and the
  TubeKit window shows **Rail Kit**.
- The game closed. Reading the hands starts it on the desktop.

## Steps

1. In the Project window, open the folder `Assets > Rail Kit > Items` and double-click the **Rail Light** prefab.

   The prefab opens on its own: the Scene view shows only the rail light, and the Hierarchy lists **Rail Light** and
   its parts, with a left arrow at its top. Changes you make here go into the prefab, which is what your mod is built
   from.

2. Click **Grip** in the Hierarchy.

   The Inspector shows **TubeKit Grab Point**, with **Copy From** set to `Laser_Nstar`. This grab point copies the
   hold of the game's N-Star laser, and the hand starts from that hold. A **Shape Hands** button is at its bottom.

3. Press **Shape Hands**.

   A **TubeKit Hand Shapes** is added under the grab point. It holds every change you make to the hand on this grip.
   It says that no hand sheet is read yet.

   ![The TubeKit Hand Shapes inspector, with the line No hand sheet in this project. marked 1 and the Read Hands button marked 2](img/hand-read-hands-missing.png)

   The line `No hand sheet in this project.` (1 in the picture) has the **Read Hands** button under it (2 in the
   picture).

4. Press **Read Hands**.

   A box named **Read Hands** says: "The game starts on the desktop for a minute or two to read the hand and
   Laser_Nstar. The hand sheet describes your own game and stays in this project's UserSettings folder."

5. Press **Read Hands** in the box.

   The game starts in a window on the desktop, without sound. The inspector shows `Reading:` and the last line of
   TubeKit's tools, with a **Stop** button beside it. Do not use the game window: TubeKit closes the game when it is
   done.

6. Wait until the game closes.

   The Scene view draws the game's right hand on the grip, holding the rail light as the game holds the laser. The
   inspector shows the hand's settings: **Right**, **Left**, and **Both** at its top, then **Model**, **See Through**,
   **Joint Limits**, **Shapes**, and **Fingers**.

7. Press the left arrow at the top of the Hierarchy.

   The prefab closes and is saved with its TubeKit Hand Shapes. A TubeKit Hand Shapes with no changes leaves the
   game's hand as it is, so the mod is the same as before.

## Check it worked

- The Scene view draws a hand on the grip while **Grip** is selected in the open prefab.
- `C:\RailKit\UserSettings\TubeKit\hands` holds `hand.json`, the hand models, and `Laser_Nstar.handitem.json`, with
  `hand.md` and `Laser_Nstar.hand.md`, which list what was read as tables. Unity's Project window does not show
  `UserSettings`: open the folder with File Explorer.

**When to read again.** Read Hands reads what the item in front of you needs. When you shape a grip that starts from
another game item, such as your pistol's G17Gen3, its inspector says `No hand sheet of G17Gen3 in this project.`:
press **Read Hands** there. It reads the hand again, that item, and every item read before. Read the hands again after
every game update, so the hand is the game's hand of today.

**Other gloves.** **Model** draws the gloves your hands wear in the game, or the bare hand. To draw any other glove of
the game, read every glove once, in your project's folder, with the game closed:

```powershell
cd C:\RailKit
C:\RETUBED\app\python\python.exe C:\RETUBED\recompdata\mods\BepInEx\plugins\H3VR2-TubeKit\tools\tubekit.py hands --gloves all
```

The game starts on the desktop and closes again. The last line says how many hand models and items are in
`C:\RailKit\UserSettings\TubeKit\hands`, and ends `They describe your own game: keep them on your PC.` **Model** then
lists every glove. **Read Hands** keeps the gloves read this way. With RETUBED in another folder, add
`--retubed <your RETUBED folder>` to the command.

## If it did not work

| You see | Do this |
| --- | --- |
| **Read Hands** is gray | TubeKit's tools are not found. Point at the button to see why. Most often the TubeKit window's checklist has a red line: do what it says. |
| A yellow box `TubeKit's hands stopped with exit code 2:` and a line that says the game from `C:\RETUBED` is running | Close the game, then press **Read Hands** again. |
| A yellow box `The game took too long and was stopped.` | Close other programs that use the graphics card, then press **Read Hands** again. |

[Unity says something is wrong](fix-unity-messages.md#hand-shapes) has every message of the hand tool.

## Next

- [Shape the hand on a prop](hand-shape-prop.md): close the fingers around the rail light.
- [Shape the hand on a gun](hand-shape-gun.md): the grip, the trigger finger, and both hands.
- [Read the hands from your game](../UNITY.md#read-the-hands-from-your-game) in TubeKit for Unity's manual, and
  [HAND_SHEET.md](../HAND_SHEET.md), the hand sheet's files.
