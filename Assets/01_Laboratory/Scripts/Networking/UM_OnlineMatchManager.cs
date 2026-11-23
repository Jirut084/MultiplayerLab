using System;
using System.Collections.Generic;
using UnityEngine;
using Mirror;
using DG333.Core;
using DG333.Events;

namespace DG333.Networking
{
    public class UM_OnlineMatchManager : MonoBehaviour, IMatchStateSource, IMatchCommands, IMatchFlowHost
    {
        [Header("Spawn & Match Rules")]
        [SerializeField] private Transform[] _spawnPoints;
        [SerializeField] private int _minPlayersToStart = GameConstants.MinPlayersToStart;
        [SerializeField] private float _countdownDuration = 3.0f;
        [SerializeField] private int _roundsToWin = GameConstants.RoundsToWin;
        [SerializeField] private float _roundResetDelay = GameConstants.RoundResetDelay;
        [SerializeField] private float _matchSummaryDelay = GameConstants.MatchSummaryDelay;

        private static UM_OnlineMatchManager _instance;

        private sealed class PlayerHudData
        {
            public int Index;
            public GameObject Object;
            public int Hp = GameConstants.DefaultMaxHealth;
            public int MaxHp = GameConstants.DefaultMaxHealth;
            public float Stamina = GameConstants.DefaultMaxStamina;
            public float MaxStamina = GameConstants.DefaultMaxStamina;
            public int Wins;
            public bool IsDead;
        }

        private sealed class FloatingTextEntry
        {
            public string Text;
            public Vector3 WorldPos;
            public Color Color;
            public float SpawnTime;
            public float Duration;
        }

        private readonly Dictionary<int, int> _wins = new Dictionary<int, int>();
        private readonly Dictionary<int, PlayerHudData> _hudPlayers = new Dictionary<int, PlayerHudData>();
        private readonly List<FloatingTextEntry> _floatingTexts = new List<FloatingTextEntry>();

        public static void SpawnFloatingText(string text, Vector3 worldPos, Color color, float duration = 1.1f)
        {
            if (_instance == null) return;
            _instance._floatingTexts.Add(new FloatingTextEntry
            {
                Text = text,
                WorldPos = worldPos + new Vector3(UnityEngine.Random.Range(-0.25f, 0.25f), 0f, UnityEngine.Random.Range(-0.25f, 0.25f)),
                Color = color,
                SpawnTime = Time.unscaledTime,
                Duration = duration
            });
        }

        private MatchState _state = MatchState.WaitingForPlayers;
        private float _countdown;
        private bool _restartRequested;
        private Coroutine _matchCoroutine;
        private bool _hasLocalGameManager;

        private string _bannerNotification = "";
        private float _notificationUntil;
        private int _matchWinnerIndex = -1;
        private int _roundWinnerIndex = -1;

        private static readonly Color[] PlayerColors =
        {
            new Color(0.20f, 0.60f, 1.00f), // P1 Blue
            new Color(1.00f, 0.25f, 0.25f), // P2 Red
            new Color(0.20f, 0.90f, 0.40f), // P3 Green
            new Color(1.00f, 0.85f, 0.20f)  // P4 Yellow
        };

        private GUIStyle _boxStyle;
        private GUIStyle _titleStyle;
        private GUIStyle _labelStyle;
        private GUIStyle _smallStyle;
        private Texture2D _whiteTex;

        // ---- IMatchStateSource ----
        public bool IsOnline => _hasLocalGameManager || NetworkClient.active || NetworkServer.active;
        public MatchState State => _state;
        public float CountdownRemaining => _countdown;
        public int RoundsToWin => _roundsToWin;
        public IReadOnlyDictionary<int, int> RoundWinsByPlayer => _wins;

        // ---- IMatchCommands ----
        public bool CanRestart => _state == MatchState.MatchSummary && (_hasLocalGameManager || NetworkServer.active);

        public void RequestRestart()
        {
            if (!CanRestart) return;
            if (_hasLocalGameManager)
            {
                var localMgr = GetComponent<IMatchCommands>();
                if (localMgr != null && !ReferenceEquals(localMgr, this))
                {
                    localMgr.RequestRestart();
                }
            }
            else
            {
                _restartRequested = true;
            }
        }

