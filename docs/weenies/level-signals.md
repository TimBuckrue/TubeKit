<!-- kind: tutorial -->
# Doors, buttons, and signals

A door that opens as the player walks up, a button, a lift, a pop-up target, a light switch, a timed gate, and an
alarm: made of signals, with no code.

## What you will make

The door of [Parts that move](level-moving-parts.md), opening when the player walks up to it and closing when they
walk away. Two components do it. A **TubeKit Trigger** sends a signal when something happens. A **TubeKit On
Signal** does one thing when a signal arrives. A signal is a name you choose, such as `door open`. After the steps, a
table shows how the same two components make the other six examples.

## What you need

- [Parts that move](level-moving-parts.md), done: the `Door` with its clip and a TubeKit Motion that waits for a
  signal.
- The game closed.

## Steps

1. In the Hierarchy, right-click an empty spot, choose **Create Empty**, and name it `Door Zone`. Set its
   **Position** to `0`, `0`, `6`, in front of the door.

2. With `Door Zone` selected, press **Add Component** and add **TubeKit Trigger**. Leave **When** at
   `The Player Enters`, and set **Send** to `door open`.

   The inspector says `The zone is a Box, Sphere, or Capsule Collider with Is Trigger on this object.`

3. Press **Add a Box Zone** under it. On the new Box Collider, set **Center** to `0`, `1.25`, `0` and **Size** to `4`,
   `2.5`, `3`.

   ![The TubeKit Trigger inspector: When The Player Enters marked 1, Send door open marked 2, and the Names menu beside it marked 3](img/level-signals-trigger.png)

   **When** (1 in the picture) says what makes it send, and **Send** (2 in the picture) names the signal. **Names**
   (3 in the picture) lists the signal names the scene uses already: pick one to spell it the same on both sides.

   A translucent green box shows the zone in the Scene view: the player is in it when their head or their feet are. A
   zone that starts at the floor holds a player standing on that floor, on a lift too.

   ![The Scene view with the door, the translucent green box of its zone in front of it, and the thin green box of an alarm line nearer the start](img/level-signals-zone.jpg)

4. Add a second **TubeKit Trigger** to `Door Zone`. Set **When** to `The Player Leaves` and **Send** to `door close`.

   One zone serves both triggers.

5. Select `Door`. Add a **TubeKit On Signal**, set **Signal** to `door open`, and set **Do** to `Play`.

   ![The TubeKit On Signal inspector of the door: Signal door open marked 1, and the Do menu marked 2](img/level-signals-on-signal.png)

   **Signal** is 1 in the picture and **Do** 2. **Do** lists only what this object can do. `Play` is there because
   the door has an animation.

6. Add a second **TubeKit On Signal** to `Door`, with **Signal** `door close` and **Do** `Play Backward`.

7. Press **Check** on the TubeKit Level.

   No problem about signals. A name sent that nothing listens for, or the reverse, is a warning that names both: check
   the spelling. Case does not count: `Door Close` and `door close` are one signal.

## Check it worked

Test the level in the game and walk up to the door: it slides open. Walk away and it closes behind you.

## The seven examples

| Example | How it is made |
| --- | --- |
| A door that opens as you walk up | The steps above. A hinged door is the same with a clip that turns it |
| A door with a button | Button: Trigger `A Hand Touches It`, Send `door`, and a second Trigger `It Is Shot`, Send `door`. Door: On Signal `door`, `Toggle Direction`. To see the button go in: give it its own clip, Motion `There And Back` waiting for a signal, and On Signal `door`, `Play` |
| A lift | Platform: a clip straight up, at most 1 m/s, Motion waiting for a signal. An empty object under it with a zone: Trigger `The Player Enters`, Delay `1`, Send `lift`. Platform: On Signal `lift`, `Toggle Direction` |
| A pop-up target | Target: a clip rising out of the floor, Motion `Once`. Trigger `It Is Shot`, Send `t1 down`, and On Signal `t1 down`, `Play Backward`. Trigger `Its Motion Reaches The Start`, Delay `3`, Send `t1 up`, and On Signal `t1 up`, `Play` |
| A light switch | Switch: Trigger `A Hand Touches It`, Send `lamp`. The lamp's object, with its glowing bulb under it: On Signal `lamp`, `Toggle Shown` |
| A timed gate | Gate: a clip that raises it, Motion waiting for a signal. Trigger `The Level Loads`, Repeat Every `10`, Send `gate`. On Signal `gate`, `Toggle Direction` |
| An alarm when the player crosses a line | A thin zone across the way: Trigger `The Player Enters`, Only Once, Send `alarm`. A red light with a blinking clip, Motion `Loop` waiting for a signal: On Signal `alarm`, `Play`. A speaker: On Signal `alarm`, `Play Sound` (see [Sounds of your level](level-sounds.md)) |

A target on a rail needs no signal: a clip along the rail and Motion `Ping Pong`.

## What a TubeKit Trigger sends on

| When | Sends |
| --- | --- |
| `The Player Enters`, `The Player Leaves` | When the player's head or feet come into the zone, or both have left it |
| `A Hand Touches It` | When a fingertip touches the object's colliders, as the game's own buttons are pressed |
| `It Is Shot` | When a bullet hits the object's colliders |
| `The Level Loads` | When the level is shown |
| `A Signal Arrives` | When the signal named in **Signal In** arrives |
| `Its Motion Reaches The End`, `Its Motion Reaches The Start` | When the object's clip gets to its end, or back to its start |

**Delay** waits that many seconds before it sends. **Repeat Every** sends again and again, for `The Level Loads` and
`A Signal Arrives`. **Only Once** sends only the first time. Without it, the player's and the hands' triggers rest
half a second between sends.

## What a TubeKit On Signal does

`Play`, `Play Backward`, `Toggle Direction`, and `Stop` play the object's clip. `Show`, `Hide`, and `Toggle Shown`
switch the object and what is under it on and off. An object that starts hidden is one whose active box is clear in
the Hierarchy. `Move The Player Here` moves the player to the object, facing its blue arrow, as a teleporter pad does.
`Play Sound` and `Stop Sound` play the object's Audio Source. `Spawn` starts the object's TubeKit Spawn that waits for
a signal: see [Targets and items in a level](level-items.md). `Play Particles` and `Stop Particles` start and stop the
object's Particle System: see [Particle systems](level-particles.md).

## What signals cannot do

Signals have no logic: no counters ("after three hits"), no conditions ("only if the door is open"), no random
choices, and no scores. A repeating trigger cannot be stopped. A level built in code can do all of these: see [A
sandbox level](code-sandbox-level.md).

## If it did not work

| You see | Do this |
| --- | --- |
| `The TubeKit Trigger on Door Zone needs its zone: a Box, Sphere, or Capsule Collider with Is Trigger on the same object.` | Press **Add a zone**, then size the box. |
| `Door Zone sends the signal "door open", which nothing listens for.` | The names differ. Use the **Names** menu beside the field to pick the same name on both. |
| `The TubeKit On Signal on Door is set to Play, but it has no animation to play.` | Make the door's clip in the Animation window, as in [Parts that move](level-moving-parts.md). |

## Next

- [Sounds of your level](level-sounds.md): an alarm that sounds, a hum that plays from the start.
- [The level's checks and their fixes](level-checks.md): every message about triggers and signals.
- [Signals](../UNITY.md#moving-parts-signals-and-sounds) in TubeKit for Unity's manual.
