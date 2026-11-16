#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Unity.Cinemachine;
using Laboratory.Gameplay;
using Laboratory.UI;

namespace Laboratory.Editor
{
    /// <summary>
    /// Automation tool for Step 6.3 & Step 6.4: Arena Scene & HUD Canvas Setup.
    /// Configures spawn points, Cinemachine 3 isometric camera, GameManager, and dual-bar HUD.
    /// </summary>
    public static class SetupArenaScene
    {
        private const string ScenePath = "Assets/01_Laboratory/Scenes/Lab01_LocalMultiplayer_Arena.unity";
        private const string PlayerPrefabPath = "Assets/01_Laboratory/Prefabs/Characters/Player_Character.prefab";
        private const string CleaveVfxPath = "Assets/01_Laboratory/Prefabs/VFX/VFX_CleaveSlash.prefab";
        private const string AoeVfxPath = "Assets/01_Laboratory/Prefabs/VFX/VFX_AoEBurst.prefab";
        private const string HitVfxPath = "Assets/01_Laboratory/Prefabs/VFX/VFX_HitExplosion.prefab";
        private const string DefeatVfxPath = "Assets/01_Laboratory/Prefabs/VFX/VFX_DefeatBurst.prefab";

        [MenuItem("Laboratory/Step 6.3 - Clean Arena Obstacles", false, 3)]
        public static void CleanArenaObstaclesMenu()
        {
            ExecuteCleanArenaObstacles(true);
        }

