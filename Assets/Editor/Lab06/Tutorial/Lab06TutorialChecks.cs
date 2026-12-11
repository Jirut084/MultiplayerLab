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
    /// ตัวตรวจความคืบหน้าของ Lab 06 — ไม่อ้างอิง Mirror หรือสคริปต์ Networking ตรง ๆ
    /// (ใช้ Reflection และชื่อ Component) เพื่อให้ Editor compile ได้ตั้งแต่ starter ยังไม่มีคลาสเหล่านั้น
    /// </summary>
    internal static class Lab06Checks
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

        public const string ChatPrefabPath = "Assets/01_Laboratory/Prefabs/UI/Canvas-Chat.prefab";

        /// <summary>ระบบ State ของ Lab 05 ครบ (สคริปต์ + คอมโพเนนต์บน Player)</summary>
        public static CheckResult Lab05BaseReady()
        {
            var types = TypesExist("UM_PlayerNetworkController", "UM_HitReceiver", "UM_Health", "UM_PlayerStamina");
            if (types.Status != CheckStatus.Pass) return CheckResult.Fail(types.Detail + " — ทำ Lab 05 ให้เสร็จก่อน หรือใช้โปรเจกต์ starter ของ Lab 06");

            var player = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            if (player == null) return CheckResult.Fail("ไม่พบ UM_Player.prefab");
            string missing = MissingComponents(player, "UM_Health", "UM_PlayerStamina");
            return missing.Length == 0
                ? CheckResult.Pass()
                : CheckResult.Fail("UM_Player ยังขาด Component ของ Lab 05: " + missing);
        }

        /// <summary>scaffold แชตจาก starter: ChatUIManager + Canvas-Chat.prefab</summary>
        public static CheckResult ChatScaffoldReady()
        {
            if (FindTypeFull("DG333.Presentation.ChatUIManager") == null) return CheckResult.Fail("ไม่พบ ChatUIManager — Import starter package ของ Lab 06 ใหม่");
            return AssetDatabase.LoadAssetAtPath<GameObject>(ChatPrefabPath) != null
                ? CheckResult.Pass()
                : CheckResult.Fail("ไม่พบ Prefabs/UI/Canvas-Chat.prefab — Import starter package ของ Lab 06 ใหม่");
        }

        /// <summary>NetworkInterfaces.cs มี NetworkEventCode และ INetworkBroadcastService</summary>
        public static CheckResult BroadcastContractsExist()
        {
            if (FindTypeFull("DG333.Core.NetworkEventCode") == null) return CheckResult.Fail("ยังไม่พบ enum NetworkEventCode (DG333.Core)");
            if (FindTypeFull("DG333.Core.INetworkBroadcastService") == null) return CheckResult.Fail("ยังไม่พบ interface INetworkBroadcastService (DG333.Core)");
            return CheckResult.Pass();
        }

        /// <summary>GameManager เป็น Scene Object (NetworkIdentity) และมี UM_ChatBroadcastService</summary>
        public static CheckResult ServiceOnGameManager()
        {
            var gate = RequireArena();
            if (gate.HasValue) return gate.Value;

            var gm = FindInScene(GameManagerName);
            if (gm == null) return CheckResult.Fail("ไม่พบวัตถุ GameManager ในฉาก");
            string missing = MissingComponents(gm, "NetworkIdentity", "UM_ChatBroadcastService");
            return missing.Length == 0
                ? CheckResult.Pass()
                : CheckResult.Fail("GameManager ยังขาด Component: " + missing);
        }

        /// <summary>Canvas_Chat อยู่ในฉาก มี ChatUIManager และ UM_ChatConnector ที่ผูก Service แล้ว</summary>
        public static CheckResult ChatCanvasInScene()
        {
            var gate = RequireArena();
            if (gate.HasValue) return gate.Value;

            GameObject chat = null;
            foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            {
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (GetByTypeName(t.gameObject, "ChatUIManager") != null) { chat = t.gameObject; break; }
                }
                if (chat != null) break;
            }
            if (chat == null) return CheckResult.Fail("ยังไม่ได้วาง Canvas-Chat.prefab ในฉาก");

            var connector = GetByTypeName(chat, "UM_ChatConnector");
            if (connector == null) return CheckResult.Fail($"{chat.name} ยังไม่มี UM_ChatConnector");
            return IsReferenceAssigned(connector, "_service") == true
                ? CheckResult.Pass()
                : CheckResult.Fail("UM_ChatConnector: ช่อง Service ยังว่าง (ลาก GameManager ใส่)");
        }
    }
}
