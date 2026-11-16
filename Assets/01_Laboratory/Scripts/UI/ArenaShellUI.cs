using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Laboratory.Core;
using Laboratory.Events;
using Laboratory.InputDrivers;

namespace Laboratory.UI
{
    /// <summary>
    /// Arcade Game Shell UI:
    /// - Title / Mode Select overlay over the live Arena backdrop (1P vs AI with difficulty, or 2P Local)
    /// - Top-center Match Score & Round pill + live Mode switch + Pause button
    /// - Animated 3-2-1 FIGHT! countdown banner
    /// - Pause & Settings overlay (Esc) with SFX/Music volume sliders and Controls legend
    /// - Compact bottom controls bar during gameplay
    /// </summary>
    public class ArenaShellUI : MonoBehaviour
    {
        private Font _font;
        private Canvas _canvas;

        // Top Match Pill
        private GameObject _topPillGo;
        private Text _roundText;
        private Text _scoreText;
        private Text _modeButtonText;

        // Bottom Controls Bar
        private GameObject _bottomControlsGo;
        private Text _bottomControlsText;

        // Countdown Banner
        private GameObject _countdownGo;
        private Text _countdownText;
        private Coroutine _countdownAnim;

        // Title / Mode Overlay
        private GameObject _titleOverlayGo;
        private Button[] _difficultyButtons;
        private Image[] _difficultyBgImages;
        private AIDifficulty _selectedDifficulty = AIDifficulty.Challenger;

        // Pause Overlay
        private GameObject _pauseOverlayGo;
        private Text _pauseModeButtonText;
        private Slider _sfxSlider;
        private Slider _musicSlider;
        private Text _sfxValueText;
        private Text _musicValueText;

        private bool _isTitleVisible;
        private bool _isPaused;
        private bool _currentVsAI = true;

        public event Action<bool, AIDifficulty> OnStartMatchRequested;
        public event Action<bool, AIDifficulty> OnModeSwitchRequested;
        public event Action<bool> OnPauseToggled;
        public event Action OnRestartRequested;
        public event Action OnUiClick;
        public event Action<float> OnSfxVolumeChanged;
        public event Action<float> OnMusicVolumeChanged;

        private void Awake()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _canvas = GetComponentInParent<Canvas>();
            if (_canvas == null) _canvas = FindFirstObjectByType<Canvas>();
            if (_canvas == null) return;

            BuildTopMatchPill();
            BuildBottomControlsStrip();
            BuildCountdownBanner();
            BuildTitleOverlay();
            BuildPauseOverlay();
        }

        private void OnEnable()
        {
            GameEvents.OnCountdownTick += HandleCountdownTick;
            GameEvents.OnScoresUpdated += HandleScoresUpdated;
            GameEvents.OnMatchStateChanged += HandleMatchStateChanged;
        }

        private void OnDisable()
        {
            GameEvents.OnCountdownTick -= HandleCountdownTick;
            GameEvents.OnScoresUpdated -= HandleScoresUpdated;
            GameEvents.OnMatchStateChanged -= HandleMatchStateChanged;
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;

            if (_isTitleVisible)
            {
                if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)
                {
                    ClearUiSelection();
                    InvokeUiClick();
                    OnStartMatchRequested?.Invoke(true, _selectedDifficulty);
                }
                return;
            }

