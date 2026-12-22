// Kind gloves (item package format 7): a glove skin. The mod's definition is made as every template kind's is
// (TemplateDefs.MakeDef), so it carries a copy of the template's ItemWearableDef. Its gloveWornPrefab is pointed at a
// prefab entry of the session (RoundTemplates.SessionCopy, PrefabRef, PutEntry, as a round's prefab is): a copy of the
// template's worn prefab under the inactive holder, each SkinnedMeshRenderer under both hand roots given
// new Material(the template's material) with only the package's maps and values replaced. The game's GloveSwitcher (the
// player's hands and the Hub mirror's) and the wrist menu's proxy glove then load and draw it as any glove's: nothing
// of theirs is patched. The pickup object is the template's prefab, copied by TemplateCopy as a magazine's is, and the
// package's nodes, when they draw, replace its look. GloveSaves.cs wears a mod glove again after a scene load.
//
// Game side (v200599): ItemWearableDef (slot, gloveWornPrefab), Gloves (GetRoot), Wearable, InternalReference.AssetGuid.
// No member of GloveSwitcher, WristMenuGloveSwitcher, or HandAnimator is used.
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.Content;
using UnityEngine;
using XRHand = Footlong.Input.XRHand;

namespace TubeKit.Backend
{
    internal static class GloveTemplates
    {
        /// <summary>the shader a template glove's material must be on: the one whose maps a skin replaces</summary>
        internal const string Shader = MaterialRules.StandardShader;
        /// <summary>the material properties a skin sets, the game's standard shader's</summary>
        internal const string BaseMap = "_BaseMap", NormalMap = "_BumpMap", PackedMap = "_PbrMap", Tint = "_BaseColor", NormalScale = "_BumpScale", NormalKeyword = "_NORMALMAP";
        /// <summary>
        /// the tint map mode of the game's colorway gloves (Gloves_Camo_1 to Gloves_Utility_8): the shader's keyword and the
        /// float of the same name that switches it, which MaterialRules sets 0 on every material TubeKit makes. With it on,
        /// the colors come from the colorway's tint map and the base map is a blank under them, so a skin turns it off: the
        /// variant without it is the one the game's named gloves (Tactical Gloves and others) are drawn with
        /// </summary>
        internal const string TintMapMode = "_USERGBTINTMAP";

        /// <summary>null when the game has what a glove skin needs, else what is missing (ItemsBoot)</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string Probe()
        {
            foreach (var f in new[] { "slot", "gloveWornPrefab" })
                if (TemplateFields.Field(typeof(ItemWearableDef), f) == null) return "ItemWearableDef." + f;
            foreach (var f in new[] { "leftHandRoot", "rightHandRoot" })
                if (TemplateFields.Field(typeof(Gloves), f) == null) return "Gloves." + f;
            if (typeof(Gloves).GetMethod("GetRoot") == null) return "Gloves.GetRoot";
            if (typeof(Wearable).GetProperty("Def") == null) return "Wearable.Def";
            return null;
        }

        // ------------------------------------------------------------------------------------------------ the template
        /// <summary>null when the game item can be a glove's template, else why not (TemplateDefs.NotATemplate)</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string NotAGlove(ItemDef tpl, string asked)
        {
            if (!tpl.TryGetProperty<ItemWearableDef>(out var w) || w == null || w.slot != ItemWearableDef.Slot.Gloves)
                return asked + " is not a glove item. Choose a game glove, such as Gloves_Tactical_1, as the template";
            if (w.gloveWornPrefab == null || string.IsNullOrEmpty(w.gloveWornPrefab.AssetGuid))
                return asked + " has no worn gloves. Choose another game glove as the template";
            return null;
        }