        public static int ExecuteCleanArenaObstacles(bool showDialog)
        {
            if (showDialog)
            {
                bool confirmed = EditorUtility.DisplayDialog(
                    "Clean Arena Obstacles (Step 6.3)",
                    "Remove clutter obstacles & reflection probes from Arena scene:\n\n" +
                    "• Structure_Prefab\n" +
                    "• Stairs_650_400_300_Prefab\n" +
                    "• Box_100x100x100_Prefab (13)\n" +
                    "• Stairs_200x100x200_Prefab\n" +
                    "• Stairs_200x100x200_Prefab(1)\n" +
                    "• Reflection Probes\n\n" +
                    "Target: " + ScenePath + "\n\n" +
                    "Proceed?",
                    "OK",
                    "Cancel"
                );

                if (!confirmed)
                {
                    Debug.Log("[SetupArenaScene] Clean obstacles cancelled.");
                    return 0;
                }
            }

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            string[] targetsToRemove = new string[]
            {
                "Structure_Prefab",
                "Stairs_650_400_300_Prefab",
                "Box_100x100x100_Prefab (13)",
                "Stairs_200x100x200_Prefab",
                "Stairs_200x100x200_Prefab(1)",
                "Stairs_200x100x200_Prefab (1)",
                "Reflection Probe (1)",
                "Reflection Probe"
            };

            int removedCount = 0;
            var roots = scene.GetRootGameObjects();
            var allTransforms = new System.Collections.Generic.List<Transform>();
            foreach (var r in roots)
            {
                if (r != null)
                {
                    allTransforms.AddRange(r.GetComponentsInChildren<Transform>(true));
                }
            }

            foreach (var t in allTransforms)
            {
                if (t == null || t.gameObject == null) continue;

                foreach (var target in targetsToRemove)
                {
                    if (t.name.Equals(target, System.StringComparison.OrdinalIgnoreCase))
                    {
                        Object.DestroyImmediate(t.gameObject);
                        removedCount++;
                        break;
                    }
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            if (showDialog)
            {
                EditorUtility.DisplayDialog(
                    "Clean Complete",
                    $"Removed {removedCount} obstacle object(s) from:\n{ScenePath}",
                    "OK"
                );
            }
            Debug.Log($"<color=green>[Laboratory]</color> Cleaned {removedCount} obstacle(s) from <b>{ScenePath}</b>");
            return removedCount;
        }

        [MenuItem("Laboratory/Step 6.3 - Setup Arena Scene", false, 4)]
        public static void ConfigureArenaScene()
        {
            ExecuteSceneConfiguration(true);
        }

        public static void ExecuteSceneConfiguration(bool showDialog)
        {
            if (showDialog)
            {
                bool confirmed = EditorUtility.DisplayDialog(
                    "Setup Arena Scene (Step 6.3)",
                    "Configure Arena Scene:\n\n" +
                    "1. Setup Spawn Points (P1: 4,0,4 | P2: 4,0,20)\n" +
                    "2. Remove static player character instances from scene\n" +
                    "3. Configure Cinemachine 3 Multi-Target Isometric Camera\n" +
                    "4. Setup GameManager (LocalGameManager & VFXCueManager)\n" +
                    "5. Setup HUD Canvas (PlayerHUDView & MatchResultView)\n" +
                    "6. Disable Scene Fog for visual clarity\n\n" +
                    "Target: " + ScenePath + "\n\n" +
                    "Proceed?",
                    "OK",
                    "Cancel"
                );

                if (!confirmed)
                {
                    Debug.Log("[SetupArenaScene] Scene setup cancelled.");
                    return;
                }
            }

            // Open Scene
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            // Clean arena obstacles first
            ExecuteCleanArenaObstacles(false);

            // 1. Remove pre-placed player characters & virtual follow cameras from scene hierarchy
            var allObjects = Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None);
            foreach (var go in allObjects)
            {
                if (go == null) continue;
                GameObjectUtility.RemoveMonoBehavioursWithMissingScript(go);

                if (go != null && (go.name.Contains("PlayerArmature") || go.name.Contains("Player_Character") || go.name.StartsWith("Player_")))
                {
                    if (PrefabUtility.IsPartOfPrefabInstance(go) || go.GetComponent<CharacterController>() != null)
                    {
                        Object.DestroyImmediate(go);
                    }
                }
                else if (go != null && (go.name.Contains("PlayerFollowCamera") || go.name.Contains("VirtualCamera")))
                {
                    Object.DestroyImmediate(go);
                }
            }

            // 2. Setup Spawn Points (Aligned to Arena Center)
            Transform spawnP1 = GetOrCreateGameObject("SpawnPoint_P1").transform;
            spawnP1.position = new Vector3(4f, 0f, 4f);
            spawnP1.rotation = Quaternion.Euler(0f, 0f, 0f);

            Transform spawnP2 = GetOrCreateGameObject("SpawnPoint_P2").transform;
            spawnP2.position = new Vector3(4f, 0f, 20f);
            spawnP2.rotation = Quaternion.Euler(0f, 180f, 0f);

            // 3. Setup Cinemachine 3 Multi-Target System
            Camera mainCam = Camera.main;
            if (mainCam == null)
            {
                var camGo = GetOrCreateGameObject("Main Camera");
                mainCam = GetOrAddComponent<Camera>(camGo);
                camGo.tag = "MainCamera";
            }

            if (PrefabUtility.IsPartOfAnyPrefab(mainCam.gameObject))
            {
                PrefabUtility.UnpackPrefabInstance(mainCam.gameObject, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            }

            // Ensure CinemachineBrain is enabled on Main Camera
            GetOrAddComponent<CinemachineBrain>(mainCam.gameObject);

            // Disable scene fog for clear isometric visuals
            RenderSettings.fog = false;

            // Arena Centroid & Clean Integer Isometric Offset (-15, 15, -15)
            Vector3 arenaCenter = new Vector3(4f, 1f, 12f);
            Vector3 isometricOffset = new Vector3(-15f, 15f, -15f);

            // Configure Main Camera Transform & Lens
            mainCam.fieldOfView = 35f;
            mainCam.transform.position = arenaCenter + isometricOffset;
            mainCam.transform.rotation = Quaternion.Euler(38f, 45f, 0f);

            // Setup TargetGroup with CinemachineMultiTargetAdapter
            GameObject targetGroupGo = GetOrCreateGameObject("Cinemachine_TargetGroup");
            targetGroupGo.transform.position = arenaCenter;
            var targetGroup = GetOrAddComponent<CinemachineTargetGroup>(targetGroupGo);
            var targetAdapter = GetOrAddComponent<CinemachineMultiTargetAdapter>(targetGroupGo);
            var serializedAdapter = new SerializedObject(targetAdapter);
            serializedAdapter.FindProperty("targetGroup").objectReferenceValue = targetGroup;
            serializedAdapter.ApplyModifiedProperties();

            // Setup CinemachineCamera_Isometric (Cinemachine 3.x)
            GameObject vcamGo = GetOrCreateGameObject("CinemachineCamera_Isometric");
            vcamGo.transform.position = arenaCenter + isometricOffset;
            vcamGo.transform.rotation = Quaternion.Euler(38f, 45f, 0f);
            var vcam = GetOrAddComponent<CinemachineCamera>(vcamGo);
            vcam.Target.TrackingTarget = targetGroupGo.transform;
            vcam.Lens.FieldOfView = 35f;

            // Add & Configure CinemachineFollow with WorldSpace BindingMode and Integer Offsets
            var follow = GetOrAddComponent<CinemachineFollow>(vcamGo);
            follow.TrackerSettings.BindingMode = Unity.Cinemachine.TargetTracking.BindingMode.WorldSpace;
            follow.TrackerSettings.PositionDamping = new Vector3(0.2f, 0.2f, 0.2f);
            follow.FollowOffset = isometricOffset;

            // 4. Setup GameManager
            GameObject gameManagerGo = GetOrCreateGameObject("GameManager");
            LocalGameManager localGameManager = GetOrAddComponent<LocalGameManager>(gameManagerGo);

            // Serialized properties for LocalGameManager
            var serializedLgm = new SerializedObject(localGameManager);
            var playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            serializedLgm.FindProperty("playerCharacterPrefab").objectReferenceValue = playerPrefab;
            serializedLgm.FindProperty("spawnPointP1").objectReferenceValue = spawnP1;
            serializedLgm.FindProperty("spawnPointP2").objectReferenceValue = spawnP2;
            serializedLgm.FindProperty("roundsToWin").intValue = 2;
            serializedLgm.FindProperty("autoSpawnOnStart").boolValue = true;
            serializedLgm.ApplyModifiedProperties();

            // Setup VFXCueManager
            VFXCueManager vfxManager = GetOrAddComponent<VFXCueManager>(gameManagerGo);
            var serializedVfx = new SerializedObject(vfxManager);
            var cleaveVfx = AssetDatabase.LoadAssetAtPath<GameObject>(CleaveVfxPath);
            var aoeVfx = AssetDatabase.LoadAssetAtPath<GameObject>(AoeVfxPath);
            var hitVfx = AssetDatabase.LoadAssetAtPath<GameObject>(HitVfxPath);
            var defeatVfx = AssetDatabase.LoadAssetAtPath<GameObject>(DefeatVfxPath);
            SetSerializedObjectRef(serializedVfx, "cleaveSlashVfxPrefab", cleaveVfx);
            SetSerializedVector3(serializedVfx, "cleaveSlashOffset", new Vector3(0f, 1.0f, 0f));
            SetSerializedFloat(serializedVfx, "cleaveSlashLifetime", 0.6f);
            SetSerializedObjectRef(serializedVfx, "aoeBurstVfxPrefab", aoeVfx);
            SetSerializedVector3(serializedVfx, "aoeBurstOffset", new Vector3(0f, 0.2f, 0f));
            SetSerializedFloat(serializedVfx, "aoeBurstLifetime", 1.0f);
            SetSerializedObjectRef(serializedVfx, "hitImpactVfxPrefab", hitVfx);
            SetSerializedVector3(serializedVfx, "hitImpactOffset", new Vector3(0f, 1.0f, 0f));
            SetSerializedFloat(serializedVfx, "hitImpactLifetime", 0.5f);
            SetSerializedObjectRef(serializedVfx, "defeatBurstVfxPrefab", defeatVfx);
            SetSerializedVector3(serializedVfx, "defeatBurstOffset", new Vector3(0f, 1.0f, 0f));
            SetSerializedFloat(serializedVfx, "defeatBurstLifetime", 1.2f);
            SetSerializedFloat(serializedVfx, "defaultVfxLifetime", 0.8f);
            serializedVfx.ApplyModifiedProperties();

            // 5. Setup UI Canvas & EventSystem
            EnsureEventSystem();
            SetupHUDCanvas();

            // 6. Group root objects by system type (matches lab_00-UMPrototype standard)
            GroupHierarchy();

            // Save Scene
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            if (showDialog)
            {
                EditorUtility.DisplayDialog(
                    "Setup Complete",
                    $"Successfully assembled Arena scene:\n{ScenePath}",
                    "OK"
                );
            }
            Debug.Log($"<color=green>[Laboratory]</color> Successfully configured Arena scene <b>{ScenePath}</b>");
        }

        // =====================================================================
        //  HIERARCHY GROUPING (มาตรฐานเดียวกับ lab_00-UMPrototype)
        // =====================================================================

        // เรียงจากส่วนที่เป็นพื้นฐานร่วมกันไปหาส่วนเฉพาะโหมด — Lab นี้ไม่มี Network จึงไม่สร้างตัวคั่น Network
        private static readonly string[] GroupNames =
        {
            "=== Environment ===", "=== Lighting ===", "=== UI ===", "=== Camera ===", "=== Gameplay ===", "=== Network ==="
        };

        [MenuItem("Laboratory/Step 6.5 - Group Hierarchy", false, 6)]
        public static void GroupHierarchyMenu()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            GroupHierarchy();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"<color=green>[Laboratory]</color> Hierarchy grouped in <b>{ScenePath}</b>");
        }

