// Restore guards: a saved group that names an item the game
// does not know now (a TubeKit mod or a Quest mod that was removed) loads without that item, everything else as saved,
// and nothing throws. They change nothing for a group in which every item is known and every attachment mounts.
//
//  G1  ObjectSerialization.RestoreObjects, prefix: the group is read through a copy (the game's own object is never
//      changed, so a save the game keeps in memory and writes again is as it was) with the affixments of unknown
//      objects left out, and groups of fewer than two dropped. The game's affixment step has no null check
//      (ObjectSerialization.cs 539-699): one unknown object in a gun's group threw there and ended the restore.
//  G3  the same copy leaves out a component entry with no state at all, which RestoreObjects reads without a check
//      (481-482).
//  G4  RestoreObjects, postfix: the returned array without its null entries when the group had unknown items. Its
//      callers only go through it (Player.RestoreHolding read a null first entry and stopped the player's restore).
//  G2  RoundHolder.SetRounds, prefix while the game restores: no null round. A magazine read an unknown round as an
//      empty slot and Magazine.ContentsChanged threw.
//  Rounds  a round whose mod is missing and whose base round TubeKit knows (the running mods, else its record of names,
//      SaveNames.RoundBase) loads as its base round, in the same copy: in a magazine, a chamber, or loose. One without
//      a known base is left out as above.
//  Loose parts, in the postfix: an attachment a mount of the group held when it was saved, or a magazine a well held,
//      that no mount or well took back (it is gone: a rail the gun no longer has, or the gun itself unknown), is let go
//      of the group's affixment, so it comes out loose instead of stuck to the gun without a mount.
//
// Each load that left something out is one log line naming the unknown items (a log line only),
// and is told to SaveBackups.
//
// Game side (v200596): ObjectSerialization (RestoreObjects, IsDeserializing), CompoundObjectState (Objects,
// Affixments, GridSize, ObjectState, ComponentState, SavedAffixment), ContentLoadManager (ReferencableAssetsByExtRef,
// ExtRefRemaps), RoundHolder.SetRounds, Attachment.AttachedMount, AttachmentMount's saved state (AttachedObjects,
// ObjectIndex), VirtualRigidbody (affixedBodies, Unaffix).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.Content;
using Footlong.Serialization;
using HarmonyLib;
using JArray = Newtonsoft.Json.Linq.JArray;
using JObject = Newtonsoft.Json.Linq.JObject;
using JTokenType = Newtonsoft.Json.Linq.JTokenType;
using NJValue = Newtonsoft.Json.Linq.JValue;
using UnityEngine;

namespace TubeKit.Backend
{
    internal static class SaveGuards
    {
        internal static Feature Status = new Feature("Items.RestoreGuards", FeatureState.NotImplemented, TubeFeatures.NotYet);
        internal static Feature Rounds = new Feature("Items.RestoreRounds", FeatureState.NotImplemented, TubeFeatures.NotYet);
        /// <summary>loads that left something out, attachments let loose, null rounds dropped: for the tests</summary>
        internal static int Guarded, Loosened, RoundsDropped, RoundsReplaced;
        /// <summary>the unknown content IDs of the last guarded load</summary>
        internal static List<string> LastUnknown = new List<string>();
        /// <summary>the mod rounds of the last load that came as their base rounds</summary>
        internal static List<string> LastReplaced = new List<string>();
        static FieldInfo remapsField;

