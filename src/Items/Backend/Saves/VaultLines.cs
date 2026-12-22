// The vault's red line, a missing main item, and a VendO that charges.
//
//  row      a postfix on VaultListItem.Setup (all three tabs): when the entry names a content ID
//           that is not installed now, a second text under the row's name, in the red of the page's own "can't afford"
//           text: "Missing mods: A, B", one line ending in an ellipsis. The row is made one line taller.
//  page     a component on each of the three load panels (items, loadouts, scenes): the same line under the page's text
//           and above its cost row or Load button, wrapped, a long name whole, up to six lines; past six, or
//           past the room there is, a box that scrolls and holds them all
//  names    SaveNames.cs: the entry's record, the book, else the last part of the item ID
//  G5       an entry whose main item is not installed: the page shows the entry's name and its other parts
//           as the game does, Load is on, and a prefix on VaultListItemSpawnerPage.LoadObject restores the rest loose at
//           the VendO's spawn point
//  charging a VendO whose vault charges for items (the game's own test on the page: not sandbox mode; a Facility run's
//           VendO, the Hub's main VendO) and a full form that holds mod items: by default the page gets what
//           the game alone read from its own file, with no new text, and the entries that are all mod items are not
//           listed there. LoadGameItemsOnly false (the switch) keeps the full form, turns Load off, and puts
//           RefuseLine in red on the page instead
//
// Game side (v200596): VaultListItem (Setup, _buttonText), VaultListItemSpawnerPage (_fileType, ItemSpawner, Open,
// LoadObject, PrettifyFilename), ItemSpawner (ShowVaultObject, ShowVaultLoadout, ShowVaultScene, PlaySpawnSound),
// VaultItemLoadPanel, VaultLoadoutLoadPanel, VaultSceneLoadPanel (_filename, _outputText, _errorText, _loadButton,
// _costContainer, _fundsContainer, _insufficientFundsColor, _vaultObject), VendOS.InSandboxMode, Vendo.SpawnPosition.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Footlong;
using Footlong.Content;
using Footlong.Serialization;
using Footlong.VendOS.ItemSpawner;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using SpawnerApp = Footlong.VendOS.ItemSpawner.ItemSpawner;

namespace TubeKit.Backend
{
    internal static class VaultLines
    {
        internal static Feature Status = new Feature("Items.VaultLines", FeatureState.NotImplemented, TubeFeatures.NotYet);
        /// <summary>the switch for a VendO that charges: it loads the game's items only (true), or refuses with RefuseLine</summary>
        internal static bool LoadGameItemsOnly = true;
        internal const string RefuseLine = "Mod items cannot be loaded here.";
        internal static readonly Color FallbackRed = new Color(0.961f, 0.376f, 0.376f, 1f);
        internal const string RowObject = "TubeKit missing mods";
        internal const string PageObject = "TubeKit missing mods (page)";
        const BindingFlags Inst = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        static FieldInfo fFileType, fButtonText, fSpawner;
        /// <summary>for the tests: entries loaded with their main item missing</summary>
        internal static int LoadedWithoutMain;

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Boot()
        {
            var h = new Harmony(TubeKitInfo.Guid + "/Items.VaultLines");
            try
            {
                fFileType = typeof(VaultListItemSpawnerPage).GetField("_fileType", Inst) ?? throw new MissingFieldException("VaultListItemSpawnerPage", "_fileType");
                fButtonText = typeof(VaultListItem).GetField("_buttonText", Inst) ?? throw new MissingFieldException("VaultListItem", "_buttonText");
                fSpawner = typeof(VaultListItemSpawnerPage).BaseType?.GetField("ItemSpawner", Inst) ?? throw new MissingFieldException("ItemSpawnerPage", "ItemSpawner");
                var slots = typeof(SavedPlayerState.SavedWearableSlot[]);
                Patch(h, typeof(VaultListItem), nameof(VaultListItem.Setup), new[] { typeof(string), typeof(string), typeof(VaultListItemSpawnerPage), typeof(bool) }, postfix: nameof(AfterRowSetup));
                Patch(h, typeof(VaultItemLoadPanel), nameof(VaultItemLoadPanel.SetItem), new[] { typeof(string), typeof(CompoundObjectState) }, postfix: nameof(AfterPanelSet));
                Patch(h, typeof(VaultLoadoutLoadPanel), nameof(VaultLoadoutLoadPanel.SetLoadout), new[] { typeof(string), slots }, postfix: nameof(AfterPanelSet));
                Patch(h, typeof(VaultSceneLoadPanel), nameof(VaultSceneLoadPanel.SetScene), new[] { typeof(string), typeof(SavedSceneState) }, postfix: nameof(AfterPanelSet));
                Patch(h, typeof(SpawnerApp), "ShowVaultObject", new[] { typeof(string), typeof(CompoundObjectState) }, prefix: nameof(BeforeShowObject));
                Patch(h, typeof(SpawnerApp), "ShowVaultLoadout", new[] { typeof(string), slots }, prefix: nameof(BeforeShowLoadout));
                Patch(h, typeof(SpawnerApp), "ShowVaultScene", new[] { typeof(string), typeof(SavedSceneState) }, prefix: nameof(BeforeShowScene));
                Patch(h, typeof(VaultListItemSpawnerPage), nameof(VaultListItemSpawnerPage.Open), new[] { typeof(SpawnerApp.VaultFileType) }, prefix: nameof(BeforeOpen), finalizer: nameof(AfterOpen));
                Patch(h, typeof(VaultListItemSpawnerPage), nameof(VaultListItemSpawnerPage.LoadObject), new[] { typeof(CompoundObjectState), typeof(Currencies) }, prefix: nameof(BeforeLoadObject));
                Status.SetAvailable();
            }
            catch (Exception e)
            {
                try { h.UnpatchSelf(); } catch (Exception) { }
                var inner = e is TargetInvocationException && e.InnerException != null ? e.InnerException : e;
                Status.SetUnavailable("this game build is not as TubeKit knows it (" + inner.GetType().Name + ": " + inner.Message + ")");
                KitLog.Warning("Items.VaultLines is off: " + Status.Reason + ". The vault does not say which mods an entry misses.");
            }
        }

