// The self-test's view of the wrist menu. On the desktop the head and hands do not move, so the menu never opens by
// itself: the test-only hold (a Harmony prefix on WristMenuManager.Update, put in only while a suite asks, and never in
// the players' build) skips the game's frame for the live menu and shows the open menu at full scale, 0.45 m in front of
// the head camera and facing it. It lets go at the next stage and at the end of the suite, and the game's own logic is
// back.
//
// Tabs, entries, and rows are pressed as the player does: through ReactiveButton's own pointer click with a made-up
// pointer event (RETUBED limits UI input to the headset's controllers while a headset is active), and the fields through
// their own sliders, so the field's own change event writes the entry. Rows are found through TubeKit's own record
// (the views of WristMenus), so a field that did not follow its entry shows.
//
// Game members used (v200596): WristMenuManager (Update, private wristMenuOpen and wristMenuClosed),
// WristMenuStateHandler.CurrentState, SharedUI.ReactiveButton.OnPointerClick.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.SharedUI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using Handler = Footlong.WristMenuStateHandler;

namespace TubeKit.Backend
{
    internal static class SelfTestWrist
    {
        internal const string HoldHarmonyId = TubeKitInfo.Guid + "/wrist-hold";
        const float Distance = 0.45f;

#if !RELEASE
        static HarmonyLib.Harmony hold;
        static WristMenuManager held;
        static GameObject heldOpen, heldClosed;
        static Transform heldCenter;
        static Vector3 eye, eyeForward, eyeUp;
#endif

        /// <summary>the eye point and the menu's center of the hold, for a picture; false when nothing is held</summary>
        internal static bool Pose(out Vector3 from, out Vector3 center)
        {
#if !RELEASE
            from = eye;
            center = heldCenter != null ? CenterOf(heldCenter) : eye + eyeForward * Distance;
            return held != null;
#else
            from = center = Vector3.zero;
            return false;
#endif
        }

        static Vector3 CenterOf(Transform t)
        {
            if (t is RectTransform rt) return rt.TransformPoint(rt.rect.center);
            return t.position;
        }

