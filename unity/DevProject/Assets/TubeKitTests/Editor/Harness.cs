// A small test harness: [TkTest] on static methods of static classes in this assembly, a Check API (T), and a runner
// that gives each test a scratch asset folder and a scratch disk folder, and writes results.json and results.txt.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using Debug = UnityEngine.Debug;

namespace TubeKit.Unity.DevTests
{
    /// <summary>A test: a static method with no parameters, in a static class of this assembly.</summary>
    [AttributeUsage(AttributeTargets.Method)]
    internal sealed class TkTestAttribute : Attribute
    {
    }

    /// <summary>Thrown by T.Need when a test cannot go on. Counted as a failed check, not as an exception.</summary>
    internal sealed class StopTest : Exception
    {
        internal StopTest(string what) : base(what) { }
    }

    /// <summary>Thrown by T.Skip. The test counts as passed, with a note.</summary>
    internal sealed class SkipTest : Exception
    {
        internal SkipTest(string why) : base(why) { }
    }

    internal sealed class TestResult
    {
        internal string Name;
        internal bool Passed;
        internal bool Skipped;
        internal readonly List<string> Failures = new List<string>();
        internal readonly List<string> Notes = new List<string>();
        internal double Seconds;
        internal string Exception;
    }

    /// <summary>Where the running test may put its files.</summary>
    internal static class Ctx
    {
        /// <summary>The test's name, such as "Export.Transforms".</summary>
        internal static string Name = "";
        /// <summary>Assets/_TkScratch/(test name): made before the test, deleted after it unless -tkKeep.</summary>
        internal static string AssetDir = "";
        /// <summary>(project)\Temp\TkScratch\(test name): the same for files outside the project's assets.</summary>
        internal static string DiskDir = "";
        /// <summary>The out folder: pictures and reports the lead looks at.</summary>
        internal static string OutDir = "";

        internal static string ProjectFolder => Path.GetDirectoryName(UnityEngine.Application.dataPath);

        /// <summary>A disk folder inside the test's scratch folder, made empty.</summary>
        internal static string Disk(string name)
        {
            string p = Path.Combine(DiskDir, name);
            Files.ResetFolder(p);
            return p;
        }

        /// <summary>An asset folder inside the test's scratch folder, made when missing.</summary>
        internal static string Assets(string name)
        {
            string p = AssetDir + "/" + name;
            Files.EnsureAssetFolder(p);
            return p;
        }
    }

    /// <summary>The checks. A test fails when any check fails or it throws.</summary>
    internal static class T
    {
        internal static TestResult Current;

        static string Fmt(object o)
        {
            if (o == null) return "null";
            if (o is string s) return "\"" + s + "\"";
            if (o is float f) return f.ToString("R", CultureInfo.InvariantCulture);
            if (o is double d) return d.ToString("R", CultureInfo.InvariantCulture);
            if (o is UnityEngine.Object uo) return uo ? uo.name + " (" + uo.GetType().Name + ")" : "a destroyed object";
            if (o is IEnumerable e && !(o is string))
            {
                var parts = new List<string>();
                foreach (var x in e) { if (parts.Count == 12) { parts.Add("..."); break; } parts.Add(Fmt(x)); }
                return "[" + string.Join(", ", parts) + "]";
            }
            return Convert.ToString(o, CultureInfo.InvariantCulture);
        }

        static bool Record(bool ok, string what)
        {
            if (!ok && Current != null) Current.Failures.Add(what);
            return ok;
        }

        internal static bool True(bool cond, string what) => Record(cond, what);

        internal static bool False(bool cond, string what) => Record(!cond, what);

        internal static bool Equal<TV>(TV expected, TV actual, string what)
        {
            bool ok = EqualityComparer<TV>.Default.Equals(expected, actual);
            return Record(ok, what + ": expected " + Fmt(expected) + ", got " + Fmt(actual));
        }

        internal static bool Near(float expected, float actual, float tol, string what)
        {
            bool ok = !float.IsNaN(actual) && Math.Abs(expected - actual) <= tol;
            return Record(ok, what + ": expected " + Fmt(expected) + " within " + Fmt(tol) + ", got " + Fmt(actual));
        }

        internal static bool Near(float[] expected, float[] actual, float tol, string what)
        {
            bool ok = expected != null && actual != null && expected.Length == actual.Length;
            if (ok)
                for (int i = 0; i < expected.Length; i++)
                    if (float.IsNaN(actual[i]) || Math.Abs(expected[i] - actual[i]) > tol) { ok = false; break; }
            return Record(ok, what + ": expected " + Fmt(expected) + " within " + Fmt(tol) + ", got " + Fmt(actual));
        }

        internal static bool Empty<TV>(IEnumerable<TV> list, string what)
        {
            var items = list == null ? new List<TV>() : list.ToList();
            return Record(items.Count == 0, what + ": expected none, got " + items.Count + ": " + Fmt(items));
        }

        internal static bool NotNull(object o, string what)
        {
            bool ok = o is UnityEngine.Object uo ? (bool)uo : o != null;
            return Record(ok, what + ": is null");
        }

        internal static void Fail(string what) => Record(false, what);