        private void Awake()
        {
            _instance = this;
            foreach (var mb in GetComponents<MonoBehaviour>())
            {
                if (mb != this && mb.GetType().Name == "LocalGameManager")
                {
                    _hasLocalGameManager = true;
                    break;
                }
            }
        }

        private void OnEnable()
        {
            GameEvents.OnPlayerSpawned += HandlePlayerSpawned;
            GameEvents.OnPlayerDespawned += HandlePlayerDespawned;
            GameEvents.OnPlayerHealthChanged += HandlePlayerHealthChanged;
            GameEvents.OnPlayerStaminaChanged += HandlePlayerStaminaChanged;
            GameEvents.OnPlayerDamaged += HandlePlayerDamaged;
            GameEvents.OnPlayerDied += HandlePlayerDied;
            GameEvents.OnScoreUpdated += HandleScoreUpdated;
            GameEvents.OnRoundWon += HandleRoundWon;
            GameEvents.OnMatchWon += HandleMatchWon;
            GameEvents.OnMatchStateChanged += HandleMatchStateChanged;
            GameEvents.OnSystemNotification += HandleSystemNotification;

            UM_PlayerNetworkController.OnServerPlayerAdded += HandleServerPlayerChanged;
            UM_PlayerNetworkController.OnServerPlayerRemoved += HandleServerPlayerChanged;
        }

        private void OnDisable()
        {
            GameEvents.OnPlayerSpawned -= HandlePlayerSpawned;
            GameEvents.OnPlayerDespawned -= HandlePlayerDespawned;
            GameEvents.OnPlayerHealthChanged -= HandlePlayerHealthChanged;
            GameEvents.OnPlayerStaminaChanged -= HandlePlayerStaminaChanged;
            GameEvents.OnPlayerDamaged -= HandlePlayerDamaged;
            GameEvents.OnPlayerDied -= HandlePlayerDied;
            GameEvents.OnScoreUpdated -= HandleScoreUpdated;
            GameEvents.OnRoundWon -= HandleRoundWon;
            GameEvents.OnMatchWon -= HandleMatchWon;
            GameEvents.OnMatchStateChanged -= HandleMatchStateChanged;
            GameEvents.OnSystemNotification -= HandleSystemNotification;

            UM_PlayerNetworkController.OnServerPlayerAdded -= HandleServerPlayerChanged;
            UM_PlayerNetworkController.OnServerPlayerRemoved -= HandleServerPlayerChanged;

            if (_instance == this) _instance = null;
        }

        private void Update()
        {
            if (_hasLocalGameManager) return;

            if (NetworkServer.active && _matchCoroutine == null)
            {
                StartOnlineMatchLoop();
            }
            else if (!NetworkServer.active && _matchCoroutine != null)
            {
                StopCoroutine(_matchCoroutine);
                _matchCoroutine = null;
                ResetLocalHudState();
            }
        }

        private void StartOnlineMatchLoop()
        {
            _wins.Clear();
            _matchWinnerIndex = -1;
            _roundWinnerIndex = -1;
            _restartRequested = false;

            _matchCoroutine = StartCoroutine(MatchFlow.Run(this, new MatchFlow.Settings
            {
                MinPlayersToStart = Mathf.Max(2, _minPlayersToStart),
                CountdownDuration = _countdownDuration,
                RoundsToWin = _roundsToWin,
                RoundResetDelay = _roundResetDelay,
                MatchSummaryDelay = _matchSummaryDelay
            }));
        }

        private void ResetLocalHudState()
        {
            _state = MatchState.WaitingForPlayers;
            _countdown = 0f;
            _wins.Clear();
            _matchWinnerIndex = -1;
            _roundWinnerIndex = -1;
            if (!NetworkClient.active)
            {
                _hudPlayers.Clear();
            }
        }

