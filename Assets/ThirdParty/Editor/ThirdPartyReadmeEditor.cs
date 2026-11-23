using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace DG333.Tools
{
    [CustomEditor(typeof(ThirdPartyReadme))]
    public class ThirdPartyReadmeEditor : UnityEditor.Editor
    {
        private const float SPACE = 12f;
        private static readonly Color LINK_COLOR = new Color(0x00 / 255f, 0x78 / 255f, 0xDA / 255f, 1f);
        private static readonly Color OK_COLOR = new Color(0.30f, 0.69f, 0.31f);
        private static readonly Color MISSING_COLOR = new Color(0.90f, 0.35f, 0.25f);

        private bool _isEditing;
        private GUIStyle _titleStyle;
        private GUIStyle _headingStyle;
        private GUIStyle _bodyStyle;
        private GUIStyle _linkStyle;

        private const int MAX_DETECT_FILE_BYTES = 256 * 1024;

        // รายชื่อไฟล์ทั้งหมดใน Assets/ (ไม่รวม .meta) — สแกนครั้งเดียวต่อการเปิด Inspector หรือเมื่อกด "ตรวจใหม่"
        private static List<string> _assetFiles;

        private void OnEnable()
        {
            _assetFiles = null;
        }

        /// <summary>
        /// หาว่า asset ติดตั้งแล้วหรือยัง โดยไม่ขึ้นกับชื่อโฟลเดอร์: ค้นไฟล์ชื่อตรง DetectFile (เช่น license*) ทั่ว Assets/
        /// ที่มีคำใน DetectKeywords — ถ้าไม่เจอค่อยดูว่ามีโฟลเดอร์ AssetFolder ไหม คืนค่า path โฟลเดอร์ที่พบ หรือ null
        /// </summary>
        private static string FindInstalledPath(ThirdPartyReadme.Entry entry)
        {
            _assetFiles ??= ScanAssetFiles();
            var namePattern = new Regex("^" + Regex.Escape(entry.DetectFile).Replace("\\*", ".*").Replace("\\?", ".") + "$", RegexOptions.IgnoreCase);
            var keywords = entry.DetectKeywords.Where(k => !string.IsNullOrWhiteSpace(k)).ToArray();

            foreach (var file in _assetFiles)
            {
                if (!namePattern.IsMatch(Path.GetFileName(file)))
                {
                    continue;
                }
                if (keywords.Length == 0 || FileContainsAny(file, keywords))
                {
                    return ToPackageRoot(Path.GetDirectoryName(file)?.Replace('\\', '/'));
                }
            }

            if (!string.IsNullOrEmpty(entry.AssetFolder) && AssetDatabase.IsValidFolder("Assets/" + entry.AssetFolder))
            {
                return "Assets/" + entry.AssetFolder;
            }
            return null;
        }

        // Assets/ThirdParty/<Package>/Sub/Dir -> Assets/ThirdParty/<Package> (แสดงโฟลเดอร์หลักของ package)
        private static string ToPackageRoot(string dir)
        {
            const string THIRD_PARTY_PREFIX = "Assets/ThirdParty/";
            if (dir == null || !dir.StartsWith(THIRD_PARTY_PREFIX, StringComparison.OrdinalIgnoreCase))
            {
                return dir;
            }
            var slash = dir.IndexOf('/', THIRD_PARTY_PREFIX.Length);
            return slash < 0 ? dir : dir.Substring(0, slash);
        }

        private static List<string> ScanAssetFiles()
        {
            var root = Path.GetDirectoryName(Application.dataPath);
            return Directory.EnumerateFiles(Application.dataPath, "*", SearchOption.AllDirectories)
                .Where(f => !f.EndsWith(".meta", StringComparison.OrdinalIgnoreCase))
                .Select(f => Path.GetRelativePath(root, f).Replace('\\', '/'))
                .ToList();
        }

        private static bool FileContainsAny(string assetPath, string[] keywords)
        {
            try
            {
                var info = new FileInfo(assetPath);
                if (info.Length > MAX_DETECT_FILE_BYTES)
                {
                    return false;
                }
                var text = File.ReadAllText(assetPath);
                return keywords.Any(k => text.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0);
            }
            catch (IOException)
            {
                return false;
            }
        }

        [MenuItem("DG333/Third-party Assets", priority = 100)]
        private static void SelectReadme()
        {
            var ids = AssetDatabase.FindAssets("t:" + nameof(ThirdPartyReadme));
            if (ids.Length == 0)
            {
                Debug.LogWarning("[DG333] ไม่พบ ThirdParty-Readme.asset ในโปรเจกต์");
                return;
            }
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<ThirdPartyReadme>(AssetDatabase.GUIDToAssetPath(ids[0]));
        }

        protected override void OnHeaderGUI()
        {
            InitStyles();
            var readme = (ThirdPartyReadme)target;
            GUILayout.BeginVertical("In BigTitle");
            GUILayout.Label(readme.Title, _titleStyle);
            GUILayout.EndVertical();
        }

        public override void OnInspectorGUI()
        {
            InitStyles();
            var readme = (ThirdPartyReadme)target;

            GUILayout.BeginHorizontal();
            _isEditing = GUILayout.Toggle(_isEditing, _isEditing ? "เสร็จสิ้นการแก้ไข" : "แก้ไขรายการ", "Button");
            if (GUILayout.Button("ตรวจใหม่", GUILayout.Width(80f)))
            {
                _assetFiles = null;
            }
            GUILayout.EndHorizontal();
            if (_isEditing)
            {
                DrawDefaultInspector();
                return;
            }

            if (!string.IsNullOrEmpty(readme.Description))
            {
                GUILayout.Label(readme.Description, _bodyStyle);
                GUILayout.Space(SPACE);
            }

            if (readme.Entries == null || readme.Entries.Length == 0)
            {
                GUILayout.Label("โปรเจกต์นี้ไม่มี third-party asset — ไม่ต้องดาวน์โหลดอะไรเพิ่ม", _bodyStyle);
                return;
            }

            foreach (var entry in readme.Entries)
            {
                DrawEntry(entry);
                GUILayout.Space(SPACE);
            }
        }

        private void DrawEntry(ThirdPartyReadme.Entry entry)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            GUILayout.Label(entry.DisplayName, _headingStyle);

            var foundAt = FindInstalledPath(entry);
            var previous = GUI.contentColor;
            GUI.contentColor = foundAt != null ? OK_COLOR : MISSING_COLOR;
            GUILayout.Label(foundAt != null ? "✔ ติดตั้งแล้ว" : "✘ ยังไม่ได้ติดตั้ง — ดาวน์โหลดจากลิงก์ด้านล่าง", EditorStyles.boldLabel);
            GUI.contentColor = previous;
            if (foundAt != null)
            {
                GUILayout.Label("พบที่: " + foundAt, EditorStyles.miniLabel);
            }
            else if (!string.IsNullOrEmpty(entry.AssetFolder))
            {
                GUILayout.Label("แนะนำให้วางที่: Assets/" + entry.AssetFolder, EditorStyles.miniLabel);
            }

            GUILayout.Label($"ผู้สร้าง: {entry.Author}    License: {entry.License}", _bodyStyle);

            DrawLink(entry.LinkText, entry.Url);
            DrawLink(entry.AltLinkText, entry.AltUrl);

            if (!string.IsNullOrEmpty(entry.Note))
            {
                GUILayout.Label(entry.Note, EditorStyles.wordWrappedMiniLabel);
            }

            EditorGUILayout.EndVertical();
        }

        private void DrawLink(string text, string url)
        {
            if (string.IsNullOrEmpty(url))
            {
                return;
            }
            var label = new GUIContent(string.IsNullOrEmpty(text) ? url : text, url);
            var position = GUILayoutUtility.GetRect(label, _linkStyle);

            Handles.BeginGUI();
            Handles.color = _linkStyle.normal.textColor;
            Handles.DrawLine(new Vector3(position.xMin, position.yMax), new Vector3(position.xMax, position.yMax));
            Handles.color = Color.white;
            Handles.EndGUI();

            EditorGUIUtility.AddCursorRect(position, MouseCursor.Link);
            if (GUI.Button(position, label, _linkStyle))
            {
                Application.OpenURL(url);
            }
        }

        private void InitStyles()
        {
            if (_bodyStyle != null)
            {
                return;
            }
            _bodyStyle = new GUIStyle(EditorStyles.label) { wordWrap = true, fontSize = 13, richText = true };
            _titleStyle = new GUIStyle(_bodyStyle) { fontSize = 24 };
            _headingStyle = new GUIStyle(_bodyStyle) { fontSize = 16, fontStyle = FontStyle.Bold };
            _linkStyle = new GUIStyle(_bodyStyle) { wordWrap = false, stretchWidth = false };
            _linkStyle.normal.textColor = LINK_COLOR;
            _linkStyle.hover.textColor = LINK_COLOR;
        }
    }
}
