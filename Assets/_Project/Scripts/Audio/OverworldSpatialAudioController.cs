using System;
using System.Collections.Generic;
using BeyondTheBlue.Combat;
using BeyondTheBlue.Gacha;
using BeyondTheBlue.UI;
using UnityEngine;

namespace BeyondTheBlue.Audio
{
    /// <summary>
    /// Spawns 4 lightweight 3D spatial looping ambient soundscapes at verified High-Blue Citadel landmarks
    /// (Astrolabe Fountain, Blossom Garden Waterfall & Wind-Chimes, Astral Observatory Orrery, and
    /// Meridian Gate Keystone) with smooth volume ducking whenever Combat or the Pull Ritual is active.
    /// </summary>
    public class OverworldSpatialAudioController : MonoBehaviour
    {
        private const int SampleRate = 32000;

        // Verified High-Blue Citadel landmark coordinates
        private static readonly Vector3 PosAstrolabeFountain = new Vector3(0f, -1.2f, -34f);
        private static readonly Vector3 PosBlossomWaterfall = new Vector3(-43f, -2.4f, -34f);
        private static readonly Vector3 PosObservatoryOrrery = new Vector3(43f, -0.5f, -34f);
        private static readonly Vector3 PosMeridianKeystone = new Vector3(0f, 4.95f, 7.6f);

        public static OverworldSpatialAudioController Instance { get; private set; }

        [Header("3D Spatial Attenuation")]
        [SerializeField] private float minDistance = 4f;
        [SerializeField] private float maxDistance = 28f;
        [SerializeField] private float masterSpatialVolume = 1.0f;

        private struct SpatialEmitter
        {
            public GameObject Root;
            public AudioSource Source;
            public float BaseVolume;
            public bool IsKeystone;
        }

        private readonly List<SpatialEmitter> _emitters = new List<SpatialEmitter>(4);
        private readonly List<AudioClip> _ownedClips = new List<AudioClip>(4);

        private SkyHubController _hub;
        private CombatStateMachine _battle;
        private PullRitualDirector _ritual;
        private float _serviceLookupCooldown;
        private float _currentDuckFactor = 1f;
        private float _currentKeystoneDuckFactor = 1f;
        private bool _externalDuckRequested;
        private bool _initialized;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            EnsureInitialized();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;

            for (int i = 0; i < _emitters.Count; i++)
            {
                if (_emitters[i].Root != null)
                {
                    if (Application.isPlaying) Destroy(_emitters[i].Root);
                    else DestroyImmediate(_emitters[i].Root);
                }
            }
            _emitters.Clear();

            for (int i = 0; i < _ownedClips.Count; i++)
            {
                if (_ownedClips[i] != null)
                {
                    if (Application.isPlaying) Destroy(_ownedClips[i]);
                    else DestroyImmediate(_ownedClips[i]);
                }
            }
            _ownedClips.Clear();
        }

        public void SetExternalDuck(bool ducked)
        {
            _externalDuckRequested = ducked;
        }

        public void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;

            if (FindAnyObjectByType<AudioListener>() == null && Camera.main != null)
                Camera.main.gameObject.AddComponent<AudioListener>();

            CacheSceneServices();

            // 1. Astrolabe Fountain (0, -1.2, -34) — multi-band flowing water + sparkling droplet pops
            CreateLandmarkEmitter(
                "SpatialAudio_AstrolabeFountain",
                PosAstrolabeFountain,
                BuildAstrolabeFountainClip(),
                baseVolume: 0.44f,
                isKeystone: false);

            // 2. Blossom Garden Waterfall & Wind-Chimes (-43, -2.4, -34) — waterfall rush + pentatonic metal chimes
            CreateLandmarkEmitter(
                "SpatialAudio_BlossomGardenWaterfall",
                PosBlossomWaterfall,
                BuildBlossomWaterfallChimesClip(),
                baseVolume: 0.46f,
                isKeystone: false);

            // 3. Astral Observatory Orrery (43, -0.5, -34) — brass/crystal clockwork hum + high harmonic pings
            CreateLandmarkEmitter(
                "SpatialAudio_ObservatoryOrrery",
                PosObservatoryOrrery,
                BuildObservatoryOrreryClip(),
                baseVolume: 0.38f,
                isKeystone: false);

