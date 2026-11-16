using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Laboratory.Core;
using Laboratory.Entities;
using Laboratory.Events;
using Laboratory.InputDrivers;
using Laboratory.UI;

namespace Laboratory.Gameplay
{
    public enum MatchState
    {
        WaitingForPlayers,
        Countdown,
        Playing,
        RoundEnded,
        MatchSummary
    }

    /// <summary>
    /// Coordinates the local multiplayer match lifecycle, auto-spawning, 1P vs AI / 2P Local mode switching,
    /// countdown locking, Best-of-3 scoring, simultaneous double-KO handling, and full round resets.
    /// </summary>
    public class LocalGameManager : MonoBehaviour
    {
        [Header("Spawn Settings")]
        [SerializeField] private GameObject playerCharacterPrefab;
        [SerializeField] private Transform spawnPointP1;
        [SerializeField] private Transform spawnPointP2;
        [SerializeField] private bool autoSpawnOnStart = true;

        [Header("Match Rules")]
        [SerializeField] private int roundsToWin = 2;
        [SerializeField] private float roundResetDelay = 2.4f;
        [SerializeField] private bool showTitleOverlayOnStart = true;
        [SerializeField] private bool defaultPlayer2AsAI = true;
        [SerializeField] private AIDifficulty defaultAIDifficulty = AIDifficulty.Challenger;

        private MatchState _currentState = MatchState.WaitingForPlayers;
        private readonly Dictionary<int, int> _playerScores = new Dictionary<int, int>();
        private readonly Dictionary<int, float> _damageDealt = new Dictionary<int, float>();
        private readonly Dictionary<int, int> _dodges = new Dictionary<int, int>();
        private readonly List<PlayerEntity> _activePlayers = new List<PlayerEntity>();

        private int _currentRound = 1;
        private bool _p2IsAI;
        private AIDifficulty _aiDifficulty;
        private bool _roundEndCheckPending;
        private Coroutine _flowCoroutine;

        private AudioCueManager _audioManager;
        private GameFeelManager _feelManager;
        private ArenaPickupSpawner _pickupSpawner;
        private ArenaShellUI _shellUI;
        private PlayerHUDView _hudView;
        private MatchResultView _resultView;

        public MatchState CurrentState => _currentState;

        private void Awake()
        {
            _p2IsAI = defaultPlayer2AsAI;
            _aiDifficulty = defaultAIDifficulty;
            EnsureSupportSystems();
        }

        private void EnsureSupportSystems()
        {
            if (GetComponent<GameFeelManager>() == null) _feelManager = gameObject.AddComponent<GameFeelManager>();
            else _feelManager = GetComponent<GameFeelManager>();

            if (GetComponent<AudioCueManager>() == null) _audioManager = gameObject.AddComponent<AudioCueManager>();
            else _audioManager = GetComponent<AudioCueManager>();

            if (GetComponent<ArenaPickupSpawner>() == null) _pickupSpawner = gameObject.AddComponent<ArenaPickupSpawner>();
            else _pickupSpawner = GetComponent<ArenaPickupSpawner>();

            _hudView = FindFirstObjectByType<PlayerHUDView>();
            _resultView = FindFirstObjectByType<MatchResultView>();

            Canvas canvas = _hudView != null ? _hudView.GetComponentInParent<Canvas>() : FindFirstObjectByType<Canvas>();
            if (canvas != null)
            {
                if (canvas.GetComponentInChildren<FloatingCombatTextManager>(true) == null)
                {
                    canvas.gameObject.AddComponent<FloatingCombatTextManager>();
                }
                _shellUI = canvas.GetComponentInChildren<ArenaShellUI>(true);
                if (_shellUI == null)
                {
                    _shellUI = canvas.gameObject.AddComponent<ArenaShellUI>();
                }
            }
        }

        private void OnEnable()
        {
            GameEvents.OnPlayerDefeated += HandlePlayerDefeated;
            GameEvents.OnPlayerDamaged += HandlePlayerDamaged;
            GameEvents.OnPlayerDodged += HandlePlayerDodged;

            if (_shellUI != null)
            {
                _shellUI.OnStartMatchRequested += HandleStartMatchRequested;
                _shellUI.OnModeSwitchRequested += HandleModeSwitchRequested;
                _shellUI.OnPauseToggled += HandlePauseToggled;
                _shellUI.OnRestartRequested += RestartEntireScene;
                _shellUI.OnUiClick += HandleUiClick;
                _shellUI.OnSfxVolumeChanged += HandleSfxVolumeChanged;
                _shellUI.OnMusicVolumeChanged += HandleMusicVolumeChanged;
            }

            if (_resultView != null)
            {
                _resultView.OnModeSelectRequested += HandleModeSelectRequested;
            }
        }

