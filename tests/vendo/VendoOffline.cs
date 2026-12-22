// The Vendo module's offline checks, compiled with src\Vendo\Backend\VendoMath.cs and VendoHomeRules.cs (which need
// neither Unity nor the game) and run on RETUBED's .NET by test_vendo.py.
// Usage: VendoOffline <h3vr_spawner_folders.json> [TubeKit.dll]
// With TubeKit.dll, the folder reference parser and the Tasks module's cache rule are checked in the built library too.
// Prints one line per check and exits 0 only when every check passed.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.Json;
using TubeKit.Backend;

static class VendoOffline
{
    static int passed, failed;

    static void Check(string what, bool ok, string detail = "")
    {
        if (ok) passed++; else failed++;
        Console.WriteLine($"{(ok ? "PASS" : "FAIL")} {what}{(detail.Length > 0 ? ": " + detail : "")}");
    }

    static int Main(string[] args)
    {
        try
        {
            Pictures();
            Squeeze();
            Files();
            Stamps();
            Ids();
            Paths();
            States();
            Buttons();
            Table(args.Length > 0 ? args[0] : null);
            if (args.Length > 1) Built(args[1]);
        }
        catch (Exception e) { Check("the checks ran to the end", false, e.ToString()); }
        Console.WriteLine($"vendo offline: {passed} passed, {failed} failed");
        return failed == 0 ? 0 : 1;
    }

    const int W = VendoMath.IconW, H = VendoMath.IconH;

    static byte[] Blank(bool opaqueBlack)
    {
        var px = new byte[W * H * 4];
        if (opaqueBlack) for (int i = 0; i < W * H; i++) px[i * 4 + 3] = 255;
        return px;
    }

    static void Rect(byte[] px, int x0, int y0, int w, int h, byte r, byte g, byte b)
    {
        for (int y = y0; y < y0 + h; y++)
            for (int x = x0; x < x0 + w; x++)
            {
                int p = (y * W + x) * 4;
                px[p] = r; px[p + 1] = g; px[p + 2] = b; px[p + 3] = 255;
            }
    }

    static (int r, int g, int b, int a) At(byte[] px, int x, int y)
    {
        int p = (y * W + x) * 4;
        return (px[p], px[p + 1], px[p + 2], px[p + 3]);
    }

    static void Pictures()
    {
        // an item drawn on a clear background (alpha kept)
        var px = Blank(false);
        Rect(px, 400, 200, 200, 100, 200, 30, 30);
        Check("a clear background is read from the alpha", !VendoMath.IsKeyed(px));
        bool got = VendoMath.Outline(px, W, H, out int x0, out int y0, out int bw, out int bh);
        Check("the outline is the drawn box", got && x0 == 400 && y0 == 200 && bw == 200 && bh == 100, $"{x0},{y0} {bw}x{bh}");
        var outp = VendoMath.Compose(px, W, H, out string how);
        var corner = At(outp, 2, H - 3);
        bool allOpaque = true;
        for (int i = 0; i < W * H; i++) if (outp[i * 4 + 3] != 255) { allOpaque = false; break; }
        Check("the composed picture is opaque", allOpaque);
        Check("the ground is the VendO's gray (134, 134, 132) with a fine grain", Math.Abs(corner.r - 134) <= 6 && Math.Abs(corner.b - 132) <= 6, corner.ToString());
        Check("the item keeps its color", At(outp, 500, 250) == (200, 30, 30, 255), At(outp, 500, 250).ToString());
        // the shadow: below and to the right of the item (rows count from the bottom), not above and to the left
        var below = At(outp, 605, 195);
        var above = At(outp, 390, 308);
        Check("the soft shadow falls below and to the right", below.r < 125 && above.r > 128, $"below right {below}, above left {above}");
        Check("the composition says how it read the outline", how == "outline from the alpha", how);

        // the pipeline kept no alpha: the item is what is not the clear color
        var keyed = Blank(true);
        Rect(keyed, 100, 100, 50, 40, 90, 90, 90);
        Check("an opaque background is read from the color", VendoMath.IsKeyed(keyed));
        got = VendoMath.Outline(keyed, W, H, out x0, out y0, out bw, out bh);
        Check("the outline from the color is the drawn box", got && x0 == 100 && y0 == 100 && bw == 50 && bh == 40, $"{x0},{y0} {bw}x{bh}");
        VendoMath.Compose(keyed, W, H, out how);
        Check("the composition reads it from the color", how == "outline from the color", how);
        Check("an empty picture has no outline", !VendoMath.Outline(Blank(false), W, H, out _, out _, out _, out _));

        // refit: the outline centered at 83 % of the height
        float size = 1f, aspect = VendoMath.ShownAspect;
        VendoMath.Refit(400, 200, 200, 100, W, H, size, aspect, 0.83f, 0.92f, out float right, out float up, out float ns);
        float heightPx = 100f * size / ns;
        float uy = 2f * size / H, ux = 2f * size * aspect / W;
        float cx = (400 + 599) * 0.5f - (W - 1) * 0.5f, cy = (200 + 299) * 0.5f - (H - 1) * 0.5f;
        Check("refit fills 83 % of the height", Math.Abs(heightPx - 0.83f * H) < 0.5f, $"{heightPx:F1} px of {H}");
        Check("refit moves the camera onto the outline's center", Math.Abs(right - cx * ux) < 1e-5f && Math.Abs(up - cy * uy) < 1e-5f, $"right {right}, up {up}");
        // a long item: the width limit wins
        VendoMath.Refit(10, 240, 1000, 30, W, H, size, aspect, 0.83f, 0.92f, out _, out _, out ns);
        float widthPx = 1000f * size / ns;
        Check("refit keeps a long item within 92 % of the width", Math.Abs(widthPx - 0.92f * W) < 0.5f && 30f * size / ns < 0.83f * H, $"{widthPx:F1} px of {W}");
        Check("the first fit holds the box with a margin", Math.Abs(VendoMath.FirstFit(3f, 0.5f, 3f) - 1.12f) < 1e-5f && Math.Abs(VendoMath.FirstFit(1f, 0.5f, 3f) - 0.56f) < 1e-5f);
    }

