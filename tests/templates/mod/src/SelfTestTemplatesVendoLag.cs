// Suite "templates-vendolag": the hitch when the VendO first shows a mod item. The VendO opens an item's page as the
// player's press opens it, and the suite records the longest frame (Time.unscaledDeltaTime) from that showing until the
// item's picture is done, at 90 frames a second. Three items, each shown twice:
//   control       the game's G17Gen3
//   drawn ahead   OwnPistol (items\own), whose picture TubeKit drew ahead of time after the level loaded
//   drawn now     TestPivotPistol (items\pivot), its picture taken away after the level loaded, so the showing draws it
// The raw numbers are always logged, with TubeKit's own times of each picture's steps, and the frames of the drawing
// ahead of time after the level loaded. The checks are generous so they do not flap: a mod item's first showing may take
// at most 50 ms, and the drawn-ahead item at most 3 times the control's (30 ms when the control is quicker than 10 ms).
// TubeKit's own parts are reached by reflection. Older TubeKit builds lack some of them: the suite then waits a fixed time
// instead. This file is left out of a release build.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Footlong.Content;
using TubeKit;
using UnityEngine;
using Page = Footlong.VendOS.ItemSpawner.ItemItemSpawnerPage;
using VendoSpawner = Footlong.VendOS.ItemSpawner.ItemSpawner;

namespace TubeKitTemplatesTest
{
    internal static class VendoLagSuite
    {
        const BindingFlags Inner = BindingFlags.NonPublic | BindingFlags.Instance;
        const BindingFlags InnerStatic = BindingFlags.NonPublic | BindingFlags.Static;
        static readonly Assembly KitDll = typeof(TubeMod).Assembly;
        const string Ahead = "OwnPistol", Now = "TestPivotPistol", Other = "M4A1";
        const float Most = 50f;

        static Type Icons => KitDll.GetType("TubeKit.Backend.VendoIcons");

        /// <summary>TubeKit is drawing a picture or has one waiting. False on a TubeKit build that cannot tell</summary>
        static bool Pending() => Icons?.GetProperty("Pending", InnerStatic)?.GetValue(null) is bool b && b;

        static bool CanTell => Icons?.GetProperty("Pending", InnerStatic) != null;

        static string Timing(VendoItem v)
        {
            var d = Icons?.GetField("Timings", InnerStatic)?.GetValue(null) as IDictionary<string, string>;
            return d != null && v != null && d.TryGetValue(v.ContentId, out var t) ? t : "no times recorded";
        }

        static VendoItem Listed(string id) => Kit.Mod.Vendo.Items.FirstOrDefault(v => v.ContentId == Kit.Id(id));

        static object StateOf(VendoItem v) =>
            KitDll.GetType("TubeKit.Backend.VendoBackend")?.GetMethod("StateOf", InnerStatic)?.Invoke(null, new object[] { v });

        static bool Done(VendoItem v) => v.Icon != null || v.IconState.StartsWith("could not");

