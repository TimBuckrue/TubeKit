<!-- kind: tutorial -->
# Light, sky, and fog

The sun, the sky, the light from every side, fog, lamps, reflections, and baked lighting in a level.

## What you will make

Yard at dusk: an orange sky, dim blue light from every side, a light fog, and a lamp by the steel wall. Then a sky of
your own, a shiny ball that reflects the yard, and lighting baked in Unity's Lighting window, with its soft shadows.
On the way you learn how the game lights a level, why only baked lights cast shadows, and how many lamps a level may
have.

## What you need

- [Your first level](level-first.md), done: the scene **Level** open, with **Yard** in it.

## How the game lights a level

A level has light of two kinds. Lights in real time shine on everything, every frame. Baked light is worked out once
in Unity, with its shadows, and the game shows it as it was baked.

| What | Where you set it | What it does in the game |
| --- | --- | --- |
| The sun | One Light of type Directional, such as **Sun** | Light from one direction over the whole level. A level has at most one |
| The ambient light | **Ambient** on the TubeKit Level | Light from every side, on the level, the player's hands, every item, and the VendO |
| Lamps | Lights of type Point or Spot | Light around them, out to their range |
| The sky | **Sky** on the TubeKit Level | One color, or a skybox, behind everything |
| Baked light | Lights on Baked, and **Generate Lighting** in the Lighting window | The level's light and shadows, worked out in Unity. Light probes carry it to moving things |
| Reflections | Reflection Probes, and one the game adds | What shiny surfaces mirror |

**Shadows.** Only baked light casts shadows in the game. The game's shaders draw no shadows of lights in real time, in
a level of yours or in the game's own levels. So set a light to Baked when its shadows matter, and bake. A light in
real time lights moving things, but casts no shadow. Items, the player's hands, and enemies never cast shadows.

**Colors.** The game takes every color as the Inspector shows it: the sky, the ambient light, the fog, and the lights
look in the game as in the Scene view. The game's own color grading makes dark colors a little darker: a sky of red 49,
green 77, and blue 121 is drawn as red 35, green 67, and blue 121.

**The light limit.** The game draws at most 32 point and spot lights in real time at once, and its own lights are
among them: muzzle flashes, lights on items the player carries, and the VendO's. Past 32, the farthest go dark, and a
flashlight in the player's hand may be the one that goes dark. So a level keeps to 24 point and spot lights or fewer,
which leaves 8 for the game. Baked lights do not count: their light is in the bake.

## Steps

### The sky and the light from every side

1. Click **Level** in the Hierarchy and look at the **Sky and Light** group.

   ![The Sky and Light group of the TubeKit Level, with Sky marked 1, Ambient with its Color and Intensity marked 2, and Fog set to Fog with its Color and Density marked 3](img/level-light-sky-and-light.png)

   **Sky** (1 in the picture) is **Color**, with **Sky Color** under it: one color over the whole sky. **Game Default**
   instead is TubeKit's light blue, and **Skybox** a sky of your own (see [A skybox](#a-skybox)). **Ambient** (2 in the
   picture) is **Color** too, with its **Color** and **Intensity**. **Fog** is **None**. The picture shows the group as
   steps 2 to 5 leave it, with **Fog** set to **Fog**.

2. Click **Sky Color** and choose an orange, such as red 230, green 140, and blue 80 in Unity's color picker.

   The Scene view does not draw the sky's color. The level's picture and the game do.

3. Set the ambient light's **Color** to a dark blue, such as red 70, green 80, and blue 120, and **Intensity** to `1`.

   The Scene view turns darker and bluer: a change shows the level's ambient light and fog in the Scene view, as the
   game will show them. **Intensity** goes from 0 to 8. 1 is the color as it is.

### Fog

4. Set **Fog** (3 in the picture) to **Fog**.

   **Color** and **Density** show under it. **None** is no fog, and **Game Default** sets no fog of the level's own.

5. Set the fog's **Color** to the sky's orange, and **Density** to `0.02`.

   Far parts of the yard fade into orange in the Scene view. A density of `0.005` hides things about 250 m away, and
   `0.05` about 25 m away. A fog of the sky's color hides where the level ends. The sky itself is never fogged.

### The sun

