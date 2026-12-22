// Offline test of the Bundles module's Unity-free parts: the bundle header reader (src\Bundles\Backend\BundleHeader.cs)
// on the test mod's bundles and on made-up files, and the reasons (BundleReasons.cs). Run on RETUBED's .NET by
// test_bundles.py.     dotnet BundlesTest.dll <tests\bundles\mod> <scratch folder>
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TubeKit.Backend;

static class BundlesTest
{
    static int pass, fail;

    static bool Check(string what, bool ok, string detail = "")
    {
        detail = detail ?? "";
        if (ok) pass++; else fail++;
        Console.WriteLine($"{(ok ? "PASS" : "FAIL")} {what}{(detail.Length > 0 ? ": " + detail : "")}");
        return ok;
    }

    static string Describe(BundleHeader h) =>
        $"{h.Signature} v{h.FormatVersion} Unity {h.UnityRevision ?? "?"} target {h.Platform}{(h.Note != null ? " (" + h.Note + ")" : "")}";

    static int Main(string[] args)
    {
        string mod = Path.GetFullPath(args[0]);
        string scratch = Path.GetFullPath(args.Length > 1 ? args[1] : "scratch");
        Directory.CreateDirectory(scratch);
        try
        {
            Headers(mod, scratch);
            Reasons();
        }
        catch (Exception e) { Check("the test ran to the end", false, e.ToString()); }
        Console.WriteLine($"{pass} passed, {fail} failed");
        return fail == 0 ? 0 : 1;
    }

    static void Headers(string mod, string scratch)
    {
        var good = BundleHeader.Read(Path.Combine(mod, "myshaders.bundle"));
        Check("the good bundle: UnityFS, Unity 6000.3.3f1, StandaloneWindows64",
              good.IsBundle && good.IsUnityFS && good.UnityRevision == "6000.3.3f1" && good.Platform == BundleHeader.StandaloneWindows64, Describe(good));
        var android = BundleHeader.Read(Path.Combine(mod, "tk_android.bundle"));
        Check("the Android bundle: build target 13", android.IsUnityFS && android.Platform == 13, Describe(android));
        Check("platform names", BundleHeader.PlatformName(13) == "Android" && BundleHeader.PlatformName(19) == "StandaloneWindows64" && BundleHeader.PlatformName(99) == "build target 99");
        var copy = BundleHeader.Read(Path.Combine(mod, "tk_copy.bundle"));
        Check("the copy: StandaloneWindows64", copy.Platform == 19, Describe(copy));

        string text = Path.Combine(scratch, "notes.bundle");
        File.WriteAllText(text, "this is not a bundle");
        var t = BundleHeader.Read(text);
        Check("a text file is not a bundle", !t.IsBundle, Describe(t));
        string empty = Path.Combine(scratch, "empty.bundle");
        File.WriteAllBytes(empty, new byte[0]);
        Check("an empty file is not a bundle", !BundleHeader.Read(empty).IsBundle);
        string cut = Path.Combine(scratch, "cut.bundle");
        File.WriteAllBytes(cut, File.ReadAllBytes(Path.Combine(mod, "myshaders.bundle")).Take(60).ToArray());
        var c = BundleHeader.Read(cut);
        Check("a cut-short bundle still names its Unity, its target unknown", c.IsUnityFS && c.UnityRevision == "6000.3.3f1" && c.Platform == -1 && c.Note != null, Describe(c));
        // a bundle header of the first game's Unity: the signature and version only
        string old = Path.Combine(scratch, "h3vr.bundle");
        var hdr = new List<byte>();
        hdr.AddRange(System.Text.Encoding.ASCII.GetBytes("UnityFS\0"));
        hdr.AddRange(new byte[] { 0, 0, 0, 6 });
        hdr.AddRange(System.Text.Encoding.ASCII.GetBytes("5.x.x\0" + "5.6.3p1\0"));
        hdr.AddRange(new byte[40]);
        File.WriteAllBytes(old, hdr.ToArray());
        var o = BundleHeader.Read(old);
        Check("a first-game bundle names Unity 5.6.3p1", o.IsUnityFS && o.UnityRevision == "5.6.3p1", Describe(o));
        Check("a missing file is not a bundle", !BundleHeader.Read(Path.Combine(scratch, "nothing.bundle")).IsBundle);

        // the LZ4 decoder on a literal-only block and a block with a match
        var lit = BundleHeader.Lz4(new byte[] { 0x30, 1, 2, 3 }, 3);
        Check("LZ4 literals", lit.SequenceEqual(new byte[] { 1, 2, 3 }));
        var rep = BundleHeader.Lz4(new byte[] { 0x14, (byte)'a', 1, 0, 0x50, (byte)'b', (byte)'c', (byte)'d', (byte)'e', (byte)'f' }, 14);
        Check("LZ4 match", System.Text.Encoding.ASCII.GetString(rep) == "aaaaaaaaabcdef", System.Text.Encoding.ASCII.GetString(rep));
    }

