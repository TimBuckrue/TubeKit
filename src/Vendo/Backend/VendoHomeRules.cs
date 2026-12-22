// The rules of the VendO main page buttons, free of Unity and the game, so the offline test runs them
// (tests\vendo\VendoOffline.cs). Each decision about where buttons show lives here once.
using System;
using System.Collections.Generic;

namespace TubeKit.Backend
{
    internal static class VendoHomeRules
    {
        // the places (the values of VendoButtonPlaces)
        internal const int Hub = 1, Sandbox = 2, Facility = 4, Everywhere = Hub | Sandbox | Facility;

        /// <summary>a button's Sandbox Only when the mod does not say: on (by design)</summary>
        internal const bool DefaultSandboxOnly = true;

        /// <summary>where a button shows when the mod does not say: sandbox levels only</summary>
        internal const int DefaultPlaces = DefaultSandboxOnly ? Sandbox : Everywhere;

        /// <summary>the places of Sandbox Only: on, the VendOs of sandbox levels. Off, every VendO</summary>
        internal static int PlacesOf(bool sandboxOnly) => sandboxOnly ? Sandbox : Everywhere;

        /// <summary>Sandbox Only as read from a button's places: on only while they are sandbox levels alone</summary>
        internal static bool IsSandboxOnly(int showIn) => showIn == Sandbox;

        /// <summary>
        /// whether the Hub's onboarding VendO takes mod buttons: never, Sandbox Only off included. It is the first VendO a
        /// new player meets, in the game's guided start, and it has no main page in this game build anyway
        /// </summary>
        internal const bool OnOnboardingVendo = false;

        /// <summary>the start of the app names TubeKit gives its buttons. No CHIP holds such a name, so none unlocks one</summary>
        internal const string AppNamePrefix = "tubekit:";

        /// <summary>the longest wait for the ConfiguR app to build its pages, and for the item spawner's folder list</summary>
        internal const float ConfigureWaitSeconds = 30f, SpawnerWaitSeconds = 10f;

        /// <summary>the place of a VendO: the Hub, a Facility run, else a sandbox level</summary>
        internal static int PlaceOf(bool inHub, bool inFacilityRun) => inHub ? Hub : inFacilityRun ? Facility : Sandbox;

        internal static bool ShowsIn(int showIn, int place) => (showIn & place) != 0;

        internal static string PlaceName(int place) => place == Hub ? "Hub" : place == Facility ? "Facility" : "sandbox";

        /// <summary>true when an object's path (its own name and its parents') marks the Hub's onboarding VendO</summary>
        internal static bool IsOnboarding(IEnumerable<string> names)
        {
            if (names == null) return false;
            foreach (var n in names)
                if (n != null && n.IndexOf("Onboarding", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        /// <summary>whether a VendO gets mod buttons: it has a main page, and it is not the onboarding VendO</summary>
        internal static bool TakesButtons(bool hasMainPage, bool onboarding) => hasMainPage && (!onboarding || OnOnboardingVendo);

        /// <summary>null when the definition can show, else why not</summary>
        internal static string Check(string id, string name, bool hasPress, int showIn)
        {
            if (!VendoMath.IsModId(id)) return "its ID '" + (id ?? "") + "' must be letters, digits, and underscores";
            if (string.IsNullOrEmpty(name) || name.Trim().Length == 0) return "it has no name";
            if (!hasPress) return "it has no press action";
            if ((showIn & (Hub | Sandbox | Facility)) == 0) return "its ShowIn names no place";
            return null;
        }

        /// <summary>the order of the mods' buttons: by Order, then by the order they were added</summary>
        internal static int Compare(int orderA, long seqA, int orderB, long seqB) =>
            orderA != orderB ? orderA.CompareTo(orderB) : seqA.CompareTo(seqB);

        internal static string AppName(string guid, string id) => AppNamePrefix + (guid ?? "") + ":" + (id ?? "");

        internal static bool IsTubeKitAppName(string name) => name != null && name.StartsWith(AppNamePrefix, StringComparison.Ordinal);

        /// <summary>
        /// the scroll position (1 the top, 0 the bottom, as Unity's ScrollRect counts) that shows a cell whole, moving as
        /// little as it can from <paramref name="normalized"/>. Distances from the content's top, in the content's units
        /// </summary>
        internal static float ScrollToShow(float contentHeight, float viewHeight, float cellTop, float cellHeight, float normalized)
        {
            float range = contentHeight - viewHeight;
            if (range <= 0.001f) return 1f;
            float offset = (1f - Clamp01(normalized)) * range;
            if (cellTop < offset) offset = cellTop;
            else if (cellTop + cellHeight > offset + viewHeight) offset = cellTop + cellHeight - viewHeight;
            offset = Math.Max(0f, Math.Min(range, offset));
            return 1f - offset / range;
        }

        /// <summary>whether a cell is shown whole at a scroll position</summary>
        internal static bool InView(float contentHeight, float viewHeight, float cellTop, float cellHeight, float normalized)
        {
            float range = Math.Max(0f, contentHeight - viewHeight);
            float offset = (1f - Clamp01(normalized)) * range;
            return cellTop >= offset - 0.5f && cellTop + cellHeight <= offset + viewHeight + 0.5f;
        }

        static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
