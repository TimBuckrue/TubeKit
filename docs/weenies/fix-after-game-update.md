# After a game update

What to read again, and what TubeKit turns off by itself.

When the game gets an update, RETUBED is updated for the new game build, and TubeKit after it. Until then, some parts
of TubeKit may not fit the new build. TubeKit finds those by itself: each part checks what it needs from the game when
the game starts, and a part that does not fit turns itself off, with one line in the log that says why. The game, and
every other part, runs on.

## What players see

- `LogOutput.log` has TubeKit's line that it was made for another build, such as
  `TubeKit 1.1.1 was made for game build v200599. This is v200612. Features that do not fit report themselves unavailable.`
- A part that does not fit is off, with its reason in the log. A mod that needs it goes without it: its items, its
  settings page, or its level are missing, and the mod's own line says so.
- Nothing is lost. Once TubeKit and RETUBED fit the new build, the mod works again, with the player's settings.

Your mod's own items are data that TubeKit reads, not code of the game, so most mods need no new version after a
game update. A mod with its own game patches may.

## What you do

1. **Update RETUBED**, once its release for the new game build is out.

   Its release notes name the game build.

2. **Install the TubeKit made for the new build** on the Mods page, once it is out.

   Its first line in `LogOutput.log` names the build it is made for. A TubeKit made for your build no longer writes
   the line `was made for game build`.

3. **In Unity, refresh the game content list.**

   The checklist's line says the list is from the old build, such as
   `Game content list: 2410 items, from game build v200599. RETUBED now has v200612.`, with a yellow sign. Press
   **Refresh** on it, with the game closed. The search lists then hold the new build's items, folders, and surfaces.

4. **Make the template sheets again**, when your mod has rounds, magazines, or guns: **Make Sheets** in the TubeKit
   window, with the game closed.

   A sheet holds where the game item's parts are on the build it was read on. Its group in the inspector names that
   build, such as `Game build v200599, read 2026-12-18`.

5. **Read the hands again**, when your mod has hand shapes: **Read Hands** in a TubeKit Hand Shapes' inspector.

   The game's hand may have changed. Your changes stay as they are, and are drawn on the new hand.

6. **Build, then press Test in Game.**

   The test checks every item of your mod on the new build. When it passes, your mod works there.

7. **Release a new version only when something changed.**

   When your mod needed a change, release it as a new version, and say the new game build in the notes' first line:
   see [Share it on GitHub](release-github.md). When it did not, players keep the version they have.

## When a part of TubeKit is off

Set `Verbose` to `true` in the `[Logging]` part of `C:\RETUBED\recompdata\mods\BepInEx\config\retubed.tubekit.cfg`,
and start the game. TubeKit writes one line per part, with the reason for each that is off. In a code mod, the same is
`TubeFeatures`, such as `TubeFeatures.Levels.IsAvailable` and its `Reason`.

When TubeKit is already made for your game build and a part is still off, that is a bug: see
[Report a bug](fix-report-a-bug.md).

## Next

- [My mod does not load](fix-mod-does-not-load.md): the log and the Mods page.
- [The test failed](fix-test-failed.md): reading the test on the new build.