        public static IEnumerator Run(SelfTestRun run)
        {
            // TubeKit's detail lines in the log at info level, for the times of each picture's steps
            var verbose = KitDll.GetType("TubeKit.Backend.KitLog")?.GetField("Verbose", InnerStatic);
            bool wasVerbose = verbose != null && (bool)verbose.GetValue(null);
            verbose?.SetValue(null, true);
            yield return Kit.LoadRange(run, _ => { });

            // the pictures drawn ahead of time after the level loaded, and the frames meanwhile
            run.Stage("the pictures drawn ahead of time", 240f);
            {
                float t0 = Time.realtimeSinceStartup, worst = 0f;
                int frames = 0, over = 0;
                int drawn0 = Icons?.GetField("DrawnAhead", InnerStatic)?.GetValue(null) is int c0 ? c0 : 0;
                while (Time.realtimeSinceStartup - t0 < 180f)
                {
                    yield return null;
                    frames++;
                    float dt = Time.unscaledDeltaTime;
                    worst = Mathf.Max(worst, dt);
                    if (dt > 0.05f) over++;
                    // the drawing starts a few seconds after the level loaded: wait that long, then until nothing is pending
                    if (Time.realtimeSinceStartup - t0 > 5f && (!CanTell || !Pending())) break;
                }
                int drawn = (Icons?.GetField("DrawnAhead", InnerStatic)?.GetValue(null) is int c1 ? c1 : 0) - drawn0;
                run.Log($"vendolag: ahead of time: {drawn} picture(s) drawn in {Time.realtimeSinceStartup - t0:F1} s, longest frame {worst * 1000f:F1} ms, {over} of {frames} frames over 50 ms" +
                        (CanTell ? "" : " (this TubeKit build draws nothing ahead of time, a fixed 5 s wait)"));
            }

            run.Stage("the VendO's first and second showings", 600f);
            var spawner = UnityEngine.Object.FindObjectsByType<VendoSpawner>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(s => s != null && s.VendOS != null && s.VendOS.Vendo != null);
            var ahead = Listed(Ahead);
            var now = Listed(Now);
            var gDef = Kit.Def(Kit.G17);
            var aDef = Kit.Def(Ahead);
            var nDef = Kit.Def(Now);
            var oDef = Kit.Def(Other);
            if (!run.Check("the VendO and the items are there", spawner != null && ahead != null && now != null && gDef != null && aDef != null && nDef != null && oDef != null,
                           $"VendO {spawner != null}, {Ahead} {ahead != null}/{aDef != null}, {Now} {now != null}/{nDef != null}, {Kit.G17} {gDef != null}, {Other} {oDef != null}"))
            {
                verbose?.SetValue(null, wasVerbose);
                yield break;
            }
            run.Log($"vendolag: {Ahead}'s picture before its first showing: {ahead.IconState}");

            // the drawn-now item's picture taken away, as at a start that finds no kept picture
            {
                var state = StateOf(now);
                var cachePath = Icons?.GetMethod("CachePath", InnerStatic);
                var load = Icons?.GetMethod("Load", InnerStatic);
                var setIcon = typeof(VendoItem).GetProperty("Icon")?.GetSetMethod(true);
                string why = null;
                try
                {
                    string path = (string)cachePath.Invoke(null, new[] { state, now.Definition.Icon });
                    if (File.Exists(path)) File.Delete(path);
                    setIcon.Invoke(now, new object[] { null });
                    load.Invoke(null, new[] { state });
                }
                catch (Exception e) { why = (e.InnerException ?? e).GetType().Name + ": " + (e.InnerException ?? e).Message; }
                run.Check(Now + ": its picture is taken away, so its first showing draws it", why == null && now.Icon == null && now.IconState.StartsWith("not drawn yet"),
                          why ?? now.IconState);
            }

            float g1 = 0f, g2 = 0f, a1 = 0f, a2 = 0f, n1 = 0f, n2 = 0f;
            yield return Measure(run, "control " + Kit.G17 + ", first showing", spawner, gDef, null, x => g1 = x);
            yield return Measure(run, "drawn ahead " + Ahead + ", first showing", spawner, aDef, ahead, x => a1 = x);
            run.Log($"vendolag: {Ahead}'s picture: {ahead.IconState}; {Timing(ahead)}");
            yield return Measure(run, "drawn now " + Now + ", first showing", spawner, nDef, now, x => n1 = x);
            run.Log($"vendolag: {Now}'s picture: {now.IconState}; {Timing(now)}");
            yield return Measure(run, Other + " between", spawner, oDef, null, x => { });
            yield return Measure(run, "control " + Kit.G17 + ", second showing", spawner, gDef, null, x => g2 = x);
            yield return Measure(run, "drawn ahead " + Ahead + ", second showing", spawner, aDef, ahead, x => a2 = x);
            yield return Measure(run, "drawn now " + Now + ", second showing", spawner, nDef, now, x => n2 = x);

            float limit = Mathf.Min(Most, Mathf.Max(30f, 3f * g1));
            run.Log($"vendolag: longest frame in ms: control first {g1:F1}, second {g2:F1}; drawn ahead first {a1:F1}, second {a2:F1}; drawn now first {n1:F1}, second {n2:F1}; the drawn-ahead limit {limit:F1}, the drawn-now limit {Most:F0}");
            run.Check($"{Ahead} (drawn ahead): its first showing's longest frame is at most {limit:F0} ms (3 times the control's, 30 to 50 ms)", a1 > 0f && a1 <= limit,
                      $"{a1:F1} ms, the control {g1:F1} ms");
            run.Check($"{Now} (drawn when shown): its first showing's longest frame is at most {Most:F0} ms", n1 > 0f && n1 <= Most,
                      $"{n1:F1} ms, the control {g1:F1} ms; {Timing(now)}");
            run.Check($"{Ahead} and {Now}: the item page shows each one's own picture", ahead.Icon != null && now.Icon != null && PageShows(spawner, nDef, now),
                      $"{ahead.IconState}; {now.IconState}");
            verbose?.SetValue(null, wasVerbose);
        }