        /// <summary>
        /// จัดลำดับวัตถุรากของฉากตามชนิดระบบ โดยคั่นด้วยวัตถุว่าง "=== ชื่อกลุ่ม ===" (ไม่ย้ายเป็น Child)
        /// ตัวคั่นติดแท็ก EditorOnly จึงไม่ถูกรวมใน Build และกลุ่มที่ไม่มีสมาชิกจะไม่มีตัวคั่น
        /// </summary>
        public static void GroupHierarchy()
        {
            var separators = new System.Collections.Generic.Dictionary<string, GameObject>();
            var members = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<GameObject>>();
            foreach (var name in GroupNames)
            {
                var go = GameObject.Find(name);
                if (go == null) go = new GameObject(name);
                go.tag = "EditorOnly";
                go.transform.SetParent(null);
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                separators[name] = go;
                members[name] = new System.Collections.Generic.List<GameObject>();
            }

            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            foreach (var root in scene.GetRootGameObjects())
            {
                if (System.Array.IndexOf(GroupNames, root.name) >= 0) continue;
                members[ClassifyRoot(root)].Add(root);
            }

            int index = 0;
            foreach (var name in GroupNames)
            {
                if (members[name].Count == 0)
                {
                    Object.DestroyImmediate(separators[name]);
                    continue;
                }

                separators[name].transform.SetSiblingIndex(index++);
                foreach (var member in members[name])
                {
                    member.transform.SetSiblingIndex(index++);
                }
            }
        }

