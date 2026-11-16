#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using StarterAssets;
using Laboratory.Core;
using Laboratory.Entities;
using Laboratory.InputDrivers;

namespace Laboratory.Editor
{
    /// <summary>
    /// Automation tool for Step 6.1: Setup Character Prefab.
    /// Configures StarterAssets, Entity domain components, visuals, and input drivers.
    /// </summary>
    public static class SetupPlayerCharacterPrefab
    {
        private const string PrefabPath = "Assets/01_Laboratory/Prefabs/Characters/Player_Character.prefab";

        [MenuItem("Laboratory/Step 6.1 - Setup Character Prefab", false, 1)]
        public static void ConfigurePrefab()
        {
            bool confirmed = EditorUtility.DisplayDialog(
                "Setup Character Prefab (Step 6.1)",
                "Configure Player_Character.prefab (4 Steps):\n\n" +
                "1. Load Player_Character.prefab into Prefab Mode\n" +
                "2. Configure Base StarterAssets (Unlock Cursor)\n" +
                "3. Attach & Configure Domain Components:\n" +
                "   • ThirdPersonController (Lock Camera Position = True)\n" +
                "   • PlayerEntity & LocalPlayerInputDriver\n" +
                "   • EntityHealth, EntityStamina & EntityCombat\n" +
                "   • EntityVisuals (Auto-bind Renderers)\n" +
                "4. Save and Apply Prefab Changes\n\n" +
                "Target: " + PrefabPath + "\n\n" +
                "Proceed?",
                "OK",
                "Cancel"
            );

            if (!confirmed)
            {
                Debug.Log("[SetupPlayerCharacterPrefab] Operation cancelled.");
                return;
            }

            GameObject prefabRoot = PrefabUtility.LoadPrefabContents(PrefabPath);
            if (prefabRoot == null)
            {
                EditorUtility.DisplayDialog("Error", $"Prefab not found at:\n{PrefabPath}", "OK");
                Debug.LogError($"[SetupPlayerCharacterPrefab] Failed to load prefab at {PrefabPath}");
                return;
            }

            bool modified = false;

            // Remove missing scripts
            int removedCount = GameObjectUtility.RemoveMonoBehavioursWithMissingScript(prefabRoot);
            if (removedCount > 0)
            {
                modified = true;
            }

            // 1. Configure StarterAssets ThirdPersonController
            if (prefabRoot.TryGetComponent<ThirdPersonController>(out var tpc))
            {
                var serializedTpc = new SerializedObject(tpc);
                var lockCamProp = serializedTpc.FindProperty("LockCameraPosition");
                if (lockCamProp != null && !lockCamProp.boolValue)
                {
                    lockCamProp.boolValue = true;
                    serializedTpc.ApplyModifiedProperties();
                    modified = true;
                }
            }

            // 2. Configure StarterAssetsInputs
            if (prefabRoot.TryGetComponent<StarterAssetsInputs>(out var starterInputs))
            {
                if (starterInputs.cursorLocked || starterInputs.cursorInputForLook)
                {
                    starterInputs.cursorLocked = false;
                    starterInputs.cursorInputForLook = false;
                    modified = true;
                }
            }

            // 3. Remove deprecated EntityMotor if present
            var motors = prefabRoot.GetComponentsInChildren<MonoBehaviour>(true);
            foreach (var mb in motors)
            {
                if (mb != null && mb.GetType().Name == "EntityMotor")
                {
                    Object.DestroyImmediate(mb, true);
                    modified = true;
                }
            }

            // 4. Ensure PlayerEntity
            if (!prefabRoot.TryGetComponent<PlayerEntity>(out var playerEntity))
            {
                playerEntity = prefabRoot.AddComponent<PlayerEntity>();
                modified = true;
            }

            // 5. Ensure EntityHealth
            if (!prefabRoot.TryGetComponent<EntityHealth>(out var health))
            {
                health = prefabRoot.AddComponent<EntityHealth>();
                modified = true;
            }

            // 6. Ensure EntityStamina
            if (!prefabRoot.TryGetComponent<EntityStamina>(out var stamina))
            {
                stamina = prefabRoot.AddComponent<EntityStamina>();
                modified = true;
            }

            // 7. Ensure EntityCombat
            if (!prefabRoot.TryGetComponent<EntityCombat>(out var combat))
            {
                combat = prefabRoot.AddComponent<EntityCombat>();
                modified = true;
            }

            // 8. Ensure EntityVisuals and auto-bind renderers
            if (prefabRoot.TryGetComponent<EntityVisuals>(out var visuals))
            {
                var renderers = prefabRoot.GetComponentsInChildren<Renderer>(true);
                var serializedVisuals = new SerializedObject(visuals);
                var renderersProp = serializedVisuals.FindProperty("characterRenderers");

                if (renderersProp != null)
                {
                    renderersProp.arraySize = renderers.Length;
                    for (int i = 0; i < renderers.Length; i++)
                    {
                        renderersProp.GetArrayElementAtIndex(i).objectReferenceValue = renderers[i];
                    }
                    serializedVisuals.ApplyModifiedProperties();
                }
                modified = true;
            }
            else
            {
                visuals = prefabRoot.AddComponent<EntityVisuals>();
                var renderers = prefabRoot.GetComponentsInChildren<Renderer>(true);
                var serializedVisuals = new SerializedObject(visuals);
                var renderersProp = serializedVisuals.FindProperty("characterRenderers");
                if (renderersProp != null)
                {
                    renderersProp.arraySize = renderers.Length;
                    for (int i = 0; i < renderers.Length; i++)
                    {
                        renderersProp.GetArrayElementAtIndex(i).objectReferenceValue = renderers[i];
                    }
                    serializedVisuals.ApplyModifiedProperties();
                }
                modified = true;
            }

            // 9. Ensure LocalPlayerInputDriver
            if (!prefabRoot.TryGetComponent<LocalPlayerInputDriver>(out var driver))
            {
                driver = prefabRoot.AddComponent<LocalPlayerInputDriver>();
                modified = true;
            }

            if (modified)
            {
                PrefabUtility.SaveAsPrefabAsset(prefabRoot, PrefabPath);
                PrefabUtility.UnloadPrefabContents(prefabRoot);

                EditorUtility.DisplayDialog(
                    "Setup Complete",
                    "Successfully configured Character Prefab (4 Steps Completed):\n\n" +
                    "• 1. Prefab loaded into isolation mode\n" +
                    "• 2. Base StarterAssets configured (Cursor unlocked)\n" +
                    "• 3. Domain components attached & configured\n" +
                    "• 4. Prefab saved successfully\n\n" +
                    "Location: " + PrefabPath,
                    "OK"
                );
                Debug.Log($"<color=green>[Laboratory]</color> Successfully configured <b>{PrefabPath}</b>");
            }
            else
            {
                PrefabUtility.UnloadPrefabContents(prefabRoot);
                EditorUtility.DisplayDialog("Notice", "Prefab is already up to date.", "OK");
            }
        }
    }
}
#endif
