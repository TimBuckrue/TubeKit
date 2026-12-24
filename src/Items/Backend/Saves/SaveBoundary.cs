// The game's boundary between saved items, read only. An object with a SerializableObjectRoot is an item of its own to
// the game's saves, such as an attachment on a gun. Code outside the saving code (the skins: SkinApply) asks here, so
// the save component is named only in the files the storage rules allow (tests\items\test_storage.py). Nothing here
// adds a save component, points one at a definition, or switches one on.
//
// Game side (v200599): Footlong.Serialization.SerializableObjectRoot (_itemDef).
using System.Runtime.CompilerServices;
using Footlong.Serialization;
using HarmonyLib;
using UnityEngine;

namespace TubeKit.Backend
{
    internal static class SaveBoundary
    {
        /// <summary>null when the game has the save component as TubeKit knows it, else what is missing</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string Probe() =>
            AccessTools.Field(typeof(SerializableObjectRoot), "_itemDef") == null ? "SerializableObjectRoot._itemDef" : null;

        /// <summary>true when the object is an item of its own to the game's saves: it has a save component</summary>
        internal static bool IsItemOfItsOwn(Transform t) => t.GetComponent<SerializableObjectRoot>() != null;
    }
}
