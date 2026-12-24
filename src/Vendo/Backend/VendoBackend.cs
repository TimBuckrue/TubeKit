// The Vendo module's listing: every mod's items, folders, and renamed folders, applied to the game's content tables at
// every content initialization (Lifecycle.WhenContentReady), and again when a mod adds something, calls Refresh, or is
// turned off.
//
// Game side (v200596), from the original mod's VendoFlinger.MakeDef, MakeFolder, and VendoLights.RenameFolder:
//   ItemDef            ScriptableObject, RefId, private _prefab, _icon (InternalReference, empty = none), _massGrams,
//                      internal _bounds, AddProperty<T>, TryGetProperty<T>
//   ItemSpawnerDef     private _itemName, _itemType (flags enum ItemType), _folders (ExternalReference<ItemSpawnerFolder>[]),
//                      _spriteRef (InternalReference<Sprite>), _relatedItems (ExternalReference<ItemDef>[]), _isHidden,
//                      _description
//   ItemSpawnerFolder  internal _parent, _name, _localizedName (a term: empty means the VendO shows _name)
//   ItemDb             GetAllItems, GetItemSpawnerFolderChildFolders, private RegenerateDb (ContentTables)
// The VendO's folder provider (ItemSpawnerFolderProvider) builds its tree from ItemDb when the VendO's app opens.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.Content;
using UnityEngine;

namespace TubeKit.Backend
{
    internal static class VendoBackend
    {
        const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;

        // ------------------------------------------------------------------------------------------------ state
        internal sealed class ItemState
        {
            internal TubeMod Mod;
            internal VendoItem Item;
            internal ItemDef Def;
            internal ItemSpawnerDef Spawner;
            internal bool InTables;
            internal string Shown = "";        // where it was last logged as listed
            internal string Logged = "";       // the last problem logged
            internal bool IconLoaded;
            internal string[] FolderIds = new string[0];
        }

        internal sealed class FolderState
        {
            internal TubeMod Mod;
            internal VendoFolder Folder;      // null for a folder made for a path
            internal string ContentId;
            internal string Name;
            internal ItemSpawnerFolder Asset;
            internal string ParentId;
            internal bool InTables;
            internal string Logged = "";
            internal bool Wanted;             // this pass
        }

        internal sealed class Rename
        {
            internal Rename(TubeMod mod, VendoFolderRef target, string name, Func<bool> whileTrue, string key)
            {
                Mod = mod;
                Target = target;
                Name = name ?? "";
                WhileTrue = whileTrue;
                Key = key;
                Status = new Feature("Vendo folder name " + Name, FeatureState.Waiting, "the game's content system is not up yet");
            }

            internal readonly TubeMod Mod;
            internal readonly VendoFolderRef Target;
            internal readonly string Name;
            internal readonly Func<bool> WhileTrue;
            internal readonly string Key;
            internal readonly Feature Status;
            internal ItemSpawnerFolder Folder;    // the folder renamed, while it is
            internal string OldName;
            internal object OldTerm;
        }

        static readonly Dictionary<VendoItem, ItemState> items = new Dictionary<VendoItem, ItemState>();
        static readonly Dictionary<VendoFolder, FolderState> folders = new Dictionary<VendoFolder, FolderState>();
        static readonly Dictionary<string, FolderState> pathFolders = new Dictionary<string, FolderState>();   // by content ID
        internal static readonly Dictionary<ItemDef, ItemState> ByDef = new Dictionary<ItemDef, ItemState>();
        internal static readonly Dictionary<ItemSpawnerDef, ItemState> BySpawner = new Dictionary<ItemSpawnerDef, ItemState>();
        static readonly object gate = new object();
        static bool applyPosted, hooked;
        internal static int Applies, Rebuilds;

        /// <summary>the listing pass runs (VendoBoot hooked it): the template items register in it</summary>
        internal static bool Hooked => hooked;

        /// <summary>null while the module works, else why not (for every item's status)</summary>
        internal static string ModuleProblem()
        {
            var f = TubeFeatures.Vendo;
            if (TubeFeatures.Content.State == FeatureState.Unavailable) return "TubeKit cannot reach the game's content system: " + TubeFeatures.Content.Reason;
            if (f.State == FeatureState.Available || f.State == FeatureState.Waiting || !hooked && f.State == FeatureState.NotImplemented) return null;
            return "TubeKit's VendO module is unavailable: " + f.Reason;
        }

        internal static ItemState StateOf(VendoItem item)
        {
            lock (gate) return item != null && items.TryGetValue(item, out var s) ? s : null;
        }

        /// <summary>every mod item's state, listed or not (VendoIcons draws the pictures ahead of time from it)</summary>
        internal static ItemState[] AllStates()
        {
            lock (gate) return new List<ItemState>(items.Values).ToArray();
        }

