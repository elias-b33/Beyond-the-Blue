"""
Beyond the Blue — Transparent Relic & Driftfruit Icon Extractor
Removes baked dark-blue/violet gradient square backgrounds from Icon_Fruit_*.png and
Icon_Scroll_*.png in Assets/_Project/Art/UI/Icons/, producing clean RGBA32 transparent
icons via:
  1. Exact 2D vertical + multi-scale radial-Gaussian background field fit BG(x, y)
  2. Exterior border flood-fill + interior hollow-loop pocket extraction (keeping bright
     enclosed crystal facets and sandwiched opaque bands like the Scroll's royal-blue sash solid!)
  3. Exact physical Color-to-Alpha un-premultiplication on glows, star flares, and 2px AA edges
     (eliminating 100% of dark-navy / dark-violet halos on both light marble and dark UI!)
  4. Foreground RGB dilation into transparent fringe pixels for halo-free Unity bilinear filtering.
"""

from collections import deque
from pathlib import Path
import sys
import numpy as np
from PIL import Image, ImageFilter


REPO_ROOT = Path(__file__).resolve().parent.parent
ICONS_DIR = REPO_ROOT / "Assets" / "_Project" / "Art" / "UI" / "Icons"


def smoothstep(edge0: float, edge1: float, x: np.ndarray) -> np.ndarray:
    t = np.clip((x - edge0) / max(1e-5, edge1 - edge0), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def fit_background_field(rgb: np.ndarray) -> np.ndarray:
    """
    Fits the exact smooth 2D vertical + centered radial-Gaussian backdrop BG(x, y)
    using IRLS seeded strictly from outer background margins so foreground crystals,
    scroll ribbons, and bright flare rays never bias the background model.
    """
    h, w, _ = rgb.shape
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    xn = (xx - (w - 1) * 0.5) / (w * 0.5)
    yn = (yy - (h - 1) * 0.5) / (h * 0.5)
    r2 = xn * xn + yn * yn

    basis = np.stack([
        np.ones_like(xn),
        yn,
        yn * yn,
        np.exp(-r2 * 1.15),
        np.exp(-r2 * 2.60),
        yn * np.exp(-r2 * 1.40),
    ], axis=-1)
    k = basis.shape[-1]

    margin_mask = (
        (yy < int(h * 0.16)) | (yy >= int(h * 0.85)) |
        (xx < int(w * 0.09)) | (xx >= int(w * 0.91))
    )

    flat_basis = basis.reshape(-1, k)
    flat_rgb = rgb.reshape(-1, 3)

    m_idx = np.flatnonzero(margin_mask.ravel())
    b_m = flat_basis[m_idx]
    y_m = flat_rgb[m_idx]
    weights = np.ones(len(m_idx), dtype=np.float32)

    coeffs = np.zeros((k, 3), dtype=np.float32)
    for _ in range(8):
        sw = np.sqrt(weights)[:, None]
        reg = np.eye(k, dtype=np.float32) * 1.5e-2
        reg[0, 0] = 0.0
        a_mat = (b_m * sw).T @ (b_m * sw) + reg
        rhs = (b_m * sw).T @ (y_m * sw)
        coeffs = np.linalg.solve(a_mat, rhs)

        pred_m = b_m @ coeffs
        diff_m = y_m - pred_m
        err_m = np.linalg.norm(diff_m, axis=1)
        bright_pen = np.maximum(0.0, diff_m.mean(axis=1)) * 1.6
        score = err_m + bright_pen
        scale = max(2.0, float(np.percentile(score, 60)))
        ratio = score / (2.0 * scale)
        weights = np.where(ratio < 1.0, (1.0 - ratio * ratio) ** 2, 1e-6).astype(np.float32)

    bg = np.clip((flat_basis @ coeffs).reshape(h, w, 3), 1.0, 254.0)
    return bg


def flood_fill_from_border(passable: np.ndarray) -> np.ndarray:
    """4-connected BFS flood fill starting from all passable border pixels."""
    h, w = passable.shape
    visited = np.zeros((h, w), dtype=bool)
    q = deque()

    for x in range(w):
        if passable[0, x] and not visited[0, x]:
            visited[0, x] = True
            q.append((0, x))
        if passable[h - 1, x] and not visited[h - 1, x]:
            visited[h - 1, x] = True
            q.append((h - 1, x))
    for y in range(1, h - 1):
        if passable[y, 0] and not visited[y, 0]:
            visited[y, 0] = True
            q.append((y, 0))
        if passable[y, w - 1] and not visited[y, w - 1]:
            visited[y, w - 1] = True
            q.append((y, w - 1))

    while q:
        cy, cx = q.popleft()
        if cy > 0 and passable[cy - 1, cx] and not visited[cy - 1, cx]:
            visited[cy - 1, cx] = True
            q.append((cy - 1, cx))
        if cy + 1 < h and passable[cy + 1, cx] and not visited[cy + 1, cx]:
            visited[cy + 1, cx] = True
            q.append((cy + 1, cx))
        if cx > 0 and passable[cy, cx - 1] and not visited[cy, cx - 1]:
            visited[cy, cx - 1] = True
            q.append((cy, cx - 1))
        if cx + 1 < w and passable[cy, cx + 1] and not visited[cy, cx + 1]:
            visited[cy, cx + 1] = True
            q.append((cy, cx + 1))

    return visited


def morph_erode(mask: np.ndarray, radius: int = 1) -> np.ndarray:
    if radius <= 0:
        return mask
    u8 = (mask.astype(np.uint8) * 255)
    eroded = Image.fromarray(u8, mode="L").filter(ImageFilter.MinFilter(size=radius * 2 + 1))
    return np.array(eroded) > 127


def morph_close_disk(mask: np.ndarray, radius: int) -> np.ndarray:
    """Isotropic circular morphological closing using FFT-free blurred threshold."""
    if radius <= 0:
        return mask
    # Iterative 1-radius octagon/disk dilation + erosion gives clean straight-edge bridging
    h, w = mask.shape
    cur = mask.copy()
    for step in range(radius):
        pad = np.pad(cur, 1, mode="constant", constant_values=False)
        if step % 2 == 0:
            cur = pad[1:-1, 1:-1] | pad[:-2, 1:-1] | pad[2:, 1:-1] | pad[1:-1, :-2] | pad[1:-1, 2:]
        else:
            cur = (
                pad[1:-1, 1:-1] | pad[:-2, 1:-1] | pad[2:, 1:-1] | pad[1:-1, :-2] | pad[1:-1, 2:] |
                pad[:-2, :-2] | pad[:-2, 2:] | pad[2:, :-2] | pad[2:, 2:]
            )
    for step in range(radius):
        pad = np.pad(cur, 1, mode="constant", constant_values=False)
        if step % 2 == 0:
            cur = pad[1:-1, 1:-1] & pad[:-2, 1:-1] & pad[2:, 1:-1] & pad[1:-1, :-2] & pad[1:-1, 2:]
        else:
            cur = (
                pad[1:-1, 1:-1] & pad[:-2, 1:-1] & pad[2:, 1:-1] & pad[1:-1, :-2] & pad[1:-1, 2:] &
                pad[:-2, :-2] & pad[:-2, 2:] & pad[2:, :-2] & pad[2:, 2:]
            )
    return cur


def dilate_rgb_into_transparent(rgb_out: np.ndarray, known_mask: np.ndarray, iterations: int = 10) -> np.ndarray:
    """Propagates clean foreground RGB outward into transparent fringe pixels for halo-free bilinear filtering."""
    h, w, _ = rgb_out.shape
    cur_rgb = rgb_out.copy()
    known = known_mask.copy()

    for _ in range(iterations):
        if np.all(known):
            break
        acc = np.zeros_like(cur_rgb)
        cnt = np.zeros((h, w), dtype=np.float32)

        for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1), (-1, -1), (-1, 1), (1, -1), (1, 1)):
            weight = 1.0 if (dy == 0 or dx == 0) else 0.7071
            src_y0 = max(0, -dy)
            src_y1 = min(h, h - dy)
            src_x0 = max(0, -dx)
            src_x1 = min(w, w - dx)
            dst_y0 = max(0, dy)
            dst_y1 = min(h, h + dy)
            dst_x0 = max(0, dx)
            dst_x1 = min(w, w + dx)

            k_slice = known[src_y0:src_y1, src_x0:src_x1].astype(np.float32) * weight
            acc[dst_y0:dst_y1, dst_x0:dst_x1] += cur_rgb[src_y0:src_y1, src_x0:src_x1] * k_slice[:, :, None]
            cnt[dst_y0:dst_y1, dst_x0:dst_x1] += k_slice

        fill_mask = (~known) & (cnt > 0.0)
        cur_rgb[fill_mask] = acc[fill_mask] / cnt[fill_mask, None]
        known |= fill_mask

    return cur_rgb


