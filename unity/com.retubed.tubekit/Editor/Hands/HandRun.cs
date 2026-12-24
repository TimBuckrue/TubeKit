// Read Hands: `tubekit.py hands` for the game items an item's hand shapes need, into the project's hand sheet folder,
// and their item sheets into the item sheet folder.
// The game starts on the desktop for it. Run by the inspector, polled from the editor's update, one run at a time.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal static class HandRun
    {
        internal const string Label = "Read Hands";
        internal const string Tip = "Reads the hand, the gloves, and this item's grab points from your own game. The game starts on the desktop for a minute or two.";
        const int Timeout = 1200;

        static ToolJob job;
        static readonly List<string> output = new List<string>();
        static string result;

        internal static bool Busy => job != null;

        /// <summary>The last run's outcome in one line, or null.</summary>
        internal static string Result => result;

        /// <summary>The run's last line while it runs.</summary>
        internal static string Progress => output.Count > 0 ? output[output.Count - 1] : "Starting the game.";

        /// <summary>The command's arguments: the items, the gloves already read, the folder, and the RETUBED folder.</summary>
        internal static List<string> Arguments(IList<string> ids)
        {
            var a = new List<string> { "hands" };
            // the items' own item sheets in the same start of the game (docs\ITEM_SHEET.md)
            if (ids != null && ids.Count > 0) { a.Add("--items"); a.Add(string.Join(",", ids)); a.Add("--item-sheets"); a.Add("--items-out"); a.Add(ItemSheets.Folder); }
            var sheet = HandSheets.Sheet();
            var gloves = new List<string>();
            if (sheet != null && sheet.Value != null)
                foreach (var m in sheet.Value.Models)
                    if (!m.Bare && m.Worn == null && !string.IsNullOrEmpty(m.Id)) gloves.Add(m.Id);
            if (gloves.Count > 0) { a.Add("--gloves"); a.Add(string.Join(",", gloves)); }
            a.Add("--out");
            a.Add(HandSheets.Folder);
            string r = TubeKitSettings.RetubedFolder;
            if (!string.IsNullOrEmpty(r)) { a.Add("--retubed"); a.Add(r); }
            return a;
        }

        /// <summary>The button, disabled with the reason when TubeKit's tools are not found or a run is on.</summary>
        internal static void Button(Func<List<string>> ids, params GUILayoutOption[] options)
        {
            string why = null;
            bool ready = Ui.Try(() => TubeKitSettings.Ready(out why), false) && !Busy;
            using (new EditorGUI.DisabledScope(!ready))
                if (GUILayout.Button(new GUIContent(Label, ready ? Tip : Busy ? "The hands are being read." : why), options))
                    Ui.Later(() => Start(ids()));
        }

        internal static void Start(List<string> ids)
        {
            if (Busy) return;
            if (!Application.isBatchMode && !EditorUtility.DisplayDialog(Label,
                    "The game starts on the desktop for a minute or two to read the hand" + (ids.Count > 0 ? " and " + ListFields.Join(ids) : "") +
                    ". The hand sheet describes your own game and stays in this project's UserSettings folder.", Label, "Cancel"))
                return;
            try { Directory.CreateDirectory(HandSheets.Folder); }
            catch (Exception e)
            {
                result = "The hand sheet folder cannot be made: " + e.Message;
                return;
            }
            output.Clear();
            result = null;
            job = ToolRunner.Start(Arguments(ids), TubeKitSettings.ProjectFolder, Timeout);
            EditorApplication.update -= Poll;
            EditorApplication.update += Poll;
        }

        internal static void Cancel()
        {
            if (job != null) job.Cancel();
        }

        static void Poll()
        {
            var j = job;
            if (j == null) { EditorApplication.update -= Poll; return; }
            var lines = Ui.Try(() => j.TakeLines(), null);
            if (lines != null && lines.Count > 0)
            {
                output.AddRange(lines);
                if (output.Count > 200) output.RemoveRange(0, output.Count - 200);
                UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
            }
            if (!j.Done) return;
            EditorApplication.update -= Poll;
            job = null;
            var r = j.Result;
            if (r == null || r.Ok) result = null;
            else result = r.StartError ?? (r.TimedOut ? "The game took too long and was stopped." : "TubeKit's hands stopped with exit code " + r.ExitCode + ": " + (output.Count > 0 ? output[output.Count - 1] : "no output."));
            if (r != null && !r.Ok && r.Output != null) Debug.Log("[TubeKit] tubekit.py hands:\n" + r.Output);
            HandSheets.Changed();
            ItemSheets.Changed();
            // the command ends with 1 when a part could not be read, and writes the rest: the sheet says which part
            var s = HandSheets.Sheet();
            if (r != null && !r.Ok && r.StartError == null && !r.TimedOut && s != null && s.Value != null && s.Value.Problems.Count > 0)
                result = "Not read: " + string.Join(" ", s.Value.Problems);
            SceneView.RepaintAll();
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        }
    }
}
