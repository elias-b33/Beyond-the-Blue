r"""
Beyond the Blue — AAA Anime VFX Custom Geometry Kit: `DECREE: GATEBREAKER`
Blender 5.3 Python Script -> Exports all 13 bespoke dual-UV, 4-channel RGBA vertex-color FBX meshes
into Assets/_Project/Art/VFX/Meshes/Gatebreaker/:

  1.  VFX_GB_CleaveDish_Outer.fbx   (~960 tris)  Double-curved 250 deg sickle dish w/ 0.22m beveled lip
  2.  VFX_GB_CleaveDish_Core.fbx    (~384 tris)  Nested razor-narrow outer cutting spine (<=12% core)
  3.  VFX_GB_SkyPillar_Jacket.fbx   (~1728 tris) Fluted 8-lobe hourglass 48-seg plasma sleeve (H=18m)
  4.  VFX_GB_SkyPillar_Core.fbx     (~768 tris)  Smooth 32-seg tapered incandescent core spindle (H=18.5m)
  5.  VFX_GB_ShockBellCrown.fbx     (~1152 tris) Parabolic flared shock-bell w/ 12-wave scalloped lip
  6.  VFX_GB_HelixRibbon_Dual.fbx   (~1024 tris) 2 asymmetric cambered 3D spiral ribbons (2.25 turns)
  7.  VFX_GB_LightningArc_Coil.fbx  (~320 tris)  2 crooked angular jagged 3D wrapping lightning ribbons
  8.  VFX_GB_RefractionDome.fbx     (~768 tris)  Smooth 32x12 hemispherical shockwave refraction dome
  9.  VFX_GB_CraterDisc_Hero.fbx    (~720 tris)  48x8 radial crater disc (R=4.6m, sunken bowl + rim)
  10. VFX_GB_MarbleDebris_A.fbx     (120-180)    Fractured sanctuary paving slab (flat top, jagged keel)
  11. VFX_GB_MarbleDebris_B.fbx     (120-180)    Fractured architectural cornice wedge shard
  12. VFX_GB_MarbleDebris_C.fbx     (120-180)    Fractured polygonal arena tile cobblestone chunk
  13. VFX_GB_PlungeSpearCone.fbx    (~512 tris)  Elongated 32x8 aerodynamic plunge lance cone (L=4.8m)

Coordinate & Unity 6 / URP 17 FBX Conventions:
- Exported via bake_space_transform=True, axis_forward='-Z', axis_up='Y', apply_unit_scale=True,
  apply_scale_options='FBX_SCALE_ALL', use_mesh_modifiers=True, mesh_smooth_type='FACE',
  colors_type='LINEAR' (paired with BMesh float_color so exact [0..1] linear mask floats survive
  losslessly into FBX LayerElementColor and Unity Mesh.colors / HLSL COLOR semantic!).
- Blender (+X, +Y, +Z) -> Unity (-X, +Z_up -> +Y_up, -Y_fwd -> +Z_fwd).
- Every mesh has 2 UV layers:
    UV0 ("UVMap")      : Normalized [0..1] static silhouette / sweep / edge / planar mask coordinates.
    UV1 ("UVMap_Flow") : Physically proportioned seamless tiling flow / erosion coordinates.
- Every mesh has 1 RGBA Float Color Attribute ("Color"):
    R : Axial / outer-tip erosion bias (0.0 hot core/root -> 1.0 trailing/outer fringes erode first).
    G : Normal-weighted vertex displacement mask (0.0 pinned floor/muzzle/tip -> 1.0 billowing body).
    B : Cutting-ridge / shock-knee / underside-molten highlight boost (1.0 peak, 0.0 elsewhere).
    A : Soft open-boundary opacity fade (0.0 strictly on open boundaries, 1.0 interior).

Run with:
  "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" --background --python Tools/build_gatebreaker_vfx_meshes_blender.py
"""

import math
import os
import sys

import bmesh
import bpy
from io_scene_fbx import parse_fbx
from mathutils import Euler, Matrix, Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, ".."))
OUT_DIR = os.path.join(PROJECT_ROOT, "Assets", "_Project", "Art", "VFX", "Meshes", "Gatebreaker")
PREVIEW_DIR = r"C:\Users\elias\.gemini\antigravity\brain\92e9f739-f2e5-4b73-8e3a-348149ff5c46\scratch"
PREVIEW_PATH = os.path.join(PREVIEW_DIR, "gatebreaker_meshes_preview.png")

os.makedirs(OUT_DIR, exist_ok=True)
os.makedirs(PREVIEW_DIR, exist_ok=True)


# =============================================================================
# Math & Shaping Helpers
# =============================================================================

def clamp01(x):
    return 0.0 if x < 0.0 else (1.0 if x > 1.0 else x)


def smoothstep(edge0, edge1, x):
    if edge1 == edge0:
        return 0.0 if x < edge0 else 1.0
    t = clamp01((x - edge0) / (edge1 - edge0))
    return t * t * (3.0 - 2.0 * t)


def lerp(a, b, t):
    return a + (b - a) * t


def edge_fade(t, margin_lo=0.10, margin_hi=0.10):
    """Smoothly returns 0.0 at t=0 and t=1, ramping cleanly to 1.0 across interior."""
    lo = smoothstep(0.0, margin_lo, t) if margin_lo > 0.0 else 1.0
    hi = smoothstep(0.0, margin_hi, 1.0 - t) if margin_hi > 0.0 else 1.0
    return lo * hi


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def get_default_vfx_mat(name="Mat_VFX_Gatebreaker"):
    mat = bpy.data.materials.get(name)
    if mat is None:
        mat = bpy.data.materials.new(name=name)
        mat.diffuse_color = (0.95, 0.55, 0.18, 1.0)
    return mat


def init_bmesh_layers(bm):
    """Create UV0 ('UVMap'), UV1 ('UVMap_Flow'), and linear RGBA Float Color ('Color')."""
    uv0 = bm.loops.layers.uv.new("UVMap")
    uv1 = bm.loops.layers.uv.new("UVMap_Flow")
    col = bm.loops.layers.float_color.new("Color")
    return uv0, uv1, col


def finalize_and_export(bm, obj_name, filename, smooth_shading=True, flip_if_inverted_fn=None):
    """
    Finalize BMesh -> Blender Mesh Object (attaching default material BEFORE bm.to_mesh per Blender 5.3 rule),
    recalculate consistent outward normals, validate geometry, and export to Unity-ready FBX.
    """
    bm.verts.ensure_lookup_table()
    bm.faces.ensure_lookup_table()
    bm.normal_update()

    # Ensure finite vertex positions and no degenerate faces
    for v in bm.verts:
        for c in v.co:
            assert math.isfinite(c), f"NaN/Inf vertex coordinate in {obj_name}!"

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.normal_update()

    if flip_if_inverted_fn is not None and flip_if_inverted_fn(bm):
        bmesh.ops.reverse_faces(bm, faces=bm.faces)
        bm.normal_update()

    for f in bm.faces:
        assert f.calc_area() > 1e-8, f"Degenerate zero-area face in {obj_name} (area={f.calc_area()})!"
        f.smooth = smooth_shading

    mesh = bpy.data.meshes.new(obj_name)
    # CRITICAL Blender 5.3 rule: attach material slots BEFORE bm.to_mesh(mesh)
    mesh.materials.append(get_default_vfx_mat())

    bm.to_mesh(mesh)
    bm.free()

    # Explicitly enforce polygon smoothing flags and sharp edges for faceted slabs
    if smooth_shading:
        for p in mesh.polygons:
            p.use_smooth = True
    else:
        for p in mesh.polygons:
            p.use_smooth = False

    # Ensure UVMap is active UV and Color is active color attribute
    if "UVMap" in mesh.uv_layers:
        mesh.uv_layers["UVMap"].active = True
        mesh.uv_layers["UVMap"].active_render = True
    if "Color" in mesh.color_attributes:
        mesh.color_attributes.active_color = mesh.color_attributes["Color"]

    mesh.update()

    obj = bpy.data.objects.new(obj_name, mesh)
    bpy.context.collection.objects.link(obj)

    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj

    filepath = os.path.join(OUT_DIR, filename)
    bpy.ops.export_scene.fbx(
        filepath=filepath,
        use_selection=True,
        use_mesh_modifiers=True,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        bake_space_transform=True,
        mesh_smooth_type="FACE",
        colors_type="LINEAR",
        add_leaf_bones=False,
    )
    return filepath


def build_grid_mesh(
    bm,
    uv0_layer,
    uv1_layer,
    col_layer,
    n_u,
    n_v,
    eval_fn,
    wrap_u=False,
    u1_scale=1.0,
    v1_scale=1.0,
):
    """
    Build a clean quad surface grid with exact loop UV0, UV1, and RGBA vertex colors.
    eval_fn(u, v) -> (Vector(x,y,z), (u0, v0), (u1, v1), (r, g, b, a))
    When wrap_u=True, vertex column 0 and n_u share 3D vertices for zero normal seam while loop UVs
    span smoothly from (n_u-1)/n_u to 1.0!
    """
    cols_v = n_u if wrap_u else (n_u + 1)
    verts = [[None] * (n_v + 1) for _ in range(cols_v)]
    # Store per-(iu, iv) loop data for iu in 0..n_u (including wrap seam iu == n_u)
    uv0_grid = [[None] * (n_v + 1) for _ in range(n_u + 1)]
    uv1_grid = [[None] * (n_v + 1) for _ in range(n_u + 1)]
    col_grid = [[None] * (n_v + 1) for _ in range(n_u + 1)]

    for iu in range(n_u + 1):
        u = iu / float(n_u)
        for iv in range(n_v + 1):
            v = iv / float(n_v)
            pos, uv0, uv1, rgba = eval_fn(u, v)
            uv0_grid[iu][iv] = uv0
            uv1_grid[iu][iv] = (uv1[0] * u1_scale, uv1[1] * v1_scale)
            col_grid[iu][iv] = tuple(clamp01(c) for c in rgba)
            if iu < cols_v:
                verts[iu][iv] = bm.verts.new(pos)

    for iu in range(n_u):
        iu_v0 = iu
        iu_v1 = (iu + 1) % n_u if wrap_u else (iu + 1)
        for iv in range(n_v):
            v00 = verts[iu_v0][iv]
            v10 = verts[iu_v1][iv]
            v11 = verts[iu_v1][iv + 1]
            v01 = verts[iu_v0][iv + 1]
            f = bm.faces.new((v00, v10, v11, v01))
            corner_keys = [
                (iu, iv),
                (iu + 1, iv),
                (iu + 1, iv + 1),
                (iu, iv + 1),
            ]
            for lp, (ku, kv) in zip(f.loops, corner_keys):
                lp[uv0_layer].uv = uv0_grid[ku][kv]
                lp[uv1_layer].uv = uv1_grid[ku][kv]
                lp[col_layer] = col_grid[ku][kv]


