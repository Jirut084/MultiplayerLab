using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using Mirror;
using StarterAssets;
using UnityEngine.InputSystem;
using DG333.Core;
using DG333.Events;
using DG333.InputDrivers;
using DG333.Entities;

namespace DG333.Networking
{
    [RequireComponent(typeof(NetworkIdentity))]
    public class UM_PlayerNetworkController : NetworkBehaviour, IControllable, IDamageable
    {
        public static readonly List<UM_PlayerNetworkController> ServerPlayers = new List<UM_PlayerNetworkController>();
        public static event Action<UM_PlayerNetworkController> OnServerPlayerAdded;
        public static event Action<UM_PlayerNetworkController> OnServerPlayerRemoved;

        [Header("Health")]
        [SerializeField] private int _maxHealth = GameConstants.DefaultMaxHealth;

        [Header("Secondary Action (Projectile)")]
        [SerializeField] private GameObject _projectilePrefab;
        [SerializeField] private int _projectileDamage = 20;
        [SerializeField] private float _projectileSpeed = 16f;
        [SerializeField] private float _projectileLifetime = 1.5f;
        [SerializeField] private float _projectileCooldown = 0.35f;
        [SerializeField] private Vector3 _projectileSpawnOffset = new Vector3(0f, 1.2f, 0.8f);

        [SyncVar]
        private int _playerIndex = -1;

        [SyncVar(hook = nameof(OnHealthChanged))]
        private int _health = GameConstants.DefaultMaxHealth;

        private readonly StaminaModel _stamina = new StaminaModel();
        private readonly MeleeCombat _combat = new MeleeCombat();

        private ThirdPersonController _controller;
        private StarterAssetsInputs _starterInputs;
        private PlayerInput _playerInput;
        private CharacterController _characterController;
        private LocalPlayerInputDriver _inputDriver;
        private PlayerVisuals _visuals;

        private float _lastPublishedStamina = -1f;
        private float _lastProjectileTime = -99f;

        public int PlayerIndex => _playerIndex;
        public int CurrentHealth => _health;
        public int MaxHealth => _maxHealth;
        public bool IsDead => _health <= 0;

        private void Awake()
        {
            _controller = GetComponent<ThirdPersonController>();
            _starterInputs = GetComponent<StarterAssetsInputs>();
            _playerInput = GetComponent<PlayerInput>();
            _characterController = GetComponent<CharacterController>();
            _inputDriver = GetComponent<LocalPlayerInputDriver>();
            _visuals = GetComponent<PlayerVisuals>();
            _health = _maxHealth;
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            _health = _maxHealth;
            _stamina.Reset();
            _combat.Reset();
            _lastProjectileTime = -99f;

            if (!ServerPlayers.Contains(this))
            {
                ServerPlayers.Add(this);
            }
            OnServerPlayerAdded?.Invoke(this);
        }

        public override void OnStopServer()
        {
            ServerPlayers.Remove(this);
            OnServerPlayerRemoved?.Invoke(this);
            base.OnStopServer();
        }

        [Server]
        public void ServerAssignIndex(int index)
        {
            _playerIndex = index;
        }

        public override void OnStartClient()
        {
            base.OnStartClient();

            Physics.SyncTransforms();

            name = $"Player_{_playerIndex + 1}";
            if (_visuals != null) _visuals.Initialize(_playerIndex);

            GameEvents.OnPlayerSpawned?.Invoke(_playerIndex, gameObject);
            GameEvents.OnPlayerHealthChanged?.Invoke(_playerIndex, _health, _maxHealth);
            PublishStamina();
        }

        public override void OnStopClient()
        {
            GameEvents.OnPlayerDespawned?.Invoke(_playerIndex);
            base.OnStopClient();
        }

        public override void OnStartLocalPlayer()
        {
            base.OnStartLocalPlayer();

            if (_starterInputs != null) _starterInputs.enabled = true;
            if (_playerInput != null) _playerInput.enabled = true;
            if (_controller != null) _controller.enabled = true;

            if (_inputDriver != null)
            {
                _inputDriver.Bind(this);
                _inputDriver.enabled = true;
            }

            GameEvents.OnSystemNotification?.Invoke($"You are Player {_playerIndex + 1}");
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!isLocalPlayer) return;

