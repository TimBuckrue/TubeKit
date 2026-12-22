// For the skeleton: a module call that is not written yet logs one warning per mod and call, and does nothing. Module
// agents remove their module's uses of this as they implement it. When no module uses it any more, delete this file.
namespace TubeKit.Backend
{
    internal static class Stub
    {
        internal static void Called(TubeMod mod, string module, string call)
        {
            string text = $"TubeKit {TubeKitInfo.Version} has no {module} module yet. {call} does nothing.";
            if (mod != null) mod.Log.WarningOnce("tubekit-stub:" + module + ":" + call, text);
            else KitLog.WarningOnce("stub:" + module + ":" + call, text);
        }

        internal static Feature Feature(string name) => new Feature(name, FeatureState.NotImplemented, TubeFeatures.NotYet);
    }
}
