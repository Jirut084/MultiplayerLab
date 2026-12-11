using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DG333.Tools.Tutorial
{
    /// <summary>
    /// หน้าต่าง Tutorial ของ Lab 04: แสดงขั้นตอนตามลำดับ Module พร้อมตรวจผลอัตโนมัติจากโปรเจกต์/ฉาก/Prefab ที่เปิดอยู่
    /// ไม่แก้ไข Asset ใด ๆ ยกเว้นปุ่ม "สร้างไฟล์ ..." ที่สร้างสคริปต์เปล่า (ไม่เขียนทับของเดิม)
    /// เมนู: DG333 > Lab 04 Tutorial
    /// </summary>
    public class Lab04TutorialWindow : EditorWindow
    {
        private const string PrefKeyPrefix = "DG333.Lab04Tutorial.";

        private static readonly Color PassColor = new Color(0.30f, 0.69f, 0.31f);
        private static readonly Color FailColor = new Color(0.90f, 0.35f, 0.25f);
        private static readonly Color UnknownColor = new Color(0.95f, 0.70f, 0.20f);

        private List<TutorialStep> _steps;
        private readonly Dictionary<string, CheckResult> _results = new Dictionary<string, CheckResult>();
        private readonly Dictionary<string, bool> _foldouts = new Dictionary<string, bool>();
        private TutorialStep _current;
        private bool _dirty = true;
        private Vector2 _scroll;
        private GUIStyle _bodyStyle, _detailStyle;

        [MenuItem("DG333/Lab 04 Tutorial", priority = 1)]
        private static void Open()
        {
            var window = GetWindow<Lab04TutorialWindow>("Lab 04 Tutorial");
            window.minSize = new Vector2(420f, 480f);
            window.Show();
        }

        private void OnEnable()
        {
            _steps = Lab04TutorialSteps.Build();
            _dirty = true;

            EditorApplication.hierarchyChanged += MarkDirty;
            EditorApplication.projectChanged += MarkDirty;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorSceneManager.sceneOpened += OnSceneOpened;
            Selection.selectionChanged += MarkDirty;
        }

        private void OnDisable()
        {
            EditorApplication.hierarchyChanged -= MarkDirty;
            EditorApplication.projectChanged -= MarkDirty;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorSceneManager.sceneOpened -= OnSceneOpened;
            Selection.selectionChanged -= MarkDirty;
        }

        private void OnPlayModeChanged(PlayModeStateChange _) => MarkDirty();
        private void OnSceneOpened(UnityEngine.SceneManagement.Scene _, OpenSceneMode __) => MarkDirty();

        private void MarkDirty()
        {
            _dirty = true;
            Repaint();
        }

        // ---------------- Evaluation ----------------

        private void Evaluate()
        {
            Lab04Checks.ClearCache();
            _results.Clear();
            _current = null;

            foreach (var step in _steps)
            {
                CheckResult result;
                if (step.IsManual)
                {
                    result = EditorPrefs.GetBool(ManualKey(step), false)
                        ? CheckResult.Pass()
                        : CheckResult.Unknown("ทดสอบแล้วติ๊กยืนยันด้านล่าง");
                }
                else
                {
                    try
                    {
                        result = step.Check();
                    }
                    catch (System.Exception e)
                    {
                        result = CheckResult.Unknown("ตรวจไม่ได้: " + e.Message);
                    }
                }

                _results[step.Id] = result;
                if (_current == null && !step.Optional && result.Status != CheckStatus.Pass)
                {
                    _current = step;
                }
            }

            _dirty = false;
        }

        private static string ManualKey(TutorialStep step) => PrefKeyPrefix + Application.dataPath + "." + step.Id;

        // ---------------- GUI ----------------

        private void OnGUI()
        {
            InitStyles();
            if (_dirty) Evaluate();

            DrawHeader();

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            foreach (var module in Lab04TutorialSteps.ModuleOrder)
            {
                DrawModule(module);
            }
            EditorGUILayout.EndScrollView();
        }

        private void DrawHeader()
        {
            GUILayout.Space(4f);
            GUILayout.Label("Lab 04 — Remote Procedure Calls (Command · ClientRpc · TargetRpc)", EditorStyles.boldLabel);

            int total = 0, done = 0;
            foreach (var step in _steps)
            {
                if (step.Optional) continue;
                total++;
                if (_results.TryGetValue(step.Id, out var r) && r.Status == CheckStatus.Pass) done++;
            }

            var rect = GUILayoutUtility.GetRect(0f, 18f, GUILayout.ExpandWidth(true));
            EditorGUI.ProgressBar(rect, total == 0 ? 0f : (float)done / total, $"{done} / {total} ขั้นตอน");

            GUILayout.BeginHorizontal();
            GUILayout.Label(_current != null ? $"ขั้นถัดไป: {_current.Id} {_current.Title}" : "ครบทุกขั้นตอนแล้ว 🎉", EditorStyles.miniLabel);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("ตรวจใหม่", GUILayout.Width(80f))) MarkDirty();
            GUILayout.EndHorizontal();
            GUILayout.Space(4f);
        }

        private void DrawModule(string module)
        {
            var prev = GUI.color;
            GUI.color = Lab04TutorialSteps.ModuleColor(module);
            GUILayout.BeginVertical(EditorStyles.helpBox);
            GUI.color = prev;
            GUILayout.Label(Lab04TutorialSteps.ModuleTitle(module), EditorStyles.boldLabel);
            GUILayout.EndVertical();

            foreach (var step in _steps)
            {
                if (step.Module == module) DrawStep(step);
            }
            GUILayout.Space(6f);
        }

        private void DrawStep(TutorialStep step)
        {
            var result = _results[step.Id];
            bool isCurrent = step == _current;

            _foldouts.TryGetValue(step.Id, out bool userOpen);
            bool open = userOpen || isCurrent;

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            GUILayout.BeginHorizontal();
            var iconPrev = GUI.contentColor;
            GUI.contentColor = ColorFor(result.Status);
            GUILayout.Label(IconFor(result.Status), GUILayout.Width(18f));
            GUI.contentColor = iconPrev;

            string label = $"{step.Id}  {step.Title}{(step.Optional ? "  (เสริม)" : "")}{(isCurrent ? "   ◀ ทำขั้นนี้" : "")}";
            if (GUILayout.Button(label, EditorStyles.label))
            {
                _foldouts[step.Id] = !userOpen;
            }
            GUILayout.EndHorizontal();

            if (open)
            {
                GUILayout.Label(step.Body, _bodyStyle);

                if (!string.IsNullOrEmpty(result.Detail) && !(step.IsManual && result.Status == CheckStatus.Pass))
                {
                    var prev = GUI.contentColor;
                    GUI.contentColor = ColorFor(result.Status);
                    GUILayout.Label(result.Detail, _detailStyle);
                    GUI.contentColor = prev;
                }

                if (step.Actions.Count > 0)
                {
                    GUILayout.BeginHorizontal();
                    foreach (var (actionLabel, run) in step.Actions)
                    {
                        if (GUILayout.Button(actionLabel)) run();
                    }
                    GUILayout.EndHorizontal();
                }

                if (step.IsManual)
                {
                    bool was = EditorPrefs.GetBool(ManualKey(step), false);
                    bool now = EditorGUILayout.ToggleLeft("ทำและทดสอบผ่านแล้ว", was);
                    if (now != was)
                    {
                        EditorPrefs.SetBool(ManualKey(step), now);
                        MarkDirty();
                    }
                }
            }

            EditorGUILayout.EndVertical();
        }

        private static string IconFor(CheckStatus status) =>
            status == CheckStatus.Pass ? "✔" : status == CheckStatus.Fail ? "✘" : "•";

        private static Color ColorFor(CheckStatus status) =>
            status == CheckStatus.Pass ? PassColor : status == CheckStatus.Fail ? FailColor : UnknownColor;

        private void InitStyles()
        {
            if (_bodyStyle != null) return;
            _bodyStyle = new GUIStyle(EditorStyles.label) { wordWrap = true, richText = true };
            _detailStyle = new GUIStyle(EditorStyles.wordWrappedMiniLabel) { fontStyle = FontStyle.Bold };
        }
    }
}
