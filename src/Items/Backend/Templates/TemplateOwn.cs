// Calibers and magazine fits of a package's own (the second step): a copy of a
// game caliber or fit, its own ID and name, registered before the items that name them. And the resolution of what an
// item names: "template", "own:<id>", or a game caliber's or fit's content ID.
//
// Game side (v200596): RoundTypeDef (_displayName, holds no references, no OnEnable), RoundContainerTypeDef
// (_displayName, _type), ItemRoundDef._parentType, ItemRoundContainerDef (_type, _compatibleRoundTypes),
// ItemFirearmDef (_roundTypes, _compatibleContainers). Proven by the prototype's caliber, fit, and both suites.
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Footlong.Content;
using UnityEngine;

namespace TubeKit.Backend
{
    internal sealed class TemplateDefinition
    {
        internal TubeMod Mod;
        /// <summary>the package that declares it, or null for one the mod's code declared (ModItems.AddMountType)</summary>
        internal PackageState Package;
        internal PkgDefinition Data;
        internal bool IsCaliber => Data.Kind == "caliber";
        /// <summary>a mount type of the mod's own (ItemMounts.cs)</summary>
        internal bool IsMount => Data.Kind == "mountType";
        internal string ContentId;
        internal ReferencableAsset Asset;
        internal Type ListedAs;
        internal string Why;
        internal string Logged;
        internal string What => $"{(IsCaliber ? "caliber" : IsMount ? "mount type" : "magazine fit")} {Data.Id} of " +
                                (Package != null ? "the package " + System.IO.Path.GetFileName(Package.Folder ?? "") : Mod.Name);
    }

    internal static class TemplateOwn
    {
        static readonly List<TemplateDefinition> defs = new List<TemplateDefinition>();
        static readonly object gate = new object();

        internal static TemplateDefinition Add(TubeMod mod, PackageState st, PkgDefinition d)
        {
            if (d.Kind == "mountType")
            {
                // one mount type per mod and ID: a second declaration (a package and the code, or two packages) is the first
                var have = MountType(mod, d.Id);
                if (have != null)
                {
                    string cid = d.ContentId ?? mod.ContentId("MountType", d.Id);
                    if (cid != have.ContentId)
                        mod.Log.Warning($"The mount type {d.Id} is declared twice with two content IDs, {have.ContentId} and {cid}. The first is kept.");
                    return have;
                }
            }
            var td = new TemplateDefinition
            {
                Mod = mod, Package = st, Data = d,
                ContentId = d.ContentId ?? mod.ContentId(d.Kind == "caliber" ? "RoundType" : d.Kind == "mountType" ? "MountType" : "RoundContainerType", d.Id),
                ListedAs = d.Kind == "caliber" ? typeof(RoundTypeDef) : d.Kind == "mountType" ? typeof(MountTypeDef) : typeof(RoundContainerTypeDef),
            };
            lock (gate) defs.Add(td);
            return td;
        }

        /// <summary>the mod's mount type of that ID, declared by a package or by its code, or null</summary>
        internal static TemplateDefinition MountType(TubeMod mod, string id)
        {
            lock (gate)
                foreach (var d in defs)
                    if (d.Mod == mod && d.IsMount && d.Data.Id == id) return d;
            return null;
        }

        /// <summary>
        /// the definition made and put in the game's content now, when the content is up (an item built before the next
        /// content pass). Main thread. Never throws
        /// </summary>
        internal static void MakeNow(TemplateDefinition d)
        {
            if (d == null || d.Why != null || !Lifecycle.ContentUp) return;
            if (d.Mod.Status.State == FeatureState.Off) return;
            try
            {
                if (d.Asset == null) Make(d);
                var byExt = ContentTables.ByExtRef;
                if (byExt.TryGetValue(d.ContentId, out var other) && other != null && other != d.Asset)
                {
                    Fail(d, $"its content ID {d.ContentId} is taken by something else in the game's content");
                    return;
                }
                if (!byExt.TryGetValue(d.ContentId, out var have) || have != d.Asset) ContentTables.Add(d.Asset, d.ListedAs, d.ContentId);
            }
            catch (TemplateDefs.TemplateException e) { Fail(d, e.Message); }
            catch (Exception e) { Fail(d, "making it failed (" + e.GetType().Name + ": " + e.Message + ")"); }
        }

        internal static TemplateDefinition[] All()
        {
            lock (gate) return defs.ToArray();
        }

