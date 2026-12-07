"""
Phase 2 Citadel Polish Texture Painter (Beyond the Blue)
Generates high-craft hand-painted anime PBR texture sets in Assets/_Project/Art/Environment/GachaTextures/:
  1. Silk_CanopyRoyal_Albedo.png (1024x1024 RGBA) & Silk_CanopyRoyal_Normal.png (1024x1024 RGB)
  2. Carpet_RoyalMeridian_Albedo.png (1024x2048 RGB), _Normal.png, _ARM.png
  3. Foliage_VineBougainvillea.png (1024x1024 RGBA, crisp alpha + dilated RGB bleed)
  4. Plaza_Tile_Albedo.png (2048x2048 RGB) + matching 2048x2048 Plaza_Tile_Normal.png & Plaza_Tile_ARM.png
"""

import os
import math
import numpy as np
from PIL import Image

OUT_DIR = r"c:\Users\elias\OneDrive\Desktop\Delusional\Assets\_Project\Art\Environment\GachaTextures"
os.makedirs(OUT_DIR, exist_ok=True)


# ==============================================================================
# SHARED MATH, NOISE, NORMAL & IMAGE UTILITIES
# ==============================================================================
def save_png(arr_float, filename, has_alpha=False):
    """
    Save float32 array in UV orientation (row 0 = V=0 bottom, row H-1 = V=1 top)
    flipped vertically so PNG top row corresponds to Unity UV.y = 1.0!
    """
    arr_flipped = np.flipud(arr_float)
    arr_u8 = np.clip(np.round(arr_flipped * 255.0), 0, 255).astype(np.uint8)
    mode = "RGBA" if has_alpha else "RGB"
    if not has_alpha and arr_u8.shape[2] == 4:
        arr_u8 = arr_u8[:, :, :3]
    img = Image.fromarray(arr_u8, mode=mode)
    path = os.path.join(OUT_DIR, filename)
    img.save(path, format="PNG", optimize=True)
    kb = os.path.getsize(path) // 1024
    print(f"SAVED: {filename} ({img.width}x{img.height} {mode}, {kb} KB)")
    return path


def value_noise_2d(h, w, freq_y, freq_x, seed=0, tile_x=True, tile_y=True):
    rng = np.random.default_rng(seed)
    gy = max(2, int(freq_y))
    gx = max(2, int(freq_x))
    grid = rng.random((gy, gx), dtype=np.float32)
    ys = np.linspace(0.0, gy, h, endpoint=False, dtype=np.float32)
    xs = np.linspace(0.0, gx, w, endpoint=False, dtype=np.float32)
    yi = np.floor(ys).astype(np.int32)
    xi = np.floor(xs).astype(np.int32)
    fy = ys - yi
    fx = xs - xi
    uy = fy * fy * fy * (fy * (fy * 6.0 - 15.0) + 10.0)
    ux = fx * fx * fx * (fx * (fx * 6.0 - 15.0) + 10.0)
    y0 = yi % gy
    y1 = (yi + 1) % gy if tile_y else np.minimum(yi + 1, gy - 1)
    x0 = xi % gx
    x1 = (xi + 1) % gx if tile_x else np.minimum(xi + 1, gx - 1)
    top = grid[np.ix_(y0, x0)] * (1.0 - ux[None, :]) + grid[np.ix_(y0, x1)] * ux[None, :]
    bot = grid[np.ix_(y1, x0)] * (1.0 - ux[None, :]) + grid[np.ix_(y1, x1)] * ux[None, :]
    return top * (1.0 - uy[:, None]) + bot * uy[:, None]


def fbm_2d(h, w, base_fy, base_fx, octaves=5, seed=0, tile_x=True, tile_y=True, gain=0.52):
    acc = np.zeros((h, w), dtype=np.float32)
    amp = 1.0
    norm = 0.0
    for o in range(octaves):
        acc += amp * value_noise_2d(
            h, w, base_fy * (2 ** o), base_fx * (2 ** o),
            seed=seed + o * 41, tile_x=tile_x, tile_y=tile_y
        )
        norm += amp
        amp *= gain
    return acc / norm


def smoothstep(e0, e1, x):
    diff = e1 - e0
    safe_diff = np.where(np.abs(diff) < 1e-6, np.where(diff >= 0.0, 1e-6, -1e-6), diff)
    t = np.clip((x - e0) / safe_diff, 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def normal_from_height(height, strength=4.0, tile_x=True, tile_y=True):
    """OpenGL tangent-space normal map (+X right, +Y up in UV space, +Z out)."""
    if tile_x:
        dx = (np.roll(height, -1, axis=1) - np.roll(height, 1, axis=1)) * 0.5 * strength
    else:
        dx = np.gradient(height, axis=1).astype(np.float32) * strength
    if tile_y:
        dy = (np.roll(height, -1, axis=0) - np.roll(height, 1, axis=0)) * 0.5 * strength
    else:
        dy = np.gradient(height, axis=0).astype(np.float32) * strength
    nx = -dx
    ny = -dy
    nz = np.ones_like(height, dtype=np.float32)
    inv = 1.0 / np.sqrt(nx * nx + ny * ny + nz * nz + 1e-8)
    return np.stack([nx * inv * 0.5 + 0.5, ny * inv * 0.5 + 0.5, nz * inv * 0.5 + 0.5], axis=-1)


def sharp_4pt_star(px, py, r_outer, r_waist, edge_soft=0.02):
    ax = np.abs(px)
    ay = np.abs(py)
    u = np.maximum(ax, ay)
    v = np.minimum(ax, ay)
    lhs = v * (r_outer - r_waist) + u * r_waist
    rhs = r_outer * r_waist
    return np.clip((rhs - lhs) / max(1e-5, r_outer * edge_soft), 0.0, 1.0)


def sharp_8pt_star(px, py, r_maj, r_min, r_waist, edge_soft=0.02):
    s1 = sharp_4pt_star(px, py, r_maj, r_waist, edge_soft)
    c45 = 0.70710678
    rx = (px + py) * c45
    ry = (-px + py) * c45
    s2 = sharp_4pt_star(rx, ry, r_min, r_waist * 0.82, edge_soft)
    return np.maximum(s1, s2)


def hex_rgb(hex_str):
    s = hex_str.lstrip("#")
    return np.array([int(s[0:2], 16) / 255.0, int(s[2:4], 16) / 255.0, int(s[4:6], 16) / 255.0], dtype=np.float32)


def dilate_rgb_alpha(rgb, alpha, iters=18):
    """Bleed RGB color cleanly outward into transparent pixels to guarantee zero mipmap/alpha-clip fringes."""
    out = rgb.copy()
    valid = (alpha > 0.05)
    for _ in range(iters):
        if np.all(valid):
            break
        acc_c = np.zeros_like(out)
        acc_w = np.zeros(alpha.shape, dtype=np.float32)
        for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1), (-1, -1), (-1, 1), (1, -1), (1, 1)):
            w_shift = np.roll(np.roll(valid, dy, axis=0), dx, axis=1)
            # Prevent wrap bleed on non-tiling foliage edges
            if dy > 0:
                w_shift[:dy, :] = False
            elif dy < 0:
                w_shift[dy:, :] = False
            if dx > 0:
                w_shift[:, :dx] = False
            elif dx < 0:
                w_shift[:, dx:] = False
            wt = (1.0 if (dy == 0 or dx == 0) else 0.7) * w_shift.astype(np.float32)
            c_shift = np.roll(np.roll(out, dy, axis=0), dx, axis=1)
            acc_c += c_shift * wt[:, :, None]
            acc_w += wt
        fill = (~valid) & (acc_w > 0.01)
        out = np.where(fill[:, :, None], acc_c / np.maximum(acc_w[:, :, None], 1e-5), out)
        valid = valid | fill
    return out


def greek_key_meander(u_cell, v_cell):
    """
    Crisp interlocking classical Greek-key / meander motif on a 6x6 cell grid.
    u_cell in [0, 1), v_cell in [0, 1]. Returns float mask in [0, 1].
    """
    # Map into 8x6 sub-grid coordinates
    gx = u_cell * 8.0
    gy = v_cell * 6.0
    # Crisp rectangular path segments forming classic continuous meander fret:
    # Vertical & horizontal strokes of thickness ~0.88 unit
    def seg_box(x0, x1, y0, y1, blur=0.14):
        dx = np.maximum(x0 - gx, gx - x1)
        dy = np.maximum(y0 - gy, gy - y1)
        d = np.maximum(dx, dy)
        return np.clip(0.5 - d / blur, 0.0, 1.0)

    w = 0.84
    m = np.zeros_like(gx, dtype=np.float32)
    # Bottom left connector -> up -> across top -> down right -> inward left -> up -> right hook
    segs = [
        (0.0, 1.0, 0.5, 0.5 + w),           # bottom-left entry
        (0.5, 0.5 + w, 0.5, 5.5),           # left vertical rise
        (0.5, 6.5, 5.5 - w, 5.5),           # top bar
        (6.5 - w, 6.5, 1.8, 5.5),           # right vertical drop
        (2.4, 6.5, 1.8, 1.8 + w),           # inner lower horizontal
        (2.4, 2.4 + w, 1.8, 4.1),           # inner left rise
        (2.4, 4.6, 4.1 - w, 4.1),           # inner center hook
        (6.5 - w, 8.0, 0.5, 0.5 + w),       # bottom-right exit to next cell
        (4.5, 4.5 + w, 0.5, 2.2),           # lower key tooth
        (4.5, 8.0, 0.5, 0.5 + w),           # continuous lower bridge
    ]
    for x0, x1, y0, y1 in segs:
        m = np.maximum(m, seg_box(x0, x1, y0, y1))
    return m


