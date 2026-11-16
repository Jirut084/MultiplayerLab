using System.Collections.Generic;
using UnityEngine;
using Laboratory.Core;
using Laboratory.Events;

namespace Laboratory.Gameplay
{
    /// <summary>
    /// Procedural Web/PCM Audio Engine driven strictly by GameEvents.
    /// Synthesizes crisp, click-free 44.1kHz sound effects and an atmospheric arena synth pulse bed
    /// with zero external audio dependencies.
    /// </summary>
    public class AudioCueManager : MonoBehaviour
    {
        private const int SampleRate = 44100;
        private const string PrefSfxVol = "DG333_Lab01_SfxVol";
        private const string PrefMusicVol = "DG333_Lab01_MusicVol";

        public static AudioCueManager Instance { get; private set; }

        [Header("Volume Controls")]
        [Range(0f, 1f)] [SerializeField] private float sfxVolume = 0.85f;
        [Range(0f, 1f)] [SerializeField] private float musicVolume = 0.30f;

        private readonly List<AudioSource> _sfxPool = new List<AudioSource>();
        private AudioSource _musicSource;
        private int _poolCursor;
        private float _lastDamageSfxTime = -99f;

        private AudioClip _cleave1Clip;
        private AudioClip _cleave2Clip;
        private AudioClip _cleave3Clip;
        private AudioClip _aoeClip;
        private AudioClip _projectileCastClip;
        private AudioClip _projectileHitClip;
        private AudioClip _hitImpactClip;
        private AudioClip _dashClip;
        private AudioClip _dodgeClip;
        private AudioClip _pickupClip;
        private AudioClip _countdownBeepClip;
        private AudioClip _fightHornClip;
        private AudioClip _victoryStingClip;
        private AudioClip _uiClickClip;
        private AudioClip _arenaBedClip;

        public float SfxVolume
        {
            get => sfxVolume;
            set
            {
                sfxVolume = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(PrefSfxVol, sfxVolume);
            }
        }

