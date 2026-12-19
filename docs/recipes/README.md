# Recipes

One task each. Every code recipe is a complete mod file that builds as it is, with what you see in the game and the
notes that matter. A test compiles each one against TubeKit, so they stay true. The Unity editor's recipes need no
code.

New to TubeKit? Start with [QUICKSTART.md](../QUICKSTART.md). Working with an LLM? Give it [LLM.md](../LLM.md) first.

## Settings

| Recipe | Task |
| --- | --- |
| [settings-page.md](settings-page.md) | A ConfiguR page with a toggle, choices, sliders, a button, and a label |
| [wrist-menu.md](wrist-menu.md) | Settings on the wrist menu's MODS tab, a row locked in runs, a page kept off it, and buttons of the mod's own |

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

## The Facility

| Recipe | Task |
| --- | --- |
| [custom-campaign.md](custom-campaign.md) | A campaign of your own on the Hub's Facility panel, with priced loadouts, a fixed floor, a key card door, and a stage with no way home |

## Items

| Recipe | Task |
| --- | --- |
| [runtime-item.md](runtime-item.md) | A physical prop built at run time |
| [rail-attachment.md](rail-attachment.md) | A rail attachment built at run time |
| [rail-light.md](rail-light.md) | A rail light with a switch, as data only and in code |
| [item-package.md](item-package.md) | Items from an item package |
| [gun-from-template.md](gun-from-template.md) | A gun, a magazine, and a round on game templates, in a package written by hand |
| [hand-shapes-by-hand.md](hand-shapes-by-hand.md) | Hand shapes on a prop's grip and a gun's grip and trigger press, in a package written by hand |
| [material.md](material.md) | Materials on the game's own shader |

## Sounds

| Recipe | Task |
| --- | --- |
| [sound-replacement.md](sound-replacement.md) | The game's sounds replaced: a shot for one gun only, impacts on one surface, a sound muted in one level |

## In the Unity editor

No code: items set up on prefabs with TubeKit for Unity. See [UNITY.md](../UNITY.md).

| Recipe | Task |
| --- | --- |
| [unity-first-item.md](unity-first-item.md) | A prop from a model to the game |
| [unity-rail-attachment.md](unity-rail-attachment.md) | A rail attachment |
| [unity-rail-light.md](unity-rail-light.md) | A rail light with a switch |
| [unity-first-gun.md](unity-first-gun.md) | A pistol on a game gun as its template |
| [unity-magazine.md](unity-magazine.md) | A magazine on a game magazine as its template |
| [unity-round.md](unity-round.md) | A round on a game round as its template |
| [unity-own-cartridge.md](unity-own-cartridge.md) | A caliber and a magazine fit of your own, with a round, a magazine, and a pistol for them |
| [unity-hand-shape.md](unity-hand-shape.md) | The hands shaped on a prop's grip, on the game's hand in the Scene view |
| [unity-gun-hand-shapes.md](unity-gun-hand-shapes.md) | The hands shaped on a gun's grip and its states, such as the trigger pressed |
| [unity-vendo-picture.md](unity-vendo-picture.md) | A VendO picture taken in the editor |
| [unity-import-h3vr-mod.md](unity-import-h3vr-mod.md) | An H3VR mod opened as prefabs |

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
