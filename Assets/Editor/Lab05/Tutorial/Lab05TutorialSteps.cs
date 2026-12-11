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
    /// รายการขั้นตอนของ Lab 05 ตามลำดับใน lab_05.md — เนื้อหาโค้ดอยู่ใน Lab Sheet (ไม่ซ้ำที่นี่)
    /// Tutorial นี้ทำหน้าที่ "บอกขั้นที่ต้องทำ" และ "ตรวจผล" เท่านั้น
    /// </summary>
    internal static class Lab05TutorialSteps
    {
        public static readonly string[] ModuleOrder = { "0", "M1", "M2", "M3" };

        public static string ModuleTitle(string module) => module switch
        {
            "0" => "Step 0 · เตรียมโปรเจกต์",
            "M1" => "M1 · Stamina: [Command] รายงาน + [SyncVar] กระจาย",
            "M2" => "M2 · Health: Server เปลี่ยน HP + [SyncVar(hook)]",
            "M3" => "M3 · การตาย: State + Event",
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
                "ใช้โปรเจกต์ Lab 04 ที่ทำเสร็จแล้ว (Mirror ติดตั้งไว้แล้ว) หรือโปรเจกต์ starter ของ Lab 05 (ติดตั้งอัตโนมัติจาก Packages/manifest.json) (Lab Sheet: Step 0)",
                Lab05Checks.MirrorInstalled,
                ("เปิด Package Manager", OpenPackageManager)));

            steps.Add(Auto("0.2", "0", "ติดตั้ง Multiplayer Play Mode (ไม่บังคับ)",
                "com.unity.multiplayer.playmode@3.0.0 ใช้ทดสอบ Host + Client ใน Editor เดียว — Lab นี้ต้องใช้ Virtual Player 2 ตัวในการทดลองผู้เล่นเข้าทีหลัง",
                Lab05Checks.MpmInstalled, optional: true));

            steps.Add(Auto("0.3", "0", "โปรเจกต์ Compile ผ่าน",
                "รอ Unity Import starter package และ Compile จนจบ Console ต้องไม่มี Error",
                Lab05Checks.Compiles));

            steps.Add(Auto("0.4", "0", "ระบบ RPC ของ Lab 04 ครบ",
                "ต้องมี UM_HitReceiver, UM_PlayerCombat และทั้งสองคอมโพเนนต์บน UM_Player.prefab (เฉลย Lab 04)",
                Lab05Checks.Lab04BaseReady));

            steps.Add(Auto("0.5", "0", "เปิดฉาก 02-UM-Arena-Online และตรวจ HUD",
                "starter มี PlayerHUDView บน HUD_Canvas พร้อมช่องแถบเลือด/Stamina ของผู้เล่น 4 คนแล้ว (ไม่ต้องสร้างเอง)",
                Lab05Checks.HudScaffoldReady,
                ("เปิดฉาก 02-UM-Arena-Online", OpenArena),
                ("เลือก HUD_Canvas", () => SelectInScene("HUD_Canvas"))));

            steps.Add(Manual("C0", "0", "ทบทวน Lab 04",
                "เปิด MPM: J/K/L ทำงานตาม Lab 04 · แถบบน HUD ยังไม่ขยับ · นึกถึงการทดลองท้าย Lab 04 — ผู้เล่นที่เข้าทีหลังไม่รู้ว่าใครโดนไปเท่าไร Lab นี้จะแก้ด้วย [SyncVar]"));

            // ---------------- M1 ----------------
            steps.Add(Auto("1.1", "M1", "UM_PlayerStamina — ทำนาย + รายงาน + SyncVar (#1)",
                "สร้างไฟล์ Networking/Player/UM_PlayerStamina.cs แล้วคัดลอกโค้ดใน 1.1 (TickLocal → [Command] CmdReportStamina → [SyncVar(hook)] _syncedStamina)",
                () => Combine(
                    Lab05Checks.TypesExist("UM_PlayerStamina"),
                    Lab05Checks.SyncVarField("UM_PlayerStamina", "_syncedStamina"),
                    Lab05Checks.DeclaredMethod("UM_PlayerStamina", "CmdReportStamina", isPublic: false, isStatic: false)),
                Script("Player/UM_PlayerStamina.cs", "Lab Sheet 1.1")));

            steps.Add(Auto("1.2", "M1", "แก้ UM_PlayerNetworkController ให้วิ่งตาม Stamina (#2)",
                "เพิ่ม field _stamina, GetComponent ใน Awake และให้ SprintInput ใช้ผลของ TickLocal() ใน ProcessInput (Lab Sheet 1.2)",
                () => Lab05Checks.DeclaredField("UM_PlayerNetworkController", "_stamina"),
                ("เลือกไฟล์ UM_PlayerNetworkController.cs", () => Ping(Lab05Checks.NetworkingDir + "/Player/UM_PlayerNetworkController.cs"))));

            steps.Add(Auto("1.3", "M1", "เพิ่ม UM_PlayerStamina บน Prefab UM_Player",
                "เปิด Prefab UM_Player แล้ว Add Component: UM_PlayerStamina ที่ Root (Lab Sheet 1.3)",
                () => Lab05Checks.PlayerHas("UM_PlayerStamina"),
                ("เปิด Prefab UM_Player", OpenPlayerPrefab)));

            steps.Add(Manual("C1", "M1", "Checkpoint 1",
                "MPM: กด Shift ค้างขณะเดิน → แถบ Stamina ของตัวเองลดทันที อีกจอเห็นลดตามมา · วิ่งจนหมดแล้ววิ่งไม่ได้ · อธิบายได้ว่าทำไม Hook ข้ามเครื่องเจ้าของ (isLocalPlayer)"));

            // ---------------- M2 ----------------
            steps.Add(Auto("2.1", "M2", "UM_Health — HP เป็น SyncVar (#3)",
                "สร้างไฟล์ Networking/Combat/UM_Health.cs แล้วคัดลอกโค้ดใน 2.1 ([SyncVar(hook = nameof(OnHealthChanged))] _currentHealth, [Server] ServerTakeDamage, IsDead)",
                () => Combine(
                    Lab05Checks.TypesExist("UM_Health"),
                    Lab05Checks.SyncVarField("UM_Health", "_currentHealth"),
                    Lab05Checks.DeclaredMethod("UM_Health", "ServerTakeDamage", isPublic: true, isStatic: false)),
                Script("Combat/UM_Health.cs", "Lab Sheet 2.1")));

            steps.Add(Auto("2.2", "M2", "แก้ UM_HitReceiver ให้ส่งดาเมจต่อให้ UM_Health (#4)",
                "เพิ่ม field _health แล้วให้ ApplyDamage เรียก ServerTakeDamage และอ่าน CurrentHealth/MaxHealth/IsDead จาก UM_Health (Lab Sheet 2.2)",
                () => Lab05Checks.DeclaredField("UM_HitReceiver", "_health"),
                ("เลือกไฟล์ UM_HitReceiver.cs", () => Ping(Lab05Checks.NetworkingDir + "/Combat/UM_HitReceiver.cs"))));

            steps.Add(Auto("2.3", "M2", "แก้ UM_PlayerNetworkController ให้แจ้ง HUD ตอนเกิด (#2 ส่วนที่สอง)",
                "เพิ่ม field _health และเรียก PublishHealth() / PublishStamina() ใน OnStartClient — Hook ไม่ทำงานกับค่าเริ่มต้นตอน Spawn (Lab Sheet 2.3)",
                () => Lab05Checks.DeclaredField("UM_PlayerNetworkController", "_health"),
                ("เลือกไฟล์ UM_PlayerNetworkController.cs", () => Ping(Lab05Checks.NetworkingDir + "/Player/UM_PlayerNetworkController.cs"))));

            steps.Add(Auto("2.4", "M2", "เพิ่ม UM_Health บน Prefab UM_Player",
                "เปิด Prefab UM_Player แล้ว Add Component: UM_Health ที่ Root (Max Health 100) (Lab Sheet 2.4)",
                () => Lab05Checks.PlayerHas("UM_PlayerStamina", "UM_Health"),
                ("เปิด Prefab UM_Player", OpenPlayerPrefab)));

            steps.Add(Manual("C2", "M2", "Checkpoint 2",
                "ตีโดนแล้วแถบเลือดลดตรงกันทุกจอ · ทำการทดลองท้าย Lab 04 ซ้ำ: ตีกันก่อนแล้วให้ Virtual Player คนที่ 2 เข้าทีหลัง → เห็น HP ปัจจุบันถูกต้อง"));

            // ---------------- M3 ----------------
            steps.Add(Auto("3.1", "M3", "UM_Health — เหตุการณ์ตาย (#3 ส่วนที่สอง)",
                "แทนที่ ServerTakeDamage แล้วเพิ่ม [ClientRpc] RpcOnDefeated ตามโค้ดใน 3.1 (Defeat VFX เป็น Event ส่วน 'ตายอยู่' เป็น State จาก HP)",
                () => Lab05Checks.DeclaredMethod("UM_Health", "RpcOnDefeated", isPublic: false, isStatic: false),
                ("เลือกไฟล์ UM_Health.cs", () => Ping(Lab05Checks.NetworkingDir + "/Combat/UM_Health.cs"))));

            steps.Add(Auto("3.2", "M3", "คนตายทำอะไรไม่ได้ (#2 ส่วนที่สาม, #5, #6)",
                "UM_PlayerNetworkController หยุดรับ Input เมื่อ IsDead · UM_PlayerCombat เพิ่ม CanAct() · UM_PlayerProjectileSpawner ปฏิเสธคนตาย (Lab Sheet 3.2–3.3)",
                () => Combine(
                    Lab05Checks.DeclaredMethod("UM_PlayerCombat", "CanAct", isPublic: false, isStatic: false),
                    Lab05Checks.DeclaredField("UM_PlayerProjectileSpawner", "_health")),
                ("เลือกไฟล์ UM_PlayerCombat.cs", () => Ping(Lab05Checks.NetworkingDir + "/Combat/UM_PlayerCombat.cs"))));

            steps.Add(Manual("3.3", "M3", "ทดสอบ T1–T7",
                "ตีจน HP = 0 → ผู้ตายขยับ/โจมตี/ยิงไม่ได้ และ Defeat VFX ครั้งเดียวทุกจอ · ผู้ตายกด J → 'Rejected by Server: You are dead' · " +
                "ผู้เล่นที่เข้าทีหลังเห็นคนตายเป็น HP 0 แต่ไม่เห็น Defeat VFX ย้อนหลัง"));

            steps.Add(Manual("C3", "M3", "Checkpoint 3",
                "เติมตาราง State vs Event ท้ายใบงาน (HP, Stamina, ตาย/ไม่ตาย, โดนตี, Defeat VFX, PlayerIndex) แล้ว commit งาน"));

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
            if (!File.Exists(Lab05Checks.ArenaScenePath))
            {
                Debug.LogWarning("[Lab05 Tutorial] ไม่พบฉาก " + Lab05Checks.ArenaScenePath);
                return;
            }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                EditorSceneManager.OpenScene(Lab05Checks.ArenaScenePath);
            }
        }

        private static void SelectInScene(string objectName)
        {
            if (!Lab05Checks.ArenaOpen)
            {
                Debug.LogWarning("[Lab05 Tutorial] เปิดฉาก 02-UM-Arena-Online ก่อน");
                return;
            }
            var go = Lab05Checks.FindInScene(objectName);
            if (go == null)
            {
                Debug.LogWarning($"[Lab05 Tutorial] ไม่พบวัตถุ '{objectName}' ในฉาก");
                return;
            }
            Selection.activeGameObject = go;
            EditorGUIUtility.PingObject(go);
        }

        private static void OpenPlayerPrefab()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Lab05Checks.PlayerPrefabPath);
            if (prefab != null) AssetDatabase.OpenAsset(prefab);
            else Debug.LogWarning("[Lab05 Tutorial] ไม่พบ " + Lab05Checks.PlayerPrefabPath);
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
            string assetPath = $"{Lab05Checks.NetworkingDir}/{relativePath}";
            if (File.Exists(assetPath))
            {
                Ping(assetPath);
                return;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(assetPath) ?? Lab05Checks.NetworkingDir);
            File.WriteAllText(assetPath, $"// วางโค้ดจาก {section} ในไฟล์นี้ (แทนที่บรรทัดนี้)\n");
            AssetDatabase.ImportAsset(assetPath);
            Ping(assetPath);
        }
    }
}