        /// <summary>
        /// null when the template's worn prefab can be skinned: a Gloves object with a skinned mesh under each hand root,
        /// every material on the game's standard shader. Else why not. The template sheets use it too
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string CheckWorn(GameObject worn, string asked)
        {
            if (worn == null) return "the worn gloves of " + asked + " did not load";
            var gl = worn.GetComponent<Gloves>();
            if (gl == null) return "the worn gloves of " + asked + " have no Gloves component";
            foreach (var hand in new[] { XRHand.Left, XRHand.Right })
            {
                var root = gl.GetRoot(hand);
                var smrs = root != null ? root.GetComponentsInChildren<SkinnedMeshRenderer>(true) : new SkinnedMeshRenderer[0];
                if (smrs.Length == 0) return "the worn gloves of " + asked + " have no hand mesh for the " + (hand == XRHand.Left ? "left" : "right") + " hand";
                foreach (var smr in smrs)
                    foreach (var m in smr.sharedMaterials)
                    {
                        string shader = m != null && m.shader != null ? m.shader.name : "(none)";
                        if (shader != Shader)
                            return "the material of " + asked + " is on the shader " + shader + ", not the game's standard shader (" + Shader + "), so a skin cannot replace its maps. Choose another game glove as the template";
                    }
            }
            return null;
        }

        // ------------------------------------------------------------------------------------------------ the definition
        /// <summary>
        /// the glove's own: the template's worn prefab loaded now and copied as the prefab of the session, and the
        /// definition's gloveWornPrefab pointed at its entry. Throws a TemplateException with the reason
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Define(TemplateItem t, ItemDef def)
        {
            var wd = def.GetProperty<ItemWearableDef>();
            if (wd == null || wd.gloveWornPrefab == null) throw new TemplateDefs.TemplateException("the template " + t.Asked + " has no worn gloves");
            ObjectHandle<GameObject> handle;
            try { handle = wd.gloveWornPrefab.GetHandle(); }
            catch (Exception e) { throw new TemplateDefs.TemplateException("the worn gloves of " + t.Asked + " could not be loaded (" + e.GetType().Name + ": " + e.Message + ")"); }
            string why = CheckWorn(handle?.Object, t.Asked);
            if (why != null)
            {
                TemplateCopy.Release(handle);
                throw new TemplateDefs.TemplateException(why);
            }
            t.PrefabHandle = handle;   // kept for the session: the copy shares the template's mesh
            t.Guid = "tubekit-gloves:" + t.ContentId;
            RoundTemplates.SessionCopy(t, handle.Object);
            ContentTables.SetField(wd, "gloveWornPrefab", RoundTemplates.PrefabRef(t.Guid));
            Skin(t, 10000);
        }

        // ------------------------------------------------------------------------------------------------ the look
        internal static void SkinAll()
        {
            foreach (var t in TemplateDefs.All())
                if (t.Kind == ItemKind.Gloves && !t.Skinned && t.SessionPrefab != null && t.Why == null) Skin(t, 0);
        }

