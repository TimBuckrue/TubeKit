// The offline checks of sound replacement, compiled with src\Sounds\Backend\SoundFile.cs, SoundRules.cs, and the item
// package's JSON reader (none needs Unity or the game) and run on RETUBED's .NET by test_sounds.py.
// Usage: SoundsOffline read <folder>     each *.sounds.json in the folder read and checked, one JSON line each. A
//                                         file's sound files are looked up in the folder beside it
//        SoundsOffline checks             the checks of its own, one line each, exit code 0 only when all passed
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using TubeKit.Backend;

static class SoundsOffline
{
    static int passed, failed;

    static void Check(string what, bool ok, string detail = "")
    {
        if (ok) passed++; else failed++;
        Console.WriteLine($"{(ok ? "PASS" : "FAIL")} {what}{(detail.Length > 0 ? ": " + detail : "")}");
    }

    static int Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        if (args.Length == 2 && args[0] == "read") return Read(args[1]);
        try
        {
            Keys();
            Matching();
            Choice();
            Code();
            Wavs();
        }
        catch (Exception e) { Check("the checks ran to the end", false, e.ToString()); }
        Console.WriteLine($"sounds offline: {passed} passed, {failed} failed");
        return failed == 0 ? 0 : 1;
    }

    static AudioInfo Inspect(string folder, string rel)
    {
        string full = Path.Combine(folder, rel.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(full)) return null;
        var all = File.ReadAllBytes(full);
        var head = all.Take(SoundFile.HeadBytes).ToArray();
        return SoundFile.Inspect(Path.GetFileName(full), head, all.LongLength);
    }

    // ------------------------------------------------------------------------------------------------ the vectors
    static int Read(string folder)
    {
        foreach (var path in Directory.GetFiles(folder, "*.sounds.json").OrderBy(p => p, StringComparer.Ordinal))
        {
            var doc = SoundFile.Read(File.ReadAllText(path), rel => Inspect(folder, rel));
            var line = new Dictionary<string, object>
            {
                ["name"] = Path.GetFileName(path).Replace(".sounds.json", ""),
                ["error"] = doc.Error,
                ["messages"] = doc.Messages.Select(m => new[] { m.Word, m.Text }).ToList(),
                ["specs"] = doc.Specs.Select(s => new Dictionary<string, object>
                {
                    ["index"] = s.Index, ["sound"] = s.Sound, ["valid"] = s.Valid, ["files"] = s.Files, ["items"] = s.Items,
                    ["levels"] = s.Levels, ["surfaces"] = s.Surfaces, ["line"] = s.Line, ["mode"] = s.Mode, ["loop"] = s.Loop,
                    ["volume"] = new[] { (double)s.VolumeMin, (double)s.VolumeMax }, ["pitch"] = new[] { (double)s.PitchMin, (double)s.PitchMax },
                    ["minDistance"] = s.MinDistance.HasValue ? (double?)s.MinDistance.Value : null,
                    ["maxDistance"] = s.MaxDistance.HasValue ? (double?)s.MaxDistance.Value : null,
                    ["priority"] = s.Priority, ["specificity"] = s.Specificity,
                    ["seconds"] = s.FileInfo.Select(i => Math.Round(i.Seconds, 4)).ToList(),
                }).ToList(),
            };
            Console.WriteLine(JsonSerializer.Serialize(line));
        }
        return 0;
    }

    // ------------------------------------------------------------------------------------------------ its own checks
    static void Keys()
    {
        const string id = "{01234567-89ab-cdef-0123-456789abcdef}";
        Check("an ID in braces is a sound name", SoundFile.IsSoundName(id) && SoundFile.IsGuid(id));
        Check("event:/ and a name is a sound name", SoundFile.IsSoundName("event:/A/B") && !SoundFile.IsSoundName("event:/") && !SoundFile.IsSoundName("A/B"));
        Check("an ID parses and prints the same", SoundKey.TryParse(id, out var k) && k.ToString() == id, k.ToString());
        Check("two parses of one ID are equal keys", SoundKey.TryParse(id.ToUpperInvariant(), out var k2) && k2.Equals(k) && k2.GetHashCode() == k.GetHashCode());
        var g = new Guid(id).ToByteArray();
        Check("the key holds the Windows GUID layout, four little-endian whole numbers", k.A == BitConverter.ToInt32(g, 0) && k.D == BitConverter.ToInt32(g, 12));
        Check("a name without braces is no key", !SoundKey.TryParse("01234567-89ab-cdef-0123-456789abcdef", out _));
    }

    static SoundRule Rule(string mod, long order, Action<SoundSpec> set)
    {
        var s = new SoundSpec { Sound = "event:/x" };
        s.Files.Add("a.wav");
        set?.Invoke(s);
        return new SoundRule { Spec = s, ModName = mod, ModModule = mod.ToLowerInvariant() + ".mod", Order = order };
    }

    static void Matching()
    {
        var gun = new SoundContext { Item = "extref://footlong.base/G17Gen3", Level = "extref://footlong.base/Scene/Sandbox_IndoorRange" };
        var none = new SoundContext();
        var everywhere = Rule("A", 1, null);
        Check("a rule with no scope fits every sound", SoundRules.Fits(everywhere, gun) && SoundRules.Fits(everywhere, none));
        var g17 = Rule("A", 2, s => s.Items.Add("G17Gen3"));
        Check("a game item by its ID fits that item only", SoundRules.Fits(g17, gun) && !SoundRules.Fits(g17, none) &&
              !SoundRules.Fits(g17, new SoundContext { Item = "extref://footlong.base/M1911A1" }));
        Check("a game item's ID fits in any case", SoundRules.ItemIs("extref://footlong.base/G17Gen3", "g17gen3", g17));
        Check("a game item by its full content ID", SoundRules.ItemIs("extref://footlong.base/G17Gen3", "extref://footlong.base/G17Gen3", g17));
        Check("a game ID never fits a mod's item of the same name", !SoundRules.ItemIs("extref://a.mod/Item/G17Gen3", "G17Gen3", g17));
        Check("a game item with a path fits by its last part", SoundRules.ItemIs("extref://footlong.base/Item/Belt_Civ", "Belt_Civ", g17) &&
              SoundRules.ItemIs("extref://footlong.base/Item/Belt_Civ", "Item/Belt_Civ", g17));
        var own = Rule("A", 3, s => s.Items.Add("own:MyPistol"));
        Check("own:<id> fits the mod's item by its default content ID", SoundRules.ItemIs("extref://a.mod/Item/MyPistol", "own:MyPistol", own));
        own.OwnItem = id => id == "MyPistol" ? "extref://kept.from.before/Item/Pistol" : null;
        Check("own:<id> fits the mod's item by the content ID its package keeps", SoundRules.ItemIs("extref://kept.from.before/Item/Pistol", "own:MyPistol", own));
        Check("own:<id> never fits another mod's item", !SoundRules.ItemIs("extref://b.mod/Item/MyPistol", "own:MyPistol", own));
        var range = Rule("A", 4, s => s.Levels.Add("Sandbox_IndoorRange"));
        Check("a level by its last part", SoundRules.Fits(range, gun) && !SoundRules.Fits(range, none));
        Check("a level by Scene/ and its name", SoundRules.LevelIs(gun.Level, "Scene/Sandbox_IndoorRange"));
        var metal = Rule("A", 5, s => s.Surfaces.Add("Metal"));
        Check("a surface fits an impact on it only", SoundRules.Fits(metal, new SoundContext { Surface = "metal" }) &&
              !SoundRules.Fits(metal, new SoundContext { Surface = "Wood" }) && !SoundRules.Fits(metal, none));
        var line = Rule("A", 6, s => s.Line = "Line_01");
        Check("a line fits that voice line only, in its case", SoundRules.Fits(line, new SoundContext { Line = "Line_01" }) &&
              !SoundRules.Fits(line, new SoundContext { Line = "line_01" }) && !SoundRules.Fits(line, none));
        var both = Rule("A", 7, s => { s.Items.Add("G17Gen3"); s.Levels.Add("Hub"); });
        Check("every scope must fit", !SoundRules.Fits(both, gun));
        Check("the item a heard line names: a game item's ID", SoundRules.ItemName(gun.Item) == "G17Gen3" &&
              SoundRules.ItemName("extref://a.mod/Item/X") == "extref://a.mod/Item/X" && SoundRules.ItemName(null) == null);
    }

    static void Choice()
    {
        var gun = new SoundContext { Item = "extref://footlong.base/G17Gen3" };
        var all = Rule("A", 1, null);
        var g17 = Rule("A", 2, s => s.Items.Add("G17Gen3"));
        var later = Rule("B", 3, null);
        var rules = new List<SoundRule> { g17, all, later };
        Check("an item's replacement wins over one everywhere, whatever the order", SoundRules.Choose(rules, gun, out _, out _) == g17);
        Check("with no item, the one registered later wins", SoundRules.Choose(rules, new SoundContext(), out var a, out var b) == later);
        Check("two mods that tie make a tie report", a == later && b == all);
        var high = Rule("A", 1, s => s.Priority = 5);
        Check("a higher priority wins over later", SoundRules.Choose(new List<SoundRule> { high, later }, new SoundContext(), out a, out _) == high && a == null);
        later.On = false;
        Check("a rule that is off is passed over", SoundRules.Choose(new List<SoundRule> { all, later }, new SoundContext(), out _, out _) == all);
        all.On = false;
        Check("with every rule off, the game's own sound plays", SoundRules.Choose(new List<SoundRule> { all, later }, new SoundContext(), out _, out _) == null);
        Check("no rules, no choice", SoundRules.Choose(null, gun, out _, out _) == null);
        var same = Rule("A", 9, null);
        var sameMod = Rule("A", 10, null);
        SoundRules.Choose(new List<SoundRule> { same, sameMod }, new SoundContext(), out a, out _);
        Check("two of one mod make no tie report", a == null);

        var r = Rule("A", 11, s => { s.Files.Add("b.wav"); s.Files.Add("c.wav"); });
        int last = -1;
        bool repeat = false, inRange = true;
        var seen = new HashSet<int>();
        for (int i = 0; i < 300; i++)
        {
            int k = r.PickFile(3);
            if (k == last) repeat = true;
            if (k < 0 || k > 2) inRange = false;
            seen.Add(k);
            last = k;
        }
        Check("three files: each is picked, never the same twice in a row", !repeat && inRange && seen.Count == 3);
        bool volOk = true;
        for (int i = 0; i < 200; i++) { float v = r.Pick(0.8f, 1.2f); if (v < 0.8f || v > 1.2f) volOk = false; }
        Check("a random volume stays in its range", volOk && r.Pick(0.5f, 0.5f) == 0.5f);
        Check("an impact's volume follows its intensity", Math.Abs(SoundRules.ImpactVolume(0f) - 0.2f) < 1e-6 && SoundRules.ImpactVolume(1f) == 1f &&
              SoundRules.ImpactVolume(5f) == 1f && SoundRules.ImpactVolume(float.NaN) == 1f);
        Check("the heard line names the item, surface, line, and replacer",
              SoundRules.HeardLine("event:/x", new SoundContext { Item = "extref://footlong.base/G17Gen3", Line = "L" }, "My Mod") == "sound event:/x, on G17Gen3, line L (replaced by My Mod)");
    }

    /// <summary>a replacement made in code is checked by the same rules, with full paths allowed</summary>
    static void Code()
    {
        var s = new SoundSpec { Sound = "event:/x" };
        s.Files.Add(@"C:\MyMod\shot.wav");
        var msgs = new List<SoundMessage>();
        SoundFile.Check(s, null, msgs);
        Check("code may give a full path", s.Valid, string.Join(" | ", msgs));
        Check("its label names the sound", s.Label == "the replacement of event:/x");
        var bad = new SoundSpec { Sound = "Shot", VolumeMin = 5f, VolumeMax = 5f };
        bad.Files.Add("shot.mp3");
        msgs.Clear();
        SoundFile.Check(bad, null, msgs);
        Check("a bad name, a bad file, and a bad volume are three errors", !bad.Valid && msgs.Count(m => m.Severity == SoundSeverity.Error) == 3, string.Join(" | ", msgs));
        var clipOnly = new SoundSpec { Sound = "event:/x", Clips = 1 };
        msgs.Clear();
        SoundFile.Check(clipOnly, null, msgs);
        Check("a clip alone is enough", clipOnly.Valid, string.Join(" | ", msgs));
        var mute = new SoundSpec { Sound = "event:/x", Mode = SoundSpec.Mute };
        msgs.Clear();
        SoundFile.Check(mute, null, msgs);
        Check("mute needs no file", mute.Valid && msgs.Count == 0, string.Join(" | ", msgs));
    }

    static byte[] Wav(int channels, int rate, int bits, int frames, int format = 1)
    {
        int block = channels * bits / 8;
        var ms = new MemoryStream();
        var w = new BinaryWriter(ms);
        w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + frames * block); w.Write(Encoding.ASCII.GetBytes("WAVE"));
        w.Write(Encoding.ASCII.GetBytes("fmt ")); w.Write(16); w.Write((short)format); w.Write((short)channels); w.Write(rate);
        w.Write(rate * block); w.Write((short)block); w.Write((short)bits);
        w.Write(Encoding.ASCII.GetBytes("data")); w.Write(frames * block); w.Write(new byte[frames * block]);
        return ms.ToArray();
    }

    static void Wavs()
    {
        var a = Wav(1, 48000, 16, 24000);
        var i = SoundFile.Inspect("a.wav", a, a.Length);
        Check("a mono 16-bit WAV of half a second", i.Problem == null && i.Channels == 1 && i.Rate == 48000 && Math.Abs(i.Seconds - 0.5) < 1e-9, i.Problem ?? i.Seconds.ToString());
        var f = Wav(2, 44100, 32, 44100, 3);
        i = SoundFile.Inspect("f.wav", f, f.Length);
        Check("a stereo float WAV of one second", i.Problem == null && i.Channels == 2 && Math.Abs(i.Seconds - 1.0) < 1e-9, i.Problem ?? "");
        var adpcm = Wav(1, 22050, 4, 100, 2);
        i = SoundFile.Inspect("x.wav", adpcm, adpcm.Length);
        Check("a compressed WAV is refused with the fix", i.Problem == "its encoding is not PCM or float. Save it as 16-bit PCM", i.Problem ?? "");
        var empty = Wav(1, 48000, 16, 0);
        i = SoundFile.Inspect("e.wav", empty, empty.Length);
        Check("a WAV with no sound is refused", i.Problem == "it holds no sound", i.Problem ?? "");
        i = SoundFile.Inspect("n.wav", Encoding.ASCII.GetBytes("this is not a sound file at all"), 31);
        Check("text named .wav is refused", i.Problem == "it is not a WAV file", i.Problem ?? "");
        var ogg = Encoding.ASCII.GetBytes("OggS\0\x02\0\0\0\0\0\0\0\0\x01vorbis\0\0");
        i = SoundFile.Inspect("o.ogg", ogg, 1000);
        Check("an OGG Vorbis header is read, its length unknown", i.Problem == null && i.Kind == AudioInfo.Ogg && i.Seconds < 0, i.Problem ?? "");
        var opus = Encoding.ASCII.GetBytes("OggS\0\x02\0\0\0\0\0\0\0\0\x01OpusHead\0\0");
        i = SoundFile.Inspect("o.ogg", opus, 1000);
        Check("an OGG that is not Vorbis is refused", i.Problem == "it is an OGG file, but not OGG Vorbis", i.Problem ?? "");
    }
}
