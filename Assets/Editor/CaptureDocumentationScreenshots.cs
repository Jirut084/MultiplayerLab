#if UNITY_EDITOR
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditorInternal;
using UnityEngine;

namespace Laboratory.Editor
{
    /// <summary>
    /// เครื่องมือช่วยจับภาพหน้าต่าง Hierarchy และ Inspector จริงจาก Unity 6
    /// เพื่อนำไปใช้เป็นภาพประกอบในเอกสาร Lab Sheet 01 (Local Multiplayer)
    /// พร้อมระบบพับ Component ที่ไม่เกี่ยวข้อง เพื่อให้ได้ภาพที่ชัดเจน
    /// </summary>
    public static class CaptureDocumentationScreenshots
    {
        private const string ScenePath = "Assets/01_Laboratory/Scenes/Lab01_LocalMultiplayer_Arena.unity";
        private const string PlayerPrefabPath = "Assets/01_Laboratory/Prefabs/Characters/Player_Character.prefab";
        private static readonly string OutputDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../docs/03-lab-sheets/lab_01/image/raw_captured"));

        private static int _step = 0;
        private static double _nextTime = 0;

        [MenuItem("Laboratory/Capture Documentation Screenshots", false, 100)]
        public static void StartCaptureSequence()
        {
            if (!Directory.Exists(OutputDir))
            {
                Directory.CreateDirectory(OutputDir);
            }

            bool proceed = EditorUtility.DisplayDialog(
                "Capture Documentation Screenshots (Lab 01)",
                "ระบบจะทำการสลับเลือกวัตถุในฉาก 4 ตัวโดยอัตโนมัติ เพื่อจับภาพหน้าต่าง Hierarchy และ Inspector จริง:\n\n" +
                "1. CinemachineCamera_Isometric\n" +
                "2. Cinemachine_TargetGroup\n" +
                "3. Player_Character.prefab (Prefab Mode)\n" +
                "4. GameManager\n\n" +
                "บันทึกผลลัพธ์ไปยัง: " + OutputDir + "\n\n" +
                "คำแนะนำ: ปรับขนาดหน้าต่าง Inspector ให้กว้างและสูงพอที่จะมองเห็นค่าตัวแปรชัดเจนก่อนกดเริ่ม",
                "เริ่มจับภาพ",
                "ยกเลิก"
            );

            if (!proceed) return;

            _step = 1;
            _nextTime = EditorApplication.timeSinceStartup + 0.5;
            EditorApplication.update += RunSequence;
        }

        private static void RunSequence()
        {
            if (EditorApplication.timeSinceStartup < _nextTime) return;

            switch (_step)
            {
                case 1:
                    EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                    var cam = GameObject.Find("CinemachineCamera_Isometric");
                    if (cam != null)
                    {
                        Selection.activeGameObject = cam;
                        EditorGUIUtility.PingObject(cam);
                        ExpandOnlySpecifiedComponents(cam, "CinemachineCamera", "CinemachineVirtualCamera");
                    }
                    _step = 2;
                    _nextTime = EditorApplication.timeSinceStartup + 1.2;
                    break;

                case 2:
                    CaptureCurrentSelection("lab_01_inspector_camera.png");
                    var tg = GameObject.Find("Cinemachine_TargetGroup");
                    if (tg != null)
                    {
                        Selection.activeGameObject = tg;
                        EditorGUIUtility.PingObject(tg);
                        ExpandOnlySpecifiedComponents(tg, "CinemachineTargetGroup");
                    }
                    _step = 3;
                    _nextTime = EditorApplication.timeSinceStartup + 1.2;
                    break;

                case 3:
                    CaptureCurrentSelection("lab_01_inspector_target_group.png");
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
                    if (prefab != null)
                    {
                        Selection.activeObject = prefab;
                        AssetDatabase.OpenAsset(prefab);
                        var stage = PrefabStageUtility.GetCurrentPrefabStage();
                        var root = stage != null ? stage.prefabContentsRoot : prefab;
                        Selection.activeGameObject = root;
                        EditorGUIUtility.PingObject(root);
                        ExpandOnlySpecifiedComponents(root, "PlayerInput", "ThirdPersonController");
                    }
                    _step = 4;
                    _nextTime = EditorApplication.timeSinceStartup + 1.5;
                    break;

                case 4:
                    CaptureCurrentSelection("lab_01_inspector_player_prefab.png");
                    EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                    var gm = GameObject.Find("GameManager");
                    if (gm != null)
                    {
                        Selection.activeGameObject = gm;
                        EditorGUIUtility.PingObject(gm);
                        ExpandOnlySpecifiedComponents(gm, "LocalMultiplayerManager");
                    }
                    _step = 5;
                    _nextTime = EditorApplication.timeSinceStartup + 1.2;
                    break;

                case 5:
                    CaptureCurrentSelection("lab_01_inspector_gamemanager.png");
                    EditorApplication.update -= RunSequence;
                    _step = 0;
                    Debug.Log($"[CaptureDocumentationScreenshots] All 4 screenshots captured successfully to: {OutputDir}");
                    EditorUtility.DisplayDialog(
                        "Capture Complete! 🎉",
                        "จับภาพหน้าต่าง Hierarchy และ Inspector จาก Unity 6 จริงครบทั้ง 4 ภาพเรียบร้อยแล้ว!\n\n" +
                        "1. lab_01_inspector_camera.png\n" +
                        "2. lab_01_inspector_target_group.png\n" +
                        "3. lab_01_inspector_player_prefab.png\n" +
                        "4. lab_01_inspector_gamemanager.png\n\n" +
                        "ไฟล์ถูกบันทึกไปยังโฟลเดอร์เอกสาร:\n" + OutputDir,
                        "ตกลง"
                    );
                    break;
            }
        }