    static void Squeeze()
    {
        // the stretch the VendO applies, and the drawing rule that undoes it
        Check("a square drawn at 3:1 into 1024 x 512 shows square at the VendO's 3:1", Math.Abs(VendoMath.ShownRatioOfSquare(W, H, 3f, 3f) - 1f) < 1e-5f);
        Check("a square drawn true to 2:1 shows 1.5 times too wide (the stretch compensated)", Math.Abs(VendoMath.ShownRatioOfSquare(W, H, 2f, 3f) - 1.5f) < 1e-5f);
        Check("the stretch is 1.5", Math.Abs(VendoMath.Stretch - 1.5f) < 1e-6f);
        VendoMath.SqueezedSize(1536, 512, out int sw, out int sh);
        Check("a 1536 x 512 picture true to 3:1 is squeezed to 1024 x 512", sw == 1024 && sh == 512, $"{sw} x {sh}");
        // a 300 x 300 square in a true picture becomes 200 x 300, which the VendO shows 300 x 300 again
        int tw = 1536, th = 512;
        var src = new byte[tw * th * 4];
        for (int y = 100; y < 400; y++)
            for (int x = 600; x < 900; x++)
            {
                int p = (y * tw + x) * 4;
                src[p] = 255; src[p + 1] = 255; src[p + 2] = 255; src[p + 3] = 255;
            }
        var outp = VendoMath.Resample(src, tw, th, sw, sh);
        int minX = sw, maxX = -1;
        for (int x = 0; x < sw; x++)
            if (outp[(250 * sw + x) * 4 + 3] > 127) { minX = Math.Min(minX, x); maxX = Math.Max(maxX, x); }
        int width = maxX - minX + 1;
        Check("the squeezed square is 200 px wide and shows 300 px at 3:1", width == 200 && Math.Abs(width * VendoMath.Stretch - 300) < 1, $"{width} px");
        var flat = new byte[8 * 4 * 4];
        for (int i = 0; i < 32; i++) { flat[i * 4] = 10; flat[i * 4 + 1] = 120; flat[i * 4 + 2] = 250; flat[i * 4 + 3] = 255; }
        var r = VendoMath.Resample(flat, 8, 4, 5, 3);
        bool same = true;
        for (int i = 0; i < 15; i++) if (r[i * 4] != 10 || r[i * 4 + 1] != 120 || r[i * 4 + 2] != 250 || r[i * 4 + 3] != 255) same = false;
        Check("resampling keeps a flat color", same);
    }

    static void Files()
    {
        string cache = Path.Combine(Path.GetTempPath(), "tk_cache", "RailKit");
        Check("a drawn picture is vendo_<id>.png in the mod's cache by default",
              VendoMath.IconFilePath(cache, "ThingFlinger", null) == Path.Combine(cache, "vendo_ThingFlinger.png"));
        Check("a plain name stays in the cache folder", VendoMath.IconFilePath(cache, "x", "vendo_thing_flinger_3x1.png") == Path.Combine(cache, "vendo_thing_flinger_3x1.png"));
        string full = Path.Combine(Path.GetTempPath(), "elsewhere", "pic.png");
        Check("a full path is used as it is", VendoMath.IconFilePath(cache, "x", full) == full);
        Check("odd characters in an ID become underscores", VendoMath.IconFilePath(cache, "a b/c", null) == Path.Combine(cache, "vendo_a_b_c.png"));
        foreach (var n in new[] { "vendo_ThingFlinger.png", "vendo_thing_flinger_3x1.png", "vendo_light_Flashlight_side.png", "VENDO_x.PNG" })
            Check("a run-time picture: " + n, VendoMath.IsRunTimePicture(n));
        foreach (var n in new[] { "meshes.bin", "manifest.json", "tex/vendo_a.png", "vendo_a.jpg", "my_vendo_a.png", "" })
            Check("not a run-time picture: " + (n.Length == 0 ? "(empty)" : n), !VendoMath.IsRunTimePicture(n));
        Check("every default picture name is skipped by the cache check",
              VendoMath.IsSkippedByCacheCheck(cache, VendoMath.IconFilePath(cache, "Anything_1", null)));
        Check("a picture outside the cache folder cannot be taken for converted data", VendoMath.IsSkippedByCacheCheck(cache, full));
        Check("a picture named otherwise in the cache folder is flagged", !VendoMath.IsSkippedByCacheCheck(cache, Path.Combine(cache, "icon.png")));
        Check("a picture in a folder below the cache is flagged", !VendoMath.IsSkippedByCacheCheck(cache, Path.Combine(cache, "tex", "vendo_a.png")));
    }