        private static string ClassifyRoot(GameObject root)
        {
            switch (root.name)
            {
                case "GameManager":
                case "SpawnPoint_P1":
                case "SpawnPoint_P2": return "=== Gameplay ===";
                case "Main Camera":
                case "MainCamera":
                case "Cinemachine_TargetGroup":
                case "CinemachineCamera_Isometric": return "=== Camera ===";
                case "HUD_Canvas":
                case "EventSystem": return "=== UI ===";
            }

            if (root.name.StartsWith("UI_") || root.GetComponentInChildren<EventSystem>(true) != null
                || root.GetComponentInChildren<Canvas>(true) != null) return "=== UI ===";

            if (root.GetComponentInChildren<Camera>(true) != null || root.GetComponentInChildren<CinemachineBrain>(true) != null
                || root.GetComponentInChildren<CinemachineCamera>(true) != null) return "=== Camera ===";

            if (root.GetComponentInChildren<Light>(true) != null
                || root.GetComponentInChildren<LightProbeGroup>(true) != null
                || root.GetComponentInChildren<ReflectionProbe>(true) != null
                || root.GetComponentInChildren<UnityEngine.Rendering.Volume>(true) != null) return "=== Lighting ===";

            return "=== Environment ===";
        }

        private static T GetOrAddComponent<T>(GameObject go) where T : Component
        {
            if (go.TryGetComponent<T>(out var comp))
            {
                return comp;
            }
            return go.AddComponent<T>();
        }

        private static void SetSerializedObjectRef(SerializedObject so, string propName, Object value)
        {
            var prop = so.FindProperty(propName);
            if (prop != null) prop.objectReferenceValue = value;
        }

        private static void SetSerializedVector3(SerializedObject so, string propName, Vector3 value)
        {
            var prop = so.FindProperty(propName);
            if (prop != null) prop.vector3Value = value;
        }

        private static void SetSerializedFloat(SerializedObject so, string propName, float value)
        {
            var prop = so.FindProperty(propName);
            if (prop != null) prop.floatValue = value;
        }

        private static GameObject GetOrCreateGameObject(string name)
        {
            var go = GameObject.Find(name);
            if (go == null)
            {
                go = new GameObject(name);
            }
            return go;
        }

        private static void EnsureEventSystem()
        {
            if (Object.FindFirstObjectByType<EventSystem>() == null)
            {
                var eventSystemGo = new GameObject("EventSystem");
                eventSystemGo.AddComponent<EventSystem>();
                eventSystemGo.AddComponent<StandaloneInputModule>();
            }
        }

