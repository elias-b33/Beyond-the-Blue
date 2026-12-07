using System;
using System.Collections.Generic;
using UnityEngine;

namespace BeyondTheBlue.Audio
{
    /// <summary>
    /// Procedural Layered Anime Combat, Foley & Gacha Ritual Audio Service.
    /// Uses a 6-voice round-robin 2D AudioSource pool so overlapping sword slashes, crunches,
    /// crystal shatters, footsteps, weapon foley, and UI clicks never clobber each other's pitch.
    /// Synthesizes all clips deterministically with an optional 4-tap synthetic hall reverb & octave shimmer delay.
    /// </summary>
    public class CombatAudioService : MonoBehaviour
    {
        private const int SampleRate = 44100;
        private const int SfxPoolSize = 6;

        public static CombatAudioService Instance { get; private set; }

        private AudioSource[] _sfxPool;
        private float[] _voiceFreeUntil;
        private int _poolCursor;
        private AudioSource _ambientSource;
        private readonly List<AudioClip> _clips = new List<AudioClip>();
        private float _baseAmbienceVol = 0.24f;
        private float _duckTimer;
        private float _vacuumTimer;

        private AudioClip _clipUiClick;
        private AudioClip _clipTemperT1;
        private AudioClip _clipTemperT2;
        private AudioClip _clipWhooshLight;
        private AudioClip _clipWhooshHeavy;
        private AudioClip _clipHitPhased;
        private AudioClip _clipHitSolid;
        private AudioClip _clipHitTemper;
        private AudioClip _clipVeilShatter;
        private AudioClip _clipGuardBreak;
        private AudioClip _clipBurstCutIn;
        private AudioClip _clipSupportChime;
        private AudioClip _clipPullCharge;
        private AudioClip _clipPullBreakthrough;
        private AudioClip _clipPullReveal5Star;
        private AudioClip _clipVictoryFanfare;

        // Overworld surface-aware footsteps & hero signature weapon foley
        private AudioClip _clipFootMarbleStep;
        private AudioClip _clipFootMarbleLand;
        private AudioClip _clipFootGrassStep;
        private AudioClip _clipFootGrassLand;
        private AudioClip _clipFoleyKael;
        private AudioClip _clipFoleyRen;
        private AudioClip _clipFoleyCaelum;
        private AudioClip _clipFoleyNyx;

        // Flagship Gatebreaker 5-Act VFX audio cues (vacuum drop-out, dry metallic cleave snap, +4f delayed sub-bass boom, debris/magma crackle)
        private AudioClip _clipGatebreakerCleaveClick;
        private AudioClip _clipGatebreakerSubBoom;
        private AudioClip _clipGatebreakerDebrisCrackle;

        private void Awake()
        {
            if (Instance == null) Instance = this;
            EnsureInitialized();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            foreach (AudioClip c in _clips)
                if (c != null) Destroy(c);
            _clips.Clear();
        }

        public void EnsureInitialized()
        {
            if (Instance == null) Instance = this;
            if (_sfxPool != null) return;

            // Ensure scene has an AudioListener (on Main Camera if missing)
            if (FindAnyObjectByType<AudioListener>() == null && Camera.main != null)
                Camera.main.gameObject.AddComponent<AudioListener>();

            // 6-voice round-robin 2D SFX pool for pitch-independent polyphony
            _sfxPool = new AudioSource[SfxPoolSize];
            _voiceFreeUntil = new float[SfxPoolSize];
            for (int i = 0; i < SfxPoolSize; i++)
            {
                AudioSource src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.loop = false;
                src.spatialBlend = 0f;
                src.volume = 0.78f;
                _sfxPool[i] = src;
                _voiceFreeUntil[i] = 0f;
            }

            // Warm looping High-Blue Sky Sanctuary Breeze + Distant Pentatonic Wind-Chimes with automatic ducking
            _ambientSource = gameObject.AddComponent<AudioSource>();
            _ambientSource.playOnAwake = false;
            _ambientSource.loop = true;
            _ambientSource.spatialBlend = 0f;
            _ambientSource.volume = _baseAmbienceVol;
            _ambientSource.clip = BuildSkySanctuaryAmbience();
            if (Application.isPlaying) _ambientSource.Play();

            _clipUiClick = BuildUiClick();
            _clipTemperT1 = BuildTemperChime(tier: 1);
            _clipTemperT2 = BuildTemperChime(tier: 2);
            _clipWhooshLight = BuildWhoosh(heavy: false);
            _clipWhooshHeavy = BuildWhoosh(heavy: true);
            _clipHitPhased = BuildPhasedDeflect();
            _clipHitSolid = BuildSolidImpact(heavy: false);
            _clipHitTemper = BuildSolidImpact(heavy: true);
            _clipVeilShatter = BuildVeilShatter();
            _clipGuardBreak = BuildGuardBreak();
            _clipBurstCutIn = BuildBurstCutIn();
            _clipSupportChime = BuildSupportChime();
            _clipPullCharge = BuildPullCharge();
            _clipPullBreakthrough = BuildPullBreakthrough();
            _clipPullReveal5Star = BuildPullReveal5Star();
            _clipVictoryFanfare = BuildVictoryFanfare();

            _clipFootMarbleStep = BuildMarbleFootstep(isLanding: false);
            _clipFootMarbleLand = BuildMarbleFootstep(isLanding: true);
            _clipFootGrassStep = BuildGrassFootstep(isLanding: false);
            _clipFootGrassLand = BuildGrassFootstep(isLanding: true);
            _clipFoleyKael = BuildWeaponFoleyKael();
            _clipFoleyRen = BuildWeaponFoleyRen();
            _clipFoleyCaelum = BuildWeaponFoleyCaelum();
            _clipFoleyNyx = BuildWeaponFoleyNyx();
            _clipGatebreakerCleaveClick = BuildGatebreakerCleaveClick();
            _clipGatebreakerSubBoom = BuildGatebreakerSubBoom();
            _clipGatebreakerDebrisCrackle = BuildGatebreakerDebrisCrackle();

            // Ensure 3D Citadel landmark spatial audio emitters are active in Play Mode
            if (Application.isPlaying && FindAnyObjectByType<OverworldSpatialAudioController>() == null)
            {
                var spatialGo = new GameObject("Citadel_SpatialAudio");
                spatialGo.AddComponent<OverworldSpatialAudioController>();
            }
        }

