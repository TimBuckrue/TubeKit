// The template kinds' item definitions: for each package item of kind
// round, magazine, firearm_from_template, or gloves, the mod's own ItemDef, made fresh with the template's properties copied one
// by one and changed from the data, every reference it holds checked, and all of them registered together with one
// rebuild of the game's item database. Again at each content initialization.
//
// Batching: when TubeKit's VendO module is up, its listing pass (VendoBackend.ApplyAll) calls Put before its own items
// and rebuilds ItemDb once for both. Without it, this module's own content-ready handler does the same alone.
//
// Game side (v200596): ItemDef (_prefab, _massGrams, _bounds, _icon, _viewAxis, _spawnUpAxis, AddProperty(Type),
// GetAllProperties), ItemSpawnerDef (_itemName, _itemType, _folders, _spriteRef, _relatedItems, _isHidden,
// _description), ItemLootDef._incidence, ItemStorableDef.allowSpawnLock, ItemFirearmDef._inaccuracyMOA,
// ItemRoundContainerDef (_containerType, _capacity), ItemClassificationDef, ItemWorkOrderMetadataDef, ItemDb
// (GetAllItems), SmartAmmoSpawner (static rounds, roundLookup), RoundModelCache (static Cache).
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.Ballistics.Content;
using Footlong.Content;
using UnityEngine;

namespace TubeKit.Backend
{
    /// <summary>one package item of a template kind, and what TubeKit made for it</summary>
    internal sealed class TemplateItem
    {
        internal TubeMod Mod;
        internal PackageItem Pi;
        internal PkgItem Data;
        internal ItemKind Kind;
        internal string Asked;            // the template as the package names it
        internal ItemDef TemplateDef;
        internal ItemDef Def;
        internal ProjectileDefinition Projectile;
        internal string ProjectileId;
        /// <summary>null while the item can be made, else the one-sentence reason it cannot</summary>
        internal string Why;
        internal string Logged;
        internal bool InTables;
        /// <summary>the prefab check: 0 not started, 1 running, 2 passed, 3 failed (Why says why)</summary>
        internal int Probe;
        // rounds
        // and gloves: the prefab of the session (a round's prefab, a glove's worn prefab) and its content entry
        internal GameObject SessionPrefab;
        internal object PrefabHandle;     // ObjectHandle<GameObject> of the template's prefab it copies, kept for the session
        internal string Guid;
        internal object LoadData;
        internal bool Skinned;
        internal string SkinWhy;
        // what it takes, as content IDs: a round's caliber, a magazine's calibers and fit, a gun's calibers and fits
        internal string CaliberId;
        internal string[] Calibers;
        internal string[] Fits;
        internal bool OwnCalibers, OwnFits;   // the lists differ from the template's: the copy's own lists are set
        internal bool DefaultsSet;

        internal string Name => Data?.Name ?? Pi?.Id ?? "an item";
        internal string ContentId => Pi.ContentId;
        internal string What => $"{Pi.Id} ({Kind switch { ItemKind.Round => "round", ItemKind.Magazine => "magazine", ItemKind.Gloves => "gloves", ItemKind.Melee => "melee weapon", ItemKind.MuzzleDevice => "muzzle device", _ => "gun" }} on {Asked})";
        internal bool Usable => Why == null && Def != null && InTables;
    }

    internal static class TemplateDefs
    {
        static readonly List<TemplateItem> all = new List<TemplateItem>();
        static readonly Dictionary<ItemDef, TemplateItem> byDef = new Dictionary<ItemDef, TemplateItem>();
        static readonly object gate = new object();
        static bool posted, hooked;
        internal static int Puts, Rebuilds;

        internal const string NotSupported = "This is not supported by this TubeKit version.";

        // ------------------------------------------------------------------------------------------------ lookups
        internal static TemplateItem Of(PackageItem pi)
        {
            if (pi == null) return null;
            lock (gate) foreach (var t in all) if (t.Pi == pi) return t;
            return null;
        }

        internal static TemplateItem Of(ItemDef def)
        {
            if (def == null) return null;
            lock (gate) return byDef.TryGetValue(def, out var t) ? t : null;
        }

