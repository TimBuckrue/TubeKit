// The hand sheet in the game: armed only by -tubekit-hand-sheet <folder> (tools\tubekit.py hands starts the game with
// it), with -tubekit-hand-gloves <ID>,<ID> or all, and -tubekit-hand-items <ID>,<ID>. Once the content system is up, the
// Hub settled, and the player's hands wear gloves, it writes into <folder> (docs\HAND_SHEET.md):
//   <model>.handmesh        per hand model: the bare hand, the gloves worn, and each glove item asked for
//   <item>.handitem.json    per item asked for: its grab points and their shapes
//   hand.json               last: the skeleton, the models, the items, and one line for each ID or part that got none
// and quits the game (unless -tubekit-selftest-keep). Without the switch nothing of it runs.
//
// The bare hand is the player's glove switcher's default gloves, what an empty glove slot wears. The gloves worn are read
// where they are, on the player's hands. A glove item's worn prefab and an item's prefab are loaded through the content
// system with a handle that is released after the read: read only, never instantiated. One ID that fails is one line,
// and the run goes on with the others.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.Content;
using UnityEngine;
using XRHand = Footlong.Input.XRHand;

namespace TubeKit.Backend
{
    internal sealed class HandSheets : MonoBehaviour
    {
        internal const string Arg = "-tubekit-hand-sheet", GlovesArg = "-tubekit-hand-gloves", ItemsArg = "-tubekit-hand-items";
        internal const string NoTexturesArg = "-tubekit-hand-no-textures";
        static HandSheets instance;
        string folder;
        bool allGloves, textures = true;
        readonly List<string> gloves = new List<string>(), items = new List<string>();

        /// <summary>from SelfTestBoot: arms the hand sheet when the command line asks for it. True when armed</summary>
        internal static bool Arm()
        {
            if (instance != null) return true;
            if (!TubeGame.HasArg(Arg)) return false;
            string folder = TubeGame.ArgValue(Arg);
            if (string.IsNullOrEmpty(folder) || folder.StartsWith("-"))
            {
                KitLog.Warning($"hand sheet not started: {Arg} needs a folder");
                return false;
            }
            var g = Ids(GlovesArg);
            var it = Ids(ItemsArg);
            bool all = g.Remove("all");
            try
            {
                folder = Path.GetFullPath(folder);
                Directory.CreateDirectory(folder);
                var old = Path.Combine(folder, HandSheetRun.FileName);
                if (File.Exists(old)) File.Delete(old);
            }
            catch (Exception e)
            {
                KitLog.Warning($"hand sheet not started: {folder} cannot be written ({e.Message})");
                return false;
            }
            Application.runInBackground = true;
            var go = new GameObject("TubeKit hand sheet");
            DontDestroyOnLoad(go);
            go.hideFlags = HideFlags.HideAndDontSave;
            instance = go.AddComponent<HandSheets>();
            instance.folder = folder;
            instance.allGloves = all;
            instance.textures = !TubeGame.HasArg(NoTexturesArg);
            instance.gloves.AddRange(g);
            instance.items.AddRange(it);
            KitLog.Info("hand sheet armed into " + folder + (all ? ", every glove" : g.Count > 0 ? ", gloves " + string.Join(", ", g.ToArray()) : "") +
                        (it.Count > 0 ? ", items " + string.Join(", ", it.ToArray()) : ""));
            return true;
        }

        static List<string> Ids(string arg)
        {
            var list = new List<string>();
            if (!TubeGame.HasArg(arg)) return list;
            foreach (var part in (TubeGame.ArgValue(arg) ?? "").Split(','))
            {
                string id = part.Trim();
                if (id.Length > 0 && !id.StartsWith("-") && !list.Contains(id)) list.Add(id);
            }
            return list;
        }

        void Start() => StartCoroutine(Run());