def check_radial_outward(bm):
    """Return True if average horizontal normal points inward toward Z axis."""
    dot_sum = 0.0
    for f in bm.faces:
        c = f.calc_center_median()
        radial = Vector((c.x, c.y, 0.0))
        if radial.length > 1e-4:
            dot_sum += f.normal.dot(radial.normalized())
    return dot_sum < 0.0


def check_upward_z(bm):
    """Return True if average face normal Z component is negative."""
    return sum(f.normal.z for f in bm.faces) < 0.0


def check_sphere_outward(bm):
    """Return True if average face normal points toward origin."""
    dot_sum = 0.0
    for f in bm.faces:
        c = f.calc_center_median()
        if c.length > 1e-4:
            dot_sum += f.normal.dot(c.normalized())
    return dot_sum < 0.0


# =============================================================================
# 1. VFX_GB_CleaveDish_Outer.fbx (~960 tris)
# =============================================================================

def cleave_arc_params(u, arc_deg=250.0):
    """Shared centerline math for CleaveDish_Outer and nested CleaveDish_Core."""
    half_arc = math.radians(arc_deg * 0.5)
    # Centered around Blender -Y (which maps to Unity +Z forward)
    theta = -math.pi * 0.5 + lerp(-half_arc, half_arc, u)
    # Smooth razor needle taper at u=0 and u=1, slight forward-heavy anime scythe fullness near u=0.60
    sin_u = math.sin(math.pi * u)
    tip_env = (max(0.0, sin_u) ** 0.65)
    scythe_bulge = 1.0 + 0.14 * math.sin(math.pi * (u ** 1.35))
    # Outer edge sweeps gracefully out to R_out = 4.20m across belly
    r_out = lerp(3.92, 4.04, u) + 0.22 * (max(0.0, sin_u) ** 0.75) * (0.92 + 0.12 * math.sin(math.pi * u))
    r_out = min(4.20, r_out)
    # Inner edge stays at R_in = 1.60m across main belly and sweeps outward toward r_out at razor tips
    radial_span = (r_out - 1.60) * (0.03 + 0.97 * clamp01(tip_env * scythe_bulge / 1.10))
    r_in = r_out - radial_span
    # Parabolic arch dome height peaking at 0.78m mid-arc, tapering to 0.0 at sharp needle tips
    dome_peak = 0.78 * (max(0.0, sin_u) ** 0.85)
    # Bevel lip thickness envelope (0.22m vertical thickness across cutting edge, tapering cleanly at tips)
    lip_env = 0.12 + 0.88 * (max(0.0, sin_u) ** 0.55)
    return theta, r_in, r_out, dome_peak, lip_env, tip_env


def build_cleave_dish_outer():
    clear_scene()
    bm = bmesh.new()
    uv0, uv1, col = init_bmesh_layers(bm)

    # 48 arc segs x 10 profile segs = 480 quads = 960 tris EXACTLY
    # Profile across v (11 stations, iv=0..10):
    #   v=0.0..0.70: inner trailing edge -> parabolic arched dome belly -> cutting shoulder
    #   v=0.80:      sharp beveled outer cutting crest (R_out, +0.06m)
    #   v=0.90..1.0: beveled 0.22m 3D underside return lip (tucks inward to R_out-0.26m, z=-0.16m)
    def eval_fn(u, v):
        theta, r_in, r_out, dome_peak, lip_env, tip_env = cleave_arc_params(u, arc_deg=250.0)
        if v <= 0.80:
            s = v / 0.80  # 0 at inner edge -> 1 at outer razor crest
            r = lerp(r_in, r_out, s ** 0.92)
            # Parabolic arch dome lifting +0.78m along mid-radial belly, meeting +0.06m outer bevel crest
            arch = 4.0 * s * (1.0 - s)  # peaks 1.0 at s=0.5
            # Slight sculptural ridge lift near s=0.58 for dramatic specular curvature
            arch_shaped = (arch ** 0.88) * (0.94 + 0.10 * math.sin(math.pi * s))
            z_crest = 0.06 * lip_env
            z = dome_peak * arch_shaped + z_crest * (s ** 1.4)
        else:
            # 3D beveled outer cutting-edge lip (vertical drop from +0.06m to -0.16m = 0.22m lip thickness!)
            t = (v - 0.80) / 0.20  # 0 at sharp crest -> 1 at underside return edge
            # First half protrudes slightly (+0.04m) for crisp bevel nose, second half tucks underneath
            r_bulge = 0.045 * math.sin(math.pi * t) - 0.24 * (t ** 1.5)
            r = r_out + r_bulge * lip_env
            z = lerp(0.06, -0.16, t ** 0.85) * lip_env

        ca, sa = math.cos(theta), math.sin(theta)
        pos = Vector((ca * r, sa * r, z))

        # R: erosion bias (0.0 hot leading outer crest -> 1.0 trailing tail & inner wispy fringe)
        lead_hot = smoothstep(0.10, 0.82, u)
        radial_hot = smoothstep(0.15, 0.82, v) * (1.0 - 0.35 * smoothstep(0.88, 1.0, v))
        r_ch = clamp01(1.0 - 0.88 * lead_hot * radial_hot - 0.12 * radial_hot)

        # G: normal-weighted vertex displacement (0.0 at sharp tips & pinned outer cutting ridge, 1.0 mid-belly)
        crest_pin = 1.0 - 0.78 * math.exp(-((v - 0.80) / 0.09) ** 2)
        g_ch = clamp01(edge_fade(u, 0.16, 0.14) * edge_fade(v, 0.12, 0.12) * crest_pin)

        # B: cutting-ridge highlight boost (1.0 tightly along the razor 3D beveled outer cutting crest)
        b_ch = clamp01(math.exp(-((v - 0.80) / 0.10) ** 2) * (0.25 + 0.75 * smoothstep(0.05, 0.45, u)))

        # A: soft open-boundary opacity fade (0.0 strictly on u=0, u=1, v=0, v=1)
        a_ch = edge_fade(u, 0.08, 0.06) * edge_fade(v, 0.12, 0.08)

        return pos, (u, v), (u * 3.0, v * 1.0), (r_ch, g_ch, b_ch, a_ch)

    build_grid_mesh(bm, uv0, uv1, col, n_u=48, n_v=10, eval_fn=eval_fn, wrap_u=False)
    return finalize_and_export(
        bm,
        "VFX_GB_CleaveDish_Outer",
        "VFX_GB_CleaveDish_Outer.fbx",
        smooth_shading=True,
        flip_if_inverted_fn=check_upward_z,
    )


# =============================================================================
# 2. VFX_GB_CleaveDish_Core.fbx (~384 tris)
# =============================================================================

def build_cleave_dish_core():
    clear_scene()
    bm = bmesh.new()
    uv0, uv1, col = init_bmesh_layers(bm)

    # 48 arc segs x 4 profile segs = 192 quads = 384 tris EXACTLY
    # Nested razor-narrow cutting spine hugging Outer's outer crest (R=3.45..4.18m), 240 deg arc
    def eval_fn(u, v):
        # Remap u into [0.02..0.98] of outer 250 deg arc (~240 deg) so white core stays strictly inside outer body
        u_outer = lerp(0.02, 0.98, u)
        theta, r_in_outer, r_out_outer, dome_peak, lip_env, _ = cleave_arc_params(u_outer, arc_deg=250.0)
        sin_u = math.sin(math.pi * u)
        needle = 0.04 + 0.96 * (max(0.0, sin_u) ** 0.72)

        # Narrow span R=3.45..4.18m at belly, pinching cleanly to razor needle points at tips
        r_hi = min(4.18, r_out_outer - 0.01)
        base_width = (r_hi - 3.45) * needle
        r_lo = r_hi - max(0.03, base_width)
        r = lerp(r_lo, r_hi, v)

        # Match Outer's exact dome height curve at this radius + clean +0.025m lift + tight 3D cutting ridge
        # Outer evaluates r = lerp(r_in, r_out, s^0.92), so invert s = ((r - r_in)/(r_out - r_in))^(1/0.92)
        u_lin = clamp01((r - r_in_outer) / max(0.05, r_out_outer - r_in_outer))
        s_exact = u_lin ** (1.0 / 0.92)
        arch = 4.0 * s_exact * (1.0 - s_exact)
        arch_shaped = (arch ** 0.88) * (0.94 + 0.10 * math.sin(math.pi * s_exact))
        z_outer = dome_peak * arch_shaped + 0.06 * lip_env * (s_exact ** 1.4)
        # Subtle razor V-camber crest peaking at v=0.62 (aligned right near outer cutting edge)
        camber = 0.065 * math.sin(math.pi * (v ** 0.85)) * lip_env
        z = z_outer + 0.022 + camber

        ca, sa = math.cos(theta), math.sin(theta)
        pos = Vector((ca * r, sa * r, z))

        r_ch = clamp01(1.0 - 0.90 * smoothstep(0.08, 0.85, u) * math.sin(math.pi * v))
        g_ch = clamp01(0.70 * edge_fade(u, 0.18, 0.15) * math.sin(math.pi * v))
        b_ch = clamp01(0.35 + 0.65 * math.sin(math.pi * v))
        a_ch = edge_fade(u, 0.08, 0.06) * edge_fade(v, 0.24, 0.24)

        return pos, (u, v), (u * 3.0, v * 1.0), (r_ch, g_ch, b_ch, a_ch)

    build_grid_mesh(bm, uv0, uv1, col, n_u=48, n_v=4, eval_fn=eval_fn, wrap_u=False)
    return finalize_and_export(
        bm,
        "VFX_GB_CleaveDish_Core",
        "VFX_GB_CleaveDish_Core.fbx",
        smooth_shading=True,
        flip_if_inverted_fn=check_upward_z,
    )


# =============================================================================
# 3. VFX_GB_SkyPillar_Jacket.fbx (~1,728 tris)
# =============================================================================

