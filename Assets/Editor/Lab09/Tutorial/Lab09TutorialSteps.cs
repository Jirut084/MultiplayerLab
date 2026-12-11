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
    /// รายการขั้นตอนของ Lab 09 ตามลำดับใน lab_09.md — เนื้อหาโค้ดอยู่ใน Lab Sheet (ไม่ซ้ำที่นี่)
    /// Tutorial นี้ทำหน้าที่ "บอกขั้นที่ต้องทำ" และ "ตรวจผล" เท่านั้น
    /// </summary>
    internal static class Lab09TutorialSteps
    {
        public static readonly string[] ModuleOrder = { "0", "M1", "M2", "M3" };

        public static string ModuleTitle(string module) => module switch
        {
            "0" => "Step 0 · เตรียมโปรเจกต์ + Latency",
            "M1" => "M1 · Movement Validation & Correction",
            "M2" => "M2 · Action Validation",
            "M3" => "M3 · Co-op Base Defense",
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
                "ใช้โปรเจกต์ Lab 08 ที่ทำเสร็จแล้ว (Mirror ติดตั้งไว้แล้ว) หรือโปรเจกต์ starter ของ Lab 09 (Lab Sheet: Step 0)",
                Lab09Checks.MirrorInstalled,
                ("เปิด Package Manager", OpenPackageManager)));

            steps.Add(Auto("0.2", "0", "ติดตั้ง Multiplayer Play Mode (ไม่บังคับ)",
                "com.unity.multiplayer.playmode@3.0.0 — Lab นี้ทดสอบการโกงบนจอ Client",
                Lab09Checks.MpmInstalled, optional: true));

            steps.Add(Auto("0.3", "0", "โปรเจกต์ Compile ผ่าน",
                "รอ Unity Import starter package และ Compile จนจบ Console ต้องไม่มี Error",
                Lab09Checks.Compiles));

            steps.Add(Auto("0.4", "0", "ระบบของ Lab 08 ครบ",
                "ต้องมี UM_AINetworkHandler, UM_NetworkAIAgent, UM_AIWaveSpawner และ UM_BaseObjective (เฉลย Lab 08)",
                Lab09Checks.Lab08BaseReady));

            steps.Add(Auto("0.5", "0", "เปิดฉาก และตรวจ scaffold ของ Lab 09",
                "starter มีปุ่มโกงจำลอง (DevCheatInput: F1 / F2) บน UM_Player, บรรทัดเวฟ/ฐานบน HUD และ Prefab BaseObjective",
                Lab09Checks.Lab09ScaffoldReady,
                ("เปิดฉาก 03-UM-BaseDefense", OpenArena),
                ("เลือก Prefab UM_Player", () => Ping(Lab09Checks.PlayerPrefabPath))));

            steps.Add(Manual("C0", "0", "Latency + ทดลองโกง",
                "เปิด Latency Simulation (Lab Sheet 0.2) แล้วเล่นดูผลของ Latency · กด F1 แล้ววิ่ง / F2 วาร์ป บนจอ Client — Server ยังยอมรับทุกอย่าง (ยังไม่มีการตรวจ)"));

            // ---------------- M1 ----------------
            steps.Add(Auto("1.1", "M1", "UM_ServerValidator — ตรวจตำแหน่ง (#1)",
                "สร้างไฟล์ Networking/Security/UM_ServerValidator.cs แล้วคัดลอกโค้ดใน 1.1 (ValidateMovement, ResetTracking, ClearPlayer)",
                () => Combine(
                    Lab09Checks.TypesExist("UM_ServerValidator"),
                    Lab09Checks.DeclaredMethod("UM_ServerValidator", "ValidateMovement", isPublic: true, isStatic: false)),
                Script("Security/UM_ServerValidator.cs", "Lab Sheet 1.1")));

            steps.Add(Auto("1.2", "M1", "ดึงผู้เล่นกลับใน UM_PlayerNetworkController (#2)",
                "เพิ่มการตรวจทุก 0.5 วินาที, ServerCorrectPosition + RpcCorrectPosition และ ResetTracking ตอนรีเซ็ตรอบ (Lab Sheet 1.2)",
                () => Combine(
                    Lab09Checks.DeclaredMethod("UM_PlayerNetworkController", "ServerCorrectPosition", isPublic: false, isStatic: false),
                    Lab09Checks.DeclaredMethod("UM_PlayerNetworkController", "RpcCorrectPosition", isPublic: false, isStatic: false)),
                ("เลือกไฟล์ UM_PlayerNetworkController.cs", () => Ping(Lab09Checks.NetworkingDir + "/Player/UM_PlayerNetworkController.cs"))));

            steps.Add(Auto("1.3", "M1", "เพิ่ม UM_ServerValidator บน GameManager",
                "เลือก GameManager ในฉาก → Add Component: UM_ServerValidator (Lab Sheet 1.3)",
                Lab09Checks.ValidatorOnGameManager,
                ("เปิดฉาก 03-UM-BaseDefense", OpenArena),
                ("เลือก GameManager", () => SelectInScene(Lab09Checks.GameManagerName))));

            steps.Add(Manual("C1", "M1", "Checkpoint 1",
                "บนจอ Client: F1 แล้ววิ่ง (Shift) → Server เตือน exceeded max speed และดึงกลับ · F2 → ถูกดึงกลับก่อนวาร์ป · เดิน/วิ่งปกติไม่โดน · จบรอบแล้ววาร์ปกลับจุดเกิดไม่ถูกเตือน"));

            // ---------------- M2 ----------------
            steps.Add(Auto("2.1", "M2", "พักการกระทำ + ระยะปฏิสัมพันธ์ (#1 ส่วนที่สอง)",
                "เพิ่ม IsActionLocked() และ ValidateInteraction() ใน UM_ServerValidator (Lab Sheet 2.1)",
                () => Combine(
                    Lab09Checks.DeclaredMethod("UM_ServerValidator", "IsActionLocked", isPublic: true, isStatic: false),
                    Lab09Checks.DeclaredMethod("UM_ServerValidator", "ValidateInteraction", isPublic: true, isStatic: false)),
                Script("Security/UM_ServerValidator.cs", "Lab Sheet 2.1")));

            steps.Add(Auto("2.2", "M2", "ใช้ Validator ตอนโจมตีและเก็บไอเทม (#3)",
                "แก้ CanAct() ใน UM_PlayerCombat, CmdSpawnProjectile ใน UM_PlayerProjectileSpawner และ OnTriggerEnter ใน NetworkWorldEntity (Lab Sheet 2.2)",
                () => Lab09Checks.DeclaredField("NetworkWorldEntity", "_maxInteractionDistance"),
                ("เลือกไฟล์ NetworkWorldEntity.cs", () => Ping(Lab09Checks.NetworkingDir + "/World/NetworkWorldEntity.cs"))));

            steps.Add(Manual("C2", "M2", "Checkpoint 2",
                "F2 วาร์ปไปที่ไอเทม → เก็บไม่ได้ (Console Server: interacted from … rejected) · หลังถูกดึงกลับ กด J/K ภายใน 1.5 วินาที → Action locked · เดินไปเก็บตามปกติได้"));

            // ---------------- M3 ----------------
            steps.Add(Auto("3.1", "M3", "ตรวจ UM_BaseObjective (จาก Lab 08)",
                "ใช้ Networking/World/UM_BaseObjective.cs ที่สร้างไว้ใน Lab 08 (Lab Sheet 3.1)",
                () => Lab09Checks.TypesExist("UM_BaseObjective"),
                Script("World/UM_BaseObjective.cs", "Lab Sheet 3.1")));

            steps.Add(Auto("3.2", "M3", "กติกาทีมบน Server (#5)",
                "เพิ่ม Coop Mode, CanDamage() และ ICoopMatchHost ใน UM_GameStateManager แล้วต่อเข้ากับดาบ/กระสุน/บอท (Lab Sheet 3.2)",
                () => Combine(
                    Lab09Checks.DeclaredMethod("UM_GameStateManager", "CanDamage", isPublic: true, isStatic: true),
                    Lab09Checks.DeclaredField("UM_GameStateManager", "_coopMode")),
                ("เลือกไฟล์ UM_GameStateManager.cs", () => Ping(Lab09Checks.NetworkingDir + "/GameState/UM_GameStateManager.cs"))));

            steps.Add(Auto("3.3", "M3", "Prefab ฐานเป็นวัตถุเครือข่าย",
                "เปิด Prefabs/World/BaseObjective → Add Component: NetworkIdentity และ UM_BaseObjective (Lab Sheet 3.3)",
                Lab09Checks.BasePrefabNetworked,
                ("เลือก Prefab BaseObjective", () => Ping(Lab09Checks.BasePrefabPath))));

            steps.Add(Auto("3.4", "M3", "ฉาก 03-UM-BaseDefense",
                "ตั้งค่าฉาก 03-UM-BaseDefense: Coop Mode ✔ · Max Waves = 3 · วางฐาน · อยู่ใน Build Settings (Lab Sheet 3.4)",
                Lab09Checks.BaseDefenseSceneReady));

            steps.Add(Manual("C3", "M3", "Checkpoint 3",
                "ในฉาก 03-UM-BaseDefense: ตีเพื่อนไม่เข้า · บอทเดินไปตีฐาน HP ฐานลดทุกจอ · ฐานพังหรือตายหมด → DEFEAT · ล้างครบ 3 เวฟ → VICTORY · Host กด Restart ได้ · commit งาน"));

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
            if (!File.Exists(Lab09Checks.ArenaScenePath))
            {
                Debug.LogWarning("[Lab09 Tutorial] ไม่พบฉาก " + Lab09Checks.ArenaScenePath);
                return;
            }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                EditorSceneManager.OpenScene(Lab09Checks.ArenaScenePath);
            }
        }

        private static void SelectInScene(string objectName)
        {
            if (!Lab09Checks.ArenaOpen)
            {
                Debug.LogWarning("[Lab09 Tutorial] เปิดฉาก 03-UM-BaseDefense ก่อน");
                return;
            }
            var go = Lab09Checks.FindInScene(objectName);
            if (go == null)
            {
                Debug.LogWarning($"[Lab09 Tutorial] ไม่พบวัตถุ '{objectName}' ในฉาก");
                return;
            }
            Selection.activeGameObject = go;
            EditorGUIUtility.PingObject(go);
        }

        private static void OpenPlayerPrefab()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Lab09Checks.PlayerPrefabPath);
            if (prefab != null) AssetDatabase.OpenAsset(prefab);
            else Debug.LogWarning("[Lab09 Tutorial] ไม่พบ " + Lab09Checks.PlayerPrefabPath);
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
            string assetPath = $"{Lab09Checks.NetworkingDir}/{relativePath}";
            if (File.Exists(assetPath))
            {
                Ping(assetPath);
                return;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(assetPath) ?? Lab09Checks.NetworkingDir);
            File.WriteAllText(assetPath, $"// วางโค้ดจาก {section} ในไฟล์นี้ (แทนที่บรรทัดนี้)\n");
            AssetDatabase.ImportAsset(assetPath);
            Ping(assetPath);
        }
    }
}
