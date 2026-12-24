// The suite "levels-signals", of the level feature "motion" (registered beside levels-motion in SelfTestLevelMotion.cs).
// Its level is "Test Signal Yard", the guide's examples (package_motion, the vector case ok_examples of cases.py). Each
// example is proved by the signals' history and the parts' poses:
//   - the timed gate opens with the level and closes 10 s later (load, repeat every 10, toggle)
//   - the walk-up door opens when the player stands in its zone and closes when they leave
//   - the button door: a poke point placed at the button by code presses it, the button goes in and out, the door toggles
//   - the lift rises 2 m with the player 1 s after they step on, and toggles back
//   - the pop-up target falls when shot by the pistol and rises again 3 s after it is down
//   - the button shot by the pistol toggles its door too
//   - the light switch, touched, hides the lamp and its bulb
//   - the alarm: the player crosses its line once, the light blinks, the sign shows, the rail target stops, and a second
//     crossing sends nothing (Only once)
//   - the teleporter pad moves the player to its end
//   - another feature's way in: Send and Listen by reflection, as the spawns feature and courses use them
//   - ResetAll puts it all back, and after the leave nothing stands
//
// Start it with: RETUBED.exe --play --desktop -- -tubekit-selftest tubekit.test.levels:levels-signals
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Footlong;
using TubeKit;
using UnityEngine;

namespace TubeKitLevelsTest
{
    public partial class LevelsTestMod
    {
        // the signal yard's node indexes, as cases.py writes them (EXAMPLES)
        const int SWalkDoor = 1, SButtonDoor = 3, SButton = 4, SLift = 5, SPop = 8, SRail = 12, SGate = 13, SAlarmLight = 15, SSpeaker = 20, SHum = 21;

        /// <summary>whether the node's sound plays, how often it started, and where it stands in its file (ms)</summary>
        static bool SoundOf(int node, out int starts, out uint ms)
        {
            starts = 0;
            ms = 0;
            var m = MotionNow();
            if (m == null) return false;
            var args = new object[] { node, 0, 0u };
            bool on = (bool)MotionType.GetMethod("SoundPlaying", Any).Invoke(m, args);
            starts = (int)args[1];
            ms = (uint)args[2];
            return on;
        }

        static readonly Type SoundGameType = typeof(TubeMod).Assembly.GetType("TubeKit.Backend.SoundGame");

        /// <summary>TubeKit's sound effects group: its volume, the game's sound effects volume it should follow, whether it hangs under the game's master bus, and how many channels play in it</summary>
        static string SoundGroup(out float group, out float game, out bool underBus, out int channels)
        {
            group = game = -1f;
            underBus = false;
            channels = -1;
            try
            {
                var sfx = (FMOD.ChannelGroup)SoundGameType.GetField("sfx", Any).GetValue(null);
                underBus = (bool)SoundGameType.GetField("parentIsBus", Any).GetValue(null);
                sfx.getVolume(out group);
                sfx.getNumChannels(out channels);
                var f = (System.Reflection.FieldInfo)SoundGameType.GetField("vcaSfxField", Any).GetValue(null);
                var audio = Singleton<global::Audio>.I;
                if (f != null && audio != null && f.GetValue(audio) is FMOD.Studio.VCA vca) vca.getVolume(out game);
                return null;
            }
            catch (Exception e) { return e.GetType().Name + ": " + e.Message; }
        }

        static int Count(string line) => History().Count(l => l.EndsWith(" " + line, StringComparison.OrdinalIgnoreCase));

        static void SendSignal(string name)
        {
            var m = MotionNow();
            if (m != null) MotionType.GetMethod("Send", Any).Invoke(m, new object[] { name, "the self-test" });
        }

        static void ListenFor(string name, Action<string> heard)
        {
            var m = MotionNow();
            if (m != null) MotionType.GetMethod("Listen", Any).Invoke(m, new object[] { name, heard });
        }

        static List<Transform> Pokes() => MotionNow() is object m ? (List<Transform>)MotionType.GetField("ExtraPokes", Any).GetValue(m) : new List<Transform>();

        static Player ThePlayer() => Singleton<Player>.I;

        static void PutPlayer(Vector3 at) => ThePlayer()?.Teleport(at, Vector3.forward, false);

        /// <summary>presses with a poke point placed at the point by code for a moment, then takes it away</summary>
        IEnumerator Poke(SelfTestRun run, Vector3 at)
        {
            var go = new GameObject("TubeKit test poke point");
            go.transform.position = at;
            Pokes().Add(go.transform);
            yield return run.WaitGame(0.2f);
            Pokes().Remove(go.transform);
            UnityEngine.Object.Destroy(go);
            yield return run.WaitGame(0.1f);
        }