        // ------------------------------------------------------------------------------------------------ entry points
        /// <summary>from VendoBoot: applies every registration now when the content system is up, and after every init</summary>
        internal static void Hook()
        {
            hooked = true;
            Lifecycle.WhenContentReady(null, "TubeKit's VendO listing", Apply);
            Lifecycle.SceneLoaded += _ => Prune();
        }

        internal static void Added(VendoItem item)
        {
            lock (gate)
                if (!items.ContainsKey(item)) items[item] = new ItemState { Mod = item.Owner.Mod, Item = item };
            RequestApply();
        }

        internal static void Added(TubeMod mod, VendoFolder folder)
        {
            lock (gate)
                if (!folders.ContainsKey(folder))
                    folders[folder] = new FolderState { Mod = mod, Folder = folder, ContentId = folder.ContentId, Name = folder.Definition.Name };
            RequestApply();
        }

        /// <summary>applies at the next frame (once, however many calls come in this frame)</summary>
        internal static void RequestApply()
        {
            lock (gate)
            {
                if (applyPosted) return;
                applyPosted = true;
            }
            Host.Post(() =>
            {
                lock (gate) applyPosted = false;
                Apply();
            });
        }

        internal static void Refresh()
        {
            if (Host.IsMainThread) Apply();
            else RequestApply();
        }

        // ------------------------------------------------------------------------------------------------ the listing
        /// <summary>every mod's folders, items, and renames, as they should be now. Main thread. Never throws</summary>
        internal static void Apply()
        {
            if (!Host.IsMainThread) { RequestApply(); return; }
            try
            {
                string problem = ModuleProblem();
                bool up = Lifecycle.ContentUp && TubeFeatures.Vendo.IsAvailable;
                if (problem != null || !up)
                {
                    SetAllWaitingOrUnavailable(problem);
                    return;
                }
                Applies++;
                ApplyAll();
            }
            catch (Exception e)
            {
                KitLog.Error("TubeKit's VendO listing failed: " + e.GetType().Name + ": " + e.Message);
                KitLog.Debug(e.ToString());
            }
        }