        [MenuItem("Laboratory/Step 6.4 - Setup HUD Canvas", false, 5)]
        public static void SetupHUDOnlyMenu()
        {
            bool confirmed = EditorUtility.DisplayDialog(
                "Setup HUD Canvas (Step 6.4)",
                "Configure HUD & UI Presentation (HUD_Canvas):\n\n" +
                "1. Ensure EventSystem exists in scene\n" +
                "2. Create HUD_Canvas (Screen Space - Overlay, 1920x1080 Scaler)\n" +
                "3. Create Dual-Bar Slots for P1 & P2 (Health 22px + Stamina 10px)\n" +
                "4. Attach & bind PlayerHUDView with Slot References\n" +
                "5. Create MatchResultPanel & attach MatchResultView\n\n" +
                "Target: " + ScenePath + "\n\n" +
                "Proceed?",
                "OK",
                "Cancel"
            );

            if (!confirmed)
            {
                Debug.Log("[SetupArenaScene] HUD setup cancelled.");
                return;
            }

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            // 1. Ensure EventSystem
            EnsureEventSystem();

            // 2-5. Setup HUD Canvas, Slots, PlayerHUDView, and MatchResultView
            SetupHUDCanvas();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            EditorUtility.DisplayDialog(
                "HUD Setup Complete",
                "Successfully configured HUD_Canvas (5 Steps Completed):\n\n" +
                "• 1. EventSystem verified\n" +
                "• 2. HUD_Canvas (1920x1080 Overlay)\n" +
                "• 3. Dual-Bar Slots (Health & Stamina)\n" +
                "• 4. PlayerHUDView configured\n" +
                "• 5. MatchResultView & Panel created\n\n" +
                "Scene: " + ScenePath,
                "OK"
            );
            Debug.Log($"<color=green>[Laboratory]</color> Successfully configured HUD_Canvas in <b>{ScenePath}</b>");
        }

        private static void SetupHUDCanvas()
        {
            GameObject canvasGo = GetOrCreateGameObject("HUD_Canvas");
            Canvas canvas = GetOrAddComponent<Canvas>(canvasGo);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            CanvasScaler scaler = GetOrAddComponent<CanvasScaler>(canvasGo);
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);

            GetOrAddComponent<GraphicRaycaster>(canvasGo);

            // Create P1 HUD Slot (Top Left)
            var p1Slot = CreateHealthBarSlot(canvasGo.transform, "HUD_Slot_P1", new Vector2(30, -30), new Vector2(0, 1), new Vector2(0, 1), "P1 (Blue)");
            
            // Create P2 HUD Slot (Top Right)
            var p2Slot = CreateHealthBarSlot(canvasGo.transform, "HUD_Slot_P2", new Vector2(-30, -30), new Vector2(1, 1), new Vector2(1, 1), "P2 (Red)");

            // Attach PlayerHUDView
            PlayerHUDView hudView = GetOrAddComponent<PlayerHUDView>(canvasGo);
            var serializedHud = new SerializedObject(hudView);
            var slotsProp = serializedHud.FindProperty("playerSlots");
            slotsProp.arraySize = 2;

            // Slot 0 (P1)
            SetSlotProperties(slotsProp.GetArrayElementAtIndex(0), p1Slot);
            // Slot 1 (P2)
            SetSlotProperties(slotsProp.GetArrayElementAtIndex(1), p2Slot);
            serializedHud.ApplyModifiedProperties();

            // Create Match Result Panel
            var resultPanelGo = CreateMatchResultPanel(canvasGo.transform);
            MatchResultView resultView = GetOrAddComponent<MatchResultView>(canvasGo);

            var serializedResult = new SerializedObject(resultView);
            serializedResult.FindProperty("resultPanel").objectReferenceValue = resultPanelGo;
            serializedResult.FindProperty("winnerTitleText").objectReferenceValue = resultPanelGo.transform.Find("TitleText")?.GetComponent<Text>();
            serializedResult.FindProperty("subSubtitleText").objectReferenceValue = resultPanelGo.transform.Find("SubtitleText")?.GetComponent<Text>();
            serializedResult.FindProperty("restartButton").objectReferenceValue = resultPanelGo.transform.Find("RestartButton")?.GetComponent<Button>();
            serializedResult.ApplyModifiedProperties();
        }

