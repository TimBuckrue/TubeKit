# Unity says something is wrong

Every TubeKit message in Unity, and what to do.

TubeKit's messages in Unity are in four places: the TubeKit window's checklist, its **Problems** list, the Output at
its bottom, and the inspectors, under the field a message is about. Each says what is wrong and what to do. Find yours
below, by where you see it. Where a table shows `...`, the message holds your own names or numbers.

Errors, with a red sign, stop a build. Warnings, with a yellow sign, ask once. Notes are for your information. A button
on a line in **Problems** fixes it for you: **Make an ID from the name**, **Fix the ID**, **Use the GameObject's
name**, **Move the scale into the children**, **Make names unique**, **Set the scale to 1**, **Clear Grab Point**, and,
on a scene copy, **Apply to Prefab** and **Revert**.

## The checklist

The lines at the top of the TubeKit window. [A tour of the TubeKit window](start-tubekit-window.md#2-the-checklist)
has every line that is fine.

| You see | Do this |
| --- | --- |
| `This is Unity .... TubeKit is made for Unity 6000.3.3f1.` | The project is open in another Unity version, such as 6000.3.31f1. Close Unity, install 6000.3.3f1 as [Install Unity](start-install-unity.md) says, and open the project with it in Unity Hub. |
| `Choose the RETUBED folder, the one with RETUBED.exe.` | Press **Choose...** and pick the folder with `RETUBED.exe`. |
| `RETUBED.exe is not in .... Choose the RETUBED folder.` | The folder moved or was renamed. Press **Choose...** and pick it again. |
| `TubeKit is not installed in RETUBED. Install it on the Mods page.` | Install TubeKit's zip on RETUBED's Mods page. See [Turn mods on and install TubeKit](start-install-tubekit.md). |
| `RETUBED's Python is missing in .... Update RETUBED.` | Update RETUBED. |
| `No game content list. ID fields have no search lists.` | Press **Refresh**, with the game closed. You can also type IDs by hand. |
| `Game content list: N items, from game build .... RETUBED now has ....` | The game was updated since the list was read. Press **Refresh**. See [After a game update](fix-after-game-update.md). |

## The profile

Under the profile's fields, in the TubeKit window's **Mod** and in the profile's inspector.

| You see | Do this |
| --- | --- |
| `The GUID must be 3 to 120 letters, digits, dots, hyphens, and underscores, such as yourname.mymod.` | Fix **GUID**. Never change it after you release the mod. |
| `The mod has no name. Give it the name the Mods page shows.` | Fill in **Mod Name**. |
| `No zip can be made with the name "...". Use only the letters A to Z, digits, and spaces in it. Build and Build and Install work as it is.` | Change **Mod Name** before you make a zip. |
| `The version must be three numbers, such as 1.0.0.` | Fix **Version**. |
| `The author is missing. The Mods page shows it.` | Fill in **Author**. |
| `The author is also the first part of the zip's name, so it must be letters, digits, and underscores. Set the namespace to use another name there.` | Use only those in **Author**, or fill in **Zip Namespace**. |
| `The description is empty. The Mods page shows it, and Make Zip refuses a mod without one.` | Write one sentence in **Description**. |
| `GitHub must be your repository as owner/repo, such as yourname/MyMod, without https://github.com/ or .git. Leave it empty for no updates from GitHub.` | Fix **GitHub**. See [Updates players get by themselves](release-auto-update.md). |
| `List at least one item prefab, or a sound replacement.` | Drag an item prefab onto **Items** in the TubeKit window. |
| `... is listed twice. Remove one line.` | Remove one of the two rows. |
| `... and ... both use the ID .... Give each its own ID.` | Change one item's **ID**. |
| `The mod has hand shapes, which need TubeKit 1.0.0 or newer. Set TubeKit Version to 1.0.0, ...` | Set **TubeKit Version** as it says. The same for VendO buttons, sound replacements, and levels. |

## An item

In **Problems**, with the item's ID before each line, and at the bottom of the item's inspector.

| You see | Do this |
| --- | --- |
| `The item has no ID. Set one with letters, digits, and underscores, and keep it between releases.` | Press **Make an ID from the name**, or type an **ID**. |
| `The ID ... may hold only letters, digits, and underscores. Change it.` | Press **Fix the ID**. |
| `The item has no display name. Set the name the game shows.` | Press **Use the GameObject's name**, or fill in **Display Name**. |
| `The root has a scale of .... The root's scale must be 1. ...` | Press **Move the scale into the children** when the line has it. Otherwise do what the line says. |
| `More than one node is named .... Node names must be unique in the item.` | Press **Make names unique**. |
| `The grab point ... has a scale of .... A grab point's scale must be 1.` | Press **Set the scale to 1**. |
| `The scene copy of ... has changes its prefab does not have. Only the prefab goes into the mod.` | Press **Apply to Prefab** to keep the changes, or **Revert** to drop them. |
| `The item has no colliders, so it falls through the floor and hands cannot find it. ...` | Add a collider. See [My item looks or acts wrong](fix-item-looks-wrong.md). |
| `The material ... uses the shader ..., which TubeKit cannot export.` | Change the material's shader to URP Lit, Simple Lit, Unlit, or TubeKit/Item Preview. |
| `The sound ... cannot be exported: its samples cannot be read ...` | Select the sound, set its **Load Type** to **Decompress On Load**, and press **Apply**. |
| `The VendO picture ... is W x H.` | Take a new picture with **Take Picture**, or import yours at 1024 x 512. |
| `... is inside a prefab. Unpack the prefab first, or select nothing to make the item from shapes.` | From **GameObject > TubeKit**: right-click the object in the Hierarchy, choose **Prefab > Unpack**, then try again. |

**Check**, in the TubeKit window or on an item, also runs the game's own reader on your items. Its messages start with
one of these:

| You see | What it means |
| --- | --- |
| `The game cannot read the package.` | The whole mod would be unavailable in the game. Fix this first. |
| `The game skips this item.` | The game would leave this item out. The rest of the line says why. |
| `The game's check:` | A warning the game would write in its log. |

[Checks](../UNITY.md#checks) in TubeKit for Unity's manual lists every kind.

## A glove

In **Problems**, with the glove's ID before each line, and at the bottom of its inspector. See
[A glove skin](item-glove-skin.md).

| You see | Do this |
| --- | --- |
| `The glove has no template. Set Template to a game glove's ID, such as Gloves_Tactical_1.` | Press the search button beside **Template** and choose a glove. |
| `The template ... is not a glove item. Choose a game glove, such as Gloves_Tactical_1.` | Choose a glove as the **Template**. |
| `The template ... cannot be a glove's template: ...` | The rest of the line says why. Choose another glove. Wireframe Hands cannot be a template. |
| `The glove has no Base Map. Set the color map it draws on both hands.` | Drag your texture onto **Base Map**. |
| `The Normal Map ... is not imported as a normal map, so the hands are lit wrongly. ...` | Press **Import as a normal map**. |
| `The Packed Map ... holds linear data but is imported as sRGB. ...` | Press **Turn off sRGB**. |
| `The glove ... needs TubeKit 1.1.0 or newer. ...` | Press **Set TubeKit Version to 1.1.0**. |
| `The hand sheet has no model of .... Read it with: python tubekit.py hands --gloves ...` | Run that command in your project's folder, with the game closed. See [Read the hands from your game](hand-read-hands.md). |

## Hand shapes

In the inspector of TubeKit Hand Shapes, and in **Problems**.

| You see | Do this |
| --- | --- |
| `No hand sheet in this project.`, `No hand sheet of ... in this project.` | Press **Read Hands**, with the game closed. See [Read the hands from your game](hand-read-hands.md). |
| `Open the prefab, or put it in a scene, to shape the hands.` | Double-click the prefab in the Project window, then select the GameObject with TubeKit Hand Shapes. |
| `Choose the template's grab point.` | Choose one in **Grab Point**. |
| `The grab point copies no game item, so the hand starts open.` | Set **Copy From** on the TubeKit Grab Point to a game item, for a hand that starts from its hold. |
| `The item is not made from a template. Leave Grab Point empty and put this on a TubeKit Grab Point.` | On a prop or an attachment, use **Shape Hands** in the grab point's inspector. |
| `The hand shapes on ... name the grab point .... On a ..., hand shapes are for the TubeKit Grab Point on their own GameObject. Clear Grab Point.` | Press **Clear Grab Point**. |
| `The hand shapes on ... and ... are both for the grab point .... A grab point has one TubeKit Hand Shapes. Remove one.` | Remove one of the two TubeKit Hand Shapes. |
| `The template ... has no grab point ..., so the game skips the hand shapes on .... Its grab points: ....` | Choose one of the grab points the line names in **Grab Point**. |
| `Index closed without touching the item.`, or another finger, after **Wrap** | The finger did not reach the item. Move the wrist closer with the blue square, or close the finger with its **Curl** slider. |
| `The game took too long and was stopped.` after **Read Hands** | Close other programs that use the graphics card, and press **Read Hands** again. |
| `TubeKit's hands stopped with exit code ...:` and a line | Do what the line says. A game that is running is the most common: close it. |

## Importing an H3VR mod

In **Problems** after **TubeKit > Import > H3VR Mod...**, and in the Output.

| You see | Do this |
| --- | --- |
| `The converter could not find the mod or a file it names. The converter's lines say more.` | Choose the mod's zip or folder, or a bundle with its `late_` partner beside it. |
| `... was not found. Choose a first-game mod: a zip, a folder, or a bundle file.` | Choose it again with **File...** or **Folder...**. |
| `RETUBED or TubeKit's tools are not found. Choose the RETUBED folder in the TubeKit window.` | Fix the checklist's red line, then import again. |
| `The converter refused the recipe.`, `The conversion failed.`, or `The converted files did not pass their check.` | Read the converter's lines in the Output above it. A line `The converter's files are in ...` names the folder it left, under the project's `Temp\TubeKit`. |
| `There is not enough free disk space for the conversion.` | Free space on the project's drive. |
| `The converter marked these items as not your own work. ...` | A note. See [Whose work you may ship](convert-whose-work.md). |
| `Converted props and attachments have no grab points yet. Add a Grab Point to each and choose a game item to copy.` | A note: **Grab Points Copy** was empty. Add a grab point to each, or import again with it set. |
| `The mod is no longer at .... Import it again with TubeKit > Import > H3VR Mod.` | After **Convert Again**: the mod moved. Import it again from its new place. |

## A level

In the TubeKit Level's inspector, at its bottom, and in the TubeKit window's **Problems**, with the level's ID before
each line. [The level's checks and their fixes](level-checks.md) has every message about a level and its fix buttons.
The ones seen most:

| You see | Do this |
| --- | --- |
| `The level has no picture, so the Hub's panel shows it without one. ...` | Frame the level in the Scene view and press **Take Picture**. |
| `Nothing below the TubeKit Player Start holds the player: ...` | Move the Player Start over a floor with a collider, or press **Add a floor under the start**. |
| `The mod has levels, which need TubeKit 1.0.0 or newer. ...` | Set **TubeKit Version** to `1.0.0` in the TubeKit window's **Mod**. |
| `The scene ... has changes that are not saved. ...` | Press **Save the scene**. |

## Unity itself

| You see | Do this |
| --- | --- |
| A box named **Packages with Errors** when the project opens | Unity 6000.3 shows it on some PCs, also for projects without TubeKit. Press **Dismiss**. |
| `URP's Lit shader is not in this project. Run TubeKit > Set Up Project first.`, or `The project has no render pipeline. Run TubeKit > Set Up Project.` | Choose **TubeKit > Set Up Project**. |
| `The page is not found.` after **TubeKit > Documentation** or **TubeKit > Unity Manual** | Choose the RETUBED folder in the TubeKit window, so TubeKit's folder is found. |

## Next

- [The build fails](fix-build-fails.md): the messages of the build, the install, and the zip.
- [The level's checks and their fixes](level-checks.md): every message about a level.
- [Troubleshooting](../UNITY.md#troubleshooting) in TubeKit for Unity's manual.
