// Skins on the game's own items (item package format 8): which skins every loaded mod gives for which game item, and the
// player's choice for each item.
//
//  register  Packages.Load adds each skin it read (Add). Nothing of the game is touched yet
//  resolve   when the game's content is up, and again after every re-initialization: each item a skin names is found in
//            the game (VendoBackend.FindGameItem). One that is not there, or is a mod's own item, leaves the skin out on
//            it with one line in the mod's log. The items that have a skin get a SkinnedItem, keyed by their ItemDef: the
//            one dictionary the spawn postfix looks in (SkinApply)
//  choose    the choice is TubeKit's own setting, an entry of section [Skins] in BepInEx\config\retubed.tubekit.cfg keyed
//            by the item's content ID: "Default" (the game's look), "<mod GUID>/<skin ID>", or empty. Empty, or a skin
//            that is gone or left out, means the first usable skin, ordered by mod GUID then skin ID. An entry is bound
//            only for an item that has a skin, so a player without a skin mod finds no new line in the file
//  change    a change of the entry (the Skins page on the wrist menu, SkinPage) is applied at once to every copy of the item in
//            the level (SkinApply.Rechoose)
// A player without a skin mod: no entry, no patch (SkinApply installs it with the first skinned item), no page.
//
// Game side (v200599): ItemDef.RefId, VendoBackend.FindGameItem (the content tables). TemplateDefs.Of and
// VendoBackend.ByDef tell a mod's own item.
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using BepInEx.Configuration;
using Footlong.Content;

namespace TubeKit.Backend
{
    /// <summary>one skin of one mod's package</summary>
    internal sealed class SkinEntry
    {
        internal TubeMod Mod;
        internal PackageState Package;
        internal PkgSkin Data;
        internal PackageSkin Public;
        /// <summary>"&lt;mod GUID&gt;/&lt;skin ID&gt;": the value the choice stores</summary>
        internal string Key;
        internal readonly Dictionary<string, PkgSkinMaterial> ByMaterial = new Dictionary<string, PkgSkinMaterial>(StringComparer.Ordinal);
        /// <summary>the items it is left out on (a check at the first spawn failed)</summary>
        internal readonly HashSet<ItemDef> LeftOut = new HashSet<ItemDef>();
        /// <summary>the items it was checked against at a spawn</summary>
        internal readonly HashSet<ItemDef> Checked = new HashSet<ItemDef>();
        /// <summary>a reason it cannot be put on any item (a map that does not load), else null</summary>
        internal string Broken;

        internal bool UsableOn(ItemDef def) => Broken == null && !LeftOut.Contains(def);
    }

    /// <summary>one game item that has at least one skin</summary>
    internal sealed class SkinnedItem
    {
        internal ItemDef Def;
        internal string ContentId, Id, Name;
        /// <summary>ordered by mod GUID, then skin ID</summary>
        internal readonly List<SkinEntry> Skins = new List<SkinEntry>();
        internal ConfigEntry<string> Choice;
        /// <summary>the skin its copies draw with now; null: the game's own look</summary>
        internal SkinEntry Chosen;
        /// <summary>the copies spawned since TubeKit started, as the postfix saw them (dead ones are dropped as they are met)</summary>
        internal readonly List<UnityEngine.GameObject> Spawned = new List<UnityEngine.GameObject>();
    }

    internal static class SkinRegistry
    {
        internal const string Section = "Skins", Default = "Default";
        static readonly List<SkinEntry> all = new List<SkinEntry>();
        /// <summary>the spawn postfix's one lookup. Replaced whole at each resolve, never changed in place</summary>
        internal static Dictionary<ItemDef, SkinnedItem> ByDef = new Dictionary<ItemDef, SkinnedItem>();
        static readonly Dictionary<string, ConfigEntry<string>> entries = new Dictionary<string, ConfigEntry<string>>(StringComparer.Ordinal);
        static bool hooked;
        /// <summary>for the tests: resolves run</summary>
        internal static int Resolves;

        internal static IList<SkinEntry> All { get { lock (all) return all.ToArray(); } }

        // ------------------------------------------------------------------------------------------------ register
        /// <summary>from Packages.Load: one skin a package read</summary>
        internal static void Add(TubeMod mod, PackageState st, PkgSkin s, PackageSkin pub)
        {
            var e = new SkinEntry { Mod = mod, Package = st, Data = s, Public = pub, Key = mod.Guid + "/" + s.Id };
            foreach (var m in s.Materials) e.ByMaterial[m.Material] = m;
            lock (all)
            {
                foreach (var have in all)
                    if (have.Key == e.Key)
                    {
                        mod.Log.Warning($"Skin {s.Id} is given twice by this mod. The second is left out.");
                        return;
                    }
                all.Add(e);
            }
            if (!hooked)
            {
                hooked = true;
                Lifecycle.WhenContentReady(null, "TubeKit's skins", Resolve);
            }
            else if (Lifecycle.ContentUp) Host.Post(() => Safe.Run(null, "putting the skins on the game's items", Resolve));
        }

