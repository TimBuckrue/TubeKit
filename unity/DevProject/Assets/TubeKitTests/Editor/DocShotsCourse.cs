// DocShots for the course pages (level-course.md, level-course-targets.md): the docs level Yard in the states those pages
// leave it.
//
//   "level":  "course-made"     yard, then level-course.md step 1: Make It a Course
//             "course"          yard, then level-course.md steps 1 to 7: the pack, three paper targets (the third with a
//                               hard cover), the plate that sends "plate down", the slider that waits for it, and the medals
//             "course-targets"  yard made a course, with one target of each type in four rows 4 to 11.5 m ahead, facing the start
using TubeKit.Backend;
using TubeKit.Unity.Editor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TubeKit.Unity.DevTests
{
    internal static class PageLevelCourse
    {
        internal static void Apply(Scene scene, TubeKitLevel level, string state)
        {
            if (state != "course-made" && state != "course" && state != "course-targets") return;
            var course = CourseFeature.MakeCourse(level);
            if (state == "course")
            {
                course.pack = "Rail Kit Courses";
                Target(scene, "Paper 1", "paper", "", new Vector3(-2f, 1.3f, 8f));
                Target(scene, "Paper 2", "paper", "", new Vector3(0f, 1.3f, 8f));
                Target(scene, "Paper 3", "paper", "halfLeft", new Vector3(2f, 1.3f, 8f));
                Target(scene, "Plate", "steel", "plate20", new Vector3(-3.5f, 0f, 7f)).targetSends = "plate down";
                var slider = Target(scene, "Slider", "animated", "", new Vector3(3.5f, 1.3f, 9f));
                slider.targetMotion = "slideUp";
                slider.targetStartsOn = "plate down";
                var m = TubeKitCourseEditor.Suggested(CourseTally.Of(scene).Points, 8f);
                course.bronze = m[0]; course.silver = m[1]; course.gold = m[2];
            }
            if (state == "course-targets")
            {
                string[][] row =
                {
                    new[] { "paper", "" }, new[] { "paper", "halfLeft" }, new[] { "paper", "tuxedo" }, new[] { "noShoot", "" },
                    new[] { "animated", "" }, new[] { "steel", "popper" }, new[] { "steel", "plate20" }, new[] { "spinner", "texasStar4" },
                    new[] { "plateRack", "stand" }, new[] { "plinth", "left" }, new[] { "climb", "long" },
                };
                // four rows of three, 6 m apart, so the Scene view's labels stand clear of each other (4 m was too close)
                for (int k = 0; k < row.Length; k++)
                {
                    string t = row[k][0];
                    bool high = t == "paper" || t == "noShoot" || t == "animated" || t == "plinth" || t == "climb";
                    int r = k / 3, c = k % 3;
                    Target(scene, (t + " " + row[k][1]).Trim(), t, row[k][1], new Vector3(-6f + 6f * c, high ? 1.3f : 0f, 4f + 2.5f * r));
                }
            }
        }

        static TubeKitSpawn Target(Scene scene, string name, string type, string variant, Vector3 at)
        {
            var go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, 180f, 0f));
            var s = go.AddComponent<TubeKitSpawn>();
            s.kind = "courseTarget";
            s.targetType = type;
            s.targetVariant = variant;
            return s;
        }
    }
}
