// TubeKit for Unity's part of the spawn kind "enemy" (the reading part is Editor\Shared\EnemySpawnKind.cs): the Enemy
// field with its search list of the game's Sosig profiles (the ones the game's own spawner offers first, the others
// marked), the fields that apply to the chosen behavior, the checks with their fixes, the fields in levels.json, and the
// Scene view's drawing: a person colored by team with the way it faces and its count, a Guard's view, a Wander's circle,
// and a Patrol's route. A Patrol's points are the spawn's child objects, in their order.
using System;
using System.Collections.Generic;
using TubeKit.Unity;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TubeKit.Backend
{
    internal sealed partial class EnemySpawnKind
    {
        /// <summary>the closest a hostile spawn may stand to the player's start, with nothing between, before the check warns</summary>
        internal const float NearStart = 10f;
        /// <summary>above this many enemies the check warns that the level may run slowly</summary>
        internal const int ManyEnemies = 24;
        /// <summary>the person drawn in the Scene view: the game's enemy is 1.8 m high, 0.25 m round</summary>
        internal const float Height = 1.8f, Round = 0.25f;

        static readonly Color Hostile = new Color(1f, 0.3f, 0.25f), Infected = new Color(0.75f, 0.35f, 1f), Friendly = new Color(0.3f, 0.95f, 0.4f),
                              Unknown = new Color(1f, 0.75f, 0.2f), Route = new Color(1f, 0.85f, 0.3f), Bad = new Color(1f, 0.15f, 0.1f);

        // ------------------------------------------------------------------------------------------ the inspector
        internal override void Inspector(SpawnInspector i)
        {
            var spawn = i.Spawn;
            var p = i.Find("enemy");
            if (p == null) return;
            var r = EditorGUILayout.GetControlRect(true, EditorGUIUtility.singleLineHeight);
            var label = EditorGUI.BeginProperty(r, new GUIContent("Enemy", p.tooltip), p);
            var field = new Rect(r.x, r.y, r.width - 28f, r.height);
            var btn = new Rect(field.xMax + 2f, r.y, 26f, r.height);
            EditorGUI.showMixedValue = p.hasMultipleDifferentValues;
            EditorGUI.BeginChangeCheck();
            var text = EditorGUI.DelayedTextField(field, label, p.stringValue ?? "");
            if (EditorGUI.EndChangeCheck()) p.stringValue = (text ?? "").Trim();
            EditorGUI.showMixedValue = false;
            var rows = Rows();
            bool open = ContentIdField.PickButton(btn, rows.Count > 0, rows.Count > 0 ? "Choose one of the game's enemies."
                : "No game content list. Refresh it in the TubeKit window to choose from the game's enemies.");
            if (open || (i.OpenPicker && rows.Count > 0 && Event.current.type == EventType.Repaint))
            {
                var targets = p.serializedObject.targetObjects;
                ContentIdPicker.Show(btn, rows, p.stringValue, v => ContentIdField.Apply(targets, "enemy", v));
            }
            EditorGUI.EndProperty();
            var prof = SpawnContent.Profile((spawn.enemy ?? "").Trim());
            if (prof != null) EditorGUILayout.LabelField(" ", Describe(prof), EditorStyles.miniLabel);

            i.Prop("team", "Team");
            i.Prop("behavior", "Behavior");
            if (spawn.behavior == SpawnBehavior.Wander) i.Indented("radius", "Radius");
            if (spawn.behavior == SpawnBehavior.Patrol)
            {
                i.Indented("loop", "Loop");
                var pts = Points(spawn);
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.PrefixLabel(" ");
                    EditorGUILayout.LabelField(pts.Count == 1 ? "1 point" : pts.Count + " points", GUILayout.Width(70f));
                    if (GUILayout.Button(new GUIContent("Add Point", "A new point after the last, as a child of the spawn. Move it where the patrol goes."), EditorStyles.miniButton))
                        Ui.Later(() => AddPoint(spawn));
                }
            }
            i.Prop("count", "Count");
            i.Prop("respawn", "Respawn");
            if (spawn.neutral || (prof != null && prof.Family == "SoSec")) i.Prop("neutral", "Neutral Security");
            i.Prop("noLoot", "No Loot");
        }

        /// <summary>the search list: the profiles the game's own spawner offers first, then the rest, marked</summary>
        internal static List<PickRow> Rows()
        {
            var first = new List<PickRow>();
            var rest = new List<PickRow>();
            foreach (var pr in SpawnContent.Profiles)
            {
                bool offered = pr.Spawnable == true;
                string label = Describe(pr) + (pr.Spawnable == false ? ", not on the game's spawner list" : "");
                (offered || pr.Spawnable == null ? first : rest).Add(new PickRow(pr.Id, label, pr.Asset ?? VendoMath.Tail(pr.Id)));
            }
            first.AddRange(rest);
            return first;
        }

        static string Describe(ProfileInfo p)
        {
            var parts = new List<string> { p.Shown };
            if (!string.IsNullOrEmpty(p.Family) && p.Family != "None") parts.Add(p.Family);
            if (!string.IsNullOrEmpty(p.Role) && p.Role != "None") parts.Add(p.Role);
            if (p.Civilian == true) parts.Add("civilian");
            return string.Join(", ", parts.ToArray());
        }

        /// <summary>a Patrol's points: the spawn's child objects in their order, not those that are spawns of their own</summary>
        internal static List<Transform> Points(TubeKitSpawn spawn)
        {
            var list = new List<Transform>();
            foreach (Transform c in spawn.transform)
                if (c.GetComponent<TubeKitSpawn>() == null && c.gameObject.activeInHierarchy && !c.CompareTag("EditorOnly")) list.Add(c);
            return list;
        }

        /// <summary>adds a point 3 m on from the last (or from the spawn, along its way), on the ground below when there is one</summary>
        internal static Transform AddPoint(TubeKitSpawn spawn)
        {
            var pts = Points(spawn);
            var t = spawn.transform;
            Vector3 from = pts.Count > 0 ? pts[pts.Count - 1].position : t.position;
            Vector3 dir = pts.Count > 1 ? (pts[pts.Count - 1].position - pts[pts.Count - 2].position) : Vector3.ProjectOnPlane(t.forward, Vector3.up);
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-4f) dir = Vector3.forward;
            var at = from + dir.normalized * 3f;
            Physics.SyncTransforms();
            if (ItemSpawnKind.Ground(spawn, at + Vector3.up * 2f, 10f, out var hit)) at = hit.point;
            var level = LevelStarter.FindLevel(spawn.gameObject.scene);
            if (level != null && level.enemyNavigation && NavOverlay.Of(spawn.gameObject.scene).Nearest(at, out var walk, out float wd) && wd <= 3f) at = walk;
            var go = new GameObject("Point " + (pts.Count + 1));
            Undo.RegisterCreatedObjectUndo(go, "Add a patrol point");
            Undo.SetTransformParent(go.transform, t, "Add a patrol point");
            go.transform.position = at;
            go.transform.rotation = Quaternion.identity;
            ExportCache.Bump();
            return go.transform;
        }

        // ------------------------------------------------------------------------------------------ the export
        internal override bool Export(SpawnExport e, TubeKitSpawn spawn, LvlSpawn s)
        {
            string id = (spawn.enemy ?? "").Trim();
            string who = "The enemy spawn " + spawn.name;
            if (id.Length == 0)
            {
                Choose(e.Error(who + " names no enemy. Choose one with the search button.", spawn), spawn);
                return false;
            }
            if (!SpawnsFeature.IsContentId(id))
            {
                var near = ProfileByName(id);
                var i = e.Error(who + " names " + id + ", which is not a full content ID of an enemy" + (near != null ? ". The game has an enemy of that name." : ". Choose one with the search button."), spawn);
                if (near != null)
                {
                    i.FixLabel = "Use " + near.Id;
                    i.Fix = () => ExportFix.Change("Use the game's enemy", spawn, () => spawn.enemy = near.Id);
                }
                else Choose(i, spawn);
                return false;
            }
            var prof = SpawnContent.Profile(id);
            if (SpawnContent.Listed && prof == null)
            {
                if (SpawnContent.Item(id) != null)
                {
                    var i = e.Error(who + " names " + VendoMath.Tail(id) + ", which is an item, not an enemy. Make it an Item Spawn.", spawn);
                    i.FixLabel = "Make it an Item Spawn";
                    i.Fix = () => ExportFix.Change("Make it an Item Spawn", spawn, () =>
                    {
                        spawn.kind = SpawnKinds.Get<ItemSpawnKind>().Word;
                        spawn.item = id;
                        spawn.enemy = "";
                    });
                    return false;
                }
                var near = ProfileByName(VendoMath.Tail(id));
                if (near != null)
                {
                    var w = e.Warning(who + " names " + id + ", which the game content list does not have. The game's enemy of that name is " + near.Id + ".", spawn);
                    w.FixLabel = "Use " + near.Id;
                    w.Fix = () => ExportFix.Change("Use the game's enemy", spawn, () => spawn.enemy = near.Id);
                }
                else Choose(e.Warning(who + " names " + id + ", which the game content list does not have, so the game may not place it. Choose another, or refresh the list in the TubeKit window.", spawn), spawn);
            }
            var level = e.Level.Level;
            if (!level.enemyNavigation)
            {
                var i = e.Error(who + " places enemies, but the level's Enemy Navigation is off, so they cannot walk. Turn it on.", spawn);
                i.FixLabel = "Turn on Enemy Navigation";
                i.Fix = () => ExportFix.Change("Turn on Enemy Navigation", level, () => level.enemyNavigation = true);
            }
            var es = new EnemySpawn
            {
                Id = id,
                Team = Teams[(int)spawn.team],
                Behavior = Behaviors[(int)spawn.behavior],
                Count = Mathf.Clamp(spawn.count, 1, MostCount),
                Radius = Mathf.Clamp(spawn.radius, LeastRadius, MostRadius),
                Loop = Loops[(int)spawn.loop],
                Respawn = spawn.respawn,
                Neutral = spawn.neutral,
                NoLoot = spawn.noLoot,
            };
            if (spawn.respawn != 0f && (spawn.respawn < LeastRespawn || spawn.respawn > MostRespawn))
            {
                float to = spawn.respawn < LeastRespawn ? LeastRespawn : MostRespawn;
                var i = e.Error(who + " respawns after " + spawn.respawn.ToString("0.#") + " s. Respawn is 0 for never, or from 5 to 3600 s.", spawn);
                i.FixLabel = "Set it to " + to.ToString("0") + " s";
                i.Fix = () => ExportFix.Change("Set the respawn", spawn, () => spawn.respawn = to);
                return false;
            }
            if (spawn.behavior == SpawnBehavior.Patrol)
            {
                var pts = Points(spawn);
                if (pts.Count < 2)
                {
                    var i = e.Error(who + " patrols, but it has " + (pts.Count == 0 ? "no points" : "1 point") + ". A patrol needs at least 2: the spawn's child objects, in order.", spawn);
                    i.FixLabel = "Add points from the spawn";
                    i.Fix = () => { for (int k = Points(spawn).Count; k < 2; k++) AddPoint(spawn); };
                    return false;
                }
                if (pts.Count > MostPoints)
                {
                    e.Error(who + " has " + pts.Count + " patrol points. A patrol has at most " + MostPoints + ".", spawn);
                    return false;
                }
                foreach (var pt in pts) es.Points.Add(new[] { pt.position.x, pt.position.y, pt.position.z });
            }
            s.Parts.Set(es);
            if (level.enemyNavigation) Walkable(e, spawn);
            if (prof != null && prof.Spawnable == false)
                e.Note(who + " places " + prof.Shown + ", which the game's own Sosig spawner does not offer: a test or Hub profile. It may not fight or move as an enemy does.", spawn);
            NearTheStart(e, spawn, prof);
            return true;
        }

        /// <summary>the farthest a check's fix moves a spawn or a point onto walkable ground, in meters</summary>
        internal const float MoveAtMost = 20f;

        /// <summary>the spawn and its patrol points on walkable ground (within NavOverlay.OnGround), with fixes that move them onto it</summary>
        static void Walkable(SpawnExport e, TubeKitSpawn spawn)
        {
            var nav = e.Nav;
            string who = "The enemy spawn " + spawn.name;
            if (nav.OpenTriangles == 0)
            {
                e.Warning(who + " stands in a level with no walkable ground, so its enemies cannot move. Enemies walk on the level's colliders: give the level floors with colliders.", spawn);
                return;
            }
            var t = spawn.transform;
            if (nav.Nearest(t.position, out var near, out float d) && d > NavOverlay.OnGround)
            {
                bool shut = nav.NearestAny(t.position, out _, out float anyD) && anyD <= NavOverlay.OnGround;
                var i = shut
                    ? e.Warning(who + " stands inside a solid object, where no enemy can go: the nearest walkable ground is " + d.ToString("0.#") + " m away. Move it onto the nearest walkable point.", spawn)
                    : e.Warning(who + " is not on walkable ground: the nearest is " + d.ToString("0.#") + " m away. Its enemies stand still there. Move it onto the nearest walkable point.", spawn);
                if (d <= MoveAtMost)
                {
                    i.FixLabel = "Move it onto the nearest walkable point";
                    i.Fix = () => ExportFix.Change("Move the spawn onto walkable ground", t, () => t.position = near);
                }
            }
            if (spawn.behavior != SpawnBehavior.Patrol) return;
            var off = new List<Transform>();
            foreach (var p in Points(spawn))
                if (nav.Nearest(p.position, out _, out float pd) && pd > NavOverlay.OnGround) off.Add(p);
            if (off.Count == 0) return;
            bool one = off.Count == 1;
            var w = e.Warning(one
                ? who + " has a patrol point, " + off[0].name + ", off walkable ground, so the patrol cannot reach it. Move it onto the nearest walkable point."
                : who + " has " + off.Count + " patrol points off walkable ground, so the patrol cannot reach them. Move them onto the nearest walkable points.", spawn);
            w.FixLabel = one ? "Move it onto the nearest walkable point" : "Move them onto the nearest walkable points";
            w.Fix = () =>
            {
                var objs = new List<Object>();
                foreach (var p in off) objs.Add(p);
                ExportFix.Change("Move the patrol points onto walkable ground", objs, () =>
                {
                    foreach (var p in off)
                        if (nav.Nearest(p.position, out var q, out float qd) && qd <= MoveAtMost) p.position = q;
                });
            };
        }

        static ProfileInfo ProfileByName(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            foreach (var p in SpawnContent.Profiles)
                if (VendoMath.Tail(p.Id) == name || p.Asset == name) return p;
            return null;
        }

        static void Choose(Issue i, TubeKitSpawn spawn)
        {
            i.FixLabel = "Choose an enemy";
            i.Fix = () => SpawnEditor.OpenPicker(spawn);
        }

        /// <summary>the team the game gives the spawn's enemies: its own, or for Auto by the profile's family (null when not known)</summary>
        internal static SpawnTeam? TeamOf(TubeKitSpawn spawn, ProfileInfo prof)
        {
            if (spawn.team != SpawnTeam.Auto) return spawn.team;
            if (prof == null || prof.Family == null) return null;
            return prof.Family == "Greydog" ? SpawnTeam.Infected : prof.Family == "Hub" ? SpawnTeam.Friendly : SpawnTeam.Hostile;
        }

        /// <summary>a hostile spawn within NearStart of the player's start with nothing between: a death puts the player back beside it</summary>
        static void NearTheStart(SpawnExport e, TubeKitSpawn spawn, ProfileInfo prof)
        {
            var team = TeamOf(spawn, prof);
            if (team == SpawnTeam.Friendly) return;
            var starts = e.Level.Find<TubeKitPlayerStart>();
            if (starts.Count == 0) return;
            var head = starts[0].transform.position + Vector3.up * 1.6f;
            var eye = spawn.transform.position + Vector3.up * 1.6f;
            float d = Vector3.Distance(head, eye);
            if (d > NearStart) return;
            Physics.SyncTransforms();
            foreach (var h in Physics.RaycastAll(head, (eye - head).normalized, d, ~0, QueryTriggerInteraction.Ignore))
                if (h.collider.gameObject.scene == spawn.gameObject.scene && !h.collider.transform.IsChildOf(spawn.transform)) return;
            e.Warning("The enemy spawn " + spawn.name + " stands " + d.ToString("0.#") + " m from the Player Start with nothing between. A player who dies comes back at the start, beside it. Move it farther, or behind cover.", spawn);
        }

        internal override void ExportAll(SpawnExport e, List<KeyValuePair<TubeKitSpawn, LvlSpawn>> mine)
        {
            int n = 0;
            foreach (var kv in mine) n += kv.Value.Parts.Get<EnemySpawn>().Count;
            if (mine.Count == 0) return;
            var at = mine[mine.Count - 1].Key;
            if (n > MostEnemies) e.Error("The level has " + n + " enemies, counted with Count. A level has at most " + MostEnemies + ".", at);
            else if (n > ManyEnemies) e.Warning("The level has " + n + " enemies, counted with Count. Each one costs the game much: above " + ManyEnemies + " the level may run slowly.", at);
        }

        // ------------------------------------------------------------------------------------------ levels.json
        internal override void Write(JsonOut.Obj o, LvlSpawn s)
        {
            var e = s.Parts.Get<EnemySpawn>();
            if (e == null) return;
            o.Add("id", JsonOut.Text(e.Id));
            if (e.Team != "auto") o.Add("team", JsonOut.Text(e.Team));
            if (e.Behavior != "guard") o.Add("behavior", JsonOut.Text(e.Behavior));
            if (e.Count != 1) o.Add("count", JsonOut.Int(e.Count));
            if (e.Behavior == "wander" && e.Radius != DefaultRadius) o.Add("radius", JsonOut.Num(e.Radius));
            if (e.Behavior == "patrol")
            {
                if (e.Loop != "loop") o.Add("loop", JsonOut.Text(e.Loop));
                var arr = new JsonOut.Arr();
                foreach (var p in e.Points) arr.Add(SpawnsFeature.JsonVec(p));
                o.Add("points", arr);
            }
            if (e.Respawn != 0f) o.Add("respawn", JsonOut.Num(e.Respawn));
            if (e.Neutral) o.Add("neutral", JsonOut.Bool(true));
            if (e.NoLoot) o.Add("noLoot", JsonOut.Bool(true));
        }

        // ------------------------------------------------------------------------------------------ the Scene view
        internal override Bounds? Box(TubeKitSpawn spawn) => new Bounds(Vector3.up * Height * 0.5f, new Vector3(Round * 2f, Height, Round * 2f));

        internal static Color ColorOf(TubeKitSpawn spawn)
        {
            switch (TeamOf(spawn, SpawnContent.Profile((spawn.enemy ?? "").Trim())))
            {
                case SpawnTeam.Hostile: return Hostile;
                case SpawnTeam.Infected: return Infected;
                case SpawnTeam.Friendly: return Friendly;
                default: return Unknown;
            }
        }

        /// <summary>true when the spawn's enemies cannot walk here: the level's navigation is off, or no walkable ground is near the spawn</summary>
        internal static bool CannotWalk(TubeKitSpawn spawn)
        {
            var level = SceneCache.Level(spawn.gameObject.scene);
            if (level == null) return false;
            if (!level.enemyNavigation) return true;
            var nav = NavOverlay.Recent(spawn.gameObject.scene);
            return nav != null && !nav.Walkable(spawn.transform.position);
        }

        internal override void Gizmo(TubeKitSpawn spawn, bool selected)
        {
            var t = spawn.transform;
            var c = CannotWalk(spawn) || (spawn.enemy ?? "").Trim().Length == 0 ? Bad : ColorOf(spawn);
            var fwd = Vector3.ProjectOnPlane(t.forward, Vector3.up);
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            fwd.Normalize();
            var pos = t.position;
            // something to click: a faint box the person's size
            var old = Gizmos.matrix;
            Gizmos.matrix = Matrix4x4.TRS(pos, Quaternion.LookRotation(fwd), Vector3.one);
            Gizmos.color = new Color(c.r, c.g, c.b, selected ? 0.18f : 0.07f);
            Gizmos.DrawCube(Vector3.up * Height * 0.5f, new Vector3(Round * 2f, Height, Round * 2f));
            Gizmos.matrix = old;
            // the person: a capsule, its head, and the way it faces
            Handles.color = new Color(c.r, c.g, c.b, 0.95f);
            Capsule(pos, Round, Height);
            Handles.DrawLine(pos + Vector3.up * 1.5f, pos + Vector3.up * 1.5f + fwd * 0.6f, 2f);
            Handles.ConeHandleCap(0, pos + Vector3.up * 1.5f + fwd * 0.6f, Quaternion.LookRotation(fwd), 0.12f, EventType.Repaint);
            int count = Mathf.Clamp(spawn.count, 1, MostCount);
            if (count > 1)
            {
                Handles.color = new Color(c.r, c.g, c.b, 0.5f);
                Handles.DrawWireDisc(pos + Vector3.up * 0.02f, Vector3.up, Spread + Round);
            }
            switch (spawn.behavior)
            {
                case SpawnBehavior.Guard:
                    Handles.color = new Color(c.r, c.g, c.b, selected ? 0.16f : 0.08f);
                    Handles.DrawSolidArc(pos + Vector3.up * 0.05f, Vector3.up, Quaternion.AngleAxis(-45f, Vector3.up) * fwd, 90f, 4f);
                    Handles.color = new Color(c.r, c.g, c.b, 0.6f);
                    Handles.DrawWireArc(pos + Vector3.up * 0.05f, Vector3.up, Quaternion.AngleAxis(-45f, Vector3.up) * fwd, 90f, 4f);
                    break;
                case SpawnBehavior.Wander:
                    float r = Mathf.Clamp(spawn.radius, LeastRadius, MostRadius);
                    Handles.color = new Color(c.r, c.g, c.b, selected ? 0.1f : 0.04f);
                    Handles.DrawSolidDisc(pos + Vector3.up * 0.04f, Vector3.up, r);
                    Handles.color = new Color(c.r, c.g, c.b, 0.8f);
                    Handles.DrawWireDisc(pos + Vector3.up * 0.04f, Vector3.up, r, 2f);
                    break;
                case SpawnBehavior.Patrol:
                    DrawRoute(spawn, c);
                    break;
            }
            var cam = SceneView.currentDrawingSceneView != null ? SceneView.currentDrawingSceneView.camera : Camera.current;
            if (!selected && cam != null && (cam.transform.position - pos).sqrMagnitude > 25f * 25f) return;
            var prof = SpawnContent.Profile((spawn.enemy ?? "").Trim());
            string name = prof != null ? prof.Shown : (spawn.enemy ?? "").Trim().Length > 0 ? VendoMath.Tail(spawn.enemy.Trim()) : "No enemy";
            if (count > 1) name = count + " x " + name;
            Handles.Label(pos + Vector3.up * (Height + 0.25f), name, SpawnEditor.LabelStyle);
        }

        static void Capsule(Vector3 foot, float radius, float height)
        {
            var low = foot + Vector3.up * radius;
            var high = foot + Vector3.up * (height - radius);
            Handles.DrawWireDisc(low, Vector3.up, radius);
            Handles.DrawWireDisc(high, Vector3.up, radius);
            foreach (var d in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
                Handles.DrawLine(low + d * radius, high + d * radius);
            Handles.DrawWireArc(high, Vector3.right, Vector3.forward, 180f, radius);
            Handles.DrawWireArc(high, Vector3.forward, Vector3.left, 180f, radius);
            Handles.DrawWireArc(low, Vector3.right, Vector3.back, 180f, radius);
            Handles.DrawWireArc(low, Vector3.forward, Vector3.right, 180f, radius);
        }

        /// <summary>the route through the points with an arrow on each leg, back to the first for Loop, a point at each with its number</summary>
        static void DrawRoute(TubeKitSpawn spawn, Color c)
        {
            var pts = Points(spawn);
            if (pts.Count == 0) return;
            var lift = Vector3.up * 0.1f;
            Handles.color = new Color(Route.r, Route.g, Route.b, 0.6f);
            Handles.DrawDottedLine(spawn.transform.position + lift, pts[0].position + lift, 4f);
            Handles.color = Route;
            int legs = spawn.loop == SpawnLoop.Loop && pts.Count > 2 ? pts.Count : pts.Count - 1;
            for (int k = 0; k < legs; k++)
            {
                var a = pts[k].position + lift;
                var b = pts[(k + 1) % pts.Count].position + lift;
                Handles.DrawLine(a, b, 2f);
                var dir = b - a;
                if (dir.sqrMagnitude > 0.01f) Handles.ConeHandleCap(0, a + dir * 0.5f, Quaternion.LookRotation(dir), 0.25f, EventType.Repaint);
            }
            for (int k = 0; k < pts.Count; k++)
            {
                Handles.color = Route;
                Handles.DrawWireDisc(pts[k].position + lift, Vector3.up, 0.2f);
                Handles.Label(pts[k].position + Vector3.up * 0.45f, (k + 1).ToString(), SpawnEditor.LabelStyle);
            }
        }
    }
}
