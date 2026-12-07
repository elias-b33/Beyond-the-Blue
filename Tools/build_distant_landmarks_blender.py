"""
Phase 2 Distant Horizon Landmarks & Ghibli Cloud Collars (Beyond the Blue)
Blender 5.3 headless generator exporting 6 FBX horizon landmarks to:
  Assets/_Project/Art/Environment/
    - DistantLandmark_TempleAcropolis.fbx   (~3.5k-4.5k tris)
    - DistantLandmark_AqueductSanctuary.fbx (~3.0k-4.0k tris)
    - DistantLandmark_AstralMonolith.fbx    (~2.5k-3.5k tris)
    - DistantLandmark_BlossomBelvedere.fbx  (~2.8k-3.8k tris)
    - CloudCollar_BillowRing_A.fbx          (~1.2k tris, smooth spherical normals + G heightLift)
    - CloudCollar_BillowRing_B.fbx          (~1.2k tris, smooth spherical normals + G heightLift)

Verified Blender -> Unity 6 axis convention:
  export_scene.fbx(bake_space_transform=True, axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE')
  Unity X = -Blender X, Unity Y = +Blender Z (Up), Unity Z = -Blender Y (North).
"""

import bpy
import bmesh
import os
import math
import random
from mathutils import Vector, Matrix, Euler

ENV_DIR = r"c:\Users\elias\OneDrive\Desktop\Delusional\Assets\_Project\Art\Environment"
os.makedirs(ENV_DIR, exist_ok=True)


# ==============================================================================
# CORE BLENDER 5.3 SCENE, MATERIAL & EXPORT HELPERS
# ==============================================================================
MAT_SPECS = {
    "Mat_Distant_Cliff":     ((0.48, 0.58, 0.74, 1.0), 0.00, 0.78, 0.0),
    "Mat_Distant_Marble":    ((0.91, 0.90, 0.87, 1.0), 0.02, 0.38, 0.0),
    "Mat_Distant_Gold":      ((0.94, 0.76, 0.32, 1.0), 0.90, 0.24, 0.0),
    "Mat_Distant_Foliage":   ((0.20, 0.52, 0.36, 1.0), 0.00, 0.64, 0.0),
    "Mat_Distant_Sakura":    ((0.96, 0.60, 0.76, 1.0), 0.00, 0.56, 0.0),
    "Mat_SkyWaterfall":      ((0.36, 0.84, 0.98, 1.0), 0.05, 0.14, 0.35),
    "Mat_Sanctuary_Crystal": ((0.28, 0.92, 1.00, 1.0), 0.10, 0.12, 1.5),
    "Mat_HorizonCloud":      ((0.96, 0.97, 1.00, 1.0), 0.00, 0.88, 0.0),
}


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def get_or_make_mat(name):
    mat = bpy.data.materials.get(name)
    if mat is None:
        color, metallic, rough, emit = MAT_SPECS.get(name, ((0.85, 0.85, 0.85, 1.0), 0.0, 0.5, 0.0))
        mat = bpy.data.materials.new(name)
        bsdf = mat.node_tree.nodes.get("Principled BSDF") if mat.node_tree else None
        if bsdf:
            bsdf.inputs["Base Color"].default_value = color
            bsdf.inputs["Metallic"].default_value = metallic
            bsdf.inputs["Roughness"].default_value = rough
            if emit > 0.0 and "Emission Color" in bsdf.inputs:
                bsdf.inputs["Emission Color"].default_value = color
                bsdf.inputs["Emission Strength"].default_value = emit
    return mat


def export_fbx(objs, filepath):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.export_scene.fbx(
        filepath=filepath,
        use_selection=True,
        bake_space_transform=True,
        axis_forward='-Z',
        axis_up='Y',
        apply_scale_options='FBX_SCALE_ALL',
        mesh_smooth_type='FACE',
        path_mode='STRIP',
    )
    tri_count = 0
    for o in objs:
        if o.type == 'MESH':
            for p in o.data.polygons:
                tri_count += max(1, len(p.vertices) - 2)
    kb = os.path.getsize(filepath) // 1024
    print(f"EXPORTED: {os.path.basename(filepath):40s} | {tri_count:5d} tris | {kb:4d} KB")
    return tri_count


def box_project_uvs_skip_mat(bm, scale=0.14, skip_mats=None):
    uv_layer = bm.loops.layers.uv.verify()
    skip_mats = set(skip_mats or ())
    for f in bm.faces:
        if f.material_index in skip_mats:
            continue
        n = f.normal
        ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
        for lp in f.loops:
            co = lp.vert.co
            if az >= ax and az >= ay:
                u, v = co.x * scale, co.y * scale
            elif ax >= ay and ax >= az:
                u, v = co.y * scale, co.z * scale
            else:
                u, v = co.x * scale, co.z * scale
            lp[uv_layer].uv = (u, v)


def finalize_mesh(name, bm, mat_names, uv_scale=0.14, skip_uv_mats=None,
                  recalc_normals=True, custom_loop_normals=None):
    if recalc_normals:
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.normal_update()
    box_project_uvs_skip_mat(bm, scale=uv_scale, skip_mats=skip_uv_mats)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    if custom_loop_normals is not None:
        mesh.normals_split_custom_set(custom_loop_normals)
    obj = bpy.data.objects.new(name, mesh)
    for mn in mat_names:
        obj.data.materials.append(get_or_make_mat(mn))
    bpy.context.scene.collection.objects.link(obj)
    return obj


# ==============================================================================
# SHARED SCULPTING PRIMITIVES (LOW-POLY HORIZON SILHOUETTE CRAFT)
# ==============================================================================
def add_box(bm, center, size, mat_idx=0, rot_euler=(0.0, 0.0, 0.0), smooth=False):
    prev = set(bm.faces)
    mat = (
        Matrix.Translation(center)
        @ Euler(rot_euler, 'XYZ').to_matrix().to_4x4()
        @ Matrix.Diagonal((size[0], size[1], size[2], 1.0))
    )
    bmesh.ops.create_cube(bm, size=1.0, matrix=mat)
    for f in bm.faces:
        if f not in prev:
            f.material_index = mat_idx
            f.smooth = smooth


def add_lathe(bm, center, profile_rz, segs=12, mat_idx=0, flute_count=0, flute_depth=0.0,
              cap_ends=True, close_loop=False, smooth=True, angle_offset=0.0):
    cx, cy, cz = center
    rings = []
    for r, z in profile_rz:
        ring = []
        for i in range(segs):
            a = angle_offset + (i / float(segs)) * 2.0 * math.pi
            rr = r
            if flute_count > 0 and flute_depth > 0.0 and r > 0.02:
                rr -= max(0.0, math.sin(a * flute_count)) * flute_depth
            ring.append(bm.verts.new((cx + math.cos(a) * rr, cy + math.sin(a) * rr, cz + z)))
        rings.append(ring)
    n_r = len(rings)
    steps = n_r if close_loop else (n_r - 1)
    for k in range(steps):
        r0 = rings[k]
        r1 = rings[(k + 1) % n_r]
        for i in range(segs):
            ni = (i + 1) % segs
            f = bm.faces.new((r0[i], r0[ni], r1[ni], r1[i]))
            f.material_index = mat_idx
            f.smooth = smooth
    if cap_ends and not close_loop:
        if profile_rz[0][0] > 0.002:
            f = bm.faces.new(list(reversed(rings[0])))
            f.material_index = mat_idx
            f.smooth = False
        if profile_rz[-1][0] > 0.002:
            f = bm.faces.new(rings[-1])
            f.material_index = mat_idx
            f.smooth = False


def add_stratified_cliff(bm, cx, cy, z_top, z_tip, rx, ry, mat_idx=0, segs=18,
                         seed=42, jag=0.20, strata_rings=5, top_bump=0.35, tilt=(0.0, 0.0)):
    """Asymmetric stratified Genshin/Laputa floating cliff crag with crisp flat-shaded facets."""
    rng = random.Random(seed)
    depth = z_top - z_tip
    # Profile fractions: (depth_frac, rad_scale, jag_scale)
    if strata_rings == 5:
        specs = [
            (0.00, 0.96, 0.35),
            (0.08, 1.05, 0.65),
            (0.28, 0.88, 0.95),
            (0.55, 0.56, 1.00),
            (0.82, 0.24, 0.65),
        ]
    else:
        specs = [
            (0.00, 0.95, 0.35),
            (0.14, 1.04, 0.72),
            (0.45, 0.66, 0.95),
            (0.78, 0.26, 0.60),
        ]

    rings = []
    for frac, r_sc, j_sc in specs:
        ring = []
        z_lvl = z_top - depth * frac
        ox = cx + tilt[0] * frac
        oy = cy + tilt[1] * frac
        for i in range(segs):
            a = (i / float(segs)) * 2.0 * math.pi
            # Stratified crag lobes + angular shear
            harm = (
                1.0
                + jag * j_sc * math.sin(a * 3.0 + seed * 0.37 + frac * 1.4)
                + jag * 0.62 * j_sc * math.cos(a * 5.0 - seed * 0.19 - frac * 2.1)
                + rng.uniform(-0.08, 0.08) * j_sc
            )
            vx = ox + math.cos(a) * rx * r_sc * harm
            vy = oy + math.sin(a) * ry * r_sc * harm
            vz = z_lvl + math.sin(a * 4.0 + seed) * 0.32 * j_sc + rng.uniform(-0.18, 0.18) * j_sc
            ring.append(bm.verts.new((vx, vy, vz)))
        rings.append(ring)

    # Slightly terraced top plateau cap
    v_top = bm.verts.new((cx, cy, z_top + top_bump))
    for i in range(segs):
        ni = (i + 1) % segs
        f = bm.faces.new((v_top, rings[0][i], rings[0][ni]))
        f.material_index = mat_idx
        f.smooth = False

    for k in range(len(rings) - 1):
        r0, r1 = rings[k], rings[k + 1]
        for i in range(segs):
            ni = (i + 1) % segs
            f = bm.faces.new((r0[i], r1[i], r1[ni], r0[ni]))
            f.material_index = mat_idx
            f.smooth = False

    v_tip = bm.verts.new((cx + tilt[0] * 1.15, cy + tilt[1] * 1.15, z_tip))
    for i in range(segs):
        ni = (i + 1) % segs
        f = bm.faces.new((rings[-1][i], v_tip, rings[-1][ni]))
        f.material_index = mat_idx
        f.smooth = False