            if (_playerInput != null) _playerInput.enabled = hasFocus && !IsDead;
            if (_inputDriver != null) _inputDriver.enabled = hasFocus;

            if (!hasFocus && _starterInputs != null)
            {
                ZeroInputs();
            }
        }

        public void ProcessInput(in EntityInputPayload payload)
        {
            if (!isLocalPlayer || !Application.isFocused || _starterInputs == null) return;

            if (IsDead)
            {
                ZeroInputs();
                return;
            }

            if (_playerInput == null || !_playerInput.enabled)
            {
                _starterInputs.MoveInput(payload.MoveDirection);
                _starterInputs.JumpInput(payload.JumpAction);
            }

            bool isMoving = _starterInputs.move.sqrMagnitude > 0.001f;
            bool canSprint = _stamina.Tick(payload.SprintAction, isMoving, Time.deltaTime, Time.time);
            _starterInputs.SprintInput(canSprint);

            if (!Mathf.Approximately(_stamina.Current, _lastPublishedStamina))
            {
                PublishStamina();
            }

            bool pointerOverUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            bool leftMouseClicked = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
            bool rightMouseClicked = Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame;

            if (payload.PrimaryAction && !(pointerOverUi && leftMouseClicked))
            {
                CmdPrimaryAttack(transform.position, transform.rotation);
            }

            if (payload.SecondaryAction)
            {
                CmdSecondaryAttack(transform.position, transform.rotation);
            }

            if (payload.ThirdAction && !(pointerOverUi && rightMouseClicked))
            {
                CmdThirdAttack(transform.position);
            }
        }

        [Command]
        private void CmdPrimaryAttack(Vector3 clientPos, Quaternion clientRot)
        {
            if (IsDead) return;

            if (Vector3.Distance(transform.position, clientPos) <= 3.5f)
            {
                transform.rotation = clientRot;
            }

            if (_combat.TryCleave(transform, _playerIndex, Time.time, out var pos, out var rot))
            {
                RpcOnAbilityCast(_playerIndex, pos, rot, MeleeCombat.CleaveAbilityId);
            }
        }

        [Command]
        private void CmdSecondaryAttack(Vector3 clientPos, Quaternion clientRot)
        {
            if (IsDead || _projectilePrefab == null || Time.time < _lastProjectileTime + _projectileCooldown) return;
            _lastProjectileTime = Time.time;

            Quaternion spawnRot = Vector3.Distance(transform.position, clientPos) <= 3.5f ? clientRot : transform.rotation;
            Vector3 spawnPos = transform.position + spawnRot * _projectileSpawnOffset;

            RpcSpawnProjectile(_playerIndex, spawnPos, spawnRot);
        }

        [Command]
        private void CmdThirdAttack(Vector3 clientPos)
        {
            if (IsDead) return;

            if (_combat.TryAoe(transform, _playerIndex, Time.time, out var pos, out var rot))
            {
                RpcOnAbilityCast(_playerIndex, pos, rot, MeleeCombat.AoeAbilityId);
            }
        }

        [ClientRpc]
        private void RpcOnAbilityCast(int playerIndex, Vector3 pos, Quaternion rot, int abilityId)
        {
            GameEvents.OnAbilityCast?.Invoke(playerIndex, pos, rot, abilityId);
        }

        [ClientRpc]
        private void RpcSpawnProjectile(int ownerIndex, Vector3 spawnPos, Quaternion spawnRot)
        {
            if (_projectilePrefab == null) return;

            var bullet = Instantiate(_projectilePrefab, spawnPos, spawnRot);
            if (bullet.TryGetComponent<LocalProjectile>(out var projectile))
            {
                // Only Server applies damage; clients run visual flight & impact VFX
                int damage = isServer ? _projectileDamage : 0;
                projectile.Initialize(transform, ownerIndex, damage, _projectileSpeed, _projectileLifetime);
            }
        }

        public void ApplyDamage(in DamageData data)
        {
            if (!isServer || IsDead || data.Amount <= 0) return;

            _health = Mathf.Max(0, _health - data.Amount);
            RpcOnPlayerDamaged(_playerIndex, data.Amount, data.HitPoint);

            if (_health <= 0)
            {
                RpcOnPlayerDied(_playerIndex, data.AttackerId);
            }
        }