        static void Patch(Harmony h, Type t, string name, Type[] args, string prefix = null, string postfix = null, string finalizer = null)
        {
            var m = AccessTools.Method(t, name, args) ?? throw new MissingMethodException(t.Name, name);
            h.Patch(m, prefix: prefix != null ? new HarmonyMethod(typeof(VaultLines), prefix) : null,
                    postfix: postfix != null ? new HarmonyMethod(typeof(VaultLines), postfix) : null,
                    finalizer: finalizer != null ? new HarmonyMethod(typeof(VaultLines), finalizer) : null);
        }

        // ------------------------------------------------------------------------------------------------ what is missing
        sealed class Seen { internal string Key; internal List<string> Names; }
        static readonly Dictionary<string, Seen> cache = new Dictionary<string, Seen>(StringComparer.OrdinalIgnoreCase);

        static string Folder(SpawnerApp.VaultFileType kind) =>
            kind == SpawnerApp.VaultFileType.Loadout ? "Loadouts" : kind == SpawnerApp.VaultFileType.Scene ? "Scenes" : "Objects";

        static string Stamp(string path)
        {
            try { var f = new FileInfo(path); return f.Exists ? f.Length + "@" + f.LastWriteTimeUtc.Ticks : "-"; }
            catch (Exception) { return "?"; }
        }

        /// <summary>the names of the mods a vault entry misses now, in the line's order (empty when none)</summary>
        internal static List<string> Missing(string folder, string name)
        {
            if (string.IsNullOrEmpty(name)) return new List<string>();
            string rel = SaveCompanions.VaultRel(folder, name);
            string gamePath = SaveCompanions.GamePath(rel), comp = SaveCompanions.CompanionFor(rel);
            string key = Stamp(gamePath) + "|" + Stamp(comp) + "|" + TubeGame.ContentInitCount;
            if (cache.TryGetValue(rel, out var seen) && seen.Key == key) return seen.Names;
            var names = new List<string>();
            try
            {
                string json = SaveCompanions.ReadFull(rel, out _, out var record);
                if (json == null && File.Exists(gamePath)) json = Footlong.Save.CompressionUtils.ReadCompressedFile(gamePath);
                if (json != null)
                {
                    var ids = new HashSet<string>(StringComparer.Ordinal);
                    foreach (Match m in Regex.Matches(json, "extref://[^\"\\\\\\s]+")) ids.Add(m.Value);
                    names = SaveNames.Order(ids.Where(id => !SaveGuards.Known(id)).Select(id => SaveNames.NameOf(id, record)));
                }
            }
            catch (Exception e) { KitLog.WarningOnce("tk-vaultmissing:" + rel, "TubeKit could not read the vault entry " + name + " for its missing mods: " + e.Message); }
            cache[rel] = new Seen { Key = key, Names = names };
            return names;
        }