            if (kb.escapeKey.wasPressedThisFrame)
            {
                ClearUiSelection();
                TogglePause();
            }
        }

        private static void ClearUiSelection()
        {
            if (UnityEngine.EventSystems.EventSystem.current != null)
            {
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
            }
        }

        public void InitializeVolumes(float sfxVol, float musicVol)
        {
            if (_sfxSlider != null) _sfxSlider.SetValueWithoutNotify(sfxVol);
            if (_musicSlider != null) _musicSlider.SetValueWithoutNotify(musicVol);
            if (_sfxValueText != null) _sfxValueText.text = $"{Mathf.RoundToInt(sfxVol * 100)}%";
            if (_musicValueText != null) _musicValueText.text = $"{Mathf.RoundToInt(musicVol * 100)}%";
        }

        public void SetModeDisplay(bool vsAI, AIDifficulty diff)
        {
            _currentVsAI = vsAI;
            _selectedDifficulty = diff;
            UpdateDifficultyButtonVisuals();

            string modeLabel = vsAI ? $"MODE: 1P VS AI ({diff.ToString().ToUpper()})" : "MODE: 2P LOCAL";
            if (_modeButtonText != null) _modeButtonText.text = vsAI ? "1P AI · SWITCH" : "2P LOCAL · SWITCH";
            if (_pauseModeButtonText != null) _pauseModeButtonText.text = $"SWITCH TO {(vsAI ? "2P LOCAL" : "1P VS AI")}";

            if (_bottomControlsText != null)
            {
                _bottomControlsText.text = vsAI
                    ? "P1: [WASD] Move  [LMB/J] 3-Hit Slash  [E/K] Bolt  [RMB/L] AoE  [Q] Dash (i-Frame)  [Shift] Sprint  [Space] Jump    |    [Esc] Pause"
                    : "P1: [WASD] + [LMB/J] Slash [E/K] Bolt [RMB/L] AoE [Q] Dash  |  P2: [Arrows] + [, / N1] Slash [. / N2] Bolt [/ / N3] AoE [RCtrl] Dash  |  [Esc] Pause";
            }
        }

        public void ShowTitleOverlay(bool show)
        {
            _isTitleVisible = show;
            if (_titleOverlayGo != null)
            {
                _titleOverlayGo.SetActive(show);
                if (show)
                {
                    _titleOverlayGo.transform.SetAsLastSibling();
                }
            }
            if (_topPillGo != null) _topPillGo.SetActive(!show);
            if (_bottomControlsGo != null) _bottomControlsGo.SetActive(!show);
            if (show) SetPaused(false, invokeCallback: false);
        }

        public void TogglePause()
        {
            SetPaused(!_isPaused, invokeCallback: true);
        }

        public void SetPaused(bool paused, bool invokeCallback = true)
        {
            _isPaused = paused;
            if (_pauseOverlayGo != null)
            {
                _pauseOverlayGo.SetActive(paused);
                if (paused) _pauseOverlayGo.transform.SetAsLastSibling();
            }
            if (invokeCallback) OnPauseToggled?.Invoke(paused);
        }

        private void HandleCountdownTick(string label)
        {
            if (_countdownGo == null || _countdownText == null) return;

            if (string.IsNullOrEmpty(label))
            {
                _countdownGo.SetActive(false);
                return;
            }

            _countdownGo.SetActive(true);
            _countdownGo.transform.SetAsLastSibling();
            _countdownText.text = label;
            _countdownText.color = label == "FIGHT!" ? ArenaPalette.GoldAccent : ArenaPalette.TextPrimary;
            _countdownText.fontSize = label.Length <= 2 ? 96 : 64;

            if (_countdownAnim != null) StopCoroutine(_countdownAnim);
            _countdownAnim = StartCoroutine(Ease.Tween(0.28f, t =>
            {
                _countdownGo.transform.localScale = Vector3.LerpUnclamped(Vector3.one * 0.45f, Vector3.one, t);
            }, Ease.OutBack, true));
        }

        private void HandleScoresUpdated(int p1Score, int p2Score, int roundNumber)
        {
            if (_roundText != null) _roundText.text = $"ROUND {roundNumber}  ·  FIRST TO 2";
            if (_scoreText != null) _scoreText.text = $"{p1Score}   —   {p2Score}";
        }

        private void HandleMatchStateChanged(int stateIndex)
        {
            if (_topPillGo != null && !_isTitleVisible) _topPillGo.SetActive(true);
            if (_bottomControlsGo != null && !_isTitleVisible) _bottomControlsGo.SetActive(true);
        }

        private void BuildTopMatchPill()
        {
            _topPillGo = CreatePanel("TopMatchPill", _canvas.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(400f, 82f), ArenaPalette.PanelSurface, ArenaPalette.PanelBorder);

            _roundText = CreateText("RoundText", _topPillGo.transform, "ROUND 1  ·  FIRST TO 2", 14, FontStyle.Bold, ArenaPalette.TextMuted, TextAnchor.MiddleCenter);
            SetRect(_roundText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(360f, 20f));

            _scoreText = CreateText("ScoreText", _topPillGo.transform, "0   —   0", 26, FontStyle.Bold, ArenaPalette.GoldAccent, TextAnchor.MiddleCenter);
            SetRect(_scoreText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -26f), new Vector2(220f, 30f));

            var modeBtn = CreateButton("QuickModeBtn", _topPillGo.transform, "1P AI · SWITCH", 12, ArenaPalette.PanelSurfaceSolid, ArenaPalette.PanelBorder, out _modeButtonText);
            SetRect(modeBtn.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(12f, 6f), new Vector2(180f, 22f));
            modeBtn.onClick.AddListener(() =>
            {
                InvokeUiClick();
                OnModeSwitchRequested?.Invoke(!_currentVsAI, _selectedDifficulty);
            });

            var pauseBtn = CreateButton("PauseBtn", _topPillGo.transform, "PAUSE [ESC]", 12, ArenaPalette.PanelSurfaceSolid, ArenaPalette.PanelBorder, out _);
            SetRect(pauseBtn.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-12f, 6f), new Vector2(120f, 22f));
            pauseBtn.onClick.AddListener(() =>
            {
                InvokeUiClick();
                TogglePause();
            });
        }

        private void BuildBottomControlsStrip()
        {
            _bottomControlsGo = CreatePanel("BottomControlsStrip", _canvas.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(1180f, 32f), new Color(0.06f, 0.09f, 0.15f, 0.78f), ArenaPalette.PanelBorder);
            _bottomControlsText = CreateText("ControlsLabel", _bottomControlsGo.transform, "", 13, FontStyle.Bold, ArenaPalette.TextMuted, TextAnchor.MiddleCenter);
            SetRect(_bottomControlsText.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        }

        private void BuildCountdownBanner()
        {
            _countdownGo = new GameObject("CountdownBanner", typeof(RectTransform));
            _countdownGo.transform.SetParent(_canvas.transform, false);
            var rect = _countdownGo.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(680f, 160f);

            _countdownText = CreateText("CountdownText", _countdownGo.transform, "FIGHT!", 88, FontStyle.Bold, ArenaPalette.GoldAccent, TextAnchor.MiddleCenter);
            SetRect(_countdownText.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var outline = _countdownText.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.03f, 0.05f, 0.1f, 0.95f);
            outline.effectDistance = new Vector2(3f, -3f);

            _countdownGo.SetActive(false);
        }

        private void BuildTitleOverlay()
        {
            _titleOverlayGo = new GameObject("TitleModeOverlay", typeof(RectTransform));
            _titleOverlayGo.transform.SetParent(_canvas.transform, false);
            var overlayRect = _titleOverlayGo.GetComponent<RectTransform>();
            overlayRect.anchorMin = Vector2.zero;
            overlayRect.anchorMax = Vector2.one;
            overlayRect.sizeDelta = Vector2.zero;

            var scrim = _titleOverlayGo.AddComponent<Image>();
            scrim.color = ArenaPalette.ScrimDark;

            var card = CreatePanel("TitleCard", _titleOverlayGo.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(780f, 520f), ArenaPalette.PanelSurface, ArenaPalette.GoldAccent);

            var title = CreateText("GameTitle", card.transform, "SLASH ARENA", 56, FontStyle.Bold, ArenaPalette.GoldAccent, TextAnchor.MiddleCenter);
            SetRect(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -36f), new Vector2(700f, 70f));
            var titleOutline = title.gameObject.AddComponent<Outline>();
            titleOutline.effectColor = ArenaPalette.AbyssBackdrop;
            titleOutline.effectDistance = new Vector2(2.5f, -2.5f);

            var subtitle = CreateText("Subtitle", card.transform, "LOCAL MULTIPLAYER FOUNDATION  ·  BEST OF 3", 16, FontStyle.Bold, ArenaPalette.TextMuted, TextAnchor.MiddleCenter);
            SetRect(subtitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -104f), new Vector2(700f, 26f));

            // 1P vs AI Section
            var aiBtn = CreateButton("Play1PVsAIBtn", card.transform, "PLAY  1P  VS  AI  BOT", 24, ArenaPalette.P1Blue, Color.white, out _);
            SetRect(aiBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-175f, -162f), new Vector2(320f, 76f));
            aiBtn.onClick.AddListener(() =>
            {
                InvokeUiClick();
                OnStartMatchRequested?.Invoke(true, _selectedDifficulty);
            });

            // 2P Local Section
            var pvpBtn = CreateButton("Play2PLocalBtn", card.transform, "PLAY  2P  LOCAL  VERSUS", 24, ArenaPalette.P2Red, Color.white, out _);
            SetRect(pvpBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(175f, -162f), new Vector2(320f, 76f));
            pvpBtn.onClick.AddListener(() =>
            {
                InvokeUiClick();
                OnStartMatchRequested?.Invoke(false, _selectedDifficulty);
            });

            // Difficulty Selector Row
            var diffLabel = CreateText("DiffLabel", card.transform, "AI DIFFICULTY:", 14, FontStyle.Bold, ArenaPalette.TextMuted, TextAnchor.MiddleLeft);
            SetRect(diffLabel.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-235f, -256f), new Vector2(140f, 28f));

            _difficultyButtons = new Button[3];
            _difficultyBgImages = new Image[3];
            string[] diffNames = { "CHILL", "CHALLENGER", "CHAMPION" };
            for (int i = 0; i < 3; i++)
            {
                AIDifficulty d = (AIDifficulty)i;
                var dBtn = CreateButton($"Diff_{d}", card.transform, diffNames[i], 14, ArenaPalette.PanelSurfaceSolid, ArenaPalette.PanelBorder, out _);
                SetRect(dBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-60f + i * 155f, -256f), new Vector2(142f, 34f));
                dBtn.onClick.AddListener(() =>
                {
                    InvokeUiClick();
                    _selectedDifficulty = d;
                    UpdateDifficultyButtonVisuals();
                });
                _difficultyButtons[i] = dBtn;
                _difficultyBgImages[i] = dBtn.GetComponent<Image>();
            }
            UpdateDifficultyButtonVisuals();

            // Controls Card
            var ctrlBox = CreatePanel("ControlsLegendBox", card.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 52f), new Vector2(700f, 150f), ArenaPalette.PanelSurfaceSolid, ArenaPalette.PanelBorder);
            var ctrlTitle = CreateText("CtrlTitle", ctrlBox.transform, "CONTROLS & ABILITIES", 15, FontStyle.Bold, ArenaPalette.GoldAccent, TextAnchor.MiddleCenter);
            SetRect(ctrlTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(660f, 24f));

            string legend =
                "PLAYER 1 (BLUE):   WASD Move   |   LMB / J: 3-Hit Cleave   |   E / K: Magic Bolt   |   RMB / L: AoE Burst   |   Q: Dash (i-Frame)\n" +
                "PLAYER 2 (RED):    Arrows Move |   , / Numpad 1: Cleave    |   . / Numpad 2: Bolt  |   / / Numpad 3: AoE  |   RCtrl / Numpad 4: Dash\n" +
                "GAMEPAD (P2+):     L-Stick Move  |   X / RT: Cleave   |   LB: Bolt   |   Y / RB: AoE   |   B / LT: Sprint   |   A: Jump   |   L3 / Down: Dash\n" +
                "ARENA ORBS:        Green = +30 HP   |   Gold = Fury (+35% DMG & Speed)   |   Cyan = Surge (Instant Cooldowns + Stamina)";
            var ctrlBody = CreateText("CtrlBody", ctrlBox.transform, legend, 13, FontStyle.Normal, ArenaPalette.TextPrimary, TextAnchor.MiddleLeft);
            SetRect(ctrlBody.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -12f), new Vector2(664f, 108f));

            var prompt = CreateText("StartPrompt", card.transform, "PRESS [SPACE] OR [ENTER] TO START 1P VS AI", 14, FontStyle.Bold, ArenaPalette.TextMuted, TextAnchor.MiddleCenter);
            SetRect(prompt.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(680f, 24f));
        }

        private void BuildPauseOverlay()
        {
            _pauseOverlayGo = new GameObject("PauseOverlay", typeof(RectTransform));
            _pauseOverlayGo.transform.SetParent(_canvas.transform, false);
            var overlayRect = _pauseOverlayGo.GetComponent<RectTransform>();
            overlayRect.anchorMin = Vector2.zero;
            overlayRect.anchorMax = Vector2.one;
            overlayRect.sizeDelta = Vector2.zero;

            var scrim = _pauseOverlayGo.AddComponent<Image>();
            scrim.color = ArenaPalette.ScrimDark;

            var card = CreatePanel("PauseCard", _pauseOverlayGo.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520f, 440f), ArenaPalette.PanelSurface, ArenaPalette.PanelBorder);

            var heading = CreateText("PauseHeading", card.transform, "PAUSED", 34, FontStyle.Bold, ArenaPalette.GoldAccent, TextAnchor.MiddleCenter);
            SetRect(heading.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(460f, 44f));

            var resumeBtn = CreateButton("ResumeBtn", card.transform, "RESUME MATCH", 18, ArenaPalette.P1Blue, Color.white, out _);
            SetRect(resumeBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -84f), new Vector2(340f, 46f));
            resumeBtn.onClick.AddListener(() =>
            {
                InvokeUiClick();
                SetPaused(false);
            });

            var switchBtn = CreateButton("SwitchModeBtn", card.transform, "SWITCH TO 2P LOCAL", 16, ArenaPalette.PanelSurfaceSolid, ArenaPalette.PanelBorder, out _pauseModeButtonText);
            SetRect(switchBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -142f), new Vector2(340f, 44f));
            switchBtn.onClick.AddListener(() =>
            {
                InvokeUiClick();
                SetPaused(false);
                OnModeSwitchRequested?.Invoke(!_currentVsAI, _selectedDifficulty);
            });

            var restartBtn = CreateButton("PauseRestartBtn", card.transform, "RESTART MATCH", 16, ArenaPalette.PanelSurfaceSolid, ArenaPalette.PanelBorder, out _);
            SetRect(restartBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -198f), new Vector2(340f, 44f));
            restartBtn.onClick.AddListener(() =>
            {
                InvokeUiClick();
                SetPaused(false);
                OnRestartRequested?.Invoke();
            });

            // Audio Sliders
            _sfxSlider = CreateLabeledSlider("SFX VOLUME", card.transform, new Vector2(0f, -276f), out _sfxValueText);
            _sfxSlider.onValueChanged.AddListener(val =>
            {
                if (_sfxValueText != null) _sfxValueText.text = $"{Mathf.RoundToInt(val * 100)}%";
                OnSfxVolumeChanged?.Invoke(val);
            });

            _musicSlider = CreateLabeledSlider("MUSIC VOLUME", card.transform, new Vector2(0f, -334f), out _musicValueText);
            _musicSlider.onValueChanged.AddListener(val =>
            {
                if (_musicValueText != null) _musicValueText.text = $"{Mathf.RoundToInt(val * 100)}%";
                OnMusicVolumeChanged?.Invoke(val);
            });

            var backTitleBtn = CreateButton("BackToTitleBtn", card.transform, "MODE SELECT SCREEN", 15, ArenaPalette.PanelSurfaceSolid, ArenaPalette.PanelBorder, out _);
            SetRect(backTitleBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(340f, 38f));
            backTitleBtn.onClick.AddListener(() =>
            {
                InvokeUiClick();
                SetPaused(false);
                ShowTitleOverlay(true);
            });

            _pauseOverlayGo.SetActive(false);
        }

        private void UpdateDifficultyButtonVisuals()
        {
            if (_difficultyBgImages == null) return;
            for (int i = 0; i < _difficultyBgImages.Length; i++)
            {
                if (_difficultyBgImages[i] == null) continue;
                bool active = (int)_selectedDifficulty == i;
                _difficultyBgImages[i].color = active ? ArenaPalette.GoldAccent : ArenaPalette.PanelSurfaceSolid;
                Text t = _difficultyButtons[i].GetComponentInChildren<Text>();
                if (t != null) t.color = active ? ArenaPalette.AbyssBackdrop : ArenaPalette.TextPrimary;
            }
        }

        private void InvokeUiClick()
        {
            ClearUiSelection();
            OnUiClick?.Invoke();
        }

        private GameObject CreatePanel(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size, Color bgColor, Color borderColor)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            SetRect(rect, anchorMin, anchorMax, pivot, pos, size);

            var img = go.AddComponent<Image>();
            img.color = bgColor;

            var outline = go.AddComponent<Outline>();
            outline.effectColor = borderColor;
            outline.effectDistance = new Vector2(2f, -2f);
            return go;
        }

        private Text CreateText(string name, Transform parent, string content, int fontSize, FontStyle style, Color color, TextAnchor align)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var text = go.AddComponent<Text>();
            text.font = _font;
            text.text = content;
            text.fontSize = fontSize;
            text.fontStyle = style;
            text.color = color;
            text.alignment = align;
            text.raycastTarget = false;
            return text;
        }

        private Button CreateButton(string name, Transform parent, string label, int fontSize, Color bgColor, Color borderColor, out Text labelRef)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = bgColor;
            var outline = go.AddComponent<Outline>();
            outline.effectColor = borderColor;
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            var btn = go.AddComponent<Button>();
            var nav = btn.navigation;
            nav.mode = Navigation.Mode.None;
            btn.navigation = nav;
            var colors = btn.colors;
            colors.highlightedColor = Color.Lerp(bgColor, Color.white, 0.2f);
            colors.pressedColor = Color.Lerp(bgColor, Color.black, 0.25f);
            btn.colors = colors;

            labelRef = CreateText("Text", go.transform, label, fontSize, FontStyle.Bold, ArenaPalette.TextPrimary, TextAnchor.MiddleCenter);
            SetRect(labelRef.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            return btn;
        }

        private Slider CreateLabeledSlider(string labelText, Transform parent, Vector2 anchoredPos, out Text valueLabel)
        {
            var row = new GameObject($"SliderRow_{labelText}", typeof(RectTransform));
            row.transform.SetParent(parent, false);
            var rowRect = row.GetComponent<RectTransform>();
            SetRect(rowRect, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), anchoredPos, new Vector2(360f, 36f));

            var title = CreateText("Label", row.transform, labelText, 14, FontStyle.Bold, ArenaPalette.TextMuted, TextAnchor.MiddleLeft);
            SetRect(title.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(130f, 28f));

            valueLabel = CreateText("Value", row.transform, "85%", 14, FontStyle.Bold, ArenaPalette.TextPrimary, TextAnchor.MiddleRight);
            SetRect(valueLabel.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(52f, 28f));

            var sliderGo = new GameObject("Slider", typeof(RectTransform));
            sliderGo.transform.SetParent(row.transform, false);
            var sRect = sliderGo.GetComponent<RectTransform>();
            SetRect(sRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(35f, 0f), new Vector2(165f, 18f));

            var bgGo = new GameObject("Background", typeof(RectTransform));
            bgGo.transform.SetParent(sliderGo.transform, false);
            SetRect(bgGo.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            bgGo.AddComponent<Image>().color = ArenaPalette.PanelSurfaceSolid;

            var fillArea = new GameObject("FillArea", typeof(RectTransform));
            fillArea.transform.SetParent(sliderGo.transform, false);
            SetRect(fillArea.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            var fillGo = new GameObject("Fill", typeof(RectTransform));
            fillGo.transform.SetParent(fillArea.transform, false);
            var fillRect = fillGo.GetComponent<RectTransform>();
            SetRect(fillRect, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var fillImg = fillGo.AddComponent<Image>();
            fillImg.color = ArenaPalette.GoldAccent;

            var handleGo = new GameObject("Handle", typeof(RectTransform));
            handleGo.transform.SetParent(sliderGo.transform, false);
            var handleRect = handleGo.GetComponent<RectTransform>();
            SetRect(handleRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(16f, 24f));
            var handleImg = handleGo.AddComponent<Image>();
            handleImg.color = Color.white;

            var slider = sliderGo.AddComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.fillRect = fillRect;
            slider.handleRect = handleRect;
            slider.targetGraphic = handleImg;
            return slider;
        }

        private static void SetRect(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
        }
    }
}
