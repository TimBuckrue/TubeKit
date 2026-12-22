# Not yet

What TubeKit cannot do yet, what is built and waiting, and what to do meanwhile.

These pages teach only what has worked in the game and is released, and the pages written ahead of a release say so
here. Everything else is on this page, one line each.

## Built, not released yet

These work, and their pages are written. Players need the TubeKit release that has them.

| What | Where it stands | Meanwhile |
| --- | --- | --- |
| Guns on a pump gun, a bolt action, a break action, a rolling block, or a revolver | Built, in TubeKit 1.0.0, which is not released yet. A pump gun loads in an older TubeKit too, without its test. TubeKit's own tests of these guns run in the game. A gun of these kinds made in Unity has not been through **Test in Game** yet. Their pages are written: [How guns are made: templates](gun-templates.md). | Make a gun on a self-loading template, such as [Your first pistol](gun-first-pistol.md). |
| Attachments that work: lasers, reflex and holographic sights, scopes with a zoom ring, foregrips, mounts on items, and mount types of your own | Built, in TubeKit 1.0.0, which is not released yet. Their pages are written: [A rail laser](item-rail-laser.md), [A reflex or holographic sight](item-reflex-sight.md), [A scope](item-scope.md), [A foregrip](item-foregrip.md), [A mount on an item](item-mount-on-item.md), and [A mount type of your own](item-mount-type.md). | Players with an older TubeKit get none of them. A rail light with a switch works today: [A rail light with a switch](item-rail-light.md). |
| Props and attachments sold in the Hub and in Facility runs | Built, in TubeKit 1.0.0, which is not released yet. Its page is written: [Sell a prop or an attachment in the Hub](item-hub-facility.md). | Props and attachments are in the VendOs of sandbox levels only. Rounds, magazines, and guns can be sold in the Hub and the Facility today: [Sell it in the Hub and the Facility](gun-hub-facility.md). |
| Levels made in the Unity editor | Built, in TubeKit 1.0.0, which is not released yet. Its pages are written: [Your first level](level-first.md). | Build a level in code: [A sandbox level](code-sandbox-level.md). |
| Custom Facility campaigns, and a stage's own loot and enemies | Built, in TubeKit 1.0.0, which is not released yet. Their pages are written: [What a custom campaign is](campaign-about.md). | Wait for the TubeKit release that has them. |
| Replacing the game's sounds: `sounds.json`, the profile's **Sound Replacements** in Unity, and the sound names switch | Built, in TubeKit 1.0.0, which is not released yet. Its pages are written: [Replace a game sound](sound-replace.md). | Wait for the TubeKit release that has it. |
| Mod updates from GitHub: RETUBED offers players each new version of your mod | RETUBED 0.2.17 has its side. TubeKit's side, the profile's **GitHub** and **RETUBED Version** fields, is in TubeKit 1.0.0, which is not released yet. Its page is written: [Updates players get by themselves](release-auto-update.md). | Players install each new zip by hand. |
| The list of mods in the Mods page's **Mod browser** | RETUBED 0.2.20 has the **Mod browser**. Its list, RETUBED-Mods, is new and takes mods as their makers submit them. See [Share it on GitHub](release-github.md). | Share your zip on your own GitHub release page. |

## Not built

| What | Meanwhile |
| --- | --- |
| Guns on the game's falling block, trapdoor rifle, air guns, and derringer with a sliding barrel | Make the gun on a template of another kind. See [How guns are made: templates](gun-templates.md). |
| Muzzle devices and suppressors of your own | Your gun takes the game's muzzle devices that fit its template. Make a look of your own as a rail attachment, without the working part. |
| Stocks and bipods of your own | Make the look as a rail attachment. It goes on a rail, without the working part. |
| In a level made in Unity: baked lighting, enemies, and scripted events | Light it in real time, and build behavior of your own in code. See [What a level cannot have yet](level-cannot-have.md). |
| A campaign editor in Unity | Write the campaign in `campaigns.json`: [Your first campaign](campaign-first.md). |
| First-game mods with scripts of their own | The converter brings over the models, and items the game has a kind for. Their own behavior does not come over. See [Open an H3VR mod in Unity](convert-h3vr-mod.md). |

## Not supported

These are not planned.

- Lever-action guns and single-action revolvers. The game has none to make a template of.
- Replacing the game's music and the background sound of its areas. Sound effects, voices, and the game's other
  sounds can be replaced: see [Replace a game sound](sound-replace.md).
- New hand states and finger tracking.
- Skinned meshes, animations, and particle systems on an item.
- Trying an item in Unity's play mode. Use **Test in Game** in the TubeKit window.
- Mod code compiled inside Unity. TubeKit's tools compile it.
- In a level made in Unity: shadows of its lights, moving parts, water, terrain, and a sky other than one color. See
  [What a level cannot have yet](level-cannot-have.md).
- A campaign that changes the game's own campaign, free play, or daily run. A custom campaign is a campaign of its own,
  and its stages' loot and enemies exist only while those stages generate. See
  [What a custom campaign is](campaign-about.md).

## Next

- [What TubeKit is](start-what-is-tubekit.md): what it does today.
- [What is not supported yet](../UNITY.md#what-is-not-supported-yet) in TubeKit for Unity's manual.