        /// <summary>
        /// the item's page opened, as the player's press opens it, after 20 quiet frames. done gets the longest frame in
        /// ms from the showing until the item's picture is done and nothing more is drawn (at least 30 frames)
        /// </summary>
        static IEnumerator Measure(SelfTestRun run, string label, VendoSpawner spawner, ItemDef def, VendoItem item, Action<float> done)
        {
            float calm = 0f;
            for (int i = 0; i < 20; i++) { yield return null; calm = Mathf.Max(calm, Time.unscaledDeltaTime); }
            string why = Show(spawner, def);
            float worst = 0f, t0 = Time.realtimeSinceStartup;
            int frames = 0;
            // the showing's own work ends this frame: the next frame's unscaledDeltaTime holds it
            while (true)
            {
                yield return null;
                frames++;
                worst = Mathf.Max(worst, Time.unscaledDeltaTime);
                bool settled = item == null || (Done(item) && !Pending());
                if (frames >= 30 && settled) break;
                if (Time.realtimeSinceStartup - t0 > 120f) { why = (why != null ? why + "; " : "") + "the picture was not done in 120 s"; break; }
            }
            float ms = worst * 1000f;
            run.Log($"vendolag: {label}: longest frame {ms:F1} ms over {frames} frames (the 20 frames before: longest {calm * 1000f:F1} ms){(why != null ? " (" + why + ")" : "")}");
            done(ms);
        }

        /// <summary>the item's page in the VendO: GoToItem, else the app state the player's press makes. Null, or what failed</summary>
        static string Show(VendoSpawner spawner, ItemDef def)
        {
            try { spawner.GoToItem(def); return null; }
            catch (Exception e)
            {
                string why = e.GetType().Name + ": " + e.Message;
                try
                {
                    def.TryGetProperty<ItemSpawnerDef>(out var sp);
                    spawner.VendOS.NavigateAppState(spawner, new VendoSpawner.ArmoryAppState(null, sp));
                    return null;
                }
                catch (Exception e2) { return why + "; " + e2.GetType().Name + ": " + e2.Message; }
            }
        }

        /// <summary>the active item page shows the item and its picture</summary>
        static bool PageShows(VendoSpawner spawner, ItemDef def, VendoItem item)
        {
            var page = UnityEngine.Object.FindObjectsByType<Page>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(p => p != null && p.isActiveAndEnabled && p.Item == def);
            var img = page != null ? typeof(Page).GetField("_image", Inner)?.GetValue(page) as UnityEngine.UI.Image : null;
            return img != null && img.sprite != null && img.sprite == item.Icon;
        }
    }
}
