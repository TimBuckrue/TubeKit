# Sound, draw distance, and the pause menu

The **Game** group of the TubeKit Level: how far the player sees, **Return To Hub**, and how gunshots and the
background sound of the level sound.

![The Game group of the TubeKit Level, with Draw Distance marked 1, Return To Hub marked 2, and Gunshot Tail, Reverb, and Ambience marked 3](img/level-sound-game-group.png)

## Draw Distance

**Draw Distance** (1 in the picture) is how far the player sees, in meters: what is farther is not drawn. The starter
sets `1000`. `0` keeps the Indoor Range's. A large level needs a large draw distance, and a short one with fog hides
where the level ends.

## Return To Hub

**Return To Hub** (2 in the picture) on puts **Return To Hub** in the pause menu, as the game's sandbox levels have it.
Leave it on, so the player can leave the level from the pause menu.

## The sound of the level

The game sounds a level with three of its own sound classes. You give each by its name, and an empty field keeps the
Indoor Range's (3 in the picture):

| Field | What it is | An example |
| --- | --- | --- |
| **Gunshot Tail** | The sound that follows a gunshot: a short echo indoors, a long roll outdoors | `OutsideForest` |
| **Reverb** | How the level's room or space colors every sound | `Forest` |
| **Ambience** | The background sound of the level, or `None` for silence | `Forest1` |

The names are the game's. To see every name your game has, list your game's content once:

```powershell
C:\RETUBED\app\python\python.exe C:\RETUBED\recompdata\mods\BepInEx\plugins\H3VR2-TubeKit\tools\tubekit.py content
```

It starts the game on the desktop, without sound, reads its content, and writes pages in your user folder. The page
**Sound classes** lists the tail, reverb, and ambience classes. The pages describe your own game: keep them on your
PC. [Game IDs](ref-game-ids.md) has more on the listing.

A level cannot play sounds of its own yet. See [What a level cannot have yet](level-cannot-have.md).

## Next

- [The level's checks and their fixes](level-checks.md): every message and every fix button.
- [TubeKit Level](../UNITY.md#tubekit-level) in TubeKit for Unity's manual: every field.