        public void PlayUiClick() => Play(_clipUiClick, 0.35f, UnityEngine.Random.Range(0.96f, 1.05f));

        public void PlayTemperCharge(int tier)
        {
            if (tier <= 0) { PlayUiClick(); return; }
            Play(tier >= 2 ? _clipTemperT2 : _clipTemperT1, 0.72f, 1.0f);
        }

        public void PlaySlashWhoosh(bool heavy)
        {
            Play(heavy ? _clipWhooshHeavy : _clipWhooshLight, heavy ? 0.68f : 0.52f, UnityEngine.Random.Range(0.94f, 1.06f));
        }

        public void PlayHitImpact(int temperTier, bool isCrit, bool wasPhased)
        {
            if (wasPhased)
            {
                PlayLayer(_clipHitPhased, 0.65f, UnityEngine.Random.Range(0.95f, 1.06f));
                return;
            }
            bool heavy = temperTier >= 1 || isCrit;
            PlayLayer(heavy ? _clipHitTemper : _clipHitSolid, heavy ? 0.88f : 0.72f, UnityEngine.Random.Range(0.94f, 1.05f));
        }

        public void PlayVeilShatter() { DuckAmbience(0.85f); PlayLayer(_clipVeilShatter, 0.92f, 1.0f); }
        public void PlayGuardBreak() { DuckAmbience(1.10f); PlayLayer(_clipGuardBreak, 0.96f, 1.0f); }
        public void PlayBurstCutIn() { DuckAmbience(1.65f); Play(_clipBurstCutIn, 0.85f, 1.0f); }
        public void PlaySupportChime() => Play(_clipSupportChime, 0.62f, 1.0f);

        public void PlayPullCharge() => PlayPullCharge(isHighTier: false);

        public void PlayPullCharge(bool isHighTier)
        {
            DuckAmbience(1.75f);
            Play(_clipPullCharge, isHighTier ? 0.84f : 0.72f, isHighTier ? 1.04f : 0.98f);
        }

        public void PlayPullBreakthrough() => PlayPullBreakthrough(isFiveStar: true);

        public void PlayPullBreakthrough(bool isFiveStar)
        {
            DuckAmbience(2.10f);
            PlayLayer(_clipPullBreakthrough, isFiveStar ? 0.94f : 0.76f, isFiveStar ? 1.0f : 0.92f);
        }

        public void PlayPullReveal5Star() { DuckAmbience(2.40f); PlayLayer(_clipPullReveal5Star, 0.94f, 1.0f); }
        public void PlayVictoryFanfare() { DuckAmbience(2.20f); Play(_clipVictoryFanfare, 0.84f, 1.0f); }

        /// <summary>
        /// Surface-aware procedural footsteps (crisp resonant sunlit marble vs soft Blossom Garden grass + landing thud).
        /// </summary>
        public void PlayFootstep(bool isGrass, bool isSprinting, bool isLanding)
        {
            EnsureInitialized();
            AudioClip clip = isGrass
                ? (isLanding ? _clipFootGrassLand : _clipFootGrassStep)
                : (isLanding ? _clipFootMarbleLand : _clipFootMarbleStep);

            float vol = isLanding
                ? (isGrass ? 0.50f : 0.56f)
                : (isSprinting ? (isGrass ? 0.38f : 0.42f) : (isGrass ? 0.25f : 0.28f));

            float pitch = isLanding
                ? UnityEngine.Random.Range(0.88f, 0.96f)
                : (isSprinting ? UnityEngine.Random.Range(1.00f, 1.10f) : UnityEngine.Random.Range(0.92f, 1.04f));

            Play(clip, vol, pitch);
        }

        /// <summary>
        /// Hero-signature weapon foley: Kael steel+ember, Ren katana shing+gale, Caelum liquid glass bell, Nyx astral star-chime.
        /// </summary>
        public void PlayWeaponFoley(string characterId, bool heavy)
        {
            EnsureInitialized();
            string id = string.IsNullOrEmpty(characterId) ? string.Empty : characterId.ToLowerInvariant();

            AudioClip clip;
            if (id.Contains("ren") || id.Contains("vance"))
                clip = _clipFoleyRen;
            else if (id.Contains("caelum") || id.Contains("orin"))
                clip = _clipFoleyCaelum;
            else if (id.Contains("nyx") || id.Contains("valen"))
                clip = _clipFoleyNyx;
            else
                clip = _clipFoleyKael;

            float vol = heavy ? 0.68f : 0.48f;
            float pitch = heavy
                ? UnityEngine.Random.Range(0.90f, 0.96f)
                : UnityEngine.Random.Range(0.98f, 1.06f);
            Play(clip, vol, pitch);
        }

        public void DuckAmbience(float durationSec)
        {
            _duckTimer = Mathf.Max(_duckTimer, durationSec);
        }

        /// <summary>
        /// Pro-gacha -28 dB pre-impact audio vacuum drop-out (f84-f95) so the +4f delayed sub-bass detonation hits like thunder!
        /// </summary>
        public void TriggerAudioVacuum(float durationSec = 0.18f)
        {
            _vacuumTimer = Mathf.Max(_vacuumTimer, durationSec);
            _duckTimer = Mathf.Max(_duckTimer, durationSec + 0.65f);
            if (_ambientSource != null)
                _ambientSource.volume = _baseAmbienceVol * 0.03f;
        }

        public void PlayGatebreakerCleaveClick()
        {
            EnsureInitialized();
            PlayLayer(_clipGatebreakerCleaveClick, 0.92f, 1.0f);
        }

