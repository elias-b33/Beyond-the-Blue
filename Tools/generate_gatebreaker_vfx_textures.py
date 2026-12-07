#!/usr/bin/env python3
"""
Gatebreaker 2K Anime VFX Texture, Flipbook & LUT Generator
==========================================================
Generates all 10 studio-grade 2x-SSAA / analytic-SDF textures for
Beyond the Blue's flagship 5-star Ultimate: DECREE: GATEBREAKER.

Output Directory:
    Assets/_Project/Art/VFX/Textures/Gatebreaker/

Empirical Gacha VFX Rules Enforced:
- Pure crisp high-contrast anime shapes (zero noisy smudge, zero Voronoi bubbles)
- Zero dark outer halos (EDT RGB bleed on alpha-matted flipbooks; clean luminous edges)
- >= 14px strict zero-alpha guard borders on all flipbook cells
- 100% mathematically periodic toroidal seamless fields where required
- Unity UV orientation respected (V=0 at image bottom, V=1 at image top)

LUT Row Layout (T_GB_ColorRamp_LUT.png, 512x64, 8 rows x 8px):
    Row r occupies image pixel rows [(7-r)*8 .. (8-r)*8)
    Unity sample V = (r + 0.5) / 8.0:
      Row 0 (V=0.0625): Solar-Iron Alpha-Body (Daylight ACES-safe)
      Row 1 (V=0.1875): Solar-Iron Additive Spine
      Row 2 (V=0.3125): Electric-Cyan Opposite-Hue Accent
      Row 3 (V=0.4375): Crater Molten Cooling
      Row 4 (V=0.5625): Shatter Exit Cool-Down
      Row 5 (V=0.6875): 5-Star Prismatic Iridescent
      Row 6 (V=0.8125): Cool-Slate Anime Dust Shading
      Row 7 (V=0.9375): Astrolabe Filigree Gold-Cyan
"""

import os
import sys
import time
import math
import numpy as np
from scipy.ndimage import distance_transform_edt, gaussian_filter
from PIL import Image

# ---------------------------------------------------------------------------
# Paths
# ---------------------------------------------------------------------------
REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
OUT_DIR = os.path.join(REPO_ROOT, "Assets", "_Project", "Art", "VFX", "Textures", "Gatebreaker")
DIAG_DIR = os.environ.get("GB_DIAG_DIR", "")

# ---------------------------------------------------------------------------
# Core Math / SDF / Filtering Utilities
# ---------------------------------------------------------------------------
def hex_to_rgb01(hex_str: str) -> np.ndarray:
    h = hex_str.lstrip("#")
    return np.array([int(h[i:i+2], 16) / 255.0 for i in (0, 2, 4)], dtype=np.float32)


def safe_pow(x, p):
    """NaN-proof fractional power clamping negative float32 round-off to 0."""
    return np.power(np.maximum(0.0, x), p).astype(np.float32)


def smoothstep(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0 + 1e-12), 0.0, 1.0)
    return (t * t * (3.0 - 2.0 * t)).astype(np.float32)


def smin(a, b, k):
    """Polynomial smooth minimum for clean organic anime lobe/flame unions."""
    h = np.clip(0.5 + 0.5 * (b - a) / (k + 1e-12), 0.0, 1.0)
    return (b * (1.0 - h) + a * h - k * h * (1.0 - h)).astype(np.float32)


def smax(a, b, k):
    """Polynomial smooth maximum for crisp curved negative-space cutouts."""
    return -smin(-a, -b, k)


