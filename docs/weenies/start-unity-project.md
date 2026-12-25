<!-- kind: tutorial -->
# Make a Unity project for your mod

A new project with TubeKit for Unity, set up and pointed at RETUBED.

## What you will make

A Unity project in `C:\RailKit` with TubeKit for Unity in it, and a first mod, **Rail Kit**, with three sample items:
a box, a rail cover, and a rail light. The TubeKit window knows where RETUBED is and has read the IDs of the game's
items. A project is a folder Unity works in: your models, materials, and items live there. One project can hold
several mods.

## What you need

- [Turn mods on and install TubeKit](start-install-tubekit.md), done once.
- [Install Unity](start-install-unity.md), done once.
- The game closed.

## Steps

### Make the project

1. In File Explorer, open TubeKit's folder in your RETUBED folder:
   `C:\RETUBED\recompdata\mods\BepInEx\plugins\H3VR2-TubeKit`. Double-click **New Unity Project**.

   A black window opens and asks for the project's folder. The file's full name is `New Unity Project.cmd`. It runs
   TubeKit's tool `unity-new` with RETUBED's own Python, and installs nothing.

2. Type `C:\RailKit` and press Enter. Then type `Rail Kit` and press Enter.

   `C:\RailKit` is the project's folder: a new folder, or an empty one. `Rail Kit` is your mod's name. The window
   shows:

   ```text
   New Unity project in C:\RailKit.
   Open it with Unity 6000.3.3f1.
   When it first opens, a TubeKit box offers Set Up Project. Press Set Up Project.
   ```

   The box is step 6. Press any key to close the window.

### Open it in Unity

3. Start Unity Hub and press **Projects** on the left.

   The list of your projects shows. It may be empty.

4. Press the arrow beside **Add** and choose **Add project from disk**. Choose the folder `C:\RailKit` and press
   **Open**.

   **RailKit** is in the list, with 6000.3.3f1 as its editor version.

5. Click **RailKit** in the list.

   Unity starts and opens the project. The first time, it takes a few minutes: Unity imports its packages and
   TubeKit for Unity.

6. A box titled **TubeKit** says "This project has no render pipeline. Set Up Project makes a URP asset, sets linear
   color, and adds a sample mod." Press **Set Up Project**.

   Unity sets the project up the way the game draws, and makes the sample mod. The TubeKit window opens on
   **Rail Kit**.

   ![The top of the TubeKit window: the profile row marked 1, the line RETUBED at C:\RETUBED marked 2, and the line of the game content list marked 3](img/start-unity-project-checklist.png)

   The picture shows the window at the end of this page. The profile row (1 in the picture) shows **Rail Kit**. A
   profile is the file that holds one mod: its name, author, version, and its items.

7. Find the four parts of Unity's window around the TubeKit window.

   - The **Hierarchy**, on the left: what is in the open scene. A scene is the space you place objects in to look at
     them. A new project's scene holds a camera and a light.
   - The **Scene view**, in the middle: the scene drawn in 3D.
   - The **Inspector**, on the right: the settings of what you selected.
   - The **Project** window, at the bottom: the files of your project. Its `Assets` folder holds everything you make.

   Unity's own menus are at the top of its window: **File**, **Edit**, **Assets**, **GameObject**, and the rest, with
   **TubeKit** among them.

### Point it at RETUBED

8. In the TubeKit window, the first line of the checklist under the profile row says "Choose the RETUBED folder, the
   one with RETUBED.exe." Press **Choose...** at the end of that line.

   A folder picker titled **RETUBED Folder** opens.

9. Choose `C:\RETUBED`, the folder with `RETUBED.exe` in it, and press **Select Folder**.

   The line says **RETUBED at C:\RETUBED**, with a check mark before it and **Change...** after it (2 in the
   picture). TubeKit keeps the folder for your user on this PC, for every project.

### Read the game's IDs

10. The next line says "No game content list. ID fields have no search lists." Press **Refresh** at the end of it.

    A box titled **Refresh Game Content List** says "The game starts on the desktop, lists its content, reads the
    prefabs of its rounds, magazines, and guns, and closes. It takes about half a minute, at most 15 minutes."

11. Press **Refresh**.

    The game starts in a window, without sound, and closes by itself. While it runs, a line under the buttons says
    `Refreshing the content list` and the seconds so far. The Output at the bottom of the TubeKit window
    shows what the tool prints, and ends with `The content list has N items.`, where N is a number. The checklist
    line says **Game content list:** and that number (3 in the picture).

    The content list holds the IDs of the game's items, VendO folders, surfaces, and mount types. Fields that take an
    ID now have a search button beside them. The list describes your own game, stays in this project's
    `UserSettings` folder, and never goes into your mod.

### See the sample mod

12. In the Project window, open `Assets`, then `Rail Kit`, then `Items`.

    The folder holds three prefabs, **Box**, **Rail Cover**, and **Rail Light**, and their materials. A prefab is an
    object saved as a file, with everything on it. Each of these is one item of your mod. `Rail Kit` beside `Items`
    is the profile.

## Check it worked