        #region Component Folding Utilities

        public static void SetAllComponentsExpanded(GameObject go, bool expanded)
        {
            if (go == null) return;

            Component[] components = go.GetComponents<Component>();
            foreach (var comp in components)
            {
                if (comp != null)
                {
                    InternalEditorUtility.SetIsInspectorExpanded(comp, expanded);
                }
            }

            ActiveEditorTracker tracker = ActiveEditorTracker.sharedTracker;
            if (tracker != null && tracker.activeEditors != null)
            {
                for (int i = 0; i < tracker.activeEditors.Length; i++)
                {
                    var editor = tracker.activeEditors[i];
                    if (editor != null && editor.target is Component c && c.gameObject == go)
                    {
                        tracker.SetVisible(i, expanded ? 1 : 0);
                    }
                }
                tracker.ForceRebuild();
            }

            RepaintInspector();
        }

        public static void ExpandOnlySpecifiedComponents(GameObject go, params string[] componentNames)
        {
            if (go == null) return;

            Component[] components = go.GetComponents<Component>();
            foreach (var comp in components)
            {
                if (comp == null) continue;
                string typeName = comp.GetType().Name;
                bool shouldExpand = false;

                if (componentNames != null && componentNames.Length > 0)
                {
                    for (int j = 0; j < componentNames.Length; j++)
                    {
                        if (string.Equals(typeName, componentNames[j], StringComparison.OrdinalIgnoreCase) ||
                            typeName.IndexOf(componentNames[j], StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            shouldExpand = true;
                            break;
                        }
                    }
                }

                InternalEditorUtility.SetIsInspectorExpanded(comp, shouldExpand);
            }

            ActiveEditorTracker tracker = ActiveEditorTracker.sharedTracker;
            if (tracker != null && tracker.activeEditors != null)
            {
                for (int i = 0; i < tracker.activeEditors.Length; i++)
                {
                    var editor = tracker.activeEditors[i];
                    if (editor != null && editor.target is Component c && c.gameObject == go)
                    {
                        string typeName = c.GetType().Name;
                        bool shouldExpand = false;

                        if (componentNames != null && componentNames.Length > 0)
                        {
                            for (int j = 0; j < componentNames.Length; j++)
                            {
                                if (string.Equals(typeName, componentNames[j], StringComparison.OrdinalIgnoreCase) ||
                                    typeName.IndexOf(componentNames[j], StringComparison.OrdinalIgnoreCase) >= 0)
                                {
                                    shouldExpand = true;
                                    break;
                                }
                            }
                        }

                        tracker.SetVisible(i, shouldExpand ? 1 : 0);
                    }
                }
                tracker.ForceRebuild();
            }

            RepaintInspector();
        }

        private static void RepaintInspector()
        {
            var inspectorType = typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.InspectorWindow");
            var inspector = EditorWindow.GetWindow(inspectorType);
            if (inspector != null)
            {
                inspector.Focus();
                inspector.Repaint();
            }
        }

        #endregion

        #region Screen Capture Engine

        private static void CaptureCurrentSelection(string fileName)
        {
            try
            {
                var inspectorType = typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.InspectorWindow");
                var hierarchyType = typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.SceneHierarchyWindow");

                var hierarchy = EditorWindow.GetWindow(hierarchyType);
                var inspector = EditorWindow.GetWindow(inspectorType);

                if (hierarchy != null)
                {
                    hierarchy.Focus();
                    hierarchy.Repaint();
                }
                if (inspector != null)
                {
                    inspector.Focus();
                    inspector.Repaint();
                }

                Rect inspRect = inspector != null ? inspector.position : new Rect(2627, 79, 812, 1267);
                Rect hierRect = hierarchy != null ? hierarchy.position : new Rect(0, 79, 649, 740);

                int hierW = Math.Max(100, (int)hierRect.width);
                int hierH = Math.Max(100, (int)hierRect.height);
                int inspW = Math.Max(100, (int)inspRect.width);
                int inspH = Math.Max(100, (int)inspRect.height);

                int totalW = hierW + inspW + 4;
                int totalH = Math.Min(1200, Math.Max(hierH, inspH));

                string savePath = Path.Combine(OutputDir, fileName);

                using (Bitmap combined = new Bitmap(totalW, totalH, PixelFormat.Format24bppRgb))
                {
                    using (System.Drawing.Graphics g = System.Drawing.Graphics.FromImage(combined))
                    {
                        g.Clear(System.Drawing.Color.FromArgb(32, 32, 32));
                        g.CopyFromScreen((int)hierRect.x, (int)hierRect.y, 0, 0, new System.Drawing.Size(hierW, Math.Min(hierH, totalH)));
                        g.CopyFromScreen((int)inspRect.x, (int)inspRect.y, hierW + 4, 0, new System.Drawing.Size(inspW, Math.Min(inspH, totalH)));
                    }

                    combined.Save(savePath, ImageFormat.Png);
                    Debug.Log($"[CaptureDocumentationScreenshots] Saved screenshot: {savePath} ({totalW}x{totalH})");
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[CaptureDocumentationScreenshots] Error capturing {fileName}: {ex.Message}");
            }
        }

        #endregion
    }
}
#endif