        IEnumerator Run()
        {
            float t0 = Time.realtimeSinceStartup, since = -1f;
            // the content system up, the Hub settled, and the hands wearing gloves for 3 s. At most 10 minutes
            while (Time.realtimeSinceStartup - t0 < 600f)
            {
                bool ready = TubeGame.IsContentReady && Settled() && Hands();
                if (ready) { if (since < 0) since = Time.realtimeSinceStartup; if (Time.realtimeSinceStartup - since >= 3f) break; }
                else since = -1f;
                try { if (!Application.isFocused && SelfTestGame.IsPaused() && !SelfTestGame.Transitioning()) SelfTestGame.ForceUnpause(); }
                catch (Exception) { }
                yield return new WaitForSecondsRealtime(0.5f);
            }
            var info = TubeGame.Info;
            var run = new HandSheetRun(TubeKitInfo.Version, info.RetubedVersion, info.GameBuild, info.UnityVersion);
            if (allGloves) run.AskedGloves.Add("all");
            run.AskedGloves.AddRange(gloves);
            run.AskedItems.AddRange(items);
            if (!TubeGame.IsContentReady)
                run.Problem("the hand sheet", "the game's content system never came up");
            else
            {
                try { HandSheetRead.Skeleton(run); }
                catch (Exception e) { run.Problem("the skeleton", "it could not be read (" + HandSheetRead.Why(e) + ")"); }
                yield return null;

                var jobs = new List<ModelJob>();
                try { Plan(run, jobs); }
                catch (Exception e) { run.Problem("the hand models", "they could not be listed (" + HandSheetRead.Why(e) + ")"); }
                var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var tex = new HandTextures(folder, textures);
                foreach (var job in jobs)
                {
                    ReadModel(job, run, ids, tex);
                    yield return null;
                }
                if (tex.Written > 0) KitLog.Info($"hand sheet: {tex.Written} textures written");

                var done = new HashSet<string>(StringComparer.Ordinal);
                foreach (var id in items)
                {
                    var job = new ItemJob { Id = id };
                    Begin(job, run, done);
                    if (job.Request == null) continue;
                    float l0 = Time.realtimeSinceStartup;
                    while (!Completed(job) && Time.realtimeSinceStartup - l0 < 60f) yield return null;
                    Finish(job, run);
                    yield return null;
                }
            }
            string path = Path.Combine(folder, HandSheetRun.FileName);
            if (run.Write(path)) KitLog.Message($"hand sheet: {run.Models.Count} hand models and {run.Items.Count} items written to {folder}, {run.Problems.Count} problems");
            else KitLog.Error("hand sheet: " + path + " could not be written");
            foreach (var p in run.Problems) KitLog.Warning("hand sheet: " + p);
            if (SelfTestArgs.KeepOpen) yield break;
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit(0);
        }

        static bool Settled()
        {
            try { return SelfTestGame.Settled() && SelfTestGame.InHub(); }
            catch (Exception) { return true; }
        }

        static bool Hands()
        {
            try { return HandSheetRead.HandsReady(); }
            catch (Exception) { return true; }
        }

        // ------------------------------------------------------------------------------------------------ hand models
        sealed class ModelJob
        {
            internal string Id, Name, Asked;
            internal Gloves Left, Right;    // gloves read where they are (the bare hand, the gloves worn), per hand
            internal ItemDef Def;           // a glove item: the content ID, and the worn prefab when no gloves are given
            internal bool Bare, WornLeft, WornRight;
            internal object Key;            // what one model is: its glove item, else its gloves' prefab name

            internal bool Scene => Left != null || Right != null;
            internal string Worn => WornLeft && WornRight ? "both" : WornLeft ? "left" : WornRight ? "right" : null;
        }

