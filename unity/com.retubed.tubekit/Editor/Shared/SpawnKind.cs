// COPY of src\Levels\Features\Spawns\SpawnKind.cs (TubeKit). Do not edit here: edit the original and run tools\sync_unity_shared.py.
// The kinds of a level's spawns (SpawnsFeature.cs): what a spawn places, such as a game item or an enemy. Each kind is
// one partial class in up to three files, as a level feature is:
//   src\Levels\Features\<Feature>\<Name>SpawnKind.cs        its fields of a spawn: reading, rules, messages (this side)
//   src\Levels\Features\<Feature>\<Name>SpawnKind.Game.cs   how the game places it (SpawnKind.Game.cs)
//   unity\...\Editor\Levels\Features\<Name>SpawnKind.Editor.cs   its inspector, checks, export, and Scene view drawing
// A kind is found by itself: any class of this assembly that derives from SpawnKind and has a constructor without
// arguments. A new kind (a later feature's) adds its own files and touches none of these. Python's kinds are the modules
// of python\tubekit_py\levelfeatures\spawnkinds, found the same way.
//
// This file is read by every reader: the game, TubeKit for Unity (a copy in Editor\Shared), and the offline test. It
// names no Unity or game type.
using System;
using System.Collections.Generic;
using System.Reflection;

namespace TubeKit.Backend
{
    internal abstract partial class SpawnKind
    {
        /// <summary>the kind's word in levels.json, such as "item"</summary>
        internal abstract string Word { get; }

        /// <summary>the kind's name a maker reads, such as "Item"</summary>
        internal abstract string Label { get; }

        /// <summary>where the kind stands in lists and runs, lower first. Each kind has its own number</summary>
        internal abstract int Order { get; }

        /// <summary>
        /// Reads the kind's own fields of one spawn into s.Parts. path is "spawns[N]". Throw a mistake (LevelReader's
        /// helpers do) when the file is broken, which leaves the level out. Return false after r.Warn to leave only this
        /// spawn out, when the level is fine without it.
        /// </summary>
        internal abstract bool Read(LevelRead r, JValue v, string path, LvlSpawn s);

        /// <summary>checks what needs every spawn of the level, after the last node: counts and limits. mine are this kind's spawns</summary>
        internal virtual void Check(LevelRead r, LvlLevel l, List<LvlSpawn> mine) { }

        /// <summary>what the kind read of a spawn, as one text, the same as Python's digest</summary>
        internal abstract string Digest(LvlSpawn s);

        public override string ToString() => Word;
    }

    /// <summary>every kind of spawn, found by itself</summary>
    internal static class SpawnKinds
    {
        /// <summary>every kind, in their order (Order, then Word)</summary>
        internal static readonly SpawnKind[] All = Find();

        /// <summary>the kind of this word, or null</summary>
        internal static SpawnKind Of(string word)
        {
            foreach (var k in All) if (k.Word == word) return k;
            return null;
        }

        /// <summary>the kind of this type, or null</summary>
        internal static T Get<T>() where T : SpawnKind
        {
            foreach (var k in All) if (k is T t) return t;
            return null;
        }

        static SpawnKind[] Find()
        {
            Type[] types;
            try { types = typeof(SpawnKind).Assembly.GetTypes(); }
            catch (ReflectionTypeLoadException e) { types = e.Types; }
            var list = new List<SpawnKind>();
            var words = new HashSet<string>(StringComparer.Ordinal);
            var orders = new Dictionary<int, string>();
            foreach (var t in types)
            {
                if (t == null || t.IsAbstract || !typeof(SpawnKind).IsAssignableFrom(t)) continue;
                var ctor = t.GetConstructor(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
                if (ctor == null) continue;
                var k = (SpawnKind)ctor.Invoke(null);
                if (!words.Add(k.Word)) throw new InvalidOperationException("two kinds of spawn have the word " + k.Word);
                if (orders.TryGetValue(k.Order, out var other))
                    throw new InvalidOperationException("the kinds of spawn " + other + " and " + k.Word + " have the same Order " + k.Order);
                orders[k.Order] = k.Word;
                list.Add(k);
            }
            list.Sort((a, b) => a.Order != b.Order ? a.Order.CompareTo(b.Order) : string.CompareOrdinal(a.Word, b.Word));
            return list.ToArray();
        }
    }

    /// <summary>one spawn of a level, as read: its kind, where it stands, when it starts, and what its kind read (Parts)</summary>
    internal sealed class LvlSpawn
    {
        /// <summary>its place in the file's spawns list, for messages ("spawns[N]")</summary>
        internal int Index;
        internal SpawnKind Kind;
        /// <summary>level space: the position and the rotation, 4 numbers</summary>
        internal float[] Pos = { 0, 0, 0 }, Rot = { 0, 0, 0, 1 };
        /// <summary>"load" or "signal" (SpawnsFeature.StartWords)</summary>
        internal string Starts = SpawnsFeature.StartsOnLoad;
        /// <summary>the node of the spawn's object, which a signal names, or null</summary>
        internal int? Node;
        /// <summary>what the kind read, by the part's type</summary>
        internal readonly LvlParts Parts = new LvlParts();

        internal string Path => "spawns[" + Index + "]";
        internal bool WaitsForSignal => Starts == SpawnsFeature.StartsOnSignal;
    }
}
