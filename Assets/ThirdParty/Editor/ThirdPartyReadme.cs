using System;
using UnityEngine;

namespace DG333.Tools
{
    /// <summary>
    /// รายการ third-party asset ของโปรเจกต์ พร้อมลิงก์ดาวน์โหลด (Editor-only — ไม่ติดไปกับ build)
    /// เปิดดูได้ที่ Assets/ThirdParty/ThirdParty-Readme.asset หรือเมนู DG333 > Third-party Assets
    /// </summary>
    [CreateAssetMenu(fileName = "ThirdParty-Readme", menuName = "DG333/Third-party Readme")]
    public class ThirdPartyReadme : ScriptableObject
    {
        [SerializeField] private string _title = "Third-party Assets";
        [SerializeField, TextArea(2, 6)] private string _description;
        [SerializeField] private Entry[] _entries = Array.Empty<Entry>();

        public string Title => _title;
        public string Description => _description;
        public Entry[] Entries => _entries;

        [Serializable]
        public class Entry
        {
            [SerializeField] private string _displayName;
            [SerializeField] private string _author;
            [SerializeField] private string _license;
            [Tooltip("path ที่แนะนำให้วาง (เทียบกับ Assets/) — ใช้แสดงผล และเป็นทางเลือกสุดท้ายในการตรวจ")]
            [SerializeField] private string _assetFolder;
            [Tooltip("ชื่อไฟล์ที่ใช้ตรวจว่าติดตั้งแล้ว ค้นทั้ง Assets/ ไม่สนชื่อโฟลเดอร์ (รองรับ * เช่น license*) — ว่าง = license*")]
            [SerializeField] private string _detectFile = "license*";
            [Tooltip("คำที่ต้องมีในไฟล์ตรวจ (ตรงคำใดคำหนึ่งก็พอ ไม่สนตัวพิมพ์) — ว่าง = ขอแค่มีไฟล์ชื่อตรง")]
            [SerializeField] private string[] _detectKeywords = Array.Empty<string>();
            [SerializeField] private string _linkText;
            [SerializeField] private string _url;
            [SerializeField] private string _altLinkText;
            [SerializeField] private string _altUrl;
            [SerializeField, TextArea(1, 4)] private string _note;

            public string DisplayName => _displayName;
            public string Author => _author;
            public string License => _license;
            public string AssetFolder => _assetFolder;
            public string DetectFile => string.IsNullOrEmpty(_detectFile) ? "license*" : _detectFile;
            public string[] DetectKeywords => _detectKeywords ?? Array.Empty<string>();
            public string LinkText => _linkText;
            public string Url => _url;
            public string AltLinkText => _altLinkText;
            public string AltUrl => _altUrl;
            public string Note => _note;
        }
    }
}
