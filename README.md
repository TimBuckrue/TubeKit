# TubeKit

TubeKit is a modding library for [RETUBED](https://github.com/TimBuckrue/RETUBED), the PC VR rebuild of H3VR2. With
it you make items, guns, levels, and more for the game, in the Unity editor with no code, or in C#.

| You | Start here |
| --- | --- |
| A mod told you to install TubeKit | [For players](#for-players) |
| You have never made a mod | [TubeKit 4 Weenies](docs/weenies/README.md): step by step guides with pictures, no code needed |
| You know what you want to make | [I want to...](docs/weenies/README.md#i-want-to): one row for each thing, with its page |
| You made mods for the first game, H3VR | [Coming from MeatKit](docs/weenies/start-from-meatkit.md), then [Open an H3VR mod in Unity](docs/weenies/convert-h3vr-mod.md) |
| You write C# | [Your first code mod](docs/weenies/code-first-mod.md), the [recipes](docs/recipes/README.md), and the [API reference](docs/reference/README.md) |
| You work with an AI assistant | Give it [docs/LLM.md](docs/LLM.md) first |
| Something does not work | [When something goes wrong](docs/weenies/README.md#when-something-goes-wrong) |

TubeKit needs RETUBED 0.3.0 or newer. Making mods in the editor needs Unity 6000.3.3f1.
[What you need](docs/weenies/start-what-you-need.md) has the whole list.

> **Unity 6000.3.3f1 is not a typo.** It is the version H3VR2 is made with. Unity Hub offers 6000.3.31f1 first, which
> is another version. [Install Unity](docs/weenies/start-install-unity.md) shows where to get the right one.

## For players

TubeKit does nothing by itself. Install it when a mod you want needs it.

1. RETUBED 0.3.0 or newer, with **Mods on** checked on the Mods page.
2. Download `H3VR2-TubeKit-<version>.zip` from [Releases](https://github.com/TimBuckrue/TubeKit/releases).
3. Drop the zip on the Mods page, or press **Install from PC** and choose it. Install it once. Every mod that needs it uses
   the same copy.
4. Install the mods that need it, and press **Play**.

A mod that needs TubeKit and does not find it is not loaded, and its row on the Mods page says what it needs.

## What a mod can add

A mod adds these, in the Unity editor with no code or in C#:

- Props and rail attachments: lights, lasers, reflex sights, scopes, foregrips, mounts, and mount types of its own.
- Guns, magazines, and rounds built on a game gun: self-loading guns, pump guns, bolt actions, break actions, rolling
  blocks, and revolvers. Cartridges of its own too.
- Muzzle devices built on a game one: flash hiders, brakes, suppressors, and rail adapters.
- Melee weapons built on a game one: knives, axes, crowbars, and brass knuckles.
- Hand shapes on an item's grips, and sounds for one gun or in place of the game's.
- Glove skins: a game glove in a look of the mod's own, worn on both hands.
- Sandbox levels in the panel of the Hub, the game's home level, made in Unity or in code.
- Campaigns for the Facility, the game's run of levels you fight through, with their own stages, loadouts, loot, and
  enemies.
- Items sold in the Hub and found in the Facility, with prices, unlock levels, and chips.
- Items, folders, pictures, and buttons in the VendO, the game's vending machine.
- Settings pages on the wrist menu's RETUBED tab, buttons there, and a ConfiguR tab for a page that needs a VendO.
- Asset bundles, shader bundles, and the game's own shaders.
- Slow first-start work in the background, with progress and a cache.
- Content converted from the first game, H3VR.
- A self-test that runs in the game on the desktop, without a headset.

The [glossary](docs/weenies/glossary.md) explains every word of the game and of TubeKit.

## For modders

New to modding? Start with [**TubeKit 4 Weenies**](docs/weenies/README.md), step by step pages with pictures. TubeKit
installs them in its own folder, `BepInEx\plugins\H3VR2-TubeKit\docs\weenies`, and **TubeKit > Documentation** in
Unity opens them.

Most mods need no code. TubeKit for Unity works in Unity 6000.3.3f1. It comes with TubeKit, in
`BepInEx\plugins\H3VR2-TubeKit\unity`. It sets props, attachments, guns, magazines, rounds, gloves, hand shapes, and
levels up in the editor, checks them, and builds, installs, tests, and zips the mod from one window. **Test in Game**
starts the game on the desktop and runs a test made for the mod. It also opens an H3VR mod as prefabs. See
[docs/UNITY.md](docs/UNITY.md), and [docs/FROM_MEATKIT.md](docs/FROM_MEATKIT.md) if you know MeatKit.

TubeKit is a **BepInEx 5** plugin. Mods that use it are ordinary BepInEx 5 plugins too, so modders who know the first
game's mod scene keep their tools: plugins, config files, and HarmonyX. Everything that knows the game's internals is
inside TubeKit. A mod that calls only TubeKit is easier to keep working after a game update, and to move to another
host, such as an official PC release.

## Documentation

| Read | When |
| --- | --- |
| [TubeKit 4 Weenies](docs/weenies/README.md) | You are new: step by step guides with pictures, for every feature. Start here. |
| [What you need](docs/weenies/start-what-you-need.md) | You want to know which RETUBED, which Unity, and which PC. |
| [When something goes wrong](docs/weenies/README.md#when-something-goes-wrong) | A build fails, a mod does not load, or an item looks wrong. |
| [docs/LLM.md](docs/LLM.md) | You work with an LLM: give it this first. The rules, the pitfalls, and the commands. |
| [Recipes](docs/recipes/README.md) | You write code and have a task: one complete, compiling mod file for each. |
| [API reference](docs/reference/README.md) | You need the exact call: every public type and member, generated from the code. |
| [Which call for which task](docs/weenies/ref-code-api.md) | You know what you want to add, and not what the call is named. |
| [docs/UNITY.md](docs/UNITY.md) | Every detail of making items, guns, and levels in the Unity editor. |
| [docs/FROM_MEATKIT.md](docs/FROM_MEATKIT.md) | You know MeatKit: what is the same in TubeKit for Unity, and what is new. |
| [docs/PORTING_H3VR.md](docs/PORTING_H3VR.md) | You bring a first-game mod over: what converts, what does not, and the commands. |
| [docs/SOUNDS.md](docs/SOUNDS.md) | You write or check a sound replacement file. |
| [docs/ITEM_PACKAGE.md](docs/ITEM_PACKAGE.md) | You write or check an item package. |
| [docs/LEVEL_PACKAGE.md](docs/LEVEL_PACKAGE.md) | You write or check a level package. |
| [docs/CAMPAIGNS.md](docs/CAMPAIGNS.md) | You write or check a custom Facility campaign. |
| [docs/GAMEAPI.md](docs/GAMEAPI.md) | TubeKit has no call for it: find the game's classes in your own game files. |
| [docs/EXAMPLES.md](docs/EXAMPLES.md) | You want real mods to read. |
| [docs/CHANGES.md](docs/CHANGES.md) | You want to know what changed in each version. |
| [docs/DEVELOPING.md](docs/DEVELOPING.md) | You work on TubeKit itself: building it and running its tests. |

RETUBED's own [modding guide](https://github.com/TimBuckrue/RETUBED/blob/main/docs/MODDING.md) covers plain BepInEx
plugins, the logs, shader bundles built in Unity, and the Mods page's rules for zips.

## A mod in one file

A whole mod with a settings page and a VendO item:

```csharp
// compile: file
using System.Collections;
using BepInEx;
using TubeKit;
using UnityEngine;

[BepInPlugin("yourname.mymod", "My Mod", "1.0.0")]
[BepInDependency(TubeKitInfo.Guid, "1.0.0")]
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

## License

MIT. See [LICENSE](LICENSE). TubeKit holds nothing of the game. It refers to the player's own copy at run time.

## AI Use

AI was used heavily to speed up development. Some features pertaining to specific hardware remain untested, due to me not having the hardware available to test. Reports would be greatly appreciated.

**Models Used**:

- Claude Fable 5.2
- Claude Opus 5.5
