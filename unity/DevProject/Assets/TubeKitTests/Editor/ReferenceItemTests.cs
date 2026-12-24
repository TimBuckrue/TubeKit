// TubeKit Reference (ReferenceItem.cs): a game item drawn beside the model is never part of the mod. The export of a prop
// with a reference inside, with meshes and colliders under it, is the same files, byte for byte, as without it, with the
// sheet of the item there or not, and says once that it is left out. The checks do not count what is under it: an item
// whose only mesh and collider are under a reference gets the same problems as one with none. A reference made from the
// menu is tagged EditorOnly, and its component holds only the item's ID. On the item sheet fixture: made-up numbers.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.DevTests
{
    internal static class ReferenceItemTests
    {
        static GameObject Prop(string id)
        {
            var root = Items.Root(id);
            var body = Items.Prim(root, PrimitiveType.Cube, "Body", Mats.Plain("Body_" + id, Color.gray), Vector3.zero, null, Vector3.one * 0.1f);
            Items.Box(body, Vector3.zero, Vector3.one);
            return root;
        }

        /// <summary>A reference child with a mesh and a collider of its own under it, far from the model.</summary>
        static TubeKitReference AddReference(GameObject root, string item, bool tagged)
        {
            var go = new GameObject("Reference");
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = new Vector3(0.5f, 0.2f, 0f);
            if (tagged) go.tag = "EditorOnly";
            var r = go.AddComponent<TubeKitReference>();
            r.item = item;
            if (!tagged) go.tag = "Untagged";
            var under = Items.Prim(go, PrimitiveType.Cube, "Beside", Mats.Plain("Beside_" + item, Color.red), Vector3.zero, null, Vector3.one * 0.3f);
            Items.Box(under, Vector3.zero, Vector3.one);
            return r;
        }

        static string Export(GameObject root, string name, out ExportResult r)
        {
            string dir = Path.Combine(Ctx.DiskDir, name);
            r = ItemExporter.Export(new[] { root }, dir, new ExportOptions { Source = "TubeKit tests" });
            T.Need(r != null && r.Ok, name + ": the export: " + Issues.Text(r?.Issues));
            return dir;
        }

        static void SameFiles(string a, string b, string what)
        {
            var fa = Directory.GetFiles(a, "*", SearchOption.AllDirectories).Select(f => f.Substring(a.Length)).OrderBy(x => x, StringComparer.Ordinal).ToList();
            var fb = Directory.GetFiles(b, "*", SearchOption.AllDirectories).Select(f => f.Substring(b.Length)).OrderBy(x => x, StringComparer.Ordinal).ToList();
            T.Equal(string.Join(",", fa), string.Join(",", fb), what + ": the same files");
            foreach (var f in fa.Intersect(fb))
                T.True(File.ReadAllBytes(a + f).SequenceEqual(File.ReadAllBytes(b + f)), what + ": " + f + " is the same, byte for byte");
        }

        [TkTest]
        static void ExportLeavesItOutByteForByte()
        {
            var plain = Prop("RefPlain");
            string without = Export(plain, "ref_without", out _);
            var withRef = Prop("RefPlain");
            AddReference(withRef, "M1911A1", true);
            string with = Export(withRef, "ref_with", out var r);
            SameFiles(without, with, "a reference tagged EditorOnly");
            var lines = r.Issues.Where(i => i.Message.Contains("is left out of the mod")).ToList();
            T.Equal(1, lines.Count, "said once: " + Issues.Text(r.Issues));
            T.Equal("The reference M1911A1 is left out of the mod.", lines[0].Message, "word for word");
            T.Equal(IssueLevel.Info, lines[0].Level, "an info line");
            foreach (var f in Directory.GetFiles(with, "*", SearchOption.AllDirectories))
                T.False(File.ReadAllText(f).Contains("M1911A1"), Path.GetFileName(f) + " names no reference");

            // untagged, it is still left out: the component decides
            var untagged = Prop("RefPlain");
            AddReference(untagged, "M1911A1", false);
            SameFiles(without, Export(untagged, "ref_untagged", out _), "an untagged reference");
        }

        [TkTest]
        static void BuildDoesNotCareWhetherTheSheetIsThere()
        {
            string without, with;
            var a = Prop("RefSheet");
            AddReference(a, ItemSheetFixture.Id, true);
            string was = ItemSheets.FolderOverride;
            string empty = Ctx.Disk("ref_no_sheets");
            Directory.CreateDirectory(empty);
            try
            {
                ItemSheets.FolderOverride = empty;
                T.True(ItemSheets.Get(ItemSheetFixture.Id) == null, "no sheet");
                without = Export(a, "ref_sheet_missing", out _);
            }
            finally { ItemSheets.FolderOverride = was; }
            using (new ItemSheetFixture.Use())
            {
                T.True(ItemSheets.Get(ItemSheetFixture.Id) != null, "the sheet is there");
                T.Equal("Drawn as " + ItemSheetFixture.Id + ", from its item sheet.", ReferenceItem.LookLine(a.GetComponentInChildren<TubeKitReference>()), "the line with the sheet");
                with = Export(a, "ref_sheet_there", out _);
            }
            SameFiles(without, with, "with the reference's sheet there or not");
        }

        [TkTest]
        static void ChecksDoNotCountWhatIsUnderIt()
        {
            // an item with nothing of its own, and the same with a mesh and a collider only under a reference
            var empty = Items.Root("RefEmpty");
            ExportCache.Bump();
            var a = ItemExporter.Validate(empty).Select(i => i.Level + " " + i.Message).ToList();
            var onlyRef = Items.Root("RefEmpty");
            AddReference(onlyRef, "M1911A1", true);
            ExportCache.Bump();
            var b = ItemExporter.Validate(onlyRef).Where(i => !i.Message.Contains("is left out of the mod")).Select(i => i.Level + " " + i.Message).ToList();
            T.Equal(string.Join("\n", a), string.Join("\n", b), "the same problems with or without the reference's mesh and collider");
            T.True(a.Count > 0, "an item of nothing has problems, so the comparison means something");
        }

        [TkTest]
        static void MenuTagsItAndItHoldsOnlyTheId()
        {
            var go = ReferenceItem.Create(null);
            try
            {
                T.True(go.CompareTag("EditorOnly"), "tagged EditorOnly");
                var r = go.GetComponent<TubeKitReference>();
                T.Need(r != null, "with TubeKit Reference");
                T.Equal("Choose a game item to draw here.", ReferenceItem.LookLine(r), "the line before an item is chosen");
                r.item = "NoSuchItem";
                T.Equal("No sheet of NoSuchItem yet. Read Item draws its model.", ReferenceItem.LookLine(r), "the line without a sheet");
                var fields = new List<string>();
                using (var so = new SerializedObject(r))
                {
                    var p = so.GetIterator();
                    bool enter = true;
                    while (p.NextVisible(enter))
                    {
                        enter = false;
                        if (p.name == "m_Script") continue;
                        fields.Add(p.name + ":" + p.propertyType);
                        T.False(p.propertyType == SerializedPropertyType.ObjectReference, p.name + " refers to no asset");
                    }
                }
                T.Equal("item:String,seeThrough:Boolean", string.Join(",", fields), "the component holds the item's ID and the switch");
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }
    }
}
