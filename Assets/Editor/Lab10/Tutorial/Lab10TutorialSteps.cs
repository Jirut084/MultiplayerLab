using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DG333.Tools.Tutorial
{
    internal sealed class TutorialStep
    {
        public string Id;
        public string Module;           // "0", "M1", "M2", "M3"
        public string Title;
        public string Body;             // คำอธิบายสั้น ๆ + อ้างหัวข้อใน Lab Sheet
        public Func<CheckResult> Check; // null = ผู้เรียนติ๊กยืนยันเอง (Checkpoint / ขั้นนอก Unity)
        public bool Optional;
        public readonly List<(string label, Action run)> Actions = new List<(string, Action)>();

        public bool IsManual => Check == null;
    }

    /// <summary>
    /// รายการขั้นตอนของ Lab 10 ตามลำดับใน lab_10.md — เนื้อหาโค้ดอยู่ใน Lab Sheet (ไม่ซ้ำที่นี่)
    /// Tutorial นี้ทำหน้าที่ "บอกขั้นที่ต้องทำ" และ "ตรวจผล" เท่านั้น
    /// </summary>
    internal static class Lab10TutorialSteps
    {
        public static readonly string[] ModuleOrder = { "0", "M1", "M2", "M3" };

        public static string ModuleTitle(string module) => module switch
        {
            "0" => "Step 0 · เตรียมโปรเจกต์ + ฉาก Lobby",
            "M1" => "M1 · Room & Room Player",
            "M2" => "M2 · Start Match & Scene Change",
            "M3" => "M3 · Return to Lobby & Disconnect",
            _ => module
        };

        public static Color ModuleColor(string module) => module switch
        {
            "M1" => new Color(0.30f, 0.60f, 0.95f),
            "M2" => new Color(0.90f, 0.35f, 0.30f),
            "M3" => new Color(0.30f, 0.70f, 0.35f),
            _ => new Color(0.60f, 0.60f, 0.60f)
        };

        public static List<TutorialStep> Build()
        {
            var steps = new List<TutorialStep>();

            // ---------------- Step 0 ----------------
            steps.Add(Auto("0.1", "0", "Mirror 96.6.4 พร้อมใช้งาน",
                "ใช้โปรเจกต์ Lab 09 ที่ทำเสร็จแล้ว (Mirror ติดตั้งไว้แล้ว) หรือโปรเจกต์ starter ของ Lab 10 (Lab Sheet: Step 0)",
                Lab10Checks.MirrorInstalled,
                ("เปิด Package Manager", OpenPackageManager)));

            steps.Add(Auto("0.2", "0", "ติดตั้ง Multiplayer Play Mode (ไม่บังคับ)",
                "com.unity.multiplayer.playmode@3.0.0 — Lab นี้ต้องมีผู้เล่นอย่างน้อย 2 คนจึงเริ่มแมตช์จากห้องได้",
                Lab10Checks.MpmInstalled, optional: true));

            steps.Add(Auto("0.3", "0", "โปรเจกต์ Compile ผ่าน",
                "รอ Unity Import starter package และ Compile จนจบ Console ต้องไม่มี Error",
                Lab10Checks.Compiles));

            steps.Add(Auto("0.4", "0", "ระบบของ Lab 09 ครบ",
                "ต้องมี UM_ServerValidator และ UM_BaseObjective (เฉลย Lab 09)",
                Lab10Checks.Lab09BaseReady));

            steps.Add(Auto("0.5", "0", "ฉาก Lobby (scaffold)",
                "starter มีฉาก 04-UM-Lobby (หน้า Host/Join + LobbyView) เป็นฉากแรกใน Build Settings และ Prefab UM_RoomPlayer",
                Lab10Checks.LobbyScaffoldReady,
                ("เปิดฉาก 04-UM-Lobby", () => UnityEditor.SceneManagement.EditorSceneManager.OpenScene(Lab10Checks.LobbyScenePath))));

            steps.Add(Manual("C0", "0", "ทบทวน Lab 09",
                "ฉาก Arena / Base Defense ยังเล่นแบบเดิมได้ (Host/Join ในฉากเกม) · ฉาก Lobby กด HOST แล้วยังไม่มีอะไรเกิด (ยังไม่มี NetworkManager แบบห้อง)"));

            // ---------------- M1 ----------------
            steps.Add(Auto("1.1", "M1", "UM_RoomPlayer — ผู้เล่นในห้อง (#1)",
                "สร้างไฟล์ Networking/Lobby/UM_RoomPlayer.cs แล้วคัดลอกโค้ดใน 1.1 (NetworkRoomPlayer, ชื่อ [SyncVar], Host พร้อมเสมอ)",
                () => Combine(
                    Lab10Checks.TypesExist("UM_RoomPlayer"),
                    Lab10Checks.DeclaredMethod("UM_RoomPlayer", "CmdSetPlayerName", isPublic: true, isStatic: false)),
                Script("Lobby/UM_RoomPlayer.cs", "Lab Sheet 1.1")));

            steps.Add(Auto("1.2", "M1", "CustomRoomManager ส่วนแรก — ห้อง (#2)",
                "สร้างไฟล์ Networking/Lobby/CustomRoomManager.cs แล้วคัดลอกโค้ดใน 1.2 (NetworkRoomManager, ILobbyService, IConnectionEvents)",
                () => Combine(
                    Lab10Checks.TypesExist("CustomRoomManager"),
                    Lab10Checks.DeclaredMethod("CustomRoomManager", "ToggleReady", isPublic: true, isStatic: false)),
                Script("Lobby/CustomRoomManager.cs", "Lab Sheet 1.2")));

            steps.Add(Auto("1.3", "M1", "Prefab UM_RoomPlayer",
                "เปิด Prefabs/Lobby/UM_RoomPlayer → Add Component: UM_RoomPlayer แล้วปิด Show Room GUI (Lab Sheet 1.3)",
                Lab10Checks.RoomPlayerPrefabReady,
                ("เลือก Prefab UM_RoomPlayer", () => Ping(Lab10Checks.RoomPlayerPrefabPath))));

            steps.Add(Auto("1.4", "M1", "CustomRoomManager บน NetworkManager ของฉาก Lobby",
                "Add Component: CustomRoomManager แล้วตั้ง Transport, Scene ทั้ง 4 ช่อง, Room Player / Player Prefab, Min Players 2 และ Spawnable Prefabs (Lab Sheet 1.4)",
                Lab10Checks.RoomManagerConfigured,
                ("เปิดฉาก 04-UM-Lobby", () => UnityEditor.SceneManagement.EditorSceneManager.OpenScene(Lab10Checks.LobbyScenePath))));

            steps.Add(Manual("C1", "M1", "Checkpoint 1",
                "เปิดฉาก Lobby แล้ว MPM: Host สร้างห้อง · Client Join · ช่องผู้เล่นแสดงชื่อ/Ready ตรงกันทุกจอ · Client กด Ready / ยกเลิก · Host เห็น All players ready แต่เกมยังไม่เริ่มเอง"));

            // ---------------- M2 ----------------
            steps.Add(Auto("2.1", "M2", "เริ่มแมตช์และแปลง Room Player เป็น Game Player (#2 ส่วนที่สอง)",
                "แทนที่ส่วน \"เริ่มแมตช์\" ใน CustomRoomManager และเพิ่ม OnRoomServerCreateGamePlayer / OnRoomServerSceneLoadedForPlayer (Lab Sheet 2.1)",
                () => Combine(
                    Lab10Checks.DeclaredMethod("CustomRoomManager", "OnRoomServerCreateGamePlayer", isPublic: true, isStatic: false),
                    Lab10Checks.DeclaredMethod("CustomRoomManager", "OnRoomServerSceneLoadedForPlayer", isPublic: true, isStatic: false)),
                ("เลือกไฟล์ CustomRoomManager.cs", () => Ping(Lab10Checks.NetworkingDir + "/Lobby/CustomRoomManager.cs"))));

            steps.Add(Auto("2.2", "M2", "ชื่อจากห้องติดตัวเข้าเกม (#3)",
                "เพิ่ม _displayName + ServerSetDisplayName ใน UM_PlayerNetworkController และใช้เป็นชื่อผู้ส่งในแชต (Lab Sheet 2.2)",
                () => Lab10Checks.DeclaredMethod("UM_PlayerNetworkController", "ServerSetDisplayName", isPublic: true, isStatic: false),
                ("เลือกไฟล์ UM_PlayerNetworkController.cs", () => Ping(Lab10Checks.NetworkingDir + "/Player/UM_PlayerNetworkController.cs"))));

            steps.Add(Manual("C2", "M2", "Checkpoint 2",
                "ปุ่ม START MATCH ใช้ได้เฉพาะ Host เมื่อครบ 2 คนและทุกคน Ready · Host เลือก Co-op แล้ว Start → ทุกเครื่องเข้า 03-UM-BaseDefense · ตัวละคร P1/P2 ตรงกับช่องในห้อง · แชตแสดงชื่อที่ตั้งในห้อง"));

            // ---------------- M3 ----------------
            steps.Add(Auto("3.1", "M3", "กลับห้อง + ผู้เล่นหลุด (#2 ส่วนที่สาม)",
                "เพิ่ม INetworkSceneManager (ReturnToLobby) และ OnRoomServerDisconnect / OnRoomStopClient ใน CustomRoomManager (Lab Sheet 3.1)",
                () => Combine(
                    Lab10Checks.DeclaredMethod("CustomRoomManager", "ReturnToLobby", isPublic: true, isStatic: false),
                    Lab10Checks.DeclaredMethod("CustomRoomManager", "OnRoomServerDisconnect", isPublic: true, isStatic: false)),
                ("เลือกไฟล์ CustomRoomManager.cs", () => Ping(Lab10Checks.NetworkingDir + "/Lobby/CustomRoomManager.cs"))));

            steps.Add(Manual("C3", "M3", "Checkpoint 3",
                "จบแมตช์ → Host กด RETURN TO LOBBY → ทุกคนกลับห้อง Ready ของ Client ถูกล้าง · เลือกอีกโหมดแล้วเล่นต่อ · Client ปิดกลางแมตช์ เกมเดินต่อ · Host Disconnect → ทุกคนกลับหน้า Host/Join · commit งาน"));

            return steps;
        }

        // ---------------- Builders ----------------

        private static TutorialStep Auto(string id, string module, string title, string body, Func<CheckResult> check,
            params (string label, Action run)[] actions) => Make(id, module, title, body, check, false, actions);

        private static TutorialStep Auto(string id, string module, string title, string body, Func<CheckResult> check,
            bool optional) => Make(id, module, title, body, check, optional);

        private static TutorialStep Manual(string id, string module, string title, string body) =>
            Make(id, module, title, body, null, false);

        private static TutorialStep Make(string id, string module, string title, string body, Func<CheckResult> check,
            bool optional, params (string label, Action run)[] actions)
        {
            var step = new TutorialStep { Id = id, Module = module, Title = title, Body = body, Check = check, Optional = optional };
            step.Actions.AddRange(actions);
            return step;
        }

        private static (string label, Action run) Script(string relativePath, string section) =>
            ($"สร้างไฟล์ {relativePath}", () => CreateScriptFile(relativePath, section));

        private static CheckResult Combine(params CheckResult[] results)
        {
            foreach (var r in results)
            {
                if (r.Status != CheckStatus.Pass) return r;
            }
            return CheckResult.Pass();
        }

        // ---------------- Actions ----------------

        /// <summary>เมนูย้ายที่ใน Unity 6 (Window > Package Management > Package Manager) จึงเรียกผ่าน API แทนการเรียกเมนูด้วยชื่อ</summary>
        private static void OpenPackageManager()
        {
            UnityEditor.PackageManager.UI.Window.Open(string.Empty);
        }

        private static void OpenArena()
        {
            if (!File.Exists(Lab10Checks.ArenaScenePath))
            {
                Debug.LogWarning("[Lab10 Tutorial] ไม่พบฉาก " + Lab10Checks.ArenaScenePath);
                return;
            }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                EditorSceneManager.OpenScene(Lab10Checks.ArenaScenePath);
            }
        }

        private static void SelectInScene(string objectName)
        {
            if (!Lab10Checks.ArenaOpen)
            {
                Debug.LogWarning("[Lab10 Tutorial] เปิดฉาก 02-UM-Arena-Online ก่อน");
                return;
            }
            var go = Lab10Checks.FindInScene(objectName);
            if (go == null)
            {
                Debug.LogWarning($"[Lab10 Tutorial] ไม่พบวัตถุ '{objectName}' ในฉาก");
                return;
            }
            Selection.activeGameObject = go;
            EditorGUIUtility.PingObject(go);
        }

        private static void OpenPlayerPrefab()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Lab10Checks.PlayerPrefabPath);
            if (prefab != null) AssetDatabase.OpenAsset(prefab);
            else Debug.LogWarning("[Lab10 Tutorial] ไม่พบ " + Lab10Checks.PlayerPrefabPath);
        }

        private static void Ping(string assetPath)
        {
            var obj = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(assetPath);
            if (obj == null) return;
            Selection.activeObject = obj;
            EditorGUIUtility.PingObject(obj);
        }

        /// <summary>สร้างไฟล์สคริปต์เปล่าในตำแหน่งที่ถูกต้อง (ไม่เขียนทับไฟล์เดิม) ให้ผู้เรียนวางโค้ดจาก Lab Sheet</summary>
        private static void CreateScriptFile(string relativePath, string section)
        {
            string assetPath = $"{Lab10Checks.NetworkingDir}/{relativePath}";
            if (File.Exists(assetPath))
            {
                Ping(assetPath);
                return;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(assetPath) ?? Lab10Checks.NetworkingDir);
            File.WriteAllText(assetPath, $"// วางโค้ดจาก {section} ในไฟล์นี้ (แทนที่บรรทัดนี้)\n");
            AssetDatabase.ImportAsset(assetPath);
            Ping(assetPath);
        }
    }
}
