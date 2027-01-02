# My mod does not load

The log, the Mods page, and the usual causes.

Your mod is installed, but the game shows nothing of it: no items in the VendO, no page on the wrist menu. Look in this
order.

## 1. The Mods page

Open RETUBED's **Mods** page.

- **Mods on**, at the top, must be checked. Unchecked, the game starts without any mod.
- Your mod must have a row, with its box checked. An unchecked box turns that mod off.
- A problem is written in the row, and the line below the list says more when you select the row.

![RETUBED's Mods page with Rail Kit's row and its state marked 1, and the line below the list marked 2](img/release-needs-tubekit-row.png)

| The row says (1 in the picture) | The line below the list says (2 in the picture) | Do this |
| --- | --- | --- |
| `needs retubed.tubekit` | `Needs retubed.tubekit. It is not installed.` | Install TubeKit on the Mods page. See [Turn mods on and install TubeKit](start-install-tubekit.md). |
| `needs TubeKit 1.1.0`, with the mod's minimum | `Needs TubeKit 1.1.0 or newer. Version 1.0.0 is installed.`, with the player's version | Install a newer TubeKit, or lower your mod's **TubeKit Version**. See [When a player has no TubeKit](release-needs-tubekit.md). |
| `needs TubeKit turned on` | `Needs TubeKit. It is turned off.` | Check TubeKit's box on the Mods page. |
| `installed twice` | `It is installed twice. BepInEx loads only one copy. Uninstall the other.` | Your mod is in `plugins\RailKit`, from **Build and Install**, and in `plugins\yourname-Rail_Kit`, from its zip. Select one and press **Uninstall** beside it. |
| `made for H3VR` | `It was made for the first game, H3VR. It does not work in H3VR2.` | A first-game plugin never runs here. Convert its content instead: see [Open an H3VR mod in Unity](convert-h3vr-mod.md). |
| `needs BepInEx` | `BepInEx is incomplete. Turn mods off and on again.` | Uncheck **Mods on**, then check it again. |

## 2. The log

`C:\RETUBED\recompdata\mods\BepInEx\LogOutput.log` is BepInEx's log of the last start of the game. Every mod writes its
lines there. Start the game once, close it, and open the file with Notepad.

TubeKit's first line says it started, and on which game build:

```text
[Info   :   TubeKit] TubeKit 1.5.0 for game build v200609: RETUBED 0.3.0, game build v200609, Unity 6000.3.3f1
```

A mod made in Unity writes one line when it is ready, with how many of its items the VendO lists:

```text
[Info   :  Rail Kit] Rail Kit 1.0.0: 4 of 4 items in the VendO in sandbox levels.
```

Search the file for your mod's name, then for these lines:

| A line with | What it means | Do this |
| --- | --- | --- |
| `Could not load [Rail Kit 1.0.0] because it has missing dependencies: retubed.tubekit` | TubeKit is missing, off, or older than your mod needs. | As in the table above. |
| `TubeKit 1.5.0 was made for game build v200609. This is ...` | The game is another build than TubeKit was made for. Features that do not fit turn themselves off. | See [After a game update](fix-after-game-update.md). |
| `Rail Kit cannot read its items:` and a reason, then `Install the mod again.` | The mod's item package is damaged or missing. | Build and install the mod again, or install its zip again. |
| `Item Crate was left out:` and a reason | The game's reader skipped one item. | Fix what the reason says. **Check** in the TubeKit window shows the same reason before you build. |
| `TubeKit's ... module failed to start:` | A part of TubeKit could not start on this game build. Mods that use it go without it. | See [After a game update](fix-after-game-update.md), and [Report a bug](fix-report-a-bug.md) when TubeKit is made for this build. |

No line of your mod at all, and no `Could not load` line: the mod is not in the plugins folder the game loads. Check
that its folder is in `C:\RETUBED\recompdata\mods\BepInEx\plugins` of the RETUBED you play.

## 3. The VendO

Your items are in the VendO of sandbox levels, such as the Indoor Range. The Hub's VendO lists only the items your
mod sells in the Hub, as [Sell a prop or an attachment in the Hub](item-hub-facility.md) shows. See [Your first mod, start to finish](start-first-mod.md).

## Every reason, at once

Set `Verbose` to `true` in the `[Logging]` part of `C:\RETUBED\recompdata\mods\BepInEx\config\retubed.tubekit.cfg`,
and start the game. TubeKit then writes one line per feature, such as `feature Items: Available`, with the reason for
every one that is not. Set it back to `false` afterwards.

## Next

- [The build fails](fix-build-fails.md): when the mod does not build at all.
- [Report a bug](fix-report-a-bug.md): when nothing here helps.
- RETUBED's [Mods page guide](https://github.com/TimBuckrue/RETUBED/blob/main/docs/MODS.md): every row and button of the
  Mods page.
