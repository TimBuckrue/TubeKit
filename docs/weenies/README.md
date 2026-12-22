# TubeKit 4 Weenies

Step by step guides to making mods for RETUBED with TubeKit, with pictures. You need no code for items, guns, hand
shapes, and levels: you make them in the Unity editor. Code is for settings pages, buttons, campaigns, and anything of
your own.

New here? Read **Start here** in order, up to [Your first mod, start to finish](start-first-mod.md). Looking for one
thing? Use the [I want to...](#i-want-to) table at the bottom, or the [glossary](glossary.md) for a word you do not
know.

The rest of TubeKit's documentation, for when you need every detail, is in
[docs](../../README.md#documentation).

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
| [A prop from your own model](item-prop-from-model.md) <!-- page: item-prop-from-model.md --> | Your model turned into an item you can pick up and throw. |
| [Materials and textures](item-materials.md) <!-- page: item-materials.md --> | Colors, textures, metal, roughness, glow, and see-through parts that look right in the game. |
| [Colliders and surfaces](item-colliders-surfaces.md) <!-- page: item-colliders-surfaces.md --> | The shape the game feels, and what bullets and hands hit. |
| [Grab points](item-grab-points.md) <!-- page: item-grab-points.md --> | Where hands hold the item, copied from a game item's hold. |
| [Sounds](item-sounds.md) <!-- page: item-sounds.md --> | The sounds your item makes when it hits something, clicks onto a rail, or flips its switch. |
| [The VendO entry](item-vendo-entry.md) <!-- page: item-vendo-entry.md --> | The item's name, type, folder, related items, and description in the VendO. |
| [The VendO picture](item-vendo-picture.md) <!-- page: item-vendo-picture.md --> | A picture of the item for the VendO, taken in Unity. |
| [Sell a prop or an attachment in the Hub](item-hub-facility.md) <!-- page: item-hub-facility.md --> | A price, an unlock level, and a chance to find the item on a chip in Facility runs. |
| [A rail attachment](item-rail-attachment.md) <!-- page: item-rail-attachment.md --> | An item that clicks onto a gun's rail. |
| [A rail light with a switch](item-rail-light.md) <!-- page: item-rail-light.md --> | A flashlight for a rail, switched on and off with a button. |
| [A rail laser](item-rail-laser.md) <!-- page: item-rail-laser.md --> | The game's own laser on your attachment: a beam, a dot, and B or Y to switch it. |
| [A reflex or holographic sight](item-reflex-sight.md) <!-- page: item-reflex-sight.md --> | A red dot sight whose reticle stays on the aim point, with a reticle of your own. |
| [A scope](item-scope.md) <!-- page: item-scope.md --> | A magnified scope with a zoom ring the hand twists. |
| [A foregrip](item-foregrip.md) <!-- page: item-foregrip.md --> | A grip under the barrel that the second hand holds to aim the gun. |
| [A mount on an item](item-mount-on-item.md) <!-- page: item-mount-on-item.md --> | A riser that carries a rail of its own for other attachments. |
| [A mount type of your own](item-mount-type.md) <!-- page: item-mount-type.md --> | A rail only your own attachments fit, such as a dovetail. |
| [A glove skin](item-glove-skin.md) <!-- page: item-glove-skin.md --> | Gloves of your own look on a game glove, worn on both hands. |
| [Checks and how to fix them](item-checks.md) <!-- page: item-checks.md --> | What the Problems list says, and the buttons that fix it for you. |

## Change the game's sounds

| Page | What it does |
| --- | --- |
| [Find a sound's name](sound-find-names.md) <!-- page: sound-find-names.md --> | The name of the game sound you want to replace, written into the log as it plays. |
| [Replace a game sound](sound-replace.md) <!-- page: sound-replace.md --> | One of the game's sounds replaced everywhere by a file of your own, with no code. |
| [A sound for one gun only](sound-one-gun.md) <!-- page: sound-one-gun.md --> | Your pistol fires with a shot of its own, and every other gun keeps the game's. |

## Make a gun, a magazine, or a round

| Page | What it does |
| --- | --- |
| [How guns are made: templates](gun-templates.md) <!-- page: gun-templates.md --> | Why a gun starts from one of the game's guns, which guns can be templates, and the template sheet that shows where their parts are. |
| [Your first pistol](gun-first-pistol.md) <!-- page: gun-first-pistol.md --> | A pistol of your own look that fires in the game. |
| [A rifle](gun-rifle.md) <!-- page: gun-rifle.md --> | A rifle on the game's M4A1, in semi-automatic and automatic. |
| [A pump shotgun](gun-pump.md) <!-- page: gun-pump.md --> | A shotgun on the game's Model37, worked by its fore-end. |
| [A bolt-action rifle](gun-bolt-action.md) <!-- page: gun-bolt-action.md --> | A rifle on the game's M24A1, worked by its bolt. |
| [A break-action shotgun](gun-break-action.md) <!-- page: gun-break-action.md --> | A shotgun loaded with its barrel broken open. |
| [A rolling-block rifle](gun-rolling-block.md) <!-- page: gun-rolling-block.md --> | A rifle loaded with its block rolled back. |
| [A revolver](gun-revolver.md) <!-- page: gun-revolver.md --> | A revolver on the game's Python, loaded with its cylinder swung out. |
| [A magazine](gun-magazine.md) <!-- page: gun-magazine.md --> | A magazine with its own look, capacity, and rounds you see. |
| [A round](gun-round.md) <!-- page: gun-round.md --> | A cartridge with its own look, speed, and damage. |
| [A cartridge of your own](gun-own-cartridge.md) <!-- page: gun-own-cartridge.md --> | A caliber and a magazine fit that only your round, magazine, and gun use. |
| [Parts and points](gun-parts-and-points.md) <!-- page: gun-parts-and-points.md --> | Which of your parts moves as the slide, the bolt, or the cylinder, where the muzzle is, and a rail of the gun's own. |
| [Sell it in the Hub and the Facility](gun-hub-facility.md) <!-- page: gun-hub-facility.md --> | A price, an unlock level, and a chance to find it on a chip in Facility runs. |

## Shape the hands

| Page | What it does |
| --- | --- |
| [Read the hands from your game](hand-read-hands.md) <!-- page: hand-read-hands.md --> | The hand sheet that lets Unity draw the game's hand. |
| [Shape the hand on a prop](hand-shape-prop.md) <!-- page: hand-shape-prop.md --> | Fingers that close around your item's grip. |
| [Shape the hand on a gun](hand-shape-gun.md) <!-- page: hand-shape-gun.md --> | The grip, the trigger finger, and both hands. |

## Make a level in Unity

| Page | What it does |
| --- | --- |
| [Your first level](level-first.md) <!-- page: level-first.md --> | A level of your own in the Hub's sandbox panel, made in Unity with no code, tested, and walked in. |
| [Light, sky, and fog](level-light-sky-fog.md) <!-- page: level-light-sky-fog.md --> | The sun, the sky, the light from every side, fog, lamps, and how many lamps the game draws. |
| [Floors, walls, and what bullets hit](level-floors-colliders.md) <!-- page: level-floors-colliders.md --> | Your own shapes and models in a level, their colliders, and their surfaces. |
| [Where the player starts and the VendO stands](level-start-and-vendo.md) <!-- page: level-start-and-vendo.md --> | The Player Start and the VendO Place, and the floor under them. |
| [Sound, draw distance, and the pause menu](level-sound-and-distance.md) <!-- page: level-sound-and-distance.md --> | How far the player sees, Return To Hub, and the level's gunshot tail, reverb, and ambience. |
| [The level's checks and their fixes](level-checks.md) <!-- page: level-checks.md --> | Every message about a level, and the buttons that fix it for you. |
| [What a level cannot have yet](level-cannot-have.md) <!-- page: level-cannot-have.md --> | Baked light, enemies, moving parts, and what to do meanwhile. |

## Convert a mod from H3VR

| Page | What it does |
| --- | --- |
| [Open an H3VR mod in Unity](convert-h3vr-mod.md) <!-- page: convert-h3vr-mod.md --> | A first-game mod turned into prefabs you can change and ship. |
| [Converted guns](convert-guns.md) <!-- page: convert-guns.md --> | The rows of converted rounds, magazines, and guns, their templates, and Convert Again. |
| [Whose work you may ship](convert-whose-work.md) <!-- page: convert-whose-work.md --> | What you may put in a zip, and what TubeKit refuses. |

## Write code

| Page | What it does |
| --- | --- |
| [Your first code mod](code-first-mod.md) <!-- page: code-first-mod.md --> | A switch on a page of the game's ConfiguR app, from an empty folder to the game. |
| [The code project, file by file](code-project.md) <!-- page: code-project.md --> | tubekit.json, the .cmd files, and the plugin file. |
| [A settings page](code-settings-page.md) <!-- page: code-settings-page.md --> | Toggles, choices, sliders, buttons, and labels in ConfiguR. |
| [The wrist menu](code-wrist-menu.md) <!-- page: code-wrist-menu.md --> | Your settings on the wrist menu's MODS tab, and buttons of your own there. |
| [A VendO item in code](code-vendo-item.md) <!-- page: code-vendo-item.md --> | An item the VendO lists and spawns, with a picture. |
| [VendO folders](code-vendo-folders.md) <!-- page: code-vendo-folders.md --> | A folder of your own in the VendO. |
| [VendO buttons](code-vendo-buttons.md) <!-- page: code-vendo-buttons.md --> | Buttons on the VendO's main page, in code or in Unity. |
| [Items built in code](code-runtime-item.md) <!-- page: code-runtime-item.md --> | A prop or an attachment built while the game runs. |
| [Code with a Unity mod](code-with-unity.md) <!-- page: code-with-unity.md --> | Your own code in a mod whose items you made in Unity. |
| [A sandbox level](code-sandbox-level.md) <!-- page: code-sandbox-level.md --> | A level of your own in the Hub's sandbox panel. |
| [Asset bundles and shaders](code-bundles.md) <!-- page: code-bundles.md --> | Your own bundles, and the game's own shaders. |
| [Work at first start](code-first-start-task.md) <!-- page: code-first-start-task.md --> | Slow work in the background with a progress bar, done once. |
| [Convert on the player's PC](code-convert-on-player-pc.md) <!-- page: code-convert-on-player-pc.md --> | First-game content converted from the player's own files. |
| [When TubeKit has no call for it](code-game-patch.md) <!-- page: code-game-patch.md --> | Finding the game's classes and patching the game, small and safe. |

## Test your mod

| Page | What it does |
| --- | --- |
| [Test in Game from Unity](test-in-game-unity.md) <!-- page: test-in-game-unity.md --> | The game checks your items on the desktop and takes their pictures, no headset needed. |
| [A self-test in code](test-self-test.md) <!-- page: test-self-test.md --> | Checks of your own that run in the game on the desktop. |
| [Fire a gun in a test](test-fire-a-gun.md) <!-- page: test-fire-a-gun.md --> | A test that loads, fires, and checks a gun with no hands. |
| [Check a hand shape in a test](test-hand-shape.md) <!-- page: test-hand-shape.md --> | A test that shows the hand on a grip and takes its picture. |

## Release your mod

| Page | What it does |
| --- | --- |
| [Names and version numbers](release-versions.md) <!-- page: release-versions.md --> | The GUID, the zip's name, and when to raise which number. |
| [Make the players' zip](release-make-zip.md) <!-- page: release-make-zip.md --> | Make Zip or package.cmd, and what they refuse. |
| [Share it on GitHub](release-github.md) <!-- page: release-github.md --> | A release with the zip, a place in the Mods page's Mod browser, and what players do to install it. |
| [Updates players get by themselves](release-auto-update.md) <!-- page: release-auto-update.md --> | A mod that RETUBED offers to update when you release a new version. |
| [When a player has no TubeKit](release-needs-tubekit.md) <!-- page: release-needs-tubekit.md --> | What players see, and what to write in your release notes. |

## Make a Facility campaign

| Page | What it does |
| --- | --- |
| [What a custom campaign is](campaign-about.md) <!-- page: campaign-about.md --> | A row of your own on the Hub's Facility panel, with stages and loadouts. |
| [Your first campaign](campaign-first.md) <!-- page: campaign-first.md --> | A three stage campaign written in campaigns.json. |
| [A stage's loot](campaign-loot.md) <!-- page: campaign-loot.md --> | What one stage's VendOs and rooms hold, without changing the game's own levels. |
| [A stage's enemies](campaign-enemies.md) <!-- page: campaign-enemies.md --> | Which enemies one stage spawns, how many, and whether they come back. |
| [Find the game's names for a campaign](campaign-game-names.md) <!-- page: campaign-game-names.md --> | Your game's levels, loot, encounters, and Sosigs, listed from your own game. |
| [Check a campaign and fix its floors](campaign-check-and-bake.md) <!-- page: campaign-check-and-bake.md --> | The offline check, its messages, and a fixed floor for every stage. |

## When something goes wrong

| Page | What it does |
| --- | --- |
| [My mod does not load](fix-mod-does-not-load.md) <!-- page: fix-mod-does-not-load.md --> | The Mods page, the log, and the usual causes. |
| [The build fails](fix-build-fails.md) <!-- page: fix-build-fails.md --> | Every build and zip message, and what to do. |
| [Unity says something is wrong](fix-unity-messages.md) <!-- page: fix-unity-messages.md --> | Every TubeKit message in Unity, and what to do. |
| [The test failed](fix-test-failed.md) <!-- page: fix-test-failed.md --> | Reading the FAIL lines and the pictures. |
| [My item looks or acts wrong](fix-item-looks-wrong.md) <!-- page: fix-item-looks-wrong.md --> | Black, floating, upside down, too big, or falling through the floor. |
| [After a game update](fix-after-game-update.md) <!-- page: fix-after-game-update.md --> | What to read again, and what TubeKit turns off by itself. |
| [Report a bug](fix-report-a-bug.md) <!-- page: fix-report-a-bug.md --> | The files to attach and where to send them. |

## Reference

| Page | What it does |
| --- | --- |
| [Menus, windows, and buttons](ref-menus-windows.md) <!-- page: ref-menus-windows.md --> | Every TubeKit menu item, window, and button in Unity. |
| [Components](ref-components.md) <!-- page: ref-components.md --> | Every TubeKit component and each of its fields. |
| [The mod profile](ref-mod-profile.md) <!-- page: ref-mod-profile.md --> | Each field of a mod profile. |
| [tubekit.json](ref-tubekit-json.md) <!-- page: ref-tubekit-json.md --> | Each field of a code project's tubekit.json. |
| [Commands](ref-commands.md) <!-- page: ref-commands.md --> | Every tubekit.py command, in one table. |
| [Game IDs](ref-game-ids.md) <!-- page: ref-game-ids.md --> | Finding the IDs of the game's items, folders, surfaces, levels, and Facility content. |
| [Files you write](ref-files.md) <!-- page: ref-files.md --> | Item packages, campaigns.json, template sheets, and hand sheets. |
| [The code API by task](ref-code-api.md) <!-- page: ref-code-api.md --> | Which part of the API reference answers which task. |
| [Not yet](not-yet.md) <!-- page: not-yet.md --> | What TubeKit cannot do yet, and what is coming. |
| [Glossary](glossary.md) <!-- page: glossary.md --> | Every word these pages use that you may not know. |

## I want to...

| I want to | Read |
| --- | --- |
| put a gun in the game, and I have a model | [Your first pistol](gun-first-pistol.md) <!-- find: gun-first-pistol.md --> |
| make a shotgun, a bolt-action rifle, or a revolver | [How guns are made: templates](gun-templates.md) <!-- find: gun-templates.md --> |
| give my gun a magazine of its own | [A magazine](gun-magazine.md) <!-- find: gun-magazine.md --> |
| make ammunition only my gun takes | [A cartridge of your own](gun-own-cartridge.md) <!-- find: gun-own-cartridge.md --> |
| put a thing I can pick up in the game | [A prop from your own model](item-prop-from-model.md) <!-- find: item-prop-from-model.md --> |
| put a flashlight or a scope mount on a rail | [A rail attachment](item-rail-attachment.md) <!-- find: item-rail-attachment.md --> |
| put a laser on a gun | [A rail laser](item-rail-laser.md) <!-- find: item-rail-laser.md --> |
| make a red dot sight or a scope | [A reflex or holographic sight](item-reflex-sight.md) <!-- find: item-reflex-sight.md --> |
| make a foregrip | [A foregrip](item-foregrip.md) <!-- find: item-foregrip.md --> |
| make a rail only my attachments fit | [A mount type of your own](item-mount-type.md) <!-- find: item-mount-type.md --> |
| give my item a texture or make it glow | [Materials and textures](item-materials.md) <!-- find: item-materials.md --> |
| make gloves of my own look | [A glove skin](item-glove-skin.md) <!-- find: item-glove-skin.md --> |
| change how the hand holds my item | [Shape the hand on a prop](hand-shape-prop.md) <!-- find: hand-shape-prop.md --> |
| change a sound of the game | [Replace a game sound](sound-replace.md) <!-- find: sound-replace.md --> |
| give my gun a shot of its own | [A sound for one gun only](sound-one-gun.md) <!-- find: sound-one-gun.md --> |
| bring my H3VR mod over | [Open an H3VR mod in Unity](convert-h3vr-mod.md) <!-- find: convert-h3vr-mod.md --> |
| sell my gun in the Hub | [Sell it in the Hub and the Facility](gun-hub-facility.md) <!-- find: gun-hub-facility.md --> |
| sell a prop or an attachment in the Hub | [Sell a prop or an attachment in the Hub](item-hub-facility.md) <!-- find: item-hub-facility.md --> |
| fix what the Problems list says | [Checks and how to fix them](item-checks.md) <!-- find: item-checks.md --> |
| add a settings page to my mod | [A settings page](code-settings-page.md) <!-- find: code-settings-page.md --> |
| add a button to the wrist menu | [The wrist menu](code-wrist-menu.md) <!-- find: code-wrist-menu.md --> |
| make a level, with no code | [Your first level](level-first.md) <!-- find: level-first.md --> |
| make a level in code | [A sandbox level](code-sandbox-level.md) <!-- find: code-sandbox-level.md --> |
| make my own campaign | [What a custom campaign is](campaign-about.md) <!-- find: campaign-about.md --> |
| change the loot or the enemies of a Facility level | [A stage's loot](campaign-loot.md) <!-- find: campaign-loot.md --> |
| test my mod without a headset | [Test in Game from Unity](test-in-game-unity.md) <!-- find: test-in-game-unity.md --> |
| give my mod to other players | [Make the players' zip](release-make-zip.md) <!-- find: release-make-zip.md --> |
| have my mod update itself | [Updates players get by themselves](release-auto-update.md) <!-- find: release-auto-update.md --> |
| find out why my mod does not load | [My mod does not load](fix-mod-does-not-load.md) <!-- find: fix-mod-does-not-load.md --> |
| find a game item's or a surface's ID | [Game IDs](ref-game-ids.md) <!-- find: ref-game-ids.md --> |
| find what a menu item or a button does | [Menus, windows, and buttons](ref-menus-windows.md) <!-- find: ref-menus-windows.md --> |
| know what a word means | [Glossary](glossary.md) <!-- find: glossary.md --> |