        private void HandleServerPlayerChanged(UM_PlayerNetworkController _)
        {
            if (!NetworkServer.active || _hasLocalGameManager) return;

            var broadcaster = GetBroadcaster();
            if (broadcaster != null)
            {
                broadcaster.RpcSyncMatchState(_state.ToString(), _countdown);
                foreach (var kv in _wins)
                {
                    broadcaster.RpcSyncScore(kv.Key, kv.Value);
                }
            }
        }

        private static UM_PlayerNetworkController GetBroadcaster()
        {
            foreach (var p in UM_PlayerNetworkController.ServerPlayers)
            {
                if (p != null && p.netIdentity != null && NetworkServer.spawned.ContainsKey(p.netId))
                {
                    return p;
                }
            }
            return null;
        }

        // ---------------- Client RPC Receivers ----------------

        public static void ReceiveClientMatchState(string stateName, float countdown)
        {
            if (_instance == null) return;
            if (Enum.TryParse<MatchState>(stateName, out var parsed))
            {
                _instance._state = parsed;
            }
            _instance._countdown = countdown;
            if (parsed == MatchState.Countdown)
            {
                _instance._roundWinnerIndex = -1;
                _instance._matchWinnerIndex = -1;
            }
            GameEvents.OnMatchStateChanged?.Invoke(stateName);
        }

        public static void ReceiveClientScore(int playerIndex, int wins)
        {
            if (_instance == null) return;
            _instance._wins[playerIndex] = wins;
            if (_instance._hudPlayers.TryGetValue(playerIndex, out var data))
            {
                data.Wins = wins;
            }
            GameEvents.OnScoreUpdated?.Invoke(playerIndex, wins);
        }

        public static void ReceiveClientClearWins()
        {
            if (_instance == null) return;
            _instance._wins.Clear();
            foreach (var data in _instance._hudPlayers.Values)
            {
                data.Wins = 0;
            }
        }

        public static void ReceiveClientRoundWon(int winnerIndex)
        {
            if (_instance == null) return;
            _instance._roundWinnerIndex = winnerIndex;
            GameEvents.OnRoundWon?.Invoke(winnerIndex);
        }

        public static void ReceiveClientMatchWon(int winnerIndex)
        {
            if (_instance == null) return;
            _instance._matchWinnerIndex = winnerIndex;
            GameEvents.OnMatchWon?.Invoke(winnerIndex);
        }

        // ---------------- IMatchFlowHost (Server Only) ----------------

        int IMatchFlowHost.PlayerCount => UM_PlayerNetworkController.ServerPlayers.Count;

        void IMatchFlowHost.SetState(MatchState state)
        {
            _state = state;
            if (state == MatchState.Countdown)
            {
                _roundWinnerIndex = -1;
                _matchWinnerIndex = -1;
            }
            GameEvents.OnMatchStateChanged?.Invoke(state.ToString());
            GetBroadcaster()?.RpcSyncMatchState(state.ToString(), _countdown);
        }

        void IMatchFlowHost.SetCountdown(float secondsRemaining)
        {
            _countdown = secondsRemaining;
            GetBroadcaster()?.RpcSyncMatchState(_state.ToString(), _countdown);
        }

        void IMatchFlowHost.ResetPlayersForRound()
        {
            foreach (var p in UM_PlayerNetworkController.ServerPlayers)
            {
                if (p == null) continue;
                GetSpawnForIndex(p.PlayerIndex, out Vector3 pos, out Quaternion rot);
                p.ServerResetForRound(pos, rot);
            }
        }

        int IMatchFlowHost.GetAlivePlayers(out int lastAliveIndex)
        {
            int alive = 0;
            lastAliveIndex = -1;
            foreach (var p in UM_PlayerNetworkController.ServerPlayers)
            {
                if (p != null && !p.IsDead)
                {
                    alive++;
                    lastAliveIndex = p.PlayerIndex;
                }
            }
            return alive;
        }

        void IMatchFlowHost.ClearWins()
        {
            _wins.Clear();
            foreach (var data in _hudPlayers.Values) data.Wins = 0;
            GetBroadcaster()?.RpcSyncClearWins();
        }

