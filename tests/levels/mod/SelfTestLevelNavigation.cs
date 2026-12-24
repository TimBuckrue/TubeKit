// The suite "levels-navigation", of the level feature "navigation" (found by its method AddFeatureSuites_Navigation):
//   - the floor level, built in code with Navigation at its default: a NavMesh with triangles, a point on the floor is
//     on it, a point in the air is not, and the surface stands on the level's root
//   - the yard, a package level of format 1 with no navigation field: it has a NavMesh too, its floor on it
//   - "TubeKit Test No Navigation", built in code with Navigation false: no NavMesh at all
//   - after each return to the Hub, the Hub's NavMesh has as many triangles as before any level: nothing of a level's is
//     left
//   - "TubeKit Test Navigation Pillar", a floor with a box 2 x 3 x 2 m on it: whether the game's build makes an island
//     of NavMesh inside the box (logged, as TubeKit for Unity's overlay finds one, and shuts it), that no path from the
//     floor reaches it, and that the floor within the agent's radius of the box is not walkable
//
// Start it with: RETUBED.exe --play --desktop -- -tubekit-selftest tubekit.test.levels:levels-navigation
using System.Collections;
using TubeKit;
using UnityEngine;
using UnityEngine.AI;

namespace TubeKitLevelsTest
{
    public partial class LevelsTestMod
    {
        internal LevelHandle NoNav, NavPillar;
        static readonly Vector3 PillarAt = new Vector3(4f, 1.5f, 4f), PillarSize = new Vector3(2f, 3f, 2f);

        void AddFeatureSuites_Navigation()
        {
            if (!Mod.SelfTest.Requested) return;
            NoNav = Mod.Levels.Add(new LevelDefinition
            {
                Id = "TestNoNavigation",
                Name = "TubeKit Test No Navigation",
                Description = "A floor with Navigation off. It must have no NavMesh.",
                Navigation = false,
                Build = BuildBare,
            });
            NavPillar = Mod.Levels.Add(new LevelDefinition
            {
                Id = "TestNavigationPillar",
                Name = "TubeKit Test Navigation Pillar",
                Description = "A floor with a box 2 x 3 x 2 m on it, for the NavMesh inside and around it.",
                Build = BuildPillar,
            });
            Mod.SelfTest.Suite("levels-navigation", Navigation, new SelfTestOptions { TimeLimitSeconds = 1200f });
        }

        IEnumerator BuildPillar(LevelBuildContext ctx)
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "TubeKit test pillar floor";
            floor.transform.SetParent(ctx.Root, false);
            floor.transform.position = new Vector3(0f, -0.5f, 0f);
            floor.transform.localScale = new Vector3(20f, 1f, 20f);
            floor.layer = EnvironmentLayer;
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = "TubeKit test pillar";
            box.transform.SetParent(ctx.Root, false);
            box.transform.position = PillarAt;
            box.transform.localScale = PillarSize;
            box.layer = EnvironmentLayer;
            ctx.SetSpawn(new Vector3(0f, 0f, -4f), Quaternion.identity);
            yield return null;
        }

        static int NavTriangles() => NavMesh.CalculateTriangulation().indices.Length / 3;

        static bool OnNavMesh(Vector3 p, float within) => NavMesh.SamplePosition(p, out _, within, NavMesh.AllAreas);

        IEnumerator Enter(SelfTestRun run, LevelHandle level)
        {
            yield return run.LoadLevel(level.ContentId);
            yield return Until(() => level.IsBuilt || level.FailReason != null, 30f);
            yield return run.WaitGame(1f);
            run.Check($"{level.Definition.Name} was built", level.IsBuilt, level.FailReason ?? "");
        }

        IEnumerator Leave(SelfTestRun run, LevelHandle level, int hubTriangles)
        {
            yield return run.ReturnToHub();
            yield return Until(() => !level.IsCurrent, 30f);
            yield return run.WaitGame(1f);
            int now = NavTriangles();
            run.Check($"after {level.Definition.Name}, nothing of its NavMesh is left in the Hub", now == hubTriangles, $"{now} triangles, {hubTriangles} before");
        }

