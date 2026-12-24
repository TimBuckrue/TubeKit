// The level feature "motion" in TubeKit for Unity: a clip made as the Animation window makes it (an Animator with its
// controller, or a legacy Animation) is sampled into keys, read back from levels.json as the game reads it, and every
// check fires on the scene it is about, with its fix where one exists.
using System.IO;
using System.Linq;
using TubeKit.Backend;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TubeKit.Unity.DevTests
{
    internal static class MotionTests
    {
        static Scene Starter(string name, out TubeKitLevel level)
        {
            var scene = LevelStarter.Make(Ctx.AssetDir + "/" + name + ".unity", name, null, true, out string why);
            T.Need(scene.IsValid(), "the starter made the level: " + why);
            level = LevelStarter.FindLevel(scene);
            T.Need(level != null, "the starter scene has a TubeKit Level");
            ExportCache.Bump();
            return scene;
        }

        static GameObject Cube(Scene scene, string name, Vector3 pos, Vector3 scale, Transform parent = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            if (parent != null) go.transform.SetParent(parent, false);
            else SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            return go;
        }

        /// <summary>a curve through the points, straight between them (Linear tangents)</summary>
        static AnimationCurve Linear(params float[] tv)
        {
            var keys = new Keyframe[tv.Length / 2];
            for (int i = 0; i < keys.Length; i++)
            {
                float t = tv[i * 2], v = tv[i * 2 + 1];
                float inS = i > 0 ? (v - tv[i * 2 - 1]) / (t - tv[i * 2 - 2]) : 0f;
                float outS = i < keys.Length - 1 ? (tv[i * 2 + 3] - v) / (tv[i * 2 + 2] - t) : 0f;
                if (i == 0) inS = outS;
                if (i == keys.Length - 1) outS = inS;
                keys[i] = new Keyframe(t, v, inS, outS);
            }
            return new AnimationCurve(keys);
        }

        /// <summary>a clip saved as an asset, with its curves (path, type, property, curve)</summary>
        static AnimationClip Clip(string name, bool loop, params (string path, System.Type type, string prop, AnimationCurve curve)[] curves)
        {
            var clip = new AnimationClip { name = name };
            foreach (var c in curves) AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(c.path, c.type, c.prop), c.curve);
            var s = AnimationUtility.GetAnimationClipSettings(clip);
            s.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, s);
            AssetDatabase.CreateAsset(clip, Ctx.AssetDir + "/" + name + ".anim");
            return clip;
        }

        /// <summary>an Animator that plays the clip, as the Animation window's Create makes it</summary>
        static Animator Animate(GameObject go, AnimationClip clip)
        {
            var ac = AnimatorController.CreateAnimatorControllerAtPathWithClip(Ctx.AssetDir + "/" + clip.name + ".controller", clip);
            var a = go.AddComponent<Animator>();
            a.runtimeAnimatorController = ac;
            a.applyRootMotion = false;
            ExportCache.Bump();
            return a;
        }

        static (string, System.Type, string, AnimationCurve) PosX(AnimationCurve c) => ("", typeof(Transform), "m_LocalPosition.x", c);
        static (string, System.Type, string, AnimationCurve) PosY(AnimationCurve c) => ("", typeof(Transform), "m_LocalPosition.y", c);

        static IssueList Check(TubeKitLevel level)
        {
            ExportCache.Bump();
            return LevelExporter.Validate(level);
        }

        static LvlLevel ExportAndRead(Scene scene, string folderName, out string json)
        {
            EditorSceneManager.SaveScene(scene);
            string folder = Path.Combine(Ctx.DiskDir, folderName);
            var r = ItemExporter.Export(new GameObject[0], folder, new ExportOptions { Levels = new System.Collections.Generic.List<Object> { AssetDatabase.LoadAssetAtPath<SceneAsset>(scene.path) } });
            Issues.NoErrors(r.Issues, "the export");
            json = File.ReadAllText(Path.Combine(folder, "levels.json"));
            var size = Files.SizeIn(folder);
            var items = PackageReader.Read(File.ReadAllText(Path.Combine(folder, "items.json")), size);
            var doc = LevelReader.Read(json, items, size);
            T.True(doc.Error == null, "levels.json reads: " + doc.Error);
            T.Need(doc.Levels.Count == 1, "one level read back: " + string.Join(", ", doc.Skipped.Select(kv => kv.Value)));
            return doc.Levels[0];
        }

        static int NodeNamed(LvlLevel l, string name) => l.Nodes.FindIndex(n => n.Name == name);

        /// <summary>
        /// A door that slides 1.5 m in 0.5 s on two Linear keys, waiting for a signal: one motion on the door's node, two
        /// keys exactly, its sweep around the door's collider over the slide, minReader 2, and the scene left as it was
        /// </summary>
        [TkTest]
        static void DoorExportsItsTwoKeys()
        {
            var scene = Starter("MotionDoor", out var level);
            var door = Cube(scene, "Door", new Vector3(5f, 1f, 0f), new Vector3(1.5f, 2f, 0.1f));
            Animate(door, Clip("DoorOpen", false, PosX(Linear(0f, 5f, 0.5f, 6.5f))));
            var tk = door.AddComponent<TubeKitMotion>();
            tk.starts = MotionStarts.WaitsForASignal;
            Issues.NoErrors(Check(level), "the door");
            var l = ExportAndRead(scene, "door", out string json);
            T.Near(5f, door.transform.localPosition.x, 1e-5f, "the scene's door is back where it was");
            var ms = MotionFeature.MotionsOf(l);
            T.Need(ms.Count == 1, "one motion: " + ms.Count);
            var m = ms[0];
            T.Equal(NodeNamed(l, "Door"), m.Node, "on the door's node");
            T.Equal(MotionFeature.StartsSignal, m.Starts, "it waits for a signal");
            T.Equal(MotionFeature.PlaysOnce, m.Plays, "Loop Time off: once");
            T.Near(0.5f, m.Length, 1e-5f, "0.5 s long");
            T.Need(m.Tracks.Count == 1 && m.Tracks[0].Keys[MotionFeature.Pos] != null, "one track with positions");
            var k = m.Tracks[0].Keys[MotionFeature.Pos];
            T.Equal(2, k.Count, "a straight slide keeps its two keys");
            T.Near(new[] { 5f, 1f, 0f, 6.5f, 1f, 0f }, k.Values, 1e-4f, "from 5 to 6.5 along x");
            T.True(m.Tracks[0].Keys[MotionFeature.Rot] == null, "no rotation channel: the clip does not turn it");
            T.Need(m.Sweep != null, "a sweep");
            T.Near(new[] { 4.25f, 0f, -0.05f, 7.25f, 2f, 0.05f }, m.Sweep, 1e-3f, "the sweep covers the door from start to end");
            T.True(json.Contains("\"minReader\": 2,"), "minReader 2: an older TubeKit would show a door that does not move");
            T.True(json.Contains("\"starts\": \"signal\""), "starts is written");
            T.False(json.Contains("\"plays\""), "once is the default, so plays is not written");
        }

        /// <summary>an eased clip (Auto tangents) keeps more keys, few, and they reproduce the curve within 0.5 mm at 60 samples a second</summary>
        [TkTest]
        static void EasedClipKeepsFewKeysWithinTheSlack()
        {
            var scene = Starter("MotionEase", out var level);
            var box = Cube(scene, "Slider", new Vector3(6f, 1f, 3f), Vector3.one * 0.5f);
            var curve = new AnimationCurve(new Keyframe(0f, 6f), new Keyframe(2f, 8f));
            for (int i = 0; i < curve.length; i++) AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto);
            Animate(box, Clip("SliderEase", true, PosX(curve)));
            var l = ExportAndRead(scene, "ease", out _);
            var m = MotionFeature.MotionsOf(l).Single();
            T.Equal(MotionFeature.PlaysLoop, m.Plays, "Loop Time on: loop");
            var k = m.Tracks[0].Keys[MotionFeature.Pos];
            // the rule's own count: a 2 m ease in and out over 2 s bends at up to 3 m/s2, and a straight line between keys h
            // apart misses a bend b by b h^2 / 8. Within 0.5 mm that is about 37 spans over the slide, and the greedy rule
            // keeps a few more
            T.True(k.Count > 2 && k.Count <= 60, "an eased slide keeps the keys the 0.5 mm rule asks for, about 40: " + k.Count);
            float worst = 0f;
            for (int i = 0; i <= 120; i++)
            {
                float t = i / 60f;
                int j = 0;
                while (j < k.Count - 2 && k.Times[j + 1] <= t) j++;
                float f = Mathf.Clamp01((t - k.Times[j]) / (k.Times[j + 1] - k.Times[j]));
                float x = Mathf.Lerp(k.Values[j * 3], k.Values[(j + 1) * 3], f);
                worst = Mathf.Max(worst, Mathf.Abs(x - curve.Evaluate(t)));
            }
            T.True(worst <= MotionSampler.PosSlack * 1.01f, "the keys reproduce the curve within 0.5 mm: " + worst);
        }

        /// <summary>a lift the player stands on: 1 m/s straight up passes, 1.5 m/s is an error, sideways is a warning</summary>
        [TkTest]
        static void LiftsAndPlatformsAreChecked()
        {
            var scene = Starter("MotionLift", out var level);
            var lift = Cube(scene, "Lift", new Vector3(-6f, 0f, -6f), new Vector3(3f, 0.2f, 3f));
            var anim = Animate(lift, Clip("LiftOk", false, PosY(Linear(0f, 0f, 2f, 2f))));
            var ok = Check(level);
            Issues.NoErrors(ok, "a lift at 1 m/s");
            T.True(Issues.Find(ok, IssueLevel.Warning, "slides away") == null, "straight up is not a sideways warning");

            anim.runtimeAnimatorController = AnimatorController.CreateAnimatorControllerAtPathWithClip(Ctx.AssetDir + "/LiftFast.controller", Clip("LiftFast", false, PosY(Linear(0f, 0f, 2f, 3f))));
            var err = Issues.Expect(Check(level), IssueLevel.Error, "a lift at 1.5 m/s", "A lift may move at most 1 m/s", "1.5 m/s");
            Issues.ContextIs(err, lift, "the error is on the lift");

            anim.runtimeAnimatorController = AnimatorController.CreateAnimatorControllerAtPathWithClip(Ctx.AssetDir + "/Side.controller", Clip("Side", false, PosX(Linear(0f, -6f, 4f, -4f))));
            Issues.Expect(Check(level), IssueLevel.Warning, "a platform that moves sideways", "not carried sideways", "slides away under them");

            // a thin door does not hold the player: no sideways warning for it
            var door = Cube(scene, "Thin Door", new Vector3(8f, 1f, -6f), new Vector3(1.5f, 2f, 0.1f));
            Animate(door, Clip("ThinDoor", false, PosX(Linear(0f, 8f, 1f, 9.5f))));
            T.True(!Check(level).Any(i => i.Level == IssueLevel.Warning && i.Message.Contains("Thin Door") && i.Message.Contains("slides away")), "a thin door is not a platform");
        }

        /// <summary>what a level cannot play is named and left out, and the rest of the clip still plays</summary>
        [TkTest]
        static void BindingsALevelCannotPlayAreNamed()
        {
            var scene = Starter("MotionBindings", out var level);
            var box = Cube(scene, "Blinker", new Vector3(4f, 1f, 6f), Vector3.one);
            Animate(box, Clip("Blink", true, PosY(Linear(0f, 1f, 1f, 2f)), ("", typeof(MeshRenderer), "m_Enabled", Linear(0f, 1f, 1f, 0f))));
            Issues.Expect(Check(level), IssueLevel.Warning, "a renderer's Enabled", "Mesh Renderer m_Enabled", "cannot play", "left out");
            var l = ExportAndRead(scene, "bindings", out _);
            T.Need(MotionFeature.MotionsOf(l).Count == 1, "the clip's position still plays");
        }

        /// <summary>an inactive object its clip switches on is a hidden node, written "hidden": true, and moves nothing</summary>
        [TkTest]
        static void InactiveObjectSwitchedOnIsHidden()
        {
            var scene = Starter("MotionHidden", out var level);
            var holder = new GameObject("Alarm");
            SceneManager.MoveGameObjectToScene(holder, scene);
            holder.transform.position = new Vector3(-4f, 0f, 6f);
            var lamp = Cube(scene, "Alarm Lamp", new Vector3(0f, 2f, 0f), Vector3.one * 0.3f, holder.transform);
            lamp.SetActive(false);
            Animate(holder, Clip("AlarmBlink", true, ("Alarm Lamp", typeof(GameObject), "m_IsActive", Linear(0f, 0f, 0.5f, 1f))));
            var l = ExportAndRead(scene, "hidden", out string json);
            int i = NodeNamed(l, "Alarm Lamp");
            T.Need(i >= 0, "the inactive lamp is a node");
            T.True(MotionFeature.IsHidden(l.Nodes[i]), "read back hidden");
            T.True(json.Contains("\"hidden\": true"), "written hidden");
            var m = MotionFeature.MotionsOf(l).Single();
            T.Need(m.Tracks.Single().Keys[MotionFeature.Active] != null, "its clip switches it on and off");
            T.False(MotionFeature.Moves(lamp), "switching on and off is not moving");
            var other = Cube(scene, "Left Off", new Vector3(9f, 1f, 9f), Vector3.one);
            other.SetActive(false);
            var l2 = ExportAndRead(scene, "hidden2", out _);
            T.True(NodeNamed(l2, "Left Off") < 0, "an inactive object nothing switches on stays left out");
        }

        /// <summary>the start under a moving part is an error, a Static moving part a warning with its fix, root motion a warning with its fix</summary>
        [TkTest]
        static void StillThingsAndFlagsAreChecked()
        {
            var scene = Starter("MotionStill", out var level);
            var cart = Cube(scene, "Cart", new Vector3(10f, 0.5f, 0f), Vector3.one);
            var anim = Animate(cart, Clip("Cart", true, PosY(Linear(0f, 0.5f, 2f, 1f))));
            var start = Object.FindObjectsByType<TubeKitPlayerStart>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(s => s.gameObject.scene == scene);
            var was = start.transform.parent;
            start.transform.SetParent(cart.transform, true);
            Issues.Expect(Check(level), IssueLevel.Error, "the start under a moving part", "Player Start is under a moving part", "Cart");
            start.transform.SetParent(was, true);
            SceneManager.MoveGameObjectToScene(start.gameObject, scene);

            GameObjectUtility.SetStaticEditorFlags(cart, StaticEditorFlags.BatchingStatic);
            var w = Issues.Expect(Check(level), IssueLevel.Warning, "a Static moving part", "marked Static", "Cart");
            T.Need(w.Fix != null && w.FixLabel == "Clear Static on the moving parts", "a fix clears it");
            w.Fix();
            T.Equal(0, (int)GameObjectUtility.GetStaticEditorFlags(cart), "Static cleared");

            anim.applyRootMotion = true;
            var rm = Issues.Expect(Check(level), IssueLevel.Warning, "root motion", "applies root motion");
            T.Need(rm.Fix != null, "a fix turns it off");
            rm.Fix();
            T.False(anim.applyRootMotion, "root motion off after the fix");

            var lone = Cube(scene, "Lonely", new Vector3(-10f, 0.5f, 0f), Vector3.one);
            lone.AddComponent<TubeKitMotion>();
            Issues.Expect(Check(level), IssueLevel.Warning, "TubeKit Motion with no clip", "TubeKit Motion but no animation", "Animation window");
        }

        /// <summary>a light under a moving part: its intensity is a channel, and the lighting feature can ask</summary>
        [TkTest]
        static void LightIntensityIsAChannel()
        {
            var scene = Starter("MotionLight", out var level);
            var holder = new GameObject("Beacon");
            SceneManager.MoveGameObjectToScene(holder, scene);
            holder.transform.position = new Vector3(0f, 3f, 8f);
            var light = holder.AddComponent<Light>();
            light.type = LightType.Point;
            light.lightmapBakeType = LightmapBakeType.Realtime;
            light.range = 6f;
            Animate(holder, Clip("Beacon", true, ("", typeof(Light), "m_Intensity", Linear(0f, 1f, 0.5f, 4f, 1f, 1f))));
            T.True(MotionFeature.AnimatesLight(light), "the lighting feature can ask whether a light is animated");
            T.False(MotionFeature.Moves(holder), "a light whose intensity changes does not move");
            var l = ExportAndRead(scene, "light", out _);
            var k = MotionFeature.MotionsOf(l).Single().Tracks.Single().Keys[MotionFeature.LightIntensity];
            T.Need(k != null && k.Count == 3, "three intensity keys: " + (k != null ? k.Count : 0));
            T.Near(new[] { 1f, 4f, 1f }, k.Values, 1e-3f, "1, 4, 1");
        }

        // ------------------------------------------------------------------------------------------------ sounds

        /// <summary>a WAV clip of a tone, saved and imported as an asset</summary>
        static AudioClip Wav(string name, float seconds)
        {
            int rate = 22050, n = (int)(seconds * rate);
            var data = new System.IO.MemoryStream();
            var w = new System.IO.BinaryWriter(data);
            w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + n * 2); w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
            w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
            w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(n * 2);
            for (int i = 0; i < n; i++) w.Write((short)(8000 * Mathf.Sin(2f * Mathf.PI * 440f * i / rate)));
            string path = Ctx.AssetDir + "/" + name + ".wav";
            File.WriteAllBytes(Files.Full(path), data.ToArray());
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            T.Need(clip != null, "the test clip imported");
            return clip;
        }

        /// <summary>
        /// an alarm speaker: an Audio Source with a .wav clip, looping, 3D, linear, played by a signal. Its file is copied
        /// into the package under snd/, its settings written and read back, and what the game does not honor is one note
        /// </summary>
        [TkTest]
        static void AudioSourceIsALevelSound()
        {
            var scene = Starter("SoundSpeaker", out var level);
            var speaker = new GameObject("Speaker");
            SceneManager.MoveGameObjectToScene(speaker, scene);
            speaker.transform.position = new Vector3(2f, 2.5f, 4f);
            var a = speaker.AddComponent<AudioSource>();
            a.clip = Wav("Alarm", 0.25f);
            a.playOnAwake = false;
            a.loop = true;
            a.volume = 0.8f;
            a.spatialBlend = 1f;
            a.minDistance = 2f;
            a.maxDistance = 40f;
            a.rolloffMode = AudioRolloffMode.Linear;
            On(speaker, "alarm", "playSound");
            var zone = new GameObject("Alarm Line");
            SceneManager.MoveGameObjectToScene(zone, scene);
            var box = zone.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(6f, 2f, 0.2f);
            box.center = new Vector3(0f, 1f, 0f);
            Trig(zone, TriggerWhen.ThePlayerEnters, "alarm");
            var issues = Check(level);
            Issues.NoErrors(issues, "the speaker");
            T.True(Issues.Find(issues, IssueLevel.Info, "audio sources") == null, "the Audio Source is not left out");
            var l = ExportAndRead(scene, "sound", out string json);
            var part = l.Parts.Get<MotionPart>();
            T.Need(part != null && part.Sounds.Count == 1, "one sound");
            var snd = part.Sounds[0];
            T.True(snd.File.StartsWith("snd/") && snd.File.EndsWith("_Alarm.wav"), "its file is under snd/: " + snd.File);
            T.True(File.Exists(Path.Combine(Ctx.DiskDir, "sound", snd.File.Replace('/', Path.DirectorySeparatorChar))), "the file is in the package");
            T.True(snd.Loop && !snd.PlayOnLoad && snd.Rolloff == "linear", "loop, no play on load, linear");
            T.Near(new[] { 0.8f, 1f, 2f, 40f }, new[] { snd.Volume, snd.Spatial, snd.MinDistance, snd.MaxDistance }, 1e-5f, "volume, spatial, distances");
            T.True(part.Listeners.Any(x => x.Do == MotionFeature.DoPlaySound), "the On Signal plays the sound");
            T.True(json.Contains("\"minReader\": 2,"), "with its signals, minReader 2");

            a.rolloffMode = AudioRolloffMode.Custom;
            a.spatialize = true;
            Issues.Expect(Check(level), IssueLevel.Info, "what the game does not honor", "custom rolloff", "Spatialize");
            var quiet = new GameObject("Quiet");
            SceneManager.MoveGameObjectToScene(quiet, scene);
            On(quiet, "alarm", "playSound");
            Issues.Expect(Check(level), IssueLevel.Error, "Play sound without an Audio Source", "no Audio Source");
            Object.DestroyImmediate(quiet);
            a.clip = null;
            Issues.Expect(Check(level), IssueLevel.Warning, "an Audio Source without a clip", "has no clip");
        }


        // ------------------------------------------------------------------------------------------------ signals

        static TubeKitTrigger Trig(GameObject go, TriggerWhen when, string send, string signalIn = "")
        {
            var t = go.AddComponent<TubeKitTrigger>();
            t.when = when;
            t.send = send;
            t.signalIn = signalIn;
            return t;
        }

        static TubeKitOnSignal On(GameObject go, string signal, string action)
        {
            var s = go.AddComponent<TubeKitOnSignal>();
            s.signal = signal;
            s.action = action;
            return s;
        }

        /// <summary>
        /// the door that opens as you walk up: a zone object with two triggers and a Box Collider with Is Trigger, the door
        /// with two On Signals. Written and read back as the game reads it, the zone in its object's own space, and the
        /// zone's collider neither a solid collider nor "left out"
        /// </summary>
        [TkTest]
        static void WalkUpDoorExportsItsSignals()
        {
            var scene = Starter("SignalDoor", out var level);
            var door = Cube(scene, "Door", new Vector3(5f, 1.25f, 8f), new Vector3(2f, 2.5f, 0.2f));
            Animate(door, Clip("WalkDoor", false, PosX(Linear(0f, 5f, 0.6f, 7f))));
            door.AddComponent<TubeKitMotion>().starts = MotionStarts.WaitsForASignal;
            On(door, "door open", "play");
            On(door, "Door Close", "reverse");
            var zoneGo = new GameObject("Door Zone");
            SceneManager.MoveGameObjectToScene(zoneGo, scene);
            zoneGo.transform.position = new Vector3(5f, 0f, 6f);
            var box = zoneGo.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = new Vector3(0f, 1.25f, 0f);
            box.size = new Vector3(4f, 2.5f, 3f);
            Trig(zoneGo, TriggerWhen.ThePlayerEnters, "door open");
            Trig(zoneGo, TriggerWhen.ThePlayerLeaves, "door close");
            var issues = Check(level);
            Issues.NoErrors(issues, "the walk-up door");
            T.True(Issues.Find(issues, IssueLevel.Warning, "Is Trigger") == null, "the zone's collider is not called a left-out trigger");
            T.True(Issues.Find(issues, IssueLevel.Warning, "nothing listens", "nothing sends") == null, "names match without case: " + Issues.Text(issues));
            var l = ExportAndRead(scene, "signaldoor", out string json);
            var part = l.Parts.Get<MotionPart>();
            T.Need(part != null && part.Triggers.Count == 2 && part.Listeners.Count == 2, "two triggers and two listeners");
            int zi = NodeNamed(l, "Door Zone");
            T.True(zi >= 0, "the zone object is a node");
            T.Equal(0, l.Nodes[zi].Colliders.Count, "its trigger collider is not a solid collider");
            var t0 = part.Triggers[0];
            T.Equal(MotionFeature.WhenEnter, t0.When, "enter");
            T.Equal("door open", t0.Send, "sends door open");
            T.Need(t0.Zone != null && t0.Zone.Shape == "box", "a box zone");
            T.Near(new[] { 0f, 1.25f, 0f, 4f, 2.5f, 3f }, t0.Zone.Center.Concat(t0.Zone.Size).ToArray(), 1e-5f, "its center and size in its object's space");
            T.Equal(MotionFeature.DoReverse, part.Listeners[1].Do, "Play backward is reverse");
            T.True(json.Contains("\"listeners\""), "listeners are written");
        }

        /// <summary>what a trigger or a listener lacks is an error on it, with a fix where one exists</summary>
        [TkTest]
        static void SignalChecksFire()
        {
            var scene = Starter("SignalChecks", out var level);
            var zone = new GameObject("Bare Zone");
            SceneManager.MoveGameObjectToScene(zone, scene);
            var t = Trig(zone, TriggerWhen.ThePlayerEnters, "alarm");
            var err = Issues.Expect(Check(level), IssueLevel.Error, "a zone trigger without its collider", "needs its zone");
            T.Need(err.Fix != null && err.FixLabel == "Add a zone", "a fix adds the zone");
            err.Fix();
            T.True(MotionFeature.ZoneOf(zone) is BoxCollider, "the fix added a Box Collider with Is Trigger");
            Issues.Expect(Check(level), IssueLevel.Warning, "a signal nobody hears", "sends the signal \"alarm\", which nothing listens for");

            var plate = new GameObject("Plate");
            SceneManager.MoveGameObjectToScene(plate, scene);
            Trig(plate, TriggerWhen.ItIsShot, "hit");
            Issues.Expect(Check(level), IssueLevel.Error, "shot without a collider", "Plate", "no solid collider");
            Object.DestroyImmediate(plate);

            var sign = Cube(scene, "Sign", new Vector3(3f, 2f, 3f), Vector3.one * 0.5f);
            On(sign, "alarm", "play");
            Issues.Expect(Check(level), IssueLevel.Error, "play without an animation", "no animation to play");
            sign.GetComponent<TubeKitOnSignal>().action = "show";
            sign.SetActive(false);
            Issues.NoErrors(Check(level), "show on an inactive sign");
            var l = ExportAndRead(scene, "signalchecks", out _);
            int si = NodeNamed(l, "Sign");
            T.True(si >= 0 && MotionFeature.IsHidden(l.Nodes[si]), "an inactive object a signal shows is a hidden node");

            var bad = Trig(zone, TriggerWhen.TheLevelLoads, "go!");
            var name = Issues.Expect(Check(level), IssueLevel.Error, "a bad name", "not a signal's name");
            T.Need(name.Fix != null, "a fix cleans the name");
            name.Fix();
            T.Equal("go", bad.send, "go! becomes go");
            Issues.Expect(Check(level), IssueLevel.Warning, "a signal nobody sends", "waits for the signal \"alarm\"", "sends the signal \"go\"");
            T.True(MotionFeature.ActionsOf(sign).All(a => a.Key != "play"), "the menu of a still object has no Play");
            T.True(MotionFeature.ActionsOf(sign).Any(a => a.Value == "Move The Player Here"), "it has Move The Player Here");
        }
    }
}