        private void OnDisable()
        {
            GameEvents.OnPlayerDefeated -= HandlePlayerDefeated;
            GameEvents.OnPlayerDamaged -= HandlePlayerDamaged;
            GameEvents.OnPlayerDodged -= HandlePlayerDodged;

            if (_shellUI != null)
            {
                _shellUI.OnStartMatchRequested -= HandleStartMatchRequested;
                _shellUI.OnModeSwitchRequested -= HandleModeSwitchRequested;
                _shellUI.OnPauseToggled -= HandlePauseToggled;
                _shellUI.OnRestartRequested -= RestartEntireScene;
                _shellUI.OnUiClick -= HandleUiClick;
                _shellUI.OnSfxVolumeChanged -= HandleSfxVolumeChanged;
                _shellUI.OnMusicVolumeChanged -= HandleMusicVolumeChanged;
            }

            if (_resultView != null)
            {
                _resultView.OnModeSelectRequested -= HandleModeSelectRequested;
            }
        }

        private void Start()
        {
            ResetMatchStats();

            if (_shellUI != null && _audioManager != null)
            {
                _shellUI.InitializeVolumes(_audioManager.SfxVolume, _audioManager.MusicVolume);
                _shellUI.SetModeDisplay(_p2IsAI, _aiDifficulty);
            }
            if (_hudView != null) _hudView.SetModeContext(_p2IsAI, roundsToWin);

            if (autoSpawnOnStart)
            {
                SpawnInitialPlayers();
                SetPlayersCombatLocked(true);

                if (showTitleOverlayOnStart && _shellUI != null)
                {
                    SetState(MatchState.WaitingForPlayers);
                    _shellUI.ShowTitleOverlay(true);
                }
                else
                {
                    StartNewMatch(_p2IsAI, _aiDifficulty);
                }
            }
        }

        private void SpawnInitialPlayers()
        {
            if (_activePlayers.Count > 0) return;

            if (spawnPointP1 != null && playerCharacterPrefab != null)
            {
                SpawnPlayer(GameConstants.Player1Id, spawnPointP1.position, spawnPointP1.rotation);
            }
            if (spawnPointP2 != null && playerCharacterPrefab != null)
            {
                SpawnPlayer(GameConstants.Player2Id, spawnPointP2.position, spawnPointP2.rotation);
            }
        }

        public PlayerEntity SpawnPlayer(int playerId, Vector3 position, Quaternion rotation)
        {
            GameObject instance = Instantiate(playerCharacterPrefab, position, rotation);
            instance.name = $"Player_{playerId + 1}";

            if (!instance.TryGetComponent<PlayerEntity>(out var entity))
            {
                entity = instance.AddComponent<PlayerEntity>();
            }

            if (!instance.TryGetComponent<LocalPlayerInputDriver>(out var localDriver))
            {
                localDriver = instance.AddComponent<LocalPlayerInputDriver>();
            }
            localDriver.BindControllable(entity, playerId);

            if (playerId == GameConstants.Player2Id)
            {
                if (!instance.TryGetComponent<AIInputDriver>(out var aiDriver))
                {
                    aiDriver = instance.AddComponent<AIInputDriver>();
                }
                aiDriver.BindControllable(entity);
                aiDriver.SetDifficulty(_aiDifficulty);
                ApplyDriverForPlayer2(entity, _p2IsAI);
            }

            entity.Initialize(playerId);
            _activePlayers.Add(entity);
            return entity;
        }

        private void ApplyDriverForPlayer2(PlayerEntity p2, bool useAI)
        {
            if (p2 == null) return;
            if (p2.TryGetComponent<LocalPlayerInputDriver>(out var localDriver))
            {
                localDriver.enabled = !useAI;
            }
            if (p2.TryGetComponent<AIInputDriver>(out var aiDriver))
            {
                aiDriver.SetDifficulty(_aiDifficulty);
                aiDriver.enabled = useAI;
            }
        }

