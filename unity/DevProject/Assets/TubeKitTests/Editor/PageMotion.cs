// The docs level's state "motion" (PageLevel.Make): the yard as level-moving-parts.md, level-signals.md, and
// level-sounds.md leave it. The Door slides 2 m in 0.5 s (its clip Door Open, Loop Time off) with a TubeKit Motion that
// waits for a signal and two On Signals (door open: Play, door close: Play Backward). Door Zone has its Box Collider zone
// and two TubeKit Triggers (enters: door open, leaves: door close). Alarm Line sends alarm once, and the Speaker plays
// its Alarm clip on it, looping, 3D, from 2 to 40 m. Developer only: the pictures of those pages (DocShots).
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TubeKit.Unity.DevTests
{
    internal static class PageMotion
    {
        internal static void Add(Scene scene, string folder)
        {
            var door = GameObject.CreatePrimitive(PrimitiveType.Cube);
            door.name = "Door";
            SceneManager.MoveGameObjectToScene(door, scene);
            door.transform.SetPositionAndRotation(new Vector3(0f, 1.25f, 8f), Quaternion.identity);
            door.transform.localScale = new Vector3(2f, 2.5f, 0.2f);
            var concrete = AssetDatabase.LoadAssetAtPath<Material>(folder + "/Level Materials/Concrete.mat");
            if (concrete != null) door.GetComponent<MeshRenderer>().sharedMaterial = concrete;

            var clip = new AnimationClip { name = "Door Open" };
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Transform), "m_LocalPosition.x"), Line(0f, 0f, 0.5f, 2f));
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Transform), "m_LocalPosition.y"), Line(0f, 1.25f, 0.5f, 1.25f));
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Transform), "m_LocalPosition.z"), Line(0f, 8f, 0.5f, 8f));
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = false;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            AssetDatabase.CreateAsset(clip, folder + "/Door Open.anim");
            var ac = AnimatorController.CreateAnimatorControllerAtPathWithClip(folder + "/Door.controller", clip);
            var anim = door.AddComponent<Animator>();
            anim.runtimeAnimatorController = ac;
            anim.applyRootMotion = false;
            door.AddComponent<TubeKitMotion>().starts = MotionStarts.WaitsForASignal;
            On(door, "door open", "play");
            On(door, "door close", "reverse");

            var zone = Empty(scene, "Door Zone", new Vector3(0f, 0f, 6f));
            var box = zone.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = new Vector3(0f, 1.25f, 0f);
            box.size = new Vector3(4f, 2.5f, 3f);
            Trig(zone, TriggerWhen.ThePlayerEnters, "door open", false);
            Trig(zone, TriggerWhen.ThePlayerLeaves, "door close", false);

            var line = Empty(scene, "Alarm Line", new Vector3(0f, 0f, 3f));
            var lb = line.AddComponent<BoxCollider>();
            lb.isTrigger = true;
            lb.center = new Vector3(0f, 1f, 0f);
            lb.size = new Vector3(6f, 2f, 0.2f);
            Trig(line, TriggerWhen.ThePlayerEnters, "alarm", true);

            var speaker = Empty(scene, "Speaker", new Vector3(3f, 2.5f, 7f));
            var a = speaker.AddComponent<AudioSource>();
            a.clip = Alarm(folder);
            a.playOnAwake = false;
            a.loop = true;
            a.spatialBlend = 1f;
            a.minDistance = 2f;
            a.maxDistance = 40f;
            On(speaker, "alarm", "playSound");
        }

        static AnimationCurve Line(float t0, float v0, float t1, float v1) => AnimationCurve.Linear(t0, v0, t1, v1);

        static GameObject Empty(Scene scene, string name, Vector3 at)
        {
            var go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.position = at;
            return go;
        }

        static void Trig(GameObject go, TriggerWhen when, string send, bool once)
        {
            var t = go.AddComponent<TubeKitTrigger>();
            t.when = when;
            t.send = send;
            t.onlyOnce = once;
        }

        static void On(GameObject go, string signal, string action)
        {
            var s = go.AddComponent<TubeKitOnSignal>();
            s.signal = signal;
            s.action = action;
        }

        /// <summary>a short alarm tone saved as Alarm.wav beside the level, and imported</summary>
        static AudioClip Alarm(string folder)
        {
            int rate = 22050, n = rate / 2;
            var data = new MemoryStream();
            var w = new BinaryWriter(data);
            w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + n * 2); w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
            w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
            w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(n * 2);
            for (int i = 0; i < n; i++) w.Write((short)(9000 * Mathf.Sin(2f * Mathf.PI * (i < n / 2 ? 880f : 660f) * i / rate)));
            string path = folder + "/Alarm.wav";
            File.WriteAllBytes(Path.Combine(Ctx.ProjectFolder, path), data.ToArray());
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }
    }
}
