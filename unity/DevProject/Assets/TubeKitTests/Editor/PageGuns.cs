// The guns of TubeKit 4 Weenies' gun pages, each made as its page tells the reader to make it, for DocShots (the
// pages' pictures, DocShotsGuns.cs) and GunsInGame (Test in Game on them, GunsInGame.cs). Developer only.
//
//   Rifle         GameObject > TubeKit > Rifle as it comes (gun-rifle.md)
//   Shotgun       the Rifle starter on Model37, its children deleted, a cube ForeEnd bound as the slide (gun-pump.md)
//   BoltRifle     on M24A1: cubes Bolt (bolt) and Trigger (trigger) (gun-bolt-action.md)
//   BreakShotgun  on ThrowbackSingleShotgun_12Gauge: a cube Barrel (barrel) (gun-break-action.md)
//   BlockRifle    on RollingBlockRifle8x50: cubes BreechBlock (breech block) and Hammer (hammer) (gun-rolling-block.md)
//   Revolver      the Pistol starter on PythonRevolver, its children deleted: a cylinder Cylinder (cylinder), cubes
//                 Hammer (hammer) and Trigger (trigger) (gun-revolver.md)
//   Spas          the Rifle starter on SPAS12, its children deleted: cubes Pump (pump) and Stock (stock) (gun-spas12.md)
//   Knife         the Knife starter as it comes, on KitchenKnife (item-knife.md)
//   MuzzleDevice  the Muzzle Device starter as it comes, on MuzzleDevice_A2FlashHider (gun-muzzle-device-own.md)
// The six have Hide Template Bound, Colliders Template, and Folders item:<template>, with the positions and sizes the
// pages give: each shape on the box of the template's part it is bound to, as the template sheets of game build
// v200599 draw it, and the Spas's as those of v200609 do.
using System;
using System.Collections.Generic;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.DevTests
{
    internal static class PageGuns
    {
        internal sealed class Shape
        {
            internal string Name;
            internal PrimitiveType Primitive;
            internal Vector3 Pos, Euler, Scale;
            internal PartRole Role;
        }

        internal sealed class Gun
        {
            /// <summary>the starter the page begins from</summary>
            internal StarterKind Starter;
            /// <summary>the prefab's file name, the item's ID, and its display name</summary>
            internal string File, Id, Name;
            /// <summary>the template the page sets, or null for the starter as it comes</summary>
            internal string Template;
            /// <summary>the page that makes it, in docs\weenies</summary>
            internal string Page;
            internal Shape[] Shapes;
        }

        static Shape S(string name, PrimitiveType shape, PartRole role, Vector3 pos, Vector3 scale, Vector3 euler = default) =>
            new Shape { Name = name, Primitive = shape, Role = role, Pos = pos, Scale = scale, Euler = euler };

        /// <summary>the Rifle, the five guns that do not load themselves, in the pages' order, then the Spas, the Knife, and the MuzzleDevice</summary>
        internal static readonly Gun[] All =
        {
            new Gun { Starter = StarterKind.Rifle, File = "Rifle", Id = "Rifle", Name = "Rifle", Page = "gun-rifle.md" },
            new Gun
            {
                Starter = StarterKind.Rifle, File = "Shotgun", Id = "Shotgun", Name = "Shotgun", Template = "Model37", Page = "gun-pump.md",
                Shapes = new[] { S("ForeEnd", PrimitiveType.Cube, PartRole.Slide, new Vector3(0f, -0.032f, 0.2f), new Vector3(0.05f, 0.047f, 0.33f)) },
            },
            new Gun
            {
                Starter = StarterKind.Rifle, File = "BoltRifle", Id = "BoltRifle", Name = "Bolt Rifle", Template = "M24A1", Page = "gun-bolt-action.md",
                Shapes = new[]
                {
                    S("Bolt", PrimitiveType.Cube, PartRole.Bolt, new Vector3(0f, 0.002f, -0.09f), new Vector3(0.025f, 0.021f, 0.048f)),
                    S("Trigger", PrimitiveType.Cube, PartRole.Trigger, new Vector3(0f, -0.046f, -0.095f), new Vector3(0.008f, 0.058f, 0.027f)),
                },
            },
            new Gun
            {
                Starter = StarterKind.Rifle, File = "BreakShotgun", Id = "BreakShotgun", Name = "Break Shotgun", Template = "ThrowbackSingleShotgun_12Gauge",
                Page = "gun-break-action.md",
                Shapes = new[] { S("Barrel", PrimitiveType.Cube, PartRole.Barrel, new Vector3(0f, 0.026f, 0.426f), new Vector3(0.034f, 0.054f, 0.66f)) },
            },
            new Gun
            {
                Starter = StarterKind.Rifle, File = "BlockRifle", Id = "BlockRifle", Name = "Block Rifle", Template = "RollingBlockRifle8x50", Page = "gun-rolling-block.md",
                Shapes = new[]
                {
                    S("BreechBlock", PrimitiveType.Cube, PartRole.BreechBlock, new Vector3(0.006f, 0.046f, 0.062f), new Vector3(0.029f, 0.05f, 0.043f)),
                    S("Hammer", PrimitiveType.Cube, PartRole.Hammer, new Vector3(0f, 0.039f, 0.03f), new Vector3(0.017f, 0.063f, 0.044f)),
                },
            },
            new Gun
            {
                Starter = StarterKind.Pistol, File = "Revolver", Id = "Revolver", Name = "Revolver", Template = "PythonRevolver", Page = "gun-revolver.md",
                Shapes = new[]
                {
                    S("Cylinder", PrimitiveType.Cylinder, PartRole.Cylinder, new Vector3(0f, -0.012f, 0.002f), new Vector3(0.039f, 0.021f, 0.039f), new Vector3(90f, 0f, 0f)),
                    S("Hammer", PrimitiveType.Cube, PartRole.Hammer, new Vector3(0f, -0.014f, -0.046f), new Vector3(0.01f, 0.052f, 0.034f)),
                    S("Trigger", PrimitiveType.Cube, PartRole.Trigger, new Vector3(0f, -0.052f, -0.014f), new Vector3(0.006f, 0.035f, 0.026f)),
                },
            },
            new Gun
            {
                Starter = StarterKind.Rifle, File = "Spas", Id = "Spas", Name = "SPAS", Template = "SPAS12", Page = "gun-spas12.md",
                Shapes = new[]
                {
                    S("Pump", PrimitiveType.Cube, PartRole.Pump, new Vector3(0f, 0.055f, 0.476f), new Vector3(0.063f, 0.077f, 0.285f)),
                    S("Stock", PrimitiveType.Cube, PartRole.Stock, new Vector3(0f, -0.002f, -0.301f), new Vector3(0.042f, 0.106f, 0.037f)),
                },
            },
            new Gun { Starter = StarterKind.Knife, File = "Knife", Id = "Knife", Name = "Knife", Page = "item-knife.md" },
            new Gun { Starter = StarterKind.MuzzleDevice, File = "MuzzleDevice", Id = "MuzzleDevice", Name = "Muzzle Device", Page = "gun-muzzle-device-own.md" },
        };

        /// <summary>
        /// the gun's prefab at folder/File.prefab: the starter, then as the page goes on: the template set, the
        /// starter's children deleted, the shapes added under the root with their parts, Hide Template Bound, Colliders
        /// Template, and the template's folder. No shapes: the starter as it comes. Null with why when it was not made
        /// </summary>
        internal static GameObject Make(string folder, Gun g, out string why)
        {
            string path = folder + "/" + g.File + ".prefab";
            var asset = Starters.Make(g.Starter, path, g.Id, g.Name, null, false, out why);
            if (asset == null || g.Shapes == null) return asset;
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                for (int i = root.transform.childCount - 1; i >= 0; i--) UnityEngine.Object.DestroyImmediate(root.transform.GetChild(i).gameObject);
                foreach (var s in g.Shapes)
                {
                    var go = GameObject.CreatePrimitive(s.Primitive);
                    go.name = s.Name;
                    go.transform.SetParent(root.transform, false);
                    go.transform.localPosition = s.Pos;
                    go.transform.localRotation = Quaternion.Euler(s.Euler);
                    go.transform.localScale = s.Scale;
                    go.AddComponent<TubeKitPart>().role = s.Role;
                }
                var gun = root.GetComponent<TubeKitFirearm>();
                gun.template = g.Template;
                gun.hideTemplate = FirearmHide.Bound;
                gun.colliders = ColliderSource.Template;
                root.GetComponent<TubeKitItem>().vendo.folders = new List<string> { "item:" + g.Template };
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            catch (Exception e)
            {
                why = "the page's steps could not be done on " + path + ": " + e.Message;
                return null;
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }
    }
}