# ==============================================================================
# 1. SILK CANOPY ROYAL (1024x1024 RGBA ALBEDO + 1024x1024 NORMAL)
# ==============================================================================
def paint_silk_canopy_royal():
    N = 1024
    v_1d = np.linspace(0.0, 1.0, N, endpoint=False, dtype=np.float32)
    u_1d = np.linspace(0.0, 1.0, N, endpoint=False, dtype=np.float32)
    v, u = np.meshgrid(v_1d, u_1d, indexing="ij")

    # Seamless silk twill & subtle vertical drapery folds (seamless in U!)
    silk_grain = fbm_2d(N, N, 64, 32, octaves=3, seed=2101, tile_x=True, tile_y=True)
    silk_wash = fbm_2d(N, N, 6, 6, octaves=4, seed=2113, tile_x=True, tile_y=True)

    # Multi-frequency soft vertical drapery folds (stronger toward hanging lower hem!)
    hang = np.clip(1.0 - v, 0.0, 1.0)
    fold_p1 = np.sin(u * 2.0 * math.pi * 4.0 + 0.35 * np.sin(v * math.pi))
    fold_p2 = np.sin(u * 2.0 * math.pi * 8.0 + 1.1 + 0.25 * np.cos(v * math.pi * 1.5))
    fold_p3 = np.sin(u * 2.0 * math.pi * 16.0 - 0.5)
    drape_h = (0.52 * fold_p1 + 0.32 * fold_p2 + 0.16 * fold_p3) * (0.35 + 0.65 * np.sqrt(hang))

    # Palette: Rich royal-sapphire #12317C -> #1E4AA8 + antique gold + sunlit ivory piping
    c_sapph_deep = hex_rgb("#0D2460")
    c_sapph_lo   = hex_rgb("#12317C")
    c_sapph_hi   = hex_rgb("#1E4AA8")
    c_sapph_sheen = hex_rgb("#3568CC")
    c_ivory_hi   = hex_rgb("#FAF4E6")
    c_ivory_mid  = hex_rgb("#E5DBC8")
    c_gold_hi    = hex_rgb("#F7D876")
    c_gold_mid   = hex_rgb("#D6A83E")
    c_gold_dark  = hex_rgb("#8C6219")

    # Base silk luminance gradient (deep royal sapphire at top -> sunlit luminous cobalt-sapphire below)
    grad_v = smoothstep(0.16, 0.92, 1.0 - v)
    silk_col = c_sapph_lo * (1.0 - grad_v[:, :, None]) + c_sapph_hi * grad_v[:, :, None]
    # Add painterly silk fold light & shade
    fold_light = np.clip(drape_h * 0.5 + 0.5, 0.0, 1.0)
    silk_col = silk_col * (0.76 + 0.36 * fold_light[:, :, None])
    sheen_band = np.power(np.clip(fold_light, 0.0, 1.0), 3.4) * 0.24
    silk_col = silk_col * (1.0 - sheen_band[:, :, None]) + c_sapph_sheen * sheen_band[:, :, None]
    silk_col = silk_col * (0.95 + 0.10 * silk_wash[:, :, None] + 0.04 * (silk_grain[:, :, None] - 0.5))

    # Subtle tone-on-tone woven astrolabe damask in main body (v in [0.34, 0.90])
    body_mask = smoothstep(0.32, 0.36, v) * (1.0 - smoothstep(0.89, 0.92, v))
    du = ((u * 4.0) % 1.0) - 0.5
    dv = ((v * 4.0) % 1.0) - 0.5
    dr = np.sqrt(du * du + dv * dv)
    damask_ring = np.exp(-(((dr - 0.32) * 34.0) ** 2))
    damask_star = sharp_8pt_star(du, dv, 0.27, 0.17, 0.045, edge_soft=0.06)
    damask_arc = np.exp(-(((np.abs(du) + np.abs(dv) - 0.48) * 32.0) ** 2))
    damask = np.clip(np.maximum.reduce([damask_ring * 0.75, damask_star * 0.85, damask_arc * 0.55]), 0.0, 1.0) * body_mask
    silk_col = silk_col * (1.0 + 0.14 * damask[:, :, None])

    # ------------------------------------------------------------------
    # SCALLOPED LOWER GOLD-TASSEL HEM (4 seamless scallops across U!)
    # ------------------------------------------------------------------
    n_scal = 4.0
    su = (u * n_scal) % 1.0
    sc = (su - 0.5) * 2.0  # [-1, 1] inside each scallop
    scallop_arch = np.sqrt(np.clip(1.0 - sc * sc * 0.96, 0.0, 1.0))
    v_hem = 0.148 - 0.068 * scallop_arch  # dips from 0.148 at cusps down to 0.080 at scallop bellies!

    # Smooth cloth alpha above scalloped hem
    cloth_alpha = smoothstep(-0.0025, 0.0025, v - v_hem)

    # Scalloped braided antique-gold edge trim + sunlit ivory piping hugging the curve!
    dv_hem = v - v_hem
    scal_gold_outer = (smoothstep(-0.002, 0.003, dv_hem) * (1.0 - smoothstep(0.025, 0.030, dv_hem)))
    scal_ivory_pipe = (smoothstep(0.028, 0.032, dv_hem) * (1.0 - smoothstep(0.038, 0.042, dv_hem)))
    scal_gold_inner = (smoothstep(0.041, 0.045, dv_hem) * (1.0 - smoothstep(0.052, 0.056, dv_hem)))
    # Subtle twisted braid texture along gold scallop edge
    braid_pat = 0.5 + 0.5 * np.sin((u * 96.0 + dv_hem * 110.0) * 2.0 * math.pi)

    # Fine golden bullion fringe tassels hanging cleanly below v_hem!
    # 76 fringe strands across U
    strand_phase = (u * 76.0) % 1.0
    strand_core = np.exp(-(((strand_phase - 0.5) * 3.4) ** 2))
    # Slight length modulation (longer at cusps & bellies for graceful regal silhouette)
    fringe_len = 0.034 + 0.010 * (1.0 - scallop_arch) + 0.004 * np.sin(u * 2.0 * math.pi * 24.0)
    below_hem = v_hem - v  # > 0 below cloth hem
    fringe_mask = (
        smoothstep(-0.004, 0.004, below_hem)
        * (1.0 - smoothstep(fringe_len - 0.006, fringe_len + 0.002, below_hem))
        * smoothstep(0.28, 0.62, strand_core)
    )

    # Ornate drop-tassels hanging at each scallop cusp (sc near +-1 -> su near 0/1) & mid-belly (su near 0.5)!
    dist_cusp = np.minimum(su, 1.0 - su) * (1.0 / n_scal)  # horizontal distance in U
    dist_belly = np.abs(su - 0.5) * (1.0 / n_scal)

    def make_drop_tassel(dist_u, v_attach, drop_len, bead_r, skirt_w):
        # Upper golden bead collar right under hem
        dv_b = v - (v_attach - bead_r * 0.75)
        r_bead = np.sqrt((dist_u / bead_r) ** 2 + (dv_b / (bead_r * 0.9)) ** 2)
        bead = smoothstep(1.08, 0.78, r_bead)
        # Flared skirt of braided threads hanging below bead
        t_drop = (v_attach - bead_r * 1.15 - v) / max(1e-4, drop_len)
        in_y = smoothstep(-0.04, 0.05, t_drop) * (1.0 - smoothstep(0.88, 1.02, t_drop))
        half_w = skirt_w * (0.45 + 0.65 * np.clip(t_drop, 0.0, 1.0))
        # Fine vertical thread striations inside tassel skirt
        threads = 0.75 + 0.25 * np.sin(dist_u * 620.0 * math.pi)
        skirt = smoothstep(half_w + 0.002, half_w - 0.002, dist_u) * in_y * threads
        return np.clip(np.maximum(bead, skirt), 0.0, 1.0)

    tassel_cusp  = make_drop_tassel(dist_cusp,  0.146, drop_len=0.095, bead_r=0.011, skirt_w=0.016)
    tassel_belly = make_drop_tassel(dist_belly, 0.080, drop_len=0.054, bead_r=0.008, skirt_w=0.011)
    tassel_all = np.clip(np.maximum.reduce([fringe_mask, tassel_cusp, tassel_belly]), 0.0, 1.0)

    # Final crisp alpha = union of cloth body & gold tassels
    alpha = np.clip(np.maximum(cloth_alpha, tassel_all), 0.0, 1.0)

    # ------------------------------------------------------------------
    # EMBROIDERED ANTIQUE-GOLD GREEK-KEY & ASTROLABE BORDER (v: 0.21..0.33)
    # ------------------------------------------------------------------
    # Recessed deep-royal border channel
    in_border = smoothstep(0.205, 0.212, v) * (1.0 - smoothstep(0.328, 0.335, v))
    silk_col = silk_col * (1.0 - in_border[:, :, None] * 0.28) + c_sapph_deep * (in_border[:, :, None] * 0.28)

    # Crisp gold & sunlit ivory rails framing the Greek-key border
    b_gold_lo = np.clip(1.0 - np.abs(v - 0.214) / 0.007, 0.0, 1.0)
    b_gold_hi = np.clip(1.0 - np.abs(v - 0.326) / 0.007, 0.0, 1.0)
    b_ivory_lo = np.clip(1.0 - np.abs(v - 0.200) / 0.005, 0.0, 1.0)
    b_ivory_hi = np.clip(1.0 - np.abs(v - 0.340) / 0.005, 0.0, 1.0)

    # Interlocking Greek-key meander (8 cells across U) inside v in [0.228, 0.312]
    v_gk = (v - 0.228) / (0.312 - 0.228)
    in_gk = (v_gk >= 0.0) & (v_gk <= 1.0)
    u_gk = (u * 8.0) % 1.0
    gk_mask = np.where(in_gk, greek_key_meander(u_gk, np.clip(v_gk, 0.0, 1.0)), 0.0)

    # Periodic astrolabe 4-point compass stars hovering right above the border at each scallop apex!
    ast_u = ((u * 4.0) % 1.0) - 0.5  # centered on each scallop belly
    ast_v = (v - 0.405) * 4.0
    ast_star = sharp_8pt_star(ast_u, ast_v, 0.24, 0.14, 0.038, edge_soft=0.035)
    ast_ring = np.clip(1.0 - np.abs(np.sqrt(ast_u * ast_u + ast_v * ast_v) - 0.26) / 0.020, 0.0, 1.0)
    ast_dot_l = np.clip(1.0 - np.sqrt((ast_u + 0.36) ** 2 + ast_v ** 2) / 0.042, 0.0, 1.0)
    ast_dot_r = np.clip(1.0 - np.sqrt((ast_u - 0.36) ** 2 + ast_v ** 2) / 0.042, 0.0, 1.0)
    ast_motifs = np.maximum.reduce([ast_star, ast_ring, ast_dot_l, ast_dot_r])

    # Top embroidered antique-gold header band (v in [0.935, 1.0]) + sunlit ivory piping
    top_gold = smoothstep(0.938, 0.945, v)
    top_ivory = np.clip(1.0 - np.abs(v - 0.928) / 0.006, 0.0, 1.0)
    # Sunlit ivory inner-fold vertical piping along seams (u = 0.0, 0.5)
    u_seam = np.minimum(np.abs(u - 0.5), np.minimum(u, 1.0 - u))
    vert_ivory_pipe = np.clip(1.0 - u_seam / 0.0055, 0.0, 1.0) * smoothstep(0.34, 0.36, v) * (1.0 - smoothstep(0.92, 0.93, v))
    vert_gold_pin = np.clip(1.0 - np.abs(u_seam - 0.010) / 0.0032, 0.0, 1.0) * smoothstep(0.34, 0.36, v) * (1.0 - smoothstep(0.92, 0.93, v))

    # Combine ivory & gold masks
    ivory_mask = np.clip(np.maximum.reduce([
        scal_ivory_pipe, b_ivory_lo, b_ivory_hi, top_ivory, vert_ivory_pipe
    ]), 0.0, 1.0) * cloth_alpha

    gold_cloth = np.clip(np.maximum.reduce([
        scal_gold_outer, scal_gold_inner, b_gold_lo, b_gold_hi, gk_mask, ast_motifs, top_gold, vert_gold_pin
    ]), 0.0, 1.0) * cloth_alpha
    gold_mask = np.clip(np.maximum(gold_cloth, tassel_all), 0.0, 1.0)

    # Paint luminous satin ivory & brushed antique-gold embroidery
    ivory_col = c_ivory_mid * (1.0 - fold_light[:, :, None] * 0.55) + c_ivory_hi * (fold_light[:, :, None] * 0.55 + 0.25)
    ivory_col = np.clip(ivory_col, 0.0, 1.0)

    gold_t = np.clip(0.28 + 0.44 * fold_light + 0.18 * braid_pat + 0.12 * (silk_wash - 0.5), 0.0, 1.0)[:, :, None]
    gold_col = c_gold_mid * (1.0 - gold_t) + c_gold_hi * gold_t
    # Warm darker antique-bronze shadow in tassel cord troughs
    tassel_shade = 0.72 + 0.28 * np.sin(u * 2.0 * math.pi * 76.0)
    gold_col = np.where(tassel_all[:, :, None] > cloth_alpha[:, :, None], gold_col * (0.85 + 0.15 * tassel_shade[:, :, None]), gold_col)

    # Composite layers cleanly (no dark ink outlines — crisp luminous embroidery!)
    col = silk_col * (1.0 - ivory_mask[:, :, None]) + ivory_col * ivory_mask[:, :, None]
    # Soft subtle woven drop-shadow directly behind gold motifs on cloth
    gold_rim_ao = np.clip(np.maximum(b_gold_lo, b_gold_hi) * 0.0, 0.0, 1.0)
    col = col * (1.0 - gold_mask[:, :, None]) + gold_col * gold_mask[:, :, None]
    col = np.clip(col, 0.0, 1.0)

    # Dilate RGB cleanly into alpha=0 region so mipmaps never bleed black!
    col = dilate_rgb_alpha(col, alpha, iters=20)
    rgba = np.concatenate([col, alpha[:, :, None]], axis=-1)

    # Soft vertical drapery fold normal map (+ subtle raised embroidery & twill weave)
    height = (
        0.50
        + drape_h * 0.26
        + (silk_grain - 0.5) * 0.018
        + ivory_mask * 0.045
        + gold_mask * (0.065 + 0.020 * braid_pat)
        + damask * 0.012
    )
    norm = normal_from_height(height, strength=4.2, tile_x=True, tile_y=False)

    save_png(rgba, "Silk_CanopyRoyal_Albedo.png", has_alpha=True)
    save_png(norm, "Silk_CanopyRoyal_Normal.png", has_alpha=False)


