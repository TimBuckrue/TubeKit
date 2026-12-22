// The profile's sound replacements (TubeKitModProfile.soundReplacements, SoundExport.cs): sounds.json as the build writes
// it and TubeKit's own reader reads it, the profile's checks, a mod of sound replacements alone, the search lists, and the
// generated plugin that loads no item package when there is none.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TubeKit.Backend;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.DevTests
{
    internal static class SoundTests
    {
        const string Ev = "event:/Example/Pistol/Shot";

        /// <summary>a mono 16-bit WAV of a short tone, as a file of this project, imported as an AudioClip</summary>
        static AudioClip WavAsset(string name, float seconds = 0.2f)
        {
            int rate = 48000, n = (int)(rate * seconds);
            var data = new byte[n * 2];
            for (int i = 0; i < n; i++)
            {
                short s = (short)(8000 * Mathf.Sin(2f * Mathf.PI * 440f * i / rate));
                data[2 * i] = (byte)(s & 0xff);
                data[2 * i + 1] = (byte)((s >> 8) & 0xff);
            }
            var ms = new MemoryStream();
            var w = new BinaryWriter(ms);
            w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + data.Length); w.Write(Encoding.ASCII.GetBytes("WAVE"));
            w.Write(Encoding.ASCII.GetBytes("fmt ")); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate);
            w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data")); w.Write(data.Length); w.Write(data);
            string asset = Ctx.AssetDir + "/" + name + ".wav";
            File.WriteAllBytes(Files.Full(asset), ms.ToArray());
            AssetDatabase.ImportAsset(asset, ImportAssetOptions.ForceSynchronousImport);
            return T.Need(AssetDatabase.LoadAssetAtPath<AudioClip>(asset), "the sound " + name + ".wav imported");
        }

        static TubeKitModProfile Profile(string assembly, bool withItem)
        {
            var p = ScriptableObject.CreateInstance<TubeKitModProfile>();
            p.name = "Sound Profile";
            p.guid = "tubekit.test.soundprofile";
            p.modName = "Sound Test";
            p.version = "1.0.0";
            p.author = "TubeKit_Tests";
            p.description = "A mod made by TubeKit's tests.";
            p.zipNamespace = "TubeKit_Tests";
            p.assemblyName = assembly;
            p.tubeKitVersion = SoundExport.SoundsVersion;
            p.code = ModCodeMode.Generated;
            if (withItem) p.items.Add(Items.SavePrefab(Items.SimpleProp("SoundProp"), Ctx.AssetDir + "/Items"));
            AssetDatabase.CreateAsset(p, Ctx.AssetDir + "/SoundProfile.asset");
            return p;
        }

        static TubeKitSoundReplacement Row(string sound, params AudioClip[] clips)
        {
            var r = new TubeKitSoundReplacement { sound = sound };
            r.clips.AddRange(clips);
            return r;
        }

        static SoundDoc Read(string json, string folder = null) =>
            SoundFile.Read(json, rel => folder == null ? new AudioInfo { Path = rel, Kind = AudioInfo.Wav, Channels = 1, Rate = 48000, Seconds = 0.2 }
                                                       : InspectOnDisk(Path.Combine(folder, rel.Replace('/', Path.DirectorySeparatorChar))));

        static AudioInfo InspectOnDisk(string full)
        {
            if (!File.Exists(full)) return null;
            var all = File.ReadAllBytes(full);
            return SoundFile.Inspect(Path.GetFileName(full), all.Take(SoundFile.HeadBytes).ToArray(), all.LongLength);
        }

        [TkTest]
        static void JsonReadsAsWritten()
        {
            var a = AudioClip.Create("shot one", 100, 1, 48000, false);
            var b = AudioClip.Create("shot two", 100, 1, 48000, false);
            var rows = new List<TubeKitSoundReplacement>
            {
                new TubeKitSoundReplacement { sound = Ev, clips = { a, b, a }, items = "own:MyPistol, G17Gen3 ,", volume = new Vector2(0.8f, 1f), pitch = new Vector2(0.97f, 1.03f), priority = 2 },
                new TubeKitSoundReplacement { sound = "{01234567-89ab-cdef-0123-456789abcdef}", clips = { b }, loop = TubeKitSoundLoop.Loop, levels = "Sandbox_IndoorRange", line = "Alert_03", volume = new Vector2(0.5f, 0.5f) },
                new TubeKitSoundReplacement { sound = Ev, mode = TubeKitSoundMode.Mute, surfaces = "Metal", clips = { a } },
                new TubeKitSoundReplacement { sound = Ev, mode = TubeKitSoundMode.Layer, loop = TubeKitSoundLoop.Once, clips = { a } },
            };
            string json = SoundExport.Json(rows, c => "sounds/" + SoundExport.FileName(c.name) + ".wav");
            var doc = Read(json);
            T.Equal(null, doc.Error, "the file reads");
            T.Empty(doc.Messages.Where(m => m.Severity != SoundSeverity.Note).Select(m => m.ToString()), "messages");
            T.Equal(4, doc.Specs.Count, "four replacements");
            var s = doc.Specs[0];
            T.Equal("sounds/shot_one.wav sounds/shot_two.wav", string.Join(" ", s.Files), "a clip used twice is one file");
            T.Equal("own:MyPistol G17Gen3", string.Join(" ", s.Items), "items from the comma list, empty parts left out");
            T.Near(0.8f, s.VolumeMin, 1e-6f, "volume lowest");
            T.Near(1.03f, s.PitchMax, 1e-6f, "pitch highest");
            T.Equal(2, s.Priority, "priority");
            T.Equal(SoundSpec.LoopOn, doc.Specs[1].Loop, "loop on");
            T.Near(0.5f, doc.Specs[1].VolumeMax, 1e-6f, "a fixed volume");
            T.Equal("Alert_03", doc.Specs[1].Line, "line");
            T.Equal("Sandbox_IndoorRange", doc.Specs[1].Levels.Single(), "levels");
            T.Equal(SoundSpec.Mute, doc.Specs[2].Mode, "mute");
            T.Equal(0, doc.Specs[2].Files.Count, "a mute ships no file");
            T.Equal("Metal", doc.Specs[2].Surfaces.Single(), "surfaces");
            T.Equal(SoundSpec.Layer, doc.Specs[3].Mode, "layer");
            T.Equal(SoundSpec.LoopOff, doc.Specs[3].Loop, "loop off");
            T.False(json.Contains("\"pitch\": 1") || json.Contains("\"loop\": \"auto\""), "defaults are left out");
            Object.DestroyImmediate(a);
            Object.DestroyImmediate(b);
        }

        [TkTest]
        static void ChecksOfTheProfile()
        {
            var p = Profile("TkTestSoundChecks", true);
            var clip = WavAsset("click");
            p.soundReplacements.Add(Row(Ev, clip));
            Issues.NoErrors(ModBuild.Check(p), "a good replacement");
            T.Equal(null, Issues.Find(ModBuild.Check(p), IssueLevel.Warning, "Sound replacement"), "no warning about it");

            p.soundReplacements[0].sound = "Shot";
            var i = Issues.Expect(ModBuild.Check(p), IssueLevel.Error, "a sound without event:/", "Sound replacement 1", "event:/");
            T.Equal(SoundExport.Field, i?.Path, "the issue is under the list");

            p.soundReplacements[0].sound = Ev;
            p.soundReplacements[0].clips.Clear();
            Issues.Expect(ModBuild.Check(p), IssueLevel.Error, "no clips", "Add at least one sound to Clips");
            p.soundReplacements[0].mode = TubeKitSoundMode.Mute;
            Issues.NoErrors(ModBuild.Check(p), "a mute needs no clip");

            p.soundReplacements[0].mode = TubeKitSoundMode.Replace;
            p.soundReplacements[0].clips.Add(null);
            Issues.Expect(ModBuild.Check(p), IssueLevel.Error, "an empty clip line", "sound 1 of its list is empty");
            p.soundReplacements[0].clips[0] = clip;

            p.soundReplacements[0].items = "own:NotThere";
            Issues.Expect(ModBuild.Check(p), IssueLevel.Error, "own: of no item", "own:NotThere is not one of the profile's items");
            p.soundReplacements[0].items = "own:SoundProp, G17Gen3";
            Issues.NoErrors(ModBuild.Check(p), "own: of the profile's item and a game item");

            p.soundReplacements[0].volume = new Vector2(2f, 1f);
            Issues.Expect(ModBuild.Check(p), IssueLevel.Error, "a volume range upside down", "Volume");
            p.soundReplacements[0].volume = Vector2.one;

            p.tubeKitVersion = "0.9.0";
            Issues.Expect(ModBuild.Check(p), IssueLevel.Warning, "an older TubeKit Version", "Sound replacements need TubeKit " + SoundExport.SoundsVersion);
        }

        [TkTest]
        static void ASoundOnlyMod()
        {
            var p = Profile("TkTestSoundsOnly", false);
            Issues.ExpectWarningOrError(ModBuild.Check(p), "no items and no sounds", "item");
            p.soundReplacements.Add(Row(Ev, WavAsset("shot")));
            var issues = ModBuild.Check(p);
            Issues.NoErrors(issues, "a mod of sound replacements alone");
            var r = ModBuild.Prepare(p);
            T.Need(r != null && r.Ok, "Prepare wrote the mod: " + Issues.Text(r?.Issues));
            string items = Path.Combine(r.BuildFolder, "items");
            T.False(File.Exists(Path.Combine(items, "items.json")), "no item package");
            string json = Path.Combine(items, "sounds.json");
            T.Need(File.Exists(json), "items\\sounds.json is written");
            T.True(File.Exists(Path.Combine(items, "sounds", "shot.wav")), "the WAV file is shipped as it is");
            var doc = Read(File.ReadAllText(json), items);
            T.Equal(null, doc.Error, "TubeKit's reader reads it");
            T.True(doc.Specs.Count == 1 && doc.Specs[0].Valid && doc.Specs[0].Files.Single() == "sounds/shot.wav", "one replacement with its file");
            string plugin = File.ReadAllText(Path.Combine(r.BuildFolder, "src", ModSource.PluginFile));
            T.True(plugin.Contains("items/items.json") && plugin.Contains("Package == null"), "the plugin loads no package when there is none");
        }

        [TkTest]
        static void ItemsAndSoundsTogether()
        {
            var p = Profile("TkTestItemsAndSounds", true);
            var clip = WavAsset("thud");
            var row = Row(Ev, clip);
            row.items = "own:SoundProp";
            p.soundReplacements.Add(row);
            var r = ModBuild.Prepare(p);
            T.Need(r != null && r.Ok, "Prepare wrote the mod: " + Issues.Text(r?.Issues));
            string items = Path.Combine(r.BuildFolder, "items");
            T.True(File.Exists(Path.Combine(items, "items.json")), "the item package");
            T.True(File.Exists(Path.Combine(items, "sounds.json")) && File.Exists(Path.Combine(items, "sounds", "thud.wav")), "and the sounds beside it");
            // without replacements a later build leaves no sounds.json behind
            p.soundReplacements.Clear();
            r = ModBuild.Prepare(p);
            T.Need(r != null && r.Ok, "Prepare again: " + Issues.Text(r?.Issues));
            T.False(File.Exists(Path.Combine(items, "sounds.json")) || Directory.Exists(Path.Combine(items, "sounds")), "no sounds.json is left from before");
        }

        [TkTest]
        static void PickRows()
        {
            var p = Profile("TkTestSoundPicks", true);
            var rows = SoundExport.ItemRows(p);
            T.True(rows.Count > 0 && rows[0].Value == "own:SoundProp", "the profile's own item comes first, as own:<ID>");
            var row = PackageJson.Parse("{\"id\": \"event:/x\", \"seconds\": 0.4, \"loops\": true, \"usedBy\": [\"A.shots\", \"B.shots\", \"C.shots\", \"D.shots\"]}");
            T.Equal("0.4 s, loops, A.shots, B.shots, C.shots, and 1 more", ContentList.SoundLabel(row), "a sound's label in the search list");
            T.Equal(null, ContentList.SoundLabel(PackageJson.Parse("{\"id\": \"event:/x\"}")), "no label without its fields");
            T.Equal("own:A, G17Gen3", SoundExport.Append("own:A", "G17Gen3"), "a pick adds to the list");
            T.Equal("own:A", SoundExport.Append("own:A", "own:A"), "and never twice");
            T.Equal("shot_one", SoundExport.FileName("shot one"), "a file name from a clip's name");
        }
    }
}