def add_waterfall_ribbon(bm, p_top, forward_dir, width_top, width_bot, drop_height,
                         arch_out, mat_idx, segs_u=6, segs_v=14, wave_amp=0.18):
    """
    Graceful parabolic cascading sky-waterfall sheet with EXACT UVs for BTB_StylizedWaterfall.shader:
      u in [0..1] across width, v = 1.0 at top spillway lip -> v = 0.0 at bottom cloud plunge!
    """
    uv_l = bm.loops.layers.uv.verify()
    fwd = Vector((forward_dir[0], forward_dir[1], 0.0)).normalized()
    side = Vector((-fwd.y, fwd.x, 0.0)).normalized()
    origin = Vector(p_top)

    grid = []
    for iv in range(segs_v + 1):
        tv = iv / float(segs_v)  # 0 = top spillway, 1 = bottom plunge
        uv_v = 1.0 - tv          # 1.0 at top lip, 0.0 at bottom mist!
        # Parabolic cascade trajectory: leaps outward initially then drops steeply!
        out_dist = arch_out * math.pow(tv, 0.58)
        z_drop = -drop_height * (0.18 * tv + 0.82 * tv * tv)
        w_cur = width_top * (1.0 - tv) + width_bot * tv
        row = []
        for iu in range(segs_u + 1):
            tu = iu / float(segs_u)  # 0..1 across width
            su = (tu - 0.5) * w_cur
            # Subtle graceful bow forward in center + organic vertical ripple
            bow = math.sin(tu * math.pi) * (0.35 + 0.45 * tv) + math.sin(tv * math.pi * 2.5 + tu * math.pi) * wave_amp * tv
            pos = origin + fwd * (out_dist + bow) + side * su + Vector((0.0, 0.0, z_drop))
            row.append((bm.verts.new(pos), tu, uv_v))
        grid.append(row)

    for iv in range(segs_v):
        for iu in range(segs_u):
            v00, u00, vv00 = grid[iv][iu]
            v01, u01, vv01 = grid[iv][iu + 1]
            v11, u11, vv11 = grid[iv + 1][iu + 1]
            v10, u10, vv10 = grid[iv + 1][iu]
            f = bm.faces.new((v00, v10, v11, v01))
            f.material_index = mat_idx
            f.smooth = True
            uvs = [(u00, vv00), (u10, vv10), (u11, vv11), (u01, vv01)]
            for lp, uv in zip(f.loops, uvs):
                lp[uv_l].uv = uv


def add_swept_arch_between(bm, p0, p1, z_spring, arch_h, segs, prof_pts, mat_idx,
                           t_start=0.0, t_end=1.0, cap_ends=True, smooth=True):
    """Sweep a classical arch profile along a vertical semicircular/elliptical arch from p0 to p1."""
    v0 = Vector((p0[0], p0[1], 0.0))
    v1 = Vector((p1[0], p1[1], 0.0))
    diff = v1 - v0
    span = diff.length
    if span < 1e-4:
        return
    tang_xy = diff / span
    side_xy = Vector((-tang_xy.y, tang_xy.x, 0.0))
    mid = (v0 + v1) * 0.5
    rx = span * 0.5

    rings = []
    for i in range(segs + 1):
        t = t_start + (t_end - t_start) * (i / float(segs))
        ang = math.pi * (1.0 - t)  # pi (at p0) -> 0 (at p1)
        ca, sa = math.cos(ang), math.sin(ang)
        c_pt = mid + tang_xy * (ca * rx) + Vector((0.0, 0.0, z_spring + sa * arch_h))
        # Outward normal in arch plane
        nr_x = ca / max(1e-4, rx)
        nr_z = sa / max(1e-4, arch_h)
        nlen = math.hypot(nr_x, nr_z)
        n_rad = tang_xy * (nr_x / nlen) + Vector((0.0, 0.0, nr_z / nlen))
        ring = []
        for dr, ds in prof_pts:
            ring.append(bm.verts.new(c_pt + n_rad * dr + side_xy * ds))
        rings.append(ring)

    np_cnt = len(prof_pts)
    for i in range(segs):
        r0, r1 = rings[i], rings[i + 1]
        for j in range(np_cnt):
            nj = (j + 1) % np_cnt
            f = bm.faces.new((r0[j], r1[j], r1[nj], r0[nj]))
            f.material_index = mat_idx
            f.smooth = smooth
    if cap_ends:
        bm.faces.new(list(reversed(rings[0]))).material_index = mat_idx
        bm.faces.new(rings[-1]).material_index = mat_idx


def add_swept_ring_3d(bm, center, radius, segs, prof_pts, rot_euler=(0.0, 0.0, 0.0),
                      mat_idx=0, smooth=True):
    rot_m = Euler(rot_euler, 'XYZ').to_matrix()
    c_vec = Vector(center)
    rings = []
    for i in range(segs):
        a = (i / float(segs)) * 2.0 * math.pi
        ca, sa = math.cos(a), math.sin(a)
        ring = []
        for dr, dz in prof_pts:
            r = radius + dr
            ring.append(bm.verts.new(c_vec + rot_m @ Vector((ca * r, sa * r, dz))))
        rings.append(ring)
    np_cnt = len(prof_pts)
    for i in range(segs):
        r0, r1 = rings[i], rings[(i + 1) % segs]
        for j in range(np_cnt):
            nj = (j + 1) % np_cnt
            f = bm.faces.new((r0[j], r1[j], r1[nj], r0[nj]))
            f.material_index = mat_idx
            f.smooth = smooth


def add_cypress_spire(bm, cx, cy, z_base, height, radius, mat_idx, segs=7):
    """Stylized Rinascita / Mediterranean tapered flame-cypress silhouette."""
    prof = [
        (radius * 0.25, 0.0),
        (radius * 0.92, height * 0.16),
        (radius * 1.00, height * 0.36),
        (radius * 0.78, height * 0.62),
        (radius * 0.42, height * 0.84),
        (0.04,          height),
    ]
    add_lathe(bm, (cx, cy, z_base), prof, segs=segs, mat_idx=mat_idx, smooth=True)


def add_foliage_puff(bm, center, rx, ry, rz, mat_idx, subdivs=1, seed=0):
    rng = random.Random(seed)
    prev = set(bm.faces)
    ret = bmesh.ops.create_icosphere(bm, subdivisions=subdivs, radius=1.0)
    for v in ret['verts']:
        p = v.co
        bump = 1.0 + 0.12 * math.sin(p.x * 4.0 + seed) + rng.uniform(-0.06, 0.06)
        # Gently flatten bottom slightly for painterly Ghibli canopy pillow feel
        zf = 0.72 if p.z < 0.0 else 1.08
        v.co = Vector((center[0] + p.x * rx * bump, center[1] + p.y * ry * bump, center[2] + p.z * rz * zf * bump))
    for f in bm.faces:
        if f not in prev:
            f.material_index = mat_idx
            f.smooth = True


def add_faceted_crystal(bm, center, rx, ry, h_bot, h_top, sides=6, mat_idx=3, rot_euler=(0.0, 0.0, 0.0)):
    rot_m = Euler(rot_euler, 'XYZ').to_matrix()
    c_vec = Vector(center)
    xf = lambda pt: c_vec + rot_m @ Vector(pt)
    v_bot = bm.verts.new(xf((0.0, 0.0, -h_bot)))
    v_top = bm.verts.new(xf((0.0, 0.0,  h_top)))
    r_lo, r_hi = [], []
    for i in range(sides):
        a = (i / float(sides)) * 2.0 * math.pi
        ca, sa = math.cos(a), math.sin(a)
        r_lo.append(bm.verts.new(xf((ca * rx * 0.90, sa * ry * 0.90, -h_bot * 0.25))))
        r_hi.append(bm.verts.new(xf((ca * rx,        sa * ry,         h_top * 0.25))))
    for i in range(sides):
        ni = (i + 1) % sides
        for verts in ((v_bot, r_lo[ni], r_lo[i]), (r_lo[i], r_lo[ni], r_hi[ni], r_hi[i]), (r_hi[i], r_hi[ni], v_top)):
            f = bm.faces.new(verts)
            f.material_index = mat_idx
            f.smooth = False


