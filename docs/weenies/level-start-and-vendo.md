<!-- kind: tutorial -->
# Where the player starts and the VendO stands

The two markers of a level: TubeKit Player Start and TubeKit VendO Place.

## What you will make

Yard with the player starting 6 m further back, facing the walls, and the VendO beside the new start. On the way you
learn the rules of both markers and the checks that keep the player from falling out of the level.

## What you need

- [Your first level](level-first.md), done: the scene **Level** open.

## The two markers

| Marker | What it sets | Its rules |
| --- | --- | --- |
| **TubeKit Player Start** | Where the player stands when the level loads, facing its blue arrow, and where the game's reset puts them | One per level. Only its turn about the vertical counts. TubeKit puts the player on the floor below it |
| **TubeKit VendO Place** | Where a VendO stands, its screen and tray facing the blue arrow | Upright. Each one gets a VendO. Without one, the VendO stands where the game puts it, which may be outside your level |

The Scene view draws the Player Start as a green figure 1.8 m tall and the VendO Place as an orange box the size of
the VendO, each with a blue arrow on the side they face. Turn the arrow of the VendO Place toward where the player
comes from.

## Steps

1. Click **Player Start** in the Hierarchy.

   The Inspector shows its Transform and **TubeKit Player Start**, which has no fields: its place and turn are all it
   has.

2. Set its **Position** to X `0`, Y `0`, Z `-6`, and its **Rotation** Y to `0`.

   The green figure stands on the floor 6 m back, its blue arrow pointing at the walls.

   ![The Scene view on Yard from above, with the Player Start marked 1, its blue arrow marked 2, and the VendO Place marked 3](img/level-start-markers.png)

   The figure (1 in the picture) stands on the floor, and its arrow (2 in the picture) points the way the player faces.
   Keep the figure's feet on the floor. The level's checks look for a floor from 3 m above the Player Start to 20 m
   below it: none is an error, and more than 0.5 m above it is a warning.

3. Click **VendO Place** in the Hierarchy.

4. Set its **Position** to X `-2.5`, Y `0`, Z `-3.5`, and its **Rotation** Y to `135`.

   The orange box (3 in the picture) stands ahead of the player at the left, its blue arrow toward the Player Start.
   Turn a VendO Place about the vertical only: a tilted one is a warning, as the VendO stands upright.

5. Press **Take Picture** on **Level**'s TubeKit Level if the view of the level changed, then Ctrl+S.

6. In the TubeKit window, press **Test in Game**, with the game closed.

   Two checks are about the markers:

   ```text
   PASS Yard: the player stands on the level's ground: on Floor
   PASS Yard: the VendO stands on the level: ...
   ```

   The first names the part the player stands on. The second fails when no part of the level is under the VendO, and
   says to add a TubeKit VendO Place.

## More than one VendO

Add another **TubeKit VendO Place** for each further VendO: right-click in the Hierarchy and choose
**TubeKit > VendO Place**, then move and turn it as the first. Each place gets a working VendO of its own. A course has
no VendO, so its VendO Places do nothing.

## Check it worked

In the game, **Yard** starts you 6 m further from the walls, facing them, with the VendO ahead at your left and its screen
toward you.

## If it did not work

| You see | Do this |
| --- | --- |
| `Nothing below the TubeKit Player Start holds the player: ...` | Move the Player Start over a floor with a collider, or press **Add a floor under the start** on the line: it puts a 10 m floor of the starter's Ground under it. |
| `The level has no TubeKit Player Start. ...` | Press **Add a player start** on the line, then move the new **Player Start** where you want it. |
| `The level has no TubeKit VendO Place, so the VendO stands where the game puts it, ...` | Press **Add a VendO place** on the line: it puts one ahead of the Player Start at the left, facing it. |
| `The TubeKit Player Start is ... m above the floor. ...` | Move it down onto the floor. The game puts the player on the floor anyway. |
| `The TubeKit VendO Place is tilted. ...` | Set its **Rotation** X and Z to `0`. |

## Next

- [Light, sky, and fog](level-light-sky-fog.md): the sun, the sky, lamps, and baked shadows.
- [Sound, draw distance, and the pause menu](level-sound-and-distance.md): the **Game** group.
- [The level's checks and their fixes](level-checks.md): every message and every fix button.
- [Levels](../UNITY.md#levels) in TubeKit for Unity's manual.
