# Game IDs

Finding the IDs of the game's items, folders, surfaces, levels, and Facility content, and the forms a mod writes them
in.

A mod names the game's own things by their IDs: a template such as `G17Gen3`, a surface such as `MildSteel_10mm`, a
VendO folder, a Facility level. TubeKit holds none of the game's content, so the IDs come from your own game. TubeKit
reads them for you in two ways, and both start the game on the desktop for a short while, with the game closed first.

## In Unity: the game content list

**TubeKit > Refresh Game Content List**, or **Refresh** on the TubeKit window's checklist line **Game content list**,
reads your game's IDs into your project, in `UserSettings\TubeKit\content.json`. Every ID field then has a search
button beside it, which lists the IDs of its kind with the name the game shows:

| Field | What its search button or list offers |
| --- | --- |
| **Copy From** of a grab point, **Rail Sounds From**, **Related**, and **Folders** in the item form | The game's items |
| A round's, a magazine's, or a gun's **Template** | The game's items that can be templates |
| **Default Surface** of an item, and **Surface** of a TubeKit Surface | The game's surfaces |
| **Mounts** of an attachment, and a mount type's **Template** | The game's mount types |
| **Folders** in the game folder form | The game's VendO folders |
| A sound replacement's **Sound** | The game's sounds |
| **Item** of a TubeKit Spawn | The mod's items, then the game's, with each item's size for its box in the Scene view |
| **Enemy** of a TubeKit Spawn | The game's Sosig profiles, those the game's own spawner offers first, with their shown names, families, and roles |

Every ID field also takes typed text. Refresh the list after each game update. See
[Make a Unity project for your mod](start-unity-project.md) for the first refresh.

## On the command line: the content listing

```powershell
C:\RETUBED\app\python\python.exe C:\RETUBED\recompdata\mods\BepInEx\plugins\H3VR2-TubeKit\tools\tubekit.py content
```

It writes one page per kind into `%USERPROFILE%\TubeKit\content\<RETUBED version>_<game build>`, such as
`0.2.20_v200599`, and `index.md` that links them. `--sounds` also lists the game's sounds, with the game's sound on.

| Page | What it lists | What you name it for |
| --- | --- | --- |
| **Items** | Every item, with its kind, caliber or fit, and template | Related items, grab point donors, templates, `SelfTestRun.Spawn` |
| **Calibers** | Calibers and the rounds that load them | A round's caliber, and what a magazine or gun takes |
| **Magazine fits** | Fits, with their magazines and guns | Which magazine wells a magazine fits |
| **VendO folders** | The VendO's folders | `game:<folder ID>` |
| **Levels and scenes** | The game's levels and scenes, such as `Sandbox_IndoorRange` | `SelfTestRun.LoadLevel`, a sound replacement's **Levels** |
| **Mount types** | Rails and other mounts | An attachment's **Mounts** |
| **Surfaces** | Surfaces, such as `Concrete_Solid` | A collider's surface |
| **Sound classes** | Gunshot tails, reverbs, and ambiences | A level's **Gunshot Tail**, **Reverb**, and **Ambience** |
| **Attachment types**, **Attachment features** | What kind an attachment is, and what it does | Attachments |
| **Game modes** | The game's modes | A level's game mode |
| **Sounds**, **Sound surfaces** | The game's sounds, with `--sounds` | `sounds.json` |
| **Facility levels**, **Loot tables**, **Loot assets**, **Item sources**, **Enemy encounters**, **Sosig profiles**, **Sosig profile pools** | The Facility's levels and what they hold | A campaign. See [Find the game's names for a campaign](campaign-game-names.md) |

The pages and the content list describe your own game: keep them on your PC. Never put them in a mod, a repository, or
on the web.

## The forms an ID is written in

| Form | Example | Where |
| --- | --- | --- |
| A short ID | `G17Gen3`, `MildSteel_10mm`, `FLevel_Bunker4_Habs` | Most fields: the game's item, surface, or asset by its name |
| A content path | `Item/Belt_Civ_Machinist`, `LootTable/FLoadout_1_ShotgunTable` | A campaign loadout's item, where the kind matters |
| A full content ID | `extref://footlong.base/G17Gen3`, `extref://yourname.railkit/Item/Crate` | Any field: the game's or a mod's thing, spelled out. A mod's IDs start with its GUID |
| `own:<ID>` | `own:Pistol`, `own:Hot9Mag` | Your own mod's item, caliber, fit, mount type, or folder |
| `game:<folder ID>` | `game:ToolsAndToys` | A VendO folder of the game |
| `item:<game item ID>` | `item:Laser_Nstar` | The VendO folder that holds that game item |
| `path:<names>` | `path:Tools and Toys/My Mod` | VendO folder names from the top. Missing folders are made |

## Next

- [Files you write](ref-files.md): where these IDs go.
- [The game content list](../UNITY.md#the-game-content-list) in TubeKit for Unity's manual.
- [tools\README.md](../../tools/README.md): the `content` command in detail.