def add_tapered_spike(bm, base_pt, tip_pt, base_w, mat_idx):
    p0, p1 = Vector(base_pt), Vector(tip_pt)
    d = p1 - p0
    L = d.length
    if L < 1e-4:
        return
    fwd = d / L
    up = Vector((0, 0, 1)) if abs(fwd.z) < 0.92 else Vector((1, 0, 0))
    s1 = fwd.cross(up).normalized()
    s2 = fwd.cross(s1).normalized()
    c_mid = p0 + fwd * (L * 0.22)
    r0 = [bm.verts.new(p0 - s1 * base_w * 0.45), bm.verts.new(p0 + s2 * base_w * 0.35),
          bm.verts.new(p0 + s1 * base_w * 0.45), bm.verts.new(p0 - s2 * base_w * 0.35)]
    r1 = [bm.verts.new(c_mid - s1 * base_w * 0.55), bm.verts.new(c_mid + s2 * base_w * 0.42),
          bm.verts.new(c_mid + s1 * base_w * 0.55), bm.verts.new(c_mid - s2 * base_w * 0.42)]
    vt = bm.verts.new(p1)
    bm.faces.new(list(reversed(r0))).material_index = mat_idx
    for j in range(4):
        nj = (j + 1) % 4
        bm.faces.new((r0[j], r0[nj], r1[nj], r1[j])).material_index = mat_idx
        bm.faces.new((r1[j], r1[nj], vt)).material_index = mat_idx


# ==============================================================================
# 1. DISTANTLANDMARK_TEMPLEACROPOLIS.FBX (~3.5k-4.5k tris)
# ==============================================================================
def build_temple_acropolis():
    clear_scene()
    mats = ["Mat_Distant_Cliff", "Mat_Distant_Marble", "Mat_Distant_Gold", "Mat_Distant_Foliage", "Mat_SkyWaterfall"]
    m_cliff, m_marble, m_gold, m_fol, m_wf = 0, 1, 2, 3, 4
    bm = bmesh.new()

    # 1) Multi-tiered asymmetric stratified cliff plateau
    add_stratified_cliff(bm,  1.2, -1.0, z_top=4.2, z_tip=-26.5, rx=13.5, ry=10.2, mat_idx=m_cliff, segs=16, seed=101, jag=0.22, tilt=(1.4, -0.8))
    add_stratified_cliff(bm, -5.8,  5.8, z_top=0.0, z_tip=-19.0, rx=9.4,  ry=7.2,  mat_idx=m_cliff, segs=14, seed=107, jag=0.20, tilt=(-1.2, 1.0))
    add_stratified_cliff(bm,  9.8, -1.8, z_top=1.8, z_tip=-16.5, rx=6.6,  ry=5.8,  mat_idx=m_cliff, segs=12, seed=113, jag=0.22, tilt=(1.6, 0.2))
    # Carved marble retaining terrace cornice on upper acropolis bluff
    add_lathe(bm, (1.2, -1.0, 3.6), [(8.2, 0.0), (8.6, 0.55), (8.8, 0.72), (8.2, 0.72)], segs=16, mat_idx=m_marble, smooth=False)
    add_lathe(bm, (1.2, -1.0, 4.28), [(8.75, 0.0), (8.92, 0.08), (8.75, 0.16)], segs=16, mat_idx=m_gold, cap_ends=False)

    # 2) Two orbiting satellite rock crags linked by slender broken classical arch-spurs!
    add_stratified_cliff(bm, -19.5, 4.2, z_top=5.8, z_tip=-9.5,  rx=4.4, ry=3.8, mat_idx=m_cliff, segs=10, seed=127, jag=0.25, strata_rings=4)
    add_stratified_cliff(bm,  18.8, 5.5, z_top=0.6, z_tip=-12.5, rx=4.2, ry=3.5, mat_idx=m_cliff, segs=10, seed=131, jag=0.25, strata_rings=4)
    # Slender broken arch-spur West (springs from acropolis toward West satellite, fractured mid-span!)
    arch_p = [(-0.42, -0.45), (0.45, -0.45), (0.45, 0.45), (-0.42, 0.45)]
    gold_p = [(0.42, -0.48), (0.56, -0.48), (0.56, 0.48), (0.42, 0.48)]
    add_swept_arch_between(bm, (-9.8, 1.4), (-17.2, 3.8), z_spring=2.8, arch_h=4.2, segs=6, prof_pts=arch_p, mat_idx=m_marble, t_start=0.0, t_end=0.58)
    add_swept_arch_between(bm, (-9.8, 1.4), (-17.2, 3.8), z_spring=2.8, arch_h=4.2, segs=5, prof_pts=gold_p, mat_idx=m_gold,   t_start=0.0, t_end=0.56)
    add_swept_arch_between(bm, (-9.8, 1.4), (-17.2, 3.8), z_spring=2.8, arch_h=4.2, segs=3, prof_pts=arch_p, mat_idx=m_marble, t_start=0.78, t_end=1.0)
    # Slender broken arch-spur East
    add_swept_arch_between(bm, (11.5, 1.2), (17.6, 5.0), z_spring=0.4, arch_h=3.6, segs=6, prof_pts=arch_p, mat_idx=m_marble, t_start=0.0, t_end=0.64)
    add_swept_arch_between(bm, (11.5, 1.2), (17.6, 5.0), z_spring=0.4, arch_h=3.6, segs=3, prof_pts=arch_p, mat_idx=m_marble, t_start=0.82, t_end=1.0)

    # 3) Hero Domed Classical Marble Tholos Sanctuary (cx=1.4, cy=-1.0, z=4.35..21.5m)
    tcx, tcy, tz0 = 1.4, -1.0, 4.35
    # 2-step circular marble stylobate + gold rim
    add_lathe(bm, (tcx, tcy, tz0), [(5.8, 0.0), (5.8, 0.42), (5.2, 0.45), (5.2, 0.85)], segs=16, mat_idx=m_marble, smooth=True)
    add_lathe(bm, (tcx, tcy, tz0 + 0.82), [(5.15, 0.0), (5.30, 0.06), (5.15, 0.12)], segs=16, mat_idx=m_gold, cap_ends=False)
    # Inner sanctuary cella drum (gives rich temple silhouette & shadowed colonnade depth!)
    add_lathe(bm, (tcx, tcy, tz0 + 0.85), [(2.65, 0.0), (2.55, 5.8)], segs=12, mat_idx=m_marble, smooth=True)

    # 8 Fluted Classical Marble Columns (R=4.45m, H=5.85m!)
    col_r = 4.45
    col_z0 = tz0 + 0.85
    col_h = 5.85
    for i in range(8):
        a = (i / 8.0) * 2.0 * math.pi + math.pi / 8.0
        px, py = tcx + math.cos(a) * col_r, tcy + math.sin(a) * col_r
        add_lathe(bm, (px, py, col_z0), [(0.52, 0.0), (0.50, 0.35), (0.38, 0.55)], segs=6, mat_idx=m_marble, smooth=False)
        add_lathe(bm, (px, py, col_z0 + 0.52), [(0.36, 0.0), (0.31, col_h - 1.05)], segs=8, mat_idx=m_marble, flute_count=4, flute_depth=0.022, smooth=True)
        add_lathe(bm, (px, py, col_z0 + col_h - 0.56), [(0.33, 0.0), (0.48, 0.28), (0.54, 0.48)], segs=8, mat_idx=m_marble, smooth=True)
        add_box(bm, (px, py, col_z0 + col_h - 0.04), (0.98, 0.98, 0.14), mat_idx=m_gold, rot_euler=(0, 0, a))

    # Circular Classical Entablature Ring + Gold Frieze Cornice
    ent_z = col_z0 + col_h
    add_lathe(bm, (tcx, tcy, ent_z), [(4.15, 0.0), (4.85, 0.0), (4.95, 0.65), (5.25, 0.95), (5.25, 1.25), (4.10, 1.25)], segs=16, mat_idx=m_marble, cap_ends=False, close_loop=True)
    add_lathe(bm, (tcx, tcy, ent_z + 0.92), [(5.15, 0.0), (5.35, 0.06), (5.35, 0.22), (5.15, 0.24)], segs=16, mat_idx=m_gold, cap_ends=False, close_loop=True)

    # Ribbed Antique-Gold Cupola Dome + Sunburst Finial Spire!
    dome_z0 = ent_z + 1.22
    dome_h = 4.65
    dome_prof = []
    for k in range(7):
        t = k / 6.0
        r = 0.55 + (4.55 - 0.55) * (math.cos(t * math.pi * 0.5) ** 0.85)
        z = dome_h * (math.sin(t * math.pi * 0.5) ** 0.90)
        dome_prof.append((r, z))
    add_lathe(bm, (tcx, tcy, dome_z0), dome_prof, segs=16, mat_idx=m_gold, cap_ends=True, smooth=True)

    # 8 Sculpted Raised Dome Ribs (clean arched ribs hugging dome silhouette)
    for i in range(8):
        a = (i / 8.0) * 2.0 * math.pi
        ca, sa = math.cos(a), math.sin(a)
        for k in range(3):
            t0, t1 = k / 3.0, (k + 1) / 3.0
            r0 = 0.58 + 4.05 * (math.cos(t0 * math.pi * 0.5) ** 0.85)
            r1 = 0.58 + 4.05 * (math.cos(t1 * math.pi * 0.5) ** 0.85)
            z0 = dome_z0 + dome_h * (math.sin(t0 * math.pi * 0.5) ** 0.90)
            z1 = dome_z0 + dome_h * (math.sin(t1 * math.pi * 0.5) ** 0.90)
            rm = 0.5 * (r0 + r1) + 0.08
            zm = 0.5 * (z0 + z1) + 0.04
            seg_l = math.hypot(r1 - r0, z1 - z0) + 0.08
            pitch = math.atan2(r1 - r0, z1 - z0)
            add_box(bm, (tcx + ca * rm, tcy + sa * rm, zm), (0.20, 0.22, seg_l), mat_idx=m_gold, rot_euler=(0.0, pitch, a))

    # Lantern Cupola & Sunburst Spire peaking at Z ~ 21.6m!
    sp_z = dome_z0 + dome_h
    add_lathe(bm, (tcx, tcy, sp_z - 0.1), [(1.05, 0.0), (0.85, 0.45), (0.55, 1.05), (0.18, 1.55)], segs=10, mat_idx=m_gold)
    add_tapered_spike(bm, (tcx, tcy, sp_z + 1.35), (tcx, tcy, sp_z + 4.65), 0.42, mat_idx=m_gold)
    add_swept_ring_3d(bm, (tcx, tcy, sp_z + 2.35), 0.92, segs=12,
                      prof_pts=[(-0.08, -0.06), (0.08, -0.06), (0.08, 0.06), (-0.08, 0.06)],
                      rot_euler=(math.radians(90), 0.0, math.radians(15)), mat_idx=m_gold)

    # 4) Wing Colonnades (West Forecourt Portico + East Ruined Wing!)
    # West Forecourt 4-column arched colonnade at Z=0.0
    w_cols = [(-10.2, 3.8), (-8.2, 6.2), (-5.6, 7.6), (-2.6, 8.2)]
    for cx, cy in w_cols:
        add_lathe(bm, (cx, cy, 0.0), [(0.36, 0.0), (0.30, 3.6), (0.44, 4.0)], segs=6, mat_idx=m_marble)
    for k in range(len(w_cols) - 1):
        add_swept_arch_between(bm, w_cols[k], w_cols[k + 1], z_spring=3.8, arch_h=1.15, segs=6,
                               prof_pts=[(-0.24, -0.28), (0.28, -0.28), (0.28, 0.28), (-0.24, 0.28)], mat_idx=m_marble)
    # East Wing 3-column colonnade at Z=1.8
    e_cols = [(7.8, -4.6), (10.2, -3.2), (11.8, -0.8)]
    for cx, cy in e_cols:
        add_lathe(bm, (cx, cy, 1.8), [(0.34, 0.0), (0.28, 3.5), (0.42, 3.9)], segs=6, mat_idx=m_marble)
    add_swept_arch_between(bm, e_cols[0], e_cols[1], z_spring=5.5, arch_h=1.10, segs=6,
                           prof_pts=[(-0.24, -0.26), (0.26, -0.26), (0.26, 0.26), (-0.24, 0.26)], mat_idx=m_marble)
    # Tiny shrine monument on West Satellite Crag
    add_lathe(bm, (-19.5, 4.2, 5.8), [(1.4, 0.0), (1.1, 0.4), (0.45, 0.5), (0.32, 4.2)], segs=6, mat_idx=m_marble)
    add_tapered_spike(bm, (-19.5, 4.2, 9.9), (-19.5, 4.2, 11.8), 0.36, mat_idx=m_gold)

    # 5) Cypress Spires & Sculpted Blossom/Foliage Crowns
    cypress_specs = [
        (-8.6, -2.5, 4.1, 8.2, 1.05), (-6.8, -4.2, 4.1, 6.8, 0.90),
        ( 7.6,  3.2, 4.0, 7.6, 0.98), ( 9.2,  1.8, 2.2, 6.4, 0.88),
        (-11.4, 5.2, 0.0, 7.2, 0.95), (-9.6,  7.4, 0.0, 5.8, 0.82),
        (12.2, -3.4, 1.7, 6.6, 0.90), (-18.2, 5.2, 5.6, 5.2, 0.78),
        (18.0,  6.2, 0.5, 5.4, 0.80),
    ]
    for cx, cy, zb, h, r in cypress_specs:
        add_cypress_spire(bm, cx, cy, zb, h, r, mat_idx=m_fol, segs=6)

    puff_specs = [
        (-4.5, -5.8, 5.4, 3.2, 2.8, 2.2, 11),
        ( 6.8, -5.4, 5.2, 2.8, 2.5, 2.0, 17),
        (-8.8,  2.2, 2.2, 2.6, 2.4, 1.9, 23),
        (11.6,  0.8, 3.2, 2.4, 2.2, 1.8, 29),
    ]
    for cx, cy, cz, rx, ry, rz, sd in puff_specs:
        add_foliage_puff(bm, (cx, cy, cz), rx, ry, rz, mat_idx=m_fol, subdivs=1, seed=sd)

    # 6) Front Cascading Sky-Waterfall Ribbon (spilling off forecourt terrace!)
    # Marble spillway cradle lip
    add_box(bm, (-3.6, 11.4, -0.15), (3.4, 1.6, 0.55), mat_idx=m_marble)
    add_box(bm, (-5.2, 11.5,  0.30), (0.45, 1.8, 0.85), mat_idx=m_marble)
    add_box(bm, (-2.0, 11.5,  0.30), (0.45, 1.8, 0.85), mat_idx=m_marble)
    add_waterfall_ribbon(
        bm, p_top=(-3.6, 11.9, 0.08), forward_dir=(0.08, 1.0),
        width_top=2.7, width_bot=3.8, drop_height=28.5, arch_out=3.4,
        mat_idx=m_wf, segs_u=5, segs_v=10
    )

    obj = finalize_mesh("DistantLandmark_TempleAcropolis", bm, mats, uv_scale=0.12, skip_uv_mats={m_wf})
    return export_fbx([obj], os.path.join(ENV_DIR, "DistantLandmark_TempleAcropolis.fbx"))


