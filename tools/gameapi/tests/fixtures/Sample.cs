// Made-up types that cover each member kind and the awkward cases gameapi must describe.
// Compiled as Acme.Sample.dll by the tests. None of these are game types.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Serialization;

namespace System.Runtime.CompilerServices
{
    internal static class IsExternalInit { }
}

namespace Acme.Sample
{
    [Flags]
    public enum Abilities : byte
    {
        None = 0,
        Jump = 1,
        Swim = 2,
        Fly = 4,
        All = Jump | Swim | Fly,
    }

    public enum Mode
    {
        Idle,
        Run = 5,
        Walk,
    }

    public interface IGreeter
    {
        string Greet(string name);
        int Count { get; }
    }

    public delegate bool Filter<in T>(T item, ref int score);

    [Serializable]
    public class Payload
    {
        public int amount;
        [NonSerialized] public int skipped;
        private int hidden;
        [SerializeField] private string label;
        public static int Shared;
        public readonly int Fixed;
        public const string Tag = "pay\"load";
        public const float Ratio = 0.1f;
    }

    public abstract class Widget : MonoBehaviour, IGreeter, IDisposable
    {
        public float speed = 2f;
        [SerializeField] private Mode mode;
        [SerializeField] [FormerlySerializedAs("oldColor")] private int color;
        [HideInInspector] public int tucked;
        private static int secret;

        protected internal int Counter { get; private set; }
        public static Widget Instance { get; private set; }
        public int Level { get; init; }
        public event Action<int> Changed;
        public event EventHandler Custom { add { } remove { } }
        public int this[int index] => index;
        public string this[string key, int fallback = 3] { get => key; set { } }

        protected Widget() { }
        static Widget() { secret = 1; }

        private void Awake() { Changed?.Invoke(secret); }
        protected virtual void Update() { }
        public abstract void Spin(float amount);
        string IGreeter.Greet(string name) => name;
        public int Count => 1;
        void IDisposable.Dispose() { }

        public static int Parse(string text, out int value, ref float scale, in Vector3 point, params int[] rest)
        {
            value = 0;
            return 0;
        }

        public T Find<T>(List<T> items, T fallback = default) where T : class, new() => fallback;

        public async Task<int> LoadAsync(int id, Mode mode = Mode.Run, Abilities abilities = Abilities.Jump | Abilities.Fly,
            double scale = 1.5, string name = null, char letter = 'x', long big = -5L, int? maybe = null)
        {
            await Task.Yield();
            return id;
        }

        private IEnumerator Blink(int times)
        {
            yield return null;
        }

        public static Widget operator +(Widget a, Widget b) => a;
        public static implicit operator bool(Widget w) => true;
        public static explicit operator int(Widget w) => 0;

        [MethodImpl(MethodImplOptions.InternalCall)]
        public extern void NativeCall();

        internal void Ping() { }
        private protected void Pong() { }

        public void UseLambda()
        {
            int x = 1;
            Action a = () => x++;
            a();
        }

        public (int, string) Pair() => (1, "a");
        public int[,] Grid() => null;
        public unsafe void Raw(byte* data) { }

        public class Inner
        {
            public class Deeper
            {
                public int depth;
            }
        }

        private struct Secret
        {
            public int v;
        }

        private void TakeSecret(Secret s) { }

        // Stand-ins for what RETUBED adds: a member with its naming convention, and a local function with
        // its closure struct under the kind of names its converter makes. The compiler's names would be
        // <Spin>g__Helper|5_0 and <>c__DisplayClass5_0.
        public void PortExtra() { }
        private static int CG_Spin_g__Helper_5_0(int x, ref CG__c__DisplayClass5_0 P_1) => x + P_1.captured;

        private struct CG__c__DisplayClass5_0
        {
            public int captured;
        }
    }

    public class Spinner : Widget
    {
        public override void Spin(float amount) { }
        protected sealed override void Update() { }
    }

    public class Box<T> where T : struct
    {
        public T Value;
        public static Box<T> Empty;
        public T Get(int i) => Value;

        public class Lid<U>
        {
            public U Cover;
            public T Owner;
        }
    }

    public sealed class Settings : ScriptableObject
    {
        public int volume;
        private void OnEnable() { }
    }

    public readonly struct Point
    {
        public readonly int X;
        public Point(int x) { X = x; }
        public static Point operator -(Point p) => p;
    }

    public static class Extensions
    {
        public static int Twice(this int value) => value * 2;
    }

    public class Finalizable
    {
        ~Finalizable() { }
    }

    public struct Flagged
    {
        public volatile int flag;
    }

    public class Registry
    {
        public static Registry Current;
        public virtual IEnumerable<int> Ids() { yield break; }
    }
}

namespace Acme.Sample.PortCompat
{
    // A made-up compatibility namespace, as RETUBED adds to the game's assemblies.
    public static class CompatShim
    {
        public static int Helper() => 1;
    }
}