# ==============================================================================
# 2. CARPET ROYAL MERIDIAN (1024x2048 ALBEDO + NORMAL + ARM)
# ==============================================================================
def paint_carpet_royal_meridian():
    W, H = 1024, 2048
    v_1d = np.linspace(0.0, 1.0, H, endpoint=False, dtype=np.float32)
    u_1d = np.linspace(0.0, 1.0, W, endpoint=False, dtype=np.float32)
    v, u = np.meshgrid(v_1d, u_1d, indexing="ij")

    # Plush velvet nap & woven tapestry micro-grain
    velvet_nap = fbm_2d(H, W, 16, 8, octaves=4, seed=3107, tile_x=False, tile_y=True)
    weave_fine = fbm_2d(H, W, 128, 64, octaves=3, seed=3121, tile_x=True, tile_y=True)
    weave_rib  = 0.5 + 0.5 * np.sin(v * 2.0 * math.pi * 240.0) * np.sin(u * 2.0 * math.pi * 120.0)

    # Palette (exact prompt specs: deep cerulean-cobalt velvet #142F6E, ivory satin piping, antique gold!)
    c_velv_deep = hex_rgb("#0D2154")
    c_velv_mid  = hex_rgb("#142F6E")
    c_velv_hi   = hex_rgb("#1F4494")
    c_ivory_hi  = hex_rgb("#F7F1E5")
    c_ivory_mid = hex_rgb("#DDD4C3")
    c_gold_hi   = hex_rgb("#F6D675")
    c_gold_mid  = hex_rgb("#CFA038")
    c_gold_dark = hex_rgb("#7A5516")
    c_backing   = hex_rgb("#CFC5B3")  # Subtle travertine-warm gap between outer bullion fringe strands

    # Distance from left/right outer edges (u_edge in [0, 0.5]) and bottom/top ends (v_end in [0, 0.5])
    u_edge = np.minimum(u, 1.0 - u)
    v_end  = np.minimum(v, 1.0 - v)

    # Tasseled end zones: v_end < 0.036 = woven golden bullion fringe; [0.036, 0.058] = ornate gold end-hem bar
    in_fringe = (v_end < 0.036)
    in_body   = (v_end >= 0.036)
    in_inner_field = (v_end >= 0.056)

    # --- BASE CERULEAN-COBALT VELVET ---
    nap_t = np.clip(0.32 + 0.48 * velvet_nap + 0.14 * (weave_fine - 0.5), 0.0, 1.0)
    velvet_col = c_velv_deep * (1.0 - nap_t[:, :, None]) + c_velv_mid * nap_t[:, :, None]
    # Gentle sunlit sheen along central walking aisle
    center_sheen = np.exp(-(((u - 0.5) * 2.6) ** 2)) * 0.28
    velvet_col = velvet_col * (1.0 - center_sheen[:, :, None]) + c_velv_hi * center_sheen[:, :, None]
    velvet_col = velvet_col * (0.95 + 0.07 * weave_rib[:, :, None])

    # --- SIDE IVORY SATIN PIPING & WOVEN GOLD BORDER (u_edge in [0.035 .. 0.195]) ---
    # Outer & inner crisp ivory satin piping cords (clipped cleanly inside the ornate gold end bars!)
    ivory_outer = np.clip(1.0 - np.abs(u_edge - 0.048) / 0.010, 0.0, 1.0) * in_inner_field
    ivory_inner = np.clip(1.0 - np.abs(u_edge - 0.184) / 0.009, 0.0, 1.0) * in_inner_field
    # Ivory crossbars just inside tasseled ends
    ivory_endbar = np.clip(1.0 - np.abs(v_end - 0.060) / 0.0050, 0.0, 1.0) * (u_edge >= 0.044)

    # Recessed deeper indigo side border channel (u_edge in [0.064, 0.170])
    side_band = ((u_edge >= 0.062) & (u_edge <= 0.172) & in_inner_field).astype(np.float32)
    velvet_col = velvet_col * (1.0 - side_band[:, :, None] * 0.30) + c_velv_deep * (side_band[:, :, None] * 0.30)

    # Gold border rails framing side ornament
    gold_rail_out = np.clip(1.0 - np.abs(u_edge - 0.068) / 0.006, 0.0, 1.0) * in_inner_field
    gold_rail_in  = np.clip(1.0 - np.abs(u_edge - 0.166) / 0.006, 0.0, 1.0) * in_inner_field

    # Repeating Greek-key + diamond filigree running along BOTH left & right borders!
    # Normalize v inside [0.056, 0.944] -> 3 exact repeating bays (period = 0.888 / 3 = 0.296!)
    v_norm = (v - 0.056) / 0.888  # [0, 1] across main runner body
    # 18 Greek-key cells along the length (6 per bay -> exact periodic match at v_norm=0 and 1!)
    gk_v = (v_norm * 18.0) % 1.0
    gk_u = np.clip((u_edge - 0.078) / (0.156 - 0.078), 0.0, 1.0)
    in_side_gk = (u_edge >= 0.078) & (u_edge <= 0.156) & in_inner_field
    side_gold_gk = np.where(in_side_gk, greek_key_meander(gk_v, gk_u), 0.0)

    # Delicate inner filigree vine/scallop beading hugging the velvet side of the inner ivory piping!
    bead_v = ((v_norm * 36.0) % 1.0) - 0.5
    bead_u = (u_edge - 0.208) * 18.0
    side_beads = np.clip(1.0 - np.sqrt(bead_u * bead_u + (bead_v * 1.4) ** 2) / 0.32, 0.0, 1.0) * in_inner_field
    side_pin = np.clip(1.0 - np.abs(u_edge - 0.222) / 0.0035, 0.0, 1.0) * in_inner_field

    # --- CENTRAL WOVEN ANTIQUE-GOLD COMPASS FILIGREE (3 exact periodic bays in v_norm in [0, 1]!) ---
    bay_t = (v_norm * 3.0) % 1.0  # [0, 1) inside each of the 3 bays
    # Aspect-corrected local coords centered on each bay's compass medallion (radius in U-units!)
    # 1 bay in V = (0.888 / 3) * 2.0 = 0.592 U-units tall!
    cx = u - 0.5                   # [-0.5, +0.5]
    cy = (bay_t - 0.5) * 0.592     # [-0.296, +0.296] -> 100% geometrically circular!
    cr = np.sqrt(cx * cx + cy * cy)
    cang = np.arctan2(cy, cx)

    # 1) Outer decorative laurel-scallop ring (r ~ 0.205)
    scallop_r = 0.205 + 0.014 * np.cos(cang * 16.0)
    med_outer = np.clip(1.0 - np.abs(cr - scallop_r) / 0.0085, 0.0, 1.0)
    med_ring1 = np.clip(1.0 - np.abs(cr - 0.175) / 0.0065, 0.0, 1.0)
    med_ring2 = np.clip(1.0 - np.abs(cr - 0.142) / 0.0048, 0.0, 1.0)
    # 16 tiny golden compass degree ticks between ring1 and ring2
    deg_spoke = np.clip(1.0 - np.abs(np.sin(cang * 8.0)) * cr / 0.0065, 0.0, 1.0) * (cr >= 0.142) * (cr <= 0.175)
    # 2) Crisp razor-sharp 8-point celestial meridian compass rose inside medallion!
    med_star = sharp_8pt_star(cx, cy, 0.165, 0.118, 0.028, edge_soft=0.008)
    # Recessed sapphire jewel core + tiny bright center pip
    med_core_ring = np.clip(1.0 - np.abs(cr - 0.032) / 0.0055, 0.0, 1.0)
    med_core_dot  = np.clip(1.0 - cr / 0.015, 0.0, 1.0)
    med_star_carved = np.where(cr < 0.028, med_core_dot, med_star)

    # 3) Sweeping woven gold filigree connecting medallions seamlessly across bay boundaries (bay_t = 0 & 1)!
    # Double meridian spine lines running cleanly between medallions (cr > 0.215, inside inner ivory endbars!)
    in_med_zone = (v_end >= 0.066)
    spine_mask = (cr > 0.212) & in_med_zone
    spine_c = np.clip(1.0 - np.abs(cx) / 0.006, 0.0, 1.0) * spine_mask
    spine_s = np.clip(1.0 - np.abs(np.abs(cx) - 0.024) / 0.0035, 0.0, 1.0) * spine_mask
    # Diamond star-clasp centered right on the bay boundary (bay_t near 0 or 1)!
    cy_bnd = (((bay_t + 0.5) % 1.0) - 0.5) * 0.592
    bnd_dia = np.abs(cx) + np.abs(cy_bnd)
    bnd_frame = np.clip(1.0 - np.abs(bnd_dia - 0.082) / 0.007, 0.0, 1.0) * in_med_zone
    bnd_star  = sharp_4pt_star(cx, cy_bnd, 0.068, 0.016, edge_soft=0.012) * in_med_zone
    # Elegant corner celestial diamond-stars & slender framing chevrons flanking each medallion!
    corner_star = sharp_4pt_star(np.abs(cx) - 0.195, np.abs(cy) - 0.222, 0.044, 0.011, edge_soft=0.016) * in_med_zone
    corner_ring = np.clip(1.0 - np.abs(np.abs(np.abs(cx) - 0.195) + np.abs(np.abs(cy) - 0.222) - 0.054) / 0.005, 0.0, 1.0) * in_med_zone
    scroll_arc = np.maximum(corner_star, corner_ring)

    center_gold = np.maximum.reduce([
        med_outer, med_ring1, med_ring2, deg_spoke, med_star_carved, med_core_ring,
        spine_c, spine_s, bnd_frame, bnd_star, scroll_arc
    ]) * in_med_zone

    # --- ORNATE GOLD END-BARS & GOLDEN BULLION TASSELED ENDS ---
    # Woven antique-gold end-cap bar (v_end in [0.036, 0.056])
    end_gold_bar = ((v_end >= 0.036) & (v_end <= 0.056) & (u_edge >= 0.025)).astype(np.float32)
    end_chevron = np.clip(1.0 - np.abs(np.abs((v_end - 0.046) / 0.008) - np.abs(((u * 28.0) % 1.0) - 0.5) * 1.6) / 0.25, 0.0, 1.0)
    end_bar_tex = end_gold_bar * (0.72 + 0.28 * end_chevron)

    # Golden bullion fringe strands (v_end < 0.036)
    tuft_u = (u * 96.0) % 1.0
    tuft_strand = smoothstep(0.12, 0.34, 1.0 - np.abs(tuft_u - 0.5) * 2.0)
    # Subtle natural ragged length variation near outer edge (v_end < 0.008)
    edge_ragged = smoothstep(0.003 + 0.004 * np.sin(u * 2.0 * math.pi * 43.0), 0.011, v_end)
    fringe_gold = in_fringe.astype(np.float32) * tuft_strand * edge_ragged * (u_edge >= 0.025)

    # Combine masks cleanly
    ivory_mask = np.clip(np.maximum.reduce([ivory_outer, ivory_inner, ivory_endbar]), 0.0, 1.0)
    gold_mask  = np.clip(np.maximum.reduce([
        gold_rail_out, gold_rail_in, side_gold_gk, side_beads, side_pin,
        center_gold, end_bar_tex, fringe_gold
    ]), 0.0, 1.0) * (1.0 - ivory_mask * 0.85)

    # Recessed stitch groove right alongside gold embroidery & ivory piping for lush tapestry depth
    gold_groove = np.clip(
        (np.roll(gold_mask, 2, axis=1) + np.roll(gold_mask, -2, axis=1) +
         np.roll(gold_mask, 2, axis=0) + np.roll(gold_mask, -2, axis=0)) * 0.35, 0.0, 1.0
    ) * (1.0 - gold_mask) * in_body

    # Color composition
    ivory_col = c_ivory_mid * (0.35 + 0.30 * weave_rib[:, :, None]) + c_ivory_hi * (0.65 - 0.15 * weave_rib[:, :, None])
    ivory_col = np.clip(ivory_col, 0.0, 1.0)

    gold_t = np.clip(0.32 + 0.45 * velvet_nap + 0.25 * weave_rib, 0.0, 1.0)[:, :, None]
    gold_col = c_gold_mid * (1.0 - gold_t) + c_gold_hi * gold_t

    # Backing in tassel fringe gaps (warm travertine-cream neutral so it sits harmoniously on stairs!)
    base_col = np.where(in_fringe[:, :, None], c_backing * (0.85 + 0.18 * weave_fine[:, :, None]), velvet_col)
    col = base_col * (1.0 - ivory_mask[:, :, None]) + ivory_col * ivory_mask[:, :, None]
    col = col * (1.0 - gold_groove[:, :, None] * 0.38)
    col = col * (1.0 - gold_mask[:, :, None]) + gold_col * gold_mask[:, :, None]
    col = np.clip(col, 0.0, 1.0)

    # Normal map
    height = (
        0.48
        + (velvet_nap - 0.5) * 0.04
        + (weave_fine - 0.5) * 0.03
        + weave_rib * 0.018
        - gold_groove * 0.08
        + ivory_mask * 0.12
        + gold_mask * (0.15 + 0.04 * weave_rib)
        - in_fringe.astype(np.float32) * (1.0 - fringe_gold) * 0.18
    )
    norm = normal_from_height(height, strength=5.0, tile_x=False, tile_y=False)

    # ARM (EXACT prompt targets: R=AO, G=Roughness 0.82 velvet / 0.28 gold embroidery, B=Metallic 0.0 velvet / 0.88 gold embroidery!)
    ao = np.clip(
        0.96
        - gold_groove * 0.34
        - in_fringe.astype(np.float32) * (1.0 - fringe_gold) * 0.32
        - (1.0 - velvet_nap) * 0.06,
        0.48, 1.0
    )
    rough = (
        0.82 * (1.0 - ivory_mask) * (1.0 - gold_mask)
        + 0.42 * ivory_mask * (1.0 - gold_mask)
        + 0.28 * gold_mask
        + (weave_fine - 0.5) * 0.05
    )
    rough = np.clip(rough, 0.22, 0.90)
    metal = np.clip(gold_mask * 0.88, 0.0, 1.0)
    arm = np.stack([ao, rough, metal], axis=-1)

    save_png(col,  "Carpet_RoyalMeridian_Albedo.png", has_alpha=False)
    save_png(norm, "Carpet_RoyalMeridian_Normal.png", has_alpha=False)
    save_png(arm,  "Carpet_RoyalMeridian_ARM.png",    has_alpha=False)