6. Click **Sun** in the Hierarchy.

   The Inspector shows its Light: **Type** Directional, and **Mode** Realtime.

7. Set its **Intensity** to `0.4` and its **Color** to an orange.

   The yard is lit low and warm, as at dusk. Turn the **Sun** with the Rotate tool (press E) to change where the light
   comes from: the sun's place does not matter, only its turn.

### A lamp

8. Choose **GameObject > Light > Point Light** in Unity's menu.

   A **Point Light** is in the Hierarchy, selected.

9. In the Inspector, set its **Position** to X `3`, Y `3`, Z `10`, its **Range** to `8`, and its **Intensity** to `3`.

   The steel wall has a pool of light in front of it. Its **Mode** is Realtime: it lights the wall and the player's
   hands, and casts no shadow.

10. Click **Level** in the Hierarchy and read the problems at the bottom.

    ![The problems of the TubeKit Level after a lamp with shadows was added: the note about shadows marked 1](img/level-light-shadows-note.png)

    When the lamp casts shadows, a note (1 in the picture) says that the game draws no shadows of a level's lights in
    real time. It is for your information: the lamp shines without them. For its shadows, bake it (see
    [Bake the lighting](#bake-the-lighting)).

11. Press **Take Picture** again, then Ctrl+S.

    The level's picture shows the yard at dusk.

12. In the TubeKit window, press **Test in Game**, with the game closed.

    The test's picture `levels_Yard_view` shows the yard as the game lights it, and `levels_Yard_sky` its sky. The
    check `Yard: the level is not black` fails when the picture is almost black.

### A skybox

A skybox is a sky with clouds, a sun, or stars, painted by a material. Unity's Lighting window holds it.

13. Choose **Window > Rendering > Lighting**, and click the **Environment** tab.

14. Set **Skybox Material** to a skybox material, such as one made with **Assets > Create > Material** on the shader
    **Skybox/Procedural**.

    Any skybox material works: TubeKit draws it into a cubemap when it builds the level, and the game shows that.

15. Click **Level**, and set **Sky** to **Skybox**.

    ![The Sky and Light group with Sky on Skybox and its Sky Size marked 1, and Ambient on Environment marked 2](img/level-light-sky-skybox.png)

    **Sky Size** shows under it (1 in the picture): `512` is sharp enough for most skies, `1024` is for fine detail
    such as stars. Set **Ambient** (2 in the picture) to **Environment** to light the level with the skybox's own light,
    as the Lighting window's **Environment Lighting** computes it.

    A fog of a color far from the sky's horizon gets a warning, with the fix **Use the horizon's color**: the game draws
    no fog over its sky, so a fog of another color shows a seam where the level ends.

### Reflections

Shiny metal mirrors what is around it. The game shows that through reflection probes: each sees the level from where
it stands.

16. Choose **GameObject > Light > Reflection Probe**, and place it in the middle of the yard, at about head height.

    ![The Reflection Probe's Runtime Settings, with Box Projection on marked 1 and its Box Size around the yard marked 2](img/level-light-reflection-probe.png)

17. Turn on **Box Projection** (1 in the picture) for a room or a walled yard, and set **Box Size** (2 in the picture)
    to cover the part of the level the probe serves.

    Box projection makes the reflection fit the walls around it: without it, a probe reflects as if the walls were
    far away. Its **Type** does not matter: the game renders the probe once, from its place, when the level loads.
    Unity's own baked picture of the probe is not used.

The game adds one more probe to every level, the environment probe, at the player's start and around the whole level,
so shiny metal never reflects black. A level with no probe of its own still reflects, from the start. Use your own
probes where reflections must fit, such as rooms and corridors. A level of a few large probes looks best: the game
blends at most 32 in view.

![A chrome ball in the game, reflecting the level's walls and lamps](img/level-light-reflection-in-game.jpg)

### Bake the lighting

A bake works out light that bounces and the soft shadows of your lights, once, in Unity. The game then shows it as
Unity drew it.

18. Click each lamp to bake, and set its Light's **Mode** to **Baked**. Click the floor, the walls, and everything else
    that does not move, and turn on **Static** at the top right of the Inspector.

    Only static objects take lightmaps. Moving things are lit by light probes instead (step 21).

19. In the Lighting window's **Scene** tab, press **New Lighting Settings** if the scene has none, and set:

    ![Unity's Lighting window on its Scene tab, with Lighting Mode Baked Indirect marked 1, Lightmap Compression High Quality marked 2, and Directional Mode marked 3](img/level-light-lighting-window.png)

    - **Lighting Mode** (1 in the picture): Baked Indirect.
    - **Lightmap Compression** (2 in the picture): High Quality.
    - **Directional Mode** (3 in the picture): Directional or Non-Directional (both work in the game).
    - **Realtime Global Illumination**, in the **Realtime Lighting** group: off.

20. Press **Generate Lighting** at the bottom of the window, and wait until the bake is done.

    The lamps' light and their shadows lie on the yard. TubeKit carries the lightmaps into the level, and the game
    shows them.

21. Choose **GameObject > Light > Light Probe Group**, and spread its probes over the space where the player walks, a
    few meters apart and closer where the light changes. Press **Generate Lighting** again.

    The game lights the player's hands, items, and enemies with them, where they stand. Without probes, moving things
    take the ambient light. Unity bakes each probe on a whole centimeter, so two probes closer than that become
    one.

22. Click **Level** and read the problems.

    ![The problems of the TubeKit Level with a Baked lamp before the first bake: the warning marked 1 and its button Set to Realtime marked 2](img/level-light-baked-check.png)

    Each problem says what to change, and most have a button that does it. A Baked light before the first bake says
    the game shows nothing of it yet (1 in the picture), and **Set to Realtime** (2 in the picture) is its button. The checks also hold the bake to what the game draws: the **High Quality**
    lightmap encoding, Linear color space, and Baked Indirect. Their buttons set them and bake again.

![A room in the game with its bake: warm lamplight and soft shadows on the floor and the walls](img/level-light-baked-on.jpg)

![The same room in the game without its bake: only the ambient light, flat and dark](img/level-light-baked-off.jpg)

## Check it worked

The test's pictures show the orange sky, the fog, the low sun, and the lamp's light on the steel wall.

![Yard at dusk in the game: an orange sky and fog, the walls lit low, and a pool of light on the steel wall](img/level-light-dusk-in-game.jpg)

With a skybox, the game shows it all around, and with a bake, the lamps' light and soft shadows lie on the level as in
Unity.

![A level under a skybox of an evening sky in the game](img/level-light-sky-in-game.jpg)

## If it did not work

| You see | Do this |
| --- | --- |
| `The level has 2 directional lights. It has one sun.` | Delete one of them, or change its **Type** to Point or Spot. |
| `The level has no directional light and little ambient light, so it is dark in the game.` | Add a Directional Light, or raise the ambient light's **Intensity**. |
| `The level has N point and spot lights.` and the warning about the game's own lights | Use fewer lamps in real time: 24 or fewer. Bake the rest. |
| `The light on ... is Baked, and the scene has no bake yet, ...` | Press **Generate Lighting** in the Lighting window, or press **Set to Realtime**. |
| `The lightmaps are not full HDR ...` | Press **Use High Quality and bake**. |
| `... moves in the game ..., and its lightmap would stay where it was baked.` | Press **Clear Contribute GI**, and bake again: light probes light it. |
| `Sky is Skybox, but the Lighting window's Environment has no Skybox Material.` | Set a **Skybox Material** in the Lighting window, or press **Use Color**. |
| Shiny metal looks flat in a room | Add a Reflection Probe in the room with **Box Projection** on. |
| The level is dark after a bake | The game shows the bake as the Scene view does: raise the lamps' **Intensity** or **Indirect Multiplier**, and bake again. |

Every message and its fix is on [The level's checks and their fixes](level-checks.md#baked-lighting-and-the-sky).

## Next

- [Sound, draw distance, and the pause menu](level-sound-and-distance.md): how far the player sees, and the level's
  gunshot tail, reverb, and ambience.
- [Targets and items in a level](level-items.md): steel, a gun on a table, and crates.
- [The level's checks and their fixes](level-checks.md): every message about lights.
- [Levels](../UNITY.md#tubekit-level) in TubeKit for Unity's manual: every field of the TubeKit Level.
