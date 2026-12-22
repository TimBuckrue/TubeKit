<!-- kind: tutorial -->
# Light, sky, and fog

The sun, the sky, the light from every side, fog, and lamps of your own in a level.

## What you will make

Yard at dusk: an orange sky, dim blue light from every side, a light fog, and a lamp by the steel wall. On the way you
learn how the game lights a level, why it has no shadows of the level's lights, and how many lamps a level may have.

## What you need

- [Your first level](level-first.md), done: the scene **Level** open, with **Yard** in it.

## How the game lights a level

The game lights a level in real time, every frame, with four things you set:

| What | Where you set it | What it does in the game |
| --- | --- | --- |
| The sun | One Light of type Directional, such as **Sun** | Light from one direction over the whole level. A level has at most one |
| The ambient light | **Ambient** on the TubeKit Level | Light from every side, on the level, the player's hands, every item, and the VendO. With no sun, it is all the light there is |
| Lamps | Lights of type Point or Spot | Light around them, out to their range |
| The sky | **Sky** on the TubeKit Level | One color behind everything. It lights nothing |

What the game does not load: baked lighting (lightmaps, light probes, and reflection probes) and shadows of the
level's lights. Unity may show them in the Scene view. The game does not, so shiny metal reflects nothing of the level
and looks darker than in Unity.

**Colors.** The game takes every color as the Inspector shows it: the sky, the ambient light, the fog, and the lights
look in the game as in the Scene view. The game's own color grading makes dark colors a little darker: a sky of red 49,
green 77, and blue 121 is drawn as red 35, green 67, and blue 121.

**The light limit.** The game draws at most 32 point and spot lights at once, and its own lights are among them:
muzzle flashes, lights on items the player carries, and the VendO's. Past 32, the farthest go dark, and a flashlight
in the player's hand may be the one that goes dark. So a level keeps to 24 point and spot lights or fewer, which leaves
8 for the game. The level's checks count every point and spot light of the level, as if all were in view at once, and
warn above 24.

## Steps

### The sky and the light from every side

1. Click **Level** in the Hierarchy and look at the **Sky and Light** group.

   ![The Sky and Light group of the TubeKit Level, with Sky marked 1, Ambient with its Color and Intensity marked 2, and Fog set to Fog with its Color and Density marked 3](img/level-light-sky-and-light.png)

   **Sky** (1 in the picture) is **Color**, with **Sky Color** under it: one color over the whole sky. **Base Scene**
   instead keeps the Indoor Range's. **Ambient** (2 in the picture) is **Color** too, with its **Color** and
   **Intensity**. **Fog** is **None**. The picture shows the group as steps 2 to 5 leave it, with **Fog** set to
   **Fog**.

2. Click **Sky Color** and choose an orange, such as red 230, green 140, and blue 80 in Unity's color picker.

   The Scene view does not draw the sky's color. The level's picture and the game do.

3. Set the ambient light's **Color** to a dark blue, such as red 70, green 80, and blue 120, and **Intensity** to `1`.

   The Scene view turns darker and bluer: a change shows the level's ambient light and fog in the Scene view, as the
   game will show them. **Intensity** goes from 0 to 8. 1 is the color as it is.

### Fog

4. Set **Fog** (3 in the picture) to **Fog**.

   **Color** and **Density** show under it. **None** is no fog, and **Base Scene** keeps the Indoor Range's.

5. Set the fog's **Color** to the sky's orange, and **Density** to `0.02`.

   Far parts of the yard fade into orange in the Scene view. A density of `0.005` hides things about 250 m away, and
   `0.05` about 25 m away. A fog of the sky's color hides where the level ends.

### The sun

6. Click **Sun** in the Hierarchy.

   The Inspector shows its Light: **Type** Directional, and **Mode** Realtime. The game uses a sun in Realtime mode
   only.

7. Set its **Intensity** to `0.4` and its **Color** to an orange.

   The yard is lit low and warm, as at dusk. Turn the **Sun** with the Rotate tool (press E) to change where the light
   comes from: the sun's place does not matter, only its turn.

### A lamp

8. Choose **GameObject > Light > Point Light** in Unity's menu.

   A **Point Light** is in the Hierarchy, selected.

9. In the Inspector, set its **Position** to X `3`, Y `3`, Z `10`, its **Range** to `8`, and its **Intensity** to `3`.

   The steel wall has a pool of light in front of it.

10. Look at the **Mode** of its Light.

    When it says **Mixed** or **Baked**, the level's problems say so, with the fix **Set to Realtime**. Press it. A
    Baked light is an error, as the game does not load it. A Mixed one is a warning: the game uses only its real-time
    part.

11. Click **Level** in the Hierarchy and read the problems at the bottom.

    ![The problems of the TubeKit Level after a lamp with shadows was added: the note about shadows marked 1](img/level-light-shadows-note.png)

    When the lamp casts shadows, a note (1 in the picture) says that the game draws no shadows of a level's lights. It
    is for your information: the lamp shines without them. Turn its shadows off in the **Shadows** part of its Light to
    see in Unity what the game shows.

12. Press **Take Picture** again, then Ctrl+S.

    The level's picture shows the yard at dusk.

13. In the TubeKit window, press **Test in Game**, with the game closed.

    The test's picture `levels_Yard_view` shows the yard as the game lights it, and `levels_Yard_sky` its sky. The
    check `Yard: the level is not black` fails when the picture is almost black.

## Check it worked

The test's pictures show the orange sky, the fog, the low sun, and the lamp's light on the steel wall.

![Yard at dusk in the game: an orange sky and fog, the walls lit low, and a pool of light on the steel wall](img/level-light-dusk-in-game.jpg)

## If it did not work

| You see | Do this |
| --- | --- |
| `The level has 2 directional lights. It has one sun.` | Delete one of them, or change its **Type** to Point or Spot. |
| `The level has no directional light and little ambient light, so it is dark in the game.` | Add a Directional Light, or raise the ambient light's **Intensity**. |
| `The level has N point and spot lights.` and the warning about the game's own lights | Use fewer lamps: 24 or fewer. A wider **Range** on fewer lamps lights the same room. |
| `... objects use baked lightmaps, such as ....` | Unity baked the lighting. Open **Window > Rendering > Lighting** and choose **Clear Baked Data** under the arrow beside **Generate Lighting**. |

## Next

- [Floors, walls, and what bullets hit](level-floors-colliders.md): your own models in the level.
- [The level's checks and their fixes](level-checks.md): every message about lights.
- [Levels](../UNITY.md#tubekit-level) in TubeKit for Unity's manual: every field of the TubeKit Level.
