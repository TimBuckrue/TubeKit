// A game item of an item sheet (docs\ITEM_SHEET.md) drawn in the Scene view: the sheet's meshes with the sheet's
// pictures of the game's base maps, handed to the Scene view's camera before it draws, so the pipeline lights them as the
// scene. A look tints and dims them, and a see-through look draws them faint: the template behind a model
// (TemplateGhost) and a game part at its object (GamePartView) draw through here. The materials and meshes live in
// memory, hidden and never saved, and nothing of it is selectable or part of the scene.
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TubeKit.Unity.Editor
{
    /// <summary>How a sheet's mesh is drawn: a tint multiplied in, how bright, and how see-through.</summary>
    internal struct ItemLook
    {
        internal Color Tint;
        /// <summary>1 for the sheet's own colors, less for dimmer.</summary>
        internal float Bright;
        /// <summary>1 for solid, less for see-through.</summary>
        internal float Alpha;

        internal ItemLook(Color tint, float bright, float alpha)
        {
            Tint = tint;
            Bright = bright;
            Alpha = alpha;
        }

        internal bool SeeThrough => Alpha < 0.999f;

        internal string Key => ColorUtility.ToHtmlStringRGBA(Tint) + "|" + Bright.ToString("0.00") + "|" + Alpha.ToString("0.00");

        /// <summary>The color the sheet's material color is multiplied by.</summary>
        internal Color Multiply => new Color(Tint.r * Bright, Tint.g * Bright, Tint.b * Bright, Alpha);
    }

    [InitializeOnLoad]
    internal static class ItemDraw
    {
        static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();

        static ItemDraw()
        {
            AssemblyReloadEvents.beforeAssemblyReload -= Free;
            AssemblyReloadEvents.beforeAssemblyReload += Free;
            ItemSheets.Cleared -= Free;
            ItemSheets.Cleared += Free;
        }

        static void Free()
        {
            foreach (var m in materials.Values) if (m != null) UnityEngine.Object.DestroyImmediate(m);
            materials.Clear();
        }

        /// <summary>
        /// The look a template's object gets for its state: still drawn by the template, dimmed; replaced by a node of
        /// the author's, see-through green; hidden with nothing in its place, faint gray.
        /// </summary>
        internal static ItemLook Of(GhostState s)
        {
            switch (s)
            {
                case GhostState.Replaced: return new ItemLook(new Color(0.55f, 1f, 0.65f), 0.9f, 0.32f);
                case GhostState.Hidden: return new ItemLook(new Color(0.75f, 0.75f, 0.75f), 0.8f, 0.14f);
                default: return new ItemLook(new Color(1f, 0.93f, 0.85f), 0.72f, 1f);
            }
        }

        /// <summary>The look of a game part at its object: the game's own colors, a little dimmed, so the author's model reads beside it.</summary>
        internal static readonly ItemLook Part = new ItemLook(Color.white, 0.85f, 1f);

        /// <summary>A material of the sheet in a look, made once. Null when no lit shader is found.</summary>
        internal static Material MaterialOf(ItemSheet sheet, string name, ItemLook look)
        {
            var sm = sheet != null && name != null ? sheet.Material(name) : null;
            string key = (sheet != null ? sheet.Id : "") + "|" + (name ?? "(none)") + "|" + (sm != null ? sm.BaseMap : "") + "|" + look.Key;
            if (materials.TryGetValue(key, out var have) && have != null) return have;
            var shader = Shader.Find(MaterialBridge.UrpLit) ?? Shader.Find("Standard");
            if (shader == null) return null;
            var m = new Material(shader) { name = "TubeKit item sheet " + (name ?? ""), hideFlags = HideFlags.HideAndDontSave };
            var c = sm != null && sm.Color != null ? new Color(sm.Color[0], sm.Color[1], sm.Color[2], 1f) : new Color(0.6f, 0.6f, 0.6f, 1f);
            var mul = look.Multiply;
            m.SetColor("_BaseColor", new Color(c.r * mul.r, c.g * mul.g, c.b * mul.b, mul.a));
            var picture = ItemSheets.Picture(sm);
            if (picture != null) m.SetTexture("_BaseMap", picture);
            m.SetFloat("_Smoothness", 0.3f);
            if (look.SeeThrough) SeeThrough(m);
            materials[key] = m;
            return m;
        }

        /// <summary>URP Lit made see-through: alpha blended, no depth written, drawn after the solid scene.</summary>
        internal static void SeeThrough(Material m)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
        }

        /// <summary>One renderer of the sheet at a place in the world, in a look, for one camera's next draw. False when its mesh does not read.</summary>
        internal static bool Draw(ItemSheet sheet, int renderer, Matrix4x4 world, ItemLook look, Camera cam)
        {
            var mesh = ItemSheets.Mesh(sheet, renderer, out _);
            if (mesh == null || cam == null) return false;
            var r = sheet.Renderers[renderer];
            for (int s = 0; s < mesh.subMeshCount && s < r.Materials.Count; s++)
            {
                var m = MaterialOf(sheet, r.Materials[s], look);
                if (m != null) Graphics.DrawMesh(mesh, world, m, 0, cam, s, null, ShadowCastingMode.Off, false);
            }
            return true;
        }

        /// <summary>True when the object at index and every object above it is switched on in the prefab.</summary>
        internal static bool Active(ItemSheet sheet, int index)
        {
            for (int i = index; i >= 0; i = sheet.Objects[i].ParentIndex)
                if (!sheet.Objects[i].Active) return false;
            return true;
        }
    }
}