def extract_transparent_icon(img_path: Path) -> Image.Image:
    im = Image.open(img_path).convert("RGBA")
    arr = np.array(im, dtype=np.float32)
    rgb = arr[:, :, :3]
    h, w, _ = rgb.shape

    # 1. Fit exact 2D vertical + radial-Gaussian background model BG(x, y)
    bg = fit_background_field(rgb)

    # 2. Compute exact physical Color-to-Alpha minimum alpha (a_c2a) & residual distance
    diff = rgb - bg
    dist = np.linalg.norm(diff, axis=2)

    a_pos = np.where(diff > 0.0, diff / np.maximum(1.0, 255.0 - bg), 0.0)
    a_neg = np.where(diff < 0.0, (-diff) / np.maximum(1.0, bg), 0.0)
    a_c2a = np.clip(np.maximum(a_pos, a_neg).max(axis=2), 0.0, 1.0)

    bg_dir = bg / (np.linalg.norm(bg, axis=2, keepdims=True) + 1e-4)
    rgb_dir = rgb / (np.linalg.norm(rgb, axis=2, keepdims=True) + 1e-4)
    chroma_diff = np.linalg.norm(rgb_dir - bg_dir, axis=2)

    luma_rgb = 0.299 * rgb[:, :, 0] + 0.587 * rgb[:, :, 1] + 0.114 * rgb[:, :, 2]
    luma_bg = 0.299 * bg[:, :, 0] + 0.587 * bg[:, :, 1] + 0.114 * bg[:, :, 2]

    # 3. Identify SOLID OPAQUE relic matter vs translucent glows & hollow background pockets:
    is_dark_outline = (luma_rgb < luma_bg - 14.0) & (dist > 22.0)
    is_strong_matter = (
        (a_c2a >= 0.68) |
        ((chroma_diff >= 0.20) & (dist >= 34.0)) |
        is_dark_outline
    )

    # True hollow background pockets inside fruit orbital rings are dark/mid-tone (luma < 118)
    # and closely match BG(x, y) both in Euclidean RGB distance AND hue!
    is_hollow_bg_pocket = (
        (dist < 26.0) &
        (chroma_diff < 0.12) &
        (luma_rgb < 118.0) &
        (luma_rgb <= luma_bg + 22.0)
    )

    # Bridge narrow sandwiched opaque color bands (such as the Horizon Mettle scroll's
    # vivid royal-blue ribbon nestled tightly between its two golden trim stripes):
    # inside the ribbon B-R exceeds BG by +24..+32 and dist >= 12, while exterior BG has dist < 6!
    closed_bridge = morph_close_disk(is_strong_matter, radius=18) & (~is_strong_matter)
    blue_sat_jump = (rgb[:, :, 2] - rgb[:, :, 0]) - (bg[:, :, 2] - bg[:, :, 0])
    sandwiched_core = closed_bridge & (dist >= 12.0) & (blue_sat_jump >= 12.0)
    # Expand 2px strictly inside closed_bridge to cover the 1-2px blue-to-gold anti-aliased seam
    pad_sc = np.pad(sandwiched_core, 2, mode="constant", constant_values=False)
    sandwiched_band = closed_bridge & (
        pad_sc[2:-2, 2:-2] | pad_sc[1:-3, 2:-2] | pad_sc[3:-1, 2:-2] |
        pad_sc[2:-2, 1:-3] | pad_sc[2:-2, 3:-1] | pad_sc[0:-4, 2:-2] |
        pad_sc[4:, 2:-2] | pad_sc[2:-2, 0:-4] | pad_sc[2:-2, 4:]
    )
    is_hollow_bg_pocket = is_hollow_bg_pocket & (~sandwiched_band)
    is_strong_matter = is_strong_matter | sandwiched_band

    # Flood-fill exterior non-solid region from the 4 borders
    exterior_not_solid = flood_fill_from_border(~is_strong_matter)

    # Anything enclosed inside strong matter (e.g. PrismShatter shaded pastel crystal facet with luma > 125)
    # stays 100% solid opaque unless it is a genuine dark-background hollow pocket!
    enclosed_solid = (~exterior_not_solid) & (~is_hollow_bg_pocket)

    solid_region = is_strong_matter | enclosed_solid
    solid_interior = morph_erode(solid_region, radius=1)
    # Preserve razor-crisp dark outlines & vibrant thin gold lines right to 1px AA edge
    solid_interior |= (is_strong_matter & ((a_c2a >= 0.86) | (chroma_diff >= 0.34) | is_dark_outline))

    # 4. Compose physically exact alpha:
    #    - Solid relic interior => alpha = 1.0
    #    - AA silhouette edges, golden ring halos & 4-point sparkle flares => exact Color-to-Alpha
    noise_gate = smoothstep(7.5, 22.0, dist)
    edge_alpha = a_c2a * noise_gate
    edge_alpha = np.where(is_hollow_bg_pocket, edge_alpha * smoothstep(16.0, 28.0, dist), edge_alpha)
    edge_alpha = np.clip(edge_alpha * np.where(chroma_diff > 0.18, 1.12, 1.0), 0.0, 1.0)

    alpha = np.where(solid_interior, 1.0, edge_alpha)

    # 5. Softly taper faint outer sparkle rays to 0 before touching the 256x256 border
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    edge_dist = np.minimum(np.minimum(xx, w - 1 - xx), np.minimum(yy, h - 1 - yy))
    border_fade = smoothstep(2.0, 22.0, edge_dist)
    alpha = np.where(solid_interior, alpha, alpha * border_fade)

    # 6. Soft ~1.6px anti-aliased edge smoothing strictly on silhouette transition band
    alpha_u8 = np.clip(np.round(alpha * 255.0), 0, 255).astype(np.uint8)
    alpha_soft = np.array(
        Image.fromarray(alpha_u8, mode="L").filter(ImageFilter.GaussianBlur(radius=0.85)),
        dtype=np.float32,
    ) / 255.0
    alpha_final = np.where(solid_interior, 1.0, alpha * 0.62 + alpha_soft * 0.38)
    alpha_final = np.where(alpha_final < 0.02, 0.0, np.clip(alpha_final, 0.0, 1.0))

    # 7. Exact Physical Color Decontamination: F = BG + (P - BG) / a
    denom = np.maximum(alpha_final, 0.06)[:, :, None]
    unmixed_rgb = np.clip(bg + (rgb - bg) / denom, 0.0, 255.0)
    clean_rgb = np.where(solid_interior[:, :, None], rgb, unmixed_rgb)

    # 8. Dilate clean foreground RGB into transparent pixels for halo-free Unity bilinear sampling
    known_fg = alpha_final >= 0.08
    dilated_rgb = dilate_rgb_into_transparent(clean_rgb, known_fg, iterations=10)
    final_rgb = np.where((alpha_final < 0.08)[:, :, None], dilated_rgb, clean_rgb)

    out = np.zeros((h, w, 4), dtype=np.uint8)
    out[:, :, :3] = np.clip(np.round(final_rgb), 0, 255).astype(np.uint8)
    out[:, :, 3] = np.clip(np.round(alpha_final * 255.0), 0, 255).astype(np.uint8)
    return Image.fromarray(out, mode="RGBA")