        internal static TemplateItem[] All()
        {
            lock (gate) return all.ToArray();
        }

        /// <summary>a magazine, gun, or glove the game asks to spawn by its definition: TubeKit makes the copy</summary>
        internal static TemplateItem SpawnedByCopy(ItemDef def)
        {
            var t = Of(def);
            return t != null && t.Kind != ItemKind.Round ? t : null;
        }

        internal static bool IsRound(ItemDef def) => Of(def)?.Kind == ItemKind.Round;

        internal static Feature FeatureOf(ItemKind kind) =>
            kind == ItemKind.Round ? ItemFeatures.Rounds : kind == ItemKind.Magazine ? ItemFeatures.Magazines
            : kind == ItemKind.Gloves ? ItemFeatures.Gloves : kind == ItemKind.Melee ? ItemFeatures.Melee : kind == ItemKind.MuzzleDevice ? ItemFeatures.MuzzleDevices : ItemFeatures.Firearms;

        /// <summary>null when the item can be built now, else why not</summary>
        internal static string Problem(TemplateItem t)
        {
            if (t == null) return "it is not an item of a template kind";
            if (!TubeFeatures.Items.IsAvailable) return ItemsModule.Reason();
            var f = FeatureOf(t.Kind);
            if (!f.IsAvailable) return f.Name + " is " + f.State.ToString().ToLowerInvariant() + (string.IsNullOrEmpty(f.Reason) ? "" : ": " + f.Reason);
            if (t.Mod.Status.State == FeatureState.Off) return t.Mod.Name + " is off";
            if (t.Why != null) return t.Why;
            if (!Lifecycle.ContentUp) return "the game's content system is not up yet";
            if (t.Def == null || !t.InTables) return "its definition is not registered yet";
            if (t.Kind == ItemKind.Gloves && !t.Skinned) return "its skin is not made yet" + (t.SkinWhy != null ? " (" + t.SkinWhy + ")" : "");
            return null;
        }

        // ------------------------------------------------------------------------------------------------ adding
        /// <summary>from Packages.Load: a template item, made and registered at the next listing pass</summary>
        internal static TemplateItem Add(TubeMod mod, PackageItem pi)
        {
            var d = pi.Data;
            var t = new TemplateItem
            {
                Mod = mod, Pi = pi, Data = d, Kind = pi.Kind,
                Asked = d.Round?.Template ?? d.Magazine?.Template ?? d.Firearm?.Template ?? d.Gloves?.Template ?? d.Melee?.Template ?? d.MuzzleDevice?.Template ?? "",
            };
            lock (gate) all.Add(t);
            RequestApply();
            return t;
        }

        /// <summary>true when TubeKit's VendO pass registers the template items with its own (one rebuild for both)</summary>
        internal static bool Batched => VendoBackend.Hooked && TubeFeatures.Vendo.IsAvailable;

        /// <summary>from ItemsBoot</summary>
        internal static void Hook()
        {
            if (hooked) return;
            hooked = true;
            Lifecycle.WhenContentReady(null, "TubeKit's template items", () => { if (!Batched) ApplyOwn(); });
            Lifecycle.SceneLoaded += _ => Safe.Run(null, "drawing the mods' rounds", RoundTemplates.SkinAll);
            Lifecycle.SceneLoaded += _ => Safe.Run(null, "drawing the mods' gloves", GloveTemplates.SkinAll);
        }

        internal static void RequestApply()
        {
            if (Batched) { VendoBackend.RequestApply(); return; }
            lock (gate)
            {
                if (posted) return;
                posted = true;
            }
            Host.Post(() =>
            {
                lock (gate) posted = false;
                ApplyOwn();
            });
        }

        /// <summary>the module's own pass, when the VendO does not batch: register, then rebuild once when needed</summary>
        static void ApplyOwn()
        {
            if (!Lifecycle.ContentUp || !TubeFeatures.Items.IsAvailable) return;
            try
            {
                bool changed = Put();
                if (changed || OutOfDate())
                {
                    ContentTables.RegenerateItemDb();
                    AfterRebuild();
                    KitLog.Detail($"items: the item database was rebuilt for template items (content init #{Lifecycle.ContentInits})");
                }
            }
            catch (Exception e)
            {
                KitLog.Error("TubeKit's template items could not be registered: " + e.GetType().Name + ": " + e.Message);
                KitLog.Debug(e.ToString());
            }
        }

