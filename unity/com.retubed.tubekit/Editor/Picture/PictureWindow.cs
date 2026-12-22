// TubeKit > VendO Picture: the selected item as the VendO shows it, the view, and Take Picture, which writes the PNG
// beside the item's prefab and sets it as the item's picture.
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VendoMath = TubeKit.Backend.VendoMath;

namespace TubeKit.Unity.Editor
{
    internal sealed class PictureWindow : EditorWindow
    {
        static readonly GUIContent[] viewNames = { new GUIContent("Side"), new GUIContent("Three Quarter"), new GUIContent("Free") };

        [SerializeField] PictureView view = PictureView.ThreeQuarter;
        [SerializeField] float yaw = 145f, pitch = 12f;
        [SerializeField] GameObject target;
        [SerializeField] string message = "";

        Texture2D preview;
        string why;
        double dueAt = 0.01;

        [MenuItem("TubeKit/VendO Picture", false, 40)]
        static void Menu()
        {
            Open(Ui.SelectedItem());
        }

        internal static PictureWindow Open(TubeKitItem item)
        {
            return Open(item != null ? item.gameObject : null);
        }

        /// <summary>Opens the window on an item root (or any GameObject of an item), with the item's default view.</summary>
        internal static PictureWindow Open(GameObject item)
        {
            var w = GetWindow<PictureWindow>();
            w.titleContent = new GUIContent("VendO Picture");
            w.minSize = new Vector2(360f, 300f);
            var root = Ui.ItemOf(item);
            if (root != null) w.SetTarget(root.gameObject, true);
            w.Show();
            return w;
        }

        void OnEnable()
        {
            titleContent = new GUIContent("VendO Picture");
            if (target == null)
            {
                var it = Ui.SelectedItem();
                if (it != null) SetTarget(it.gameObject, true);
            }
            EditorApplication.update += Tick;
            ObjectChangeEvents.changesPublished += OnChanges;
            Undo.undoRedoPerformed += Soon;
            dueAt = 0.01;
        }

        void OnDisable()
        {
            EditorApplication.update -= Tick;
            ObjectChangeEvents.changesPublished -= OnChanges;
            Undo.undoRedoPerformed -= Soon;
            if (preview != null) DestroyImmediate(preview);
            preview = null;
        }

        void OnChanges(ref ObjectChangeEventStream stream)
        {
            if (target != null) Later(0.6);
        }

        void Soon()
        {
            Later(0.2);
        }

        void Later(double seconds)
        {
            dueAt = EditorApplication.timeSinceStartup + seconds;
        }

        void OnSelectionChange()
        {
            var it = Ui.SelectedItem();
            if (it == null || it.gameObject == target) return;
            SetTarget(it.gameObject, true);
            Repaint();
        }

        void SetTarget(GameObject go, bool defaultView)
        {
            target = go;
            message = "";
            var item = go != null ? go.GetComponent<TubeKitItem>() : null;
            if (defaultView && item != null)
            {
                view = PictureCamera.DefaultView(item);
                PictureCamera.Angles(view, yaw, pitch, out yaw, out pitch);
            }
            Later(0.05);
        }

        void Tick()
        {
            if (dueAt <= 0 || EditorApplication.timeSinceStartup < dueAt) return;
            dueAt = 0;
            Draw();
            Repaint();
        }

        void Draw()
        {
            why = null;
            if (target == null)
            {
                if (preview != null) DestroyImmediate(preview);
                preview = null;
                return;
            }
            var px = PictureCamera.CapturePixels(target, view, yaw, pitch, out why);
            if (px == null) return;
            if (preview == null)
                preview = new Texture2D(VendoMath.IconW, VendoMath.IconH, TextureFormat.RGBA32, false)
                {
                    hideFlags = HideFlags.HideAndDontSave,
                    name = "TubeKit picture preview",
                    wrapMode = TextureWrapMode.Clamp,
                };
            preview.SetPixels32(PictureCamera.ToColors(px));
            preview.Apply(false);
        }