        sealed class Pass
        {
            internal List<string> Unknown, Replaced;
            internal HashSet<int> Mounted, Seated;
            internal int Count;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Boot()
        {
            remapsField = typeof(ContentLoadManager).GetField("ExtRefRemaps", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            Status = Try("Items.RestoreGuards", h =>
            {
                var m = AccessTools.Method(typeof(ObjectSerialization), nameof(ObjectSerialization.RestoreObjects),
                    new[] { typeof(CompoundObjectState), typeof(Vector3), typeof(Quaternion) });
                if (m == null) throw new MissingMethodException("ObjectSerialization", "RestoreObjects");
                if (typeof(VirtualRigidbody).GetField("affixedBodies") == null) throw new MissingFieldException("VirtualRigidbody", "affixedBodies");
                h.Patch(m, prefix: new HarmonyMethod(typeof(SaveGuards), nameof(BeforeRestore)),
                        postfix: new HarmonyMethod(typeof(SaveGuards), nameof(AfterRestore)));
            });
            Rounds = Try("Items.RestoreRounds", h =>
            {
                var m = AccessTools.Method(typeof(RoundHolder), nameof(RoundHolder.SetRounds), new[] { typeof(IEnumerable<RoundData>), typeof(bool) });
                if (m == null) throw new MissingMethodException("RoundHolder", "SetRounds");
                h.Patch(m, prefix: new HarmonyMethod(typeof(SaveGuards), nameof(BeforeSetRounds)));
            });
        }

        static Feature Try(string name, Action<Harmony> apply)
        {
            var f = new Feature(name, FeatureState.Waiting);
            var h = new Harmony(TubeKitInfo.Guid + "/" + name);
            try
            {
                apply(h);
                f.SetAvailable();
            }
            catch (Exception e)
            {
                try { h.UnpatchSelf(); } catch (Exception) { }
                var inner = e is TargetInvocationException && e.InnerException != null ? e.InnerException : e;
                f.SetUnavailable("this game build is not as TubeKit knows it (" + inner.GetType().Name + ": " + inner.Message + ")");
                KitLog.Warning($"{name} is off: {f.Reason}. A save that names an item that is not installed may not load.");
                KitLog.Debug(inner.ToString());
            }
            return f;
        }

        // ------------------------------------------------------------------------------------------------ IDs
        /// <summary>true when the content ID resolves now, looked up without the game's error line for a miss</summary>
        internal static bool Known(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            var t = ContentTables.ByExtRef;
            if (t == null) return true;   // the tables cannot be read: leave the group to the game, as without TubeKit
            if (t.ContainsKey(id)) return true;
            return remapsField?.GetValue(null) is Dictionary<string, string> r && r.TryGetValue(id, out var to) && to != null && t.ContainsKey(to);
        }

        static string IdOf(CompoundObjectState.ObjectState o)
        {
            try { return o?.ItemDef.RefId; } catch (Exception) { return null; }
        }

        // ------------------------------------------------------------------------------------------------ G1 and G3
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void BeforeRestore(ref CompoundObjectState state, out Pass __state)
        {
            __state = null;
            try
            {
                // a group with a twin (its full form, made when it was saved) is loaded as that
                if (SaveForms.TryTwin(state, out var twin) && twin is CompoundObjectState fullForm) state = fullForm;
                var objects = state?.Objects;
                if (objects == null || objects.Count == 0) return;
                List<string> unknown = null, replaced = null;
                var unknownAt = new HashSet<int>();
                var baseAt = new Dictionary<int, string>();
                var rewrite = new Dictionary<string, string>(StringComparer.Ordinal);
                bool emptyComponent = false;
                HashSet<int> mounted = null, seated = null;
                for (int i = 0; i < objects.Count; i++)
                {
                    var o = objects[i];
                    if (o == null) { unknownAt.Add(i); continue; }
                    string id = IdOf(o);
                    if (!Known(id))
                    {
                        string b = BaseOf(id);
                        if (b != null) { baseAt[i] = b; (replaced = replaced ?? new List<string>()).Add(id); }
                        else
                        {
                            unknownAt.Add(i);
                            (unknown = unknown ?? new List<string>()).Add(string.IsNullOrEmpty(id) ? "(no ID)" : id);
                        }
                    }
                    if (o.Components == null) continue;
                    foreach (var c in o.Components)
                    {
                        if (c == null || (c.State == null && c.SerializedState == null)) { emptyComponent = true; continue; }
                        HeldIndices(c, "AttachedObjects", "ObjectIndex", ref mounted);
                        HeldIndices(c, null, "MagazineObjectIndex", ref seated);
                        // an unknown item inside a state (a round in a magazine or a chamber): named, and counted as left out
                        if (c.State == null) UnknownInside(c.SerializedState, ref unknown, ref replaced, rewrite);
                    }
                }
                bool nullObject = unknownAt.Count > 0 && unknownAt.Count > (unknown?.Count ?? 0);
                if (unknownAt.Count == 0 && !emptyComponent && replaced == null)
                {
                    if (mounted != null || seated != null || unknown != null) __state = new Pass { Mounted = mounted, Seated = seated, Unknown = unknown, Count = objects.Count };
                    return;
                }
                var copy = new CompoundObjectState(objects.Count) { GridSize = state.GridSize };
                for (int i = 0; i < objects.Count; i++)
                {
                    var o = objects[i];
                    if (o == null)
                    {
                        // a null entry: an object with no ID keeps the indices of the others in place
                        copy.Objects.Add(new CompoundObjectState.ObjectState { Components = new CompoundObjectState.ComponentState[0] });
                        continue;
                    }
                    bool rounds = rewrite.Count > 0 && o.Components != null && o.Components.Any(c => c != null && c.State == null && Names(c.SerializedState, rewrite));
                    var def = baseAt.TryGetValue(i, out var b) ? ExternalReference.Create(b) : o.ItemDef;
                    if (rounds || baseAt.ContainsKey(i) || (o.Components != null && o.Components.Any(c => c == null || (c.State == null && c.SerializedState == null))))
                        copy.Objects.Add(new CompoundObjectState.ObjectState
                        {
                            ItemDef = def,
                            Transform = o.Transform,
                            InstanceSeed = o.InstanceSeed,
                            Components = (o.Components ?? new CompoundObjectState.ComponentState[0])
                                .Where(c => c != null && (c.State != null || c.SerializedState != null))
                                .Select(c => c.State == null && Names(c.SerializedState, rewrite)
                                    ? new CompoundObjectState.ComponentState { Id = c.Id, SerializedState = Rewritten(c.SerializedState, rewrite) }
                                    : c)
                                .ToArray(),
                        });
                    else if (o.Components == null)
                        copy.Objects.Add(new CompoundObjectState.ObjectState { ItemDef = o.ItemDef, Transform = o.Transform, InstanceSeed = o.InstanceSeed, Components = new CompoundObjectState.ComponentState[0] });
                    else copy.Objects.Add(o);
                }
                if (state.Affixments != null)
                    foreach (var a in state.Affixments)
                    {
                        if (a.ObjectIndices == null) continue;
                        var keep = a.ObjectIndices.Where(i => i >= 0 && i < objects.Count && !unknownAt.Contains(i)).ToArray();
                        if (keep.Length >= 2) copy.Affixments.Add(new CompoundObjectState.SavedAffixment { ObjectIndices = keep, IsMultiGrab = a.IsMultiGrab });
                    }
                state = copy;
                __state = new Pass { Unknown = unknown ?? (nullObject ? new List<string> { "(no ID)" } : null), Replaced = replaced, Mounted = mounted, Seated = seated, Count = objects.Count };
            }
            catch (Exception e)
            {
                KitLog.WarningOnce("tk-restoreguard", "TubeKit could not check a saved group before the game loads it: " + e.GetType().Name + ": " + e.Message);
            }
        }

        /// <summary>
        /// every content ID in a component's saved state that does not resolve now: a mod round with a known base round
        /// goes into replaced and the rewrite, any other into unknown
        /// </summary>
        static void UnknownInside(JObject state, ref List<string> unknown, ref List<string> replaced, Dictionary<string, string> rewrite)
        {
            if (state == null) return;
            foreach (var t in state.Descendants())
            {
                if (!(t is NJValue v) || v.Type != JTokenType.String) continue;
                string s = (string)v;
                if (s == null || !s.StartsWith("extref://", StringComparison.Ordinal) || Known(s)) continue;
                string b = BaseOf(s);
                if (b != null)
                {
                    rewrite[s] = b;
                    (replaced = replaced ?? new List<string>()).Add(s);
                }
                else (unknown = unknown ?? new List<string>()).Add(s);
            }
        }

        /// <summary>the base round of a mod round that is not installed now, when it resolves, else null</summary>
        static string BaseOf(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            string b;
            try { b = SaveNames.RoundBase(id); } catch (Exception) { return null; }
            return b != null && b != id && Known(b) ? b : null;
        }

        static bool Names(JObject state, Dictionary<string, string> rewrite)
        {
            if (state == null || rewrite.Count == 0) return false;
            foreach (var t in state.Descendants())
                if (t is NJValue v && v.Type == JTokenType.String && rewrite.ContainsKey((string)v)) return true;
            return false;
        }

        /// <summary>a copy of the state with each mod round named by its base round (the game's own state is not changed)</summary>
        static JObject Rewritten(JObject state, Dictionary<string, string> rewrite)
        {
            var copy = (JObject)state.DeepClone();
            foreach (var t in copy.Descendants().ToList())
                if (t is NJValue v && v.Type == JTokenType.String && rewrite.TryGetValue((string)v, out var b)) v.Value = b;
            return copy;
        }

        /// <summary>
        /// the object indices a holder's saved state names: a mount's AttachedObjects[].ObjectIndex (list and item given),
        /// a magazine well's MagazineObjectIndex (no list). Read from the state's JSON, or from the live state object
        /// </summary>
        static void HeldIndices(CompoundObjectState.ComponentState c, string listName, string indexName, ref HashSet<int> into)
        {
            const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            if (c.SerializedState != null && c.State == null)
            {
                if (listName == null)
                {
                    if (c.SerializedState[indexName] is NJValue one && one.Type == JTokenType.Integer && (int)one >= 0)
                        (into = into ?? new HashSet<int>()).Add((int)one);
                }
                else if (c.SerializedState[listName] is JArray arr)
                    foreach (var x in arr)
                        if (x is JObject jo && jo[indexName] is NJValue v && v.Type == JTokenType.Integer)
                            (into = into ?? new HashSet<int>()).Add((int)v);
                return;
            }
            if (c.State == null) return;
            if (listName == null)
            {
                if (c.State.GetType().GetField(indexName, F)?.GetValue(c.State) is int k && k >= 0) (into = into ?? new HashSet<int>()).Add(k);
                return;
            }
            if (!(c.State.GetType().GetField(listName, F)?.GetValue(c.State) is IEnumerable list)) return;
            foreach (var x in list)
                if (x?.GetType().GetField(indexName, F)?.GetValue(x) is int i) (into = into ?? new HashSet<int>()).Add(i);
        }

        // ------------------------------------------------------------------------------------------------ G4 and loose attachments
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void AfterRestore(ref GameObject[] __result, Pass __state)
        {
            if (__state == null || __result == null) return;
            try
            {
                if (__result.Length == __state.Count) Loosen(__result, __state.Mounted, __state.Seated);
                if (__state.Replaced != null)
                {
                    RoundsReplaced += __state.Replaced.Count;
                    LastReplaced = __state.Replaced.Distinct().ToList();
                    KitLog.Info($"items: {__state.Replaced.Count} round(s) of a mod that is not installed loaded as their base rounds: {string.Join(", ", LastReplaced.ToArray())}");
                    SaveBackups.LeftOut(LastReplaced);
                }
                if (__state.Unknown == null) return;
                if (__result.Any(g => g == null)) __result = __result.Where(g => g != null).ToArray();
                Guarded++;
                LastUnknown = __state.Unknown.Distinct().ToList();
                KitLog.Info($"items: a saved group loaded without {LastUnknown.Count} item(s) that are not installed: {string.Join(", ", LastUnknown.ToArray())}");
                SaveBackups.LeftOut(LastUnknown);
            }
            catch (Exception e)
            {
                KitLog.WarningOnce("tk-restoreguard2", "TubeKit could not tidy a loaded group: " + e.GetType().Name + ": " + e.Message);
            }
        }

        /// <summary>
        /// an attachment a mount held, or a magazine a well held, that no mount or well of the group took back, let go of
        /// the bodies it is affixed to
        /// </summary>
        static void Loosen(GameObject[] got, HashSet<int> mounted, HashSet<int> seated)
        {
            if (mounted != null)
                foreach (int i in mounted)
                {
                    if (i < 0 || i >= got.Length || got[i] == null) continue;
                    var att = got[i].GetComponent<Attachment>();
                    if (att == null || att.AttachedMount != null) continue;
                    Unaffix(got[i], "mount");
                }
            if (seated == null) return;
            HashSet<Magazine> inWells = null;
            foreach (int i in seated)
            {
                if (i < 0 || i >= got.Length || got[i] == null) continue;
                var mag = got[i].GetComponent<Magazine>();
                if (mag == null) continue;
                if (inWells == null)
                {
                    inWells = new HashSet<Magazine>();
                    foreach (var g in got)
                        if (g != null)
                            foreach (var w in g.GetComponentsInChildren<MagazineWell>(true))
                                if (w != null && w.CurrentMagazine != null) inWells.Add(w.CurrentMagazine);
                }
                if (!inWells.Contains(mag)) Unaffix(got[i], "magazine well");
            }
        }

        static void Unaffix(GameObject go, string holder)
        {
            var vrb = go.GetComponent<VirtualRigidbody>();
            if (vrb == null || vrb.affixedBodies == null || vrb.affixedBodies.Count == 0) return;
            foreach (var other in vrb.affixedBodies.ToArray()) vrb.Unaffix(other);
            Loosened++;
            KitLog.Info($"items: {go.name} was in a {holder} that did not take it back, so it was loaded loose");
        }

        // ------------------------------------------------------------------------------------------------ G2
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void BeforeSetRounds(ref IEnumerable<RoundData> newRounds)
        {
            try
            {
                if (newRounds == null || !ObjectSerialization.IsDeserializing) return;
                var list = newRounds as IList<RoundData> ?? newRounds.ToList();
                int nulls = 0;
                foreach (var r in list) if (r == null) nulls++;
                if (nulls == 0) { newRounds = list; return; }
                newRounds = list.Where(r => r != null).ToList();
                RoundsDropped += nulls;
            }
            catch (Exception e)
            {
                KitLog.WarningOnce("tk-roundguard", "TubeKit could not check a loaded magazine's rounds: " + e.GetType().Name + ": " + e.Message);
            }
        }
    }
}
