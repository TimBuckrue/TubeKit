# What you need

The PC, RETUBED, and Unity you need, and what you never need.

## For every mod

| You need | Why |
| --- | --- |
| A PC with Windows 10 or 11, 64-bit, that runs RETUBED | TubeKit and its tools run beside RETUBED. |
| RETUBED 0.2.20 or newer, set up once, so the game starts from it | TubeKit 1.1.1 is made for the game build RETUBED 0.2.20 runs: v200599 ("Update 2 - Patch 3"). |
| Mods turned on, on RETUBED's Mods page | Mods load only when they are on. [Turn mods on and install TubeKit](start-install-tubekit.md) does it. |
| TubeKit, installed on RETUBED's Mods page | Its tools build, test, and install your mod. It also brings TubeKit for Unity. |

The pages write the RETUBED folder as `C:\RETUBED`. It is the folder with `RETUBED.exe` in it. Where yours is
somewhere else, use your folder wherever a page writes `C:\RETUBED`.

## For items, guns, and hand shapes

| You need | Why |
| --- | --- |
| Unity 6000.3.3f1, exactly this version | TubeKit for Unity is made and tested for it, and H3VR2 is made with it. Unity Hub offers 6000.3.31f1 first, which is another version. TubeKit warns you in another version and is not tested there. [Install Unity](start-install-unity.md) gets the right one. |
| Unity Hub | The program that installs Unity and opens your projects. |
| A free Unity account | Unity asks you to sign in before it starts. The free Personal license is enough. |
| Disk space for Unity | Unity Hub says how much it needs before it installs. |

## For code mods

| You need | Why |
| --- | --- |
| A text editor | To write C#. Windows' Notepad works. Visual Studio or VS Code helps, and is not needed. |

## What you never need

- **No SDK, no .NET, no Python of your own.** RETUBED brings the compiler, .NET, and Python, and TubeKit's tools use
  them.
- **No game files in your project.** Unity never sees the game's code or models. TubeKit names the game's items by
  their IDs, and reads those IDs from your own game when you ask it to.
- **No headset for testing.** **Test in Game** runs your mod in the game on the desktop and brings back pictures of
  your items. To hold an item and feel it, you need your headset and its VR app (Quest Link, Air Link, Virtual
  Desktop, or SteamVR), as for playing.
- **No MeatKit, no OtherLoader, no mod manager.** Those are for the first game. RETUBED's Mods page installs mods.

## Next

- [Turn mods on and install TubeKit](start-install-tubekit.md): the first thing to do.
- [Install Unity](start-install-unity.md): for items, guns, and hand shapes.