        public void PlayGatebreakerSubBoom()
        {
            EnsureInitialized();
            DuckAmbience(2.40f);
            PlayLayer(_clipGatebreakerSubBoom, 0.98f, 1.0f);
        }

        public void PlayGatebreakerDebrisCrackle()
        {
            EnsureInitialized();
            PlayLayer(_clipGatebreakerDebrisCrackle, 0.78f, UnityEngine.Random.Range(0.96f, 1.04f));
        }

        private void Update()
        {
            if (_ambientSource == null) return;
            float targetVol = _baseAmbienceVol;
            if (_vacuumTimer > 0f)
            {
                _vacuumTimer = Mathf.Max(0f, _vacuumTimer - Time.unscaledDeltaTime);
                targetVol = _baseAmbienceVol * 0.035f; // ~ -29 dB silence vacuum
                _ambientSource.volume = Mathf.MoveTowards(_ambientSource.volume, targetVol, Time.unscaledDeltaTime * 6.0f);
                return;
            }
            if (_duckTimer > 0f)
            {
                _duckTimer = Mathf.Max(0f, _duckTimer - Time.unscaledDeltaTime);
                targetVol = _baseAmbienceVol * 0.22f;
            }
            _ambientSource.volume = Mathf.MoveTowards(_ambientSource.volume, targetVol, Time.unscaledDeltaTime * 0.65f);
        }

        private AudioClip BuildSkySanctuaryAmbience()
        {
            // 6.0s seamless loop: silky high-altitude breeze + warm radiant fifth pad + occasional crystalline temple chime!
            var rng = new System.Random(777);
            float lp1 = 0f;
            float lp2 = 0f;
            float[] chimes = { 587.33f, 783.99f, 880.00f, 1174.66f }; // D5, G5, A5, D6 ethereal pentatonic
            return CreateClip("AMB_HighBlueSanctuary", 6.0f, (t, u) =>
            {
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                float swell = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * u);
                lp1 += (noise - lp1) * (0.015f + 0.018f * swell);
                lp2 += (lp1 - lp2) * 0.045f;
                float breeze = lp2 * 1.15f * swell;

                // Soft harmonic sanctuary chord hum (D3 + A3 + F#4)
                float pad = (Mathf.Sin(2f * Mathf.PI * 146.83f * t) * 0.14f
                           + Mathf.Sin(2f * Mathf.PI * 220.00f * t) * 0.10f
                           + Mathf.Sin(2f * Mathf.PI * 369.99f * t) * 0.05f) * (0.72f + 0.28f * Mathf.Sin(2f * Mathf.PI * u * 2f));

                float bell = 0f;
                for (int c = 0; c < chimes.Length; c++)
                {
                    float start = 0.6f + c * 1.35f;
                    if (t >= start)
                    {
                        float dt = t - start;
                        bell += Mathf.Sin(2f * Mathf.PI * chimes[c] * dt) * Mathf.Exp(-dt * 2.8f) * 0.065f;
                    }
                }
                // Crossfade envelope edges slightly for click-free seamless looping
                float loopEnv = Mathf.Min(1f, u * 24f) * Mathf.Min(1f, (1f - u) * 24f);
                return (breeze + pad + bell) * loopEnv * 0.68f;
            });
        }

        private void Play(AudioClip clip, float vol, float pitch) => PlayPooled(clip, vol, pitch);
        private void PlayLayer(AudioClip clip, float vol, float pitch) => PlayPooled(clip, vol, pitch);

        private void PlayPooled(AudioClip clip, float vol, float pitch)
        {
            EnsureInitialized();
            if (clip == null || _sfxPool == null || _sfxPool.Length == 0) return;

            float now = Time.unscaledTime;
            int chosen = -1;
            for (int offset = 0; offset < _sfxPool.Length; offset++)
            {
                int idx = (_poolCursor + offset) % _sfxPool.Length;
                AudioSource candidate = _sfxPool[idx];
                if (candidate != null && now >= _voiceFreeUntil[idx] && !candidate.isPlaying)
                {
                    chosen = idx;
                    break;
                }
            }

            if (chosen < 0)
                chosen = _poolCursor;

            _poolCursor = (chosen + 1) % _sfxPool.Length;
            AudioSource voice = _sfxPool[chosen];
            if (voice == null) return;

            float safePitch = Mathf.Clamp(pitch, 0.45f, 2.0f);
            voice.Stop();
            voice.clip = clip;
            voice.pitch = safePitch;
            voice.volume = Mathf.Clamp01(vol);
            voice.Play();
            _voiceFreeUntil[chosen] = now + (clip.length / safePitch);
        }

        private static float SmoothRange(float edge0, float edge1, float x)
        {
            if (Mathf.Approximately(edge0, edge1)) return x >= edge1 ? 1f : 0f;
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private AudioClip CreateClip(
            string name,
            float durationSec,
            Func<float, float, float> sampleFn,
            float reverbMix = 0f,
            float shimmerMix = 0f)
        {
            int len = Mathf.Max(256, Mathf.RoundToInt(durationSec * SampleRate));
            var dry = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                float u = (float)i / len;
                dry[i] = Mathf.Clamp(sampleFn(t, u), -1.25f, 1.25f);
            }

            float[] output = dry;
            if (reverbMix > 0.001f || shimmerMix > 0.001f)
            {
                output = ApplyHallReverbAndShimmer(dry, reverbMix, shimmerMix);
            }
            else
            {
                for (int i = 0; i < len; i++)
                    output[i] = Mathf.Clamp(output[i], -0.98f, 0.98f);
            }

            var clip = AudioClip.Create(name, len, 1, SampleRate, false);
            clip.SetData(output, 0);
            _clips.Add(clip);
            return clip;
        }