        // ------------------------------------------------------------------------------------------------ the pass
        /// <summary>
        /// every template item's definition made (once) and put in the content tables, projectiles and prefab entries
        /// first. True when the tables changed. Main thread, inside a content-ready pass. Never throws for one item
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool Put()
        {
            if (!TubeFeatures.Items.IsAvailable || !Lifecycle.ContentUp) return false;
            Puts++;
            bool changed = false;
            var byExt = ContentTables.ByExtRef;
            var items = All();
            var ours = new HashSet<string>(StringComparer.Ordinal);
            // 0. calibers and fits of the packages' own, before the items that name them
            if (TemplateOwn.Put(byExt, ours)) changed = true;
            // 1. made once: definition, projectile, round prefab
            foreach (var t in items)
            {
                if (t.Def != null || t.Why != null) continue;
                if (t.Mod.Status.State == FeatureState.Off) continue;
                var f = FeatureOf(t.Kind);
                if (!f.IsAvailable) { Fail(t, f.Name + " is unavailable: " + VendoBackend.Plain(f.Reason)); continue; }
                try { Make(t); }
                catch (TemplateException e) { Fail(t, e.Message); }
                catch (Exception e)
                {
                    Fail(t, "making its definition failed (" + e.GetType().Name + ": " + e.Message + ")");
                    t.Mod.Log.Debug(e.ToString());
                }
            }
            // 1b. the default rounds of magazines and guns that take a caliber of the package's own
            foreach (var t in items)
                if (t.Def != null && t.Why == null && !t.DefaultsSet && t.Kind != ItemKind.Round) SetDefaults(t, items);
            // 2. projectiles and prefab entries, before the definitions that name them
            foreach (var t in items)
            {
                if (t.Def == null || t.Why != null || t.Mod.Status.State == FeatureState.Off) continue;
                ours.Add(t.ContentId);
                if (t.Projectile != null)
                {
                    if (!byExt.TryGetValue(t.ProjectileId, out var have) || have != t.Projectile) changed = true;
                    ContentTables.Add(t.Projectile, typeof(ProjectileDefinition), t.ProjectileId);
                }
                if (t.Kind == ItemKind.Round)
                {
                    RoundTemplates.PutEntry(t);
                    if (!t.Skinned) RoundTemplates.Skin(t);
                }
                else if (t.Kind == ItemKind.Gloves)
                {
                    RoundTemplates.PutEntry(t);
                    if (!t.Skinned) GloveTemplates.Skin(t, 0);
                }
            }
            // 3. each definition, when every reference it holds resolves
            foreach (var t in items)
            {
                if (t.Def == null) continue;
                bool want = t.Why == null && t.Mod.Status.State != FeatureState.Off;
                string bad = want ? Unresolved(t.Def, t.TemplateDef, byExt, ours) : null;
                if (bad != null) { Fail(t, bad); want = false; }
                if (!want)
                {
                    if (t.InTables) { TakeOut(t); changed = true; }
                    continue;
                }
                // a content ID the game or another mod already has is never overwritten
                if (byExt.TryGetValue(t.ContentId, out var holder) && holder != null && holder != t.Def)
                {
                    var owner = Of(holder as ItemDef);
                    Fail(t, $"its content ID {t.ContentId} is taken by {(owner != null ? owner.Mod.Name : VendoBackend.ByDef.TryGetValue(holder as ItemDef ?? t.Def, out var vs) ? vs.Mod.Name : "the game")}. Give the item another contentId");
                    if (t.InTables) { t.InTables = false; changed = true; }
                    continue;
                }
                bool was = t.InTables && byExt.TryGetValue(t.ContentId, out var cur) && cur == t.Def;
                ContentTables.Add(t.Def, typeof(ItemDef), t.ContentId);
                t.InTables = true;
                if (!was) changed = true;
                if (t.Kind != ItemKind.Round && t.Probe == 0) StartProbe(t);
            }
            return changed;
        }

