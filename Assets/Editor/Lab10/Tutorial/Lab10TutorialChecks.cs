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
    /// ตัวตรวจความคืบหน้าของ Lab 10 — ไม่อ้างอิง Mirror หรือสคริปต์ Networking ตรง ๆ
    /// (ใช้ Reflection และชื่อ Component) เพื่อให้ Editor compile ได้ตั้งแต่ starter ยังไม่มีคลาสเหล่านั้น
    /// </summary>
    internal static class Lab10Checks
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

        public const string LobbyScenePath = "Assets/01_Laboratory/Scenes/04-UM-Lobby.unity";
        public const string RoomPlayerPrefabPath = "Assets/01_Laboratory/Prefabs/Lobby/UM_RoomPlayer.prefab";

        /// <summary>GUID ของไฟล์สคริปต์ (ใช้ตรวจฉากที่ไม่ได้เปิดอยู่จากไฟล์ YAML)</summary>
        public static string ScriptGuid(string className)
        {
            foreach (var guid in AssetDatabase.FindAssets(className + " t:MonoScript"))
            {
                if (System.IO.Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(guid)) == className) return guid;
            }
            return null;
        }

        private static string ReadLobbyScene()
        {
            string full = System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), LobbyScenePath);
            return System.IO.File.Exists(full) ? System.IO.File.ReadAllText(full) : null;
        }

        /// <summary>ระบบของ Lab 09 ครบ (Validator + Co-op)</summary>
        public static CheckResult Lab09BaseReady()
        {
            var types = TypesExist("UM_ServerValidator", "UM_BaseObjective");
            if (types.Status != CheckStatus.Pass) return CheckResult.Fail(types.Detail + " — ทำ Lab 09 ให้เสร็จก่อน หรือใช้โปรเจกต์ starter ของ Lab 10");
            return CheckResult.Pass();
        }

        /// <summary>scaffold จาก starter: ฉาก 04-UM-Lobby (LobbyView + Host/Join) เป็นฉากแรกใน Build Settings · Prefab UM_RoomPlayer</summary>
        public static CheckResult LobbyScaffoldReady()
        {
            string yaml = ReadLobbyScene();
            if (yaml == null) return CheckResult.Fail("ไม่พบฉาก Scenes/04-UM-Lobby — Import starter package ของ Lab 10 ใหม่");
            string view = ScriptGuid("LobbyView");
            if (view == null || !yaml.Contains(view)) return CheckResult.Fail("ฉาก 04-UM-Lobby ยังไม่มี LobbyView — Import starter package ของ Lab 10 ใหม่");
            if (AssetDatabase.LoadAssetAtPath<GameObject>(RoomPlayerPrefabPath) == null) return CheckResult.Fail("ไม่พบ Prefabs/Lobby/UM_RoomPlayer.prefab");
            var scenes = EditorBuildSettings.scenes;
            if (scenes.Length == 0 || scenes[0].path != LobbyScenePath || !scenes[0].enabled)
                return CheckResult.Fail("Build Settings: 04-UM-Lobby ต้องเป็นฉากแรก (index 0)");
            return CheckResult.Pass();
        }

        /// <summary>Prefab UM_RoomPlayer มี NetworkIdentity + UM_RoomPlayer และปิด Show Room GUI</summary>
        public static CheckResult RoomPlayerPrefabReady()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RoomPlayerPrefabPath);
            if (prefab == null) return CheckResult.Fail("ไม่พบ Prefabs/Lobby/UM_RoomPlayer.prefab");
            string missing = MissingComponents(prefab, "NetworkIdentity", "UM_RoomPlayer");
            if (missing.Length > 0) return CheckResult.Fail("UM_RoomPlayer.prefab ยังขาด Component: " + missing);
            using var so = new SerializedObject(GetByTypeName(prefab, "UM_RoomPlayer"));
            var gui = so.FindProperty("showRoomGUI");
            return gui != null && gui.boolValue ? CheckResult.Fail("UM_RoomPlayer: ปิด Show Room GUI (ใช้ LobbyView แทน)") : CheckResult.Pass();
        }

        /// <summary>
        /// ฉาก Lobby: NetworkManager เป็น CustomRoomManager ที่ตั้งค่าครบ (ตรวจจากไฟล์ฉาก ไม่ต้องเปิดฉาก)
        /// Room Scene = Lobby · Gameplay Scene = Arena · Coop Scene = Base Defense · Room Player / Player Prefab · Min Players 2 · ปิด Show Room GUI
        /// </summary>
        public static CheckResult RoomManagerConfigured()
        {
            string yaml = ReadLobbyScene();
            if (yaml == null) return CheckResult.Fail("ไม่พบฉาก Scenes/04-UM-Lobby");
            string guid = ScriptGuid("CustomRoomManager");
            if (guid == null || !yaml.Contains(guid)) return CheckResult.Fail("ฉาก Lobby: NetworkManager ยังไม่มี CustomRoomManager (Lab Sheet 1.4)");
            if (!yaml.Contains("RoomScene: " + LobbyScenePath)) return CheckResult.Fail("CustomRoomManager: Room Scene ต้องเป็น 04-UM-Lobby");
            if (!yaml.Contains("GameplayScene: Assets/01_Laboratory/Scenes/02-UM-Arena-Online.unity")) return CheckResult.Fail("CustomRoomManager: Gameplay Scene ต้องเป็น 02-UM-Arena-Online");
            if (!yaml.Contains("_coopScene: Assets/01_Laboratory/Scenes/03-UM-BaseDefense.unity")) return CheckResult.Fail("CustomRoomManager: Coop Scene ต้องเป็น 03-UM-BaseDefense");
            string roomPlayer = AssetDatabase.AssetPathToGUID(RoomPlayerPrefabPath);
            if (!yaml.Contains("roomPlayerPrefab: {fileID: ") || !yaml.Contains(roomPlayer)) return CheckResult.Fail("CustomRoomManager: ช่อง Room Player Prefab ยังว่าง");
            if (!yaml.Contains(AssetDatabase.AssetPathToGUID(PlayerPrefabPath))) return CheckResult.Fail("CustomRoomManager: ช่อง Player Prefab ต้องเป็น UM_Player");
            if (!yaml.Contains("minPlayers: 2")) return CheckResult.Fail("CustomRoomManager: Min Players ต้องเป็น 2");
            if (!yaml.Contains(AssetDatabase.AssetPathToGUID(BulletPrefabPath))) return CheckResult.Fail("CustomRoomManager: Registered Spawnable Prefabs ยังไม่มี UM_Bullet / ไอเทม / บอท");
            return CheckResult.Pass();
        }
    }
}
