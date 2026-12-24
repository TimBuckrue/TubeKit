// Make Sheets: `tubekit.py templates` for the templates a mod's items name, run by the TubeKit window through the
// package's tool runner, into the project's sheet folder. The game starts on the desktop for it.
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal static class SheetRun
    {
        internal const string Label = "Make Sheets";
        internal const string Tip = "Reads a sheet of each template the mod's items name, from your own game. The game starts on the desktop for a minute or two.";
        /// <summary>Seconds before the run is stopped: the command's own limit for the game, and its start.</summary>
        internal const int Timeout = 1200;

        /// <summary>The templates the profile's items name, each once, after the extra component's own.</summary>
        internal static List<string> Ids(TubeKitModProfile profile, Component extra = null)
        {
            var ids = new List<string>();
            void Add(Component c)
            {
                if (c == null) return;
                string id = TemplateSheets.IdOf(TemplateSheets.TemplateOf(c));
                if (id.Length > 0 && !ids.Contains(id)) ids.Add(id);
            }
            Add(extra);
            if (profile != null && profile.items != null)
                foreach (var go in profile.items)
                {
                    if (go == null) continue;
                    Add(go.GetComponent<TubeKitRound>());
                    Add(go.GetComponent<TubeKitMagazine>());
                    Add(go.GetComponent<TubeKitFirearm>());
                }
            return ids;
        }

        /// <summary>The command's arguments: the templates, the project's sheet folder, and the RETUBED folder.</summary>
        internal static List<string> Arguments(IList<string> ids)
        {
            // and the templates' item sheets in the same start of the game (docs\ITEM_SHEET.md)
            var a = new List<string> { "templates", "--ids", string.Join(",", ids), "--out", TemplateSheets.Folder, "--item-sheets", "--items-out", ItemSheets.Folder };
            string r = TubeKitSettings.RetubedFolder;
            if (!string.IsNullOrEmpty(r)) { a.Add("--retubed"); a.Add(r); }
            return a;
        }

        /// <summary>The button, disabled with the reason when TubeKit's tools are not found.</summary>
        internal static void Button(Action onClick, params GUILayoutOption[] options)
        {
            string why = null;
            bool ready = Ui.Try(() => TubeKitSettings.Ready(out why), false);
            using (new EditorGUI.DisabledScope(!ready))
                if (GUILayout.Button(new GUIContent(Label, ready ? Tip : why), options))
                    Ui.Later(onClick);
        }

        /// <summary>From an item's inspector: the item's profile in the TubeKit window, which runs the command.</summary>
        internal static void ForItem(Component c)
        {
            if (c == null) return;
            var profile = TemplatePicks.ProfileFor(c.gameObject);
            var w = profile != null ? TubeKitWindow.Open(profile) : TubeKitWindow.Open();
            w.MakeSheets(Ids(profile, c));
        }
    }
}
