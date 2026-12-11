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
    /// ตัวตรวจความคืบหน้าของ Lab 07 — ไม่อ้างอิง Mirror หรือสคริปต์ Networking ตรง ๆ
    /// (ใช้ Reflection และชื่อ Component) เพื่อให้ Editor compile ได้ตั้งแต่ starter ยังไม่มีคลาสเหล่านั้น
    /// </summary>
    internal static class Lab07Checks
    {
        public const string ArenaScenePath = "Assets/01_Laboratory/Scenes/02-UM-Arena-Online.unity";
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

        public const string HealthPackPrefabPath = "Assets/01_Laboratory/Prefabs/World/WorldEntity_HealthPack.prefab";

        /// <summary>ระบบแชตของ Lab 06 ครบ (สคริปต์ + Service บน GameManager)</summary>
        public static CheckResult Lab06BaseReady()
        {
            var types = TypesExist("UM_ChatBroadcastService", "UM_ChatConnector", "UM_Health", "UM_HitReceiver");
            if (types.Status != CheckStatus.Pass) return CheckResult.Fail(types.Detail + " — ทำ Lab 06 ให้เสร็จก่อน หรือใช้โปรเจกต์ starter ของ Lab 07");
            return CheckResult.Pass();
        }

        /// <summary>scaffold HUD แมตช์จาก starter: GameHUD + MatchResultView บน HUD_Canvas</summary>
        public static CheckResult MatchHudScaffoldReady()
        {
            var gate = RequireArena();
            if (gate.HasValue) return gate.Value;

            var canvas = FindInScene("HUD_Canvas");
            string missing = MissingComponents(canvas, "GameHUD", "MatchResultView");
            return missing.Length == 0
                ? CheckResult.Pass()
                : CheckResult.Fail("HUD_Canvas ยังไม่มี " + missing + " — Import starter package ของ Lab 07 ใหม่");
        }

        /// <summary>GameManager มี UM_GameStateManager (และ NetworkIdentity จาก Lab 06)</summary>
        public static CheckResult GameStateOnGameManager()
        {
            var gate = RequireArena();
            if (gate.HasValue) return gate.Value;

            var gm = FindInScene(GameManagerName);
            if (gm == null) return CheckResult.Fail("ไม่พบวัตถุ GameManager ในฉาก");
            string missing = MissingComponents(gm, "NetworkIdentity", "UM_GameStateManager");
            return missing.Length == 0
                ? CheckResult.Pass()
                : CheckResult.Fail("GameManager ยังขาด Component: " + missing);
        }

        /// <summary>Prefab ไอเทมมี NetworkWorldEntity และลงทะเบียนใน Registered Spawnable Prefabs</summary>
        public static CheckResult HealthPackReady()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HealthPackPrefabPath);
            if (prefab == null) return CheckResult.Fail("ไม่พบ Prefabs/World/WorldEntity_HealthPack.prefab");
            string missing = MissingComponents(prefab, "NetworkIdentity", "NetworkWorldEntity");
            if (missing.Length > 0) return CheckResult.Fail("WorldEntity_HealthPack ยังขาด Component: " + missing);

            var gate = RequireArena();
            if (gate.HasValue) return gate.Value;
            var manager = GetByTypeName(FindInScene("NetworkManager"), "UM_NetworkManager");
            if (manager == null) return CheckResult.Fail("ไม่พบ UM_NetworkManager บนวัตถุ NetworkManager ในฉาก");
            using var so = new SerializedObject(manager);
            var list = so.FindProperty("spawnPrefabs");
            for (int i = 0; list != null && i < list.arraySize; i++)
            {
                var item = list.GetArrayElementAtIndex(i).objectReferenceValue;
                if (item != null && AssetDatabase.GetAssetPath(item) == HealthPackPrefabPath) return CheckResult.Pass();
            }
            return CheckResult.Fail("Registered Spawnable Prefabs ยังไม่มี WorldEntity_HealthPack");
        }

        /// <summary>WorldSpawner ในฉาก: NetworkIdentity + ServerWorldSpawner ที่ใส่ Prefab และจุดเกิดแล้ว</summary>
        public static CheckResult WorldSpawnerInScene()
        {
            var gate = RequireArena();
            if (gate.HasValue) return gate.Value;

            var go = FindInScene("WorldSpawner");
            if (go == null) return CheckResult.Fail("ยังไม่มีวัตถุ WorldSpawner ในฉาก");
            string missing = MissingComponents(go, "NetworkIdentity", "ServerWorldSpawner");
            if (missing.Length > 0) return CheckResult.Fail("WorldSpawner ยังขาด Component: " + missing);

            var spawner = GetByTypeName(go, "ServerWorldSpawner");
            if (IsReferenceAssigned(spawner, "_entityPrefab") != true) return CheckResult.Fail("ServerWorldSpawner: ช่อง Entity Prefab ยังว่าง");
            using var so = new SerializedObject(spawner);
            var points = so.FindProperty("_spawnPoints");
            return points != null && points.arraySize > 0
                ? CheckResult.Pass()
                : CheckResult.Fail("ServerWorldSpawner: ยังไม่มี Spawn Points");
        }
    }
}
