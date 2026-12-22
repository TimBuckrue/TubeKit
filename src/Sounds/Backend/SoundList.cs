// The content listing's sounds (ContentList.Collect): every sound of the game's loaded sound banks, with its length,
// whether it loops, whether it is placed in the world, and the game's audio profiles that name it ("used by"), as kind
// "sounds" of content.json. The sound banks are loaded only when the game starts with sound (tubekit.py content
// --sounds): without, the listing has a problem line instead. Nothing of the banks' contents but the sounds' names and
// their descriptions is read.
//
// Game side: the content tables (ContentTables.ByType), Footlong.Content.AudioProfile and its EventReference fields.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using Footlong.Content;

namespace TubeKit.Backend
{
    internal static class SoundList
    {
        internal const string Kind = "sounds";

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Collect(ContentListFile file)
        {
            file.Kind(Kind);
            if (!SoundGame.SystemUp())
            {
                file.AddProblem("the game's sounds were not listed: the game's sound banks are not loaded. List them with tubekit.py content --sounds.");
                return;
            }
            var used = UsedBy();
            int n = 0;
            foreach (var r in SoundGame.AllEvents())
            {
                string tail = r.Name;
                int slash = tail.LastIndexOf('/');
                if (slash >= 0) tail = tail.Substring(slash + 1);
                file.Add(Kind, r.Name, tail, "game");
                file.Field(Kind, r.Name, "soundId", r.Id);
                file.Field(Kind, r.Name, "seconds", Math.Round(r.Seconds, 3));
                file.Field(Kind, r.Name, "loops", r.Loops);
                file.Field(Kind, r.Name, "placed", r.Is3D);
                if (r.Is3D) file.Field(Kind, r.Name, "maxDistance", Math.Round(r.MaxDistance, 2));
                if (used.TryGetValue(r.Key, out var by)) file.Field(Kind, r.Name, "usedBy", by);
                n++;
            }
            KitLog.Info($"content listing: {n} sounds listed");
        }

        /// <summary>each sound's audio profiles and fields, as "Profile.field"</summary>
        static Dictionary<SoundKey, List<string>> UsedBy()
        {
            var map = new Dictionary<SoundKey, List<string>>();
            const BindingFlags any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            foreach (var kv in ContentTables.ByType)
            {
                if (kv.Key == null || kv.Value == null || !typeof(AudioProfile).IsAssignableFrom(kv.Key)) continue;
                var fields = new List<FieldInfo>();
                for (var t = kv.Key; t != null && t != typeof(object); t = t.BaseType)
                    foreach (var f in t.GetFields(any | BindingFlags.DeclaredOnly))
                        if (SoundGame.IsEventReference(f.FieldType)) fields.Add(f);
                foreach (var a in kv.Value)
                {
                    if (a == null) continue;
                    string name;
                    try { name = a.name; } catch (Exception) { continue; }
                    foreach (var f in fields)
                    {
                        try
                        {
                            if (!SoundGame.KeyOf(f.GetValue(a), out var key)) continue;
                            if (!map.TryGetValue(key, out var l)) map[key] = l = new List<string>();
                            string what = name + "." + f.Name.TrimStart('_');
                            if (!l.Contains(what)) l.Add(what);
                        }
                        catch (Exception) { }
                    }
                }
            }
            return map;
        }
    }
}
