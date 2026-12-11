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
    /// ตัวตรวจความคืบหน้าของ Lab 08 — ไม่อ้างอิง Mirror หรือสคริปต์ Networking ตรง ๆ
    /// (ใช้ Reflection และชื่อ Component) เพื่อให้ Editor compile ได้ตั้งแต่ starter ยังไม่มีคลาสเหล่านั้น
    /// </summary>
    internal static class Lab08Checks
    {
        public const string ArenaScenePath = "Assets/01_Laboratory/Scenes/03-UM-BaseDefense.unity";
        public const string NetworkingDir = "Assets/01_Laboratory/Scripts/Networking";
        public const string ScriptsDir = "Assets/01_Laboratory/Scripts";
        public const string PlayerPrefabPath = "Assets/01_Laboratory/Prefabs/Characters/UM_Player.prefab";
        public const string BulletPrefabPath = "Assets/01_Laboratory/Prefabs/Projectiles/UM_Bullet.prefab";
        public const string GameManagerName = "GameManager";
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

        /// <summary>หาคลาสจากชื่อเต็ม (namespace.ชื่อ) ในทุก Assembly ที่โหลดอยู่</summary>
        public static Type FindTypeFull(string fullName)
        {
            foreach (var asm in UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies())
            {
                var t = asm.GetType(fullName, false);
                if (t != null) return t;
            }
            return null;
        }

        public static Type FindType(string simpleName) => FindTypeFull($"{Namespace}.{simpleName}");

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

        public static CheckResult DeclaredMethod(string typeName, string method, bool isPublic, bool isStatic) =>
            DeclaredMethodOn(FindType(typeName), typeName, method, isPublic, isStatic);

        public static CheckResult DeclaredMethodOn(Type t, string typeName, string method, bool isPublic, bool isStatic)
        {
            if (t == null) return CheckResult.Fail($"ยังไม่พบคลาส {typeName}");

            var flags = BindingFlags.DeclaredOnly
                        | (isPublic ? BindingFlags.Public : BindingFlags.NonPublic)
                        | (isStatic ? BindingFlags.Static : BindingFlags.Instance);
            foreach (var m in t.GetMethods(flags))
            {
                if (m.Name == method) return CheckResult.Pass();
            }
            return CheckResult.Fail($"{typeName} ยังไม่มีเมธอด {method}()");
        }

        public static CheckResult DeclaredField(string typeName, string field) =>
            DeclaredFieldOn(FindType(typeName), typeName, field);

        public static CheckResult DeclaredFieldOn(Type t, string typeName, string field)
        {
            if (t == null) return CheckResult.Fail($"ยังไม่พบคลาส {typeName}");

            const BindingFlags flags = BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            return t.GetField(field, flags) != null
                ? CheckResult.Pass()
                : CheckResult.Fail($"{typeName} ยังไม่มี {field}");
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
            if (!ArenaOpen) return CheckResult.Unknown("เปิดฉาก 03-UM-BaseDefense ก่อน (กดปุ่มด้านล่าง)");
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

        public const string EnemyFsmPrefabPath = "Assets/01_Laboratory/Prefabs/AI/UM_Enemy_FSM.prefab";
        public const string BasePrefabPath = "Assets/01_Laboratory/Prefabs/World/BaseObjective.prefab";

        /// <summary>ระบบของ Lab 07 ครบ (Game State + World Spawning)</summary>
        public static CheckResult Lab07BaseReady()
        {
            var types = TypesExist("UM_GameStateManager", "ServerWorldSpawner", "NetworkWorldEntity");
            if (types.Status != CheckStatus.Pass) return CheckResult.Fail(types.Detail + " — ทำ Lab 07 ให้เสร็จก่อน หรือใช้โปรเจกต์ starter ของ Lab 08");
            return CheckResult.Pass();
        }

        /// <summary>scaffold AI จาก starter: NavMeshSurface ที่มีข้อมูลในฉาก + Prefab บอท FSM ที่มีส่วน AI</summary>
        public static CheckResult AiScaffoldReady()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyFsmPrefabPath);
            if (prefab == null) return CheckResult.Fail("ไม่พบ Prefabs/AI/UM_Enemy_FSM.prefab — Import starter package ของ Lab 08 ใหม่");
            string missing = MissingComponents(prefab, "NavMeshAgent", "AIActionController", "AITargetSelector", "AIBrain_FSM");
            if (missing.Length > 0) return CheckResult.Fail("UM_Enemy_FSM ยังขาด Component ฝั่ง AI: " + missing);

            var gate = RequireArena();
            if (gate.HasValue) return gate.Value;
            var surface = GetByTypeName(FindInScene("NavMeshSurface"), "NavMeshSurface");
            if (surface == null) return CheckResult.Fail("ฉากยังไม่มี NavMeshSurface — Import starter package ของ Lab 08 ใหม่");
            return IsReferenceAssigned(surface, "m_NavMeshData") == true
                ? CheckResult.Pass()
                : CheckResult.Fail("NavMeshSurface ยังไม่มีข้อมูล NavMesh (Bake)");
        }

        /// <summary>Prefab บอท FSM มี Component เครือข่ายครบ และผูกสมอง/Sensor ให้ UM_AINetworkHandler แล้ว</summary>
        public static CheckResult EnemyPrefabNetworked()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyFsmPrefabPath);
            if (prefab == null) return CheckResult.Fail("ไม่พบ Prefabs/AI/UM_Enemy_FSM.prefab");
            string missing = MissingComponents(prefab, "NetworkIdentity", "NetworkTransformReliable", "UM_AINetworkHandler", "UM_NetworkAIAgent");
            if (missing.Length > 0) return CheckResult.Fail("UM_Enemy_FSM ยังขาด Component: " + missing);

            var handler = GetByTypeName(prefab, "UM_AINetworkHandler");
            using var so = new SerializedObject(handler);
            var brains = so.FindProperty("_brains");
            var sensors = so.FindProperty("_serverSensors");
            if (brains == null || brains.arraySize == 0 || brains.GetArrayElementAtIndex(0).objectReferenceValue == null)
                return CheckResult.Fail("UM_AINetworkHandler: ช่อง Brains ยังว่าง (ลาก AIBrain_FSM ใส่)");
            if (sensors == null || sensors.arraySize == 0 || sensors.GetArrayElementAtIndex(0).objectReferenceValue == null)
                return CheckResult.Fail("UM_AINetworkHandler: ช่อง Server Sensors ยังว่าง (ลาก AITargetSelector ใส่)");

            var nt = GetByTypeName(prefab, "NetworkTransformReliable");
            using var nso = new SerializedObject(nt);
            var dir = nso.FindProperty("syncDirection");
            if (dir != null && dir.enumValueIndex != 0) return CheckResult.Fail("NetworkTransformReliable: Sync Direction ต้องเป็น Server To Client");
            return CheckResult.Pass();
        }

        /// <summary>Prefab บอท FSM อยู่ใน Registered Spawnable Prefabs</summary>
        public static CheckResult EnemyPrefabRegistered()
        {
            var gate = RequireArena();
            if (gate.HasValue) return gate.Value;
            var manager = GetByTypeName(FindInScene("NetworkManager"), "UM_NetworkManager");
            if (manager == null) return CheckResult.Fail("ไม่พบ UM_NetworkManager บนวัตถุ NetworkManager ในฉาก");
            using var so = new SerializedObject(manager);
            var list = so.FindProperty("spawnPrefabs");
            for (int i = 0; list != null && i < list.arraySize; i++)
            {
                var item = list.GetArrayElementAtIndex(i).objectReferenceValue;
                if (item != null && AssetDatabase.GetAssetPath(item) == EnemyFsmPrefabPath) return CheckResult.Pass();
            }
            return CheckResult.Fail("Registered Spawnable Prefabs ยังไม่มี UM_Enemy_FSM");
        }

        /// <summary>AIWaveSpawner ในฉาก: NetworkIdentity + UM_AIWaveSpawner ที่ใส่ Prefab และจุดเกิดแล้ว</summary>
        public static CheckResult WaveSpawnerInScene()
        {
            var gate = RequireArena();
            if (gate.HasValue) return gate.Value;

            var go = FindInScene("AIWaveSpawner");
            if (go == null) return CheckResult.Fail("ยังไม่มีวัตถุ AIWaveSpawner ในฉาก");
            string missing = MissingComponents(go, "NetworkIdentity", "UM_AIWaveSpawner");
            if (missing.Length > 0) return CheckResult.Fail("AIWaveSpawner ยังขาด Component: " + missing);

            var spawner = GetByTypeName(go, "UM_AIWaveSpawner");
            using var so = new SerializedObject(spawner);
            var prefabs = so.FindProperty("_enemyPrefabs");
            if (prefabs == null || prefabs.arraySize == 0 || prefabs.GetArrayElementAtIndex(0).objectReferenceValue == null)
                return CheckResult.Fail("UM_AIWaveSpawner: ช่อง Enemy Prefabs ยังว่าง");
            var points = so.FindProperty("_spawnPoints");
            return points != null && points.arraySize > 0
                ? CheckResult.Pass()
                : CheckResult.Fail("UM_AIWaveSpawner: ยังไม่มี Spawn Points");
        }

        /// <summary>Prefab ฐานมี NetworkIdentity + UM_BaseObjective</summary>
        public static CheckResult BasePrefabNetworked()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BasePrefabPath);
            if (prefab == null) return CheckResult.Fail("ไม่พบ Prefabs/World/BaseObjective.prefab");
            string missing = MissingComponents(prefab, "NetworkIdentity", "UM_BaseObjective");
            return missing.Length == 0 ? CheckResult.Pass() : CheckResult.Fail("BaseObjective ยังขาด Component: " + missing);
        }

        /// <summary>วาง Prefab BaseObjective ในฉาก 03-UM-BaseDefense แล้ว</summary>
        public static CheckResult BaseObjectiveInScene()
        {
            var gate = RequireArena();
            if (gate.HasValue) return gate.Value;
            var go = FindInScene("BaseObjective");
            if (go == null) return CheckResult.Fail("ยังไม่ได้วาง BaseObjective ในฉาก 03-UM-BaseDefense");
            string missing = MissingComponents(go, "NetworkIdentity", "UM_BaseObjective");
            return missing.Length == 0 ? CheckResult.Pass() : CheckResult.Fail("BaseObjective ในฉากยังขาด Component: " + missing);
        }
    }
}