        void IMatchFlowHost.OnRoundWon(int winnerIndex, int totalWins)
        {
            _wins[winnerIndex] = totalWins;
            _roundWinnerIndex = winnerIndex;
            if (_hudPlayers.TryGetValue(winnerIndex, out var data)) data.Wins = totalWins;

            GetBroadcaster()?.RpcSyncScore(winnerIndex, totalWins);
            GetBroadcaster()?.RpcSyncRoundWon(winnerIndex);
            GetBroadcaster()?.RpcSyncNotification($"Player {winnerIndex + 1} Wins the Round!");
        }

        void IMatchFlowHost.OnRoundDraw()
        {
            GetBroadcaster()?.RpcSyncNotification("DRAW — No Survivors");
        }

        void IMatchFlowHost.OnMatchWon(int winnerIndex)
        {
            _matchWinnerIndex = winnerIndex;
            GetBroadcaster()?.RpcSyncMatchWon(winnerIndex);
            GetBroadcaster()?.RpcSyncNotification($"PLAYER {winnerIndex + 1} WINS THE MATCH!");
        }

        void IMatchFlowHost.Announce(string message)
        {
            GameEvents.OnSystemNotification?.Invoke(message);
            GetBroadcaster()?.RpcSyncNotification(message);
        }

        bool IMatchFlowHost.ConsumeRestartRequest()
        {
            if (!_restartRequested) return false;
            _restartRequested = false;
            return true;
        }

        private void GetSpawnForIndex(int index, out Vector3 pos, out Quaternion rot)
        {
            int safeIndex = Mathf.Max(0, index);
            pos = new Vector3(safeIndex * 3f, 0f, 0f);
            rot = Quaternion.identity;

            if (_spawnPoints != null && _spawnPoints.Length > 0)
            {
                Transform target = null;
                foreach (var sp in _spawnPoints)
                {
                    if (sp != null && sp.name == $"SpawnPoint_P{safeIndex + 1}")
                    {
                        target = sp;
                        break;
                    }
                }
                if (target == null) target = _spawnPoints[safeIndex % _spawnPoints.Length];
                if (target != null)
                {
                    pos = target.position;
                    rot = target.rotation;
                    return;
                }
            }

            if (NetworkManager.startPositions != null && NetworkManager.startPositions.Count > 0)
            {
                Transform start = NetworkManager.startPositions.Find(t => t != null && t.name == $"SpawnPoint_P{safeIndex + 1}");
                if (start == null) start = NetworkManager.startPositions[safeIndex % NetworkManager.startPositions.Count];
                if (start != null)
                {
                    pos = start.position;
                    rot = start.rotation;
                }
            }
        }

        // ---------------- Event Handlers (Client & Local HUD) ----------------

        private PlayerHudData GetOrCreateHud(int index)
        {
            if (!_hudPlayers.TryGetValue(index, out var data))
            {
                data = new PlayerHudData { Index = index };
                if (_wins.TryGetValue(index, out int w)) data.Wins = w;
                _hudPlayers[index] = data;
            }
            return data;
        }

        private void HandlePlayerSpawned(int playerIndex, GameObject player)
        {
            if (playerIndex < 0) return;
            var data = GetOrCreateHud(playerIndex);
            data.Object = player;
            data.IsDead = false;
        }

        private void HandlePlayerDespawned(int playerIndex)
        {
            _hudPlayers.Remove(playerIndex);
        }

        private void HandlePlayerHealthChanged(int playerIndex, int hp, int maxHp)
        {
            if (playerIndex < 0) return;
            var data = GetOrCreateHud(playerIndex);
            data.Hp = hp;
            data.MaxHp = Mathf.Max(1, maxHp);
            data.IsDead = hp <= 0;
        }

        private void HandlePlayerStaminaChanged(int playerIndex, float stamina, float maxStamina)
        {
            if (playerIndex < 0) return;
            var data = GetOrCreateHud(playerIndex);
            data.Stamina = stamina;
            data.MaxStamina = Mathf.Max(1f, maxStamina);
        }