        static void Fail(TemplateDefinition d, string why)
        {
            why = VendoBackend.Plain(why);
            d.Why = why;
            if (d.Logged == why) return;
            d.Logged = why;
            d.Mod.Log.Warning($"The {d.What} is unavailable: {why}.");
        }

        /// <summary>every definition made once and put in the tables. True when the tables changed</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool Put(Dictionary<string, ReferencableAsset> byExt, HashSet<string> ours)
        {
            bool changed = false;
            foreach (var d in All())
            {
                bool off = d.Mod.Status.State == FeatureState.Off;
                if (d.Asset == null && d.Why == null && !off)
                {
                    try { Make(d); }
                    catch (TemplateDefs.TemplateException e) { Fail(d, e.Message); }
                    catch (Exception e) { Fail(d, "making it failed (" + e.GetType().Name + ": " + e.Message + ")"); }
                }
                if (d.Asset == null) continue;
                if (d.Why != null || off)
                {
                    if (byExt.TryGetValue(d.ContentId, out var cur) && cur == d.Asset) { ContentTables.Remove(d.Asset, d.ListedAs, d.ContentId); changed = true; }
                    continue;
                }
                if (byExt.TryGetValue(d.ContentId, out var other) && other != null && other != d.Asset)
                {
                    Fail(d, $"its content ID {d.ContentId} is taken by something else in the game's content");
                    continue;
                }
                if (!byExt.TryGetValue(d.ContentId, out var have) || have != d.Asset) changed = true;
                ContentTables.Add(d.Asset, d.ListedAs, d.ContentId);
                ours.Add(d.ContentId);
            }
            return changed;
        }

        /// <summary>a copy of the template's caliber or fit (Instantiate is safe for both: no references, no OnEnable)</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Make(TemplateDefinition d)
        {
            string tpl = d.Data.Template;
            ReferencableAsset source;
            if (d.IsMount)
            {
                if (!ItemFeatures.MountTypes.IsAvailable) throw new TemplateDefs.TemplateException(VendoBackend.Plain(ItemFeatures.MountTypes.Reason));
                // a copy of the game mount type: its fit (rail or other, reversible or not); a mount type of its own object,
                // so only the mod's attachments and mounts that name it fit each other
                source = Lookup(VendoMath.GameItemId(tpl)) as MountTypeDef ?? Lookup(tpl) as MountTypeDef;
                if (source == null) throw new TemplateDefs.TemplateException("the game has no mount type " + tpl + ". Name a game mount type, such as 1913Rail");
                var mt = UnityEngine.Object.Instantiate(source);
                mt.name = "TubeKit mount type " + d.Data.Id;
                mt.hideFlags = HideFlags.DontUnloadUnusedAsset;
                mt.RefId = ExternalReference.Create(d.ContentId);
                ContentTables.SetField(mt, "_displayName", d.Data.Name ?? d.Data.Id);
                ContentTables.SetField(mt, "_isBespoke", true);
                d.Asset = mt;
                return;
            }
            // the template is the game's caliber or fit itself, short or full; a round or magazine naming one is taken too
            source = Lookup(VendoMath.GameItemId(tpl));
            if (d.IsCaliber && source is RoundTypeDef || !d.IsCaliber && source is RoundContainerTypeDef) { }
            else if (d.IsCaliber)
            {
                var item = VendoBackend.FindGameItem(tpl);
                if (item != null)
                {
                    if (!item.TryGetProperty<ItemRoundDef>(out var rd) || rd == null) throw new TemplateDefs.TemplateException(tpl + " is not a round");
                    source = Lookup(TemplateFields.RefIdOf(TemplateFields.Get(rd, "_parentType")));
                }
                else source = Lookup(tpl) as RoundTypeDef ?? Lookup(VendoMath.GameItemId(tpl)) as RoundTypeDef;
                if (!(source is RoundTypeDef)) throw new TemplateDefs.TemplateException("the game has no caliber " + tpl + ". Name a game caliber, such as RoundType_9x19mmParabellum");
            }
            else
            {
                var item = VendoBackend.FindGameItem(tpl);
                if (item != null)
                {
                    if (!item.TryGetProperty<ItemRoundContainerDef>(out var cd) || cd == null) throw new TemplateDefs.TemplateException(tpl + " is not a magazine");
                    source = Lookup(TemplateFields.RefIdOf(TemplateFields.Get(cd, "_type")));
                }
                else source = Lookup(tpl) as RoundContainerTypeDef ?? Lookup(VendoMath.GameItemId(tpl)) as RoundContainerTypeDef;
                if (!(source is RoundContainerTypeDef)) throw new TemplateDefs.TemplateException("the game has no magazine fit " + tpl + ". Name a game fit, such as RC_Magazine_GPistol_9mm_FullSize");
            }
            var copy = UnityEngine.Object.Instantiate(source);
            copy.name = "TubeKit " + (d.IsCaliber ? "caliber " : "fit ") + d.Data.Id;
            copy.hideFlags = HideFlags.DontUnloadUnusedAsset;
            copy.RefId = ExternalReference.Create(d.ContentId);
            ContentTables.SetField(copy, "_displayName", d.Data.Name ?? d.Data.Id);
            d.Asset = copy;
        }

