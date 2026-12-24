// COPY of src\Levels\Features\Navigation\NavigationFeature.cs (TubeKit). Do not edit here: edit the original and run tools\sync_unity_shared.py.
// The level feature "navigation": where enemies can walk, built in the game from the level's colliders when it loads.
// This is its part of levels.json, shared by every reader (LevelFeature.cs). The game's part is
// NavigationFeature.Game.cs, TubeKit for Unity's is Editor\Levels\Features\NavigationFeature.Editor.cs, the Python
// validator's is python\tubekit_py\levelfeatures\navigation.py. docs\LEVEL_FEATURES.md takes this feature as its worked
// example.
//
// A level's field: "navigation", true or false, default true. A format 1 file has no such field, so its levels read as
// true, and the VendO's Sosig spawner works in them with no change by their makers. minReader stays 1: a TubeKit that
// does not know the field builds no navigation at all, as before, and the level is otherwise as meant.

namespace TubeKit.Backend
{
    internal sealed partial class NavigationFeature : LevelFeature
    {
        internal override string Name => "navigation";
        internal override int Order => 200;

        internal override void ReadLevel(LevelRead r, JValue level, LvlLevel l)
        {
            l.Parts.Set(new NavigationPart { On = LevelReader.OptBool(level, "navigation", "navigation", true) });
        }

        internal override string Digest(LvlLevel l) => IsOn(l) ? "on" : "off";

        /// <summary>whether the package's level builds navigation: its field, true when it has none</summary>
        internal static bool IsOn(LvlLevel l)
        {
            var p = l != null ? l.Parts.Get<NavigationPart>() : null;
            return p == null || p.On;
        }
    }

    /// <summary>what the navigation feature read of a level</summary>
    internal sealed class NavigationPart
    {
        /// <summary>build where enemies walk when the level loads</summary>
        internal bool On = true;
    }
}
