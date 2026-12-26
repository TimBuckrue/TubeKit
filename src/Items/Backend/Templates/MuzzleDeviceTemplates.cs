// Kind muzzleDevice (item package format 10): a flash hider, a brake, a suppressor, or a rail adapter made from a game
// muzzle device. The mod's definition is made as every template kind's is (TemplateDefs.MakeDef): it keeps the
// template's properties, its ItemMuzzleDeviceDef (the bore) and attachment mount types among them, so the device fits
// what the template fits and the VendO lists it with those guns. The copy is the template's prefab, made by TemplateCopy
// as a magazine's is, and changed here while it is switched off:
//   hideTemplate  all: every renderer of the template off, so the package's nodes are its look
//   per host      the copy's AttachmentMountBasedMesh has its renderer sets emptied and is switched off, so the
//                 package's model always draws
//   muzzle        MuzzleDevice.muzzleTransform put at the node's pose in the item's frame: where the shot and the flash
//                 leave
//   rail:<name>   the device's AttachmentMount of that object name put at the node's pose
//   values        MuzzleDevice.muzzleProperties: isSuppressed, flashSuppression, smokeSuppression, inaccuracyMOA
//   mounts        a node's mount (format 6): a rail of the device's own, built as a gun's rail of its own is, and added
//                 to Attachment.SubMounts, so what goes on it goes with the device. A mount of a muzzle thread type is
//                 left out with a warning: a thread of the device's own is not made
// The device threads on where the template does: its thread's end is the template's, and the model is built on the
// template's layout. Refused (TemplateDefs.NotATemplate and Check): an item without ItemMuzzleDeviceDef, the thread
// protector (a gun's mount cover does that), and a prefab without a MuzzleDevice and an Attachment on its root.
//
// Game side (v200609): MuzzleDevice (muzzleTransform, muzzleProperties), MuzzleDeviceProperties (isSuppressed,
// flashSuppression, smokeSuppression, inaccuracyMOA), Attachment.SubMounts, AttachmentMount, AttachmentMountBasedMesh
// (_rendererData), ItemMuzzleDeviceDef.
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.Content;
using Footlong.Serialization;
using UnityEngine;

namespace TubeKit.Backend
{
    internal static class MuzzleDeviceTemplates
    {
        /// <summary>null when the game has what a muzzle device needs, else what is missing (ItemsBoot)</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string Probe()
        {
            foreach (var f in new[] { "muzzleTransform", "muzzleProperties" })
                if (TemplateFields.Field(typeof(MuzzleDevice), f) == null) return "MuzzleDevice." + f;
            foreach (var f in new[] { "isSuppressed", "flashSuppression", "smokeSuppression", "inaccuracyMOA" })
                if (TemplateFields.Field(typeof(MuzzleDeviceProperties), f) == null) return "MuzzleDeviceProperties." + f;
            if (TemplateFields.Field(typeof(Attachment), "SubMounts") == null) return "Attachment.SubMounts";
            var rd = TemplateFields.Field(typeof(AttachmentMountBasedMesh), "_rendererData");
            if (rd == null || !rd.FieldType.IsArray) return "AttachmentMountBasedMesh._rendererData";
            return null;
        }

        // ------------------------------------------------------------------------------------------------ the template
        /// <summary>null when the game item can be a muzzle device's template by its definition, else why not (TemplateDefs.NotATemplate)</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string NotADevice(ItemDef tpl, string asked)
        {
            if (!tpl.HasProperty<ItemMuzzleDeviceDef>()) return asked + " is not a muzzle device. Choose a game muzzle device, such as MuzzleDevice_A2FlashHider";
            if (VendoMath.Tail(tpl.RefId.RefId ?? asked).IndexOf("ThreadProtector", StringComparison.OrdinalIgnoreCase) >= 0)
                return asked + " is a thread protector, which a gun's mount cover makes. Choose a flash hider, a brake, a suppressor, or a rail adapter";
            return null;
        }

        /// <summary>TemplateCopy's check of the template's prefab: null when it is a muzzle device TubeKit makes, else why not</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string Check(TemplateItem t, GameObject go)
        {
            if (go.GetComponent<MuzzleDevice>() == null) return "the template " + t.Asked + " has no MuzzleDevice on its root, so it is not a muzzle device";
            if (go.GetComponent<Attachment>() == null) return "the template " + t.Asked + " has no Attachment on its root, so it would not go on a muzzle";
            return null;
        }

