// The template sheets in the game: armed only by -tubekit-template-sheets <folder> with -tubekit-template-ids
// <ID>,<ID> (tools\tubekit.py templates starts the game with them). Once the content system is up and the Hub settled,
// it writes one sheet per ID into <folder>\<ID>.template.json (docs\TEMPLATE_SHEET.md), then templates.json, which names
// the sheets and gives one line for each ID that got none, and quits the game (unless -tubekit-selftest-keep). Without
// the switch nothing of it runs.
//
// Each template is found and checked by the run time's own code (VendoBackend.FindGameItem, TemplateDefs.NotATemplate,
// TemplateCopy.CheckPrefab for magazines and guns, a Round on the prefab for rounds), and its prefab is loaded through
// the content system with a handle that is released after the read. The prefab is only read: no copy is made, nothing
// wakes. TemplateSheetRead fills the sheet. One ID that fails is one line, and the run goes on with the others.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.Content;
using UnityEngine;

namespace TubeKit.Backend
{
    internal sealed class TemplateSheets : MonoBehaviour
    {
        internal const string Arg = "-tubekit-template-sheets", IdsArg = "-tubekit-template-ids";
        static TemplateSheets instance;
        string folder;
        readonly List<string> ids = new List<string>();

        /// <summary>from SelfTestBoot: arms the sheets when the command line asks for them. True when armed</summary>
        internal static bool Arm()
        {
            if (instance != null) return true;
            if (!TubeGame.HasArg(Arg)) return false;
            string folder = TubeGame.ArgValue(Arg);
            if (string.IsNullOrEmpty(folder) || folder.StartsWith("-"))
            {
                KitLog.Warning($"template sheets not started: {Arg} needs a folder");
                return false;
            }
            var asked = new List<string>();
            foreach (var part in (TubeGame.ArgValue(IdsArg) ?? "").Split(','))
            {
                string id = part.Trim();
                if (id.Length > 0 && !id.StartsWith("-") && !asked.Contains(id)) asked.Add(id);
            }
            if (asked.Count == 0)
            {
                KitLog.Warning($"template sheets not started: {IdsArg} needs one ID or more");
                return false;
            }
            try
            {
                folder = Path.GetFullPath(folder);
                Directory.CreateDirectory(folder);
                var old = Path.Combine(folder, TemplateSheetRun.FileName);
                if (File.Exists(old)) File.Delete(old);
            }
            catch (Exception e)
            {
                KitLog.Warning($"template sheets not started: {folder} cannot be written ({e.Message})");
                return false;
            }
            Application.runInBackground = true;
            var go = new GameObject("TubeKit template sheets");
            DontDestroyOnLoad(go);
            go.hideFlags = HideFlags.HideAndDontSave;
            instance = go.AddComponent<TemplateSheets>();
            instance.folder = folder;
            instance.ids.AddRange(asked);
            KitLog.Info("template sheets armed: " + string.Join(", ", asked.ToArray()) + " into " + folder);
            return true;
        }

        void Start() => StartCoroutine(Run());

        IEnumerator Run()
        {
            float t0 = Time.realtimeSinceStartup, since = -1f;
            // the content system up and the Hub settled for 3 s. At most 10 minutes
            while (Time.realtimeSinceStartup - t0 < 600f)
            {
                bool ready = TubeGame.IsContentReady && Settled();
                if (ready) { if (since < 0) since = Time.realtimeSinceStartup; if (Time.realtimeSinceStartup - since >= 3f) break; }
                else since = -1f;
                // the game pauses itself when its window loses focus: the sheets in the background still go on
                try { if (!Application.isFocused && SelfTestGame.IsPaused() && !SelfTestGame.Transitioning()) SelfTestGame.ForceUnpause(); }
                catch (Exception) { }
                yield return new WaitForSecondsRealtime(0.5f);
            }
            var info = TubeGame.Info;
            var run = new TemplateSheetRun(TubeKitInfo.Version, info.RetubedVersion, info.GameBuild, info.UnityVersion);
            run.Asked.AddRange(ids);
            if (!TubeGame.IsContentReady)
            {
                foreach (var id in ids) run.Problem(id, "the game's content system never came up");
            }
            else
            {
                var done = new HashSet<string>(StringComparer.Ordinal);
                foreach (var id in ids)
                {
                    var job = new Job { Id = id };
                    Begin(job, run, done);
                    if (job.Request == null) continue;
                    float l0 = Time.realtimeSinceStartup;
                    while (!Completed(job) && Time.realtimeSinceStartup - l0 < 60f) yield return null;
                    Finish(job, run);
                }
            }
            string path = Path.Combine(folder, TemplateSheetRun.FileName);
            if (run.Write(path)) KitLog.Message($"template sheets: {run.Count} written to {folder}, {run.Problems.Count} without a sheet");
            else KitLog.Error("template sheets: " + path + " could not be written");
            foreach (var p in run.Problems) KitLog.Warning("template sheets: " + p);
            if (SelfTestArgs.KeepOpen) yield break;
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit(0);
        }

