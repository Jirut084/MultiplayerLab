using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Unity.Cinemachine;
using Laboratory.Core;
using Laboratory.Events;

namespace Laboratory.Gameplay
{
    /// <summary>
    /// Centralized Game Feel Manager:
    /// - Hit-Stop & KO Slow-Motion (safe Time.timeScale orchestration)
    /// - Cinemachine 3 Impulse Screenshake (auto-wires Listener on active CinemachineCamera)
    /// - URP Post-Processing (ACES Tonemapping, Bloom, Vignette, ColorAdjustments) & Scene Ambient Lighting
    /// </summary>
    public class GameFeelManager : MonoBehaviour
    {
        public static GameFeelManager Instance { get; private set; }

        [Header("Hit-Stop & Screenshake")]
        [SerializeField] private float lightHitStopDuration = 0.042f;
        [SerializeField] private float heavyHitStopDuration = 0.070f;
        [SerializeField] private float koSlowMoDuration = 0.42f;
        [SerializeField] private float koTimeScale = 0.26f;

        private CinemachineImpulseSource _impulseSource;
        private Coroutine _timeScaleCoroutine;
        private bool _isPaused;

        public bool IsPaused => _isPaused;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;

            SetupCinemachineImpulse();
            EnsureVisualAtmosphere();
        }

        private void SetupCinemachineImpulse()
        {
            _impulseSource = GetComponent<CinemachineImpulseSource>();
            if (_impulseSource == null)
            {
                _impulseSource = gameObject.AddComponent<CinemachineImpulseSource>();
            }

            _impulseSource.ImpulseDefinition = new CinemachineImpulseDefinition
            {
                ImpulseChannel = 1,
                ImpulseShape = CinemachineImpulseDefinition.ImpulseShapes.Bump,
                CustomImpulseShape = new AnimationCurve(),
                ImpulseDuration = 0.22f,
                ImpulseType = CinemachineImpulseDefinition.ImpulseTypes.Uniform,
                DissipationDistance = 100f,
                DissipationRate = 0.25f,
                PropagationSpeed = 343f
            };
            _impulseSource.DefaultVelocity = new Vector3(0.4f, -0.8f, 0.3f);

            foreach (var vcam in FindObjectsByType<CinemachineCamera>(FindObjectsSortMode.None))
            {
                if (vcam == null) continue;
                if (!vcam.TryGetComponent<CinemachineImpulseListener>(out var listener))
                {
                    listener = vcam.gameObject.AddComponent<CinemachineImpulseListener>();
                    listener.ApplyAfter = CinemachineCore.Stage.Noise;
                    listener.ChannelMask = 1;
                    listener.Gain = 1.0f;
                    listener.UseCameraSpace = true;
                    listener.Use2DDistance = false;
                }
                else
                {
                    if (listener.ChannelMask == 0) listener.ChannelMask = 1;
                    if (listener.Gain <= 0.01f) listener.Gain = 1.0f;
                }
            }
        }

        private void EnsureVisualAtmosphere()
        {
            // Enable post-processing on Main Camera
            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                var urpData = mainCam.GetUniversalAdditionalCameraData();
                if (urpData != null) urpData.renderPostProcessing = true;
            }

            // Configure clean Gradient Ambient + Warm Key Light if needed
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = ArenaPalette.AmbientSkyCool;
            RenderSettings.ambientEquatorColor = ArenaPalette.AmbientEquatorMid;
            RenderSettings.ambientGroundColor = ArenaPalette.AmbientGroundWarm;

            foreach (var light in FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (light != null && light.type == LightType.Directional)
                {
                    light.color = ArenaPalette.KeyLightWarm;
                    light.intensity = Mathf.Max(light.intensity, 1.15f);
                    light.shadows = LightShadows.Soft;
                    break;
                }
            }

            // Ensure a Global Post-Processing Volume exists and has Bloom + ACES + Vignette + ColorAdjustments
            Volume existingVol = FindFirstObjectByType<Volume>();
            if (existingVol == null)
            {
                var volGo = new GameObject("ArenaPostProcessVolume");
                existingVol = volGo.AddComponent<Volume>();
                existingVol.isGlobal = true;
                existingVol.priority = 10f;
            }

