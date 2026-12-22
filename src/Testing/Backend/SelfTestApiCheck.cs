// Whether a mod uses members of TubeKit that the loaded TubeKit lacks: a developer build made against a newer TubeKit
// than the one in the game. Each type and member reference of the mod's assembly is resolved once; a reference to
// TubeKit that does not resolve is named. Plain .NET reflection, run once when a suite starts.
using System;
using System.Collections.Generic;
using System.Reflection;

namespace TubeKit.Backend
{
    internal static class SelfTestApiCheck
    {
        const int MaxRows = 1 << 20;

        /// <summary>the references to the library (by its assembly name) that do not resolve, as the runtime names them</summary>
        internal static List<string> Missing(Assembly mod, string library)
        {
            var found = new List<string>();
            if (mod == null) return found;
            foreach (var m in mod.GetModules(false))
            {
                Scan(m, 0x01000000, library, found, true);      // TypeRef
                Scan(m, 0x0A000000, library, found, false);     // MemberRef
            }
            return found;
        }

        static void Scan(Module m, int table, string library, List<string> found, bool types)
        {
            for (int row = 1; row < MaxRows; row++)
            {
                try
                {
                    if (types) m.ResolveType(table | row);
                    else m.ResolveMember(table | row);
                }
                catch (ArgumentOutOfRangeException) { return; }      // past the table's last row
                catch (Exception e)
                {
                    // only what is missing counts: a reference that needs a generic context to resolve is no failure
                    if (!(e is MissingMemberException) && !(e is TypeLoadException)) continue;
                    string what = e.Message ?? "";
                    if (what.IndexOf(library, StringComparison.Ordinal) >= 0 && !found.Contains(what)) found.Add(what);
                    if (found.Count >= 20) return;
                }
            }
        }
    }
}
