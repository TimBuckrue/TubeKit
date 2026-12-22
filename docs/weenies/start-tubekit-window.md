# A tour of the TubeKit window

Every part of the window you build, check, and test from, top to bottom.

Open it with **TubeKit > TubeKit Window** in Unity's menu. It shows one mod at a time. Its upper part scrolls when it
holds more than fits. The buttons and the Output stay at the bottom.

![The whole TubeKit window on Rail Kit, with the profile row marked 1, the checklist 2, the Mod fields 3, Items 4, Problems 5, the Build button and its arrow 6, the Check and Test in Game buttons 7, and the Output 8](img/start-tubekit-window-overview.png)

## 1. The profile row

The profile shown (1 in the picture). A profile is one mod: one `.dll` and one zip for players.

- The field shows the profile's name. Drag another profile from the Project window onto it to show that one.
- The small arrow beside it lists every profile of the project. Choose one to show it.
- **New** makes a new profile. Unity asks where to save it, and the window then shows it.

New items go into the mod shown here: their prefabs are saved in the `Items` folder beside its profile.

## 2. The checklist

What TubeKit needs to build (2 in the picture), one line each, with a mark at its start: a check mark when it is fine,
a yellow sign or a red sign when it is not. A line that is not fine has a button at its end, and the content list's
line always has **Refresh**.

| Line | Button | What it means |
| --- | --- | --- |
| RETUBED at C:\RETUBED | **Change...** | The RETUBED folder TubeKit uses. **Change...** chooses another. |
| Choose the RETUBED folder, the one with RETUBED.exe. | **Choose...** | No RETUBED folder is chosen yet. |
| TubeKit is not installed in RETUBED. Install it on the Mods page. | none | Shown only when TubeKit's tools cannot run. The line says what is missing. This one asks you to install TubeKit, as [Turn mods on and install TubeKit](start-install-tubekit.md) says. |
| Game content list: N items | **Refresh** | The IDs of the game's items, folders, and surfaces, read from your game. **Refresh** reads them again. |
| Game content list: N items, from game build v200596. RETUBED now has v200599. | **Refresh** | The list was read from another game build than your RETUBED runs now, as after a game update. A yellow sign marks it. Press **Refresh**. |
| No game content list. ID fields have no search lists. | **Refresh** | Read them, as [Make a Unity project for your mod](start-unity-project.md) does. You can also type IDs by hand. |

Right-click any line of the checklist for **Choose RETUBED Folder...** and **Refresh Game Content List**.
**TubeKit > Refresh Game Content List** in Unity's menu does the same as **Refresh**.

## 3. Mod

The profile's fields (3 in the picture), under the heading **Mod**. Click **Mod** to fold them away or open them
again. A message under a field says what is wrong with it and what to do.

| Field | What it is |
| --- | --- |
| GUID | The mod's ID for BepInEx, such as `yourname.railkit`. Never change it after you release the mod. |
| Mod Name | The name players see on the Mods page. |
| Version | Three numbers, such as `1.0.0`. |
| Author | Your name as players see it. |
| Description | One sentence for the Mods page. A zip for players needs it. |
| Assembly Name | The name of your mod's `.dll`. Empty: made from Mod Name. Under it, two lines say the zip's name and the folders the mod is installed into. |
| TubeKit Version | The oldest TubeKit your mod runs on. |
| Code | **Generated**: TubeKit writes your mod's code. Keep it so for a mod with no code. |

The profile has more fields, each for a later page. [The profile](../UNITY.md#the-profile) in TubeKit for Unity's
manual lists them all. **GitHub** and **RETUBED Version** are for updates players get by themselves: see
[Updates players get by themselves](release-auto-update.md).

## 4. Items

The items of the mod (4 in the picture), one row each: a mark, the item's ID, and its display name.

- A green check mark: no problem. A yellow sign: a warning. A red sign: an error, which stops a build.
- Click a row to select the item's prefab in the Project window, and to see only its problems under **Problems**.
  Click it again to see every item's.
- The minus button at the end of a row takes the item out of the mod. The prefab stays in your project.
- Drag item prefabs from the Project window onto the box to add them. An empty box says "Drop item prefabs here."

## 5. Problems

What is wrong with the mod and its items (5 in the picture): errors first, then warnings, then notes. It is not there
when nothing is wrong. In the picture, the crate's ID was left empty, and the line says so.

- The heading is **Problems**, or **Notes** when there are only notes. With one item selected under **Items**, it
  names the item, and **Show All** shows every item's problems again.
- Each line says what is wrong and what to do. With every item shown, the line starts with the item's ID.
- Click a line to select the object it is about.
- A button on a line fixes the problem for you, such as **Make an ID from the name** or **Set the scale to 1**.
- A line that starts "The scene copy of" is about a copy of an item in the scene with changes its prefab does not
  have. Your mod is built from the prefab. **Apply to Prefab** puts the changes into it, and **Revert** drops them.

Errors stop a build. Warnings ask once, in a box with **Continue** and **Cancel**. Notes are for your information.
[Checks](../UNITY.md#checks) in TubeKit for Unity's manual has every kind.

## 6. The Build button and its arrow

The big button builds the mod (6 in the picture). The small arrow beside it chooses what the button does, and the
button keeps that choice.

| Choice | What it does |
| --- | --- |
| **Build** | Checks the mod, and builds it in your project's `TubeKitBuild` folder. Installs nothing. |
| **Build and Install** | The same, then installs the mod into RETUBED, to play it. The game must be closed. |
| **Make Zip** | Builds the zip for players, checks it as the Mods page reads it, and puts it in the build folder's `dist`. |

## 7. Check, Test in Game, and Make Sheets

The buttons under the Build button (7 in the picture).

- **Check**: every check of the mod and its items, and the game's own reading of them. It writes nothing. The Output
  says `Check: no errors or warnings.` when all is well.
- **Test in Game**: the game starts on the desktop, runs the mod's test, and brings back pictures of your items. No
  headset needed. The game must be closed. See [Testing in the game](../UNITY.md#testing-in-the-game).
- **Make Sheets**: shown only when an item of the mod is made from a game gun, a game magazine, or a game round. It
  reads where that game item's parts are. See [The template and its sheet](../UNITY.md#the-template-and-its-sheet).
- **Cancel**: shown while a step runs. It stops the step.

Under the buttons:

- `Last build`, then the date and time, the seconds it took, and how it ended: `built`, `installed`, `zip made`,
  `stopped`, or `failed at` a step.
- After a test, `Test`, the date and time, and how many checks passed and failed, with the test's pictures under it.
  Click a picture to open it.
- While a step runs, its name and the seconds it has run, such as `Build and Install, 6 s`. While the content list
  is read again, `Refreshing the content list, 12 s of about 30`.

## 8. Output

Everything the steps and TubeKit's tools print (8 in the picture). The newest line is at the bottom.

- **Copy** copies all of it, to paste into a message when you ask for help.
- **Clear** empties it.
- **Open Build Folder** opens the mod's build folder in File Explorer. Before the first build it says
  `No build folder yet. Build first.`

## After an import

When you open a mod for the first game, H3VR, with **TubeKit > Import > H3VR Mod...**, a part headed **Converted:**
shows under the checklist, with a row per converted gun, magazine, and round. **Hide** takes it away.
[Converted guns](convert-guns.md) explains it.

## Next

- [Your first mod, start to finish](start-first-mod.md): the window at work.
- [Where everything goes](start-where-files-go.md): the build folder and what is in it.
- [The TubeKit window](../UNITY.md#the-tubekit-window) in TubeKit for Unity's manual: every detail.