        public float MusicVolume
        {
            get => musicVolume;
            set
            {
                musicVolume = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(PrefMusicVol, musicVolume);
                if (_musicSource != null) _musicSource.volume = musicVolume * 0.45f;
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;

            sfxVolume = PlayerPrefs.GetFloat(PrefSfxVol, sfxVolume);
            musicVolume = PlayerPrefs.GetFloat(PrefMusicVol, musicVolume);

            BuildAudioSources();
            SynthesizeClips();
            StartMusicBed();
        }

        private void BuildAudioSources()
        {
            for (int i = 0; i < 8; i++)
            {
                var src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0f;
                src.ignoreListenerPause = true;
                _sfxPool.Add(src);
            }

            _musicSource = gameObject.AddComponent<AudioSource>();
            _musicSource.playOnAwake = false;
            _musicSource.loop = true;
            _musicSource.spatialBlend = 0f;
            _musicSource.priority = 200;
            _musicSource.volume = musicVolume * 0.45f;
        }

        private void StartMusicBed()
        {
            if (_musicSource != null && _arenaBedClip != null)
            {
                _musicSource.clip = _arenaBedClip;
                _musicSource.Play();
            }
        }

        private void OnEnable()
        {
            GameEvents.OnCleaveComboCast += HandleCleaveComboCast;
            GameEvents.OnAbilityCast += HandleAbilityCast;
            GameEvents.OnPlayerDamaged += HandlePlayerDamaged;
            GameEvents.OnPlayerDodged += HandlePlayerDodged;
            GameEvents.OnPlayerDefeated += HandlePlayerDefeated;
            GameEvents.OnProjectileImpact += HandleProjectileImpact;
            GameEvents.OnPickupCollected += HandlePickupCollected;
            GameEvents.OnCountdownTick += HandleCountdownTick;
            GameEvents.OnRoundWon += HandleRoundWon;
            GameEvents.OnMatchWon += HandleMatchWon;
        }

        private void OnDisable()
        {
            GameEvents.OnCleaveComboCast -= HandleCleaveComboCast;
            GameEvents.OnAbilityCast -= HandleAbilityCast;
            GameEvents.OnPlayerDamaged -= HandlePlayerDamaged;
            GameEvents.OnPlayerDodged -= HandlePlayerDodged;
            GameEvents.OnPlayerDefeated -= HandlePlayerDefeated;
            GameEvents.OnProjectileImpact -= HandleProjectileImpact;
            GameEvents.OnPickupCollected -= HandlePickupCollected;
            GameEvents.OnCountdownTick -= HandleCountdownTick;
            GameEvents.OnRoundWon -= HandleRoundWon;
            GameEvents.OnMatchWon -= HandleMatchWon;
        }

        private void HandleCleaveComboCast(int playerId, int step, Vector3 pos, Quaternion rot)
        {
            AudioClip clip = step switch
            {
                0 => _cleave1Clip,
                1 => _cleave2Clip,
                _ => _cleave3Clip
            };
            PlaySfx(clip, 0.72f, Random.Range(0.95f, 1.07f), pos);
        }

        private void HandleAbilityCast(int playerId, Vector3 pos, Quaternion rot, int abilityId)
        {
            switch (abilityId)
            {
                case 1:
                    PlaySfx(_aoeClip, 0.90f, Random.Range(0.94f, 1.04f), pos);
                    break;
                case 2:
                    PlaySfx(_projectileCastClip, 0.65f, Random.Range(0.95f, 1.08f), pos);
                    break;
                case 3:
                    PlaySfx(_dashClip, 0.65f, Random.Range(0.96f, 1.08f), pos);
                    break;
            }
        }

        private void HandlePlayerDamaged(int playerId, float amount, Vector3 hitPoint)
        {
            if (Time.unscaledTime - _lastDamageSfxTime < 0.04f) return;
            _lastDamageSfxTime = Time.unscaledTime;

            float vol = amount >= 24f ? 0.95f : 0.72f;
            float pitch = amount >= 24f ? Random.Range(0.84f, 0.94f) : Random.Range(0.96f, 1.12f);
            PlaySfx(_hitImpactClip, vol, pitch, hitPoint);
        }

        private void HandlePlayerDodged(int playerId, Vector3 pos)
        {
            PlaySfx(_dodgeClip, 0.8f, Random.Range(0.98f, 1.08f), pos);
        }

        private void HandlePlayerDefeated(int playerId)
        {
            PlaySfx(_aoeClip, 0.85f, 0.72f, transform.position);
        }

        private void HandleProjectileImpact(Vector3 pos, bool hitEntity)
        {
            PlaySfx(_projectileHitClip, hitEntity ? 0.75f : 0.45f, Random.Range(0.92f, 1.1f), pos);
        }

        private void HandlePickupCollected(int playerId, int pickupType, Vector3 pos)
        {
            PlaySfx(_pickupClip, 0.82f, 1.0f + pickupType * 0.06f, pos);
        }

        private void HandleCountdownTick(string label)
        {
            if (string.IsNullOrEmpty(label)) return;
            if (label == "FIGHT!")
            {
                PlaySfx(_fightHornClip, 0.82f, 1.0f);
            }
            else if (label == "3" || label == "2" || label == "1")
            {
                float pitch = label == "1" ? 1.16f : (label == "2" ? 1.08f : 1.0f);
                PlaySfx(_countdownBeepClip, 0.65f, pitch);
            }
        }

        private void HandleRoundWon(int winnerId)
        {
            PlaySfx(_victoryStingClip, 0.78f, winnerId < 0 ? 0.82f : 1.0f);
        }

        private void HandleMatchWon(int winnerId)
        {
            PlaySfx(_victoryStingClip, 0.92f, 1.12f);
        }

        public void PlayUiClick()
        {
            PlaySfx(_uiClickClip, 0.55f, Random.Range(0.96f, 1.04f));
        }

        private void PlaySfx(AudioClip clip, float gain, float pitch, Vector3 worldPos = default)
        {
            if (clip == null || _sfxPool.Count == 0 || sfxVolume <= 0.001f) return;

            AudioSource src = _sfxPool[_poolCursor];
            _poolCursor = (_poolCursor + 1) % _sfxPool.Count;

            src.pitch = pitch;
            src.panStereo = worldPos != default
                ? Mathf.Clamp((worldPos.x - GameConstants.ArenaCenterX) / 14f, -0.45f, 0.45f)
                : 0f;
            src.PlayOneShot(clip, gain * sfxVolume);
        }

        private void SynthesizeClips()
        {
            _cleave1Clip = CreateWhooshClip("SFX_Cleave1", 0.17f, 440f, 150f, 0.55f);
            _cleave2Clip = CreateWhooshClip("SFX_Cleave2", 0.18f, 520f, 180f, 0.60f);
            _cleave3Clip = CreateWhooshClip("SFX_Cleave3", 0.28f, 360f, 85f, 0.75f);
            _aoeClip = CreateExplosionClip("SFX_AoEBurst", 0.55f);
            _projectileCastClip = CreateChimeClip("SFX_ProjCast", 0.16f, 580f, 1160f, 0.45f);
            _projectileHitClip = CreateImpactClip("SFX_ProjHit", 0.14f, 240f, 0.55f);
            _hitImpactClip = CreateImpactClip("SFX_MeleeHit", 0.16f, 165f, 0.82f);
            _dashClip = CreateWhooshClip("SFX_Dash", 0.15f, 700f, 260f, 0.45f);
            _dodgeClip = CreateChimeClip("SFX_Dodge", 0.22f, 880f, 1480f, 0.6f);
            _pickupClip = CreateTriadClip("SFX_Pickup", new[] { 659.25f, 880f, 1174.66f }, 0.08f, 0.55f);
            _countdownBeepClip = CreateToneClip("SFX_Beep", 0.12f, 523.25f, 0.55f);
            _fightHornClip = CreateTriadClip("SFX_Fight", new[] { 523.25f, 659.25f, 783.99f }, 0.10f, 0.65f);
            _victoryStingClip = CreateTriadClip("SFX_Victory", new[] { 523.25f, 659.25f, 783.99f, 1046.50f }, 0.11f, 0.68f);
            _uiClickClip = CreateClickClip("SFX_UiClick", 0.028f);
            _arenaBedClip = CreateArenaPulseLoop("BGM_ArenaPulse", 4.0f);
        }

        private static AudioClip CreateWhooshClip(string name, float duration, float startFreq, float endFreq, float gain)
        {
            int count = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[count];
            float phase = 0f;
            float lp = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)count;
                float env = Mathf.Sin(t * Mathf.PI);
                float freq = Mathf.Lerp(startFreq, endFreq, t);
                phase += 2f * Mathf.PI * freq / SampleRate;

                float noise = Random.Range(-1f, 1f);
                lp = Mathf.Lerp(lp, noise, 0.22f * (1f - t * 0.6f));
                float sample = (lp * 0.65f + Mathf.Sin(phase) * 0.35f) * env * gain;
                data[i] = Mathf.Clamp(sample, -1f, 1f);
            }

