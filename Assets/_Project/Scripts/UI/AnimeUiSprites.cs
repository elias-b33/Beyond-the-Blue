using System;
using System.Collections.Generic;
using BeyondTheBlue.Core;
using UnityEngine;

namespace BeyondTheBlue.UI
{
    /// <summary>
    /// Procedural 2x SSAA SDF UI sprite generator (zero external texture packs required).
    /// Provides both instance-owned 9-slice structural sprites (RoundedPanel, SlantedBarMask,
    /// DiamondPip, HexCrystal, BurstRing, FilledCircle) and cached static vector icon / gradient /
    /// glow sprites shared across BattleHUD, SkyHub, StoryDialogueOverlay, and OverworldHUD.
    /// </summary>
    public sealed class AnimeUiSprites : IDisposable
    {
        // ==================== Static Cached Procedural 2x SSAA Vector Sprites ====================
        private static Sprite _starIcon;
        private static Sprite _softVerticalGradient;
        private static Sprite _softHorizontalGradient;
        private static Sprite _lightPillarGlow;
        private static Sprite _radialGlowHalo;
        private static Sprite _critStarburstIcon;
        private static Sprite _iconSword;
        private static Sprite _iconSkillCrescent;
        private static Sprite _iconOathShield;
        private static Sprite _iconBurstStar;
        private static Sprite _iconElementIron;
        private static Sprite _iconElementSolar;
        private static Sprite _iconElementGale;
        private static Sprite _iconElementAbyss;
        private static Sprite _chevronDownIcon;

        public static Sprite StarIcon => _starIcon != null ? _starIcon : (_starIcon = BuildStarIcon(96));
        public static Sprite SoftVerticalGradient => _softVerticalGradient != null ? _softVerticalGradient : (_softVerticalGradient = BuildSoftVerticalGradient(16, 128));
        public static Sprite SoftHorizontalGradient => _softHorizontalGradient != null ? _softHorizontalGradient : (_softHorizontalGradient = BuildSoftHorizontalGradient(128, 16));
        public static Sprite LightPillarGlow => _lightPillarGlow != null ? _lightPillarGlow : (_lightPillarGlow = BuildLightPillarGlow(64, 256));
        public static Sprite RadialGlowHalo => _radialGlowHalo != null ? _radialGlowHalo : (_radialGlowHalo = BuildRadialGlowHalo(128));
        public static Sprite CritStarburstIcon => _critStarburstIcon != null ? _critStarburstIcon : (_critStarburstIcon = BuildCritStarburstIcon(128));
        public static Sprite IconSword => _iconSword != null ? _iconSword : (_iconSword = BuildIconSword(96));
        public static Sprite IconSkillCrescent => _iconSkillCrescent != null ? _iconSkillCrescent : (_iconSkillCrescent = BuildIconSkillCrescent(96));
        public static Sprite IconOathShield => _iconOathShield != null ? _iconOathShield : (_iconOathShield = BuildIconOathShield(96));
        public static Sprite IconBurstStar => _iconBurstStar != null ? _iconBurstStar : (_iconBurstStar = BuildIconBurstStar(96));
        public static Sprite IconElementIron => _iconElementIron != null ? _iconElementIron : (_iconElementIron = BuildIconElementIron(96));
        public static Sprite IconElementSolar => _iconElementSolar != null ? _iconElementSolar : (_iconElementSolar = BuildIconElementSolar(96));
        public static Sprite IconElementGale => _iconElementGale != null ? _iconElementGale : (_iconElementGale = BuildIconElementGale(96));
        public static Sprite IconElementAbyss => _iconElementAbyss != null ? _iconElementAbyss : (_iconElementAbyss = BuildIconElementAbyss(96));
        public static Sprite ChevronDownIcon => _chevronDownIcon != null ? _chevronDownIcon : (_chevronDownIcon = BuildChevronDownIcon(64));

        public static Sprite GetElementIcon(ElementType element)
        {
            return element switch
            {
                ElementType.Iron => IconElementIron,
                ElementType.Solar => IconElementSolar,
                ElementType.Cinder => IconElementSolar,
                ElementType.Gale => IconElementGale,
                ElementType.Abyss => IconElementAbyss,
                _ => StarIcon
            };
        }

        // ==================== Instance-Owned Structural Sprites ====================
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

