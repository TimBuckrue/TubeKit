// The game members the Items module relies on, checked once at start (ItemsBoot), and its Harmony patches.
//
// Game side (build v200596), every one named in the probe below:
//   Footlong.Interactable      grabAllowed, twoHandGrabAllowed, private grabPoints, AddGrabPoint, GrabPoints,
//                              IsBeingHeld, GetHoldingHand, ForceDrop
//   Footlong.Throwable         distantGrabbable, canDistantGrabWhileKinematic
//   Footlong.VirtualRigidbody  private _mass, _isKinematic, internal overrideItemMass, itemMassOverride, onCreateLocalRigidbody
//   Footlong.Attachment        private _attachmentType, _triggerColliders, _audioAttachment, _audioAttachmentDeserialized,
//                              private GrabPointEnabledModifier, private PlayIndexClickSound, AttachPoints, OnAttached,
//                              OnDetached, Attached, AttachedMount, RegisterAttachmentModifier, UnregisterAttachmentModifier,
//                              AttachmentType, AttachPoint (Shape, RailDimensions, ThreadLength, CompatibleMounts, Point)
//   Footlong.AttachmentShape, Footlong.LocalPoint, Footlong.IAttachmentModifier, Footlong.Content.MountTypeDef
//   Footlong.Content.AudioProfileAttachment  internal _indexClick, IndexClick, LoadSampleData
//   Footlong.GrabPoint         mainPose, rotationWeighting, grabDistanceMul, useGrabVolume, allowHandedness,
//                              AddGrabEnabledModifier, GrabEnabledModifier, private shape, shapeLength, shapeAllowSliding
//   Footlong.InteractionHand   DistanceGrab(Throwable, GrabInput, bool), grabInfo (grabPoint, interactablePos, easeIn),
//                              HoldingInteractable, IsHoldingSomething, animator (GetUnanimatedPalmPosition), xrHand
//   Footlong.Input             GetButton(XRKeyCode, XRHand), GetButtonUp(XRKeyCode, XRHand); Singleton<Input>.I
//   Footlong.Player            RightInteractionHand, LeftInteractionHand; Singleton<Player>.I
//   Footlong.SurfaceMaterial   Def (its setter links the colliders for ballistics); Footlong.Content.SurfaceMaterialDef
//   Footlong.Content.ItemDef   Prefab (InternalReference<GameObject>.GetHandleAsync), IContentLoadRequest<T> (Completed,
//                              Handle, WaitForCompletionSynchronously), ObjectHandle<T> (Object, Release),
//                              ExternalReference<T>.Create / GetAsset / TryGetAsset, ContentLoadManager.GetAssetsOfType<T>
// A method that names a game type is its own method, never inlined, and called inside a guard, so a game build without
// that member fails there with a reason, not in TubeKit's start.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.Content;
using HarmonyLib;
using UnityEngine;

namespace TubeKit.Backend
{
    internal static class ItemsGame
    {
        internal const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        internal const int InteractionTriggerLayer = 7;
        /// <summary>the layer of the game's attachments' mount triggers, read from a loaded game attachment</summary>
        internal static int MountTriggerLayer = 8;
        internal static bool MountTriggerLayerRead;
        /// <summary>the layer of the game's mounts' (rails') triggers, read from a loaded game item with a mount (ItemMounts)</summary>
        internal static int RailTriggerLayer;
        internal static bool RailTriggerLayerRead;

        internal static FieldInfo GrabPointsField, VrbMass, VrbKinematic, VrbOverride, VrbOverrideMass, AttType, AttTriggers,
            AttAudioRef, AttAudioUsed, ProfileIndexClick, GpShape, GpShapeLength, GpShapeSliding;
        internal static MethodInfo AttGrabEnabled, AttIndexClick;
        /// <summary>the Harmony patches on DistanceGrab are in: near-only grab points and the pull into the palm work</summary>
        internal static bool GrabPatches;
        /// <summary>counts of the game's own index click, per Attachment, for the self-test</summary>
        internal static int IndexClicks;
        static Harmony harmony;