        /// <summary>the page's own red (VaultItemLoadPanel._insufficientFundsColor, the "can't afford" text's), else the same red</summary>
        static Color RedOf(VaultListItemSpawnerPage page)
        {
            try
            {
                var panel = typeof(VaultListItemSpawnerPage).GetField("_loadItemPanel", Inst)?.GetValue(page);
                if (panel?.GetType().GetField("_insufficientFundsColor", Inst)?.GetValue(panel) is Color c && c.a > 0f) return c;
            }
            catch (Exception) { }
            return FallbackRed;
        }

        // ------------------------------------------------------------------------------------------------ rows
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void AfterRowSetup(VaultListItem __instance, string fileName, VaultListItemSpawnerPage list)
        {
            try
            {
                if (__instance == null || list == null) return;
                var kind = (SpawnerApp.VaultFileType)fFileType.GetValue(list);
                var names = Missing(Folder(kind), fileName);
                Row(__instance, names.Count == 0 ? null : SaveNames.Rich(names), RedOf(list));
            }
            catch (Exception e) { KitLog.WarningOnce("tk-vaultrow", "TubeKit could not mark a vault row: " + e.GetType().Name + ": " + e.Message); }
        }

        /// <summary>the row's second line, or none; the row one line taller while it has one</summary>
        internal static void Row(VaultListItem row, string rich, Color red)
        {
            var name = fButtonText.GetValue(row) as TMP_Text;
            if (name == null) return;
            var have = name.transform.parent != null ? name.transform.parent.Find(RowObject) : null;
            if (rich == null)
            {
                if (have != null) UnityEngine.Object.Destroy(have.gameObject);
                return;
            }
            // the line's box must be taller than one line of its text: TMP's ellipsis mode leaves out every line that
            // does not fit the box's height, so a box a little shorter than the line draws nothing at all
            const float extra = 13f;
            TextMeshProUGUI t;
            if (have == null)
            {
                foreach (var le in row.GetComponentsInChildren<LayoutElement>(true))
                    if (le.preferredHeight > 0f) le.preferredHeight += extra;
                var nrt = name.rectTransform;
                var go = new GameObject(RowObject, typeof(RectTransform)) { layer = name.gameObject.layer };
                var rt = (RectTransform)go.transform;
                rt.SetParent(nrt.parent, false);
                rt.anchorMin = new Vector2(nrt.anchorMin.x, 0f);
                rt.anchorMax = new Vector2(nrt.anchorMax.x, 0f);
                rt.pivot = new Vector2(0.5f, 0f);
                // the name's rectangle gives up the bottom `extra` units of the row, and the line takes them, one unit
                // short of the name's bottom so the two never meet
                float nameBottom = nrt.offsetMin.y + extra;
                rt.offsetMin = new Vector2(nrt.offsetMin.x, 0f);
                rt.offsetMax = new Vector2(nrt.offsetMax.x, nameBottom - 1f);
                nrt.offsetMin = new Vector2(nrt.offsetMin.x, nameBottom);
                t = go.AddComponent<TextMeshProUGUI>();
                // the name's own font asset (its typeface), with that font's own material
                t.font = name.font;
                t.fontSize = Mathf.Max(8f, name.fontSize * 0.75f);
                t.enableAutoSizing = false;
                t.textWrappingMode = TextWrappingModes.NoWrap;
                t.overflowMode = TextOverflowModes.Ellipsis;
                t.alignment = TextAlignmentOptions.BottomLeft;
                t.raycastTarget = false;
            }
            else t = have.GetComponent<TextMeshProUGUI>();
            t.color = red;
            t.text = rich;
        }