        // ==================== Static 2x SSAA Procedural Icon & Scrim Builders ====================
        private static Sprite BuildStarIcon(int size)
        {
            return RenderSsaa2x(size, (p, aa) =>
            {
                float d = SdNPointStar(p, 5, 0.88f, 0.35f);
                float alpha = SmoothSdfAlpha(d, aa);
                float facet = Mathf.Lerp(0.88f, 1.0f, Mathf.Clamp01(1f - p.magnitude * 0.85f + p.y * 0.14f));
                return new Color(facet, facet, facet, alpha);
            });
        }

        private static Sprite BuildSoftVerticalGradient(int w, int h)
        {
            Texture2D tex = CreateStaticTex(w, h);
            var cols = new Color[w * h];
            float denom = Mathf.Max(1f, h - 1f);
            for (int y = 0; y < h; y++)
            {
                // y = h-1 is top (0.0 alpha), y = 0 is bottom (1.0 alpha)
                float u = 1f - (y / denom);
                float smooth = u * u * (3f - 2f * u);
                float lift = 1f - Mathf.Pow(1f - u, 1.85f);
                float a = Mathf.Clamp01(Mathf.Lerp(smooth, lift, 0.55f));
                if (y == h - 1) a = 0f;
                else if (y == 0) a = 1f;
                Color c = new Color(1f, 1f, 1f, a);
                for (int x = 0; x < w; x++)
                    cols[y * w + x] = c;
            }
            tex.SetPixels(cols);
            tex.Apply();
            return CreateStaticSprite(tex);
        }

        private static Sprite BuildSoftHorizontalGradient(int w, int h)
        {
            Texture2D tex = CreateStaticTex(w, h);
            var cols = new Color[w * h];
            float denom = Mathf.Max(1f, w - 1f);
            for (int x = 0; x < w; x++)
            {
                // x = 0 is left (1.0 alpha), x = w-1 is right (0.0 alpha)
                float u = 1f - (x / denom);
                float smooth = u * u * (3f - 2f * u);
                float lift = 1f - Mathf.Pow(1f - u, 1.85f);
                float a = Mathf.Clamp01(Mathf.Lerp(smooth, lift, 0.55f));
                if (x == w - 1) a = 0f;
                else if (x == 0) a = 1f;
                Color c = new Color(1f, 1f, 1f, a);
                for (int y = 0; y < h; y++)
                    cols[y * w + x] = c;
            }
            tex.SetPixels(cols);
            tex.Apply();
            return CreateStaticSprite(tex);
        }