        /// <summary>the models to read, in order: the bare hand, the gloves worn, then the glove items asked for, each once</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        void Plan(HandSheetRun run, List<ModelJob> jobs)
        {
            var bare = HandSheetRead.BareGloves(out string why);
            var wl = HandSheetRead.Worn(XRHand.Left);
            var wr = HandSheetRead.Worn(XRHand.Right);
            if (bare == null) run.Problem("the bare hand", why);
            else jobs.Add(new ModelJob { Id = "bare", Name = "the bare hand", Left = bare, Right = bare, Bare = true, WornLeft = wl == bare, WornRight = wr == bare, Key = bare });
            // the glove item each hand wears, by the game's own rule: the Gloves objects it makes do not name their item
            ItemDef il = null, ir = null;
            bool slots;
            try { slots = HandSheetRead.WornItems(out il, out ir, out why); }
            catch (Exception e) { slots = false; why = HandSheetRead.Why(e); }
            if (!slots && ((wl != null && wl != bare) || (wr != null && wr != bare)))
                run.Problem("the gloves worn", "the glove slots could not be read (" + why + "), so the models are named by their prefabs");
            foreach (var h in new[] { XRHand.Left, XRHand.Right })
            {
                var g = h == XRHand.Left ? wl : wr;
                if (g == null || g == bare) continue;
                var def = (h == XRHand.Left ? il : ir) ?? HandSheetRead.ItemOf(g);
                object key = (object)def ?? PrefabName(g.name);
                var job = jobs.Find(j => Equals(j.Key, key));
                if (job == null)
                {
                    job = new ModelJob { Id = def != null ? VendoMath.Tail(def.RefId.RefId) : PrefabName(g.name), Name = def != null ? DisplayName(def) : PrefabName(g.name), Def = def, Key = key };
                    jobs.Add(job);
                }
                if (h == XRHand.Left) { job.Left = g; job.WornLeft = true; }
                else { job.Right = g; job.WornRight = true; }
            }
            var asked = new List<KeyValuePair<string, ItemDef>>();
            if (allGloves)
                foreach (var d in HandSheetRead.AllGloves()) asked.Add(new KeyValuePair<string, ItemDef>(VendoMath.Tail(d.RefId.RefId), d));
            foreach (var id in gloves)
            {
                ItemDef def = null;
                string no;
                try
                {
                    def = VendoBackend.FindGameItem(id);
                    no = HandSheetRead.NotAGlove(def, id);
                }
                catch (Exception e) { no = "it could not be read (" + HandSheetRead.Why(e) + ")"; }
                if (no != null) { run.Problem(id, no); continue; }
                asked.Add(new KeyValuePair<string, ItemDef>(id, def));
            }
            foreach (var kv in asked)
            {
                if (jobs.Exists(j => j.Def == kv.Value)) continue;
                jobs.Add(new ModelJob { Id = VendoMath.Tail(kv.Value.RefId.RefId), Name = DisplayName(kv.Value), Def = kv.Value, Asked = kv.Key, Key = kv.Value });
            }
        }

        /// <summary>a made object's name as its prefab has it: without " (Clone)" and "(Clone)"</summary>
        static string PrefabName(string n) => (n ?? "").Replace("(Clone)", "").Trim();

        /// <summary>one model read and its file written. A failure is one line</summary>
        void ReadModel(ModelJob job, HandSheetRun run, HashSet<string> ids, HandTextures tex)
        {
            ObjectHandle<GameObject> handle = null;
            string what = job.Asked ?? job.Id;
            try
            {
                Gloves gl = null;
                if (!job.Scene)
                {
                    handle = HandSheetRead.LoadGlove(job.Def);
                    var prefab = handle?.Object;
                    if (prefab == null) { run.Problem(what, "its hand model did not load"); return; }
                    gl = prefab.GetComponent<Gloves>();
                    if (gl == null) { run.Problem(what, "its hand model has no gloves on it"); return; }
                }
                string stem = HandSheetJson.Stem(job.Id);
                string id = stem;
                for (int n = 2; ids.Contains(id); n++) id = stem + "_" + n;
                var m = new HandModelData { Id = id, Name = job.Name, Item = job.Def != null ? job.Def.RefId.RefId : null, Bare = job.Bare, Worn = job.Worn, File = id + HandMeshFile.Suffix };
                if (job.Scene) HandSheetRead.Model(m, job.Left, job.Right, run, tex);
                else HandSheetRead.Model(m, gl, gl, run, tex);
                if (m.Left == null && m.Right == null) { run.Problem(what, "neither hand's mesh could be read"); return; }
                if (!HandMeshFile.Write(Path.Combine(folder, m.File), m)) { run.Problem(what, "its file could not be written to " + folder); return; }
                ids.Add(id);
                run.Models.Add(m);
            }
            catch (Exception e)
            {
                run.Problem(what, "it could not be read (" + HandSheetRead.Why(e) + ")");
                KitLog.Debug(e.ToString());
            }
            finally
            {
                HandSheetRead.Release(handle);
            }
        }

