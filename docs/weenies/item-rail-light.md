<!-- kind: tutorial -->
# A rail light with a switch

A flashlight for a rail, switched on and off with a button.

![The sample rail light on a rifle's rail in the Indoor Range, switched on, its lens lit](img/item-rail-light-on.jpg)

## What you will make

A flashlight that clicks onto a gun's rail. The hand that holds it taps B or Y, and the beam and the glowing lens come
on and go off together. Your project's sample **Rail Light** is one: this page goes through it part by part, so you can
change it or make your own the same way.

## What you need

- [A rail attachment](item-rail-attachment.md), read: a light is a rail attachment with a light and a switch.
- The game closed, for the test at the end.

## Steps

### The item

1. To make a new light, click an empty part of the Hierarchy and choose **GameObject > TubeKit > Rail Light**. To
   follow along, click the sample **Rail Light** prefab in `Assets > Rail Kit > Items` instead.

   Both are the same item, made of Unity's cylinders. Its children:

   | Child | What it is |
   | --- | --- |
   | **Hull** | A Box Collider: what hits and what hands find. |
   | **Body** | The dark body. |
   | **Lens** | The glowing lens, with a **TubeKit Show When** of `Light`. |
   | **Beam** | A Unity **Light** of type **Spot**, with a **TubeKit Show When** of `Light`. |
   | **RailPoint**, **Sensor**, **Grip** | The attach point, the mount sensor, and the grab point, as on every rail attachment. |

   The root has a **TubeKit Toggle** named `Light`: the switch.

   ![The TubeKit Item inspector of the rail light, with the Attachment group marked 1 and Add Toggle marked 2](img/item-rail-light-inspector.png)

2. Look at the **Attachment** group (1 in the picture).

   **Kind** is **Laser Light**, and the footprint runs from `-0.04` to `0.04`. The rest is as on
   [A rail attachment](item-rail-attachment.md).

3. To put a switch on an item of your own, press **Add Toggle** (2 in the picture).

   A **TubeKit Toggle** named `Light` is added to the root. The sample has one already.

### The switch

4. Scroll the Inspector down to **TubeKit Toggle**, under **TubeKit Item**.

   ![The TubeKit Toggle inspector of the rail light, with Button marked 1](img/item-rail-light-toggle.png)

5. Leave **Button** (1 in the picture) on **Secondary**.

   **Secondary** is B or Y, the button the game's own lasers and lights use. **Trigger** works too. **Primary**, A or
   X, also takes a held attachment off its mount, so the inspector warns against it on an attachment.

6. Look at the other fields of the toggle.

   | Field | What it is |
   | --- | --- |
   | **Toggle Name** | `Light`. The parts that follow the switch name it. |
   | **Starts On** | Unchecked: the light is off when it is spawned. |
   | **Works While Attached** | Checked: the switch works while the light is on a rail. |
   | **Max Press** | `0.6` seconds. A longer press does not flip the switch. |
   | **Sound On**, **Sound Off** | A click of your own when it switches. Drag a sound onto each. |

### The beam and the lens

7. Double-click the **Rail Light** prefab, and click **Beam** in the Hierarchy.

   The Inspector shows a Unity **Light** of type **Spot**, and a **TubeKit Show When**. The light shines along the
   GameObject's z axis, the blue arrow of the move handle. Its color, intensity, range, spot angles, and whether it
   casts shadows go into the game. A light must be **Spot** or **Point**.

8. Look at **Toggle Name** on its **TubeKit Show When**.

   It lists the root's toggles and shows `Light`. The part, everything under it, and its light show only while the
   toggle `Light` is on. **Lens** has the same, so the lens glows only while the light is on.

9. To make your own lens glow, give its material **Emission**, as in [Materials and textures](item-materials.md), and
   add **TubeKit > TubeKit Show When** to its GameObject with **Add Component**.

   Never put TubeKit Show When on the item's root.

10. Press the left arrow at the top left of the Hierarchy, and **Save** when Unity asks.

### Test it

11. Close the game, if it runs, and press **Test in Game** in the TubeKit window.

    The test flips each toggle on and off, and checks that the parts and the light follow it.

## Check it worked

The Output has these lines among the others:

```text
PASS RailLight: the toggle Light turns on
PASS RailLight: Lens shows while Light is on: ...
PASS RailLight: the light on Beam is on while Light is on: ...
PASS RailLight: the toggle Light turns off
PASS RailLight: Lens hides while Light is off: ...
PASS RailLight: the light on Beam is off while Light is off: ...
```

The pictures under the test's line show `RailLight` at rest and dark, `RailLight_mounted` on the gun's rail, and
`RailLight_Light_on` with the lens lit and the beam on. In a headset, put the light on a gun's rail, hold it by its
own grip, and tap B or Y.

## If it did not work

| You see | Do this |
| --- | --- |
| `The light on ... is off in the editor, and it shines in the game. ...` | A light turned off in Unity still shines. Turn it on, and switch it with a toggle and a TubeKit Show When. |
| `... is shown when the toggle ... is on, and the item has no toggle of that name. ...` | Set **Toggle Name** of the TubeKit Show When to a toggle of the root, or add the toggle with **Add Toggle**. |
| `The toggle Light uses the Primary button. On an attachment, Primary also takes a held attachment off its mount. Use Secondary or Trigger.` | Set **Button** to **Secondary** or **Trigger**. |

## Next

- [A rail laser](item-rail-laser.md): the game's own laser, with its beam and dot.
- [Lights and switches](../UNITY.md#lights-and-switches) in TubeKit for Unity's manual.