        private static Sprite BuildLightPillarGlow(int w, int h)
        {
            Texture2D tex = CreateStaticTex(w, h);
            var cols = new Color[w * h];

            for (int y = 0; y < h; y++)
            {
                float ny = ((y + 0.5f) / h) * 2f - 1f;
                float vEdge = Mathf.Clamp01(1f - Mathf.Abs(ny));
                float vFade = Mathf.Pow(SmoothStep01(0f, 0.42f, vEdge), 1.15f);
                float centerBoost = 0.85f + 0.15f * Mathf.Exp(-ny * ny * 3.5f);

                for (int x = 0; x < w; x++)
                {
                    float nx = ((x + 0.5f) / w) * 2f - 1f;
                    float hEdge = Mathf.Clamp01(1f - Mathf.Abs(nx));
                    float core = Mathf.Exp(-nx * nx * 22f);
                    float mid = 0.58f * Mathf.Exp(-nx * nx * 5.2f);
                    float veil = 0.24f * Mathf.Pow(hEdge, 2.4f);
                    float hProfile = (core + mid + veil) * SmoothStep01(0f, 0.14f, hEdge);

                    float alpha = Mathf.Clamp01(hProfile * vFade * centerBoost);
                    if (x == 0 || x == w - 1 || y == 0 || y == h - 1) alpha = 0f;
                    cols[y * w + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(cols);
            tex.Apply();
            return CreateStaticSprite(tex);
        }

        private static Sprite BuildRadialGlowHalo(int size)
        {
            Texture2D tex = CreateStaticTex(size, size);
            var cols = new Color[size * size];
            float invHalf = 2f / size;

            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) * invHalf - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) * invHalf - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    if (r >= 1f)
                    {
                        cols[y * size + x] = Color.clear;
                        continue;
                    }
                    float edge = 1f - r;
                    float core = 0.88f * Mathf.Exp(-r * r * 5.0f);
                    float halo = 0.30f * edge * edge * edge;
                    float alpha = Mathf.Clamp01((core + halo) * SmoothStep01(0f, 0.20f, edge));
                    cols[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(cols);
            tex.Apply();
            return CreateStaticSprite(tex);
        }

        private static Sprite BuildCritStarburstIcon(int size)
        {
            return RenderSsaa2x(size, (p, aa) =>
            {
                float dMain = SdNPointStar(p, 4, 0.94f, 0.135f);
                float dDiag = SdNPointStar(Rotate(p, Mathf.PI * 0.25f), 4, 0.62f, 0.115f);
                float dCore = SdNPointStar(p, 4, 0.30f, 0.18f);
                float d = Mathf.Min(Mathf.Min(dMain, dDiag), dCore);

                float shapeA = SmoothSdfAlpha(d, aa);
                float r = p.magnitude;
                float glowA = 0.34f * Mathf.Exp(-r * r * 12f) * SmoothStep01(0f, 0.18f, Mathf.Clamp01(1f - r));
                float alpha = Mathf.Clamp01(Mathf.Max(shapeA, glowA));
                float lum = Mathf.Lerp(0.92f, 1.0f, Mathf.Clamp01(1f - r * 0.7f));
                return new Color(lum, lum, lum, alpha);
            });
        }

        private static Sprite BuildIconSword(int size)
        {
            return RenderSsaa2x(size, (p, aa) =>
            {
                // Rotate into sword-local space: +u toward top-right blade tip, v perpendicular
                const float invSqrt2 = 0.70710678f;
                float u = (p.x + p.y) * invSqrt2;
                float v = (-p.x + p.y) * invSqrt2;
                float av = Mathf.Abs(v);
                Vector2 sv = new Vector2(u, av);

                // Tapered double-edged blade (tip at u=+0.88, shoulder at u=+0.54, base at u=-0.24)
                float dTip = SdTriangle(sv, new Vector2(0.88f, 0f), new Vector2(0.54f, 0.125f), new Vector2(0.54f, 0f));
                float dShaft = SdConvexQuad(sv,
                    new Vector2(-0.24f, 0f),
                    new Vector2(0.54f, 0f),
                    new Vector2(0.54f, 0.125f),
                    new Vector2(-0.24f, 0.140f));
                float dBlade = Mathf.Min(dTip, dShaft);

                // Slightly forward-swept winged crossguard
                float guardCenterU = -0.27f + av * 0.16f;
                float guardHalfThick = Mathf.Lerp(0.064f, 0.032f, Mathf.Clamp01(av / 0.38f));
                float dGuard = Mathf.Max(Mathf.Abs(u - guardCenterU) - guardHalfThick, av - 0.38f);

                // Grip bar & diamond pommel
                float dGrip = SdBox(new Vector2(u + 0.49f, av), new Vector2(0.20f, 0.056f));
                float dPommel = (Mathf.Abs(u + 0.74f) + av - 0.13f) * invSqrt2;

                float d = Mathf.Min(Mathf.Min(dBlade, dGuard), Mathf.Min(dGrip, dPommel));

                // Subtle central blade ridge facet for forged steel read
                float ridge = (u > -0.18f && u < 0.76f && av < 0.12f) ? (v >= 0f ? 1.0f : 0.85f) : 0.94f;
                float alpha = SmoothSdfAlpha(d, aa);
                return new Color(ridge, ridge, ridge, alpha);
            });
        }

        private static Sprite BuildIconSkillCrescent(int size)
        {
            return RenderSsaa2x(size, (p, aa) =>
            {
                // Primary sweeping outer crescent slash
                float outer1 = SdCircle(p, new Vector2(0.04f, -0.02f), 0.78f);
                float cut1 = SdCircle(p, new Vector2(-0.21f, 0.17f), 0.69f);
                float dMainSlash = Mathf.Max(outer1, -cut1);

                // Nested secondary inner crescent echo
                float outer2 = SdCircle(p, new Vector2(-0.08f, 0.06f), 0.50f);
                float cut2 = SdCircle(p, new Vector2(-0.27f, 0.21f), 0.44f);
                float dInnerSlash = Mathf.Max(outer2, -cut2);

                // Sharp anime impact spark tucked in the upper-left negative space
                float dSpark = SdNPointStar(p - new Vector2(-0.42f, 0.42f), 4, 0.24f, 0.055f);

                float d = Mathf.Min(Mathf.Min(dMainSlash, dInnerSlash), dSpark);
                float alpha = SmoothSdfAlpha(d, aa);
                float lum = dInnerSlash < dMainSlash && dInnerSlash < dSpark ? 0.90f : 1.0f;
                return new Color(lum, lum, lum, alpha);
            });
        }

        private static Sprite BuildIconOathShield(int size)
        {
            Vector2[] outerPoly =
            {
                new Vector2(0.00f,  0.88f),
                new Vector2(-0.68f,  0.48f),
                new Vector2(-0.62f, -0.24f),
                new Vector2(0.00f, -0.88f),
                new Vector2(0.62f, -0.24f),
                new Vector2(0.68f,  0.48f)
            };

            return RenderSsaa2x(size, (p, aa) =>
            {
                float dOuter = SdConvexPolygon(p, outerPoly);
                // Hollow recessed moat leaves a bold heraldic hex rim
                float dRim = Mathf.Max(dOuter, -(dOuter + 0.185f));
                // Radiant celestial oath crest floating cleanly in the shield's heart
                float dStar = SdNPointStar(p, 4, 0.44f, 0.155f);
                float d = Mathf.Min(dRim, dStar);

                float alpha = SmoothSdfAlpha(d, aa);
                float lum = dStar < dRim ? 1.0f : Mathf.Lerp(0.88f, 1.0f, Mathf.Clamp01(0.55f + p.y * 0.45f));
                return new Color(lum, lum, lum, alpha);
            });
        }

        private static Sprite BuildIconBurstStar(int size)
        {
            return RenderSsaa2x(size, (p, aa) =>
            {
                float r = p.magnitude;
                float dRing = Mathf.Abs(r - 0.55f) - 0.055f;
                float dCardinal = SdNPointStar(p, 4, 0.92f, 0.14f);
                float dDiagonal = SdNPointStar(Rotate(p, Mathf.PI * 0.25f), 4, 0.66f, 0.13f);
                float dCoreRingGap = Mathf.Abs(r - 0.24f) - 0.036f;

                float dStar = Mathf.Min(dCardinal, dDiagonal);
                float d = Mathf.Min(dRing, dStar);
                // Crisp jewel-cut groove separating central core gem from the 8-ray corona
                float dCoreGem = r - 0.17f;
                d = Mathf.Min(Mathf.Max(d, -dCoreRingGap), dCoreGem);

                float alpha = SmoothSdfAlpha(d, aa);
                float lum = r < 0.20f ? 1.0f : Mathf.Lerp(0.90f, 1.0f, Mathf.Clamp01(1f - r * 0.45f));
                return new Color(lum, lum, lum, alpha);
            });
        }

        private static Sprite BuildIconElementIron(int size)
        {
            Vector2[] shieldPoly =
            {
                new Vector2(0.00f,  0.86f),
                new Vector2(-0.74f,  0.34f),
                new Vector2(-0.56f, -0.44f),
                new Vector2(0.00f, -0.86f),
                new Vector2(0.56f, -0.44f),
                new Vector2(0.74f,  0.34f)
            };

            return RenderSsaa2x(size, (p, aa) =>
            {
                float dPlate = SdConvexPolygon(p, shieldPoly);

                // Carved heavy anvil-chevron negative space in center so Iron reads at any size
                Vector2 sym = new Vector2(Mathf.Abs(p.x), p.y);
                float dTopCut = SdSegment(sym, new Vector2(0.0f, 0.10f), new Vector2(0.38f, 0.34f)) - 0.068f;
                float dBotCut = SdSegment(sym, new Vector2(0.0f, -0.40f), new Vector2(0.30f, -0.18f)) - 0.062f;
                float dCenterSlot = SdBox(new Vector2(sym.x, p.y + 0.12f), new Vector2(0.065f, 0.22f));
                float dCutout = Mathf.Min(Mathf.Min(dTopCut, dBotCut), dCenterSlot);

                float d = Mathf.Max(dPlate, -dCutout);
                float alpha = SmoothSdfAlpha(d, aa);
                float lum = p.x < 0f ? 0.98f : 0.88f;
                return new Color(lum, lum, lum, alpha);
            });
        }

        private static Sprite BuildIconElementSolar(int size)
        {
            return RenderSsaa2x(size, (p, aa) =>
            {
                float r = p.magnitude;
                float dSunCore = r - 0.32f;

                // 8 sharp sun rays separated by a clean corona moat around r = 0.32..0.44
                float dPrimaryRays = SdNPointStar(p, 4, 0.92f, 0.22f);
                float dSecondaryRays = SdNPointStar(Rotate(p, Mathf.PI * 0.25f), 4, 0.75f, 0.20f);
                float dRays = Mathf.Max(Mathf.Min(dPrimaryRays, dSecondaryRays), -(r - 0.43f));

                float d = Mathf.Min(dSunCore, dRays);
                float alpha = SmoothSdfAlpha(d, aa);
                float lum = r <= 0.35f ? 1.0f : 0.94f;
                return new Color(lum, lum, lum, alpha);
            });
        }

        private static Sprite BuildIconElementGale(int size)
        {
            return RenderSsaa2x(size, (p, aa) =>
            {
                // Three sweeping stylized wind-plume ribbons with curled spiral heads
                float dRibbon1 = SdWindPlume(p, startX: -0.74f, endX: 0.32f, baseY: 0.34f, curlRadius: 0.20f, curlUp: true, stroke: 0.068f);
                float dRibbon2 = SdWindPlume(p, startX: -0.84f, endX: 0.56f, baseY: -0.02f, curlRadius: 0.23f, curlUp: true, stroke: 0.076f);
                float dRibbon3 = SdWindPlume(p, startX: -0.60f, endX: 0.22f, baseY: -0.38f, curlRadius: 0.19f, curlUp: false, stroke: 0.064f);

                float d = Mathf.Min(Mathf.Min(dRibbon1, dRibbon2), dRibbon3);
                float alpha = SmoothSdfAlpha(d, aa);
                float lum = Mathf.Lerp(0.88f, 1.0f, Mathf.Clamp01((p.x + 1f) * 0.5f));
                return new Color(lum, lum, lum, alpha);
            });
        }

        private static Sprite BuildIconElementAbyss(int size)
        {
            return RenderSsaa2x(size, (p, aa) =>
            {
                // Exact C1 tangent-smooth teardrop silhouette
                Vector2 bulbCenter = new Vector2(0f, -0.22f);
                const float bulbR = 0.56f;
                Vector2 apex = new Vector2(0f, 0.86f);
                float dCenterApex = apex.y - bulbCenter.y; // 1.08
                float sinA = bulbR / dCenterApex;
                float cosA = Mathf.Sqrt(Mathf.Max(0f, 1f - sinA * sinA));
                Vector2 tanRight = new Vector2(bulbR * cosA, bulbCenter.y + bulbR * sinA);
                Vector2 tanLeft = new Vector2(-tanRight.x, tanRight.y);

                float dBulb = SdCircle(p, bulbCenter, bulbR);
                float dConeL = SdTriangle(p, apex, tanLeft, bulbCenter);
                float dConeR = SdTriangle(p, apex, bulbCenter, tanRight);
                float dDrop = Mathf.Min(dBulb, Mathf.Min(dConeL, dConeR));

                // Carved inner crescent-wave gleam inside the lower droplet swell
                float cOuter = SdCircle(p, new Vector2(-0.04f, -0.24f), 0.34f);
                float cInner = SdCircle(p, new Vector2(0.14f, -0.10f), 0.32f);
                float dCrescentCut = Mathf.Max(cOuter, -cInner);

                float d = Mathf.Max(dDrop, -dCrescentCut);
                float alpha = SmoothSdfAlpha(d, aa);
                float lum = Mathf.Lerp(0.88f, 1.0f, Mathf.Clamp01((p.y + 0.85f) * 0.58f));
                return new Color(lum, lum, lum, alpha);
            });
        }

        private static Sprite BuildChevronDownIcon(int size)
        {
            return RenderSsaa2x(size, (p, aa) =>
            {
                // Sleek symmetric downward chevron V with razor apex + tiny nestled celestial diamond
                Vector2 sym = new Vector2(Mathf.Abs(p.x), p.y);
                Vector2 outerTip = new Vector2(0.00f, -0.58f);
                Vector2 innerTip = new Vector2(0.00f, -0.16f);
                Vector2 outerWing = new Vector2(0.74f, 0.24f);
                Vector2 innerWing = new Vector2(0.54f, 0.36f);

                float dWing = SdConvexQuad(sym, outerTip, outerWing, innerWing, innerTip);
                float dDiamond = (Mathf.Abs(p.x) + Mathf.Abs(p.y - 0.44f) - 0.17f) * 0.70710678f;

                float d = Mathf.Min(dWing, dDiamond);
                float alpha = SmoothSdfAlpha(d, aa);
                float lum = Mathf.Lerp(0.92f, 1.0f, Mathf.Clamp01((p.y + 0.6f) * 0.8f));
                return new Color(lum, lum, lum, alpha);
            });
        }

        // ==================== 2x2 SSAA Rasterizer & Exact SDF Primitives ====================
        private static Sprite RenderSsaa2x(int size, Func<Vector2, float, Color> eval)
        {
            Texture2D tex = CreateStaticTex(size, size);
            var cols = new Color[size * size];
            float invSize = 1f / size;
            float aa = 2.0f * invSize;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float rSum = 0f, gSum = 0f, bSum = 0f, aSum = 0f;
                    for (int sy = 0; sy < 2; sy++)
                    {
                        float py = ((y + (sy == 0 ? 0.25f : 0.75f)) * invSize) * 2f - 1f;
                        for (int sx = 0; sx < 2; sx++)
                        {
                            float px = ((x + (sx == 0 ? 0.25f : 0.75f)) * invSize) * 2f - 1f;
                            Color c = eval(new Vector2(px, py), aa);
                            rSum += c.r * c.a;
                            gSum += c.g * c.a;
                            bSum += c.b * c.a;
                            aSum += c.a;
                        }
                    }

                    float a = aSum * 0.25f;
                    if (a > 0.0005f)
                    {
                        float invA = 1f / aSum;
                        cols[y * size + x] = new Color(rSum * invA, gSum * invA, bSum * invA, a);
                    }
                    else
                    {
                        cols[y * size + x] = Color.clear;
                    }
                }
            }

            tex.SetPixels(cols);
            tex.Apply();
            return CreateStaticSprite(tex);
        }