# ==============================================================================
# 3. FOLIAGE VINE BOUGAINVILLEA (1024x1024 RGBA, ZERO BLACK OUTLINE/SOOT!)
# ==============================================================================
def paint_foliage_vine_bougainvillea():
    N = 1024
    rgb = np.zeros((N, N, 3), dtype=np.float32)
    alpha = np.zeros((N, N), dtype=np.float32)
    rng = np.random.default_rng(7717)

    # Coordinate convention: x in [0, 1], y in [0, 1] (y=1 TOP of vine crown, y=0 BOTTOM hanging tips!)
    # Helper to composite a local patch smoothly over canvas
    def stamp_ivy_leaf(cx, cy, length, width, angle_rad, tone=0.5, bright_tip=0.5):
        # Compute conservative bounding box in pixels
        rad = max(length, width) * 1.15
        x0 = max(0, int((cx - rad) * N))
        x1 = min(N, int((cx + rad) * N) + 2)
        y0 = max(0, int((cy - rad) * N))
        y1 = min(N, int((cy + rad) * N) + 2)
        if x1 <= x0 or y1 <= y0:
            return
        xs = (np.arange(x0, x1, dtype=np.float32) + 0.5) / N - cx
        ys = (np.arange(y0, y1, dtype=np.float32) + 0.5) / N - cy
        gy, gx = np.meshgrid(ys, xs, indexing="ij")

        # Rotate into leaf local space: +u along leaf axis from petiole base (-0.35) to tip (+1.0), v sideways
        ca, sa = math.cos(-angle_rad), math.sin(-angle_rad)
        lu = (gx * ca - gy * sa) / max(1e-4, length)
        lv = (gx * sa + gy * ca) / max(1e-4, width)

        # Authentic heart-shaped (cordate) ivy leaf contour!
        # u in [-0.30, 1.0]: base has twin rounded lobes dipping gently at lv=0; waist widens near u=0.08; tapers gracefully to pointed tip at u=1.0!
        av = np.abs(lv)
        # Heart lobe notch at base (u < 0): dip pulls inward near center av=0
        u_base_edge = -0.26 * np.sin(np.clip(av * 1.35, 0.0, 1.0) * math.pi)
        # Width envelope along length u
        t_len = np.clip((lu + 0.24) / 1.24, 0.0, 1.0)
        # Broad cordate shoulders peaking around t=0.28, sweeping smoothly to pointed acuminate tip
        half_w = np.sin(np.power(t_len, 0.68) * math.pi) * (1.06 - 0.20 * t_len)
        # Subtle ivy shoulder lobe ripple for organic hand-painted silhouette
        half_w = half_w * (1.0 + 0.06 * np.sin(t_len * math.pi * 3.0))

        # Signed distance inside leaf (positive inside)
        d_side = half_w - av
        d_base = lu - u_base_edge
        d_tip  = 1.0 - lu
        sdf = np.minimum(d_side, np.minimum(d_base * 1.6, d_tip * 1.8))

        # Crisp painterly anime edge (zero dark outline!)
        mask = smoothstep(-0.022, 0.024, sdf)
        if not np.any(mask > 0.005):
            return

        # Rich Rinascita deep-emerald -> sunlit jade-lime gradient (ZERO soot!)
        c_deep_teal = hex_rgb("#134B3A")
        c_emerald   = hex_rgb("#1F7346")
        c_jade_sun  = hex_rgb("#48A852")
        c_tip_glow  = hex_rgb("#82D064")
        c_vein_hi   = hex_rgb("#9EE084")

        t_grad = np.clip(t_len * 0.78 + 0.22 * (1.0 - np.clip(av / np.maximum(half_w, 0.05), 0.0, 1.0)), 0.0, 1.0)
        t_grad = np.clip(t_grad + (tone - 0.5) * 0.22, 0.0, 1.0)
        lcol = c_deep_teal * (1.0 - smoothstep(0.0, 0.50, t_grad)[:, :, None]) + c_emerald * smoothstep(0.0, 0.50, t_grad)[:, :, None]
        t_sun = smoothstep(0.38, 0.92, t_grad)
        lcol = lcol * (1.0 - t_sun[:, :, None]) + c_jade_sun * t_sun[:, :, None]
        t_tip = smoothstep(0.68, 1.00, t_grad) * (0.45 + 0.55 * bright_tip)
        lcol = lcol * (1.0 - t_tip[:, :, None]) + c_tip_glow * t_tip[:, :, None]

        # Subtle anime cel half-blade lighting split (one half slightly warmer, other cooler jade)
        half_split = smoothstep(-0.06, 0.06, lv)
        lcol = lcol * (0.91 + 0.14 * half_split[:, :, None])

        # Delicate central midrib + two pairs of feathery lateral veins
        midrib = np.exp(-((av * 15.0) ** 2)) * smoothstep(-0.08, 0.12, lu) * (1.0 - smoothstep(0.70, 0.96, lu))
        lat_v1 = np.exp(-(((lu - 0.12 - av * 0.75) * 14.0) ** 2)) * (av > 0.05) * (av < half_w * 0.78)
        lat_v2 = np.exp(-(((lu - 0.42 - av * 0.68) * 14.0) ** 2)) * (av > 0.04) * (av < half_w * 0.72)
        veins = np.clip(midrib * 0.45 + (lat_v1 + lat_v2) * 0.26, 0.0, 0.55)
        lcol = lcol * (1.0 - veins[:, :, None]) + c_vein_hi * veins[:, :, None]

        # Soft cool-emerald cast shadow onto existing canvas beneath this leaf (tinted deep emerald, NEVER black!)
        sh_mask = smoothstep(-0.08, 0.04, sdf) * (1.0 - mask) * alpha[y0:y1, x0:x1] * 0.24
        sub_rgb = rgb[y0:y1, x0:x1]
        sub_rgb = sub_rgb * (1.0 - sh_mask[:, :, None]) + c_deep_teal * (sh_mask[:, :, None] * 0.65)

        # Alpha-over composite
        a_dst = alpha[y0:y1, x0:x1]
        a_out = mask + a_dst * (1.0 - mask)
        safe_a = np.maximum(a_out, 1e-5)
        out_rgb = (lcol * mask[:, :, None] + sub_rgb * (a_dst * (1.0 - mask))[:, :, None]) / safe_a[:, :, None]
        rgb[y0:y1, x0:x1] = np.where(a_out[:, :, None] > 1e-4, out_rgb, sub_rgb)
        alpha[y0:y1, x0:x1] = a_out

    def stamp_vine_stem(pts, radius_base=0.0085, radius_tip=0.0032):
        """Soft painterly sage-emerald curving vine tendrils."""
        c_stem_lo = hex_rgb("#265B38")
        c_stem_hi = hex_rgb("#549652")
        n_pts = len(pts)
        for i in range(n_pts - 1):
            p0 = pts[i]
            p1 = pts[i + 1]
            t0 = i / max(1, n_pts - 1)
            t1 = (i + 1) / max(1, n_pts - 1)
            r = radius_base * (1.0 - 0.5 * (t0 + t1)) + radius_tip * 0.5 * (t0 + t1)
            pad = r + 0.006
            x0 = max(0, int((min(p0[0], p1[0]) - pad) * N))
            x1 = min(N, int((max(p0[0], p1[0]) + pad) * N) + 2)
            y0 = max(0, int((min(p0[1], p1[1]) - pad) * N))
            y1 = min(N, int((max(p0[1], p1[1]) + pad) * N) + 2)
            if x1 <= x0 or y1 <= y0:
                continue
            xs = (np.arange(x0, x1, dtype=np.float32) + 0.5) / N
            ys = (np.arange(y0, y1, dtype=np.float32) + 0.5) / N
            gy, gx = np.meshgrid(ys, xs, indexing="ij")
            dx, dy = p1[0] - p0[0], p1[1] - p0[1]
            l2 = max(1e-7, dx * dx + dy * dy)
            proj = np.clip(((gx - p0[0]) * dx + (gy - p0[1]) * dy) / l2, 0.0, 1.0)
            dist = np.sqrt((gx - (p0[0] + proj * dx)) ** 2 + (gy - (p0[1] + proj * dy)) ** 2)
            mask = smoothstep(r + 0.0022, r - 0.0018, dist)
            if not np.any(mask > 0.005):
                continue
            hl = np.clip(1.0 - dist / max(r, 1e-4), 0.0, 1.0)
            scol = c_stem_lo * (1.0 - hl[:, :, None] * 0.65) + c_stem_hi * (hl[:, :, None] * 0.65)
            a_dst = alpha[y0:y1, x0:x1]
            a_out = mask + a_dst * (1.0 - mask)
            safe_a = np.maximum(a_out, 1e-5)
            rgb[y0:y1, x0:x1] = (scol * mask[:, :, None] + rgb[y0:y1, x0:x1] * (a_dst * (1.0 - mask))[:, :, None]) / safe_a[:, :, None]
            alpha[y0:y1, x0:x1] = a_out

    def stamp_bougainvillea_bract(cx, cy, length, width, angle_rad, mode="magenta"):
        """Single papery Rinascita/Okhema bougainvillea bract with luminous painterly watercolor gradient!"""
        rad = max(length, width) * 1.15
        x0 = max(0, int((cx - rad) * N))
        x1 = min(N, int((cx + rad) * N) + 2)
        y0 = max(0, int((cy - rad) * N))
        y1 = min(N, int((cy + rad) * N) + 2)
        if x1 <= x0 or y1 <= y0:
            return
        xs = (np.arange(x0, x1, dtype=np.float32) + 0.5) / N - cx
        ys = (np.arange(y0, y1, dtype=np.float32) + 0.5) / N - cy
        gy, gx = np.meshgrid(ys, xs, indexing="ij")

        ca, sa = math.cos(-angle_rad), math.sin(-angle_rad)
        lu = (gx * ca - gy * sa) / max(1e-4, length)
        lv = (gx * sa + gy * ca) / max(1e-4, width)
        av = np.abs(lv)

        # Graceful papery ovate-pointed bougainvillea bract (u in [0.0, 1.0])
        t = np.clip(lu, 0.0, 1.0)
        half_w = np.sin(np.power(t, 0.72) * math.pi) * (1.05 - 0.14 * t)
        # Subtle delicate papery crinkle along edge
        half_w = half_w * (1.0 + 0.045 * np.sin(t * math.pi * 4.0))
        sdf = np.minimum(half_w - av, np.minimum(lu * 2.2, (1.0 - lu) * 2.2))
        mask = smoothstep(-0.025, 0.028, sdf)
        if not np.any(mask > 0.005):
            return

        if mode == "magenta":
            c_base = hex_rgb("#B81D63")
            c_mid  = hex_rgb("#EC3E88")
            c_hi   = hex_rgb("#FF88B8")
            c_vein = hex_rgb("#FFC4DE")
        elif mode == "coral":
            c_base = hex_rgb("#DF4278")
            c_mid  = hex_rgb("#FF779C")
            c_hi   = hex_rgb("#FFC6D6")
            c_vein = hex_rgb("#FFF0F5")
        else:  # sunlit blush-rose
            c_base = hex_rgb("#D62F7A")
            c_mid  = hex_rgb("#FA6298")
            c_hi   = hex_rgb("#FFB4CE")
            c_vein = hex_rgb("#FFE6F0")

        # Luminous papery watercolor wash (brightest along sunlit upper rim & outer half!)
        edge_glow = np.clip(1.0 - np.clip(sdf * 1.4, 0.0, 1.0), 0.0, 1.0)
        g_t = np.clip(t * 0.72 + edge_glow * 0.28, 0.0, 1.0)
        bcol = c_base * (1.0 - smoothstep(0.0, 0.45, g_t)[:, :, None]) + c_mid * smoothstep(0.0, 0.45, g_t)[:, :, None]
        hi_t = smoothstep(0.45, 0.96, g_t)
        bcol = bcol * (1.0 - hi_t[:, :, None]) + c_hi * hi_t[:, :, None]

        # Delicate translucent papery bract mid-vein
        vein = np.exp(-((av * 14.0) ** 2)) * smoothstep(0.05, 0.25, t) * (1.0 - smoothstep(0.75, 0.98, t)) * 0.32
        bcol = bcol * (1.0 - vein[:, :, None]) + c_vein * vein[:, :, None]

        # Soft magenta-rose tint cast softly beneath (zero black soot!)
        sh_mask = smoothstep(-0.09, 0.03, sdf) * (1.0 - mask) * alpha[y0:y1, x0:x1] * 0.16
        sub_rgb = rgb[y0:y1, x0:x1]
        sub_rgb = sub_rgb * (1.0 - sh_mask[:, :, None]) + c_base * (sh_mask[:, :, None] * 0.55)

        a_dst = alpha[y0:y1, x0:x1]
        a_out = mask + a_dst * (1.0 - mask)
        safe_a = np.maximum(a_out, 1e-5)
        rgb[y0:y1, x0:x1] = (bcol * mask[:, :, None] + sub_rgb * (a_dst * (1.0 - mask))[:, :, None]) / safe_a[:, :, None]
        alpha[y0:y1, x0:x1] = a_out

    def stamp_bougainvillea_bloom(cx, cy, scale, base_ang, mode="magenta"):
        """Iconic 3-bract papery bougainvillea blossom + sunlit cream-gold stamen tube core!"""
        for k in range(3):
            ang = base_ang + k * (2.0 * math.pi / 3.0) + rng.uniform(-0.18, 0.18)
            bl = scale * rng.uniform(0.92, 1.12)
            bw = scale * rng.uniform(0.56, 0.68)
            # Slight offset from center so 3 bracts cup the central cream flower core
            ox = cx + math.cos(ang) * scale * 0.08
            oy = cy + math.sin(ang) * scale * 0.08
            stamp_bougainvillea_bract(ox, oy, bl, bw, ang, mode=mode)

        # Tiny glowing sunlit ivory-gold stamen core
        r_core = scale * 0.22
        x0 = max(0, int((cx - r_core * 1.5) * N))
        x1 = min(N, int((cx + r_core * 1.5) * N) + 2)
        y0 = max(0, int((cy - r_core * 1.5) * N))
        y1 = min(N, int((cy + r_core * 1.5) * N) + 2)
        if x1 > x0 and y1 > y0:
            xs = (np.arange(x0, x1, dtype=np.float32) + 0.5) / N - cx
            ys = (np.arange(y0, y1, dtype=np.float32) + 0.5) / N - cy
            gy, gx = np.meshgrid(ys, xs, indexing="ij")
            rr = np.sqrt(gx * gx + gy * gy) / r_core
            cmask = smoothstep(1.05, 0.55, rr)
            c_cream = hex_rgb("#FFF9E4")
            c_gold  = hex_rgb("#FFD978")
            ccol = c_gold * (1.0 - np.clip(1.0 - rr, 0.0, 1.0)[:, :, None]) + c_cream * np.clip(1.0 - rr, 0.0, 1.0)[:, :, None]
            a_dst = alpha[y0:y1, x0:x1]
            a_out = cmask + a_dst * (1.0 - cmask)
            safe_a = np.maximum(a_out, 1e-5)
            rgb[y0:y1, x0:x1] = (ccol * cmask[:, :, None] + rgb[y0:y1, x0:x1] * (a_dst * (1.0 - cmask))[:, :, None]) / safe_a[:, :, None]
            alpha[y0:y1, x0:x1] = a_out

    # ------------------------------------------------------------------
    # COMPOSE LUSH CASCADING IVY + BOUGAINVILLEA GARLAND TAPESTRY!
    # ------------------------------------------------------------------
    # 1) 4 gracefully draping main vine stems cascading from upper crown (y~0.95) down to trailing tips (y~0.08..0.24)
    vine_paths = [
        [(0.18, 0.94), (0.14, 0.78), (0.19, 0.58), (0.15, 0.36), (0.18, 0.16)],
        [(0.42, 0.96), (0.37, 0.76), (0.44, 0.54), (0.39, 0.30), (0.43, 0.08)],
        [(0.64, 0.95), (0.69, 0.75), (0.62, 0.52), (0.68, 0.32), (0.63, 0.12)],
        [(0.84, 0.93), (0.87, 0.76), (0.82, 0.56), (0.86, 0.38), (0.82, 0.22)],
        # Upper horizontal arch garland linking crown!
        [(0.08, 0.86), (0.28, 0.91), (0.52, 0.89), (0.76, 0.91), (0.93, 0.85)],
    ]
    for path in vine_paths:
        # Subdivide smoothly
        smooth_pts = []
        for i in range(len(path) - 1):
            p0, p1 = path[i], path[i + 1]
            for s in range(6):
                t = s / 6.0
                smooth_pts.append((p0[0] + (p1[0] - p0[0]) * t, p0[1] + (p1[1] - p0[1]) * t))
        smooth_pts.append(path[-1])
        stamp_vine_stem(smooth_pts, radius_base=0.0075, radius_tip=0.0032)

    # 2) Background layer of deep-emerald heart-shaped ivy leaves along the upper crown & cascading vines
    leaf_specs = []
    for path in vine_paths:
        for i in range(len(path) - 1):
            p0, p1 = path[i], path[i + 1]
            seg_ang = math.atan2(p1[1] - p0[1], p1[0] - p0[0])
            n_pairs = 5
            for k in range(n_pairs):
                t = (k + 0.4) / float(n_pairs)
                px = p0[0] + (p1[0] - p0[0]) * t
                py = p0[1] + (p1[1] - p0[1]) * t
                height_scale = 0.68 + 0.45 * py  # fuller leaves at upper crown, delicate tapering tips below!
                for side in (-1.0, 1.0):
                    ang = seg_ang + side * rng.uniform(0.65, 1.28)
                    ox = px + math.cos(ang) * rng.uniform(0.015, 0.045) * height_scale
                    oy = py + math.sin(ang) * rng.uniform(0.015, 0.045) * height_scale
                    if 0.04 < ox < 0.96 and 0.04 < oy < 0.96:
                        L = rng.uniform(0.072, 0.112) * height_scale
                        W = L * rng.uniform(0.56, 0.72)
                        leaf_specs.append((ox, oy, L, W, ang, rng.uniform(0.15, 0.85), rng.uniform(0.2, 0.9)))

    # Sort back-to-front by tone so darker deep-emerald leaves sit naturally beneath brighter sunlit jade leaves!
    leaf_specs.sort(key=lambda s: s[5])
    for ox, oy, L, W, ang, tone, btip in leaf_specs:
        stamp_ivy_leaf(ox, oy, L, W, ang, tone=tone, bright_tip=btip)

    # 3) Foreground interleaved lush bougainvillea blossom clusters (Rinascita magenta-rose & sunlit coral-pink!)
    cluster_centers = [
        (0.22, 0.84, 1.15, "magenta"),
        (0.50, 0.86, 1.22, "coral"),
        (0.78, 0.83, 1.12, "blush"),
        (0.18, 0.60, 1.02, "coral"),
        (0.42, 0.64, 1.18, "magenta"),
        (0.65, 0.60, 1.10, "blush"),
        (0.84, 0.58, 0.96, "magenta"),
        (0.39, 0.36, 1.04, "coral"),
        (0.66, 0.36, 0.98, "magenta"),
        (0.16, 0.36, 0.88, "blush"),
        (0.43, 0.16, 0.82, "magenta"),
        (0.63, 0.19, 0.80, "coral"),
    ]
    modes = ["magenta", "coral", "blush"]
    for cx, cy, sc, primary_mode in cluster_centers:
        # 4 to 6 lush overlapping tri-bract blooms per cluster!
        n_blooms = 5 if sc >= 1.0 else 4
        for b in range(n_blooms):
            ba = (b / float(n_blooms)) * 2.0 * math.pi + rng.uniform(-0.35, 0.35)
            br = rng.uniform(0.010, 0.058) * sc if b > 0 else 0.0
            bx = np.clip(cx + math.cos(ba) * br, 0.06, 0.94)
            by = np.clip(cy + math.sin(ba) * br, 0.06, 0.94)
            b_sc = rng.uniform(0.044, 0.064) * sc
            # Mix magenta-rose & sunlit coral-pink inside each cluster for rich painterly sparkle!
            m_pick = primary_mode if (b % 2 == 0) else modes[(modes.index(primary_mode) + 1) % 3]
            stamp_bougainvillea_bloom(bx, by, b_sc, rng.uniform(0.0, 2.0 * math.pi), mode=m_pick)

    # 4) A handful of bright sunlit hero emerald ivy leaves peeking cleanly over edges of clusters for true 3D interleaving!
    for (ox, oy, ang, sc) in [
        (0.30, 0.78, -0.8, 0.95), (0.60, 0.76, -2.2, 0.92), (0.26, 0.50, -1.1, 0.88),
        (0.54, 0.50, -1.9, 0.90), (0.76, 0.48, -1.2, 0.85), (0.48, 0.25, -1.4, 0.76),
    ]:
        stamp_ivy_leaf(ox, oy, 0.088 * sc, 0.056 * sc, ang, tone=0.78, bright_tip=0.92)

    # Crisp clean alpha threshold + 20px outward color dilation so ZERO dark/white fringes ever appear!
    alpha_clean = np.clip(alpha, 0.0, 1.0)
    rgb_clean = dilate_rgb_alpha(np.clip(rgb, 0.0, 1.0), alpha_clean, iters=22)
    rgba = np.concatenate([rgb_clean, alpha_clean[:, :, None]], axis=-1)

    save_png(rgba, "Foliage_VineBougainvillea.png", has_alpha=True)


