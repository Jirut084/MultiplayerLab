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
    /// รายการขั้นตอนของ Lab 06 ตามลำดับใน lab_06.md — เนื้อหาโค้ดอยู่ใน Lab Sheet (ไม่ซ้ำที่นี่)
    /// Tutorial นี้ทำหน้าที่ "บอกขั้นที่ต้องทำ" และ "ตรวจผล" เท่านั้น
    /// </summary>
    internal static class Lab06TutorialSteps
    {
        public static readonly string[] ModuleOrder = { "0", "M1", "M2", "M3" };

        public static string ModuleTitle(string module) => module switch
        {
            "0" => "Step 0 · เตรียมโปรเจกต์",
            "M1" => "M1 · NetworkMessage & Broadcast Service",
            "M2" => "M2 · Chat UI, Connector & Typing Block",
            "M3" => "M3 · Server Validation",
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
                "ใช้โปรเจกต์ Lab 05 ที่ทำเสร็จแล้ว (Mirror ติดตั้งไว้แล้ว) หรือโปรเจกต์ starter ของ Lab 06 (Lab Sheet: Step 0)",
                Lab06Checks.MirrorInstalled,
                ("เปิด Package Manager", OpenPackageManager)));

            steps.Add(Auto("0.2", "0", "ติดตั้ง Multiplayer Play Mode (ไม่บังคับ)",
                "com.unity.multiplayer.playmode@3.0.0 ใช้ทดสอบ Host + Client ใน Editor เดียว — Lab นี้ใช้ Virtual Player 2 ตัวเพื่อทดสอบผู้รับ Others",
                Lab06Checks.MpmInstalled, optional: true));

            steps.Add(Auto("0.3", "0", "โปรเจกต์ Compile ผ่าน",
                "รอ Unity Import starter package และ Compile จนจบ Console ต้องไม่มี Error",
                Lab06Checks.Compiles));

            steps.Add(Auto("0.4", "0", "ระบบ State ของ Lab 05 ครบ",
                "ต้องมี UM_Health, UM_PlayerStamina และทั้งสองคอมโพเนนต์บน UM_Player.prefab (เฉลย Lab 05)",
                Lab06Checks.Lab05BaseReady));

            steps.Add(Auto("0.5", "0", "scaffold แชตพร้อม และเปิดฉาก",
                "starter มี UI/ChatUIManager.cs และ Prefabs/UI/Canvas-Chat.prefab (UI ผูกไว้แล้ว ไม่ต้องสร้างเอง) · เปิดฉาก 02-UM-Arena-Online ค้างไว้",
                () => Combine(Lab06Checks.ChatScaffoldReady(), Lab06Checks.ArenaSceneReady()),
                ("เปิดฉาก 02-UM-Arena-Online", OpenArena)));

            steps.Add(Manual("C0", "0", "ทบทวน Lab 05",
                "เปิด MPM: ทุกอย่างของ Lab 5 ทำงาน · ยังไม่มีกล่องแชต · นึกถึง Lab 4 — RPC ต้องมีวัตถุเครือข่ายเป็นปลายทาง แชตไม่ผูกกับตัวละครใด Lab นี้จึงใช้ NetworkMessage"));

            // ---------------- M1 ----------------
            steps.Add(Auto("1.1", "M1", "สัญญากลาง: NetworkInterfaces.cs (#1)",
                "สร้างไฟล์ Scripts/Core/NetworkInterfaces.cs แล้วคัดลอกโค้ดใน 1.1 (enum NetworkEventCode : byte + interface INetworkBroadcastService)",
                Lab06Checks.BroadcastContractsExist,
                ("เลือกโฟลเดอร์ Scripts/Core", () => Ping(Lab06Checks.ScriptsDir + "/Core"))));

            steps.Add(Auto("1.2", "M1", "UM_ChatBroadcastService — Message + Handler + Routing (#2)",
                "สร้างไฟล์ Networking/Broadcast/UM_ChatBroadcastService.cs แล้วคัดลอกโค้ดใน 1.2 (UMChatNetworkMessage, RegisterHandler, [Command(requiresAuthority = false)] CmdBroadcastMessage)",
                () => Combine(
                    Lab06Checks.TypesExist("UM_ChatBroadcastService"),
                    Lab06Checks.DeclaredMethod("UM_ChatBroadcastService", "CmdBroadcastMessage", isPublic: false, isStatic: false)),
                Script("Broadcast/UM_ChatBroadcastService.cs", "Lab Sheet 1.2")));

            steps.Add(Auto("1.3", "M1", "GameManager เป็น Scene Object + Service",
                "เลือก GameManager ในฉาก → Add Component: NetworkIdentity และ UM_ChatBroadcastService (Lab Sheet 1.3)",
                Lab06Checks.ServiceOnGameManager,
                ("เปิดฉาก 02-UM-Arena-Online", OpenArena),
                ("เลือก GameManager", () => SelectInScene(Lab06Checks.GameManagerName))));

            steps.Add(Manual("C1", "M1", "Checkpoint 1",
                "MPM: Host + Client เชื่อมต่อได้โดยไม่มี Error/Warning ของ Mirror · อธิบายได้ว่าทำไม Command ต้อง requiresAuthority = false และ Server รู้ผู้ส่งจาก sender.identity"));

            // ---------------- M2 ----------------
            steps.Add(Auto("2.1", "M2", "UM_ChatConnector — UI ↔ Service (#3)",
                "สร้างไฟล์ Networking/Broadcast/UM_ChatConnector.cs แล้วคัดลอกโค้ดใน 2.1 (สีข้อความ, ข้อความระบบจาก OnSystemNotification)",
                () => Lab06Checks.TypesExist("UM_ChatConnector"),
                Script("Broadcast/UM_ChatConnector.cs", "Lab Sheet 2.1")));

            steps.Add(Auto("2.2", "M2", "แก้ UM_PlayerNetworkController ให้หยุดขณะพิมพ์ (#4)",
                "เพิ่ม _typingBlocked, HandleTypingChanged และ subscribe ChatUIManager.OnTypingChanged (Lab Sheet 2.2)",
                () => Combine(
                    Lab06Checks.DeclaredField("UM_PlayerNetworkController", "_typingBlocked"),
                    Lab06Checks.DeclaredMethod("UM_PlayerNetworkController", "HandleTypingChanged", isPublic: false, isStatic: false)),
                ("เลือกไฟล์ UM_PlayerNetworkController.cs", () => Ping(Lab06Checks.NetworkingDir + "/Player/UM_PlayerNetworkController.cs"))));

            steps.Add(Auto("2.3", "M2", "วาง Canvas-Chat ในฉาก + Connector",
                "ลาก Prefabs/UI/Canvas-Chat ลงฉาก ตั้งชื่อ Canvas_Chat → Add Component: UM_ChatConnector แล้วลาก GameManager ใส่ช่อง Service (Lab Sheet 2.3)",
                Lab06Checks.ChatCanvasInScene,
                ("เปิดฉาก 02-UM-Arena-Online", OpenArena),
                ("เลือก Prefab Canvas-Chat", () => Ping(Lab06Checks.ChatPrefabPath))));

            steps.Add(Manual("C2", "M2", "Checkpoint 2",
                "MPM (Virtual Player 2 ตัว): All ทุกเครื่องได้รับ ของตัวเองสีเขียว · Others ผู้ส่งไม่ได้รับ · Host ได้เฉพาะ Host + ผู้ส่ง · ข้อความระบบสีเหลือง · กด Enter แล้วพิมพ์ wasd ตัวละครไม่ขยับ"));

            // ---------------- M3 ----------------
            steps.Add(Auto("3.1", "M3", "Server Validation (#2 ส่วนที่สอง)",
                "เพิ่ม MinChatInterval, ServerAcceptMessage และเรียกใน CmdBroadcastMessage ตามโค้ดใน 3.1 (จำกัดอัตรา, ตัด Rich Text, ตัดความยาวบน Server)",
                () => Lab06Checks.DeclaredMethod("UM_ChatBroadcastService", "ServerAcceptMessage", isPublic: false, isStatic: false),
                ("เลือกไฟล์ UM_ChatBroadcastService.cs", () => Ping(Lab06Checks.NetworkingDir + "/Broadcast/UM_ChatBroadcastService.cs"))));

            steps.Add(Manual("3.2", "M3", "ทดสอบ T1–T7",
                "ส่ง <color=red>hack</color> → แสดงเป็นข้อความธรรมดา · ส่งรัว 5 ข้อความใน 1 วินาที → Server ทิ้งบางข้อความและแจ้งเฉพาะผู้ส่ง · ผู้เล่นที่เข้าทีหลังไม่เห็นแชตเก่า"));

            steps.Add(Manual("C3", "M3", "Checkpoint 3",
                "อธิบายได้ว่าทำไมต้องตรวจซ้ำบน Server ทั้งที่ Client ตัดความยาวแล้ว และทำไมแชตเก่าไม่ถึงผู้เข้าทีหลัง (Message ไม่มี Cache) แล้ว commit งาน"));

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
            if (!File.Exists(Lab06Checks.ArenaScenePath))
            {
                Debug.LogWarning("[Lab06 Tutorial] ไม่พบฉาก " + Lab06Checks.ArenaScenePath);
                return;
            }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                EditorSceneManager.OpenScene(Lab06Checks.ArenaScenePath);
            }
        }

        private static void SelectInScene(string objectName)
        {
            if (!Lab06Checks.ArenaOpen)
            {
                Debug.LogWarning("[Lab06 Tutorial] เปิดฉาก 02-UM-Arena-Online ก่อน");
                return;
            }
            var go = Lab06Checks.FindInScene(objectName);
            if (go == null)
            {
                Debug.LogWarning($"[Lab06 Tutorial] ไม่พบวัตถุ '{objectName}' ในฉาก");
                return;
            }
            Selection.activeGameObject = go;
            EditorGUIUtility.PingObject(go);
        }

        private static void OpenPlayerPrefab()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Lab06Checks.PlayerPrefabPath);
            if (prefab != null) AssetDatabase.OpenAsset(prefab);
            else Debug.LogWarning("[Lab06 Tutorial] ไม่พบ " + Lab06Checks.PlayerPrefabPath);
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
            string assetPath = $"{Lab06Checks.NetworkingDir}/{relativePath}";
            if (File.Exists(assetPath))
            {
                Ping(assetPath);
                return;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(assetPath) ?? Lab06Checks.NetworkingDir);
            File.WriteAllText(assetPath, $"// วางโค้ดจาก {section} ในไฟล์นี้ (แทนที่บรรทัดนี้)\n");
            AssetDatabase.ImportAsset(assetPath);
            Ping(assetPath);
        }
    }
}
