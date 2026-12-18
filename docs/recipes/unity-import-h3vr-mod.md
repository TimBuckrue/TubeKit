# An H3VR mod into the Unity editor

Your own item mod for the first game, H3VR, opened as prefabs, changed, and shipped as a RETUBED mod. TubeKit's
converter reads the mod's files as data and writes an item package, which the editor imports. Props, simple rail
attachments, rounds, magazines, and guns convert now: rounds, magazines, and guns become items made from a game
template. See [PORTING_H3VR.md](../PORTING_H3VR.md) for what ports and when.

You need a project made and set up as [UNITY.md](../UNITY.md#make-a-project) says, with the RETUBED folder chosen in
the TubeKit window, and the profile for the mod open in it.

## The steps

1. **Open the import.** Choose **TubeKit > Import > H3VR Mod...**.
2. **Choose the mod.** Press **File...** for the mod's zip or one of its bundles, or **Folder...** for its folder. A
   bundle is read with its `late_` partner when one lies beside it.
3. **Say whose it is.** Turn on **This mod is my own work** only for a mod you made, or one whose author gave you
   permission to share it.
4. **Name the donors.** Optional. **Grab Points Copy**: a game item, such as `Laser_Nstar`, whose first hold each
   converted prop and attachment copies, with a grab point named Grip on its root. Rounds, magazines, and guns keep
   their template's grab points. **Rail Sounds From**: a game item whose rail
   clicks every converted attachment uses. Both apply to every item of the mod.
5. **Press Import.** The converter's lines go to the TubeKit window's output. The items go into
   `Assets\<the mod's name>`, one prefab per item in `Items`, and are added to the open profile.
6. **Check the grab points** of props and attachments. Without Grab Points Copy, none come across: on each press **Add Grab Point** and
   choose a game item in **Copy From**. With it, move or change the Grip where one hold does not suit the item.
7. **Finish each attachment.** Set **Rail Sounds From** where it is empty. Select the item and check the attach
   point's gizmo: y out of the rail, z along it. The converter puts it at the root's origin, as the first game placed
   attachments.
8. **Check the rest.** The surfaces, the mass, the VendO **Folders**, the **Description**, and the **Icon**. A
   first-game light comes across without its light: add a Light, a TubeKit Toggle, and TubeKit Show When as in
   [unity-rail-light.md](unity-rail-light.md).
9. **Test it.** Press **Check**, then **Test in Game**, and look at each item's pictures.

## What you see

The output has `Imported N items into Assets/<the mod's name>.` and a line for each item that was not imported, with
the reason. The import's notes are in the TubeKit window's list, headed **Notes** when nothing is wrong. Without
Grab Points Copy, one of them is
`Converted props and attachments have no grab points yet. Add a Grab Point to each and choose a game item to copy.` The imported
materials are on TubeKit/Item Preview, with the converted textures as `.f45t` files. After **Test in Game**, the
pictures under the test's line show each converted item as the game draws it, and each attachment on a rail.

## Notes

- **Whose content it is.** With **This mod is my own work** off, the items are marked as someone else's. The marker
  goes into every package built from them, and Make Zip refuses it. Turn on **Converted Items Are Mine** on the profile
  only when the items are yours.
- **Never ship another author's mod** without their permission. Most mods state no license, and no license means no
  permission to share.
- **Rounds, magazines, and guns** become items made from a game template. The TubeKit window shows a row for each
  with its template: see [the conversion rows](../UNITY.md#importing-an-h3vr-mod).
- **Not converted:** the working part of a light or laser, script library behavior, and skinned meshes. The
  converter's lines name each.
- **Your own scripts** do not convert either. The notes name each script, the nodes it is on, and the sounds, sound
  sources, prefabs, and nodes its fields pointed at, so you know what to build again.
- **Imported materials** use TubeKit/Item Preview, whose textures are in the game's layout already. A new texture on
  them must be in that layout too. For ordinary textures, change the material to URP Lit.
- **Import again** into the same folder to replace the assets in place. References to them hold, and changes you made
  to the prefabs are replaced.
- **A failed conversion** leaves its files in the project's `Temp\TubeKit` folder. The output names the folder.

See [UNITY.md](../UNITY.md#importing-an-h3vr-mod).