def build_sky_pillar_jacket():
    clear_scene()
    bm = bmesh.new()
    uv0, uv1, col = init_bmesh_layers(bm)

    # 48 radial segs x 18 vertical segs = 864 quads = 1,728 tris EXACTLY
    # Height Y = -0.18m (embedded below floor) -> 18.0m
    # R_base = 2.20m (scalloped ground flare) -> R_waist = 1.25m at Y=4.5m -> R_top = 1.70m at Y=18.0m
    # Subtle 8-lobe organic fluting with gentle upward spiral twist
    y_min, y_max = -0.18, 18.0

    def eval_fn(u, v):
        # Slightly concentrate vertical resolution toward lower 6m where camera looks closest
        v_shaped = 0.65 * v + 0.35 * (v ** 1.45)
        y = lerp(y_min, y_max, v_shaped)
        theta = u * 2.0 * math.pi

        # Hourglass radius curve passing smoothly through (y=-0.18, R=2.20), (y=4.5, R=1.25), (y=18.0, R=1.70)
        if y <= 4.5:
            t = clamp01((y - y_min) / (4.5 - y_min))
            # Sweeping concave flare skirt at base -> tight hourglass waist at Y=4.5m
            flare = (1.0 - t) ** 2.35
            r_base = 1.25 + (2.20 - 1.25) * flare
        else:
            t = clamp01((y - 4.5) / (y_max - 4.5))
            # Smooth upper sky-bloom flare from waist 1.25m to top 1.70m
            r_base = 1.25 + (1.70 - 1.25) * (t ** 1.35)

        # 8-lobe organic fluting with upward vortex twist (strongest on base flare & mid-shaft)
        twist = 0.65 * v_shaped
        flute_wave = math.cos(8.0 * theta + twist)
        sub_flute = math.sin(16.0 * theta - 0.5 * twist)
        flute_amp = lerp(0.11, 0.065, smoothstep(0.0, 0.30, v_shaped)) * (1.0 - 0.35 * smoothstep(0.75, 1.0, v_shaped))
        r = r_base * (1.0 + flute_amp * (0.78 * flute_wave + 0.22 * sub_flute))

        pos = Vector((math.cos(theta) * r, math.sin(theta) * r, y))

        # R: erosion bias (0.0 hot lower core/waist -> 1.0 upper sky tips & protruding flute crests)
        flute_crest = 0.5 + 0.5 * flute_wave
        r_ch = clamp01(0.72 * (v_shaped ** 1.2) + 0.28 * flute_crest * smoothstep(0.10, 0.85, v_shaped))

        # G: normal vertex displacement (0.0 pinned near floor y<=0.35m -> 1.0 billowing mid-shaft)
        g_ch = clamp01(smoothstep(0.15, 2.8, y) * (1.0 - 0.25 * smoothstep(15.5, 18.0, y)))

        # B: highlight boost along 8 fluted energy ridges & floor-impact collar
        collar_boost = smoothstep(3.2, 0.2, y) * smoothstep(-0.18, 0.25, y)
        b_ch = clamp01(0.65 * (flute_crest ** 1.5) + 0.45 * collar_boost)

        # A: soft open-boundary opacity fade (0.0 at Y=-0.18m bottom AND 0.0 at Y=18.0m top)
        a_bot = smoothstep(y_min, 0.45, y)
        a_top = smoothstep(y_max, 15.2, y)
        a_ch = a_bot * a_top

        return pos, (u, v_shaped), (u * 3.0, v_shaped * 4.0), (r_ch, g_ch, b_ch, a_ch)

    build_grid_mesh(bm, uv0, uv1, col, n_u=48, n_v=18, eval_fn=eval_fn, wrap_u=True)
    return finalize_and_export(
        bm,
        "VFX_GB_SkyPillar_Jacket",
        "VFX_GB_SkyPillar_Jacket.fbx",
        smooth_shading=True,
        flip_if_inverted_fn=check_radial_outward,
    )


# =============================================================================
# 4. VFX_GB_SkyPillar_Core.fbx (~768 tris)
# =============================================================================

def build_sky_pillar_core():
    clear_scene()
    bm = bmesh.new()
    uv0, uv1, col = init_bmesh_layers(bm)

    # 32 radial segs x 12 vertical segs = 384 quads = 768 tris EXACTLY
    # R_base = 0.62m at Y=-0.15m -> R_waist = 0.44m -> tapering cleanly to R_top = 0.08m needle at Y=18.5m
    y_min, y_max = -0.15, 18.5

    def eval_fn(u, v):
        v_shaped = 0.70 * v + 0.30 * (v ** 1.35)
        y = lerp(y_min, y_max, v_shaped)
        theta = u * 2.0 * math.pi

        if y <= 4.5:
            t = clamp01((y - y_min) / (4.5 - y_min))
            r = 0.44 + (0.62 - 0.44) * ((1.0 - t) ** 1.8)
        else:
            t = clamp01((y - 4.5) / (y_max - 4.5))
            # Smooth incandescent lance taper from R_waist=0.44m to razor R_top=0.08m
            r = lerp(0.44, 0.08, t ** 1.25)

        pos = Vector((math.cos(theta) * r, math.sin(theta) * r, y))

        r_ch = clamp01(v_shaped ** 1.15)
        g_ch = clamp01(0.65 * smoothstep(0.20, 2.2, y) * smoothstep(18.5, 15.5, y))
        b_ch = clamp01(1.0 - 0.65 * (v_shaped ** 1.4))
        a_ch = smoothstep(y_min, 0.35, y) * smoothstep(y_max, 16.0, y)

        return pos, (u, v_shaped), (u * 2.0, v_shaped * 5.0), (r_ch, g_ch, b_ch, a_ch)

    build_grid_mesh(bm, uv0, uv1, col, n_u=32, n_v=12, eval_fn=eval_fn, wrap_u=True)
    return finalize_and_export(
        bm,
        "VFX_GB_SkyPillar_Core",
        "VFX_GB_SkyPillar_Core.fbx",
        smooth_shading=True,
        flip_if_inverted_fn=check_radial_outward,
    )


# =============================================================================
# 5. VFX_GB_ShockBellCrown.fbx (~1,152 tris)
# =============================================================================

def build_shock_bell_crown():
    clear_scene()
    bm = bmesh.new()
    uv0, uv1, col = init_bmesh_layers(bm)

    # 48 radial segs x 12 meridian segs = 576 quads = 1,152 tris EXACTLY
    # R_base=1.25m embedded at Y=-0.15m -> parabolic flare outward into curled overhanging shock lip
    # at R_lip=3.85m, Y=1.75m -> cresting with 12-wave scalloped pressure ridges up to Y=2.40m!
    def eval_fn(u, v):
        theta = u * 2.0 * math.pi
        wave12 = 0.5 + 0.5 * math.cos(12.0 * theta)  # 0..1 scalloped pressure crown
        wave6 = math.sin(6.0 * theta + 0.4)

        if v <= 0.72:
            # Parabolic flared bell from (R=1.25, Y=-0.15) to curled overhanging shock lip (R=3.85, Y=1.75)
            t = v / 0.72
            # Radius flares strongly outward in graceful parabolic trumpet
            r_base = 1.25 + (3.85 - 1.25) * (t ** 1.45)
            # Height rises quickly at neck then sweeps outward to shock lip Y=1.75m
            y_base = lerp(-0.15, 1.75, 1.0 - (1.0 - t) ** 1.65)
            # Subtle scalloped radial fluting intensifying toward lip
            r_mod = 0.10 * (t ** 1.6) * (wave12 - 0.5)
            y_mod = 0.08 * (t ** 2.0) * (wave12 - 0.35)
            r = r_base + r_mod
            y = y_base + y_mod
        else:
            # Curled overhanging shock lip cresting upward into 12-wave scalloped crown peaks up to Y=2.40m!
            t = (v - 0.72) / 0.28  # 0 at R_lip=3.85, Y=1.75 -> 1 at scalloped crown rim
            # Curls briefly outward (+0.08m) at shock knee then hooks gracefully upward/slightly inward
            r_curl = 3.85 + 0.12 * math.sin(math.pi * t) - 0.24 * (t ** 1.6)
            r_scallop = 0.14 * t * (wave12 - 0.4) + 0.04 * t * wave6
            r = r_curl + r_scallop
            # Crown peaks reach Y=2.40m on the 12 wave crests, valleys settle around Y=2.04m
            y_peak = lerp(2.04, 2.40, wave12)
            y = lerp(1.75, y_peak, t ** 0.90)

        pos = Vector((math.cos(theta) * r, math.sin(theta) * r, y))

        # R: erosion bias (0.0 hot inner embedded neck -> 1.0 scalloped outer crown tips)
        r_ch = clamp01(0.75 * (v ** 1.25) + 0.25 * wave12 * smoothstep(0.45, 1.0, v))
        # G: displacement mask (0.0 pinned at floor embed -> 1.0 billowing across flared bell & crown)
        g_ch = clamp01(smoothstep(0.08, 0.45, v))
        # B: shock-knee overhang & 12-wave pressure crest highlight boost
        knee = math.exp(-((v - 0.72) / 0.14) ** 2)
        crest = smoothstep(0.55, 0.95, v) * (0.40 + 0.60 * wave12)
        b_ch = clamp01(max(knee, crest))
        # A: soft fade at embedded base edge (v=0) and upper scalloped crown edge (v=1)
        a_ch = edge_fade(v, 0.14, 0.16)

        return pos, (u, v), (u * 4.0, v * 1.5), (r_ch, g_ch, b_ch, a_ch)

    build_grid_mesh(bm, uv0, uv1, col, n_u=48, n_v=12, eval_fn=eval_fn, wrap_u=True)
    return finalize_and_export(
        bm,
        "VFX_GB_ShockBellCrown",
        "VFX_GB_ShockBellCrown.fbx",
        smooth_shading=True,
        flip_if_inverted_fn=check_radial_outward,
    )


# =============================================================================
# 6. VFX_GB_HelixRibbon_Dual.fbx (~1,024 tris)
# =============================================================================

