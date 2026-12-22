# When a player has no TubeKit

What players see, and what to write in your release notes.

Every mod made with TubeKit needs TubeKit installed: a Unity mod and a code mod alike. Your mod says so by itself,
and BepInEx and RETUBED's Mods page read it.

## How your mod says it

A mod made in Unity gets the line from the profile's **TubeKit Version** at every build. A code mod made from TubeKit's
template has it in its plugin file, with the version from `tubekit` in `tubekit.json`:

```csharp
// compile: no
[BepInDependency(TubeKitInfo.Guid, ModInfo.TubeKit)]
```

It means: load TubeKit first, and load this mod only when TubeKit is there, on, and at least that version. The zip's
`manifest.json` names TubeKit too, as `H3VR2-TubeKit-<version>`, and the `README.md` that Unity writes into the zip says
`A mod for RETUBED. It needs TubeKit 0.2.0 or later, installed on RETUBED's Mods page.`, with your **TubeKit Version**.

## What players see

![RETUBED's Mods page with Rail Kit's row and its state marked 1, and the line below the list marked 2](img/release-needs-tubekit-row.png)

| The player has | Rail Kit's row on the Mods page (1 in the picture) | The line below the list when the row is selected (2 in the picture) |
| --- | --- | --- |
| TubeKit, new enough, on | Nothing to fix. TubeKit's row says how many mods use it. | Nothing about TubeKit. |
| No TubeKit | `needs retubed.tubekit` | `Needs retubed.tubekit. It is not installed.` |
| An older TubeKit | `needs TubeKit 1.0.0`, with your minimum | `Needs TubeKit 1.0.0 or newer. Version 0.4.0 is installed.`, with the player's version |
| TubeKit turned off | `needs TubeKit turned on` | `Needs TubeKit. It is turned off.` |

`retubed.tubekit` is TubeKit's GUID. The page shows it while TubeKit is not installed, as it cannot know TubeKit's name.

In each case but the first, BepInEx does not load your mod, and its log, `LogOutput.log`, has a line like
`Could not load [Rail Kit 1.0.0] because it has missing dependencies: retubed.tubekit (v1.0.0 or newer)`. The game runs
on without it. The Mods page also asks before a player turns TubeKit off or uninstalls it while mods need it.

Your mod needs no code for any of this: it never runs without TubeKit.

## What to write

Put these two lines at the top of your release notes and your README:

```text
For game build v200599 (Update 2 - Patch 3), RETUBED 0.2.20, and TubeKit 1.0.0 or newer.

Needs TubeKit: install it first, from https://github.com/TimBuckrue/TubeKit/releases
```

Use your own game build and your own **TubeKit Version**. When the Mod browser lists your mod and TubeKit is not in its
list, players who install from it see the row above, and your notes tell them what to do.

## Keep the minimum low

A higher **TubeKit Version** shuts out players with an older TubeKit. Raise it only when your mod uses something a
newer TubeKit brought: [Names and version numbers](release-versions.md#the-oldest-tubekit) says when.

## Next

- [Share it on GitHub](release-github.md): the release notes these lines go into.
- [My mod does not load](fix-mod-does-not-load.md): the same row, seen from your side.
- [needs-tubekit.md](../recipes/needs-tubekit.md): the dependency in code, and a call that is newer than the minimum.
