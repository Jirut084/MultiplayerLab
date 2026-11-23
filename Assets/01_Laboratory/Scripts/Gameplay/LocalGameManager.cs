using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using DG333.Core;
using DG333.Events;
using DG333.InputDrivers;
using DG333.Entities;

namespace DG333.Gameplay
{
    /// <summary>
    /// ผู้จัดการแมตช์โหมด Local (ไม่มี Mirror) — ใช้ MatchFlow ชุดเดียวกับ UM_GameStateManager ของ Online
    /// Spawn ผู้เล่นตามจำนวนที่กำหนด (P1 = Keyboard/Mouse, P2+ = Gamepad) แล้วเดินกติกาแบบ Last-survivor
    /// เป็น Host ของ IMatchFlowHost จึงยิง GameEvents ให้ HUD / VFX / กล้อง ชุดเดียวกับ Online
    /// </summary>
    public class LocalGameManager : MonoBehaviour, IMatchStateSource, IMatchCommands, IMatchFlowHost
    {
        [Header("Players")]
        [SerializeField] private GameObject _playerPrefab;
        [SerializeField] private Transform[] _spawnPoints;
        [Range(2, GameConstants.MAX_PLAYERS)]
        [SerializeField] private int _playerCount = 2;

        [Header("Match Rules")]
        [SerializeField] private float _countdownDuration = 3.0f;
        [SerializeField] private int _roundsToWin = GameConstants.RoundsToWin;
        [SerializeField] private float _roundResetDelay = GameConstants.RoundResetDelay;
        [SerializeField] private float _matchSummaryDelay = GameConstants.MatchSummaryDelay;

        private readonly List<PlayerEntity> _players = new List<PlayerEntity>();
        private readonly Dictionary<int, int> _wins = new Dictionary<int, int>();

        private MatchState _state = MatchState.WaitingForPlayers;
        private float _countdown;
        private bool _restartRequested;

        // ---- IMatchStateSource ----
        public bool IsOnline => true; // เซสชัน Local ทำงานตลอดเวลาที่ฉากเปิดอยู่
        public MatchState State => _state;
        public float CountdownRemaining => _countdown;
        public int RoundsToWin => _roundsToWin;
        public IReadOnlyDictionary<int, int> RoundWinsByPlayer => _wins;

        // ---- IMatchCommands ----
        public bool CanRestart => _state == MatchState.MatchSummary;

        public void RequestRestart()
        {
            if (CanRestart) _restartRequested = true;
        }

        private void Start()
        {
            SpawnPlayers();

            StartCoroutine(MatchFlow.Run(this, new MatchFlow.Settings
            {
                MinPlayersToStart = _players.Count,
                CountdownDuration = _countdownDuration,
                RoundsToWin = _roundsToWin,
                RoundResetDelay = _roundResetDelay,
                MatchSummaryDelay = _matchSummaryDelay
            }));
        }

        private void SpawnPlayers()
        {
            if (_playerPrefab == null)
            {
                Debug.LogError("[LocalGameManager] Player prefab is not assigned.");
                return;
            }

            for (int i = 0; i < _playerCount; i++)
            {
                GetSpawn(i, out Vector3 pos, out Quaternion rot);
                GameObject instance = Instantiate(_playerPrefab, pos, rot);

                var entity = instance.GetComponent<PlayerEntity>();
                entity.Initialize(i);
                BindInput(instance, entity, i);
                _players.Add(entity);
            }
        }

        /// <summary>P1 = Keyboard Left / Gamepad 1, P2 = Keyboard Right / Gamepad 2 (เหมือน lab_01)</summary>
        private static void BindInput(GameObject instance, PlayerEntity entity, int index)
        {
            var driver = instance.GetComponent<LocalPlayerInputDriver>();
            if (driver == null)
            {
                driver = instance.AddComponent<LocalPlayerInputDriver>();
            }

            InputRoute route = (index == 0) ? InputRoute.KeyboardLeft : InputRoute.KeyboardRight;
            driver.Bind(entity, route, index);
            driver.enabled = true;

            // ในฉาก Local Offline: ปิด PlayerInput เพื่อไม่ให้ผู้เล่นทั้งสองแย่งปุ่ม WASD เดียวกัน
            // และให้ LocalPlayerInputDriver ส่ง MoveDirection ผ่าน StarterAssetsInputs โดยตรง
            var playerInput = instance.GetComponent<PlayerInput>();
            if (playerInput != null)
            {
                playerInput.enabled = false;
            }
        }

        private void GetSpawn(int index, out Vector3 position, out Quaternion rotation)
        {
            position = new Vector3(index * 3f, 0f, 0f);
            rotation = Quaternion.identity;

            if (_spawnPoints == null || _spawnPoints.Length == 0) return;

            Transform spawn = _spawnPoints[index % _spawnPoints.Length];
            if (spawn == null) return;

            position = spawn.position;
            rotation = spawn.rotation;
        }

        // ---------------- IMatchFlowHost ----------------

        int IMatchFlowHost.PlayerCount => _players.Count;

        void IMatchFlowHost.SetState(MatchState state)
        {
            _state = state;
            GameEvents.OnMatchStateChanged?.Invoke(state.ToString());
        }

        void IMatchFlowHost.SetCountdown(float secondsRemaining) => _countdown = secondsRemaining;

        void IMatchFlowHost.ResetPlayersForRound()
        {
            for (int i = 0; i < _players.Count; i++)
            {
                GetSpawn(i, out Vector3 pos, out Quaternion rot);
                _players[i].ResetForRound(pos, rot);
            }
        }

        int IMatchFlowHost.GetAlivePlayers(out int lastAliveIndex)
        {
            int alive = 0;
            lastAliveIndex = -1;
            foreach (var p in _players)
            {
                if (p != null && !p.IsDead)
                {
                    alive++;
                    lastAliveIndex = p.PlayerIndex;
                }
            }
            return alive;
        }

        void IMatchFlowHost.ClearWins() => _wins.Clear();

        void IMatchFlowHost.OnRoundWon(int winnerIndex, int totalWins)
        {
            _wins[winnerIndex] = totalWins;
            GameEvents.OnScoreUpdated?.Invoke(winnerIndex, totalWins);
            GameEvents.OnRoundWon?.Invoke(winnerIndex);
        }

        void IMatchFlowHost.OnRoundDraw() => GameEvents.OnSystemNotification?.Invoke("DRAW — no survivors");

        void IMatchFlowHost.OnMatchWon(int winnerIndex) => GameEvents.OnMatchWon?.Invoke(winnerIndex);

        void IMatchFlowHost.Announce(string message) => GameEvents.OnSystemNotification?.Invoke(message);

        bool IMatchFlowHost.ConsumeRestartRequest()
        {
            if (!_restartRequested) return false;
            _restartRequested = false;
            return true;
        }
    }
}