        static bool Settled()
        {
            try { return SelfTestGame.Settled() && SelfTestGame.InHub(); }
            catch (Exception) { return true; }
        }

        sealed class Job
        {
            internal string Id;
            internal ItemDef Def;
            internal ItemKind Kind;
            internal object Request;
        }

        /// <summary>finds and checks the template, and starts loading its prefab. Request stays null on a problem</summary>
        void Begin(Job job, TemplateSheetRun run, HashSet<string> done)
        {
            try
            {
                string why = Find(job);
                if (why != null) { run.Problem(job.Id, why); return; }
                string cid = job.Def.RefId.RefId;
                if (!done.Add(cid)) return;          // the same item asked for twice, by two forms of its ID
                job.Request = TemplateCopy.LoadAsync(job.Def);
                if (job.Request == null) run.Problem(job.Id, "its prefab could not be loaded");
            }
            catch (Exception e)
            {
                job.Request = null;
                run.Problem(job.Id, "it could not be read (" + e.GetType().Name + ": " + e.Message + ")");
                KitLog.Debug(e.ToString());
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static string Find(Job job)
        {
            var def = VendoBackend.FindGameItem(job.Id);
            if (def == null) return TemplateDefs.NotATemplate(null, ItemKind.FirearmFromTemplate, job.Id);
            var kind = TemplateSheetRead.KindOf(def);
            if (kind == null) return job.Id + " is not a gun, a magazine, or a round";
            string why = TemplateDefs.NotATemplate(def, kind.Value, job.Id);
            if (why != null) return why;
            job.Def = def;
            job.Kind = kind.Value;
            return null;
        }

        static bool Completed(Job job)
        {
            try { return TemplateCopy.Completed(job.Request); }
            catch (Exception) { return true; }
        }

        /// <summary>checks the loaded prefab the way the run time does, reads it, writes the sheet, releases the handle</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        void Finish(Job job, TemplateSheetRun run)
        {
            ObjectHandle<GameObject> handle = null;
            try
            {
                handle = TemplateCopy.HandleOf(job.Request);
                var prefab = handle?.Object;
                if (prefab == null) { run.Problem(job.Id, "its prefab did not load in time"); return; }
                string why = TemplateSheetRead.PrefabProblem(job.Kind, job.Id, handle);
                if (why != null) { run.Problem(job.Id, why); return; }

                var info = TubeGame.Info;
                var f = new TemplateSheetFile(TubeKitInfo.Version, info.RetubedVersion, info.GameBuild, info.UnityVersion)
                {
                    Id = job.Id.StartsWith("extref://", StringComparison.Ordinal) ? VendoMath.Tail(job.Id) : job.Id,
                    ContentId = job.Def.RefId.RefId,
                    Kind = TemplateSheetRead.KindName(job.Kind),
                    Name = DisplayName(job.Def),
                };
                if (!TemplateDefs.FeatureOf(job.Kind).IsAvailable)
                    f.Problem(TemplateDefs.FeatureOf(job.Kind).Name + " is not available in this game: " + (TemplateDefs.FeatureOf(job.Kind).Reason ?? "no reason given"));
                TemplateSheetRead.Read(f, job.Def, job.Kind, prefab);
                string file = TemplateSheetFile.FileStem(f.Id) + TemplateSheetFile.Suffix;
                if (f.Write(Path.Combine(folder, file))) run.Sheet(job.Id, f.Kind, file);
                else run.Problem(job.Id, "its sheet could not be written to " + folder);
            }
            catch (Exception e)
            {
                run.Problem(job.Id, "it could not be read (" + e.GetType().Name + ": " + e.Message + ")");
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
            return def.name;
        }
    }
}
