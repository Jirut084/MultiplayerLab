#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace DG333.EditorTools
{
    /// <summary>
    /// ข้อมูลกำกับแพ็กเกจตั้งต้นสำหรับแต่ละแลป (Lab Starter Package Manifest)
    /// </summary>
    [Serializable]
    public class LabStarterManifest
    {
        public int LabNumber;
        public string LabId;              // e.g. "lab_01", "lab_02"
        public string TitleTh;            // e.g. "Local Multiplayer Foundation"
        public string TitleEn;            // e.g. "Local Multiplayer Foundation"
        public string PackageFileName;    // e.g. "DG333_Lab01_Starter.unitypackage"
        public string TargetProjectFolder;// e.g. "src/labs/lab_01-local-multiplayer"
        public string[] RequiredPackages; // e.g. "com.unity.inputsystem", "com.unity.cinemachine"
        public string[] AssetPaths;       // Folders/files to pack
        public string[] SupplementaryAssets; // Assets เสริมที่จัดเตรียมให้ (Models, VFX, Scenes, UI)
        public string[] StudentTasks;     // โค้ดหรือฟีเจอร์ที่นักศึกษาต้องลงมือเขียน/ต่อยอด
    }

    /// <summary>
    /// DG333 Starter Package Exporter
    /// เครื่องมือสำหรับสร้างและส่งออกไฟล์ .unitypackage ตั้งต้นสำหรับ Lab 01 - 10
    /// ช่วยคัดสรรเฉพาะ Assets และโครงสร้างระบบที่จำเป็น เพื่อให้นักศึกษาเริ่มต้นทำแลปได้อย่างถูกต้อง
    /// </summary>
    public class DG333_StarterPackageExporter : EditorWindow
    {
        private static readonly string DefaultRelativeOutputDir = "docs/03-lab-sheets/output/starter-packages";
        private string _customOutputDir = "";
        private Vector2 _scrollPosition;
        private int _selectedLabTab = 0;
        private bool _showAllDetails = true;

        private static List<LabStarterManifest> _manifests;

        public static List<LabStarterManifest> GetManifests()
        {
            if (_manifests != null && _manifests.Count > 0) return _manifests;

            _manifests = new List<LabStarterManifest>
            {
                // ==========================================
                // Lab 01: Local Multiplayer Foundation
                // ==========================================
                new LabStarterManifest
                {
                    LabNumber = 1,
                    LabId = "lab_01",
                    TitleTh = "Local Multiplayer Foundation",
                    TitleEn = "Local Multiplayer Foundation",
                    PackageFileName = "DG333_Lab01_Starter.unitypackage",
                    TargetProjectFolder = "src/labs/lab_01-local-multiplayer",
                    RequiredPackages = new[]
                    {
                        "Input System (com.unity.inputsystem 1.7+)",
                        "Cinemachine (com.unity.cinemachine 3.x)",
                        "Universal Render Pipeline (com.unity.render-pipelines.universal)"
                    },
                    AssetPaths = new[]
                    {
                        "Assets/01_Laboratory/Scenes/Lab01_LocalMultiplayer_Arena.unity",
                        "Assets/01_Laboratory/Prefabs/Characters/Player_Character.prefab",
                        "Assets/01_Laboratory/Prefabs/VFX",
                        "Assets/01_Laboratory/Scripts/Core",
                        "Assets/01_Laboratory/Scripts/Events",
                        "Assets/01_Laboratory/Scripts/UI",
                        "Assets/ThirdParty/Starter Assets",
                        "Assets/ThirdParty/Hovl Studio/Magic effects pack",
                        "Assets/Settings"
                    },
                    SupplementaryAssets = new[]
                    {
                        "Starter Assets: โมเดลตัวละคร Humanoid พร้อม Armature และแอนิเมชันเดิน/วิ่ง",
                        "Magic Effects FREE: Particle VFX สำหรับ Cleave Slash, AoE Burst, Hit Effect และ Defeat Burst",
                        "Arena Scene: ฉากต่อสู้พร้อมแสง, ขอบเขต Arena, พื้นที่และจุดเกิด SpawnPoint_P1, SpawnPoint_P2",
                        "Core Contracts: สัญญา Interface และโครงสร้างข้อมูล IControllable, IDamageable, EntityInputPayload, DamageData",
                        "Event Bus: ช่องสัญญาณสื่อสารกลาง GameEvents สำหรับ UI และ Visuals",
                        "UI Prefabs: PlayerHUDView แสดงแถบเลือด/สตามินา และ MatchResultView แสดงผลผู้ชนะ"
                    },
                    StudentTasks = new[]
                    {
                        "Module 1: เขียน LocalPlayerInputDriver.cs สำหรับอ่านปุ่ม P1 (Keyboard) และ P2 (Gamepad) แพ็กลง EntityInputPayload",
                        "Module 2: พัฒนาสูตรคำนวณ Melee Cleave 120° (Physics.OverlapSphere + Vector3.Angle) และ AoE Burst ใน EntityCombat.cs",
                        "Module 2: พัฒนาระบบรับดาเมจ TakeDamage(DamageData) และยิง Event ใน EntityHealth.cs",
                        "Module 3: เขียนระบบ Auto-spawn และ Match loop (Best-of-3) ใน LocalGameManager.cs",
                        "Module 3: พัฒนาระบบผูกเป้าหมายกล้องผู้เล่นเข้า CinemachineTargetGroup ใน CinemachineMultiTargetAdapter.cs"
                    }
                },

                // ==========================================
                // Lab 02: Basic Connection & NetworkManager
                // ==========================================
                new LabStarterManifest
                {
                    LabNumber = 2,
                    LabId = "lab_02",
                    TitleTh = "Basic Connection & NetworkManager",
                    TitleEn = "Basic Connection & NetworkManager",
                    PackageFileName = "DG333_Lab02_Starter.unitypackage",
                    TargetProjectFolder = "src/labs-um/lab_02-UMBasicCom",
                    RequiredPackages = new[]
                    {
                        "Mirror Networking (com.mirrornetworking.mirror 96.6+)",
                        "Input System (com.unity.inputsystem 1.7+)",
                        "Cinemachine (com.unity.cinemachine 3.x)",
                        "Universal Render Pipeline (com.unity.render-pipelines.universal)"
                    },
                    AssetPaths = new[]
                    {
                        "Assets/01_Laboratory/Scenes/02-UM-Arena-Online.unity",
                        "Assets/01_Laboratory/Prefabs/Characters/UM_Player.prefab",
                        "Assets/01_Laboratory/Prefabs/Characters/UM_LocalPlayer.prefab",
                        "Assets/01_Laboratory/Scripts/Core",
                        "Assets/01_Laboratory/Scripts/Events",
                        "Assets/01_Laboratory/Art",
                        "Assets/ThirdParty/Starter Assets",
                        "Assets/TextMesh Pro",
                        "Assets/Settings"
                    },
                    SupplementaryAssets = new[]
                    {
                        "Network Character Prefab: ตัวละครที่ติดตั้ง NetworkIdentity, NetworkTransformReliable เรียบร้อย",
                        "Online Arena Scene: ฉาก Arena ออนไลน์พร้อม NetworkManager GameObject และจุดเกิด",
                        "Connection UI Canvas: หน้าจอเชื่อมต่อสำเร็จรูป (InputField IP/Port, ปุ่ม Host, Join, ServerOnly)",
                        "Core Networking Contracts: สัญญากลาง Base_NetworkProvider.cs และ IConnectionControl.cs"
                    },
                    StudentTasks = new[]
                    {
                        "Module 1: เขียน UM_ConnectionProvider.cs แปลงคำสั่ง UI สู่ Mirror NetworkManager",
                        "Module 2: พัฒนา UM_NetworkManager.cs override OnServerAddPlayer และ OnClientConnect",
                        "Module 3: จัดการ Authority และระบบแยกการควบคุมระหว่าง Local Player กับ Remote Proxy"
                    }
                },

                // ==========================================
                // Lab 03: Network Object Spawning & Authority
                // ==========================================
                new LabStarterManifest
                {
                    LabNumber = 3,
                    LabId = "lab_03",
                    TitleTh = "Network Object Spawning & Client Authority",
                    TitleEn = "Network Object Spawning & Client Authority",
                    PackageFileName = "DG333_Lab03_Starter.unitypackage",
                    TargetProjectFolder = "src/labs-um/lab_03-UMSpawn",
                    RequiredPackages = new[] { "Mirror", "Input System", "Cinemachine", "URP" },
                    AssetPaths = new[]
                    {
                        "Assets/01_Laboratory/Scenes/02-UM-Arena-Online.unity",
                        "Assets/01_Laboratory/Prefabs/Projectiles/UM_Bullet.prefab",
                        "Assets/01_Laboratory/Prefabs/Characters/UM_Player.prefab",
                        "Assets/01_Laboratory/Prefabs/VFX",
                        "Assets/01_Laboratory/Scripts/Core",
                        "Assets/ThirdParty/Starter Assets",
                        "Assets/ThirdParty/Hovl Studio/Magic effects pack"
                    },
                    SupplementaryAssets = new[]
                    {
                        "Projectile Prefab: UM_Bullet.prefab พร้อม Collider, Rigidbody และ NetworkIdentity",
                        "Impact & Trail Materials: วัสดุเรืองแสง M_BulletGlow และ Particle Trail สำเร็จรูป",
                        "NetworkStartPosition: จุดเกิดผู้เล่นแบบสุ่มรอบสนาม Arena"
                    },
                    StudentTasks = new[]
                    {
                        "Module 1: พัฒนา UM_PlayerProjectileSpawner.cs รับ Input ยิงกระสุนและส่ง Request ไปยัง Server",
                        "Module 2: พัฒนา UM_NetworkProjectile.cs จัดการความเร็ว, Server-side Collision และการ Despawn",
                        "Module 3: ลงทะเบียน Spawnable Prefabs ใน NetworkManager และผูกกล้องติดตามตาม Authority"
                    }
                },

                // ==========================================
                // Lab 04: RPCs & Server-Authoritative Combat
                // ==========================================
                new LabStarterManifest
                {
                    LabNumber = 4,
                    LabId = "lab_04",
                    TitleTh = "Remote Procedure Calls & Server-Authoritative Combat",
                    TitleEn = "RPCs & Server-Authoritative Combat",
                    PackageFileName = "DG333_Lab04_Starter.unitypackage",
                    TargetProjectFolder = "src/labs-um/lab_04-UMRpc",
                    RequiredPackages = new[] { "Mirror", "Input System", "Cinemachine", "URP" },
                    AssetPaths = new[]
                    {
                        "Assets/01_Laboratory/Scenes/02-UM-Arena-Online.unity",
                        "Assets/01_Laboratory/Prefabs/Characters/UM_Player.prefab",
                        "Assets/01_Laboratory/Prefabs/VFX",
                        "Assets/01_Laboratory/Scripts/Core",
                        "Assets/ThirdParty/Starter Assets",
                        "Assets/ThirdParty/Hovl Studio/Magic effects pack"
                    },
                    SupplementaryAssets = new[]
                    {
                        "Action VFX Prefabs: VFX_CleaveSlash, VFX_AoEBurst, VFX_HitExplosion พร้อมใช้งาน",
                        "Dummy Target Prefab: หุ่นจำลองติดตั้ง IDamageable และ NetworkIdentity สำหรับทดสอบดาเมจ"
                    },
                    StudentTasks = new[]
                    {
                        "Module 1: พัฒนา UM_PlayerCombat.cs ใช้ [Command] CmdRequestMeleeAttack เพื่อขอโจมตีที่ Server",
                        "Module 2: เขียนการคำนวณ OverlapSphere ที่ Server และส่ง [ClientRpc] RpcPlayAttackVFX แสดงผลทุก Client",
                        "Module 3: พัฒนาระบบ Server-Authoritative Health ใน UM_Health.cs ป้องกันการแก้ไขเลือดจากฝั่ง Client"
                    }
                },

                // ==========================================
                // Lab 05: State Synchronization (SyncVars & Hooks)
                // ==========================================
                new LabStarterManifest
                {
                    LabNumber = 5,
                    LabId = "lab_05",
                    TitleTh = "SyncVars, Hooks & Stamina Sync",
                    TitleEn = "SyncVars, Hooks & Stamina Sync",
                    PackageFileName = "DG333_Lab05_Starter.unitypackage",
                    TargetProjectFolder = "src/labs-um/lab_05-UMSync",
                    RequiredPackages = new[] { "Mirror", "Input System", "Cinemachine", "URP" },
                    AssetPaths = new[]
                    {
                        "Assets/01_Laboratory/Scenes/02-UM-Arena-Online.unity",
                        "Assets/01_Laboratory/Prefabs/Characters/UM_Player.prefab",
                        "Assets/01_Laboratory/Prefabs/UI",
                        "Assets/01_Laboratory/Scripts/Core",
                        "Assets/ThirdParty/Starter Assets"
                    },
                    SupplementaryAssets = new[]
                    {
                        "Player HUD Canvas: UI แสดงแถบเลือดและสตามินาหน้าจอของผู้เล่น",
                        "Overhead Floating HealthBar: Prefab แถบพลังเหนือหัวตัวละครใน World-Space",
                        "Stamina Shader & Materials: กราฟิกแถบวิ่งและสถานะเหนื่อยล้า"
                    },
                    StudentTasks = new[]
                    {
                        "Module 1: พัฒนา UM_PlayerStamina.cs ใช้ [SyncVar(hook=nameof(OnStaminaChanged))] ซิงค์สตามินาจาก Server",
                        "Module 2: เขียนวงจรชีวิต Hook (OldValue vs NewValue) และอัปเดต UI โดยไม่เกิด Infinite Loop",
                        "Module 3: ซิงค์สถานะการวิ่ง (Sprint State) และการลดหย่อนสตามินาที่ Server ตรวจสอบอย่างถูกต้อง"
                    }
                },

                // ==========================================
                // Lab 06: Custom Messages & In-Game Chat
                // ==========================================
                new LabStarterManifest
                {
                    LabNumber = 6,
                    LabId = "lab_06",
                    TitleTh = "Custom Network Messages & In-Game Chat",
                    TitleEn = "Custom Network Messages & In-Game Chat",
                    PackageFileName = "DG333_Lab06_Starter.unitypackage",
                    TargetProjectFolder = "src/labs-um/lab_06-UMBroadcast",
                    RequiredPackages = new[] { "Mirror", "Input System", "Cinemachine", "URP", "TextMesh Pro" },
                    AssetPaths = new[]
                    {
                        "Assets/01_Laboratory/Scenes/02-UM-Arena-Online.unity",
                        "Assets/01_Laboratory/Prefabs/UI/Canvas-Chat.prefab",
                        "Assets/01_Laboratory/Prefabs/UI/Chat-Display.prefab",
                        "Assets/01_Laboratory/Scripts/Core",
                        "Assets/TextMesh Pro"
                    },
                    SupplementaryAssets = new[]
                    {
                        "Chat UI Canvas: โครงสร้างหน้าต่างแชตพร้อม ScrollRect, Content Container, InputField และ Send Button",
                        "Chat Message Item Prefab: บับเบิ้ลข้อความสำเร็จรูปพร้อมชื่อผู้ส่งและเวลา"
                    },
                    StudentTasks = new[]
                    {
                        "Module 1: นิยาม struct ChatMessage : NetworkMessage (senderName, messageText, channelId, timestamp)",
                        "Module 2: พัฒนา UM_ChatConnector.cs ฝั่ง Client ลงทะเบียน NetworkClient.RegisterHandler<ChatMessage>",
                        "Module 3: พัฒนา UM_ChatBroadcastService.cs ฝั่ง Server ตรวจสอบข้อความและ Broadcast ผ่าน NetworkServer.SendToAll"
                    }
                },

                // ==========================================
                // Lab 07: Match Session, GameState & World Spawning
                // ==========================================
                new LabStarterManifest
                {
                    LabNumber = 7,
                    LabId = "lab_07",
                    TitleTh = "Match Session, GameState & World Spawning",
                    TitleEn = "Match Session, GameState & World Spawning",
                    PackageFileName = "DG333_Lab07_Starter.unitypackage",
                    TargetProjectFolder = "src/labs-um/lab_07-UMGameState",
                    RequiredPackages = new[] { "Mirror", "Input System", "Cinemachine", "URP" },
                    AssetPaths = new[]
                    {
                        "Assets/01_Laboratory/Scenes/02-UM-Arena-Online.unity",
                        "Assets/01_Laboratory/Prefabs/World/WorldEntity_HealthPack.prefab",
                        "Assets/01_Laboratory/Prefabs/UI",
                        "Assets/01_Laboratory/Scripts/Core",
                        "Assets/ThirdParty/Starter Assets"
                    },
                    SupplementaryAssets = new[]
                    {
                        "World Entity Prefab: กล่องยา WorldEntity_HealthPack.prefab หมุนลอยได้กลางฉาก",
                        "Match UI Canvas: แถบเวลานับถอยหลัง, แต้ม Best-of-3 และป้ายประกาศผู้ชนะรอบ"
                    },
                    StudentTasks = new[]
                    {
                        "Module 1: พัฒนา UM_GameStateManager.cs จัดการ State Machine (Waiting, Countdown, InRound, RoundOver, MatchOver)",
                        "Module 2: เขียน ServerWorldSpawner.cs สุ่มเกิด Item กล่องยาและ Power-up ที่ Server และ Spawn สู่เครือข่าย",
                        "Module 3: เชื่อมโยงเงื่อนไขการตาย การให้คะแนน และการรีเซตรอบการแข่งขันแบบ Networked"
                    }
                },

                // ==========================================
                // Lab 08: Network AI & Wave Spawner
                // ==========================================
                new LabStarterManifest
                {
                    LabNumber = 8,
                    LabId = "lab_08",
                    TitleTh = "Network AI & Wave Spawner",
                    TitleEn = "Network AI & Wave Spawner",
                    PackageFileName = "DG333_Lab08_Starter.unitypackage",
                    TargetProjectFolder = "src/labs-um/lab_08-UMNetworkAI",
                    RequiredPackages = new[] { "Mirror", "Input System", "AI Navigation (com.unity.ai.navigation)", "URP" },
                    AssetPaths = new[]
                    {
                        "Assets/01_Laboratory/Scenes/03-UM-BaseDefense.unity",
                        "Assets/01_Laboratory/Prefabs/AI/UM_Enemy_FSM.prefab",
                        "Assets/01_Laboratory/Prefabs/AI/AI_TelegraphRing.prefab",
                        "Assets/01_Laboratory/Scenes/UM_Arena_NavMesh.asset",
                        "Assets/01_Laboratory/Scripts/Core"
                    },
                    SupplementaryAssets = new[]
                    {
                        "Enemy Monster Prefab: โมเดลศัตรูพร้อม Rigging, Animator และ NavMeshAgent",
                        "Attack Telegraph Ring: วงแหวนสีแดงแสดงพื้นที่โจมตีล่วงหน้าของมอนสเตอร์",
                        "Pre-baked NavMesh: พื้นที่เดินสำหรับ AI ที่อบไว้เรียบร้อยในฉาก Base Defense"
                    },
                    StudentTasks = new[]
                    {
                        "Module 1: พัฒนา UM_NetworkAIAgent.cs รันการตัดสินใจ AI (Patrol, Chase, Attack) ที่ Server ฝั่งเดียว",
                        "Module 2: ซิงค์ตำแหน่ง, ทิศทาง และแอนิเมชันของศัตรูผ่าน NetworkTransform / RPCs",
                        "Module 3: พัฒนา UM_AIWaveSpawner.cs ปล่อยคลื่นศัตรูเป็นระลอกตามเวลาที่กำหนด"
                    }
                },

                // ==========================================
                // Lab 09: Server Validation & Host Security
                // ==========================================
                new LabStarterManifest
                {
                    LabNumber = 9,
                    LabId = "lab_09",
                    TitleTh = "Server Validation & Host Security",
                    TitleEn = "Server Validation & Host Security",
                    PackageFileName = "DG333_Lab09_Starter.unitypackage",
                    TargetProjectFolder = "src/labs-um/lab_09-UMHostAuth",
                    RequiredPackages = new[] { "Mirror", "Input System", "Cinemachine", "URP" },
                    AssetPaths = new[]
                    {
                        "Assets/01_Laboratory/Scenes/02-UM-Arena-Online.unity",
                        "Assets/01_Laboratory/Prefabs/AI/AI_BaseObjective.prefab",
                        "Assets/01_Laboratory/Prefabs/Characters/UM_Player.prefab",
                        "Assets/01_Laboratory/Scripts/Core"
                    },
                    SupplementaryAssets = new[]
                    {
                        "Capture Zone Prefab: เสาและวงแหวนยึดพื้นที่ AI_BaseObjective พร้อม Shader แสดงเปอร์เซ็นต์",
                        "Security Test Mock: เครื่องมือจำลองการส่งข้อมูลพิกัดผิดปกติ (Speed-hack / Teleport emulator)"
                    },
                    StudentTasks = new[]
                    {
                        "Module 1: พัฒนา UM_ServerValidator.cs ตรวจสอบระยะการก้าวและ Speed ของ Client ป้องกัน Speed-hack",
                        "Module 2: พัฒนาการตรวจสอบความถูกต้องของการโจมตีและ Hitbox verification ที่ Server",
                        "Module 3: พัฒนา UM_BaseObjective.cs คำนวณความคืบหน้าการยึดพื้นที่โดย Server มีสิทธิ์ขาด"
                    }
                },

                // ==========================================
                // Lab 10: Lobby, Room Management & RoomPlayer
                // ==========================================
                new LabStarterManifest
                {
                    LabNumber = 10,
                    LabId = "lab_10",
                    TitleTh = "Lobby, Room Management & RoomPlayer",
                    TitleEn = "Lobby, Room Management & RoomPlayer",
                    PackageFileName = "DG333_Lab10_Starter.unitypackage",
                    TargetProjectFolder = "src/labs-um/lab_10-UMLobby",
                    RequiredPackages = new[] { "Mirror", "Input System", "Cinemachine", "URP", "TextMesh Pro" },
                    AssetPaths = new[]
                    {
                        "Assets/01_Laboratory/Scenes/04-UM-Lobby.unity",
                        "Assets/01_Laboratory/Scenes/02-UM-Arena-Online.unity",
                        "Assets/01_Laboratory/Prefabs/Lobby/UM_RoomPlayer.prefab",
                        "Assets/01_Laboratory/Prefabs/Characters/UM_Player.prefab",
                        "Assets/01_Laboratory/Scripts/Core",
                        "Assets/TextMesh Pro"
                    },
                    SupplementaryAssets = new[]
                    {
                        "Dedicated Lobby Scene: ฉากล็อบบี้เฉพาะ 04-UM-Lobby.unity สำหรับรอผู้เล่น",
                        "Room UI Canvas: แผงแสดงช่องผู้เล่น (Player Slots), ปุ่ม Ready, ปุ่ม Start Game และช่องเลือกสี",
                        "RoomPlayer Prefab: Prefab ผู้เล่นในล็อบบี้ติดตั้ง NetworkRoomPlayer"
                    },
                    StudentTasks = new[]
                    {
                        "Module 1: พัฒนา CustomRoomManager.cs สืบทอดจาก NetworkRoomManager ควบคุมการสลับ Scene จาก Lobby สู่ Arena",
                        "Module 2: พัฒนา UM_RoomPlayer.cs ซิงค์สถานะ Ready, ชื่อ และสีตัวละครของผู้เล่นทุกคน",
                        "Module 3: เชื่อมต่อ UI ล็อบบี้และป้องกันการกดเริ่มเกมหากผู้เล่นทุกคนยังไม่พร้อม"
                    }
                }
            };

            return _manifests;
        }

        [MenuItem("DG333/Starter Packages/Export Starter Package Window...", false, 10)]
        public static void OpenWindow()
        {
            var window = GetWindow<DG333_StarterPackageExporter>("Starter Packages Exporter");
            window.minSize = new Vector2(720, 600);
            window.Show();
        }

        [MenuItem("DG333/Starter Packages/Export Current Project as Starter Package", false, 11)]
        public static void ExportCurrentProjectMenu()
        {
            int labNum = DetectCurrentLabNumber();
            if (labNum > 0)
            {
                ExportLabStarter(labNum);
            }
            else
            {
                EditorUtility.DisplayDialog("DG333 Exporter", 
                    "ไม่สามารถระบุเลข Lab อัตโนมัติจากโปรเจกต์ปัจจุบันได้\nกรุณาเปิดหน้าต่าง Export Starter Package Window เพื่อเลือกแลปที่ต้องการ", "ตกลง");
            }
        }

        [MenuItem("DG333/Starter Packages/Open Packages Output Folder", false, 30)]
        public static void OpenOutputFolderMenu()
        {
            string outDir = GetResolvedOutputDir();
            if (!Directory.Exists(outDir))
            {
                Directory.CreateDirectory(outDir);
            }
            EditorUtility.RevealInFinder(outDir);
        }

        private void OnEnable()
        {
            if (string.IsNullOrEmpty(_customOutputDir))
            {
                _customOutputDir = GetResolvedOutputDir();
            }
        }

        private void OnGUI()
        {
            List<LabStarterManifest> manifests = GetManifests();

            // Header Banner
            GUILayout.BeginVertical(EditorStyles.helpBox);
            GUILayout.Space(4);
            EditorGUILayout.LabelField("📦 DG333 Starter Package Exporter", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("เครื่องมือสร้างและส่งออกไฟล์ .unitypackage ตั้งต้นสำหรับ Lab 01 - 10 พร้อมกำหนด Supplementary Assets ที่ถูกต้อง", EditorStyles.miniLabel);
            GUILayout.Space(4);
            GUILayout.EndVertical();

            GUILayout.Space(6);

            // Output Folder Setting
            GUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Output Folder:", GUILayout.Width(90));
            _customOutputDir = EditorGUILayout.TextField(_customOutputDir);
            if (GUILayout.Button("Browse...", GUILayout.Width(75)))
            {
                string chosen = EditorUtility.OpenFolderPanel("Select Output Directory for .unitypackage", _customOutputDir, "");
                if (!string.IsNullOrEmpty(chosen)) _customOutputDir = chosen;
            }
            if (GUILayout.Button("Open", GUILayout.Width(55)))
            {
                OpenOutputFolderMenu();
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(8);

            // Global Actions Toolbar
            GUILayout.BeginHorizontal();
            GUI.backgroundColor = new Color(0.3f, 0.7f, 1.0f);
            if (GUILayout.Button("🚀 Export All Lab Packages (1 - 10)", GUILayout.Height(30)))
            {
                if (EditorUtility.DisplayDialog("ยืนยันการส่งออกทุกแพ็กเกจ", 
                    "ต้องการส่งออก .unitypackage สำหรับทุกแลป (1 - 10) ไปยังโฟลเดอร์ปลายทางใช่หรือไม่?", "ส่งออกทั้งหมด", "ยกเลิก"))
                {
                    ExportAllLabsStarter(_customOutputDir);
                }
            }
            GUI.backgroundColor = Color.white;

            int currentLab = DetectCurrentLabNumber();
            if (currentLab > 0)
            {
                GUI.backgroundColor = new Color(0.4f, 0.9f, 0.4f);
                if (GUILayout.Button($"⭐ Export Current Lab ({currentLab})", GUILayout.Height(30), GUILayout.Width(220)))
                {
                    ExportLabStarter(currentLab, _customOutputDir);
                }
                GUI.backgroundColor = Color.white;
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(8);

            // Lab Selection Tabs
            string[] labTitles = manifests.Select(m => $"Lab {m.LabNumber:00}").ToArray();
            _selectedLabTab = GUILayout.Toolbar(_selectedLabTab, labTitles);

            GUILayout.Space(6);

            // Lab Detail View
            if (_selectedLabTab >= 0 && _selectedLabTab < manifests.Count)
            {
                LabStarterManifest manifest = manifests[_selectedLabTab];

                _scrollPosition = GUILayout.BeginScrollView(_scrollPosition);
                
                // Manifest Card Header
                GUILayout.BeginVertical("box");
                EditorGUILayout.LabelField($"Lab {manifest.LabNumber:00}: {manifest.TitleTh}", EditorStyles.boldLabel);
                EditorGUILayout.LabelField($"Filename: {manifest.PackageFileName}", EditorStyles.miniBoldLabel);
                GUILayout.EndVertical();

                GUILayout.Space(6);

                // Required Packages Box
                EditorGUILayout.LabelField("⚡ Required Unity Packages:", EditorStyles.boldLabel);
                GUILayout.BeginVertical("box");
                foreach (var pkg in manifest.RequiredPackages)
                {
                    EditorGUILayout.LabelField($"• {pkg}", EditorStyles.wordWrappedMiniLabel);
                }
                GUILayout.EndVertical();

                GUILayout.Space(6);

                // Supplementary Assets Box
                EditorGUILayout.LabelField("🎨 Supplementary Assets จัดเตรียมให้ในแพ็กเกจ:", EditorStyles.boldLabel);
                GUILayout.BeginVertical("box");
                foreach (var asset in manifest.SupplementaryAssets)
                {
                    EditorGUILayout.LabelField($"• {asset}", EditorStyles.wordWrappedMiniLabel);
                }
                GUILayout.EndVertical();

                GUILayout.Space(6);

                // Student Tasks Box
                EditorGUILayout.LabelField("💻 สิ่งที่นักศึกษาต้องลงมือพัฒนา (Student Implementation):", EditorStyles.boldLabel);
                GUILayout.BeginVertical("box");
                foreach (var task in manifest.StudentTasks)
                {
                    EditorGUILayout.LabelField($"• {task}", EditorStyles.wordWrappedMiniLabel);
                }
                GUILayout.EndVertical();

                GUILayout.Space(6);

                // Included Asset Paths Box
                EditorGUILayout.LabelField("📁 Asset Paths ที่จะถูกบรรจุใน Package:", EditorStyles.boldLabel);
                GUILayout.BeginVertical("box");
                foreach (var path in manifest.AssetPaths)
                {
                    bool exists = Directory.Exists(path) || File.Exists(path);
                    string status = exists ? "✅" : "⚠️ (ไม่พบในโปรเจกต์นี้)";
                    EditorGUILayout.LabelField($"{status} {path}", EditorStyles.miniLabel);
                }
                GUILayout.EndVertical();

                GUILayout.Space(12);

                // Individual Export Button
                GUI.backgroundColor = new Color(0.2f, 0.8f, 0.5f);
                if (GUILayout.Button($"📦 ส่งออกไฟล์ {manifest.PackageFileName}", GUILayout.Height(36)))
                {
                    ExportLabStarter(manifest.LabNumber, _customOutputDir);
                }
                GUI.backgroundColor = Color.white;

                GUILayout.EndScrollView();
            }
        }

        /// <summary>
        /// คำนวณ Root Directory ของ Repository
        /// </summary>
        public static string GetRepoRootDir()
        {
            // Application.dataPath = .../src/labs/lab_01-local-multiplayer/Assets or .../src/labs-um/lab_02-UMBasicCom/Assets
            string projectDir = Directory.GetParent(Application.dataPath)?.FullName;
            if (projectDir == null) return Application.dataPath;

            DirectoryInfo cur = new DirectoryInfo(projectDir);
            while (cur != null)
            {
                if (File.Exists(Path.Combine(cur.FullName, "dg333-multi-labs-um.code-workspace")) ||
                    Directory.Exists(Path.Combine(cur.FullName, "docs", "03-lab-sheets")))
                {
                    return cur.FullName;
                }
                cur = cur.Parent;
            }

            return Path.GetFullPath(Path.Combine(projectDir, "..", ".."));
        }

        /// <summary>
        /// หาโฟลเดอร์ปลายทางสำหรับเก็บ .unitypackage
        /// </summary>
        public static string GetResolvedOutputDir(string customDir = null)
        {
            if (!string.IsNullOrEmpty(customDir))
            {
                return Path.GetFullPath(customDir);
            }

            string repoRoot = GetRepoRootDir();
            string defaultOut = Path.Combine(repoRoot, DefaultRelativeOutputDir.Replace('/', Path.DirectorySeparatorChar));
            return Path.GetFullPath(defaultOut);
        }

        /// <summary>
        /// ตรวจหาเลข Lab จากชื่อโฟลเดอร์ของโปรเจกต์ปัจจุบัน
        /// </summary>
        public static int DetectCurrentLabNumber()
        {
            string projectDir = Directory.GetParent(Application.dataPath)?.Name ?? "";
            
            // ตรวจรูปแบบ lab_01, lab_02, lab_10
            for (int i = 1; i <= 10; i++)
            {
                if (projectDir.IndexOf($"lab_{i:00}", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    projectDir.IndexOf($"lab_{i}", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    projectDir.IndexOf($"lab{i:00}", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    projectDir.IndexOf($"lab{i}", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return i;
                }
            }

            return 0;
        }

        /// <summary>
        /// ส่งออก Starter Package ของ Lab ที่กำหนด
        /// </summary>
        public static bool ExportLabStarter(int labNumber, string outputFolder = null)
        {
            var manifests = GetManifests();
            var manifest = manifests.FirstOrDefault(m => m.LabNumber == labNumber);

            if (manifest == null)
            {
                Debug.LogError($"[DG333 Exporter] ไม่พบข้อมูล Manifest สำหรับ Lab {labNumber}");
                return false;
            }

            string targetDir = GetResolvedOutputDir(outputFolder);
            if (!Directory.Exists(targetDir))
            {
                Directory.CreateDirectory(targetDir);
            }

            string fullOutPath = Path.Combine(targetDir, manifest.PackageFileName);

            // ตรวจสอบและกรองเฉพาะ Path ที่มีอยู่จริงในโปรเจกต์นี้
            List<string> validPaths = new List<string>();
            foreach (var path in manifest.AssetPaths)
            {
                if (Directory.Exists(path) || File.Exists(path))
                {
                    validPaths.Add(path);
                }
            }

            if (validPaths.Count == 0)
            {
                Debug.LogWarning($"[DG333 Exporter] ในโปรเจกต์ปัจจุบัน ({Application.dataPath}) ไม่พบ Assets ตาม Path ของ Lab {labNumber}");
                EditorUtility.DisplayDialog("แจ้งเตือน", 
                    $"ไม่พบ Assets ที่ตรงกับรายการของ Lab {labNumber} ในโปรเจกต์นี้\nกรุณาเปิดโปรเจกต์ {manifest.TargetProjectFolder} แล้วลองใหม่อีกครั้ง", "ตกลง");
                return false;
            }

            EditorUtility.DisplayProgressBar("DG333 Exporter", $"กำลังส่งออก {manifest.PackageFileName}...", 0.5f);

            try
            {
                Debug.Log($"[DG333 Exporter] เริ่มต้นส่งออก {manifest.PackageFileName} ({validPaths.Count} paths)...");
                AssetDatabase.ExportPackage(validPaths.ToArray(), fullOutPath, ExportPackageOptions.Recurse | ExportPackageOptions.IncludeDependencies);
                
                FileInfo fi = new FileInfo(fullOutPath);
                long sizeKb = fi.Exists ? fi.Length / 1024 : 0;

                Debug.Log($"<color=green>[DG333 Exporter] ส่งออกสำเร็จ!</color> บันทึกที่: {fullOutPath} (ขนาด: {sizeKb:N0} KB)");

                if (!Application.isBatchMode)
                {
                    bool open = EditorUtility.DisplayDialog("ส่งออกสำเร็จ!", 
                        $"สร้างไฟล์แพ็กเกจตั้งต้นเรียบร้อยแล้ว:\n{manifest.PackageFileName}\n\nขนาด: {sizeKb:N0} KB\nปลายทาง: {fullOutPath}", 
                        "เปิดโฟลเดอร์ปลายทาง", "ปิด");
                    if (open)
                    {
                        EditorUtility.RevealInFinder(fullOutPath);
                    }
                }

                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[DG333 Exporter] เกิดข้อผิดพลาดในการส่งออกแพ็กเกจ: {ex.Message}");
                return false;
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        /// <summary>
        /// ส่งออก Starter Package ของทุกแลปที่มีอยู่ในโปรเจกต์นี้
        /// </summary>
        public static void ExportAllLabsStarter(string outputFolder = null)
        {
            var manifests = GetManifests();
            int successCount = 0;

            for (int i = 0; i < manifests.Count; i++)
            {
                var m = manifests[i];
                EditorUtility.DisplayProgressBar("DG333 Exporter", $"กำลังประมวลผล Lab {m.LabNumber}...", (float)i / manifests.Count);
                if (ExportLabStarter(m.LabNumber, outputFolder))
                {
                    successCount++;
                }
            }

            EditorUtility.ClearProgressBar();
            Debug.Log($"[DG333 Exporter] การส่งออกทั้งหมดเสร็จสิ้น: สำเร็จ {successCount}/{manifests.Count} รายการ");
        }

        #region CLI Automation Endpoints

        /// <summary>
        /// Batchmode CLI: ส่งออกโปรเจกต์ปัจจุบัน
        /// ตัวอย่าง: Unity.exe -batchmode -quit -projectPath "src/labs/lab_01-local-multiplayer" -executeMethod DG333.EditorTools.DG333_StarterPackageExporter.ExportCurrentProjectCLI
        /// </summary>
        public static void ExportCurrentProjectCLI()
        {
            int labNum = DetectCurrentLabNumber();
            if (labNum <= 0)
            {
                Debug.LogError("[DG333 CLI] ไม่สามารถระบุเลข Lab จากโปรเจกต์ปัจจุบันได้");
                EditorApplication.Exit(1);
                return;
            }

            bool ok = ExportLabStarter(labNum);
            EditorApplication.Exit(ok ? 0 : 1);
        }

        /// <summary>
        /// Batchmode CLI: ส่งออกทุกแลปที่พบบนโปรเจกต์นี้
        /// </summary>
        public static void ExportAllCLI()
        {
            ExportAllLabsStarter();
            EditorApplication.Exit(0);
        }

        #endregion
    }
}
#endif