        IEnumerator Navigation(SelfTestRun run)
        {
            run.Stage("listing", 660f);
            yield return run.WaitForHub();
            yield return run.WaitGame(2f);
            int hub = NavTriangles();
            run.Log($"the Hub's NavMesh: {hub} triangles");
            run.Check("the floor level has Navigation on by default", Floor.Definition.Navigation);
            run.Check("the yard, of format 1, has navigation on", Yard != null && Yard.Definition.Navigation);

            run.Stage("the floor level, built in code", 320f);
            yield return Enter(run, Floor);
            if (Floor.IsBuilt)
            {
                int tris = NavTriangles();
                run.Check("the level has a NavMesh", tris > 0, tris + " triangles");
                run.Check("a point on the floor is on it", OnNavMesh(new Vector3(8f, 0f, -8f), 0.3f));
                run.Check("a point in the air is not", !OnNavMesh(new Vector3(8f, 5f, -8f), 0.5f));
                var root = Probe.Named(Floor.Definition.Name).Find(g => g.transform.parent == null);
                run.Check("the NavMesh is the surface's on the level's root", root != null && root.GetComponent("NavMeshSurface") != null);
            }
            yield return Leave(run, Floor, hub);

            if (Yard != null)
            {
                run.Stage("the yard, a package level", 320f);
                yield return Enter(run, Yard);
                if (Yard.IsBuilt)
                {
                    run.Check("the yard has a NavMesh", NavTriangles() > 0, NavTriangles() + " triangles");
                    run.Check("a point on the yard's floor is on it", OnNavMesh(new Vector3(10f, 0f, -10f), 0.3f));
                }
                yield return Leave(run, Yard, hub);
            }

            run.Stage("a box 2 x 3 x 2 m on the floor", 320f);
            yield return Enter(run, NavPillar);
            if (NavPillar.IsBuilt)
            {
                var inside = new Vector3(PillarAt.x, 0f, PillarAt.z);
                bool island = NavMesh.SamplePosition(inside, out var ih, 0.3f, NavMesh.AllAreas);
                run.Log($"the floor inside the box: {(island ? "on the NavMesh, an island, at " + ih.position : "not on the NavMesh")}. TubeKit for Unity's overlay finds such an island and shuts it");
                if (island && NavMesh.SamplePosition(new Vector3(-6f, 0f, -6f), out var oh, 0.5f, NavMesh.AllAreas))
                {
                    var path = new NavMeshPath();
                    NavMesh.CalculatePath(oh.position, ih.position, NavMesh.AllAreas, path);
                    run.Check("no path from the floor reaches the inside of the box", path.status != NavMeshPathStatus.PathComplete, path.status.ToString());
                }
                else run.Check("no path from the floor reaches the inside of the box", true, island ? "no floor point found" : "the build made no island");
                var side = new Vector3(PillarAt.x, 0f, PillarAt.z + PillarSize.z / 2f + 0.15f);
                run.Check("the floor 0.15 m from the box's side is not walkable (the agent is 0.4 m round)", !NavMesh.SamplePosition(side, out var sh, 0.05f, NavMesh.AllAreas),
                          NavMesh.SamplePosition(side, out sh, 1f, NavMesh.AllAreas) ? $"the nearest NavMesh point is {Vector3.Distance(side, sh.position):F2} m away" : "none within 1 m");
            }
            yield return Leave(run, NavPillar, hub);

            run.Stage("a level with navigation off", 320f);
            yield return Enter(run, NoNav);
            if (NoNav.IsBuilt) run.Check("the level has no NavMesh", NavTriangles() == 0, NavTriangles() + " triangles");
            yield return Leave(run, NoNav, hub);
        }
    }
}
