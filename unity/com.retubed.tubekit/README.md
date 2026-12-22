# TubeKit for Unity

A Unity editor package that makes RETUBED mods from prefabs and scenes. Items, rail attachments, and sandbox levels are
set up with TubeKit's components, checked, exported as TubeKit item packages, and built, installed, tested, and zipped from one window. It
also opens an item package, or an H3VR mod through TubeKit's converter, as prefabs.

## What it needs

- Unity 6000.3.3f1 and URP 17.3.
- RETUBED 0.2.20 or newer with mods on, and TubeKit installed on its Mods page. The package runs TubeKit's tools with
  RETUBED's own Python.
- Nothing of the game. Game items, surfaces, mount types, and VendO folders are named by ID.

## First steps

1. Make a project with TubeKit's tools:
   `<RETUBED>\app\python\python.exe <RETUBED>\recompdata\mods\BepInEx\plugins\H3VR2-TubeKit\tools\tubekit.py unity-new <project> --name "My Mod"`
2. Open it in Unity 6000.3.3f1. On first open a TubeKit box offers **Set Up Project**: press it. It sets up URP and adds
   the first mod with three sample items. After **Not Now**, choose **TubeKit > Set Up Project**.
3. In the TubeKit window, choose the RETUBED folder, then press **Test in Game**.

## The guide

TubeKit 4 Weenies, the step by step pages, are [docs/weenies](../../docs/weenies/README.md) in TubeKit's folder, opened
by **TubeKit > Documentation**. The manual is [docs/UNITY.md](../../docs/UNITY.md), opened by **TubeKit > Unity
Manual**. For authors who
know MeatKit: [docs/FROM_MEATKIT.md](../../docs/FROM_MEATKIT.md).

MIT licensed, as TubeKit.
