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
    /// ตัวตรวจความคืบหน้าของ Lab 02 — ไม่อ้างอิง Mirror หรือสคริปต์ Networking ตรง ๆ
    /// (ใช้ Reflection และชื่อ Component) เพื่อให้ Editor compile ได้ตั้งแต่ starter ยังไม่มีคลาสเหล่านั้น
    /// </summary>
    internal static class Lab02Checks
    {
        public const string ArenaScenePath = "Assets/01_Laboratory/Scenes/02-UM-Arena-Online.unity";
        public const string LocalScenePath = "Assets/01_Laboratory/Scenes/01-UM-Arena-Local.unity";
        public const string NetworkingDir = "Assets/01_Laboratory/Scripts/Networking";
        public const string PlayerPrefabPath = "Assets/01_Laboratory/Prefabs/Characters/UM_Player.prefab";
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

        public static CheckResult NetworkManagerObject()
        {
            var gate = RequireArena();
            if (gate.HasValue) return gate.Value;

            var go = FindInScene("NetworkManager");
            if (go == null) return CheckResult.Fail("ยังไม่มีวัตถุชื่อ NetworkManager ในฉาก");

            if (go.transform.parent == null || go.transform.parent.name != NetworkRootName)
            {
                return CheckResult.Fail($"NetworkManager ต้องเป็นลูกของ {NetworkRootName}");
            }

            string missing = MissingComponents(go, "KcpTransport", "UM_NetworkManager", "UM_ConnectionProvider");
            if (missing.Length > 0) return CheckResult.Fail("ยังขาด Component: " + missing);

            var problems = new List<string>();

            using (var so = Serialize(GetByTypeName(go, "UM_NetworkManager")))
            {
                var max = so.FindProperty("maxConnections");
                if (max != null && max.intValue != 4) problems.Add($"Max Connections = {max.intValue} (ต้องเป็น 4)");

                var transport = so.FindProperty("transport");
                if (transport != null && transport.objectReferenceValue == null)
                {
                    problems.Add("ช่อง Transport ยังว่าง (ลาก KcpTransport ใส่)");
                }
            }

            using (var so = Serialize(GetByTypeName(go, "KcpTransport")))
            {
                var port = so.FindProperty("Port");
                if (port != null && port.intValue != 7777) problems.Add($"KcpTransport Port = {port.intValue} (ต้องเป็น 7777)");
            }

            using (var so = Serialize(GetByTypeName(go, "UM_ConnectionProvider")))
            {
                var port = so.FindProperty("_serverPort");
                if (port != null && port.intValue != 7777) problems.Add($"Server Port = {port.intValue} (ต้องเป็น 7777)");
            }

            return problems.Count == 0 ? CheckResult.Pass() : CheckResult.Fail(string.Join("\n", problems));
        }

        private static readonly string[] ConnectionUiFields =
        {
            "_provider", "_panelRoot", "_btnHost", "_btnClient",
            "_btnServerOnly", "_btnDisconnect", "_inputIpAddress", "_textStatus"
        };

        public static CheckResult ConnectionUiBound()
        {
            var gate = RequireArena();
            if (gate.HasValue) return gate.Value;

            var canvas = FindInScene("HUD_Canvas");
            if (canvas == null) return CheckResult.Fail("ไม่พบวัตถุ HUD_Canvas ในฉาก");

            var ui = GetByTypeName(canvas, "UM_ConnectionUI");
            if (ui == null) return CheckResult.Fail("HUD_Canvas ยังไม่มี Component UM_ConnectionUI");

            var unbound = new List<string>();
            foreach (var field in ConnectionUiFields)
            {
                if (IsReferenceAssigned(ui, field) == false) unbound.Add(field.TrimStart('_'));
            }

            return unbound.Count == 0
                ? CheckResult.Pass("ผูกครบ 8 ช่อง")
                : CheckResult.Fail($"ยังไม่ได้ผูก {unbound.Count} ช่อง: " + string.Join(", ", unbound));
        }

        public static CheckResult PlayerPrefabSetup()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            if (prefab == null) return CheckResult.Fail("ไม่พบ UM_Player.prefab");

            string missing = MissingComponents(prefab,
                "NetworkIdentity", "UM_PlayerNetworkController", "NetworkTransformReliable",
                "NetworkAnimator", "NetworkRoleProbe");
            if (missing.Length > 0) return CheckResult.Fail("Prefab ยังขาด Component: " + missing);

            var problems = new List<string>();

            foreach (var n in new[] { "ThirdPersonController", "StarterAssetsInputs", "PlayerInput" })
            {
                if (GetByTypeName(prefab, n) is Behaviour b && b.enabled)
                {
                    problems.Add($"{n} ต้องปิด (Disabled) ไว้ก่อน — เปิดใน OnStartLocalPlayer()");
                }
            }

            foreach (var n in new[] { "NetworkTransformReliable", "NetworkAnimator" })
            {
                using var so = Serialize(GetByTypeName(prefab, n));
                var dir = so.FindProperty("syncDirection");
                // SyncDirection: 0 = ServerToClient, 1 = ClientToServer
                if (dir != null && dir.propertyType == SerializedPropertyType.Enum && dir.enumValueIndex != 1)
                {
                    problems.Add($"{n}: Sync Direction ต้องเป็น Client To Server");
                }
            }

            return problems.Count == 0 ? CheckResult.Pass() : CheckResult.Fail(string.Join("\n", problems));
        }

        public static CheckResult SpawnPointsSetup()
        {
            var gate = RequireArena();
            if (gate.HasValue) return gate.Value;

            var problems = new List<string>();
            for (int i = 1; i <= 4; i++)
            {
                string name = $"SpawnPoint_P{i}";
                var go = FindInScene(name);
                if (go == null) problems.Add($"ไม่พบ {name}");
                else if (GetByTypeName(go, "NetworkStartPosition") == null) problems.Add($"{name} ยังไม่มี NetworkStartPosition");
            }

            return problems.Count == 0 ? CheckResult.Pass("ครบ 4 จุด") : CheckResult.Fail(string.Join("\n", problems));
        }

        public static CheckResult ManagerPlayerSetup()
        {
            var gate = RequireArena();
            if (gate.HasValue) return gate.Value;

            var go = FindInScene("NetworkManager");
            var manager = GetByTypeName(go, "UM_NetworkManager");
            if (manager == null) return CheckResult.Fail("ยังไม่มี UM_NetworkManager ในฉาก (ทำ 1.4 ก่อน)");

            var problems = new List<string>();
            using (var so = Serialize(manager))
            {
                var prefab = so.FindProperty("playerPrefab");
                if (prefab != null)
                {
                    var assigned = prefab.objectReferenceValue;
                    if (assigned == null || AssetDatabase.GetAssetPath(assigned) != PlayerPrefabPath)
                    {
                        problems.Add("Player Prefab ต้องเป็น UM_Player");
                    }
                }

                var auto = so.FindProperty("autoCreatePlayer");
                if (auto != null && !auto.boolValue) problems.Add("ต้องติ๊ก Auto Create Player กลับ");
            }

            return problems.Count == 0 ? CheckResult.Pass() : CheckResult.Fail(string.Join("\n", problems));
        }
    }
}
