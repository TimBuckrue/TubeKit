// Writing the full form. A saved group inside a component's state is turned into JSON by
// ComponentState.OnSerializing with JObject.FromObject, which uses JsonConvert.DefaultSettings. TubeKit wraps those
// settings: the wrapper returns the game's own settings object as the game's function made it, and only while TubeKit
// writes a companion (full mode, a thread-static depth) it adds one converter that writes each object's twin in its
// place. So every write the game makes is the game's own, byte for byte (the second probe measured it on 18 save
// components and a vault entry), and TubeKit's write reaches every group, nested ones included.
//
// The game sets its settings in AddDefaultConverters.Initialize, a [RuntimeInitializeOnLoadMethod] that runs after the
// plugins' Awake: the wrapper goes on from a postfix there, and again before a companion write if another plugin put
// its own function in place since (the chain still ends at the game's).
//
// Stage 4 adds the player's state and a storage grid's cell to the objects that can have a twin, and the full form of
// a profile file's component, made with the scope's own settings (SaveProfiles.cs).
//
// Game side (v200596): AddDefaultConverters.Initialize, CompoundObjectState, SavedSceneState, SavedPlayerState and
// its SavedWearableSlot, GridStorage.SavedState.SavedItem.
using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.Serialization;
using HarmonyLib;
using Newtonsoft.Json;

namespace TubeKit.Backend
{
    internal static class SaveJson
    {
        internal static Feature Status = new Feature("Items.SaveJson", FeatureState.NotImplemented, TubeFeatures.NotYet);
        [ThreadStatic] static int fullMode;
        static Func<JsonSerializerSettings> game, mine;
        static readonly TwinConverter converter = new TwinConverter();
        /// <summary>twins written in place of the game's objects: for the tests</summary>
        internal static int Swapped;

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Boot()
        {
            var h = new Harmony(TubeKitInfo.Guid + "/Items.SaveJson");
            try
            {
                var m = AccessTools.Method(typeof(AddDefaultConverters), "Initialize", Type.EmptyTypes);
                if (m == null) throw new MissingMethodException("AddDefaultConverters", "Initialize");
                h.Patch(m, postfix: new HarmonyMethod(typeof(SaveJson), nameof(Wrap)));
                Wrap();
                Status.SetAvailable();
            }
            catch (Exception e)
            {
                try { h.UnpatchSelf(); } catch (Exception) { }
                var inner = e is TargetInvocationException && e.InnerException != null ? e.InnerException : e;
                Status.SetUnavailable("this game build is not as TubeKit knows it (" + inner.GetType().Name + ": " + inner.Message + ")");
                KitLog.Warning("Items.SaveJson is off: " + Status.Reason + ". Mod items are not written to TubeKit's own save files.");
            }
        }

        /// <summary>puts the wrapper around the current default settings, once</summary>
        static void Wrap()
        {
            try
            {
                var cur = JsonConvert.DefaultSettings;
                if (cur == null || (mine != null && cur == mine)) return;
                game = cur;
                var g = cur;
                mine = () =>
                {
                    var s = g();
                    if (fullMode > 0 && s != null) s.Converters.Add(converter);
                    return s;
                };
                JsonConvert.DefaultSettings = mine;
            }
            catch (Exception e) { KitLog.WarningOnce("tk-savejson", "TubeKit could not wrap the game's JSON settings: " + e.Message); }
        }

        /// <summary>true when the wrapper is the one in place: a test checks it</summary>
        internal static bool Wrapped => mine != null && JsonConvert.DefaultSettings == mine;

        /// <summary>the game's settings, without TubeKit's converter</summary>
        internal static JsonSerializerSettings GameSettings() => game != null ? game() : new JsonSerializerSettings();

        /// <summary>the JSON of the object in its full form: its twin if it has one, and every group in it by its twin</summary>
        internal static string Full(object o)
        {
            if (!Wrapped) Wrap();
            fullMode++;
            try { return JsonConvert.SerializeObject(o); }
            finally { fullMode--; }
        }

        /// <summary>
        /// a profile file's component in its full form, made as the game makes its own (JObject.FromObject with the scope's
        /// settings), with the twin converter added to this serializer only: the scope's settings object is not changed.
        /// swapped: how many twins were written in place of the game's objects (0: the game's file is complete)
        /// </summary>
        internal static Newtonsoft.Json.Linq.JObject FullComponent(object component, JsonSerializerSettings scope, out int swapped)
        {
            if (!Wrapped) Wrap();
            int s0 = Swapped;
            fullMode++;
            try
            {
                var ser = JsonSerializer.Create(scope);
                ser.Converters.Add(converter);
                return Newtonsoft.Json.Linq.JObject.FromObject(component, ser);
            }
            finally
            {
                fullMode--;
                swapped = Swapped - s0;
            }
        }

        /// <summary>true when the two write the same JSON with the game's settings (no twin taken)</summary>
        internal static bool Same(object a, object b)
        {
            var s = JsonSerializer.Create(GameSettings());
            string Text(object o)
            {
                var sb = new System.Text.StringBuilder();
                using (var sw = new System.IO.StringWriter(sb, System.Globalization.CultureInfo.InvariantCulture)) s.Serialize(sw, o);
                return sb.ToString();
            }
            return string.Equals(Text(a), Text(b), StringComparison.Ordinal);
        }

        sealed class TwinConverter : JsonConverter
        {
            public override bool CanConvert(Type t) =>
                fullMode > 0 && (t == typeof(CompoundObjectState) || t == typeof(SavedSceneState) || t == typeof(SavedPlayerState.SavedWearableSlot[]) ||
                                 t == typeof(SavedPlayerState) || t == typeof(GridStorage.SavedState.SavedItem));

            public override bool CanRead => false;

            public override object ReadJson(JsonReader reader, Type objectType, object existingValue, JsonSerializer serializer) =>
                throw new NotSupportedException();

            public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
            {
                if (SaveForms.TryTwin(value, out var twin)) { value = twin; Swapped++; }
                // the game's settings without this converter: the object itself is written as the game writes it, and the
                // groups inside it come back here through ComponentState.OnSerializing and the default settings
                JsonSerializer.Create(GameSettings()).Serialize(writer, value);
            }
        }
    }
}
