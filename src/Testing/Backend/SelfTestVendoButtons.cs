// The self-test's view of the mods' buttons on the VendO's main page.
//
// The VendO used is the scene's main one: one with a main page that takes mod buttons, the one switched on first (the
// Hub's main VendO is off while the onboarding one shows). It is switched on when a parent is off, as the player's
// arrival does, and taken to its main page. A press scrolls the page to the button, as a player's scroll does, and
// clicks the button's own Button component, so the game's launcher, its home check, and TubeKit's catch of the press all
// run as for the player.
//
// Game side (v200596): Footlong.VendOS.VendOS (AllApps, CurrentApp, NavigateHome, AppName of its apps), the main page's
// ScrollRect and its content. The rest through the Vendo module's own record (VendoHome).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.UI;
using VendOSApp = Footlong.VendOS.VendOS;

namespace TubeKit.Backend
{
    internal static class SelfTestVendoButtons
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        static VendOSApp Main()
        {
            VendOSApp best = null;
            int bestScore = -1;
            foreach (var v in UnityEngine.Object.FindObjectsByType<VendOSApp>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (v == null || !v.gameObject.scene.IsValid() || !v.gameObject.scene.isLoaded) continue;
                var names = new List<string>();
                for (var t = v.transform; t != null; t = t.parent) names.Add(t.name);
                if (VendoHomeRules.IsOnboarding(names) && !VendoHomeRules.OnOnboardingVendo) continue;
                int s = 0;
                if (VendoHome.ScreenFor(v) != null) s += 4;
                if (v.gameObject.activeInHierarchy) s += 2;
                if (v.CurrentApp != null) s += 1;
                if (s > bestScore) { best = v; bestScore = s; }
            }
            return best;
        }

        /// <summary>the main VendO switched on, started, and at its main page. done gets it, or null and why not</summary>
        internal static IEnumerator Ready(float seconds, Action<VendOSApp, string> done, Func<bool> stop)
        {
            float end = Time.realtimeSinceStartup + seconds;
            string problem = VendoHome.Problem();
            if (problem != null) { done(null, problem); yield break; }
            VendOSApp v = null;
            while (v == null)
            {
                if (stop()) yield break;
                v = Main();
                if (v != null) break;
                if (Time.realtimeSinceStartup > end) { done(null, "no VendO with a main page in this scene"); yield break; }
                yield return null;
            }
            for (var up = v.transform; up != null; up = up.parent)
                if (!up.gameObject.activeSelf) up.gameObject.SetActive(true);
            while (v != null && (v.AllApps.Count == 0 || v.CurrentApp == null || VendoHome.ScreenFor(v) == null))
            {
                if (stop()) yield break;
                if (Time.realtimeSinceStartup > end) { done(null, "the VendO did not start"); yield break; }
                yield return null;
            }
            if (v == null) { done(null, "the VendO is gone"); yield break; }
            try { v.NavigateHome(); } catch (Exception e) { done(null, "the VendO did not go to its main page (" + e.Message + ")"); yield break; }
            yield return null;
            yield return null;
            done(v, null);
        }

        /// <summary>
        /// presses the button as the player does. done gets null and the detail when the VendO did what the press asked,
        /// else why not
        /// </summary>
        internal static IEnumerator Press(VendoButton button, float seconds, Action<string, string> done, Func<bool> stop)
        {
            float end = Time.realtimeSinceStartup + seconds;
            VendOSApp v = null;
            string why = null;
            yield return Ready(seconds, (x, w) => { v = x; why = w; }, stop);
            if (stop()) yield break;
            if (v == null) { done(why ?? "no VendO", null); yield break; }
            var l = VendoHome.LauncherFor(button, v);
            if (l == null) { done("the button is not on the VendO: " + VendoHome.WhyNotOn(button, v), null); yield break; }
            if (!l.gameObject.activeInHierarchy) { done("the button is hidden (" + button.Status.State + ": " + button.Status.Reason + ")", null); yield break; }
            string scrolled = null;
            try { scrolled = ScrollTo((RectTransform)l.transform); } catch (Exception e) { scrolled = "not scrolled (" + e.Message + ")"; }
            yield return null;
            var before = VendoHome.LastPress(button);
            int presses = button.Presses;
            VendoHome.PressFromSelfTest = true;
            try { l.GetComponent<Button>().onClick.Invoke(); }
            catch (Exception e) { done("the click failed: " + e.GetType().Name + ": " + e.Message, null); yield break; }
            finally { VendoHome.PressFromSelfTest = false; }
            var press = VendoHome.LastPress(button);
            if (button.Presses == presses || press == null || press == before)
            {
                done("the click did not reach the button's action (the VendO shows " + (v.CurrentApp != null ? v.CurrentApp.AppName : "none") + ")", null);
                yield break;
            }
            while (!press.Finished)
            {
                if (stop()) yield break;
                if (Time.realtimeSinceStartup > end) { done("the press did not finish in time", null); yield break; }
                yield return null;
            }
            yield return null;
            yield return null;
            if (press.Outcome != null) { done(press.Outcome, null); yield break; }
            string check = VendoHome.Check(press);
            done(check, $"it {button.Definition.Press.Describe()}, {scrolled}, {press.Place} VendO");
        }

        /// <summary>scrolls the main page so the button shows whole. Returns what it did, for the check's detail</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static string ScrollTo(RectTransform cell)
        {
            var sr = cell.GetComponentInParent<ScrollRect>();
            if (sr == null || sr.content == null) return "on a page that does not scroll";
            var content = sr.content;
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            var view = sr.viewport != null ? sr.viewport : (RectTransform)sr.transform;
            var corners = new Vector3[4];
            cell.GetWorldCorners(corners);
            float top = content.rect.yMax - content.InverseTransformPoint(corners[1]).y;
            float height = cell.rect.height;
            float to = VendoHomeRules.ScrollToShow(content.rect.height, view.rect.height, top, height, sr.verticalNormalizedPosition);
            sr.StopMovement();
            sr.verticalNormalizedPosition = to;
            bool shown = VendoHomeRules.InView(content.rect.height, view.rect.height, top, height, to);
            return $"page scrolled to {to:F2} of {content.rect.height:F0} / {view.rect.height:F0}{(shown ? "" : ", still not in view")}";
        }

        /// <summary>null when the main VendO shows the button now, else why not</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string Shown(VendoButton button)
        {
            var v = Main();
            if (v == null) return "no VendO with a main page in this scene";
            var l = VendoHome.LauncherFor(button, v);
            if (l == null) return "the button is not on the VendO: " + VendoHome.WhyNotOn(button, v);
            if (!l.gameObject.activeSelf) return "the button is hidden (" + button.Status.State + ": " + button.Status.Reason + ")";
            return null;
        }

        /// <summary>the app name the main VendO shows now, or null</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string CurrentApp()
        {
            var v = Main();
            return v != null && v.CurrentApp != null ? v.CurrentApp.AppName : null;
        }
    }
}