def build_helix_ribbon_dual():
    clear_scene()
    bm = bmesh.new()
    uv0, uv1, col = init_bmesh_layers(bm)

    # 2 asymmetric sculpted cambered 3D ribbons spiraling 2.25 turns around R=1.35m->2.15m, H=6.5m
    # Primary bold ribbon: 80 x 4 = 320 quads = 640 tris
    # Agile counter-whip:  64 x 3 = 192 quads = 384 tris
    # Total = 1,024 tris EXACTLY!
    ribbon_specs = [
        # (n_u, n_v, max_width, camber_depth, phase_rad, r_scale, y_start, y_end, turns, u1_tile)
        (80, 4, 0.68, 0.11, 0.0,                 1.00, 0.00, 6.50, 2.25, 4.5),
        (64, 3, 0.36, 0.06, math.radians(165.0), 1.06, 0.35, 6.50, 2.25, 4.0),
    ]

    for idx, (n_u, n_v, max_w, camber_d, phase, r_sc, y0, y1, turns, u1_tile) in enumerate(ribbon_specs):
        def make_eval(max_w=max_w, camber_d=camber_d, phase=phase, r_sc=r_sc, y0=y0, y1=y1, turns=turns, u1_tile=u1_tile, idx=idx):
            def eval_fn(u, v):
                theta = phase + u * turns * 2.0 * math.pi
                # Funnel radius R=1.35m -> 2.15m with subtle organic breathing undulation
                r_mid = lerp(1.35, 2.15, u ** 0.92) * r_sc
                r_mid += (0.09 if idx == 0 else -0.07) * math.sin(u * math.pi * 3.0)
                y_mid = lerp(y0, y1, u)

                # Pinch cleanly to razor needle tips at u=0 and u=1 (min 0.025m avoids zero-area tris)
                sin_u = math.sin(math.pi * u)
                width_env = 0.035 + 0.965 * (max(0.0, sin_u) ** 0.68)
                half_w = 0.5 * max_w * width_env

                # Local cylindrical basis at centerline
                radial = Vector((math.cos(theta), math.sin(theta), 0.0))
                up = Vector((0.0, 0.0, 1.0))
                # Tilt ribbon cross-section ~32 deg outward/upward like dynamic anime wind-slash ribbon
                tilt_rad = math.radians(32.0 if idx == 0 else -24.0)
                ribbon_span_dir = (up * math.cos(tilt_rad) + radial * math.sin(tilt_rad)).normalized()
                ribbon_norm_dir = (radial * math.cos(tilt_rad) - up * math.sin(tilt_rad)).normalized()

                s = (v - 0.5) * 2.0  # -1..+1 across width
                # Gently cambered convex 3D cross-section so never paper-flat from any angle
                camber = camber_d * width_env * (1.0 - s * s)

                center = Vector((radial.x * r_mid, radial.y * r_mid, y_mid))
                pos = center + ribbon_span_dir * (s * half_w) + ribbon_norm_dir * camber

                # Vertex color channels
                edge_dist = abs(s)  # 0 center -> 1 outer edge
                r_ch = clamp01(0.45 * (1.0 - smoothstep(0.15, 0.85, u)) + 0.55 * (edge_dist ** 1.3))
                g_ch = clamp01(edge_fade(u, 0.14, 0.14) * (0.45 + 0.55 * (1.0 - 0.5 * edge_dist)))
                # Leading/upper edge & cambered spine highlight
                b_ch = clamp01(math.exp(-((v - 0.58) / 0.28) ** 2) * (0.3 + 0.7 * max(0.0, sin_u)))
                a_ch = edge_fade(u, 0.10, 0.10) * edge_fade(v, 0.22, 0.22)

                return pos, (u, v), (u * u1_tile, v * 1.0), (r_ch, g_ch, b_ch, a_ch)
            return eval_fn

        build_grid_mesh(bm, uv0, uv1, col, n_u=n_u, n_v=n_v, eval_fn=make_eval(), wrap_u=False)

    return finalize_and_export(
        bm,
        "VFX_GB_HelixRibbon_Dual",
        "VFX_GB_HelixRibbon_Dual.fbx",
        smooth_shading=True,
        flip_if_inverted_fn=check_radial_outward,
    )


# =============================================================================
# 7. VFX_GB_LightningArc_Coil.fbx (~320 tris)
# =============================================================================

def sample_piecewise_polyline(pts, u):
    """Exact sharp piecewise-linear interpolation along jagged anime lightning spine (NO smooth splines!)."""
    n = len(pts) - 1
    f = clamp01(u) * n
    i = min(n - 1, int(math.floor(f)))
    t = f - i
    p = pts[i].lerp(pts[i + 1], t)
    # Local segment tangent
    seg_dir = (pts[i + 1] - pts[i]).normalized()
    # Measure sharp elbow bend angle near vertex i or i+1 for highlight boost
    elbow = 0.0
    for k in (i, i + 1):
        if 0 < k < n:
            d0 = (pts[k] - pts[k - 1]).normalized()
            d1 = (pts[k + 1] - pts[k]).normalized()
            ang = math.acos(max(-1.0, min(1.0, d0.dot(d1))))
            dist = abs(f - k)
            if dist < 0.6:
                elbow = max(elbow, clamp01(ang / 1.4) * (1.0 - dist / 0.6))
    return p, seg_dir, elbow


def build_lightning_arc_coil():
    clear_scene()
    bm = bmesh.new()
    uv0, uv1, col = init_bmesh_layers(bm)

    # 2 crooked, jagged, asymmetric 3D wrapping lightning ribbons climbing H=11.0m around R=1.45m->2.05m
    # Deliberate sharp angular S-elbows, sudden radial leaps, voltage shelf jogs (ZERO smooth helices!)
    # Arc 1: 44 x 2 = 88 quads = 176 tris
    # Arc 2: 36 x 2 = 72 quads = 144 tris
    # Total = 320 tris EXACTLY!

    # Keyframes in cylindrical coordinates (angle_deg, radius_m, height_m) with dramatic S-elbows & hooked kinks
    arc1_cyl = [
        (  0.0, 1.48,  0.15),
        ( 22.0, 1.92,  0.85),  # sharp outward kick
        (  8.0, 1.45,  1.65),  # sudden reverse S-elbow hook!
        ( 52.0, 1.88,  2.20),  # horizontal voltage jog
        ( 94.0, 1.52,  3.15),
        ( 78.0, 2.02,  3.80),  # hooked lightning kink
        (135.0, 1.60,  4.45),
        (178.0, 1.98,  5.35),
        (160.0, 1.55,  6.20),  # sharp inward snap
        (225.0, 2.05,  6.85),  # wide outward crackle elbow
        (268.0, 1.62,  7.75),
        (252.0, 2.04,  8.50),  # sharp S-hook
        (318.0, 1.72,  9.35),
        (365.0, 2.02, 10.10),
        (348.0, 1.78, 10.65),
        (395.0, 1.92, 11.15),
    ]

    arc2_cyl = [
        (185.0, 1.52,  0.25),
        (165.0, 1.95,  1.10),  # reverse kink
        (215.0, 1.48,  1.80),
        (248.0, 1.96,  2.55),
        (230.0, 1.56,  3.45),  # S-elbow hook
        (292.0, 2.04,  4.10),
        (338.0, 1.58,  5.15),
        (318.0, 1.98,  5.95),  # dramatic zig-zag
        (382.0, 1.65,  6.90),
        (415.0, 2.05,  7.60),
        (395.0, 1.64,  8.55),
        (455.0, 2.02,  9.40),
        (490.0, 1.74, 10.30),
        (472.0, 1.96, 11.10),
    ]

    def cyl_to_vec(list_cyl):
        return [
            Vector((math.cos(math.radians(a)) * r, math.sin(math.radians(a)) * r, z))
            for (a, r, z) in list_cyl
        ]

    arcs = [
        (44, 2, cyl_to_vec(arc1_cyl), 0.34, 0.055, 3.0),
        (36, 2, cyl_to_vec(arc2_cyl), 0.25, 0.042, 2.8),
    ]

    for n_u, n_v, pts, base_w, v_fold, u1_tile in arcs:
        def make_eval(pts=pts, base_w=base_w, v_fold=v_fold, u1_tile=u1_tile):
            def eval_fn(u, v):
                p, tangent, elbow = sample_piecewise_polyline(pts, u)
                radial = Vector((p.x, p.y, 0.0))
                radial = radial.normalized() if radial.length > 1e-4 else Vector((1.0, 0.0, 0.0))
                # Project tangent onto cylinder tangent plane (remove radial jump component) so ribbon NEVER
                # twists sideways or pinches edge-on during sharp radial snap kinks!
                tang_cyl = tangent - radial * tangent.dot(radial)
                if tang_cyl.length < 0.15:
                    tang_cyl = Vector((0.0, 0.0, 1.0))
                else:
                    tang_cyl.normalize()
                # Width axis perpendicular to cylindrical tangent & radial outward vector -> always camera-facing around 360 deg!
                side = tang_cyl.cross(radial).normalized()
                out_norm = radial

                sin_u = math.sin(math.pi * u)
                # Crackle width swells slightly along mid-segments & pinches sharp at tips
                w_env = 0.12 + 0.88 * (max(0.0, sin_u) ** 0.45) * (1.0 - 0.15 * elbow)
                half_w = 0.5 * base_w * w_env

                s = (v - 0.5) * 2.0  # -1, 0, +1 across 3-vertex V-folded electric ribbon
                fold = v_fold * (1.0 - abs(s)) * w_env
                pos = p + side * (s * half_w) + out_norm * fold

                # R: 0.0 along central electric core -> 1.0 at outer ribbon edges & bolt tips
                r_ch = clamp01(0.65 * abs(s) + 0.35 * (1.0 - max(0.0, sin_u)))
                # G: 0.0 at bottom/top anchors -> 1.0 at jagged elbows so electric jitter pops kinks
                g_ch = clamp01(edge_fade(u, 0.12, 0.12) * (0.55 + 0.45 * elbow))
                # B: 1.0 at sharp angular elbow knuckles and core ridge
                b_ch = clamp01(0.55 * (1.0 - abs(s)) + 0.45 * elbow)
                # A: 0.0 on open edges (u=0,1 and v=0,1), 1.0 along electric spine interior
                a_ch = edge_fade(u, 0.08, 0.08) * (1.0 - abs(s) ** 1.2)

                return pos, (u, v), (u * u1_tile, v * 1.0), (r_ch, g_ch, b_ch, a_ch)
            return eval_fn

        build_grid_mesh(bm, uv0, uv1, col, n_u=n_u, n_v=n_v, eval_fn=make_eval(), wrap_u=False)

    return finalize_and_export(
        bm,
        "VFX_GB_LightningArc_Coil",
        "VFX_GB_LightningArc_Coil.fbx",
        smooth_shading=False,  # Crisp angular anime electric kinks!
        flip_if_inverted_fn=check_radial_outward,
    )


# =============================================================================
# 8. VFX_GB_RefractionDome.fbx (~768 tris)
# =============================================================================