        /// <summary>null when every member is there, else the first one missing</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string Probe()
        {
            GrabPointsField = F(typeof(Interactable), "grabPoints");
            VrbMass = F(typeof(VirtualRigidbody), "_mass");
            VrbKinematic = F(typeof(VirtualRigidbody), "_isKinematic");
            VrbOverride = F(typeof(VirtualRigidbody), "overrideItemMass");
            VrbOverrideMass = F(typeof(VirtualRigidbody), "itemMassOverride");
            AttType = F(typeof(Attachment), "_attachmentType");
            AttTriggers = F(typeof(Attachment), "_triggerColliders");
            AttAudioRef = F(typeof(Attachment), "_audioAttachment");
            AttAudioUsed = F(typeof(Attachment), "_audioAttachmentDeserialized");
            ProfileIndexClick = F(typeof(AudioProfileAttachment), "_indexClick");
            GpShape = F(typeof(GrabPoint), "shape");
            GpShapeLength = F(typeof(GrabPoint), "shapeLength");
            GpShapeSliding = F(typeof(GrabPoint), "shapeAllowSliding");
            AttGrabEnabled = M(typeof(Attachment), "GrabPointEnabledModifier");
            AttIndexClick = M(typeof(Attachment), "PlayIndexClickSound");
            var all = new object[] { GrabPointsField, VrbMass, VrbKinematic, VrbOverride, VrbOverrideMass, AttType, AttTriggers, AttAudioRef, AttAudioUsed, ProfileIndexClick, GpShape, GpShapeLength, GpShapeSliding, AttGrabEnabled, AttIndexClick };
            var names = new[] { "Interactable.grabPoints", "VirtualRigidbody._mass", "VirtualRigidbody._isKinematic", "VirtualRigidbody.overrideItemMass", "VirtualRigidbody.itemMassOverride",
                "Attachment._attachmentType", "Attachment._triggerColliders", "Attachment._audioAttachment", "Attachment._audioAttachmentDeserialized", "AudioProfileAttachment._indexClick",
                "GrabPoint.shape", "GrabPoint.shapeLength", "GrabPoint.shapeAllowSliding", "Attachment.GrabPointEnabledModifier", "Attachment.PlayIndexClickSound" };
            for (int i = 0; i < all.Length; i++) if (all[i] == null) return names[i];
            if (GrabPointsField.FieldType != typeof(List<GrabPoint>)) return "Interactable.grabPoints (another type)";
            // public members, by name: a game build that renamed one turns the module off with its name
            string[] publicMembers =
            {
                "Footlong.Interactable:grabAllowed", "Footlong.Interactable:twoHandGrabAllowed", "Footlong.Interactable:AddGrabPoint", "Footlong.Interactable:GrabPoints",
                "Footlong.Interactable:IsBeingHeld", "Footlong.Interactable:GetHoldingHand", "Footlong.Interactable:ForceDrop",
                "Footlong.Throwable:distantGrabbable", "Footlong.Throwable:canDistantGrabWhileKinematic",
                "Footlong.VirtualRigidbody:onCreateLocalRigidbody",
                "Footlong.Attachment:AttachPoints", "Footlong.Attachment:OnAttached", "Footlong.Attachment:OnDetached", "Footlong.Attachment:Attached",
                "Footlong.Attachment:AttachedMount", "Footlong.Attachment:RegisterAttachmentModifier", "Footlong.Attachment:UnregisterAttachmentModifier",
                "Footlong.GrabPoint:mainPose", "Footlong.GrabPoint:rotationWeighting", "Footlong.GrabPoint:grabDistanceMul", "Footlong.GrabPoint:useGrabVolume",
                "Footlong.GrabPoint:allowHandedness", "Footlong.GrabPoint:AddGrabEnabledModifier", "Footlong.GrabPoint:IsBeingHeld", "Footlong.GrabPoint:MainHoldingHand",
                "Footlong.InteractionHand:DistanceGrab", "Footlong.InteractionHand:grabInfo", "Footlong.InteractionHand:HoldingInteractable",
                "Footlong.InteractionHand:IsHoldingSomething", "Footlong.InteractionHand:animator", "Footlong.InteractionHand:xrHand",
                "Footlong.Input:GetButton", "Footlong.Input:GetButtonUp",
                "Footlong.Player:RightInteractionHand", "Footlong.Player:LeftInteractionHand",
                "Footlong.SurfaceMaterial:Def",
                "Footlong.Content.AudioProfileAttachment:IndexClick", "Footlong.Content.AudioProfileAttachment:LoadSampleData",
                "Footlong.Content.ItemDef:Prefab",
            };
            foreach (var pm in publicMembers)
            {
                int c = pm.IndexOf(':');
                string tn = pm.Substring(0, c), mn = pm.Substring(c + 1);
                var t = TypeOf(tn);
                if (t == null) return tn;
                if (t.GetMember(mn, Any).Length == 0) return tn.Replace("Footlong.Content.", "").Replace("Footlong.", "") + "." + mn;
            }
            if (typeof(Attachment.AttachPoint).GetField("CompatibleMounts") == null) return "Attachment.AttachPoint.CompatibleMounts";
            if (!Enum.IsDefined(typeof(AttachmentShape), "Rail")) return "AttachmentShape.Rail";
            foreach (var n in new[] { "Generic", "Grip", "Muzzle", "Sight", "LaserLight" })
                if (!Enum.IsDefined(typeof(Attachment.AttachmentType), n)) return "Attachment.AttachmentType." + n;
            if (!Enum.IsDefined(GpShape.FieldType, "Point") || !Enum.IsDefined(GpShape.FieldType, "Edge")) return "GrabPoint.Shapes";
            return null;
        }