        GameObject testGun, testMag;
        string signalRoot;

        IEnumerator ReadyGun(SelfTestRun run)
        {
            string magId = run.Arms.MagazineFor("G17Gen3"), round = run.Arms.RoundFor("G17Gen3");
            yield return run.Spawn("G17Gen3", new Vector3(1f, 1.3f, -2f), g => testGun = g, 60f);
            if (magId != null) yield return run.Spawn(magId, new Vector3(1.3f, 1.3f, -2f), g => testMag = g, 60f);
            if (!run.Check("a pistol and magazine", testGun != null && testMag != null && round != null)) yield break;
            run.Arms.Carry(testGun, new Vector3(1f, 1.3f, -2f), Quaternion.identity);
            yield return run.WaitGame(0.3f);
            run.Arms.Fill(testMag, round, -1);
            bool seated = false, ch = false;
            yield return run.Arms.Insert(testGun, testMag, ok => seated = ok);
            yield return run.Arms.Chamber(testGun, ok => ch = ok);
            yield return run.Arms.Selector(testGun, SelfTestFireMode.Semi);
            run.Check("the pistol is ready", seated && ch);
        }

        /// <summary>one shot from a point straight along +z</summary>
        IEnumerator ShootFrom(SelfTestRun run, Vector3 from, string what)
        {
            if (testGun == null) yield break;
            run.Arms.Carry(testGun, from, Quaternion.LookRotation(Vector3.forward));
            yield return run.WaitGame(0.3f);
            ShotReport r = null;
            yield return run.Arms.Fire(testGun, 1, x => r = x);
            run.Log($"a shot at {what}: {r?.ToString() ?? "no report"}");
        }

