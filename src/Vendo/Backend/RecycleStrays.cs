// The RecyclR's guard for built items it cannot read: no mod item is ever left in the chute.
//
// The game's RecyclR (VendOS\RecyclR\RecyclR.cs, UpdateItems) takes an object in its chute only when the object has a
// save component whose definition the content tables hold. It pays the definition's price by its own rule, or, with no
// price, counts the object as not recyclable and destroys it for nothing. An object it cannot read is skipped and stays
// in the chute. A built item a VendO item made has a save component that names its definition while the VendO lists it
// (BuiltRoots.cs), so the game's own rule handles it. A built item without one (made by a mod's own code, or of a VendO
// item taken out of the VendO since) would stay: that is a stray.
//
//  scan     a postfix on UpdateItems: the strays among the scanned objects (TubeKit's own item on them, not held or worn,
//           no save component or one whose definition is not in the tables) are kept for this RecyclR, counted with the
//           game's not-recyclable items on its screen in the game's own words, and its Recycle button is on
//  recycle  a prefix on DoRecycle: each stray still there is let go of and destroyed, for nothing, as the game destroys its
//           unpriced items. The game's recycle sound plays when the game has nothing of its own to destroy
// A game object is never a stray, so nothing changes for the game's items. A miss in the game's members turns this guard
// off with one log line, and the RecyclR works as the game's.
//
// Game side (v200596): RecyclR (UpdateItems(List<VirtualRigidbody[]>), DoRecycle, _bodiesToDestroy, _contentsText,
// _recycleButton, _recycleText, _recycleSound, _soundsTransform), CompoundBodyUtility.IsPlayerWearingOrHoldingObject,
// SerializableObjectRoot.ItemDef, Audio.PlaySound(EventReference, Transform).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using Footlong;
using Footlong.Serialization;
using Footlong.VendOS.RecyclR;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TubeKit.Backend
{
    internal static class RecycleStrays
    {
        internal static Feature Status = new Feature("Vendo.RecycleStrays", FeatureState.NotImplemented, TubeFeatures.NotYet);
        /// <summary>for the tests: strays seen at the last scan, and strays destroyed in this session</summary>
        internal static int LastSeen, Destroyed;

        /// <summary>the game's words for the not-recyclable line (RecyclR.UpdateItems)</summary>
        internal const string NotRecyclable = " items not recyclable.", WillBeDestroyed = "<b>Non-recyclable items will be destroyed!</b>";
        static readonly Regex countLine = new Regex(@"(\d+) items not recyclable\.");

        static FieldInfo bodies, contents, button, buttonText, sound, soundAt;
        static readonly ConditionalWeakTable<RecyclR, List<GameObject>> strays = new ConditionalWeakTable<RecyclR, List<GameObject>>();

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Boot()
        {
            var h = new Harmony(TubeKitInfo.Guid + "/Vendo.RecycleStrays");
            try
            {
                var t = typeof(RecyclR);
                var update = AccessTools.Method(t, "UpdateItems", new[] { typeof(List<VirtualRigidbody[]>) });
                var recycle = AccessTools.Method(t, nameof(RecyclR.DoRecycle), Type.EmptyTypes);
                if (update == null) throw new MissingMethodException("RecyclR", "UpdateItems");
                if (recycle == null) throw new MissingMethodException("RecyclR", "DoRecycle");
                bodies = Need(t, "_bodiesToDestroy");
                contents = Need(t, "_contentsText");
                button = Need(t, "_recycleButton");
                buttonText = Need(t, "_recycleText");
                sound = AccessTools.Field(t, "_recycleSound");
                soundAt = AccessTools.Field(t, "_soundsTransform");
                h.Patch(update, postfix: new HarmonyMethod(typeof(RecycleStrays), nameof(AfterUpdate)));
                h.Patch(recycle, prefix: new HarmonyMethod(typeof(RecycleStrays), nameof(BeforeRecycle)));
                Status.SetAvailable();
            }
            catch (Exception e)
            {
                try { h.UnpatchSelf(); } catch (Exception) { }
                var inner = e is TargetInvocationException && e.InnerException != null ? e.InnerException : e;
                Status.SetUnavailable("this game build is not as TubeKit knows it (" + inner.GetType().Name + ": " + inner.Message + ")");
                KitLog.Warning("Vendo.RecycleStrays is off: " + Status.Reason + ". A mod item the RecyclR cannot read stays in its chute.");
            }
        }

        static FieldInfo Need(Type t, string name) => AccessTools.Field(t, name) ?? throw new MissingFieldException(t.Name, name);

        // ------------------------------------------------------------------------------------------------ which objects
        /// <summary>
        /// true for a built item the game's RecyclR skips: TubeKit's own item, not held or worn, with no save component
        /// or one whose definition the content tables do not hold
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool IsStray(GameObject go)
        {
            if (go == null || go.GetComponent<TubeKitItem>() == null) return false;
            if (CompoundBodyUtility.IsPlayerWearingOrHoldingObject(go)) return false;
            var root = go.GetComponent<SerializableObjectRoot>();
            if (root == null) return true;
            string id;
            try { id = root.ItemDef.RefId; } catch (Exception) { id = null; }
            return string.IsNullOrEmpty(id) || !SaveGuards.Known(id);
        }

        /// <summary>the strays of the RecyclR's last scan (for the tests): an empty list when it has none</summary>
        internal static List<GameObject> Of(RecyclR r) => r != null && strays.TryGetValue(r, out var l) ? new List<GameObject>(l) : new List<GameObject>();

        // ------------------------------------------------------------------------------------------------ the scan
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void AfterUpdate(RecyclR __instance, List<VirtualRigidbody[]> items)
        {
            try
            {
                var found = new List<GameObject>();
                if (items != null)
                    foreach (var group in items)
                    {
                        if (group == null) continue;
                        foreach (var b in group)
                            if (b != null && !found.Contains(b.gameObject) && IsStray(b.gameObject)) found.Add(b.gameObject);
                    }
                strays.Remove(__instance);
                LastSeen = found.Count;
                if (found.Count == 0) return;
                strays.Add(__instance, found);
                int game = bodies.GetValue(__instance) is List<VirtualRigidbody> list ? list.Count : 0;
                if (button.GetValue(__instance) is Button b2 && b2 != null) b2.interactable = true;
                if (buttonText.GetValue(__instance) is TMP_Text bt && bt != null)
                    bt.text = "Recycle [" + (game + found.Count).ToString(CultureInfo.InvariantCulture) + "] Items";
                if (contents.GetValue(__instance) is TMP_Text ct && ct != null) ct.text = WithStrays(ct.text, found.Count);
            }
            catch (Exception e) { KitLog.WarningOnce("tk-recycle-scan", "TubeKit could not count mod items in the RecyclR's chute: " + e.GetType().Name + ": " + e.Message); }
        }

        /// <summary>the RecyclR's text with the strays among its not-recyclable items, in the game's own lines</summary>
        internal static string WithStrays(string text, int count)
        {
            text = text ?? "";
            var m = countLine.Match(text);
            if (m.Success && int.TryParse(m.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int had))
                return text.Substring(0, m.Index) + (had + count).ToString(CultureInfo.InvariantCulture) + NotRecyclable + text.Substring(m.Index + m.Length);
            var sb = new StringBuilder(text);
            if (sb.Length > 0 && text[text.Length - 1] != '\n') sb.AppendLine();
            sb.AppendLine(count.ToString(CultureInfo.InvariantCulture) + NotRecyclable);
            sb.AppendLine(WillBeDestroyed);
            return sb.ToString();
        }

        // ------------------------------------------------------------------------------------------------ the recycle
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void BeforeRecycle(RecyclR __instance)
        {
            try
            {
                if (!strays.TryGetValue(__instance, out var list) || list.Count == 0) return;
                strays.Remove(__instance);
                int gone = 0;
                foreach (var go in list)
                {
                    // still a stray now: not picked up since the scan
                    if (go == null || !IsStray(go)) continue;
                    var item = go.GetComponent<TubeKitItem>();
                    if (item != null && item.State != null) item.State.Destroy(go);
                    else UnityEngine.Object.Destroy(go);
                    gone++;
                }
                Destroyed += gone;
                if (gone == 0) return;
                KitLog.Detail($"recycle: {gone} mod item(s) the RecyclR cannot read were destroyed for nothing");
                int game = bodies.GetValue(__instance) is List<VirtualRigidbody> bl ? bl.Count : 0;
                if (game == 0) Sound(__instance);
            }
            catch (Exception e) { KitLog.WarningOnce("tk-recycle-do", "TubeKit could not recycle mod items in the RecyclR's chute: " + e.GetType().Name + ": " + e.Message); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Sound(RecyclR r)
        {
            if (sound == null || soundAt == null || Singleton<Audio>.I == null) return;
            try
            {
                if (sound.GetValue(r) is FMODUnity.EventReference e && soundAt.GetValue(r) is Transform at && at != null)
                    Singleton<Audio>.I.PlaySound(e, at);
            }
            catch (Exception) { }
        }
    }
}
