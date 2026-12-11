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
    /// รายการขั้นตอนของ Lab 08 ตามลำดับใน lab_08.md — เนื้อหาโค้ดอยู่ใน Lab Sheet (ไม่ซ้ำที่นี่)
    /// Tutorial นี้ทำหน้าที่ "บอกขั้นที่ต้องทำ" และ "ตรวจผล" เท่านั้น
    /// </summary>
    internal static class Lab08TutorialSteps
    {
        public static readonly string[] ModuleOrder = { "0", "M1", "M2", "M3" };

        public static string ModuleTitle(string module) => module switch
        {
            "0" => "Step 0 · เตรียมโปรเจกต์",
            "M1" => "M1 · Server-Only AI + State Sync",
            "M2" => "M2 · Target Selection & Threat",
            "M3" => "M3 · Telegraphed Attack + Wave Spawner",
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
                "ใช้โปรเจกต์ Lab 07 ที่ทำเสร็จแล้ว (Mirror ติดตั้งไว้แล้ว) หรือโปรเจกต์ starter ของ Lab 08 (Lab Sheet: Step 0)",
                Lab08Checks.MirrorInstalled,
                ("เปิด Package Manager", OpenPackageManager)));

            steps.Add(Auto("0.2", "0", "ติดตั้ง Multiplayer Play Mode (ไม่บังคับ)",
                "com.unity.multiplayer.playmode@3.0.0 — Lab นี้ต้องมีผู้เล่นอย่างน้อย 2 คนจึงเริ่มแมตช์และบอทจึงเริ่มทำงาน",
                Lab08Checks.MpmInstalled, optional: true));

            steps.Add(Auto("0.3", "0", "โปรเจกต์ Compile ผ่าน",
                "รอ Unity Import starter package และ Compile จนจบ Console ต้องไม่มี Error",
                Lab08Checks.Compiles));

            steps.Add(Auto("0.4", "0", "ระบบของ Lab 07 ครบ",
                "ต้องมี UM_GameStateManager, ServerWorldSpawner และ NetworkWorldEntity (เฉลย Lab 07)",
                Lab08Checks.Lab07BaseReady));

            steps.Add(Auto("0.5", "0", "เปิดฉาก และตรวจ scaffold ของ AI",
                "starter มี NavMeshSurface (Bake แล้ว) และ Prefab บอท UM_Enemy_FSM ที่มีส่วน AI ครบ (ยังไม่มีส่วนเครือข่าย)",
                Lab08Checks.AiScaffoldReady,
                ("เปิดฉาก 03-UM-BaseDefense", OpenArena),
                ("เลือก Prefab UM_Enemy_FSM", () => Ping(Lab08Checks.EnemyFsmPrefabPath))));

            steps.Add(Manual("C0", "0", "ทบทวน Lab 07",
                "เปิด MPM: แมตช์ รอบ คะแนน และไอเทมของ Lab 7 ทำงาน · ยังไม่มีบอทในสนาม"));

            // ---------------- M1 ----------------
            steps.Add(Auto("1.1", "M1", "UM_AINetworkHandler — สมองรันเฉพาะ Server (#1)",
                "สร้างไฟล์ Networking/AI/UM_AINetworkHandler.cs แล้วคัดลอกโค้ดใน 1.1 (IAIStateSync, [SyncVar(hook)] _state, ServerSetBrainsEnabled)",
                () => Combine(
                    Lab08Checks.TypesExist("UM_AINetworkHandler"),
                    Lab08Checks.DeclaredField("UM_AINetworkHandler", "_state")),
                Script("AI/UM_AINetworkHandler.cs", "Lab Sheet 1.1")));

            steps.Add(Auto("1.2", "M1", "UM_NetworkAIAgent ส่วนแรก — HP + รับดาเมจ (#2)",
                "สร้างไฟล์ Networking/AI/UM_NetworkAIAgent.cs แล้วคัดลอกโค้ดใน 1.2 (IDamageable, [SyncVar] HP, ปิด NavMeshAgent บน Client, CombatLoop)",
                () => Combine(
                    Lab08Checks.TypesExist("UM_NetworkAIAgent"),
                    Lab08Checks.DeclaredMethod("UM_NetworkAIAgent", "ApplyDamage", isPublic: true, isStatic: false)),
                Script("AI/UM_NetworkAIAgent.cs", "Lab Sheet 1.2")));

            steps.Add(Auto("1.3", "M1", "ตั้งค่า Prefab UM_Enemy_FSM ให้เป็นวัตถุเครือข่าย",
                "Add Component: NetworkIdentity, NetworkTransformReliable (Server To Client), UM_AINetworkHandler (Brains = AIBrain_FSM, Server Sensors = AITargetSelector), UM_NetworkAIAgent (Lab Sheet 1.3)",
                Lab08Checks.EnemyPrefabNetworked,
                ("เลือก Prefab UM_Enemy_FSM", () => Ping(Lab08Checks.EnemyFsmPrefabPath))));

            steps.Add(Manual("C1", "M1", "Checkpoint 1",
                "ลาก UM_Enemy_FSM ลงฉาก 1 ตัว (Lab Sheet 1.4) แล้วเปิด MPM: บอทเดินบน Server · Client เห็นตำแหน่งลื่นและสีเปลี่ยนตามสถานะ · NavMeshAgent ของบอทบน Client ปิด · ตีบอทแล้วแถบเลือดลดทุกจอ · ตายแล้วหายทุกจอ"));

            // ---------------- M2 ----------------
            steps.Add(Auto("2.1", "M2", "Threat / Aggro (#2 ส่วนที่สอง)",
                "เพิ่ม ThreatTable (_threat), FindPlayer() และแทนที่ UpdateAggro() ใน UM_NetworkAIAgent แล้วสะสม Threat ใน ApplyDamage() (Lab Sheet 2.1)",
                () => Combine(
                    Lab08Checks.DeclaredField("UM_NetworkAIAgent", "_threat"),
                    Lab08Checks.DeclaredMethod("UM_NetworkAIAgent", "FindPlayer", isPublic: false, isStatic: true)),
                ("เลือกไฟล์ UM_NetworkAIAgent.cs", () => Ping(Lab08Checks.NetworkingDir + "/AI/UM_NetworkAIAgent.cs"))));

            steps.Add(Manual("C2", "M2", "Checkpoint 2",
                "P2 ตีบอทก่อน → บอทไล่ P2 แม้ P1 อยู่ใกล้กว่า · P2 ตายหรือวิ่งพ้น Leash Range → บอทเปลี่ยนไปหาคนใกล้สุด"));

            // ---------------- M3 ----------------
            steps.Add(Auto("3.1", "M3", "ท่าโจมตีพร้อมวงเตือน (#2 ส่วนที่สาม)",
                "แทนที่ AttackRoutine() และเพิ่ม ApplyAttackArea() + [ClientRpc] RpcTelegraph ใน UM_NetworkAIAgent (Lab Sheet 3.1)",
                () => Combine(
                    Lab08Checks.DeclaredMethod("UM_NetworkAIAgent", "RpcTelegraph", isPublic: false, isStatic: false),
                    Lab08Checks.DeclaredMethod("UM_NetworkAIAgent", "ApplyAttackArea", isPublic: false, isStatic: false)),
                ("เลือกไฟล์ UM_NetworkAIAgent.cs", () => Ping(Lab08Checks.NetworkingDir + "/AI/UM_NetworkAIAgent.cs"))));

            steps.Add(Auto("3.2", "M3", "UM_AIWaveSpawner (#3)",
                "สร้างไฟล์ Networking/AI/UM_AIWaveSpawner.cs แล้วคัดลอกโค้ดใน 3.2",
                () => Lab08Checks.TypesExist("UM_AIWaveSpawner"),
                Script("AI/UM_AIWaveSpawner.cs", "Lab Sheet 3.2")));

            steps.Add(Auto("3.3", "M3", "ลงทะเบียน Prefab บอท",
                "ลบบอททดสอบออกจากฉาก แล้วลาก UM_Enemy_FSM ใส่ Registered Spawnable Prefabs ของ NetworkManager (Lab Sheet 3.3)",
                Lab08Checks.EnemyPrefabRegistered,
                ("เลือก NetworkManager", () => SelectInScene("NetworkManager"))));

            steps.Add(Auto("3.4", "M3", "วาง AIWaveSpawner ในฉาก",
                "สร้าง AIWaveSpawner (NetworkIdentity + UM_AIWaveSpawner) ใส่ Enemy Prefabs และ Spawn Points 4 จุด (Lab Sheet 3.4)",
                Lab08Checks.WaveSpawnerInScene,
                ("เปิดฉาก 03-UM-BaseDefense", OpenArena)));

            steps.Add(Auto("3.5", "M3", "UM_BaseObjective (#4)",
                "สร้างไฟล์ Networking/World/UM_BaseObjective.cs และต่อ GetObjectiveTransform() + ObjectivePlayerIndex ใน UM_NetworkAIAgent (Lab Sheet 3.5)",
                () => Combine(
                    Lab08Checks.TypesExist("UM_BaseObjective"),
                    Lab08Checks.DeclaredMethod("UM_NetworkAIAgent", "GetObjectiveTransform", isPublic: false, isStatic: true)),
                Script("World/UM_BaseObjective.cs", "Lab Sheet 3.5")));

            steps.Add(Auto("3.6", "M3", "ตั้งค่า Prefab ฐานและวางในฉาก",
                "เปิด Prefabs/World/BaseObjective → Add Component: NetworkIdentity และ UM_BaseObjective แล้วลากลงฉาก 03-UM-BaseDefense (Lab Sheet 3.6)",
                () => Combine(
                    Lab08Checks.BasePrefabNetworked(),
                    Lab08Checks.BaseObjectiveInScene()),
                ("เลือก Prefab BaseObjective", () => Ping(Lab08Checks.BasePrefabPath)),
                ("เปิดฉาก 03-UM-BaseDefense", OpenArena)));

            steps.Add(Manual("C3", "M3", "Checkpoint 3",
                "วงเตือนแดงขึ้นทุกจอก่อนบอทโจมตี · หลบออกจากวงทันแล้วไม่โดน · เมื่อไม่มีผู้เล่นใกล้ บอทเดินไปตีฐาน BaseObjective และ HP ฐานลดทุกจอ · ล้างบอทครบแล้วเวฟใหม่เกิด · จบรอบแล้วบอทถูกล้าง · commit งาน"));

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
            if (!File.Exists(Lab08Checks.ArenaScenePath))
            {
                Debug.LogWarning("[Lab08 Tutorial] ไม่พบฉาก " + Lab08Checks.ArenaScenePath);
                return;
            }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                EditorSceneManager.OpenScene(Lab08Checks.ArenaScenePath);
            }
        }

        private static void SelectInScene(string objectName)
        {
            if (!Lab08Checks.ArenaOpen)
            {
                Debug.LogWarning("[Lab08 Tutorial] เปิดฉาก 03-UM-BaseDefense ก่อน");
                return;
            }
            var go = Lab08Checks.FindInScene(objectName);
            if (go == null)
            {
                Debug.LogWarning($"[Lab08 Tutorial] ไม่พบวัตถุ '{objectName}' ในฉาก");
                return;
            }
            Selection.activeGameObject = go;
            EditorGUIUtility.PingObject(go);
        }

        private static void OpenPlayerPrefab()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Lab08Checks.PlayerPrefabPath);
            if (prefab != null) AssetDatabase.OpenAsset(prefab);
            else Debug.LogWarning("[Lab08 Tutorial] ไม่พบ " + Lab08Checks.PlayerPrefabPath);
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
            string assetPath = $"{Lab08Checks.NetworkingDir}/{relativePath}";
            if (File.Exists(assetPath))
            {
                Ping(assetPath);
                return;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(assetPath) ?? Lab08Checks.NetworkingDir);
            File.WriteAllText(assetPath, $"// วางโค้ดจาก {section} ในไฟล์นี้ (แทนที่บรรทัดนี้)\n");
            AssetDatabase.ImportAsset(assetPath);
            Ping(assetPath);
        }
    }
}