def downsample_2x(arr: np.ndarray) -> np.ndarray:
    """Exact 2x2 box-filter downscale (2x SSAA)."""
    if arr.ndim == 2:
        h, w = arr.shape
        return arr.reshape(h // 2, 2, w // 2, 2).mean(axis=(1, 3)).astype(np.float32)
    h, w, c = arr.shape
    return arr.reshape(h // 2, 2, w // 2, 2, c).mean(axis=(1, 3)).astype(np.float32)


def edt_bleed_rgb(rgb: np.ndarray, alpha: np.ndarray, alpha_thresh: float = 0.55, max_dist_px: float = 8.0) -> np.ndarray:
    """
    Fast Euclidean Distance Transform RGB bleed from solid interior pixels
    (alpha >= alpha_thresh) outward up to max_dist_px pixels into semi/transparent
    pixels. Prevents dark bilinear edge halos while leaving alpha strictly untouched.
    """
    opaque = alpha >= alpha_thresh
    if not np.any(opaque) or np.all(opaque):
        return rgb
    dist, indices = distance_transform_edt(~opaque, return_indices=True)
    bled = rgb[indices[0], indices[1]]
    mask = (~opaque) & (dist <= max_dist_px)
    out = rgb.copy()
    out[mask] = bled[mask]
    return out


def make_uv_grid(w: int, h: int):
    """Unity UV grid: u in [0,1] left->right, v in [0,1] bottom->top."""
    u = (np.arange(w, dtype=np.float32) + 0.5) / w
    v = 1.0 - (np.arange(h, dtype=np.float32) + 0.5) / h
    return np.meshgrid(u, v)


def save_rgba_png(path: str, rgba01: np.ndarray):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    clean = np.nan_to_num(rgba01, nan=0.0, posinf=1.0, neginf=0.0)
    u8 = np.clip(np.rint(clean * 255.0), 0, 255).astype(np.uint8)
    Image.fromarray(u8, mode="RGBA").save(path, format="PNG", compress_level=6)


def sample_periodic(img: np.ndarray, x: np.ndarray, y: np.ndarray) -> np.ndarray:
    """Exact toroidal bilinear sampler on a periodic 2D array."""
    h, w = img.shape
    x0 = np.floor(x).astype(np.int32)
    y0 = np.floor(y).astype(np.int32)
    fx = (x - x0).astype(np.float32)
    fy = (y - y0).astype(np.float32)
    x0m = x0 % w
    y0m = y0 % h
    x1m = (x0m + 1) % w
    y1m = (y0m + 1) % h
    return (
        (img[y0m, x0m] * (1.0 - fx) + img[y0m, x1m] * fx) * (1.0 - fy)
        + (img[y1m, x0m] * (1.0 - fx) + img[y1m, x1m] * fx) * fy
    ).astype(np.float32)


def periodic_spectral_field(h: int, w: int, rng, k_min: float, k_max: float, beta: float = 1.6,
                            aniso_x: float = 1.0, aniso_y: float = 1.0):
    """Generate a C-infinity exact periodic 2D scalar field via rfft2."""
    ky = np.fft.fftfreq(h).astype(np.float32) * h
    kx = np.fft.rfftfreq(w).astype(np.float32) * w
    kxg, kyg = np.meshgrid(kx, ky)
    r = np.hypot(kxg * aniso_x, kyg * aniso_y)
    low_cut = smoothstep(k_min * 0.5, k_min * 1.35, r)
    high_cut = 1.0 - smoothstep(k_max * 0.72, k_max * 1.15, r)
    amp = (low_cut * high_cut) / (1.0 + safe_pow(r / max(k_min, 1.0), beta))
    amp[0, 0] = 0.0
    phase = rng.uniform(0.0, 2.0 * np.pi, size=r.shape).astype(np.float32)
    mag = rng.normal(0.0, 1.0, size=r.shape).astype(np.float32)
    spec = amp * mag * (np.cos(phase) + 1j * np.sin(phase))
    field = np.fft.irfft2(spec, s=(h, w)).astype(np.float32)
    std = float(np.std(field)) + 1e-8
    return field / std


def segment_sdf_box(grid_w, grid_h, ax, ay, bx, by, wa, wb, pad_px, sdf_out):
    """
    Evaluate signed distance (dist - interpolated_width) for a tapered line segment
    in pixel coordinates inside its tight bounding box. Updates sdf_out via np.minimum.
    """
    max_w = max(wa, wb) + pad_px
    x0 = max(0, int(math.floor(min(ax, bx) - max_w)))
    x1 = min(grid_w, int(math.ceil(max(ax, bx) + max_w)) + 1)
    y0 = max(0, int(math.floor(min(ay, by) - max_w)))
    y1 = min(grid_h, int(math.ceil(max(ay, by) + max_w)) + 1)
    if x1 <= x0 or y1 <= y0:
        return
    xs = np.arange(x0, x1, dtype=np.float32) + 0.5
    ys = np.arange(y0, y1, dtype=np.float32) + 0.5
    px, py = np.meshgrid(xs, ys)
    abx = bx - ax
    aby = by - ay
    ab2 = abx * abx + aby * aby + 1e-12
    t = np.clip(((px - ax) * abx + (py - ay) * aby) / ab2, 0.0, 1.0)
    cx = ax + t * abx
    cy = ay + t * aby
    d = np.hypot(px - cx, py - cy)
    w = wa + (wb - wa) * t
    sd = d - w
    sub = sdf_out[y0:y1, x0:x1]
    np.minimum(sub, sd, out=sub)


def save_diagnostic_panel(name: str, rgba: np.ndarray, show_channels: bool = True):
    """Optional scratch diagnostic preview (composite or 2x2 R/G/B/A split) for visual QA."""
    if not DIAG_DIR:
        return
    os.makedirs(DIAG_DIR, exist_ok=True)
    h, w, _ = rgba.shape
    scale = 2 if w > 1024 else 1
    img = rgba[::scale, ::scale, :]
    if not show_channels:
        bg = np.array([0.07, 0.08, 0.11], dtype=np.float32)
        comp = img[..., :3] * img[..., 3:4] + bg * (1.0 - img[..., 3:4])
        u8 = np.clip(np.rint(comp * 255.0), 0, 255).astype(np.uint8)
        Image.fromarray(u8, mode="RGB").save(os.path.join(DIAG_DIR, f"diag_{name}.png"))
        return

    sub = img[::2, ::2, :] if (img.shape[0] >= 512) else img
    ph, pw, _ = sub.shape
    canvas = np.zeros((ph * 2 + 4, pw * 2 + 4, 3), dtype=np.float32)
    canvas[:, pw:pw+4, :] = 0.35
    canvas[ph:ph+4, :, :] = 0.35
    r = sub[..., 0:1]
    g = sub[..., 1:2]
    b = sub[..., 2:3]
    a = sub[..., 3:4]
    canvas[0:ph, 0:pw] = np.concatenate([r, r * 0.72, r * 0.55], axis=-1)
    canvas[0:ph, pw+4:pw*2+4] = np.concatenate([g * 0.65, g, g * 0.75], axis=-1)
    canvas[ph+4:ph*2+4, 0:pw] = np.concatenate([b * 0.55, b * 0.85, b], axis=-1)
    canvas[ph+4:ph*2+4, pw+4:pw*2+4] = np.concatenate([a, a, a], axis=-1)
    u8 = np.clip(np.rint(canvas * 255.0), 0, 255).astype(np.uint8)
    Image.fromarray(u8, mode="RGB").save(os.path.join(DIAG_DIR, f"diag_{name}_RGBA.png"))


# ---------------------------------------------------------------------------
# 1. T_GB_ColorRamp_LUT.png (512x64 RGBA, 8 rows x 8px)
# ---------------------------------------------------------------------------
def eval_ramp(stops, u_1d: np.ndarray) -> np.ndarray:
    pos = np.array([s[0] for s in stops], dtype=np.float32)
    cols = np.stack([hex_to_rgb01(s[1]) for s in stops], axis=0)
    out = np.zeros((len(u_1d), 3), dtype=np.float32)
    for ch in range(3):
        out[:, ch] = np.interp(u_1d, pos, cols[:, ch])
    return out


def generate_color_ramp_lut():
    w, h = 512, 64
    u = (np.arange(w, dtype=np.float32) + 0.5) / w
    rows_spec = [
        # Row 0 (V=0.0625): Solar-Iron Alpha-Body (Daylight ACES-safe)
        [(0.00, "#5A040E"), (0.25, "#D8121E"), (0.55, "#FF680A"), (0.82, "#FFD03A"), (0.92, "#FFFBF0"), (1.00, "#FFFBF0")],
        # Row 1 (V=0.1875): Solar-Iron Additive Spine
        [(0.00, "#6A050A"), (0.35, "#6A050A"), (0.60, "#FF7A14"), (0.82, "#FFE264"), (0.90, "#FFFFFF"), (1.00, "#FFFFFF")],
        # Row 2 (V=0.3125): Electric-Cyan Opposite-Hue Accent
        [(0.00, "#082475"), (0.35, "#128CFF"), (0.72, "#48F0FF"), (0.88, "#FFFFFF"), (1.00, "#FFFFFF")],
        # Row 3 (V=0.4375): Crater Molten Cooling
        [(0.00, "#150A0E"), (0.25, "#8F0A14"), (0.52, "#FF5A06"), (0.80, "#FFCE36"), (0.92, "#FFFCE8"), (1.00, "#FFFCE8")],
        # Row 4 (V=0.5625): Shatter Exit Cool-Down
        [(0.00, "#1A080C"), (0.25, "#7A0D18"), (0.55, "#D93E0E"), (0.82, "#FF9B2A"), (1.00, "#FFE8A8")],
        # Row 5 (V=0.6875): 5-Star Prismatic Iridescent
        [(0.00, "#0B2274"), (0.26, "#2CE8FF"), (0.52, "#FF3B9A"), (0.77, "#FFD342"), (0.91, "#FFFFFF"), (1.00, "#FFFFFF")],
        # Row 6 (V=0.8125): Cool-Slate Anime Dust Shading
        [(0.00, "#222A38"), (0.28, "#526073"), (0.56, "#93A2B5"), (0.80, "#C8D2DE"), (1.00, "#EDF2F7")],
        # Row 7 (V=0.9375): Astrolabe Filigree Gold-Cyan
        [(0.00, "#B87818"), (0.38, "#F5BA38"), (0.74, "#FFE684"), (0.94, "#FFFDF2"), (1.00, "#FFFDF2")],
    ]
    rgba = np.ones((h, w, 4), dtype=np.float32)
    for r, stops in enumerate(rows_spec):
        rgb_row = eval_ramp(stops, u)
        # Unity UV.y=0 is bottom of image -> Row r occupies pixel rows [(7-r)*8 .. (8-r)*8)
        y0 = (7 - r) * 8
        y1 = (8 - r) * 8
        rgba[y0:y1, :, :3] = rgb_row[None, :, :]
    path = os.path.join(OUT_DIR, "T_GB_ColorRamp_LUT.png")
    save_rgba_png(path, rgba)
    return path, rgba


# ---------------------------------------------------------------------------
# 2. T_GB_CleaveBrush_2K.png (2048x1024 RGBA, 2x SSAA)
# ---------------------------------------------------------------------------
def generate_cleave_brush():
    W, H = 2048, 1024
    SW, SH = W * 2, H * 2
    u, v = make_uv_grid(SW, SH)

    # Active sickle span U = 0.04..0.96; clean empty margins V > 0.92 and V < 0.10
    u_s = np.clip((u - 0.04) / 0.92, 0.0, 1.0)

    # Smooth unbroken dramatic sickle outer blade curve (ZERO flat clip plateau!)
    # Sweeps gracefully from whip tail (0.04, 0.44) -> razor apex (0.62, 0.878) -> fierce beak tip (0.96, 0.68)
    v_top = (
        0.44
        + 0.425 * np.sin(safe_pow(u_s, 0.78) * np.pi * 0.84)
        + 0.022 * np.sin(u_s * np.pi * 1.15 - 0.25)
    )
    # Verify smooth peak strictly <= 0.885 without clipping!
    # Dynamic sleek halberd-sickle thickness: razor whip tail -> bold curved sweep -> fierce pointed tip
    tail_taper = safe_pow(smoothstep(0.0, 0.36, u_s), 1.25)
    head_taper = safe_pow(1.0 - smoothstep(0.68, 1.0, u_s), 0.72)
    belly = 0.375 * safe_pow(np.sin(safe_pow(u_s, 0.95) * np.pi), 0.86) * (0.42 + 0.62 * tail_taper)
    thickness = (0.008 + belly) * head_taper * smoothstep(0.0, 0.05, u_s)
    v_bot = v_top - thickness

    # Signed distance to main sickle crescent body (negative inside)
    sd_top = v - v_top
    sd_bot = v_bot - v
    sd_ends = np.maximum(0.042 - u, u - 0.958) * 0.72
    sd_body = np.maximum(np.maximum(sd_top, sd_bot), sd_ends)

    # Bold swept-back anime flame bite-outs carving directly INTO the trailing inner edge (v_bot)!
    # Positioned right across v_bot so they open sleek crescent flame notches & teeth trailing backward!
    bite_specs = [
        # (cu, cv_rel_below_top, rx, ry, ang_deg, bend)
        (0.29, 0.24, 0.085, 0.080, -24.0, 0.24),
        (0.45, 0.31, 0.105, 0.115, -28.0, 0.28),
        (0.62, 0.34, 0.108, 0.125, -30.0, 0.26),
        (0.77, 0.29, 0.088, 0.098, -26.0, 0.24),
        (0.87, 0.18, 0.055, 0.055, -22.0, 0.20),
        # Sleek narrow anime speed-cut slits inside mid-trailing half
        (0.51, 0.19, 0.072, 0.022, -12.0, 0.14),
        (0.68, 0.18, 0.068, 0.020,  -8.0, 0.12),
    ]
    sd_bites = np.full_like(u, 10.0)
    for cu, cv_off, rx, ry, ang_deg, bend in bite_specs:
        # Compute local blade top at cu to anchor notches cleanly along the trailing edge
        us_c = max(0.0, min(1.0, (cu - 0.04) / 0.92))
        vt_c = 0.44 + 0.425 * math.sin((us_c ** 0.78) * math.pi * 0.84) + 0.022 * math.sin(us_c * math.pi * 1.15 - 0.25)
        cv = vt_c - cv_off
        ang = math.radians(ang_deg)
        ca, sa = math.cos(ang), math.sin(ang)
        du = (u - cu) * 1.9
        dv = v - cv
        ru = du * ca - dv * sa
        rv = du * sa + dv * ca
        rv_curved = rv + bend * (ru * ru) / (rx + 1e-4)
        d = np.hypot(ru / (rx * 1.9), rv_curved / ry) - 1.0
        sd_bites = np.minimum(sd_bites, d * min(rx, ry))

    sd_body = smax(sd_body, -sd_bites, 0.014)

    # Crisp tapered whip-like speed-filaments streaming off the left tail (U = 0.04..0.44) & trailing wake
    sd_whips = np.full_like(u, 10.0)
    whip_specs = [
        # (u0, u1, v_off, max_half_thick, droop)
        (0.040, 0.46, -0.024, 0.012, 0.032),
        (0.062, 0.40, -0.082, 0.011, 0.055),
        (0.095, 0.36, -0.142, 0.009, 0.072),
        (0.050, 0.32, +0.022, 0.0055, 0.014),  # razor outer supersonic shock-line
        (0.380, 0.82, -0.345, 0.010, 0.028),   # sweeping detached trailing flame ribbon
        (0.540, 0.91, -0.265, 0.008, 0.018),   # secondary trailing razor streamer
    ]
    for u0, u1, v_off, mht, droop in whip_specs:
        tw = np.clip((u - u0) / (u1 - u0), 0.0, 1.0)
        v_arc = v_top + v_off - droop * safe_pow(1.0 - tw, 1.55)
        w_t = mht * safe_pow(np.sin(tw * np.pi), 0.85) * smoothstep(0.0, 0.10, tw) * smoothstep(1.0, 0.90, tw)
        in_u = np.maximum(u0 - u, u - u1) * 0.85
        sd_w = np.maximum(np.abs(v - v_arc) - w_t, in_u)
        sd_whips = np.minimum(sd_whips, sd_w)

    sd_final = smin(sd_body, sd_whips, 0.008)

    # Strict empty margins: V > 0.92, V < 0.10, U < 0.03, U > 0.97
    box_guard = (
        smoothstep(0.025, 0.045, u)
        * smoothstep(0.975, 0.955, u)
        * smoothstep(0.095, 0.125, v)
        * smoothstep(0.925, 0.898, v)
    )

    # R: Razor-sharp dynamic anime sickle body silhouette with bold cel luminance gradation
    aa = 0.0020
    sil_mask = smoothstep(aa, -aa, sd_final) * box_guard
    dist_from_cut = np.clip((v_top - v) / np.maximum(thickness, 0.045), 0.0, 1.5)
    body_grad = 0.48 + 0.52 * np.exp(-dist_from_cut * 1.55)
    body_cel = 0.20 * smoothstep(0.36, 0.20, dist_from_cut)
    R = np.clip(sil_mask * (body_grad + body_cel), 0.0, 1.0)

    # G: Razor Cutting-Edge Core (<=12% thickness & area strictly hugging unbroken outer cutting arc V=0.80..0.88!)
    core_t = np.clip((u - 0.08) / 0.88, 0.0, 1.0)
    core_u_env = smoothstep(0.08, 0.24, u) * smoothstep(0.962, 0.925, u)
    core_half_v = 0.0170 * safe_pow(np.sin(core_t * np.pi), 0.72) * (0.72 + 0.38 * smoothstep(0.22, 0.74, core_t))
    core_center_v = v_top - core_half_v * 0.85 - 0.003
    sd_core = np.abs(v - core_center_v) - core_half_v
    core_shape = smoothstep(0.003, -0.003, sd_core) * core_u_env * sil_mask
    core_needle = np.exp(-((v - core_center_v) / (core_half_v * 0.52 + 1e-4)) ** 2) * core_u_env * sil_mask
    G = np.clip(np.maximum(core_shape * 0.90, core_needle * 1.0), 0.0, 1.0) * box_guard

    # B: Smooth Longitudinal Plasma Flow Streaks along unbroken curved blade streamlines (ZERO grain!)
    s_perp = (v_top - v) * 28.0
    s_along = u * 7.8
    rib1 = 0.5 + 0.5 * np.sin(s_perp * 1.08 + 0.80 * np.sin(s_along * 0.70 + 0.3))
    rib2 = 0.5 + 0.5 * np.sin(s_perp * 2.20 - 0.55 * np.cos(s_along * 1.08 - 0.7))
    rib3 = 0.5 + 0.5 * np.sin(s_perp * 3.85 + 0.35 * np.sin(s_along * 1.50 + 1.1))
    streaks = safe_pow(rib1, 1.8) * 0.55 + safe_pow(rib2, 2.5) * 0.32 + safe_pow(rib3, 3.4) * 0.18
    streaks = smoothstep(0.16, 0.82, streaks)
    flow_env = smoothstep(0.048, -0.008, sd_final) * box_guard
    B = np.clip(streaks * flow_env, 0.0, 1.0)

    # A: Soft tight outer energy corona hugging cutting edge & body (strictly 0 on margins!)
    corona_outer = np.exp(-np.maximum(sd_final, 0.0) / 0.022)
    corona_lead = np.exp(-np.abs(v - v_top) / 0.026) * smoothstep(0.05, 0.22, u) * smoothstep(0.965, 0.915, u)
    margin_zero = (
        smoothstep(0.015, 0.042, u)
        * smoothstep(0.985, 0.958, u)
        * smoothstep(0.080, 0.118, v)
        * smoothstep(0.930, 0.900, v)
    )
    A = np.clip(np.maximum(sil_mask, corona_outer * 0.62 + corona_lead * 0.28) * margin_zero, 0.0, 1.0)

    rgba_ss = np.stack([R, G, B, A], axis=-1)
    rgba = downsample_2x(rgba_ss)
    path = os.path.join(OUT_DIR, "T_GB_CleaveBrush_2K.png")
    save_rgba_png(path, rgba)
    save_diagnostic_panel("CleaveBrush_2K", rgba, show_channels=True)
    return path, rgba


# ---------------------------------------------------------------------------
# 3. T_GB_FiberErosion_Flow_2K.png (2048x2048 RGBA, 100% seamless periodic)
# ---------------------------------------------------------------------------
def generate_fiber_erosion_flow():
    N = 2048
    rng = np.random.default_rng(4021)

    ky = np.fft.fftfreq(N).astype(np.float32) * N
    kx = np.fft.rfftfreq(N).astype(np.float32) * N
    kxg, kyg = np.meshgrid(kx, ky)
    kr = np.hypot(kxg, kyg)

    psi_env = smoothstep(1.5, 4.0, kr) * (1.0 - smoothstep(11.0, 20.0, kr)) / (1.0 + safe_pow(kr / 4.5, 1.75))
    psi_env[0, 0] = 0.0
    psi_phase = rng.uniform(0.0, 2.0 * np.pi, size=kr.shape).astype(np.float32)
    psi_mag = rng.normal(0.0, 1.0, size=kr.shape).astype(np.float32)
    psi_hat = psi_env * psi_mag * (np.cos(psi_phase) + 1j * np.sin(psi_phase))

    # Exact divergence-free velocity: vx = dPsi/dy, vy = -dPsi/dx
    vx = np.fft.irfft2(1j * (2.0 * np.pi * kyg / N) * psi_hat, s=(N, N)).astype(np.float32)
    vy = np.fft.irfft2(-1j * (2.0 * np.pi * kxg / N) * psi_hat, s=(N, N)).astype(np.float32)
    vmax = float(np.percentile(np.hypot(vx, vy), 99.6)) + 1e-8
    flow_u = np.clip(0.5 + 0.46 * (vx / vmax), 0.02, 0.98)
    flow_v = np.clip(0.5 + 0.46 * (vy / vmax), 0.02, 0.98)

    yy, xx = np.mgrid[0:N, 0:N].astype(np.float32)
    warp_x = (vx / vmax) * 78.0
    warp_y = (vy / vmax) * 78.0

    # R: Anisotropic stretched plasma fiber erosion (5:1 stretch along U, crisp ridged ribbons!)
    f1 = periodic_spectral_field(N, N, rng, k_min=10.0, k_max=34.0, beta=1.35, aniso_x=4.8, aniso_y=0.95)
    f2 = periodic_spectral_field(N, N, rng, k_min=24.0, k_max=78.0, beta=1.45, aniso_x=5.2, aniso_y=1.00)
    f3 = periodic_spectral_field(N, N, rng, k_min=55.0, k_max=145.0, beta=1.55, aniso_x=5.5, aniso_y=1.05)

    w1 = sample_periodic(f1, xx + warp_x * 1.15, yy + warp_y * 0.85)
    w2 = sample_periodic(f2, xx + warp_x * 0.80, yy + warp_y * 0.65)
    w3 = sample_periodic(f3, xx + warp_x * 0.45, yy + warp_y * 0.40)

    ridge1 = safe_pow(1.0 - np.abs(np.tanh(w1 * 0.85)), 1.25)
    ridge2 = safe_pow(1.0 - np.abs(np.tanh(w2 * 0.90)), 1.45)
    soft_band = 0.5 + 0.5 * np.tanh(w1 * 0.80 + w2 * 0.35)
    R_raw = 0.48 * ridge1 + 0.24 * ridge2 + 0.20 * soft_band + 0.08 * (0.5 + 0.5 * np.tanh(w3 * 0.9))
    lo, hi = np.percentile(R_raw, [1.5, 98.8])
    R = np.clip((R_raw - lo) / (hi - lo + 1e-8), 0.0, 1.0)
    R = smoothstep(0.02, 0.98, R) * 0.35 + R * 0.65

    # G: Multi-octave organic wispy flame curl mask for dramatic jagged cel bite-outs
    c1 = periodic_spectral_field(N, N, rng, k_min=6.0, k_max=22.0, beta=1.45, aniso_x=2.1, aniso_y=1.0)
    c2 = periodic_spectral_field(N, N, rng, k_min=16.0, k_max=56.0, beta=1.50, aniso_x=1.8, aniso_y=1.0)
    c3 = periodic_spectral_field(N, N, rng, k_min=42.0, k_max=110.0, beta=1.60, aniso_x=1.6, aniso_y=1.0)
    gx1 = xx + warp_x * 1.75
    gy1 = yy + warp_y * 1.75
    wc1 = sample_periodic(c1, gx1, gy1)
    gx2 = gx1 + wc1 * 38.0 + warp_x * 0.75
    gy2 = gy1 - wc1 * 28.0 + warp_y * 0.75
    wc2 = sample_periodic(c2, gx2, gy2)
    wc3 = sample_periodic(c3, gx2 + wc2 * 14.0, gy2 + wc2 * 14.0)

    G_raw = 0.56 * wc1 + 0.30 * wc2 + 0.14 * wc3
    G_lo, G_hi = np.percentile(G_raw, [2.0, 98.5])
    G = np.clip((G_raw - G_lo) / (G_hi - G_lo + 1e-8), 0.0, 1.0)
    G = np.clip(0.55 * smoothstep(0.05, 0.95, G) + 0.45 * G, 0.0, 1.0)

    rgba = np.stack([R, G, flow_u, flow_v], axis=-1).astype(np.float32)
    path = os.path.join(OUT_DIR, "T_GB_FiberErosion_Flow_2K.png")
    save_rgba_png(path, rgba)
    save_diagnostic_panel("FiberErosion_Flow_2K", rgba, show_channels=True)
    return path, rgba


# ---------------------------------------------------------------------------
# 4. T_GB_AstrolabeMeridian_2K.png (2048x2048 RGBA, true 2x SSAA 4096->2048)
# ---------------------------------------------------------------------------
def render_astrolabe_tile_fast(dx: np.ndarray, dy: np.ndarray, px_unit: float):
    """Vectorized 4-fold symmetry-folded SDF evaluation for ultra-fast luxury filigree."""
    r = np.hypot(dx, dy)
    theta = np.arctan2(dy, dx)
    aa = px_unit * 1.15

    def stroke(sd, half_w_px):
        hw = half_w_px * px_unit
        return smoothstep(hw + aa, hw - aa, np.abs(sd))

    def fill(sd):
        return smoothstep(aa, -aa, sd)

    # Folded cardinal coordinates: u_card = max(|dx|,|dy|), v_card = min(|dx|,|dy|)
    adx, ady = np.abs(dx), np.abs(dy)
    u_card = np.maximum(adx, ady)
    v_card = np.minimum(adx, ady)
    # Folded 45-deg intercardinal coordinates: rotate by 45 deg then fold
    rx45 = (adx + ady) * 0.70710678
    ry45 = np.abs(adx - ady) * 0.70710678

    R = np.zeros_like(r)

    # 3 ultra-fine concentric compass hairlines (r=0.88, 0.74, 0.44) + delicate whispers
    card_ang = np.arctan2(v_card, u_card + 1e-7)
    card_gap = smoothstep(math.radians(3.0), math.radians(4.2), card_ang)
    R = np.maximum(R, stroke(r - 0.880, 2.0) * (0.28 + 0.72 * card_gap))
    R = np.maximum(R, stroke(r - 0.863, 0.9) * card_gap)
    R = np.maximum(R, stroke(r - 0.740, 1.55))
    R = np.maximum(R, stroke(r - 0.726, 0.75) * 0.75)
    R = np.maximum(R, stroke(r - 0.440, 1.35))
    R = np.maximum(R, stroke(r - 0.424, 0.75) * 0.72)
    R = np.maximum(R, stroke(r - 0.140, 0.95) * 0.85)

    # 5-deg, 15-deg, and 30-deg precision degree ticks
    for deg_step, r_in, r_out, hw_px, intensity in [
        (5.0, 0.880, 0.898, 0.70, 0.72),
        (15.0, 0.876, 0.909, 0.95, 0.88),
        (30.0, 0.854, 0.924, 1.30, 1.00),
    ]:
        step_rad = math.radians(deg_step)
        a_off = np.abs(np.mod(theta + step_rad * 0.5, step_rad) - step_rad * 0.5)
        t_rad = np.clip((r - r_in) / (r_out - r_in + 1e-6), 0.0, 1.0)
        hw = hw_px * px_unit * (1.0 - 0.55 * t_rad)
        in_rad = smoothstep(r_in - aa, r_in + aa, r) * smoothstep(r_out + aa, r_out - aa, r)
        gap_mask = card_gap if deg_step < 30.0 else 1.0
        R = np.maximum(R, smoothstep(hw + aa, hw - aa, r * a_off) * in_rad * gap_mask * intensity)

    # 3 subtle armillary elliptical meridian orbital arcs
    clip_in = smoothstep(0.882, 0.875, r)
    for ell_ang_deg, ea, eb, hw_px, inten in [
        (32.0, 0.880, 0.340, 1.15, 0.82),
        (-32.0, 0.880, 0.340, 1.15, 0.82),
        (90.0, 0.740, 0.240, 0.95, 0.65),
    ]:
        ca, sa = math.cos(math.radians(ell_ang_deg)), math.sin(math.radians(ell_ang_deg))
        ex = dx * ca + dy * sa
        ey = -dx * sa + dy * ca
        f_val = (ex / ea) ** 2 + (ey / eb) ** 2 - 1.0
        grad = 2.0 * np.hypot(ex / (ea * ea), ey / (eb * eb)) + 1e-6
        R = np.maximum(R, stroke(f_val / grad, hw_px) * clip_in * inten)

    # Ultra-delicate waxing astronomical crescent filigree nested around r=0.44
    sd_c_out = r - 0.440
    sd_c_in = np.hypot(dx - 0.036, dy - 0.020) - 0.416
    sd_crescent = np.maximum(sd_c_out, -sd_c_in)
    R = np.maximum(R, stroke(sd_crescent, 1.15) * 0.92)
    R = np.maximum(R, fill(sd_crescent) * 0.16)  # subtle luxury sheen, stays airy!

    # 4 major cardinal razor-thin diamond needle spires (folded 1-pass!)
    u0, um, u1 = 0.455, 0.555, 0.825
    w_max = 0.0115
    w_env = np.where(
        u_card < um,
        w_max * np.clip((u_card - u0) / (um - u0), 0.0, 1.0),
        w_max * safe_pow(np.clip((u1 - u_card) / (u1 - um), 0.0, 1.0), 1.18),
    )
    in_span = (u_card >= u0 - aa) & (u_card <= u1 + aa)
    sd_needle = np.where(in_span, v_card - w_env, 1.0)
    w_hol = np.where(
        u_card < um,
        (w_max * 0.54) * np.clip((u_card - (u0 + 0.030)) / (um - (u0 + 0.030)), 0.0, 1.0),
        (w_max * 0.54) * np.clip(((u1 - 0.110) - u_card) / ((u1 - 0.110) - um), 0.0, 1.0),
    )
    sd_hol = np.where((u_card >= u0 + 0.030) & (u_card <= u1 - 0.110), v_card - w_hol, 1.0)
    R = np.maximum(R, fill(np.maximum(sd_needle, -sd_hol)))
    R = np.maximum(R, stroke(v_card, 0.75) * smoothstep(u0, u0 + 0.02, u_card) * smoothstep(u1, u1 - 0.02, u_card) * 0.85)

    # 4 minor intercardinal razor darts + tiny circular ring ornament at r=0.74 (folded 1-pass!)
    d0, dm, d1 = 0.610, 0.740, 0.845
    dw_max = 0.0068
    dw_env = np.where(
        rx45 < dm,
        dw_max * np.clip((rx45 - d0) / (dm - d0), 0.0, 1.0),
        dw_max * safe_pow(np.clip((d1 - rx45) / (d1 - dm), 0.0, 1.0), 1.1),
    )
    sd_dart = np.where((rx45 >= d0 - aa) & (rx45 <= d1 + aa), ry45 - dw_env, 1.0)
    R = np.maximum(R, fill(sd_dart) * 0.92)
    dr_orn = np.hypot(rx45 - 0.740, ry45)
    R = np.maximum(R, stroke(dr_orn - 0.028, 0.95) * 0.85)

    # ---- CHANNEL G: Secondary Inner Vernier Ring (r=0.58) + 4 Cardinal Celestial Diamond Stars ----
    G = np.zeros_like(r)
    G = np.maximum(G, stroke(r - 0.580, 1.25))
    step6 = math.radians(6.0)
    a6 = np.abs(np.mod(theta + step6 * 0.5, step6) - step6 * 0.5)
    in_v_tick = smoothstep(0.558 - aa, 0.558 + aa, r) * smoothstep(0.580 + aa, 0.580 - aa, r)
    G = np.maximum(G, smoothstep(0.70 * px_unit + aa, 0.70 * px_unit - aa, r * a6) * in_v_tick * 0.82)

    step30 = math.radians(30.0)
    a30 = np.abs(np.mod(theta + step30 * 0.5, step30) - step30 * 0.5)
    G = np.maximum(G, stroke(r - 0.604, 0.85) * smoothstep(math.radians(9.0), math.radians(8.2), a30) * 0.78)

    # 4 cardinal 4-pt concave celestial stars at r=0.88 (folded 1-pass!)
    lx = np.abs(u_card - 0.880)
    ly = v_card
    ast_c = safe_pow(lx / 0.056 + 1e-7, 0.52) + safe_pow(ly / 0.056 + 1e-7, 0.52) - 1.0
    G = np.maximum(G, smoothstep(0.025, -0.025, ast_c))
    G = np.maximum(G, stroke(np.hypot(lx, ly) - 0.026, 0.75) * 0.72)

    # 4 intercardinal miniature diamond stars on r=0.58 vernier ring (folded 1-pass!)
    ix = np.abs(rx45 - 0.580)
    iy = ry45
    ast_i = safe_pow(ix / 0.024 + 1e-7, 0.55) + safe_pow(iy / 0.024 + 1e-7, 0.55) - 1.0
    G = np.maximum(G, smoothstep(0.04, -0.04, ast_i) * 0.92)

    outer_guard = smoothstep(0.955, 0.935, r)
    return R * outer_guard, G * outer_guard


def generate_astrolabe_meridian():
    N = 2048
    px_unit_2k = 2.0 / N
    R_full = np.zeros((N, N), dtype=np.float32)
    G_full = np.zeros((N, N), dtype=np.float32)

    S = N * 2
    half_s = N
    for qy in range(2):
        for qx in range(2):
            xs = (np.arange(qx * half_s, (qx + 1) * half_s, dtype=np.float32) + 0.5) / S * 2.0 - 1.0
            ys = 1.0 - (np.arange(qy * half_s, (qy + 1) * half_s, dtype=np.float32) + 0.5) / S * 2.0
            dxg, dyg = np.meshgrid(xs, ys)
            rq, gq = render_astrolabe_tile_fast(dxg, dyg, px_unit_2k)
            y0, y1 = qy * (N // 2), (qy + 1) * (N // 2)
            x0, x1 = qx * (N // 2), (qx + 1) * (N // 2)
            R_full[y0:y1, x0:x1] = downsample_2x(rq)
            G_full[y0:y1, x0:x1] = downsample_2x(gq)

    # Exact pixel-center clockwise angular reveal ramp for B (0 at 12 o'clock, clockwise -> 1)
    u2, v2 = make_uv_grid(N, N)
    B_full = (np.mod(np.arctan2(u2 * 2.0 - 1.0, v2 * 2.0 - 1.0), 2.0 * np.pi) / (2.0 * np.pi)).astype(np.float32)

    # Channel A: Delicate tight bloom halo hugging ONLY hairlines (strict 0 in empty air!)
    combined = np.maximum(R_full, G_full)
    halo_tight = gaussian_filter(combined, sigma=4.0) * 1.45
    halo_soft = gaussian_filter(combined, sigma=9.0) * 0.50
    halo = smoothstep(0.015, 0.25, halo_tight + halo_soft) * (halo_tight + halo_soft)
    A_full = np.clip(np.maximum(combined, halo), 0.0, 1.0)
    A_full[A_full < 0.004] = 0.0

    rgba = np.stack([R_full, G_full, B_full, A_full], axis=-1)
    path = os.path.join(OUT_DIR, "T_GB_AstrolabeMeridian_2K.png")
    save_rgba_png(path, rgba)
    save_diagnostic_panel("AstrolabeMeridian_2K", rgba, show_channels=True)
    return path, rgba


# ---------------------------------------------------------------------------
# 5. T_GB_CraterFracture_2K.png (2048x2048 RGBA — organic marble crater + POM)
# ---------------------------------------------------------------------------
def build_jagged_crack(rng, x0, y0, angle, length, n_segs, w_start, w_end, jitter_ang=0.42, max_r=0.84):
    """Recursive-style jagged tectonic rock-fracture polyline in normalized [-1,1] space."""
    pts = [(x0, y0, w_start)]
    cx, cy = x0, y0
    cur_ang = angle
    seg_len = length / n_segs
    for i in range(1, n_segs + 1):
        frac = i / n_segs
        kink = rng.uniform(-jitter_ang, jitter_ang) * (0.65 + 0.65 * rng.random())
        rad_ang = math.atan2(cy, cx) if math.hypot(cx, cy) > 0.05 else angle
        diff = ((rad_ang - cur_ang + np.pi) % (2 * np.pi)) - np.pi
        cur_ang += kink + 0.18 * diff
        step = seg_len * rng.uniform(0.72, 1.32)
        nx = cx + math.cos(cur_ang) * step
        ny = cy + math.sin(cur_ang) * step
        nr = math.hypot(nx, ny)
        if nr > max_r:
            scale = max_r / nr
            nx *= scale
            ny *= scale
        w_base = w_start * ((1.0 - frac) ** 1.15) + w_end * frac
        w_mod = w_base * rng.uniform(0.82, 1.22) if i < n_segs else w_end
        pts.append((nx, ny, w_mod))
        cx, cy = nx, ny
        if nr >= max_r - 0.005:
            break
    return pts


def generate_crater_fracture():
    N = 2048
    rng = np.random.default_rng(7719)

    def to_px(x, y):
        return (x * 0.5 + 0.5) * N, (0.5 - y * 0.5) * N

    primary_polylines = []
    secondary_polylines = []
    tertiary_polylines = []

    # Asymmetric off-center central halberd cleave impact seam!
    cleave_pts = [
        (-0.15, -0.06, 9.5),
        (-0.07, -0.02, 16.0),
        (0.02, 0.03, 18.5),
        (0.11, 0.06, 14.5),
        (0.19, 0.11, 8.0),
    ]
    primary_polylines.append(cleave_pts)

    # 7 genuinely asymmetric primary tectonic faults (ZERO rotational symmetry!)
    primary_angles_deg = [14.0, 68.0, 129.0, 193.0, 246.0, 292.0, 336.0]
    primary_lengths = [0.76, 0.68, 0.80, 0.72, 0.64, 0.66, 0.75]
    primary_origins = [
        (0.11, 0.06), (0.04, 0.04), (-0.06, 0.01),
        (-0.12, -0.04), (-0.02, -0.03), (0.04, -0.02), (0.10, 0.02),
    ]
    for ang_d, plen, (ox, oy) in zip(primary_angles_deg, primary_lengths, primary_origins):
        pts = build_jagged_crack(
            rng, ox, oy, math.radians(ang_d), plen,
            n_segs=11, w_start=rng.uniform(11.0, 14.5), w_end=1.4,
            jitter_ang=0.44, max_r=0.83
        )
        primary_polylines.append(pts)

    # 18 branching secondary zigzag sub-cracks
    for p_idx, poly in enumerate(primary_polylines[1:]):
        n_branches = 3 if p_idx % 2 == 0 else 2
        for b in range(n_branches):
            v_idx = int(rng.integers(1, max(2, len(poly) - 3)))
            vx, vy, vw = poly[v_idx]
            nx, ny, _ = poly[min(v_idx + 1, len(poly) - 1)]
            p_ang = math.atan2(ny - vy, nx - vx)
            side = 1.0 if (b % 2 == 0) else -1.0
            fork_ang = p_ang + side * math.radians(rng.uniform(32.0, 64.0))
            slen = rng.uniform(0.24, 0.44)
            s_pts = build_jagged_crack(
                rng, vx, vy, fork_ang, slen,
                n_segs=7, w_start=max(3.5, vw * 0.62), w_end=1.1,
                jitter_ang=0.48, max_r=0.82
            )
            secondary_polylines.append(s_pts)

    # Shattered polygonal marble-island bridging cracks near center (r = 0.18..0.52)
    n_p = len(primary_angles_deg)
    for i in range(n_p):
        p_a = primary_polylines[1 + i]
        p_b = primary_polylines[1 + ((i + 1) % n_p)]
        for ring_t, w_ring in [(0.26, 5.2), (0.48, 3.2)]:
            ia = min(len(p_a) - 2, max(1, int(ring_t * len(p_a))))
            ib = min(len(p_b) - 2, max(1, int(ring_t * len(p_b))))
            ax, ay, _ = p_a[ia]
            bx, by, _ = p_b[ib]
            if ring_t > 0.40 and rng.random() < 0.30:
                continue
            bridge = [(ax, ay, w_ring)]
            for s in range(1, 4):
                ft = s / 4.0
                mx = ax + (bx - ax) * ft
                my = ay + (by - ay) * ft
                dx_b, dy_b = bx - ax, by - ay
                dl = math.hypot(dx_b, dy_b) + 1e-6
                off = rng.uniform(-0.042, 0.042)
                mx += (-dy_b / dl) * off
                my += (dx_b / dl) * off
                bridge.append((mx, my, w_ring * rng.uniform(0.75, 1.15)))
            bridge.append((bx, by, w_ring * 0.85))
            if ring_t < 0.38:
                secondary_polylines.append(bridge)
            else:
                tertiary_polylines.append(bridge)

    # 24 tertiary hairline stress splinters
    for poly in secondary_polylines:
        if len(poly) < 3:
            continue
        for _ in range(1 + int(rng.random() < 0.35)):
            vi = int(rng.integers(1, len(poly) - 1))
            vx, vy, vw = poly[vi]
            if math.hypot(vx, vy) > 0.72:
                continue
            nx, ny, _ = poly[min(vi + 1, len(poly) - 1)]
            p_ang = math.atan2(ny - vy, nx - vx)
            t_ang = p_ang + rng.choice([-1.0, 1.0]) * math.radians(rng.uniform(28.0, 68.0))
            t_pts = build_jagged_crack(
                rng, vx, vy, t_ang, rng.uniform(0.10, 0.22),
                n_segs=4, w_start=max(2.0, vw * 0.55), w_end=0.9,
                jitter_ang=0.52, max_r=0.84
            )
            tertiary_polylines.append(t_pts)

    sd_prim = np.full((N, N), 1e5, dtype=np.float32)
    sd_sec = np.full((N, N), 1e5, dtype=np.float32)
    sd_tert = np.full((N, N), 1e5, dtype=np.float32)

    for poly in primary_polylines:
        for i in range(len(poly) - 1):
            ax, ay = to_px(poly[i][0], poly[i][1])
            bx, by = to_px(poly[i + 1][0], poly[i + 1][1])
            segment_sdf_box(N, N, ax, ay, bx, by, poly[i][2], poly[i + 1][2], 36.0, sd_prim)

    for poly in secondary_polylines:
        for i in range(len(poly) - 1):
            ax, ay = to_px(poly[i][0], poly[i][1])
            bx, by = to_px(poly[i + 1][0], poly[i + 1][1])
            segment_sdf_box(N, N, ax, ay, bx, by, poly[i][2], poly[i + 1][2], 24.0, sd_sec)

    for poly in tertiary_polylines:
        for i in range(len(poly) - 1):
            ax, ay = to_px(poly[i][0], poly[i][1])
            bx, by = to_px(poly[i + 1][0], poly[i + 1][1])
            segment_sdf_box(N, N, ax, ay, bx, by, poly[i][2], poly[i + 1][2], 14.0, sd_tert)

    u, v = make_uv_grid(N, N)
    dx = u * 2.0 - 1.0
    dy = v * 2.0 - 1.0
    rad = np.hypot(dx, dy)
    chip_noise = periodic_spectral_field(N, N, rng, k_min=28.0, k_max=110.0, beta=1.35)
    fine_rock = periodic_spectral_field(N, N, rng, k_min=70.0, k_max=220.0, beta=1.45)

    sd_prim_c = sd_prim + chip_noise * 2.3 + fine_rock * 0.8
    sd_sec_c = sd_sec + chip_noise * 1.4 + fine_rock * 0.5
    sd_tert_c = sd_tert + chip_noise * 0.7

    rad_fade = smoothstep(0.865, 0.720, rad)

    # R: Crisp jagged crack emission width mask
    em_prim = smoothstep(1.6, -1.6, sd_prim_c)
    em_sec = smoothstep(1.4, -1.4, sd_sec_c) * 0.88
    em_tert = smoothstep(1.2, -1.2, sd_tert_c) * 0.65
    core_heat = 0.78 + 0.22 * smoothstep(0.0, -9.0, sd_prim_c)
    R = np.clip(np.maximum(np.maximum(em_prim * core_heat, em_sec), em_tert) * rad_fade, 0.0, 1.0)

    # G: Smooth Parallax Occlusion Heightmap (1.0 = flat intact marble, 0.0 = deep primary magma chasm!)
    depth_prim = smoothstep(14.0, -5.0, sd_prim_c) * 0.96
    depth_sec = smoothstep(8.5, -3.5, sd_sec_c) * 0.74
    depth_tert = smoothstep(4.5, -2.0, sd_tert_c) * 0.42
    bowl_dip = 0.11 * smoothstep(0.54, 0.08, rad) * (0.85 + 0.15 * np.tanh(chip_noise))
    chasm_depth = np.maximum(np.maximum(depth_prim, depth_sec), depth_tert)
    G = 1.0 - np.clip(np.maximum(chasm_depth, bowl_dip) * smoothstep(0.875, 0.780, rad), 0.0, 1.0)
    G = np.where(rad >= 0.88, 1.0, G).astype(np.float32)

    # B: Torn Marble Lip Bevel Mask
    lip_prim = smoothstep(-0.5, 2.5, sd_prim_c) * smoothstep(16.0, 3.0, sd_prim_c)
    lip_sec = smoothstep(-0.5, 2.0, sd_sec_c) * smoothstep(9.5, 2.2, sd_sec_c) * 0.78
    lip_tert = smoothstep(-0.3, 1.5, sd_tert_c) * smoothstep(5.5, 1.5, sd_tert_c) * 0.48
    facet_mod = 0.68 + 0.32 * smoothstep(-0.8, 1.0, chip_noise * 0.7 + fine_rock * 0.5)
    B = np.clip(np.maximum(np.maximum(lip_prim, lip_sec), lip_tert) * facet_mod * rad_fade, 0.0, 1.0)

    # A: Organic charred basalt scorch + radial blast soot + crisp scattered marble/basalt rubble!
    # Tight jagged soot strictly hugging inner wide chasms (fading along thin outer cracks -> no grey sausages!)
    inner_scorch_weight = smoothstep(0.76, 0.18, rad)
    sd_any = np.minimum(sd_prim_c, sd_sec_c + 5.0)
    soot_tex = smoothstep(-0.9, 1.3, chip_noise * 0.65 + fine_rock * 0.35)
    crack_scorch = np.exp(-np.maximum(sd_any, 0.0) / 18.0) * (0.35 + 0.65 * soot_tex) * inner_scorch_weight
    # Asymmetric directional blast soot streaks radiating from the central cleave!
    ang = np.arctan2(dy, dx)
    streak_field = np.zeros_like(rad)
    for pa_d in primary_angles_deg:
        da = np.abs(((ang - math.radians(pa_d) + np.pi) % (2.0 * np.pi)) - np.pi)
        streak_field = np.maximum(streak_field, np.exp(-(da / 0.19) ** 2))
    blast_soot = streak_field * smoothstep(0.78, 0.08, rad) * (0.28 + 0.58 * soot_tex)
    # Central impact char pocket
    center_char = smoothstep(0.42, 0.06, rad) * (0.45 + 0.55 * soot_tex)

    # 210 crisp scattered angular stone rubble chips & fractured marble splinters
    rubble = np.zeros((N, N), dtype=np.float32)
    for _ in range(210):
        rr = rng.uniform(0.08, 0.78)
        ra = rng.uniform(0.0, 2.0 * np.pi)
        px_c, py_c = to_px(rr * math.cos(ra), rr * math.sin(ra))
        rad_p = rng.uniform(2.5, 10.5) * (1.20 - 0.58 * rr)
        x0 = max(0, int(px_c - rad_p - 3))
        x1 = min(N, int(px_c + rad_p + 4))
        y0 = max(0, int(py_c - rad_p - 3))
        y1 = min(N, int(py_c + rad_p + 4))
        if x1 <= x0 or y1 <= y0:
            continue
        xs = np.arange(x0, x1, dtype=np.float32) - px_c
        ys = np.arange(y0, y1, dtype=np.float32) - py_c
        gx, gy = np.meshgrid(xs, ys)
        rot = rng.uniform(0.0, np.pi)
        rx = gx * math.cos(rot) + gy * math.sin(rot)
        ry = (-gx * math.sin(rot) + gy * math.cos(rot)) * rng.uniform(1.1, 2.1)
        d_peb = 0.60 * np.hypot(rx, ry) + 0.40 * (np.abs(rx) + np.abs(ry))
        chip = smoothstep(rad_p + 1.0, rad_p - 1.0, d_peb) * rng.uniform(0.68, 1.0)
        np.maximum(rubble[y0:y1, x0:x1], chip, out=rubble[y0:y1, x0:x1])

    scorch_rad_fade = smoothstep(0.875, 0.660, rad)
    A = np.clip(np.maximum(np.maximum(np.maximum(crack_scorch * 0.90, blast_soot * 0.62), center_char * 0.72), rubble) * scorch_rad_fade, 0.0, 1.0)
    A = np.where(rad >= 0.88, 0.0, A).astype(np.float32)

    rgba = np.stack([R, G, B, A], axis=-1)
    path = os.path.join(OUT_DIR, "T_GB_CraterFracture_2K.png")
    save_rgba_png(path, rgba)
    save_diagnostic_panel("CraterFracture_2K", rgba, show_channels=True)
    return path, rgba


# ---------------------------------------------------------------------------
# 6. T_GB_PlasmaPillar_Stepped_4x4.png (2048x2048 RGBA, 4x4=16 cells of 512x512)
# ---------------------------------------------------------------------------
def eval_flame_tongue_sdf(u, v, x0, v0, v1, bend1, bend2, w_base, tip_curl):
    """NaN-proof analytic SDF of a sweeping S-curved tapered anime plasma flame tongue."""
    t = np.clip((v - v0) / (v1 - v0 + 1e-6), 0.0, 1.0)
    x_spine = (
        x0
        + bend1 * np.sin(t * np.pi * 1.15)
        + bend2 * np.sin(t * np.pi * 2.25 + 0.6)
        + tip_curl * safe_pow(t, 2.4)
    )
    # Roaring flame profile: full rounded-flare base -> sleek leaping waist -> razor pointed flame tip!
    s_env = safe_pow(np.sin(safe_pow(t, 0.65) * np.pi), 0.76)
    w_t = w_base * s_env * (1.0 - 0.28 * t) * smoothstep(0.0, 0.12, t)
    dv_out = np.maximum(v0 - v, v - v1)
    dx_abs = np.abs(u - x_spine)
    return np.maximum(dx_abs - w_t, dv_out * 0.85)


def render_plasma_cell(frame_idx: int, cell_sz: int, rng):
    """
    Render one 512x512 stepped anime plasma pillar cell:
    - Frames 0..11: roaring upward plasma plumes with 30-45% hollow negative-space windows
    - Frames 12..15: 4-stage drawn shattering & eroding exit
    Strict >=16px zero-alpha guard border on all 4 sides!
    """
    u, v = make_uv_grid(cell_sz, cell_sz)
    border_px = 16
    safe_mask = np.zeros((cell_sz, cell_sz), dtype=np.float32)
    safe_mask[border_px:cell_sz - border_px, border_px:cell_sz - border_px] = 1.0
    guard = (
        smoothstep(16.0 / cell_sz, 24.0 / cell_sz, u)
        * smoothstep(1.0 - 16.0 / cell_sz, 1.0 - 24.0 / cell_sz, u)
        * smoothstep(16.0 / cell_sz, 24.0 / cell_sz, v)
        * smoothstep(1.0 - 16.0 / cell_sz, 1.0 - 24.0 / cell_sz, v)
        * safe_mask
    )

    ph = frame_idx * 1.97
    uw = u + 0.020 * np.sin(v * 9.5 + ph) + 0.009 * np.cos(v * 16.5 - ph * 1.3)
    vw = v + 0.010 * np.sin(u * 11.0 + ph * 0.9)

    sd_body = np.full((cell_sz, cell_sz), 10.0, dtype=np.float32)
    sd_inner = np.full((cell_sz, cell_sz), 10.0, dtype=np.float32)

    if frame_idx < 12:
        # ---- ROARING UPWARD ANIME PLASMA TONGUES (Frames 0-11) ----
        # 7 tall, roaring, interlocking anime flame tongues sweeping from v=0.05 up to v=0.93!
        n_tongues = 7
        base_xs = np.linspace(0.14, 0.86, n_tongues) + rng.uniform(-0.055, 0.055, size=n_tongues)
        for ti in range(n_tongues):
            x0 = float(np.clip(base_xs[ti], 0.12, 0.88))
            center_bias = 1.0 - 0.45 * abs(x0 - 0.5) * 2.0
            v0 = rng.uniform(0.045, 0.115)
            v1 = rng.uniform(0.72, 0.945) * (0.86 + 0.16 * center_bias)
            v1 = min(0.950, max(v0 + 0.48, v1))
            bend1 = rng.uniform(-0.085, 0.085)
            bend2 = rng.uniform(-0.042, 0.042)
            tip_curl = rng.uniform(-0.075, 0.075)
            w_base = rng.uniform(0.078, 0.118) * (0.86 + 0.28 * center_bias)
            sd_t = eval_flame_tongue_sdf(uw, vw, x0, v0, v1, bend1, bend2, w_base, tip_curl)
            sd_body = smin(sd_body, sd_t, 0.024)

            sd_in = eval_flame_tongue_sdf(
                uw, vw, x0, v0 + 0.025, v1 - 0.045, bend1 * 0.95, bend2 * 0.85, w_base * 0.42, tip_curl * 0.90
            )
            sd_inner = smin(sd_inner, sd_in, 0.012)

            # Secondary roaring curved flame-horn lick branching off tongue
            if rng.random() < 0.78:
                lv0 = v0 + (v1 - v0) * rng.uniform(0.20, 0.48)
                lv1 = min(0.945, lv0 + rng.uniform(0.22, 0.40))
                side = rng.choice([-1.0, 1.0])
                sd_lick = eval_flame_tongue_sdf(
                    uw, vw, x0 + side * 0.032, lv0, lv1,
                    side * rng.uniform(0.045, 0.095), rng.uniform(-0.02, 0.02),
                    w_base * 0.48, side * rng.uniform(0.035, 0.075)
                )
                sd_body = smin(sd_body, sd_lick, 0.016)

        # Carve 5-7 crisp curved negative-space HOLLOW WINDOWS (35-45% open air so CoreSpine blazes through!)
        n_holes = int(rng.integers(5, 8))
        sd_holes = np.full((cell_sz, cell_sz), 10.0, dtype=np.float32)
        for _ in range(n_holes):
            hx = rng.uniform(0.20, 0.80)
            hy = rng.uniform(0.18, 0.74)
            hrx = rng.uniform(0.042, 0.075)
            hry = rng.uniform(0.095, 0.195)
            skew = rng.uniform(-0.32, 0.32)
            du = (uw - hx) - skew * (vw - hy)
            dv = vw - hy
            taper_y = 1.0 - 0.35 * np.clip(dv / hry, -0.8, 0.8)
            d_eye = np.hypot(du / (hrx * taper_y), dv / hry) - 1.0
            sd_holes = np.minimum(sd_holes, d_eye * min(hrx, hry))
        sd_body = smax(sd_body, -sd_holes, 0.015)
        sd_inner = smax(sd_inner, -(sd_holes - 0.010), 0.010)

        # 6-9 detached sharp leaping anime flame droplets & crescent licks whipping off upper tips
        for _ in range(int(rng.integers(6, 10))):
            dx0 = rng.uniform(0.13, 0.87)
            dv0 = rng.uniform(0.56, 0.80)
            dv1 = min(0.950, dv0 + rng.uniform(0.09, 0.17))
            sd_drop = eval_flame_tongue_sdf(
                uw, vw, dx0, dv0, dv1, rng.uniform(-0.032, 0.032), 0.0, rng.uniform(0.014, 0.026), rng.uniform(-0.035, 0.035)
            )
            sd_body = np.minimum(sd_body, sd_drop)

    elif frame_idx == 12:
        # ---- EXIT STAGE 1 (Cell 12): Pillar rips into 10 sharp roaring vertical tear-ribbons ----
        for si in range(10):
            x0 = 0.13 + si * 0.082 + rng.uniform(-0.022, 0.022)
            v0 = rng.uniform(0.07, 0.28)
            v1 = min(0.945, v0 + rng.uniform(0.42, 0.68))
            sd_s = eval_flame_tongue_sdf(
                uw, vw, x0, v0, v1, rng.uniform(-0.048, 0.048), rng.uniform(-0.022, 0.022),
                rng.uniform(0.028, 0.046), rng.uniform(-0.045, 0.045)
            )
            sd_body = np.minimum(sd_body, sd_s)
            sd_in = eval_flame_tongue_sdf(
                uw, vw, x0, v0 + 0.03, v1 - 0.04, rng.uniform(-0.04, 0.04), 0.0,
                rng.uniform(0.011, 0.020), 0.0
            )
            sd_inner = np.minimum(sd_inner, sd_in)

    elif frame_idx == 13:
        # ---- EXIT STAGE 2 (Cell 13): Shatters into ~22 floating angular anime flame shards ----
        for _ in range(22):
            cx = rng.uniform(0.14, 0.86)
            cy = rng.uniform(0.14, 0.88)
            len_y = rng.uniform(0.08, 0.20)
            wid_x = rng.uniform(0.015, 0.032)
            tilt = rng.uniform(-0.26, 0.26)
            du = (uw - cx) * math.cos(tilt) - (vw - cy) * math.sin(tilt)
            dv = (uw - cx) * math.sin(tilt) + (vw - cy) * math.cos(tilt)
            d_sh = np.abs(du) / wid_x + np.abs(dv) / (len_y * 0.55) - 1.0
            sd_sh = d_sh * wid_x
            sd_body = np.minimum(sd_body, sd_sh)
            sd_inner = np.minimum(sd_inner, sd_sh + 0.006)

    elif frame_idx == 14:
        # ---- EXIT STAGE 3 (Cell 14): Thins to hairline vertical light-threads & sharp embers ----
        for _ in range(18):
            cx = rng.uniform(0.14, 0.86)
            v0 = rng.uniform(0.12, 0.66)
            v1 = min(0.93, v0 + rng.uniform(0.14, 0.30))
            sd_h = eval_flame_tongue_sdf(
                u, v, cx, v0, v1, rng.uniform(-0.018, 0.018), 0.0, rng.uniform(0.009, 0.016), 0.0
            )
            sd_body = np.minimum(sd_body, sd_h)
            sd_inner = np.minimum(sd_inner, sd_h + 0.003)
        for _ in range(10):
            cx = rng.uniform(0.16, 0.84)
            cy = rng.uniform(0.16, 0.88)
            sr = rng.uniform(0.013, 0.024)
            d_dm = (np.abs(u - cx) + np.abs(v - cy)) - sr
            sd_body = np.minimum(sd_body, d_dm)
            sd_inner = np.minimum(sd_inner, d_dm + 0.004)

    else:
        # ---- EXIT STAGE 4 (Cell 15): Dissolves into delicate terminal wisps & 4-pt sparkle motes ----
        for _ in range(14):
            cx = rng.uniform(0.15, 0.85)
            cy = rng.uniform(0.18, 0.88)
            if rng.random() < 0.52:
                sx = rng.uniform(0.006, 0.011)
                sy = rng.uniform(0.035, 0.085)
                sd_w = (np.hypot((u - cx) / sx, (v - cy) / sy) - 1.0) * sx
            else:
                sr = rng.uniform(0.018, 0.032)
                sd_w = (safe_pow(np.abs(u - cx) / sr + 1e-6, 0.55) + safe_pow(np.abs(v - cy) / sr + 1e-6, 0.55) - 1.0) * sr
            sd_body = np.minimum(sd_body, sd_w)
            sd_inner = np.minimum(sd_inner, sd_w + 0.002)

    aa = 1.6 / cell_sz
    A = smoothstep(aa, -aa, sd_body) * guard
    A[A < 0.003] = 0.0

    # R: Crisp cel silhouette body (rich fiery cel-step intensity)
    vert_heat = 0.68 + 0.32 * smoothstep(0.94, 0.16, v)
    depth_heat = 0.60 + 0.40 * smoothstep(0.0, -0.025, sd_body)
    R = np.clip(vert_heat * depth_heat, 0.45, 1.0) * (A > 0.01).astype(np.float32)

    # G: Bright inner flame tongue highlights
    G = smoothstep(aa * 1.2, -aa * 1.2, sd_inner) * guard

    # B: Sharp cel-step edge rim tracing outer contours AND hollow negative-space windows!
    rim_width = 0.011
    rim_band = smoothstep(aa, -aa, sd_body) * smoothstep(-rim_width - aa, -rim_width + aa, sd_body)
    B = np.clip(rim_band * guard, 0.0, 1.0)

    # EDT RGB bleed strictly inside safe cell border -> ZERO dark bilinear edge fringes!
    rgb = np.stack([R, G, B], axis=-1)
    rgb_bled = edt_bleed_rgb(rgb, A, alpha_thresh=0.55, max_dist_px=7.0)
    rgb_bled *= safe_mask[..., None]

    return np.concatenate([rgb_bled, A[..., None]], axis=-1)


def generate_plasma_pillar_flipbook():
    N = 2048
    cell = N // 4
    atlas = np.zeros((N, N, 4), dtype=np.float32)
    rng = np.random.default_rng(9104)
    for idx in range(16):
        row = idx // 4
        col = idx % 4
        atlas[row * cell:(row + 1) * cell, col * cell:(col + 1) * cell] = render_plasma_cell(idx, cell, rng)
    path = os.path.join(OUT_DIR, "T_GB_PlasmaPillar_Stepped_4x4.png")
    save_rgba_png(path, atlas)
    save_diagnostic_panel("PlasmaPillar_Stepped_4x4", atlas, show_channels=True)
    return path, atlas


# ---------------------------------------------------------------------------
# 7. T_GB_LightningArc_4x2.png (2048x1024 RGBA, 4x2=8 cells of 512x512)
# ---------------------------------------------------------------------------
def build_lightning_polyline(rng, x0, y0, x1, y1, depth, disp_scale, w0, w1):
    """Recursive midpoint-displacement crooked jagged anime lightning bolt."""
    pts = [(x0, y0), (x1, y1)]
    scale = disp_scale
    for _ in range(depth):
        new_pts = [pts[0]]
        for i in range(len(pts) - 1):
            ax, ay = pts[i]
            bx, by = pts[i + 1]
            t = rng.uniform(0.34, 0.66)
            mx = ax + (bx - ax) * t
            my = ay + (by - ay) * t
            dx, dy = bx - ax, by - ay
            L = math.hypot(dx, dy) + 1e-6
            nx, ny = -dy / L, dx / L
            off = rng.uniform(-1.0, 1.0) * scale * (0.45 + 0.55 * abs(rng.normal(0, 0.72)))
            mx += nx * off
            my += ny * off
            new_pts.append((mx, my))
            new_pts.append((bx, by))
        pts = new_pts
        scale *= 0.55
    out = []
    n = len(pts)
    for i, (px, py) in enumerate(pts):
        f = i / max(1, n - 1)
        env = max(0.0, math.sin(f * math.pi)) ** 0.40
        w = (w0 * (1.0 - f) + w1 * f) * (0.35 + 0.65 * env) * rng.uniform(0.75, 1.25)
        out.append((px, py, max(0.85, w)))
    return out


def render_lightning_cell(frame_idx: int, cell_sz: int, rng):
    """
    Render one 512x512 razor-sharp crooked jagged anime lightning cell!
    Matches PROOF_board.jpg gacha lightning: crisp angular S-elbows, delicate forked twigs,
    tight luminous electric-cyan glow (zero bloated fog, zero flat ceiling clamp, zero dark halo!).
    """
    border_px = 16
    pad_y = 40.0
    pad_x = 56.0

    # Dramatic varied bottom->top anchor offsets so every cell has bold S-elbow choreography!
    x_bot = rng.uniform(cell_sz * 0.30, cell_sz * 0.70)
    x_top = rng.uniform(cell_sz * 0.28, cell_sz * 0.72)
    y_bot = cell_sz - pad_y - rng.uniform(2.0, 14.0)
    y_top = pad_y + rng.uniform(2.0, 14.0)

    main_pts = build_lightning_polyline(
        rng, x_bot, y_bot, x_top, y_top,
        depth=5, disp_scale=cell_sz * 0.175, w0=3.9, w1=2.9
    )
    # Softly re-scale interior X/Y rather than flat-clipping so bolts NEVER bend flat against borders!
    xs = [p[0] for p in main_pts]
    ys = [p[1] for p in main_pts]
    xmin, xmax = min(xs), max(xs)
    ymin, ymax = min(ys), max(ys)
    x_lo, x_hi = pad_x, cell_sz - pad_x
    y_lo, y_hi = pad_y, cell_sz - pad_y

    def fit_pt(px, py):
        if xmax > x_hi or xmin < x_lo:
            sx = (x_hi - x_lo) / max(1.0, xmax - xmin)
            px = x_lo + (px - xmin) * min(1.0, sx)
        if ymax > y_hi or ymin < y_lo:
            sy = (y_hi - y_lo) / max(1.0, ymax - ymin)
            py = y_lo + (py - ymin) * min(1.0, sy)
        return px, py

    main_pts = [(*fit_pt(px, py), w) for (px, py, w) in main_pts]

    # 4-5 razor-thin asymmetric forked branches (respecting safe margins so ZERO ceiling flattening!)
    branches = []
    n_forks = int(rng.integers(4, 6))
    # Pick forks distributed nicely along the trunk (avoid top-most 5 vertices so branches don't hit top edge!)
    cand = np.arange(4, len(main_pts) - 6)
    fork_indices = rng.choice(cand, size=min(n_forks, len(cand)), replace=False)
    for fi in fork_indices:
        fx, fy, fw = main_pts[fi]
        side = rng.choice([-1.0, 1.0])
        # Angle outward-upward or outward-sideways depending on height so fork stays cleanly inside!
        base_ang = -math.pi * 0.5 + side * math.radians(rng.uniform(35.0, 78.0))
        if fy < 130.0:
            base_ang = (0.0 if side > 0 else math.pi) + rng.uniform(-0.35, 0.35)
        max_len_y = max(35.0, (fy - 44.0) / max(0.25, abs(math.sin(base_ang))))
        max_len_x = max(35.0, ((cell_sz - 44.0 - fx) if math.cos(base_ang) > 0 else (fx - 44.0)) / max(0.25, abs(math.cos(base_ang))))
        flen = min(rng.uniform(cell_sz * 0.14, cell_sz * 0.27), max_len_x * 0.88, max_len_y * 0.88)
        if flen < 32.0:
            continue
        ex = fx + math.cos(base_ang) * flen
        ey = fy + math.sin(base_ang) * flen
        b_pts = build_lightning_polyline(rng, fx, fy, ex, ey, depth=3, disp_scale=flen * 0.22, w0=fw * 0.52, w1=0.65)
        # Keep branch vertices naturally inside [36, cell_sz-36]
        b_pts = [(min(cell_sz - 36.0, max(36.0, px)), min(cell_sz - 36.0, max(36.0, py)), w) for (px, py, w) in b_pts]
        branches.append(b_pts)
        # Crisp secondary micro-twig
        if rng.random() < 0.55 and len(b_pts) >= 4:
            ti = len(b_pts) // 2
            tx, ty, tw = b_pts[ti]
            tang = base_ang + rng.choice([-1.0, 1.0]) * math.radians(rng.uniform(28.0, 56.0))
            tlen = min(flen * 0.48, 56.0)
            tex = min(cell_sz - 34.0, max(34.0, tx + math.cos(tang) * tlen))
            tey = min(cell_sz - 34.0, max(34.0, ty + math.sin(tang) * tlen))
            t_pts = build_lightning_polyline(rng, tx, ty, tex, tey, depth=2, disp_scale=tlen * 0.20, w0=tw * 0.55, w1=0.55)
            branches.append(t_pts)

    sd_main = np.full((cell_sz, cell_sz), 1e4, dtype=np.float32)
    for i in range(len(main_pts) - 1):
        ax, ay, wa = main_pts[i]
        bx, by, wb = main_pts[i + 1]
        segment_sdf_box(cell_sz, cell_sz, ax, ay, bx, by, wa, wb, 32.0, sd_main)

    sd_fork = np.full((cell_sz, cell_sz), 1e4, dtype=np.float32)
    for b_pts in branches:
        for i in range(len(b_pts) - 1):
            ax, ay, wa = b_pts[i]
            bx, by, wb = b_pts[i + 1]
            segment_sdf_box(cell_sz, cell_sz, ax, ay, bx, by, wa, wb, 20.0, sd_fork)

    # 12 tiny sharp floating electric micro-sparks near bolt elbows
    sd_sparks = np.full((cell_sz, cell_sz), 1e4, dtype=np.float32)
    for _ in range(12):
        ri = int(rng.integers(2, len(main_pts) - 2))
        sx, sy, _ = main_pts[ri]
        sx = min(cell_sz - 34.0, max(34.0, sx + rng.uniform(-58.0, 58.0)))
        sy = min(cell_sz - 34.0, max(34.0, sy + rng.uniform(-34.0, 34.0)))
        ang = rng.uniform(0.0, np.pi)
        slen = rng.uniform(4.0, 14.0)
        segment_sdf_box(
            cell_sz, cell_sz,
            sx - math.cos(ang) * slen * 0.5, sy - math.sin(ang) * slen * 0.5,
            sx + math.cos(ang) * slen * 0.5, sy + math.sin(ang) * slen * 0.5,
            1.0, 0.45, 9.0, sd_sparks
        )

    u, v = make_uv_grid(cell_sz, cell_sz)
    guard = (
        smoothstep(16.0 / cell_sz, 32.0 / cell_sz, u)
        * smoothstep(1.0 - 16.0 / cell_sz, 1.0 - 32.0 / cell_sz, u)
        * smoothstep(16.0 / cell_sz, 32.0 / cell_sz, v)
        * smoothstep(1.0 - 16.0 / cell_sz, 1.0 - 32.0 / cell_sz, v)
    )
    guard[:border_px, :] = 0.0
    guard[-border_px:, :] = 0.0
    guard[:, :border_px] = 0.0
    guard[:, -border_px:] = 0.0

    # G: <=15% razor pure-white bolt spine!
    G_main = smoothstep(1.3, -0.7, sd_main)
    G_fork_heart = smoothstep(0.5, -0.7, sd_fork) * 0.65
    G = np.clip(np.maximum(G_main, G_fork_heart) * guard, 0.0, 1.0)

    # B: Razor forked micro-branches + crackle micro-sparks
    B_fork = smoothstep(1.3, -0.7, sd_fork) + np.exp(-np.maximum(sd_fork, 0.0) / 4.0) * 0.42
    B_sparks = smoothstep(1.1, -0.5, sd_sparks) + np.exp(-np.maximum(sd_sparks, 0.0) / 2.6) * 0.40
    B = np.clip(np.maximum(B_fork, B_sparks) * guard, 0.0, 1.0)

    # R: Tight, crisp electric-cyan glow envelope (ZERO bloated fog, ZERO dark halo!)
    d_comb = np.minimum(sd_main, sd_fork + 1.8)
    glow_inner = np.exp(-np.maximum(d_comb, 0.0) / 5.5) * 0.88
    glow_outer = np.exp(-safe_pow(np.maximum(d_comb, 0.0) / 13.5, 1.65)) * 0.42
    R = np.clip(np.maximum(G_main, glow_inner + glow_outer + B_sparks * 0.65) * guard, 0.0, 1.0)

    A = np.clip(np.maximum(np.maximum(R, G), B), 0.0, 1.0)
    A[A < 0.004] = 0.0
    zero_b = (A > 0.0).astype(np.float32)
    return np.stack([R * zero_b, G * zero_b, B * zero_b, A], axis=-1)


def generate_lightning_arc_flipbook():
    W, H = 2048, 1024
    cell = 512
    atlas = np.zeros((H, W, 4), dtype=np.float32)
    rng = np.random.default_rng(31418)
    for idx in range(8):
        row = idx // 4
        col = idx % 4
        atlas[row * cell:(row + 1) * cell, col * cell:(col + 1) * cell] = render_lightning_cell(idx, cell, rng)
    path = os.path.join(OUT_DIR, "T_GB_LightningArc_4x2.png")
    save_rgba_png(path, atlas)
    save_diagnostic_panel("LightningArc_4x2", atlas, show_channels=True)
    return path, atlas


# ---------------------------------------------------------------------------
# 8. T_GB_AnimeSmokeDust_4x4.png (2048x2048 RGBA, 4x4=16 cells, f15=exact 0)
# ---------------------------------------------------------------------------
def render_smoke_cell(frame_idx: int, cell_sz: int):
    """
    Authentic stylized anime/RELL neutral cool-slate dust/smoke burst!
    - Dynamically ASYMMETRIC billowing cel cloud lobes (zero mirror-symmetry!)
    - Frames 0-6: Snappy monotonic expansion
    - Frames 7-14: Sweeping curved C-comma erosion (ZERO thin O-ring artifacts!)
    - Frame 15: EXACT 0 alpha everywhere!
    - 3-tone top-lit cel shading: R=top-lit bright, G=mid-tone body, B=deep underside shadow, A=crisp cel alpha
    """
    if frame_idx == 15:
        return np.zeros((cell_sz, cell_sz, 4), dtype=np.float32)

    border_px = 16
    u, v = make_uv_grid(cell_sz, cell_sz)
    safe_mask = np.zeros((cell_sz, cell_sz), dtype=np.float32)
    safe_mask[border_px:cell_sz - border_px, border_px:cell_sz - border_px] = 1.0
    guard = (
        smoothstep(16.0 / cell_sz, 22.0 / cell_sz, u)
        * smoothstep(1.0 - 16.0 / cell_sz, 1.0 - 22.0 / cell_sz, u)
        * smoothstep(16.0 / cell_sz, 22.0 / cell_sz, v)
        * smoothstep(1.0 - 16.0 / cell_sz, 1.0 - 22.0 / cell_sz, v)
        * safe_mask
    )

    if frame_idx <= 6:
        # Snappy burst curve with strong visible steps between every frame!
        exp_t = [0.06, 0.24, 0.44, 0.63, 0.79, 0.91, 1.00][frame_idx]
        erode_t = 0.0
    else:
        exp_t = 1.0 + 0.14 * ((frame_idx - 6) / 8.0)
        # Smooth paced erosion so f14 still holds 3 crisp visible anime commas before f15=0!
        erode_t = [0.14, 0.27, 0.40, 0.53, 0.65, 0.76, 0.85, 0.92][frame_idx - 7]

    # Asymmetric billowing anime dust puffs (dominant left-up crown + rolling right shoulder + varied side curls!)
    # (bx, by, gx, gy, r0, r1, z_ord)
    lobe_defs = [
        # Dominant hero rising crest (slightly left-of-center for dynamic anime asymmetry!)
        (0.47, 0.15, -0.04, 0.49, 0.088, 0.205, 1.05),
        # Tall right-upper billowing plume
        (0.56, 0.17,  0.14, 0.43, 0.072, 0.172, 0.98),
        # High left-crown accent puff
        (0.39, 0.16, -0.15, 0.36, 0.066, 0.152, 0.92),
        # Sweeping upper-right curl bead
        (0.62, 0.15,  0.22, 0.29, 0.056, 0.132, 0.88),
        # Lower-left heavy rolling impact curl
        (0.35, 0.12, -0.22, 0.18, 0.068, 0.148, 0.76),
        # Lower-right agile blast curl
        (0.63, 0.12,  0.21, 0.14, 0.062, 0.135, 0.78),
        # Far-left detached shoulder puff
        (0.29, 0.11, -0.18, 0.29, 0.046, 0.105, 0.82),
        # Mid-body connecting volume
        (0.48, 0.13,  0.02, 0.25, 0.074, 0.155, 0.85),
        # Low front-left anchor puff
        (0.42, 0.10, -0.09, 0.08, 0.058, 0.112, 0.65),
        # Low front-right anchor puff
        (0.57, 0.10,  0.10, 0.07, 0.054, 0.104, 0.68),
    ]

    drift_y = 0.065 * erode_t
    sd_union = np.full((cell_sz, cell_sz), 10.0, dtype=np.float32)
    w_sum = np.full((cell_sz, cell_sz), 1e-6, dtype=np.float32)
    nx_sum = np.zeros((cell_sz, cell_sz), dtype=np.float32)
    ny_sum = np.zeros((cell_sz, cell_sz), dtype=np.float32)
    nz_sum = np.zeros((cell_sz, cell_sz), dtype=np.float32)
    d_first = np.full((cell_sz, cell_sz), 10.0, dtype=np.float32)
    d_second = np.full((cell_sz, cell_sz), 10.0, dtype=np.float32)

    shrink_late = max(0.50, 1.0 - 0.42 * safe_pow(erode_t, 1.25))
    for i, (bx, by, gx, gy, r0, r1, z_ord) in enumerate(lobe_defs):
        cx = bx + gx * exp_t + 0.012 * math.sin(frame_idx * 0.8 + i * 1.7)
        cy = by + gy * exp_t + drift_y
        cx += (cx - 0.50) * 0.16 * erode_t
        rad = (r0 + (r1 - r0) * min(1.0, exp_t)) * shrink_late
        cx = min(0.84, max(0.16, cx))
        cy = min(0.82, max(0.12, cy))

        dx = u - cx
        dy = v - cy
        dist = np.hypot(dx, dy)
        sd_i = dist - rad
        sd_union = smin(sd_union, sd_i, 0.025)

        swap = sd_i < d_first
        d_second = np.where(swap, d_first, np.minimum(d_second, sd_i))
        d_first = np.where(swap, sd_i, d_first)

        wt = np.exp(-np.clip(sd_i, -0.2, 0.5) / 0.036) * (0.75 + 0.25 * z_ord)
        inv_r = 1.0 / (rad + 1e-5)
        lnx = np.clip(dx * inv_r, -1.0, 1.0)
        lny = np.clip(dy * inv_r, -1.0, 1.0)
        lnz = np.sqrt(np.clip(1.0 - (lnx * lnx + lny * lny) * 0.85, 0.05, 1.0))
        nx_sum += lnx * wt
        ny_sum += lny * wt
        nz_sum += lnz * wt
        w_sum += wt

    nx = nx_sum / w_sum
    ny = ny_sum / w_sum
    nz = nz_sum / w_sum
    nlen = np.sqrt(nx * nx + ny * ny + nz * nz) + 1e-6
    nx /= nlen
    ny /= nlen
    nz /= nlen

    # Curling hollow C-comma erosion (offset from lobe centers so lobes carve into sleek tapered C-commas, NEVER O-rings!)
    sd_final = sd_union
    if erode_t > 0.0:
        # Sweeping inner pocket voids starting from the lower shaded belly & moving upward/outward
        hole_specs = [
            # (hx, hy, start_e, max_r, sx, ang_deg)
            (0.50, 0.22, 0.00, 0.255, 1.25,   8.0),  # central bottom belly hollow -> opens into sweeping arch!
            (0.43, 0.44, 0.14, 0.185, 1.15, -18.0),  # mid-left core carve -> leaves top-left crescent comma!
            (0.61, 0.41, 0.18, 0.178, 1.15,  22.0),  # mid-right core carve -> leaves upper-right crescent comma!
            (0.28, 0.20, 0.20, 0.165, 1.20, -28.0),  # lower-left outer cut (cleans bottom edge into curled comma!)
            (0.73, 0.19, 0.22, 0.165, 1.20,  26.0),  # lower-right outer cut!
            (0.52, 0.62, 0.36, 0.165, 1.15,  -8.0),  # splits crown into two detached drifting wisps!
            (0.22, 0.48, 0.46, 0.145, 1.10,  24.0),  # late side trim
            (0.78, 0.47, 0.48, 0.145, 1.10, -24.0),  # late side trim
        ]
        sd_holes = np.full((cell_sz, cell_sz), 10.0, dtype=np.float32)
        for hx, hy, s0, mr, sx, ang_d in hole_specs:
            ht = np.clip((erode_t - s0) / (1.0 - s0 + 1e-5), 0.0, 1.0)
            if ht <= 0.0:
                continue
            hr = mr * safe_pow(ht, 0.85)
            ca, sa = math.cos(math.radians(ang_d)), math.sin(math.radians(ang_d))
            du = u - hx
            dv = v - hy
            ru = (du * ca - dv * sa) / sx
            rv = du * sa + dv * ca
            sd_holes = smin(sd_holes, np.hypot(ru, rv) - hr, 0.022)

        sd_final = smax(sd_union, -sd_holes, 0.020)
        if frame_idx >= 13:
            sd_final = sd_final + (frame_idx - 12) * 0.008

    aa = 1.6 / cell_sz
    A = smoothstep(aa, -aa, sd_final) * guard
    A[A < 0.004] = 0.0

    # 3-tone top-lit anime cel shading (light top-front-left)
    ndotl = nx * (-0.24) + ny * 0.82 + nz * 0.52
    crease = smoothstep(0.032, 0.004, d_second - d_first) * 0.16
    alt_lift = 0.18 * smoothstep(0.14, 0.72, v)
    shade = ndotl + alt_lift - crease

    R = smoothstep(0.49, 0.57, shade)  # Top-lit bright cool-slate highlight cap
    G = smoothstep(0.14, 0.24, shade)  # Mid-tone cloud body
    B = smoothstep(0.28, 0.16, shade)  # Deep underside cool-slate shadow crescent

    inside = (A > 0.01).astype(np.float32)
    rgb = np.stack([R * inside, G * inside, B * inside], axis=-1)
    rgb_bled = edt_bleed_rgb(rgb, A, alpha_thresh=0.55, max_dist_px=8.0)
    rgb_bled *= safe_mask[..., None]

    return np.concatenate([rgb_bled, A[..., None]], axis=-1)


def generate_anime_smoke_dust_flipbook():
    N = 2048
    cell = N // 4
    atlas = np.zeros((N, N, 4), dtype=np.float32)
    for idx in range(16):
        row = idx // 4
        col = idx % 4
        atlas[row * cell:(row + 1) * cell, col * cell:(col + 1) * cell] = render_smoke_cell(idx, cell)
    path = os.path.join(OUT_DIR, "T_GB_AnimeSmokeDust_4x4.png")
    save_rgba_png(path, atlas)
    save_diagnostic_panel("AnimeSmokeDust_4x4", atlas, show_channels=True)
    return path, atlas


# ---------------------------------------------------------------------------
# 9. T_GB_SparkGlint_4x4.png (1024x1024 RGBA, 4x4=16 cells of 256x256, 2x SSAA)
# ---------------------------------------------------------------------------
def render_spark_cell(idx: int, cell_sz: int):
    """
    Render one 256x256 spark/glint cell at 2x SSAA (512->256) with strict >=14px zero-alpha border!
    Pure straight-alpha luminous white cores (zero dark/grey halo rings!) + faceted crystal shards in Row 2.
    """
    S = cell_sz * 2  # 512
    u, v = make_uv_grid(S, S)
    dx = u * 2.0 - 1.0
    dy = v * 2.0 - 1.0
    r = np.hypot(dx, dy)

    border_ss = 28  # 14px at 256px
    guard_ss = (
        smoothstep(border_ss / S, (border_ss + 10) / S, u)
        * smoothstep(1.0 - border_ss / S, 1.0 - (border_ss + 10) / S, u)
        * smoothstep(border_ss / S, (border_ss + 10) / S, v)
        * smoothstep(1.0 - border_ss / S, 1.0 - (border_ss + 10) / S, v)
    )

    # Default straight RGB = pure white 1.0 everywhere luminous so smooth glow falloff NEVER turns grey!
    rgb_val = np.ones((S, S), dtype=np.float32)
    alpha = np.zeros((S, S), dtype=np.float32)
    is_faceted = False

    if idx == 0:
        # Row 0, Cell 0: Crisp 4-point celestial diamond starburst + hairline concentric echo ring
        ax, ay = np.abs(dx), np.abs(dy)
        star = safe_pow(ax / 0.80 + 1e-6, 0.44) + safe_pow(ay / 0.80 + 1e-6, 0.44) - 1.0
        core = smoothstep(0.025, -0.025, star)
        halo = np.exp(-np.maximum(star, 0.0) * 5.8) * 0.48
        ring = smoothstep(0.015, 0.003, np.abs(r - 0.34)) * 0.68
        alpha = np.clip(np.maximum(np.maximum(core, ring), halo), 0.0, 1.0)

    elif idx == 1:
        # Row 0, Cell 1: Tall 5-star Genshin-style asymmetric 4-pt cross flare + crescent echo arc
        ax, ay = np.abs(dx), np.abs(dy)
        star = safe_pow(ax / 0.56 + 1e-6, 0.44) + safe_pow(ay / 0.84 + 1e-6, 0.44) - 1.0
        core = smoothstep(0.025, -0.025, star)
        halo = np.exp(-np.maximum(star, 0.0) * 5.5) * 0.46
        arc_mask = smoothstep(-0.2, 0.3, dx + dy)
        ring = smoothstep(0.014, 0.003, np.abs(r - 0.30)) * arc_mask * 0.72
        alpha = np.clip(np.maximum(np.maximum(core, ring), halo), 0.0, 1.0)

    elif idx == 2:
        # Row 0, Cell 2: Crisp 8-point celestial starburst + tight concentric echo ring
        ax, ay = np.abs(dx), np.abs(dy)
        s1 = safe_pow(ax / 0.82 + 1e-6, 0.43) + safe_pow(ay / 0.82 + 1e-6, 0.43) - 1.0
        rx = np.abs(dx * 0.70710678 + dy * 0.70710678)
        ry = np.abs(-dx * 0.70710678 + dy * 0.70710678)
        s2 = safe_pow(rx / 0.54 + 1e-6, 0.46) + safe_pow(ry / 0.54 + 1e-6, 0.46) - 1.0
        st = np.minimum(s1, s2)
        core = smoothstep(0.025, -0.025, st)
        halo = np.exp(-np.maximum(st, 0.0) * 5.6) * 0.45
        ring = smoothstep(0.013, 0.003, np.abs(r - 0.28)) * 0.65
        alpha = np.clip(np.maximum(np.maximum(core, ring), halo), 0.0, 1.0)

    elif idx == 3:
        # Row 0, Cell 3: Tilted 4-pt impact glint + 2 offset celestial micro-glints
        ca, sa = math.cos(math.radians(18.0)), math.sin(math.radians(18.0))
        rx, ry = np.abs(dx * ca + dy * sa), np.abs(-dx * sa + dy * ca)
        s1 = safe_pow(rx / 0.76 + 1e-6, 0.44) + safe_pow(ry / 0.76 + 1e-6, 0.44) - 1.0
        core = smoothstep(0.025, -0.025, s1)
        m1 = safe_pow(np.abs(dx - 0.44) / 0.16 + 1e-6, 0.52) + safe_pow(np.abs(dy - 0.36) / 0.16 + 1e-6, 0.52) - 1.0
        m2 = safe_pow(np.abs(dx + 0.38) / 0.12 + 1e-6, 0.52) + safe_pow(np.abs(dy + 0.42) / 0.12 + 1e-6, 0.52) - 1.0
        micro = np.maximum(smoothstep(0.05, -0.05, m1), smoothstep(0.05, -0.05, m2))
        halo = np.exp(-np.maximum(s1, 0.0) * 6.0) * 0.44
        alpha = np.clip(np.maximum(np.maximum(core, micro), halo), 0.0, 1.0)

    elif idx == 4:
        # Row 1, Cell 4: Sleek vertical velocity teardrop spark (bright head top, silky needle tail bottom)
        t = np.clip((dy + 0.78) / 1.48, 0.0, 1.0)
        head_round = np.sqrt(np.clip(1.0 - safe_pow(np.maximum(0.0, (t - 0.72) / 0.28), 2.0), 0.0, 1.0))
        w_t = 0.22 * safe_pow(t, 1.38) * head_round
        sd = np.maximum(np.abs(dx) - w_t, np.maximum(-0.78 - dy, dy - 0.70))
        core = smoothstep(0.012, -0.012, sd)
        grad = 0.32 + 0.68 * safe_pow(t, 0.72)
        halo = np.exp(-np.maximum(sd, 0.0) / 0.048) * 0.42 * grad
        alpha = np.clip(np.maximum(core * grad, halo), 0.0, 1.0)

    elif idx == 5:
        # Row 1, Cell 5: Razor-slim elongated meteor/needle comet spark (NaN-free!)
        t = np.clip((dy + 0.80) / 1.60, 0.0, 1.0)
        w_t = 0.125 * safe_pow(np.sin(t * np.pi), 0.85) * (0.35 + 0.65 * t)
        sd = np.maximum(np.abs(dx) - w_t, np.maximum(-0.80 - dy, dy - 0.80))
        core = smoothstep(0.010, -0.010, sd)
        grad = 0.25 + 0.75 * safe_pow(t, 0.70)
        halo = np.exp(-np.maximum(sd, 0.0) / 0.042) * 0.44 * grad
        alpha = np.clip(np.maximum(core * (0.35 + 0.65 * grad), halo), 0.0, 1.0)

    elif idx == 6:
        # Row 1, Cell 6: Sweeping curved anime comma spark (NaN-free!)
        t = np.clip((dy + 0.76) / 1.50, 0.0, 1.0)
        x_curve = 0.28 * np.sin(t * np.pi * 0.92 - 0.35) - 0.08 * (1.0 - t)
        w_t = 0.19 * safe_pow(t, 1.15) * safe_pow(np.sin(t * np.pi), 0.55)
        sd = np.maximum(np.abs(dx - x_curve) - w_t, np.maximum(-0.76 - dy, dy - 0.74))
        core = smoothstep(0.011, -0.011, sd)
        grad = 0.32 + 0.68 * safe_pow(t, 0.65)
        halo = np.exp(-np.maximum(sd, 0.0) / 0.044) * 0.42 * grad
        alpha = np.clip(np.maximum(core * grad, halo), 0.0, 1.0)

    elif idx == 7:
        # Row 1, Cell 7: Razor split-tail anime flash spark
        t = np.clip((dy + 0.78) / 1.54, 0.0, 1.0)
        head_round = np.sqrt(np.clip(1.0 - safe_pow(np.maximum(0.0, (t - 0.76) / 0.24), 2.0), 0.0, 1.0))
        w1 = 0.16 * safe_pow(t, 1.1) * head_round
        sd1 = np.maximum(np.abs(dx) - w1, np.maximum(-0.78 - dy, dy - 0.76))
        t2 = np.clip((dy + 0.74) / 0.70, 0.0, 1.0)
        sd2 = np.maximum(np.abs(dx - 0.17 * (1.0 - t2)) - 0.045 * np.maximum(0.0, np.sin(t2 * np.pi)), np.maximum(-0.74 - dy, dy + 0.04))
        sd = smin(sd1, sd2, 0.022)
        core = smoothstep(0.011, -0.011, sd)
        grad = 0.32 + 0.68 * t
        halo = np.exp(-np.maximum(sd, 0.0) / 0.042) * 0.42 * grad
        alpha = np.clip(np.maximum(core * grad, halo), 0.0, 1.0)

    elif idx in (8, 9, 10, 11):
        # Row 2, Cells 8-11: 4 sharp faceted angular diamond/crystal energy shards!
        is_faceted = True
        configs = [
            (0.0,   0.30, 0.78, 0.15,  25.0),
            (-18.0, 0.36, 0.72, -0.25, 42.0),
            (22.0,  0.42, 0.68, 0.28, -30.0),
            (-32.0, 0.28, 0.76, 0.10,  55.0),
        ]
        ang_d, sx, sy, asym_y, f_ang = configs[idx - 8]
        ca, sa = math.cos(math.radians(ang_d)), math.sin(math.radians(ang_d))
        rx = dx * ca + dy * sa
        ry = -dx * sa + dy * ca
        sy_eff = np.where(ry >= 0.0, sy * (1.0 + asym_y), sy * (1.0 - asym_y))
        sx_eff = np.where(rx >= 0.0, sx * 1.15, sx * 0.68) if idx == 9 else sx
        d_crys = (np.abs(rx) / sx_eff + np.abs(ry) / sy_eff) - 1.0
        sd_c = d_crys * min(sx, sy)
        mask = smoothstep(0.008, -0.008, sd_c)
        fca, fsa = math.cos(math.radians(f_ang)), math.sin(math.radians(f_ang))
        side_lit = smoothstep(-0.018, 0.018, rx * fca + ry * fsa)
        rim = smoothstep(-0.045, 0.0, sd_c)
        rgb_val = np.clip(0.72 + 0.28 * side_lit + 0.20 * rim, 0.70, 1.0)
        halo = np.exp(-np.maximum(sd_c, 0.0) / 0.032) * 0.28
        alpha = np.clip(np.maximum(mask, halo), 0.0, 1.0)

    elif idx == 12:
        # Row 3, Cell 12: Delicate tiny 4-pt twinkle exit mote
        ax, ay = np.abs(dx), np.abs(dy)
        st = safe_pow(ax / 0.56 + 1e-6, 0.50) + safe_pow(ay / 0.56 + 1e-6, 0.50) - 1.0
        core = smoothstep(0.035, -0.035, st)
        glow = np.exp(-(r / 0.30) ** 2) * 0.52
        alpha = np.clip(np.maximum(core, glow), 0.0, 1.0)

    elif idx == 13:
        # Row 3, Cell 13: Delicate miniature diamond sparkle glint
        d_dm = (np.abs(dx) / 0.30 + np.abs(dy) / 0.42) - 1.0
        core = smoothstep(0.025, -0.025, d_dm)
        glow = np.exp(-safe_pow(r / 0.34, 1.8)) * 0.48
        alpha = np.clip(np.maximum(core, glow), 0.0, 1.0)

    elif idx == 14:
        # Row 3, Cell 14: Constellation cluster (1 diamond glint + 2 tiny pinpoint motes)
        pts = [(0.0, 0.06, 0.36), (-0.36, -0.26, 0.18), (0.34, 0.30, 0.14)]
        for px, py, sr in pts:
            ax, ay = np.abs(dx - px), np.abs(dy - py)
            st = safe_pow(ax / sr + 1e-6, 0.52) + safe_pow(ay / sr + 1e-6, 0.52) - 1.0
            c = smoothstep(0.045, -0.045, st)
            g = np.exp(-(np.hypot(dx - px, dy - py) / (sr * 0.65)) ** 2) * 0.45
            alpha = np.maximum(alpha, np.clip(np.maximum(c, g), 0.0, 1.0))

    else:
        # Row 3, Cell 15: Soft crisp pinpoint ember orb
        core = np.exp(-(r / 0.16) ** 2)
        glow = np.exp(-(r / 0.40) ** 2) * 0.48
        alpha = np.clip(np.maximum(core, glow), 0.0, 1.0)

    alpha *= guard_ss
    # Notice: keep RGB straight (1.0 everywhere luminous, or faceted 0.72..1.0 on shards) BEFORE 2x downsample!
    rgba_ss = np.stack([rgb_val, rgb_val, rgb_val, alpha], axis=-1)
    rgba = downsample_2x(rgba_ss)

    b = 14
    rgba[:b, :, :] = 0.0
    rgba[-b:, :, :] = 0.0
    rgba[:, :b, :] = 0.0
    rgba[:, -b:, :] = 0.0
    rgba[..., 3] = np.where(rgba[..., 3] < 0.004, 0.0, rgba[..., 3])

    # Zero far-empty RGB outside 8px of any alpha > 0 so file compresses cleanly while edge stays pure luminous!
    safe_inner = np.zeros((cell_sz, cell_sz), dtype=np.float32)
    safe_inner[b:cell_sz - b, b:cell_sz - b] = 1.0
    if is_faceted:
        rgb_bled = edt_bleed_rgb(rgba[..., :3], rgba[..., 3], alpha_thresh=0.75, max_dist_px=8.0)
        rgba[..., :3] = rgb_bled * safe_inner[..., None]
    else:
        dist_a = distance_transform_edt(rgba[..., 3] <= 0.004)
        keep_rgb = (dist_a <= 6.0).astype(np.float32) * safe_inner
        rgba[..., :3] = keep_rgb[..., None]
    return rgba


def generate_spark_glint_flipbook():
    N = 1024
    cell = N // 4
    atlas = np.zeros((N, N, 4), dtype=np.float32)
    for idx in range(16):
        row = idx // 4
        col = idx % 4
        atlas[row * cell:(row + 1) * cell, col * cell:(col + 1) * cell] = render_spark_cell(idx, cell)
    path = os.path.join(OUT_DIR, "T_GB_SparkGlint_4x4.png")
    save_rgba_png(path, atlas)
    save_diagnostic_panel("SparkGlint_4x4", atlas, show_channels=False)
    return path, atlas


# ---------------------------------------------------------------------------
# 10. T_GB_Speedlines_Polar.png (2048x1024 RGBA, seamless periodic in U)
# ---------------------------------------------------------------------------
def generate_speedlines_polar():
    W, H = 2048, 1024
    rng = np.random.default_rng(202612)
    u_1d = (np.arange(W, dtype=np.float32) + 0.5) / W
    v_1d = 1.0 - (np.arange(H, dtype=np.float32) + 0.5) / H  # V=1 top -> V=0 bottom
    v_col = v_1d[:, None]
    aa_u = 1.25 / W

    R = np.zeros((H, W), dtype=np.float32)
    G = np.zeros((H, W), dtype=np.float32)

    def add_periodic_needle_fast(target, u_center, v_tip, base_half_w, taper_pow, wobble_amp, inten):
        """Ultra-fast column-sliced periodic needle rasterizer (50x faster, bit-exact periodic!)."""
        max_du = base_half_w + abs(wobble_amp) + aa_u * 2.5
        half_cols = int(math.ceil(max_du * W)) + 2
        c_col = int(round(u_center * W)) % W
        cols = (np.arange(c_col - half_cols, c_col + half_cols + 1) % W).astype(np.int32)
        u_sub = u_1d[cols][None, :]  # (1, k)
        # Rows from top (y=0, V=1) down to v_tip
        y_end = min(H, int(math.ceil((1.0 - (v_tip - 0.006)) * H)) + 1)
        if y_end <= 0:
            return
        v_sub = v_col[:y_end, :]  # (y_end, 1)

        du = ((u_sub - u_center + 0.5) % 1.0) - 0.5
        du = du + wobble_amp * np.sin(v_sub * 14.0 + u_center * 47.0) * (1.0 - v_sub)
        tv = np.clip((v_sub - v_tip) / (1.0 - v_tip + 1e-6), 0.0, 1.0)
        hw = base_half_w * safe_pow(tv, taper_pow)
        in_v = smoothstep(v_tip - 0.004, v_tip + 0.004, v_sub)
        mask = smoothstep(hw + aa_u, hw - aa_u, np.abs(du)) * in_v * inten
        target[:y_end, cols] = np.maximum(target[:y_end, cols], mask)

    # 1. R: 168 varied hand-inked manga speedlines
    n_lines = 168
    for i in range(n_lines):
        u_base = (i + rng.uniform(0.1, 0.9)) / n_lines
        u_c = (u_base + 0.012 * math.sin(u_base * 4.0 * math.pi)) % 1.0
        tier = rng.random()
        if tier < 0.16:
            v_tip = rng.uniform(0.22, 0.38)
            hw = rng.uniform(0.0038, 0.0072)
            p = rng.uniform(1.15, 1.45)
            inten = rng.uniform(0.92, 1.00)
        elif tier < 0.52:
            v_tip = rng.uniform(0.30, 0.52)
            hw = rng.uniform(0.0018, 0.0036)
            p = rng.uniform(1.25, 1.65)
            inten = rng.uniform(0.80, 0.98)
        else:
            v_tip = rng.uniform(0.42, 0.68)
            hw = rng.uniform(0.0007, 0.0017)
            p = rng.uniform(1.30, 1.85)
            inten = rng.uniform(0.68, 0.92)
        add_periodic_needle_fast(R, u_c, v_tip, hw, p, rng.uniform(-0.00035, 0.00035), inten)

    # 2. G: Radial star-shatter streaks & outer impact cracks
    for i in range(34):
        axis = (i % 4) * 0.25 + rng.normal(0.0, 0.045)
        add_periodic_needle_fast(
            G, axis % 1.0, rng.uniform(0.205, 0.36), rng.uniform(0.0020, 0.0055),
            rng.uniform(1.05, 1.35), rng.uniform(-0.0002, 0.0002), rng.uniform(0.85, 1.0)
        )
    for _ in range(28):
        add_periodic_needle_fast(
            G, rng.uniform(0.0, 1.0), rng.uniform(0.65, 0.84),
            rng.uniform(0.005, 0.011), 1.65, 0.0, rng.uniform(0.45, 0.72)
        )

    center_guard = smoothstep(0.200, 0.215, v_col)
    R *= center_guard
    G *= center_guard
    open_mask = (v_col >= 0.20)
    R = np.where(open_mask, R, 0.0).astype(np.float32)
    G = np.where(open_mask, G, 0.0).astype(np.float32)

    ang_mod = (0.88 + 0.12 * np.cos(u_1d * 4.0 * np.pi))[None, :]
    B = np.clip(smoothstep(0.20, 0.94, v_col) * ang_mod, 0.0, 1.0)
    B = np.where(open_mask, B, 0.0).astype(np.float32)
    A = np.clip(np.maximum(R, G), 0.0, 1.0)

    rgba = np.stack([R, G, B, A], axis=-1)
    path = os.path.join(OUT_DIR, "T_GB_Speedlines_Polar.png")
    save_rgba_png(path, rgba)
    save_diagnostic_panel("Speedlines_Polar", rgba, show_channels=True)
    return path, rgba


# ---------------------------------------------------------------------------
# Automated QA Audit Suite
# ---------------------------------------------------------------------------
def run_qa_audit():
    print("\n" + "=" * 78)
    print("GATEBREAKER 2K VFX TEXTURE KIT — AUTOMATED QA AUDIT")
    print("=" * 78)
    all_passed = True

    def check(cond, label, detail):
        nonlocal all_passed
        status = "PASS" if cond else "FAIL"
        if not cond:
            all_passed = False
        print(f"  [{status}] {label}: {detail}")

    expected_specs = {
        "T_GB_ColorRamp_LUT.png": (512, 64),
        "T_GB_CleaveBrush_2K.png": (2048, 1024),
        "T_GB_FiberErosion_Flow_2K.png": (2048, 2048),
        "T_GB_AstrolabeMeridian_2K.png": (2048, 2048),
        "T_GB_CraterFracture_2K.png": (2048, 2048),
        "T_GB_PlasmaPillar_Stepped_4x4.png": (2048, 2048),
        "T_GB_LightningArc_4x2.png": (2048, 1024),
        "T_GB_AnimeSmokeDust_4x4.png": (2048, 2048),
        "T_GB_SparkGlint_4x4.png": (1024, 1024),
        "T_GB_Speedlines_Polar.png": (2048, 1024),
    }

    for fname, (ew, eh) in expected_specs.items():
        path = os.path.join(OUT_DIR, fname)
        exists = os.path.isfile(path)
        check(exists, fname, f"exists={exists}")
        if not exists:
            continue
        im = Image.open(path)
        arr = np.asarray(im, dtype=np.float32) / 255.0
        h, w, c = arr.shape
        check((w, h, c) == (ew, eh, 4), f"{fname} dims", f"{w}x{h} RGBA (expected {ew}x{eh})")
        maxs = arr.max(axis=(0, 1))
        means = arr.mean(axis=(0, 1))
        non_empty = all(maxs[ch] > 0.05 for ch in range(4))
        check(
            non_empty,
            f"{fname} channels",
            f"max=({maxs[0]:.2f},{maxs[1]:.2f},{maxs[2]:.2f},{maxs[3]:.2f}) mean=({means[0]:.3f},{means[1]:.3f},{means[2]:.3f},{means[3]:.3f})",
        )

        if fname == "T_GB_AstrolabeMeridian_2K.png":
            empty_air = float(np.mean((arr[..., 0] < 0.05) & (arr[..., 1] < 0.05))) * 100.0
            check(empty_air >= 85.0, "Astrolabe empty air", f"{empty_air:.2f}% empty air (target >= 85%)")

        if fname == "T_GB_FiberErosion_Flow_2K.png":
            seam_u = float(np.mean(np.abs(arr[:, 0, :] - arr[:, -1, :])))
            seam_v = float(np.mean(np.abs(arr[0, :, :] - arr[-1, :, :])))
            inter = float(np.mean(np.abs(arr[:, 100, :] - arr[:, 101, :])))
            check(seam_u < inter * 2.5 and seam_v < inter * 2.5, "FiberFlow seamless",
                  f"seamU={seam_u:.5f}, seamV={seam_v:.5f}, interior_dx={inter:.5f}")
            check(abs(means[2] - 0.5) < 0.02 and abs(means[3] - 0.5) < 0.02, "Flow XY centered",
                  f"meanB={means[2]:.4f}, meanA={means[3]:.4f}")

        if fname == "T_GB_Speedlines_Polar.png":
            center_rows = arr[int(0.805 * h):, :, :]
            center_max = float(center_rows.max())
            seam_u = float(np.mean(np.abs(arr[:, 0, :3] - arr[:, -1, :3])))
            inter_u = float(np.mean(np.abs(arr[:, 1:-1, :3] - arr[:, 2:, :3])))
            check(center_max == 0.0, "Speedlines center open (V<0.20)", f"max={center_max:.6f}")
            check(seam_u < inter_u * 2.5 + 0.015, "Speedlines U-periodic seam",
                  f"seamU={seam_u:.5f}, interior_du={inter_u:.5f}")

        if fname == "T_GB_CraterFracture_2K.png":
            u_g, v_g = make_uv_grid(w, h)
            rad_g = np.hypot(u_g * 2 - 1, v_g * 2 - 1)
            outer = rad_g > 0.90
            check(
                float(arr[..., 0][outer].max()) == 0.0
                and float(arr[..., 1][outer].min()) >= 0.995
                and float(arr[..., 3][outer].max()) == 0.0,
                "Crater outer rim clean",
                f"outer R_max={arr[...,0][outer].max():.4f}, G_min={arr[...,1][outer].min():.4f}, A_max={arr[...,3][outer].max():.4f}",
            )

        if fname == "T_GB_CleaveBrush_2K.png":
            top_max = float(arr[:int(0.065 * h), :, 3].max())
            bot_max = float(arr[int(0.925 * h):, :, 3].max())
            r_area = float(np.mean(arr[..., 0] > 0.2))
            g_area = float(np.mean(arr[..., 1] > 0.5))
            ratio = g_area / max(r_area, 1e-5)
            # Check full span U=0.04..0.96 is populated (right half active!)
            right_half_r = float(np.mean(arr[:, w // 2:, 0] > 0.2))
            check(top_max < 0.01 and bot_max < 0.01 and right_half_r > 0.05, "CleaveBrush full span & margins",
                  f"top_A={top_max:.4f}, bot_A={bot_max:.4f}, right_half_R={right_half_r*100:.1f}%")
            check(0.04 <= ratio <= 0.22, "CleaveBrush razor core ratio",
                  f"G(>0.5)/R(>0.2)={ratio*100:.1f}% (R_area={r_area*100:.1f}%, G_area={g_area*100:.2f}%)")

        fb_specs = {
            "T_GB_PlasmaPillar_Stepped_4x4.png": (4, 4, 14, 0.015),
            "T_GB_LightningArc_4x2.png": (4, 2, 14, 0.015),
            "T_GB_AnimeSmokeDust_4x4.png": (4, 4, 14, 0.012),
            "T_GB_SparkGlint_4x4.png": (4, 4, 12, 0.010),
        }
        if fname in fb_specs:
            cols, rows, req_b, min_diff = fb_specs[fname]
            cw, ch_sz = w // cols, h // rows
            max_border_a = 0.0
            cells = []
            for r_i in range(rows):
                for c_i in range(cols):
                    cell_a = arr[r_i * ch_sz:(r_i + 1) * ch_sz, c_i * cw:(c_i + 1) * cw, :]
                    cells.append(cell_a)
                    a = cell_a[..., 3]
                    b_max = max(
                        float(a[:req_b, :].max()),
                        float(a[-req_b:, :].max()),
                        float(a[:, :req_b].max()),
                        float(a[:, -req_b:].max()),
                    )
                    max_border_a = max(max_border_a, b_max)
            check(max_border_a == 0.0, f"{fname} >={req_b}px border", f"max_border_alpha={max_border_a:.6f}")

            adj_diffs = [float(np.mean(np.abs(cells[i][..., 3] - cells[i + 1][..., 3]))) for i in range(len(cells) - 1)]
            min_d = min(adj_diffs)
            check(min_d > min_diff, f"{fname} adjacent L1 diff", f"min={min_d:.4f}, mean={np.mean(adj_diffs):.4f}")

            if fname == "T_GB_AnimeSmokeDust_4x4.png":
                c15_max = float(cells[15].max())
                c14_cov = float(np.mean(cells[14][..., 3] > 0.5)) * 100.0
                check(c15_max == 0.0 and c14_cov > 1.0, "SmokeDust f14->f15 exit",
                      f"f14_cov={c14_cov:.2f}%, f15_max={c15_max:.6f}")

            if fname == "T_GB_PlasmaPillar_Stepped_4x4.png":
                covs = [float(np.mean(cells[i][24:-24, 24:-24, 3] > 0.5)) * 100.0 for i in range(12)]
                exit_covs = [float(np.mean(cells[i][24:-24, 24:-24, 3] > 0.5)) * 100.0 for i in range(12, 16)]
                check(
                    30.0 <= np.mean(covs) <= 68.0 and exit_covs[0] > exit_covs[1] > exit_covs[2] > exit_covs[3] > 0.5,
                    "PlasmaPillar hollow & monotonic shatter exit",
                    f"f0-11 mean_cov={np.mean(covs):.1f}% (open_air={100-np.mean(covs):.1f}%), exit f12-15={[round(x, 1) for x in exit_covs]}%",
                )

    print("=" * 78)
    print(f"QA SUMMARY: {'ALL CHECKS PASSED' if all_passed else 'FAILURES DETECTED'}")
    print("=" * 78)
    return all_passed


def main():
    t0 = time.perf_counter()
    os.makedirs(OUT_DIR, exist_ok=True)
    generators = [
        ("1/10 ColorRamp LUT", generate_color_ramp_lut),
        ("2/10 CleaveBrush 2K", generate_cleave_brush),
        ("3/10 FiberErosion Flow 2K", generate_fiber_erosion_flow),
        ("4/10 AstrolabeMeridian 2K", generate_astrolabe_meridian),
        ("5/10 CraterFracture 2K", generate_crater_fracture),
        ("6/10 PlasmaPillar Stepped 4x4", generate_plasma_pillar_flipbook),
        ("7/10 LightningArc 4x2", generate_lightning_arc_flipbook),
        ("8/10 AnimeSmokeDust 4x4", generate_anime_smoke_dust_flipbook),
        ("9/10 SparkGlint 4x4", generate_spark_glint_flipbook),
        ("10/10 Speedlines Polar", generate_speedlines_polar),
    ]
    for label, fn in generators:
        ts = time.perf_counter()
        path, _ = fn()
        dt = time.perf_counter() - ts
        print(f"Generated {label:<30} -> {os.path.basename(path):<36} ({dt:.2f}s)")

    total_dt = time.perf_counter() - t0
    print(f"\nTotal generation time: {total_dt:.2f}s")
    ok = run_qa_audit()
    if not ok:
        sys.exit(1)


if __name__ == "__main__":
    main()
