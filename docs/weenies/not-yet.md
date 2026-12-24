# Not yet

What TubeKit cannot do yet, and what to do meanwhile.

These pages teach only what has worked in the game and is released. Everything else is on this page, one line each.

## Not built

| What | Meanwhile |
| --- | --- |
| Guns on the game's falling block, trapdoor rifle, air guns, and derringer with a sliding barrel | Make the gun on a template of another kind. See [How guns are made: templates](gun-templates.md). |
| Muzzle devices and suppressors of your own | Your gun takes the game's muzzle devices, of the mount types you check: [Muzzle devices and thread protectors](gun-muzzle-devices.md). Make a look of your own as a rail attachment, without the working part. |
| Stocks and bipods of your own | Make the look as a rail attachment. It goes on a rail, without the working part. |
| Gloves with a mesh of their own, and a texture for each hand | Paint one texture on a game glove's mesh: [A glove skin](item-glove-skin.md). Both hands share it. |
| Clothes and other wearables of your own | Nothing yet. Gloves are the one wearable a mod can make. |
| A game item's meshes and textures copied into your project as files to change | Paint a skin over the game's texture: [A gun skin](item-gun-skin.md). Use a part of a game item by reference: [Use a game part in your item](item-game-part.md). |
| A skin on an enemy's gun, a skin of the player's own choice per copy, and a skin on a game part inside a mod's item | A skin is the same on every copy of the item it names. An enemy's gun is an item of its own. |
| Moving game parts: a slide that cycles, a trigger that moves | A game part draws only. Make the gun on a template: [How guns are made: templates](gun-templates.md). |
| In a level made in Unity: logic in its signals, water, and blended terrain layers | Build logic of your own in code: [A sandbox level](code-sandbox-level.md). See [What a level cannot have yet](level-cannot-have.md) for every other limit. |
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
- In a level made in Unity: shadows of lights in real time, and a floor that carries the player sideways. The game
  draws no such shadows and its movement rides no such floor. See [What a level cannot have yet](level-cannot-have.md).
- A campaign that changes the game's own campaign, free play, or daily run. A custom campaign is a campaign of its own,
  and its stages' loot and enemies exist only while those stages generate. See
  [What a custom campaign is](campaign-about.md).

## Next

- [What TubeKit is](start-what-is-tubekit.md): what it does today.
- [What is not supported yet](../UNITY.md#what-is-not-supported-yet) in TubeKit for Unity's manual.