        // ------------------------------------------------------------------------------------------------ resolve
        /// <summary>the skins' items found in the game, the choices read, the page built, and what changed applied</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Resolve()
        {
            if (!ItemFeatures.Skins.IsAvailable)
            {
                if (All.Count > 0) KitLog.InfoOnce("tk-skins-off", "Mods' skins are not put on the game's items: " + ItemFeatures.Skins.Reason + ".");
                return;
            }
            Resolves++;
            var next = new Dictionary<ItemDef, SkinnedItem>();
            foreach (var e in All)
            {
                if (e.Mod.Status.State == FeatureState.Off) continue;
                foreach (var asked in e.Data.Items)
                {
                    ItemDef def = null;
                    string why = null;
                    try
                    {
                        def = VendoBackend.FindGameItem(asked);
                        if (def == null) why = "the game has no item " + asked + ". Name a game item's ID, such as G17Gen3";
                        else if (IsModItem(def)) why = asked + " is a mod's item. A skin is for the game's own items";
                    }
                    catch (Exception x) { why = asked + " could not be looked up (" + x.GetType().Name + ": " + x.Message + ")"; }
                    if (why != null)
                    {
                        LeaveOut(e, asked, why);
                        continue;
                    }
                    if (!next.TryGetValue(def, out var si))
                    {
                        ByDef.TryGetValue(def, out var old);
                        si = new SkinnedItem { Def = def, ContentId = def.RefId.RefId, Id = VendoMath.Tail(def.RefId.RefId), Name = ItemsGame.VendoName(def) ?? asked };
                        if (old != null) si.Spawned.AddRange(old.Spawned);
                        next[def] = si;
                    }
                    if (!si.Skins.Contains(e)) si.Skins.Add(e);
                }
            }
            foreach (var si in next.Values)
            {
                si.Skins.Sort((a, b) =>
                {
                    int c = string.CompareOrdinal(a.Mod.Guid, b.Mod.Guid);
                    return c != 0 ? c : string.CompareOrdinal(a.Data.Id, b.Data.Id);
                });
                si.Choice = Entry(si);
                si.Chosen = Choose(si);
            }
            var before = ByDef;
            ByDef = next;
            if (next.Count > 0) SkinApply.Install();
            // copies of an item that got its first skin now (a package loaded late) are found in the game's list
            foreach (var si in next.Values)
                if (!before.ContainsKey(si.Def)) SkinApply.FindSpawned(si);
            foreach (var si in next.Values) SkinApply.ApplyAll(si);
            foreach (var kv in before)
                if (!next.ContainsKey(kv.Key)) SkinApply.Restore(kv.Value);
            SkinPage.Build(next.Values);
            KitLog.Detail($"skins: {All.Count} skin(s), on {next.Count} game item(s)");
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool IsModItem(ItemDef def) => TemplateDefs.Of(def) != null || VendoBackend.ByDef.ContainsKey(def);

        /// <summary>the skin is left out on an item, with one line in its mod's log</summary>
        internal static void LeaveOut(SkinEntry e, string item, string why)
        {
            e.Public.SetLeftOut(item, why);
            e.Mod.Log.WarningOnce("tk-skin-out:" + e.Key + ":" + item + ":" + why, $"Skin {e.Data.Id} is left out on {item}: {why}.");
        }

        // ------------------------------------------------------------------------------------------------ choose
        /// <summary>the item's entry in TubeKit's config, bound once. Null when TubeKit's config cannot be had</summary>
        static ConfigEntry<string> Entry(SkinnedItem si)
        {
            if (entries.TryGetValue(si.ContentId, out var have)) return have;
            var cfg = SkinPage.Config();
            if (cfg == null) return null;
            ConfigEntry<string> e;
            try
            {
                e = cfg.Bind(Section, si.ContentId, "",
                    "The skin of " + si.Name + ": " + Default + " for the game's own look, or a skin as <mod GUID>/<skin ID>. Empty is the first skin.");
            }
            catch (Exception x)
            {
                KitLog.WarningOnce("tk-skin-entry:" + si.ContentId, $"TubeKit cannot keep the skin choice of {si.Name} ({x.Message}). It uses the first skin.");
                return null;
            }
            entries[si.ContentId] = e;
            var key = si.ContentId;
            e.SettingChanged += (s, a) => Host.Post(() => Safe.Run(null, "changing a skin", () => Changed(key)));
            return e;
        }

        static void Changed(string contentId)
        {
            foreach (var si in ByDef.Values)
                if (si.ContentId == contentId) SkinApply.Rechoose(si);
        }

        /// <summary>the skin the item draws with by its stored choice: null for Default, else the stored skin or the first usable one</summary>
        internal static SkinEntry Choose(SkinnedItem si)
        {
            string v = si.Choice?.Value ?? "";
            if (v == Default) return null;
            foreach (var s in si.Skins) if (s.Key == v && s.UsableOn(si.Def)) return s;
            foreach (var s in si.Skins) if (s.UsableOn(si.Def)) return s;
            return null;
        }

        /// <summary>the value a choice of the page stores: Default, or the skin's key</summary>
        internal static void Store(SkinnedItem si, SkinEntry s)
        {
            string v = s == null ? Default : s.Key;
            if (si.Choice != null)
            {
                // saved by BepInEx; its SettingChanged applies it again at the next frame, which changes nothing more
                if (si.Choice.Value != v) si.Choice.Value = v;
                SkinApply.Rechoose(si);
                return;
            }
            si.Chosen = s;
            SkinApply.ApplyAll(si);
        }

        /// <summary>tests: the item that has skins, by its ID or content ID, or null</summary>
        internal static SkinnedItem Item(string id)
        {
            foreach (var si in ByDef.Values) if (si.Id == id || si.ContentId == id) return si;
            return null;
        }
    }
}