        private static Texture2D CreateStaticTex(int w, int h)
        {
            return new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
        }

        private static Sprite CreateStaticSprite(Texture2D tex)
        {
            var sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            sp.hideFlags = HideFlags.HideAndDontSave;
            return sp;
        }

        private static float SmoothSdfAlpha(float sdf, float aa)
        {
            return Mathf.Clamp01(0.5f - sdf / Mathf.Max(0.0001f, aa));
        }

        private static float SmoothStep01(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(0.0001f, edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private static Vector2 Rotate(Vector2 p, float radians)
        {
            float c = Mathf.Cos(radians);
            float s = Mathf.Sin(radians);
            return new Vector2(p.x * c - p.y * s, p.x * s + p.y * c);
        }

        private static float SdCircle(Vector2 p, Vector2 center, float radius)
        {
            return (p - center).magnitude - radius;
        }

        private static float SdBox(Vector2 p, Vector2 halfSize)
        {
            Vector2 d = new Vector2(Mathf.Abs(p.x) - halfSize.x, Mathf.Abs(p.y) - halfSize.y);
            float outDist = new Vector2(Mathf.Max(d.x, 0f), Mathf.Max(d.y, 0f)).magnitude;
            return outDist + Mathf.Min(Mathf.Max(d.x, d.y), 0f);
        }

        private static float SdSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 pa = p - a;
            Vector2 ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(0.00001f, Vector2.Dot(ba, ba)));
            return (pa - ba * h).magnitude;
        }