# ==============================================================================
# 2. DISTANTLANDMARK_AQUEDUCTSANCTUARY.FBX (~3k-4k tris)
# ==============================================================================
def build_aqueduct_sanctuary():
    clear_scene()
    mats = ["Mat_Distant_Cliff", "Mat_Distant_Marble", "Mat_Distant_Gold", "Mat_Distant_Foliage", "Mat_SkyWaterfall"]
    m_cliff, m_marble, m_gold, m_fol, m_wf = 0, 1, 2, 3, 4
    bm = bmesh.new()

    # 1) Twin-Crag Floating Mountain with Dramatic Chasm!
    # West Crag (taller sanctuary water-source crag)
    add_stratified_cliff(bm, -17.5, 0.0, z_top=4.6, z_tip=-25.5, rx=10.2, ry=9.2, mat_idx=m_cliff, segs=16, seed=201, jag=0.22, tilt=(-1.4, 0.4))
    add_stratified_cliff(bm, -13.0, 5.2, z_top=1.2, z_tip=-16.0, rx=5.5,  ry=4.8, mat_idx=m_cliff, segs=12, seed=209, jag=0.20, strata_rings=4)
    # East Crag (stepped terraced cliff)
    add_stratified_cliff(bm,  17.2, 0.4, z_top=3.8, z_tip=-22.0, rx=9.6,  ry=8.6, mat_idx=m_cliff, segs=16, seed=217, jag=0.22, tilt=(1.2, -0.5))
    add_stratified_cliff(bm,  12.6, -4.6, z_top=0.8, z_tip=-14.5, rx=5.2, ry=4.4, mat_idx=m_cliff, segs=12, seed=223, jag=0.20, strata_rings=4)
    # Small suspended chasm fragment below broken aqueduct center
    add_stratified_cliff(bm,  0.4, -1.8, z_top=-9.5, z_tip=-18.0, rx=3.2, ry=2.6, mat_idx=m_cliff, segs=8, seed=229, jag=0.26, strata_rings=4)

    # 2) 5-Bay Classical Marble Sky-Aqueduct Spanning X = -15.0 .. +15.0 (Poetic Ruined Center Break!)
    pier_xs = [-15.0, -9.0, -3.0, 3.0, 9.0, 15.0]
    z_deck = 7.4
    for idx, px in enumerate(pier_xs):
        # Outer piers root into crags; inner 2 chasm piers taper into dramatic cliff-spurs underneath!
        if idx in (0, 5):
            z_base = 2.6
        elif idx in (1, 4):
            z_base = -2.2
            add_stratified_cliff(bm, px, 0.0, z_top=-1.8, z_tip=-10.5, rx=2.6, ry=2.4, mat_idx=m_cliff, segs=10, seed=240 + idx, jag=0.22, strata_rings=4)
        else:
            z_base = -4.2
            add_stratified_cliff(bm, px, 0.0, z_top=-3.8, z_tip=-13.8, rx=2.4, ry=2.2, mat_idx=m_cliff, segs=10, seed=250 + idx, jag=0.24, strata_rings=4)

        h_pier = z_deck - z_base
        # Battered classical marble pier shaft + mid-tier gold cornice belt + springer capital
        add_box(bm, (px, 0.0, z_base + h_pier * 0.5), (1.45, 2.35, h_pier), mat_idx=m_marble)
        add_box(bm, (px, 0.0, 3.45), (1.72, 2.62, 0.34), mat_idx=m_marble)
        add_box(bm, (px, 0.0, 3.68), (1.78, 2.68, 0.14), mat_idx=m_gold)
        add_box(bm, (px, 0.0, z_deck - 0.12), (1.68, 2.66, 0.28), mat_idx=m_marble)

    arch_prof = [(-0.44, -0.95), (0.44, -0.95), (0.44, 0.95), (-0.44, 0.95)]
    gold_prof = [(0.42, -1.00), (0.56, -1.00), (0.56, 1.00), (0.42, 1.00)]
    low_prof  = [(-0.32, -0.78), (0.32, -0.78), (0.32, 0.78), (-0.32, 0.78)]

    for bay in range(5):
        x0, x1 = pier_xs[bay], pier_xs[bay + 1]
        if bay != 2:
            # Intact upper grand aqueduct arch + lower bracing arch + solid marble water channel & gold cornice!
            add_swept_arch_between(bm, (x0, 0.0), (x1, 0.0), z_spring=3.65, arch_h=2.75, segs=8, prof_pts=arch_prof, mat_idx=m_marble, cap_ends=False)
            add_swept_arch_between(bm, (x0, 0.0), (x1, 0.0), z_spring=3.65, arch_h=2.75, segs=8, prof_pts=gold_prof, mat_idx=m_gold, cap_ends=False)
            if bay in (1, 3):
                add_swept_arch_between(bm, (x0, 0.0), (x1, 0.0), z_spring=-0.6, arch_h=2.45, segs=7, prof_pts=low_prof, mat_idx=m_marble, cap_ends=False)
            # Spandrel wall + water conduit channel deck + twin parapet walls + antique-gold side cornice
            xm = 0.5 * (x0 + x1)
            add_box(bm, (xm, 0.0, 6.72), (6.05, 1.98, 0.86), mat_idx=m_marble)
            add_box(bm, (xm, -0.96, 7.55), (6.05, 0.34, 0.85), mat_idx=m_marble)
            add_box(bm, (xm,  0.96, 7.55), (6.05, 0.34, 0.85), mat_idx=m_marble)
            add_box(bm, (xm, -1.16, 7.12), (6.08, 0.14, 0.18), mat_idx=m_gold)
            add_box(bm, (xm,  1.16, 7.12), (6.08, 0.14, 0.18), mat_idx=m_gold)
        else:
            # BAY 3 (CENTER): POETIC RUINED BREAK!
            # West broken arch stub (t: 0.0 -> 0.36) + fractured cantilevered conduit channel
            add_swept_arch_between(bm, (x0, 0.0), (x1, 0.0), z_spring=3.65, arch_h=2.75, segs=6, prof_pts=arch_prof, mat_idx=m_marble, t_start=0.0, t_end=0.35)
            add_swept_arch_between(bm, (x0, 0.0), (x1, 0.0), z_spring=3.65, arch_h=2.75, segs=6, prof_pts=gold_prof, mat_idx=m_gold,   t_start=0.0, t_end=0.34)
            add_box(bm, (-2.10, 0.0, 6.70), (2.05, 1.96, 0.82), mat_idx=m_marble, rot_euler=(0.0, math.radians(3.5), 0.0))
            add_box(bm, (-2.25, -0.95, 7.45), (1.75, 0.32, 0.72), mat_idx=m_marble)
            add_box(bm, (-2.05,  0.95, 7.45), (2.15, 0.32, 0.78), mat_idx=m_marble)

            # East broken arch stub (t: 0.68 -> 1.0) + fractured cantilevered conduit channel
            add_swept_arch_between(bm, (x0, 0.0), (x1, 0.0), z_spring=3.65, arch_h=2.75, segs=6, prof_pts=arch_prof, mat_idx=m_marble, t_start=0.67, t_end=1.0)
            add_swept_arch_between(bm, (x0, 0.0), (x1, 0.0), z_spring=3.65, arch_h=2.75, segs=6, prof_pts=gold_prof, mat_idx=m_gold,   t_start=0.68, t_end=1.0)
            add_box(bm, (2.15, 0.0, 6.72), (1.90, 1.96, 0.82), mat_idx=m_marble, rot_euler=(0.0, math.radians(-3.0), 0.0))
            add_box(bm, (2.25, -0.95, 7.46), (1.85, 0.32, 0.76), mat_idx=m_marble)
            add_box(bm, (2.35,  0.95, 7.44), (1.60, 0.32, 0.68), mat_idx=m_marble)

            # Fallen canted keystone block caught below on West stub lip
            add_box(bm, (-1.05, 0.35, 6.38), (0.65, 0.78, 0.52), mat_idx=m_gold, rot_euler=(0.22, 0.45, 0.18))

    # 3) West Crag Water-Temple Cistern Sanctuary & East Crag Ruined Gate
    # West classical 4-column pedimented temple housing the aqueduct springhead
    wx, wy, wz = -18.5, 0.0, 4.6
    add_box(bm, (wx, wy, wz + 0.55), (6.4, 5.8, 1.1), mat_idx=m_marble)
    for dx in (-2.4, 2.4):
        for dy in (-2.1, 2.1):
            add_lathe(bm, (wx + dx, wy + dy, wz + 1.1), [(0.40, 0.0), (0.33, 4.4), (0.48, 4.8)], segs=10, mat_idx=m_marble)
    add_box(bm, (wx, wy, wz + 6.2), (6.6, 6.0, 0.75), mat_idx=m_marble)
    add_box(bm, (wx, wy, wz + 6.62), (6.8, 6.2, 0.16), mat_idx=m_gold)
    # Stepped pyramidal classical sanctuary roof + golden finial
    add_lathe(bm, (wx, wy, wz + 6.70), [(4.4, 0.0), (2.4, 1.6), (0.25, 3.0)], segs=4, mat_idx=m_marble, angle_offset=math.pi / 4.0, smooth=False)
    add_tapered_spike(bm, (wx, wy, wz + 9.6), (wx, wy, wz + 12.2), 0.34, mat_idx=m_gold)

    # East crag twin sanctuary obelisk gate-piers welcoming the aqueduct
    for dy in (-2.4, 2.4):
        add_lathe(bm, (18.2, dy, 3.8), [(0.65, 0.0), (0.50, 5.2), (0.72, 5.6)], segs=8, mat_idx=m_marble)
        add_tapered_spike(bm, (18.2, dy, 9.4), (18.2, dy, 11.2), 0.36, mat_idx=m_gold)
    add_swept_arch_between(bm, (18.2, -2.4), (18.2, 2.4), z_spring=8.8, arch_h=2.0, segs=10,
                           prof_pts=[(-0.30, -0.35), (0.30, -0.35), (0.30, 0.35), (-0.30, 0.35)], mat_idx=m_marble)

    # 4) Twin Shimmering Waterfalls Spilling from the Broken Center Aqueduct Span!
    # West broken channel cascade (spilling slightly East + Forward toward chasm!)
    add_waterfall_ribbon(
        bm, p_top=(-1.12, 0.0, 7.05), forward_dir=(0.94, 0.34),
        width_top=1.32, width_bot=2.45, drop_height=32.5, arch_out=2.6,
        mat_idx=m_wf, segs_u=5, segs_v=14
    )
    # East broken channel cascade (spilling slightly West + Forward!)
    add_waterfall_ribbon(
        bm, p_top=(1.22, 0.0, 7.05), forward_dir=(-0.92, 0.38),
        width_top=1.24, width_bot=2.30, drop_height=31.0, arch_out=2.4,
        mat_idx=m_wf, segs_u=5, segs_v=14
    )

    # 5) Cypress Spires & Lush Terraced Foliage Crowns
    for cx, cy, zb, h, r in [
        (-22.2, -3.2, 4.5, 8.0, 1.02), (-21.0,  3.8, 4.4, 7.2, 0.94),
        (-14.6,  5.6, 1.1, 6.8, 0.90), (-12.4, -4.6, 4.2, 6.2, 0.86),
        ( 15.2,  4.8, 3.6, 7.8, 0.98), ( 20.6,  2.6, 3.7, 8.6, 1.05),
        ( 19.8, -3.6, 3.6, 7.0, 0.92), ( 13.4, -5.2, 0.8, 6.4, 0.85),
        ( 22.0, -0.8, 3.6, 6.0, 0.82), (-16.2, -6.2, 4.1, 5.8, 0.80),
    ]:
        add_cypress_spire(bm, cx, cy, zb, h, r, mat_idx=m_fol, segs=6)

    for cx, cy, cz, rx, ry, rz, sd in [
        (-16.5,  5.2, 4.8, 2.8, 2.5, 2.0, 41),
        ( 16.4, -4.2, 4.2, 2.6, 2.4, 1.9, 47),
        ( 21.4,  4.0, 4.4, 2.3, 2.1, 1.7, 53),
    ]:
        add_foliage_puff(bm, (cx, cy, cz), rx, ry, rz, mat_idx=m_fol, subdivs=1, seed=sd)

    obj = finalize_mesh("DistantLandmark_AqueductSanctuary", bm, mats, uv_scale=0.12, skip_uv_mats={m_wf})
    return export_fbx([obj], os.path.join(ENV_DIR, "DistantLandmark_AqueductSanctuary.fbx"))


