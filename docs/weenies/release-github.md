<!-- kind: tutorial -->
# Share it on GitHub

A release with the zip, and what players do to install it.

## What you will make

A release of your mod on GitHub: a page with your notes and your zip attached, which players download and drop on
RETUBED's Mods page. Then, if you want, your mod in the Mods page's **Mod browser**, where players install it with one
click.

GitHub's own pages are not pictured here: GitHub changes them. The button names below are GitHub's at the time of
writing.

## What you need

- Your zip, from [Make the players' zip](release-make-zip.md): `yourname-Rail_Kit-1.0.0.zip`.
- Your mod tried in a headset at least once, and **Test in Game** passed.
- A GitHub account, and a repository for your mod, such as `yourname/RailKit`. GitHub's own help explains how to make
  one. The repository may hold your Unity project's `Assets` and `ProjectSettings` folders, but never its
  `UserSettings`, `Library`, `Temp`, or `TubeKitBuild` folders: `UserSettings` holds what TubeKit read from your game.
  The `.gitignore` that `unity-new` wrote already leaves out `TubeKitBuild`.

## Steps

### The release

1. On your repository's page on GitHub, open **Releases** and press **Draft a new release**.

   GitHub shows a form for the release.

2. Choose a tag, and type the version with a `v` before it: `v1.0.0`.

   The tag must be the version your zip carries. RETUBED's updates from GitHub read it, see
   [Updates players get by themselves](release-auto-update.md).

3. Give the release a title, such as `Rail Kit 1.0.0`.

4. Write the notes. Start them with the game build and the TubeKit version the mod was made for, and say that players
   need TubeKit:

   ```text
   For game build v200599 (Update 2 - Patch 3), RETUBED 0.2.20, and TubeKit 1.0.0 or newer.

   Needs TubeKit: install it first, from https://github.com/TimBuckrue/TubeKit/releases

   - A crate, a rail cover, and a rail light, in the VendO's Tools and Toys.
   ```

   Players read the first line to know whether the mod fits their game.

5. Drag your zip from the build folder's `dist` onto the box for files, under the notes.

   The zip is listed under the box once it is uploaded. Attach the zip as TubeKit made it: never rename it, and
   attach no other zip with a name like it.

6. Leave **Set as a pre-release** unchecked, and press **Publish release**.

   The release page shows your notes and, under **Assets**, your zip.

### The Mod browser

RETUBED 0.2.20 and newer have a **Mod browser** on the Mods page: a list of mods that installs one with a click, and
the mods it needs first. The list is [RETUBED-Mods](https://github.com/TimBuckrue/RETUBED-Mods). It holds a short entry
per mod that names your own GitHub release and pins your zip by its size and SHA-256. It never holds the zip itself.

7. Read RETUBED-Mods' front page and its [Contributing](https://github.com/TimBuckrue/RETUBED-Mods/blob/main/CONTRIBUTING.md)
   rules.

   A listed mod is your own work, or work you have permission for, released on your own GitHub release page, with a
   one-line description, a home page, and the game build you tested it on.

8. Submit it one of two ways:

   - **An issue.** On RETUBED-Mods, open a new issue with the form **Submit a mod**, and fill it in: **Mod ID** is your
     GUID, `yourname.railkit`, **Kind** is **BepInEx plugin (.dll or .zip)**, **Download** is your zip's address on
     your release page, and **Game builds tested** is `v200599`. A reviewer writes the entry for you.
   - **A pull request.** Add one file, `mods/yourname.railkit.json`, as the front page's example shows, and nothing
     else. Its checks run by themselves.

   Get your zip's size and SHA-256 for the entry in PowerShell, in the `dist` folder:

   ```powershell
   (Get-Item .\yourname-Rail_Kit-1.0.0.zip).Length
   (Get-FileHash .\yourname-Rail_Kit-1.0.0.zip -Algorithm SHA256).Hash.ToLower()
   ```

9. Wait for the review.

   A person installs your zip in RETUBED and checks that the Mods page shows the same ID, name, and version as the
   entry. Once it is added, players find your mod in the **Mod browser**.

   Each entry may name only mods that are in the list as what it needs. While TubeKit is not in the list, leave it out
   of **Dependencies**: players who install your mod from the **Mod browser** without TubeKit are told on the Mods page
   that your mod needs it.

## Check it worked

- Your release page shows the zip under **Assets**, and the release is not marked as a pre-release.
- The zip, downloaded from the release page and dropped on the Mods page of your own RETUBED, installs as **Rail Kit**
  with no problem in its row, with TubeKit installed.

**What players do:**

1. Install TubeKit on the Mods page, once.
2. Download your zip from the release page and drop it on the Mods page, or press **Install from PC** and choose it.
   A listed mod is installed from the **Mod browser** instead: press **Mod browser**, select the mod, and press
   **Install**.
3. Press **Play**.

The Mods page installs it into `BepInEx\plugins\yourname-Rail_Kit`. A newer zip of the same mod installed later replaces
it, and the player's settings stay.

## If it did not work

| You see | Do this |
| --- | --- |
| Players say the Mods page writes `needs retubed.tubekit` in your mod's row | They have no TubeKit. Point them at TubeKit's release, as your notes' second line does. See [When a player has no TubeKit](release-needs-tubekit.md). |
| The Mod browser's review asks for changes | Do what the reviewer says in the pull request or the issue. A submission with no answer for 30 days is closed, and can be submitted again. |
| The Mod browser says `The download of Rail Kit did not match the mod list. Nothing was installed.` | The file on your release page changed after it was listed. Never replace a released zip: release a new version, and add it to your entry. |

## Next

- [Updates players get by themselves](release-auto-update.md): RETUBED offers players each new release.
- [When a player has no TubeKit](release-needs-tubekit.md): what players see without it.
- [release.md](../recipes/release.md): the release steps for a code project.