            VolumeProfile profile = existingVol.profile;
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                existingVol.profile = profile;
            }

            if (!profile.TryGet<Tonemapping>(out var tonemapping))
                tonemapping = profile.Add<Tonemapping>(true);
            tonemapping.active = true;
            tonemapping.mode.Override(TonemappingMode.ACES);

            if (!profile.TryGet<Bloom>(out var bloom))
                bloom = profile.Add<Bloom>(true);
            bloom.active = true;
            bloom.threshold.Override(1.0f);
            bloom.intensity.Override(0.36f);
            bloom.scatter.Override(0.58f);

            if (!profile.TryGet<Vignette>(out var vignette))
                vignette = profile.Add<Vignette>(true);
            vignette.active = true;
            vignette.intensity.Override(0.22f);
            vignette.smoothness.Override(0.32f);

            if (!profile.TryGet<ColorAdjustments>(out var colorAdj))
                colorAdj = profile.Add<ColorAdjustments>(true);
            colorAdj.active = true;
            colorAdj.saturation.Override(12f);
            colorAdj.contrast.Override(8f);
        }

        private void OnEnable()
        {
            GameEvents.OnPlayerDamaged += HandlePlayerDamaged;
            GameEvents.OnAbilityCast += HandleAbilityCast;
            GameEvents.OnPlayerDefeated += HandlePlayerDefeated;
            GameEvents.OnRoundStarted += HandleRoundStarted;
        }

        private void OnDisable()
        {
            GameEvents.OnPlayerDamaged -= HandlePlayerDamaged;
            GameEvents.OnAbilityCast -= HandleAbilityCast;
            GameEvents.OnPlayerDefeated -= HandlePlayerDefeated;
            GameEvents.OnRoundStarted -= HandleRoundStarted;

            if (_timeScaleCoroutine != null) StopCoroutine(_timeScaleCoroutine);
            if (!_isPaused) Time.timeScale = 1f;
        }

        private void OnDestroy()
        {
            Time.timeScale = 1f;
        }

        public void SetPaused(bool paused)
        {
            _isPaused = paused;
            if (_timeScaleCoroutine != null)
            {
                StopCoroutine(_timeScaleCoroutine);
                _timeScaleCoroutine = null;
            }
            Time.timeScale = paused ? 0f : 1f;
        }

        private void HandlePlayerDamaged(int playerId, float amount, Vector3 hitPoint)
        {
            bool isHeavy = amount >= 24f;
            TriggerShake(isHeavy ? 0.34f : 0.14f, hitPoint);
            TriggerTimeEffect(0.06f, isHeavy ? heavyHitStopDuration : lightHitStopDuration);
        }

        private void HandleAbilityCast(int playerId, Vector3 pos, Quaternion rot, int abilityId)
        {
            if (abilityId == 1) // AoE Burst
            {
                TriggerShake(0.45f, pos);
            }
        }

        private void HandlePlayerDefeated(int playerId)
        {
            TriggerShake(0.68f, transform.position);
            TriggerTimeEffect(koTimeScale, koSlowMoDuration);
        }

        private void HandleRoundStarted(int roundNumber)
        {
            if (!_isPaused)
            {
                if (_timeScaleCoroutine != null) StopCoroutine(_timeScaleCoroutine);
                _timeScaleCoroutine = null;
                Time.timeScale = 1f;
            }
        }

        public void TriggerShake(float strength, Vector3 position)
        {
            if (_impulseSource == null) return;
            Vector3 dir = new Vector3(Random.Range(-0.5f, 0.5f), -1f, Random.Range(-0.5f, 0.5f)).normalized;
            _impulseSource.GenerateImpulseAtPositionWithVelocity(position, dir * strength);
        }

        private void TriggerTimeEffect(float targetScale, float unscaledDuration)
        {
            if (_isPaused) return;
            if (_timeScaleCoroutine != null) StopCoroutine(_timeScaleCoroutine);
            _timeScaleCoroutine = StartCoroutine(TimeScaleRoutine(targetScale, unscaledDuration));
        }

        private IEnumerator TimeScaleRoutine(float targetScale, float unscaledDuration)
        {
            Time.timeScale = Mathf.Clamp(targetScale, 0.02f, 1f);
            float elapsed = 0f;
            while (elapsed < unscaledDuration)
            {
                if (_isPaused) yield break;
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
            if (!_isPaused) Time.timeScale = 1f;
            _timeScaleCoroutine = null;
        }
    }
}