    static void Reasons()
    {
        string g = "6000.3.3f1";
        Check("missing", BundleReasons.Missing("a.bundle", "C:\\RETUBED\\x") == "a.bundle is missing from C:\\RETUBED\\x. Install the mod again from its zip.");
        Check("wrong platform", BundleReasons.WrongPlatform("a.bundle", "Android", g) ==
              "a.bundle was built for Android, not for StandaloneWindows64. Build it again for StandaloneWindows64 with Unity 6000.3.3f1.");
        var wu = BundleReasons.WrongUnity("a.bundle", "2022.3.10f1", g);
        Check("wrong Unity", wu == "a.bundle was built with Unity 2022.3.10f1, and the game runs Unity 6000.3.3f1. Build it again with Unity 6000.3.3f1 for StandaloneWindows64.", wu);
        Check("a first-game bundle points to the converter", BundleReasons.WrongUnity("a.bundle", "5.6.3p1", g).EndsWith("Port its content with TubeKit's converter."));
        Check("did not load, same Unity", BundleReasons.DidNotLoad("a.bundle", g, g) == "a.bundle did not load. Build it with Unity 6000.3.3f1 for StandaloneWindows64, with Vulkan in the graphics APIs.");
        Check("did not load, other Unity", BundleReasons.DidNotLoad("a.bundle", "2021.3.1f1", g).StartsWith("a.bundle was built with Unity 2021.3.1f1"));
        var s1 = BundleReasons.Shaders("a.bundle", new[] { "Hidden/X" }, new string[0]);
        Check("a missing required shader", s1 == "a.bundle loaded, but it has no shader Hidden/X. Check the shader names in the bundle.", s1);
        var s2 = BundleReasons.Shaders("a.bundle", new string[0], new[] { "Hidden/A", "Hidden/B" });
        Check("unsupported shaders", s2 == "a.bundle loaded, but shaders Hidden/A and Hidden/B cannot run on this PC. Build its shaders for URP 17.3 with Vulkan in the graphics APIs, and give their passes no LightMode tag.", s2);
        var s3 = BundleReasons.Shaders("a.bundle", new[] { "X", "Y", "Z" }, new[] { "A" });
        Check("both", s3.StartsWith("a.bundle loaded, but it has no shader X, Y, or Z, and shader A cannot run on this PC."), s3);
        Check("nothing wrong", BundleReasons.Shaders("a.bundle", new string[0], null) == null);
        Check("graphics API", BundleReasons.WrongGraphicsApi("a.bundle", "OpenGLCore") == "a.bundle holds shaders, and the game runs on OpenGLCore. Mod shaders work on Vulkan and Direct3D 11 only.");
        var u1 = BundleReasons.FromUnityLog("a.bundle", new[] { "The file can not be loaded because it was created for another build target that is not compatible with this platform.\nPlease make sure to build AssetBundles using the build target platform that it is used by.\nFile's Build target is: 13" }, g, g);
        Check("Unity's platform error", u1 == BundleReasons.WrongPlatform("a.bundle", "Android", g), u1);
        var u2 = BundleReasons.FromUnityLog("a.bundle", new[] { "The AssetBundle 'x' can't be loaded because another AssetBundle with the same files is already loaded." }, g, g);
        Check("Unity's same-files error", u2 == BundleReasons.SameContents("a.bundle"), u2);
        Check("Unity's other errors leave the general reason", BundleReasons.FromUnityLog("a.bundle", new[] { "Something else" }, g, g) == null);
        Check("no semicolons or dashes in the reasons", !new[] { wu, s1, s2, s3, u1, u2 }.Any(x => x.Contains(";") || x.Contains(" - ") || x.Contains("\u2014")));
    }
}
