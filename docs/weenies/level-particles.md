# Particle systems

Fire, smoke, sparks, dust, falling water, and rain: make them with Unity's own **Particle System**, in its own
Inspector. TubeKit writes down every setting the game can use, and the game builds the same system in your level and
plays it.

![The Inspector of the campfire's Particle System: Start Lifetime, Start Speed, and Start Size marked 1, Max Particles marked 2, and the modules Emission and Shape marked 3](img/level-particles-inspector.png)

![The campfire in Yard in the game: orange flames rising, with the concrete wall behind them](img/level-particles-in-game.jpg)

## Add one

1. Choose **GameObject > Effects > Particle System**, and set it up as you like.
2. Give its **Renderer** a material on **Universal Render Pipeline > Particles > Unlit**. Set the material's **Surface
   Type** and **Blending Mode**: **Opaque**, **Transparent** with **Alpha**, or **Transparent** with **Additive**.
3. Play it in the Scene view, then build. A system with **Play On Awake** starts when the level loads.
4. To start or stop it on a signal, turn off **Play On Awake**, add a **TubeKit On Signal** to its GameObject, and set
   **Do** to **Play Particles** or **Stop Particles**. See [Doors, buttons, and signals](level-signals.md).

The game draws particles unlit, as its own: they do not take the level's light. Tint smoke to match the light of its
place.

The game's gravity is 5 m/s2, about half of Unity's 9.81. A particle with gravity rises twice as high and falls half
as fast in the game as in Unity's preview. For the look you see in Unity, set **Gravity Modifier** to about 2. To see
in Unity what the game plays, set **Gravity** Y to -5 in **Edit > Project Settings > Physics**. The level's problems
say so once, with a note, when a system uses gravity.

## What the game carries

Every module of the list below, with every one of its settings:

| Module | Notes |
| --- | --- |
| Main | All of it but **Delta Time** Unscaled (exported Scaled) and **Simulation Space** Custom (exported Local). **Max Particles** at most 1,000 |
| Emission | Rate over time, rate over distance, and bursts |
| Shape | Every shape but Sprite, Sprite Renderer, Mesh Renderer, and Skinned Mesh Renderer. Use **Mesh** with a mesh for a shape of your own |
| Velocity over Lifetime, Limit Velocity over Lifetime, Inherit Velocity, Lifetime by Emitter Speed, Force over Lifetime | All of it |
| Color over Lifetime, Color by Speed, Size over Lifetime, Size by Speed, Rotation over Lifetime, Rotation by Speed | All of it |
| Noise | **Quality** Low or Medium (High is exported Medium), at most 2 **Octaves** |
| Collision | **Type** World, in 3D: particles bounce off the level's colliders, not off the player or items |
| Sub Emitters | Birth, Collision, and Death, of another Particle System of the level |
| Texture Sheet Animation | **Mode** Grid: one texture of frames |
| Trails | All of it, with the Renderer's **Trail Material** |
| Renderer | Billboard, Stretched Billboard, Horizontal and Vertical Billboard, and Mesh, with their settings, and **Custom Vertex Streams**. No shadows and no light probes |

The material: **Base Map** and **Color**, **Alpha Clipping**, **Emission**, **Render Face**, **Flip-Book Blending**,
and **Camera Fading**.

## What the game leaves out

| In Unity | Why |
| --- | --- |
| The **Lights** module | The game does not draw particle lights: each would be a real light |
| **Triggers** | A level runs no scripts |
| **External Forces** | Force fields are not part of a level |
| **Custom Data** | The game's particle shader does not read it |
| **Soft Particles** on the material | The game has no depth texture for them |
| **Blending Mode** Premultiply or Multiply | The game's particle shader draws them wrongly. Use Alpha or Additive |
| **Particles > Simple Lit** and **Particles > Lit** | The game draws them black. Use Particles > Unlit |

![The bottom of the TubeKit Level inspector with the campfire's Lights module on: the warning The Particle System Campfire has the Lights module on, with its button Turn off the Lights module marked 1](img/level-particles-refused.png)

A module left out shows a warning with a button that turns it off (1 in the picture). The system itself is kept.

## How much a level holds

| At most | Per |
| --- | --- |
| 1,000 particles (**Max Particles**) | Particle System |
| 10,000 particles, the systems' **Max Particles** added up | Level |
| 64 Particle Systems, 16 with Trails, 16 with Collision, 32 sub emitters | Level |

Big see-through particles cost the most in a headset. A system that may cover more than 300 square meters at once
(**Max Particles** times **Start Size** squared) gets a warning.

## Recipes

- **Fire:** a cone pointing up, short life, Additive, a texture sheet of flames with **Flip-Book Blending** on. The
  check offers to add the vertex streams **UV2** and **AnimBlend** it needs.
- **Smoke:** a sphere, slow, Alpha, growing over its life and fading out, with a little Noise.
- **Sparks:** a burst, fast, short life, gravity, **Render Mode** Stretched Billboard, Collision on.
- **A waterfall:** Stretched or Vertical Billboards with **Prewarm** on, and a splash system where it lands.
- **Rain:** a Box shape above the level, falling fast, Stretched. Keep **Max Particles** within the limit.

Fog banks of particles look flat without soft particles: use the level's **Fog** instead.

## Next

- [Terrain in a level](level-terrain.md): hills, holes, and trees.
- [The level's checks and their fixes](level-checks.md#particle-systems): every message about particle systems.