        /// <summary>
        /// the worn prefab's materials replaced by the skin, once: every SkinnedMeshRenderer under both hand roots, each
        /// template material replaced by one copy of it with the package's maps and values. False while the package's files
        /// are being read (wait: up to that many milliseconds for them). A file that cannot be read makes the item unavailable
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool Skin(TemplateItem t, int wait)
        {
            if (t.Skinned) return true;
            if (t.SessionPrefab == null) return false;
            var g = t.Data.Gloves;
            var tex = Packages.SessionTextures(t.Pi, new[] { g.Base, g.Normal, g.Packed }, wait, out var linear, out var why, out bool fatal);
            if (tex == null)
            {
                t.SkinWhy = why;
                if (fatal) { TemplateDefs.Fail(t, why); TemplateDefs.RequestApply(); }
                return false;
            }
            // a map of the wrong kind is drawn as it is, with one line that says what to fix
            if (linear[0]) t.Mod.Log.WarningOnce("tk-glovemap:" + t.Pi.Id + ":base", $"{t.What}: gloves.material.base: {g.Base} is a linear map, such as a normal or packed map, and the base map is a color map. Export it as a color texture.");
            if (g.Normal != null && !linear[1]) t.Mod.Log.WarningOnce("tk-glovemap:" + t.Pi.Id + ":normal", $"{t.What}: gloves.material.normal: {g.Normal} is a color map, and a normal map is linear. Export it as a normal map.");
            if (g.Packed != null && !linear[2]) t.Mod.Log.WarningOnce("tk-glovemap:" + t.Pi.Id + ":packed", $"{t.What}: gloves.material.packed: {g.Packed} is a color map, and a packed map is linear. Export it as a linear texture.");
            var made = new Dictionary<Material, Material>();
            int renderers = 0;
            var gl = t.SessionPrefab.GetComponent<Gloves>();
            foreach (var hand in new[] { XRHand.Left, XRHand.Right })
            {
                var root = gl != null ? gl.GetRoot(hand) : null;
                if (root == null) continue;
                foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var mats = smr.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        if (mats[i] == null) continue;
                        if (!made.TryGetValue(mats[i], out var m)) made[mats[i]] = m = Skinned(t, mats[i], tex[0], tex[1], tex[2]);
                        mats[i] = m;
                    }
                    smr.sharedMaterials = mats;
                    renderers++;
                }
            }
            t.Skinned = true;
            t.SkinWhy = null;
            KitLog.Detail($"items: {t.What} is drawn with its own skin ({renderers} hand mesh(es), {made.Count} material(s))");
            return true;
        }

        /// <summary>a copy of the template's material with only the package's maps and values replaced</summary>
        static Material Skinned(TemplateItem t, Material template, Texture2D baseMap, Texture2D normal, Texture2D packed)
        {
            var g = t.Data.Gloves;
            var m = new Material(template) { name = template.name + " (" + t.Pi.Id + ")", hideFlags = HideFlags.DontUnloadUnusedAsset };
            if (baseMap != null && m.HasProperty(BaseMap)) m.SetTexture(BaseMap, baseMap);
            // a skin's base map is the whole of its color: a colorway's tint map would draw over it (the game's hands came
            // out near black). Off, as on the named gloves, whose material is otherwise the same
            if (baseMap != null)
            {
                if (m.HasProperty(TintMapMode)) m.SetFloat(TintMapMode, 0f);
                m.DisableKeyword(TintMapMode);
            }
            if (normal != null && m.HasProperty(NormalMap))
            {
                m.SetTexture(NormalMap, normal);
                m.EnableKeyword(NormalKeyword);
            }
            if (packed != null && m.HasProperty(PackedMap)) m.SetTexture(PackedMap, packed);
            if (g.Color != null && m.HasProperty(Tint)) m.SetColor(Tint, new Color(g.Color[0], g.Color[1], g.Color[2], g.Color[3]));
            if (g.NormalScale.HasValue && m.HasProperty(NormalScale)) m.SetFloat(NormalScale, g.NormalScale.Value);
            return m;
        }

        // ------------------------------------------------------------------------------------------------ the pickup object
        /// <summary>TemplateCopy's check of the template's pickup object: null when it can be worn, else why not</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string Check(TemplateItem t, GameObject go)
        {
            if (go.GetComponent<Wearable>() == null) return "the template " + t.Asked + " has no Wearable on its pickup object, so it could not be worn";
            return null;
        }

        /// <summary>TemplateCopy's change of the pickup object: the package's nodes that draw replace the template's look</summary>
        internal static void Edit(TemplateCopy.Copy c)
        {
            bool draws = false;
            foreach (var n in c.Spec.Nodes) if (n.Mesh != null) { draws = true; break; }
            if (draws) TemplateCopy.Hide(c, r => true);
        }

        /// <summary>
        /// the VendO's picture: an inert copy of the skinned worn gloves, both hands as the prefab holds them, or null.
        /// The picture shows the skin, which the pickup object does not
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static GameObject Inert(TemplateItem t)
        {
            if (!Skin(t, 0) || t.SessionPrefab == null) return null;
            var copy = UnityEngine.Object.Instantiate(t.SessionPrefab);
            copy.name = t.SessionPrefab.name + " (picture)";
            copy.SetActive(false);
            foreach (var mb in copy.GetComponentsInChildren<MonoBehaviour>(true)) if (mb != null) UnityEngine.Object.DestroyImmediate(mb);
            foreach (var r in copy.GetComponentsInChildren<Transform>(true)) r.gameObject.SetActive(true);
            foreach (var smr in copy.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.updateWhenOffscreen = true;
            copy.transform.position = new Vector3(0f, -6000f, 0f);
            return copy;
        }
    }
}