        static ReferencableAsset Lookup(string id) => !string.IsNullOrEmpty(id) && ContentTables.ByExtRef.TryGetValue(id, out var a) ? a : null;

        // ------------------------------------------------------------------------------------------------ resolving
        /// <summary>the definition of the item's package with that ID and kind, made and usable, else throws with the reason</summary>
        static TemplateDefinition Own(TemplateItem t, string id, bool caliber)
        {
            foreach (var d in All())
                if (d.Package == t.Pi.Package && d.Data.Id == id && d.IsCaliber == caliber && !d.IsMount)
                {
                    if (d.Why != null) throw new TemplateDefs.TemplateException($"its {(caliber ? "caliber" : "fit")} own:{id} is unavailable: {d.Why}");
                    if (d.Asset == null) throw new TemplateDefs.TemplateException($"its {(caliber ? "caliber" : "fit")} own:{id} is not made yet");
                    return d;
                }
            throw new TemplateDefs.TemplateException($"the package's definitions have no {(caliber ? "caliber" : "magazine fit")} {id}");
        }

        /// <summary>
        /// the content IDs a list of names stands for: "template" is the template's own list, "own:&lt;id&gt;" a
        /// definition of the package, anything else a game caliber's or fit's content ID. Null names: the template's list
        /// </summary>
        internal static string[] Resolve(TemplateItem t, IList<string> names, string[] fromTemplate, bool caliber)
        {
            if (names == null) return fromTemplate;
            var outp = new List<string>();
            foreach (var n in names)
            {
                if (string.IsNullOrEmpty(n)) continue;
                if (n == "template") { foreach (var x in fromTemplate) if (!outp.Contains(x)) outp.Add(x); continue; }
                string id;
                if (n.StartsWith("own:", StringComparison.Ordinal)) id = Own(t, n.Substring(4), caliber).ContentId;
                else
                {
                    var a = Lookup(n) ?? Lookup(VendoMath.GameItemId(n));
                    bool right = caliber ? a is RoundTypeDef : a is RoundContainerTypeDef;
                    if (!right) throw new TemplateDefs.TemplateException($"the game has no {(caliber ? "caliber" : "magazine fit")} {n}");
                    id = a.RefId.RefId;
                }
                if (!outp.Contains(id)) outp.Add(id);
            }
            if (outp.Count == 0) throw new TemplateDefs.TemplateException("its list of " + (caliber ? "calibers" : "fits") + " is empty");
            return outp.ToArray();
        }

        /// <summary>one name ("template", "own:&lt;id&gt;"): the content ID, or the template's when it is "template"</summary>
        internal static string ResolveOne(TemplateItem t, string name, string fromTemplate, bool caliber)
        {
            if (string.IsNullOrEmpty(name) || name == "template") return fromTemplate;
            return Resolve(t, new[] { name }, new[] { fromTemplate }, caliber)[0];
        }

        internal static string[] Ids<T>(ExternalReference<T>[] refs) where T : class, IReferencableAsset
        {
            var outp = new List<string>();
            foreach (var r in refs ?? new ExternalReference<T>[0])
                if (!string.IsNullOrEmpty(r.RefId)) outp.Add(r.RefId);
            return outp.ToArray();
        }

        internal static ExternalReference<T>[] Refs<T>(string[] ids) where T : class, IReferencableAsset
        {
            var r = new ExternalReference<T>[ids.Length];
            for (int i = 0; i < ids.Length; i++) r[i] = ExternalReference<T>.Create(ids[i]);
            return r;
        }

        internal static bool Same(string[] a, string[] b)
        {
            if (a.Length != b.Length) return false;
            foreach (var x in a) if (Array.IndexOf(b, x) < 0) return false;
            return true;
        }
    }
}