        static Type TypeOf(string fullName)
        {
            foreach (var t in new[] { typeof(Interactable), typeof(AudioProfileAttachment) })
            {
                var x = t.Assembly.GetType(fullName);
                if (x != null) return x;
            }
            return null;
        }

        static FieldInfo F(Type t, string name)
        {
            for (var x = t; x != null; x = x.BaseType)
            {
                var f = x.GetField(name, Any);
                if (f != null) return f;
            }
            return null;
        }

        static MethodInfo M(Type t, string name) => t.GetMethod(name, Any);

        // ------------------------------------------------------------------------------------------ patches
        /// <summary>one prefix and postfix on InteractionHand.DistanceGrab for every mod: near-only grab points are hidden
        /// during it, and an item with no grab point comes into the palm after it. Null on success, else why not.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string InstallPatches()
        {
            harmony = harmony ?? new Harmony(TubeKitInfo.Guid + "/items");
            try
            {
                var dg = AccessTools.Method(typeof(InteractionHand), nameof(InteractionHand.DistanceGrab));
                if (dg == null) return "InteractionHand.DistanceGrab is missing";
                harmony.Patch(dg, prefix: new HarmonyMethod(typeof(ItemsGame), nameof(BeforeDistanceGrab)),
                              postfix: new HarmonyMethod(typeof(ItemsGame), nameof(AfterDistanceGrab)));
                GrabPatches = true;
                return null;
            }
            catch (Exception e)
            {
                try { harmony.UnpatchSelf(); } catch (Exception) { }
                GrabPatches = false;
                return e.GetType().Name + ": " + e.Message;
            }
        }

