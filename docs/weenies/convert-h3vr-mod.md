<!-- kind: tutorial -->
# Open an H3VR mod in Unity

A first-game mod turned into prefabs you can change and ship.

## What you will make

Your own item mod for the first game, H3VR, opened in your Unity project as item prefabs of a new mod: its props and
rail attachments, and its rounds, magazines, and guns, which become items made from one of the game's own. TubeKit's
converter reads the mod's files as data and runs nothing from them. You then check what the converter cannot know,
and build, test, and ship the mod as any other.

The example is **Old Rail Kit**, a mod you made for the first game, in the folder `C:\H3VRMods\OldRailKit`. Use your
own mod's folder or zip in its place.

## What you need

- [Whose work you may ship](convert-whose-work.md), read. It decides whether you may ship the result.
- [Make a Unity project for your mod](start-unity-project.md), done once, with the game content list read, so the ID
  fields have their search lists.
- Your first-game mod: its zip, such as the one you shared with players, its folder of files, or one of its bundle files. The
  first game does not need to be installed.

## Steps

### A mod to put it in

1. In the TubeKit window, press **New** at the end of the profile row.

   Unity asks where the new profile goes, with the name `Mod Profile`.

2. Open the folder `Assets`, type `Old Rail Kit` as the name, and press **Save**.

   The TubeKit window shows the new profile. The converted items go into the mod the window shows.

3. Under **Mod**, set **GUID** to `yourname.oldrailkit`, **Mod Name** to `Old Rail Kit`, **Author** to your name, and
   **Description** to one sentence about the mod.

   The checklist's lines and **Mod** have no red line left.

### Import

4. Choose **TubeKit > Import > H3VR Mod...** in Unity's menu.

   A small window, **Import H3VR Mod**, opens.

   ![The Import H3VR Mod window with File... and Folder... marked 1, This mod is my own work marked 2, Grab Points Copy marked 3, Rail Sounds From marked 4, and Import marked 5](img/convert-h3vr-mod-dialog.png)

5. Press **Folder...** (1 in the picture), choose `C:\H3VRMods\OldRailKit`, and press **Select Folder**. For a zip or
   a bundle file, press **File...** instead.

   The field left of the buttons shows the path. A bundle is read with its `late_` partner when one lies beside it.

6. Check **This mod is my own work** (2 in the picture) only when the mod is yours, or its author gave you permission
   to share it.

   [Whose work you may ship](convert-whose-work.md) says what happens when it is off.

7. Press the search button beside **Grab Points Copy** (3 in the picture), type `nstar`, and choose `Laser_Nstar`.

   Each converted prop and attachment gets a grab point named **Grip** on its root that copies the hold of this game
   item. Rounds, magazines, and guns keep the grab points of the game item they are made from. Left empty, props and
   attachments get no grab point, and you add one to each yourself.

8. Choose `Laser_Nstar` beside **Rail Sounds From** (4 in the picture) the same way.

   Every converted attachment clicks onto a rail with that item's sounds. Left empty, it clicks silently.

9. Press **Import** (5 in the picture).

   The window closes. A progress bar shows the converter at work, and its lines go to the TubeKit window's Output.

10. Wait until the progress bar is gone, and read the end of the Output.

    ```text
    14:02:11 3 item(s), 4 materials, 3 meshes, 2 sounds, 5 textures
    14:02:11 It may be shipped: every source is marked as the author's own.
    14:02:12 done in 6 s: C:\RailKit\Temp\TubeKit\Import 20261221-140205-3f9a1c\items

    Imported 3 items into Assets/OldRailKit.
    ```

    Your counts and times differ. With **This mod is my own work** off, the second line starts `Do not ship it:`. A
    line `Not imported:` names an item the game's reader skips, with the reason. **Problems**, headed **Notes** when
    nothing is wrong, lists what the import has to say.

### What it made

11. Open the folder `Assets > OldRailKit` in the Project window.

    | Folder | What it holds |
    | --- | --- |
    | `Items` | One prefab per item, named by its ID. Each is also in the profile's items. |
    | `Meshes`, `Materials`, `Textures`, `Sounds`, `Icons` | What the prefabs use. The materials are on TubeKit/Item Preview. |
    | `Conversion` | The converter's report and choices, for rounds, magazines, and guns. |
    | `Import Record` | Where the items came from. It has no fields to set. |

12. Select each prefab in `Items` and check what the converter cannot know:

    - **The grab point.** Select **Grip** and look at it in the Scene view. Move it where the hand should hold the item.
    - **An attachment's attach point.** Its axes in the Scene view: y out of the rail, z along it. The converter puts
      it at the root, where the first game placed attachments.
    - **The surfaces.** Where the converter knows no game surface for a material, it uses `MildSteel_10mm`.
    - **The VendO group**: **Folders**, **Description**, and **Icon**. Take a new picture when the first game's looks
      wrong.
    - **Lights.** A first-game flashlight comes across as a plain attachment, with no light. Add the light and its
      switch yourself.

13. Close the game, if it runs, and press **Check**, then **Test in Game**, in the TubeKit window.

    **Check** says `Check: no errors or warnings.` when all is well. **Test in Game** spawns every item in the game on
    the desktop and brings back its pictures.

## Check it worked

- The Output ends with `Imported 3 items into Assets/OldRailKit.`, with your own count.
- The TubeKit window's **Items** lists the converted items, each with a green check mark.
- After **Test in Game**, the pictures under the test's line show each item as the game draws it, and each attachment
  on a rail.

When the mod has rounds, magazines, or guns, a part headed **Converted:** shows under the checklist, with a row per
item. [Converted guns](convert-guns.md) explains it.

## If it did not work

| You see | Do this |
| --- | --- |
| **Import** is gray | The field holds no file or folder that exists. Choose it again with **File...** or **Folder...**. |
| `The converter could not find the mod or a file it names. The converter's lines say more.` in **Problems** | Choose the mod's zip or folder, or a bundle with its `late_` partner beside it. |
| `RETUBED or TubeKit's tools are not found. Choose the RETUBED folder in the TubeKit window.` | Do what the checklist's red line says, then import again. |

A failed conversion keeps its files in the project's `Temp\TubeKit` folder, and a line in **Problems** names the
folder. [Unity says something is wrong](fix-unity-messages.md#importing-an-h3vr-mod) has every message of the import.

## Next

- [Converted guns](convert-guns.md): the rows of converted rounds, magazines, and guns, and their templates.
- [Make the players' zip](release-make-zip.md): ship the mod.
- [Importing an H3VR mod](../UNITY.md#importing-an-h3vr-mod) in TubeKit for Unity's manual, and
  [PORTING_H3VR.md](../PORTING_H3VR.md): what converts, and what does not.