        private struct HUDSlotRefs
        {
            public GameObject root;
            public Slider healthSlider;
            public Image healthFill;
            public Slider staminaSlider;
            public Image staminaFill;
            public Text label;
        }

        private static HUDSlotRefs CreateHealthBarSlot(Transform parent, string name, Vector2 anchoredPos, Vector2 anchorMin, Vector2 anchorMax, string defaultLabel)
        {
            Transform existing = parent.Find(name);
            GameObject slotGo = existing != null ? existing.gameObject : new GameObject(name);
            slotGo.transform.SetParent(parent, false);

            // Clean up legacy components
            var legacySlider = slotGo.GetComponent<Slider>();
            if (legacySlider != null) Object.DestroyImmediate(legacySlider);
            Transform legacyBg = slotGo.transform.Find("Background");
            if (legacyBg != null) Object.DestroyImmediate(legacyBg.gameObject);
            Transform legacyFill = slotGo.transform.Find("Fill");
            if (legacyFill != null) Object.DestroyImmediate(legacyFill.gameObject);

            var rect = GetOrAddComponent<RectTransform>(slotGo);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = anchorMin;
            rect.anchoredPosition = anchoredPos;
            rect.sizeDelta = new Vector2(320, 68);

            // Label (Header)
            Transform labelTrans = slotGo.transform.Find("Label");
            GameObject labelGo = labelTrans != null ? labelTrans.gameObject : new GameObject("Label");
            labelGo.transform.SetParent(slotGo.transform, false);
            var labelRect = GetOrAddComponent<RectTransform>(labelGo);
            labelRect.anchorMin = new Vector2(0f, 1f);
            labelRect.anchorMax = new Vector2(1f, 1f);
            labelRect.pivot = new Vector2(0.5f, 1f);
            labelRect.anchoredPosition = Vector2.zero;
            labelRect.sizeDelta = new Vector2(0f, 22);
            var text = GetOrAddComponent<Text>(labelGo);
            text.text = defaultLabel;
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 20;
            text.fontStyle = FontStyle.Bold;
            text.color = Color.white;

            // 1. Health Bar (Top Separate Bar, Height: 22px, Green)
            var (hSlider, hFill) = CreateBarElement(slotGo.transform, "HealthBar", new Vector2(0f, -26f), 22f, new Color(0.2f, 0.8f, 0.3f));

            // 2. Stamina Bar (Bottom Separate Bar, Height: 10px, Yellow)
            var (sSlider, sFill) = CreateBarElement(slotGo.transform, "StaminaBar", new Vector2(0f, -54f), 10f, new Color(1.0f, 0.85f, 0.1f));

            return new HUDSlotRefs
            {
                root = slotGo,
                healthSlider = hSlider,
                healthFill = hFill,
                staminaSlider = sSlider,
                staminaFill = sFill,
                label = text
            };
        }

        private static (Slider slider, Image fill) CreateBarElement(Transform parent, string name, Vector2 anchoredPos, float height, Color fillColor)
        {
            Transform existing = parent.Find(name);
            GameObject barGo = existing != null ? existing.gameObject : new GameObject(name);
            barGo.transform.SetParent(parent, false);

            var rect = GetOrAddComponent<RectTransform>(barGo);
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = anchoredPos;
            rect.sizeDelta = new Vector2(0f, height);

            var slider = GetOrAddComponent<Slider>(barGo);
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = 1f;

            // Background Track
            Transform bgTrans = barGo.transform.Find("Background");
            GameObject bgGo = bgTrans != null ? bgTrans.gameObject : new GameObject("Background");
            bgGo.transform.SetParent(barGo.transform, false);
            var bgRect = GetOrAddComponent<RectTransform>(bgGo);
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.sizeDelta = Vector2.zero;
            var bgImage = GetOrAddComponent<Image>(bgGo);
            bgImage.color = new Color(0.08f, 0.08f, 0.12f, 0.9f);

            // Fill Area
            Transform fillTrans = barGo.transform.Find("Fill");
            GameObject fillGo = fillTrans != null ? fillTrans.gameObject : new GameObject("Fill");
            fillGo.transform.SetParent(barGo.transform, false);
            var fillRect = GetOrAddComponent<RectTransform>(fillGo);
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.sizeDelta = Vector2.zero;
            var fillImage = GetOrAddComponent<Image>(fillGo);
            fillImage.color = fillColor;
            slider.targetGraphic = fillImage;
            slider.fillRect = fillRect;

            return (slider, fillImage);
        }