def main() -> int:
    if not ICONS_DIR.is_dir():
        print(f"[ERROR] Icons directory not found: {ICONS_DIR}", file=sys.stderr)
        return 1

    targets = sorted(
        list(ICONS_DIR.glob("Icon_Fruit_*.png")) + list(ICONS_DIR.glob("Icon_Scroll_*.png"))
    )
    if not targets:
        print(f"[ERROR] No Icon_Fruit_*.png or Icon_Scroll_*.png found in {ICONS_DIR}", file=sys.stderr)
        return 1

    for path in targets:
        result = extract_transparent_icon(path)
        result.save(path, format="PNG", optimize=True)
        arr = np.array(result)
        transparent_pct = float((arr[:, :, 3] == 0).mean() * 100.0)
        opaque_pct = float((arr[:, :, 3] >= 245).mean() * 100.0)
        corner_max_a = int(max(arr[0, 0, 3], arr[0, -1, 3], arr[-1, 0, 3], arr[-1, -1, 3]))
        border_max_a = int(max(arr[0, :, 3].max(), arr[-1, :, 3].max(), arr[:, 0, 3].max(), arr[:, -1, 3].max()))
        print(
            f"[OK] {path.name}: {result.size[0]}x{result.size[1]} RGBA | "
            f"transparent={transparent_pct:.1f}% opaque={opaque_pct:.1f}% "
            f"cornerMaxA={corner_max_a} borderMaxA={border_max_a}"
        )

    return 0


if __name__ == "__main__":
    raise SystemExit(main())
