# Files you write

The files a mod is made of, which ones you write by hand, which ones TubeKit writes, and where each one's every rule is.

## Files a mod ships

| File | What it holds | Who writes it | Every rule |
| --- | --- | --- | --- |
| `tubekit.json` | A code project's name, GUID, author, version, and what ships | `tubekit.py new`, then you. A Unity build writes its own from the profile | [tubekit.json](ref-tubekit-json.md) |
| `items\items.json` and its files | Items as data: meshes, materials, textures, sounds, pictures, and what each item is | TubeKit for Unity, or TubeKit's converter. By hand for code mods | [ITEM_PACKAGE.md](../ITEM_PACKAGE.md), schemas `tubekit.items.v1` to `v6` |
| `items\levels.json` and `levels\<ID>.png` | Sandbox levels as data, beside `items.json`, drawn with its meshes and materials | TubeKit for Unity, from the profile's **Levels** | [LEVEL_PACKAGE.md](../LEVEL_PACKAGE.md) |
| `campaigns.json` and its pictures | Custom Facility campaigns: loadouts, stages, loot, and enemies | You, by hand. Your code reads it with `mod.Campaigns.LoadFile` | [CAMPAIGNS.md](../CAMPAIGNS.md), schema `tubekit.campaigns.v1` |
| `sounds.json` and its sound files | The game's sounds your mod replaces | You, or TubeKit for Unity from the profile's **Sound Replacements**. TubeKit reads it by itself | [SOUNDS.md](../SOUNDS.md) |
| `manifest.json` | The zip's description for RETUBED's Mods page | `tubekit.py package` and **Make Zip**. Never by hand | [release.md](../recipes/release.md) |
| `tubekit.origin.json` | Whether converted content may ship | TubeKit's converter | [PORTING_H3VR.md](../PORTING_H3VR.md) |

The JSON schemas are in `docs\schemas` of TubeKit's repository, for editors and tools that read them.

## Files that stay on your PC

These describe your own game. TubeKit reads them while you work. Never ship them, and never put them on the web.
**Make Zip** and `tubekit.py package` refuse template sheets, hand sheets, and item sheets in a zip.

| File | What it holds | Who writes it | Every rule |
| --- | --- | --- | --- |
| `<ID>.template.json` and `<ID>.md` | Where a template's parts and points are, and the values a package can change | **Make Sheets**, or `tubekit.py templates` | [TEMPLATE_SHEET.md](../TEMPLATE_SHEET.md) |
| `hand.json`, `.handmesh`, and `.handitem.json` | The game's hand, its gloves, and items' holds | **Read Hands**, or `tubekit.py hands` | [HAND_SHEET.md](../HAND_SHEET.md) |
| `<ID>.item.json`, `.itemmesh`, `.item.png`, and `itemsheet.json` | One game item's meshes, materials, and pictures of its textures, the game's own art | **Read Item**, **Make Sheets**, and **Read Hands**, or `tubekit.py items` | [ITEM_SHEET.md](../ITEM_SHEET.md) |
| `content.json` and the content pages | The IDs of your game's content | **Refresh Game Content List**, or `tubekit.py content` | [Game IDs](ref-game-ids.md) |
| `recipe.json` | How to convert a first-game mod | You, for TubeKit's converter | [PORTING_H3VR.md](../PORTING_H3VR.md) |

## Checking a file you wrote by hand

| File | Check it with |
| --- | --- |
| `campaigns.json` | `tubekit.py campaigns <file>`. See [Check a campaign and fix its floors](campaign-check-and-bake.md) |
| `sounds.json` | `tubekit.py sounds <file>`. See [Replace a game sound](sound-replace.md) |
| An item package | `tubekit.py verify <folder>`. `tubekit.py package` runs it on the package it ships |

## Next

- [Where everything goes](start-where-files-go.md): the folders these files live in.
- [Commands](ref-commands.md): every tool that writes or checks them.
