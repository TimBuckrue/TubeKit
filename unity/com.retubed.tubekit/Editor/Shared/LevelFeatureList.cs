// COPY of src\Levels\Backend\LevelFeatureList.cs (TubeKit). Do not edit here: edit the original and run tools\sync_unity_shared.py.
// The level features, one line each, sorted by name: the only shared line a new feature adds on the C# side. The game
// and TubeKit for Unity (a copy in Editor\Shared) both read this list. The Python validator's list is
// python\tubekit_py\levelfeatures\__init__.py. docs\LEVEL_FEATURES.md says how to add a feature.
//
// The order the features run in is each feature's Order, never this list's. The numbers, one per feature, with room
// between them:
//   150  motion       moving parts, triggers, signals, and sounds (keeps its moving parts out of the navigation)
//   200  navigation   where enemies walk, built from the level's colliders
//   300  lighting     lightmaps, light probes, reflection probes, and the sky
//   400  spawns       placed items and enemies (needs the navigation)
//   500  surface      decals and terrain
//   600  particles    particle systems
//   700  course       shooting courses
// A feature not in the table takes a free number and adds its line here.
using System;
using System.Collections.Generic;

namespace TubeKit.Backend
{
    internal static class LevelFeatureList
    {
        /// <summary>every level feature, in the order they run (Order, then Name)</summary>
        internal static readonly LevelFeature[] All = Sorted(new LevelFeature[]
        {
            // one line per feature, sorted by name
            new CourseFeature(),
            new LightingFeature(),
            new MotionFeature(),
            new NavigationFeature(),
            new ParticlesFeature(),
            new SpawnsFeature(),
            new SurfaceFeature(),
        });

        static LevelFeature[] Sorted(LevelFeature[] list)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            var orders = new Dictionary<int, string>();
            foreach (var f in list)
            {
                if (!names.Add(f.Name)) throw new InvalidOperationException("two level features are named " + f.Name);
                if (orders.TryGetValue(f.Order, out var other))
                    throw new InvalidOperationException("the level features " + other + " and " + f.Name + " have the same Order " + f.Order);
                orders[f.Order] = f.Name;
            }
            var sorted = new List<LevelFeature>(list);
            sorted.Sort((a, b) => a.Order != b.Order ? a.Order.CompareTo(b.Order) : string.CompareOrdinal(a.Name, b.Name));
            return sorted.ToArray();
        }

        /// <summary>the feature of this name, or null</summary>
        internal static LevelFeature Find(string name)
        {
            foreach (var f in All) if (f.Name == name) return f;
            return null;
        }

        /// <summary>
        /// the oldest level file format that shows every one of these levels correctly: 1, or the highest any feature
        /// needs for any level. A writer puts it in minReader
        /// </summary>
        internal static int MinReader(IEnumerable<LvlLevel> levels)
        {
            int need = 1;
            foreach (var l in levels)
                foreach (var f in All)
                    need = Math.Max(need, f.MinReader(l));
            return need;
        }

        /// <summary>what the levels cost, every feature's part added up (the export adds its own parts too)</summary>
        internal static void Budget(LvlLevel level, LevelBudget b)
        {
            foreach (var f in All) f.Budget(level, b);
        }
    }
}