        /// <summary>holds the live wrist menu open in front of the head camera. Null when held, else why not</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string Hold()
        {
#if RELEASE
            return "the wrist menu hold is not in the players' build";
#else
            var h = WristMenus.LiveHandler();
            if (h == null) return "this scene has no wrist menu";
            var m = WristMenus.ManagerOf(h);
            if (m == null) return "the wrist menu has no manager";
            var cam = SelfTestGame.HeadCamera();
            if (cam == null) return "there is no head camera";
            if (hold == null)
            {
                hold = new HarmonyLib.Harmony(HoldHarmonyId);
                hold.Patch(typeof(WristMenuManager).GetMethod("Update", BindingFlags.NonPublic | BindingFlags.Instance),
                           prefix: new HarmonyLib.HarmonyMethod(typeof(SelfTestWrist), nameof(BeforeUpdate)));
            }
            held = m;
            heldOpen = WristMenus.ManagerOpen.GetValue(m) as GameObject;
            heldClosed = typeof(WristMenuManager).GetField("wristMenuClosed", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(m) as GameObject;
            heldCenter = h.transform;
            eye = cam.transform.position;
            eyeForward = cam.transform.forward;
            eyeUp = cam.transform.up;
            if (heldOpen == null) { Release(); return "the wrist menu has no open menu"; }
            Apply();
            return null;
#endif
        }

#if !RELEASE
        static bool BeforeUpdate(WristMenuManager __instance)
        {
            if (held == null || __instance != held) return true;
            try { Apply(); }
            catch (Exception e) { KitLog.WarningOnce("wrist-hold", "the self-test's wrist menu hold failed: " + e.Message); }
            return false;
        }

        /// <summary>the open menu, at full scale, its canvas facing the eye, its panel's center 0.45 m in front of it</summary>
        static void Apply()
        {
            if (heldOpen == null) return;
            if (!heldOpen.activeSelf) heldOpen.SetActive(true);
            if (heldClosed != null && heldClosed.activeSelf) heldClosed.SetActive(false);
            var t = heldOpen.transform;
            t.localScale = Vector3.one;
            var canvas = heldOpen.GetComponentInChildren<Canvas>(true);
            Quaternion want = Quaternion.LookRotation(eyeForward, eyeUp);
            if (canvas != null)
            {
                var rootToCanvas = Quaternion.Inverse(t.rotation) * canvas.transform.rotation;
                t.rotation = want * Quaternion.Inverse(rootToCanvas);
            }
            else t.rotation = want;
            var center = heldCenter != null ? CenterOf(heldCenter) : t.position;
            t.position += eye + eyeForward * Distance - center;
        }
#endif

        /// <summary>lets go of the menu: the game's own logic is back</summary>
        internal static void Release()
        {
#if !RELEASE
            held = null;
            heldOpen = heldClosed = null;
            heldCenter = null;
#endif
        }

        /// <summary>the suite's end: the hold lets go and comes out, the place is the real one again</summary>
        internal static void EndOfSuite()
        {
            Release();
#if !RELEASE
            if (hold != null) { try { hold.UnpatchSelf(); } catch (Exception) { } hold = null; }
#endif
            if (Places.Override.HasValue) SetPlace(null);
        }

        internal static bool Holding
        {
#if !RELEASE
            get => held != null;
#else
            get => false;
#endif
        }

        /// <summary>the self-test's place: TubeKit's rows and wrist buttons read the scene as this place (null: the real one)</summary>
        internal static void SetPlace(int? place)
        {
            Places.Override = place;
            SettingsHub.RefreshNow(null);
            WristButtonHub.UpdateAll();
            WristMenus.RequestRefresh();
        }

        // ---- presses, as the player's

        static void Click(ReactiveButton b)
        {
            b.OnPointerClick(new PointerEventData(EventSystem.current));
        }

        static string Label(Component c) => c != null ? c.GetComponentInChildren<TMP_Text>(true)?.text : null;

        static WristMenus.Screen Live(out string why)
        {
            why = null;
            var h = WristMenus.LiveHandler();
            if (h == null) { why = "this scene has no wrist menu"; return null; }
            var s = WristMenus.ScreenOf(h);
            if (s == null) why = "the live wrist menu has no RETUBED tab (it did not start yet, or TubeKit could not build it)";
            return s;
        }

        /// <summary>the text on the tab of the live menu's current state, or null</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string CurrentTab()
        {
            var h = WristMenus.LiveHandler();
            if (h == null) return null;
            int state = (int)h.CurrentState;
            foreach (var b in WristMenus.TabsOf(h))
                if (Convert.ToInt32(typeof(WristMenuStateButton).GetField("_wristMenuState", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(b)) == state)
                    return Label(b);
            return null;
        }

        /// <summary>presses a tab of the live menu by its text. Null when pressed</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string PressTab(string name)
        {
            var h = WristMenus.LiveHandler();
            if (h == null) return "this scene has no wrist menu";
            var names = new List<string>();
            foreach (var b in WristMenus.TabsOf(h))
            {
                string text = Label(b);
                names.Add((text ?? b.name) + (b.gameObject.activeInHierarchy ? "" : " (not shown)"));
                if (!string.Equals(text, name, StringComparison.OrdinalIgnoreCase) || !b.gameObject.activeInHierarchy) continue;
                var rb = b.GetComponent<ReactiveButton>();
                if (rb == null) return $"the tab {name} has no button";
                Click(rb);
                return null;
            }
            return $"the wrist menu shows no tab {name} (its tabs: {string.Join(", ", names.ToArray())})";
        }

        /// <summary>presses a control of the RETUBED page that is shown and shows this text: an entry, Back, Previous, Next</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string PressControl(string text)
        {
            var s = Live(out var why);
            if (s == null) return why;
            if (!s.Page.gameObject.activeInHierarchy) return "the RETUBED page is not shown";
            foreach (var b in s.Page.GetComponentsInChildren<ReactiveButton>(false))
            {
                if (!string.Equals(Label(b), text, StringComparison.OrdinalIgnoreCase)) continue;
                if (SelfTestSettings.LooksDimmed(b)) return $"the control {text} is dimmed";
                Click(b);
                return null;
            }
            return $"the RETUBED page shows no control {text}";
        }

        /// <summary>the texts of the list's entries on the screen shown, in order (empty when the list is not shown)</summary>
        internal static List<string> ListShown()
        {
            var list = new List<string>();
            var s = Live(out _);
            if (s == null || !s.List.activeInHierarchy) return list;
            foreach (Transform t in s.List.transform)
                if (t.gameObject.activeSelf && t.name.StartsWith("TubeKit_Entry", StringComparison.Ordinal)) list.Add(Label(t));
            return list;
        }

        /// <summary>opens the RETUBED tab of the live menu and its list (Back from a page). Steps a frame at a time</summary>
        static IEnumerator ToList(WristMenus.Screen s, Action<string> fail)
        {
            if ((int)s.Handler.CurrentState != s.State)
            {
                string why = PressTab(WristMenuRules.TabText);
                if (why != null) { fail(why); yield break; }
                yield return new WaitForSecondsRealtime(0.4f);   // the page's slide
            }
            if (s.Current != null)
            {
                string why = PressControl(WristMenuRules.Back);
                if (why != null) { fail(why); yield break; }
                yield return null;
            }
        }

        /// <summary>pages the list to an entry: Previous and Next, pressed as the player does</summary>
        static IEnumerator PageTo(WristMenus.Screen s, object entry, Action<string> fail)
        {
            for (int guard = 0; guard < 50; guard++)
            {
                int i = s.Shown.IndexOf(entry);
                if (i < 0) { fail("the RETUBED list has no such entry"); yield break; }
                int want = WristMenuRules.ScreenOf(i);
                if (want == s.ListScreen) yield break;
                string why = PressControl(want > s.ListScreen ? WristMenuRules.Next : WristMenuRules.Previous);
                if (why != null) { fail(why); yield break; }
                yield return null;
            }
            fail("paging did not reach the entry");
        }

        /// <summary>holds the menu open if it is not, and waits until its RETUBED page is built</summary>
        internal static IEnumerator Open(float seconds, Action<string> done, Func<bool> stop)
        {
            float end = Time.realtimeSinceStartup + seconds;
            string why = null;
            while (true)
            {
                if (stop()) yield break;
                why = Holding ? null : Hold();
                if (why == null && Live(out why) != null) break;
                if (Time.realtimeSinceStartup > end) { done(why); yield break; }
                yield return null;
            }
            yield return null;
            yield return null;
            done(null);
        }

        /// <summary>opens a settings page on the wrist as the player does: the RETUBED tab, paging, the page's entry</summary>
        internal static IEnumerator OpenPage(SettingsPage page, float seconds, Action<string> done, Func<bool> stop)
        {
            string fail = null;
            yield return Open(seconds, w => fail = w, stop);
            if (fail != null) { done(fail); yield break; }
            var s = Live(out fail);
            if (s == null) { done(fail); yield break; }
            yield return ToList(s, w => fail = w);
            if (fail != null) { done(fail); yield break; }
            if (!s.Views.TryGetValue(page, out var v) || v.Hidden) { done($"the wrist menu has no entry for the page {page.Title}"); yield break; }
            yield return PageTo(s, page, w => fail = w);
            if (fail != null) { done(fail); yield break; }
            fail = PressControl(page.Title);
            if (fail != null) { done(fail); yield break; }
            yield return null;
            yield return null;
            done(s.Current == v ? null : $"the RETUBED page shows {(s.Current != null ? s.Current.Page.Title : "its list")}, not {page.Title}");
        }

        /// <summary>presses a mod's wrist button as the player does. done gets null when its action worked, else why</summary>
        internal static IEnumerator PressButton(WristButton b, float seconds, Action<string> done, Func<bool> stop)
        {
            string fail = null;
            yield return Open(seconds, w => fail = w, stop);
            if (fail != null) { done(fail); yield break; }
            var s = Live(out fail);
            if (s == null) { done(fail); yield break; }
            yield return ToList(s, w => fail = w);
            if (fail != null) { done(fail); yield break; }
            if (!s.Shown.Contains(b)) { done($"the RETUBED list does not show the button here ({b.Status})"); yield break; }
            yield return PageTo(s, b, w => fail = w);
            if (fail != null) { done(fail); yield break; }
            int before = b.Presses;
            WristButtonHub.PressFromSelfTest = true;
            try { fail = PressControl(b.Definition.Name); }
            finally { WristButtonHub.PressFromSelfTest = false; }
            if (fail != null) { done(fail); yield break; }
            yield return null;
            var press = WristButtonHub.LastPress(b);
            done(b.Presses != before + 1 || press == null ? "the press did not reach the button" : press.Outcome);
        }

        // ---- rows

        /// <summary>the row's field on the live menu, on the screen shown (Next and Previous pressed to reach it)</summary>
        static TubeKitWristRow RowOf(SettingsRow row, out string why)
        {
            why = null;
            if (row == null) { why = "no row"; return null; }
            var s = Live(out why);
            if (s == null) return null;
            if (!s.Views.TryGetValue(row.Page, out var v) || s.Current != v)
            {
                why = $"the wrist menu does not show the page {row.Page.Title}: open it first with OpenWristSettings";
                return null;
            }
            var w = v.Rows.Find(x => x != null && x.Row == row);
            if (w == null) { why = $"the wrist menu has no field for the row \"{row.Label}\""; return null; }
            if (!w.ShownNow) { why = $"the row \"{row.Label}\" is hidden for now"; return null; }
            for (int guard = 0; guard < 50 && !w.gameObject.activeInHierarchy; guard++)
            {
                int i = v.Rows.IndexOf(w), firstOn = v.Rows.FindIndex(x => x != null && x.gameObject.activeSelf);
                string err = PressControl(i > firstOn ? WristMenuRules.Next : WristMenuRules.Previous);
                if (err != null) { why = err; return null; }
            }
            if (!w.gameObject.activeInHierarchy) why = $"the row \"{row.Label}\" is not shown";
            return w.gameObject.activeInHierarchy ? w : null;
        }

        internal static string Shown(SettingsRow row, out string why)
        {
            var w = RowOf(row, out why);
            if (w == null) return null;
            var t = w.Shown();
            if (t == null) why = $"the field of the row \"{row.Label}\" shows no text";
            return t;
        }

        internal static bool? Dimmed(SettingsRow row, out string why)
        {
            var w = RowOf(row, out why);
            return w == null ? (bool?)null : SelfTestSettings.LooksDimmed(w);
        }

        internal static string Set(SettingsRow row, string shown)
        {
            var w = RowOf(row, out var why);
            if (w == null) return why;
            if (SelfTestSettings.LooksDimmed(w)) return $"the row \"{row.Label}\" is dimmed";
            var options = SelfTestSettings.Options(row);
            int index = options.IndexOf(shown);
            if (index < 0) return $"the row \"{row.Label}\" has no value shown as \"{shown}\" ({string.Join(", ", options.ToArray())})";
            return w.SetIndex(index);
        }

        internal static string Press(SettingsRow row)
        {
            var w = RowOf(row, out var why);
            if (w == null) return why;
            if (SelfTestSettings.LooksDimmed(w)) return $"the row \"{row.Label}\" is dimmed";
            if (w.Kind == WristField.Button) return w.SetIndex(0);
            if (row.Look == RowLook.Toggle) return w.SetIndex(w.FieldIndex() == 1 ? 0 : 1);
            return $"the row \"{row.Label}\" takes no press";
        }

        // ---- pictures

        /// <summary>the pixels in a UI element's projected rect on a picture, counted by a rule (null: those that stand out
        /// from the rect's median brightness by more than 64 of 255). -1 when the rect is off the picture</summary>
        internal static int Count(Color32[] px, int w, int h, Matrix4x4 viewProj, Component area, Func<Color32, bool> rule, out string where)
        {
            where = "";
            var rt = area != null ? area.transform as RectTransform : null;
            if (px == null || rt == null) { where = px == null ? "no picture" : "the area is not a UI element"; return -1; }
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            foreach (var p in c)
            {
                var clip = viewProj * new Vector4(p.x, p.y, p.z, 1f);
                if (clip.w <= 1e-5f) { where = "behind the camera"; return -1; }
                float sx = (clip.x / clip.w * 0.5f + 0.5f) * w, sy = (clip.y / clip.w * 0.5f + 0.5f) * h;
                x0 = Mathf.Min(x0, sx); y0 = Mathf.Min(y0, sy); x1 = Mathf.Max(x1, sx); y1 = Mathf.Max(y1, sy);
            }
            int ix0 = Mathf.Clamp(Mathf.FloorToInt(x0), 0, w), ix1 = Mathf.Clamp(Mathf.CeilToInt(x1), 0, w);
            int iy0 = Mathf.Clamp(Mathf.FloorToInt(y0), 0, h), iy1 = Mathf.Clamp(Mathf.CeilToInt(y1), 0, h);
            where = $"x {ix0}..{ix1}, y {iy0}..{iy1} of {w} x {h}";
            if (ix1 <= ix0 || iy1 <= iy0) return -1;
            if (rule == null)
            {
                var lum = new List<float>((ix1 - ix0) * (iy1 - iy0));
                for (int y = iy0; y < iy1; y++)
                    for (int x = ix0; x < ix1; x++) lum.Add(Luma(px[y * w + x]));
                var sorted = new List<float>(lum);
                sorted.Sort();
                float median = sorted[sorted.Count / 2];
                int n = 0;
                foreach (var l in lum) if (Mathf.Abs(l - median) > 64f) n++;
                return n;
            }
            int count = 0;
            for (int y = iy0; y < iy1; y++)
                for (int x = ix0; x < ix1; x++)
                    if (rule(px[y * w + x])) count++;
            return count;
        }

        static float Luma(Color32 q) => 0.2126f * q.r + 0.7152f * q.g + 0.0722f * q.b;
    }
}