def build_refraction_dome():
    clear_scene()
    bm = bmesh.new()
    uv0, uv1, col = init_bmesh_layers(bm)

    # 32 azimuthal x 12 latitude = 384 quads = 768 tris EXACTLY
    # Unit hemisphere R=1.0m, base skirt at Y=-0.10m, tiny open pole ring (r=0.015m) with VCol.A=0
    # Smooth spherical outward normals for crystal-clean Fresnel shockwave refraction!
    phi_min = math.asin(-0.10)        # Y = -0.10m at equator skirt
    phi_max = math.radians(89.14)     # r = cos(89.14 deg) = 0.015m at top pole

    def eval_fn(u, v):
        theta = u * 2.0 * math.pi
        phi = lerp(phi_min, phi_max, v)
        r_ring = math.cos(phi)
        z = math.sin(phi)
        pos = Vector((math.cos(theta) * r_ring, math.sin(theta) * r_ring, z))

        # R: erosion bias (0.0 at active shockwave wall v=0.25..0.55 -> 1.0 at pole & base)
        r_ch = clamp01(abs(v - 0.35) / 0.65)
        # G: normal-weighted displacement (0.0 pinned at equator base & pole -> 1.0 mid-dome)
        g_ch = clamp01(math.sin(math.pi * v))
        # B: Fresnel shockwave rim boost along lower/mid wall
        b_ch = clamp01(math.exp(-((v - 0.28) / 0.20) ** 2))
        # A: 0.0 strictly at equator base (v=0) AND pole edge (v=1), 1.0 across body
        a_ch = edge_fade(v, 0.14, 0.14)

        return pos, (u, v), (u * 2.0, v * 1.0), (r_ch, g_ch, b_ch, a_ch)

    build_grid_mesh(bm, uv0, uv1, col, n_u=32, n_v=12, eval_fn=eval_fn, wrap_u=True)
    return finalize_and_export(
        bm,
        "VFX_GB_RefractionDome",
        "VFX_GB_RefractionDome.fbx",
        smooth_shading=True,
        flip_if_inverted_fn=check_sphere_outward,
    )


# =============================================================================
# 9. VFX_GB_CraterDisc_Hero.fbx (~720 tris, 48x8 radial crater disc, R=4.6m)
# =============================================================================

def build_crater_disc_hero():
    clear_scene()
    bm = bmesh.new()
    uv0, uv1, col = init_bmesh_layers(bm)

    # 48 radial sectors x 8 concentric radial divisions (watertight closed center fan + 7 outer quad rings)
    # 48 + 7*96 = 720 tris, zero center pinhole!
    # R = 4.6m; sunken inner bowl Y=-0.04m at center -> raised rim Y=+0.05m at r=2.8m -> flush Y=+0.015m at r=4.6m
    n_seg = 48
    R_max = 4.6
    # Non-uniform radial rings concentrated around molten center & raised r=2.8m fractured rim
    radii = [0.42, 0.95, 1.55, 2.20, 2.80, 3.38, 3.98, 4.60]

    def crater_height(r, theta):
        # Subtle organic 7-lobe tectonic undulation near raised rim (never robotic!)
        rn = r / R_max
        tectonic = (0.008 * math.cos(7.0 * theta + 0.5) + 0.005 * math.sin(11.0 * theta - 0.3)) * math.sin(math.pi * rn)
        if r <= 2.80:
            t = r / 2.80
            # Sunken bowl Y=-0.04m rising smoothly along cosine-ease to raised lip Y=+0.05m at r=2.80m
            h = lerp(-0.04, 0.05, smoothstep(0.0, 1.0, t ** 1.15))
        else:
            t = (r - 2.80) / (R_max - 2.80)
            # Taper gracefully flush to Y=+0.015m at r=4.6m (zero Z-fighting on flat marble floor!)
            h = lerp(0.05, 0.015, smoothstep(0.0, 1.0, t))
        return h + tectonic * (1.0 - smoothstep(3.8, 4.6, r))

    def crater_vcol(r, theta):
        rn = clamp01(r / R_max)
        # R: erosion bias (0.0 molten center -> 1.0 outer fractured edge)
        r_ch = clamp01(rn ** 1.15)
        # G: displacement mask (0.0 pinned at outer rim & center -> 0.85 along raised fractured lip)
        g_ch = clamp01(0.85 * math.exp(-((r - 2.65) / 1.15) ** 2) * (1.0 - smoothstep(4.0, 4.6, r)))
        # B: highlight boost on raised fractured rim (r~2.8m) & molten inner core (r<1.1m)
        rim_hi = math.exp(-((r - 2.80) / 0.55) ** 2)
        core_hi = smoothstep(1.35, 0.0, r)
        b_ch = clamp01(max(rim_hi, 0.90 * core_hi))
        # A: 1.0 across center & main crater, fading smoothly to 0.0 at outer perimeter r=4.6m
        a_ch = smoothstep(R_max, 3.55, r)
        return (r_ch, g_ch, b_ch, a_ch)

    def planar_uv0(x, y_b):
        # Centered (0.5, 0.5); Unity +Z = -y_b
        return (0.5 + x / (2.0 * R_max), 0.5 + (-y_b) / (2.0 * R_max))

    # Center vertex (r = 0, Y = -0.04m)
    v_center = bm.verts.new(Vector((0.0, 0.0, -0.04)))
    col_center = crater_vcol(0.0, 0.0)

    rings = []
    for ir, r in enumerate(radii):
        ring_v = []
        for s in range(n_seg):
            theta = (2.0 * math.pi * s) / n_seg
            x = math.cos(theta) * r
            y_b = math.sin(theta) * r
            z = crater_height(r, theta)
            ring_v.append(bm.verts.new(Vector((x, y_b, z))))
        rings.append(ring_v)

    # Inner center fan triangles
    r0 = radii[0]
    for s in range(n_seg):
        s_next = (s + 1) % n_seg
        u0_ang = s / float(n_seg)
        u1_ang = (s + 1) / float(n_seg)
        u_mid_ang = 0.5 * (u0_ang + u1_ang)
        th0 = u0_ang * 2.0 * math.pi
        th1 = u1_ang * 2.0 * math.pi

        va = v_center
        vb = rings[0][s]
        vc = rings[0][s_next]
        f = bm.faces.new((va, vb, vc))

        loop_data = [
            ((0.5, 0.5), (u_mid_ang, 0.0), col_center),
            (planar_uv0(vb.co.x, vb.co.y), (u0_ang, r0 / R_max), crater_vcol(r0, th0)),
            (planar_uv0(vc.co.x, vc.co.y), (u1_ang, r0 / R_max), crater_vcol(r0, th1)),
        ]
        for lp, (puv0, puv1, pcol) in zip(f.loops, loop_data):
            lp[uv0].uv = puv0
            lp[uv1].uv = puv1
            lp[col] = pcol

    # Outer concentric quad rings
    for ir in range(len(radii) - 1):
        ra = radii[ir]
        rb = radii[ir + 1]
        for s in range(n_seg):
            s_next = (s + 1) % n_seg
            u0_ang = s / float(n_seg)
            u1_ang = (s + 1) / float(n_seg)
            th0 = u0_ang * 2.0 * math.pi
            th1 = u1_ang * 2.0 * math.pi

            v00 = rings[ir][s]
            v10 = rings[ir + 1][s]
            v11 = rings[ir + 1][s_next]
            v01 = rings[ir][s_next]
            f = bm.faces.new((v00, v10, v11, v01))

            loop_data = [
                (planar_uv0(v00.co.x, v00.co.y), (u0_ang, ra / R_max), crater_vcol(ra, th0)),
                (planar_uv0(v10.co.x, v10.co.y), (u0_ang, rb / R_max), crater_vcol(rb, th0)),
                (planar_uv0(v11.co.x, v11.co.y), (u1_ang, rb / R_max), crater_vcol(rb, th1)),
                (planar_uv0(v01.co.x, v01.co.y), (u1_ang, ra / R_max), crater_vcol(ra, th1)),
            ]
            for lp, (puv0, puv1, pcol) in zip(f.loops, loop_data):
                lp[uv0].uv = puv0
                lp[uv1].uv = puv1
                lp[col] = pcol

    return finalize_and_export(
        bm,
        "VFX_GB_CraterDisc_Hero",
        "VFX_GB_CraterDisc_Hero.fbx",
        smooth_shading=True,
        flip_if_inverted_fn=check_upward_z,
    )


# =============================================================================
# 10, 11, 12. VFX_GB_MarbleDebris_A/B/C.fbx (3 fractured marble slabs, 120-180 tris ea)
# =============================================================================