        /// <summary>
        /// 4-tap mutually-prime synthetic hall reverb with low-pass cathedral damping and octave-up shimmer delay.
        /// </summary>
        private static float[] ApplyHallReverbAndShimmer(float[] dry, float reverbMix, float shimmerMix)
        {
            int len = dry.Length;
            var wetBus = new float[len];
            var outBuf = new float[len];

            // Mutually-prime acoustic hall reflection tap delays (37ms, 71ms, 119ms, 187ms)
            int[] tapDelays =
            {
                Mathf.RoundToInt(0.037f * SampleRate),
                Mathf.RoundToInt(0.071f * SampleRate),
                Mathf.RoundToInt(0.119f * SampleRate),
                Mathf.RoundToInt(0.187f * SampleRate)
            };
            float[] tapGains = { 0.44f, 0.33f, 0.24f, 0.17f };

            int shimmerDelayA = Mathf.RoundToInt(0.095f * SampleRate);
            int shimmerDelayB = Mathf.RoundToInt(0.167f * SampleRate);
            int grainLen = Mathf.RoundToInt(0.085f * SampleRate);

            float dampLp = 0f;
            float shimmerLp = 0f;
            int tailFadeStart = Mathf.RoundToInt(len * 0.94f);

            for (int i = 0; i < len; i++)
            {
                float tapSum = 0f;
                for (int k = 0; k < tapDelays.Length; k++)
                {
                    int srcIdx = i - tapDelays[k];
                    if (srcIdx >= 0)
                        tapSum += (dry[srcIdx] + wetBus[srcIdx] * 0.36f) * tapGains[k];
                }

                // Warm hall air absorption low-pass filter
                dampLp += (tapSum - dampLp) * 0.28f;
                wetBus[i] = dampLp;

                // Octave-up crystalline shimmer (2x speed windowed grain read with dual offset taps)
                float shimmer = 0f;
                if (shimmerMix > 0.001f)
                {
                    if (i > shimmerDelayA)
                    {
                        int rel = i - shimmerDelayA;
                        int blockStart = (rel / grainLen) * grainLen;
                        int phase = rel - blockStart;
                        float win = Mathf.Sin(Mathf.PI * phase / grainLen);
                        int readIdx = blockStart + (phase * 2) % grainLen;
                        if (readIdx >= 0 && readIdx < len)
                            shimmer += dry[readIdx] * win * 0.65f;
                    }
                    if (i > shimmerDelayB)
                    {
                        int rel = i - shimmerDelayB;
                        int halfShift = grainLen / 2;
                        int blockStart = ((rel + halfShift) / grainLen) * grainLen;
                        int phase = (rel + halfShift) - blockStart;
                        float win = Mathf.Sin(Mathf.PI * phase / grainLen);
                        int readIdx = Mathf.Max(0, blockStart - halfShift) + (phase * 2) % grainLen;
                        if (readIdx >= 0 && readIdx < len)
                            shimmer += dry[readIdx] * win * 0.45f;
                    }
                    shimmerLp += (shimmer - shimmerLp) * 0.42f;
                }

                float combined = dry[i] + dampLp * reverbMix + shimmerLp * shimmerMix;
                if (i >= tailFadeStart)
                {
                    float fade = 1f - (float)(i - tailFadeStart) / Mathf.Max(1, len - tailFadeStart);
                    combined *= fade;
                }
                outBuf[i] = Mathf.Clamp((float)Math.Tanh(combined), -0.98f, 0.98f);
            }

            return outBuf;
        }

        private AudioClip BuildUiClick()
        {
            return CreateClip("SFX_UiClick", 0.055f, (t, u) =>
            {
                float env = Mathf.Exp(-t * 85f);
                float tone = Mathf.Sin(2f * Mathf.PI * (880f + 420f * (1f - u)) * t);
                return tone * env * 0.45f;
            });
        }

        private AudioClip BuildTemperChime(int tier)
        {
            float baseFreq = tier >= 2 ? 523.25f : 440f; // C5 vs A4 golden harmonic fifths
            return CreateClip($"SFX_TemperT{tier}", 0.56f, (t, u) =>
            {
                float env = SmoothRange(0f, 0.02f, t) * Mathf.Exp(-t * 6.5f);
                float sub = Mathf.Sin(2f * Mathf.PI * (baseFreq * 0.25f) * t) * 0.35f;
                float h1 = Mathf.Sin(2f * Mathf.PI * baseFreq * t) * 0.42f;
                float h2 = Mathf.Sin(2f * Mathf.PI * (baseFreq * 1.498f) * t) * 0.34f;
                float h3 = Mathf.Sin(2f * Mathf.PI * (baseFreq * 2.0f) * t) * (tier >= 2 ? 0.30f : 0.16f);
                return (sub + h1 + h2 + h3) * env * 0.72f;
            }, reverbMix: 0.24f, shimmerMix: tier >= 2 ? 0.14f : 0.05f);
        }

