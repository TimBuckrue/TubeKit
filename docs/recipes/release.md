# Package and release a mod

The packager builds the release, checks it, and writes the zip the Mods page installs. It refuses a zip that would
break a rule, with one line per problem.

## Before you package

Set the version in `tubekit.json`. It is the one place the version lives: the build writes it into the DLL's
`[BepInPlugin]` through `ModInfo.Version`.

```json
{
  "guid": "yourname.mymod",
  "name": "My Mod",
  "version": "1.1.0",
  "author": "yourname",
  "description": "Adds a page to the ConfiguR app.",
  "retubed": "C:\\RETUBED",
  "tubekit": "0.1.0",
  "package": {"name": "My_Mod", "files": ["README.md", "LICENSE"]},
  "bundles": [],
  "items": null
}
```

- `version` is `x.y.z`. Raise the last number for fixes, the middle one for new features, the first one when players
  must do something on update.
- `tubekit` is the oldest TubeKit the mod works with. It goes into `[BepInDependency]` and into the zip's manifest.
- `namespace`, when given, is the zip name's first part and the start of its plugins folder, such as a team's name:
  `"namespace": "H3VR2"` makes `H3VR2-My_Mod-1.1.0.zip`. Without it, `author` is used. The Mods page still shows
  `author` as the mod's author.
- `package.files` lists extra files for the zip, such as scripts and the README, kept in their folders. `build
  --install` does not install them. `bundles` lists files that go beside the DLL, in the zip and at `build --install`,
  such as asset bundles and pictures the code reads. `items` names an item package folder, shipped whole in both.
- `github`, when given, is your GitHub repository as `owner/repo`, such as `"github": "yourname/MyMod"`. It goes into
  the zip's manifest, and RETUBED then offers players each newer release there. See
  [Release your mod so it updates itself](#release-your-mod-so-it-updates-itself).
- `retubedVersion`, when given, is the oldest RETUBED the mod works with, such as `"retubedVersion": "0.2.20"`. It
  goes into the manifest as `retubed`. RETUBED then installs no update from GitHub that needs a newer RETUBED, and a
  hand install says that RETUBED needs updating.

## Package

Close the game. In the mod's folder, run `package.cmd`, or the packager itself:

```powershell
$R = 'C:\RETUBED'
& "$R\app\python\python.exe" "$R\recompdata\mods\BepInEx\plugins\H3VR2-TubeKit\tools\tubekit.py" package
```

It writes `dist\yourname-My_Mod-1.1.0.zip` with:

- `manifest.json`: the name, version, description, website, a dependency on `H3VR2-TubeKit-<version>`, and `github`
  and `retubed` when `tubekit.json` has them.
- The release DLL, without `SelfTest*.cs`, with `RELEASE` defined, and the author and description from `tubekit.json`.
- The bundles, the item package, and the listed files.

The same files always give the same zip.

## What it refuses

It refuses with one line per problem, and exits 1.

| Problem | Fix |
| --- | --- |
| The namespace (by default the author), the package name, or the version breaks the Mods page's rule: letters, digits, and underscores, and a version `x.y.z` | Change `namespace` or `author`, `package.name`, or `version` in `tubekit.json`. |
| The DLL is older than a source, not the release build, holds the self-test, or has another version | Run the packager again. It builds first. |
| The DLL has no `[BepInPlugin]`, another GUID than `tubekit.json`, no author, or no description | Fill in `tubekit.json`. The build writes them into the DLL. |
| The DLL uses TubeKit without `[BepInDependency("retubed.tubekit", "<minimum>")]`, with another minimum than `tubekit.json`'s, or with one newer than the TubeKit it was built against | Use `[BepInDependency(TubeKitInfo.Guid, ModInfo.TubeKit)]`, as the template does. |
| The DLL uses the first game's code (`FistVR`) | Remove it. First-game code does not run here. |
| The zip would hold a file of the game, BepInEx, RETUBED, or TubeKit itself, a link, a path outside the mod's folder, or a build leftover | Take the file out of `package.files`. Never ship the game's files. |
| The zip would hold anything under `cache` | Never ship a cache. Convert on the player's PC instead. |
| The zip would hold converted content from a source that is not yours: a `tubekit.origin.json` that does not say `"shippable": true` | Ship only your own work. See [PORTING_H3VR.md](../PORTING_H3VR.md). |
| The zip would break the Mods page's limits: 5,000 files, 512 MB a file, 1 GB in all | Ship less, or convert on the player's PC. |
When the RETUBED folder has the Mods page's code, the packager also installs the zip into a temporary folder the way
the Mods page does, and checks the name, version, author, description, and folder it shows.

## Release

1. Run the self-test: `test.cmd`.
2. Try the mod once in a headset.
3. Run `package.cmd`.
4. Make a release on GitHub, or wherever you share mods, and attach the zip. The first line of the release notes names
   the game build and the TubeKit version it was made for.
5. In the release notes, say that players need TubeKit, with a link to its release.

## Release your mod so it updates itself

Players then see `1.1.0 available` on RETUBED's Mods page and press **Update**, or get it when RETUBED starts.

1. Once: put your repository in `tubekit.json`, `"github": "yourname/MyMod"`. In Unity, the profile's **GitHub**
   field.
2. Set the new `version` and run `package.cmd`. The packager checks that the zip's name, its manifest, and the plugin
   say the same version.
3. On GitHub, make a release tagged `v1.1.0`, the version with a `v`. Not a draft, not a prerelease.
4. Attach the one zip from `dist`, `yourname-My_Mod-1.1.0.zip`, as it is. Nothing else named like it.
5. Check it: `python tubekit.py release-check`. It asks GitHub once and says whether players would be offered it.

Players are offered only a higher version than theirs, from this repository, with the same GUID, and only when every
mod it needs is new enough: raise `tubekit` only when you need a newer TubeKit. Keep the same `namespace`, package
name, and GUID from release to release. A prerelease is never offered, so use one for test builds. RETUBED's modding
guide, [Updates from GitHub](https://github.com/TimBuckrue/RETUBED/blob/main/docs/MODDING.md#updates-from-github),
has every check.

## List it in the Mod browser

RETUBED 0.2.20 and newer have a **Mod browser** on the Mods page: a list of mods that installs one with a click. The
list is [RETUBED-Mods](https://github.com/TimBuckrue/RETUBED-Mods). It names your own GitHub release and pins its zip,
and never holds the zip itself.

1. Release the mod on your own GitHub repository, as above.
2. Submit it as RETUBED-Mods' front page says: a pull request that adds one file, `mods/<your guid>.json`, or an issue.
3. A person reviews it. Once it is added, players find it in the **Mod browser**.

The Mod browser installs what a mod needs first only when that is in the list too. While TubeKit is not in the list, a
player who has not installed TubeKit is told that your mod needs it, and installs TubeKit from its zip first.

## What players do

1. Install TubeKit on the Mods page, once.
2. Drop your zip on the Mods page, or press **Install from PC** and choose it. A listed mod installs from the **Mod
   browser** instead. It installs into `BepInEx\plugins\yourname-My_Mod`.
3. Press **Play**.

A zip installed over an older version with the same GUID replaces it. Settings in `BepInEx\config` stay.

See [needs-tubekit.md](needs-tubekit.md) for what players see when TubeKit is missing, and RETUBED's modding guide,
[Packaging a plugin](https://github.com/TimBuckrue/RETUBED/blob/main/docs/MODDING.md#packaging-a-plugin), for the zip
layouts the Mods page reads.
