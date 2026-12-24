// Every call of the Levels module that touches a game type. Each method is its own, never inlined, and called inside a
// guard: when a game update removed what it uses, the JIT throws when the method is first called, the caller catches
// it, and the module or the level says why. Nothing else in the module names a game type.
//
// Game side (v200596):
//   Footlong.Content.SceneDef        private _sceneGuid, _name, _description, _showInMainMenu, _icon; public GameMode, RefId
//   Footlong.Content.GameModeDef     the Sandbox mode, extref://footlong.base/GameMode/Sandbox
//   Footlong.Content.CommonSceneDefs.Hub
//   Footlong.FLSceneManager          SceneTransitionAsync(SceneDef, SceneTransitionPlayerState, bool) (patched: a level
//                                    was picked), SceneTransitionAsync(SceneDef, bool, bool) (back to the Hub),
//                                    IsLoadingNewScene, BeforeSceneExit (through Lifecycle)
//   Footlong.SandboxPanel            private _sandboxGridItemPrefab, _sandboxGridContainer. Its Awake lists every SceneDef
//                                    with the Sandbox game mode and ShowInMainMenu, once.
//   Footlong.SandboxGridItem         SetScene(SceneDef, SandboxPanel) (patched: the grid text), private _sceneDef,
//                                    _descriptionText
//   Footlong.BackgroundZoomButton    TitleText, Background (the placeholder tile)
//   ViewFade.FadeToColor(Color, float, bool)
//   Footlong.Player                  Singleton<Player>.I, CharacterController.DisableAllPhysics,
//                                    CharacterController.Motor.CollidableLayers and StableGroundLayers (the ground check),
//                                    LocomotionController.disableAllMovement, SetResetPoint(Vector3, Quaternion),
//                                    Teleport(Vector3, Vector3, bool), Head
//   Footlong.SceneSettings           Current.SceneDef (vault scene saves name it), Current.GameModeDef (the VendO
//                                    takes its game mode from it in its Start)
//   Footlong.SoundZoneController     DefaultTailClass, DefaultReverbClass, DefaultAmbianceClass (enums AudioTailClass,
//                                    AudioReverbClass, AudioAmbianceClass)
//   Footlong.PauseMenuSceneOptions   the pause menu's "Return To Hub"
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.Content;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace TubeKit.Backend
{
    internal static class LevelGame
    {
        const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;

        internal const string GridItemPrefix = "TubeKit level: ";
        internal const string TileName = "TubeKit preparing tile";

        static FieldInfo prefabF, containerF, itemDefF, descF, titleF, bgF;

        static string Need(Type t, string field)
        {
            for (var x = t; x != null; x = x.BaseType)
                if (x.GetField(field, Any) != null) return null;
            return t.Name + "." + field;
        }

        static string NeedMethod(Type t, string name, params Type[] args)
        {
            return t.GetMethod(name, Any, null, args, null) != null ? null : t.Name + "." + name;
        }

        /// <summary>null when every game member the levels need is there, else the first one missing</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string Probe()
        {
            var checks = new[]
            {
                Need(typeof(SceneDef), "_sceneGuid"), Need(typeof(SceneDef), "_name"), Need(typeof(SceneDef), "_description"),
                Need(typeof(SceneDef), "_showInMainMenu"), Need(typeof(SceneDef), "_icon"),
                Need(typeof(SandboxPanel), "_sandboxGridItemPrefab"), Need(typeof(SandboxPanel), "_sandboxGridContainer"),
                Need(typeof(SandboxGridItem), "_sceneDef"),
                NeedMethod(typeof(SandboxGridItem), "SetScene", typeof(SceneDef), typeof(SandboxPanel)),
                NeedMethod(typeof(FLSceneManager), "SceneTransitionAsync", typeof(SceneDef), typeof(bool), typeof(bool)),
                NeedMethod(typeof(ViewFade), "FadeToColor", typeof(Color), typeof(float), typeof(bool)),
                NeedMethod(typeof(Player), "SetResetPoint", typeof(Vector3), typeof(Quaternion)),
                NeedMethod(typeof(Player), "Teleport", typeof(Vector3), typeof(Vector3), typeof(bool)),
            };
            foreach (var c in checks)
                if (c != null) return c + " is missing";
            prefabF = typeof(SandboxPanel).GetField("_sandboxGridItemPrefab", Any);
            containerF = typeof(SandboxPanel).GetField("_sandboxGridContainer", Any);
            itemDefF = typeof(SandboxGridItem).GetField("_sceneDef", Any);
            descF = typeof(SandboxGridItem).GetField("_descriptionText", Any);
            titleF = typeof(BackgroundZoomButton).GetField("TitleText", Any);
            bgF = typeof(BackgroundZoomButton).GetField("Background", Any);
            // touch the members the JIT resolves only when used
            _ = FLSceneManager.IsLoadingNewScene;
            return null;
        }

        /// <summary>null when the placeholder tile can be made, else what it misses</summary>
        internal static string ProbeTile()
        {
            if (titleF == null) return "BackgroundZoomButton.TitleText is missing";
            if (bgF == null) return "BackgroundZoomButton.Background is missing";
            return null;
        }

        internal static bool HasGridDescription => descF != null;

        // ------------------------------------------------------------------------------------------------ patches

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void PatchPicked(Harmony h, MethodInfo prefix)
        {
            var m = AccessTools.Method(typeof(FLSceneManager), nameof(FLSceneManager.SceneTransitionAsync),
                new[] { typeof(SceneDef), typeof(SceneTransitionPlayerState), typeof(bool) });
            if (m == null) throw new MissingMethodException("FLSceneManager.SceneTransitionAsync(SceneDef, SceneTransitionPlayerState, bool)");
            h.Patch(m, prefix: new HarmonyMethod(prefix));
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void PatchGrid(Harmony h, MethodInfo postfix)
        {
            var m = AccessTools.Method(typeof(SandboxGridItem), nameof(SandboxGridItem.SetScene));
            if (m == null) throw new MissingMethodException("SandboxGridItem.SetScene");
            if (descF == null) throw new MissingFieldException("SandboxGridItem", "_descriptionText");
            h.Patch(m, postfix: new HarmonyMethod(postfix));
        }

        // ------------------------------------------------------------------------------------------------ listing

        /// <summary>
        /// Makes the level's SceneDef once, refreshes its name, description, and picture, and puts it in the content
        /// tables with its scene ID loading the base scene's bundle. Returns null, or why the level cannot be listed.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string List(LevelEntry e, string baseGuid, Sprite icon)
        {
            var h = e.Handle;
            var d = h.Definition;
            var byGuid = ContentTables.ByGuid;
            if (!byGuid.Contains(baseGuid))
                return "the Indoor Range scene (" + baseGuid + ") is not in the game's content catalog";
            var sandbox = ExternalReference<GameModeDef>.Create(LevelRules.SandboxModeRef).GetAsset();
            if (sandbox == null) return "the game has no Sandbox game mode (" + LevelRules.SandboxModeRef + ")";
            var def = e.Def as SceneDef;
            if (def == null)
            {
                def = ScriptableObject.CreateInstance<SceneDef>();
                def.hideFlags = HideFlags.DontUnloadUnusedAsset;
                def.name = d.Id;
                ContentTables.SetField(def, "_sceneGuid", h.SceneGuid);
                def.RefId = ExternalReference.Create(h.ContentId);
                e.Def = def;
            }
            ContentTables.SetField(def, "_name", d.Name ?? d.Id);
            ContentTables.SetField(def, "_description", d.Description ?? "");
            ContentTables.SetField(def, "_showInMainMenu", true);
            ContentTables.SetField(def, "_icon", icon);
            def.GameMode = sandbox;
            byGuid[h.SceneGuid] = byGuid[baseGuid];
            ContentTables.Add(def, typeof(SceneDef), h.ContentId);
            return null;
        }

        /// <summary>takes the level out of the content tables (its mod was turned off)</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Unlist(LevelEntry e)
        {
            var def = e.Def as SceneDef;
            if (def == null) return;
            ContentTables.Remove(def, typeof(SceneDef), e.Handle.ContentId);
            var byGuid = ContentTables.ByGuid;
            if (byGuid.Contains(e.Handle.SceneGuid)) byGuid.Remove(e.Handle.SceneGuid);
        }

        /// <summary>the SceneDef being loaded, else the current one</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static Object CurrentDef() => Lifecycle.CurrentSceneDef();

        // ------------------------------------------------------------------------------------------------ the panel

        static IEnumerable<SandboxPanel> Panels()
        {
            foreach (var p in Object.FindObjectsByType<SandboxPanel>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (p != null && p.gameObject.scene.IsValid()) yield return p;
        }

        /// <summary>
        /// Adds a grid item to every open sandbox panel for each listed level it does not show yet, as the panel's Awake
        /// does. Returns the number of items added, or -1 when a panel is there but could not be changed.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static int AddToOpenPanels(IList<LevelEntry> levels)
        {
            int added = 0;
            foreach (var panel in Panels())
            {
                var prefab = prefabF.GetValue(panel) as SandboxGridItem;
                var container = containerF.GetValue(panel) as Transform;
                if (prefab == null || container == null) return -1;
                var shown = new HashSet<SceneDef>();
                foreach (var item in container.GetComponentsInChildren<SandboxGridItem>(true))
                    if (itemDefF.GetValue(item) is SceneDef sd && sd != null) shown.Add(sd);
                foreach (var e in levels)
                {
                    var def = e.Def as SceneDef;
                    if (def == null || shown.Contains(def)) continue;
                    var item = Object.Instantiate(prefab, container);
                    item.SetScene(def, panel);
                    item.gameObject.name = GridItemPrefix + e.Handle.ContentId;
                    shown.Add(def);
                    added++;
                }
            }
            if (added > 0) PreparingTiles.KeepLast();
            return added;
        }

        /// <summary>takes the level's grid items out of every open panel. Returns how many</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static int RemoveFromOpenPanels(LevelEntry e)
        {
            var def = e.Def as SceneDef;
            if (def == null) return 0;
            int n = 0;
            foreach (var panel in Panels())
            {
                var container = containerF.GetValue(panel) as Transform;
                if (container == null) continue;
                foreach (var item in container.GetComponentsInChildren<SandboxGridItem>(true))
                {
                    if (!ReferenceEquals(itemDefF.GetValue(item), def)) continue;
                    item.gameObject.SetActive(false);
                    Object.Destroy(item.gameObject);
                    n++;
                }
            }
            return n;
        }

        /// <summary>the grid item of a mod level: its name says which, and its text is the level's grid text</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void GridItemShown(object item, LevelEntry e)
        {
            var gi = item as SandboxGridItem;
            if (gi == null) return;
            gi.gameObject.name = GridItemPrefix + e.Handle.ContentId;
            var text = e.Handle.Definition.GridDescription;
            if (text == null || descF == null) return;
            if (descF.GetValue(gi) is TMP_Text t && t != null) t.text = text;
        }

        // ------------------------------------------------------------------------------------------------ the tile

        /// <summary>one pass of the placeholder tiles: a copy into every filled panel that lacks one, and every copy last</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void TilePass(IList<PreparingTile> tiles)
        {
            foreach (var t in tiles)
            {
                var lost = new List<int>();
                foreach (var kv in t.Copies)
                    if (kv.Value == null) lost.Add(kv.Key);
                foreach (var id in lost)
                {
                    t.Copies.Remove(id);
                    t.State.Lost(id);
                }
            }
            foreach (var panel in Panels())
            {
                var prefab = prefabF.GetValue(panel) as SandboxGridItem;
                var container = containerF.GetValue(panel) as Transform;
                if (prefab == null || container == null) continue;
                // the panel's Awake fills the grid with the game's levels. A tile put in before would stand first
                bool filled = container.GetComponentInChildren<SandboxGridItem>(true) != null;
                int id = panel.GetInstanceID();
                foreach (var t in tiles)
                {
                    if (!t.State.Needs(id, filled)) continue;
                    var go = MakeTile(prefab, container, t.Text);
                    t.Copies[id] = go;
                    t.State.Put(id);
                    if (t.State.Placed == 1)
                        t.Mod.Log.Verbose("the Hub's sandbox panel shows a placeholder tile: " + t.Text.Replace("\n", " "));
                }
            }
            KeepLast(tiles);
        }

        internal static void KeepLast(IList<PreparingTile> tiles)
        {
            foreach (var t in tiles)
                foreach (var go in t.Copies.Values)
                    if (go != null) go.transform.SetAsLastSibling();
        }

        static GameObject MakeTile(SandboxGridItem prefab, Transform container, string text)
        {
            var item = Object.Instantiate(prefab, container);
            var go = item.gameObject;
            go.name = TileName;
            try
            {
                var title = titleF.GetValue(item) as TMP_Text;
                var bg = bgF.GetValue(item) as Image;
                var desc = descF != null ? descF.GetValue(item) as TMP_Text : null;
                // not selectable: the grid item's OnClick would open a page for no level, so it goes, and nothing in the
                // tile takes a pointer (buttons and event handlers off, no raycast targets, no colliders)
                try { Object.DestroyImmediate(item); } catch (Exception) { item.enabled = false; }
                foreach (var b in go.GetComponentsInChildren<Behaviour>(true))
                    if (b is Selectable || b is EventTrigger || b is IEventSystemHandler) b.enabled = false;
                foreach (var g in go.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
                foreach (var c in go.GetComponentsInChildren<Collider>(true)) c.enabled = false;
                if (title != null) title.text = "";
                if (desc != null) desc.text = "";
                if (bg != null)
                {
                    bg.sprite = PreparingTiles.BlackSprite();
                    bg.color = Color.black;
                    var tgo = new GameObject(TileName + " text", typeof(RectTransform));
                    tgo.layer = bg.gameObject.layer;
                    var rt = (RectTransform)tgo.transform;
                    rt.SetParent(bg.transform, false);
                    rt.anchorMin = new Vector2(0.06f, 0.06f);
                    rt.anchorMax = new Vector2(0.94f, 0.94f);
                    rt.offsetMin = Vector2.zero;
                    rt.offsetMax = Vector2.zero;
                    var t = tgo.AddComponent<TextMeshProUGUI>();
                    if (title != null)
                    {
                        if (title.font != null) t.font = title.font;
                        if (title.fontSharedMaterial != null) t.fontSharedMaterial = title.fontSharedMaterial;
                        t.fontStyle = title.fontStyle;
                    }
                    float size = title != null && title.fontSize > 1f ? title.fontSize : 36f;
                    t.enableAutoSizing = true;
                    t.fontSizeMax = size;
                    t.fontSizeMin = size * 0.25f;
                    t.fontSize = size;
                    t.textWrappingMode = TextWrappingModes.NoWrap;
                    t.alignment = TextAlignmentOptions.Center;
                    t.color = Color.white;
                    t.raycastTarget = false;
                    t.text = text;
                }
                go.transform.SetAsLastSibling();
                return go;
            }
            catch (Exception)
            {
                Object.Destroy(go);
                throw;
            }
        }

        // ------------------------------------------------------------------------------------------------ the player

        /// <summary>keeps the view black and the player still for this frame</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Hold()
        {
            ViewFade.FadeToColor(Color.black, 0f);
            var p = Singleton<Player>.I;
            if (p == null) return;
            if (p.CharacterController != null) p.CharacterController.DisableAllPhysics.Set(1f);
            if (p.LocomotionController != null) p.LocomotionController.disableAllMovement.Set(1f);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void FadeIn(float seconds) => ViewFade.FadeToColor(default(Color), seconds);

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool IsLoadingNewScene() => FLSceneManager.IsLoadingNewScene;

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void GoToHub() => FLSceneManager.SceneTransitionAsync(CommonSceneDefs.Hub, false, false);

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static Camera HeadCamera()
        {
            var p = Singleton<Player>.I;
            var head = p != null ? p.Head : null;
            var cam = head != null ? head.GetComponent<Camera>() : null;
            return cam != null ? cam : Camera.main;
        }

        /// <summary>the player's root transform, or null</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static Transform PlayerRoot()
        {
            var p = Singleton<Player>.I;
            return p != null ? p.transform : null;
        }

        /// <summary>
        /// The layers the player's body stands on: what its character motor collides with and counts as stable ground.
        /// A collider on another layer (Unity's Default, for one) does not hold the player, who falls through it.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static int PlayerGroundMask()
        {
            var p = Singleton<Player>.I;
            var motor = p != null && p.CharacterController != null ? p.CharacterController.Motor : null;
            if (motor == null) return ~0;
            int collidable = motor.CollidableLayers, stable = motor.StableGroundLayers;
            int both = collidable & stable;
            return both != 0 ? both : (collidable != 0 ? collidable : ~0);
        }

        /// <summary>
        /// The ground the player can stand on below the point (3 m above it, down to 20 m below), not the player's own
        /// colliders. When there is none, <paramref name="notGround"/> names a collider there that the player passes
        /// through, with its layer, or null.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool FindGround(Vector3 position, out Vector3 ground, out string notGround)
        {
            ground = position;
            notGround = null;
            var p = Singleton<Player>.I;
            int mask = PlayerGroundMask();
            Physics.SyncTransforms();
            var hits = Physics.RaycastAll(position + Vector3.up * 3f, Vector3.down, 23f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue, bestOther = float.MaxValue;
            bool found = false;
            foreach (var hit in hits)
            {
                var c = hit.collider;
                if (c == null) continue;
                if (p != null && c.transform.IsChildOf(p.transform)) continue;
                int layer = c.gameObject.layer;
                if ((mask & (1 << layer)) == 0)
                {
                    if (hit.distance < bestOther)
                    {
                        bestOther = hit.distance;
                        string name = LayerMask.LayerToName(layer);
                        notGround = $"{c.name} is on layer {layer}{(string.IsNullOrEmpty(name) ? "" : " (" + name + ")")}, which the player passes through";
                    }
                    continue;
                }
                if (hit.distance < best)
                {
                    best = hit.distance;
                    ground = hit.point;
                    found = true;
                }
            }
            return found;
        }

        /// <summary>the player's feet, or null when there is no player</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static Vector3? PlayerPosition()
        {
            var p = Singleton<Player>.I;
            return p != null ? p.transform.position : (Vector3?)null;
        }

        /// <summary>
        /// Puts the player on the ground below the point (3 m above it, down to 20 m below), facing the rotation's
        /// direction, and makes it the game's reset point. Returns false when there is no player.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool PlacePlayer(Vector3 position, Quaternion rotation, out Vector3 placed, out bool onGround, out string notGround)
        {
            var p = Singleton<Player>.I;
            onGround = FindGround(position, out placed, out notGround);
            var fwd = rotation * Vector3.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            fwd.Normalize();
            if (p == null) return false;
            p.SetResetPoint(placed, Quaternion.LookRotation(fwd, Vector3.up));
            p.Teleport(placed, fwd);
            return true;
        }

        // ------------------------------------------------------------------------------------------------ gameplay

        /// <summary>
        /// The level's vault scene ID and the VendO's game mode, its sound (TubeKit's defaults where it gives none), the
        /// pause menu's "Return To Hub", and the head camera's draw distance. Returns the camera's far clip before the
        /// change, or -1 when it was not changed.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static float SetupGameplay(LevelEntry e, Transform root, Camera head, List<string> warnings)
        {
            var d = e.Handle.Definition;
            var ss = Object.FindAnyObjectByType<SceneSettings>() != null ? SceneSettings.Current : null;
            if (ss == null)
                warnings.Add("the scene has no SceneSettings, so vault scenes saved here are filed under the game's own scene, and the VendO may not offer the sandbox's items");
            else
            {
                if (d.OwnVaultScenes && e.Def is SceneDef def) ss.SceneDef = def;
                // the VendO takes its game mode from here in its Start, which has not run yet: a sandbox's, whatever the
                // base scene's own data says
                var sandbox = ExternalReference<GameModeDef>.Create(LevelRules.SandboxModeRef).GetAsset();
                if (sandbox != null) ss.GameModeDef = sandbox;
                else warnings.Add("the game has no Sandbox game mode, so the VendO keeps the base scene's");
            }
            var sound = d.Sound ?? new LevelSound();
            var szc = Object.FindAnyObjectByType<SoundZoneController>();
            if (szc == null) warnings.Add("the scene has no SoundZoneController, so the level's sound cannot be set");
            else
            {
                string tailName = LevelRules.SoundOr(sound.Tail, LevelRules.DefaultTail);
                if (!Enum.TryParse(tailName, true, out AudioTailClass tail))
                {
                    warnings.Add($"\"{tailName}\" is not one of the game's tail classes ({string.Join(", ", Enum.GetNames(typeof(AudioTailClass)))}), so the level has TubeKit's default, {LevelRules.DefaultTail}");
                    Enum.TryParse(LevelRules.DefaultTail, true, out tail);
                }
                szc.DefaultTailClass = tail;
                string reverbName = LevelRules.SoundOr(sound.Reverb, LevelRules.DefaultReverb);
                if (!Enum.TryParse(reverbName, true, out AudioReverbClass rev))
                {
                    warnings.Add($"\"{reverbName}\" is not one of the game's reverb classes ({string.Join(", ", Enum.GetNames(typeof(AudioReverbClass)))}), so the level has TubeKit's default, {LevelRules.DefaultReverb}");
                    Enum.TryParse(LevelRules.DefaultReverb, true, out rev);
                }
                szc.DefaultReverbClass = rev;
                string ambienceName = LevelRules.SoundOr(sound.Ambience, LevelRules.DefaultAmbience);
                if (!Enum.TryParse(ambienceName, true, out AudioAmbianceClass amb))
                {
                    warnings.Add($"\"{ambienceName}\" is not one of the game's ambience classes ({string.Join(", ", Enum.GetNames(typeof(AudioAmbianceClass)))}), so the level has TubeKit's default, {LevelRules.DefaultAmbience}");
                    Enum.TryParse(LevelRules.DefaultAmbience, true, out amb);
                }
                szc.DefaultAmbianceClass = amb;
            }
            if (d.ReturnToHubButton && Object.FindAnyObjectByType<PauseMenuSceneOptions>() == null)
            {
                var pgo = new GameObject("PauseMenuSceneOptions");
                pgo.transform.SetParent(root, false);
                var o = pgo.AddComponent<PauseMenuSceneOptions>();
                o.useReturnToSceneButton = true;
                o.requireConfirmation = false;
                o.modalDesc = "";
                o.modalYes = "Yes";
                o.modalNo = "No";
                o.returnToScene = CommonSceneDefs.Hub;
                o.returnToButtonText = "Return To Hub";
                o.keepPlayerState = false;
                o.keepPlayerHealth = false;
                o.useSecondaryButton = false;
            }
            if (d.DrawDistance > 0f && head != null)
            {
                float was = head.farClipPlane;
                head.farClipPlane = d.DrawDistance;
                return was;
            }
            return -1f;
        }

        // ------------------------------------------------------------------------------------------------ package levels
        // A level made in the editor (LevelPackages.cs). Game side (v200599): Footlong.SurfaceMaterial.Def (linking the
        // colliders of its GameObject for bullets), Footlong.Vendo ("Functional Items/VendoMK1", its front is local +z),
        // Footlong.Volume (boxBounds) with Footlong.FogVolume (source Custom, Priority, customColor, customDensity,
        // blendDistance), which FogManager writes into RenderSettings before each camera draws, and
        // Footlong.Ballistics.Content.GlobalProjectileDelete (private _freezeSetings.Bounds, SetBounds): bullets outside
        // its box vanish with no hit.

        internal const string VendoPath = "Functional Items/VendoMK1";

        /// <summary>gives the colliders of a GameObject a game surface by its ID. False when the game has no such surface</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool SetSurface(GameObject go, string surface)
        {
            var def = SceneAssets.Surface(surface);
            if (def == null) return false;
            go.AddComponent<SurfaceMaterial>().Def = def;
            return true;
        }

        /// <summary>the name of the game surface a collider hits as, or null</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string SurfaceOf(Collider c)
        {
            var s = c != null ? c.GetComponent<SurfaceMaterial>() : null;
            return s != null && s.Def != null ? s.Def.name : null;
        }

        /// <summary>the scene's VendO, by its place in the Indoor Range, else the first of the scene, or null</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static Transform Vendo(UnityEngine.SceneManagement.Scene scene)
        {
            foreach (var r in scene.GetRootGameObjects())
            {
                if (r == null || r.name != "Functional Items") continue;
                var t = r.transform.Find("VendoMK1");
                if (t != null) return t;
            }
            var v = Object.FindAnyObjectByType<Footlong.Vendo>(FindObjectsInactive.Include);
            return v != null ? v.transform : null;
        }

        /// <summary>moves the scene's VendO, its body too. Null when it moved, else why not</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string MoveVendo(UnityEngine.SceneManagement.Scene scene, Vector3 position, Quaternion rotation)
        {
            var t = Vendo(scene);
            if (t == null) return "the scene has no VendO (" + VendoPath + ")";
            var rb = t.GetComponent<Rigidbody>();
            t.SetPositionAndRotation(position, rotation);
            if (rb != null)
            {
                rb.position = position;
                rb.rotation = rotation;
            }
            return null;
        }

        /// <summary>
        /// a fog the game's FogManager keeps: a box volume 20 km wide under the parent (or the given box, in the parent's
        /// space: the fog then holds only while the camera is in it), above every fog volume of the base scene. A
        /// density of 0 is no fog
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void AddFog(Transform parent, Color color, float density, Bounds? box = null)
        {
            var go = new GameObject("TubeKit level fog");
            go.SetActive(false);
            go.transform.SetParent(parent, false);
            var vol = go.AddComponent<Volume>();
            vol.shape = Volume.Shape.Box;
            vol.boxBounds = box ?? new Bounds(Vector3.zero, Vector3.one * 20000f);
            var fog = go.AddComponent<FogVolume>();
            fog.source = FogVolume.Source.Custom;
            fog.customColor = color;
            fog.customDensity = density;
            fog.blendDistance = 0f;
            fog.strength = 1f;
            fog.densityBlend = FogVolume.DensityBlend.Replace;
            go.SetActive(true);
            fog.Priority = 100;
        }

        static FieldInfo freezeF;

        /// <summary>the box outside which bullets vanish, from the scene's GlobalProjectileDelete, or null when there is none</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static Bounds? ProjectileBounds(UnityEngine.SceneManagement.Scene scene, out Object holder)
        {
            holder = null;
            foreach (var g in Object.FindObjectsByType<Footlong.Ballistics.Content.GlobalProjectileDelete>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (g == null || g.gameObject.scene != scene) continue;
                holder = g;
                if (freezeF == null) freezeF = typeof(Footlong.Ballistics.Content.GlobalProjectileDelete).GetField("_freezeSetings", Any);
                var settings = freezeF != null ? freezeF.GetValue(g) : null;
                var bf = settings != null ? settings.GetType().GetField("Bounds", Any) : null;
                if (bf != null && bf.GetValue(settings) is Bounds b) return b;
                return null;
            }
            return null;
        }

        /// <summary>sets the box outside which bullets vanish</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void SetProjectileBounds(Object holder, Bounds bounds)
        {
            if (holder is Footlong.Ballistics.Content.GlobalProjectileDelete g && g != null) g.SetBounds(bounds);
        }
    }
}
