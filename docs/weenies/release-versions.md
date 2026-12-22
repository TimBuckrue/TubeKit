# Names and version numbers

The GUID, the zip's name, and when to raise which number.

Read this before your first release. Some of these names can never change once players have your mod.

The examples are **Rail Kit** in Unity, whose fields are on its profile, and **My Mod** in code, whose fields are in
`tubekit.json`. Each name below gives both.

## The names

| Name | In Unity, on the profile | In code, in `tubekit.json` | Example | May it change? |
| --- | --- | --- | --- | --- |
| The GUID | **GUID** | `guid` | `yourname.railkit` | **Never** after the first release. |
| The mod's name | **Mod Name** | `name` | `Rail Kit` | Yes. Keep it when you can. |
| The author | **Author** | `author` | `yourname` | Keep it: it is the zip name's first part. |
| The zip name's first part | **Zip Namespace** | `namespace` | empty: the author | Keep it. |
| The version | **Version** | `version` | `1.0.0` | Raised at every release. |
| The oldest TubeKit | **TubeKit Version** | `tubekit` | `0.2.0` | Raise it only when you must. |

**The GUID** is your mod's ID: BepInEx, RETUBED's Mods page, other mods, players' settings files, and TubeKit's
records of your items in players' saves know your mod by it. A new GUID makes a new mod: the players' settings and saved items of the old
one do not carry over to it. Letters, digits, dots, hyphens, and underscores, such as `yourname.railkit`.

**The IDs of your items**, each item's **ID** on TubeKit Item, never change either. The game and its saves know each
item by `extref://` and your GUID and the item's ID.

## The zip's name

The Mods page reads a zip's name as `Namespace-Name-Version.zip` and installs it into the folder
`BepInEx\plugins\Namespace-Name`.

- **Namespace** is **Zip Namespace**, or the author when it is empty: `yourname`.
- **Name** is the mod's name with every character but letters, digits, and underscores made an underscore: `Rail Kit`
  becomes `Rail_Kit`.
- **Version** is the version: `1.0.0`.

So **Rail Kit** 1.0.0 by `yourname` is `yourname-Rail_Kit-1.0.0.zip`, installed into `plugins\yourname-Rail_Kit`. The
profile shows both under **Assembly Name**: "The zip is yourname-Rail_Kit-1.0.0.zip. The Mods page installs it into
plugins\yourname-Rail_Kit."

The rule of the Mods page: the namespace and the name are letters, digits, and underscores, and the version is three
numbers. In Unity, a **Mod Name** of only the letters A to Z, digits, and spaces always makes a good zip name. Another
character gets the warning `No zip can be made with the name "..."`.

A zip with the same GUID installed over an older one replaces it, and the player's settings stay. Keep the namespace
and the name the same from release to release all the same: RETUBED offers an update from GitHub only in a zip whose
namespace and name are those of the zip the player installed. See
[Updates players get by themselves](release-auto-update.md).

## The version

Three numbers, such as `1.0.0`. Raise one at every release, and set the others after it to 0:

| Raise | When | Example |
| --- | --- | --- |
| The last | A fix, with nothing new to learn. | `1.0.0` to `1.0.1` |
| The middle | Something new: an item, a setting, a page. | `1.0.1` to `1.1.0` |
| The first | Players must do something when they update, such as a setting that works another way. | `1.1.0` to `2.0.0` |

The version lives in one place. In Unity, **Version** on the profile. In code, `version` in `tubekit.json`: the build
writes it into your plugin, so never type it into the code. The zip's name, its manifest, and the plugin always say the
same version, and the packager checks it.

## The oldest TubeKit

**TubeKit Version**, or `tubekit` in `tubekit.json`, is the oldest TubeKit your mod runs on. Players with an older
TubeKit are told on the Mods page that your mod needs a newer one, and BepInEx does not load it.

- Raise it only when your mod needs something a newer TubeKit brought, such as hand shapes (0.2.0) or items sold in
  the Hub (0.4.0). The TubeKit window warns when an item needs a newer TubeKit than the field says.
- Never raise it past the TubeKit you build with: the packager refuses a mod that asks for a TubeKit newer than the
  one it was built against.

A lower number lets more players use your mod. See [When a player has no TubeKit](release-needs-tubekit.md).

## Next

- [Make the players' zip](release-make-zip.md): the zip, with these names.
- [The profile](../UNITY.md#the-profile) in TubeKit for Unity's manual, and [release.md](../recipes/release.md) for a
  code project's `tubekit.json`.