        private void HandlePlayerDamaged(int playerIndex, int amount, Vector3 hitPoint)
        {
            Vector3 pos = hitPoint;
            if (_hudPlayers.TryGetValue(playerIndex, out var data) && data.Object != null)
            {
                pos = data.Object.transform.position + Vector3.up * 2.0f;
            }
            SpawnFloatingText($"-{amount}", pos, new Color(1.0f, 0.35f, 0.25f));
        }

        private void HandlePlayerDied(int victimIndex, int killerIndex)
        {
            if (_hudPlayers.TryGetValue(victimIndex, out var data))
            {
                data.IsDead = true;
            }
            string killerText = killerIndex >= 0 ? $"Player {killerIndex + 1}" : "Arena";
            ShowBanner($"Player {victimIndex + 1} defeated by {killerText}");
        }

        private void HandleScoreUpdated(int playerIndex, int wins)
        {
            _wins[playerIndex] = wins;
            if (_hudPlayers.TryGetValue(playerIndex, out var data))
            {
                data.Wins = wins;
            }
        }

        private void HandleRoundWon(int winnerIndex)
        {
            _roundWinnerIndex = winnerIndex;
            ShowBanner($"Player {winnerIndex + 1} Wins Round!");
        }

        private void HandleMatchWon(int winnerIndex)
        {
            _matchWinnerIndex = winnerIndex;
            ShowBanner($"PLAYER {winnerIndex + 1} WINS THE MATCH!");
        }

        private void HandleMatchStateChanged(string stateName)
        {
            if (Enum.TryParse<MatchState>(stateName, out var parsed))
            {
                _state = parsed;
                if (parsed == MatchState.Countdown)
                {
                    _roundWinnerIndex = -1;
                    _matchWinnerIndex = -1;
                }
            }
        }

        private void HandleSystemNotification(string msg)
        {
            ShowBanner(msg);
        }

        private void ShowBanner(string msg)
        {
            _bannerNotification = msg;
            _notificationUntil = Time.unscaledTime + 3.0f;
        }

        // ---------------- Arena HUD (OnGUI) ----------------