            ApplyEdgeFade(data, 0.005f);
            return BuildClip(name, data);
        }

        private static AudioClip CreateImpactClip(string name, float duration, float baseFreq, float gain)
        {
            int count = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[count];
            float phase = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)count;
                float env = Mathf.Exp(-t * 11f);
                float freq = Mathf.Lerp(baseFreq, 48f, Mathf.Sqrt(t));
                phase += 2f * Mathf.PI * freq / SampleRate;

                float punch = Mathf.Sin(phase);
                float crack = Random.Range(-1f, 1f) * Mathf.Exp(-t * 28f) * 0.55f;
                data[i] = Mathf.Clamp((punch + crack) * env * gain, -1f, 1f);
            }

            ApplyEdgeFade(data, 0.003f);
            return BuildClip(name, data);
        }

        private static AudioClip CreateExplosionClip(string name, float duration)
        {
            int count = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[count];
            float phase = 0f;
            float lp = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)count;
                float env = Mathf.Exp(-t * 5.2f);
                float freq = Mathf.Lerp(155f, 36f, t);
                phase += 2f * Mathf.PI * freq / SampleRate;

                lp = Mathf.Lerp(lp, Random.Range(-1f, 1f), 0.14f);
                float sub = Mathf.Sin(phase) * 0.7f;
                float shimmer = Mathf.Sin(phase * 4.5f) * Mathf.Exp(-t * 9f) * 0.22f;
                data[i] = Mathf.Clamp((sub + lp * 0.6f + shimmer) * env * 0.9f, -1f, 1f);
            }

            ApplyEdgeFade(data, 0.004f);
            return BuildClip(name, data);
        }

        private static AudioClip CreateChimeClip(string name, float duration, float startFreq, float endFreq, float gain)
        {
            int count = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[count];
            float phase = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)count;
                float env = Mathf.Exp(-t * 6.5f);
                float freq = Mathf.Lerp(startFreq, endFreq, Ease.OutCubic(t));
                phase += 2f * Mathf.PI * freq / SampleRate;
                float s = (Mathf.Sin(phase) * 0.7f + Mathf.Sin(phase * 2.0f) * 0.3f) * env * gain;
                data[i] = Mathf.Clamp(s, -1f, 1f);
            }

            ApplyEdgeFade(data, 0.005f);
            return BuildClip(name, data);
        }

        private static AudioClip CreateToneClip(string name, float duration, float freq, float gain)
        {
            int count = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)count;
                float env = Mathf.Exp(-t * 6f);
                float s = Mathf.Sin(2f * Mathf.PI * freq * (i / (float)SampleRate));
                data[i] = Mathf.Clamp(s * env * gain, -1f, 1f);
            }
            ApplyEdgeFade(data, 0.005f);
            return BuildClip(name, data);
        }

        private static AudioClip CreateTriadClip(string name, float[] freqs, float noteStep, float gain)
        {
            float totalDuration = freqs.Length * noteStep + 0.16f;
            int count = Mathf.CeilToInt(SampleRate * totalDuration);
            float[] data = new float[count];

            for (int n = 0; n < freqs.Length; n++)
            {
                int startIdx = Mathf.RoundToInt(n * noteStep * SampleRate);
                int noteSamples = Mathf.RoundToInt(0.20f * SampleRate);
                float f = freqs[n];

                for (int j = 0; j < noteSamples && startIdx + j < count; j++)
                {
                    float t = j / (float)noteSamples;
                    float env = Mathf.Sin(Mathf.Min(t * 8f, 1f) * Mathf.PI * 0.5f) * Mathf.Exp(-t * 4.5f);
                    float timeSec = j / (float)SampleRate;
                    float wave = Mathf.Sin(2f * Mathf.PI * f * timeSec) * 0.75f
                               + Mathf.Sin(2f * Mathf.PI * f * 2f * timeSec) * 0.25f;
                    data[startIdx + j] = Mathf.Clamp(data[startIdx + j] + wave * env * gain, -1f, 1f);
                }
            }

            ApplyEdgeFade(data, 0.005f);
            return BuildClip(name, data);
        }

        private static AudioClip CreateClickClip(string name, float duration)
        {
            int count = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[count];
            float lp = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)count;
                float env = Mathf.Exp(-t * 18f);
                lp = Mathf.Lerp(lp, Random.Range(-1f, 1f), 0.35f);
                float ping = Mathf.Sin(2f * Mathf.PI * 1100f * (i / (float)SampleRate)) * 0.4f;
                data[i] = Mathf.Clamp((lp * 0.6f + ping) * env * 0.5f, -1f, 1f);
            }
            ApplyEdgeFade(data, 0.003f);
            return BuildClip(name, data);
        }

        private static AudioClip CreateArenaPulseLoop(string name, float duration)
        {
            int count = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[count];
            float[] bassNotes = { 73.42f, 73.42f, 87.31f, 65.41f }; // D2, D2, F2, C2

            for (int i = 0; i < count; i++)
            {
                float timeSec = i / (float)SampleRate;
                float beatPos = (timeSec % 0.5f) / 0.5f;
                float beatEnv = 0.35f + 0.65f * Mathf.Exp(-beatPos * 4.0f);

                int bar = Mathf.Min(bassNotes.Length - 1, Mathf.FloorToInt(timeSec / 1.0f) % bassNotes.Length);
                float root = bassNotes[bar];

                float sub = Mathf.Sin(2f * Mathf.PI * root * timeSec);
                float fifth = Mathf.Sin(2f * Mathf.PI * (root * 1.5f) * timeSec) * 0.35f;
                float pad = Mathf.Sin(2f * Mathf.PI * (root * 2.0f) * timeSec) * 0.20f;

                data[i] = Mathf.Clamp((sub * 0.55f + fifth + pad) * beatEnv * 0.25f, -1f, 1f);
            }

            ApplyEdgeFade(data, 0.02f);
            return BuildClip(name, data);
        }

        private static void ApplyEdgeFade(float[] data, float fadeSeconds)
        {
            int fadeSamples = Mathf.Min(data.Length / 2, Mathf.CeilToInt(SampleRate * fadeSeconds));
            for (int i = 0; i < fadeSamples; i++)
            {
                float factor = i / (float)fadeSamples;
                data[i] *= factor;
                data[data.Length - 1 - i] *= factor;
            }
        }

        private static AudioClip BuildClip(string clipName, float[] samples)
        {
            AudioClip clip = AudioClip.Create(clipName, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
