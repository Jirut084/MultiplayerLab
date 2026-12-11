using System.Collections.Generic;
using UnityEngine;
using Mirror;
using DG333.Core;
using DG333.Events;

namespace DG333.Networking
{
    /// <summary>
    /// Adapter ฝั่ง Mirror ของวงจรแมตช์ (Last-survivor Rounds) — Lab 07
    /// กติกาทั้งหมดอยู่ใน MatchFlow (Core, Lab 1) ที่โหมด Local ใช้ร่วมกัน คลาสนี้ "นำไปใช้บนเครือข่าย":
    /// เก็บสถานะแมตช์ด้วย [SyncVar] / SyncDictionary (ผู้เข้าทีหลังเห็นค่าปัจจุบัน), ประกาศเหตุการณ์ด้วย [ClientRpc]
    /// และเป็น Host ให้ MatchFlow อ่าน/สั่งผู้เล่นบน Server
    /// </summary>
    [RequireComponent(typeof(NetworkIdentity))]
    public class UM_GameStateManager : NetworkBehaviour, IMatchStateSource, IMatchCommands, IMatchFlowHost, ICoopMatchHost
    {
        public static UM_GameStateManager Instance { get; private set; }

        [Header("Match Rules")]
        [SerializeField] private float _countdownDuration = 3.0f;
        [SerializeField] private int _roundsToWin = GameConstants.RoundsToWin;
        [SerializeField] private float _roundResetDelay = GameConstants.RoundResetDelay;
        [SerializeField] private float _matchSummaryDelay = GameConstants.MatchSummaryDelay;
        [Tooltip("จำนวนผู้เล่นขั้นต่ำก่อนเริ่มแมตช์ (ตั้ง 1 เพื่อทดสอบคนเดียว — รอบจะไม่จบเอง)")]
        [SerializeField] private int _minPlayersToStart = GameConstants.MinPlayersToStart;
        [Tooltip("Lab 09: โหมด Co-op Base Defense — ผู้เล่นทุกคนเป็นทีมเดียว ชนะเมื่อรอดครบเวฟ แพ้เมื่อฐานพังหรือตายหมด")]
        [SerializeField] private bool _coopMode = false;

        [Header("Synchronized State")]
        [SyncVar(hook = nameof(HandleMatchStateChanged))]
        private MatchState _currentMatchState = MatchState.WaitingForPlayers;

        [SyncVar]
        private float _timeRemaining;

        /// <summary>จำนวนรอบที่ชนะ ต่อ playerIndex (M2)</summary>
        public readonly SyncDictionary<int, int> RoundWins = new SyncDictionary<int, int>();

        private bool _restartRequested;

        public MatchState CurrentMatchState => _currentMatchState;
        public float TimeRemaining => _timeRemaining;
        public int RoundsToWin => _roundsToWin;
        public bool CoopMode => _coopMode;

        /// <summary>โจมตี/ยิงได้เฉพาะช่วงแข่ง หรือช่วงรอผู้เล่น (ซ้อมคนเดียวได้) — ไม่มี GameStateManager ในฉาก = ได้เสมอ</summary>
        public static bool CombatAllowed =>
            Instance == null || Instance._currentMatchState == MatchState.InMatch || Instance._currentMatchState == MatchState.WaitingForPlayers;

        /// <summary>
        /// Lab 09: กติกาว่า "ใครทำดาเมจใส่ใครได้" ตัดสินบน Server ที่เดียว (ดาบ, กระสุน)
        /// ผู้เล่นตีฐานไม่ได้เสมอ · โหมด Co-op ผู้เล่นตีกันเองไม่ได้ · บอท (-1) ตีได้ทุกคน
        /// </summary>
        public static bool CanDamage(int attackerIndex, int targetIndex)
        {
            if (attackerIndex < 0) return true;
            if (targetIndex == GameConstants.ObjectivePlayerIndex) return false;
            if (Instance != null && Instance._coopMode && targetIndex >= 0) return false;
            return true;
        }

        // ---- IMatchStateSource: ให้ UI อ่านสถานะโดยไม่รู้จัก Mirror ----
        bool IMatchStateSource.IsOnline => NetworkServer.active || NetworkClient.isConnected;
        MatchState IMatchStateSource.State => _currentMatchState;
        float IMatchStateSource.CountdownRemaining => _timeRemaining;
        IReadOnlyDictionary<int, int> IMatchStateSource.RoundWinsByPlayer => RoundWins;

        // ---- IMatchCommands: เฉพาะ Host (Server ที่เป็น Client ด้วย) สั่งเริ่มแมตช์ใหม่ได้ ----
        bool IMatchCommands.CanRestart => NetworkServer.active && _currentMatchState == MatchState.MatchSummary;

        void IMatchCommands.RequestRestart()
        {
            if (NetworkServer.active) ServerRequestRestart();
        }