def build_marble_debris_v2(variant):
    """
    Upgraded watertight fractured architectural marble slabs strictly within 124-168 tris each,
    0.45-0.90m scale, sharp faceted shading, sharp angular broken architectural polygon silhouettes
    (straight sheared temple flagstone edges + jagged broken corners — NEVER round ovals!),
    flat carved architectural top (VCol R=0, B=0), and stepped jagged fracture cliffs + molten
    underside (VCol R=1, B=1).
    """
    clear_scene()
    bm = bmesh.new()
    uv0, uv1, col = init_bmesh_layers(bm)

    def subdivide_polygon_with_chips(corners, subs_per_edge, chip_amp, seed):
        """Convert sharp architectural corner polygon into crisp straight/chipped perimeter points."""
        pts = []
        m = len(corners)
        for i in range(m):
            a = Vector((corners[i][0], corners[i][1]))
            b = Vector((corners[(i + 1) % m][0], corners[(i + 1) % m][1]))
            edge = b - a
            perp = Vector((edge.y, -edge.x)).normalized()
            pts.append((a.x, a.y))
            for k in range(1, subs_per_edge):
                t = k / float(subs_per_edge)
                # Keep architectural edges razor-crisp on first 2 edges, subtly jagged-chipped on fractured edges
                chip = 0.0 if i < 2 else chip_amp * math.sin((i * 3.7 + k * 2.3 + seed))
                p = a.lerp(b, t) + perp * chip
                pts.append((p.x, p.y))
        return pts

    if variant == "A":
        # Broad jagged trapezoidal sanctuary paving slab (~0.88m x 0.64m x 0.36m)
        # 5 sharp architectural corners x 3 subs = 15 perimeter verts -> 150 tris
        corners = [
            (-0.44, -0.26),  # straight architectural paving seam edge 0->1
            ( 0.36, -0.30),  # sharp 95-deg carved stone corner -> edge 1->2
            ( 0.45,  0.14),  # jagged sheared break corner
            ( 0.06,  0.34),  # broken fracture apex
            (-0.39,  0.22),  # torn angular wing
        ]
        outline = subdivide_polygon_with_chips(corners, subs_per_edge=3, chip_amp=0.038, seed=1.1)
        z_top, z_bevel, z_mid1, z_mid2, z_keel = 0.145, 0.118, 0.015, -0.105, -0.215
        seed_offset, inset_frac = 1.1, 0.74
    elif variant == "B":
        # Elongated sheared marble cornice / curbstone wedge shard (~0.82m x 0.40m x 0.39m)
        # 7 sharp angular corners x 2 subs = 14 perimeter verts -> 140 tris
        corners = [
            (-0.42, -0.18),  # straight sheared cornice edge
            ( 0.38, -0.20),  # crisp architectural corner
            ( 0.42,  0.04),  # sharp broken chisel tip
            ( 0.18,  0.21),  # stepped diagonal shear
            (-0.08,  0.16),  # jagged inward notch!
            (-0.34,  0.22),  # splintered back spur
            (-0.43,  0.02),
        ]
        outline = subdivide_polygon_with_chips(corners, subs_per_edge=2, chip_amp=0.026, seed=3.7)
        z_top, z_bevel, z_mid1, z_mid2, z_keel = 0.165, 0.135, 0.025, -0.110, -0.225
        seed_offset, inset_frac = 3.7, 0.68
    else:  # Variant "C"
        # Sharp asymmetric broken diamond/chevron arena tile chunk (~0.58m x 0.46m x 0.29m)
        # 13 crisp irregular points -> 130 tris
        corners = [
            (-0.28, -0.19),  # straight carved tile edge
            ( 0.16, -0.23),  # sharp 90-deg marble tile corner
            ( 0.30,  0.02),  # jagged spear fracture point
            ( 0.04,  0.25),  # chipped fracture ridge
            (-0.26,  0.16),  # sheared diagonal heel
            (-0.20, -0.02),  # concave broken bite!
        ]
        outline = subdivide_polygon_with_chips(corners, subs_per_edge=2, chip_amp=0.024, seed=6.3)
        # Add 1 extra chipped fracture vertex along longest diagonal edge to make 13 verts -> 130 tris
        p_a = Vector(outline[4])
        p_b = Vector(outline[5])
        mid_chip = p_a.lerp(p_b, 0.5) + Vector((0.028, 0.018))
        outline.insert(5, (mid_chip.x, mid_chip.y))
        z_top, z_bevel, z_mid1, z_mid2, z_keel = 0.115, 0.092, 0.010, -0.082, -0.175
        seed_offset, inset_frac = 6.3, 0.70

    n = len(outline)

    def jag(i, tier, amp):
        val = (
            math.sin(i * 2.71 + tier * 4.13 + seed_offset) * 0.62
            + math.cos(i * 5.19 - tier * 2.37 + seed_offset * 1.7) * 0.38
        )
        return val * amp

    v_top_center = bm.verts.new(Vector((0.0, 0.0, z_top - 0.005)))  # subtle carved architectural top dish
    tier0, tier1, tier2, tier3, tier4 = [], [], [], [], []

    for i, (ox, oy) in enumerate(outline):
        tier0.append(bm.verts.new(Vector((ox * inset_frac, oy * inset_frac, z_top))))
        tier1.append(bm.verts.new(Vector((ox * 0.96, oy * 0.96, z_top))))
        tier2.append(bm.verts.new(Vector((ox * 1.02, oy * 1.02, z_bevel))))

        # Jagged angular cliff undercut & overhang (stronger variance for rugged fractured stone!)
        sc3 = 0.94 + jag(i, 1, 0.22)
        dz3 = jag(i, 2, 0.052)
        tier3.append(bm.verts.new(Vector((ox * sc3, oy * sc3, z_mid1 + dz3))))

        sc4 = 0.56 + jag(i, 3, 0.22)
        dz4 = jag(i, 4, 0.052)
        tier4.append(bm.verts.new(Vector((ox * sc4, oy * sc4, z_mid2 + dz4))))

    v_keel = bm.verts.new(Vector((0.04 * math.sin(seed_offset), 0.04 * math.cos(seed_offset), z_keel)))

    all_verts = [v_top_center, v_keel] + tier0 + tier1 + tier2 + tier3 + tier4
    centroid = sum((v.co for v in all_verts), Vector((0.0, 0.0, 0.0))) / float(len(all_verts))
    for v in all_verts:
        v.co -= centroid

    xs = [v.co.x for v in all_verts]
    ys = [v.co.y for v in all_verts]
    span_xy = max(max(xs) - min(xs), max(ys) - min(ys), 0.1)

    vert_zone = {v_top_center: 0.0, v_keel: 1.0}
    for v in tier0:
        vert_zone[v] = 0.0
    for v in tier1:
        vert_zone[v] = 0.0
    for v in tier2:
        vert_zone[v] = 0.30
    for v in tier3:
        vert_zone[v] = 0.85
    for v in tier4:
        vert_zone[v] = 1.0

    def add_face(vlist, face_is_top=False):
        f = bm.faces.new(vlist)
        f.normal_update()
        fn = f.normal
        ax, ay, az = abs(fn.x), abs(fn.y), abs(fn.z)
        for lp in f.loops:
            co = lp.vert.co
            z_val = vert_zone[lp.vert]
            if az >= ax and az >= ay:
                u0 = clamp01(0.5 + co.x / (span_xy * 1.15))
                v0 = clamp01(0.5 + (-co.y) / (span_xy * 1.15))
            elif ax >= ay:
                u0 = clamp01(0.5 + co.y / (span_xy * 1.15))
                v0 = clamp01(0.5 + co.z / (span_xy * 1.15))
            else:
                u0 = clamp01(0.5 + co.x / (span_xy * 1.15))
                v0 = clamp01(0.5 + co.z / (span_xy * 1.15))
            lp[uv0].uv = (u0, v0)
            lp[uv1].uv = (u0 * 1.6, v0 * 1.6)

            if face_is_top:
                lp[col] = (0.0, 0.0, 0.0, 1.0)
            else:
                r_ch = clamp01(z_val)
                g_ch = clamp01(0.60 * z_val)
                b_ch = clamp01(z_val)
                a_ch = lerp(1.0, 0.88, max(0.0, (z_val - 0.8) / 0.2))
                lp[col] = (r_ch, g_ch, b_ch, a_ch)

    for i in range(n):
        j = (i + 1) % n
        add_face((v_top_center, tier0[i], tier0[j]), face_is_top=True)
        add_face((tier0[i], tier1[i], tier1[j], tier0[j]), face_is_top=True)
        add_face((tier1[i], tier2[i], tier2[j], tier1[j]), face_is_top=False)
        add_face((tier2[i], tier3[i], tier3[j], tier2[j]), face_is_top=False)
        add_face((tier3[i], tier4[i], tier4[j], tier3[j]), face_is_top=False)
        add_face((tier4[i], v_keel, tier4[j]), face_is_top=False)

    obj_name = f"VFX_GB_MarbleDebris_{variant}"
    return finalize_and_export(
        bm,
        obj_name,
        f"{obj_name}.fbx",
        smooth_shading=False,
        flip_if_inverted_fn=check_sphere_outward,
    )


# =============================================================================
# 13. VFX_GB_PlungeSpearCone.fbx (~512 tris)
# =============================================================================

def build_plunge_spear_cone():
    clear_scene()
    bm = bmesh.new()
    uv0, uv1, col = init_bmesh_layers(bm)

    # 32 radial segs x 8 axial segs = 256 quads = 512 tris EXACTLY
    # Elongated aerodynamic plunge lance sheath: L=4.8m along Unity -Z (Blender +Y)
    #   Tip at origin (0,0,0) -> trailing tattered tail at Unity Z=-4.8m (Blender Y=+4.8m)
    #   so Quaternion.LookRotation(plungeVelocity) in Unity aims tip forward and trails sheath cleanly!
    # Razor R_tip=0.05m flaring to tattered R_tail=1.15m with 6 gentle twisted aerodynamic fins!
    L = 4.8

    def eval_fn(u, v):
        theta = u * 2.0 * math.pi
        # 6 gentle twisted aerodynamic fins spiraling along the 4.8m lance body
        twist = 1.15 * v
        fin_wave = math.cos(6.0 * theta + twist)
        fin_crest = 0.5 + 0.5 * fin_wave  # 0..1

        # Supersonic ogive flare from R_tip=0.05m -> R_tail=1.15m with crisp sculpted twisted fins
        r_ogive = lerp(0.05, 0.98, v ** 0.76)
        fin_amp = 0.17 * (v ** 1.05) * (fin_crest ** 1.35)
        r = r_ogive + fin_amp  # peaks cleanly at 1.15m on rear fin crests!

        # Scalloped tattered trailing tail edge (fin tips extend to 4.80m, valleys tear back ~0.58m!)
        tatter_cut = -0.58 * (1.0 - fin_crest) * (v ** 2.0)
        y_blender = v * L + tatter_cut  # maps to Unity Z = -y_blender (0.0 at nose -> -4.8m at fin tips)

        pos = Vector((math.cos(theta) * r, y_blender, math.sin(theta) * r))

        # R: erosion bias (0.0 razor incandescent nose tip -> 1.0 tattered trailing fins)
        r_ch = clamp01(0.75 * (v ** 1.1) + 0.25 * (1.0 - fin_crest) * smoothstep(0.3, 1.0, v))
        # G: normal vertex displacement (0.0 pinned at halberd nose tip -> 1.0 billowing trailing fins)
        g_ch = clamp01(smoothstep(0.10, 0.55, v))
        # B: highlight boost along 6 twisted fin crests and hot lance nose
        b_ch = clamp01(max(smoothstep(0.28, 0.0, v), 0.85 * (fin_crest ** 1.6) * smoothstep(0.15, 0.75, v)))
        # A: soft open-boundary fade at nose rim (v=0) and tattered rear rim (v=1)
        a_ch = edge_fade(v, 0.10, 0.16)

        return pos, (u, v), (u * 2.0, v * 3.5), (r_ch, g_ch, b_ch, a_ch)

    build_grid_mesh(bm, uv0, uv1, col, n_u=32, n_v=8, eval_fn=eval_fn, wrap_u=True)

    def check_cone_outward(bm_check):
        dot_sum = 0.0
        for f in bm_check.faces:
            c = f.calc_center_median()
            radial = Vector((c.x, 0.0, c.z))
            if radial.length > 1e-4:
                dot_sum += f.normal.dot(radial.normalized())
        return dot_sum < 0.0

    return finalize_and_export(
        bm,
        "VFX_GB_PlungeSpearCone",
        "VFX_GB_PlungeSpearCone.fbx",
        smooth_shading=True,
        flip_if_inverted_fn=check_cone_outward,
    )


# =============================================================================
# Post-Export Verification (Re-import in Blender 5.3 + Raw FBX Layer Inspection)
# =============================================================================

