using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace DG333.Tools
{
    /// <summary>
    /// Inspector ของ ProjectRequirements: ตรวจ Unity version, Input Handler, Render Pipeline และ Package จริงของเครื่อง
    /// พร้อมปุ่มลัดสำหรับขั้นตอนเริ่มใช้งาน (ใช้ UnityEditor.Editor เพราะ Mirror ประกาศ namespace Editor)
    /// </summary>
    [CustomEditor(typeof(ProjectRequirements))]
    public class ProjectRequirementsEditor : UnityEditor.Editor
    {
        // เมนูของ UM_SetupLab06.cs (ไฟล์นี้ไม่อยู่ใน starter — ปุ่มจะปิดเมื่อไม่พบ)
        private const string SetupLabTypeName = "DG333.EditorTools.UM_SetupLab06, Assembly-CSharp-Editor";
        private static readonly (string label, string menu)[] LabSetupMenus =
        {
            ("M1 - Broadcast Service on GameManager", "DG333/Lab 06/M1 - Broadcast Service on GameManager"),
            ("M2 - Chat Canvas in Scene", "DG333/Lab 06/M2 - Chat Canvas in Scene"),
            ("M3 - Server Validation (ตรวจสคริปต์)", "DG333/Lab 06/M3 - Server Validation (Check Scripts)"),
        };
        private const string LocalScenePath = "Assets/01_Laboratory/Scenes/01-UM-Arena-Local.unity";
        private const string ArenaScenePath = "Assets/01_Laboratory/Scenes/02-UM-Arena-Online.unity";
        private const string BaseDefenseScenePath = "Assets/01_Laboratory/Scenes/03-UM-BaseDefense.unity";

        private static readonly Color OkColor = new Color(0.30f, 0.69f, 0.31f);
        private static readonly Color WarnColor = new Color(0.95f, 0.70f, 0.20f);
        private static readonly Color MissingColor = new Color(0.90f, 0.35f, 0.25f);
        private static readonly Color LinkColor = new Color(0x00 / 255f, 0x78 / 255f, 0xDA / 255f, 1f);

        private bool _isEditing;
        private PackageInfo[] _installed;
        private GUIStyle _titleStyle, _headingStyle, _bodyStyle, _linkStyle;

        private void OnEnable()
        {
            _installed = null;
        }

        [MenuItem("DG333/Project Requirements", priority = 99)]
        private static void SelectReadme()
        {
            var ids = AssetDatabase.FindAssets("t:" + nameof(ProjectRequirements));
            if (ids.Length == 0)
            {
                // ยังไม่มี asset → สร้างที่ Assets/Project-Readme.asset ด้วยค่าเริ่มต้น
                var created = CreateInstance<ProjectRequirements>();
                AssetDatabase.CreateAsset(created, "Assets/Project-Readme.asset");
                AssetDatabase.SaveAssets();
                Selection.activeObject = created;
                return;
            }
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<ProjectRequirements>(AssetDatabase.GUIDToAssetPath(ids[0]));
        }

        protected override void OnHeaderGUI()
        {
            InitStyles();
            GUILayout.BeginVertical("In BigTitle");
            GUILayout.Label(((ProjectRequirements)target).Title, _titleStyle);
            GUILayout.EndVertical();
        }

        public override void OnInspectorGUI()
        {
            InitStyles();
            var req = (ProjectRequirements)target;

            GUILayout.BeginHorizontal();
            _isEditing = GUILayout.Toggle(_isEditing, _isEditing ? "เสร็จสิ้นการแก้ไข" : "แก้ไขรายการ", "Button");
            if (GUILayout.Button("ตรวจใหม่", GUILayout.Width(80f)))
            {
                _installed = null;
            }
            GUILayout.EndHorizontal();
            if (_isEditing)
            {
                DrawDefaultInspector();
                return;
            }

            _installed ??= PackageInfo.GetAllRegisteredPackages();

            if (!string.IsNullOrEmpty(req.Description))
            {
                GUILayout.Label(req.Description, _bodyStyle);
                GUILayout.Space(12f);
            }

            DrawEnvironment(req);
            GUILayout.Space(12f);
            DrawPackages(req);
            GUILayout.Space(12f);
            DrawSteps(req);
        }

        // ---------------- Environment ----------------

        private void DrawEnvironment(ProjectRequirements req)
        {
            GUILayout.Label("สภาพแวดล้อม", _headingStyle);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            bool versionOk = Application.unityVersion == req.ExpectedUnityVersion;
            DrawStatus(versionOk ? Status.Ok : Status.Warn, $"Unity {Application.unityVersion}",
                versionOk ? null : $"คาดหวัง {req.ExpectedUnityVersion}");

            int handler = ReadActiveInputHandler();
            bool handlerOk = handler == 1 || handler == 2;
            DrawStatus(handlerOk ? Status.Ok : Status.Missing, "Active Input Handling = Input System Package",
                handlerOk ? null : "ตั้งที่ Project Settings > Player > Active Input Handling (ต้องเป็น New หรือ Both)");

            var rp = GraphicsSettings.currentRenderPipeline;
            bool urpOk = rp != null && rp.GetType().Name.Contains("Universal");
            DrawStatus(urpOk ? Status.Ok : Status.Missing, "Render Pipeline = Universal (URP)",
                urpOk ? null : "กำหนด URP Asset ที่ Project Settings > Graphics (ใช้ Assets/Settings/PC_RPAsset)");

            EditorGUILayout.EndVertical();
        }

        private static int ReadActiveInputHandler()
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (assets == null || assets.Length == 0) return -1;
            var prop = new SerializedObject(assets[0]).FindProperty("activeInputHandler");
            return prop != null ? prop.intValue : -1;
        }

        // ---------------- Packages ----------------

        private void DrawPackages(ProjectRequirements req)
        {
            GUILayout.Label("Unity Package", _headingStyle);
            GUILayout.Label("ติดตั้งอัตโนมัติจาก Packages/manifest.json ตอนเปิดโปรเจค — ไม่ต้องดาวน์โหลดเอง", EditorStyles.wordWrappedMiniLabel);

            foreach (var p in req.Packages)
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);

                GUILayout.Label($"{p.DisplayName}   {(p.Required ? "" : "(เสริม)")}", EditorStyles.boldLabel);

                var info = FindInstalled(p.PackageId);
                if (info == null)
                {
                    DrawStatus(p.Required ? Status.Missing : Status.Warn, "ยังไม่ได้ติดตั้ง", p.IfMissing);
                    if (GUILayout.Button("เปิด Package Manager", GUILayout.Width(170f)))
                    {
                        UnityEditor.PackageManager.UI.Window.Open(p.PackageId);
                    }
                }
                else if (IsAtLeast(info.version, p.ExpectedVersion))
                {
                    // เวอร์ชันเท่ากันหรือสูงกว่าที่ทดสอบ ถือว่าผ่าน
                    DrawStatus(Status.Ok, $"ติดตั้งแล้ว  v{info.version}", null);
                }
                else
                {
                    DrawStatus(Status.Warn, $"ติดตั้งแล้ว  v{info.version}", $"ต่ำกว่าที่ทดสอบ (ต้องการ v{p.ExpectedVersion} ขึ้นไป)");
                }

                GUILayout.Label(p.Purpose, EditorStyles.wordWrappedMiniLabel);
                GUILayout.Label(p.PackageId, EditorStyles.miniLabel);
                DrawLink(p.Url);

                EditorGUILayout.EndVertical();
            }

            TmpEssentialsHint();
        }

        private static void TmpEssentialsHint()
        {
            if (!Directory.Exists("Assets/TextMesh Pro"))
            {
                EditorGUILayout.HelpBox(
                    "ยังไม่ได้ Import TMP Essential Resources — ไม่กระทบการเล่นหลัก (HUD ใช้ UI Text) " +
                    "ต้อง Import เมื่อใช้ UM_LobbyUI: Window > TextMeshPro > Import TMP Essential Resources",
                    MessageType.Info);
            }
        }

        /// <summary>เทียบเลขเวอร์ชัน (ตัดส่วน -pre/-exp ท้ายออก) คืน true ถ้า installed >= expected</summary>
        private static bool IsAtLeast(string installed, string expected)
        {
            if (!TryParseVersion(installed, out var have) || !TryParseVersion(expected, out var want))
            {
                return installed == expected;
            }
            return have >= want;
        }

        private static bool TryParseVersion(string text, out System.Version version)
        {
            version = null;
            if (string.IsNullOrEmpty(text)) return false;

            int cut = text.IndexOfAny(new[] { '-', '+' });
            string core = cut >= 0 ? text.Substring(0, cut) : text;
            return System.Version.TryParse(core, out version);
        }

        private PackageInfo FindInstalled(string id)
        {
            foreach (var info in _installed)
            {
                if (info.name == id) return info;
            }
            return null;
        }

        // ---------------- Steps ----------------

        private void DrawSteps(ProjectRequirements req)
        {
            GUILayout.Label("เริ่มใช้งาน", _headingStyle);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            for (int i = 0; i < req.Steps.Length; i++)
            {
                GUILayout.Label($"{i + 1}. {req.Steps[i]}", _bodyStyle);
            }

            GUILayout.Space(6f);
            EditorGUILayout.LabelField("ตัวช่วยประกอบฉาก Lab 06 (กดหลังเขียนสคริปต์ของ Module นั้นเสร็จ):", EditorStyles.boldLabel);
            bool hasSetupTools = System.Type.GetType(SetupLabTypeName) != null;
            if (!hasSetupTools)
            {
                EditorGUILayout.HelpBox("ไม่พบเครื่องมือ Setup ในโปรเจกต์นี้ — ตั้งค่าในฉากตาม lab sheet (ถ้าทำไม่ทัน ผู้สอนจะแจกชุด Completed ให้)", MessageType.Info);
            }
            using (new EditorGUI.DisabledScope(!hasSetupTools))
            {
                foreach (var (label, menu) in LabSetupMenus)
                {
                    if (GUILayout.Button(label, GUILayout.Height(26f)))
                    {
                        EditorApplication.ExecuteMenuItem(menu);
                    }
                }
            }

            GUILayout.Space(4f);
            EditorGUILayout.LabelField("เปิดฉากทดสอบ:", EditorStyles.boldLabel);
            GUILayout.BeginHorizontal();

            bool localExists = File.Exists(LocalScenePath);
            using (new EditorGUI.DisabledScope(!localExists))
            {
                if (GUILayout.Button(localExists ? "01 Local" : "01 (ยังไม่สร้าง)", GUILayout.Height(26f))
                    && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    EditorSceneManager.OpenScene(LocalScenePath);
                }
            }

            bool arenaExists = File.Exists(ArenaScenePath);
            using (new EditorGUI.DisabledScope(!arenaExists))
            {
                if (GUILayout.Button(arenaExists ? "02 Online" : "02 (ยังไม่สร้าง)", GUILayout.Height(26f))
                    && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    EditorSceneManager.OpenScene(ArenaScenePath);
                }
            }

            if (File.Exists(BaseDefenseScenePath))
            {
                if (GUILayout.Button("03 Base Defense", GUILayout.Height(26f))
                    && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    EditorSceneManager.OpenScene(BaseDefenseScenePath);
                }
            }

            GUILayout.EndHorizontal();

            EditorGUILayout.EndVertical();
        }

        // ---------------- UI helpers ----------------

        private enum Status { Ok, Warn, Missing }

        private void DrawStatus(Status status, string text, string detail)
        {
            var prev = GUI.contentColor;
            GUI.contentColor = status == Status.Ok ? OkColor : status == Status.Warn ? WarnColor : MissingColor;
            string icon = status == Status.Ok ? "✔" : status == Status.Warn ? "⚠" : "✘";
            GUILayout.Label($"{icon} {text}", EditorStyles.boldLabel);
            GUI.contentColor = prev;

            if (!string.IsNullOrEmpty(detail))
            {
                GUILayout.Label(detail, EditorStyles.wordWrappedMiniLabel);
            }
        }

        private void DrawLink(string url)
        {
            if (string.IsNullOrEmpty(url)) return;

            var label = new GUIContent(url, url);
            var position = GUILayoutUtility.GetRect(label, _linkStyle);
            EditorGUIUtility.AddCursorRect(position, MouseCursor.Link);
            if (GUI.Button(position, label, _linkStyle))
            {
                Application.OpenURL(url);
            }
        }

        private void InitStyles()
        {
            if (_bodyStyle != null) return;
            _bodyStyle = new GUIStyle(EditorStyles.label) { wordWrap = true, fontSize = 13, richText = true };
            _titleStyle = new GUIStyle(_bodyStyle) { fontSize = 24 };
            _headingStyle = new GUIStyle(_bodyStyle) { fontSize = 16, fontStyle = FontStyle.Bold };
            _linkStyle = new GUIStyle(_bodyStyle) { wordWrap = false, stretchWidth = false, fontSize = 11 };
            _linkStyle.normal.textColor = LinkColor;
            _linkStyle.hover.textColor = LinkColor;
        }
    }
}
