using UnityEngine;
using Laboratory.Core;
using Laboratory.Entities;
using Laboratory.Events;

namespace Laboratory.Gameplay
{
    public enum ArenaPickupType
    {
        Heal = 0,
        Fury = 1,
        Surge = 2
    }

    /// <summary>
    /// Collectible arena power-up orb that incentivizes map control and creates comeback moments.
    /// Implements IPickupTarget so AIInputDriver can seek orbs without coupling to Gameplay.
    /// </summary>
    public class ArenaPickup : MonoBehaviour, IPickupTarget
    {
        private ArenaPickupType _type;
        private bool _consumed;
        private Vector3 _basePos;
        private float _bobSeed;
        private Transform _visualCore;
        private Material _mat;

        public Vector3 Position => transform.position;
        public bool IsHealing => _type == ArenaPickupType.Heal;
        public bool IsAvailable => !_consumed && gameObject.activeInHierarchy;

        public void Initialize(ArenaPickupType type, Vector3 worldPos)
        {
            _type = type;
            _consumed = false;
            _basePos = worldPos;
            _bobSeed = Random.Range(0f, Mathf.PI * 2f);
            transform.position = worldPos;

            BuildVisuals();
        }

        private void BuildVisuals()
        {
            Color color = _type switch
            {
                ArenaPickupType.Heal => ArenaPalette.EmeraldHeal,
                ArenaPickupType.Fury => ArenaPalette.GoldAccent,
                _ => ArenaPalette.ArcaneCyan
            };

            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _mat = new Material(shader);
            _mat.color = color;
            _mat.EnableKeyword("_EMISSION");
            _mat.SetColor("_EmissionColor", color * 2.2f);

            // Rotating diamond core
            GameObject core = GameObject.CreatePrimitive(PrimitiveType.Cube);
            core.name = "OrbCore";
            core.transform.SetParent(transform, false);
            core.transform.localScale = Vector3.one * 0.45f;
            core.transform.localRotation = Quaternion.Euler(45f, 0f, 45f);
            if (core.TryGetComponent<Collider>(out var coreCol)) Destroy(coreCol);
            if (core.TryGetComponent<Renderer>(out var coreRend)) coreRend.sharedMaterial = _mat;
            _visualCore = core.transform;

            // Ground beacon ring
            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "GroundDisc";
            ring.transform.SetParent(transform, false);
            ring.transform.localPosition = new Vector3(0f, -0.78f, 0f);
            ring.transform.localScale = new Vector3(1.1f, 0.02f, 1.1f);
            if (ring.TryGetComponent<Collider>(out var discCol)) Destroy(discCol);
            if (ring.TryGetComponent<Renderer>(out var discRend)) discRend.sharedMaterial = _mat;

            // Trigger collider
            SphereCollider trigger = gameObject.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = 1.05f;
        }

        private void Update()
        {
            if (_consumed) return;

            float bob = Mathf.Sin(Time.time * 3.0f + _bobSeed) * 0.16f;
            transform.position = new Vector3(_basePos.x, _basePos.y + bob, _basePos.z);

            if (_visualCore != null)
            {
                _visualCore.Rotate(Vector3.up, 110f * Time.deltaTime, Space.World);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (_consumed) return;

            PlayerEntity player = other.GetComponentInParent<PlayerEntity>();
            if (player == null || !player.IsAlive) return;

            _consumed = true;
            ApplyToPlayer(player);
            Destroy(gameObject);
        }

        private void ApplyToPlayer(PlayerEntity player)
        {
            switch (_type)
            {
                case ArenaPickupType.Heal:
                    if (player.Health != null) player.Health.Heal(GameConstants.HealOrbAmount);
                    break;

                case ArenaPickupType.Fury:
                    player.ApplyFuryBuff(GameConstants.FuryDuration);
                    GameEvents.OnCombatCallout?.Invoke(
                        player.transform.position + Vector3.up * 2.1f,
                        "FURY! +35% DMG",
                        ArenaPalette.GoldAccent,
                        true);
                    break;

                case ArenaPickupType.Surge:
                    if (player.Combat != null) player.Combat.ResetCooldowns();
                    if (player.Stamina != null) player.Stamina.ResetStamina();
                    GameEvents.OnCombatCallout?.Invoke(
                        player.transform.position + Vector3.up * 2.1f,
                        "SURGE! READY",
                        ArenaPalette.ArcaneCyan,
                        true);
                    break;
            }

            player.TriggerScalePop(1.14f, 0.2f);
            GameEvents.OnPickupCollected?.Invoke(player.PlayerId, (int)_type, transform.position);
        }

        private void OnDestroy()
        {
            if (_mat != null) Destroy(_mat);
        }
    }
}
