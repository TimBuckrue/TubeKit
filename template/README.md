# My Mod

A mod for RETUBED, made with TubeKit. Replace this text with what your mod does. The players' zip carries this file.

## Making the mod

You need RETUBED with mods turned on, and TubeKit installed on RETUBED's Mods page. Nothing else: RETUBED brings the
compiler and the Python that build the mod.

1. Open `tubekit.json` and fill it in. It is the only place for the mod's name, GUID, author, and version.
   - `guid`: your mod's ID, such as `yourname.mymod`. Never change it after you share the mod.
   - `author`: your name. The Mods page shows it.
   - `namespace` (optional): the first part of the zip's name and of its folder in RETUBED's plugins, letters, digits,
     and underscores. Leave it out to use the author, or give a team's name, such as `"namespace": "H3VR2"`.
   - `retubed`: your RETUBED folder, such as `C:\RETUBED`.
2. Write your code in `src`. `src\MyMod.cs` is the plugin, with a settings page that has one toggle.
3. Close the game, then run `build.cmd`. It builds the mod and installs it into RETUBED.
4. Start the game from RETUBED. Your page is on the wrist menu's RETUBED tab.

## Testing on the desktop

`test.cmd` starts the game in a window, with no headset, its own saves, and only TubeKit and your mod. It runs the
suite in `src\SelfTestMyMod.cs` and says PASS or FAIL. The results, pictures, and logs are in `selftest_out`. Close the
game first. Your own saves and mods stay as they are.

Files named `SelfTest*.cs` are left out of the players' build.

## Sharing the mod

Run `package.cmd`. It builds the players' build, checks it, and makes `dist\<namespace>-<name>-<version>.zip`. Players
drop that file on RETUBED's Mods page. Raise `version` in `tubekit.json` for each new release.

## With Visual Studio or the .NET SDK

`MyMod.csproj` builds the same DLL with `dotnet build` (or `dotnet build -c Release`). Set your RETUBED folder in it
first. The build commands above do not need it.

## Commands

All of them run TubeKit's tools with RETUBED's own Python, through `tools.cmd`:

| Command | What it does |
| --- | --- |
| `build.cmd` | builds and installs the developer build |
| `test.cmd` | runs the self-test in the game on the desktop |
| `package.cmd` | makes and checks the players' zip |
| `tools.cmd build --release` | builds the players' build without installing it |
| `tools.cmd test --suite main --keep` | runs the self-test and leaves the game open |