        private static void SetSlotProperties(SerializedProperty slotProp, HUDSlotRefs refs)
        {
            slotProp.FindPropertyRelative("rootContainer").objectReferenceValue = refs.root;
            slotProp.FindPropertyRelative("healthSlider").objectReferenceValue = refs.healthSlider;
            slotProp.FindPropertyRelative("healthFillImage").objectReferenceValue = refs.healthFill;
            slotProp.FindPropertyRelative("staminaSlider").objectReferenceValue = refs.staminaSlider;
            slotProp.FindPropertyRelative("staminaFillImage").objectReferenceValue = refs.staminaFill;
            slotProp.FindPropertyRelative("playerNameText").objectReferenceValue = refs.label;
        }

        private static GameObject CreateMatchResultPanel(Transform parent)
        {
            Transform existing = parent.Find("MatchResultPanel");
            GameObject panelGo = existing != null ? existing.gameObject : new GameObject("MatchResultPanel");
            panelGo.transform.SetParent(parent, false);

            var rect = GetOrAddComponent<RectTransform>(panelGo);
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(600, 300);

            var bgImage = GetOrAddComponent<Image>(panelGo);
            bgImage.color = new Color(0.05f, 0.05f, 0.08f, 0.95f);

            // Title Text
            Transform titleTrans = panelGo.transform.Find("TitleText");
            GameObject titleGo = titleTrans != null ? titleTrans.gameObject : new GameObject("TitleText");
            titleGo.transform.SetParent(panelGo.transform, false);
            var titleRect = GetOrAddComponent<RectTransform>(titleGo);
            titleRect.anchoredPosition = new Vector2(0, 60);
            titleRect.sizeDelta = new Vector2(560, 60);
            var titleText = GetOrAddComponent<Text>(titleGo);
            titleText.text = "VICTORY!";
            titleText.alignment = TextAnchor.MiddleCenter;
            titleText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            titleText.fontSize = 32;
            titleText.fontStyle = FontStyle.Bold;
            titleText.color = new Color(1f, 0.85f, 0.2f);

            // Subtitle Text
            Transform subTrans = panelGo.transform.Find("SubtitleText");
            GameObject subGo = subTrans != null ? subTrans.gameObject : new GameObject("SubtitleText");
            subGo.transform.SetParent(panelGo.transform, false);
            var subRect = GetOrAddComponent<RectTransform>(subGo);
            subRect.anchoredPosition = new Vector2(0, 0);
            subRect.sizeDelta = new Vector2(560, 40);
            var subText = GetOrAddComponent<Text>(subGo);
            subText.text = "Prepare for next round...";
            subText.alignment = TextAnchor.MiddleCenter;
            subText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            subText.fontSize = 20;
            subText.color = Color.white;

            // Restart Button
            Transform btnTrans = panelGo.transform.Find("RestartButton");
            GameObject btnGo = btnTrans != null ? btnTrans.gameObject : new GameObject("RestartButton");
            btnGo.transform.SetParent(panelGo.transform, false);
            var btnRect = GetOrAddComponent<RectTransform>(btnGo);
            btnRect.anchoredPosition = new Vector2(0, -70);
            btnRect.sizeDelta = new Vector2(220, 50);
            var btnImage = GetOrAddComponent<Image>(btnGo);
            btnImage.color = new Color(0.2f, 0.5f, 0.9f);
            var btn = GetOrAddComponent<Button>(btnGo);

            // Button Label
            Transform btnTextTrans = btnGo.transform.Find("Text");
            GameObject btnTextGo = btnTextTrans != null ? btnTextTrans.gameObject : new GameObject("Text");
            btnTextGo.transform.SetParent(btnGo.transform, false);
            var btnTextRect = GetOrAddComponent<RectTransform>(btnTextGo);
            btnTextRect.anchorMin = Vector2.zero;
            btnTextRect.anchorMax = Vector2.one;
            btnTextRect.sizeDelta = Vector2.zero;
            var btnText = GetOrAddComponent<Text>(btnTextGo);
            btnText.text = "RESTART MATCH";
            btnText.alignment = TextAnchor.MiddleCenter;
            btnText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            btnText.fontSize = 18;
            btnText.fontStyle = FontStyle.Bold;
            btnText.color = Color.white;

            panelGo.SetActive(false);
            return panelGo;
        }
    }
}
#endif