        // ------------------------------------------------------------------------------------------------ pages
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void AfterPanelSet(MonoBehaviour __instance)
        {
            try
            {
                if (__instance == null) return;
                var line = __instance.GetComponent<VaultPageLine>() ?? __instance.gameObject.AddComponent<VaultPageLine>();
                line.Panel = __instance;
                line.Folder = __instance is VaultLoadoutLoadPanel ? "Loadouts" : __instance is VaultSceneLoadPanel ? "Scenes" : "Objects";
                line.Changed();
            }
            catch (Exception e) { KitLog.WarningOnce("tk-vaultpage", "TubeKit could not mark a vault page: " + e.GetType().Name + ": " + e.Message); }
        }

        // ------------------------------------------------------------------------------------------------ a VendO that charges
        /// <summary>the vault page charges here: the game's own test (VaultItemLoadPanel: not sandbox mode)</summary>
        internal static bool Charges(SpawnerApp spawner)
        {
            try { return spawner != null && spawner.VendOS != null && !spawner.VendOS.InSandboxMode; }
            catch (Exception) { return false; }
        }

        /// <summary>the entries whose page refuses mod items here (the switch off): the page component reads it</summary>
        static readonly ConditionalWeakTable<object, object> refused = new ConditionalWeakTable<object, object>();
        internal static bool Refused(object state) => state != null && refused.TryGetValue(state, out _);

        static void Rule<T>(SpawnerApp spawner, ref T state) where T : class
        {
            if (!Charges(spawner) || !SaveCompanions.IsFull(state, out var gameRead)) return;
            if (LoadGameItemsOnly)
            {
                if (gameRead is T g) state = g;
                return;
            }
            refused.Remove(state);
            refused.Add(state, state);
        }

        static void BeforeShowObject(SpawnerApp __instance, ref CompoundObjectState vaultObject) { try { Rule(__instance, ref vaultObject); } catch (Exception) { } }
        static void BeforeShowLoadout(SpawnerApp __instance, ref SavedPlayerState.SavedWearableSlot[] vaultLoadout) { try { Rule(__instance, ref vaultLoadout); } catch (Exception) { } }
        static void BeforeShowScene(SpawnerApp __instance, ref SavedSceneState vaultScene) { try { Rule(__instance, ref vaultScene); } catch (Exception) { } }

        static void BeforeOpen(VaultListItemSpawnerPage __instance)
        {
            try { if (Charges(fSpawner.GetValue(__instance) as SpawnerApp)) SaveCompanions.Charging++; } catch (Exception) { }
        }

        static Exception AfterOpen(VaultListItemSpawnerPage __instance, Exception __exception)
        {
            try { if (SaveCompanions.Charging > 0 && Charges(fSpawner.GetValue(__instance) as SpawnerApp)) SaveCompanions.Charging--; } catch (Exception) { }
            return __exception;
        }

        // ------------------------------------------------------------------------------------------------ G5
        /// <summary>the main item is not installed: the rest is restored loose at the VendO's spawn point</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool BeforeLoadObject(VaultListItemSpawnerPage __instance, CompoundObjectState vaultObject)
        {
            try
            {
                if (vaultObject?.Objects == null || vaultObject.Objects.Count == 0) return true;
                if (SaveGuards.Known(vaultObject.Objects[0]?.ItemDef.RefId)) return true;
                var spawner = fSpawner.GetValue(__instance) as SpawnerApp;
                if (spawner == null || Charges(spawner)) return true;   // a VendO that charges never gets such an entry
                var at = spawner.VendOS.Vendo.SpawnPosition;
                ObjectSerialization.RestoreObjects(vaultObject, at.position, at.rotation);
                spawner.PlaySpawnSound();
                LoadedWithoutMain++;
                KitLog.Info("items: a vault entry whose main item is not installed was loaded: its other parts are loose");
                return false;
            }
            catch (Exception e)
            {
                // the game's own Load goes ahead, as without TubeKit
                KitLog.Warning("TubeKit could not load a vault entry whose main item is not installed: " + e.GetType().Name + ": " + e.Message);
                return true;
            }
        }

