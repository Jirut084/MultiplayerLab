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
    /// รายการขั้นตอนของ Lab 02 ตามลำดับใน lab_02.md — เนื้อหาโค้ดอยู่ใน Lab Sheet (ไม่ซ้ำที่นี่)
    /// Tutorial นี้ทำหน้าที่ "บอกขั้นที่ต้องทำ" และ "ตรวจผล" เท่านั้น
    /// </summary>
    internal static class Lab02TutorialSteps
    {
        public static readonly string[] ModuleOrder = { "0", "M1", "M2", "M3" };

        public static string ModuleTitle(string module) => module switch
        {
            "0" => "Step 0 · เตรียมโปรเจกต์",
            "M1" => "M1 · NetworkManager & Connection Provider",
            "M2" => "M2 · Connection UI",
            "M3" => "M3 · Player Spawn & Local Role",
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
            steps.Add(Auto("0.1", "0", "ติดตั้ง Mirror 96.6.4",
                "เพิ่ม Scoped Registry package.openupm.com (scope com.mirrornetworking.mirror) ที่ Project Settings > Package Manager " +
                "แล้ว Window > Package Manager > Add package by name: com.mirrornetworking.mirror@96.6.4 (Lab Sheet: Step 0 ข้อ 12)",
                Lab02Checks.MirrorInstalled,
                ("เปิด Package Manager", OpenPackageManager),
                ("เปิด Project Settings > Package Manager", () => SettingsService.OpenProjectSettings("Project/Package Manager"))));

            steps.Add(Auto("0.2", "0", "ติดตั้ง Multiplayer Play Mode (ไม่บังคับ)",
                "com.unity.multiplayer.playmode@3.0.0 ใช้ทดสอบ Host + Client ในหัวข้อ 3.6 ถ้าไม่ติดตั้งให้ใช้ Standalone Build สองหน้าต่างแทน",
                Lab02Checks.MpmInstalled, optional: true));

            steps.Add(Auto("0.3", "0", "โปรเจกต์ Compile ผ่าน",
                "รอ Unity Resolve Package และ Compile จนจบ Console ต้องไม่มี Error",
                Lab02Checks.Compiles));

            steps.Add(Auto("0.4", "0", "เปิดฉาก 02-UM-Arena-Online",
                "ฉากนี้มี Arena, === Network ===, SpawnPoint_P1–P4 และ HUD_Canvas ที่ Starter เตรียมไว้ ต้องเปิดฉากนี้ค้างไว้ตลอดการทำ Lab",
                Lab02Checks.ArenaSceneReady,
                ("เปิดฉาก 02-UM-Arena-Online", OpenArena)));

            // ---------------- M1 ----------------
            steps.Add(Auto("1.1", "M1", "สัญญากลาง: Base_NetworkProvider.cs (#1–#4)",
                "สร้างไฟล์ Networking/Base_NetworkProvider.cs แล้วคัดลอกโค้ด 1.1.1 → 1.1.2 → 1.1.3 ต่อกัน (ไฟล์นี้ไม่ใช้ Mirror)",
                () => Lab02Checks.TypesExist("NetworkConnectionState", "IConnectionControl", "Base_NetworkProvider", "SceneInterface"),
                Script("Base_NetworkProvider.cs", "Lab Sheet 1.1")));

            steps.Add(Auto("1.2", "M1", "UM_NetworkManager — ส่วน Callback (#5)",
                "สร้างไฟล์ Networking/UM_NetworkManager.cs แล้วคัดลอก 1.2.1 → 1.2.3 (ยังไม่ใส่ OnServerAddPlayer — เพิ่มใน 3.2)",
                () => Lab02Checks.TypesExist("UM_NetworkManager"),
                Script("UM_NetworkManager.cs", "Lab Sheet 1.2")));

            steps.Add(Auto("1.3", "M1", "UM_ConnectionProvider (#6)",
                "สร้างไฟล์ Networking/UM_ConnectionProvider.cs แล้วคัดลอก 1.3.1 → 1.3.6 ทีละขั้น",
                () => Lab02Checks.TypesExist("UM_ConnectionProvider"),
                Script("UM_ConnectionProvider.cs", "Lab Sheet 1.3")));

            steps.Add(Auto("1.4", "M1", "สร้างวัตถุ NetworkManager ในฉาก",
                "ใต้ === Network === สร้าง NetworkManager แล้วเพิ่ม KcpTransport (Port 7777), UM_NetworkManager " +
                "(Transport = KcpTransport, Max Connections = 4, เอาติ๊ก Auto Create Player ออก, ยังไม่ใส่ Player Prefab) " +
                "และ UM_ConnectionProvider (localhost : 7777) (Lab Sheet 1.4)",
                Lab02Checks.NetworkManagerObject,
                ("เปิดฉาก 02-UM-Arena-Online", OpenArena),
                ("เลือก === Network ===", () => SelectInScene(Lab02Checks.NetworkRootName)),
                ("เลือก NetworkManager", () => SelectInScene("NetworkManager"))));

            steps.Add(Manual("C1", "M1", "Checkpoint 1",
                "กด Play แล้ว Console ต้องมี [NetworkProvider] State Changed: Offline และ Console ไม่มี Error " +
                "จากนั้นอธิบายให้ได้ว่า UM_ConnectionProvider กับ UM_NetworkManager ต่างกันอย่างไร"));

            // ---------------- M2 ----------------
            steps.Add(Auto("2.1", "M2", "UM_ConnectionUI (#7)",
                "สร้างไฟล์ Networking/UI/UM_ConnectionUI.cs แล้วคัดลอก 2.1.1 → 2.1.4 UI ห้ามเรียก NetworkManager โดยตรง",
                () => Lab02Checks.TypesExist("UM_ConnectionUI"),
                Script("UI/UM_ConnectionUI.cs", "Lab Sheet 2.1")));

            steps.Add(Auto("2.2", "M2", "เพิ่ม UM_ConnectionUI บน HUD_Canvas และผูก 8 ช่อง",
                "Provider = NetworkManager · Panel Root = ConnectionPanel · Btn Host/Client/Server Only/Disconnect = Btn_Host/Btn_Client/Btn_Server/Btn_Disconnect · " +
                "Input Ip Address = Input_IpAddress · Text Status = Text_Status (Lab Sheet 2.2)",
                Lab02Checks.ConnectionUiBound,
                ("เปิดฉาก 02-UM-Arena-Online", OpenArena),
                ("เลือก HUD_Canvas", () => SelectInScene("HUD_Canvas"))));

            steps.Add(Manual("C2", "M2", "Checkpoint 2",
                "กด Play: เห็น Status: Offline → กด HOST ได้ Mirror Server Started. และ State Changed: Connecting → InRoom, แผงหาย เหลือ DISCONNECT, " +
                "ยังไม่มีตัวละครเกิด · กด DISCONNECT แล้วกลับเป็น Offline · กด SERVER ได้ InRoom ทันที"));

            // ---------------- M3 ----------------
            steps.Add(Auto("3.1", "M3", "UM_PlayerNetworkController (#8)",
                "สร้างไฟล์ Networking/Player/UM_PlayerNetworkController.cs แล้วคัดลอก 3.1.1 → 3.1.4",
                () => Lab02Checks.TypesExist("UM_PlayerNetworkController"),
                Script("Player/UM_PlayerNetworkController.cs", "Lab Sheet 3.1")));

            steps.Add(Auto("3.2", "M3", "เพิ่ม OnServerAddPlayer ใน UM_NetworkManager",
                "วาง OnServerAddPlayer() และ FindFreePlayerIndex() ต่อจาก OnStopServer() ก่อนปิดคลาส (Lab Sheet 3.2)",
                () => Combine(
                    Lab02Checks.DeclaredMethod("UM_NetworkManager", "OnServerAddPlayer", isPublic: true, isStatic: false),
                    Lab02Checks.DeclaredMethod("UM_NetworkManager", "FindFreePlayerIndex", isPublic: false, isStatic: true)),
                ("เลือกไฟล์ UM_NetworkManager.cs", () => Ping(Lab02Checks.NetworkingDir + "/UM_NetworkManager.cs"))));

            steps.Add(Auto("3.4", "M3", "NetworkRoleProbe (#9)",
                "สร้างไฟล์ Networking/Player/NetworkRoleProbe.cs แล้วคัดลอกโค้ดใน 3.4 (ใช้สังเกต isServer / isClient / isLocalPlayer / isOwned)",
                () => Lab02Checks.TypesExist("NetworkRoleProbe"),
                Script("Player/NetworkRoleProbe.cs", "Lab Sheet 3.4")));

            steps.Add(Auto("3.5.1", "M3", "ตั้งค่า Prefab UM_Player",
                "เพิ่มที่ Root: UM_PlayerNetworkController (ได้ NetworkIdentity ให้เอง), NetworkTransformReliable และ NetworkAnimator (Sync Direction = Client To Server ทั้งคู่), " +
                "NetworkRoleProbe · ThirdPersonController, StarterAssetsInputs, PlayerInput ต้องปิดไว้ (Lab Sheet 3.5.1)",
                Lab02Checks.PlayerPrefabSetup,
                ("เปิด Prefab UM_Player", OpenPlayerPrefab)));

            steps.Add(Auto("3.5.2", "M3", "NetworkStartPosition บนจุดเกิด",
                "เลือก SpawnPoint_P1–P4 (ใต้ SpawnPoints) แล้วเพิ่ม NetworkStartPosition ทุกจุด (Lab Sheet 3.5.2)",
                Lab02Checks.SpawnPointsSetup,
                ("เปิดฉาก 02-UM-Arena-Online", OpenArena),
                ("เลือก SpawnPoints", () => SelectInScene("SpawnPoints"))));

            steps.Add(Auto("3.5.3", "M3", "ตั้ง Player Prefab ที่ NetworkManager",
                "ที่ UM_NetworkManager ใส่ Player Prefab = UM_Player แล้วติ๊ก Auto Create Player กลับ (Lab Sheet 3.5.3)",
                Lab02Checks.ManagerPlayerSetup,
                ("เปิดฉาก 02-UM-Arena-Online", OpenArena),
                ("เลือก NetworkManager", () => SelectInScene("NetworkManager"))));

            steps.Add(Manual("3.6", "M3", "ทดสอบ Host + Client ด้วย MPM",
                "Window > Multiplayer > Multiplayer Play Mode เปิด Virtual Player 1 ตัว · Editor หลักกด HOST (Player_1 สีน้ำเงิน) · " +
                "Virtual Player กด JOIN ที่ localhost (Player_2 สีแดง) · กด WASD ทีละจอ แล้วกด DISCONNECT บน Client"));

            steps.Add(Manual("C3", "M3", "Checkpoint 3",
                "สองจอเห็นตัวละครของกันและกัน ควบคุมได้เฉพาะตัวเอง เมื่อ Client Disconnect ตัวละครหายจากทุกจอ " +
                "และจด Log ของ [RoleProbe] ไว้ตอบแบบทดสอบสัปดาห์ที่ 2 แล้ว commit งาน"));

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
            if (!File.Exists(Lab02Checks.ArenaScenePath))
            {
                Debug.LogWarning("[Lab02 Tutorial] ไม่พบฉาก " + Lab02Checks.ArenaScenePath);
                return;
            }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                EditorSceneManager.OpenScene(Lab02Checks.ArenaScenePath);
            }
        }

        private static void SelectInScene(string objectName)
        {
            if (!Lab02Checks.ArenaOpen)
            {
                Debug.LogWarning("[Lab02 Tutorial] เปิดฉาก 02-UM-Arena-Online ก่อน");
                return;
            }
            var go = Lab02Checks.FindInScene(objectName);
            if (go == null)
            {
                Debug.LogWarning($"[Lab02 Tutorial] ไม่พบวัตถุ '{objectName}' ในฉาก");
                return;
            }
            Selection.activeGameObject = go;
            EditorGUIUtility.PingObject(go);
        }

        private static void OpenPlayerPrefab()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Lab02Checks.PlayerPrefabPath);
            if (prefab != null) AssetDatabase.OpenAsset(prefab);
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
            string assetPath = $"{Lab02Checks.NetworkingDir}/{relativePath}";
            if (File.Exists(assetPath))
            {
                Ping(assetPath);
                return;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(assetPath) ?? Lab02Checks.NetworkingDir);
            File.WriteAllText(assetPath, $"// วางโค้ดจาก {section} ในไฟล์นี้ (แทนที่บรรทัดนี้)\n");
            AssetDatabase.ImportAsset(assetPath);
            Ping(assetPath);
        }
    }
}