def verify_fbx(filepath):
    """
    Verify EVERY exported FBX via BOTH raw FBX parse_fbx (exact Unity values!) and Blender 5.3 re-import:
    - Vertex count, Triangle count
    - Unity Y-up Bounding Box (exact FBX Vertices in Y-up space, X flipped for Unity LH)
    - UV layer names (must be ['UVMap', 'UVMap_Flow'])
    - Raw RGBA Color attribute min/max for R, G, B, A (proving lossless LINEAR float export!)
    - Zero NaN vertices, zero degenerate faces
    """
    # 1. Inspect exact raw FBX buffers that Unity imports directly
    root, _ = parse_fbx.parse(filepath)
    raw_colors = None
    raw_verts = None
    for elem in root.elems:
        if elem.id == b"Objects":
            for oel in elem.elems:
                if oel.id == b"Geometry":
                    for gel in oel.elems:
                        if gel.id == b"Vertices":
                            raw_verts = gel.props[0]
                        elif gel.id == b"LayerElementColor":
                            for cel in gel.elems:
                                if cel.id == b"Colors":
                                    raw_colors = cel.props[0]

    assert raw_verts is not None and len(raw_verts) >= 9, f"No FBX Vertices in {filepath}!"
    assert raw_colors is not None and len(raw_colors) >= 4, f"No FBX LayerElementColor in {filepath}!"

    # Raw FBX vertices are Y-up right-handed; Unity negates X when converting RH->LH
    ux = [-raw_verts[i] for i in range(0, len(raw_verts), 3)]
    uy = [raw_verts[i + 1] for i in range(0, len(raw_verts), 3)]
    uz = [raw_verts[i + 2] for i in range(0, len(raw_verts), 3)]
    for v in ux + uy + uz:
        assert math.isfinite(v), f"Non-finite vertex in FBX {filepath}!"

    cr = raw_colors[0::4]
    cg = raw_colors[1::4]
    cb = raw_colors[2::4]
    ca = raw_colors[3::4]

    # 2. Re-import in Blender 5.3 to verify mesh topology, UV layer names, normals, and zero degeneracies
    clear_scene()
    bpy.ops.import_scene.fbx(filepath=filepath)
    mesh_objs = [o for o in bpy.data.objects if o.type == "MESH"]
    assert len(mesh_objs) == 1, f"Expected 1 mesh object in {filepath}, found {len(mesh_objs)}"
    obj = mesh_objs[0]
    me = obj.data

    vert_count = len(me.vertices)
    tri_count = sum(max(0, len(p.vertices) - 2) for p in me.polygons)
    uv_names = [u.name for u in me.uv_layers]
    col_names = [c.name for c in me.color_attributes]

    assert uv_names == ["UVMap", "UVMap_Flow"], f"Unexpected UV layers in {filepath}: {uv_names}"
    assert "Color" in col_names, f"Missing Color attribute in {filepath}: {col_names}"
    for p in me.polygons:
        assert p.area > 1e-8, f"Degenerate face in re-imported {filepath} (area={p.area})"

    # Verify non-trivial variation across all 4 RGBA channels
    for ch_name, ch_vals in [("R", cr), ("G", cg), ("B", cb), ("A", ca)]:
        lo, hi = min(ch_vals), max(ch_vals)
        assert hi - lo > 0.05, f"Trivial/constant vertex color channel {ch_name} ({lo:.3f}..{hi:.3f}) in {filepath}!"

    return {
        "file": os.path.basename(filepath),
        "verts": vert_count,
        "tris": tri_count,
        "bbox_u": (
            (min(ux), max(ux)),
            (min(uy), max(uy)),
            (min(uz), max(uz)),
        ),
        "uvs": uv_names,
        "rgba": {
            "R": (min(cr), max(cr)),
            "G": (min(cg), max(cg)),
            "B": (min(cb), max(cb)),
            "A": (min(ca), max(ca)),
        },
        "size_kb": os.path.getsize(filepath) / 1024.0,
    }


# =============================================================================
# Hero 3/4 Shaded + Wireframe Showcase Render (Re-importing All 13 Exported FBXs)
# =============================================================================

def make_wire_shaded_mat(name, base_rgba, wire_rgba=(0.04, 0.05, 0.07, 1.0), emit_strength=0.35, alpha=1.0, wire_size=0.018):
    mat = bpy.data.materials.new(name=name)
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Base Color"].default_value = base_rgba
    bsdf.inputs["Roughness"].default_value = 0.38
    if "Emission Color" in bsdf.inputs:
        bsdf.inputs["Emission Color"].default_value = base_rgba
        bsdf.inputs["Emission Strength"].default_value = emit_strength
    if "Alpha" in bsdf.inputs:
        bsdf.inputs["Alpha"].default_value = alpha

    wire_node = nt.nodes.new("ShaderNodeWireframe")
    wire_node.use_pixel_size = False
    wire_node.inputs["Size"].default_value = wire_size

    wire_emit = nt.nodes.new("ShaderNodeEmission")
    wire_emit.inputs["Color"].default_value = wire_rgba
    wire_emit.inputs["Strength"].default_value = 1.4

    mix_sh = nt.nodes.new("ShaderNodeMixShader")
    nt.links.new(wire_node.outputs["Fac"], mix_sh.inputs["Fac"])
    nt.links.new(bsdf.outputs["BSDF"], mix_sh.inputs[1])
    nt.links.new(wire_emit.outputs["Emission"], mix_sh.inputs[2])
    nt.links.new(mix_sh.outputs["Shader"], out.inputs["Surface"])

    if alpha < 0.99:
        mat.blend_method = "BLEND" if hasattr(mat, "blend_method") else "OPAQUE"
    return mat


def make_debris_vcol_mat(name="Mat_Prev_Debris"):
    """Visualizes MarbleDebris VCol.R directly: ivory carved marble top (R=0) -> glowing molten underside (R=1)!"""
    mat = bpy.data.materials.new(name=name)
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    attr = nt.nodes.new("ShaderNodeAttribute")
    attr.attribute_name = "Color"

    sep = nt.nodes.new("ShaderNodeSeparateColor")
    nt.links.new(attr.outputs["Color"], sep.inputs["Color"])

    mix_col = nt.nodes.new("ShaderNodeMix")
    mix_col.data_type = "RGBA"
    mix_col.inputs["A"].default_value = (0.86, 0.85, 0.82, 1.0)  # Cool carved ivory marble top
    mix_col.inputs["B"].default_value = (1.00, 0.28, 0.04, 1.0)  # Glowing volcanic magma underside
    nt.links.new(sep.outputs["Red"], mix_col.inputs["Factor"])

    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Roughness"].default_value = 0.45
    nt.links.new(mix_col.outputs["Result"], bsdf.inputs["Base Color"])
    if "Emission Color" in bsdf.inputs:
        bsdf.inputs["Emission Color"].default_value = (1.00, 0.34, 0.05, 1.0)
        math_mul = nt.nodes.new("ShaderNodeMath")
        math_mul.operation = "MULTIPLY"
        math_mul.inputs[1].default_value = 2.4
        nt.links.new(sep.outputs["Red"], math_mul.inputs[0])
        nt.links.new(math_mul.outputs["Value"], bsdf.inputs["Emission Strength"])

    wire_node = nt.nodes.new("ShaderNodeWireframe")
    wire_node.inputs["Size"].default_value = 0.008
    wire_emit = nt.nodes.new("ShaderNodeEmission")
    wire_emit.inputs["Color"].default_value = (0.06, 0.05, 0.06, 1.0)
    wire_emit.inputs["Strength"].default_value = 1.0

    mix_sh = nt.nodes.new("ShaderNodeMixShader")
    nt.links.new(wire_node.outputs["Fac"], mix_sh.inputs["Fac"])
    nt.links.new(bsdf.outputs["BSDF"], mix_sh.inputs[1])
    nt.links.new(wire_emit.outputs["Emission"], mix_sh.inputs[2])
    nt.links.new(mix_sh.outputs["Shader"], out.inputs["Surface"])
    return mat


def import_single_fbx(filename):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=os.path.join(OUT_DIR, filename))
    new_objs = [o for o in bpy.data.objects if o not in before and o.type == "MESH"]
    assert len(new_objs) == 1, f"Import failed for {filename}"
    return new_objs[0]