        /// <summary>the page's text for an entry whose main item is not installed: the entry's name and its other parts, as the game writes a page</summary>
        internal static string PageText(string filename, CompoundObjectState state)
        {
            var sb = new System.Text.StringBuilder();
            string pretty = filename;
            try { pretty = VaultListItemSpawnerPage.PrettifyFilename(filename); } catch (Exception) { }
            sb.AppendLine("<b>" + pretty + "</b>");
            for (int i = 1; i < state.Objects.Count; i++)
            {
                ItemDef def = null;
                try
                {
                    string id = state.Objects[i]?.ItemDef.RefId;
                    if (id != null && ContentTables.ByExtRef != null && ContentTables.ByExtRef.TryGetValue(id, out var a)) def = a as ItemDef;
                }
                catch (Exception) { }
                if (def == null) continue;
                string n = def.TryGetProperty<ItemSpawnerDef>(out var sp) ? sp.ItemName : def.name;
                sb.AppendLine("<size=8>- " + n + "</size>");
            }
            return sb.ToString();
        }
    }

    /// <summary>
    /// the red line on a vault load panel: laid out each frame under the page's own text and above its cost row, its
    /// error text, or its Load button, whichever comes first; plain up to six lines that fit, else a box that scrolls
    /// </summary>
    internal sealed class VaultPageLine : MonoBehaviour
    {
        internal MonoBehaviour Panel;
        internal string Folder;
        const BindingFlags Inst = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        const int MaxLines = 6;
        RectTransform box, content;
        TextMeshProUGUI text;
        ScrollRect scroll;
        string shownFor, rich, listenerFor;
        bool refuse, noMain;
        float since;

        internal string Text => text != null && box != null && box.gameObject.activeSelf ? text.text : null;
        internal bool Scrolls => scroll != null && box != null && box.gameObject.activeSelf && scroll.enabled;
        internal int Lines => text != null ? text.textInfo.lineCount : 0;
        /// <summary>for the tests: the box, where the player sees the line</summary>
        internal RectTransform Box => box;

        internal void Changed()
        {
            shownFor = null;
            listenerFor = null;
            since = Time.realtimeSinceStartup;
        }

        object F(string name) => Panel != null ? Panel.GetType().GetField(name, Inst)?.GetValue(Panel) : null;

        void LateUpdate()
        {
            try { Tick(); }
            catch (Exception e)
            {
                KitLog.WarningOnce("tk-vaultpageline", "TubeKit could not lay out a vault page's line: " + e.GetType().Name + ": " + e.Message);
                enabled = false;
            }
        }

        void Tick()
        {
            if (Panel == null || !Panel.isActiveAndEnabled) return;
            string file = F("_filename") as string;
            object state = F("_vaultObject") ?? F("_vaultLoadout") ?? F("_scene");
            if (file != shownFor)
            {
                shownFor = file;
                var names = VaultLines.Missing(Folder, file);
                rich = names.Count == 0 ? null : SaveNames.Rich(names);
                refuse = VaultLines.Refused(state);
                var obj = state as CompoundObjectState;
                noMain = obj?.Objects != null && obj.Objects.Count > 0 && !SaveGuards.Known(obj.Objects[0]?.ItemDef.RefId);
            }
            var output = F("_outputText") as TMP_Text;
            var load = F("_loadButton") as Selectable;
            // an entry whose main item is not installed: the game's page stops at its first line; the entry's name and
            // its other parts instead, and Load on
            if (noMain && output != null && Folder == "Objects" && Time.realtimeSinceStartup - since > 0.3f && state is CompoundObjectState cs)
            {
                string want = VaultLines.PageText(file, cs);
                if (output.text != want) output.text = want;
                if (load is Button button && !refuse)
                {
                    // the game's page adds its Load action only once the main item resolved: the same action here
                    if (listenerFor != file && F("_vaultListItemSpawnerPage") is VaultListItemSpawnerPage page)
                    {
                        listenerFor = file;
                        button.onClick.RemoveAllListeners();
                        button.onClick.AddListener(() => page.LoadObject(cs));
                    }
                    button.interactable = true;
                }
            }
            if (refuse && load != null) load.interactable = false;
            string line = refuse ? (rich != null ? rich + "\n" : "") + "<noparse>" + VaultLines.RefuseLine + "</noparse>" : rich;
            if (line == null) { if (box != null) box.gameObject.SetActive(false); return; }
            Make(output);
            if (text.text != line) text.text = line;
            Layout(output);
        }

