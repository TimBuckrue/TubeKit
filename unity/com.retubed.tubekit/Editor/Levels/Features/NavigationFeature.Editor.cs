// TubeKit for Unity's part of the level feature "navigation" (the reading part is Editor\Shared\NavigationFeature.cs):
// the TubeKit Level's Enemy Navigation checkbox in the Game group, its field in levels.json (written only when off, as
// on is the default), and a note with a fix when it is off. Under it, Show Enemy Navigation: the Scene view draws where
// the game's enemies can walk, worked out as the game does it (NavOverlay), translucent blue, for this editor session.
// The checks of the enemy spawns use the same (EnemySpawnKind.Editor.cs).
using TubeKit.Unity;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Backend
{
    internal sealed partial class NavigationFeature
    {
        internal override string InspectorGroup => LevelInspector.Game;

        internal override void Inspector(LevelInspector i)
        {
            // a course has no enemies, so no navigation: the box is hidden there, and the game builds none (CourseFeature.Define)
            if (CourseFeature.IsCourseScene(i.Level.gameObject.scene)) return;
            i.Prop("enemyNavigation", "Enemy Navigation");
            var level = i.Level;
            if (!level.enemyNavigation) return;
            var scene = level.gameObject.scene;
            bool shown = NavOverlay.Shown(scene);
            using (new EditorGUI.IndentLevelScope())
            {
                bool next = EditorGUILayout.Toggle(new GUIContent("Show Enemy Navigation",
                    "Draws where enemies can walk in the Scene view, translucent blue, as the game works it out when the level loads. It follows every change of the level's colliders."), shown);
                if (next != shown) NavOverlay.Show(scene, next);
                if (next)
                {
                    // the overlay as last made: an inspector draw never builds it (NavOverlay.Recent)
                    var nav = NavOverlay.Recent(scene);
                    if (nav != null)
                        EditorGUILayout.LabelField(" ", nav.OpenTriangles == 0 ? "No walkable ground. Enemies need floors of colliders." : nav.OpenTriangles + " walkable triangles", EditorStyles.miniLabel);
                }
            }
        }

        internal override void Export(LevelExport e)
        {
            var level = e.Level;
            e.Lvl.Parts.Set(new NavigationPart { On = level.enemyNavigation });
            if (level.enemyNavigation || CourseFeature.IsCourseScene(e.Scene)) return;
            var i = e.Note("Enemy Navigation is off, so enemies cannot walk in this level, and the VendO's Sosig spawner does nothing in it.", level);
            i.FixLabel = "Turn on Enemy Navigation";
            i.Fix = () => ExportFix.Change("Turn on Enemy Navigation", level, () => level.enemyNavigation = true);
        }

        internal override void Write(JsonOut.Obj o, LvlLevel l)
        {
            if (!IsOn(l)) o.Add("navigation", JsonOut.Bool(false));
        }

        internal override string Since => "1.2.0";
    }
}
