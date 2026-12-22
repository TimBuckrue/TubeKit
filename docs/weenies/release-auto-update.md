<!-- kind: tutorial -->
# Updates players get by themselves

A mod that RETUBED offers to update when you release a new version.

## What you will make

Rail Kit 1.1.0 on GitHub, offered by itself to every player who has 1.0.0: the Mods page writes `1.1.0 available` in
Rail Kit's row, and **Update** installs it. Players who checked **Update mods automatically** get it when RETUBED
starts. You set your repository once, then release each new version as on [Share it on GitHub](release-github.md).

RETUBED 0.2.17 and newer look for mod updates. TubeKit 1.0.0 and newer write your repository into the zip.

## What you need

- [Share it on GitHub](release-github.md), done once: a repository with a release of your mod, such as
  `yourname/RailKit`. The repository must be public: RETUBED asks GitHub without an account.
- TubeKit 1.0.0 or newer installed on the Mods page, whose tools make the zip.

## Steps

### Once

1. Select the profile, **Rail Kit**, and set **GitHub** to your repository as `owner/repo`: `yourname/RailKit`.

   In a code project, add `"github": "yourname/RailKit"` to `tubekit.json`.

   The address only: no `https://github.com/` before it and no `.git` after it. A wrong form gets the line
   `GitHub must be your repository as owner/repo, such as yourname/MyMod, without https://github.com/ or .git.`

2. Optional: set **RETUBED Version** to the oldest RETUBED your mod works with, such as `0.2.20`.

   RETUBED then installs no update of your mod that needs a newer RETUBED. Leave it empty when any RETUBED with mods
   will do.

3. Release the next version with these fields set, as below. Players who installed a zip from before step 1 get no
   updates: their zip names no repository. They install this one by hand, once.

### Each release

4. Raise **Version**, such as to `1.1.0`, and press **Make Zip**.

   The packager checks that the zip's name, its manifest, and the plugin say the same version, and that the manifest
   names your repository.

5. On GitHub, make a release tagged `v1.1.0`, the version with a `v`, and attach the one zip from `dist`,
   `yourname-Rail_Kit-1.1.0.zip`, as it is.

   Not a draft and not a pre-release: RETUBED never offers those, so use a pre-release for a test build. Attach no other
   zip with a name like it, and never replace the zip of a release: GitHub's checksum of it is what RETUBED checks the
   download against.

6. Ask whether players would be offered it. In the build folder, `C:\RailKit\TubeKitBuild\RailKit`, run:

   ```powershell
   C:\RETUBED\app\python\python.exe C:\RETUBED\recompdata\mods\BepInEx\plugins\H3VR2-TubeKit\tools\tubekit.py release-check
   ```

   It asks GitHub once, the way RETUBED's Mods page does. In a code project, run it in the project's folder, or
   `tools.cmd release-check`.

   ```text
   Asking GitHub for the latest release of yourname/RailKit (one request).
   Players with an older version are offered 1.1.0: yourname-Rail_Kit-1.1.0.zip, 187,402 bytes, SHA-256 ...
   It is the zip in C:\RailKit\TubeKitBuild\RailKit\dist\yourname-Rail_Kit-1.1.0.zip.
   ```

   With your own size and checksum.

## Check it worked

![RETUBED's Mods page with Rail Kit's row saying 1.1.0 available marked 1, the Update button marked 2, and the line below the list marked 3](img/release-auto-update-offer.png)

On a PC with Rail Kit 1.0.0 installed from its zip, and **Check for updates automatically** or **Update mods
automatically** checked in RETUBED's Options:

- Rail Kit's row says `1.1.0 available` (1 in the picture). RETUBED looks at most once a day per mod, in the
  background, when its window opens.
- With the row selected, **Update** is beside it (2 in the picture), and the line below the list says
  `Version 1.1.0 is available on github.com/yourname/RailKit.` (3 in the picture).
- **Update** installs it, and the player's settings stay. **Undo update** puts 1.0.0 back.
- With two or more updates, **Update all** at the top installs them all.

## If it did not work

| You see | Do this |
| --- | --- |
| `release-check` says `tubekit.json has no "github".` | Set **GitHub** as in step 1, make the zip again, and release it. |
| `The latest release's tag, ..., is not v<three numbers> such as v1.1.0. Players are offered nothing.` | Tag the release `v` and the version's three numbers. Edit the release on GitHub to change its tag. |
| `The release has no asset named yourname-Rail_Kit-1.1.0.zip.` | Attach the zip **Make Zip** made, under its own name, with the version of the tag. |
| The row says `update not usable` or `update refused`, with a line below the list | Do what the line says, and release a fixed version. |

`release-check` names every other reason. RETUBED's [Updates from GitHub](https://github.com/TimBuckrue/RETUBED/blob/main/docs/MODDING.md#updates-from-github)
lists every check players' Mods page makes.

## Next

- [Names and version numbers](release-versions.md): keep the GUID, the namespace, and the name the same, or updates
  stop.
- [release.md](../recipes/release.md#release-your-mod-so-it-updates-itself): the same for a code project.