        void Make(TMP_Text output)
        {
            if (box != null) { box.gameObject.SetActive(true); return; }
            var err = F("_errorText") as GameObject;
            var errText = err != null ? err.GetComponentInChildren<TMP_Text>(true) : null;
            var go = new GameObject(VaultLines.PageObject, typeof(RectTransform)) { layer = Panel.gameObject.layer };
            box = (RectTransform)go.transform;
            box.SetParent(Panel.transform, false);
            box.SetAsLastSibling();
            // the panel lays its children out (VerticalLayoutGroup): the box keeps the place given to it here
            go.AddComponent<LayoutElement>().ignoreLayout = true;
            box.anchorMin = box.anchorMax = new Vector2(0f, 1f);
            box.pivot = new Vector2(0f, 1f);
            go.AddComponent<RectMask2D>();
            scroll = go.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 8f;
            var cgo = new GameObject("Text", typeof(RectTransform)) { layer = go.layer };
            content = (RectTransform)cgo.transform;
            content.SetParent(box, false);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            text = cgo.AddComponent<TextMeshProUGUI>();
            text.font = errText != null ? errText.font : output != null ? output.font : null;
            if (errText != null && errText.fontSharedMaterial != null) text.fontSharedMaterial = errText.fontSharedMaterial;
            text.fontSize = errText != null ? errText.fontSize : 10f;
            text.enableAutoSizing = false;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Overflow;
            text.alignment = TextAlignmentOptions.TopLeft;
            text.raycastTarget = true;   // a drag on the text scrolls the box
            var red = Panel.GetType().GetField("_insufficientFundsColor", Inst)?.GetValue(Panel);
            text.color = red is Color c && c.a > 0f ? c : errText != null ? errText.color : VaultLines.FallbackRed;
            scroll.viewport = box;
            scroll.content = content;
        }

        /// <summary>the box between the page's text and the first of the cost row, the error text, and the Load button below it</summary>
        void Layout(TMP_Text output)
        {
            var me = (RectTransform)Panel.transform;
            float left = 4f, width = Mathf.Max(40f, me.rect.width - 8f);
            float top = -4f;
            if (output != null)
            {
                var r = Local(me, output.rectTransform);
                top = r.yMax - Mathf.Max(output.preferredHeight, 0f) - 4f;
                left = r.xMin;
                width = r.width;   // the page's own text column: the line keeps its margins
            }
            float bottom = me.rect.yMin + 4f;
            foreach (var name in new[] { "_costContainer", "_fundsContainer", "_errorText", "_noObjectsErrorText" })
                if (F(name) is GameObject g && g.activeInHierarchy && g.transform is RectTransform grt)
                {
                    var gr = Local(me, grt);
                    if (gr.yMax < top) bottom = Mathf.Max(bottom, gr.yMax + 3f);
                }
            if (F("_loadButton") is Component lb && lb.transform is RectTransform lrt)
            {
                var lr = Local(me, lrt);
                if (lr.yMax < top) bottom = Mathf.Max(bottom, lr.yMax + 3f);
            }
            float room = Mathf.Max(text.fontSize * 1.3f, top - bottom);
            width = Mathf.Min(width, me.rect.xMax - left - 4f);
            // the text's own height at this width
            content.sizeDelta = new Vector2(0f, 0f);
            text.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            Vector2 pref = text.GetPreferredValues(text.text, width, 0f);
            text.ForceMeshUpdate();
            int lines = Mathf.Max(1, text.textInfo.lineCount);
            float lineH = pref.y / lines;
            float six = lineH * MaxLines;
            bool fits = lines <= MaxLines && pref.y <= room;
            float h = fits ? pref.y : Mathf.Min(room, six);
            box.anchoredPosition = new Vector2(left - me.rect.xMin, top - me.rect.yMax);
            box.sizeDelta = new Vector2(width, h);
            content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, pref.y);
            scroll.enabled = !fits;
            if (fits) content.anchoredPosition = Vector2.zero;
        }

        /// <summary>a child's rectangle in the panel's own space</summary>
        static Rect Local(RectTransform panel, RectTransform child)
        {
            var c = new Vector3[4];
            child.GetWorldCorners(c);
            var a = panel.InverseTransformPoint(c[0]);
            var b = panel.InverseTransformPoint(c[2]);
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }
    }
}