        private void EnsureStyles()
        {
            if (_whiteTex == null)
            {
                _whiteTex = new Texture2D(1, 1);
                _whiteTex.SetPixel(0, 0, Color.white);
                _whiteTex.Apply();
            }
            if (_boxStyle == null)
            {
                _boxStyle = new GUIStyle(GUI.skin.box);
                _titleStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 20,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter,
                    normal = { textColor = Color.white }
                };
                _labelStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 14,
                    fontStyle = FontStyle.Bold,
                    normal = { textColor = Color.white }
                };
                _smallStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 12,
                    normal = { textColor = new Color(0.92f, 0.92f, 0.92f) }
                };
            }
        }

        private void OnGUI()
        {
            if (!IsOnline || _hudPlayers.Count == 0) return;

            EnsureStyles();

            DrawWorldSpaceHud();
            DrawTopBanner();
            DrawPlayerCards();
            DrawControlsLegend();
            DrawMatchSummaryOverlay();
        }

        private void DrawWorldSpaceHud()
        {
            Camera cam = Camera.main;
            if (cam == null) return;

            // 1. Overhead HP Bars for alive players
            foreach (var kv in _hudPlayers)
            {
                var data = kv.Value;
                if (data.Object == null || data.IsDead) continue;

                Vector3 worldPos = data.Object.transform.position + Vector3.up * 2.15f;
                Vector3 screenPos = cam.WorldToScreenPoint(worldPos);
                if (screenPos.z <= 0f) continue;

                float guiX = screenPos.x - 36f;
                float guiY = (Screen.height - screenPos.y) - 10f;
                Color pCol = PlayerColors[Mathf.Clamp(data.Index, 0, PlayerColors.Length - 1)];

                GUI.color = new Color(0f, 0f, 0f, 0.75f);
                GUI.DrawTexture(new Rect(guiX - 1f, guiY - 1f, 74f, 10f), _whiteTex);

                float pct = Mathf.Clamp01((float)data.Hp / data.MaxHp);
                GUI.color = pCol;
                GUI.DrawTexture(new Rect(guiX, guiY, 72f * pct, 8f), _whiteTex);
                GUI.color = Color.white;
            }

            // 2. Floating Damage & Heal Numbers
            float now = Time.unscaledTime;
            for (int i = _floatingTexts.Count - 1; i >= 0; i--)
            {
                var entry = _floatingTexts[i];
                float elapsed = now - entry.SpawnTime;
                if (elapsed >= entry.Duration)
                {
                    _floatingTexts.RemoveAt(i);
                    continue;
                }

                float t = elapsed / entry.Duration;
                Vector3 worldPos = entry.WorldPos + Vector3.up * (t * 1.35f);
                Vector3 screenPos = cam.WorldToScreenPoint(worldPos);
                if (screenPos.z <= 0f) continue;

                float guiX = screenPos.x - 60f;
                float guiY = (Screen.height - screenPos.y) - 14f;
                float alpha = 1f - (t * t);

                var prevAlign = _titleStyle.alignment;
                _titleStyle.alignment = TextAnchor.MiddleCenter;

                GUI.color = new Color(0f, 0f, 0f, alpha * 0.85f);
                GUI.Label(new Rect(guiX + 1f, guiY + 1f, 120f, 28f), entry.Text, _titleStyle);

                Color c = entry.Color;
                c.a = alpha;
                GUI.color = c;
                GUI.Label(new Rect(guiX, guiY, 120f, 28f), entry.Text, _titleStyle);

                _titleStyle.alignment = prevAlign;
                GUI.color = Color.white;
            }
        }

        private void DrawTopBanner()
        {
            string headerText = _state switch
            {
                MatchState.WaitingForPlayers => $"WAITING FOR PLAYERS ({_hudPlayers.Count}/{_minPlayersToStart}) — Free Practice Mode",
                MatchState.Countdown => _countdown > 0 ? $"ROUND STARTING IN {Mathf.CeilToInt(_countdown)}..." : "GET READY!",
                MatchState.InMatch => $"FIGHT! (First to {_roundsToWin} Wins)",
                MatchState.RoundOver => _roundWinnerIndex >= 0 ? $"PLAYER {_roundWinnerIndex + 1} WINS ROUND!" : "ROUND OVER",
                MatchState.MatchSummary => _matchWinnerIndex >= 0 ? $"PLAYER {_matchWinnerIndex + 1} WINS THE MATCH!" : "MATCH COMPLETE",
                _ => _state.ToString()
            };

            float w = 480f;
            float x = (Screen.width - w) * 0.5f;
            GUI.color = new Color(0f, 0f, 0f, 0.65f);
            GUI.DrawTexture(new Rect(x, 12f, w, 38f), _whiteTex);
            GUI.color = Color.white;
            GUI.Label(new Rect(x, 12f, w, 38f), headerText, _titleStyle);

            if (!string.IsNullOrEmpty(_bannerNotification) && Time.unscaledTime <= _notificationUntil)
            {
                GUI.color = new Color(0.08f, 0.08f, 0.12f, 0.72f);
                GUI.DrawTexture(new Rect(x + 40f, 54f, w - 80f, 26f), _whiteTex);
                GUI.color = Color.yellow;
                var prevAlign = _smallStyle.alignment;
                _smallStyle.alignment = TextAnchor.MiddleCenter;
                GUI.Label(new Rect(x + 40f, 54f, w - 80f, 26f), _bannerNotification, _smallStyle);
                _smallStyle.alignment = prevAlign;
                GUI.color = Color.white;
            }
        }

        private void DrawPlayerCards()
        {
            var sortedIndices = new List<int>(_hudPlayers.Keys);
            sortedIndices.Sort();

            float cardW = 220f;
            float cardH = 74f;
            float startY = 16f;

            for (int i = 0; i < sortedIndices.Count; i++)
            {
                int idx = sortedIndices[i];
                var data = _hudPlayers[idx];
                Color pCol = PlayerColors[Mathf.Clamp(idx, 0, PlayerColors.Length - 1)];

                float x = (i % 2 == 0) ? 16f : Screen.width - cardW - 16f;
                float y = startY + (i / 2) * (cardH + 10f);

                GUI.color = new Color(0f, 0f, 0f, 0.65f);
                GUI.DrawTexture(new Rect(x, y, cardW, cardH), _whiteTex);

                GUI.color = pCol;
                GUI.DrawTexture(new Rect(x, y, 6f, cardH), _whiteTex);
                GUI.color = Color.white;

                bool isLocal = data.Object != null
                    && data.Object.TryGetComponent<UM_PlayerNetworkController>(out var netCtrl)
                    && netCtrl.isLocalPlayer;

                string tag = isLocal ? " (YOU)" : "";
                string deadTag = data.IsDead ? " [KO]" : "";
                GUI.Label(new Rect(x + 12f, y + 4f, cardW - 20f, 22f),
                    $"P{idx + 1}{tag}{deadTag}   Wins: {data.Wins}/{_roundsToWin}", _labelStyle);

                // HP Bar
                float hpPct = Mathf.Clamp01((float)data.Hp / data.MaxHp);
                DrawBar(new Rect(x + 12f, y + 28f, cardW - 24f, 16f), hpPct, new Color(0.18f, 0.78f, 0.28f), $"HP {data.Hp}/{data.MaxHp}");

                // Stamina Bar
                float stamPct = Mathf.Clamp01(data.Stamina / data.MaxStamina);
                DrawBar(new Rect(x + 12f, y + 48f, cardW - 24f, 12f), stamPct, new Color(0.95f, 0.72f, 0.15f), $"STM {Mathf.RoundToInt(data.Stamina)}");
            }
        }

        private void DrawBar(Rect rect, float pct, Color fillColor, string text)
        {
            GUI.color = new Color(0.15f, 0.15f, 0.15f, 0.9f);
            GUI.DrawTexture(rect, _whiteTex);

            if (pct > 0f)
            {
                GUI.color = fillColor;
                GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width * pct, rect.height), _whiteTex);
            }

            GUI.color = Color.white;
            var prev = _smallStyle.alignment;
            _smallStyle.alignment = TextAnchor.MiddleCenter;
            GUI.Label(rect, text, _smallStyle);
            _smallStyle.alignment = prev;
        }

        private void DrawControlsLegend()
        {
            float w = 540f;
            float h = 28f;
            float x = 16f;
            float y = Screen.height - h - 12f;

            GUI.color = new Color(0f, 0f, 0f, 0.58f);
            GUI.DrawTexture(new Rect(x, y, w, h), _whiteTex);
            GUI.color = Color.white;
            GUI.Label(new Rect(x + 10f, y + 4f, w - 20f, 22f),
                "WASD: Move | Shift: Sprint | Space: Jump | J / LMB: Cleave | K / F: Fireball | L / RMB: AoE",
                _smallStyle);
        }

        private void DrawMatchSummaryOverlay()
        {
            if (_state != MatchState.MatchSummary) return;

            float w = 320f;
            float h = 110f;
            float x = (Screen.width - w) * 0.5f;
            float y = (Screen.height - h) * 0.5f;

            GUI.color = new Color(0f, 0f, 0f, 0.80f);
            GUI.DrawTexture(new Rect(x, y, w, h), _whiteTex);
            GUI.color = Color.white;

            string title = _matchWinnerIndex >= 0
                ? $"PLAYER {_matchWinnerIndex + 1} VICTORY!"
                : "MATCH OVER";
            GUI.Label(new Rect(x, y + 12f, w, 32f), title, _titleStyle);

            if (CanRestart)
            {
                if (GUI.Button(new Rect(x + 70f, y + 54f, 180f, 38f), "RESTART MATCH"))
                {
                    RequestRestart();
                }
            }
            else
            {
                var prev = _smallStyle.alignment;
                _smallStyle.alignment = TextAnchor.MiddleCenter;
                GUI.Label(new Rect(x, y + 58f, w, 30f), "Waiting for Host to restart...", _smallStyle);
                _smallStyle.alignment = prev;
            }
        }
    }
}