        private static float SdTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            Vector2 e0 = b - a, e1 = c - b, e2 = a - c;
            Vector2 v0 = p - a, v1 = p - b, v2 = p - c;
            Vector2 pq0 = v0 - e0 * Mathf.Clamp01(Vector2.Dot(v0, e0) / Mathf.Max(0.00001f, Vector2.Dot(e0, e0)));
            Vector2 pq1 = v1 - e1 * Mathf.Clamp01(Vector2.Dot(v1, e1) / Mathf.Max(0.00001f, Vector2.Dot(e1, e1)));
            Vector2 pq2 = v2 - e2 * Mathf.Clamp01(Vector2.Dot(v2, e2) / Mathf.Max(0.00001f, Vector2.Dot(e2, e2)));
            float s = Mathf.Sign(e0.x * e2.y - e0.y * e2.x);
            Vector2 d = Vector2.Min(
                Vector2.Min(
                    new Vector2(Vector2.Dot(pq0, pq0), s * (v0.x * e0.y - v0.y * e0.x)),
                    new Vector2(Vector2.Dot(pq1, pq1), s * (v1.x * e1.y - v1.y * e1.x))),
                new Vector2(Vector2.Dot(pq2, pq2), s * (v2.x * e2.y - v2.y * e2.x)));
            return -Mathf.Sqrt(d.x) * Mathf.Sign(d.y);
        }