        private void Awake()
        {
            if (Instance == null) Instance = this;
            else if (Instance != this) Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public override void OnStartServer()
        {
            base.OnStartServer();

            // กติกาทั้งหมดอยู่ใน MatchFlow.Run (Coroutine บน Server) — ใช้ชุดเดียวกับโหมด Local ของ Lab 1
            StartCoroutine(MatchFlow.Run(this, new MatchFlow.Settings
            {
                MinPlayersToStart = _minPlayersToStart,
                CountdownDuration = _countdownDuration,
                RoundsToWin = _roundsToWin,
                RoundResetDelay = _roundResetDelay,
                MatchSummaryDelay = _matchSummaryDelay
            }));
        }

        public override void OnStopServer()
        {
            StopAllCoroutines();
            base.OnStopServer();
        }

        [Server]
        public void ServerRequestRestart()
        {
            if (_currentMatchState == MatchState.MatchSummary) _restartRequested = true;
        }

        // ---------------- IMatchFlowHost (ทำงานบน Server) ----------------

        int IMatchFlowHost.PlayerCount => UM_PlayerNetworkController.ServerPlayers.Count;

        void IMatchFlowHost.SetState(MatchState state) => _currentMatchState = state;

        void IMatchFlowHost.SetCountdown(float secondsRemaining) => _timeRemaining = secondsRemaining;

        void IMatchFlowHost.ResetPlayersForRound()
        {
            var starts = NetworkManager.startPositions;
            foreach (var p in UM_PlayerNetworkController.ServerPlayers)
            {
                Vector3 pos = p.transform.position;
                Quaternion rot = p.transform.rotation;

                if (starts != null && starts.Count > 0)
                {
                    Transform start = starts.Find(t => t != null && t.name == $"SpawnPoint_P{p.PlayerIndex + 1}");
                    if (start == null)
                    {
                        start = starts[Mathf.Max(0, p.PlayerIndex) % starts.Count];
                    }
                    if (start != null)
                    {
                        pos = start.position;
                        rot = start.rotation;
                    }
                }

                p.ServerResetForRound(pos, rot);
            }

            // M3: ล้างไอเทมที่เหลือจากรอบก่อน
            foreach (var spawner in FindObjectsByType<ServerWorldSpawner>()) spawner.ServerClearAll();

            // รีเซ็ตเวฟก่อนเข้า InMatch ไม่ให้ผล "ครบเวฟ" ของรอบก่อนตัดสินรอบใหม่ทันที
            if (UM_AIWaveSpawner.Instance != null) UM_AIWaveSpawner.Instance.ServerResetWaves();
            // Lab 09: ฐานกลับมาเต็ม (โหมด Co-op)
            if (UM_BaseObjective.Instance != null) UM_BaseObjective.Instance.ServerResetObjective();
        }

        // ---------------- Lab 09: ICoopMatchHost (MatchFlow เรียกบน Server เมื่อ CoopEnabled) ----------------

        bool ICoopMatchHost.CoopEnabled => _coopMode;

        CoopStatus ICoopMatchHost.EvaluateCoop(int playersAtStart)
        {
            var objective = UM_BaseObjective.Instance;
            if (objective != null && objective.IsDead) return CoopStatus.Defeat;

            int alive = ((IMatchFlowHost)this).GetAlivePlayers(out _);
            if (alive == 0 && playersAtStart > 0) return CoopStatus.Defeat;

            var waves = UM_AIWaveSpawner.Instance;
            if (waves != null && waves.AllWavesCleared) return CoopStatus.Victory;

            return CoopStatus.Pending;
        }

        void ICoopMatchHost.OnCoopResult(bool victory) => RpcCoopResult(victory);

        int IMatchFlowHost.GetAlivePlayers(out int lastAliveIndex)
        {
            int alive = 0;
            lastAliveIndex = -1;
            foreach (var p in UM_PlayerNetworkController.ServerPlayers)
            {
                var health = p.GetComponent<UM_Health>();
                if (health != null && !health.IsDead)
                {
                    alive++;
                    lastAliveIndex = p.PlayerIndex;
                }
            }
            return alive;
        }

        void IMatchFlowHost.ClearWins() => RoundWins.Clear();

        void IMatchFlowHost.OnRoundWon(int winnerIndex, int totalWins)
        {
            RoundWins[winnerIndex] = totalWins;
            RpcRoundWon(winnerIndex, totalWins);
        }

        void IMatchFlowHost.OnRoundDraw() => RpcAnnounce("DRAW — no survivors");

        void IMatchFlowHost.OnMatchWon(int winnerIndex) => RpcMatchWon(winnerIndex);

        void IMatchFlowHost.Announce(string message) => RpcAnnounce(message);

        bool IMatchFlowHost.ConsumeRestartRequest()
        {
            if (!_restartRequested) return false;
            _restartRequested = false;
            return true;
        }

        // ---------------- Client ----------------

        [ClientRpc]
        private void RpcAnnounce(string message)
        {
            GameEvents.OnSystemNotification?.Invoke(message);
        }

        [ClientRpc]
        private void RpcRoundWon(int winnerIndex, int wins)
        {
            GameEvents.OnScoreUpdated?.Invoke(winnerIndex, wins);
            GameEvents.OnRoundWon?.Invoke(winnerIndex);
        }

        [ClientRpc]
        private void RpcMatchWon(int winnerIndex)
        {
            GameEvents.OnMatchWon?.Invoke(winnerIndex);
        }

        [ClientRpc]
        private void RpcCoopResult(bool victory)
        {
            GameEvents.OnCoopResult?.Invoke(victory);
        }

        private void HandleMatchStateChanged(MatchState oldState, MatchState newState)
        {
            GameEvents.OnMatchStateChanged?.Invoke(newState.ToString());
        }
    }
}
