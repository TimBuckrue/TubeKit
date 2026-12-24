// SelfTestArms.Steady's watch on a held item. The hold itself is the game's own kinematic switch on the item's body
// (ArmsGame.Hold): a kinematic body takes no recoil impulse at all, so nothing builds up between physics steps. This
// component only measures, every physics step and every frame, how far the item is from where it was held, and when it
// is off by more than half a millimeter or a twentieth of a degree (something switched the body back, or a script moved
// it), it switches the body kinematic again, stops it, and puts it back. It never touches the gun's action.
// No game type here: the game's side is ArmsGame.Restore.
using System;
using UnityEngine;

namespace TubeKit.Backend
{
    internal sealed class ArmsHold : MonoBehaviour
    {
        const float Off = 0.0005f, Turn = 0.05f;
        Vector3 pos;
        Quaternion rot;
        bool broken;

        /// <summary>the largest distance from the held pose seen since the last Reset, before each correction, in meters</summary>
        internal float MaxDrift;
        /// <summary>the largest angle from the held pose seen since the last Reset, in degrees</summary>
        internal float MaxTurn;
        /// <summary>corrections made since the last Reset</summary>
        internal int Corrections;

        internal static ArmsHold On(GameObject go)
        {
            var h = go.GetComponent<ArmsHold>() ?? go.AddComponent<ArmsHold>();
            h.pos = go.transform.position;
            h.rot = go.transform.rotation;
            h.Reset();
            return h;
        }

        /// <summary>holds the item at another pose from now on, and puts it there</summary>
        internal void MoveTo(Vector3 position, Quaternion rotation)
        {
            pos = position;
            rot = rotation;
            ArmsGame.Restore(gameObject, pos, rot);
        }

        internal void Reset()
        {
            MaxDrift = 0f;
            MaxTurn = 0f;
            Corrections = 0;
        }

        void FixedUpdate() => Watch();

        void LateUpdate() => Watch();

        void Watch()
        {
            if (broken) return;
            var t = transform;
            float d = (t.position - pos).magnitude, a = Quaternion.Angle(t.rotation, rot);
            if (d > MaxDrift) MaxDrift = d;
            if (a > MaxTurn) MaxTurn = a;
            if (d <= Off && a <= Turn) return;
            try
            {
                ArmsGame.Restore(gameObject, pos, rot);
                Corrections++;
            }
            catch (Exception e)
            {
                broken = true;
                KitLog.Debug("self-test: the steady hold cannot put " + name + " back: " + e.Message);
            }
        }
    }
}