        // ------------------------------------------------------------------------------------------------ items
        sealed class ItemJob
        {
            internal string Id;
            internal ItemDef Def;
            internal object Request;
        }

        void Begin(ItemJob job, HandSheetRun run, HashSet<string> done)
        {
            try
            {
                job.Def = VendoBackend.FindGameItem(job.Id);
                if (job.Def == null) { run.Problem(job.Id, "the game has no item " + job.Id); return; }
                if (!done.Add(job.Def.RefId.RefId)) return;
                job.Request = TemplateCopy.LoadAsync(job.Def);
                if (job.Request == null) run.Problem(job.Id, "its prefab could not be loaded");
            }
            catch (Exception e)
            {
                job.Request = null;
                run.Problem(job.Id, "it could not be read (" + HandSheetRead.Why(e) + ")");
                KitLog.Debug(e.ToString());
            }
        }

        static bool Completed(ItemJob job)
        {
            try { return TemplateCopy.Completed(job.Request); }
            catch (Exception) { return true; }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        void Finish(ItemJob job, HandSheetRun run)
        {
            ObjectHandle<GameObject> handle = null;
            try
            {
                handle = TemplateCopy.HandleOf(job.Request);
                var prefab = handle?.Object;
                if (prefab == null) { run.Problem(job.Id, "its prefab did not load in time"); return; }
                var info = TubeGame.Info;
                var f = new HandItemFile(TubeKitInfo.Version, info.RetubedVersion, info.GameBuild, info.UnityVersion)
                {
                    Id = job.Id.StartsWith("extref://", StringComparison.Ordinal) ? VendoMath.Tail(job.Id) : job.Id,
                    ContentId = job.Def.RefId.RefId,
                    Name = DisplayName(job.Def),
                };
                HandSheetRead.Item(f, prefab);
                string file = HandSheetJson.Stem(f.Id) + HandItemFile.Suffix;
                if (!f.Write(Path.Combine(folder, file))) { run.Problem(job.Id, "its file could not be written to " + folder); return; }
                run.Items.Add(new HandItemEntry { Id = f.Id, ContentId = f.ContentId, Name = f.Name, File = file, GrabPoints = f.GrabPoints.Count, Alternates = f.AlternateCount });
            }
            catch (Exception e)
            {
                run.Problem(job.Id, "it could not be read (" + HandSheetRead.Why(e) + ")");
                KitLog.Debug(e.ToString());
            }
            finally
            {
                TemplateCopy.Release(handle);
            }
        }

        /// <summary>the name the VendO shows, else the definition's display name, else the asset's name</summary>
        static string DisplayName(ItemDef def)
        {
            try
            {
                if (def.TryGetProperty<ItemSpawnerDef>(out var sp) && sp != null && TemplateFields.Get<string>(sp, "_itemName", null) is string n && n.Length > 0) return n;
                var p = def.GetType().GetProperty("DisplayName");
                if (p != null && p.PropertyType == typeof(string) && p.GetValue(def) is string d && d.Length > 0) return d;
            }
            catch (Exception) { }
            return def != null ? def.name : null;
        }
    }
}