        static void SetAllWaitingOrUnavailable(string problem)
        {
            ItemState[] its;
            FolderState[] fs;
            lock (gate) { its = new List<ItemState>(items.Values).ToArray(); fs = new List<FolderState>(folders.Values).ToArray(); }
            foreach (var s in its)
            {
                if (problem != null) Report(s, ListingState.Unavailable, problem, null);
                else s.Item.Status.Set(FeatureState.Waiting, "the game's content system is not up yet");
            }
            foreach (var f in fs)
                if (f.Folder != null)
                {
                    if (problem != null) f.Folder.Status.SetUnavailable(problem);
                    else f.Folder.Status.Set(FeatureState.Waiting, "the game's content system is not up yet");
                }
            foreach (var mod in TubeMod.All)
                foreach (var r in mod.Vendo.Renames)
                {
                    if (problem != null) r.Status.SetUnavailable(problem);
                    else r.Status.Set(FeatureState.Waiting, "the game's content system is not up yet");
                }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void ApplyAll()
        {
            bool rebuild = false;
            var byExt = ContentTables.ByExtRef;

            // 0. the template items' definitions, which the VendO items of those kinds list (one rebuild for both)
            if (Safe.Run<bool>(null, "registering the template items", TemplateDefs.Put, false)) rebuild = true;

            // path folders are wanted only while an item or folder uses them (marked while resolving below)
            List<FolderState> paths;
            lock (gate) paths = new List<FolderState>(pathFolders.Values);
            foreach (var p in paths) p.Wanted = false;

            // 1. folders the mods added, parents first (a mod folder may sit in another mod folder)
            List<FolderState> fs;
            lock (gate) fs = new List<FolderState>(folders.Values);
            foreach (var f in fs) f.Wanted = false;
            var pending = new List<FolderState>(fs);
            for (int pass = 0; pass < 8 && pending.Count > 0; pass++)
            {
                var next = new List<FolderState>();
                foreach (var f in pending)
                {
                    var r = ApplyFolder(f, byExt, pass == 7);
                    if (r == null) next.Add(f);
                    else if (r.Value) rebuild = true;
                }
                if (next.Count == pending.Count) { foreach (var f in next) ApplyFolder(f, byExt, true); break; }
                pending = next;
            }
            foreach (var f in fs)
                if (!f.Wanted && f.InTables) { RemoveFolder(f); rebuild = true; }

            // 2. items
            List<ItemState> its;
            lock (gate) its = new List<ItemState>(items.Values);
            foreach (var s in its)
                if (ApplyItem(s, byExt)) rebuild = true;
            lock (gate) paths = new List<FolderState>(pathFolders.Values);
            foreach (var p in paths)
                if (!p.Wanted && p.InTables) { RemoveFolder(p); rebuild = true; }

            // 4. ItemDb: rebuilt once, for every mod together, when it does not match the tables
            if (!rebuild) rebuild = ItemDbOutOfDate(its, fs, paths) || Safe.Run<bool>(null, "checking the template items", TemplateDefs.OutOfDate, false);
            if (rebuild)
            {
                ContentTables.RegenerateItemDb();
                Safe.Run(null, "clearing the caches of the template items", TemplateDefs.AfterRebuild);
                Rebuilds++;
                KitLog.Detail($"the VendO's item list was rebuilt for mod items (content init #{Lifecycle.ContentInits})");
            }

            // 5. renamed folders, after the folders are known
            foreach (var mod in TubeMod.All)
                foreach (var r in mod.Vendo.Renames) ApplyRename(r);

            // 6. log what changed
            foreach (var s in its)
                if (s.InTables) LogListed(s);

            // 7. the Facility levels the Hub parts name, against the game's
            Safe.Run(null, "checking the Facility levels of the mods' chips", HubBackend.CheckLevels);
        }

        // ------------------------------------------------------------------------------------------------ folders
        /// <summary>true when the tables changed, false when not, null when its parent is not known yet (another pass)</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool? ApplyFolder(FolderState f, Dictionary<string, ReferencableAsset> byExt, bool last)
        {
            var d = f.Folder.Definition;
            string problem = ModuleProblem();
            string off = f.Mod.Status.State == FeatureState.Off ? Plain(f.Mod.Status.Reason) : null;
            string bad = VendoMath.CheckFolder(d.Id, d.Name, d.Parent != null, f.ContentId);
            string parent = null, taken = null;
            if (problem == null && off == null && bad == null)
            {
                var ids = ResolveRef(f.Mod, d.Parent, out bool waitForOwn);
                if (ids.Count == 0 && waitForOwn && !last) return null;
                parent = ids.Count > 0 ? ids[0] : null;
                if (byExt.TryGetValue(f.ContentId, out var other) && other != null && other != f.Asset) taken = Describe(other);
            }
            var state = VendoMath.Decide(problem, true, off, bad, true, taken, parent != null, d.Parent?.ToString() ?? "none", out string why);
            if (state != ListingState.Listed)
            {
                SetStatus(f.Folder.Status, state, why);
                if (f.Logged != why && state == ListingState.Unavailable) f.Mod.Log.Warning($"The VendO folder {d.Name ?? d.Id} is not listed: {why}.");
                f.Logged = why;
                return false;
            }
            f.Wanted = true;
            f.Name = d.Name;
            bool changed = Put(f, parent, byExt);
            f.Folder.Status.SetAvailable();
            f.Logged = "";
            return changed;
        }

        /// <summary>makes (once) and lists a folder asset under its parent. True when the tables changed</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool Put(FolderState f, string parentId, Dictionary<string, ReferencableAsset> byExt)
        {
            bool changed = false;
            if (f.Asset == null)
            {
                var a = ScriptableObject.CreateInstance<ItemSpawnerFolder>();
                a.name = "TubeKit folder " + VendoMath.Tail(f.ContentId);
                a.hideFlags = HideFlags.DontUnloadUnusedAsset;
                a.RefId = ExternalReference.Create(f.ContentId);
                f.Asset = a;
                changed = true;
            }
            if (f.ParentId != parentId)
            {
                ContentTables.SetField(f.Asset, "_parent", ExternalReference<ItemSpawnerFolder>.Create(parentId));
                f.ParentId = parentId;
                changed = true;
            }
            ContentTables.SetField(f.Asset, "_name", f.Name ?? "");
            if (!f.InTables || !byExt.TryGetValue(f.ContentId, out var have) || have != f.Asset) changed = true;
            ContentTables.Add(f.Asset, typeof(ItemSpawnerFolder), f.ContentId);
            f.InTables = true;
            return changed;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void RemoveFolder(FolderState f)
        {
            if (f.Asset != null) ContentTables.Remove(f.Asset, typeof(ItemSpawnerFolder), f.ContentId);
            f.InTables = false;
            if (f.Folder != null && f.Folder.Status.State == FeatureState.Available)
                f.Folder.Status.Set(FeatureState.Off, f.Mod.Status.State == FeatureState.Off ? "the mod is off: " + Plain(f.Mod.Status.Reason) : "it was taken out");
        }

        // ------------------------------------------------------------------------------------------------ resolving
        /// <summary>
        /// the content IDs of the folders a reference names, in this game build. waitForOwn: it names a mod folder that is
        /// not listed yet (a later pass may list it)
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static List<string> ResolveRef(TubeMod mod, VendoFolderRef r, out bool waitForOwn)
        {
            waitForOwn = false;
            var outp = new List<string>();
            if (r == null) return outp;
            var byExt = ContentTables.ByExtRef;
            switch (r.Kind)
            {
                case "first":
                    foreach (var c in r.Choices ?? new VendoFolderRef[0])
                    {
                        var got = ResolveRef(mod, c, out bool w);
                        waitForOwn |= w;
                        if (got.Count > 0) return got;
                    }
                    return outp;
                case "game":
                {
                    string id = VendoMath.GameFolderId(r.Id);
                    if (id != null && byExt.TryGetValue(id, out var a) && a is ItemSpawnerFolder) { outp.Add(id); return outp; }
                    // a path of shown names, such as "Props/Target" written as "Props/Target" or "Tools and Toys"
                    var nodes = AllFolders();
                    string found = VendoMath.ResolvePath(r.Id, nodes, VendoMath.RootFolder, out var missing);
                    if (missing.Count == 0 && found != VendoMath.RootFolder) outp.Add(found);
                    return outp;
                }
                case "item":
                {
                    var def = FindGameItem(r.Id);
                    if (def != null && def.TryGetProperty<ItemSpawnerDef>(out var sp) && sp != null)
                        foreach (var f in sp.Folders ?? new ItemSpawnerFolder[0])
                            if (f != null && f.RefId.RefId != null && !outp.Contains(f.RefId.RefId)) outp.Add(f.RefId.RefId);
                    return outp;
                }
                case "own":
                    foreach (var f in mod.Vendo.Folders)
                    {
                        if (f.Definition.Id != r.Id) continue;
                        if (f.Status.IsAvailable && byExt.ContainsKey(f.ContentId)) outp.Add(f.ContentId);
                        else waitForOwn = f.Status.State == FeatureState.Waiting || f.Status.State == FeatureState.Available;
                    }
                    return outp;
                case "path":
                {
                    var id = EnsurePath(mod, r.Id, byExt);
                    if (id != null) outp.Add(id);
                    return outp;
                }
            }
            return outp;
        }

        /// <summary>
        /// the folder at the end of a path of shown names, made as folders of the mod where it does not exist. The folders
        /// made are listed at once and kept while an item uses them
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static string EnsurePath(TubeMod mod, string path, Dictionary<string, ReferencableAsset> byExt)
        {
            var names = VendoMath.SplitPath(path);
            if (names.Count == 0) return null;
            var nodes = AllFolders();
            string current = VendoMath.ResolvePath(path, nodes, VendoMath.RootFolder, out var missing);
            int have = names.Count - missing.Count;
            for (int i = 0; i < missing.Count; i++)
            {
                var chain = names.GetRange(0, have + i + 1);
                string id = VendoMath.PathFolderId(mod.ContentModule, chain);
                FolderState f;
                lock (gate)
                {
                    if (!pathFolders.TryGetValue(id, out f))
                        pathFolders[id] = f = new FolderState { Mod = mod, ContentId = id, Name = missing[i] };
                }
                if (byExt.TryGetValue(id, out var other) && other != null && other != f.Asset)
                {
                    mod.Log.WarningOnce("vendo-path:" + id, $"The VendO folder path {path} cannot be made: {id} is taken by {Describe(other)}.");
                    return null;
                }
                f.Wanted = true;
                Put(f, current, byExt);
                current = id;
            }
            // folders of this path made earlier stay wanted while it is used
            lock (gate)
                foreach (var p in pathFolders.Values)
                    if (p.InTables && IsAncestorOrSelf(p.ContentId, current)) p.Wanted = true;
            return current;
        }

        static bool IsAncestorOrSelf(string id, string of)
        {
            lock (gate)
            {
                int guard = 0;
                for (var c = of; c != null && guard++ < 32;)
                {
                    if (c == id) return true;
                    c = pathFolders.TryGetValue(c, out var f) ? f.ParentId : null;
                }
            }
            return false;
        }

        /// <summary>every folder the content tables list, with its parent and shown name</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static List<FolderNode> AllFolders()
        {
            var list = new List<FolderNode>();
            if (!ContentTables.ByType.TryGetValue(typeof(ItemSpawnerFolder), out var assets)) return list;
            foreach (var a in assets)
            {
                var f = a as ItemSpawnerFolder;
                if (f == null || f.RefId.RefId == null) continue;
                string parent = null;
                try { parent = f.Parent != null ? f.Parent.RefId.RefId : null; } catch (Exception) { }
                list.Add(new FolderNode { Id = f.RefId.RefId, Parent = parent, Name = ShownName(f) });
            }
            return list;
        }

        /// <summary>what the VendO shows for a folder: its localized name when it has a term, else its plain name</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string ShownName(ItemSpawnerFolder f)
        {
            if (f == null) return null;
            try
            {
                var loc = f.LocalizedName;
                return string.IsNullOrEmpty(loc.mTerm) ? f.Name : loc.Title();
            }
            catch (Exception) { return f.Name; }
        }

        /// <summary>a game item by full content ID, by ID ("Laser_Nstar"), by asset name, or by the tail of its content ID</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static ItemDef FindGameItem(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            var byExt = ContentTables.ByExtRef;
            if (byExt.TryGetValue(VendoMath.GameItemId(id), out var a) && a is ItemDef d) return d;
            if (id.StartsWith("extref://", StringComparison.Ordinal)) return null;
            if (!ContentTables.ByType.TryGetValue(typeof(ItemDef), out var all)) return null;
            foreach (var x in all)
                if (x is ItemDef i && (i.name == id || VendoMath.Tail(i.RefId.RefId) == id)) return i;
            return null;
        }

        static string Describe(ReferencableAsset a)
        {
            foreach (var s in items.Values) if (s.Def == a) return s.Mod.Name;
            if (a is ItemDef td && TemplateDefs.Of(td) is TemplateItem t) return t.Mod.Name;
            foreach (var s in folders.Values) if (s.Asset == a) return s.Mod.Name;
            return "the game";
        }

        // ------------------------------------------------------------------------------------------------ items
        /// <summary>lists or takes out one item. True when the tables changed</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool ApplyItem(ItemState s, Dictionary<string, ReferencableAsset> byExt)
        {
            var item = s.Item;
            var d = item.Definition;
            string problem = ModuleProblem();
            string off = s.Mod.Status.State == FeatureState.Off ? Plain(s.Mod.Status.Reason) : null;
            string bad = VendoMath.CheckItem(d.Id, d.Name, d.Spawn != null, item.ContentId);
            bool? when = true;
            string taken = null;
            var ids = new List<string>();
            if (problem == null && off == null && bad == null)
            {
                if (d.AvailableWhen != null) when = Safe.Run<bool?>(s.Mod.Log, $"the AvailableWhen check of {d.Name}", () => (bool?)d.AvailableWhen(), null);
                if (when == true)
                {
                    // a template item's own definition is in the tables already (TemplateDefs put it there): that is not taken
                    var mine = s.Def ?? (d.Template != null ? TemplateDefs.Of(d.Template)?.Def : null);
                    if (byExt.TryGetValue(item.ContentId, out var other) && other != null && other != mine) taken = Describe(other);
                    var refs = d.Folders != null && d.Folders.Count > 0 ? d.Folders : new List<VendoFolderRef> { VendoFolderRef.Game("ToolsAndToys") };
                    foreach (var r in refs)
                        foreach (var id in ResolveRef(s.Mod, r, out _))
                            if (!ids.Contains(id)) ids.Add(id);
                }
            }
            string list = d.Folders != null && d.Folders.Count > 0 ? string.Join(", ", ListOf(d.Folders)) : "Tools and Toys";
            var state = VendoMath.Decide(problem, true, off, bad, when, taken, ids.Count > 0, list, out string why);
            if (state != ListingState.Listed)
            {
                bool changed = false;
                if (s.InTables) { TakeOut(s); changed = true; }
                Report(s, state, why, null);
                return changed;
            }
            bool made = false;
            if (s.Def == null) { MakeDef(s); made = true; }
            if (s.Def == null)
            {
                Report(s, ListingState.Unavailable, "its definition could not be made", null);
                return false;
            }
            Fill(s, ids);
            bool was;
            if (d.Template != null)
            {
                // a template item's definition is in the tables already: listing it means showing it
                was = s.InTables;
                ContentTables.SetField(s.Spawner, "_isHidden", false);
            }
            else
            {
                was = s.InTables && byExt.TryGetValue(item.ContentId, out var cur) && cur == s.Def;
                ContentTables.Add(s.Def, typeof(ItemDef), item.ContentId);
            }
            s.InTables = true;
            s.FolderIds = ids.ToArray();
            // live built items name the definition again (BuiltRoots)
            if (!was) Safe.Run(s.Mod.Log, "pointing the save components of " + d.Name, () => BuiltRoots.Point(s, true));
            if (!s.IconLoaded)
            {
                s.IconLoaded = true;
                Safe.Run(s.Mod.Log, "loading the picture of " + d.Name, () => VendoIcons.Load(s));
            }
            item.Status.SetAvailable();
            s.Logged = "";
            return made || !was;
        }

        static IEnumerable<string> ListOf(IList<VendoFolderRef> refs)
        {
            foreach (var r in refs) yield return r != null ? r.ToString() : "none";
        }

        static void Report(ItemState s, ListingState state, string why, string detail)
        {
            SetStatus(s.Item.Status, state, why);
            if (s.Logged == why) return;
            s.Logged = why;
            s.Shown = "";
            var name = s.Item.Definition.Name ?? s.Item.Definition.Id;
            if (state == ListingState.Unavailable) s.Mod.Log.Warning($"{name} is not in the VendO: {why}.");
            else if (state == ListingState.Off) s.Mod.Log.Debug($"{name} is not in the VendO: {why}.");
        }

        static void SetStatus(Feature f, ListingState state, string why)
        {
            switch (state)
            {
                case ListingState.Listed: f.SetAvailable(); break;
                case ListingState.Waiting: f.Set(FeatureState.Waiting, why); break;
                case ListingState.Off: f.Set(FeatureState.Off, why); break;
                default: f.SetUnavailable(why); break;
            }
        }

        static void LogListed(ItemState s)
        {
            string where = string.Join(", ", Array.ConvertAll(s.FolderIds, id => VendoMath.ShownPath(id, AllFolders(), VendoMath.RootFolder)));
            if (s.Shown == where) return;
            s.Shown = where;
            // the sandbox levels' VendOs: the Hub's lists only the items a Hub part sells (HubBackend)
            s.Mod.Log.Info($"{s.Item.Definition.Name} is in the VendO in sandbox levels ({where}). Picture: {s.Item.IconState}.");
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void MakeDef(ItemState s)
        {
            var item = s.Item;
            if (item.Definition.Template != null)
            {
                // the definition TubeKit made from the template (TemplateDefs), with its own VendO entry
                var tdef = TemplateDefs.Of(item.Definition.Template)?.Def;
                if (tdef == null || !tdef.TryGetProperty<ItemSpawnerDef>(out var tsp) || tsp == null) return;
                s.Def = tdef;
                s.Spawner = tsp;
                lock (gate)
                {
                    ByDef[tdef] = s;
                    BySpawner[tsp] = s;
                }
                return;
            }
            var def = ScriptableObject.CreateInstance<ItemDef>();
            def.name = "TubeKit item " + VendoMath.Tail(item.ContentId);
            def.hideFlags = HideFlags.DontUnloadUnusedAsset;
            def.RefId = ExternalReference.Create(item.ContentId);
            // no prefab and no icon in the content system: empty references, which the game reads as "none"
            ContentTables.SetField(def, "_prefab", ContentTables.EmptyReference<InternalReference<GameObject>>());
            ContentTables.SetField(def, "_icon", ContentTables.EmptyReference<InternalReference<Texture2D>>());
            var sp = def.AddProperty<ItemSpawnerDef>();
            sp.hideFlags = HideFlags.DontUnloadUnusedAsset;
            ContentTables.SetField(sp, "_spriteRef", ContentTables.EmptyReference<InternalReference<Sprite>>());
            ContentTables.SetField(sp, "_isHidden", false);
            s.Def = def;
            s.Spawner = sp;
            lock (gate)
            {
                ByDef[def] = s;
                BySpawner[sp] = s;
            }
        }

        /// <summary>the definition's values, read again at every listing (a mod may change its definition)</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Fill(ItemState s, List<string> folderIds)
        {
            var d = s.Item.Definition;
            if (d.Template == null)
            {
                // a template item keeps its template's bounds and the mass TubeKit gave its definition
                ContentTables.SetField(s.Def, "_massGrams", VendoMath.Grams(d.MassKg));
                ContentTables.SetField(s.Def, "_bounds", d.Bounds ?? new Bounds(Vector3.zero, Vector3.one * 0.3f));
            }
            ContentTables.SetField(s.Spawner, "_itemName", d.Name ?? "");
            ContentTables.SetField(s.Spawner, "_itemType", GameType(d.Type));
            ContentTables.SetField(s.Spawner, "_description", d.Description ?? "");
            var refs = new ExternalReference<ItemSpawnerFolder>[folderIds.Count];
            for (int i = 0; i < refs.Length; i++) refs[i] = ExternalReference<ItemSpawnerFolder>.Create(folderIds[i]);
            ContentTables.SetField(s.Spawner, "_folders", refs);
            var related = new List<ExternalReference<ItemDef>>();
            foreach (var r in d.RelatedItems ?? new List<string>())
            {
                var gi = FindGameItem(r) ?? FindModItem(r);
                if (gi != null && gi.RefId.RefId != null) related.Add(ExternalReference<ItemDef>.Create(gi.RefId.RefId));
            }
            ContentTables.SetField(s.Spawner, "_relatedItems", related.ToArray());
            // the price: a template item's Hub part's, else its template's. A built item's Hub part's, else none (HubBackend)
            if (d.Template != null) HubBackend.Price(s.Mod, d, s.Def, TemplateDefs.Of(d.Template)?.TemplateDef);
            else HubBackend.PriceBuilt(s.Mod, d, s.Def);
        }

        static ItemDef FindModItem(string contentId)
        {
            lock (gate)
                foreach (var s in items.Values)
                    if (s.Item.ContentId == contentId && s.Def != null) return s.Def;
            return null;
        }

        static ItemSpawnerDef.ItemType GameType(VendoItemType t)
        {
            switch (t)
            {
                case VendoItemType.Firearm: return ItemSpawnerDef.ItemType.Firearm;
                case VendoItemType.Magazine: return ItemSpawnerDef.ItemType.RoundContainer;
                case VendoItemType.Round: return ItemSpawnerDef.ItemType.Round;
                case VendoItemType.Attachment: return ItemSpawnerDef.ItemType.Attachment;
                case VendoItemType.Explosive: return ItemSpawnerDef.ItemType.Explosive;
                case VendoItemType.Melee: return ItemSpawnerDef.ItemType.MeleeWeapon;
                case VendoItemType.Tool: return ItemSpawnerDef.ItemType.Tool;
                default: return ItemSpawnerDef.ItemType.Misc;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void TakeOut(ItemState s)
        {
            if (s.Item.Definition.Template != null) { if (s.Spawner != null) ContentTables.SetField(s.Spawner, "_isHidden", true); }
            else if (s.Def != null) ContentTables.Remove(s.Def, typeof(ItemDef), s.Item.ContentId);
            s.InTables = false;
            s.Shown = "";
            // live built items stop naming a definition the game no longer finds (BuiltRoots)
            Safe.Run(s.Mod.Log, "pointing the save components of " + s.Item.Definition.Name + " away", () => BuiltRoots.Point(s, false));
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool ItemDbOutOfDate(List<ItemState> its, List<FolderState> fs, List<FolderState> paths)
        {
            var all = ItemDb.GetAllItems();
            foreach (var s in its)
            {
                if (s.Def == null || s.Item.Definition.Template != null) continue;
                if (s.InTables != all.Contains(s.Def)) return true;
            }
            foreach (var f in fs) if (FolderOutOfDate(f)) return true;
            foreach (var f in paths) if (FolderOutOfDate(f)) return true;
            return false;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool FolderOutOfDate(FolderState f)
        {
            if (f.Asset == null || f.ParentId == null) return false;
            var parent = ContentTables.ByExtRef.TryGetValue(f.ParentId, out var p) ? p as ItemSpawnerFolder : null;
            if (parent == null) return f.InTables;
            return ItemDb.GetItemSpawnerFolderChildFolders(parent).Contains(f.Asset) != f.InTables;
        }

        /// <summary>after a scene change: forget the objects the scene took</summary>
        static void Prune()
        {
            foreach (var mod in TubeMod.All)
                foreach (var i in mod.Vendo.Items) _ = i.Live;
        }

        // ------------------------------------------------------------------------------------------------ renamed folders
        static readonly Dictionary<ItemSpawnerFolder, Rename> holders = new Dictionary<ItemSpawnerFolder, Rename>();

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void ApplyRename(Rename r)
        {
            try
            {
                bool off = r.Mod.Status.State == FeatureState.Off;
                bool want = !off && (r.WhileTrue == null || Safe.Run(r.Mod.Log, "the rename condition of " + r.Name, () => r.WhileTrue(), false));
                ItemSpawnerFolder target = null;
                if (want)
                {
                    var ids = ResolveRef(r.Mod, r.Target, out _);
                    if (ids.Count > 0 && ContentTables.ByExtRef.TryGetValue(ids[0], out var a)) target = a as ItemSpawnerFolder;
                }
                if (r.Folder != null && r.Folder != target) PutBack(r);
                if (!want)
                {
                    r.Status.Set(FeatureState.Off, off ? "the mod is off: " + Plain(r.Mod.Status.Reason) : "its condition is false");
                    return;
                }
                if (target == null)
                {
                    r.Status.SetUnavailable("the folder " + (r.Target?.ToString() ?? "none") + " does not exist in this game build");
                    return;
                }
                if (holders.TryGetValue(target, out var h) && h != r && h.Folder == target)
                {
                    string why = $"{h.Mod.Name} shows this folder as {h.Name} already";
                    if (r.Status.Reason != why) r.Mod.Log.Warning($"The VendO folder {ShownName(target)} is not renamed to {r.Name}: {why}.");
                    r.Status.SetUnavailable(why);
                    return;
                }
                if (r.Folder != target)
                {
                    var nameField = typeof(ItemSpawnerFolder).GetField("_name", Any);
                    var termField = typeof(ItemSpawnerFolder).GetField("_localizedName", Any);
                    if (nameField == null || termField == null) throw new MissingFieldException("ItemSpawnerFolder", nameField == null ? "_name" : "_localizedName");
                    string before = ShownName(target);
                    r.OldName = (string)nameField.GetValue(target);
                    r.OldTerm = termField.GetValue(target);
                    termField.SetValue(target, Activator.CreateInstance(termField.FieldType));   // no term: the plain name is shown
                    nameField.SetValue(target, r.Name);
                    r.Folder = target;
                    holders[target] = r;
                    r.Mod.Log.Info($"The VendO folder {before} is shown as {r.Name}.");
                }
                r.Status.SetAvailable();
            }
            catch (Exception e)
            {
                r.Status.SetUnavailable("the folder could not be renamed (" + e.GetType().Name + ": " + e.Message + ")");
                r.Mod.Log.Warning($"The VendO folder {r.Target} is not renamed to {r.Name}: {e.Message}");
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void PutBack(Rename r)
        {
            var f = r.Folder;
            r.Folder = null;
            if (f == null) return;
            if (holders.TryGetValue(f, out var h) && h == r) holders.Remove(f);
            try
            {
                typeof(ItemSpawnerFolder).GetField("_name", Any)?.SetValue(f, r.OldName);
                typeof(ItemSpawnerFolder).GetField("_localizedName", Any)?.SetValue(f, r.OldTerm);
                r.Mod.Log.Info($"The VendO folder {ShownName(f)} has its own name again.");
            }
            catch (Exception e) { r.Mod.Log.Warning("Putting a VendO folder's name back failed: " + e.Message); }
        }

        // ------------------------------------------------------------------------------------------------ item packages
        /// <summary>every item of a package with a VendO part, through ModVendo.Add</summary>
        internal static IReadOnlyList<VendoItem> AddPackage(TubeMod mod, ItemPackage package)
        {
            var added = new List<VendoItem>();
            if (package == null)
            {
                mod.Log.Warning("AddPackage was given no item package. Nothing is added to the VendO.");
                return added;
            }
            if (!package.Status.IsAvailable)
            {
                mod.Log.Warning($"The item package {package.Folder} is not added to the VendO: {Reason(package.Status)}.");
                return added;
            }
            try
            {
                foreach (var kv in package.Skipped)
                    mod.Log.Info($"The package item {kv.Key} is not in the VendO: {kv.Value}.");
            }
            catch (Exception e) { mod.Log.Debug("reading the package's skipped items: " + e.Message); }
            foreach (var pi in package.Items)
            {
                if (pi == null) continue;
                if (pi.Kind != ItemKind.Prop && pi.Kind != ItemKind.Attachment && TemplateDefs.Of(pi) == null)
                {
                    mod.Log.Info($"The package item {pi.Id} is not in the VendO: TubeKit {TubeKitInfo.Version} could not read it as a {pi.Kind}.");
                    continue;
                }
                if (pi.Vendo == null)
                {
                    mod.Log.Debug($"The package item {pi.Id} has no VendO part. It is built only by the mod's code.");
                    continue;
                }
                var d = pi.Vendo.Copy();
                if (string.IsNullOrEmpty(d.Id)) d.Id = pi.Id;
                if (string.IsNullOrEmpty(d.Name)) d.Name = pi.Name;
                if (string.IsNullOrEmpty(d.ContentId)) d.ContentId = !string.IsNullOrEmpty(pi.ContentId) ? pi.ContentId : mod.ContentId("Item", pi.Id);
                if (d.Spawn == null) d.Spawn = r => PackageSpawn(mod, pi, r);
                if (d.Template == null && pi.TemplateId != null) d.Template = pi;
                if (d.Template == null && d.Built == null && pi.TemplateId == null) d.Built = pi;
                if (d.Icon == null)
                    d.Icon = VendoIcon.Drawn(() => BuildInert(mod, pi),
                        new DrawnIconOptions { View = pi.Kind == ItemKind.Attachment ? IconView.Side : IconView.ThreeQuarter });
                // the drawn picture follows the package and TubeKit: one kept from an earlier version is drawn again
                if (d.Icon is VendoIcon.DrawnIcon di && di.Stamp == null && string.IsNullOrEmpty(di.Options?.CacheFile))
                    d.Icon = new VendoIcon.DrawnIcon(di.Build, di.Options,
                        VendoMath.PackageStamp(package.Folder, pi.Id, typeof(VendoBackend).Assembly.ManifestModule.ModuleVersionId.ToString()));
                added.Add(mod.Vendo.Add(d));
            }
            return added;
        }

        static string Reason(Feature f) => string.IsNullOrEmpty(f.Reason) ? f.State.ToString() : Plain(f.Reason);

        /// <summary>a reason as part of a sentence: no period or space at its end</summary>
        internal static string Plain(string reason) => (reason ?? "").Trim().TrimEnd('.', ' ');

        /// <summary>a package item built where the VendO asked, after its grab points' game items are loaded</summary>
        static System.Collections.IEnumerator PackageSpawn(TubeMod mod, PackageItem pi, VendoSpawnRequest r)
        {
            var spec = pi.Spec();
            if (spec == null) { r.Fail("its files could not be read"); yield break; }
            if (!r.MustFinishNow && spec.Grab?.GrabPoints != null)
                foreach (var gp in spec.Grab.GrabPoints)
                    if (gp != null && !string.IsNullOrEmpty(gp.CopyFrom))
                        yield return mod.Items.Template(gp.CopyFrom).Wait(30f);
            var built = mod.Items.Build(spec, r.Position, r.Rotation);
            if (built == null || built.Root == null) r.Fail("TubeKit's Items module could not build it");
            else r.Done(built.Root);
        }

        static GameObject BuildInert(TubeMod mod, PackageItem pi)
        {
            var spec = pi.Spec();
            if (spec == null) return null;
            var b = mod.Items.Build(spec, Vector3.zero, Quaternion.identity, ItemMode.Inert);
            return b?.Root;
        }
    }
}
