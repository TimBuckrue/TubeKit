# TubeKit

TubeKit is a modding library for [RETUBED](https://github.com/TimBuckrue/RETUBED), the PC VR rebuild of H3VR2. It is a
**BepInEx 5** plugin. Mods that use it are ordinary BepInEx 5 plugins too, so modders who know the first game's mod
scene keep their tools: plugins, config files, and HarmonyX.

A mod adds these, in code or in the Unity editor with no code:

- Props and rail attachments: lights, lasers, reflex sights, scopes, foregrips, mounts, and mount types of its own.
- Guns, magazines, and rounds built on a game gun: self-loading guns, pump guns, bolt actions, break actions, rolling
  blocks, and revolvers. Cartridges of its own too.
- Hand shapes on an item's grips, and sounds for one gun or in place of the game's.
- Sandbox levels in the Hub's panel, made in Unity or in code.
- Facility campaigns with their own stages, loadouts, loot, and enemies.
- Items sold in the Hub and found in the Facility, with prices, unlock levels, and chips.
- Items, folders, pictures, and buttons in the VendO.
- Pages in the game's ConfiguR settings app, also on the wrist menu's MODS tab, and buttons there.
- Asset bundles, shader bundles, and the game's own shaders.
- Slow first-start work in the background, with progress and a cache.
- Content converted from the first game, H3VR.
- A self-test that runs in the game on the desktop, without a headset.

Everything that knows the game's internals is inside TubeKit. A mod that calls only TubeKit is easier to keep working
after a game update, and to move to another host, such as an official PC release.

## For players

TubeKit does nothing by itself. Install it when a mod you want needs it.

1. RETUBED 0.2.20 or newer, with **Mods on** checked on the Mods page.
2. Download `H3VR2-TubeKit-<version>.zip` from the latest release.
3. Drop the zip on the Mods page, or press **Install from PC** and choose it. Install it once. Every mod that needs it uses
   the same copy.
4. Install the mods that need it, and press **Play**.

A mod that needs TubeKit and does not find it is not loaded, and its row on the Mods page says what it needs.

## For modders

New to modding? Start with **TubeKit 4 Weenies**, step by step pages with pictures:
[docs/weenies/README.md](docs/weenies/README.md). TubeKit installs them in its own folder,
`BepInEx\plugins\H3VR2-TubeKit\docs\weenies`, and **TubeKit > Documentation** in Unity opens them.

A whole mod with a settings page and a VendO item:

```csharp
// compile: file
using System.Collections;
using BepInEx;
using TubeKit;
using UnityEngine;

[BepInPlugin("yourname.mymod", "My Mod", "1.0.0")]
[BepInDependency(TubeKitInfo.Guid, "0.1.0")]
public class MyMod : BaseUnityPlugin
{
    void Awake()
    {
        var mod = TubeMod.Register(this);

        var big = Config.Bind("General", "BigBlocks", false, "Spawns bigger blocks.");
        mod.Settings.AddPage("My Mod").Toggle(big, "Big blocks");

        mod.Vendo.Add(new VendoItemDefinition
        {
            Id = "Block",
            Name = "Block",
            Icon = VendoIcon.FromFile(mod.Paths.InPlugin("block.png")),
            Spawn = request => Spawn(mod, request, big.Value ? 0.5f : 0.2f),
        });
    }

    // A block that hands, physics, and bullets treat as one of the game's items.
    static IEnumerator Spawn(TubeMod mod, VendoSpawnRequest request, float size)
    {
        var block = mod.Items.Build(new ItemSpec
        {
            Name = "Block",
            Nodes = { new ItemNode {
                Mesh = mod.Items.PrimitiveMesh(PrimitiveType.Cube),
                Materials = new[] { mod.Items.GameMaterial("Block", color: Color.gray) },
                Scale = Vector3.one * size,
                Colliders = { new ItemCollider { Size = Vector3.one } } } },
        }, request.Position, request.Rotation);
        if (block == null) request.Fail("the block could not be built");
        else request.Done(block.Root);
        yield break;
    }
}
```

Build it, install it, and test it on the desktop with the tools that come with TubeKit. You need no SDK: RETUBED brings
the compiler, .NET, and Python.

## Unity editor

Most mods need no code. TubeKit for Unity, in `unity\com.retubed.tubekit`, works in Unity 6000.3.3f1. It sets props,
attachments, guns, magazines, rounds, hand shapes, and levels up in the editor, checks them, and builds, installs,
tests, and zips the mod from one window. **Test in Game** starts the game on the desktop and runs a test made for the
mod. It also opens an H3VR mod as prefabs. See [docs/UNITY.md](docs/UNITY.md), and
[docs/FROM_MEATKIT.md](docs/FROM_MEATKIT.md) if you know MeatKit.

## Documentation

| Read | When |
| --- | --- |
| [docs/weenies/](docs/weenies/README.md) | You are new: TubeKit 4 Weenies, step by step guides with pictures, for every feature. Start here. |
| [docs/QUICKSTART.md](docs/QUICKSTART.md) | Links to the first code mod and the first Unity mod in TubeKit 4 Weenies. |
| [docs/LLM.md](docs/LLM.md) | You work with an LLM: give it this first. The rules, the pitfalls, and the commands. |
| [docs/recipes/](docs/recipes/README.md) | You have a task: one complete, compiling mod file per task. |
| [docs/reference/](docs/reference/README.md) | You need the exact call: every public type and member, generated from the code. |
| [docs/UNITY.md](docs/UNITY.md) | You make items, guns, and levels in the Unity editor, with no code. |
| [docs/FROM_MEATKIT.md](docs/FROM_MEATKIT.md) | You made mods for the first game with MeatKit. |
| [docs/ITEM_PACKAGE.md](docs/ITEM_PACKAGE.md) | You write or check an item package. |
| [docs/CAMPAIGNS.md](docs/CAMPAIGNS.md) | You write or check a custom Facility campaign. |
| [docs/PORTING_H3VR.md](docs/PORTING_H3VR.md) | You made mods for the first game, H3VR. |
| [docs/GAMEAPI.md](docs/GAMEAPI.md) | TubeKit has no call for it: find the game's classes in your own game files. |
| [docs/EXAMPLES.md](docs/EXAMPLES.md) | You want real mods to read. |
| [docs/CHANGES.md](docs/CHANGES.md) | You want to know what changed in each version. |

RETUBED's own [modding guide](https://github.com/TimBuckrue/RETUBED/blob/main/docs/MODDING.md) covers plain BepInEx
plugins, the logs, shader bundles built in Unity, and the Mods page's rules for zips.

## Building TubeKit

TubeKit builds with the compiler and .NET that come with RETUBED.

```powershell
python tools\build.py --retubed C:\RETUBED
```

This writes `build\TubeKit.dll` and `build\TubeKit.xml`. Add `--release` for the players' build in `build\release`.

To try a build in the game, or to make the players' zip, use TubeKit's tools from the repository, with the game
closed:

```powershell
C:\RETUBED\app\python\python.exe tools\tubekit.py kit-install --retubed C:\RETUBED
C:\RETUBED\app\python\python.exe tools\tubekit.py kit-package
C:\RETUBED\app\python\python.exe tools\tubekit.py test-kit --retubed C:\RETUBED
```

`kit-install` puts TubeKit, its `python` folder, its tools, the project template, TubeKit for Unity, and the guides
with TubeKit 4 Weenies into `BepInEx\plugins\H3VR2-TubeKit`. `kit-package` makes
`dist\H3VR2-TubeKit-<version>.zip`. `test-kit` runs every module's own suite in the game on the desktop and prints one
table. See [tools/README.md](tools/README.md).

## Tests

```powershell
$env:TUBEKIT_RETUBED = 'C:\RETUBED'
python tests\test_api.py
python tests\docs\test_docs.py
```

`test_api.py` compiles TubeKit and checks its public API against `tests\api\TubeKit.api.txt`. `test_docs.py` compiles
every code example in the docs, checks the links and the writing style, and checks that `docs\reference` matches the
code. After a change to a doc comment, run `python tools\gen_reference.py --xml build\TubeKit.xml`.

TubeKit's version is named in many places. `python tools\set_version.py 1.0.0` sets it in all of them, and
`python tools\set_version.py --check` lists any that disagree. `tests\tools\test_set_version.py` runs the check.

## License

MIT. See [LICENSE](LICENSE). TubeKit holds nothing of the game. It refers to the player's own copy at run time.

## AI Use

AI was used heavily to speed up development. Some features pertaining to specific hardware remain untested, due to me not having the hardware available to test. Reports would be greatly appreciated.

**Models Used**:

- Claude Fable 5.2
- Claude Opus 5.5