        /// <summary>
        /// The game's round a magazine or gun of these calibers starts with when its package has no round of its own:
        /// the default round most of the game's magazines of the first caliber have, else the game's first round of it
        /// by ID, then the same for the next caliber. Null when the game has no round of any of them.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string GameRoundFor(string[] calibers)
        {
            if (calibers == null || calibers.Length == 0) return null;
            if (!ContentTables.ByType.TryGetValue(typeof(ItemDef), out var all) || all == null) return null;
            var counts = new Dictionary<string, Dictionary<string, int>>(StringComparer.Ordinal);   // caliber -> default round -> magazines
            var firsts = new Dictionary<string, string>(StringComparer.Ordinal);                    // caliber -> first round by ID
            string CaliberOf(ItemDef round)
            {
                if (round == null || !round.TryGetProperty<ItemRoundDef>(out var rd) || rd == null) return null;
                return TemplateFields.RefIdOf(TemplateFields.Get(rd, "_parentType"));
            }
            foreach (var a in all)
            {
                if (!(a is ItemDef item)) continue;
                try
                {
                    string id = item.RefId.RefId;
                    if (string.IsNullOrEmpty(id)) continue;
                    string own = CaliberOf(item);
                    if (own != null && Array.IndexOf(calibers, own) >= 0
                        && (!firsts.TryGetValue(own, out var f) || string.CompareOrdinal(id, f) < 0)) firsts[own] = id;
                    if (!item.TryGetProperty<ItemRoundContainerDef>(out var cd) || cd == null) continue;
                    string def = TemplateFields.RefIdOf(TemplateFields.Get(cd, "_defaultRound"));
                    if (string.IsNullOrEmpty(def)) continue;
                    string cal = CaliberOf(SceneAssets.Lookup<ItemDef>(def));
                    if (cal == null || Array.IndexOf(calibers, cal) < 0) continue;
                    if (!counts.TryGetValue(cal, out var by)) counts[cal] = by = new Dictionary<string, int>(StringComparer.Ordinal);
                    by[def] = by.TryGetValue(def, out int n) ? n + 1 : 1;
                }
                catch (Exception) { }
            }
            foreach (var cal in calibers)
            {
                if (counts.TryGetValue(cal, out var by))
                {
                    string best = null; int most = 0;
                    foreach (var kv in by)
                        if (kv.Value > most || (kv.Value == most && string.CompareOrdinal(kv.Key, best) < 0)) { best = kv.Key; most = kv.Value; }
                    if (best != null) return best;
                }
                if (firsts.TryGetValue(cal, out var first)) return first;
            }
            return null;
        }