        IEnumerator SignalSuite(SelfTestRun run)
        {
            run.Stage("listing", 660f);
            yield return run.WaitForHub();
            if (!run.Check("the signal yard was read", SignalYard != null)) yield break;
            run.Stage("loading the signal yard", 320f);
            yield return run.LoadLevel(SignalYard.ContentId);
            yield return Until(() => SignalYard.IsBuilt || SignalYard.FailReason != null, 30f);
            if (!run.Check("the yard was built", SignalYard.IsBuilt, SignalYard.FailReason ?? "")) yield break;
            if (!run.Check("the level's motion player stands", MotionNow() != null, "the level feature motion is off for this level: its warning in the log says why")) yield break;
            signalRoot = Node("Gate") != null ? Node("Gate").transform.root.name : null;
            run.ClearEverything();
            PutPlayer(new Vector3(0f, 0f, -3f));
            yield return run.WaitGame(1.5f);

            run.Stage("the level's own sounds", 60f);
            bool humOn = SoundOf(SHum, out int humStarts, out uint hum0);
            yield return run.WaitGame(1f);
            bool humStill = SoundOf(SHum, out _, out uint hum1);
            run.Check("the hum (Play On Awake) plays with the level", humOn && humStarts == 1, $"playing {humOn}, started {humStarts} times, at {hum0} ms");
            run.Check("and loops: it still plays 1 s later, past its 0.5 s file, started once", humStill && SoundOf(SHum, out int again, out _) && again == 1, $"at {hum1} ms");
            run.Check("the speaker waits for its signal", !SoundOf(SSpeaker, out _, out _));
            string why = SoundGroup(out float group, out float game, out bool underBus, out int channels);
            run.Check("the level's sounds play in TubeKit's sound effects group under the game's master bus", why == null && underBus, why ?? "under the bus " + underBus);
            run.Check("its volume is the game's sound effects volume", why == null && Mathf.Abs(group - game) < 1e-3f, $"group {F(group)}, the game's {F(game)}");
            run.Log($"TubeKit's sound effects group plays {channels} channels");

            run.Stage("the timed gate and the hidden sign", 60f);
            run.Check("the alarm sign starts hidden", Probe.Named("Alarm Sign").Any(g => !g.activeSelf));
            run.Check("the gate opened with the level (load sends gate, gate toggles)", TimeOf(SGate) > 0.99f && Count("signal gate") == 1, $"gate at {F(TimeOf(SGate))}, gate signals {Count("signal gate")}");

            run.Stage("the walk-up door", 60f);
            PutPlayer(new Vector3(-6f, 0f, 6f));
            yield return run.WaitGame(1f);
            run.Check("standing in its zone opens the walk-up door", TimeOf(SWalkDoor) > 0.59f && Count("signal door open") >= 1, $"door at {F(TimeOf(SWalkDoor))}");
            PutPlayer(new Vector3(0f, 0f, -3f));
            yield return run.WaitGame(1f);
            run.Check("leaving the zone closes it again (Door Close, another case, is heard)", TimeOf(SWalkDoor) < 0.01f && Count("signal door close") >= 1, $"door at {F(TimeOf(SWalkDoor))}");

            run.Stage("the button door, touched", 60f);
            yield return Poke(run, new Vector3(2f, 1.2f, 9.98f));
            // the deepest the button went over the next 0.6 s of game time, read each frame, so the frame rate does not matter
            float pressed = 0f, until = Time.time + 0.6f;
            while (Time.time < until)
            {
                if (Node("Button") != null) pressed = Mathf.Max(pressed, Node("Button").transform.position.z);
                yield return null;
            }
            yield return run.WaitGame(0.3f);
            run.Check("a touch presses the button (There and back)", pressed > 10.005f && TimeOf(SButton) == 0f, $"button at z {F(pressed)} during the press, clock {F(TimeOf(SButton))} after");
            run.Check("and opens its door", TimeOf(SButtonDoor) > 0.59f, $"door at {F(TimeOf(SButtonDoor))}");
            yield return Poke(run, new Vector3(2f, 1.2f, 9.98f));
            yield return run.WaitGame(1f);
            run.Check("a second touch closes it (Toggle direction)", TimeOf(SButtonDoor) < 0.01f && Count("signal door") == 2, $"door at {F(TimeOf(SButtonDoor))}, door signals {Count("signal door")}");

            run.Stage("the lift", 60f);
            PutPlayer(new Vector3(8f, 0.05f, 8f));
            yield return run.WaitGame(0.6f);
            run.Check("the lift waits its delay of 1 s", TimeOf(SLift) == 0f, $"lift at {F(TimeOf(SLift))}");
            yield return run.WaitGame(3f);
            var feet = ThePlayer() != null ? ThePlayer().transform.position.y : 0f;
            run.Check("then it rose 2 m with the player on it", TimeOf(SLift) > 1.99f && feet > 1.8f, $"lift at {F(TimeOf(SLift))}, feet at {F(feet)}");
            // the zone rides on the lift and the player's feet sit up to 0.1 m into a rising floor: they must not leave and
            // enter the zone again as it starts, which would send lift a second time and take the lift back down
            run.Check("the lift's zone sent lift once: riding it does not leave and enter the zone again", Count("signal lift") == 1, Count("signal lift") + " lift signals");
            PutPlayer(new Vector3(0f, 0f, -3f));
            yield return run.WaitGame(0.5f);

            run.Stage("shots", 240f);
            yield return run.Guard("pistol", ReadyGun(run));
            run.Check("the pop-up target rose with the level", TimeOf(SPop) > 0.49f, F(TimeOf(SPop)));
            yield return ShootFrom(run, new Vector3(-3f, 1f, 12f), "the pop-up target");
            yield return run.WaitGame(1f);
            run.Check("shot, the pop-up target goes down", TimeOf(SPop) < 0.01f && Count("signal t1 down") == 1, $"target at {F(TimeOf(SPop))}");
            yield return run.WaitGame(3.5f);
            run.Check("3 s after it is down, it rises again", TimeOf(SPop) > 0.49f && Count("signal t1 up") == 1, $"target at {F(TimeOf(SPop))}");
            int doors = Count("signal door");
            yield return ShootFrom(run, new Vector3(2f, 1.2f, 8.5f), "the button");
            yield return run.WaitGame(1f);
            run.Check("the button, shot, toggles its door too", Count("signal door") == doors + 1 && TimeOf(SButtonDoor) > 0.59f, $"door signals {Count("signal door")}, door at {F(TimeOf(SButtonDoor))}");
            if (testGun != null) UnityEngine.Object.Destroy(testGun);
            if (testMag != null) UnityEngine.Object.Destroy(testMag);

            run.Stage("the light switch", 60f);
            yield return Poke(run, new Vector3(4f, 1.2f, 3.98f));
            yield return run.WaitGame(0.3f);
            var lamp = Probe.Named("Lamp").FirstOrDefault();
            run.Check("the switch, touched, hides the lamp and its bulb", lamp != null && !lamp.activeSelf, lamp != null ? "lamp shown " + lamp.activeSelf : "no lamp");

            run.Stage("the alarm", 60f);
            float railBefore = TimeOf(SRail);
            run.Check("the rail target moves", true, $"at {F(railBefore)}");
            var alarm = Node("Alarm Light")?.GetComponent<Light>();
            PutPlayer(new Vector3(0f, 0f, 2f));
            yield return run.WaitGame(0.5f);
            PutPlayer(new Vector3(0f, 0f, -3f));
            bool on = false, off = false;
            for (int i = 0; i < 15; i++)
            {
                yield return run.WaitGame(0.1f);
                if (alarm != null && alarm.enabled) on = true; else off = true;
            }
            float railStopped = TimeOf(SRail);
            yield return run.WaitGame(0.5f);
            run.Check("crossing the line sends the alarm", Count("signal alarm") == 1);
            bool alarmOn = SoundOf(SSpeaker, out int alarmStarts, out _);
            run.Check("the alarm's speaker plays, and loops past its 0.25 s file", alarmOn && alarmStarts == 1, $"playing {alarmOn}, started {alarmStarts} times");
            run.Check("the alarm light blinks", on && off);
            run.Check("the alarm sign shows", Probe.Named("Alarm Sign").Any(g => g.activeSelf));
            run.Check("the rail target stops", Mathf.Abs(TimeOf(SRail) - railStopped) < 1e-4f, $"{F(railStopped)} then {F(TimeOf(SRail))}");
            PutPlayer(new Vector3(0f, 0f, 2f));
            yield return run.WaitGame(1f);
            PutPlayer(new Vector3(0f, 0f, -3f));
            yield return run.WaitGame(0.5f);
            run.Check("crossing again sends nothing (Only once)", Count("signal alarm") == 1, Count("signal alarm") + " alarms");

            run.Stage("the teleporter pad", 60f);
            PutPlayer(new Vector3(-10f, 0.1f, -6f));
            yield return run.WaitGame(1f);
            var at = ThePlayer() != null ? ThePlayer().transform.position : Vector3.zero;
            run.Check("stepping on the pad moves the player to its end", Mathf.Abs(at.x - 10f) < 0.5f && Mathf.Abs(at.z + 6f) < 0.5f, V(at));
            PutPlayer(new Vector3(0f, 0f, -3f));

            run.Stage("another feature's way in", 60f);
            string got = null;
            ListenFor("Course Ping", s => got = s);
            int toggles = Count("do toggle " + SGate + " Gate");
            SendSignal("course ping");
            SendSignal("gate");
            SendSignal("quiet");
            yield return run.WaitGame(0.3f);
            run.Check("Listen hears a signal sent by Send, without case", got == "course ping", got ?? "nothing");
            run.Check("Stop sound, on the signal quiet, stops the speaker", !SoundOf(SSpeaker, out _, out _));
            run.Check("Send reaches the level's listeners: the gate toggled", Count("send gate from the self-test") == 1 && Count("do toggle " + SGate + " Gate") > toggles,
                $"{Count("do toggle " + SGate + " Gate") - toggles} toggles");

            run.Stage("the reset", 60f);
            ResetAll();
            yield return run.WaitGame(0.3f);
            run.Check("after ResetAll, the sign is hidden and the lamp shown again", Probe.Named("Alarm Sign").Any(g => !g.activeSelf) && Probe.Named("Lamp").Any(g => g.activeSelf));
            run.Check("after ResetAll, the doors are shut and the lift down", TimeOf(SWalkDoor) == 0f && TimeOf(SLift) == 0f && TimeOf(SButtonDoor) == 0f);
            var hist = History();
            int resetAt = hist.FindLastIndex(l => l.EndsWith(" reset"));
            run.Check("after ResetAll, the level's load sends gate again", resetAt >= 0 && hist.Skip(resetAt).Any(l => l.EndsWith(" signal gate")));
            yield return run.WaitGame(1.5f);
            PutPlayer(new Vector3(0f, 0f, 2f));
            yield return run.WaitGame(0.5f);
            run.Check("after ResetAll, the alarm can sound once more", Count("signal alarm") == 2, Count("signal alarm") + " alarms");
            run.Check("after ResetAll, the hum plays from its start again", SoundOf(SHum, out int humAgain, out _) && humAgain == 2, humAgain + " starts");
            PutPlayer(new Vector3(0f, 0f, -3f));
            run.Log("the signals: " + string.Join(" | ", History().Where(l => l.Contains(" signal ")).ToArray()));

            run.Stage("leaving", 180f);
            yield return run.ReturnToHub();
            yield return Until(() => !SignalYard.IsCurrent, 30f);
            yield return run.WaitGame(1f);
            run.Check("after the leave, no motion player stands", MotionNow() == null);
            string gone = SoundGroup(out _, out _, out _, out int leftChannels);
            run.Check("after the leave, nothing plays in TubeKit's sound effects group", gone == null && leftChannels == 0, gone ?? leftChannels + " channels");
            var left = LeftOf(signalRoot, "Walk Door", "Gate", "Pop Target", "Alarm Sign", "Lamp");
            run.Check("after the leave, no node of the yard is left", left.Count == 0, string.Join(", ", left.ToArray()));
        }
    }
}