# ==============================================================================
# 3. DISTANTLANDMARK_ASTRALMONOLITH.FBX (~2.5k-3.5k tris, 36m TALL OBELISK!)
# ==============================================================================
def build_astral_monolith():
    clear_scene()
    mats = ["Mat_Distant_Cliff", "Mat_Distant_Marble", "Mat_Distant_Gold", "Mat_Sanctuary_Crystal"]
    m_cliff, m_marble, m_gold, m_crys = 0, 1, 2, 3
    bm = bmesh.new()

    # 1) Angular Faceted Floating Cliff Cluster (Z = 0.0 -> -22.5m)
    add_stratified_cliff(bm, 0.0, 0.0, z_top=0.0, z_tip=-22.5, rx=11.4, ry=10.6, mat_idx=m_cliff, segs=12, seed=301, jag=0.28)
    add_stratified_cliff(bm, -7.2,  4.4, z_top=-1.4, z_tip=-14.5, rx=4.6, ry=4.0, mat_idx=m_cliff, segs=8, seed=307, jag=0.25, strata_rings=4)
    add_stratified_cliff(bm,  7.6, -3.8, z_top=-0.8, z_tip=-15.8, rx=4.8, ry=4.2, mat_idx=m_cliff, segs=8, seed=313, jag=0.25, strata_rings=4)

    # 2) Monumental Stepped Octagonal Marble Plinth & 4 Buttress Pylons (Z = 0.0..4.2m)
    add_lathe(bm, (0, 0, 0.0), [
        (6.4, 0.0), (6.4, 0.9), (5.4, 1.1), (5.4, 2.2), (4.4, 2.5), (4.2, 3.8)
    ], segs=8, mat_idx=m_marble, smooth=False, angle_offset=math.pi / 8.0)
    for zg, rg in [(1.02, 5.95), (2.35, 4.95), (3.80, 4.35)]:
        add_lathe(bm, (0, 0, zg), [(rg - 0.14, 0.0), (rg + 0.14, 0.0), (rg + 0.16, 0.24), (rg - 0.14, 0.24)],
                  segs=8, mat_idx=m_gold, cap_ends=False, close_loop=True, smooth=False, angle_offset=math.pi / 8.0)

    for k in range(4):
        a = math.radians(45 + k * 90)
        ca, sa = math.cos(a), math.sin(a)
        add_box(bm, (ca * 4.9, sa * 4.9, 2.6), (1.8, 1.2, 4.4), mat_idx=m_marble, rot_euler=(0, math.radians(-12), a))
        add_box(bm, (ca * 5.2, sa * 5.2, 4.9), (1.2, 1.3, 0.28), mat_idx=m_gold, rot_euler=(0, 0, a))

    # 3) 36m Tall Split Marble-and-Crystal Celestial Obelisk (Z = 3.6 -> 36.0m!)
    def add_split_obelisk_blade(side_sign, top_z):
        """Tapered beveled split marble monolith half with dramatic diagonal inner cleft."""
        stations = [
            (3.6,  0.65, 2.55, 1.65),
            (11.0, 0.72, 2.30, 1.48),
            (20.0, 0.68, 1.92, 1.22),
            (28.5, 0.55, 1.42, 0.88),
            (top_z - 2.6, 0.34, 0.92, 0.56),
            (top_z,       0.20, 0.26, 0.12),
        ]
        rings = []
        for z, x_in, x_out, hy in stations:
            xi = side_sign * x_in
            xo = side_sign * x_out
            xm = side_sign * (x_in + (x_out - x_in) * 0.78)
            pts = [
                (xi, -hy * 0.78, z),
                (xm, -hy,        z),
                (xo, -hy * 0.52, z),
                (xo,  hy * 0.52, z),
                (xm,  hy,        z),
                (xi,  hy * 0.78, z),
            ]
            if side_sign < 0:
                pts.reverse()
            rings.append([bm.verts.new(p) for p in pts])
        n_p = 6
        for k in range(len(rings) - 1):
            r0, r1 = rings[k], rings[k + 1]
            for j in range(n_p):
                nj = (j + 1) % n_p
                f = bm.faces.new((r0[j], r0[nj], r1[nj], r1[j]))
                f.material_index = m_marble
                f.smooth = False
        bm.faces.new(list(reversed(rings[0]))).material_index = m_marble
        bm.faces.new(rings[-1]).material_index = m_marble

        # Antique-gold structural chevron clasps & inlaid vertical edge ribs
        for zc, w_c in [(9.5, 2.38), (17.5, 2.02), (25.5, 1.56), (31.0, 1.12)]:
            if zc < top_z - 2.0:
                add_box(bm, (side_sign * (w_c * 0.68), 0.0, zc), (w_c * 0.72, 2.65 * (w_c / 2.4), 0.42), mat_idx=m_gold)

    add_split_obelisk_blade(-1.0, top_z=36.0)
    add_split_obelisk_blade( 1.0, top_z=34.2)

    # 4) Glowing Cyan Meridian Core Crystal suspended inside the split cleft + Zenith Crown Crystal!
    add_faceted_crystal(bm, (0.0, 0.0, 18.0), rx=0.72, ry=0.68, h_bot=11.5, h_top=12.5, sides=6, mat_idx=m_crys)
    add_faceted_crystal(bm, (0.0, 0.0, 35.6), rx=0.82, ry=0.82, h_bot=1.8,  h_top=2.4,  sides=6, mat_idx=m_crys)
    # Floating antique-gold zenith halo above the split tip
    add_swept_ring_3d(bm, (0.0, 0.0, 35.6), 1.65, segs=24,
                      prof_pts=[(-0.14, 0.0), (0.0, -0.10), (0.14, 0.0), (0.0, 0.10)],
                      rot_euler=(math.radians(78), math.radians(18), 0.0), mat_idx=m_gold)

    # 5) Two Monumental Tilted Antique-Gold Armillary Rings Encircling the Obelisk!
    # Outer monumental ring (R=11.2m) + 8 radial celestial pointer spikes!
    rot_out = (math.radians(28), math.radians(-22), math.radians(10))
    piv_out = Vector((0.0, 0.0, 17.8))
    add_swept_ring_3d(bm, piv_out, 11.2, segs=40,
                      prof_pts=[(-0.48, 0.0), (0.0, -0.32), (0.48, 0.0), (0.0, 0.32)],
                      rot_euler=rot_out, mat_idx=m_gold)
    rm_out = Euler(rot_out, 'XYZ').to_matrix()
    for i in range(8):
        a = (i / 8.0) * 2.0 * math.pi
        dv = rm_out @ Vector((math.cos(a), math.sin(a), 0.0))
        b_pt = piv_out + dv * 11.4
        sp_len = 2.6 if (i % 2 == 0) else 1.4
        add_tapered_spike(bm, b_pt, b_pt + dv * sp_len, 0.56 if (i % 2 == 0) else 0.36, mat_idx=m_gold)

    # Inner counter-tilted armillary ring (R=7.8m) + 4 glowing cyan meridian nodes!
    rot_in = (math.radians(-35), math.radians(32), math.radians(-16))
    piv_in = Vector((0.0, 0.0, 18.6))
    add_swept_ring_3d(bm, piv_in, 7.8, segs=32,
                      prof_pts=[(-0.34, 0.0), (0.0, -0.24), (0.34, 0.0), (0.0, 0.24)],
                      rot_euler=rot_in, mat_idx=m_gold)
    rm_in = Euler(rot_in, 'XYZ').to_matrix()
    for i in range(4):
        a = (i / 4.0) * 2.0 * math.pi + math.pi / 4.0
        n_pt = piv_in + rm_in @ Vector((math.cos(a) * 7.8, math.sin(a) * 7.8, 0.0))
        add_faceted_crystal(bm, n_pt, 0.55, 0.55, 0.95, 0.95, sides=6, mat_idx=m_crys)

    # 6) 3 Floating Satellite Rock-and-Crystal Shards Orbiting the Monolith!
    satellites = [
        ((-14.2,  5.5, 11.5), 2.8, 2.4, 7.8, (0.14, -0.18, 0.2), 341),
        (( 15.0, -4.8, 21.5), 2.5, 2.2, 7.2, (-0.12, 0.20, -0.3), 349),
        ((  6.2, 13.8,  5.8), 3.1, 2.5, 8.4, (0.18,  0.10, 0.5), 353),
    ]
    for (sx, sy, sz), rx, ry, depth, rot_c, sd in satellites:
        add_stratified_cliff(bm, sx, sy, z_top=sz, z_tip=sz - depth, rx=rx, ry=ry, mat_idx=m_cliff, segs=8, seed=sd, jag=0.28, strata_rings=4)
        add_faceted_crystal(bm, (sx, sy, sz + 1.8), rx * 0.45, ry * 0.45, 2.0, 3.6, sides=6, mat_idx=m_crys, rot_euler=rot_c)
        add_swept_ring_3d(bm, (sx, sy, sz + 0.6), rx * 1.15, segs=16,
                          prof_pts=[(-0.12, -0.08), (0.12, -0.08), (0.12, 0.08), (-0.12, 0.08)],
                          rot_euler=(rot_c[0] + 0.4, rot_c[1], 0.0), mat_idx=m_gold)

    obj = finalize_mesh("DistantLandmark_AstralMonolith", bm, mats, uv_scale=0.10)
    return export_fbx([obj], os.path.join(ENV_DIR, "DistantLandmark_AstralMonolith.fbx"))