        /// <summary>
        /// a magazine's or gun's default round when its calibers are not the template's: the template's default when its
        /// caliber is still taken, else the first round of the package of a caliber it takes, else the game's round of
        /// a caliber it takes (GameRoundFor), else none
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void SetDefaults(TemplateItem t, TemplateItem[] items)
        {
            t.DefaultsSet = true;
            if (!t.OwnCalibers || t.Calibers == null) return;
            string gameRound = null;        // looked up once: "" when the game has none
            string Pick(string current)
            {
                if (!string.IsNullOrEmpty(current))
                {
                    var cur = SceneAssets.Lookup<ItemDef>(current);
                    if (cur != null && cur.TryGetProperty<ItemRoundDef>(out var crd) && Array.IndexOf(t.Calibers, TemplateFields.RefIdOf(TemplateFields.Get(crd, "_parentType"))) >= 0)
                        return current;
                }
                foreach (var r in items)
                    if (r.Kind == ItemKind.Round && r.Pi.Package == t.Pi.Package && r.Def != null && r.Why == null && Array.IndexOf(t.Calibers, r.CaliberId) >= 0)
                        return r.ContentId;
                return gameRound ?? (gameRound = GameRoundFor(t.Calibers) ?? "");
            }
            if (t.Kind == ItemKind.Magazine)
            {
                var cd = t.Def.GetProperty<ItemRoundContainerDef>();
                string pick = Pick(TemplateFields.RefIdOf(TemplateFields.Get(cd, "_defaultRound")));
                ContentTables.SetField(cd, "_defaultRound", !string.IsNullOrEmpty(pick) ? ExternalReference<ItemDef>.Create(pick) : default(ExternalReference<ItemDef>));
            }
            else
            {
                var fd = t.Def.GetProperty<ItemFirearmDef>();
                var have = TemplateOwn.Ids((ExternalReference<ItemDef>[])TemplateFields.Get(fd, "_defaultRounds"));
                var list = new List<string>();
                foreach (var h in have) { var p = Pick(h); if (!string.IsNullOrEmpty(p) && !list.Contains(p)) list.Add(p); }
                if (list.Count == 0) { var p = Pick(null); if (!string.IsNullOrEmpty(p)) list.Add(p); }
                ContentTables.SetField(fd, "_defaultRounds", TemplateOwn.Refs<ItemDef>(list.ToArray()));
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void TakeOut(TemplateItem t)
        {
            ContentTables.Remove(t.Def, typeof(ItemDef), t.ContentId);
            if (t.Projectile != null) ContentTables.Remove(t.Projectile, typeof(ProjectileDefinition), t.ProjectileId);
            t.InTables = false;
        }

        /// <summary>true when a registered definition is not in the item database (a rebuild is due)</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool OutOfDate()
        {
            var items = All();
            if (items.Length == 0) return false;
            var db = ItemDb.GetAllItems();
            foreach (var t in items)
                if (t.Def != null && t.InTables != db.Contains(t.Def)) return true;
            return false;
        }

        /// <summary>after every rebuild: the caches the research names (ROUNDS.md 9.6, 3.4)</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void AfterRebuild()
        {
            Rebuilds++;
            if (All().Length == 0) return;
            try
            {
                TemplateFields.Field(typeof(SmartAmmoSpawner), "rounds")?.SetValue(null, null);
                (TemplateFields.Field(typeof(SmartAmmoSpawner), "roundLookup")?.GetValue(null) as IDictionary)?.Clear();
            }
            catch (Exception e) { KitLog.Debug("clearing the ammo dispensers' lists: " + e.Message); }
            foreach (var t in All())
                if (t.Kind == ItemKind.Round && t.Def != null) RoundTemplates.ForgetCached(t);
        }

        // ------------------------------------------------------------------------------------------------ making
        internal sealed class TemplateException : Exception
        {
            internal TemplateException(string message) : base(message) { }
        }

        internal static void Fail(TemplateItem t, string why)
        {
            why = VendoBackend.Plain(why);
            t.Why = why;
            if (t.Logged == why) return;
            t.Logged = why;
            t.Mod.Log.Warning($"{t.What} is unavailable: {why}.");
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Make(TemplateItem t)
        {
            var d = t.Data;
            if (string.IsNullOrEmpty(t.Asked)) throw new TemplateException("it names no template");
            var tpl = VendoBackend.FindGameItem(t.Asked);
            string no = NotATemplate(tpl, t.Kind, t.Asked);
            if (no != null) throw new TemplateException(no);
            t.TemplateDef = tpl;
            var def = MakeDef(t, tpl);
            switch (t.Kind)
            {
                case ItemKind.Round: RoundTemplates.Define(t, def); break;
                case ItemKind.Magazine: MagazineTemplates.Define(t, def); break;
                case ItemKind.Gloves: GloveTemplates.Define(t, def); break;
                case ItemKind.Melee:
                case ItemKind.MuzzleDevice: break;
                default: FirearmTemplates.Define(t, def); break;
            }
            t.Def = def;
            lock (gate) byDef[def] = t;
        }

        /// <summary>
        /// null when the game item (FindGameItem's answer, or null) can be a template of the kind, else why not. Make and
        /// the template sheets use it
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string NotATemplate(ItemDef tpl, ItemKind kind, string asked)
        {
            if (tpl == null) return "the game has no item " + asked + ". Name a game item's ID as the template";
            if (Of(tpl) != null || VendoBackend.ByDef.ContainsKey(tpl)) return asked + " is a mod's item, and a template must be one of the game's";
            switch (kind)
            {
                case ItemKind.Round:
                    if (!tpl.TryGetProperty<ItemRoundDef>(out var rd) || rd == null) return asked + " is not a round";
                    return null;
                case ItemKind.Magazine:
                    if (!tpl.TryGetProperty<ItemRoundContainerDef>(out var cd) || cd == null) return asked + " is not a magazine";
                    var ct = TemplateFields.Get(cd, "_containerType");
                    if (ct == null || ct.ToString() != "Magazine")
                        return asked + " is a " + ct + ", not a magazine. Choose a box magazine as the template";
                    return null;
                case ItemKind.Gloves:
                    return GloveTemplates.NotAGlove(tpl, asked);
                case ItemKind.Melee:
                    return MeleeTemplates.NotMelee(tpl, asked);
                case ItemKind.MuzzleDevice:
                    return MuzzleDeviceTemplates.NotADevice(tpl, asked);
                default:
                    if (!tpl.TryGetProperty<ItemFirearmDef>(out var fd) || fd == null) return asked + " is not a gun";
                    return null;
            }
        }

        /// <summary>
        /// the mod's ItemDef: made fresh (never by instantiating the template's), the template's values and a new property
        /// of each of its property types with the template's values, then the common changes of every template kind
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static ItemDef MakeDef(TemplateItem t, ItemDef tpl)
        {
            var d = t.Data;
            var def = ScriptableObject.CreateInstance<ItemDef>();
            def.name = "TubeKit item " + VendoMath.Tail(t.ContentId);
            def.hideFlags = HideFlags.DontUnloadUnusedAsset;
            def.RefId = ExternalReference.Create(t.ContentId);
            foreach (var f in new[] { "_prefab", "_massGrams", "_bounds", "_viewAxis", "_spawnUpAxis" })
                TemplateFields.Set(def, f, TemplateFields.Get(tpl, f));
            ContentTables.SetField(def, "_icon", ContentTables.EmptyReference<InternalReference<Texture2D>>());
            bool keepTags = d.Firearm != null && d.Firearm.KeepTags;
            foreach (var p in tpl.GetAllProperties())
            {
                if (p == null) continue;
                if (!keepTags && t.Kind == ItemKind.FirearmFromTemplate && (p is ItemClassificationDef || p is ItemWorkOrderMetadataDef)) continue;
                var np = def.AddProperty(p.GetType());
                np.hideFlags = HideFlags.DontUnloadUnusedAsset;
                TemplateFields.CopySerialized(p, np, typeof(ItemDefProperty));
            }
            // the VendO entry: hidden until the VendO module lists it
            if (!def.TryGetProperty<ItemSpawnerDef>(out var sp) || sp == null)
            {
                sp = def.AddProperty<ItemSpawnerDef>();
                sp.hideFlags = HideFlags.DontUnloadUnusedAsset;
            }
            ContentTables.SetField(sp, "_itemName", d.Vendo?.Name ?? d.Name ?? t.Pi.Id);
            // a glove, a melee weapon, and a muzzle device keep their template's type
            if (t.Kind != ItemKind.Gloves && t.Kind != ItemKind.Melee && t.Kind != ItemKind.MuzzleDevice)
                ContentTables.SetField(sp, "_itemType", t.Kind == ItemKind.Round ? ItemSpawnerDef.ItemType.Round
                                                        : t.Kind == ItemKind.Magazine ? ItemSpawnerDef.ItemType.RoundContainer : ItemSpawnerDef.ItemType.Firearm);
            ContentTables.SetField(sp, "_description", d.Vendo?.Description ?? "");
            ContentTables.SetField(sp, "_spriteRef", ContentTables.EmptyReference<InternalReference<Sprite>>());
            ContentTables.SetField(sp, "_folders", new ExternalReference<ItemSpawnerFolder>[0]);
            ContentTables.SetField(sp, "_relatedItems", new ExternalReference<ItemDef>[0]);
            ContentTables.SetField(sp, "_isHidden", true);
            // loot: out unless the package asks (an incidence of 0 is never picked while a game item can be)
            bool inLoot = d.Round?.InLoot ?? d.Magazine?.InLoot ?? false;
            if (!inLoot)
            {
                if (!def.TryGetProperty<ItemLootDef>(out var loot) || loot == null)
                {
                    loot = def.AddProperty<ItemLootDef>();
                    loot.hideFlags = HideFlags.DontUnloadUnusedAsset;
                }
                ContentTables.SetField(loot, "_incidence", 0f);
            }
            // storage: the game reads it without a check (MAGAZINES.md, risks). The spawn lock copies an item through a save:
            // a magazine keeps its template's spawn lock while TemplateGuards' PocketCopies makes that copy name it, a gun
            // and a glove never have one (their copies are not proven)
            if (!def.TryGetProperty<ItemStorableDef>(out var store) || store == null)
            {
                store = def.AddProperty<ItemStorableDef>();
                store.hideFlags = HideFlags.DontUnloadUnusedAsset;
            }
            if (!KeepsSpawnLock(t.Kind)) ContentTables.SetField(store, "allowSpawnLock", false);
            if (d.HasMass) ContentTables.SetField(def, "_massGrams", d.Mass * 1000f);
            return def;
        }

        /// <summary>true when a template item of the kind keeps its template's spawn lock: a round always, a magazine while the
        /// spawn lock's copy names it (TemplateGuards.PocketCopies)</summary>
        internal static bool KeepsSpawnLock(ItemKind kind) =>
            kind == ItemKind.Round || kind == ItemKind.Magazine && TemplateGuards.PocketCopies.IsAvailable;

        /// <summary>null when every content ID the definition's properties hold resolves, else the first that does not</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static string Unresolved(ItemDef def, ItemDef tpl, Dictionary<string, ReferencableAsset> byExt, HashSet<string> ours)
        {
            // an ID the game's own template holds too is the game's data, which the game registers as it is
            var inherited = new HashSet<string>(StringComparer.Ordinal);
            foreach (var p in tpl.GetAllProperties())
                if (p != null) foreach (var kv in TemplateFields.RefIds(p, typeof(ItemDefProperty))) inherited.Add(kv.Value);
            foreach (var p in def.GetAllProperties())
            {
                if (p == null) continue;
                foreach (var kv in TemplateFields.RefIds(p, typeof(ItemDefProperty)))
                    if (!byExt.ContainsKey(kv.Value) && !ours.Contains(kv.Value) && !inherited.Contains(kv.Value))
                        return $"its {p.GetType().Name}.{kv.Key} names {kv.Value}, which is not in the game's content. Choose another template or update the mod";
            }
            return null;
        }

        // ------------------------------------------------------------------------------------------------ the prefab check
        /// <summary>
        /// loads a magazine's or gun's template prefab once, after registration, and checks it the way the copy will:
        /// the item is unavailable with the reason before anyone spawns it
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void StartProbe(TemplateItem t)
        {
            t.Probe = 1;
            Host.Run(Safe.Wrap(t.Mod.Log, "checking the template of " + t.Pi.Id, ProbeRoutine(t), e => { t.Probe = 3; Fail(t, "its template could not be checked (" + e.Message + ")"); }));
        }

        static IEnumerator ProbeRoutine(TemplateItem t)
        {
            object req = null;
            if (!Safe.Run(t.Mod.Log, "loading the template of " + t.Pi.Id, () => req = TemplateCopy.LoadAsync(t.TemplateDef)) || req == null)
            {
                t.Probe = 3;
                Fail(t, "the template's prefab could not be loaded");
                VendoBackend.RequestApply();
                yield break;
            }
            float t0 = Time.realtimeSinceStartup;
            while (!TemplateCopy.Completed(req) && Time.realtimeSinceStartup - t0 < 60f) yield return null;
            var handle = TemplateCopy.HandleOf(req);
            string why = handle == null ? "the template's prefab did not load in time" : TemplateCopy.CheckPrefab(t, handle);
            TemplateCopy.Release(handle);
            if (why == null) { t.Probe = 2; yield break; }
            t.Probe = 3;
            Fail(t, why);
            VendoBackend.RequestApply();
        }

        /// <summary>a short name for logs: the package folder's name</summary>
        internal static string PackageName(TemplateItem t) => Path.GetFileName(t.Pi.Package?.Folder ?? "");
    }
}