            // 4. Meridian Gate Keystone (0, 4.95, 7.6) — warm sacred D3 + A3 + F#4 choir pad drone
            CreateLandmarkEmitter(
                "SpatialAudio_MeridianKeystone",
                PosMeridianKeystone,
                BuildMeridianKeystoneDroneClip(),
                baseVolume: 0.40f,
                isKeystone: true);
        }

        private void Update()
        {
            if (!_initialized || _emitters.Count == 0) return;

            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) return;

            _serviceLookupCooldown -= dt;
            if (_serviceLookupCooldown <= 0f && (_hub == null || _battle == null || _ritual == null))
            {
                CacheSceneServices();
                _serviceLookupCooldown = 0.75f;
            }

            bool isCombatActive =
                (_hub != null && _hub.CurrentView == SkyHubView.InBattle)
                || (_battle != null && !_battle.IsInHubMode
                    && _battle.CurrentState != BattleState.Init
                    && _battle.CurrentState != BattleState.Victory
                    && _battle.CurrentState != BattleState.Defeat);

            bool isPullActive =
                (_hub != null && _hub.CurrentView == SkyHubView.PullRitual)
                || (_ritual != null && _ritual.IsPlaying);

            float targetGeneralDuck = (isCombatActive || isPullActive || _externalDuckRequested) ? 0.22f : 1.0f;
            float targetKeystoneDuck = isPullActive
                ? 0.06f
                : ((isCombatActive || _externalDuckRequested) ? 0.12f : 1.0f);

            float fadeSpeed = (targetKeystoneDuck < _currentKeystoneDuckFactor) ? 3.2f : 1.35f;
            _currentDuckFactor = Mathf.MoveTowards(_currentDuckFactor, targetGeneralDuck, dt * fadeSpeed);
            _currentKeystoneDuckFactor = Mathf.MoveTowards(_currentKeystoneDuckFactor, targetKeystoneDuck, dt * fadeSpeed);

            for (int i = 0; i < _emitters.Count; i++)
            {
                SpatialEmitter em = _emitters[i];
                if (em.Source == null) continue;
                float duck = em.IsKeystone ? _currentKeystoneDuckFactor : _currentDuckFactor;
                em.Source.volume = Mathf.Clamp01(em.BaseVolume * masterSpatialVolume * duck);
            }
        }

        private void CacheSceneServices()
        {
            if (_hub == null) _hub = FindAnyObjectByType<SkyHubController>();
            if (_battle == null) _battle = FindAnyObjectByType<CombatStateMachine>();
            if (_ritual == null) _ritual = FindAnyObjectByType<PullRitualDirector>();
        }

        private void CreateLandmarkEmitter(string emitterName, Vector3 worldPos, AudioClip clip, float baseVolume, bool isKeystone)
        {
            var go = new GameObject(emitterName);
            go.transform.SetParent(transform, false);
            go.transform.position = worldPos;

            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.loop = true;
            src.playOnAwake = false;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = minDistance;
            src.maxDistance = maxDistance;
            src.dopplerLevel = 0f;
            src.spread = 38f;
            src.volume = Mathf.Clamp01(baseVolume * masterSpatialVolume);

            if (Application.isPlaying && clip != null)
            {
                // Offset playback phase slightly per emitter so loops never align artificially
                src.time = Mathf.Repeat(_emitters.Count * 1.13f, Mathf.Max(0.1f, clip.length - 0.05f));
                src.Play();
            }

            _emitters.Add(new SpatialEmitter
            {
                Root = go,
                Source = src,
                BaseVolume = baseVolume,
                IsKeystone = isKeystone
            });
        }

        private AudioClip CreateLoopClip(string clipName, float durationSec, Func<float, float, float> sampleFn)
        {
            int len = Mathf.Max(512, Mathf.RoundToInt(durationSec * SampleRate));
            var data = new float[len];

            // Synthesize full buffer then crossfade the last 4% cleanly with the start for click-free looping
            int fadeLen = Mathf.Max(64, Mathf.RoundToInt(len * 0.04f));
            var raw = new float[len + fadeLen];
            for (int i = 0; i < raw.Length; i++)
            {
                float t = (float)i / SampleRate;
                float u = (float)(i % len) / len;
                raw[i] = sampleFn(t, u);
            }

            for (int i = 0; i < len; i++)
            {
                float sample = raw[i];
                if (i < fadeLen)
                {
                    float alpha = (float)i / fadeLen;
                    sample = raw[i] * alpha + raw[len + i] * (1f - alpha);
                }
                data[i] = Mathf.Clamp((float)Math.Tanh(sample), -0.96f, 0.96f);
            }

            var clip = AudioClip.Create(clipName, len, 1, SampleRate, false);
            clip.SetData(data, 0);
            _ownedClips.Add(clip);
            return clip;
        }

        private AudioClip BuildAstrolabeFountainClip()
        {
            // Multi-band flowing fountain water + crisp sparkling upward-chirp droplet pops
            var rng = new System.Random(1001);
            float lowLp = 0f;
            float midLp1 = 0f;
            float midLp2 = 0f;
            float hiLp = 0f;

            // Deterministic sparkling water droplet pop schedule across the 5.0s loop
            const int dropletCount = 22;
            var dropStart = new float[dropletCount];
            var dropBaseFreq = new float[dropletCount];
            var dropAmp = new float[dropletCount];
            for (int d = 0; d < dropletCount; d++)
            {
                dropStart[d] = (float)(rng.NextDouble() * 4.75);
                dropBaseFreq[d] = 860f + (float)(rng.NextDouble() * 980.0);
                dropAmp[d] = 0.06f + (float)(rng.NextDouble() * 0.08f);
            }

            return CreateLoopClip("AMB_3D_AstrolabeFountain", 5.0f, (t, u) =>
            {
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                float flowWave = 0.78f + 0.22f * Mathf.Sin(2f * Mathf.PI * u * 2f) + 0.10f * Mathf.Sin(2f * Mathf.PI * u * 5f);

                // Band 1: Warm basin water rumble
                lowLp += (n - lowLp) * 0.045f;
                // Band 2: Mid splashing stream band-pass
                midLp1 += (n - midLp1) * 0.22f;
                midLp2 += (midLp1 - midLp2) * 0.055f;
                float midSplash = (midLp1 - midLp2) * 1.15f;
                // Band 3: Crisp shimmering water spray
                hiLp += (n - hiLp) * 0.58f;
                float spray = (hiLp - midLp1) * 0.52f;

                float droplets = 0f;
                float loopT = Mathf.Repeat(t, 5.0f);
                for (int d = 0; d < dropletCount; d++)
                {
                    float dt = loopT - dropStart[d];
                    if (dt >= 0f && dt < 0.065f)
                    {
                        float chirpFreq = dropBaseFreq[d] * (1f + dt * 16.5f);
                        float env = Mathf.Sin(Mathf.PI * (dt / 0.065f)) * Mathf.Exp(-dt * 42f);
                        droplets += Mathf.Sin(2f * Mathf.PI * chirpFreq * dt) * env * dropAmp[d];
                    }
                }

                return (lowLp * 0.62f + midSplash * 0.54f + spray * 0.42f) * flowWave + droplets;
            });
        }

        private AudioClip BuildBlossomWaterfallChimesClip()
        {
            // Soft lush waterfall rush + airy pentatonic metallic garden wind-chimes
            var rng = new System.Random(1002);
            float fallLow = 0f;
            float fallMid = 0f;
            float fallMist = 0f;

            // Airy D-major pentatonic metallic wind-chimes swaying in the blossom breeze
            float[] chimeFreqs = { 587.33f, 659.25f, 739.99f, 880.00f, 1174.66f, 1318.51f, 880.00f, 1479.98f };
            float[] chimeTimes = { 0.35f, 0.92f, 1.85f, 2.28f, 3.15f, 3.62f, 4.45f, 5.10f };

            return CreateLoopClip("AMB_3D_BlossomWaterfallChimes", 6.0f, (t, u) =>
            {
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                float breeze = 0.72f + 0.28f * Mathf.Sin(2f * Mathf.PI * u);

                fallLow += (n - fallLow) * 0.032f;
                fallMid += (n - fallMid) * 0.14f;
                fallMist += (n - fallMist) * 0.34f;
                float waterfall = (fallLow * 0.85f + (fallMid - fallLow) * 0.62f + (fallMist - fallMid) * 0.28f) * (0.86f + 0.14f * breeze);

                float chimes = 0f;
                float loopT = Mathf.Repeat(t, 6.0f);
                for (int c = 0; c < chimeFreqs.Length; c++)
                {
                    float dt = loopT - chimeTimes[c];
                    if (dt < 0f) dt += 6.0f;
                    if (dt >= 0f && dt < 1.85f)
                    {
                        float env = Mathf.Min(1f, dt * 110f) * Mathf.Exp(-dt * 2.35f);
                        float f = chimeFreqs[c];
                        // Hollow cylindrical wind-chime fundamental + classic 2.756x metallic tube partial
                        float tone = Mathf.Sin(2f * Mathf.PI * f * dt) * 0.65f
                                   + Mathf.Sin(2f * Mathf.PI * (f * 2.756f) * dt) * 0.22f * Mathf.Exp(-dt * 4.5f);
                        chimes += tone * env * 0.095f;
                    }
                }

                return waterfall * 0.74f + chimes;
            });
        }

        private AudioClip BuildObservatoryOrreryClip()
        {
            // Celestial brass/crystal resonant clockwork hum + subtle escapement ticks + gentle high harmonic pings
            float[] pingFreqs = { 1318.51f, 1479.98f, 1975.53f, 2637.02f, 1760.00f }; // E6, F#6, B6, E7, A6
            float[] pingTimes = { 0.45f, 1.70f, 2.95f, 4.10f, 5.20f };

            return CreateLoopClip("AMB_3D_ObservatoryOrrery", 6.0f, (t, u) =>
            {
                // Phase-locked orbital brass resonance (integer cycles over 6.0s for seamless loop)
                float orbitMod = 0.78f + 0.22f * Mathf.Sin(2f * Mathf.PI * u * 2f);
                float clockworkHum = (Mathf.Sin(2f * Mathf.PI * 110.00f * t) * 0.28f
                                    + Mathf.Sin(2f * Mathf.PI * 165.00f * t) * 0.20f
                                    + Mathf.Sin(2f * Mathf.PI * 247.50f * t) * 0.12f
                                    + Mathf.Sin(2f * Mathf.PI * 330.00f * t) * 0.07f * (0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * u * 4f)))
                                    * orbitMod;

                // Soft precision brass escapement clockwork pulse every 0.5s
                float beatPhase = Mathf.Repeat(t, 0.5f);
                float tick = 0f;
                if (beatPhase < 0.025f)
                {
                    float tickEnv = Mathf.Exp(-beatPhase * 180f);
                    tick = (Mathf.Sin(2f * Mathf.PI * 1820f * beatPhase) * 0.55f
                          + Mathf.Sin(2f * Mathf.PI * 3140f * beatPhase) * 0.35f) * tickEnv * 0.11f;
                }

                // Gentle high crystal starlight harmonic pings
                float pings = 0f;
                float loopT = Mathf.Repeat(t, 6.0f);
                for (int p = 0; p < pingFreqs.Length; p++)
                {
                    float dt = loopT - pingTimes[p];
                    if (dt < 0f) dt += 6.0f;
                    if (dt >= 0f && dt < 1.6f)
                    {
                        float env = Mathf.Min(1f, dt * 140f) * Mathf.Exp(-dt * 2.8f);
                        pings += (Mathf.Sin(2f * Mathf.PI * pingFreqs[p] * dt)
                                + 0.28f * Mathf.Sin(2f * Mathf.PI * (pingFreqs[p] * 1.5f) * dt) * Mathf.Exp(-dt * 5f))
                                * env * 0.085f;
                    }
                }

                return clockworkHum * 0.72f + tick + pings;
            });
        }

        private AudioClip BuildMeridianKeystoneDroneClip()
        {
            // Warm sacred harmonic sanctuary drone (D3 + A3 + F#4 choir pad)
            // Frequencies gently snapped to 1/6Hz multiples so 6.0s loop is mathematically phase-continuous
            const float d3 = 146.8333f;  // 881 cycles / 6s
            const float a3 = 220.0000f;  // 1320 cycles / 6s
            const float d4 = 293.6667f;  // 1762 cycles / 6s
            const float fs4 = 370.0000f; // 2220 cycles / 6s
            const float a4 = 440.0000f;  // 2640 cycles / 6s
            const float d5 = 587.3333f;  // 3524 cycles / 6s

            return CreateLoopClip("AMB_3D_MeridianKeystone", 6.0f, (t, u) =>
            {
                float breathA = 0.76f + 0.24f * Mathf.Sin(2f * Mathf.PI * u);
                float breathB = 0.72f + 0.28f * Mathf.Sin(2f * Mathf.PI * u * 2f + 0.9f);
                float shimmerBreath = 0.60f + 0.40f * Mathf.Sin(2f * Mathf.PI * u * 3f + 1.8f);

                // Warm D3 + A3 + F#4 triad core with subtle dual-voice choral detune beating
                float choirCore =
                    (Mathf.Sin(2f * Mathf.PI * d3 * t) + 0.55f * Mathf.Sin(2f * Mathf.PI * (d3 + 0.3333f) * t)) * 0.22f * breathA
                  + (Mathf.Sin(2f * Mathf.PI * a3 * t) + 0.50f * Mathf.Sin(2f * Mathf.PI * (a3 - 0.3333f) * t)) * 0.17f * breathB
                  + (Mathf.Sin(2f * Mathf.PI * fs4 * t) + 0.45f * Mathf.Sin(2f * Mathf.PI * (fs4 + 0.5000f) * t)) * 0.11f * breathA;

                // Ethereal choir vowel formant halo
                float halo =
                    Mathf.Sin(2f * Mathf.PI * d4 * t) * 0.08f * breathB
                  + Mathf.Sin(2f * Mathf.PI * a4 * t) * 0.055f * shimmerBreath
                  + Mathf.Sin(2f * Mathf.PI * d5 * t) * 0.032f * shimmerBreath;

                return (choirCore + halo) * 0.85f;
            });
        }
    }
}