# ==============================================================================
# 4. REFINE PLAZA TILE (2048x2048 ASYMMETRICAL 4x4 TRAVERTINE + SPARSE LAPIS!)
# ==============================================================================
def paint_plaza_tile_refined():
    N = 2048
    v_1d = np.linspace(0.0, 1.0, N, endpoint=False, dtype=np.float32)
    u_1d = np.linspace(0.0, 1.0, N, endpoint=False, dtype=np.float32)
    y, x = np.meshgrid(v_1d, u_1d, indexing="ij")

    # Seamless travertine horizontal-mineral wash & soft limestone veining (2048 crispness!)
    wash_macro = fbm_2d(N, N, 4, 4, octaves=4, seed=8401, tile_x=True, tile_y=True)
    wash_med   = fbm_2d(N, N, 12, 12, octaves=4, seed=8419, tile_x=True, tile_y=True)
    trav_pore  = fbm_2d(N, N, 48, 16, octaves=4, seed=8431, tile_x=True, tile_y=True)
    vein_warp  = fbm_2d(N, N, 6, 6, octaves=5, seed=8447, tile_x=True, tile_y=True)

    # Soft seamless horizontal & diagonal travertine sedimentary veins
    vp1 = (x * 1.0 + y * 4.0 + vein_warp * 1.35) * 2.0 * math.pi
    vein1 = np.power(np.clip(1.0 - np.abs(np.sin(vp1)), 0.0, 1.0), 16.0)
    vp2 = (x * 3.0 - y * 2.0 + wash_med * 1.15) * 2.0 * math.pi
    vein2 = np.power(np.clip(1.0 - np.abs(np.sin(vp2)), 0.0, 1.0), 20.0)

    # ------------------------------------------------------------------
    # 4x4 ASYMMETRICAL OPUS-SECTILE TRAVERTINE FLAGSTONE LAYOUT!
    # ------------------------------------------------------------------
    # Base 4x4 grid (gx, gy in [0, 4)):
    gx = x * 4.0
    gy = y * 4.0
    ix = np.floor(gx).astype(np.int32) % 4
    iy = np.floor(gy).astype(np.int32) % 4
    fx = gx - np.floor(gx)  # [0, 1) inside cell
    fy = gy - np.floor(gy)

    # Asymmetrical opus-sectile subdivision:
    # We merge/offset specific slabs across the 4x4 grid so the floor reads as grand handcrafted
    # asymmetrical travertine flagstones rather than a rigid uniform bathroom grid:
    # - Hero square flagstones at (0,0), (2,2), (3,1), (1,3)
    # - Paired rectangular runner slabs split asymmetrically (at 0.58 or 0.42) on select cells:
    #   * Horizontal sub-joint in cells (1,0), (3,2) at fy = 0.56
    #   * Vertical sub-joint in cells (0,1), (2,3) at fx = 0.44
    #   * Elongated grand 2x1 flagstone effect by softening the shared internal seam between (1,2)&(2,2) -> keep crisp perimeter!
    # Better yet: assign every pixel a clean unique slab_id AND exact distance to nearest mortar joint!
    d_x0 = np.minimum(fx, 1.0 - fx)
    d_y0 = np.minimum(fy, 1.0 - fy)

    # Suppress 4 internal cell edges to create 4 grand 2x1 rectangular travertine flagstones seamlessly!
    # 1) Merge (1,0) & (2,0) across x=2 edge (in row iy==0)
    # 2) Merge (3,2) & (0,2) across x=0 edge (in row iy==2)
    # 3) Merge (0,1) & (0,2) -> wait keep non-overlapping! Merge (0,3) & (0,0)? Keep corners clean for inlays!
    # Clean non-overlapping 4x4 opus-sectile pairing (leaves corners (0,0) and (2,2) crisp for inlays!):
    #   - Horizontal 2x1 grand slabs: (1,0)+(2,0) [seam at x=2 suppressed], (3,2)+(0,2) [seam at x=0 suppressed]
    #   - Vertical 1x2 grand slabs:   (3,0)+(3,1) [seam at y=1 suppressed], (1,2)+(1,3) [seam at y=3 suppressed]
    #   - Asymmetric cut slabs: (0,1) split horizontally at fy=0.45; (2,3) split horizontally at fy=0.55;
    #                           (2,1) split vertically at fx=0.56;   (0,3) split vertically at fx=0.44;
    #   - Grand square flagstones: (0,0), (2,2), (1,1), (3,3) (each with subtle framed bevel!)

    # Compute exact suppressed edges
    supp_right_x = ((iy == 0) & (ix == 1)) | ((iy == 2) & (ix == 3))
    supp_left_x  = ((iy == 0) & (ix == 2)) | ((iy == 2) & (ix == 0))
    supp_top_y   = ((ix == 3) & (iy == 0)) | ((ix == 1) & (iy == 2))
    supp_bot_y   = ((ix == 3) & (iy == 1)) | ((ix == 1) & (iy == 3))

    dx_l = np.where(supp_left_x,  1.0, fx)
    dx_r = np.where(supp_right_x, 1.0, 1.0 - fx)
    dy_b = np.where(supp_bot_y,   1.0, fy)
    dy_t = np.where(supp_top_y,   1.0, 1.0 - fy)
    dist_grid = np.minimum(np.minimum(dx_l, dx_r), np.minimum(dy_b, dy_t))

    # Asymmetrical internal cuts inside the 4 subdivided cells
    cut_h1 = np.where((ix == 0) & (iy == 1), np.abs(fy - 0.45), 1.0)
    cut_h2 = np.where((ix == 2) & (iy == 3), np.abs(fy - 0.55), 1.0)
    cut_v1 = np.where((ix == 2) & (iy == 1), np.abs(fx - 0.56), 1.0)
    cut_v2 = np.where((ix == 0) & (iy == 3), np.abs(fx - 0.44), 1.0)
    dist_edge = np.minimum.reduce([dist_grid, cut_h1, cut_h2, cut_v1, cut_v2])

    # Unique deterministic slab ID for each opus-sectile flagstone (so merged slabs share ONE uniform stone color!)
    slab_ix = ix.copy()
    slab_iy = iy.copy()
    slab_sub = np.zeros_like(ix)
    # Merged 2x1 / 1x2 slabs share canonical ID
    slab_ix = np.where((iy == 0) & (ix == 2), 1, slab_ix)
    slab_ix = np.where((iy == 2) & (ix == 0), 3, slab_ix)
    slab_iy = np.where((ix == 3) & (iy == 1), 0, slab_iy)
    slab_iy = np.where((ix == 1) & (iy == 3), 2, slab_iy)
    # Subdivided cells get distinct sub-slab IDs
    slab_sub = np.where((ix == 0) & (iy == 1) & (fy >= 0.45), 1, slab_sub)
    slab_sub = np.where((ix == 2) & (iy == 3) & (fy >= 0.55), 2, slab_sub)
    slab_sub = np.where((ix == 2) & (iy == 1) & (fx >= 0.56), 3, slab_sub)
    slab_sub = np.where((ix == 0) & (iy == 3) & (fx >= 0.44), 4, slab_sub)

    slab_hash = np.sin(slab_ix * 53.7 + slab_iy * 97.3 + slab_sub * 29.1 + 3.14) * 43758.5453
    slab_hash = (slab_hash - np.floor(slab_hash)).astype(np.float32)

    # ------------------------------------------------------------------
    # UNDERSTATED DUSTY-LAPIS DIAMOND INLAYS EVERY 4 TILES!
    # ------------------------------------------------------------------
    # Placed ONLY at grand intersections (0, 0) and (2, 2) of the 4x4 grid (every 4th tile cadence!)
    # Wrap distance in 4x4 grid space to (0,0) and (2,2):
    def wrap_dist_4(a, target):
        d = (a - target + 2.0) % 4.0 - 2.0
        return d

    d1x, d1y = wrap_dist_4(gx, 0.0), wrap_dist_4(gy, 0.0)
    d2x, d2y = wrap_dist_4(gx, 2.0), wrap_dist_4(gy, 2.0)
    dia1 = np.abs(d1x) + np.abs(d1y)
    dia2 = np.abs(d2x) + np.abs(d2y)
    d_dia = np.minimum(dia1, dia2)
    # Nearest inlay local coordinates for subtle tiny compass detail
    use_1 = (dia1 <= dia2)
    loc_dx = np.where(use_1, d1x, d2x)
    loc_dy = np.where(use_1, d1y, d2y)

    # Refined modest diamond radius (0.28 of 1 tile -> elegant classical accent, NOT loud bathroom grid!)
    R_dia = 0.28
    is_lapis = (d_dia < R_dia)
    dist_dia_edge = np.abs(d_dia - R_dia) * 0.7071

    # Whisper-thin brushed champagne-gold bezel framing the dusty-lapis diamond + delicate inner diamond pip!
    gold_bezel = np.clip(1.0 - np.abs(d_dia - (R_dia - 0.018)) / 0.015, 0.0, 1.0) * is_lapis
    gold_star  = sharp_4pt_star(loc_dx, loc_dy, 0.115, 0.024, edge_soft=0.05) * is_lapis
    gold_mask  = np.clip(np.maximum(gold_bezel, gold_star), 0.0, 1.0)

    # Fine soft travertine mortar seams (suppressed inside the lapis diamond!)
    eff_dist = np.where(is_lapis, dist_dia_edge, np.minimum(dist_edge, dist_dia_edge))
    seam = np.exp(-((eff_dist * 175.0) ** 2)) * (1.0 - gold_mask * 0.75)

    # Subtle sunlit bevel catchlight along top/left edges of travertine flagstones
    bevel_hi = np.exp(-(((eff_dist - 0.014) * 95.0) ** 2)) * ((dx_l < 0.03) | (dy_t < 0.03)).astype(np.float32) * (~is_lapis) * 0.035
    bevel_lo = np.exp(-(((eff_dist - 0.014) * 95.0) ** 2)) * ((dx_r < 0.03) | (dy_b < 0.03)).astype(np.float32) * (~is_lapis) * 0.035

    # --- PALETTE: WARM CHAMPAGNE & COOL PEARL TRAVERTINE (#D4CCC0 .. #E2DACB) ---
    c_pearl_cool  = hex_rgb("#D4CCC0")  # (0.831, 0.800, 0.753)
    c_pearl_mid   = hex_rgb("#DAD4C9")  # (0.855, 0.831, 0.788)
    c_champ_warm  = hex_rgb("#E2DACB")  # (0.886, 0.855, 0.796)
    c_vein_warm   = hex_rgb("#C3B7A4")
    c_vein_cool   = hex_rgb("#BCB8B2")
    c_seam_mortar = hex_rgb("#ACA396")
    # Understated dusty-lapis slate-blue (desaturated aristocratic stone inlay!)
    c_lapis_lo    = hex_rgb("#536A8A")
    c_lapis_hi    = hex_rgb("#6E85A5")
    c_lapis_vein  = hex_rgb("#8FA4BE")
    # Subtle antique champagne-gold hairline bezel
    c_gold_mid    = hex_rgb("#C2A058")
    c_gold_hi     = hex_rgb("#DEC27E")

    # Blend warm champagne & cool pearl across individual opus-sectile flagstones!
    t_slab = np.clip(0.15 + 0.70 * slab_hash + 0.20 * (wash_macro - 0.5), 0.0, 1.0)[:, :, None]
    stone_col = c_pearl_cool * (1.0 - t_slab) + c_champ_warm * t_slab
    # Soft mid-pearl balance + delicate painterly travertine mineral mottling
    stone_col = stone_col * (0.96 + 0.06 * wash_med[:, :, None] + 0.025 * (trav_pore[:, :, None] - 0.5))
    # Subtle horizontal sedimentary travertine veins
    stone_col = stone_col * (1.0 - vein1[:, :, None] * 0.14) + c_vein_warm * (vein1[:, :, None] * 0.14)
    stone_col = stone_col * (1.0 - vein2[:, :, None] * 0.09) + c_vein_cool * (vein2[:, :, None] * 0.09)

    # Understated dusty-lapis diamond inlay
    t_lap = np.clip(0.28 + 0.52 * wash_med + 0.22 * (wash_macro - 0.5), 0.0, 1.0)[:, :, None]
    lapis_col = c_lapis_lo * (1.0 - t_lap) + c_lapis_hi * t_lap
    lapis_col = lapis_col * (1.0 - vein1[:, :, None] * 0.16) + c_lapis_vein * (vein1[:, :, None] * 0.16)

    col = np.where(is_lapis[:, :, None], lapis_col, stone_col)
    col = col + bevel_hi[:, :, None] - bevel_lo[:, :, None]
    # Carve gentle refined travertine mortar seams
    col = col * (1.0 - seam[:, :, None] * 0.42) + c_seam_mortar * (seam[:, :, None] * 0.42)

    # Hairline antique champagne-gold bezel
    g_t = np.clip(0.35 + 0.50 * wash_med + 0.15 * trav_pore, 0.0, 1.0)[:, :, None]
    gold_col = c_gold_mid * (1.0 - g_t) + c_gold_hi * g_t
    col = np.clip(col * (1.0 - gold_mask[:, :, None]) + gold_col * gold_mask[:, :, None], 0.0, 1.0)

    # Matching 2048x2048 Normal & ARM (so zero ghost seams remain from old 2x2 blue grid!)
    height = (
        0.58
        + (slab_hash - 0.5) * 0.025
        + (wash_med - 0.5) * 0.035
        + (trav_pore - 0.5) * 0.022
        - vein1 * 0.015
        - is_lapis.astype(np.float32) * 0.015
        - seam * 0.24
        + gold_mask * 0.11
    )
    norm = normal_from_height(height, strength=4.2, tile_x=True, tile_y=True)

    ao = np.clip(1.0 - seam * 0.30 - bevel_lo * 1.1, 0.62, 1.0)
    rough = np.clip(
        0.46
        + (1.0 - wash_med) * 0.10
        + (1.0 - trav_pore) * 0.05
        - is_lapis.astype(np.float32) * 0.08
        + seam * 0.28
        - gold_mask * 0.22,
        0.22, 0.84
    )
    metal = np.clip(gold_mask * 0.88, 0.0, 1.0)
    arm = np.stack([ao, rough, metal], axis=-1)

    save_png(col,  "Plaza_Tile_Albedo.png", has_alpha=False)
    save_png(norm, "Plaza_Tile_Normal.png", has_alpha=False)
    save_png(arm,  "Plaza_Tile_ARM.png",    has_alpha=False)


if __name__ == "__main__":
    print("=== PAINTING PHASE 2 CITADEL POLISH TEXTURES ===")
    paint_silk_canopy_royal()
    paint_carpet_royal_meridian()
    paint_foliage_vine_bougainvillea()
    paint_plaza_tile_refined()
    print("=== ALL CITADEL POLISH TEXTURES COMPLETE ===")