        internal static void Note(string text)
        {
            if (Current != null) Current.Notes.Add(text);
        }

        /// <summary>A check the rest of the test needs: when it fails, the test stops here.</summary>
        internal static void Need(bool cond, string what)
        {
            if (!cond) { Record(false, what); throw new StopTest(what); }
        }

        internal static TV Need<TV>(TV value, string what) where TV : class
        {
            bool ok = value is UnityEngine.Object uo ? (bool)uo : value != null;
            Need(ok, what + ": is null");
            return value;
        }

        /// <summary>The test does not apply here: it passes with a note.</summary>
        internal static void Skip(string why) => throw new SkipTest(why);
    }

    internal sealed class TestCase
    {
        internal string Name;
        internal MethodInfo Method;
        internal int AreaOrder;
    }

    internal static class Runner
    {
        internal const string ScratchRoot = "Assets/_TkScratch";

        // Setup first: the render checks want a render pipeline.
        static readonly string[] AreaOrder = { "Setup", "Model", "Materials", "Export", "Checks", "Import", "Profile", "Picture" };

        internal static List<TestCase> Discover()
        {
            var list = new List<TestCase>();
            foreach (var t in typeof(Runner).Assembly.GetTypes())
            {
                if (!(t.IsAbstract && t.IsSealed)) continue;
                foreach (var m in t.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
                {
                    if (m.GetCustomAttribute<TkTestAttribute>() == null) continue;
                    if (m.GetParameters().Length != 0 || m.ReturnType != typeof(void))
                    {
                        Debug.LogWarning("[TubeKitTests] " + t.Name + "." + m.Name + " is marked [TkTest] but is not a static void method without parameters. Left out.");
                        continue;
                    }
                    string area = t.Name.EndsWith("Tests", StringComparison.Ordinal) ? t.Name.Substring(0, t.Name.Length - 5) : t.Name;
                    int order = Array.IndexOf(AreaOrder, area);
                    list.Add(new TestCase { Name = area + "." + m.Name, Method = m, AreaOrder = order < 0 ? AreaOrder.Length : order });
                }
            }
            return list.OrderBy(c => c.AreaOrder).ThenBy(c => c.Method.MetadataToken).ToList();
        }

        /// <summary>Runs the tests whose names hold one of only (all when only is empty). Never throws.</summary>
        internal static List<TestResult> Run(string outDir, IList<string> only, bool keep)
        {
            var results = new List<TestResult>();
            Ctx.OutDir = outDir;
            Directory.CreateDirectory(outDir);
            foreach (var c in Discover())
            {
                if (only != null && only.Count > 0 && !only.Any(o => c.Name.IndexOf(o, StringComparison.OrdinalIgnoreCase) >= 0)) continue;
                results.Add(RunOne(c, keep));
            }
            if (!keep) Files.DeleteAssetFolder(ScratchRoot);
            return results;
        }

        static TestResult RunOne(TestCase c, bool keep)
        {
            var r = new TestResult { Name = c.Name };
            T.Current = r;
            var sw = Stopwatch.StartNew();
            Debug.Log("[TubeKitTests] " + c.Name);
            try
            {
                Prepare(c.Name);
                c.Method.Invoke(null, null);
            }
            catch (Exception e)
            {
                var inner = Unwrap(e);
                if (inner is StopTest) { }
                else if (inner is SkipTest) { r.Skipped = true; r.Notes.Add("skipped: " + inner.Message); }
                else if (FindNotImplemented(inner) is NotImplementedException ni)
                {
                    r.Failures.Add("not implemented yet: " + Member(ni));
                    r.Exception = inner.ToString();
                }
                else
                {
                    r.Exception = inner.ToString();
                    r.Failures.Add("threw " + inner.GetType().Name + ": " + inner.Message);
                }
            }
            finally
            {
                sw.Stop();
                r.Seconds = sw.Elapsed.TotalSeconds;
                try { CleanUp(keep); } catch (Exception e) { r.Notes.Add("clean-up failed: " + e.Message); }
                T.Current = null;
            }
            r.Passed = r.Failures.Count == 0;
            Debug.Log("[TubeKitTests] " + (r.Passed ? "PASS " : "FAIL ") + c.Name + (r.Passed ? "" : ": " + string.Join(" | ", r.Failures)));
            // the stack of what a test threw, each line marked so the log's reader keeps it
            if (!r.Passed && !string.IsNullOrEmpty(r.Exception))
                foreach (var line in r.Exception.Replace("\r\n", "\n").Split('\n'))
                    if (line.Trim().Length > 0) Debug.Log("[TubeKitTests]     " + line.TrimEnd());
            return r;
        }

        internal static Exception Unwrap(Exception e)
        {
            while (e is TargetInvocationException && e.InnerException != null) e = e.InnerException;
            return e;
        }

        internal static Exception FindNotImplemented(Exception e)
        {
            for (var x = e; x != null; x = x.InnerException)
                if (x is NotImplementedException) return x;
            return null;
        }

        internal static string Member(Exception e)
        {
            var m = e.TargetSite;
            if (m == null) return "(unknown member)";
            string name = m.Name;
            if (name.StartsWith("get_", StringComparison.Ordinal) || name.StartsWith("set_", StringComparison.Ordinal)) name = name.Substring(4);
            return (m.DeclaringType != null ? m.DeclaringType.Name + "." : "") + name;
        }

        static void Prepare(string name)
        {
            string safe = Files.Safe(name);
            Ctx.Name = name;
            Ctx.AssetDir = ScratchRoot + "/" + safe;
            Ctx.DiskDir = Path.Combine(Ctx.ProjectFolder, "Temp", "TkScratch", safe);
            Files.DeleteAssetFolder(Ctx.AssetDir);
            Files.EnsureAssetFolder(Ctx.AssetDir);
            Files.ResetFolder(Ctx.DiskDir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        static void CleanUp(bool keep)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (keep) return;
            Files.DeleteAssetFolder(Ctx.AssetDir);
            try { if (Directory.Exists(Ctx.DiskDir)) Directory.Delete(Ctx.DiskDir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }

        /// <summary>results.json and results.txt in outDir. Returns the summary line.</summary>
        internal static string Write(string outDir, List<TestResult> results, string runError)
        {
            Directory.CreateDirectory(outDir);
            int passed = results.Count(r => r.Passed), failed = results.Count - passed;
            if (runError != null) failed++;
            string summary = "TubeKit Unity tests: " + passed + " passed, " + failed + " failed";

            var j = new JsonOut();
            j.Begin();
            j.Key("summary").Begin();
            j.Key("passed").Num(passed);
            j.Key("failed").Num(failed);
            j.Key("skipped").Num(results.Count(r => r.Skipped));
            j.Key("seconds").Num(results.Sum(r => r.Seconds));
            j.Key("runError").Str(runError);
            j.End();
            j.Key("tests").BeginList();
            foreach (var r in results)
            {
                j.Begin();
                j.Key("name").Str(r.Name);
                j.Key("passed").Bool(r.Passed);
                j.Key("skipped").Bool(r.Skipped);
                j.Key("failures").Strs(r.Failures);
                j.Key("notes").Strs(r.Notes);
                j.Key("seconds").Num(Math.Round(r.Seconds, 3));
                j.Key("exception").Str(r.Exception);
                j.End();
            }
            j.EndList();
            j.End();
            File.WriteAllText(Path.Combine(outDir, "results.json"), j.ToString(), new UTF8Encoding(false));

            var sb = new StringBuilder();
            foreach (var r in results)
            {
                sb.Append(r.Passed ? (r.Skipped ? "SKIP " : "PASS ") : "FAIL ").Append(r.Name)
                  .Append(" (").Append(r.Seconds.ToString("0.00", CultureInfo.InvariantCulture)).Append(" s)");
                if (!r.Passed) sb.Append(": ").Append(string.Join(" | ", r.Failures));
                else if (r.Skipped) sb.Append(": ").Append(string.Join(" | ", r.Notes));
                sb.Append('\n');
            }
            if (runError != null) sb.Append("FAIL (the run): ").Append(runError).Append('\n');
            sb.Append(summary).Append('\n');
            File.WriteAllText(Path.Combine(outDir, "results.txt"), sb.ToString(), new UTF8Encoding(false));
            return summary;
        }
    }

    /// <summary>Folders and files.</summary>
    internal static class Files
    {
        internal static string Safe(string name)
        {
            var sb = new StringBuilder();
            foreach (char ch in name) sb.Append(char.IsLetterOrDigit(ch) || ch == '_' || ch == '-' || ch == '.' ? ch : '_');
            return sb.ToString();
        }

        internal static void ResetFolder(string path)
        {
            if (Directory.Exists(path)) Directory.Delete(path, true);
            Directory.CreateDirectory(path);
        }

        /// <summary>Makes an asset folder and its parents, such as Assets/_TkScratch/Model.X.</summary>
        internal static void EnsureAssetFolder(string path)
        {
            path = path.Replace('\\', '/').TrimEnd('/');
            if (AssetDatabase.IsValidFolder(path)) return;
            int cut = path.LastIndexOf('/');
            string parent = path.Substring(0, cut), leaf = path.Substring(cut + 1);
            EnsureAssetFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }

        internal static void DeleteAssetFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) AssetDatabase.DeleteAsset(path);
        }

        /// <summary>The full disk path of an asset path.</summary>
        internal static string Full(string assetPath) => Path.Combine(Ctx.ProjectFolder, assetPath.Replace('/', Path.DirectorySeparatorChar));

        /// <summary>A file size function for PackageReader.Read: -1 when the file is missing.</summary>
        internal static Func<string, long> SizeIn(string folder)
        {
            return rel =>
            {
                string p = Path.Combine(folder, rel.Replace('/', Path.DirectorySeparatorChar));
                return File.Exists(p) ? new FileInfo(p).Length : -1;
            };
        }

        internal static bool SameBytes(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        internal static byte[] Slice(byte[] b, long off, long len)
        {
            if (b == null || off < 0 || len < 0 || off + len > b.Length) return null;
            var r = new byte[len];
            Array.Copy(b, off, r, 0, len);
            return r;
        }
    }
}
