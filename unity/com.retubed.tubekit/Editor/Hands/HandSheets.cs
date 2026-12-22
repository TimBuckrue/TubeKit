// The hand sheet of the project (docs\HAND_SHEET.md): UserSettings\TubeKit\hands, where `tubekit.py hands` writes in a
// Unity project, or another folder for this session. Each file is read again when it changes. A hand sheet is the
// author's own and is never shipped.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;

namespace TubeKit.Unity.Editor
{
    /// <summary>A hand model ready to pose: each hand's skin, and each vertex's color from its material.</summary>
    internal sealed class HandModelSkins
    {
        internal HandSkin Left, Right;
        internal float[][] LeftColors, RightColors;
        internal string Error;

        internal HandSkin Skin(bool left) => left ? Left : Right;
        internal float[][] Colors(bool left) => left ? LeftColors : RightColors;
    }

    internal static class HandSheets
    {
        const string OverrideKey = "TubeKit.HandFolder";

        sealed class Entry<T>
        {
            internal DateTime Stamp;
            internal double LookedAt;
            internal T Value;
        }

        static readonly Dictionary<string, Entry<HandSheetResult<HandSheet>>> sheets = new Dictionary<string, Entry<HandSheetResult<HandSheet>>>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<string, Entry<HandSheetResult<HandItemSheet>>> items = new Dictionary<string, Entry<HandSheetResult<HandItemSheet>>>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<string, Entry<HandModelSkins>> models = new Dictionary<string, Entry<HandModelSkins>>(StringComparer.OrdinalIgnoreCase);

        /// <summary>UserSettings\TubeKit\hands in the project.</summary>
        internal static string DefaultFolder => Path.Combine(TubeKitSettings.ProjectFolder, "UserSettings", "TubeKit", "hands");

        /// <summary>Another folder for this session, for tests and screenshots. Empty: the project's own.</summary>
        internal static string FolderOverride
        {
            get { return SessionState.GetString(OverrideKey, ""); }
            set
            {
                SessionState.SetString(OverrideKey, value ?? "");
                Changed();
            }
        }

        internal static string Folder
        {
            get
            {
                string o = FolderOverride;
                return string.IsNullOrEmpty(o) ? DefaultFolder : o;
            }
        }

        /// <summary>Called when every sheet read is forgotten, so what was made from them goes too.</summary>
        internal static event Action Cleared;

        internal static void Changed()
        {
            sheets.Clear();
            items.Clear();
            models.Clear();
            Cleared?.Invoke();
        }

        static DateTime StampOf(string file)
        {
            try { return File.Exists(file) ? File.GetLastWriteTimeUtc(file) : DateTime.MinValue; }
            catch (Exception) { return DateTime.MinValue; }
        }

        /// <summary>A cached read of a file: read again when it changed, looked at once a second at most.</summary>
        static T Cached<T>(Dictionary<string, Entry<T>> cache, string file, Func<string, T> read) where T : class
        {
            double now = EditorApplication.timeSinceStartup;
            if (cache.TryGetValue(file, out var e) && now - e.LookedAt < 1.0) return e.Value;
            var stamp = StampOf(file);
            if (e != null && e.Stamp == stamp)
            {
                e.LookedAt = now;
                return e.Value;
            }
            e = new Entry<T> { Stamp = stamp, LookedAt = now, Value = stamp == DateTime.MinValue ? null : read(file) };
            cache[file] = e;
            return e.Value;
        }

        /// <summary>hand.json as it reads, or null when there is none.</summary>
        internal static HandSheetResult<HandSheet> Sheet() => Cached(sheets, Path.Combine(Folder, HandSheet.FileName), HandSheetReader.ReadFile);

        /// <summary>A game item's file as it reads, or null when there is none. Found by its file name, so a run for other items keeps it.</summary>
        internal static HandSheetResult<HandItemSheet> Item(string id)
        {
            if (string.IsNullOrEmpty(id) || id.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return null;
            return Cached(items, Path.Combine(Folder, id + HandItemSheet.Suffix), HandSheetReader.ReadItemFile);
        }

        /// <summary>The IDs of the items the folder has a file of.</summary>
        internal static List<string> ItemIds()
        {
            var ids = new List<string>();
            try
            {
                if (Directory.Exists(Folder))
                    foreach (var f in Directory.GetFiles(Folder, "*" + HandItemSheet.Suffix))
                    {
                        string n = Path.GetFileName(f);
                        ids.Add(n.Substring(0, n.Length - HandItemSheet.Suffix.Length));
                    }
            }
            catch (Exception) { }
            ids.Sort(StringComparer.OrdinalIgnoreCase);
            return ids;
        }

        /// <summary>A model of the sheet ready to pose, or null when the sheet has no such model.</summary>
        internal static HandModelSkins Model(HandSheet sheet, string modelId)
        {
            if (sheet == null) return null;
            int index = -1;
            for (int i = 0; i < sheet.Models.Count; i++) if (sheet.Models[i].Id == modelId) index = i;
            if (index < 0) return null;
            var m = sheet.Models[index];
            return Cached(models, Path.Combine(Folder, m.File), file =>
            {
                var r = HandSheetReader.ReadMeshFile(file);
                if (r.Value == null) return new HandModelSkins { Error = r.Error };
                string why = HandSheetReader.CheckModel(sheet, index, r.Value, out _);
                if (why != null) return new HandModelSkins { Error = why };
                return new HandModelSkins
                {
                    Left = HandSkin.Of(r.Value.Left), Right = HandSkin.Of(r.Value.Right),
                    LeftColors = Colors(m, m.Left, r.Value.Left), RightColors = Colors(m, m.Right, r.Value.Right),
                };
            });
        }

        // until the sheet's textures are drawn: a hand that reads as skin, a glove as cloth, each tinted by its material
        static readonly float[] Skin = { 0.86f, 0.68f, 0.56f, 1f };
        static readonly float[] Cloth = { 0.42f, 0.42f, 0.4f, 1f };

        /// <summary>Per submesh, its color: the material's color times a skin or cloth tone.</summary>
        static float[][] Colors(HandSheetModel model, HandSheetHand hand, HandMeshHand mesh)
        {
            if (mesh == null) return null;
            var tone = model.Bare ? Skin : Cloth;
            var c = new float[mesh.Submeshes.Count][];
            for (int s = 0; s < c.Length; s++)
            {
                var mat = hand != null && s < hand.Materials.Count ? hand.Materials[s] : null;
                var col = mat != null && mat.Color != null ? mat.Color : new[] { 1f, 1f, 1f, 1f };
                c[s] = new[] { col[0] * tone[0], col[1] * tone[1], col[2] * tone[2], 1f };
            }
            return c;
        }

        /// <summary>The model to show by default: the gloves the hands wear, else the bare hand, else the first.</summary>
        internal static string DefaultModel(HandSheet sheet, bool left)
        {
            if (sheet == null || sheet.Models.Count == 0) return null;
            foreach (var m in sheet.Models)
                if (m.Worn == "both" || m.Worn == (left ? "left" : "right")) return m.Id;
            foreach (var m in sheet.Models) if (m.Bare) return m.Id;
            return sheet.Models[0].Id;
        }

        /// <summary>A model's name to show: the game's name, else its ID.</summary>
        internal static string NameOf(HandSheetModel m)
        {
            if (m == null) return "";
            if (m.Bare) return "Bare Hand";
            string n = string.IsNullOrEmpty(m.Name) ? Ui.NameFromId(m.Id) : m.Name;
            return m.Worn != null ? n + " (worn)" : n;
        }
    }
}