        private AudioClip BuildWhoosh(bool heavy)
        {
            var rng = new System.Random(heavy ? 102 : 101);
            float lp = 0f;
            float dur = heavy ? 0.26f : 0.17f;
            return CreateClip(heavy ? "SFX_WhooshHeavy" : "SFX_WhooshLight", dur, (t, u) =>
            {
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                // Swept low-pass filter simulates crisp polearm air cleave
                float cutoff = heavy ? Mathf.Lerp(0.05f, 0.28f, Mathf.Sin(u * Mathf.PI)) : Mathf.Lerp(0.12f, 0.42f, Mathf.Sin(u * Mathf.PI));
                lp += (noise - lp) * cutoff;
                float env = Mathf.Pow(Mathf.Sin(u * Mathf.PI), 1.3f);
                float whistle = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(heavy ? 320f : 560f, heavy ? 110f : 210f, u) * t) * 0.18f;
                return (lp * 1.35f + whistle) * env * 0.75f;
            });
        }

        private AudioClip BuildPhasedDeflect()
        {
            return CreateClip("SFX_HitPhased", 0.28f, (t, u) =>
            {
                // Hollow watery mist absorption tone
                float env = Mathf.Exp(-t * 11f);
                float f = Mathf.Lerp(540f, 240f, u);
                float w1 = Mathf.Sin(2f * Mathf.PI * f * t);
                float w2 = Mathf.Sin(2f * Mathf.PI * (f * 1.33f) * t) * 0.4f;
                return (w1 + w2) * env * 0.48f;
            });
        }

        private AudioClip BuildSolidImpact(bool heavy)
        {
            var rng = new System.Random(heavy ? 204 : 203);
            float lp = 0f;
            float dur = heavy ? 0.34f : 0.22f;
            return CreateClip(heavy ? "SFX_HitTemper" : "SFX_HitSolid", dur, (t, u) =>
            {
                // 1. Chest-thumping sub-bass pitch drop
                float subFreq = Mathf.Lerp(heavy ? 155f : 130f, 38f, Mathf.Pow(u, 0.45f));
                float sub = Mathf.Sin(2f * Mathf.PI * subFreq * t) * Mathf.Exp(-t * (heavy ? 11f : 16f));

                // 2. Filtered steel crunch transient
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * (heavy ? 0.38f : 0.46f);
                float crunch = lp * Mathf.Exp(-t * 28f) * 0.95f;

                // 3. Bright metallic blade ring harmonic
                float ring = Mathf.Sin(2f * Mathf.PI * (heavy ? 1180f : 920f) * t) * Mathf.Exp(-t * 18f) * (heavy ? 0.32f : 0.16f);

                // Soft-clip saturation for punchy game audio loudness
                float raw = (sub * (heavy ? 0.95f : 0.75f) + crunch + ring) * 1.15f;
                return (float)Math.Tanh(raw);
            });
        }

        private AudioClip BuildVeilShatter()
        {
            var rng = new System.Random(305);
            float[] crystalFreqs = { 1318f, 1760f, 2349f, 2793f, 3520f };
            return CreateClip("SFX_VeilShatter", 0.82f, (t, u) =>
            {
                // Deep shatter impact + sparkling cascading glass/crystal harmonics!
                float boom = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(140f, 42f, Mathf.Pow(u, 0.4f)) * t) * Mathf.Exp(-t * 8f) * 0.65f;
                float shimmer = 0f;
                for (int k = 0; k < crystalFreqs.Length; k++)
                {
                    float delay = k * 0.022f;
                    if (t > delay)
                    {
                        float dt = t - delay;
                        shimmer += Mathf.Sin(2f * Mathf.PI * crystalFreqs[k] * dt) * Mathf.Exp(-dt * (6.5f + k * 1.4f)) * 0.22f;
                    }
                }
                float crackle = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 16f) * 0.38f;
                return (float)Math.Tanh((boom + shimmer + crackle) * 1.1f);
            }, reverbMix: 0.28f, shimmerMix: 0.12f);
        }

        private AudioClip BuildGuardBreak()
        {
            var rng = new System.Random(406);
            float lp = 0f;
            return CreateClip("SFX_GuardBreak", 0.76f, (t, u) =>
            {
                // Heavy resonant armor-shatter sub-drop + heroic golden brass chord!
                float dropFreq = Mathf.Lerp(180f, 34f, Mathf.Pow(u, 0.35f));
                float sub = Mathf.Sin(2f * Mathf.PI * dropFreq * t) * Mathf.Exp(-t * 6.5f) * 0.95f;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * 0.32f;
                float crack = lp * Mathf.Exp(-t * 20f) * 0.85f;
                float brass = (Mathf.Sin(2f * Mathf.PI * 392f * t) + Mathf.Sin(2f * Mathf.PI * 587.33f * t) * 0.7f + Mathf.Sin(2f * Mathf.PI * 784f * t) * 0.45f)
                    * Mathf.Exp(-t * 5.2f) * 0.28f;
                return (float)Math.Tanh((sub + crack + brass) * 1.05f);
            }, reverbMix: 0.25f, shimmerMix: 0.08f);
        }

        private AudioClip BuildBurstCutIn()
        {
            return CreateClip("SFX_BurstCutIn", 0.90f, (t, u) =>
            {
                // Dramatic anime rising resonant swell -> triumphant harmonic peak
                float riseEnv = SmoothRange(0f, 0.42f, u) * Mathf.Exp(-Mathf.Max(0f, t - 0.32f) * 5.2f);
                float freq = Mathf.Lerp(220f, 587.33f, Mathf.Pow(u, 0.7f));
                float s1 = Mathf.Sin(2f * Mathf.PI * freq * t);
                float s2 = Mathf.Sin(2f * Mathf.PI * (freq * 1.5f) * t) * 0.55f;
                float s3 = Mathf.Sin(2f * Mathf.PI * (freq * 2.0f) * t) * 0.32f;
                return (float)Math.Tanh((s1 + s2 + s3) * riseEnv * 0.62f);
            }, reverbMix: 0.32f, shimmerMix: 0.16f);
        }

        private AudioClip BuildSupportChime()
        {
            return CreateClip("SFX_SupportChime", 0.68f, (t, u) =>
            {
                float env = SmoothRange(0f, 0.03f, t) * Mathf.Exp(-t * 5.5f);
                float a = Mathf.Sin(2f * Mathf.PI * 523.25f * t) * 0.40f;
                float b = Mathf.Sin(2f * Mathf.PI * 659.25f * t) * 0.35f;
                float c = Mathf.Sin(2f * Mathf.PI * 783.99f * t) * 0.30f;
                return (a + b + c) * env * 0.65f;
            }, reverbMix: 0.32f, shimmerMix: 0.14f);
        }

        private AudioClip BuildPullCharge()
        {
            // Ascending celestial gate charge with harp-like harmonic shimmer & 4-tap hall reverb
            float[] arp = { 293.66f, 440.00f, 554.37f, 659.25f, 880.00f, 1108.73f, 1318.51f };
            var rng = new System.Random(510);
            float airLp = 0f;
            return CreateClip("SFX_PullCharge", 1.65f, (t, u) =>
            {
                float swell = SmoothRange(0f, 0.72f, u) * SmoothRange(1.0f, 0.84f, u);
                float riseFreq = Mathf.Lerp(146.83f, 293.66f, Mathf.Pow(u, 1.35f));
                float pad = (Mathf.Sin(2f * Mathf.PI * riseFreq * t) * 0.32f
                           + Mathf.Sin(2f * Mathf.PI * (riseFreq * 1.5f) * t) * 0.22f
                           + Mathf.Sin(2f * Mathf.PI * (riseFreq * 2.0f) * t) * 0.14f) * swell;

                float chime = 0f;
                for (int i = 0; i < arp.Length; i++)
                {
                    float start = 0.08f + i * 0.14f;
                    if (t > start)
                    {
                        float dt = t - start;
                        float env = SmoothRange(0f, 0.015f, dt) * Mathf.Exp(-dt * 4.2f);
                        chime += (Mathf.Sin(2f * Mathf.PI * arp[i] * dt) + 0.35f * Mathf.Sin(2f * Mathf.PI * arp[i] * 2f * dt)) * env * 0.16f;
                    }
                }

                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                airLp += (noise - airLp) * Mathf.Lerp(0.03f, 0.18f, u);
                float windRise = airLp * swell * 0.26f;

                return (pad + chime + windRise) * 0.85f;
            }, reverbMix: 0.44f, shimmerMix: 0.24f);
        }

        private AudioClip BuildPullBreakthrough()
        {
            // Star-rift breakthrough crack + radiant golden harmonic bloom through hall reverb + octave shimmer
            var rng = new System.Random(511);
            float lp = 0f;
            float[] crystalBurst = { 1046.50f, 1318.51f, 1567.98f, 1975.53f, 2349.32f, 3135.96f };
            return CreateClip("SFX_PullBreakthrough", 1.55f, (t, u) =>
            {
                float subFreq = Mathf.Lerp(170f, 44f, Mathf.Pow(u, 0.35f));
                float sub = Mathf.Sin(2f * Mathf.PI * subFreq * t) * Mathf.Exp(-t * 4.2f) * 0.72f;

                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * 0.35f;
                float slashCrack = lp * Mathf.Exp(-t * 22f) * 0.62f;

                // Radiant golden chord bloom (C4 + G4 + D5 + E5)
                float bloomEnv = SmoothRange(0.01f, 0.07f, t) * Mathf.Exp(-t * 2.4f);
                float bloom = (Mathf.Sin(2f * Mathf.PI * 261.63f * t) * 0.26f
                             + Mathf.Sin(2f * Mathf.PI * 392.00f * t) * 0.24f
                             + Mathf.Sin(2f * Mathf.PI * 587.33f * t) * 0.20f
                             + Mathf.Sin(2f * Mathf.PI * 659.25f * t) * 0.16f) * bloomEnv;

                float sparkle = 0f;
                for (int i = 0; i < crystalBurst.Length; i++)
                {
                    float start = 0.02f + i * 0.032f;
                    if (t > start)
                    {
                        float dt = t - start;
                        sparkle += Mathf.Sin(2f * Mathf.PI * crystalBurst[i] * dt) * Mathf.Exp(-dt * (3.6f + i * 0.45f)) * 0.14f;
                    }
                }

                return (sub + slashCrack + bloom + sparkle) * 0.92f;
            }, reverbMix: 0.50f, shimmerMix: 0.32f);
        }

        private AudioClip BuildPullReveal5Star()
        {
            // Celestial HSR 5-star major-9th bell cascade + cathedral sub pedal + lush 4-tap hall reverb & shimmer!
            float[] notes = { 523.25f, 659.25f, 783.99f, 987.77f, 1174.66f, 1318.51f, 1567.98f, 2093.00f };
            return CreateClip("SFX_PullReveal5Star", 2.15f, (t, u) =>
            {
                float sub = (Mathf.Sin(2f * Mathf.PI * 130.81f * t) * 0.34f
                           + Mathf.Sin(2f * Mathf.PI * 196.00f * t) * 0.22f)
                           * SmoothRange(0f, 0.04f, t) * Mathf.Exp(-t * 1.75f);

                float chime = 0f;
                for (int i = 0; i < notes.Length; i++)
                {
                    float start = i * 0.052f;
                    if (t > start)
                    {
                        float dt = t - start;
                        float env = SmoothRange(0f, 0.012f, dt) * Mathf.Exp(-dt * (2.1f + i * 0.22f));
                        float fundamental = Mathf.Sin(2f * Mathf.PI * notes[i] * dt);
                        float bellOvertone = Mathf.Sin(2f * Mathf.PI * (notes[i] * 2.0f) * dt) * 0.30f
                                           + Mathf.Sin(2f * Mathf.PI * (notes[i] * 3.01f) * dt) * 0.12f * Mathf.Exp(-dt * 6f);
                        chime += (fundamental + bellOvertone) * env * 0.17f;
                    }
                }
                return (sub + chime) * 0.96f;
            }, reverbMix: 0.56f, shimmerMix: 0.38f);
        }

        private AudioClip BuildVictoryFanfare()
        {
            float[] notes = { 392.00f, 493.88f, 587.33f, 783.99f };
            return CreateClip("SFX_VictoryFanfare", 1.45f, (t, u) =>
            {
                float chord = 0f;
                for (int i = 0; i < notes.Length; i++)
                {
                    float start = i * 0.08f;
                    if (t > start)
                    {
                        float dt = t - start;
                        float env = SmoothRange(0f, 0.02f, dt) * Mathf.Exp(-dt * 2.2f);
                        chord += (Mathf.Sin(2f * Mathf.PI * notes[i] * dt) + 0.35f * Mathf.Sin(2f * Mathf.PI * notes[i] * 2f * dt)) * env * 0.26f;
                    }
                }
                return chord * 0.95f;
            }, reverbMix: 0.34f, shimmerMix: 0.14f);
        }

        private AudioClip BuildMarbleFootstep(bool isLanding)
        {
            var rng = new System.Random(isLanding ? 602 : 601);
            float lp = 0f;
            float hpPrev = 0f;
            float dur = isLanding ? 0.16f : 0.095f;
            return CreateClip(isLanding ? "SFX_FootMarbleLand" : "SFX_FootMarbleStep", dur, (t, u) =>
            {
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                // Band-shaped crisp stone tap transient
                lp += (noise - lp) * (isLanding ? 0.42f : 0.55f);
                float highClick = lp - hpPrev * 0.72f;
                hpPrev = lp;

                float tapEnv = Mathf.Exp(-t * (isLanding ? 48f : 72f));
                float stoneTap = highClick * tapEnv * (isLanding ? 0.95f : 0.78f);

                // Resonant sunlit marble hall tone
                float stoneRes = (Mathf.Sin(2f * Mathf.PI * 440f * t) * 0.22f
                                + Mathf.Sin(2f * Mathf.PI * 860f * t) * 0.14f) * Mathf.Exp(-t * 36f);

                // Deeper boot heel thud on landing
                float thud = isLanding
                    ? Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(145f, 52f, Mathf.Pow(u, 0.45f)) * t) * Mathf.Exp(-t * 20f) * 0.72f
                    : Mathf.Sin(2f * Mathf.PI * 165f * t) * Mathf.Exp(-t * 52f) * 0.24f;

                return (float)Math.Tanh((stoneTap + stoneRes + thud) * 1.08f);
            }, reverbMix: isLanding ? 0.18f : 0.12f, shimmerMix: 0f);
        }

        private AudioClip BuildGrassFootstep(bool isLanding)
        {
            var rng = new System.Random(isLanding ? 612 : 611);
            float lp1 = 0f;
            float lp2 = 0f;
            float dur = isLanding ? 0.19f : 0.125f;
            return CreateClip(isLanding ? "SFX_FootGrassLand" : "SFX_FootGrassStep", dur, (t, u) =>
            {
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                // Velvety mid-high grass & petal brush rustle
                lp1 += (noise - lp1) * 0.30f;
                lp2 += (lp1 - lp2) * 0.06f;
                float brush = (lp1 - lp2) * SmoothRange(0f, 0.012f, t) * Mathf.Exp(-t * (isLanding ? 18f : 26f)) * 1.25f;

                // Soft cushioned earth pat / landing thud
                float thudFreq = isLanding ? Mathf.Lerp(115f, 40f, Mathf.Pow(u, 0.5f)) : 96f;
                float thud = Mathf.Sin(2f * Mathf.PI * thudFreq * t) * Mathf.Exp(-t * (isLanding ? 18f : 34f)) * (isLanding ? 0.68f : 0.26f);

                return (float)Math.Tanh((brush + thud) * 0.95f);
            });
        }

        private AudioClip BuildWeaponFoleyKael()
        {
            // Kael: Heavy forged steel halberd ring + sizzling molten ember crackle
            var rng = new System.Random(701);
            float lp = 0f;
            return CreateClip("SFX_FoleyKael", 0.42f, (t, u) =>
            {
                float ringEnv = SmoothRange(0f, 0.012f, t) * Mathf.Exp(-t * 7.5f);
                float steel = (Mathf.Sin(2f * Mathf.PI * 620f * t) * 0.34f
                             + Mathf.Sin(2f * Mathf.PI * 1345f * t) * 0.26f
                             + Mathf.Sin(2f * Mathf.PI * 2180f * t) * 0.16f) * ringEnv;

                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (n - lp) * 0.24f;
                float thermalSwell = lp * Mathf.Pow(Mathf.Sin(u * Mathf.PI), 1.2f) * 0.38f;
                // Crisp molten spark crackle pops
                float sparkGate = rng.NextDouble() > 0.985 ? 1f : 0f;
                float emberCrackle = n * sparkGate * Mathf.Exp(-t * 4.5f) * 0.85f;

                return (steel + thermalSwell + emberCrackle) * 0.92f;
            }, reverbMix: 0.16f, shimmerMix: 0f);
        }

        private AudioClip BuildWeaponFoleyRen()
        {
            // Ren: Razor katana "shing" + crisp gale wind slice
            var rng = new System.Random(702);
            float lp = 0f;
            return CreateClip("SFX_FoleyRen", 0.36f, (t, u) =>
            {
                float shingEnv = SmoothRange(0f, 0.008f, t) * Mathf.Exp(-t * 10.5f);
                float sweep = Mathf.Lerp(1.08f, 0.96f, u);
                float katana = (Mathf.Sin(2f * Mathf.PI * 2380f * sweep * t) * 0.30f
                              + Mathf.Sin(2f * Mathf.PI * 3840f * sweep * t) * 0.24f
                              + Mathf.Sin(2f * Mathf.PI * 5180f * sweep * t) * 0.14f) * shingEnv;

                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                float cutoff = Mathf.Lerp(0.18f, 0.52f, Mathf.Sin(u * Mathf.PI));
                lp += (n - lp) * cutoff;
                float galeSlice = (n - lp * 0.45f) * Mathf.Pow(Mathf.Sin(u * Mathf.PI), 1.4f) * 0.44f;
                float whistle = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(920f, 380f, u) * t) * Mathf.Pow(Mathf.Sin(u * Mathf.PI), 1.6f) * 0.18f;

                return (katana + galeSlice + whistle) * 0.88f;
            }, reverbMix: 0.14f, shimmerMix: 0f);
        }

        private AudioClip BuildWeaponFoleyCaelum()
        {
            // Caelum: Liquid glass bell + silky hydro swoosh
            var rng = new System.Random(703);
            float lp = 0f;
            return CreateClip("SFX_FoleyCaelum", 0.46f, (t, u) =>
            {
                float bellEnv = SmoothRange(0f, 0.018f, t) * Mathf.Exp(-t * 6.2f);
                float vibrato = 1f + 0.008f * Mathf.Sin(2f * Mathf.PI * 14f * t);
                float glassBell = (Mathf.Sin(2f * Mathf.PI * 987.77f * vibrato * t) * 0.30f
                                 + Mathf.Sin(2f * Mathf.PI * 1479.98f * vibrato * t) * 0.24f
                                 + Mathf.Sin(2f * Mathf.PI * 2217.46f * t) * 0.14f) * bellEnv;

                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (n - lp) * Mathf.Lerp(0.08f, 0.26f, Mathf.Sin(u * Mathf.PI));
                float hydroSwoosh = lp * Mathf.Pow(Mathf.Sin(u * Mathf.PI), 1.15f) * 0.56f;
                float droplet = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(780f, 1620f, u) * t) * Mathf.Exp(-Mathf.Abs(t - 0.11f) * 42f) * 0.18f;

                return (glassBell + hydroSwoosh + droplet) * 0.88f;
            }, reverbMix: 0.26f, shimmerMix: 0.10f);
        }

        private AudioClip BuildWeaponFoleyNyx()
        {
            // Nyx: Crystalline star-chime + ethereal astral shimmer
            float[] starNotes = { 1174.66f, 1760.00f, 2349.32f, 3135.96f };
            return CreateClip("SFX_FoleyNyx", 0.58f, (t, u) =>
            {
                float chime = 0f;
                for (int i = 0; i < starNotes.Length; i++)
                {
                    float delay = i * 0.024f;
                    if (t > delay)
                    {
                        float dt = t - delay;
                        float env = SmoothRange(0f, 0.010f, dt) * Mathf.Exp(-dt * (5.2f + i * 0.8f));
                        chime += Mathf.Sin(2f * Mathf.PI * starNotes[i] * dt) * env * 0.22f;
                    }
                }
                float ethereal = (Mathf.Sin(2f * Mathf.PI * 587.33f * t) * 0.18f
                                + Mathf.Sin(2f * Mathf.PI * 880.00f * t) * 0.14f)
                                * SmoothRange(0f, 0.04f, t) * Mathf.Exp(-t * 4.5f);
                return (chime + ethereal) * 0.90f;
            }, reverbMix: 0.36f, shimmerMix: 0.24f);
        }

        private AudioClip BuildGatebreakerCleaveClick()
        {
            // Razor dry metallic halberd cleave transient at exact contact frame (f96) before the +4f sub-bass boom
            var rng = new System.Random(901);
            return CreateClip("SFX_GB_CleaveClick", 0.22f, (t, u) =>
            {
                float snapEnv = Mathf.Exp(-t * 36f);
                float ringEnv = SmoothRange(0f, 0.004f, t) * Mathf.Exp(-t * 16f);
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                float steel = (Mathf.Sin(2f * Mathf.PI * 2480f * t) * 0.36f
                             + Mathf.Sin(2f * Mathf.PI * 3920f * t) * 0.26f
                             + Mathf.Sin(2f * Mathf.PI * 5640f * t) * 0.16f) * ringEnv;
                float crack = n * snapEnv * 0.65f;
                return Mathf.Clamp(steel + crack, -1f, 1f) * 0.94f;
            }, reverbMix: 0.08f, shimmerMix: 0f);
        }

        private AudioClip BuildGatebreakerSubBoom()
        {
            // Massive +4f delayed sky-shatter detonation roar + 38Hz sub-bass drop + 2.2s harmonic ember tail!
            var rng = new System.Random(902);
            float lp = 0f;
            return CreateClip("SFX_GB_SubBoom", 2.35f, (t, u) =>
            {
                float punchEnv = SmoothRange(0f, 0.008f, t) * Mathf.Exp(-t * 2.15f);
                float subFreq = Mathf.Lerp(118f, 36f, Mathf.Pow(Mathf.Clamp01(t / 0.42f), 0.55f));
                float sub = Mathf.Sin(2f * Mathf.PI * subFreq * t) * punchEnv * 0.78f;

                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                float cut = Mathf.Lerp(0.45f, 0.045f, Mathf.Pow(u, 0.65f));
                lp += (n - lp) * cut;
                float roar = lp * SmoothRange(0f, 0.025f, t) * Mathf.Exp(-t * 1.65f) * 0.72f;

                float chimeEnv = SmoothRange(0.06f, 0.18f, t) * Mathf.Exp(-t * 1.25f);
                float emberHarmonic = (Mathf.Sin(2f * Mathf.PI * 293.66f * t) * 0.14f
                                     + Mathf.Sin(2f * Mathf.PI * 440.00f * t) * 0.11f
                                     + Mathf.Sin(2f * Mathf.PI * 880.00f * t) * 0.06f) * chimeEnv;
                return (float)Math.Tanh((sub + roar + emberHarmonic) * 1.35f) * 0.95f;
            }, reverbMix: 0.34f, shimmerMix: 0.14f);
        }

        private AudioClip BuildGatebreakerDebrisCrackle()
        {
            // Tinkling fractured marble slab impacts + sizzling magma crackle (f116-f165)
            var rng = new System.Random(903);
            float[] hitTimes = { 0.04f, 0.11f, 0.19f, 0.28f, 0.39f, 0.52f, 0.68f };
            float[] hitFreqs = { 620f, 890f, 480f, 1140f, 540f, 760f, 410f };
            return CreateClip("SFX_GB_DebrisCrackle", 1.15f, (t, u) =>
            {
                float stone = 0f;
                for (int i = 0; i < hitTimes.Length; i++)
                {
                    float dt = t - hitTimes[i];
                    if (dt > 0f && dt < 0.18f)
                    {
                        float env = Mathf.Exp(-dt * 28f);
                        float clink = Mathf.Sin(2f * Mathf.PI * hitFreqs[i] * dt) * 0.28f
                                    + Mathf.Sin(2f * Mathf.PI * hitFreqs[i] * 1.63f * dt) * 0.16f;
                        stone += clink * env;
                    }
                }
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                float sizzle = (Mathf.Abs(n) > 0.86f ? n : n * 0.18f) * SmoothRange(0f, 0.08f, t) * Mathf.Exp(-t * 2.4f) * 0.32f;
                return Mathf.Clamp(stone + sizzle, -1f, 1f) * 0.85f;
            }, reverbMix: 0.22f, shimmerMix: 0f);
        }
    }
}
