using System;
using System.Collections.Generic;
using UnityEngine;

namespace BeyondTheBlue.Audio
{
    /// <summary>
    /// Milestone 1B: Procedural Layered Anime Combat Audio Service.
    /// Synthesizes warm filtered whooshes, resonant metallic Temper chimes, sub-bass impact crunches,
    /// crystalline Phase Veil shatter cascades, and Guard Break armor drops with zero external asset bloat.
    /// Respects MOVES.md's post-impact sound punch timing (0-45ms delay feel) and cleans up all clips on destroy.
    /// </summary>
    public class CombatAudioService : MonoBehaviour
    {
        private const int SampleRate = 44100;

        private AudioSource _sfxSource;
        private AudioSource _layerSource;
        private AudioSource _ambientSource;
        private readonly List<AudioClip> _clips = new List<AudioClip>();
        private float _baseAmbienceVol = 0.24f;
        private float _duckTimer;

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
        private AudioClip _clipPullReveal5Star;
        private AudioClip _clipVictoryFanfare;

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnDestroy()
        {
            foreach (AudioClip c in _clips)
                if (c != null) Destroy(c);
            _clips.Clear();
        }

        public void EnsureInitialized()
        {
            if (_sfxSource != null) return;

            // Ensure scene has an AudioListener (on Main Camera if missing)
            if (FindAnyObjectByType<AudioListener>() == null && Camera.main != null)
                Camera.main.gameObject.AddComponent<AudioListener>();

            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.playOnAwake = false;
            _sfxSource.spatialBlend = 0f;
            _sfxSource.volume = 0.72f;

            _layerSource = gameObject.AddComponent<AudioSource>();
            _layerSource.playOnAwake = false;
            _layerSource.spatialBlend = 0f;
            _layerSource.volume = 0.78f;

            // Track 4: Warm looping High-Blue Sky Sanctuary Breeze + Distant Pentatonic Wind-Chimes with automatic ducking!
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
            _clipPullReveal5Star = BuildPullReveal5Star();
            _clipVictoryFanfare = BuildVictoryFanfare();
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
        public void PlayPullReveal5Star() { DuckAmbience(2.00f); PlayLayer(_clipPullReveal5Star, 0.92f, 1.0f); }
        public void PlayVictoryFanfare() { DuckAmbience(2.20f); Play(_clipVictoryFanfare, 0.84f, 1.0f); }

        public void DuckAmbience(float durationSec)
        {
            _duckTimer = Mathf.Max(_duckTimer, durationSec);
        }

        private void Update()
        {
            if (_ambientSource == null) return;
            float targetVol = _baseAmbienceVol;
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

        private void Play(AudioClip clip, float vol, float pitch)
        {
            EnsureInitialized();
            if (clip == null || _sfxSource == null) return;
            _sfxSource.pitch = pitch;
            _sfxSource.PlayOneShot(clip, vol);
        }

        private void PlayLayer(AudioClip clip, float vol, float pitch)
        {
            EnsureInitialized();
            if (clip == null || _layerSource == null) return;
            _layerSource.pitch = pitch;
            _layerSource.PlayOneShot(clip, vol);
        }

        private static float SmoothRange(float edge0, float edge1, float x)
        {
            if (Mathf.Approximately(edge0, edge1)) return x >= edge1 ? 1f : 0f;
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private AudioClip CreateClip(string name, float durationSec, Func<float, float, float> sampleFn)
        {
            int len = Mathf.Max(256, Mathf.RoundToInt(durationSec * SampleRate));
            var data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                float u = (float)i / len;
                data[i] = Mathf.Clamp(sampleFn(t, u), -0.98f, 0.98f);
            }
            var clip = AudioClip.Create(name, len, 1, SampleRate, false);
            clip.SetData(data, 0);
            _clips.Add(clip);
            return clip;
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
            return CreateClip($"SFX_TemperT{tier}", 0.44f, (t, u) =>
            {
                float env = SmoothRange(0f, 0.02f, t) * Mathf.Exp(-t * 6.5f);
                float sub = Mathf.Sin(2f * Mathf.PI * (baseFreq * 0.25f) * t) * 0.35f;
                float h1 = Mathf.Sin(2f * Mathf.PI * baseFreq * t) * 0.42f;
                float h2 = Mathf.Sin(2f * Mathf.PI * (baseFreq * 1.498f) * t) * 0.34f;
                float h3 = Mathf.Sin(2f * Mathf.PI * (baseFreq * 2.0f) * t) * (tier >= 2 ? 0.30f : 0.16f);
                return (sub + h1 + h2 + h3) * env * 0.72f;
            });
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
            return CreateClip("SFX_VeilShatter", 0.68f, (t, u) =>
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
            });
        }

        private AudioClip BuildGuardBreak()
        {
            var rng = new System.Random(406);
            float lp = 0f;
            return CreateClip("SFX_GuardBreak", 0.65f, (t, u) =>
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
            });
        }

        private AudioClip BuildBurstCutIn()
        {
            return CreateClip("SFX_BurstCutIn", 0.75f, (t, u) =>
            {
                // Dramatic anime rising resonant swell -> triumphant harmonic peak
                float riseEnv = SmoothRange(0f, 0.42f, u) * Mathf.Exp(-Mathf.Max(0f, t - 0.32f) * 5.2f);
                float freq = Mathf.Lerp(220f, 587.33f, Mathf.Pow(u, 0.7f));
                float s1 = Mathf.Sin(2f * Mathf.PI * freq * t);
                float s2 = Mathf.Sin(2f * Mathf.PI * (freq * 1.5f) * t) * 0.55f;
                float s3 = Mathf.Sin(2f * Mathf.PI * (freq * 2.0f) * t) * 0.32f;
                return (float)Math.Tanh((s1 + s2 + s3) * riseEnv * 0.62f);
            });
        }

        private AudioClip BuildSupportChime()
        {
            return CreateClip("SFX_SupportChime", 0.48f, (t, u) =>
            {
                float env = SmoothRange(0f, 0.03f, t) * Mathf.Exp(-t * 5.5f);
                float a = Mathf.Sin(2f * Mathf.PI * 523.25f * t) * 0.40f;
                float b = Mathf.Sin(2f * Mathf.PI * 659.25f * t) * 0.35f;
                float c = Mathf.Sin(2f * Mathf.PI * 783.99f * t) * 0.30f;
                return (a + b + c) * env * 0.65f;
            });
        }

        private AudioClip BuildPullReveal5Star()
        {
            float[] notes = { 523.25f, 659.25f, 783.99f, 1046.50f, 1318.51f, 1567.98f };
            return CreateClip("SFX_PullReveal5Star", 1.35f, (t, u) =>
            {
                float sub = Mathf.Sin(2f * Mathf.PI * 130.81f * t) * Mathf.Exp(-t * 2.4f) * 0.45f;
                float chime = 0f;
                for (int i = 0; i < notes.Length; i++)
                {
                    float start = i * 0.055f;
                    if (t > start)
                    {
                        float dt = t - start;
                        chime += Mathf.Sin(2f * Mathf.PI * notes[i] * dt) * Mathf.Exp(-dt * (2.6f + i * 0.35f)) * 0.24f;
                    }
                }
                return (float)Math.Tanh((sub + chime) * 1.08f);
            });
        }

        private AudioClip BuildVictoryFanfare()
        {
            float[] notes = { 392.00f, 493.88f, 587.33f, 783.99f };
            return CreateClip("SFX_VictoryFanfare", 1.15f, (t, u) =>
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
                return (float)Math.Tanh(chord * 1.1f);
            });
        }
    }
}