        void OnGUI()
        {
            var item = target != null ? target.GetComponent<TubeKitItem>() : null;
            EditorGUILayout.Space(4f);
            if (item == null)
            {
                GUILayout.Label("Select an item.", Ui.Wrap);
                return;
            }
            using (new EditorGUI.DisabledScope(true))
                EditorGUILayout.ObjectField("Item", target, typeof(GameObject), true);

            EditorGUI.BeginChangeCheck();
            int v = EditorGUILayout.Popup(new GUIContent("View"), (int)view, viewNames);
            if (EditorGUI.EndChangeCheck())
            {
                view = (PictureView)v;
                if (view != PictureView.Free) PictureCamera.Angles(view, yaw, pitch, out yaw, out pitch);
                Later(0.05);
            }
            if (view == PictureView.Free)
            {
                EditorGUI.BeginChangeCheck();
                yaw = EditorGUILayout.Slider(new GUIContent("Turn", "Degrees about the item's up axis. 90 looks from its left."), yaw, 0f, 360f);
                pitch = EditorGUILayout.Slider(new GUIContent("Tilt", "Degrees down toward the item."), pitch, -89f, 89f);
                if (EditorGUI.EndChangeCheck()) Later(0.15);
            }

            EditorGUILayout.Space(4f);
            float w = Mathf.Max(60f, position.width - 12f);
            var rect = GUILayoutUtility.GetRect(w, w / VendoMath.ShownAspect, GUILayout.ExpandWidth(true));
            rect.xMin += 2f;
            rect.xMax -= 2f;
            if (Event.current.type == EventType.Repaint)
            {
                // drawn at the VendO's 3:1, stretched as the VendO stretches it
                if (preview != null) GUI.DrawTexture(rect, preview, ScaleMode.StretchToFill, false);
                else EditorGUI.DrawRect(rect, new Color(VendoMath.GroundR / 255f, VendoMath.GroundG / 255f, VendoMath.GroundB / 255f));
            }
            if (!string.IsNullOrEmpty(why)) EditorGUILayout.HelpBox(why, MessageType.Error);

            EditorGUILayout.Space(4f);
            if (GUILayout.Button("Take Picture", Ui.BigButton))
            {
                var t = target;
                Ui.Later(() => Take(t), this);
            }
            if (item.vendo == null || item.vendo.icon == null)
                GUILayout.Label("Without a picture, TubeKit draws one in the game.", Ui.Mini);
            if (!string.IsNullOrEmpty(message)) GUILayout.Label(message, Ui.Mini);
        }

        void Take(GameObject go)
        {
            message = "";
            var item = go != null ? go.GetComponent<TubeKitItem>() : null;
            if (item == null) return;
            if (string.IsNullOrEmpty(item.id) || !VendoMath.IsModId(item.id))
            {
                message = "The item needs an ID of letters, digits, and underscores before it gets a picture.";
                return;
            }
            var png = PictureCamera.Capture(go, view, yaw, pitch, out string fail);
            if (png == null)
            {
                message = fail;
                return;
            }
            string folder = Ui.AssetFolderOf(go);
            string path = folder + "/" + item.id + " Picture.png";
            try
            {
                File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? "", path), png);
            }
            catch (Exception e)
            {
                message = "The picture could not be written: " + e.Message;
                return;
            }
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Default;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.maxTextureSize = 2048;
                importer.mipmapEnabled = false;
                importer.isReadable = true;
                importer.sRGBTexture = true;
                importer.alphaSource = TextureImporterAlphaSource.None;
                importer.SaveAndReimport();
            }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (tex == null)
            {
                message = "The picture was written to " + path + " but Unity did not import it.";
                return;
            }
            SetIcon(go, tex);
            message = "Saved as " + path + ".";
            Later(0.05);
        }

        /// <summary>Sets the picture on the item where it is kept: the prefab asset, the open prefab, or the scene object.</summary>
        static void SetIcon(GameObject go, Texture2D tex)
        {
            var stage = PrefabStageUtility.GetPrefabStage(go);
            TubeKitItem item;
            if (stage == null && !EditorUtility.IsPersistent(go) && PrefabUtility.IsPartOfPrefabInstance(go))
            {
                var asset = Ui.PrefabAssetOf(go);
                item = asset != null ? asset.GetComponent<TubeKitItem>() : null;
            }
            else item = go.GetComponent<TubeKitItem>();
            if (item == null) return;
            Undo.RecordObject(item, "Take Picture");
            if (item.vendo == null) item.vendo = new VendoSettings();
            item.vendo.icon = tex;
            EditorUtility.SetDirty(item);
            if (EditorUtility.IsPersistent(item)) AssetDatabase.SaveAssetIfDirty(item);
            else if (stage != null) EditorSceneManager.MarkSceneDirty(stage.scene);
            else EditorSceneManager.MarkSceneDirty(item.gameObject.scene);
        }
    }
}
