# TubeKit 4 Weenies

Step by step guides to making mods for RETUBED with TubeKit, with pictures. You need no code for items, guns, and hand
shapes: you make them in the Unity editor. Code is for settings pages, buttons, levels, and anything of your own.

New here? Read the first four pages of **Start here** in order. Looking for one thing? Use the
[I want to...](#i-want-to) table at the bottom, or the [glossary](glossary.md) for a word you do not know.

Pages marked "(not written yet)" are planned. The rest of TubeKit's documentation, for when you need every detail, is
in [docs](../../README.md#documentation).

## Start here

| Page | What it does |
| --- | --- |
| [What TubeKit is](start-what-is-tubekit.md) <!-- page: start-what-is-tubekit.md --> | What TubeKit makes, what it does not, and which pages to read for what you want. |
| [What you need](start-what-you-need.md) <!-- page: start-what-you-need.md --> | The PC, RETUBED, and Unity you need, and what you never need. |
| [Turn mods on and install TubeKit](start-install-tubekit.md) <!-- page: start-install-tubekit.md --> | Mods on in RETUBED, and TubeKit's zip installed on the Mods page. |
| [Install Unity](start-install-unity.md) <!-- page: start-install-unity.md --> | Unity 6000.3.3f1, the one version TubeKit works with. |
| [Make a Unity project for your mod](start-unity-project.md) <!-- page: start-unity-project.md --> | A new project with TubeKit for Unity, set up and pointed at RETUBED. |
| [Your first mod, start to finish](start-first-mod.md) <!-- page: start-first-mod.md --> | A crate made in Unity, built, installed, and spawned from the VendO in the game. |
| [A tour of the TubeKit window](start-tubekit-window.md) <!-- page: start-tubekit-window.md --> | Every part of the window you build, check, and test from. |
| [Where everything goes](start-where-files-go.md) <!-- page: start-where-files-go.md --> | Your project, the build folder, RETUBED's mod folders, and the logs. |
| [Coming from MeatKit](start-from-meatkit.md) <!-- page: start-from-meatkit.md --> | What is the same as making mods for the first game, and what is new. |

## Make an item in Unity

| Page | What it does |
| --- | --- |
| A prop from your own model (not written yet) <!-- page: item-prop-from-model.md --> | Your model turned into an item you can pick up and throw. |
| Materials and textures (not written yet) <!-- page: item-materials.md --> | Colors, textures, metal, roughness, glow, and see-through parts that look right in the game. |
| Colliders and surfaces (not written yet) <!-- page: item-colliders-surfaces.md --> | The shape the game feels, and what bullets and hands hit. |
| Grab points (not written yet) <!-- page: item-grab-points.md --> | Where hands hold the item, copied from a game item's hold. |
| [Sounds](item-sounds.md) <!-- page: item-sounds.md --> | The sounds your item makes when it hits something, clicks onto a rail, or flips its switch. |
| The VendO entry (not written yet) <!-- page: item-vendo-entry.md --> | The item's name, type, folder, related items, and description in the VendO. |
| The VendO picture (not written yet) <!-- page: item-vendo-picture.md --> | A picture of the item for the VendO, taken in Unity. |
| A rail attachment (not written yet) <!-- page: item-rail-attachment.md --> | An item that clicks onto a gun's rail. |
| A rail light with a switch (not written yet) <!-- page: item-rail-light.md --> | A flashlight for a rail, switched on and off with a button. |
| Checks and how to fix them (not written yet) <!-- page: item-checks.md --> | What the Problems list says, and the buttons that fix it for you. |

## Make a gun, a magazine, or a round

| Page | What it does |
| --- | --- |
| How guns are made: templates (not written yet) <!-- page: gun-templates.md --> | Why a gun starts from one of the game's guns, and the template sheet that shows where its parts are. |
| Your first pistol (not written yet) <!-- page: gun-first-pistol.md --> | A pistol of your own look that fires in the game. |
| A rifle (not written yet) <!-- page: gun-rifle.md --> | A rifle on the game's M4A1. |
| A magazine (not written yet) <!-- page: gun-magazine.md --> | A magazine with its own look, capacity, and rounds you see. |
| A round (not written yet) <!-- page: gun-round.md --> | A cartridge with its own look, speed, and damage. |
| A cartridge of your own (not written yet) <!-- page: gun-own-cartridge.md --> | A caliber and a magazine fit that only your round, magazine, and gun use. |
| Parts and points (not written yet) <!-- page: gun-parts-and-points.md --> | Which of your parts moves as the slide, where the muzzle is, and a rail of the gun's own. |
| Sell it in the Hub and the Facility (not written yet) <!-- page: gun-hub-facility.md --> | A price, an unlock level, and a chance to find it on a chip in Facility runs. |

## Change the game's sounds

| Page | What it does |
| --- | --- |
| [Find a sound's name](sound-find-names.md) <!-- page: sound-find-names.md --> | The name of the game sound you want to replace, written into the log as it plays. |
| [Replace a game sound](sound-replace.md) <!-- page: sound-replace.md --> | One of the game's sounds replaced everywhere by a file of your own, with no code. |
| [A sound for one gun only](sound-one-gun.md) <!-- page: sound-one-gun.md --> | Your pistol fires with a shot of its own, and every other gun keeps the game's. |

## Shape the hands

| Page | What it does |
| --- | --- |
| Read the hands from your game (not written yet) <!-- page: hand-read-hands.md --> | The hand sheet that lets Unity draw the game's hand. |
| Shape the hand on a prop (not written yet) <!-- page: hand-shape-prop.md --> | Fingers that close around your item's grip. |
| Shape the hand on a gun (not written yet) <!-- page: hand-shape-gun.md --> | The grip, the trigger finger, and both hands. |

## Convert a mod from H3VR

| Page | What it does |
| --- | --- |
| Open an H3VR mod in Unity (not written yet) <!-- page: convert-h3vr-mod.md --> | A first-game mod turned into prefabs you can change and ship. |
| Converted guns (not written yet) <!-- page: convert-guns.md --> | The rows of converted rounds, magazines, and guns, their templates, and Convert Again. |
| Whose work you may ship (not written yet) <!-- page: convert-whose-work.md --> | What you may put in a zip, and what TubeKit refuses. |

## Write code

| Page | What it does |
| --- | --- |
| Your first code mod (not written yet) <!-- page: code-first-mod.md --> | A switch on a page of the game's ConfiguR app, from an empty folder to the game. |
| The code project, file by file (not written yet) <!-- page: code-project.md --> | tubekit.json, the .cmd files, and the plugin file. |
| A settings page (not written yet) <!-- page: code-settings-page.md --> | Toggles, choices, sliders, buttons, and labels in ConfiguR. |
| The wrist menu (not written yet) <!-- page: code-wrist-menu.md --> | Your settings on the wrist menu's MODS tab, and buttons of your own there. |
| A VendO item in code (not written yet) <!-- page: code-vendo-item.md --> | An item the VendO lists and spawns, with a picture. |
| VendO folders (not written yet) <!-- page: code-vendo-folders.md --> | A folder of your own in the VendO. |
| VendO buttons (not written yet) <!-- page: code-vendo-buttons.md --> | Buttons on the VendO's main page, in code or in Unity. |
| Items built in code (not written yet) <!-- page: code-runtime-item.md --> | A prop or an attachment built while the game runs. |
| Code with a Unity mod (not written yet) <!-- page: code-with-unity.md --> | Your own code in a mod whose items you made in Unity. |
| A sandbox level (not written yet) <!-- page: code-sandbox-level.md --> | A level of your own in the Hub's sandbox panel. |
| Asset bundles and shaders (not written yet) <!-- page: code-bundles.md --> | Your own bundles, and the game's own shaders. |
| Work at first start (not written yet) <!-- page: code-first-start-task.md --> | Slow work in the background with a progress bar, done once. |
| Convert on the player's PC (not written yet) <!-- page: code-convert-on-player-pc.md --> | First-game content converted from the player's own files. |
| When TubeKit has no call for it (not written yet) <!-- page: code-game-patch.md --> | Finding the game's classes and patching the game, small and safe. |

## Test your mod

| Page | What it does |
| --- | --- |
| Test in Game from Unity (not written yet) <!-- page: test-in-game-unity.md --> | The game checks your items on the desktop and takes their pictures, no headset needed. |
| A self-test in code (not written yet) <!-- page: test-self-test.md --> | Checks of your own that run in the game on the desktop. |
| Fire a gun in a test (not written yet) <!-- page: test-fire-a-gun.md --> | A test that loads, fires, and checks a gun with no hands. |
| Check a hand shape in a test (not written yet) <!-- page: test-hand-shape.md --> | A test that shows the hand on a grip and takes its picture. |

## Release your mod

| Page | What it does |
| --- | --- |
| Names and version numbers (not written yet) <!-- page: release-versions.md --> | The GUID, the zip's name, and when to raise which number. |
| Make the players' zip (not written yet) <!-- page: release-make-zip.md --> | Make Zip or package.cmd, and what they refuse. |
| Share it on GitHub (not written yet) <!-- page: release-github.md --> | A release with the zip, and what players do to install it. |
| Updates players get by themselves (not written yet) <!-- page: release-auto-update.md --> | A mod that RETUBED offers to update when you release a new version. |
| When a player has no TubeKit (not written yet) <!-- page: release-needs-tubekit.md --> | What players see, and what to write in your release notes. |

## Make a Facility campaign

| Page | What it does |
| --- | --- |
| What a custom campaign is (not written yet) <!-- page: campaign-about.md --> | A row of your own on the Hub's Facility panel, with stages and loadouts. |
| Your first campaign (not written yet) <!-- page: campaign-first.md --> | A three stage campaign written in campaigns.json. |
| Check a campaign and fix its floors (not written yet) <!-- page: campaign-check-and-bake.md --> | The offline check, and a fixed floor for every stage. |

## When something goes wrong

| Page | What it does |
| --- | --- |
| My mod does not load (not written yet) <!-- page: fix-mod-does-not-load.md --> | The log, the Mods page, and the five usual causes. |
| The build fails (not written yet) <!-- page: fix-build-fails.md --> | Every build and zip message, and what to do. |
| Unity says something is wrong (not written yet) <!-- page: fix-unity-messages.md --> | Every TubeKit message in Unity, and what to do. |
| The test failed (not written yet) <!-- page: fix-test-failed.md --> | Reading the FAIL lines and the pictures. |
| My item looks or acts wrong (not written yet) <!-- page: fix-item-looks-wrong.md --> | Black, floating, upside down, too big, or falling through the floor. |
| After a game update (not written yet) <!-- page: fix-after-game-update.md --> | What to read again, and what TubeKit turns off by itself. |
| Report a bug (not written yet) <!-- page: fix-report-a-bug.md --> | The files to attach and where to send them. |

## Reference

| Page | What it does |
| --- | --- |
| Menus, windows, and buttons (not written yet) <!-- page: ref-menus-windows.md --> | Every TubeKit menu item, window, and button in Unity. |
| Components (not written yet) <!-- page: ref-components.md --> | Every TubeKit component and each of its fields. |
| The mod profile (not written yet) <!-- page: ref-mod-profile.md --> | Each field of a mod profile. |
| tubekit.json (not written yet) <!-- page: ref-tubekit-json.md --> | Each field of a code project's tubekit.json. |
| Commands (not written yet) <!-- page: ref-commands.md --> | Every tubekit.py command, in one table. |
| Game IDs (not written yet) <!-- page: ref-game-ids.md --> | Finding the IDs of the game's items, folders, surfaces, and levels. |
| Files you write (not written yet) <!-- page: ref-files.md --> | Item packages, campaigns.json, template sheets, and hand sheets. |
| The code API by task (not written yet) <!-- page: ref-code-api.md --> | Which part of the API reference answers which task. |
| [Not yet](not-yet.md) <!-- page: not-yet.md --> | What TubeKit cannot do yet, and what is coming. |
| [Glossary](glossary.md) <!-- page: glossary.md --> | Every word these pages use that you may not know. |

## I want to...

| I want to | Read |
| --- | --- |
| put a gun in the game, and I have a model | Your first pistol (not written yet) <!-- find: gun-first-pistol.md --> |
| put a thing I can pick up in the game | A prop from your own model (not written yet) <!-- find: item-prop-from-model.md --> |
| put a flashlight or a scope mount on a rail | A rail attachment (not written yet) <!-- find: item-rail-attachment.md --> |
| change how the hand holds my item | Shape the hand on a prop (not written yet) <!-- find: hand-shape-prop.md --> |
| change a sound of the game | [Replace a game sound](sound-replace.md) <!-- find: sound-replace.md --> |
| give my gun a shot of its own | [A sound for one gun only](sound-one-gun.md) <!-- find: sound-one-gun.md --> |
| bring my H3VR mod over | Open an H3VR mod in Unity (not written yet) <!-- find: convert-h3vr-mod.md --> |
| sell my gun in the Hub | Sell it in the Hub and the Facility (not written yet) <!-- find: gun-hub-facility.md --> |
| add a settings page to my mod | A settings page (not written yet) <!-- find: code-settings-page.md --> |
| add a button to the wrist menu | The wrist menu (not written yet) <!-- find: code-wrist-menu.md --> |
| make a level | A sandbox level (not written yet) <!-- find: code-sandbox-level.md --> |
| make my own campaign | What a custom campaign is (not written yet) <!-- find: campaign-about.md --> |
| test my mod without a headset | Test in Game from Unity (not written yet) <!-- find: test-in-game-unity.md --> |
| give my mod to other players | Make the players' zip (not written yet) <!-- find: release-make-zip.md --> |
| have my mod update itself | Updates players get by themselves (not written yet) <!-- find: release-auto-update.md --> |
| find out why my mod does not load | My mod does not load (not written yet) <!-- find: fix-mod-does-not-load.md --> |
| know what a word means | [Glossary](glossary.md) <!-- find: glossary.md --> |
