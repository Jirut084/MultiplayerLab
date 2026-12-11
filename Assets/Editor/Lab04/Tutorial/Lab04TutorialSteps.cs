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
    /// รายการขั้นตอนของ Lab 04 ตามลำดับใน lab_04.md — เนื้อหาโค้ดอยู่ใน Lab Sheet (ไม่ซ้ำที่นี่)
    /// Tutorial นี้ทำหน้าที่ "บอกขั้นที่ต้องทำ" และ "ตรวจผล" เท่านั้น
    /// </summary>
    internal static class Lab04TutorialSteps
    {
        public static readonly string[] ModuleOrder = { "0", "M1", "M2", "M3" };

        public static string ModuleTitle(string module) => module switch
        {
            "0" => "Step 0 · เตรียมโปรเจกต์",
            "M1" => "M1 · [Command] ขอโจมตี + Server ตัดสิน",
            "M2" => "M2 · [ClientRpc] เหตุการณ์ถึงทุกเครื่อง",
            "M3" => "M3 · [TargetRpc] ตอบกลับเฉพาะคน",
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
                "ใช้โปรเจกต์ Lab 03 ที่ทำเสร็จแล้ว (Mirror ติดตั้งไว้แล้ว) หรือโปรเจกต์ starter ของ Lab 04 (ติดตั้งอัตโนมัติจาก Packages/manifest.json) (Lab Sheet: Step 0)",
                Lab04Checks.MirrorInstalled,
                ("เปิด Package Manager", OpenPackageManager)));

            steps.Add(Auto("0.2", "0", "ติดตั้ง Multiplayer Play Mode (ไม่บังคับ)",
                "com.unity.multiplayer.playmode@3.0.0 ใช้ทดสอบ Host + Client ใน Editor เดียว ถ้าไม่ติดตั้งให้ใช้ Standalone Build สองหน้าต่างแทน",
                Lab04Checks.MpmInstalled, optional: true));

            steps.Add(Auto("0.3", "0", "โปรเจกต์ Compile ผ่าน",
                "รอ Unity Import starter package และ Compile จนจบ Console ต้องไม่มี Error",
                Lab04Checks.Compiles));

            steps.Add(Auto("0.4", "0", "ระบบยิงกระสุนของ Lab 03 ครบ",
                "ต้องมี UM_NetworkProjectile, UM_PlayerProjectileSpawner และ Spawner บน UM_Player.prefab (เฉลย Lab 03)",
                Lab04Checks.Lab03BaseReady));

            steps.Add(Auto("0.5", "0", "เปิดฉาก 02-UM-Arena-Online",
                "ต้องเปิดฉากนี้ค้างไว้ตลอดการทำ Lab",
                Lab04Checks.ArenaSceneReady,
                ("เปิดฉาก 02-UM-Arena-Online", OpenArena)));

            steps.Add(Manual("C0", "0", "ทบทวน Lab 03",
                "เปิด MPM: Host + Virtual Player Join แล้วกด K ยิงกระสุนได้ทั้งสองจอ · สังเกตว่ากด J (Cleave) และ L (AoE) ยังไม่มีอะไรเกิดขึ้น " +
                "— Lab นี้จะส่ง 'การกระทำ' เหล่านี้ผ่านเครือข่ายด้วย RPC"));

            // ---------------- M1 ----------------
            steps.Add(Auto("1.1", "M1", "UM_HitReceiver — ตัวรับการโจมตีบน Server (#1)",
                "สร้างไฟล์ Networking/Combat/UM_HitReceiver.cs แล้วคัดลอกโค้ดใน 1.1 ([Server] ApplyDamage เขียน Log บน Server) · ยังไม่มี HP (เพิ่มใน Lab 05)",
                () => Combine(
                    Lab04Checks.TypesExist("UM_HitReceiver"),
                    Lab04Checks.DeclaredMethod("UM_HitReceiver", "ApplyDamage", isPublic: true, isStatic: false)),
                Script("Combat/UM_HitReceiver.cs", "Lab Sheet 1.1")));

            steps.Add(Auto("1.2", "M1", "UM_PlayerCombat — [Command] ขอโจมตี (#2)",
                "สร้างไฟล์ Networking/Combat/UM_PlayerCombat.cs แล้วคัดลอกโค้ดใน 1.2 (RequestPrimary/RequestThird → [Command] CmdPrimaryAttack/CmdThirdAttack → MeleeCombat บน Server)",
                () => Combine(
                    Lab04Checks.TypesExist("UM_PlayerCombat"),
                    Lab04Checks.DeclaredMethod("UM_PlayerCombat", "RequestPrimary", isPublic: true, isStatic: false),
                    Lab04Checks.DeclaredMethod("UM_PlayerCombat", "CmdPrimaryAttack", isPublic: false, isStatic: false)),
                Script("Combat/UM_PlayerCombat.cs", "Lab Sheet 1.2")));

            steps.Add(Auto("1.3", "M1", "แก้ UM_PlayerNetworkController ให้ J/L ส่งคำขอ (#3)",
                "เพิ่ม field _combat, GetComponent ใน Awake และส่ง PrimaryAction (J) / ThirdAction (L) ให้ UM_PlayerCombat ใน ProcessInput (Lab Sheet 1.3)",
                () => Lab04Checks.DeclaredField("UM_PlayerNetworkController", "_combat"),
                ("เลือกไฟล์ UM_PlayerNetworkController.cs", () => Ping(Lab04Checks.NetworkingDir + "/Player/UM_PlayerNetworkController.cs"))));

            steps.Add(Auto("1.4", "M1", "เพิ่ม Component บน Prefab UM_Player",
                "เปิด Prefab UM_Player แล้ว Add Component: UM_HitReceiver และ UM_PlayerCombat ที่ Root (Lab Sheet 1.4)",
                Lab04Checks.PlayerCombatComponents,
                ("เปิด Prefab UM_Player", OpenPlayerPrefab)));

            steps.Add(Manual("C1", "M1", "Checkpoint 1",
                "MPM: Client ยืนชิด Host แล้วกด J/L → Log '[Server] Player … was hit' ขึ้นที่ Console ของ Host เท่านั้น จอ Client ยังไม่เห็นอะไร · " +
                "อธิบายได้ว่าทำไม Client แค่ 'ขอ' แต่ Server เป็นผู้ตัดสินว่าโดนใคร"));

            // ---------------- M2 ----------------
            steps.Add(Auto("2.1", "M2", "UM_HitReceiver — [ClientRpc] RpcOnHit (#1 ส่วนที่สอง)",
                "เพิ่ม RpcOnHit แล้วเรียกจาก ApplyDamage ตามโค้ดใน 2.1 — VFXCueManager และ PlayerVisuals ฟัง GameEvents.OnPlayerDamaged อยู่แล้ว",
                () => Lab04Checks.DeclaredMethod("UM_HitReceiver", "RpcOnHit", isPublic: false, isStatic: false),
                ("เลือกไฟล์ UM_HitReceiver.cs", () => Ping(Lab04Checks.NetworkingDir + "/Combat/UM_HitReceiver.cs"))));

            steps.Add(Auto("2.2", "M2", "UM_PlayerCombat — [ClientRpc] RpcAbilityCast (#2 ส่วนที่สอง)",
                "เพิ่ม RpcAbilityCast(abilityId, position, rotation) แล้วเรียกหลังฟัน/AoE สำเร็จ ตามโค้ดใน 2.2 (ส่งแค่ ID ไม่ส่ง Prefab)",
                () => Lab04Checks.DeclaredMethod("UM_PlayerCombat", "RpcAbilityCast", isPublic: false, isStatic: false),
                ("เลือกไฟล์ UM_PlayerCombat.cs", () => Ping(Lab04Checks.NetworkingDir + "/Combat/UM_PlayerCombat.cs"))));

            steps.Add(Auto("2.3", "M2", "UM_NetworkProjectile — กระสุนส่งดาเมจ (#4)",
                "เพิ่ม field _damage และเมื่อชน IDamageable ให้เรียก ApplyDamage ใน OnTriggerEnter ตามโค้ดใน 2.3",
                () => Lab04Checks.DeclaredField("UM_NetworkProjectile", "_damage"),
                ("เลือกไฟล์ UM_NetworkProjectile.cs", () => Ping(Lab04Checks.NetworkingDir + "/Combat/UM_NetworkProjectile.cs"))));

            steps.Add(Auto("2.4", "M2", "เพิ่ม VFXCueManager บน GameManager",
                "เลือก GameManager ในฉาก → Add Component: VFXCueManager แล้วใส่ Cleave Slash = VFX_CleaveSlash, Aoe Burst = VFX_AoEBurst, Hit Impact = VFX_HitExplosion (Lab Sheet 2.4)",
                Lab04Checks.VfxCueManagerInScene,
                ("เปิดฉาก 02-UM-Arena-Online", OpenArena),
                ("เลือก GameManager", () => SelectInScene(Lab04Checks.GameManagerName))));

            steps.Add(Manual("C2", "M2", "Checkpoint 2",
                "MPM: J/L เห็น VFX ตรงกันทั้งสองจอ · คนที่โดนกระพริบพร้อม Hit VFX ทุกจอ · กระสุน (K) ที่ชนก็ทำให้กระพริบ · " +
                "อธิบายได้ว่าทำไม RpcAbilityCast ส่งแค่ abilityId แทนการ Spawn VFX ผ่านเครือข่าย"));

            // ---------------- M3 ----------------
            steps.Add(Auto("3.1", "M3", "GameEvents + MeleeCombat (#6, #7)",
                "เพิ่ม OnLocalPlayerDamaged, OnLocalHitConfirmed, OnLocalActionRejected ใน GameEvents และ overload TryCleave/TryAoe ที่คืน hitCount, damage ใน MeleeCombat (Lab Sheet 3.1)",
                () => Combine(Lab04Checks.LocalEventsAdded(), Lab04Checks.MeleeOverloadsAdded()),
                ("เลือกไฟล์ GameEvents.cs", () => Ping(Lab04Checks.ScriptsDir + "/Events/GameEvents.cs"))));

            steps.Add(Auto("3.2", "M3", "[TargetRpc] ใน UM_HitReceiver และ UM_PlayerCombat (#1, #2 ส่วนที่สาม)",
                "เพิ่ม TargetOnHit (แจ้งผู้ที่โดน), TargetHitConfirmation (แจ้งผู้ตีว่าโดน) และ TargetActionRejected (แจ้งผู้กดว่าถูกปฏิเสธ) ตามโค้ดใน 3.2",
                () => Combine(
                    Lab04Checks.DeclaredMethod("UM_HitReceiver", "TargetOnHit", isPublic: false, isStatic: false),
                    Lab04Checks.DeclaredMethod("UM_PlayerCombat", "TargetHitConfirmation", isPublic: true, isStatic: false),
                    Lab04Checks.DeclaredMethod("UM_PlayerCombat", "TargetActionRejected", isPublic: true, isStatic: false)),
                ("เลือกไฟล์ UM_PlayerCombat.cs", () => Ping(Lab04Checks.NetworkingDir + "/Combat/UM_PlayerCombat.cs"))));

            steps.Add(Auto("3.3", "M3", "กระสุนยืนยันผู้ยิง + Cooldown ฝั่ง Server (#4, #5)",
                "UM_NetworkProjectile: FindOwnerCombat() แล้วเรียก TargetHitConfirmation · UM_PlayerProjectileSpawner: ตรวจ Cooldown บน Server ใน CmdSpawnProjectile และตอบ TargetActionRejected (Lab Sheet 3.3)",
                () => Combine(
                    Lab04Checks.DeclaredMethod("UM_NetworkProjectile", "FindOwnerCombat", isPublic: false, isStatic: false),
                    Lab04Checks.DeclaredField("UM_PlayerProjectileSpawner", "_serverNextFireTime")),
                ("เลือกไฟล์ UM_PlayerProjectileSpawner.cs", () => Ping(Lab04Checks.NetworkingDir + "/Combat/UM_PlayerProjectileSpawner.cs"))));

            steps.Add(Manual("3.4", "M3", "ทดสอบ T1–T7",
                "ตีโดน → 'Hit confirmed' เฉพาะผู้ตี และ 'You were hit' เฉพาะผู้โดน · ฟันพลาด → ไม่มี Hit confirmed · กด L ซ้ำใน 2 วินาที → 'Rejected' เฉพาะผู้กด · " +
                "Client ลด Cooldown ของ Spawner เหลือ 0.05 แล้วกด K รัว → Server ปฏิเสธบางนัด"));

            steps.Add(Manual("C3", "M3", "Checkpoint 3",
                "ทดลองให้ Client คนที่ 2 เข้าหลังจากตีกันแล้ว → ไม่เห็นเหตุการณ์ย้อนหลัง · อธิบายได้ว่าทำไมค่า HP (Lab 05) ต้องใช้ SyncVar ไม่ใช่ RPC แล้ว commit งาน"));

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
            if (!File.Exists(Lab04Checks.ArenaScenePath))
            {
                Debug.LogWarning("[Lab04 Tutorial] ไม่พบฉาก " + Lab04Checks.ArenaScenePath);
                return;
            }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                EditorSceneManager.OpenScene(Lab04Checks.ArenaScenePath);
            }
        }

        private static void SelectInScene(string objectName)
        {
            if (!Lab04Checks.ArenaOpen)
            {
                Debug.LogWarning("[Lab04 Tutorial] เปิดฉาก 02-UM-Arena-Online ก่อน");
                return;
            }
            var go = Lab04Checks.FindInScene(objectName);
            if (go == null)
            {
                Debug.LogWarning($"[Lab04 Tutorial] ไม่พบวัตถุ '{objectName}' ในฉาก");
                return;
            }
            Selection.activeGameObject = go;
            EditorGUIUtility.PingObject(go);
        }

        private static void OpenPlayerPrefab()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Lab04Checks.PlayerPrefabPath);
            if (prefab != null) AssetDatabase.OpenAsset(prefab);
            else Debug.LogWarning("[Lab04 Tutorial] ไม่พบ " + Lab04Checks.PlayerPrefabPath);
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
            string assetPath = $"{Lab04Checks.NetworkingDir}/{relativePath}";
            if (File.Exists(assetPath))
            {
                Ping(assetPath);
                return;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(assetPath) ?? Lab04Checks.NetworkingDir);
            File.WriteAllText(assetPath, $"// วางโค้ดจาก {section} ในไฟล์นี้ (แทนที่บรรทัดนี้)\n");
            AssetDatabase.ImportAsset(assetPath);
            Ping(assetPath);
        }
    }
}
