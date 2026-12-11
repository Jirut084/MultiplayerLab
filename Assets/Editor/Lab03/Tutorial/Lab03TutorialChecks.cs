using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace DG333.Tools.Tutorial
{
    internal enum CheckStatus { Pass, Fail, Unknown }

    internal readonly struct CheckResult
    {
        public readonly CheckStatus Status;
        public readonly string Detail;

        private CheckResult(CheckStatus status, string detail)
        {
            Status = status;
            Detail = detail;
        }

        public static CheckResult Pass(string detail = null) => new CheckResult(CheckStatus.Pass, detail);
        public static CheckResult Fail(string detail) => new CheckResult(CheckStatus.Fail, detail);
        public static CheckResult Unknown(string detail) => new CheckResult(CheckStatus.Unknown, detail);
    }

    /// <summary>
    /// ตัวตรวจความคืบหน้าของ Lab 03 — ไม่อ้างอิง Mirror หรือสคริปต์ Networking ตรง ๆ
    /// (ใช้ Reflection และชื่อ Component) เพื่อให้ Editor compile ได้ตั้งแต่ starter ยังไม่มีคลาสเหล่านั้น
    /// </summary>
    internal static class Lab03Checks
    {
        public const string ArenaScenePath = "Assets/01_Laboratory/Scenes/02-UM-Arena-Online.unity";
        public const string LocalScenePath = "Assets/01_Laboratory/Scenes/01-UM-Arena-Local.unity";
        public const string NetworkingDir = "Assets/01_Laboratory/Scripts/Networking";
        public const string PlayerPrefabPath = "Assets/01_Laboratory/Prefabs/Characters/UM_Player.prefab";
        public const string BulletPrefabPath = "Assets/01_Laboratory/Prefabs/Projectiles/UM_Bullet.prefab";
        public const string NetworkRootName = "=== Network ===";
        public const string Namespace = "DG333.Networking";

        private static PackageInfo[] _packages;

        public static void ClearCache() => _packages = null;

        // ---------------- Packages / compile ----------------

        public static PackageInfo FindPackage(string id)
        {
            _packages ??= PackageInfo.GetAllRegisteredPackages();
            foreach (var p in _packages)
            {
                if (p.name == id) return p;
            }
            return null;
        }

        public static CheckResult Compiles()
        {
            if (EditorApplication.isCompiling) return CheckResult.Unknown("กำลัง Compile อยู่ รอสักครู่");
            return EditorUtility.scriptCompilationFailed
                ? CheckResult.Fail("Console ยังมี Compile Error — แก้ให้หมดก่อนไปขั้นถัดไป")
                : CheckResult.Pass();
        }

        // ---------------- Types / scripts ----------------

        public static Type FindType(string simpleName)
        {
            string full = $"{Namespace}.{simpleName}";
            foreach (var asm in UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies())
            {
                var t = asm.GetType(full, false);
                if (t != null) return t;
            }
            return null;
        }

        /// <summary>ตรวจว่าทุกคลาสที่ระบุถูก compile แล้ว (หลังคัดลอกสคริปต์)</summary>
        public static CheckResult TypesExist(params string[] simpleNames)
        {
            var missing = new List<string>();
            foreach (var n in simpleNames)
            {
                if (FindType(n) == null) missing.Add(n);
            }

            if (missing.Count == 0) return CheckResult.Pass();
            if (EditorUtility.scriptCompilationFailed)
            {
                return CheckResult.Fail("ยังไม่พบ: " + string.Join(", ", missing) + " (มี Compile Error อยู่ — แก้ก่อน)");
            }
            return CheckResult.Fail("ยังไม่พบ: " + string.Join(", ", missing));
        }

        public static CheckResult DeclaredMethod(string typeName, string method, bool isPublic, bool isStatic)
        {
            var t = FindType(typeName);
            if (t == null) return CheckResult.Fail($"ยังไม่พบคลาส {typeName}");

            var flags = BindingFlags.DeclaredOnly
                        | (isPublic ? BindingFlags.Public : BindingFlags.NonPublic)
                        | (isStatic ? BindingFlags.Static : BindingFlags.Instance);
            return t.GetMethod(method, flags) != null
                ? CheckResult.Pass()
                : CheckResult.Fail($"{typeName} ยังไม่มีเมธอด {method}()");
        }

        public static CheckResult DeclaredField(string typeName, string field)
        {
            var t = FindType(typeName);
            if (t == null) return CheckResult.Fail($"ยังไม่พบคลาส {typeName}");

            const BindingFlags flags = BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            return t.GetField(field, flags) != null
                ? CheckResult.Pass()
                : CheckResult.Fail($"{typeName} ยังไม่มี field {field}");
        }

        // ---------------- Scene helpers ----------------

        public static bool ArenaOpen => SceneManager.GetActiveScene().path == ArenaScenePath;

        public static GameObject FindInScene(string objectName)
        {
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == objectName) return t.gameObject;
                }
            }
            return null;
        }

        public static Component GetByTypeName(GameObject go, string typeName)
        {
            if (go == null) return null;
            foreach (var c in go.GetComponents<Component>())
            {
                if (c != null && c.GetType().Name == typeName) return c;
            }
            return null;
        }

        public static string MissingComponents(GameObject go, params string[] typeNames)
        {
            var missing = new List<string>();
            foreach (var n in typeNames)
            {
                if (GetByTypeName(go, n) == null) missing.Add(n);
            }
            return string.Join(", ", missing);
        }

        /// <summary>คืน Fail/Unknown ถ้าฉาก Online ไม่ได้เปิดอยู่ มิฉะนั้นคืน null</summary>
        public static CheckResult? RequireArena()
        {
            if (!File.Exists(ArenaScenePath)) return CheckResult.Fail("ไม่พบฉาก 02-UM-Arena-Online");
            if (!ArenaOpen) return CheckResult.Unknown("เปิดฉาก 02-UM-Arena-Online ก่อน (กดปุ่มด้านล่าง)");
            return null;
        }

        /// <summary>ตรวจว่า property ที่เป็น Object Reference ถูกผูกแล้ว (null = ตรวจไม่ได้เพราะไม่มี field นั้น)</summary>
        public static bool? IsReferenceAssigned(Component c, string propertyName)
        {
            using var so = new SerializedObject(c);
            var prop = so.FindProperty(propertyName);
            if (prop == null || prop.propertyType != SerializedPropertyType.ObjectReference) return null;
            return prop.objectReferenceValue != null;
        }

        public static SerializedObject Serialize(Component c) => new SerializedObject(c);

        // ---------------- Step-specific checks ----------------

        public static CheckResult MirrorInstalled()
        {
            var info = FindPackage("com.mirrornetworking.mirror");
            if (info == null) return CheckResult.Fail("ยังไม่ได้ติดตั้ง Mirror (com.mirrornetworking.mirror)");
            return info.version == "96.6.4"
                ? CheckResult.Pass($"Mirror v{info.version}")
                : CheckResult.Pass($"Mirror v{info.version} (ใบงานทดสอบกับ 96.6.4)");
        }

        public static CheckResult MpmInstalled()
        {
            var info = FindPackage("com.unity.multiplayer.playmode");
            return info == null
                ? CheckResult.Fail("ยังไม่ได้ติดตั้ง — ไม่บังคับ ใช้ Standalone Build สองหน้าต่างแทนได้")
                : CheckResult.Pass($"MPM v{info.version}");
        }

        public static CheckResult ArenaSceneReady()
        {
            if (!File.Exists(ArenaScenePath)) return CheckResult.Fail("ไม่พบ 02-UM-Arena-Online.unity");
            return ArenaOpen
                ? CheckResult.Pass()
                : CheckResult.Unknown("ฉากนี้ยังไม่ได้เปิดอยู่ (ขั้นตอนต่อไปที่ตรวจในฉากต้องเปิดไว้)");
        }

        public static CheckResult Lab02BaseReady()
        {
            var types = TypesExist("UM_NetworkManager", "UM_ConnectionProvider", "UM_ConnectionUI", "UM_PlayerNetworkController");
            if (types.Status != CheckStatus.Pass) return CheckResult.Fail(types.Detail + " — ทำ Lab 02 ให้เสร็จก่อน หรือใช้โปรเจกต์ starter ของ Lab 03");

            if (AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath) == null) return CheckResult.Fail("ไม่พบ UM_Player.prefab");
            if (AssetDatabase.LoadAssetAtPath<GameObject>(BulletPrefabPath) == null)
            {
                return CheckResult.Fail("ไม่พบ UM_Bullet.prefab — Import DG333_Lab03_Starter.unitypackage");
            }
            return CheckResult.Pass();
        }

        public static CheckResult BulletPrefabSetup()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BulletPrefabPath);
            if (prefab == null) return CheckResult.Fail("ไม่พบ UM_Bullet.prefab");

            string missing = MissingComponents(prefab, "NetworkIdentity", "NetworkTransformReliable", "UM_NetworkProjectile");
            if (missing.Length > 0) return CheckResult.Fail("Prefab ยังขาด Component: " + missing);

            var problems = new List<string>();

            using (var so = Serialize(GetByTypeName(prefab, "NetworkTransformReliable")))
            {
                var dir = so.FindProperty("syncDirection");
                // SyncDirection: 0 = ServerToClient, 1 = ClientToServer
                if (dir != null && dir.propertyType == SerializedPropertyType.Enum && dir.enumValueIndex != 0)
                {
                    problems.Add("NetworkTransformReliable: Sync Direction ต้องเป็น Server To Client (Server เป็นเจ้าของกระสุน)");
                }
            }

            var col = prefab.GetComponent<Collider>();
            if (col == null) problems.Add("ไม่พบ Collider");
            else if (!col.isTrigger) problems.Add("Collider ต้องติ๊ก Is Trigger");

            var rb = prefab.GetComponent<Rigidbody>();
            if (rb != null && !rb.isKinematic) problems.Add("Rigidbody ต้องติ๊ก Is Kinematic (Server เลื่อนตำแหน่งเองใน Update)");

            return problems.Count == 0 ? CheckResult.Pass() : CheckResult.Fail(string.Join("\n", problems));
        }

        public static CheckResult BulletRegistered()
        {
            var gate = RequireArena();
            if (gate.HasValue) return gate.Value;

            var manager = GetByTypeName(FindInScene("NetworkManager"), "UM_NetworkManager");
            if (manager == null) return CheckResult.Fail("ไม่พบ UM_NetworkManager บนวัตถุ NetworkManager ในฉาก");

            using var so = Serialize(manager);
            var list = so.FindProperty("spawnPrefabs");
            if (list == null || !list.isArray) return CheckResult.Unknown("ตรวจ Registered Spawnable Prefabs ไม่ได้");

            for (int i = 0; i < list.arraySize; i++)
            {
                var item = list.GetArrayElementAtIndex(i).objectReferenceValue;
                if (item != null && AssetDatabase.GetAssetPath(item) == BulletPrefabPath) return CheckResult.Pass();
            }
            return CheckResult.Fail("Registered Spawnable Prefabs ยังไม่มี UM_Bullet");
        }

        public static CheckResult PlayerSpawnerSetup()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            if (prefab == null) return CheckResult.Fail("ไม่พบ UM_Player.prefab");

            var spawner = GetByTypeName(prefab, "UM_PlayerProjectileSpawner");
            if (spawner == null) return CheckResult.Fail("UM_Player ยังไม่มี Component UM_PlayerProjectileSpawner");

            using var so = Serialize(spawner);
            var proj = so.FindProperty("_projectilePrefab");
            if (proj == null) return CheckResult.Unknown("ไม่พบช่อง Projectile Prefab");
            if (proj.objectReferenceValue == null) return CheckResult.Fail("ช่อง Projectile Prefab ยังว่าง (ลาก UM_Bullet ใส่)");
            return AssetDatabase.GetAssetPath(proj.objectReferenceValue) == BulletPrefabPath
                ? CheckResult.Pass()
                : CheckResult.Fail("Projectile Prefab ต้องเป็น UM_Bullet");
        }

        public static CheckResult BulletVfxAssigned()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BulletPrefabPath);
            var projectile = GetByTypeName(prefab, "UM_NetworkProjectile");
            if (projectile == null) return CheckResult.Fail("UM_Bullet ยังไม่มี UM_NetworkProjectile (ทำ 1.2 ก่อน)");

            return IsReferenceAssigned(projectile, "_impactVfxPrefab") switch
            {
                true => CheckResult.Pass(),
                false => CheckResult.Fail("ช่อง Impact Vfx Prefab ยังว่าง (ลาก VFX_HitExplosion ใส่)"),
                null => CheckResult.Fail("UM_NetworkProjectile ยังไม่มี field _impactVfxPrefab (ทำ 3.1 ก่อน)"),
            };
        }
    }
}