        // ------------------------------------------------------------------------------------------------ the copy
        /// <summary>TemplateCopy's changes of the inactive copy</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Edit(TemplateCopy.Copy c)
        {
            var m = c.Item.Data.MuzzleDevice;
            if (m == null) return;
            var root = c.Root;
            if ((m.HideTemplate ?? "all") == "all") TemplateCopy.Hide(c, r => true);
            // one look whatever it is on: the meshes per host are not used. Its renderer sets emptied before it wakes, so
            // neither its waking nor a mount it goes on sets a mesh, a material, or a renderer of the template
            foreach (var mb in root.GetComponentsInChildren<AttachmentMountBasedMesh>(true))
            {
                var f = TemplateFields.Field(typeof(AttachmentMountBasedMesh), "_rendererData");
                f.SetValue(mb, Array.CreateInstance(f.FieldType.GetElementType(), 0));
                mb.enabled = false;
            }
            var dev = root.GetComponent<MuzzleDevice>();
            foreach (var kv in m.Points)
            {
                if (!c.Nodes.TryGetValue(kv.Value, out var node)) continue;
                if (kv.Key == "muzzle")
                {
                    var muzzle = TemplateFields.Get<Transform>(dev, "muzzleTransform", null);
                    if (muzzle == null) { c.Warn("nomuzzle", "the template has no muzzle, so points.muzzle is not used"); continue; }
                    muzzle.SetPositionAndRotation(node.position, node.rotation);
                    continue;
                }
                string name = kv.Key.Substring(PackageReader.RailPoint.Length);
                AttachmentMount found = null;
                foreach (var am in root.GetComponentsInChildren<AttachmentMount>(true))
                    if (am.name == name) { found = am; break; }
                if (found == null) { c.Warn("rail:" + name, "the template has no mount " + name + ", so points.rail:" + name + " is not used"); continue; }
                found.transform.SetPositionAndRotation(node.position, node.rotation);
            }
            var props = TemplateFields.Get<object>(dev, "muzzleProperties", null);
            if (props != null)
            {
                if (m.Suppressed.HasValue) TemplateFields.Set(props, "isSuppressed", m.Suppressed.Value);
                if (m.FlashSuppression.HasValue) TemplateFields.Set(props, "flashSuppression", m.FlashSuppression.Value);
                if (m.SmokeSuppression.HasValue) TemplateFields.Set(props, "smokeSuppression", m.SmokeSuppression.Value);
                if (m.InaccuracyMOA.HasValue) TemplateFields.Set(props, "inaccuracyMOA", m.InaccuracyMOA.Value);
            }
            AddMounts(c);
        }

        /// <summary>the nodes' mounts: rails of the device's own, on its body, among its sub mounts and its save component's components</summary>
        static void AddMounts(TemplateCopy.Copy c)
        {
            var root = c.Root;
            var att = root.GetComponent<Attachment>();
            var body = root.GetComponent<VirtualRigidbody>();
            int layer = -1;
            foreach (var am in root.GetComponentsInChildren<AttachmentMount>(true))
                foreach (var col in am.triggerColliders ?? new Collider[0])
                    if (col != null && col.isTrigger) { layer = col.gameObject.layer; break; }
            if (layer < 0) layer = ItemsGame.RailTriggerLayerRead ? ItemsGame.RailTriggerLayer : ItemsGame.MountTriggerLayer;
            var subs = new List<AttachmentMount>(att != null && att.SubMounts != null ? att.SubMounts : new AttachmentMount[0]);
            foreach (var n in c.Spec.Nodes)
            {
                var mnt = n.Mount;
                if (mnt == null || !c.Nodes.TryGetValue(n.Name, out var node)) continue;
                string type = ItemMounts.Resolve(c.Item.Mod, mnt.Type, out var why);
                var def = type != null ? SceneAssets.Lookup<MountTypeDef>(type) : null;
                if (type != null && def == null) why = "the game has no mount type " + type;
                if (def == null) { c.Warn("mount:" + n.Name, "the mount on " + n.Name + " is left out: " + why); continue; }
                if (MuzzleMounts.ShapeOf(type, def) != null)
                {
                    c.Warn("mountthread:" + n.Name, "the mount on " + n.Name + " is of the muzzle type " + type + ", and a muzzle device makes no thread of its own, so it is left out");
                    continue;
                }
                var go = new GameObject("_Mount " + n.Name) { layer = layer };
                go.transform.SetParent(node, false);
                var s = node.lossyScale;
                go.transform.localScale = new Vector3(Inv(s.x), Inv(s.y), Inv(s.z));
                var mount = new AttachmentMount.Mount { Point = new LocalPoint(Vector3.zero, Quaternion.identity) };
                ContentTables.SetField(mount, "_mountType", ExternalReference<MountTypeDef>.Create(type));
                ContentTables.SetField(mount, "_shape", AttachmentShape.Rail);
                ContentTables.SetField(mount, "_railLength", mnt.Length);
                var box = go.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.center = new Vector3(0f, FirearmTemplates.RailTriggerUp, 0f);
                box.size = new Vector3(FirearmTemplates.RailTriggerWidth, FirearmTemplates.RailTriggerHeight, mnt.Length + FirearmTemplates.RailTriggerWidth);
                var mt = go.AddComponent<AttachmentMount>();
                mt.virtualRigidbody = body;
                ContentTables.SetField(mt, "mounts", new[] { mount });
                mt.triggerColliders = new Collider[] { box };
                mt.dynamic = false;
                subs.Add(mt);
                var sor = root.GetComponent<SerializableObjectRoot>();
                if (sor != null)
                {
                    var list = new List<SerializableObjectRoot.ObjectEntry>(sor.Components ?? new SerializableObjectRoot.ObjectEntry[0]);
                    list.Add(new SerializableObjectRoot.ObjectEntry { Id = FirearmTemplates.RailSaveId + n.Name, Target = mt });
                    sor.Components = list.ToArray();
                }
                KitLog.Detail($"items: {c.Item.What}: a mount of {type} on {n.Name}, {mnt.Length * 1000f:F0} mm");
            }
            if (att != null) att.SubMounts = subs.ToArray();
        }

        static float Inv(float v) => Mathf.Abs(v) < 1e-6f ? 1f : 1f / v;

        /// <summary>the device's muzzle and mounts in its own frame, for the test calls, or null when it is not a muzzle device</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static Transform MuzzleOf(GameObject item)
        {
            var dev = item != null ? item.GetComponent<MuzzleDevice>() : null;
            return dev != null ? TemplateFields.Get<Transform>(dev, "muzzleTransform", null) : null;
        }
    }
}
