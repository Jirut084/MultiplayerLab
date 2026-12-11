using UnityEngine;
using UnityEngine.UI;
using DG333.Core;
using DG333.Events;
using DG333.Networking; // SceneInterface.Resolve (ไม่ได้ใช้ Mirror)

namespace DG333.Presentation
{
    /// <summary>
    /// แบนเนอร์ผลรอบ/ผลแมตช์ — พอร์ตจาก MatchResultView ของ lab_01 และเป็น View ล้วน ไม่รู้จัก Mirror
    /// สิทธิ์และการสั่ง Restart ตัดสินโดย IMatchCommands (Mirror: เฉพาะ Host)
    /// Lab 10: ปุ่ม Return to Lobby ผ่าน INetworkSceneManager (แสดงเมื่อเข้าเกมจากห้องและเป็น Host)
    /// </summary>
    public class MatchResultView : MonoBehaviour
    {
        [Header("Commands")]
        [Tooltip("Component ที่ implement IMatchCommands (เช่น UM_GameStateManager) — ว่างไว้เพื่อให้ค้นหาในฉากอัตโนมัติ")]
        [SerializeField] private MonoBehaviour _commandsSource;

        [Header("UI")]
        [SerializeField] private GameObject _resultPanel;
        [SerializeField] private Text _winnerTitleText;
        [SerializeField] private Text _subtitleText;
        [SerializeField] private Button _restartButton;
        [SerializeField] private Button _returnToLobbyButton;   // Lab 10

        private IMatchCommands _commands;
        private string _coopTitle;   // Lab 09: ผล Co-op มาถึงช่วง RoundOver ก่อน MatchSummary

        private void Awake()
        {
            if (_resultPanel != null) _resultPanel.SetActive(false);
            if (_restartButton != null) _restartButton.onClick.AddListener(OnRestartClicked);
            if (_returnToLobbyButton != null) _returnToLobbyButton.onClick.AddListener(OnReturnToLobbyClicked);
        }

        private void Start()
        {
            _commands = SceneInterface.Resolve<IMatchCommands>(_commandsSource);
        }

        private void OnEnable()
        {
            GameEvents.OnRoundWon += HandleRoundWon;
            GameEvents.OnMatchWon += HandleMatchWon;
            GameEvents.OnMatchStateChanged += HandleMatchStateChanged;
            GameEvents.OnCoopResult += HandleCoopResult;
        }

        private void OnDisable()
        {
            GameEvents.OnRoundWon -= HandleRoundWon;
            GameEvents.OnMatchWon -= HandleMatchWon;
            GameEvents.OnMatchStateChanged -= HandleMatchStateChanged;
            GameEvents.OnCoopResult -= HandleCoopResult;
        }

        private void HandleCoopResult(bool victory)
        {
            _coopTitle = victory ? "VICTORY — BASE DEFENDED!" : "DEFEAT — THE BASE HAS FALLEN";
            Show(_coopTitle, "Waiting for match summary...", false);
        }

        private void HandleRoundWon(int winnerIndex)
        {
            Show("PLAYER " + (winnerIndex + 1) + " WINS THE ROUND!", "Prepare for next round...", false);
        }

        private void HandleMatchWon(int winnerIndex)
        {
            if (_commands == null) _commands = SceneInterface.Resolve<IMatchCommands>(_commandsSource);
            bool canRestart = _commands != null && _commands.CanRestart;
            Show("PLAYER " + (winnerIndex + 1) + " IS THE ARENA CHAMPION!",
                 canRestart ? "Press Restart to Play Again" : "Waiting for host to restart...",
                 canRestart);
        }

        private void HandleMatchStateChanged(string state)
        {
            // Lab 09: ผล Co-op แสดงไปแล้วตอน RoundOver — ถึง MatchSummary จึงให้ Host กด Restart ได้
            if (state == "MatchSummary" && _coopTitle != null)
            {
                if (_commands == null) _commands = SceneInterface.Resolve<IMatchCommands>(_commandsSource);
                bool canRestart = _commands != null && _commands.CanRestart;
                Show(_coopTitle, canRestart ? "Press Restart to Play Again" : "Waiting for host to restart...", canRestart);
                _coopTitle = null;
                return;
            }

            // เริ่มรอบ/แมตช์ใหม่ หรือออฟไลน์ แล้วซ่อนแบนเนอร์
            if (state == "Countdown" || state == "InMatch" || state == "WaitingForPlayers" || state == "Offline")
            {
                if (_resultPanel != null) _resultPanel.SetActive(false);
            }
        }

        private void Show(string title, string subtitle, bool showRestart)
        {
            if (_resultPanel != null) _resultPanel.SetActive(true);
            if (_winnerTitleText != null) _winnerTitleText.text = title;
            if (_subtitleText != null) _subtitleText.text = subtitle;
            if (_restartButton != null) _restartButton.gameObject.SetActive(showRestart);
            if (_returnToLobbyButton != null)
            {
                var scenes = SceneInterface.Resolve<INetworkSceneManager>(null);
                _returnToLobbyButton.gameObject.SetActive(showRestart && scenes != null && scenes.CanReturnToLobby);
            }
        }

        private void OnReturnToLobbyClicked()
        {
            var scenes = SceneInterface.Resolve<INetworkSceneManager>(null);
            if (scenes != null && scenes.CanReturnToLobby) scenes.ReturnToLobby();
        }

        private void OnRestartClicked()
        {
            if (_commands != null && _commands.CanRestart) _commands.RequestRestart();
        }
    }
}
