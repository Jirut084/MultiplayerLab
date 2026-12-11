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
    /// รายการขั้นตอนของ Lab 07 ตามลำดับใน lab_07.md — เนื้อหาโค้ดอยู่ใน Lab Sheet (ไม่ซ้ำที่นี่)
    /// Tutorial นี้ทำหน้าที่ "บอกขั้นที่ต้องทำ" และ "ตรวจผล" เท่านั้น
    /// </summary>
    internal static class Lab07TutorialSteps
    {
        public static readonly string[] ModuleOrder = { "0", "M1", "M2", "M3" };

        public static string ModuleTitle(string module) => module switch
        {
            "0" => "Step 0 · เตรียมโปรเจกต์",
            "M1" => "M1 · Match FSM + SyncVar Countdown",
            "M2" => "M2 · Safe Round Reset",
            "M3" => "M3 · Server World Spawning",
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
                "ใช้โปรเจกต์ Lab 06 ที่ทำเสร็จแล้ว (Mirror ติดตั้งไว้แล้ว) หรือโปรเจกต์ starter ของ Lab 07 (Lab Sheet: Step 0)",
                Lab07Checks.MirrorInstalled,
                ("เปิด Package Manager", OpenPackageManager)));

            steps.Add(Auto("0.2", "0", "ติดตั้ง Multiplayer Play Mode (ไม่บังคับ)",
                "com.unity.multiplayer.playmode@3.0.0 — Lab นี้ต้องมีผู้เล่นอย่างน้อย 2 คนจึงเริ่มแมตช์",
                Lab07Checks.MpmInstalled, optional: true));

            steps.Add(Auto("0.3", "0", "โปรเจกต์ Compile ผ่าน",
                "รอ Unity Import starter package และ Compile จนจบ Console ต้องไม่มี Error",
                Lab07Checks.Compiles));

            steps.Add(Auto("0.4", "0", "ระบบของ Lab 06 ครบ",
                "ต้องมี UM_ChatBroadcastService, UM_ChatConnector และระบบ HP ของ Lab 05 (เฉลย Lab 06)",
                Lab07Checks.Lab06BaseReady));

            steps.Add(Auto("0.5", "0", "เปิดฉาก และตรวจ HUD แมตช์ (scaffold)",
                "starter มี GameHUD + MatchResultView บน HUD_Canvas แล้ว (ไม่ต้องสร้าง UI เอง)",
                Lab07Checks.MatchHudScaffoldReady,
                ("เปิดฉาก 02-UM-Arena-Online", OpenArena),
                ("เลือก HUD_Canvas", () => SelectInScene("HUD_Canvas"))));

            steps.Add(Manual("C0", "0", "ทบทวน Lab 06",
                "เปิด MPM: ทุกอย่างของ Lab 6 ทำงาน · คนที่ตายแล้วยังตายอยู่ตลอด (ไม่มีรอบ) · Lab นี้เพิ่มสถานะแมตช์ รอบ และการรีเซ็ตรอบ"));

            // ---------------- M1 ----------------
            steps.Add(Auto("1.1", "M1", "UM_GameStateManager — สถานะแมตช์ที่ซิงก์ (#1)",
                "สร้างไฟล์ Networking/GameState/UM_GameStateManager.cs แล้วคัดลอกโค้ดใน 1.1 ([SyncVar(hook)] _currentMatchState, [SyncVar] _timeRemaining, SyncDictionary RoundWins, IMatchFlowHost)",
                () => Combine(
                    Lab07Checks.TypesExist("UM_GameStateManager"),
                    Lab07Checks.DeclaredField("UM_GameStateManager", "_currentMatchState"),
                    Lab07Checks.DeclaredField("UM_GameStateManager", "RoundWins")),
                Script("GameState/UM_GameStateManager.cs", "Lab Sheet 1.1")));

            steps.Add(Manual("1.2", "M1", "โจมตีได้เฉพาะช่วงแข่ง (#2)",
                "แก้ CanAct() ใน UM_PlayerCombat และ CmdSpawnProjectile ใน UM_PlayerProjectileSpawner ให้ตรวจ UM_GameStateManager.CombatAllowed (Lab Sheet 1.2)"));

            steps.Add(Auto("1.3", "M1", "เพิ่ม UM_GameStateManager บน GameManager",
                "เลือก GameManager ในฉาก → Add Component: UM_GameStateManager (NetworkIdentity มีจาก Lab 06 แล้ว) (Lab Sheet 1.3)",
                Lab07Checks.GameStateOnGameManager,
                ("เปิดฉาก 02-UM-Arena-Online", OpenArena),
                ("เลือก GameManager", () => SelectInScene(Lab07Checks.GameManagerName))));

            steps.Add(Manual("C1", "M1", "Checkpoint 1",
                "Host คนเดียว → Waiting for players · Client JOIN → Starting in 3-2-1 ตรงกันทุกจอ · โจมตีช่วง Countdown ถูกปฏิเสธ · ผู้เข้าทีหลังเห็นสถานะปัจจุบัน"));

            // ---------------- M2 ----------------
            steps.Add(Auto("2.1", "M2", "รีเซ็ต HP / Stamina / Combat (#3)",
                "เพิ่ม ServerResetHealth + ServerHeal ใน UM_Health, ServerResetStamina + RpcResetStamina ใน UM_PlayerStamina และ ServerResetCombat ใน UM_PlayerCombat (Lab Sheet 2.1)",
                () => Combine(
                    Lab07Checks.DeclaredMethod("UM_Health", "ServerResetHealth", isPublic: true, isStatic: false),
                    Lab07Checks.DeclaredMethod("UM_PlayerStamina", "ServerResetStamina", isPublic: true, isStatic: false),
                    Lab07Checks.DeclaredMethod("UM_PlayerCombat", "ServerResetCombat", isPublic: true, isStatic: false)),
                ("เลือกไฟล์ UM_Health.cs", () => Ping(Lab07Checks.NetworkingDir + "/Combat/UM_Health.cs"))));

            steps.Add(Auto("2.2", "M2", "ServerResetForRound ใน UM_PlayerNetworkController (#4)",
                "เพิ่ม TeleportCharacter, FixReliableDelta, ServerResetForRound และ RpcRoundReset (Lab Sheet 2.2)",
                () => Combine(
                    Lab07Checks.DeclaredMethod("UM_PlayerNetworkController", "ServerResetForRound", isPublic: true, isStatic: false),
                    Lab07Checks.DeclaredMethod("UM_PlayerNetworkController", "RpcRoundReset", isPublic: false, isStatic: false)),
                ("เลือกไฟล์ UM_PlayerNetworkController.cs", () => Ping(Lab07Checks.NetworkingDir + "/Player/UM_PlayerNetworkController.cs"))));

            steps.Add(Manual("C2", "M2", "Checkpoint 2",
                "แทนที่ ResetPlayersForRound ใน UM_GameStateManager (Lab Sheet 2.3) แล้วทดสอบ: ตีจนเหลือคนเดียว → +1 คะแนนทุกจอ · รอบใหม่ทุกคนเลือดเต็มที่จุดเกิด ขยับได้ ไม่ดีดกลับ · ชนะครบ 2 รอบ → Host กด Restart ได้"));

            // ---------------- M3 ----------------
            steps.Add(Auto("3.1", "M3", "NetworkWorldEntity + ServerWorldSpawner (#5, #6)",
                "สร้าง Networking/World/NetworkWorldEntity.cs และ ServerWorldSpawner.cs ตามโค้ดใน 3.1–3.2",
                () => Lab07Checks.TypesExist("NetworkWorldEntity", "ServerWorldSpawner"),
                Script("World/NetworkWorldEntity.cs", "Lab Sheet 3.1"),
                Script("World/ServerWorldSpawner.cs", "Lab Sheet 3.2")));

            steps.Add(Auto("3.2", "M3", "Prefab ไอเทม + ลงทะเบียน",
                "เปิด Prefabs/World/WorldEntity_HealthPack → Add Component: NetworkWorldEntity แล้วลากใส่ Registered Spawnable Prefabs ของ NetworkManager (Lab Sheet 3.3)",
                Lab07Checks.HealthPackReady,
                ("เลือก Prefab WorldEntity_HealthPack", () => Ping(Lab07Checks.HealthPackPrefabPath)),
                ("เลือก NetworkManager", () => SelectInScene("NetworkManager"))));

            steps.Add(Auto("3.3", "M3", "วาง WorldSpawner ในฉาก",
                "สร้าง WorldSpawner (NetworkIdentity + ServerWorldSpawner) ใส่ Entity Prefab และ Spawn Points 4 จุด (Lab Sheet 3.4)",
                Lab07Checks.WorldSpawnerInScene,
                ("เปิดฉาก 02-UM-Arena-Online", OpenArena)));

            steps.Add(Manual("C3", "M3", "Checkpoint 3",
                "เพิ่มบรรทัดล้างไอเทมใน ResetPlayersForRound (Lab Sheet 3.5) แล้วทดสอบ: ไอเทมเกิดเฉพาะช่วงแข่ง · เก็บแล้ว HP +25 และหายทุกจอ · 2 คนชนพร้อมกันได้ผลคนเดียว · รอบใหม่ไอเทมเก่าถูกล้าง · commit งาน"));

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
            if (!File.Exists(Lab07Checks.ArenaScenePath))
            {
                Debug.LogWarning("[Lab07 Tutorial] ไม่พบฉาก " + Lab07Checks.ArenaScenePath);
                return;
            }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                EditorSceneManager.OpenScene(Lab07Checks.ArenaScenePath);
            }
        }

        private static void SelectInScene(string objectName)
        {
            if (!Lab07Checks.ArenaOpen)
            {
                Debug.LogWarning("[Lab07 Tutorial] เปิดฉาก 02-UM-Arena-Online ก่อน");
                return;
            }
            var go = Lab07Checks.FindInScene(objectName);
            if (go == null)
            {
                Debug.LogWarning($"[Lab07 Tutorial] ไม่พบวัตถุ '{objectName}' ในฉาก");
                return;
            }
            Selection.activeGameObject = go;
            EditorGUIUtility.PingObject(go);
        }

        private static void OpenPlayerPrefab()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Lab07Checks.PlayerPrefabPath);
            if (prefab != null) AssetDatabase.OpenAsset(prefab);
            else Debug.LogWarning("[Lab07 Tutorial] ไม่พบ " + Lab07Checks.PlayerPrefabPath);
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
            string assetPath = $"{Lab07Checks.NetworkingDir}/{relativePath}";
            if (File.Exists(assetPath))
            {
                Ping(assetPath);
                return;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(assetPath) ?? Lab07Checks.NetworkingDir);
            File.WriteAllText(assetPath, $"// วางโค้ดจาก {section} ในไฟล์นี้ (แทนที่บรรทัดนี้)\n");
            AssetDatabase.ImportAsset(assetPath);
            Ping(assetPath);
        }
    }
}
