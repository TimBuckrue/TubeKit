# What TubeKit is

What TubeKit makes, what it does not, and which pages to read for what you want.

![A small flashlight made with TubeKit, switched on, on the rail of a rifle in the game's Indoor Range](img/start-what-is-tubekit-rail-light.jpg)

## Mods in RETUBED

RETUBED is the PC VR rebuild of H3VR2. A mod is a file that adds something to the game. RETUBED runs mods that are
BepInEx plugins. BepInEx is the program that loads mods into the game, and a plugin is one mod in the form BepInEx
loads: a `.dll` file. Players install mods on the Mods page of the RETUBED window, and turn them on and off there.

## What TubeKit is

TubeKit is a plugin too: a library that other mods use. It knows how the game works inside, so your mod does not
have to. A player installs TubeKit once, and every mod that needs it uses the same copy.

TubeKit also comes with tools that build your mod, install it into RETUBED, test it, and pack it into a zip for
players. You need no other programs for that: RETUBED brings the compiler and the rest.

## What you can make

| With TubeKit you make | Where to read |
| --- | --- |
| Items to pick up and throw, made from your own 3D model | [Make an item in Unity](README.md#make-an-item-in-unity) |
| Flashlights and other attachments that click onto a gun's rail | [Make an item in Unity](README.md#make-an-item-in-unity) |
| Pistols and rifles of your own look that fire in the game, with their magazines and rounds | [Make a gun, a magazine, or a round](README.md#make-a-gun-a-magazine-or-a-round) |
| How the hand holds your item, finger by finger | [Shape the hands](README.md#shape-the-hands) |
| Your items from a mod for the first game, H3VR, brought over | [Convert a mod from H3VR](README.md#convert-a-mod-from-h3vr) |
| Settings pages, buttons, sandbox levels, and anything of your own, written in C# | [Write code](README.md#write-code) |
| Checks that run in the game on your desktop, with pictures, and no headset | [Test your mod](README.md#test-your-mod) |
| A zip that players install on the Mods page | [Release your mod](README.md#release-your-mod) |

Each row is a group of pages in the [index](README.md).

## Two ways to make a mod

- **In the Unity editor, with no code.** Unity is a free program for making games. TubeKit for Unity adds a window
  and menus to it. You set your item up with a few fields and buttons, then build, test, and install it from one
  window. This is the way for items, guns, and hand shapes. Start with
  [What you need](start-what-you-need.md), then [Your first mod, start to finish](start-first-mod.md).
- **In C#, with a text editor.** C# is the programming language mods are written in. This is the way for settings,
  buttons, levels, and behavior of your own. Start with [What you need](start-what-you-need.md) and
  [Turn mods on and install TubeKit](start-install-tubekit.md).

You can use both in one mod.

## What TubeKit does not do

Some things are not possible yet, such as stocks and bipods of your own, and campaigns of your own are built but
not released. [Not yet](not-yet.md) lists each one, and what to do meanwhile.

## Next

- [What you need](start-what-you-need.md): the programs to install, and the ones you never need.
- [I want to...](README.md#i-want-to): the page for what you want to make.
- [Coming from MeatKit](start-from-meatkit.md): if you made mods for H3VR.
