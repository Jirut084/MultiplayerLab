using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using Laboratory.Core;
using Laboratory.Events;

namespace Laboratory.UI
{
    /// <summary>
    /// Presentation View displaying victory banners, round draws, match stats, and animated Rematch/Mode buttons.
    /// Automatically hides when a new round begins.
    /// </summary>
    public class MatchResultView : MonoBehaviour
    {
        [Header("UI Containers")]
        [SerializeField] private GameObject resultPanel;
        [SerializeField] private Text winnerTitleText;
        [SerializeField] private Text subSubtitleText;
        [SerializeField] private Button restartButton;

        private Button _modeSelectButton;
        private Coroutine _popCoroutine;
        private bool _isMatchOver;

        public event Action OnModeSelectRequested;

        private void Awake()
        {
            StylePanel();

            if (resultPanel != null) resultPanel.SetActive(false);
            if (restartButton != null)
            {
                var nav = restartButton.navigation;
                nav.mode = Navigation.Mode.None;
                restartButton.navigation = nav;
                restartButton.onClick.RemoveAllListeners();
                restartButton.onClick.AddListener(RestartMatch);
            }
        }

        private void StylePanel()
        {
            if (resultPanel == null) return;

            if (resultPanel.TryGetComponent<Image>(out var bg))
            {
                bg.color = ArenaPalette.PanelSurface;
            }
            if (!resultPanel.TryGetComponent<Outline>(out var outline))
            {
                outline = resultPanel.AddComponent<Outline>();
            }
            outline.effectColor = ArenaPalette.GoldAccent;
            outline.effectDistance = new Vector2(2.5f, -2.5f);

            // Add optional "CHANGE MODE" button beside RestartButton
            if (restartButton != null && _modeSelectButton == null)
            {
                RectTransform rRect = restartButton.GetComponent<RectTransform>();
                rRect.anchoredPosition = new Vector2(-115f, -76f);
                rRect.sizeDelta = new Vector2(205f, 48f);

                GameObject modeBtnGo = Instantiate(restartButton.gameObject, resultPanel.transform);
                modeBtnGo.name = "ModeSelectButton";
                RectTransform mRect = modeBtnGo.GetComponent<RectTransform>();
                mRect.anchoredPosition = new Vector2(115f, -76f);
                mRect.sizeDelta = new Vector2(205f, 48f);

                if (modeBtnGo.TryGetComponent<Image>(out var mImg))
                {
                    mImg.color = ArenaPalette.PanelBorder;
                }
                Text mText = modeBtnGo.GetComponentInChildren<Text>();
                if (mText != null) mText.text = "MODE SELECT";

                _modeSelectButton = modeBtnGo.GetComponent<Button>();
                var modeNav = _modeSelectButton.navigation;
                modeNav.mode = Navigation.Mode.None;
                _modeSelectButton.navigation = modeNav;
                _modeSelectButton.onClick.RemoveAllListeners();
                _modeSelectButton.onClick.AddListener(() =>
                {
                    if (resultPanel != null) resultPanel.SetActive(false);
                    OnModeSelectRequested?.Invoke();
                });
            }
        }

        private void OnEnable()
        {
            GameEvents.OnRoundWon += HandleRoundWon;
            GameEvents.OnMatchWon += HandleMatchWon;
            GameEvents.OnRoundStarted += HandleRoundStarted;
            GameEvents.OnCountdownTick += HandleCountdownTick;
        }

        private void OnDisable()
        {
            GameEvents.OnRoundWon -= HandleRoundWon;
            GameEvents.OnMatchWon -= HandleMatchWon;
            GameEvents.OnRoundStarted -= HandleRoundStarted;
            GameEvents.OnCountdownTick -= HandleCountdownTick;
        }

        private void HandleRoundStarted(int roundNumber)
        {
            _isMatchOver = false;
            if (resultPanel != null) resultPanel.SetActive(false);
        }

        private void HandleCountdownTick(string label)
        {
            if (!string.IsNullOrEmpty(label) && !_isMatchOver && resultPanel != null && resultPanel.activeSelf)
            {
                resultPanel.SetActive(false);
            }
        }

        private void HandleRoundWon(int winnerPlayerId)
        {
            if (resultPanel == null) return;
            _isMatchOver = false;

            ShowAnimatedPanel();

            if (restartButton != null) restartButton.gameObject.SetActive(false);
            if (_modeSelectButton != null) _modeSelectButton.gameObject.SetActive(false);

            if (winnerTitleText != null)
            {
                if (winnerPlayerId < 0)
                {
                    winnerTitleText.color = ArenaPalette.TextPrimary;
                    winnerTitleText.text = "DOUBLE KO — ROUND DRAW!";
                }
                else
                {
                    winnerTitleText.color = ArenaPalette.GetPlayerColor(winnerPlayerId);
                    winnerTitleText.text = $"PLAYER {winnerPlayerId + 1} WINS THE ROUND!";
                }
            }

            if (subSubtitleText != null)
            {
                subSubtitleText.text = "Next round starting soon...";
            }
        }

        private void HandleMatchWon(int matchWinnerPlayerId)
        {
            if (resultPanel == null) return;
            _isMatchOver = true;

            ShowAnimatedPanel();

            if (restartButton != null) restartButton.gameObject.SetActive(true);
            if (_modeSelectButton != null) _modeSelectButton.gameObject.SetActive(true);

            if (winnerTitleText != null)
            {
                winnerTitleText.color = ArenaPalette.GoldAccent;
                winnerTitleText.text = $"PLAYER {matchWinnerPlayerId + 1} IS ARENA CHAMPION!";
            }

            if (subSubtitleText != null)
            {
                subSubtitleText.text = "Press Rematch or switch between 1P AI / 2P Local";
            }
        }

        public void SetSummaryText(string summary)
        {
            if (subSubtitleText != null && !string.IsNullOrEmpty(summary))
            {
                subSubtitleText.text = summary;
            }
        }

        private void ShowAnimatedPanel()
        {
            resultPanel.SetActive(true);
            if (_popCoroutine != null) StopCoroutine(_popCoroutine);
            _popCoroutine = StartCoroutine(Ease.Tween(0.28f, t =>
            {
                resultPanel.transform.localScale = Vector3.LerpUnclamped(Vector3.one * 0.8f, Vector3.one, t);
            }, Ease.OutBack, true));
        }

        public void RestartMatch()
        {
            GameEvents.ClearAllSubscriptions();
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }
}