# ==============================================================================
# 4. DISTANTLANDMARK_BLOSSOMBELVEDERE.FBX (~2.8k-3.8k tris)
# ==============================================================================
def build_blossom_belvedere():
    clear_scene()
    mats = ["Mat_Distant_Cliff", "Mat_Distant_Marble", "Mat_Distant_Gold", "Mat_Distant_Sakura", "Mat_SkyWaterfall"]
    m_cliff, m_marble, m_gold, m_sakura, m_wf = 0, 1, 2, 3, 4
    bm = bmesh.new()

    # 1) Organic Stepped Mossy Garden Crag (3 poetic cascading ledges!)
    add_stratified_cliff(bm, -2.5, -1.5, z_top=3.4, z_tip=-20.5, rx=11.8, ry=9.6, mat_idx=m_cliff, segs=20, seed=401, jag=0.18, tilt=(-1.5, 0.8))
    add_stratified_cliff(bm,  6.5,  2.2, z_top=1.1, z_tip=-15.5, rx=8.2,  ry=7.0, mat_idx=m_cliff, segs=16, seed=409, jag=0.18, strata_rings=4)
    add_stratified_cliff(bm,  1.2,  6.8, z_top=-0.5, z_tip=-13.2, rx=6.5, ry=5.2, mat_idx=m_cliff, segs=14, seed=419, jag=0.16, strata_rings=4)

    # Low sculpted curved marble terrace rims edging the garden shelves
    add_lathe(bm, (-3.0, -1.6, 3.25), [(5.2, 0.0), (5.5, 0.25), (5.2, 0.42)], segs=20, mat_idx=m_marble, cap_ends=False)
    add_lathe(bm, ( 1.8,  7.4, -0.55), [(3.2, 0.0), (3.4, 0.28), (3.1, 0.40)], segs=16, mat_idx=m_marble, cap_ends=False)

    # 2) Delicate 2-Tier Classical Marble & Gold Belvedere Pavilion (at upper bluff (-3.2, -1.6, +3.55m))
    bx, by, bz = -3.2, -1.6, 3.55
    # Stepped hexagonal dais + gold edge collar
    add_lathe(bm, (bx, by, bz), [(3.9, 0.0), (3.9, 0.35), (3.5, 0.40), (3.5, 0.72)], segs=12, mat_idx=m_marble, smooth=False)
    add_lathe(bm, (bx, by, bz + 0.68), [(3.48, 0.0), (3.60, 0.06), (3.48, 0.12)], segs=12, mat_idx=m_gold, cap_ends=False)

    # Tier 1: 6 slender classical marble columns (R=3.05m, H=4.4m)
    r1 = 3.05
    h1 = 4.40
    z1 = bz + 0.72
    for i in range(6):
        a = (i / 6.0) * 2.0 * math.pi
        cx, cy = bx + math.cos(a) * r1, by + math.sin(a) * r1
        add_lathe(bm, (cx, cy, z1), [(0.34, 0.0), (0.26, 0.35), (0.22, h1 - 0.45), (0.34, h1)], segs=8, mat_idx=m_marble)
        add_box(bm, (cx, cy, z1 + h1 - 0.02), (0.58, 0.58, 0.10), mat_idx=m_gold, rot_euler=(0, 0, a))
    # Tier 1 entablature + gracefully swept lower pagoda-classical eave roof!
    z_e1 = z1 + h1
    add_lathe(bm, (bx, by, z_e1), [
        (2.85, 0.0), (3.55, 0.0), (3.95, 0.22), (3.45, 0.68), (2.40, 1.35), (2.05, 1.48)
    ], segs=12, mat_idx=m_marble, smooth=True)
    add_lathe(bm, (bx, by, z_e1 + 0.18), [(3.85, 0.0), (4.06, 0.06), (3.85, 0.16)], segs=12, mat_idx=m_gold, cap_ends=False)

    # Tier 2: Upper open 6-column lantern cupola + gilded ogee dome & spire (Z = z_e1 + 1.42 -> +15.2m!)
    z2 = z_e1 + 1.42
    r2 = 1.85
    h2 = 2.45
    for i in range(6):
        a = (i / 6.0) * 2.0 * math.pi + math.pi / 6.0
        cx, cy = bx + math.cos(a) * r2, by + math.sin(a) * r2
        add_lathe(bm, (cx, cy, z2), [(0.20, 0.0), (0.16, h2 - 0.25), (0.24, h2)], segs=8, mat_idx=m_marble)
    z_e2 = z2 + h2
    add_lathe(bm, (bx, by, z_e2), [(1.70, 0.0), (2.25, 0.0), (2.40, 0.26), (1.70, 0.32)], segs=12, mat_idx=m_marble)
    # Gilded ogee cupola + sunburst finial
    add_lathe(bm, (bx, by, z_e2 + 0.30), [
        (2.25, 0.0), (2.00, 0.65), (1.42, 1.45), (0.65, 2.25), (0.16, 2.75)
    ], segs=16, mat_idx=m_gold, smooth=True)
    add_tapered_spike(bm, (bx, by, z_e2 + 2.65), (bx, by, z_e2 + 4.85), 0.28, mat_idx=m_gold)

    # 3) 3 Sculpted Sakura-Pink Billowing Canopy Clusters (Monumental Ghibli Blossom Trees!)
    def add_sculpted_sakura_tree(root_pos, lean_vec, scale, seed):
        rp = Vector(root_pos)
        lv = Vector(lean_vec)
        # Graceful sweeping trunk (3-section tapered cylinder in m_cliff for dark woody contrast)
        p_mid = rp + lv * 0.45 + Vector((0, 0, 2.8 * scale))
        p_top = rp + lv * 0.95 + Vector((0, 0, 5.2 * scale))
        for p0, p1, r0, r1 in [(rp, p_mid, 0.62 * scale, 0.42 * scale), (p_mid, p_top, 0.42 * scale, 0.24 * scale)]:
            d = p1 - p0
            L = d.length
            mid = (p0 + p1) * 0.5
            q = Vector((0, 0, 1)).rotation_difference(d.normalized())
            prev = set(bm.faces)
            mat = Matrix.Translation(mid) @ q.to_matrix().to_4x4()
            bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=7, radius1=r0, radius2=r1, depth=L, matrix=mat)
            for f in bm.faces:
                if f not in prev:
                    f.material_index = m_cliff
                    f.smooth = True

        # 5 Overlapping billowing sakura cloud-canopy puffs per tree (primary crowns subdiv=2, shoulders subdiv=1 for clean ~3.3k tri budget!)
        puff_offsets = [
            (Vector(( 0.0,  0.0,  1.2)), 3.3, 3.0, 2.0, 2),
            (Vector(( 2.4,  1.0,  0.2)), 2.7, 2.5, 1.6, 2),
            (Vector((-2.2,  1.2,  0.4)), 2.5, 2.3, 1.5, 1),
            (Vector(( 1.6, -2.0,  0.5)), 2.4, 2.2, 1.5, 1),
            (Vector((-1.5, -1.8, -0.1)), 2.2, 2.0, 1.4, 1),
        ]
        for idx_p, (off, prx, pry, prz, sdiv) in enumerate(puff_offsets):
            add_foliage_puff(bm, p_top + off * scale, prx * scale, pry * scale, prz * scale,
                             mat_idx=m_sakura, subdivs=sdiv, seed=seed + idx_p * 13)

    # Tree 1: Grand hero leaning sakura overhanging the East garden shelf!
    add_sculpted_sakura_tree(( 7.2,  1.8, 1.0), ( 3.2,  1.6, 0.0), scale=1.18, seed=431)
    # Tree 2: Towering NW sakura framing behind the Belvedere pavilion!
    add_sculpted_sakura_tree((-9.6, -4.8, 3.2), (-2.0, -1.2, 0.0), scale=1.05, seed=443)
    # Tree 3: Graceful SW cliff sakura leaning over the cascade terrace!
    add_sculpted_sakura_tree((-7.8,  5.0, 2.2), (-1.8,  2.2, 0.0), scale=0.92, seed=457)

    # 4) 5 Floating Stepping-Stones Spiraling Outward from East Garden Shelf!
    steps_data = [
        (13.8,  4.8,  0.2, 1.65, 2.8),
        (16.6,  6.8,  1.1, 1.45, 2.5),
        (19.2,  9.2,  2.2, 1.30, 2.2),
        (21.2, 12.0,  3.5, 1.15, 2.0),
        (11.4, -5.8,  1.6, 1.50, 2.6),
    ]
    for idx_s, (sx, sy, sz, sr, sdep) in enumerate(steps_data):
        add_stratified_cliff(bm, sx, sy, z_top=sz - 0.18, z_tip=sz - sdep, rx=sr, ry=sr * 0.92,
                             mat_idx=m_cliff, segs=8, seed=470 + idx_s, jag=0.18, strata_rings=4)
        add_lathe(bm, (sx, sy, sz - 0.18), [(sr * 0.98, 0.0), (sr * 0.98, 0.24), (sr * 0.90, 0.30)], segs=8, mat_idx=m_marble, smooth=False)
        add_lathe(bm, (sx, sy, sz + 0.04), [(sr * 0.94, 0.0), (sr * 1.02, 0.04), (sr * 0.94, 0.08)], segs=8, mat_idx=m_gold, cap_ends=False)

    # 5) Narrow Silver Cascade Spilling from Lower Garden Reflection Pool!
    add_box(bm, (1.8, 10.6, -0.52), (1.9, 1.2, 0.42), mat_idx=m_marble)
    add_waterfall_ribbon(
        bm, p_top=(1.8, 11.1, -0.35), forward_dir=(0.12, 1.0),
        width_top=1.35, width_bot=2.15, drop_height=23.5, arch_out=2.6,
        mat_idx=m_wf, segs_u=5, segs_v=14
    )

    # Paint vertex color G = heightLift on sakura canopy puffs so stylized foliage/cloud shaders catch top sunlight!
    vcol_l = bm.loops.layers.color.new("Col")
    for f in bm.faces:
        for lp in f.loops:
            z = lp.vert.co.z
            hg = max(0.0, min(1.0, (z - 2.0) / 10.0))
            lp[vcol_l] = (0.35, hg, 0.5, 1.0)

    obj = finalize_mesh("DistantLandmark_BlossomBelvedere", bm, mats, uv_scale=0.12, skip_uv_mats={m_wf})
    return export_fbx([obj], os.path.join(ENV_DIR, "DistantLandmark_BlossomBelvedere.fbx"))