def render_kit_showcase():
    """
    Assemble ALL 13 exported FBXs in a heroic 3/4 composition and render a crisp shaded+wireframe showcase
    so every silhouette, proportion, nesting relationship, and wireframe topology is visually verified!
    """
    clear_scene()
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = 1600
    scene.render.resolution_y = 1000
    scene.render.resolution_percentage = 100
    scene.render.filepath = PREVIEW_PATH
    scene.render.image_settings.file_format = "PNG"
    scene.view_settings.view_transform = "AgX" if hasattr(scene.view_settings, "view_transform") else "Standard"

    # Studio slate backdrop so every silhouette & wireframe edge pops with razor clarity
    world = bpy.data.worlds.new("ShowcaseWorld")
    scene.world = world
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.055, 0.068, 0.095, 1.0)
        bg.inputs["Strength"].default_value = 0.8

    # Subtle ground reference grid disc (Y=0 arena floor)
    bpy.ops.mesh.primitive_plane_add(size=44.0, location=(0.0, 0.0, -0.02))
    floor = bpy.context.active_object
    floor.name = "ArenaFloorRef"
    floor.data.materials.append(make_wire_shaded_mat("Mat_Floor", (0.12, 0.14, 0.18, 1.0), (0.20, 0.24, 0.30, 1.0), 0.0, 1.0, 0.04))

    # --- Materials color-coded by VFX role ---
    m_cleave_out = make_wire_shaded_mat("Mat_CleaveOut",  (0.92, 0.22, 0.08, 1.0), (1.00, 0.72, 0.25, 1.0), 0.55, 0.88, 0.022)
    m_cleave_cor = make_wire_shaded_mat("Mat_CleaveCore", (1.00, 0.96, 0.84, 1.0), (1.00, 0.98, 0.90, 1.0), 1.80, 1.00, 0.014)
    m_pillar_jkt = make_wire_shaded_mat("Mat_PillarJkt",  (0.96, 0.42, 0.06, 1.0), (1.00, 0.82, 0.38, 1.0), 0.45, 0.52, 0.024)
    m_pillar_cor = make_wire_shaded_mat("Mat_PillarCore", (1.00, 0.97, 0.88, 1.0), (1.00, 0.99, 0.94, 1.0), 1.60, 1.00, 0.016)
    m_shockbell  = make_wire_shaded_mat("Mat_ShockBell",  (0.95, 0.58, 0.12, 1.0), (0.14, 0.07, 0.03, 1.0), 0.35, 0.88, 0.022)
    m_helix      = make_wire_shaded_mat("Mat_Helix",      (1.00, 0.36, 0.10, 1.0), (1.00, 0.88, 0.45, 1.0), 0.65, 0.92, 0.018)
    m_lightning  = make_wire_shaded_mat("Mat_Lightning",  (0.14, 0.88, 1.00, 1.0), (0.85, 0.98, 1.00, 1.0), 1.65, 1.00, 0.015)
    m_dome       = make_wire_shaded_mat("Mat_Dome",       (0.35, 0.65, 0.95, 1.0), (0.55, 0.85, 1.00, 1.0), 0.20, 0.24, 0.018)
    m_crater     = make_wire_shaded_mat("Mat_Crater",     (0.32, 0.14, 0.08, 1.0), (1.00, 0.45, 0.10, 1.0), 0.30, 1.00, 0.025)
    m_spear      = make_wire_shaded_mat("Mat_Spear",      (0.98, 0.72, 0.18, 1.0), (0.12, 0.08, 0.04, 1.0), 0.50, 0.95, 0.020)
    m_debris     = make_debris_vcol_mat()

    def place(filename, mat, loc=(0, 0, 0), rot_deg=(0, 0, 0), scale=(1, 1, 1)):
        o = import_single_fbx(filename)
        o.data.materials.clear()
        o.data.materials.append(mat)
        # Keep FBX imported rotation (which aligns Unity Y-up to Blender Z-up!) and wrap in parent empty for clean world placement
        empty = bpy.data.objects.new(f"Rig_{o.name}", None)
        bpy.context.collection.objects.link(empty)
        empty.location = loc
        empty.rotation_euler = tuple(math.radians(a) for a in rot_deg)
        empty.scale = scale
        o.parent = empty
        return empty, o

    # --- HERO CENTERPIECE (Assembled Gatebreaker Beat 3 Detonation at Origin) ---
    place("VFX_GB_SkyPillar_Core.fbx",    m_pillar_cor, loc=(0.0, 0.0, 0.0))
    place("VFX_GB_SkyPillar_Jacket.fbx",  m_pillar_jkt, loc=(0.0, 0.0, 0.0))
    place("VFX_GB_ShockBellCrown.fbx",    m_shockbell,  loc=(0.0, 0.0, 0.0))
    place("VFX_GB_HelixRibbon_Dual.fbx",  m_helix,      loc=(0.0, 0.0, 0.2))
    place("VFX_GB_LightningArc_Coil.fbx", m_lightning,  loc=(0.0, 0.0, 0.0))
    place("VFX_GB_CraterDisc_Hero.fbx",   m_crater,     loc=(0.0, 0.0, 0.05))

    # Vertical Sky-Cleave Dish + Nested Core slicing dramatically across the pillar!
    place("VFX_GB_CleaveDish_Outer.fbx",  m_cleave_out, loc=(0.0, 0.0, 4.6), rot_deg=(0.0, 74.0, -20.0))
    place("VFX_GB_CleaveDish_Core.fbx",   m_cleave_cor, loc=(0.0, 0.0, 4.6), rot_deg=(0.0, 74.0, -20.0))

    # --- SIDE SHOWCASE CALLOUTS (So RefractionDome, PlungeSpearCone, Horizontal Cleave & All 3 Debris are 100% readable!) ---
    # 1. Refraction Dome (scaled 2.2m to the left so its smooth spherical wireframe shines cleanly)
    place("VFX_GB_RefractionDome.fbx",    m_dome,       loc=(-6.4, 0.6, 0.2), scale=(2.1, 2.1, 2.1))
    # 2. PlungeSpearCone diving dramatically from upper-right sky toward impact zone (all 4.8m + tattered rear fins clearly visible!)
    place("VFX_GB_PlungeSpearCone.fbx",   m_spear,      loc=(4.9, -0.5, 2.7), rot_deg=(48.0, 0.0, -34.0))
    # 3. Secondary horizontal CleaveDish callout to show double-curved arch & 0.22m beveled edge clearly
    place("VFX_GB_CleaveDish_Outer.fbx",  m_cleave_out, loc=(-5.8, -4.6, 0.65), rot_deg=(12.0, -8.0, 32.0), scale=(0.55, 0.55, 0.55))
    place("VFX_GB_CleaveDish_Core.fbx",   m_cleave_cor, loc=(-5.8, -4.6, 0.65), rot_deg=(12.0, -8.0, 32.0), scale=(0.55, 0.55, 0.55))

    # 4. Foreground Marble Debris trio (sharp angular fractured slabs — both carved top & glowing molten underside clearly visible!)
    place("VFX_GB_MarbleDebris_A.fbx",    m_debris,     loc=(2.5, -5.2, 0.58), rot_deg=(26.0, 16.0, -18.0), scale=(1.55, 1.55, 1.55))
    place("VFX_GB_MarbleDebris_B.fbx",    m_debris,     loc=(4.3, -4.7, 0.72), rot_deg=(140.0, -22.0, 20.0), scale=(1.55, 1.55, 1.55))
    place("VFX_GB_MarbleDebris_C.fbx",    m_debris,     loc=(5.9, -4.2, 0.54), rot_deg=(42.0, -35.0, 16.0), scale=(1.65, 1.65, 1.65))
    # Additional scattered perimeter debris slabs around crater rim
    place("VFX_GB_MarbleDebris_A.fbx",    m_debris,     loc=(-3.2, -2.5, 0.35), rot_deg=(22.0, -35.0, 40.0))
    place("VFX_GB_MarbleDebris_B.fbx",    m_debris,     loc=( 3.5, -1.8, 0.45), rot_deg=(-40.0, 25.0, -65.0))
    place("VFX_GB_MarbleDebris_C.fbx",    m_debris,     loc=(-2.4,  2.8, 0.40), rot_deg=(50.0, 15.0, 110.0))

    # --- Studio 3-Point Lighting ---
    def add_light(name, ltype, energy, color, loc, rot_deg):
        ldata = bpy.data.lights.new(name=name, type=ltype)
        ldata.energy = energy
        ldata.color = color
        if ltype == "AREA":
            ldata.size = 8.0
        lobj = bpy.data.objects.new(name, ldata)
        bpy.context.collection.objects.link(lobj)
        lobj.location = loc
        lobj.rotation_euler = tuple(math.radians(a) for a in rot_deg)

    add_light("KeySun",  "SUN",  3.2, (1.0, 0.94, 0.86), (12, -14, 18), (52, 0, 35))
    add_light("RimCool", "SUN",  1.6, (0.55, 0.78, 1.0), (-14, 12, 10), (65, 0, -140))
    add_light("FillUp",  "AREA", 650.0, (1.0, 0.58, 0.25), (0, -8, 2.5), (75, 0, 0))

    # --- Hero 3/4 Camera framing entire 18m pillar + side callouts + foreground debris ---
    cam_data = bpy.data.cameras.new("ShowcaseCam")
    cam_data.lens = 26.0
    cam_data.clip_end = 250.0
    cam_obj = bpy.data.objects.new("ShowcaseCam", cam_data)
    bpy.context.collection.objects.link(cam_obj)
    cam_pos = Vector((0.3, -22.5, 8.2))
    cam_target = Vector((0.1, 0.0, 6.2))
    cam_obj.location = cam_pos
    cam_obj.rotation_euler = (cam_target - cam_pos).to_track_quat("-Z", "Y").to_euler()
    scene.camera = cam_obj

    bpy.ops.render.render(write_still=True)
    print(f"[PREVIEW RENDERED] {PREVIEW_PATH} ({os.path.getsize(PREVIEW_PATH)/1024.0:.1f} KB)")


# =============================================================================
# Main Execution
# =============================================================================

def main():
    builders = [
        ("VFX_GB_CleaveDish_Outer.fbx",  build_cleave_dish_outer),
        ("VFX_GB_CleaveDish_Core.fbx",   build_cleave_dish_core),
        ("VFX_GB_SkyPillar_Jacket.fbx",  build_sky_pillar_jacket),
        ("VFX_GB_SkyPillar_Core.fbx",    build_sky_pillar_core),
        ("VFX_GB_ShockBellCrown.fbx",    build_shock_bell_crown),
        ("VFX_GB_HelixRibbon_Dual.fbx",  build_helix_ribbon_dual),
        ("VFX_GB_LightningArc_Coil.fbx", build_lightning_arc_coil),
        ("VFX_GB_RefractionDome.fbx",    build_refraction_dome),
        ("VFX_GB_CraterDisc_Hero.fbx",   build_crater_disc_hero),
        ("VFX_GB_MarbleDebris_A.fbx",    lambda: build_marble_debris_v2("A")),
        ("VFX_GB_MarbleDebris_B.fbx",    lambda: build_marble_debris_v2("B")),
        ("VFX_GB_MarbleDebris_C.fbx",    lambda: build_marble_debris_v2("C")),
        ("VFX_GB_PlungeSpearCone.fbx",   build_plunge_spear_cone),
    ]

    exported_paths = []
    for fname, fn in builders:
        fp = fn()
        exported_paths.append(fp)

    print("\n" + "=" * 138)
    print("GATEBREAKER VFX 13-MESH KIT — VERIFICATION TABLE (Blender 5.3 Re-Import + Raw FBX Linear Color Audit)")
    print("=" * 138)
    header = (
        f"{'FBX File':30s} | {'Verts':>5s} | {'Tris':>5s} | "
        f"{'Unity BBox X / Y / Z (m)':36s} | {'UV Layers':22s} | "
        f"{'VCol R / G / B / A (min..max)':30s}"
    )
    print(header)
    print("-" * 138)

    total_tris = 0
    for fp in exported_paths:
        m = verify_fbx(fp)
        total_tris += m["tris"]
        (x0, x1), (y0, y1), (z0, z1) = m["bbox_u"]
        bbox_str = f"X[{x0:+.2f},{x1:+.2f}] Y[{y0:+.2f},{y1:+.2f}] Z[{z0:+.2f},{z1:+.2f}]"
        uv_str = ",".join(m["uvs"])
        rc = m["rgba"]
        col_str = (
            f"R[{rc['R'][0]:.2f},{rc['R'][1]:.2f}] "
            f"G[{rc['G'][0]:.2f},{rc['G'][1]:.2f}] "
            f"B[{rc['B'][0]:.2f},{rc['B'][1]:.2f}] "
            f"A[{rc['A'][0]:.2f},{rc['A'][1]:.2f}]"
        )
        print(f"{m['file']:30s} | {m['verts']:5d} | {m['tris']:5d} | {bbox_str:36s} | {uv_str:22s} | {col_str}")

    print("-" * 138)
    print(f"TOTAL: {len(exported_paths)} FBX files exported to {OUT_DIR} | Combined Tris = {total_tris}")
    print("=" * 138 + "\n")

    render_kit_showcase()
    print("[SUCCESS] All 13 Gatebreaker VFX FBX meshes built, verified, and rendered cleanly!")


if __name__ == "__main__":
    main()
