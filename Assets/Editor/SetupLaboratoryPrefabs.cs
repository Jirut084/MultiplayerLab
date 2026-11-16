#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace Laboratory.Editor
{
    /// <summary>
    /// Automation tool for Step 6.2: Setup VFX & Projectile Prefabs.
    /// Creates Prefab Variants for abilities, impacts, defeat burst, and magic projectile.
    /// </summary>
    public static class SetupLaboratoryPrefabs
    {
        private const string CleaveSourcePath = "Assets/Hovl Studio/Magic effects pack/Prefabs/Slash effects/Stone slash.prefab";
        private const string CleaveTargetPath = "Assets/01_Laboratory/Prefabs/VFX/VFX_CleaveSlash.prefab";

        private const string AoESourcePath = "Assets/Hovl Studio/Magic effects pack/Prefabs/AoE effects/Plexus AoE.prefab";
        private const string AoETargetPath = "Assets/01_Laboratory/Prefabs/VFX/VFX_AoEBurst.prefab";

        private const string ExplosionSourcePath = "Assets/Hovl Studio/Magic effects pack/Prefabs/Hits and explosions/Electro hit.prefab";
        private const string ExplosionTargetPath = "Assets/01_Laboratory/Prefabs/VFX/VFX_HitExplosion.prefab";

        private const string DefeatSourcePath = "Assets/Hovl Studio/Magic effects pack/Prefabs/Hits and explosions/Electro hit.prefab";
        private const string DefeatTargetPath = "Assets/01_Laboratory/Prefabs/VFX/VFX_DefeatBurst.prefab";

        private const string ProjectileSourcePath = "Assets/Hovl Studio/Magic effects pack/Prefabs/Environment/Crystal effect red.prefab";
        private const string ProjectileTargetPath = "Assets/01_Laboratory/Prefabs/Projectiles/Magic_Projectile.prefab";

        [MenuItem("Laboratory/Step 6.2 - Setup VFX & Projectiles", false, 2)]
        public static void ConfigureVfxAndProjectiles()
        {
            bool confirmed = EditorUtility.DisplayDialog(
                "Setup VFX & Projectiles (Step 6.2)",
                "Generate VFX & Projectile Prefab Variants:\n\n" +
                "1. VFX_CleaveSlash (Scale: 0.7)\n" +
                "2. VFX_AoEBurst (AoE Shockwave)\n" +
                "3. VFX_HitExplosion (Impact / Hit)\n" +
                "4. VFX_DefeatBurst (Player Defeat)\n" +
                "5. Magic_Projectile (SphereCollider r=0.35, Trigger=True)\n\n" +
                "Target: Assets/01_Laboratory/Prefabs/\n\n" +
                "Proceed?",
                "OK",
                "Cancel"
            );

            if (!confirmed)
            {
                Debug.Log("[SetupLaboratoryPrefabs] Operation cancelled.");
                return;
            }

            // Ensure destination folders exist
            EnsureDirectoryExists("Assets/01_Laboratory/Prefabs/VFX");
            EnsureDirectoryExists("Assets/01_Laboratory/Prefabs/Projectiles");

            // 1. Setup Cleave Slash VFX Prefab (Scaled to 0.7)
            SetupVfxVariant(CleaveSourcePath, CleaveTargetPath, new Vector3(0.7f, 0.7f, 0.7f));

            // 2. Setup AoE Burst VFX Prefab
            SetupVfxVariant(AoESourcePath, AoETargetPath);

            // 3. Setup Hit Explosion VFX Prefab
            SetupVfxVariant(ExplosionSourcePath, ExplosionTargetPath);

            // 4. Setup Defeat Burst VFX Prefab
            SetupVfxVariant(DefeatSourcePath, DefeatTargetPath);

            // 5. Setup Magic Projectile Prefab with SphereCollider
            SetupProjectilePrefab(ProjectileSourcePath, ProjectileTargetPath);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            EditorUtility.DisplayDialog(
                "Setup Complete",
                "VFX & Projectile Prefabs successfully created:\n\n" +
                "• VFX_CleaveSlash.prefab (Scale: 0.7)\n" +
                "• VFX_AoEBurst.prefab\n" +
                "• VFX_HitExplosion.prefab\n" +
                "• VFX_DefeatBurst.prefab\n" +
                "• Magic_Projectile.prefab (SphereCollider r=0.35, Trigger=True)",
                "OK"
            );
            Debug.Log("<color=green>[Laboratory]</color> VFX and Projectile prefabs configured successfully.");
        }

        private static void EnsureDirectoryExists(string folderPath)
        {
            if (!AssetDatabase.IsValidFolder(folderPath))
            {
                string[] parts = folderPath.Split('/');
                string current = parts[0];
                for (int i = 1; i < parts.Length; i++)
                {
                    string next = current + "/" + parts[i];
                    if (!AssetDatabase.IsValidFolder(next))
                    {
                        AssetDatabase.CreateFolder(current, parts[i]);
                    }
                    current = next;
                }
            }
        }

        private static void SetupVfxVariant(string sourcePath, string targetPath, Vector3? scale = null)
        {
            var sourcePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
            if (sourcePrefab == null)
            {
                Debug.LogWarning($"[SetupLaboratoryPrefabs] Source prefab not found at: {sourcePath}");
                return;
            }

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(sourcePrefab);
            if (scale.HasValue)
            {
                instance.transform.localScale = scale.Value;
            }
            PrefabUtility.SaveAsPrefabAsset(instance, targetPath);
            Object.DestroyImmediate(instance);
        }

        private static void SetupProjectilePrefab(string sourcePath, string targetPath)
        {
            var sourcePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
            if (sourcePrefab == null)
            {
                Debug.LogWarning($"[SetupLaboratoryPrefabs] Source prefab not found at: {sourcePath}");
                return;
            }

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(sourcePrefab);
            
            // Ensure SphereCollider is configured for trigger collisions
            if (!instance.TryGetComponent<SphereCollider>(out var collider))
            {
                collider = instance.AddComponent<SphereCollider>();
            }

            collider.isTrigger = true;
            collider.radius = 0.35f;
            collider.center = new Vector3(0f, 0.35f, 0f);

            PrefabUtility.SaveAsPrefabAsset(instance, targetPath);
            Object.DestroyImmediate(instance);
        }
    }
}
#endif
