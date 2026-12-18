# TubeKit

TubeKit is a modding library for [RETUBED](https://github.com/TimBuckrue/RETUBED), the PC VR rebuild of H3VR2. It is a
**BepInEx 5** plugin, with tools and a Unity package for making mods.

With it a mod maker adds these to the game:

- Items, guns, magazines, and rounds made in the Unity editor, with no code.
- Hand shapes for the things they make.
- Mods converted from the first game, H3VR.
- Pages in the game's ConfiguR settings app, also on the wrist menu's MODS tab, and buttons there.
- Items, folders, and pictures in the VendO, and items sold in the Hub and found in the Facility.
- Sandbox levels in the Hub's panel.
- A self-test that runs in the game on the desktop, without a headset.

**TubeKit is not released yet.** This repository holds its documentation. The code and the first release follow when
they are ready.

## Documentation

Start with [TubeKit 4 Weenies](docs/weenies/README.md): step by step guides with pictures, for every feature, written
for someone who has never opened Unity.

| Read | When |
| --- | --- |
| [docs/weenies/](docs/weenies/README.md) | TubeKit 4 Weenies: step by step guides with pictures, for every feature. |
| [docs/UNITY.md](docs/UNITY.md) | The manual for making items in the Unity editor, with no code. |
| [docs/recipes/](docs/recipes/README.md) | You have a task: one complete, compiling mod file per task. |
| [docs/reference/](docs/reference/README.md) | You need the exact call: every public type and member. |
| [docs/QUICKSTART.md](docs/QUICKSTART.md) | Your first code mod, step by step. |
| [docs/FROM_MEATKIT.md](docs/FROM_MEATKIT.md) | You made mods for the first game with MeatKit. |
| [docs/PORTING_H3VR.md](docs/PORTING_H3VR.md) | You made mods for the first game, H3VR. |
| [docs/ITEM_PACKAGE.md](docs/ITEM_PACKAGE.md) | You write or check an item package. |
| [docs/CAMPAIGNS.md](docs/CAMPAIGNS.md) | You write or check a custom Facility campaign. |
| [docs/GAMEAPI.md](docs/GAMEAPI.md) | TubeKit has no call for it: find the game's classes in your own game files. |
| [docs/EXAMPLES.md](docs/EXAMPLES.md) | You want real mods to read. |
| [docs/LLM.md](docs/LLM.md) | You work with an LLM: give it this first. The rules, the pitfalls, and the commands. |
| [docs/CHANGES.md](docs/CHANGES.md) | What changed in each version. |

RETUBED's own [modding guide](https://github.com/TimBuckrue/RETUBED/blob/main/docs/MODDING.md) covers plain BepInEx
plugins, the logs, shader bundles built in Unity, and the Mods page's rules for zips.

## License

MIT. See [LICENSE](LICENSE).

## AI Use

AI was used heavily to speed up development. Some features pertaining to specific hardware remain untested, due to me not having the hardware available to test. Reports would be greatly appreciated.

**Models Used**:

- Claude Fable 5.2
- Claude Opus 5.5