        [Server]
        public bool ServerHeal(int amount)
        {
            if (!isServer || IsDead || amount <= 0 || _health >= _maxHealth) return false;
            int prev = _health;
            _health = Mathf.Min(_maxHealth, _health + amount);
            int healed = _health - prev;
            if (healed > 0)
            {
                RpcOnPlayerHealed(_playerIndex, healed, transform.position + Vector3.up * 1.8f);
                return true;
            }
            return false;
        }

        [ClientRpc]
        private void RpcOnPlayerHealed(int playerIndex, int amount, Vector3 worldPos)
        {
            UM_OnlineMatchManager.SpawnFloatingText($"+{amount} HP", worldPos, new Color(0.25f, 1.0f, 0.45f));
        }

        private void OnHealthChanged(int oldHp, int newHp)
        {
            GameEvents.OnPlayerHealthChanged?.Invoke(_playerIndex, newHp, _maxHealth);
        }

        [ClientRpc]
        private void RpcOnPlayerDamaged(int playerIndex, int amount, Vector3 hitPoint)
        {
            GameEvents.OnPlayerDamaged?.Invoke(playerIndex, amount, hitPoint);
        }

        [ClientRpc]
        private void RpcOnPlayerDied(int victimIndex, int killerIndex)
        {
            GameEvents.OnPlayerDied?.Invoke(victimIndex, killerIndex);
            ZeroInputs();
            if (_controller != null) _controller.enabled = false;
        }

        [Server]
        public void ServerResetForRound(Vector3 position, Quaternion rotation)
        {
            _health = _maxHealth;
            _stamina.Reset();
            _combat.Reset();
            _lastProjectileTime = -99f;

            ApplyTransformReset(position, rotation);
            RpcResetForRound(position, rotation);
        }

        [ClientRpc]
        private void RpcResetForRound(Vector3 position, Quaternion rotation)
        {
            _stamina.Reset();
            _combat.Reset();
            _lastProjectileTime = -99f;

            ZeroInputs();
            ApplyTransformReset(position, rotation);

            if (isLocalPlayer && _controller != null)
            {
                _controller.enabled = true;
                if (_playerInput != null) _playerInput.enabled = Application.isFocused;
            }

            GameEvents.OnPlayerHealthChanged?.Invoke(_playerIndex, _health, _maxHealth);
            PublishStamina();
        }

        [ClientRpc]
        public void RpcSyncMatchState(string stateName, float countdown)
        {
            UM_OnlineMatchManager.ReceiveClientMatchState(stateName, countdown);
        }

        [ClientRpc]
        public void RpcSyncScore(int playerIndex, int wins)
        {
            UM_OnlineMatchManager.ReceiveClientScore(playerIndex, wins);
        }

        [ClientRpc]
        public void RpcSyncClearWins()
        {
            UM_OnlineMatchManager.ReceiveClientClearWins();
        }

        [ClientRpc]
        public void RpcSyncRoundWon(int winnerIndex)
        {
            UM_OnlineMatchManager.ReceiveClientRoundWon(winnerIndex);
        }

        [ClientRpc]
        public void RpcSyncMatchWon(int winnerIndex)
        {
            UM_OnlineMatchManager.ReceiveClientMatchWon(winnerIndex);
        }

        [ClientRpc]
        public void RpcSyncNotification(string message)
        {
            GameEvents.OnSystemNotification?.Invoke(message);
        }

        private void ApplyTransformReset(Vector3 position, Quaternion rotation)
        {
            if (_characterController != null) _characterController.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            Physics.SyncTransforms();
            if (_characterController != null) _characterController.enabled = true;
        }

        private void ZeroInputs()
        {
            if (_starterInputs == null) return;
            _starterInputs.MoveInput(Vector2.zero);
            _starterInputs.LookInput(Vector2.zero);
            _starterInputs.SprintInput(false);
            _starterInputs.JumpInput(false);
        }

        private void PublishStamina()
        {
            _lastPublishedStamina = _stamina.Current;
            GameEvents.OnPlayerStaminaChanged?.Invoke(_playerIndex, _stamina.Current, _stamina.Max);
        }
    }
}