        private void HandleStartMatchRequested(bool vsAI, AIDifficulty diff)
        {
            if (_shellUI != null) _shellUI.ShowTitleOverlay(false);
            StartNewMatch(vsAI, diff);
        }

        private void HandleModeSwitchRequested(bool vsAI, AIDifficulty diff)
        {
            StartNewMatch(vsAI, diff);
        }

        private void HandleModeSelectRequested()
        {
            _roundEndCheckPending = false;
            if (_flowCoroutine != null) StopCoroutine(_flowCoroutine);
            SetState(MatchState.WaitingForPlayers);
            ResetPlayersToSpawn();
            SetPlayersCombatLocked(true);
            if (_shellUI != null) _shellUI.ShowTitleOverlay(true);
        }

        private void HandlePauseToggled(bool paused)
        {
            if (_feelManager != null) _feelManager.SetPaused(paused);
        }

        private void HandleUiClick()
        {
            if (_audioManager != null) _audioManager.PlayUiClick();
        }

        private void HandleSfxVolumeChanged(float v)
        {
            if (_audioManager != null) _audioManager.SfxVolume = v;
        }

        private void HandleMusicVolumeChanged(float v)
        {
            if (_audioManager != null) _audioManager.MusicVolume = v;
        }

        public void StartNewMatch(bool vsAI, AIDifficulty difficulty)
        {
            _p2IsAI = vsAI;
            _aiDifficulty = difficulty;
            _currentRound = 1;
            _roundEndCheckPending = false;

            ResetMatchStats();
            if (_activePlayers.Count > 1) ApplyDriverForPlayer2(_activePlayers[1], _p2IsAI);

            if (_shellUI != null)
            {
                _shellUI.SetModeDisplay(_p2IsAI, _aiDifficulty);
                _shellUI.ShowTitleOverlay(false);
            }
            if (_hudView != null) _hudView.SetModeContext(_p2IsAI, roundsToWin);

            GameEvents.OnScoresUpdated?.Invoke(0, 0, _currentRound);

            if (_flowCoroutine != null) StopCoroutine(_flowCoroutine);
            _flowCoroutine = StartCoroutine(BeginRoundRoutine());
        }

        private void ResetMatchStats()
        {
            _playerScores[GameConstants.Player1Id] = 0;
            _playerScores[GameConstants.Player2Id] = 0;
            _damageDealt[GameConstants.Player1Id] = 0f;
            _damageDealt[GameConstants.Player2Id] = 0f;
            _dodges[GameConstants.Player1Id] = 0;
            _dodges[GameConstants.Player2Id] = 0;
        }

        private IEnumerator BeginRoundRoutine()
        {
            ClearAllProjectiles();
            if (_pickupSpawner != null) _pickupSpawner.ClearAllPickups();

            ResetPlayersToSpawn();
            SetPlayersCombatLocked(true);
            SetState(MatchState.Countdown);

            GameEvents.OnRoundStarted?.Invoke(_currentRound);
            GameEvents.OnScoresUpdated?.Invoke(
                _playerScores.GetValueOrDefault(GameConstants.Player1Id, 0),
                _playerScores.GetValueOrDefault(GameConstants.Player2Id, 0),
                _currentRound);

            GameEvents.OnCountdownTick?.Invoke($"ROUND {_currentRound}");
            yield return new WaitForSeconds(0.55f);

            string[] beats = { "3", "2", "1" };
            foreach (string beat in beats)
            {
                GameEvents.OnCountdownTick?.Invoke(beat);
                yield return new WaitForSeconds(0.42f);
            }

            SetPlayersCombatLocked(false);
            SetState(MatchState.Playing);
            GameEvents.OnCountdownTick?.Invoke("FIGHT!");
            yield return new WaitForSeconds(0.55f);
            GameEvents.OnCountdownTick?.Invoke(string.Empty);

            _flowCoroutine = null;
        }

        private void ResetPlayersToSpawn()
        {
            if (_activePlayers.Count > 0 && spawnPointP1 != null && _activePlayers[0] != null)
            {
                _activePlayers[0].ResetForNewRound(spawnPointP1.position, spawnPointP1.rotation);
            }
            if (_activePlayers.Count > 1 && spawnPointP2 != null && _activePlayers[1] != null)
            {
                _activePlayers[1].ResetForNewRound(spawnPointP2.position, spawnPointP2.rotation);
            }
        }

