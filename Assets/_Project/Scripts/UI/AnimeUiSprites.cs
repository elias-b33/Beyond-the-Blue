using System;
using System.Collections.Generic;
using UnityEngine;

namespace BeyondTheBlue.UI
{
    /// <summary>
    /// Procedural 2x SSAA SDF UI sprite generator (zero external texture packs required).
    /// Includes a crisp 9-sliced SlantedMask for zero-bleed clipped bars, FilledCircle for circular Burst buttons,
    /// DiamondPip, HexCrystal, BurstRing, and chamfered RoundedPanel.
    /// </summary>
    public sealed class AnimeUiSprites : IDisposable
    {
        public Sprite RoundedPanel { get; }
        public Sprite SlantedBarMask { get; }
        public Sprite DiamondPip { get; }
        public Sprite HexCrystal { get; }
        public Sprite BurstRing { get; }
        public Sprite FilledCircle { get; }

        private readonly List<Texture2D> _textures = new List<Texture2D>();
        private readonly List<Sprite> _sprites = new List<Sprite>();

        public AnimeUiSprites()
        {
            RoundedPanel = BuildNotchedPanel(64, 64, cornerCut: 9f, borderPx: 2.2f);
            SlantedBarMask = BuildSlantedBarMask(96, 32, slantPx: 12f);
            DiamondPip = BuildDiamondPip(48);
            HexCrystal = BuildHexCrystal(64);
            BurstRing = BuildBurstRing(96);
            FilledCircle = BuildFilledCircle(96);
        }

        public void Dispose()
        {
            foreach (Sprite s in _sprites)
            {
                if (s == null) continue;
                if (Application.isPlaying) UnityEngine.Object.Destroy(s);
                else UnityEngine.Object.DestroyImmediate(s);
            }
            foreach (Texture2D t in _textures)
            {
                if (t == null) continue;
                if (Application.isPlaying) UnityEngine.Object.Destroy(t);
                else UnityEngine.Object.DestroyImmediate(t);
            }
            _sprites.Clear();
            _textures.Clear();
        }

        private Sprite BuildNotchedPanel(int w, int h, float cornerCut, float borderPx)
        {
            var tex = CreateTex(w, h);
            var cols = new Color[w * h];
            float hw = w * 0.5f;
            float hh = h * 0.5f;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float px = Mathf.Abs(x + 0.5f - hw);
                    float py = Mathf.Abs(y + 0.5f - hh);
                    float dBox = Mathf.Max(px - (hw - 1f), py - (hh - 1f));
                    float dCut = (px + py - (hw + hh - 2f - cornerCut)) * 0.7071f;
                    float sdf = Mathf.Max(dBox, dCut);

                    float alpha = Mathf.Clamp01(0.5f - sdf);
                    float edgeHighlight = Mathf.Clamp01(1f - Mathf.Abs(sdf + borderPx * 0.5f) / (borderPx * 0.75f));
                    float shade = Mathf.Lerp(0.86f, 1.0f, edgeHighlight);
                    cols[y * w + x] = new Color(shade, shade, shade, alpha);
                }
            }

            tex.SetPixels(cols);
            tex.Apply();
            var sp = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(14, 14, 14, 14));
            _sprites.Add(sp);
            return sp;
        }

        /// <summary>
        /// 9-sliced slanted parallelogram track mask: preserves crisp 12px slant on left & right caps
        /// regardless of bar width, while Unity's Mask component cleanly clips rectangular inner fills!
        /// </summary>
        private Sprite BuildSlantedBarMask(int w, int h, float slantPx)
        {
            var tex = CreateTex(w, h);
            var cols = new Color[w * h];

            for (int y = 0; y < h; y++)
            {
                float ny = (y + 0.5f) / h;
                float leftEdge = 1f + ny * slantPx;
                float rightEdge = w - 1f - (1f - ny) * slantPx;

                for (int x = 0; x < w; x++)
                {
                    float fx = x + 0.5f;
                    float dLeft = leftEdge - fx;
                    float dRight = fx - rightEdge;
                    float dVert = Mathf.Max(0.5f - (y + 0.5f), (y + 0.5f) - (h - 0.5f));
                    float sdf = Mathf.Max(Mathf.Max(dLeft, dRight), dVert);
                    float alpha = Mathf.Clamp01(0.5f - sdf);
                    cols[y * w + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(cols);
            tex.Apply();
            // 9-slice left & right borders larger than slantPx so the slant cap never stretches horizontally!
            var sp = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(16, 4, 16, 4));
            _sprites.Add(sp);
            return sp;
        }

        private Sprite BuildDiamondPip(int size)
        {
            var tex = CreateTex(size, size);
            var cols = new Color[size * size];
            float c = size * 0.5f;
            float r = size * 0.42f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs(x + 0.5f - c);
                    float dy = Mathf.Abs(y + 0.5f - c);
                    float sdf = (dx + dy - r) * 0.7071f;
                    float alpha = Mathf.Clamp01(0.5f - sdf);
                    float core = Mathf.Clamp01(1f - (dx + dy) / (r * 0.9f));
                    float v = Mathf.Lerp(0.82f, 1.0f, core);
                    cols[y * size + x] = new Color(v, v, v, alpha);
                }
            }

            tex.SetPixels(cols);
            tex.Apply();
            var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            _sprites.Add(sp);
            return sp;
        }

        private Sprite BuildHexCrystal(int size)
        {
            var tex = CreateTex(size, size);
            var cols = new Color[size * size];
            float c = size * 0.5f;
            float r = size * 0.40f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float px = Mathf.Abs(x + 0.5f - c) * 1.18f;
                    float py = Mathf.Abs(y + 0.5f - c);
                    float sdf = Mathf.Max(px * 0.866025f + py * 0.5f, py) - r;
                    float alpha = Mathf.Clamp01(0.5f - sdf);
                    float rim = Mathf.Clamp01(1f - Mathf.Abs(sdf + 2.5f) / 3.0f);
                    float facet = Mathf.Lerp(0.75f, 1.0f, Mathf.Clamp01(rim + (1f - (px + py) / (r * 1.6f))));
                    cols[y * size + x] = new Color(facet, facet, facet, alpha);
                }
            }

            tex.SetPixels(cols);
            tex.Apply();
            var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            _sprites.Add(sp);
            return sp;
        }

        private Sprite BuildBurstRing(int size)
        {
            var tex = CreateTex(size, size);
            var cols = new Color[size * size];
            float c = size * 0.5f;
            float outerR = size * 0.46f;
            float innerR = size * 0.37f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dist = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(c, c));
                    float ringSdf = Mathf.Max(dist - outerR, innerR - dist);
                    float alpha = Mathf.Clamp01(0.5f - ringSdf);
                    cols[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(cols);
            tex.Apply();
            var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            _sprites.Add(sp);
            return sp;
        }

        private Sprite BuildFilledCircle(int size)
        {
            var tex = CreateTex(size, size);
            var cols = new Color[size * size];
            float c = size * 0.5f;
            float r = size * 0.44f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dist = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(c, c));
                    float alpha = Mathf.Clamp01(0.5f - (dist - r));
                    cols[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(cols);
            tex.Apply();
            var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            _sprites.Add(sp);
            return sp;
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
