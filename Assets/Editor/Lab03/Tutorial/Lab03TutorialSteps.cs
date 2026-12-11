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
    /// รายการขั้นตอนของ Lab 03 ตามลำดับใน lab_03.md — เนื้อหาโค้ดอยู่ใน Lab Sheet (ไม่ซ้ำที่นี่)
    /// Tutorial นี้ทำหน้าที่ "บอกขั้นที่ต้องทำ" และ "ตรวจผล" เท่านั้น
    /// </summary>
    internal static class Lab03TutorialSteps
    {
        public static readonly string[] ModuleOrder = { "0", "M1", "M2", "M3" };

        public static string ModuleTitle(string module) => module switch
        {
            "0" => "Step 0 · เตรียมโปรเจกต์",
            "M1" => "M1 · Networked Projectile",
            "M2" => "M2 · Command & Network Spawn",
            "M3" => "M3 · Destroy, Impact VFX & Host",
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
                "ใช้โปรเจกต์ Lab 02 ที่ทำเสร็จแล้ว (Mirror ติดตั้งไว้แล้ว) หรือโปรเจกต์ starter ของ Lab 03 (ติดตั้งอัตโนมัติจาก Packages/manifest.json) (Lab Sheet: Step 0)",
                Lab03Checks.MirrorInstalled,
                ("เปิด Package Manager", OpenPackageManager)));

            steps.Add(Auto("0.2", "0", "ติดตั้ง Multiplayer Play Mode (ไม่บังคับ)",
                "com.unity.multiplayer.playmode@3.0.0 ใช้ทดสอบ Host + Client ใน Editor เดียว ถ้าไม่ติดตั้งให้ใช้ Standalone Build สองหน้าต่างแทน",
                Lab03Checks.MpmInstalled, optional: true));

            steps.Add(Auto("0.3", "0", "โปรเจกต์ Compile ผ่าน",
                "รอ Unity Import starter package และ Compile จนจบ Console ต้องไม่มี Error",
                Lab03Checks.Compiles));

            steps.Add(Auto("0.4", "0", "ระบบ Lab 02 ครบ",
                "ต้องมี UM_NetworkManager, UM_ConnectionProvider, UM_ConnectionUI, UM_PlayerNetworkController และ UM_Bullet.prefab (จาก starter package)",
                Lab03Checks.Lab02BaseReady));

            steps.Add(Auto("0.5", "0", "เปิดฉาก 02-UM-Arena-Online",
                "ฉากนี้มี NetworkManager และ Player Prefab ที่ตั้งไว้ใน Lab 02 แล้ว ต้องเปิดฉากนี้ค้างไว้ตลอดการทำ Lab",
                Lab03Checks.ArenaSceneReady,
                ("เปิดฉาก 02-UM-Arena-Online", OpenArena)));

            steps.Add(Manual("C0", "0", "ทบทวน Lab 02",
                "เปิด MPM: Host + Virtual Player Join แล้วเดินได้ทั้งสองจอ (ระบบ Spawn Point และ OnStartLocalPlayer มาจาก Lab 02 ไม่ต้องทำซ้ำ) " +
                "สังเกตว่ากด K แล้วยังไม่มีอะไรเกิดขึ้น — Lab นี้จะทำให้ปุ่ม K ยิงกระสุนผ่านเครือข่าย"));

            // ---------------- M1 ----------------
            steps.Add(Auto("1.1", "M1", "UM_NetworkProjectile — ส่วนเคลื่อนที่และชน (#1)",
                "สร้างไฟล์ Networking/Combat/UM_NetworkProjectile.cs แล้วคัดลอกโค้ดใน 1.1 (Initialize, Update บน Server, OnTriggerEnter, NetworkServer.Destroy) " +
                "ยังไม่ใส่ Impact VFX — เพิ่มใน M3",
                () => Lab03Checks.TypesExist("UM_NetworkProjectile"),
                Script("Combat/UM_NetworkProjectile.cs", "Lab Sheet 1.1")));

            steps.Add(Auto("1.2", "M1", "ตั้งค่า Prefab UM_Bullet",
                "เปิด Prefabs/Projectiles/UM_Bullet แล้วเพิ่ม NetworkIdentity, NetworkTransformReliable (Sync Direction = Server To Client) และ UM_NetworkProjectile · " +
                "Sphere Collider ต้องติ๊ก Is Trigger และ Rigidbody ต้องติ๊ก Is Kinematic (Lab Sheet 1.2)",
                Lab03Checks.BulletPrefabSetup,
                ("เปิด Prefab UM_Bullet", OpenBulletPrefab)));

            steps.Add(Auto("1.3", "M1", "ลงทะเบียน UM_Bullet ใน Registered Spawnable Prefabs",
                "เลือก NetworkManager ในฉาก → UM_NetworkManager > Registered Spawnable Prefabs กด + แล้วลาก UM_Bullet ใส่ (Lab Sheet 1.3)",
                Lab03Checks.BulletRegistered,
                ("เปิดฉาก 02-UM-Arena-Online", OpenArena),
                ("เลือก NetworkManager", () => SelectInScene("NetworkManager"))));

            steps.Add(Manual("C1", "M1", "Checkpoint 1",
                "Console ไม่มี Error/Warning ของ Mirror และอธิบายได้ว่าทำไม Prefab ที่จะ Spawn ผ่านเครือข่ายต้องมี NetworkIdentity และต้องลงทะเบียนกับ NetworkManager"));

            // ---------------- M2 ----------------
            steps.Add(Auto("2.1", "M2", "UM_PlayerProjectileSpawner (#2)",
                "สร้างไฟล์ Networking/Combat/UM_PlayerProjectileSpawner.cs แล้วคัดลอกโค้ดใน 2.1 (RequestFireBullet → [Command] CmdSpawnProjectile → NetworkServer.Spawn)",
                () => Combine(
                    Lab03Checks.TypesExist("UM_PlayerProjectileSpawner"),
                    Lab03Checks.DeclaredMethod("UM_PlayerProjectileSpawner", "RequestFireBullet", isPublic: true, isStatic: false)),
                Script("Combat/UM_PlayerProjectileSpawner.cs", "Lab Sheet 2.1")));

            steps.Add(Auto("2.2", "M2", "แก้ UM_PlayerNetworkController ให้ปุ่ม K ยิง (#3)",
                "เพิ่ม field _spawner, GetComponent ใน Awake, เรียก RequestFireBullet() เมื่อ SecondaryAction และเมธอด IsPointerOverUi() (Lab Sheet 2.2)",
                () => Combine(
                    Lab03Checks.DeclaredField("UM_PlayerNetworkController", "_spawner"),
                    Lab03Checks.DeclaredMethod("UM_PlayerNetworkController", "IsPointerOverUi", isPublic: false, isStatic: true)),
                ("เลือกไฟล์ UM_PlayerNetworkController.cs", () => Ping(Lab03Checks.NetworkingDir + "/Player/UM_PlayerNetworkController.cs"))));

            steps.Add(Auto("2.3", "M2", "เพิ่ม Spawner บน Prefab UM_Player",
                "เปิด Prefab UM_Player เพิ่ม UM_PlayerProjectileSpawner ที่ Root แล้วใส่ Projectile Prefab = UM_Bullet (Lab Sheet 2.3)",
                Lab03Checks.PlayerSpawnerSetup,
                ("เปิด Prefab UM_Player", OpenPlayerPrefab)));

            steps.Add(Manual("C2", "M2", "Checkpoint 2",
                "MPM: Host กด K และ Client กด K → กระสุนเห็นทั้งสองจอ หายเองเมื่อครบ 8.5 m · กด K รัวแล้วยิงได้ไม่เกิน 1 นัดต่อ 0.35 วินาที · " +
                "อธิบายได้ว่าทำไม Client ห้าม Instantiate กระสุนเอง"));

            // ---------------- M3 ----------------
            steps.Add(Auto("3.1", "M3", "UM_NetworkProjectile — Impact VFX และกรณี Host (#1 ส่วนที่สอง)",
                "เพิ่ม field _impactVfxPrefab, [ClientRpc] RpcOnExplode และ SpawnExplosionEffect ตามโค้ดใน 3.1 (RPC จะสอนละเอียดใน Lab 04)",
                () => Combine(
                    Lab03Checks.DeclaredField("UM_NetworkProjectile", "_impactVfxPrefab"),
                    Lab03Checks.DeclaredMethod("UM_NetworkProjectile", "RpcOnExplode", isPublic: false, isStatic: false)),
                ("เลือกไฟล์ UM_NetworkProjectile.cs", () => Ping(Lab03Checks.NetworkingDir + "/Combat/UM_NetworkProjectile.cs"))));

            steps.Add(Auto("3.2", "M3", "ใส่ Impact Vfx Prefab บน UM_Bullet",
                "เปิด Prefab UM_Bullet ที่ UM_NetworkProjectile ใส่ Impact Vfx Prefab = Prefabs/VFX/VFX_HitExplosion (Lab Sheet 3.2)",
                Lab03Checks.BulletVfxAssigned,
                ("เปิด Prefab UM_Bullet", OpenBulletPrefab)));

            steps.Add(Manual("3.3", "M3", "ทดสอบ T1–T7",
                "ยิงใส่ผู้เล่นอีกคน → ระเบิดทุกจอ · ยิงขณะหันหน้าชนตัวเอง → ไม่ระเบิดใส่ผู้ยิง · คลิกปุ่ม UI แล้วกด K → ไม่ยิง · " +
                "ยิงต่อเนื่อง 30 วินาทีแล้วดู Hierarchy ทั้งสองจอ → ไม่มี UM_Bullet(Clone) ค้าง"));

            steps.Add(Manual("C3", "M3", "Checkpoint 3",
                "อธิบายได้ว่าทำไมบน Host ต้องเรียก VFX ตรง (NetworkServer.Destroy ทำลายวัตถุก่อน RPC ถึง Client ในเครื่องเดียวกัน) แล้ว commit งาน"));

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
            if (!File.Exists(Lab03Checks.ArenaScenePath))
            {
                Debug.LogWarning("[Lab03 Tutorial] ไม่พบฉาก " + Lab03Checks.ArenaScenePath);
                return;
            }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                EditorSceneManager.OpenScene(Lab03Checks.ArenaScenePath);
            }
        }

        private static void SelectInScene(string objectName)
        {
            if (!Lab03Checks.ArenaOpen)
            {
                Debug.LogWarning("[Lab03 Tutorial] เปิดฉาก 02-UM-Arena-Online ก่อน");
                return;
            }
            var go = Lab03Checks.FindInScene(objectName);
            if (go == null)
            {
                Debug.LogWarning($"[Lab03 Tutorial] ไม่พบวัตถุ '{objectName}' ในฉาก");
                return;
            }
            Selection.activeGameObject = go;
            EditorGUIUtility.PingObject(go);
        }

        private static void OpenPlayerPrefab() => OpenPrefab(Lab03Checks.PlayerPrefabPath);

        private static void OpenBulletPrefab() => OpenPrefab(Lab03Checks.BulletPrefabPath);

        private static void OpenPrefab(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab != null) AssetDatabase.OpenAsset(prefab);
            else Debug.LogWarning("[Lab03 Tutorial] ไม่พบ " + path);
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
            string assetPath = $"{Lab03Checks.NetworkingDir}/{relativePath}";
            if (File.Exists(assetPath))
            {
                Ping(assetPath);
                return;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(assetPath) ?? Lab03Checks.NetworkingDir);
            File.WriteAllText(assetPath, $"// วางโค้ดจาก {section} ในไฟล์นี้ (แทนที่บรรทัดนี้)\n");
            AssetDatabase.ImportAsset(assetPath);
            Ping(assetPath);
        }
    }
}
