// Read Item: `tubekit.py items` for the game items a skin or a game part names, into the project's item sheet folder.
// The game starts on the desktop for it. Run by an inspector, polled from the editor's update, one run at a time.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal static class ItemRead
    {
        internal const string Label = "Read Item";
        internal const string Tip = "Reads the item's meshes, materials, and textures from your own game into this project's UserSettings folder. The game starts on the desktop for a minute or two.";
        const int Timeout = 1200;

        static ToolJob job;
        static readonly List<string> output = new List<string>();
        static string result;

        internal static bool Busy => job != null;

        /// <summary>The last run's outcome in one line, or null.</summary>
        internal static string Result => result;

        /// <summary>The run's last line while it runs.</summary>
        internal static string Progress => output.Count > 0 ? output[output.Count - 1] : "Starting the game.";

        /// <summary>The command's arguments: the items, the item sheet folder, and the RETUBED folder.</summary>
        internal static List<string> Arguments(IList<string> ids)
        {
            var a = new List<string> { "items", "--ids", string.Join(",", ids), "--out", ItemSheets.Folder };
            string r = TubeKitSettings.RetubedFolder;
            if (!string.IsNullOrEmpty(r)) { a.Add("--retubed"); a.Add(r); }
            return a;
        }

        /// <summary>The button, disabled with the reason when TubeKit's tools are not found, a run is on, or no item is named.</summary>
        internal static void Button(Func<List<string>> ids, params GUILayoutOption[] options)
        {
            string why = null;
            var list = ids();
            bool ready = Ui.Try(() => TubeKitSettings.Ready(out why), false) && !Busy && list.Count > 0;
            string tip = ready ? Tip : Busy ? "An item is being read." : list.Count == 0 ? "Choose a game item first." : why;
            using (new EditorGUI.DisabledScope(!ready))
                if (GUILayout.Button(new GUIContent(Label, tip), options))
                    Ui.Later(() => Start(list));
        }

        /// <summary>While a run is on: its last line. After a run that failed: why.</summary>
        internal static void Status()
        {
            if (Busy) EditorGUILayout.HelpBox(Progress, MessageType.None);
            else if (!string.IsNullOrEmpty(result)) EditorGUILayout.HelpBox(result, MessageType.Warning);
        }

        internal static void Start(List<string> ids)
        {
            if (Busy || ids == null || ids.Count == 0) return;
            if (!Application.isBatchMode && !EditorUtility.DisplayDialog(Label,
                    "The game starts on the desktop for a minute or two to read " + ListFields.Join(ids) +
                    ". The item sheet holds the game's own art and stays in this project's UserSettings folder.", Label, "Cancel"))
                return;
            try { Directory.CreateDirectory(ItemSheets.Folder); }
            catch (Exception e)
            {
                result = "The item sheet folder cannot be made: " + e.Message;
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
            else result = r.StartError ?? (r.TimedOut ? "The game took too long and was stopped." : "TubeKit's items stopped with exit code " + r.ExitCode + ": " + (output.Count > 0 ? output[output.Count - 1] : "no output."));
            if (r != null && !r.Ok && r.Output != null) Debug.Log("[TubeKit] tubekit.py items:\n" + r.Output);
            ItemSheets.Changed();
            // the command ends with 1 when a part could not be read, and writes the rest: the run file says which part
            var run = Ui.Try(() => ItemSheetReader.ReadRunFile(Path.Combine(ItemSheets.Folder, ItemSheetRun.FileName)), null);
            if (r != null && !r.Ok && r.StartError == null && !r.TimedOut && run != null && run.Value != null && run.Value.Problems.Count > 0)
                result = "Not read: " + string.Join(" ", run.Value.Problems);
            SceneView.RepaintAll();
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        }
    }
}