        private static float SdConvexQuad(Vector2 p, Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            return Mathf.Min(SdTriangle(p, a, b, c), SdTriangle(p, a, c, d));
        }

        private static float SdConvexPolygon(Vector2 p, Vector2[] verts)
        {
            int n = verts.Length;
            float minDistSq = float.MaxValue;
            float sign = 1f;

            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                Vector2 e = verts[j] - verts[i];
                Vector2 w = p - verts[i];
                Vector2 b = w - e * Mathf.Clamp01(Vector2.Dot(w, e) / Mathf.Max(0.00001f, Vector2.Dot(e, e)));
                minDistSq = Mathf.Min(minDistSq, Vector2.Dot(b, b));

                bool c1 = p.y >= verts[i].y;
                bool c2 = p.y < verts[j].y;
                bool c3 = e.x * w.y > e.y * w.x;
                if ((c1 && c2 && c3) || (!c1 && !c2 && !c3))
                    sign = -sign;
            }

            return sign * Mathf.Sqrt(minDistSq);
        }

        private static float SdNPointStar(Vector2 p, int points, float rOuter, float rInner)
        {
            float sector = (Mathf.PI * 2f) / points;
            float halfSec = sector * 0.5f;
            float angle = Mathf.Atan2(p.x, p.y); // 0 at +Y (top spike)
            float a = Mathf.Abs(Mathf.Repeat(angle + halfSec, sector) - halfSec);
            float rad = p.magnitude;
            Vector2 q = new Vector2(rad * Mathf.Sin(a), rad * Mathf.Cos(a));

            Vector2 tip = new Vector2(0f, rOuter);
            Vector2 valley = new Vector2(rInner * Mathf.Sin(halfSec), rInner * Mathf.Cos(halfSec));
            Vector2 e = valley - tip;
            Vector2 w = q - tip;
            float t = Mathf.Clamp01(Vector2.Dot(w, e) / Mathf.Max(0.00001f, Vector2.Dot(e, e)));
            float dist = (w - e * t).magnitude;
            float sign = (e.x * w.y - e.y * w.x) >= 0f ? 1f : -1f;
            return dist * sign;
        }

        private static float SdWindPlume(Vector2 p, float startX, float endX, float baseY, float curlRadius, bool curlUp, float stroke)
        {
            // Horizontal tapered wind-stream body
            float tLine = Mathf.Clamp01((p.x - startX) / Mathf.Max(0.001f, endX - startX));
            float lineThickness = Mathf.Lerp(stroke * 0.35f, stroke, Mathf.Sqrt(tLine));
            float dLine = SdSegment(p, new Vector2(startX, baseY), new Vector2(endX, baseY)) - lineThickness;

            // Smooth 240-degree circular curl at the downstream end
            float dir = curlUp ? 1f : -1f;
            Vector2 center = new Vector2(endX, baseY + dir * curlRadius);
            Vector2 rel = p - center;
            float r = rel.magnitude;
            // Angle measured from the join point (0, -dir*curlRadius) sweeping CCW if curlUp, CW if !curlUp
            float ang = Mathf.Atan2(rel.x, -dir * rel.y); // 0 at join, +PI/2 at far right, +PI at top/bottom, +3PI/2 inner hook
            if (ang < 0f) ang += Mathf.PI * 2f;

            const float maxCurlAngle = 4.35f; // ~250 deg graceful anime curl
            float dCurl;
            if (ang <= maxCurlAngle)
            {
                float curlT = ang / maxCurlAngle;
                float curlThick = Mathf.Lerp(stroke, stroke * 0.42f, curlT * curlT);
                dCurl = Mathf.Abs(r - curlRadius) - curlThick;
            }
            else
            {
                Vector2 endCap = center + new Vector2(
                    curlRadius * Mathf.Sin(maxCurlAngle),
                    -dir * curlRadius * Mathf.Cos(maxCurlAngle));
                dCurl = (p - endCap).magnitude - stroke * 0.42f;
            }

            return Mathf.Min(dLine, dCurl);
        }
    }
}