The TubeKit window shows **Rail Kit** in its profile row, **RETUBED at C:\RETUBED** and **Game content list:** with
check marks in the checklist, and three rows under **Items**, one per sample item. Each row starts with a green check
mark, then the item's ID and its name: `Box`, `RailCover`, and `RailLight`.

## If it did not work

| You see | Do this |
| --- | --- |
| `C:\RailKit is not empty. Give a new folder.` | The folder exists and holds files. Use another folder in step 2, such as `C:\RailKit2`. |
| There is no folder `H3VR2-TubeKit`, or no **New Unity Project** in it | TubeKit is not installed, or it is older than 1.1.0. Do [Turn mods on and install TubeKit](start-install-tubekit.md). |
| The window says `RETUBED was not found from this folder.` | Type your RETUBED folder, the one with `RETUBED.exe` in it, and press Enter. |
| No **TubeKit** box in step 6 | Choose **TubeKit > Set Up Project** in Unity's menu. It does the same. |
| The checklist says `TubeKit is not installed in RETUBED. Install it on the Mods page.` | The chosen RETUBED has no TubeKit. Install it, or press **Change...** and choose the RETUBED you installed it in. |
| A box named **Packages with Errors** when the project opens | Unity 6000.3 shows it on some PCs, also in projects without TubeKit. Press **Dismiss**. |
| The checklist says `TubeKit for Unity in this project is ....` or `TubeKit for Unity in this project is missing ....` | The project has its own copy of TubeKit for Unity, such as one copied into `Assets`. Press **Use RETUBED's Copy** on that line. See [Unity says something is wrong](fix-unity-messages.md#the-checklist). |
| Your project does not show what the new TubeKit added | Double-click **Update Unity Project** in TubeKit's folder. See [Your project does not show what the new TubeKit added](#your-project-does-not-show-what-the-new-tubekit-added). |

## A Unity project you already have

The steps above make a new project. To add TubeKit for Unity to a project you already have, with the same Unity
version:

1. In Unity, choose **Window > Package Manager**.
2. Press **+** at its top left and choose **Install package from disk...**.
3. Open `C:\RETUBED\recompdata\mods\BepInEx\plugins\H3VR2-TubeKit\unity\com.retubed.tubekit` and choose
   `package.json`.

The project then uses TubeKit for Unity from TubeKit's folder in RETUBED, and each TubeKit update on the Mods page
reaches it. Never copy that folder into `Assets`: a copy there stays at its version, and the TubeKit window then
offers **Use RETUBED's Copy**.

### Your project does not show what the new TubeKit added

TubeKit updated on the Mods page, and your project still looks and works as before: no new fields, no new menus, and
the TubeKit window has none of the new version's lines. The project has its own copy of TubeKit for Unity, copied into
`Assets` or `Packages` by hand, or it names an old TubeKit folder. That copy never updates.

1. Close Unity.
2. In TubeKit's folder, `C:\RETUBED\recompdata\mods\BepInEx\plugins\H3VR2-TubeKit`, double-click
   **Update Unity Project**. The file's full name is `Update Unity Project.cmd`.
3. Drop your project's folder onto the black window, or type its path, and press Enter. You can also drop the folder
   onto the file in step 2.

   The window says what it found, such as `A copy of TubeKit for Unity 1.1.1 is in C:\MyMod\Assets\TubeKit\com.retubed.tubekit.`,
   and asks `Update the project? Type Y and press Enter:`.
4. Type `Y` and press Enter.

   The window ends with `Open the project in Unity. It imports TubeKit for Unity again, which takes a minute or two.`
   The old copy is in the Recycle Bin, never deleted for good. Press any key to close the window.
5. Open the project in Unity. Your mods and items stay as they are.

| The window says | Do this |
| --- | --- |
| `This project already uses TubeKit for Unity from RETUBED. Nothing was changed.` | The project follows TubeKit's updates already. Look at the version in the TubeKit window's title, or install TubeKit's newest zip on the Mods page. |
| `... is not a Unity project. A Unity project's folder holds Assets, Packages\manifest.json, and ProjectSettings. Give the folder you open in Unity Hub.` | Run it again with the folder Unity Hub lists for the project. |
| `Unity has this project open. Close Unity, then run this again.` | Close Unity, then double-click the file again. |
| `This project is for Unity .... TubeKit is made for Unity 6000.3.3f1.` | A note. The update goes on. Open the project with Unity 6000.3.3f1, as [Install Unity](start-install-unity.md) says. |
| `The copy in ... is newer than RETUBED's. Updating moves the project back to .... Update TubeKit on RETUBED's Mods page first to keep ....` | Type nothing and press Enter, update TubeKit on the Mods page, then run it again. |
| `The scripts in ... have other IDs than RETUBED's copy, and your items may use them, so TubeKit leaves this project as it is. ...` | Make a new project with **New Unity Project**, as the steps above do, and move your items into it. |
| `... could not go to the Recycle Bin. Close the programs that use it and try again. Packages\manifest.json is as it was.` | Close File Explorer windows and editors that show the copy, then run it again. |

## Next

- [Your first mod, start to finish](start-first-mod.md): an item of your own, from this project to the game.
- [A tour of the TubeKit window](start-tubekit-window.md): every part of the window.
- [Make a project](../UNITY.md#make-a-project) in TubeKit for Unity's manual: every detail of the project.
