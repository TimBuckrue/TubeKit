# Not yet

What TubeKit cannot do yet, what is built and waiting, and what to do meanwhile.

These pages teach only what has worked in the game and is released. Everything else is on this page, one line each,
until it is.

## Built, not ready for these pages yet

| What | Where it stands | Meanwhile |
| --- | --- | --- |
| Custom Facility campaigns: a row of your own on the Hub's Facility panel, with stages and loadouts | Built, not released yet. | Wait for the TubeKit release that has them. |
| Mod updates from GitHub: RETUBED offers players each new version of your mod | RETUBED 0.2.17 has its side. TubeKit's side, the profile's **GitHub** and **RETUBED Version** fields, is not released yet. | Leave **GitHub** and **RETUBED Version** empty. Players install each new zip by hand. |
| Buttons on the VendO's main page, made in Unity with the profile's **VendO Buttons** | Built. Buttons made in code work in the game. A button made from a Unity profile has not been seen in the game yet. | Leave **VendO Buttons** empty. |
| Your own code in a mod made in Unity, with the profile's **Code** set to **Own Source** | Built. Not yet seen working in the game. | Keep **Code** on **Generated**. |
| Finding the game's classes and methods in your own game files, with `tools\gameapi` | Built, with no test on record. | [GAMEAPI.md](../GAMEAPI.md) describes it. |
| Replacing the game's sounds: `sounds.json`, the profile's **Sound Replacements** in Unity, and the sound names switch | Built, in TubeKit 0.5.0, which is not released yet. Its pages are written: [Replace a game sound](sound-replace.md). | Wait for the TubeKit release that has it. |
| Patching the game yourself with HarmonyX, where TubeKit has no call | Possible with any BepInEx plugin. It is outside TubeKit, so TubeKit cannot keep it working after a game update. | [game-patch.md](../recipes/game-patch.md) shows the pattern. |

## Planned

| What | Meanwhile |
| --- | --- |
| Props and attachments sold in the Hub and in Facility runs | They are in the VendOs of sandbox levels, such as the Indoor Range. Rounds, magazines, and guns can be sold in the Hub and the Facility today. |
| Guns that do not load themselves: bolt actions, break actions, revolvers, and pump and lever guns | Make a gun on a self-loading template, such as a pistol or a rifle. |
| Mount types of your own | Use the game's mount types, such as the Picatinny rail. |
| Lasers and sights on attachments | A rail light with a switch works today. |
| Levels made in the Unity editor | Levels are built in C#. See [sandbox-level.md](../recipes/sandbox-level.md). |
| Loot and enemies of your own in a custom campaign | Comes after custom campaigns are released. |

## Not supported

These are not planned.

- Replacing the game's music and the background sound of its areas. Sound effects, voices, and the game's other
  sounds can be replaced: see [Replace a game sound](sound-replace.md).
- New hand states and finger tracking.
- Skinned meshes, animations, and particle systems on an item.
- Trying an item in Unity's play mode. Use **Test in Game** in the TubeKit window.
- Mod code compiled inside Unity. TubeKit's tools compile it.

## Next

- [What TubeKit is](start-what-is-tubekit.md): what it does today.
- [What is not supported yet](../UNITY.md#what-is-not-supported-yet) in TubeKit for Unity's manual.
