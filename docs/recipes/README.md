# Recipes

One task each. Every code recipe is a complete mod file that builds as it is, with what you see in the game and the
notes that matter. A test compiles each one against TubeKit, so they stay true. The Unity editor's recipes need no
code.

New to TubeKit? Start with [Your first code mod](../weenies/code-first-mod.md). Working with an LLM? Give it [LLM.md](../LLM.md) first.

## Settings

| Recipe | Task |
| --- | --- |
| [settings-page.md](settings-page.md) | A ConfiguR page with a toggle, choices, sliders, a button, and a label |
| [wrist-menu.md](wrist-menu.md) | Settings on the wrist menu's RETUBED tab, a row locked in runs, a page kept off it, and buttons of the mod's own |

## The VendO

| Recipe | Task |
| --- | --- |
| [vendo-item.md](vendo-item.md) | An item with a picture you made |
| [vendo-picture.md](vendo-picture.md) | An item with a picture TubeKit draws |
| [vendo-folders.md](vendo-folders.md) | A folder of your own inside a game folder, and a game folder renamed |
| [vendo-button.md](vendo-button.md) | Buttons on the VendO's main page that run code or open a settings page, a folder, or an item |
| [hub-item.md](hub-item.md) | A magazine sold in the Hub from a player level, and on a chip in the Facility |

## Levels

| Recipe | Task |
| --- | --- |
| [sandbox-level.md](sandbox-level.md) | A sandbox level in the Hub's panel, built in code |
| [level-placeholder.md](level-placeholder.md) | A placeholder tile while levels prepare |
| [Your first level](../weenies/level-first.md) | A sandbox level made as a scene in the Unity editor, with no code |

## The Facility

| Recipe | Task |
| --- | --- |
| [custom-campaign.md](custom-campaign.md) | A campaign of your own on the Hub's Facility panel, with priced loadouts, a fixed floor, a key card door, and a stage with no way home |
| [campaign-loot-and-enemies.md](campaign-loot-and-enemies.md) | A campaign stage's own loot (more ammunition, a mod pistol in the VendOs) and enemies (bigger packs, no repopulation) |

## Items

| Recipe | Task |
| --- | --- |
| [runtime-item.md](runtime-item.md) | A physical prop built at run time |
| [rail-attachment.md](rail-attachment.md) | A rail attachment built at run time |
| [rail-light.md](rail-light.md) | A rail light with a switch, as data only and in code |
| [laser.md](laser.md) | A rail laser that works as the game's, as data only and in code |
| [reflex-sight.md](reflex-sight.md) | A reflex sight with a reticle of your own |
| [scope.md](scope.md) | A scope with a zoom ring |
| [mount-type.md](mount-type.md) | A mount type of your own, a riser, and an attachment that fits only it |
| [item-package.md](item-package.md) | Items from an item package |
| [gun-from-template.md](gun-from-template.md) | A gun, a magazine, and a round on game templates, in a package written by hand |
| [hand-shapes-by-hand.md](hand-shapes-by-hand.md) | Hand shapes on a prop's grip and a gun's grip and trigger press, in a package written by hand |
| [material.md](material.md) | Materials on the game's own shader |

## Sounds

| Recipe | Task |
| --- | --- |
| [sound-replacement.md](sound-replacement.md) | The game's sounds replaced: a shot for one gun only, impacts on one surface, a sound muted in one level |

## In the Unity editor

No code: items set up on prefabs, and levels made as scenes, with TubeKit for Unity. See [UNITY.md](../UNITY.md).

| Recipe | Task |
| --- | --- |
| [A prop from your own model](../weenies/item-prop-from-model.md) | A prop from a model to the game |
| [A rail attachment](../weenies/item-rail-attachment.md) | A rail attachment |
| [A rail light with a switch](../weenies/item-rail-light.md) | A rail light with a switch |
| [unity-laser.md](unity-laser.md) | A rail laser |
| [unity-reflex-sight.md](unity-reflex-sight.md) | A reflex sight with a reticle of your own |
| [unity-scope.md](unity-scope.md) | A scope with a zoom ring |
| [unity-mount-type.md](unity-mount-type.md) | A mount type of your own |
| [Your first pistol](../weenies/gun-first-pistol.md) | A pistol on a game gun as its template |
| [A rifle](../weenies/gun-rifle.md) | A rifle on the game's M4A1 |
| [A pump shotgun](../weenies/gun-pump.md) | A pump shotgun on a game pump gun |
| [A bolt-action rifle](../weenies/gun-bolt-action.md) | A bolt-action rifle on a game bolt action |
| [A break-action shotgun](../weenies/gun-break-action.md) | A break-action shotgun on a game break action |
| [A rolling-block rifle](../weenies/gun-rolling-block.md) | A rolling-block rifle on a game rolling block |
| [A revolver](../weenies/gun-revolver.md) | A revolver on a game revolver |
| [A magazine](../weenies/gun-magazine.md) | A magazine on a game magazine as its template |
| [A round](../weenies/gun-round.md) | A round on a game round as its template |
| [A cartridge of your own](../weenies/gun-own-cartridge.md) | A caliber and a magazine fit of your own, with a round, a magazine, and a pistol for them |
| [Shape the hand on a prop](../weenies/hand-shape-prop.md) | The hands shaped on a prop's grip, on the game's hand in the Scene view |
| [Shape the hand on a gun](../weenies/hand-shape-gun.md) | The hands shaped on a gun's grip and its states, such as the trigger pressed |
| [The VendO picture](../weenies/item-vendo-picture.md) | A VendO picture taken in the editor |
| [Open an H3VR mod in Unity](../weenies/convert-h3vr-mod.md) | An H3VR mod opened as prefabs |

## Shaders and bundles

| Recipe | Task |
| --- | --- |
| [shader-bundle.md](shader-bundle.md) | Load a shader bundle and use a shader from it |
| [game-shader.md](game-shader.md) | Get the game's own shaders |

## Background work and the first game

| Recipe | Task |
| --- | --- |
| [first-start-task.md](first-start-task.md) | First-start work in the background, with progress and a cache |
| [port-from-h3vr.md](port-from-h3vr.md) | Convert first-game content on the player's PC |

## Testing and release

| Recipe | Task |
| --- | --- |
| [self-test.md](self-test.md) | A self-test, run on the desktop |
| [firearm-test.md](firearm-test.md) | Fire a gun in a self-test, without hands |
| [hand-shape-test.md](hand-shape-test.md) | Check a hand shape on a grip in a self-test |
| [release.md](release.md) | Package and release a mod |
| [needs-tubekit.md](needs-tubekit.md) | State that a mod needs TubeKit, and what players see when it is missing |

## Beyond TubeKit

| Recipe | Task |
| --- | --- |
| [game-patch.md](game-patch.md) | Patch the game directly, small and isolated, when TubeKit has no call |
| [find-game-api.md](find-game-api.md) | Find a game class or method with gameapi |
