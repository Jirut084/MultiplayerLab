using System;
using UnityEngine;

namespace DG333.Tools
{
    /// <summary>
    /// รายการสิ่งที่โปรเจคต้องใช้ (Unity version, ตั้งค่าโปรเจค, Package, ขั้นตอนเริ่มใช้งาน)
    /// แสดงผลใน Inspector พร้อมตรวจสถานะจริงของเครื่อง (Editor-only — ไม่ติดไปกับ build)
    /// เปิดดูได้ที่ Assets/Project-Readme.asset หรือเมนู DG333 > Project Requirements
    /// </summary>
    [CreateAssetMenu(fileName = "Project-Readme", menuName = "DG333/Project Requirements")]
    public class ProjectRequirements : ScriptableObject
    {
        [SerializeField] private string _title = "Lab 00 — UMPrototype";
        [SerializeField, TextArea(2, 6)] private string _description =
            "Master Prototype: ระบบเล่นพื้นฐานจาก lab_01 (Local Multiplayer) ปรับเป็น Network Multiplayer ด้วย Mirror\n" +
            "ตรวจสถานะด้านล่างและทำตามขั้นตอนใน README.md ก่อนเริ่ม Lab 02";
        [SerializeField] private string _expectedUnityVersion = "6000.6.10f1";
        [SerializeField] private PackageRequirement[] _packages =
        {
            new PackageRequirement("com.mirrornetworking.mirror", "Mirror Networking", "96.6.4", true,
                "Network Framework: NetworkManager, SyncVar, Command/Rpc, KCP Transport (ติดตั้งผ่าน OpenUPM Scoped Registry)",
                "โปรเจคคอมไพล์ไม่ผ่านทั้งหมด", "https://openupm.com/packages/com.mirrornetworking.mirror/"),
            new PackageRequirement("com.unity.render-pipelines.universal", "Universal RP", "17.0.3", true,
                "Shader ของ Starter Assets และ VFX", "วัตถุเป็นสีชมพู", ""),
            new PackageRequirement("com.unity.inputsystem", "Input System", "1.20.1", true,
                "รับ Input (เมาส์ คีย์บอร์ด Gamepad) และ Starter Assets", "ตัวละครควบคุมไม่ได้", ""),
            new PackageRequirement("com.unity.cinemachine", "Cinemachine", "3.1.7", true,
                "กล้องไอโซเมตริก + Target Group ครอบผู้เล่นทุกคน", "ไม่มีกล้องตามผู้เล่น", ""),
            new PackageRequirement("com.unity.ugui", "Unity UI", "2.0.0", true,
                "HUD แถบเลือด/Stamina, ผลรอบ, หน้า Connect", "ไม่มี UI", ""),
            new PackageRequirement("com.unity.ai.navigation", "AI Navigation", "2.0.16", true,
                "NavMesh สำหรับ AI Bot (UM_NetworkAIAgent)", "บอทเดินไม่ได้", ""),
            new PackageRequirement("com.unity.multiplayer.playmode", "Multiplayer Play Mode", "3.0.0", false,
                "ทดสอบหลายผู้เล่นใน Editor เดียว", "ต้อง Build ทดสอบแทน", ""),
            new PackageRequirement("com.unity.textmeshpro", "TextMeshPro", "3.0.9", false,
                "ใช้เฉพาะ UM_LobbyUI — ต้อง Import TMP Essential Resources ก่อนใช้ (Window > TextMeshPro)", "ไม่กระทบการเล่นหลัก", ""),
        };
        [SerializeField, TextArea(1, 3)] private string[] _steps =
        {
            "เปิดโปรเจกต์ด้วย Unity 6000.6.10f1 และตรวจฉาก Local",
            "ติดตั้ง Mirror 96.6.4 และเพิ่ม OpenUPM registry ตาม README.md",
            "เลือกเปิดฉากทดสอบ: 01 Local (เครื่องเดียว), 02 Online (PvP), หรือ 03 Base Defense (Co-op ป้องกันฐาน)",
            "ทดสอบหลายผู้เล่น: Window > Multiplayer > Multiplayer Play Mode เพิ่ม Virtual Player → Host ที่หน้าต่างหลัก, Join ที่ Virtual Player",
        };

        public string Title => _title;
        public string Description => _description;
        public string ExpectedUnityVersion => _expectedUnityVersion;
        public PackageRequirement[] Packages => _packages;
        public string[] Steps => _steps;

        [Serializable]
        public class PackageRequirement
        {
            [SerializeField] private string _packageId;
            [SerializeField] private string _displayName;
            [SerializeField] private string _expectedVersion;
            [Tooltip("ติ๊ก = จำเป็น ถ้าไม่มีจะใช้งานไม่ได้ / ไม่ติ๊ก = เสริม")]
            [SerializeField] private bool _required = true;
            [SerializeField, TextArea(1, 3)] private string _purpose;
            [SerializeField] private string _ifMissing;
            [SerializeField] private string _url;

            public PackageRequirement(string packageId, string displayName, string expectedVersion, bool required,
                string purpose, string ifMissing, string url)
            {
                _packageId = packageId;
                _displayName = displayName;
                _expectedVersion = expectedVersion;
                _required = required;
                _purpose = purpose;
                _ifMissing = ifMissing;
                _url = url;
            }

            public string PackageId => _packageId;
            public string DisplayName => _displayName;
            public string ExpectedVersion => _expectedVersion;
            public bool Required => _required;
            public string Purpose => _purpose;
            public string IfMissing => _ifMissing;
            public string Url => _url;
        }
    }
}
