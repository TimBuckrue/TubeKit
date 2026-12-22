// Saving stage 3: built items (props and attachments made at run time) as the game's save system and RecyclR see them.
// A built item a VendO item made (VendoSpawning.Finish: from the VendO, from a mod's own spawn call, or from a save being
// restored) gets a SerializableObjectRoot that names its VendO item's content ID and is switched off, as a template
// copy's is. So:
//
//  the game's pass   every save goes through ObjectSerialization, which takes only enabled save components: the game's
//                    files leave the item out exactly as before (a pocket that holds it saves as empty, a gun's mount
//                    saves the index -1 for it)
//  TubeKit's pass    SaveForms switches the component on for its full pass (IsSwitchedOffModRoot): the full form names
//                    the item, and the companions of stages 2 and 4 keep it (the vault, the hands, the pockets and quick
//                    belt, the InVentO, a Facility run's save)
//  restore           the game's RestoreObjects asks Items.SpawnItem for the content ID, which VendoSpawning answers by
//                    building the item again at once, with its component, so a gun's mount takes it back
//  the RecyclR       it finds the component (it reads it whether on or off) and the definition behind it, and pays the
//                    definition's ItemVendableDef by its own rule (HubBackend.Price gives a built item one from its Hub
//                    part), or destroys the item for nothing when it has no price, as it does the game's unpriced items
//
// The component names the definition only while the VendO lists the item (Point): a definition taken out of the content
// tables would make each of the game's lookups write an error line. A built item without a resolvable definition (made
// by a mod's own code, or its item taken out) is handled by the RecyclR's guard (RecycleStrays.cs).
//
// Game side (v200596): SerializableObjectRoot (_itemDef, enabled, ItemDef), Throwable.serializableObjectRoot (private
// setter, read at Awake), ObjectSerialization (CollectObjectsRecursively, RestoreObjects, IsDeserializing).
using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.Content;
using Footlong.Serialization;
using UnityEngine;

namespace TubeKit.Backend
{
    internal static class BuiltRoots
    {
        /// <summary>for the tests: save components given to built items, pointed away from a definition, and back</summary>
        internal static int Given, Cleared, Repointed;
        static PropertyInfo throwableRoot;
        static bool probed;

        /// <summary>true for the save component of a built item (TubeKit's own item on the same object)</summary>
        internal static bool IsBuilt(SerializableObjectRoot s)
        {
            try { return s != null && s.GetComponent<TubeKitItem>() != null; }
            catch (Exception) { return false; }
        }

        /// <summary>
        /// gives a built item that a VendO item made its switched-off save component, naming the item's content ID while
        /// the VendO lists it. Nothing for an object that is not a built item, or that has a save component already
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Give(VendoBackend.ItemState s, GameObject go)
        {
            if (s == null || go == null || s.Item.Definition.Template != null) return;
            if (go.GetComponent<TubeKitItem>() == null || go.GetComponent<SerializableObjectRoot>() != null) return;
            var root = go.AddComponent<SerializableObjectRoot>();
            root.enabled = false;
            if (s.InTables && s.Def != null) ContentTables.SetField(root, "_itemDef", ExternalReference<ItemDef>.Create(s.Item.ContentId));
            // Throwable read the object's save component at its Awake, before this one was there
            var thr = go.GetComponent<Throwable>();
            if (thr != null)
            {
                if (!probed)
                {
                    probed = true;
                    throwableRoot = typeof(Throwable).GetProperty("serializableObjectRoot", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                }
                try { throwableRoot?.GetSetMethod(true)?.Invoke(thr, new object[] { root }); }
                catch (Exception) { }
            }
            Given++;
        }

        /// <summary>
        /// after the VendO lists the item or takes it out: its live built items' save components name its content ID
        /// while it is listed, and nothing while it is not
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Point(VendoBackend.ItemState s, bool listed)
        {
            if (s == null || s.Item.Definition.Template != null) return;
            foreach (var go in s.Item.Live)
            {
                if (go == null || go.GetComponent<TubeKitItem>() == null) continue;
                var root = go.GetComponent<SerializableObjectRoot>();
                if (root == null) continue;
                string now;
                try { now = root.ItemDef.RefId; } catch (Exception) { now = null; }
                if (listed && now != s.Item.ContentId)
                {
                    ContentTables.SetField(root, "_itemDef", ExternalReference<ItemDef>.Create(s.Item.ContentId));
                    Repointed++;
                }
                else if (!listed && now != null)
                {
                    ContentTables.SetField(root, "_itemDef", default(ExternalReference<ItemDef>));
                    Cleared++;
                }
            }
        }
    }
}