        private void SetPlayersCombatLocked(bool locked)
        {
            foreach (var p in _activePlayers)
            {
                if (p != null) p.SetCombatInputLocked(locked);
            }
        }

        private void HandlePlayerDamaged(int victimId, float amount, Vector3 hitPoint)
        {
            if (_currentState != MatchState.Playing) return;
            int attackerId = victimId == GameConstants.Player1Id ? GameConstants.Player2Id : GameConstants.Player1Id;
            _damageDealt[attackerId] = _damageDealt.GetValueOrDefault(attackerId, 0f) + amount;
        }

        private void HandlePlayerDodged(int playerId, Vector3 position)
        {
            if (_currentState != MatchState.Playing) return;
            _dodges[playerId] = _dodges.GetValueOrDefault(playerId, 0) + 1;
        }

        private void HandlePlayerDefeated(int defeatedPlayerId)
        {
            if (_currentState != MatchState.Playing || _roundEndCheckPending) return;
            _roundEndCheckPending = true;
            StartCoroutine(EvaluateRoundEndNextFrame());
        }

        private IEnumerator EvaluateRoundEndNextFrame()
        {
            yield return null; // Wait end of frame to properly catch simultaneous Double KOs
            _roundEndCheckPending = false;

            if (_currentState != MatchState.Playing) yield break;

            PlayerEntity lastSurvivor = null;
            int aliveCount = 0;

            foreach (var p in _activePlayers)
            {
                if (p != null && p.Health != null && p.Health.IsAlive)
                {
                    aliveCount++;
                    lastSurvivor = p;
                }
            }

            if (aliveCount <= 1)
            {
                int winnerId = lastSurvivor != null ? lastSurvivor.PlayerId : -1;
                if (_flowCoroutine != null) StopCoroutine(_flowCoroutine);
                _flowCoroutine = StartCoroutine(EndRoundRoutine(winnerId));
            }
        }

        private IEnumerator EndRoundRoutine(int winnerId)
        {
            SetState(MatchState.RoundEnded);
            SetPlayersCombatLocked(true);

            if (winnerId >= 0)
            {
                _playerScores[winnerId] = _playerScores.GetValueOrDefault(winnerId, 0) + 1;
            }

            GameEvents.OnRoundWon?.Invoke(winnerId);
            GameEvents.OnScoresUpdated?.Invoke(
                _playerScores.GetValueOrDefault(GameConstants.Player1Id, 0),
                _playerScores.GetValueOrDefault(GameConstants.Player2Id, 0),
                _currentRound);

            if (winnerId >= 0 && _playerScores[winnerId] >= roundsToWin)
            {
                yield return new WaitForSecondsRealtime(1.05f);
                SetState(MatchState.MatchSummary);
                GameEvents.OnMatchWon?.Invoke(winnerId);

                if (_resultView != null)
                {
                    int p1Dmg = Mathf.RoundToInt(_damageDealt.GetValueOrDefault(0, 0f));
                    int p2Dmg = Mathf.RoundToInt(_damageDealt.GetValueOrDefault(1, 0f));
                    int p1Dodge = _dodges.GetValueOrDefault(0, 0);
                    int p2Dodge = _dodges.GetValueOrDefault(1, 0);
                    _resultView.SetSummaryText($"P1 DMG: {p1Dmg} (Dodges: {p1Dodge})   ·   P2 DMG: {p2Dmg} (Dodges: {p2Dodge})");
                }
                _flowCoroutine = null;
            }
            else
            {
                yield return new WaitForSecondsRealtime(roundResetDelay);
                _currentRound++;
                _flowCoroutine = StartCoroutine(BeginRoundRoutine());
            }
        }

        private void SetState(MatchState state)
        {
            _currentState = state;
            GameEvents.OnMatchStateChanged?.Invoke((int)state);
        }

        private static void ClearAllProjectiles()
        {
            foreach (var proj in FindObjectsByType<MagicProjectile>(FindObjectsSortMode.None))
            {
                if (proj != null) Destroy(proj.gameObject);
            }
        }

        private void RestartEntireScene()
        {
            GameEvents.ClearAllSubscriptions();
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }
}
