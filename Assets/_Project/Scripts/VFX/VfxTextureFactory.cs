using System;
using System.Collections.Generic;
using UnityEngine;

namespace BeyondTheBlue.VFX
{
    /// <summary>
    /// Procedural 2x-supersampled SDF VFX texture generator following Non-Ink Luminous Gacha craft:
    /// R channel = chromatic outer glow body; G channel = concentrated <=20% white-hot core!
    /// Zero external texture bloat, deterministic, IDisposable cleanup.
    /// </summary>
    public sealed class VfxTextureFactory : IDisposable
    {
        public Texture2D SlashRibbon { get; }
        public Texture2D ShockRing { get; }
        public Texture2D StarFlare { get; }
        public Texture2D CrystalShard { get; }
        public Texture2D EnergyPillar { get; }

        private readonly List<Texture2D> _textures = new List<Texture2D>();

        public VfxTextureFactory()
        {
            SlashRibbon = BuildSlashRibbon(512, 256);
            ShockRing = BuildShockRing(384);
            StarFlare = BuildStarFlare(384);
            CrystalShard = BuildCrystalShard(192);
            EnergyPillar = BuildEnergyPillar(256, 512);
        }

        public void Dispose()
        {
            foreach (Texture2D t in _textures)
            {
                if (t == null) continue;
                if (Application.isPlaying) UnityEngine.Object.Destroy(t);
                else UnityEngine.Object.DestroyImmediate(t);
            }
            _textures.Clear();
        }

        private Texture2D BuildSlashRibbon(int w, int h)
        {
            var tex = CreateTex(w, h);
            var cols = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h; // 0 = inner arc, 1 = outer cutting edge
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w; // 0 = slash tail, 1 = razor leading tip
                    // Taper thickness sharply at tail & razor-fine leading head
                    float arch = Mathf.Pow(Mathf.Sin(u * Mathf.PI), 0.65f);
                    float edgeBias = Mathf.Pow(v, 1.15f);
                    float tailFade = SmoothRange(0.0f, 0.22f, u) * SmoothRange(1.0f, 0.86f, u);

                    // Sharp anime crescent outer edge + wispy inner plasma trails
                    float streak = 0.82f + 0.18f * Mathf.Sin(v * 26f + u * 8f) * Mathf.Sin(v * 11f - u * 5f);
                    float outerMask = SmoothRange(0.10f, 0.72f, edgeBias * arch * 1.25f) * SmoothRange(1.0f, 0.90f, v);
                    float body = Mathf.Clamp01(outerMask * tailFade * streak);

                    // Concentrated <=20% razor white-hot cutting ridge near v = 0.84
                    float ridgeDist = Mathf.Abs(v - 0.84f) / Mathf.Max(0.04f, 0.13f * arch);
                    float core = Mathf.Clamp01(Mathf.Exp(-ridgeDist * ridgeDist * 2.4f) * tailFade);

                    cols[y * w + x] = new Color(body, core, 0f, body);
                }
            }
            tex.SetPixels(cols);
            tex.Apply();
            return tex;
        }

        private Texture2D BuildShockRing(int size)
        {
            var tex = CreateTex(size, size);
            var cols = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float dy = ((y + 0.5f) / size - 0.5f) * 2f;
                for (int x = 0; x < size; x++)
                {
                    float dx = ((x + 0.5f) / size - 0.5f) * 2f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);
                    float rays = 0.85f + 0.15f * Mathf.Sin(ang * 12f);

                    float outerGlow = Mathf.Exp(-Mathf.Pow((r - 0.72f) / 0.17f, 2f)) * SmoothRange(1.0f, 0.88f, r);
                    float razorCore = Mathf.Exp(-Mathf.Pow((r - 0.76f) / 0.045f, 2f));
                    float body = Mathf.Clamp01(outerGlow * rays);
                    cols[y * size + x] = new Color(body, Mathf.Clamp01(razorCore), 0f, body);
                }
            }
            tex.SetPixels(cols);
            tex.Apply();
            return tex;
        }

        private Texture2D BuildStarFlare(int size)
        {
            var tex = CreateTex(size, size);
            var cols = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float dy = ((y + 0.5f) / size - 0.5f) * 2f;
                for (int x = 0; x < size; x++)
                {
                    float dx = ((x + 0.5f) / size - 0.5f) * 2f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ax = Mathf.Abs(dx);
                    float ay = Mathf.Abs(dy);

                    // 4-point crisp anime hit cross-flare + soft radial halo
                    float horizSpike = Mathf.Exp(-ay * 18f) * Mathf.Exp(-ax * 2.2f);
                    float vertSpike = Mathf.Exp(-ax * 18f) * Mathf.Exp(-ay * 2.2f);
                    float diagA = Mathf.Abs(dx + dy) * 0.7071f;
                    float diagB = Mathf.Abs(dx - dy) * 0.7071f;
                    float diagSpikes = (Mathf.Exp(-diagA * 22f) * Mathf.Exp(-diagB * 4.5f) + Mathf.Exp(-diagB * 22f) * Mathf.Exp(-diagA * 4.5f)) * 0.55f;
                    float radial = Mathf.Exp(-r * r * 6.5f);

                    float edgeFade = SmoothRange(1.0f, 0.75f, r);
                    float body = Mathf.Clamp01((radial * 0.9f + horizSpike + vertSpike + diagSpikes) * edgeFade);
                    float core = Mathf.Clamp01((Mathf.Exp(-r * r * 26f) + (horizSpike + vertSpike) * 0.45f) * edgeFade);
                    cols[y * size + x] = new Color(body, core, 0f, body);
                }
            }
            tex.SetPixels(cols);
            tex.Apply();
            return tex;
        }

        private Texture2D BuildCrystalShard(int size)
        {
            var tex = CreateTex(size, size);
            var cols = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float dy = ((y + 0.5f) / size - 0.5f) * 2f;
                for (int x = 0; x < size; x++)
                {
                    float dx = ((x + 0.5f) / size - 0.5f) * 2f;
                    float sdf = Mathf.Abs(dx) * 1.9f + Mathf.Abs(dy) * 0.95f - 0.82f;
                    float body = Mathf.Clamp01(-sdf * 6f);
                    float core = Mathf.Clamp01(-(sdf + 0.36f) * 5f);
                    cols[y * size + x] = new Color(body, core, 0f, body);
                }
            }
            tex.SetPixels(cols);
            tex.Apply();
            return tex;
        }

        private Texture2D BuildEnergyPillar(int w, int h)
        {
            var tex = CreateTex(w, h);
            var cols = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h;
                float vertFade = SmoothRange(0.0f, 0.12f, v) * SmoothRange(1.0f, 0.25f, v);
                for (int x = 0; x < w; x++)
                {
                    float dx = Mathf.Abs(((x + 0.5f) / w - 0.5f) * 2f);
                    float streak = 0.78f + 0.22f * Mathf.Sin(dx * 16f + v * 10f);
                    float body = Mathf.Clamp01(Mathf.Exp(-dx * dx * 3.8f) * vertFade * streak);
                    float core = Mathf.Clamp01(Mathf.Exp(-dx * dx * 18.0f) * vertFade);
                    cols[y * w + x] = new Color(body, core, 0f, body);
                }
            }
            tex.SetPixels(cols);
            tex.Apply();
            return tex;
        }

        private static float SmoothRange(float edge0, float edge1, float x)
        {
            if (Mathf.Approximately(edge0, edge1)) return x >= edge1 ? 1f : 0f;
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private Texture2D CreateTex(int w, int h)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            _textures.Add(t);
            return t;
        }
    }
}