    /// <summary>a PNG chunk with its length and CRC</summary>
    static byte[] Chunk(string type, byte[] data)
    {
        var c = new byte[12 + data.Length];
        c[0] = (byte)(data.Length >> 24); c[1] = (byte)(data.Length >> 16); c[2] = (byte)(data.Length >> 8); c[3] = (byte)data.Length;
        for (int i = 0; i < 4; i++) c[4 + i] = (byte)type[i];
        Array.Copy(data, 0, c, 8, data.Length);
        uint crc = VendoMath.Crc32(c, 4, 4 + data.Length);
        c[8 + data.Length] = (byte)(crc >> 24); c[9 + data.Length] = (byte)(crc >> 16); c[10 + data.Length] = (byte)(crc >> 8); c[11 + data.Length] = (byte)crc;
        return c;
    }

    /// <summary>a 1 x 1 PNG as an encoder writes it: the header, one data chunk, the end</summary>
    static byte[] TinyPng()
    {
        var parts = new List<byte>(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        parts.AddRange(Chunk("IHDR", new byte[] { 0, 0, 0, 1, 0, 0, 0, 1, 8, 6, 0, 0, 0 }));
        parts.AddRange(Chunk("IDAT", new byte[] { 0x78, 0x9C, 0x63, 0xF8, 0xCF, 0xC0, 0xF0, 0x1F, 0x00, 0x05, 0x00, 0x01, 0xFF }));
        parts.AddRange(Chunk("IEND", new byte[0]));
        return parts.ToArray();
    }

    /// <summary>
    /// the stamp a package item's drawn picture carries: kept in the PNG, read back, and changed by any change of the
    /// package's files or of TubeKit's build, so a kept picture of an earlier version of the item is drawn again
    /// </summary>
    static void Stamps()
    {
        Check("the chunk CRC is the PNG one (123456789 gives CBF43926)", VendoMath.Crc32(System.Text.Encoding.ASCII.GetBytes("123456789"), 0, 9) == 0xCBF43926u);
        var end = Chunk("IEND", new byte[0]);
        Check("the end chunk's CRC is AE 42 60 82", end[8] == 0xAE && end[9] == 0x42 && end[10] == 0x60 && end[11] == 0x82);
        var png = TinyPng();
        Check("a picture without a stamp has none", VendoMath.StampOf(png) == null);
        var stamped = VendoMath.WithStamp(png, "0123abcd0123abcd");
        Check("a stamped picture gives its stamp back", stamped != null && VendoMath.StampOf(stamped) == "0123abcd0123abcd");
        bool sameStart = stamped != null && stamped.Length > 33;
        for (int i = 0; sameStart && i < 33; i++) if (stamped[i] != png[i]) sameStart = false;
        bool sameEnd = stamped != null;
        for (int i = 1; sameEnd && i <= png.Length - 33; i++) if (stamped[stamped.Length - i] != png[png.Length - i]) sameEnd = false;
        Check("the stamp is a chunk after the header: the picture's own chunks are kept as they were", sameStart && sameEnd);
        // the inserted chunk's CRC is right: a reader that checks CRCs accepts the file
        int len = stamped == null ? 0 : (stamped[33] << 24) | (stamped[34] << 16) | (stamped[35] << 8) | stamped[36];
        uint crc = stamped == null ? 0 : VendoMath.Crc32(stamped, 37, 4 + len);
        uint have = stamped == null ? 1 : (uint)((stamped[41 + len] << 24) | (stamped[42 + len] << 16) | (stamped[43 + len] << 8) | stamped[44 + len]);
        Check("the stamp chunk carries a right CRC", stamped != null && crc == have, $"{crc:X8} against {have:X8}");
        Check("a file that is not a PNG has no stamp and takes none", VendoMath.StampOf(new byte[] { 1, 2, 3 }) == null && VendoMath.WithStamp(new byte[] { 1, 2, 3 }, "x") == null
              && VendoMath.StampOf(null) == null);
        Check("a stamp after the picture data is not read", VendoMath.StampOf(Join(png, Chunk("tEXt", System.Text.Encoding.ASCII.GetBytes(VendoMath.StampKey + "\0late")))) == null);
        var twice = VendoMath.WithStamp(VendoMath.WithStamp(png, "old"), "new");
        Check("the first stamp counts", twice != null && VendoMath.StampOf(twice) == "new");

        Check("a stamp is 16 hex digits and the same for the same parts",
              VendoMath.Stamp(new[] { "a", "b" }).Length == 16 && VendoMath.Stamp(new[] { "a", "b" }) == VendoMath.Stamp(new List<string> { "a", "b" }));
        Check("a stamp tells the parts apart", VendoMath.Stamp(new[] { "a", "b" }) != VendoMath.Stamp(new[] { "ab" }) && VendoMath.Stamp(new[] { "a", "b" }) != VendoMath.Stamp(new[] { "b", "a" }));

        string dir = Path.Combine(Path.GetTempPath(), "tk_vendo_stamp_" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(Path.Combine(dir, "tex"));
            File.WriteAllText(Path.Combine(dir, "items.json"), "{\"hide\": \"body\"}");
            File.WriteAllBytes(Path.Combine(dir, "tex", "body.f45t"), new byte[64]);
            var t0 = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
            File.SetLastWriteTimeUtc(Path.Combine(dir, "items.json"), t0);
            File.SetLastWriteTimeUtc(Path.Combine(dir, "tex", "body.f45t"), t0);
            string first = VendoMath.PackageStamp(dir, "Mag", "build1");
            Check("a package's stamp stays while nothing changes", first == VendoMath.PackageStamp(dir, "Mag", "build1"));
            Check("another item of the package has its own stamp", first != VendoMath.PackageStamp(dir, "Gun", "build1"));
            Check("another TubeKit build changes the stamp", first != VendoMath.PackageStamp(dir, "Mag", "build2"));
            File.WriteAllText(Path.Combine(dir, "items.json"), "{\"hide\": \"all\"}");
            File.SetLastWriteTimeUtc(Path.Combine(dir, "items.json"), t0);
            Check("a package file of another size changes the stamp", first != VendoMath.PackageStamp(dir, "Mag", "build1"));
            File.WriteAllText(Path.Combine(dir, "items.json"), "{\"hide\": \"body\"}");
            File.SetLastWriteTimeUtc(Path.Combine(dir, "items.json"), t0);
            Check("the same files give the same stamp again", first == VendoMath.PackageStamp(dir, "Mag", "build1"));
            File.SetLastWriteTimeUtc(Path.Combine(dir, "tex", "body.f45t"), t0.AddMinutes(5));
            Check("a texture written again changes the stamp", first != VendoMath.PackageStamp(dir, "Mag", "build1"));
            Check("a folder that does not exist still has a stamp", VendoMath.PackageStamp(Path.Combine(dir, "none"), "Mag", "build1").Length == 16);
        }
        finally { try { Directory.Delete(dir, true); } catch (Exception) { } }
    }

    static byte[] Join(byte[] png, byte[] chunk)
    {
        // the chunk just before the end chunk (12 bytes)
        var outp = new byte[png.Length + chunk.Length];
        Array.Copy(png, 0, outp, 0, png.Length - 12);
        Array.Copy(chunk, 0, outp, png.Length - 12, chunk.Length);
        Array.Copy(png, png.Length - 12, outp, png.Length - 12 + chunk.Length, 12);
        return outp;
    }

    static void Ids()
    {
        Check("a game folder ID gets the game's prefix", VendoMath.GameFolderId("ToolsAndToys") == "extref://footlong.base/ItemSpawnerFolder/ToolsAndToys");
        Check("a nested game folder ID", VendoMath.GameFolderId("Props/Target") == "extref://footlong.base/ItemSpawnerFolder/Props/Target");
        Check("a full folder ID stays", VendoMath.GameFolderId("extref://x.y/ItemSpawnerFolder/Z") == "extref://x.y/ItemSpawnerFolder/Z");
        Check("a game item ID has no kind segment", VendoMath.GameItemId("Laser_Nstar") == "extref://footlong.base/Laser_Nstar");
        Check("mod IDs are letters, digits, and underscores", VendoMath.IsModId("Thing_Flinger2") && !VendoMath.IsModId("Thing Flinger") && !VendoMath.IsModId("a/b") && !VendoMath.IsModId(""));
        Check("a content ID needs a module with a dot, a kind, and an ID",
              VendoMath.IsContentId("extref://yourname.railkit/Item/ThingFlinger") && !VendoMath.IsContentId("extref://mod/Item/X")
              && !VendoMath.IsContentId("extref://a.b/Item/") && !VendoMath.IsContentId("yourname.railkit/Item/X"));
        Check("a missing mass is 1 kg, a small one at least 1 g", VendoMath.Grams(0f) == 1000f && VendoMath.Grams(float.NaN) == 1000f && VendoMath.Grams(0.0001f) == 1f && VendoMath.Grams(5f) == 5000f);
        Check("an item needs an ID, a name, a spawn routine, and a content ID",
              VendoMath.CheckItem("A", "A", true, "extref://m.mod/Item/A") == null && VendoMath.CheckItem("A B", "A", true, "extref://m.mod/Item/A") != null
              && VendoMath.CheckItem("A", "", true, "extref://m.mod/Item/A") != null && VendoMath.CheckItem("A", "A", false, "extref://m.mod/Item/A") != null);
        Check("a folder needs an ID, a name, and a parent",
              VendoMath.CheckFolder("F", "F", true, "extref://m.mod/ItemSpawnerFolder/F") == null && VendoMath.CheckFolder("F", "F", false, "extref://m.mod/ItemSpawnerFolder/F") != null);
    }

    /// <summary>a few folders as the game's tree has them (ID, parent, shown name), for the path rules. TubeKit holds no
    /// list of the game's folders: the game gives the real tree at run time (VendoBackend.AllFolders)</summary>
    static List<FolderNode> Load()
    {
        var list = new List<FolderNode>();
        foreach (var (id, parent, name) in new[]
        {
            ("ToolsAndToys", "Root", "Tools and Toys"), ("ToolsAndToys/Gadgets", "ToolsAndToys", "Gadgets"),
            ("Attachments", "Root", "Attachments"), ("Attachments/LaserAimingDevice", "Attachments", "Laser Aiming Device"),
            ("Props", "Root", "Props"), ("Props/Target", "Props", "Target"),
        })
            list.Add(new FolderNode { Id = VendoMath.GameFolderId(id), Parent = VendoMath.GameFolderId(parent), Name = name });
        return list;
    }

    static void Paths()
    {
        var folders = Load();
        string root = VendoMath.RootFolder;
        var got = VendoMath.ResolvePath("Tools and Toys/My Mod", folders, root, out var missing);
        Check("a path finds the game's folder by its shown name and lists what is missing",
              got == VendoMath.ToolsAndToys && missing.Count == 1 && missing[0] == "My Mod", got + " + " + string.Join("/", missing));
        got = VendoMath.ResolvePath("attachments / laser aiming device", folders, root, out missing);
        Check("names match in any case and with spaces around the slashes",
              got == VendoMath.FolderPrefix + "Attachments/LaserAimingDevice" && missing.Count == 0, got);
        got = VendoMath.ResolvePath("Props/Target", folders, root, out missing);
        Check("an ID path finds the folder by its IDs", got == VendoMath.FolderPrefix + "Props/Target" && missing.Count == 0, got);
        got = VendoMath.ResolvePath("ToolsandToys/Gadgets", folders, root, out missing);
        Check("a compacted name finds the folder", got == VendoMath.FolderPrefix + "ToolsAndToys/Gadgets" && missing.Count == 0, got);
        got = VendoMath.ResolvePath("My Mod/Lights", folders, root, out missing);
        Check("a path of new folders starts at the top", got == root && missing.Count == 2, string.Join("/", missing));
        Check("folders made for a path get IDs of the mod's module",
              VendoMath.PathFolderId("yourname.mymod", new[] { "Tools and Toys", "My Mod" }) == "extref://yourname.mymod/ItemSpawnerFolder/Path/ToolsandToys/MyMod");
        Check("the shown path of a folder, for the log",
              VendoMath.ShownPath(VendoMath.FolderPrefix + "Attachments/LaserAimingDevice", folders, root) == "Attachments > Laser Aiming Device");
        Check("an empty path finds nothing", VendoMath.ResolvePath(" / ", folders, root, out missing) == root && missing.Count == 0);
    }

    static void States()
    {
        string why;
        Check("listed when all is well", VendoMath.Decide(null, true, null, null, true, null, true, "", out why) == ListingState.Listed && why == "");
        Check("waiting before the content system is up", VendoMath.Decide(null, false, null, null, true, null, true, "", out why) == ListingState.Waiting);
        Check("the module's problem wins over everything",
              VendoMath.Decide("no module", false, "off", "bad", false, "x", false, "", out why) == ListingState.Unavailable && why == "no module");
        Check("a mod that is off takes its items out", VendoMath.Decide(null, true, "the player turned it off", null, true, null, true, "", out why) == ListingState.Off && why.Contains("turned it off"));
        Check("a bad definition is unavailable even before the content system is up", VendoMath.Decide(null, false, null, "no name", true, null, true, "", out why) == ListingState.Unavailable);
        Check("AvailableWhen false is off", VendoMath.Decide(null, true, null, null, false, null, true, "", out why) == ListingState.Off);
        Check("AvailableWhen that threw is off", VendoMath.Decide(null, true, null, null, null, null, true, "", out why) == ListingState.Off && why.Contains("failed"));
        Check("a taken content ID is unavailable", VendoMath.Decide(null, true, null, null, true, "the game", true, "", out why) == ListingState.Unavailable && why.Contains("the game"));
        Check("no folder found is unavailable and names the folders", VendoMath.Decide(null, true, null, null, true, null, false, "game folder Nope", out why) == ListingState.Unavailable && why.Contains("Nope"));
    }

    /// <summary>the main page buttons: places, the onboarding VendO, definitions, order, app names, and scrolling. The
    /// numbers are the Hub's main page as measured: a 230.4 high view, cells 36 high with 10 between and 10 above</summary>
    static void Buttons()
    {
        Check("buttons: Sandbox Only is on by default", VendoHomeRules.DefaultSandboxOnly && VendoHomeRules.IsSandboxOnly(VendoHomeRules.DefaultPlaces));
        Check("buttons: the default places are sandbox levels alone", VendoHomeRules.DefaultPlaces == VendoHomeRules.Sandbox);
        Check("buttons: Sandbox Only on is sandbox levels, off is every place",
              VendoHomeRules.PlacesOf(true) == VendoHomeRules.Sandbox && VendoHomeRules.PlacesOf(false) == (VendoHomeRules.Hub | VendoHomeRules.Sandbox | VendoHomeRules.Facility)
              && VendoHomeRules.Everywhere == VendoHomeRules.PlacesOf(false));
        Check("buttons: Sandbox Only reads off for any other places",
              !VendoHomeRules.IsSandboxOnly(VendoHomeRules.Everywhere) && !VendoHomeRules.IsSandboxOnly(VendoHomeRules.Hub | VendoHomeRules.Sandbox) && !VendoHomeRules.IsSandboxOnly(VendoHomeRules.Hub));
        Check("buttons: the Hub's VendO is the Hub", VendoHomeRules.PlaceOf(true, false) == VendoHomeRules.Hub);
        Check("buttons: a Facility run's VendO is the Facility", VendoHomeRules.PlaceOf(false, true) == VendoHomeRules.Facility);
        Check("buttons: any other VendO is a sandbox one (mod levels too)", VendoHomeRules.PlaceOf(false, false) == VendoHomeRules.Sandbox);
        Check("buttons: a default button shows in the range, not the Hub or the Facility",
              !VendoHomeRules.ShowsIn(VendoHomeRules.DefaultPlaces, VendoHomeRules.Hub) && VendoHomeRules.ShowsIn(VendoHomeRules.DefaultPlaces, VendoHomeRules.Sandbox) &&
              !VendoHomeRules.ShowsIn(VendoHomeRules.DefaultPlaces, VendoHomeRules.Facility));
        int off = VendoHomeRules.PlacesOf(false);
        Check("buttons: a button with Sandbox Only off shows in the Hub, the range, and the Facility",
              VendoHomeRules.ShowsIn(off, VendoHomeRules.Hub) && VendoHomeRules.ShowsIn(off, VendoHomeRules.Sandbox) && VendoHomeRules.ShowsIn(off, VendoHomeRules.Facility));
        Check("buttons: Sandbox Only off still leaves the onboarding VendO out", !VendoHomeRules.OnOnboardingVendo && !VendoHomeRules.TakesButtons(true, true));
        Check("buttons: the onboarding VendO is found by its path", VendoHomeRules.IsOnboarding(new[] { "VendOS", "VendoMK1_Onboarding", "Scene" }) &&
              !VendoHomeRules.IsOnboarding(new[] { "VendOS", "VendoMK1", "Functional Items" }));
        Check("buttons: the onboarding VendO takes none", !VendoHomeRules.TakesButtons(true, true));
        Check("buttons: a VendO without a main page takes none", !VendoHomeRules.TakesButtons(false, false));
        Check("buttons: the main VendO takes them", VendoHomeRules.TakesButtons(true, false));
        Check("buttons: a good definition", VendoHomeRules.Check("Targets", "TARGETS", true, VendoHomeRules.DefaultPlaces) == null);
        Check("buttons: a bad ID", (VendoHomeRules.Check("my button", "X", true, 1) ?? "").Contains("letters, digits, and underscores"));
        Check("buttons: no name", VendoHomeRules.Check("A", " ", true, 1) == "it has no name");
        Check("buttons: no press action", VendoHomeRules.Check("A", "A", false, 1) == "it has no press action");
        Check("buttons: no place", VendoHomeRules.Check("A", "A", true, 0) == "its ShowIn names no place");
        Check("buttons: lower Order first", VendoHomeRules.Compare(-1, 9, 0, 1) < 0);
        Check("buttons: the same Order keeps the order added", VendoHomeRules.Compare(0, 1, 0, 2) < 0 && VendoHomeRules.Compare(0, 2, 0, 1) > 0);
        string app = VendoHomeRules.AppName("yourname.targets", "Targets");
        Check("buttons: app names start with tubekit:", app == "tubekit:yourname.targets:Targets" && VendoHomeRules.IsTubeKitAppName(app) && !VendoHomeRules.IsTubeKitAppName("ConfiguR"));

        // the Hub's page with 7 game buttons and 10 mod buttons: 6 rows, 10 + 6 * 36 + 5 * 10 + 10 = 286 high
        const float content = 286f, view = 230.4f, cell = 36f;
        float Row(int r) => 10f + r * 46f;
        Check("scroll: a page that fits does not scroll", VendoHomeRules.ScrollToShow(200f, view, Row(3), cell, 1f) == 1f);
        Check("scroll: a cell in view keeps the position", VendoHomeRules.ScrollToShow(content, view, Row(1), cell, 1f) == 1f);
        Check("scroll: rows one to five show at the top", VendoHomeRules.InView(content, view, Row(4), cell, 1f));
        Check("scroll: row six does not show at the top", !VendoHomeRules.InView(content, view, Row(5), cell, 1f));
        float down = VendoHomeRules.ScrollToShow(content, view, Row(5), cell, 1f);
        float wantDown = 1f - (Row(5) + cell - view) / (content - view);
        Check("scroll: row six moves the page only as far as it must", Math.Abs(down - wantDown) < 0.001f, down.ToString("F3"));
        Check("scroll: row six is then in view", VendoHomeRules.InView(content, view, Row(5), cell, down));
        Check("scroll: the bottom shows the last row", VendoHomeRules.InView(content, view, Row(5), cell, 0f));
        Check("scroll: the first row is out of view at the bottom", !VendoHomeRules.InView(content, view, Row(0), cell, 0f));
        float up = VendoHomeRules.ScrollToShow(content, view, Row(0), cell, 0f);
        float wantUp = 1f - Row(0) / (content - view);
        Check("scroll: the first row scrolls back up as far as it must", Math.Abs(up - wantUp) < 0.001f && VendoHomeRules.InView(content, view, Row(0), cell, up), up.ToString("F3"));
    }

    static readonly string[] Categories = { "Pistol", "Shotgun", "SMG_Rifle", "Support", "Attachment", "Melee", "Misc", "Magazine", "Clip", "MeatFortress", "Speedloader", "Cartridge", "Props", "Attachment2Temp" };
    static readonly string[] Subcategories = {
        "None", "AutomaticPistol", "Revolver", "MachinePistol", "BreakActionShotgun", "TubeFedShotgun", "MagazineFedShotgun", "SMG", "PDW",
        "LeverActionRifle", "Carbine", "AssaultRifle", "BattleRifle", "BoltActionRifle", "AntiMaterial", "Grenade", "Machinegun", "Ordnance",
        "IronSight", "ReflexSight", "Magnifier_Scope", "Suppressor", "Laser_Light", "RailAdapter", "Decorative", "Tactical", "Improvised",
        "Thrown", "Utility", "Target", "Horseshoe", "TippyToy", "Firework", "BreechloadingHandgun", "LeverActionHandgun", "LeverActionShotgun",
        "Garage", "PowerTools", "Medieval", "GoofyMelee", "FarmTools", "Shields", "BoltActionPistol", "Foregrip", "Stock", "Backpack",
        "Bayonet", "UnderBarrelWeapon", "BangerJunk", "RailHat", "MuzzleLoadedPistol", "Derringer", "BreechloadingRifle", "MuzzleLoadedRifle",
        "Bipods", "MuzzleBrakes", "MuzzleAdapters", "Sosigguns", "GrenadeLaunchers", "RocketMissileLaunchers", "LocomotionGuns",
        "RemoteExplosives", "Exotic", "Barrier", "SteelTarget", "DestructibleTarget", "Prop", "Furniture", "Primitive", "HeadMounted",
        "Signals", "Controls", "Widgets", "Sosiggrenade", "Sosigmelee", "MF_Scout", "MF_Soldier", "MF_Pyro", "MF_Demo", "MF_Heavy",
        "MF_Engineer", "MF_Medic", "MF_Sniper", "MF_Spy", "MF_Generic" };

    static void Table(string table)
    {
        if (table == null) return;
        using var doc = JsonDocument.Parse(File.ReadAllText(table));
        var root = doc.RootElement;
        // the table holds no list of the game's folders: whether each one exists is checked in the game, by the vendo
        // suite (tests\vendo\mod\SelfTestVendo.cs, SpawnerMapping). Here: each is a well-formed game folder reference
        var bad = new List<string>();
        Check("the table holds no list of the game's folders", !root.TryGetProperty("folders", out _));
        var idRx = new System.Text.RegularExpressions.Regex("^game:[A-Za-z0-9_]+(/[A-Za-z0-9_]+)*$");
        int refs = 0;
        foreach (var section in new[] { "subcategories", "categories", "pages" })
            foreach (var e in root.GetProperty(section).EnumerateObject())
            {
                if (e.Value.ValueKind == JsonValueKind.Null) continue;
                foreach (var r in e.Value.GetProperty("folders").EnumerateArray())
                {
                    refs++;
                    var s = r.GetString();
                    if (s == null || !idRx.IsMatch(s)) bad.Add(section + "." + e.Name + ": " + s);
                }
            }
        Check($"every folder the table names is a game folder reference such as game:Firearms/Pistol ({refs} references)", refs > 0 && bad.Count == 0, string.Join(", ", bad));
        var missing = new List<string>();
        foreach (var c in Categories) if (!root.GetProperty("categories").TryGetProperty(c, out _)) missing.Add(c);
        foreach (var c in Subcategories) if (!root.GetProperty("subcategories").TryGetProperty(c, out _)) missing.Add(c);
        Check($"the table covers the first game's {Categories.Length} categories and {Subcategories.Length} subcategories", missing.Count == 0, string.Join(", ", missing));
    }

    /// <summary>the built TubeKit.dll: the folder text parser, and the Tasks module's cache rule against the picture names</summary>
    static void Built(string dll)
    {
        Assembly a;
        try { a = Assembly.LoadFrom(dll); }
        catch (Exception e) { Check("TubeKit.dll loads for the checks of the built library", false, e.Message); return; }
        var refType = a.GetType("TubeKit.VendoFolderRef");
        var parse = refType?.GetMethod("Parse", BindingFlags.Public | BindingFlags.Static);
        var kind = refType?.GetProperty("Kind", BindingFlags.NonPublic | BindingFlags.Instance);
        var id = refType?.GetProperty("Id", BindingFlags.NonPublic | BindingFlags.Instance);
        var choices = refType?.GetProperty("Choices", BindingFlags.NonPublic | BindingFlags.Instance);
        if (parse == null || kind == null || id == null) { Check("VendoFolderRef.Parse is in the built library", false); return; }
        string K(object r) => r == null ? "null" : kind.GetValue(r) + ":" + id.GetValue(r);
        Check("package folder text: game:", K(parse.Invoke(null, new object[] { "game:ToolsAndToys" })) == "game:ToolsAndToys");
        Check("package folder text: item:", K(parse.Invoke(null, new object[] { "item:Laser_Nstar" })) == "item:Laser_Nstar");
        Check("package folder text: own:", K(parse.Invoke(null, new object[] { "own:RailKit" })) == "own:RailKit");
        Check("package folder text: path:", K(parse.Invoke(null, new object[] { "path:Tools and Toys/My Mod" })) == "path:Tools and Toys/My Mod");
        Check("folder text with a space and no prefix is a path", K(parse.Invoke(null, new object[] { "Tools and Toys/My Mod" })) == "path:Tools and Toys/My Mod");
        Check("folder text without a prefix or a space is a game folder ID", K(parse.Invoke(null, new object[] { "Props/Target" })) == "game:Props/Target");
        Check("a full content ID is a game folder", K(parse.Invoke(null, new object[] { "extref://footlong.base/ItemSpawnerFolder/Props" })) == "game:extref://footlong.base/ItemSpawnerFolder/Props");
        var first = parse.Invoke(null, new object[] { "item:Laser_Nstar|game:Attachments" });
        var ch = first != null ? choices.GetValue(first) as Array : null;
        Check("choices with | become the first that exists", first != null && (string)kind.GetValue(first) == "first" && ch != null && ch.Length == 2 && K(ch.GetValue(1)) == "game:Attachments");
        Check("empty folder text is no folder", parse.Invoke(null, new object[] { "  " }) == null);

        var store = a.GetType("TubeKit.Backend.CacheStore");
        var rule = store?.GetMethod("IsRunTimeFile", BindingFlags.NonPublic | BindingFlags.Static);
        if (rule == null) { Check("the Tasks module's cache rule is in the built library", false, "CacheStore.IsRunTimeFile is missing"); return; }
        var patterns = new List<string> { "vendo_*.png", "runtime/*" };    // CacheOptions.RunTimeFiles' default
        bool all = true;
        var names = new List<string>();
        foreach (var n in new[] { "vendo_ThingFlinger.png", "vendo_thing_flinger_3x1.png", "vendo_light_Flashlight_side.png", "vendo_a_b_c.png" })
        {
            bool skip = (bool)rule.Invoke(null, new object[] { n, patterns });
            if (!skip) { all = false; names.Add(n); }
        }
        Check("the Tasks module's cache check skips every picture name the VendO module writes", all, string.Join(", ", names));
        bool data = (bool)rule.Invoke(null, new object[] { "meshes.bin", patterns }) || (bool)rule.Invoke(null, new object[] { "tex/vendo_a.png", patterns });
        Check("the cache check still checks converted data", !data);
    }
}
