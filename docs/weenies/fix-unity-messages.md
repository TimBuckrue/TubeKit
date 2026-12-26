# Unity says something is wrong

Every TubeKit message in Unity, and what to do.

TubeKit's messages in Unity are in four places: the TubeKit window's checklist, its **Problems** list, the Output at
its bottom, and the inspectors, under the field a message is about. Each says what is wrong and what to do. Find yours
below, by where you see it. Where a table shows `...`, the message holds your own names or numbers.

Errors, with a red sign, stop a build. Warnings, with a yellow sign, ask once. Notes are for your information. A button
on a line in **Problems** fixes it for you: **Make an ID from the name**, **Fix the ID**, **Use the GameObject's
name**, **Move the scale into the children**, **Make names unique**, **Set the scale to 1**, **Clear Grip**, **Set Grip
to ...**, **Replace With Hand Shapes**, **Turn Own Motion off**, and, on a scene copy, **Apply to Prefab** and
**Revert**.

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
| No line about TubeKit for Unity, and none of the new TubeKit's fields or menus | The project's copy is older than 1.2.0, which brought this line. Double-click **Update Unity Project** in TubeKit's folder. See [Your project does not show what the new TubeKit added](start-unity-project.md#your-project-does-not-show-what-the-new-tubekit-added). |
| `TubeKit for Unity in this project is .... TubeKit in RETUBED is ....` | The project has its own copy of TubeKit for Unity, under `Assets` or `Packages`, or names an old install, and it does not follow TubeKit's updates. Press **Use RETUBED's Copy**. See [A Unity project you already have](start-unity-project.md#a-unity-project-you-already-have). |
| `TubeKit for Unity in this project is missing ....` | The copy is not whole. Press **Use RETUBED's Copy**. When the line ends with `Install TubeKit again on RETUBED's Mods page.`, the copy is RETUBED's own: reinstall TubeKit there. |
| `Two copies of TubeKit for Unity are in this project, in ... and .... Delete the one in ....` | Delete the folder the line names in Unity's Project window. Keep the other. |
| `... Delete the other copies first.` at the end of one of these lines | The project holds more than one copy. Delete all but one, then press **Use RETUBED's Copy**. |
| `... Update TubeKit on RETUBED's Mods page.` at the end of one of these lines | RETUBED's TubeKit is older than the project's copy. Update TubeKit on the Mods page, and the button shows. |
| `... Choose the RETUBED folder, then press Use RETUBED's Copy here.` or `... Install TubeKit on RETUBED's Mods page, then press Use RETUBED's Copy here.` | Do that first. The button then shows on the line. |
| `... Your items use this copy's own script IDs, so it stays.` | Unity gave the copy new IDs when it met a second copy, and your items use them. Switching would take their TubeKit components off, so TubeKit keeps the copy. When the line also names files to copy, copy them into the folder it names. |
| `... Its folder has no package.json. Delete ..., then add RETUBED's copy in Window > Package Manager with Install package from disk.` | The copy is missing files. Do as the line says: [A Unity project you already have](start-unity-project.md#a-unity-project-you-already-have) shows how. |

**Use RETUBED's Copy** asks first: "The copy in ... goes to the Recycle Bin. This project then uses TubeKit for Unity
... from RETUBED and follows its updates. Your mods and items stay as they are." For an old install outside the project
it says "This project then uses TubeKit for Unity ... from RETUBED instead of the one in ... and follows its updates."
and moves nothing to the Recycle Bin. Press **Use RETUBED's Copy**. Unity reloads its scripts, and the line goes away.

## A build

In **Problems** and the Output after **Build**, **Build and Install**, **Make Zip**, or **Test in Game**.

| You see | Do this |
| --- | --- |
| `TubeKit for Unity is missing ... in .... Press Use RETUBED's Copy in the checklist.` | The project's copy of TubeKit for Unity lacks a file the mod needs. Press **Use RETUBED's Copy** on the checklist's line about it. |
| `TubeKit for Unity is missing ... in .... Install TubeKit again on RETUBED's Mods page.` | The copy in RETUBED lacks the file. Uninstall TubeKit on RETUBED's Mods page and install it again. |
| `TubeKit for Unity's own folder was not found. Close Unity and open the project again.` | Do that. When it stays, make the project again with [New Unity Project](start-unity-project.md). |

[The build fails](fix-build-fails.md) has the messages of TubeKit's tools in the build.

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
| `Unlock levels and prices act in the Hub and in Facility runs, with Mod Items in Hub and Facility turned on in the wrist menu's RETUBED tab. Your RETUBED has it off. Sandbox VendOs, such as the Indoor Range's, list every item free.` | A note: an item of the mod is In The Hub And Facility, and your RETUBED keeps mod items sandbox only. To try the unlock in the game, turn on **Mod Items in Hub and Facility** on the **TubeKit** page of the wrist menu's **RETUBED** tab, and start the game again. Test in Game checks the unlock without it. Your players need the switch on too. |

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
| `The Caliber own:... names a caliber of the mod's own, but no profile lists the round, so it has none. ...` | Drag the item's prefab onto **Items** in the TubeKit window, in the profile whose **Definitions** has that caliber. The same for a magazine fit, and for **Calibers** and **Fits**. |
| `The Caliber own:... names no caliber of the profile's definitions. ...` | The profile has no caliber with that ID. See [A cartridge of your own](gun-own-cartridge.md). |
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
| `The template ... cannot be a glove's template: ...` | The rest of the line says why. Choose another glove. Wireframe Hands cannot be a template, and neither can the Slime gloves: `its gloves are drawn by the shader Shader Graphs/Slime, which has no maps a skin can replace`. |
| `The glove has no Base Map. Set the color map it draws on both hands.` | Drag your texture onto **Base Map**. |
| `The Normal Map ... is not imported as a normal map, so the hands are lit wrongly. ...` | Press **Import as a normal map**. |
| `The Packed Map ... holds linear data but is imported as sRGB. ...` | Press **Turn off sRGB**. |
| `The glove ... needs TubeKit 1.1.0 or newer. ...` | Press **Set TubeKit Version to 1.1.0**. |
| `The hand sheet has no model of .... Read it with: python tubekit.py hands --gloves ...` | Run that command in your project's folder, with the game closed. See [Read the hands from your game](hand-read-hands.md). |

## A skin

In **Problems**, with the skin's ID before each line, and at the bottom of its inspector. See
[A gun skin](item-gun-skin.md).

| You see | Do this |
| --- | --- |
| `The skin has no ID. Give it one of letters, digits, and underscores.` | Fill in **ID**. |
| `The skin's ID ... may hold only letters, digits, and underscores.` | Fix **ID**. |
| `The skin has no Name. Give it the name players see on the Skins page.` | Fill in **Name**. |
| `Another skin already has the ID .... Give each skin a unique ID.` | Change **ID** on one of the two skins. |
| `The skin names no game item. Add the game items it is for, such as G17Gen3.` | Add a game item to **Items**. |
| `Line ... of Items is empty. Choose a game item or remove the line.` | Choose an item in the line, or remove it. |
| `The item ... is not a game item's ID. Choose one such as G17Gen3.` | Use the search button of the line. |
| `The item ... is listed twice. Remove one line.` | Remove one of the two lines. |
| `... is not in the game's content list. Choose a game item, or refresh the list in the TubeKit window.` | A warning: check the ID, or press **Refresh** in the TubeKit window. |
| `No item sheet of ... yet. Press Read Item, or run: python tubekit.py items --ids .... Until then the skin's materials are not checked.` | Press **Read Item**, with the game closed. |
| `The item sheet of ... does not read: .... Read the item again.` | Press **Read Item**, with the game closed. |
| `The skin changes nothing. Read the item, then give one of its materials a Base Map or a Tint.` | Read the item, open a line of **Materials**, and set its **Base Map** or **Tint**. |
| `Line ... of Materials names no material. Choose one of the item's materials, or remove the line.` | Choose a material in the line, or remove it. |
| `The material ... is in the list twice. Keep one line.` | Remove one of the two lines. |
| `... has no material .... Its materials: ....` | Choose one of the materials the line lists, or remove the line. |
| `The material ... of ... is on the shader ..., not the game's standard shader, so a skin cannot change it. Remove the line.` | Remove the line: the game draws that material, such as a sight's lens, with a shader of its own. |
| `The material ... of ... has no base map, so a skin can only tint it. Keep only the Tint and the Normal Strength.` | Press **Keep only the Tint**. |
| `The Base Map of ... is ... x ..., and the game's is ... x .... It draws, but not as sharp as the game's. ...` | A warning: make your texture the game's size, as **Write UV Layout** draws it. |
| `The Base Map of ... is mostly the game's own texture. A mod may not ship the game's art. Set Mode to Overlay, and save only your own paint on a clear layer.` | Set **Mode** to **Overlay**, and save only your own paint, without the game's texture. |
| `The Base Map of ... is mostly the game's own texture where it is solid. ...` | Save only your own paint on a clear layer, without the game's texture. |
| `The Packed Map of ... is used only in Replace mode, so it is left out. ...` | Press **Remove the Packed Map**, or set **Mode** to **Replace**. |
| `The Base Map ... is imported with sRGB off, so its colors come out pale. ...` | Turn on **sRGB (Color Texture)** in the texture's import settings. |
| `The Normal Map ... is not imported as a normal map, so the item is lit wrongly. ...` | Press **Import as a normal map**. |
| `The Packed Map ... holds linear data but is imported as sRGB. ...` | Press **Turn off sRGB**. |
| `The Tint of ... must be a color from 0 to 1 in each channel, with no HDR intensity. ...` | Pick a color without HDR intensity, or turn **Tint** off. |
| `A skin is not an item. Remove TubeKit Item from ..., or put the skin on a prefab of its own.` | Remove **TubeKit Item** from the skin's prefab. |
| `... has a TubeKit Skin, which goes on the root of a prefab of its own. Move it to a new prefab.` | Make the skin with **GameObject > TubeKit > Skin**, and remove the component from the item. |
| `The skin ... needs TubeKit 1.2.0 or newer. ...` | Press **Set TubeKit Version to 1.2.0**. |
| `The game skips this skin. ...` | The rest of the line says why, as [Skins](../ITEM_PACKAGE.md#mistakes-in-a-skin) in the item package format lists. |

## A game part

In **Problems**, with the item's ID before each line, and at the bottom of the TubeKit Game Part inspector. See
[Use a game part in your item](item-game-part.md).

| You see | Do this |
| --- | --- |
| `... has a TubeKit Game Part with no item. Choose a game item, such as G17Gen3.` | Fill in **Item**. |
| `The game part's item ... on ... is not a game item's ID. ...` | Use the search button beside **Item**. |
| `... draws a mesh of its own and has a TubeKit Game Part. A node draws one of them. ...` | Move the game part to a child of its own, or remove the Mesh Renderer. |
| `TubeKit Game Part works on a child of the item, not on its root. Move it to a child.` | Add the game part with **GameObject > TubeKit > Game Part** on the root, and remove it from the root. |
| `No item sheet of ... yet. Press Read Item, or run: python tubekit.py items --ids .... Until then the part is not checked.` | Press **Read Item**, with the game closed. |
| `... has no part .... Its parts that draw: ....` | Choose a part with the search button beside **Part**. |
| `The part ... of ... is a second object of one name, which the game cannot find by its path. ...` | Choose another part, or the part above it. |
| `The part ... of ... draws nothing. Choose a part that draws: ....` | Choose a part from the list. |
| `A ... takes its colliders from its nodes or its template, so the colliders of the game part on ... are left out. ...` | Turn **Colliders** off. |
| `The item ... draws a game part, which needs TubeKit 1.2.0 or newer. ...` | Press **Set TubeKit Version to 1.2.0**. |

## Muzzle mounts and mount covers

In **Problems**, with the item's ID before each line. See [Muzzle devices and thread protectors](gun-muzzle-devices.md).

| You see | Do this |
| --- | --- |
| `The muzzle mount ... must be a game mount type's ID or full content ID. ...` | Remove the line from **Muzzle Mounts**, and check the type's box instead. |
| `Takes No Muzzle Device is on, so the checked Muzzle Mounts are not used. Turn one of the two off.` | Turn **Takes No Muzzle Device** off, or press **Template's** to clear the boxes. |
| `... is not a muzzle mount type of the game, so no muzzle device goes on it. Uncheck it.` | Uncheck the box. A rail's mount type is never a muzzle's. |
| `... is not a mount type of the game's content list. Uncheck it, or refresh the list in the TubeKit window.` | Press **Refresh** beside the content list, then uncheck the type if the line stays. |
| `Muzzle Thread Length must be above 0 and at most 0.1 meters. Turn it off for the template's.` | Set a length in meters, such as `0.015`, or turn **Muzzle Thread Length** off. |
| `The template ... has no muzzle, so Muzzle Mounts and Muzzle Thread Length are not used.` | Choose a template with a barrel, or leave the boxes and the length off. |
| `The TubeKit Mount Cover on ... works on a gun only, so the part is always drawn. ...` | Add a **TubeKit Firearm** to the item's root, or remove the component. |
| `TubeKit Mount Cover works on a child of the gun, not on its root. ...` | Move the component to the part it hides or shows. |
| `The TubeKit Mount Cover on ... follows a rail with no name. Choose a rail in Rail Name.` | Choose a rail with the search button beside **Rail Name**, or set **Mount** to **Muzzle**. |
| `The gun takes no muzzle device, so the TubeKit Mount Cover on ... is always ....` | Check a type under **Muzzle Mounts**, or remove the component. |
| `The gun has no rail ..., so the TubeKit Mount Cover on ... is always drawn. ...` | Choose one of the gun's rails with the search button beside **Rail Name**. |
| `The gun ... chooses its muzzle mounts or has a mount cover, which need TubeKit 1.2.0 or newer. ...` | Press **Set TubeKit Version to 1.2.0**. |

## A reference item

On TubeKit Reference, and in **Problems**. See [Put a game item beside your model](item-reference.md).

| You see | Do this |
| --- | --- |
| `The reference ... is left out of the mod.` | Nothing to do: a note that the mod leaves the reference out, with everything under it. |
| `Choose a game item to draw here.` | Press the search button beside **Item**, and choose a game item. |
| `No sheet of ... yet. Read Item draws its model.` under TubeKit Reference | Press **Read Item**, with the game closed. |
| `The reference is not tagged EditorOnly. The export leaves it out anyway, and Unity's builds keep it.` | Press **Tag It EditorOnly**. |

## Preview Magazine

Under **Preview Magazine** on TubeKit Firearm. See
[See your magazine in the well](gun-parts-and-points.md#see-your-magazine-in-the-well).

| You see | Do this |
| --- | --- |
| `The magazine's top is ... mm above the gun's top.` | Move the Well point down, or change the magazine's model or its tilt, until the line goes away. |
| `Preview Magazine needs the template's sheet or a Well point. Make Sheets reads the sheet.` | Press **Make Sheets** on the gun, or add a **Well** point. |
| `No magazine of the mod or the game fits this gun.` | Add a magazine the gun takes to the profile, or refresh the game content list in the TubeKit window. |
| `No sheet of ... yet. Read Item draws its model.` under **Preview Magazine** | Press **Read Item**, with the game closed. |

## A magazine's rounds

In **Problems**, with the item's ID before each line, and under **Preview Rounds**. See
[Fit the rounds to your model](gun-magazine.md#fit-the-rounds-to-your-model).

| You see | Do this |
| --- | --- |
| `The top round is ... from the template's, and every gun of the template's fit feeds it from there, so it may show through a game gun's slide. Give the magazine a fit of its own if only your guns take it.` | Test the magazine in a game gun of its fit. If the round shows through the slide and only your guns should take it, give it a fit of its own, as [A cartridge of your own](gun-own-cartridge.md) shows. |
| `The stack's Lean must be from -45 to 45 degrees.` | Set **Lean** from `-45` to `45`. |
| `The magazine ... leans its stack more than 20 degrees, which needs TubeKit 1.2.1 or newer. Set TubeKit Version to 1.2.1, or an older TubeKit leaves the magazine out.` | Press **Set TubeKit Version to 1.2.1**. |
| `The stack runs ... degrees back from square to the top round.`, or `forward`, under **Lean** | Where the stack's line runs against the top round. Press **Square to the Top Round** for a straight magazine whose rounds lie square to its line. |
| `Square to the top round needs a lean of ... degrees, past 45.` under **Lean** | The template's line is too far from square for Lean alone. Turn the top round with **Top Rotation** toward the line, then press the button again. |
| `Lean is left out: the stack runs along the top round. Turn it off.` | Turn **Lean** off. On this stack the rounds already lie along the line they stack on, so there is nothing to lean. |
| `The game leaves Lean out: the stack runs along the top round.` under **Preview Rounds** | The same: turn **Lean** off. |
| `The magazine ... moves its top round or leans its stack, which needs TubeKit 1.2.0 or newer. Set TubeKit Version to 1.2.0, or an older TubeKit draws the template's stack.` | Press **Set TubeKit Version to 1.2.0**. |

## A gun's hands and part motions

In **Problems**, with the item's ID before each line. See [Parts and points](gun-parts-and-points.md).

| You see | Do this |
| --- | --- |
| `The template ... has no ..., so Hands: ... is not used. Set it to As the template.` | Press **Set ... to As the template**, or set the row under **Hands** to **As the template**. |
| `The gun ... says which hand works its controls, which needs TubeKit 1.2.0 or newer. ...` | Press **Set TubeKit Version to 1.2.0**. |
| `The gun ... binds an Action Lock or a Pump part, or says which hand works its Carrier Release, which needs TubeKit ...` | Press the **Set TubeKit Version** button on that line. |
| `...: the ... takes no own motion, so Own Motion is not written. Turn Own Motion off.` | Press **Turn Own Motion off**. Own Motion works on a Trigger, Hammer, Safety, Selector, Slide Stop, or Magazine Catch. |
| `...: Own Motion's ... must be from -360 to 360 degrees.`, or `-0.5 to 0.5 meters` | Fix the value. **Rotation** takes degrees and **Linear** takes meters. |
| `The gun ... has a part with its own motion, which needs TubeKit 1.2.0 or newer. ...` | Press **Set TubeKit Version to 1.2.0**. |

## Hand shapes

In the inspector of TubeKit Hand Shapes, and in **Problems**.

| You see | Do this |
| --- | --- |
| `No hand sheet of ... yet. Read Hands reads it.` under the fields of TubeKit Grab Point | Press **Read Hands** beside it, with the game closed. Then **Turn as the Game's** turns the grab point. |
| `The hand sheet of ... is older than Turn as the Game's on an attachment. Read Hands again.` | Press **Read Hands** beside it, with the game closed. |
| `... has no grab point ....` under the fields of TubeKit Grab Point | Fix **Copy Point**: the name of one of the game item's grab points, or empty for its first. |
| `No hand sheet in this project.`, `No hand sheet of ... in this project.` | Press **Read Hands**, with the game closed. See [Read the hands from your game](hand-read-hands.md). |
| `Open the prefab, or put it in a scene, to shape the hands.` | Double-click the prefab in the Project window, then select the GameObject with TubeKit Hand Shapes. |
| `Choose one of the template's grab points in Grip.` | Choose one in **Grip**. |
| `The grab point copies no game item, so the hand starts open.` | Set **Copy From** on the TubeKit Grab Point to a game item, for a hand that starts from its hold. |
| `The item is not made from a template. Leave Grip empty and put this on a TubeKit Grab Point.` | On a prop or an attachment, use **Shape Hands** in the grab point's inspector. |
| `The hand shapes on ... name the grab point .... On a ..., hand shapes are for the TubeKit Grab Point on their own GameObject. Clear Grip.` | Press **Clear Grip**. |
| `The hand shapes on ... and ... are both for the grab point .... A grab point has one TubeKit Hand Shapes. Remove one.` | Remove one of the two TubeKit Hand Shapes. |
| `The template ... has no grab point ..., so the game skips the hand shapes on .... Its grab points: ....` | Choose one of the grab points the line names in **Grip**. |
| `The hand shapes on ... hold poses of ..., and their Grip is ..., which has no .... The game skips those. Set Grip back to ..., and press Add Another Grip for ....` | The hand shapes were pointed at another grab point with their poses still on them. Press **Set Grip to ...**, then select them and press **Add Another Grip** for the other grab point. |
| `A gun keeps the template's grab points, so the TubeKit Grab Point ... is left out. Use TubeKit Hand Shapes to shape the hand on one of them, or TubeKit Point to move a grip.` | TubeKit Grab Point is for props and attachments. Press **Replace With Hand Shapes** to shape the hand on one of the gun's grips, or **Replace With Fore Grip Point** (or **Main Grip**) to move that grip to the object. A magazine or a round offers only **Replace With Hand Shapes**. The grab point's inspector has the same buttons, and a box that says the same. |
| `A glove skin has no grab points, so the TubeKit Grab Point ... is left out. Remove it.` | Press **Remove Grab Point**. The object and its children stay. |
| `Close to Main, not exact: up to ... mm and ... degrees off, ...` after **Same as Main** | The game's shape of that state places the joints apart from the main shape's, which a hand shape cannot change. The state moves the hand by that much at most. |
| `... is the same as Main too, as the game mixes it into ....` after **Same as Main** | A note: the game mixes that state into the one you marked, so it was made the same as Main too. **Reset** on it makes it follow again. |
| `Paste a right hand's pose on the right hand. Mirror fills the other hand.`, or the same of the left hand, after **Paste Pose** | The pose on the clipboard is of the other hand. Copy the pose of the same hand, or press **Mirror to Left** (or **Right**) to fill the other hand. |
| `Close to the copied pose, not exact: up to ... mm and ... degrees off, as the game's shapes of ... place the joints differently.` after **Paste Pose** | The game's shape of the shape you pasted on places the joints apart from the copied one's, which a hand shape cannot change. The hand differs by that much at most. |
| `The right hand is moved ... cm off its grip.`, `The right hand is moved ... cm and turned ... degrees off its grip.`, `The right hand is turned ... degrees on its grip.`, or the same of the left hand | The hand is far from where the game holds the item, so in the headset it floats off the player's hand. Press **Move Grip to Hand** beside the line: the grip moves to the hand, and the hand stays where it is. Then **Mirror All to Left**. See [Shape the hand on a gun](hand-shape-gun.md). |
| `Put the TubeKit Grab Point on a child of its own to move the grip.` | The grab point is on the item's root, which cannot move. Make an empty child, move the TubeKit Grab Point and the TubeKit Hand Shapes onto it, and press **Move Grip to Hand** there. |
| `The hand sheet is older than Palmed Magazine. Read Hands again.` | Press **Read Hands**, with the game closed. |
| `Template's needs the item sheet of .... Make Sheets reads it.` | Press **Make Sheets** in the TubeKit window, or set **Palmed Magazine** to **Yours**. |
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
| `Assembly with name 'TubeKit.Unity.Editor' already exists` in the Console, and no **TubeKit** menu | Two copies of TubeKit for Unity are in the project, often one under `Assets`. Delete the copy under `Assets` in the Project window, then add RETUBED's copy as [A Unity project you already have](start-unity-project.md#a-unity-project-you-already-have) says if the **TubeKit** menu does not come back. |
| `URP's Lit shader is not in this project. Run TubeKit > Set Up Project first.`, or `The project has no render pipeline. Run TubeKit > Set Up Project.` | Choose **TubeKit > Set Up Project**. |
| `The page is not found.` after **TubeKit > Documentation** or **TubeKit > Unity Manual** | Choose the RETUBED folder in the TubeKit window, so TubeKit's folder is found. |

## Next

- [The build fails](fix-build-fails.md): the messages of the build, the install, and the zip.
- [The level's checks and their fixes](level-checks.md): every message about a level.
- [Troubleshooting](../UNITY.md#troubleshooting) in TubeKit for Unity's manual.