# ==============================================================================
# 5. CLOUDCOLLAR_BILLOWRING_A & B (~1.2k tris each, SMOOTH SPHERICAL NORMALS!)
# ==============================================================================
def build_cloud_collar_ring(variant_name, seed, crescent=False):
    clear_scene()
    mats = ["Mat_HorizonCloud"]
    bm = bmesh.new()
    rng = random.Random(seed)

    # 15 overlapping Ghibli cumulus cloud pillows arranged in a sculpted ring collar!
    # 15 x 80 tris (icosphere subdiv=2) = EXACTLY 1,200 tris!
    n_puffs = 15
    puff_records = []  # store (faces, puff_center, puff_rad_xy, puff_rad_z, warmth)

    z_min_all = 1e9
    z_max_all = -1e9

    for i in range(n_puffs):
        t = i / float(n_puffs)
        if not crescent:
            # Variant A: Full buoyant wreath collar with twin towering sunlit shoulder crowns!
            ang = t * 2.0 * math.pi + rng.uniform(-0.08, 0.08)
            r_ring = 10.8 + 1.8 * math.sin(ang * 2.0 + 0.5) + rng.uniform(-0.9, 0.9)
            crown_boost = 1.0 + 0.42 * (math.cos(ang * 2.0 - 0.6) ** 2)
            pz = 0.65 * math.sin(ang * 3.0 + seed) + (0.9 * (crown_boost - 1.0))
            rx = rng.uniform(4.2, 5.8) * (0.90 + 0.20 * crown_boost)
            ry = rng.uniform(4.0, 5.4) * (0.90 + 0.20 * crown_boost)
            rz = rng.uniform(2.5, 3.8) * crown_boost
        else:
            # Variant B: Sweeping asymmetrical swirling crescent-collar with cascading mist steps!
            ang = t * 2.0 * math.pi * 0.92 + 0.35 + rng.uniform(-0.06, 0.06)
            r_ring = 9.8 + 3.2 * math.sin(t * math.pi) + rng.uniform(-0.8, 0.8)
            swirl_z = -1.6 + 3.2 * math.sin(t * math.pi) + 0.5 * math.cos(t * math.pi * 4.0)
            size_env = 0.72 + 0.55 * math.sin(t * math.pi)
            pz = swirl_z
            rx = rng.uniform(3.9, 5.4) * size_env
            ry = rng.uniform(3.7, 5.0) * size_env
            rz = rng.uniform(2.3, 3.6) * size_env

        cx = math.cos(ang) * r_ring
        cy = math.sin(ang) * r_ring
        c_vec = Vector((cx, cy, pz))

        prev = set(bm.faces)
        ret = bmesh.ops.create_icosphere(bm, subdivisions=2, radius=1.0)
        new_faces = [f for f in bm.faces if f not in prev]
        for v in ret['verts']:
            p = v.co
            # Soft painterly billowing cumulus silhouette: flattened serene underside, soaring rounded top domes!
            wob = 1.0 + 0.11 * math.sin(p.x * 3.1 + p.y * 2.7 + i * 1.9) + 0.07 * math.cos(p.z * 3.5 - i * 1.3)
            z_scale = 0.44 if p.z < 0.0 else 1.16
            vx = cx + p.x * rx * wob
            vy = cy + p.y * ry * wob
            vz = pz + p.z * rz * z_scale * wob
            v.co = Vector((vx, vy, vz))
            if vz < z_min_all:
                z_min_all = vz
            if vz > z_max_all:
                z_max_all = vz
        for f in new_faces:
            f.material_index = 0
            f.smooth = True
        puff_records.append((new_faces, c_vec, (rx + ry) * 0.5, rz, rng.uniform(0.25, 0.85)))

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.normal_update()

    # Bake Vertex Color `Col` (G = heightLift 0.0 base -> 1.0 crown for BTB_StylizedCloudMesh.shader!)
    # AND compute silky Data-Transferred-style smooth spherical normals per face-loop!
    vcol_l = bm.loops.layers.color.new("Col")
    uv_l = bm.loops.layers.uv.verify()
    z_span = max(0.5, z_max_all - z_min_all)

    # Map each face to its puff center for smooth spherical-pillow normal blending
    face_to_puff = {}
    for faces_list, pc, rxy, rz, warm in puff_records:
        for f in faces_list:
            face_to_puff[f] = (pc, warm)

    loop_custom_normals = []
    macro_center = Vector((0.0, 0.0, z_min_all - 3.5))
    for f in bm.faces:
        pc, warm = face_to_puff[f]
        # Shift puff normal center slightly downward so top cloud billows catch lush golden sunlight!
        puff_origin = Vector((pc.x, pc.y, pc.z - 0.85))
        for lp in f.loops:
            co = lp.vert.co
            h_lift = max(0.0, min(1.0, (co.z - z_min_all) / z_span))
            # Smooth spherical normal blending local cumulus puff dome + global ring dome!
            n_puff = (co - puff_origin)
            n_puff = n_puff.normalized() if n_puff.length > 1e-4 else Vector((0, 0, 1))
            n_macro = (co - macro_center)
            n_macro = n_macro.normalized() if n_macro.length > 1e-4 else Vector((0, 0, 1))
            n_smooth = (n_puff * 0.64 + n_macro * 0.36 + Vector((0.0, 0.0, 0.16 * h_lift))).normalized()
            loop_custom_normals.append(n_smooth)
            lp[vcol_l] = (0.5, h_lift, warm, 1.0)
            lp[uv_l].uv = (co.x * 0.05 + 0.5, co.y * 0.05 + 0.5)

    mesh = bpy.data.meshes.new(variant_name)
    bm.to_mesh(mesh)
    bm.free()
    mesh.normals_split_custom_set(loop_custom_normals)
    obj = bpy.data.objects.new(variant_name, mesh)
    obj.data.materials.append(get_or_make_mat("Mat_HorizonCloud"))
    bpy.context.scene.collection.objects.link(obj)
    return export_fbx([obj], os.path.join(ENV_DIR, f"{variant_name}.fbx"))


if __name__ == "__main__":
    print("=== BUILDING PHASE 2 DISTANT HORIZON LANDMARKS & CLOUD COLLARS ===")
    counts = {}
    counts["DistantLandmark_TempleAcropolis.fbx"]   = build_temple_acropolis()
    counts["DistantLandmark_AqueductSanctuary.fbx"] = build_aqueduct_sanctuary()
    counts["DistantLandmark_AstralMonolith.fbx"]    = build_astral_monolith()
    counts["DistantLandmark_BlossomBelvedere.fbx"]  = build_blossom_belvedere()
    counts["CloudCollar_BillowRing_A.fbx"]          = build_cloud_collar_ring("CloudCollar_BillowRing_A", seed=501, crescent=False)
    counts["CloudCollar_BillowRing_B.fbx"]          = build_cloud_collar_ring("CloudCollar_BillowRing_B", seed=607, crescent=True)
    print("=== ALL 6 DISTANT HORIZON LANDMARK FBXs EXPORTED SUCCESSFULLY ===")
    for k, v in counts.items():
        print(f"  {k}: {v} tris")
