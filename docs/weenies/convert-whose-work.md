# Whose work you may ship

What you may put in a zip for players, and what TubeKit refuses.

Read this before you convert a mod from the first game, H3VR. It decides what you may do with the result.

## The rule

- **Your own work.** A mod you made yourself: its models, textures, and sounds are yours to convert and share.
- **Work you have permission for.** A mod whose author told you that you may convert it and share it. Keep their
  word in writing, and name them in your release.
- **Nothing else.** Most first-game mods state no license, and no license means no permission to share. A mod you like
  is not yours because you can download it.
- **Never the first game's own files**, or anything converted from them: its items, levels, and sounds. Those are
  converted on each player's PC from the player's own copy of the game, never shipped. See
  [port-from-h3vr.md](../recipes/port-from-h3vr.md).

TubeKit's converter reads a mod as data and runs nothing from it, so converting it is safe for your PC. Whether you
may share what it made is the rule above, and only you know the answer. TubeKit asks you once, and remembers.

## Where TubeKit asks

**TubeKit > Import > H3VR Mod...** has a box, **This mod is my own work**. Its line under it says what happens when it
is off: "Off: the items are marked as someone else's and cannot be shipped in a zip."

- **On**: the items are yours to ship. Check it only for your own work, or work you have permission for.
- **Off**: the converted items carry a marker that says they are not your own work. The TubeKit window's **Problems**
  says so after the import, in a note that starts `The converter marked these items as not your own work.` and ends
  `A profile makes a zip of them only when Converted Items Are Mine is on.`

You can build such items, install them into your own RETUBED, and test them. Only a zip for players is refused.

## What the zip refuses

When a mod holds converted items that are not marked as yours, every build writes a marker, `tubekit.origin.json`,
into its item package. The marker says where the items came from, and `"shippable": false`.

- **In Unity**, every build puts a warning in **Problems**. It says that the items came from a converted mod that is
  not marked as yours, and that the package's origin marker stops TubeKit's packager from making the zip.
- **The packager** then refuses the zip, with a line for the marker that starts `items/tubekit.origin.json: It holds
  content converted from`, and the last line `Not packaged: 1 problem(s).` A code project's `package.cmd` refuses the
  same way, for every `tubekit.origin.json` in it that does not say `"shippable": true`.
- **Anything under a `cache` folder** never ships either: the packager names the file and says
  `build leftovers and cache files never ship.` A mod that converts on the player's PC keeps its results in a cache
  there.

[Make the players' zip](release-make-zip.md#what-it-refuses) lists every refusal.

## When the items are yours after all

When you left **This mod is my own work** off but the mod is yours, or you have the author's permission:

1. Select your mod's profile in the Project window.
2. Turn on **Converted Items Are Mine**, the last field of the profile.

The zip is then made. **Problems** keeps a warning that the items came from a converted mod that was not marked as
yours, with `Turn that setting off if they are not.` at its end, so you see it at every build.

Content converted from the first game's own files is never yours to ship, with this setting on or off. Its warning
says that it `holds content from the first game's own files, which is never yours to ship`.

## Next

- [Open an H3VR mod in Unity](convert-h3vr-mod.md): the import, with the box this page is about.
- [Rights](../PORTING_H3VR.md#rights) in the porting guide, and [Whose content it is](../UNITY.md#importing-an-h3vr-mod)
  in TubeKit for Unity's manual.