        /// <summary>counts the game's index click for TubeKit's items (the self-test reads it); patched on demand</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool CountIndexClicks()
        {
            if (countingClicks) return true;
            try
            {
                harmony = harmony ?? new Harmony(TubeKitInfo.Guid + "/items");
                harmony.Patch(AttIndexClick, prefix: new HarmonyMethod(typeof(ItemsGame), nameof(BeforeIndexClick)));
                countingClicks = true;
            }
            catch (Exception e) { KitLog.Warning("TubeKit cannot count the rail clicks: " + e.Message); }
            return countingClicks;
        }

        static bool countingClicks;
        static readonly List<GrabPoint> suspended = new List<GrabPoint>();

        static void BeforeIndexClick(Attachment __instance)
        {
            try { if (__instance != null && __instance.GetComponent<TubeKitItem>() != null) IndexClicks++; }
            catch (Exception) { }
        }

        static void BeforeDistanceGrab(Throwable target)
        {
            try
            {
                if (target == null) return;
                var item = target.GetComponentInParent<TubeKitItem>();
                if (item == null) return;
                foreach (var gp in item.NearOnly)
                    if (gp != null && gp.enabled) { gp.enabled = false; suspended.Add(gp); }
            }
            catch (Exception e) { KitLog.WarningOnce("items-neargrab", "TubeKit's near-only grab points failed: " + e.Message); }
        }

        static void AfterDistanceGrab(InteractionHand __instance)
        {
            try
            {
                foreach (var gp in suspended) if (gp != null) gp.enabled = true;
                suspended.Clear();
                PullToPalm(__instance);
            }
            catch (Exception e) { KitLog.WarningOnce("items-pull", "TubeKit's pull into the palm failed: " + e.Message); }
        }

        /// <summary>the original mod's DistanceGrabFix: the item's collider point nearest the palm goes into the palm</summary>
        static void PullToPalm(InteractionHand hand)
        {
            if (hand == null || !hand.IsHoldingSomething || hand.grabInfo.grabPoint != null) return;
            var inter = hand.HoldingInteractable;
            var item = inter != null ? inter.GetComponent<TubeKitItem>() : null;
            if (item == null || item.Spec == null || item.Spec.Grab == null || !item.Spec.Grab.PullToPalm) return;
            var rb = inter.GetComponent<Rigidbody>();
            if (rb == null) return;
            Vector3 palm = hand.animator != null ? hand.animator.GetUnanimatedPalmPosition() : hand.transform.position;
            Physics.SyncTransforms();
            Vector3 grip = rb.worldCenterOfMass;
            float best = float.MaxValue;
            foreach (var c in inter.GetComponentsInChildren<Collider>(false))
            {
                if (c == null || c.isTrigger || c.attachedRigidbody != rb) continue;
                Vector3 q;
                try { q = c.ClosestPoint(palm); } catch (Exception) { q = c.bounds.ClosestPoint(palm); }
                float d = (q - palm).sqrMagnitude;
                if (d < best) { best = d; grip = q; }
            }
            var newPos = inter.transform.position + (palm - grip);
            hand.grabInfo.interactablePos = hand.transform.InverseTransformPoint(newPos);
            hand.grabInfo.easeIn = 1f;
            var rot = inter.transform.rotation;
            rb.position = newPos;
            rb.rotation = rot;
            inter.transform.SetPositionAndRotation(newPos, rot);
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        /// <summary>
        /// the name the VendO shows for a game item (ItemSpawnerDef._itemName), else the definition's display name, else
        /// the asset's name. The hand sheet, the template sheet, the skin sheet, and the Skins page name items by it
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string VendoName(ItemDef def)
        {
            if (def == null) return null;
            try
            {
                if (def.TryGetProperty<ItemSpawnerDef>(out var sp) && sp != null && TemplateFields.Get<string>(sp, "_itemName", null) is string n && n.Length > 0) return n;
                var p = def.GetType().GetProperty("DisplayName");
                if (p != null && p.PropertyType == typeof(string) && p.GetValue(def) is string d && d.Length > 0) return d;
            }
            catch (Exception) { }
            return def.name;
        }
    }
}
