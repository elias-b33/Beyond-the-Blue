"""
Phase 2 Citadel Architectural Dressing, Royal Carpets, Vines & VFX Meshes (Beyond the Blue)
Blender 5.3 headless generator exporting 9 FBX assets to:
  Assets/_Project/Art/Environment/
    - Overlay_ColonnadeCanopyVines.fbx (~2.4k tris, exact Arch_ColonnadeArc R_arc=14.6335m math!)
    - Prop_CarpetRunner_StairA.fbx     (~1.1k tris, exact 1:1 Stairway_WharfToPlaza + 12 gold rods)
    - Prop_CarpetRunner_StairB.fbx     (~1.2k tris, exact 1:1 Stairway_GrandAscent + Mid-Landing medallion)
    - Overlay_TriumphArchDrapes.fbx    (~1.6k tris, exact Arch_PromenadeTriumph outer-pilaster banners & garlands)
    - Overlay_GazeboWisteriaCanopy.fbx (~2.0k tris, exact Hero_MarbleGazebo dome vines + 4-column swags, East open!)
    - Prop_BalustradeVineDrape_A.fbx   (~450 tris, 3.2m cascading vine garland hugging Z=0.94m rail)
    - Prop_BalustradeVineDrape_B.fbx   (~450 tris, 3.2m asymmetric vine garland hugging Z=0.94m rail)
    - VFX_SakuraPetal3D.fbx            (8 tris, curved heart-notched sakura petal, R=0.5m)
    - VFX_SkyDove.fbx                  (~90 tris, stylized anime sea-dove, Unity +Z forward, vcol R=0 body -> 1 wingtips)

Verified Blender -> Unity 6 axis convention:
  export_scene.fbx(bake_space_transform=True, axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE')
  Unity X = -Blender X, Unity Y = +Blender Z (Up), Unity Z = -Blender Y (North / Forward).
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
    "Mat_Silk_Canopy":       ((0.10, 0.26, 0.66, 1.0), 0.04, 0.56),
    "Mat_Sanctuary_Gold":    ((0.95, 0.77, 0.32, 1.0), 0.92, 0.22),
    "Mat_Vine_Bougainvillea":((0.22, 0.62, 0.36, 1.0), 0.00, 0.58),
    "Mat_Carpet_Royal":      ((0.08, 0.19, 0.44, 1.0), 0.05, 0.80),
    "Mat_SakuraPetal":       ((1.00, 0.76, 0.86, 1.0), 0.00, 0.48),
    "Mat_SkyDove":           ((0.97, 0.98, 1.00, 1.0), 0.00, 0.52),
}


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def get_or_make_mat(name):
    mat = bpy.data.materials.get(name)
    if mat is None:
        color, metallic, rough = MAT_SPECS.get(name, ((0.85, 0.85, 0.85, 1.0), 0.0, 0.5))
        mat = bpy.data.materials.new(name)
        bsdf = mat.node_tree.nodes.get("Principled BSDF") if mat.node_tree else None
        if bsdf:
            bsdf.inputs["Base Color"].default_value = color
            bsdf.inputs["Metallic"].default_value = metallic
            bsdf.inputs["Roughness"].default_value = rough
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
    print(f"EXPORTED: {os.path.basename(filepath):38s} | {tri_count:5d} tris | {kb:4d} KB")
    return tri_count


def add_tube(bm, pts_r, segs=8, mat_idx=0, cap_start=True, cap_end=True, smooth=True,
             uv_l=None, vcol_l=None, vcol_val=(0.0, 0.5, 0.5, 1.0)):
    """Parallel-transport swept tube along 3D curve [(Vector, radius), ...] for gold rods & tie-back cords."""
    pts = [Vector(p) for p, _ in pts_r]
    rads = [r for _, r in pts_r]
    n = len(pts)
    if n < 2:
        return []
    tangents = []
    for i in range(n):
        if i == 0:
            t = pts[1] - pts[0]
        elif i == n - 1:
            t = pts[-1] - pts[-2]
        else:
            t = pts[i + 1] - pts[i - 1]
        tangents.append(t.normalized() if t.length > 1e-6 else Vector((0, 0, 1)))

    t0 = tangents[0]
    ref = Vector((0, 0, 1)) if abs(t0.z) < 0.92 else Vector((1, 0, 0))
    n_vec = t0.cross(ref).normalized()
    b_vec = t0.cross(n_vec).normalized()

    rings = []
    for i in range(n):
        ti = tangents[i]
        if i > 0:
            prev_t = tangents[i - 1]
            axis = prev_t.cross(ti)
            if axis.length > 1e-6:
                dot = max(-1.0, min(1.0, prev_t.dot(ti)))
                q = Matrix.Rotation(math.acos(dot), 3, axis.normalized())
                n_vec = (q @ n_vec).normalized()
            n_vec = (n_vec - ti * n_vec.dot(ti)).normalized()
            b_vec = ti.cross(n_vec).normalized()
        ring = []
        r = rads[i]
        for s in range(segs):
            a = (s / float(segs)) * 2.0 * math.pi
            ring.append(bm.verts.new(pts[i] + n_vec * (math.cos(a) * r) + b_vec * (math.sin(a) * r)))
        rings.append(ring)

    created = []
    for k in range(n - 1):
        r0, r1 = rings[k], rings[k + 1]
        v0_uv, v1_uv = k / float(n - 1), (k + 1) / float(n - 1)
        for s in range(segs):
            ns = (s + 1) % segs
            f = bm.faces.new((r0[s], r0[ns], r1[ns], r1[s]))
            f.material_index = mat_idx
            f.smooth = smooth
            if uv_l is not None:
                u0, u1 = s / float(segs), (s + 1) / float(segs)
                for lp, uv in zip(f.loops, [(u0, v0_uv), (u1, v0_uv), (u1, v1_uv), (u0, v1_uv)]):
                    lp[uv_l].uv = uv
            if vcol_l is not None:
                for lp in f.loops:
                    lp[vcol_l] = vcol_val
            created.append(f)

    if cap_start and rads[0] > 1e-4:
        f = bm.faces.new(list(reversed(rings[0])))
        f.material_index = mat_idx; f.smooth = False
        if vcol_l is not None:
            for lp in f.loops:
                lp[vcol_l] = vcol_val
        created.append(f)
    if cap_end and rads[-1] > 1e-4:
        f = bm.faces.new(rings[-1])
        f.material_index = mat_idx; f.smooth = False
        if vcol_l is not None:
            for lp in f.loops:
                lp[vcol_l] = vcol_val
        created.append(f)
    return created


def add_lathe_gold(bm, center, profile_rz, segs=10, mat_idx=1, uv_l=None, vcol_l=None, vcol_val=(0.0, 0.5, 0.5, 1.0)):
    cx, cy, cz = center
    rings = []
    for r, z in profile_rz:
        ring = []
        for i in range(segs):
            a = (i / float(segs)) * 2.0 * math.pi
            ring.append(bm.verts.new((cx + math.cos(a) * r, cy + math.sin(a) * r, cz + z)))
        rings.append(ring)
    for k in range(len(rings) - 1):
        r0, r1 = rings[k], rings[k + 1]
        for i in range(segs):
            ni = (i + 1) % segs
            f = bm.faces.new((r0[i], r0[ni], r1[ni], r1[i]))
            f.material_index = mat_idx
            f.smooth = True
            if uv_l is not None:
                for lp in f.loops:
                    lp[uv_l].uv = (i / float(segs), k / max(1, len(rings) - 1))
            if vcol_l is not None:
                for lp in f.loops:
                    lp[vcol_l] = vcol_val
    if profile_rz[0][0] > 0.002:
        f = bm.faces.new(list(reversed(rings[0])))
        f.material_index = mat_idx
        if vcol_l is not None:
            for lp in f.loops:
                lp[vcol_l] = vcol_val
    if profile_rz[-1][0] > 0.002:
        f = bm.faces.new(rings[-1])
        f.material_index = mat_idx
        if vcol_l is not None:
            for lp in f.loops:
                lp[vcol_l] = vcol_val


def add_vine_drape_sheet(bm, uv_l, vcol_l, custom_norms_map, top_pts, drop_lens, out_dirs,
                         mat_idx, rows=3, z_min_ref=1.5, z_max_ref=5.5, base_wind=0.05,
                         max_wind=0.95, u_repeat=1.0, curl_out=0.14, warm_seed=0):
    """
    Create a gracefully curving, organic botanical vine-and-bougainvillea hanging garland sheet!
    UV.y = 1.0 pinned at top_pts -> UV.y = 0.0 at cascading hanging vine tips.
    Stores smooth outward-upward custom normals per face in custom_norms_map!
    """
    rng = random.Random(warm_seed)
    n_cols = len(top_pts)
    grid = []
    for iv in range(rows + 1):
        tv = iv / float(rows)  # 0 = top crown, 1 = hanging tip
        uv_v = 1.0 - tv
        row = []
        for iu in range(n_cols):
            tu = iu / float(max(1, n_cols - 1))
            p_top = Vector(top_pts[iu])
            od = Vector(out_dirs[iu]).normalized()
            drop = drop_lens[iu]
            # Graceful outward belly + gentle wavy cascade
            out_push = curl_out * math.sin(tv * math.pi * 0.85) + 0.04 * math.sin(tu * math.pi * 5.0 + tv * 2.0 + warm_seed)
            pos = p_top + od * out_push + Vector((0.0, 0.0, -drop * tv))
            v = bm.verts.new(pos)
            wind_w = base_wind + (max_wind - base_wind) * (tv ** 1.35)
            h_grad = max(0.0, min(1.0, (pos.z - z_min_ref) / max(0.5, z_max_ref - z_min_ref)))
            warm = 0.35 + 0.45 * (0.5 + 0.5 * math.sin(tu * 7.3 + warm_seed))
            n_smooth = (od * 0.82 + Vector((0.0, 0.0, 0.48 - 0.16 * tv))).normalized()
            row.append((v, tu * u_repeat, uv_v, (wind_w, h_grad, warm, 1.0), n_smooth))
        grid.append(row)

    for iv in range(rows):
        for iu in range(n_cols - 1):
            a = grid[iv][iu]
            b = grid[iv][iu + 1]
            c = grid[iv + 1][iu + 1]
            d = grid[iv + 1][iu]
            f = bm.faces.new((a[0], d[0], c[0], b[0]))
            f.material_index = mat_idx
            f.smooth = True
            items = [a, d, c, b]
            for lp, it in zip(f.loops, items):
                lp[uv_l].uv = (it[1], it[2])
                lp[vcol_l] = it[3]
            custom_norms_map[f] = [it[4] for it in items]


def add_vine_cluster_card(bm, uv_l, vcol_l, custom_norms_map, center, out_dir, up_dir,
                          width, height, mat_idx, z_min_ref=0.5, z_max_ref=5.5,
                          wind_top=0.15, wind_bot=0.75, warm=0.5, u_sub=(0.0, 1.0), v_sub=(0.0, 1.0)):
    """Curved 4-tri (2x1 bowed) lush foliage/bougainvillea cluster card with smooth spherical normal."""
    c = Vector(center)
    n_out = Vector(out_dir).normalized()
    u_ax = n_out.cross(Vector(up_dir)).normalized()
    if u_ax.length < 1e-4:
        u_ax = Vector((1, 0, 0))
    v_ax = u_ax.cross(n_out).normalized()

    hw = width * 0.5
    hh = height * 0.5
    # 3x2 slightly bowed quad grid (4 tris) so cards feel lush & volumetric from oblique camera angles!
    u0, u1 = u_sub
    v0, v1 = v_sub
    um = 0.5 * (u0 + u1)
    pts_top = [
        (c - u_ax * hw + v_ax * hh - n_out * 0.04, u0, v1),
        (c             + v_ax * hh + n_out * 0.06, um, v1),
        (c + u_ax * hw + v_ax * hh - n_out * 0.04, u1, v1),
    ]
    pts_bot = [
        (c - u_ax * hw - v_ax * hh - n_out * 0.02, u0, v0),
        (c             - v_ax * hh + n_out * 0.08, um, v0),
        (c + u_ax * hw - v_ax * hh - n_out * 0.02, u1, v0),
    ]
    vt = [bm.verts.new(p) for p, _, _ in pts_top]
    vb = [bm.verts.new(p) for p, _, _ in pts_bot]

    n_sph = (n_out * 0.85 + Vector((0.0, 0.0, 0.42))).normalized()
    for k in range(2):
        f = bm.faces.new((vt[k], vb[k], vb[k + 1], vt[k + 1]))
        f.material_index = mat_idx
        f.smooth = True
        uvs = [(pts_top[k][1], pts_top[k][2]), (pts_bot[k][1], pts_bot[k][2]),
               (pts_bot[k + 1][1], pts_bot[k + 1][2]), (pts_top[k + 1][1], pts_top[k + 1][2])]
        ws  = [wind_top, wind_bot, wind_bot, wind_top]
        for lp, uv, wv in zip(f.loops, uvs, ws):
            lp[uv_l].uv = uv
            hg = max(0.0, min(1.0, (lp.vert.co.z - z_min_ref) / max(0.5, z_max_ref - z_min_ref)))
            lp[vcol_l] = (wv, hg, warm, 1.0)
        custom_norms_map[f] = [n_sph, n_sph, n_sph, n_sph]


def finalize_with_custom_normals(name, bm, mat_names, custom_norms_map=None, recalc_non_custom=True):
    """Build mesh preserving exact per-loop custom normals where provided, smooth/recalc elsewhere."""
    bm.normal_update()
    if recalc_non_custom and custom_norms_map:
        other_faces = [f for f in bm.faces if f not in custom_norms_map]
        if other_faces:
            bmesh.ops.recalc_face_normals(bm, faces=other_faces)
    elif recalc_non_custom:
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.normal_update()

    # Record loop normals in exact face-loop iteration order BEFORE to_mesh!
    loop_normals = None
    if custom_norms_map:
        loop_normals = []
        for f in bm.faces:
            if f in custom_norms_map:
                loop_normals.extend(custom_norms_map[f])
            else:
                for lp in f.loops:
                    n = lp.vert.normal if f.smooth else f.normal
                    loop_normals.append(n.normalized() if n.length > 1e-5 else Vector((0, 0, 1)))

    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    if loop_normals is not None and len(loop_normals) == len(mesh.loops):
        mesh.normals_split_custom_set(loop_normals)
    obj = bpy.data.objects.new(name, mesh)
    for mn in mat_names:
        obj.data.materials.append(get_or_make_mat(mn))
    bpy.context.scene.collection.objects.link(obj)
    return obj


# ==============================================================================
# 1. OVERLAY_COLONNADECANOPYVINES.FBX (~2.4k tris, EXACT Arch_ColonnadeArc MATH!)
# ==============================================================================
def build_overlay_colonnade_canopy_vines():
    clear_scene()
    mats = ["Mat_Silk_Canopy", "Mat_Sanctuary_Gold", "Mat_Vine_Bougainvillea"]
    m_silk, m_gold, m_vine = 0, 1, 2
    bm = bmesh.new()
    uv_l = bm.loops.layers.uv.verify()
    vcol_l = bm.loops.layers.color.new("Col")
    cnorms = {}

    # EXACT Arch_ColonnadeArc parameters from build_citadel_terraces_blender.py!
    arc_deg = 45.0
    half_rad = math.radians(arc_deg * 0.5)
    chord_w = 11.2
    R_arc = chord_w / (2.0 * math.sin(half_rad))  # 14.6335m
    sag = R_arc * (1.0 - math.cos(half_rad))      # 1.114m
    y_c = R_arc - sag * 0.5

    def arc_pt(ang, dr=0.0):
        return Vector(((R_arc + dr) * math.sin(ang), y_c - (R_arc + dr) * math.cos(ang), 0.0))

    def arc_rad_dir(ang):
        # Unit vector pointing radially outward (+dr direction)
        return Vector((math.sin(ang), -math.cos(ang), 0.0)).normalized()

    col_angs = [-half_rad + k * (2.0 * half_rad / 4.0) for k in range(5)]

    # --- A. 4 SCALLOPED CATENARY ROYAL-SAPPHIRE SILK VALANCES SPANNING THE 4 BAYS! ---
    # Top gold rod at Z=3.56m; scalloped lower hem dips cleanly to Z=2.72m (full walking clearance!)
    z_rod = 3.56
    bay_margin = 0.036  # clears 0.48m column capitals cleanly!
    n_u_bay = 14
    n_v_bay = 4
    for bay in range(4):
        a0 = col_angs[bay] + bay_margin
        a1 = col_angs[bay + 1] - bay_margin

        # Slender antique-gold curtain rod + end finials across bay at Z=3.56m
        rod_pts = []
        for s in range(7):
            a = a0 - 0.008 + (a1 - a0 + 0.016) * (s / 6.0)
            p = arc_pt(a, 0.0)
            rod_pts.append((Vector((p.x, p.y, z_rod)), 0.026))
        add_tube(bm, rod_pts, segs=6, mat_idx=m_gold, uv_l=uv_l, vcol_l=vcol_l, vcol_val=(0.0, 0.65, 0.5, 1.0))

        # Pleated catenary silk valance mesh (UV.y=1.0 pinned at rod -> UV.y=0.0 scalloped hem at Z=2.72m!)
        grid = []
        for iv in range(n_v_bay + 1):
            tv = iv / float(n_v_bay)  # 0=top rod, 1=bottom hem
            uv_v = 1.0 - tv
            row = []
            for iu in range(n_u_bay + 1):
                tu = iu / float(n_u_bay)
                a = a0 + (a1 - a0) * tu
                # Catenary droop: Z=3.18m near column ends -> Z=2.72m at bay center!
                z_bot_u = 3.18 - 0.46 * math.sin(tu * math.pi)
                z = z_rod * (1.0 - tv) + z_bot_u * tv
                # Soft sculpted vertical pleats + gentle windward billow
                pleat = 0.048 * math.sin(tu * math.pi * 6.0) * (0.25 + 0.75 * tv)
                billow = 0.055 * math.sin(tu * math.pi) * math.sin(tv * math.pi * 0.78)
                p = arc_pt(a, pleat + billow)
                v = bm.verts.new((p.x, p.y, z))
                wind_w = tv ** 1.4
                h_grad = max(0.0, min(1.0, (z - 2.4) / 3.0))
                row.append((v, tu, uv_v, (wind_w, h_grad, 0.5, 1.0)))
            grid.append(row)

        for iv in range(n_v_bay):
            for iu in range(n_u_bay):
                a_v, b_v = grid[iv][iu], grid[iv][iu + 1]
                c_v, d_v = grid[iv + 1][iu + 1], grid[iv + 1][iu]
                f = bm.faces.new((a_v[0], d_v[0], c_v[0], b_v[0]))
                f.material_index = m_silk
                f.smooth = True
                for lp, it in zip(f.loops, [a_v, d_v, c_v, b_v]):
                    lp[uv_l].uv = (it[1], it[2])
                    lp[vcol_l] = it[3]

    # --- B. 2 GATHERED COLUMN TIE-BACK CURTAINS WITH GOLD CORDS ON OUTER COLUMNS (0 & 4)! ---
    for idx_col, inward_sign in [(0, +1.0), (4, -1.0)]:
        a_col = col_angs[idx_col]
        col_c = arc_pt(a_col, 0.0)
        rad_out = arc_rad_dir(a_col)
        # Tangent pointing inward along the arc toward the bay
        tang_in = Vector((math.cos(a_col), math.sin(a_col), 0.0)).normalized() * inward_sign

        n_cu, n_cv = 8, 8
        z_top_c, z_tie_c, z_bot_c = 3.55, 1.56, 0.44
        grid_c = []
        for iv in range(n_cv + 1):
            tv = iv / float(n_cv)  # 0=top, 1=bottom hem
            uv_v = 1.0 - tv
            z = z_top_c * (1.0 - tv) + z_bot_c * tv
            # Hourglass cinch profile around tie-back waist at tv ~ 0.64 (Z=1.56m)!
            dist_tie = abs(z - z_tie_c) / 1.45
            cinch = min(1.0, dist_tie ** 1.15)
            # Curtain hugs column inner flank tightly at waist, sweeps gracefully out into bay at top & hem!
            w_span = 0.24 + 0.56 * cinch
            center_shift = 0.42 + 0.26 * cinch
            row = []
            for iu in range(n_cu + 1):
                tu = iu / float(n_cu)  # 0=column side -> 1=bay edge
                # Wrap gently around inner column face & sweep into bay
                ang_wrap = (tu - 0.5) * (1.15 - 0.35 * cinch)
                pleat = 0.042 * math.sin(tu * math.pi * 5.0) * (0.35 + 0.65 * cinch)
                local_t = center_shift + (tu - 0.38) * w_span
                local_r = math.sin(ang_wrap) * 0.26 + pleat
                # Clear column shaft (r=0.34m) cleanly!
                p_xy = col_c + tang_in * local_t + rad_out * local_r
                v = bm.verts.new((p_xy.x, p_xy.y, z))
                # Wind sway pinned at top & at gold tie-back cord, gentle flutter in upper belly & lower skirt!
                wind_w = (0.12 + 0.72 * tv) * cinch
                h_grad = max(0.0, min(1.0, (z - 0.4) / 3.2))
                row.append((v, tu * 0.5, uv_v, (wind_w, h_grad, 0.5, 1.0)))
            grid_c.append(row)

        for iv in range(n_cv):
            for iu in range(n_cu):
                a_v, b_v = grid_c[iv][iu], grid_c[iv][iu + 1]
                c_v, d_v = grid_c[iv + 1][iu + 1], grid_c[iv + 1][iu]
                f = bm.faces.new((a_v[0], d_v[0], c_v[0], b_v[0]))
                f.material_index = m_silk
                f.smooth = True
                for lp, it in zip(f.loops, [a_v, d_v, c_v, b_v]):
                    lp[uv_l].uv = (it[1], it[2])
                    lp[vcol_l] = it[3]

        # Sculpted Antique-Gold Braided Tie-Back Cord cinching curtain around column at Z=1.56m!
        cord_pts = []
        for s in range(13):
            ca = (s / 12.0) * 2.0 * math.pi
            # Elliptical loop hugging column shaft + cinched curtain waist
            p_cord = col_c + tang_in * (0.20 + 0.36 * math.cos(ca)) + rad_out * (0.38 * math.sin(ca))
            cord_pts.append((Vector((p_cord.x, p_cord.y, z_tie_c + 0.03 * math.cos(ca))), 0.028))
        add_tube(bm, cord_pts, segs=6, mat_idx=m_gold, cap_start=False, cap_end=False,
                 uv_l=uv_l, vcol_l=vcol_l, vcol_val=(0.0, 0.35, 0.5, 1.0))
        # Hanging gold cord knot & dual bullion tassels at front of tie-back!
        knot_p = col_c + tang_in * 0.56 + rad_out * 0.14
        add_lathe_gold(bm, (knot_p.x, knot_p.y, z_tie_c - 0.34), [
            (0.055, 0.0), (0.038, 0.16), (0.048, 0.24), (0.022, 0.32), (0.044, 0.36)
        ], segs=8, mat_idx=m_gold, uv_l=uv_l, vcol_l=vcol_l, vcol_val=(0.15, 0.35, 0.5, 1.0))

    # --- C. CASCADING IVY & BOUGAINVILLEA VINE GARLANDS FROM Z=5.34m CORNICE LIP! ---
    # Both inner Plaza-facing lip (dr = -0.58m) AND outer vista-facing lip (dr = +0.62m)!
    ext_rad = half_rad + math.radians(1.6)
    for side_idx, (dr_lip, n_sign, seed_v) in enumerate([(-0.58, -1.0, 101), (0.62, +1.0, 202)]):
        n_c = 22
        top_pts, drops, odirs = [], [], []
        for i in range(n_c):
            t = i / float(n_c - 1)
            a = -ext_rad + (2.0 * ext_rad) * t
            p = arc_pt(a, dr_lip)
            top_pts.append(Vector((p.x, p.y, 5.36)))
            # Undulating romantic floral swag drops: fuller over columns & arches, dipping to Z=3.95..4.68m!
            swag = 0.68 + 0.42 * abs(math.sin(t * math.pi * 4.0 + side_idx * 0.4)) + 0.22 * math.sin(t * math.pi * 9.0 + seed_v)
            drops.append(swag)
            odirs.append(arc_rad_dir(a) * n_sign)
        add_vine_drape_sheet(
            bm, uv_l, vcol_l, cnorms, top_pts, drops, odirs,
            mat_idx=m_vine, rows=3, z_min_ref=3.6, z_max_ref=5.5,
            base_wind=0.05, max_wind=0.92, u_repeat=4.0, curl_out=0.16, warm_seed=seed_v
        )

    # Lush bougainvillea crest pillows resting right atop the Z=5.34m cornice lip & peeking down arch spandrels!
    rng_v = random.Random(303)
    for k in range(28):
        t = (k + 0.5) / 28.0
        a = -half_rad + (2.0 * half_rad) * t
        dr_off = rng_v.uniform(-0.56, 0.58)
        p = arc_pt(a, dr_off)
        od = arc_rad_dir(a) * (-1.0 if dr_off < 0 else 1.0)
        z_off = 5.42 + rng_v.uniform(-0.08, 0.16) if (k % 3 != 0) else 4.92 + rng_v.uniform(-0.22, 0.14)
        add_vine_cluster_card(
            bm, uv_l, vcol_l, cnorms,
            center=(p.x, p.y, z_off),
            out_dir=(od.x * 0.72, od.y * 0.72, 0.62 if k % 3 != 0 else 0.25), up_dir=(0, 0, 1),
            width=rng_v.uniform(0.90, 1.32), height=rng_v.uniform(0.68, 0.96),
            mat_idx=m_vine, z_min_ref=3.4, z_max_ref=5.6, wind_top=0.12, wind_bot=0.45,
            warm=rng_v.uniform(0.25, 0.85), u_sub=(0.0, 1.0), v_sub=(0.25, 1.0)
        )

    # --- D. SPIRALING IVY & BOUGAINVILLEA VINES WRAPPING COLUMNS 1 & 3! ---
    for c_idx, dir_spin in [(1, 1.0), (3, -1.0)]:
        a_col = col_angs[c_idx]
        cc = arc_pt(a_col, 0.0)
        n_cards = 32
        for k in range(n_cards):
            t = k / float(n_cards - 1)
            z = 0.64 + t * 2.52  # shaft Z=0.60..3.12m
            spiral_a = a_col + dir_spin * (t * 2.45 * 2.0 * math.pi)
            r_wrap = 0.38 - 0.03 * t + 0.028 * math.sin(k * 1.7)
            ca, sa = math.cos(spiral_a), math.sin(spiral_a)
            pos = Vector((cc.x + ca * r_wrap, cc.y + sa * r_wrap, z))
            out_d = Vector((ca, sa, 0.18)).normalized()
            add_vine_cluster_card(
                bm, uv_l, vcol_l, cnorms,
                center=pos, out_dir=out_d, up_dir=(0, 0, 1),
                width=0.52 + 0.14 * math.sin(t * math.pi),
                height=0.48 + 0.12 * math.cos(k * 1.3),
                mat_idx=m_vine, z_min_ref=0.6, z_max_ref=3.6,
                wind_top=0.12, wind_bot=0.45, warm=0.3 + 0.5 * ((k * 37) % 10) / 10.0,
                u_sub=((k % 3) * 0.25, (k % 3) * 0.25 + 0.50), v_sub=(0.25, 0.95)
            )

    # Extra lush bougainvillea clusters tucked right atop all 5 column capitals (Z=3.58m)!
    for c_idx in range(5):
        a_col = col_angs[c_idx]
        cc = arc_pt(a_col, 0.0)
        for j in range(5):
            ang_j = a_col + (j / 5.0) * 2.0 * math.pi
            ca, sa = math.cos(ang_j), math.sin(ang_j)
            add_vine_cluster_card(
                bm, uv_l, vcol_l, cnorms,
                center=(cc.x + ca * 0.52, cc.y + sa * 0.52, 3.60 + rng_v.uniform(-0.08, 0.12)),
                out_dir=(ca, sa, 0.35), up_dir=(0, 0, 1),
                width=0.58, height=0.52, mat_idx=m_vine, z_min_ref=2.8, z_max_ref=4.2,
                wind_top=0.12, wind_bot=0.45, warm=rng_v.uniform(0.3, 0.85)
            )

    obj = finalize_with_custom_normals("Overlay_ColonnadeCanopyVines", bm, mats, custom_norms_map=cnorms)
    return export_fbx([obj], os.path.join(ENV_DIR, "Overlay_ColonnadeCanopyVines.fbx"))


# ==============================================================================
# SHARED CARPET RUNNER & GOLD STAIR ROD BUILDER
# ==============================================================================
def build_carpet_strip_profile(bm, uv_l, profile_yz_uv, half_w, thickness=0.014, mat_idx=0):
    """
    Build a solid manifold beveled royal carpet runner strip following a 2D (y, z, uv_v) profile!
    Zero Z-fighting, substantial woven thickness, crisp beveled left/right edges!
    profile_yz_uv: list of (y, z, v_coord) ordered from South (+Y) to North (-Y).
    """
    rings = []
    n = len(profile_yz_uv)
    for i, (y, z, vv) in enumerate(profile_yz_uv):
        # Compute local upward surface normal in Y-Z plane so underside offsets cleanly inward
        if i == 0:
            dy = profile_yz_uv[1][0] - y
            dz = profile_yz_uv[1][1] - z
        elif i == n - 1:
            dy = y - profile_yz_uv[i - 1][0]
            dz = z - profile_yz_uv[i - 1][1]
        else:
            dy = profile_yz_uv[i + 1][0] - profile_yz_uv[i - 1][0]
            dz = profile_yz_uv[i + 1][1] - profile_yz_uv[i - 1][1]
        # Travel is toward -Y (dy <= 0, dz >= 0); upward normal is (+dz, -dy) -> positive Z, positive Y on risers!
        ny, nz = dz, -dy
        nl = max(1e-5, math.hypot(ny, nz))
        ny /= nl
        nz /= nl

        # 4-vertex cross section (top-left, top-right, bot-right, bot-left) with beveled outer lip!
        yt, zt = y, z
        yb, zb = y - ny * thickness, z - nz * thickness
        v_tl = bm.verts.new((-half_w,        yt, zt))
        v_tr = bm.verts.new(( half_w,        yt, zt))
        v_br = bm.verts.new(( half_w + 0.01, yb, zb))
        v_bl = bm.verts.new((-half_w - 0.01, yb, zb))
        rings.append((v_tl, v_tr, v_br, v_bl, vv))

    for i in range(n - 1):
        r0 = rings[i]
        r1 = rings[i + 1]
        v0, v1 = r0[4], r1[4]
        # Skip degenerate UV jump segments (used for invisible periodic seams at exact same Y,Z!)
        if abs(v1 - v0) > 0.45:
            continue
        # Top plush carpet face (normal +Z / +Y)
        ft = bm.faces.new((r0[0], r0[1], r1[1], r1[0]))
        ft.material_index = mat_idx
        ft.smooth = False
        for lp, uv in zip(ft.loops, [(0.0, v0), (1.0, v0), (1.0, v1), (0.0, v1)]):
            lp[uv_l].uv = uv
        # Left & right beveled side hems
        fl = bm.faces.new((r0[3], r0[0], r1[0], r1[3]))
        fl.material_index = mat_idx; fl.smooth = False
        for lp, uv in zip(fl.loops, [(0.02, v0), (0.0, v0), (0.0, v1), (0.02, v1)]):
            lp[uv_l].uv = uv
        fr = bm.faces.new((r0[1], r0[2], r1[2], r1[1]))
        fr.material_index = mat_idx; fr.smooth = False
        for lp, uv in zip(fr.loops, [(1.0, v0), (0.98, v0), (0.98, v1), (1.0, v1)]):
            lp[uv_l].uv = uv

    # End caps (south & north)
    for idx_e, rev in [(0, False), (-1, True)]:
        r = rings[idx_e]
        verts = [r[0], r[3], r[2], r[1]] if not rev else [r[1], r[2], r[3], r[0]]
        fe = bm.faces.new(verts)
        fe.material_index = mat_idx
        for lp in fe.loops:
            lp[uv_l].uv = (0.5, r[4])


def append_stair_profile(pts_out, y_start, z_start, n_steps, run, rise, v_start, v_end):
    """
    Append exact 1:1 stair runner profile conforming cleanly OVER marble bullnose nosing!
    Stair step i: tread top = z_start + (i+1)*rise, riser at y0 = y_start - i*run,
    marble bullnose protrudes to y0 + 0.06 at z_top - 0.03 -> carpet hugs y0 + 0.075 & z_top + 0.017!
    """
    # Compute total surface length per step for zero-stretch UV spacing
    step_arc = rise + 0.08 + run
    total_arc = n_steps * step_arc
    acc = 0.0
    for i in range(n_steps):
        y0 = y_start - i * run
        y1 = y_start - (i + 1) * run
        zb = z_start + i * rise
        zt = z_start + (i + 1) * rise
        # 1) Crease at bottom of riser
        pts_out.append((y0 + 0.024, zb + 0.017, v_start + (v_end - v_start) * (acc / total_arc)))
        # 2) Just under marble bullnose lip (clear of bullnose front at y0+0.06!)
        acc += rise * 0.72
        pts_out.append((y0 + 0.075, zt - 0.042, v_start + (v_end - v_start) * (acc / total_arc)))
        # 3) Rounded front crest of bullnose lip
        acc += rise * 0.28 + 0.04
        pts_out.append((y0 + 0.074, zt + 0.016, v_start + (v_end - v_start) * (acc / total_arc)))
        # 4) Back edge of bullnose onto flat tread
        acc += 0.04
        pts_out.append((y0 + 0.015, zt + 0.017, v_start + (v_end - v_start) * (acc / total_arc)))
        # 5) Back of tread meeting next riser crease
        acc += run
        pts_out.append((y1 + 0.024, zt + 0.017, v_start + (v_end - v_start) * (acc / total_arc)))


def add_gold_stair_rod(bm, uv_l, y_crease, z_crease, half_w, mat_idx=1):
    """Sleek continuous sculpted antique-gold stair rod with turned clasp collars & acorn finials (~60 tris/rod)!"""
    y_r = y_crease + 0.034
    z_r = z_crease + 0.035
    pts = [
        (Vector((-(half_w + 0.22), y_r, z_r)), 0.004),
        (Vector((-(half_w + 0.14), y_r, z_r)), 0.036),
        (Vector((-(half_w + 0.06), y_r, z_r)), 0.020),
        (Vector(( (half_w + 0.06), y_r, z_r)), 0.020),
        (Vector(( (half_w + 0.14), y_r, z_r)), 0.036),
        (Vector(( (half_w + 0.22), y_r, z_r)), 0.004),
    ]
    add_tube(bm, pts, segs=6, mat_idx=mat_idx, cap_start=False, cap_end=False, uv_l=uv_l)


# ==============================================================================
# 2. PROP_CARPETRUNNER_STAIRA.FBX (~1.1k tris, 1:1 Stairway_WharfToPlaza!)
# ==============================================================================
def build_carpet_runner_stair_a():
    clear_scene()
    mats = ["Mat_Carpet_Royal", "Mat_Sanctuary_Gold"]
    m_carp, m_gold = 0, 1
    bm = bmesh.new()
    uv_l = bm.loops.layers.uv.verify()

    half_w = 1.70  # EXACT 3.40m width!
    run, rise = 0.75, 0.20

    # Segment 1: South Wharf Extension (Y = +3.20 -> 0.0, Z = 0.017m) + Steps 0..3
    # Maps cleanly from South Golden Tassel End (v=0.0) -> end of first repeating bay block (v=0.944)!
    seg1 = [
        (3.20, 0.017, 0.000),
        (2.86, 0.017, 0.056),  # Golden bullion fringe & end bar!
        (1.40, 0.017, 0.270),
        (0.024, 0.017, 0.475),
    ]
    append_stair_profile(seg1, 0.0, 0.0, n_steps=4, run=run, rise=rise, v_start=0.475, v_end=0.944)
    build_carpet_strip_profile(bm, uv_l, seg1, half_w=half_w, thickness=0.014, mat_idx=m_carp)

    # Segment 2: Middle Steps 4..9 (exact periodic central bays v = 0.056 -> 0.944, invisible seam at step 4 crease!)
    seg2 = []
    append_stair_profile(seg2, -4 * run, 4 * rise, n_steps=6, run=run, rise=rise, v_start=0.056, v_end=0.944)
    build_carpet_strip_profile(bm, uv_l, seg2, half_w=half_w, thickness=0.014, mat_idx=m_carp)

    # Segment 3: Upper Steps 10..11 + North Plaza Extension (Y = -9.0 -> -11.40, Z = 2.417m) -> North Tassel End!
    seg3 = []
    append_stair_profile(seg3, -10 * run, 10 * rise, n_steps=2, run=run, rise=rise, v_start=0.056, v_end=0.440)
    seg3.extend([
        (-10.15, 2.417, 0.720),
        (-11.06, 2.417, 0.944),
        (-11.40, 2.417, 1.000),  # Golden bullion fringe & end bar on Plaza!
    ])
    build_carpet_strip_profile(bm, uv_l, seg3, half_w=half_w, thickness=0.014, mat_idx=m_carp)

    # 12 Sculpted Antique-Gold Stair Rods pinning the carpet into every riser-tread crease!
    for i in range(12):
        add_gold_stair_rod(bm, uv_l, y_crease=-i * run, z_crease=i * rise, half_w=half_w, mat_idx=m_gold)

    obj = finalize_with_custom_normals("Prop_CarpetRunner_StairA", bm, mats)
    return export_fbx([obj], os.path.join(ENV_DIR, "Prop_CarpetRunner_StairA.fbx"))


# ==============================================================================
# 3. PROP_CARPETRUNNER_STAIRB.FBX (~1.2k tris, 1:1 Stairway_GrandAscent + Medallion!)
# ==============================================================================
def build_carpet_runner_stair_b():
    clear_scene()
    mats = ["Mat_Carpet_Royal", "Mat_Sanctuary_Gold"]
    m_carp, m_gold = 0, 1
    bm = bmesh.new()
    uv_l = bm.loops.layers.uv.verify()

    half_w = 1.50  # EXACT 3.00m width!
    run, rise = 0.75, 0.20

    # 1) South Plaza Approach (Y = +2.00 -> 0.0, passes cleanly under Arch_PromenadeTriumph!) + Flight B1 (6 steps!)
    seg_b1 = [
        (2.00, 0.017, 0.000),
        (1.66, 0.017, 0.056),
        (0.80, 0.017, 0.180),
        (0.024, 0.017, 0.295),
    ]
    append_stair_profile(seg_b1, 0.0, 0.0, n_steps=6, run=run, rise=rise, v_start=0.295, v_end=0.944)
    # Short runner bridge into Mid-Landing Medallion (Y = -4.50 -> -4.72)
    seg_b1.append((-4.72, 1.217, 0.944))
    build_carpet_strip_profile(bm, uv_l, seg_b1, half_w=half_w, thickness=0.014, mat_idx=m_carp)

    # 2) Embroidered Circular Compass Medallion on Mid-Landing (center=(0, -5.70, 1.220), R=1.68m!)
    # Connects seamlessly across Y = -4.50..-6.90 (width 2.40m -> R=1.68m fits generously inside 10.2m landing & leaves clean bridge mouth!)
    # Wait: Mid-Landing Y runs -4.50 to -6.90 (length 2.40m), so R = 1.18m sits 100% flush ON the flat landing without overhanging Flight B1/B2!
    # Plus runner strip continues seamlessly under it from -4.50 to -6.90!
    mid_strip = [(-4.50, 1.216, 0.35), (-5.70, 1.216, 0.50), (-6.90, 1.216, 0.65)]
    build_carpet_strip_profile(bm, uv_l, mid_strip, half_w=half_w, thickness=0.013, mat_idx=m_carp)

    mc_y, mc_z = -5.70, 1.224
    r_med = 1.16  # 2.32m diameter circular embroidered medallion sitting flush inside 2.40m Mid-Landing!
    segs_m = 20
    v_center = bm.verts.new((0.0, mc_y, mc_z + 0.004))
    ring_top = []
    ring_bot = []
    for i in range(segs_m):
        a = (i / float(segs_m)) * 2.0 * math.pi
        ca, sa = math.cos(a), math.sin(a)
        ring_top.append(bm.verts.new((ca * r_med, mc_y + sa * r_med, mc_z)))
        ring_bot.append(bm.verts.new((ca * (r_med + 0.02), mc_y + sa * (r_med + 0.02), mc_z - 0.014)))
    for i in range(segs_m):
        ni = (i + 1) % segs_m
        a0 = (i / float(segs_m)) * 2.0 * math.pi
        a1 = (ni / float(segs_m)) * 2.0 * math.pi
        ft = bm.faces.new((v_center, ring_top[i], ring_top[ni]))
        ft.material_index = m_carp; ft.smooth = False
        # Map planarly onto the exact circular central compass medallion of Carpet_RoyalMeridian_Albedo.png!
        # Texture aspect is 1:2 (W=1024, H=2048); medallion center is (0.5, 0.5), radius = 0.22 in U, 0.11 in V!
        uv_c = (0.50, 0.50)
        uv_0 = (0.50 + math.cos(a0) * 0.225, 0.50 + math.sin(a0) * 0.1125)
        uv_1 = (0.50 + math.cos(a1) * 0.225, 0.50 + math.sin(a1) * 0.1125)
        for lp, uv in zip(ft.loops, [uv_c, uv_0, uv_1]):
            lp[uv_l].uv = uv
        fs = bm.faces.new((ring_bot[i], ring_bot[ni], ring_top[ni], ring_top[i]))
        fs.material_index = m_gold; fs.smooth = True
        for lp in fs.loops:
            lp[uv_l].uv = (0.5, 0.5)

    # Raised antique-gold bezel ring framing the circular Mid-Landing compass medallion!
    bezel_pts = []
    for i in range(segs_m + 1):
        a = (i / float(segs_m)) * 2.0 * math.pi
        bezel_pts.append((Vector((math.cos(a) * (r_med + 0.01), mc_y + math.sin(a) * (r_med + 0.01), mc_z + 0.006)), 0.024))
    add_tube(bm, bezel_pts, segs=6, mat_idx=m_gold, cap_start=False, cap_end=False, uv_l=uv_l)

    # 3) Flight B2 (6 steps: Y = -6.90 -> -11.40, Z = 1.20 -> 2.40m) + Clean Apron End before Zone 4 Battle Medallion!
    # Stops cleanly at local Blender Y = -12.15 (Unity Z = -7.65 -> clear before Battle Medallion at Z ~ -6.2!)
    seg_b2 = []
    append_stair_profile(seg_b2, -6.90, 1.20, n_steps=6, run=run, rise=rise, v_start=0.056, v_end=0.840)
    seg_b2.extend([
        (-11.82, 2.417, 0.944),
        (-12.15, 2.417, 1.000),  # Golden bullion fringe stopping cleanly on upper apron!
    ])
    build_carpet_strip_profile(bm, uv_l, seg_b2, half_w=half_w, thickness=0.014, mat_idx=m_carp)

    # 12 Sculpted Antique-Gold Stair Rods (6 on Flight B1 + 6 on Flight B2!)
    for i in range(6):
        add_gold_stair_rod(bm, uv_l, y_crease=-i * run,          z_crease=i * rise,          half_w=half_w, mat_idx=m_gold)
        add_gold_stair_rod(bm, uv_l, y_crease=-6.90 - i * run,   z_crease=1.20 + i * rise,   half_w=half_w, mat_idx=m_gold)

    obj = finalize_with_custom_normals("Prop_CarpetRunner_StairB", bm, mats)
    return export_fbx([obj], os.path.join(ENV_DIR, "Prop_CarpetRunner_StairB.fbx"))


# ==============================================================================
# 4. OVERLAY_TRIUMPHARCHDRAPES.FBX (~1.6k tris, EXACT Arch_PromenadeTriumph!)
# ==============================================================================
def build_overlay_triumph_arch_drapes():
    clear_scene()
    mats = ["Mat_Silk_Canopy", "Mat_Sanctuary_Gold", "Mat_Vine_Bougainvillea"]
    m_silk, m_gold, m_vine = 0, 1, 2
    bm = bmesh.new()
    uv_l = bm.loops.layers.uv.verify()
    vcol_l = bm.loops.layers.color.new("Col")
    cnorms = {}

    # Exact Arch_PromenadeTriumph geometry:
    # Pilasters at X = +-5.20, inner face at |X| = 4.64; spring_z = 3.60; arch_rx = 5.00, arch_rz = 3.00!
    spring_z = 3.60
    arch_rx, arch_rz = 5.00, 3.00

    # --- A. TWIN SLENDER ROYAL-SAPPHIRE BANNERS INSIDE OUTER PILASTERS (ZERO CENTER SIGHTLINE BLOCK!) ---
    # Each banner sits cleanly in |X| in [3.68, 4.46] -> center 7.36m stays 100% OPEN!
    for side in (-1.0, 1.0):
        x_in = side * 3.68
        x_out = side * 4.46
        x_mount = side * 4.68
        z_bar = 3.54
        z_bot = 1.12

        # Cantilevered antique-gold banner crossbar + spear finial + wall rosette mount + 3 suspension rings!
        add_tube(bm, [
            (Vector((x_mount,              0.0, z_bar)), 0.044),
            (Vector((x_in - side * 0.14,   0.0, z_bar)), 0.032),
            (Vector((x_in - side * 0.24,   0.0, z_bar)), 0.056),
            (Vector((x_in - side * 0.36,   0.0, z_bar)), 0.006),
        ], segs=8, mat_idx=m_gold, uv_l=uv_l, vcol_l=vcol_l, vcol_val=(0.0, 0.55, 0.5, 1.0))
        # Subtle ornate gilded bottom weighting tassel beads flanking banner corners
        for rx_frac in (0.15, 0.50, 0.85):
            rx = x_in + (x_out - x_in) * rx_frac
            add_lathe_gold(bm, (rx, 0.0, z_bar - 0.045), [(0.045, 0.0), (0.052, 0.045), (0.045, 0.090)],
                           segs=8, mat_idx=m_gold, uv_l=uv_l, vcol_l=vcol_l, vcol_val=(0.0, 0.55, 0.5, 1.0))

        # Slender pleated royal-sapphire silk banner (UV.y=1.0 top crossbar -> UV.y=0.0 scalloped gold tassel hem!)
        nu, nv = 10, 14
        grid = []
        for iv in range(nv + 1):
            tv = iv / float(nv)
            uv_v = 1.0 - tv
            z = z_bar * (1.0 - tv) + z_bot * tv
            # Gentle tapering elegance & soft vertical pleats
            taper = 1.0 - 0.08 * tv
            row = []
            for iu in range(nu + 1):
                tu = iu / float(nu)
                xm = 0.5 * (x_in + x_out)
                hw = 0.5 * abs(x_out - x_in) * taper
                x = xm + (tu - 0.5) * 2.0 * hw * side
                # Subtle organic cloth billow along Y
                y = 0.035 * math.sin(tu * math.pi * 4.0) * (0.25 + 0.75 * tv) + 0.06 * math.sin(tv * math.pi)
                v = bm.verts.new((x, y, z))
                wind_w = tv ** 1.35
                h_grad = max(0.0, min(1.0, (z - 1.0) / 3.0))
                row.append((v, tu * 0.5, uv_v, (wind_w, h_grad, 0.5, 1.0)))
            grid.append(row)

        for iv in range(nv):
            for iu in range(nu):
                a, b = grid[iv][iu], grid[iv][iu + 1]
                c, d = grid[iv + 1][iu + 1], grid[iv + 1][iu]
                verts = (a[0], d[0], c[0], b[0]) if side > 0 else (a[0], b[0], c[0], d[0])
                items = [a, d, c, b] if side > 0 else [a, b, c, d]
                f = bm.faces.new(verts)
                f.material_index = m_silk
                f.smooth = True
                for lp, it in zip(f.loops, items):
                    lp[uv_l].uv = (it[1], it[2])
                    lp[vcol_l] = it[3]

    # --- B. CASCADING IVY & BOUGAINVILLEA SHOULDER GARLANDS ON BOTH ARCH SHOULDERS! ---
    # Hugging extrados at ang in [10 deg .. 52 deg] (East) and [128 deg .. 170 deg] (West), both +Y & -Y faces!
    for side_idx, (deg_a, deg_b) in enumerate([(10.0, 52.0), (128.0, 170.0)]):
        for y_face in (-1.0, 1.0):
            # Arch shoulder garland hugging extrados rim (dy = y_face * 0.58)
            n_g = 11
            top_pts, drops, odirs = [], [], []
            for i in range(n_g):
                t = i / float(n_g - 1)
                rad = math.radians(deg_a + (deg_b - deg_a) * t)
                ca, sa = math.cos(rad), math.sin(rad)
                # Point slightly outside marble arch extrados
                px = ca * (arch_rx + 0.50)
                pz = spring_z + sa * (arch_rz + 0.50)
                py = y_face * 0.58
                top_pts.append(Vector((px, py, pz)))
                # Fuller cascading floral drape over the lower shoulder, tapering elegantly upward!
                end_taper = math.sin(t * math.pi)
                low_boost = (1.0 - t) if side_idx == 0 else t
                drops.append(0.55 + 0.65 * low_boost + 0.35 * end_taper)
                odirs.append(Vector((ca * 0.45, y_face * 0.88, 0.15)).normalized())
            add_vine_drape_sheet(
                bm, uv_l, vcol_l, cnorms, top_pts, drops, odirs,
                mat_idx=m_vine, rows=3, z_min_ref=2.5, z_max_ref=6.8,
                base_wind=0.06, max_wind=0.88, u_repeat=2.2, curl_out=0.14,
                warm_seed=401 + side_idx * 31 + (17 if y_face > 0 else 0)
            )

        # Lush pilaster cornice shoulder waterfall garlands & crowning extrados floral pillows!
        pil_sign = 1.0 if side_idx == 0 else -1.0
        px_c = pil_sign * 5.20
        rng_p = random.Random(450 + side_idx * 23)
        for k in range(18):
            ang_c = (k / 18.0) * 2.0 * math.pi
            # Skip inner opening face (where banner hangs)
            if pil_sign * math.cos(ang_c) < -0.55:
                continue
            cx = px_c + math.cos(ang_c) * rng_p.uniform(0.68, 0.84)
            cy = math.sin(ang_c) * rng_p.uniform(1.12, 1.32)
            add_vine_cluster_card(
                bm, uv_l, vcol_l, cnorms,
                center=(cx, cy, 3.82 - rng_p.uniform(0.0, 0.95)),
                out_dir=(math.cos(ang_c), math.sin(ang_c), 0.25), up_dir=(0, 0, 1),
                width=rng_p.uniform(0.80, 1.15), height=rng_p.uniform(0.75, 1.15),
                mat_idx=m_vine, z_min_ref=2.3, z_max_ref=4.5,
                wind_top=0.10, wind_bot=0.75, warm=rng_p.uniform(0.25, 0.85)
            )
        # Crown extrados bougainvillea blossom clusters arching gracefully up both arch shoulders!
        for k in range(26):
            t = (k + 0.5) / 26.0
            rad = math.radians(deg_a + (deg_b - deg_a) * t)
            ca, sa = math.cos(rad), math.sin(rad)
            px = ca * (arch_rx + 0.52 + rng_p.uniform(-0.08, 0.14))
            pz = spring_z + sa * (arch_rz + 0.52 + rng_p.uniform(-0.08, 0.14))
            py = rng_p.uniform(-0.62, 0.62)
            add_vine_cluster_card(
                bm, uv_l, vcol_l, cnorms,
                center=(px, py, pz),
                out_dir=(ca * 0.72, py * 0.85, sa * 0.72 + 0.35), up_dir=(0, 0, 1),
                width=rng_p.uniform(0.72, 1.05), height=rng_p.uniform(0.62, 0.92),
                mat_idx=m_vine, z_min_ref=3.0, z_max_ref=6.8,
                wind_top=0.12, wind_bot=0.48, warm=rng_p.uniform(0.20, 0.90),
                u_sub=(0.0, 1.0), v_sub=(0.25, 1.0)
            )

    obj = finalize_with_custom_normals("Overlay_TriumphArchDrapes", bm, mats, custom_norms_map=cnorms)
    return export_fbx([obj], os.path.join(ENV_DIR, "Overlay_TriumphArchDrapes.fbx"))


# ==============================================================================
# 5. OVERLAY_GAZEBOWISTERIACANOPY.FBX (~2.0k tris, EXACT Hero_MarbleGazebo!)
# ==============================================================================
def build_overlay_gazebo_wisteria_canopy():
    clear_scene()
    mats = ["Mat_Vine_Bougainvillea", "Mat_Silk_Canopy", "Mat_Sanctuary_Gold"]
    m_vine, m_silk, m_gold = 0, 1, 2
    bm = bmesh.new()
    uv_l = bm.loops.layers.uv.verify()
    vcol_l = bm.loops.layers.color.new("Col")
    cnorms = {}

    # Exact Hero_MarbleGazebo parameters from build_citadel_props_blender.py:
    # 6 columns at 0, 60, 120, 180, 240, 300 deg on col_r=3.28m, Z=0.24..3.62m!
    # Entablature ring Z=3.60..4.18m, outer R=3.66m; dome Z=4.16..5.48m!
    # Unity East (+X) = Blender -X (180 deg) -> leave East entrance bays (120..180 & 180..240) 100% OPEN!
    col_r = 3.28

    # --- A. LUSH CASCADING SAKURA/WISTERIA VINE CANOPY SPILLING OVER DOME CORNICE (360 DEG!) ---
    # 1) Outer cascading vine curtain spilling gracefully off the Z=4.18m cornice lip (R=3.74m)!
    n_ring = 36
    top_pts, drops, odirs = [], [], []
    for i in range(n_ring + 1):
        t = i / float(n_ring)
        ang = t * 2.0 * math.pi
        ca, sa = math.cos(ang), math.sin(ang)
        top_pts.append(Vector((ca * 3.74, sa * 3.74, 4.24)))
        # Lift vine tips politely over the open East approach (around 180 deg = -X_b) for clean doorway framing!
        east_fac = max(0.0, -ca)  # 1.0 right at East (180 deg), 0.0 on West half
        base_drop = 1.05 - 0.52 * (east_fac ** 1.6)
        undul = 0.28 * math.sin(ang * 6.0 + 0.4) + 0.16 * math.cos(ang * 11.0)
        drops.append(max(0.38, base_drop + undul))
        odirs.append(Vector((ca, sa, 0.08)).normalized())
    add_vine_drape_sheet(
        bm, uv_l, vcol_l, cnorms, top_pts, drops, odirs,
        mat_idx=m_vine, rows=3, z_min_ref=2.8, z_max_ref=5.0,
        base_wind=0.05, max_wind=0.95, u_repeat=8.0, curl_out=0.20, warm_seed=501
    )

    # 2) Inner-ring delicate hanging wisteria fringe peeking inside cornice (R=3.00m, Z=4.08m)
    top_in, drops_in, odirs_in = [], [], []
    for i in range(25):
        t = i / 24.0
        ang = t * 2.0 * math.pi
        ca, sa = math.cos(ang), math.sin(ang)
        top_in.append(Vector((ca * 2.98, sa * 2.98, 4.06)))
        east_fac = max(0.0, -ca)
        drops_in.append(max(0.28, 0.62 - 0.30 * east_fac + 0.18 * math.sin(ang * 6.0)))
        odirs_in.append(Vector((-ca, -sa, -0.05)).normalized())
    add_vine_drape_sheet(
        bm, uv_l, vcol_l, cnorms, top_in, drops_in, odirs_in,
        mat_idx=m_vine, rows=2, z_min_ref=3.0, z_max_ref=4.5,
        base_wind=0.05, max_wind=0.82, u_repeat=6.0, curl_out=0.10, warm_seed=523
    )

    # 3) Lush crowning sakura/wisteria foliage clusters spilling over the lower dome haunch (Z=4.22..4.88m)!
    rng_g = random.Random(557)
    for k in range(72):
        ang = (k / 72.0) * 2.0 * math.pi + rng_g.uniform(-0.08, 0.08)
        ca, sa = math.cos(ang), math.sin(ang)
        tier = k % 3
        if tier == 0:
            r_c, z_c = 3.72, 4.26
        elif tier == 1:
            r_c, z_c = 3.26, 4.60
        else:
            r_c, z_c = 3.84, 3.82 - (0.35 if ca > -0.3 else 0.0)
        add_vine_cluster_card(
            bm, uv_l, vcol_l, cnorms,
            center=(ca * r_c, sa * r_c, z_c + rng_g.uniform(-0.08, 0.10)),
            out_dir=(ca * 0.78, sa * 0.78, 0.62 if tier < 2 else 0.22), up_dir=(0, 0, 1),
            width=rng_g.uniform(0.88, 1.28), height=rng_g.uniform(0.72, 1.08),
            mat_idx=m_vine, z_min_ref=3.0, z_max_ref=5.2,
            wind_top=0.10, wind_bot=0.45 if tier < 2 else 0.78, warm=rng_g.uniform(0.20, 0.85),
            u_sub=(0.0, 1.0), v_sub=(0.18, 1.0)
        )

    # --- B. SHEER TIE-BACK CORNER SILK SWAGS ON 4 COLUMNS (LEAVING EAST ENTRANCE 100% OPEN!) ---
    # 4 flanking/rear bays get graceful upper catenary silk valances: (0..60), (60..120), (240..300), (300..360)!
    # East bays (120..180) and (180..240) stay 100% WIDE OPEN!
    z_rod = 3.54
    for deg0, deg1 in [(0, 60), (60, 120), (240, 300), (300, 360)]:
        a0 = math.radians(deg0 + 7.5)
        a1 = math.radians(deg1 - 7.5)
        nu, nv = 10, 3
        grid = []
        for iv in range(nv + 1):
            tv = iv / float(nv)
            uv_v = 1.0 - tv
            row = []
            for iu in range(nu + 1):
                tu = iu / float(nu)
                a = a0 + (a1 - a0) * tu
                z_bot_u = 3.28 - 0.42 * math.sin(tu * math.pi)  # dips cleanly to Z=2.86m!
                z = z_rod * (1.0 - tv) + z_bot_u * tv
                r = col_r - 0.04 + 0.045 * math.sin(tu * math.pi * 5.0) * tv + 0.04 * math.sin(tu * math.pi) * tv
                v = bm.verts.new((math.cos(a) * r, math.sin(a) * r, z))
                row.append((v, tu, uv_v, (tv ** 1.4, max(0.0, min(1.0, (z - 2.4) / 2.2)), 0.5, 1.0)))
            grid.append(row)
        for iv in range(nv):
            for iu in range(nu):
                a_v, b_v = grid[iv][iu], grid[iv][iu + 1]
                c_v, d_v = grid[iv + 1][iu + 1], grid[iv + 1][iu]
                f = bm.faces.new((a_v[0], d_v[0], c_v[0], b_v[0]))
                f.material_index = m_silk; f.smooth = True
                for lp, it in zip(f.loops, [a_v, d_v, c_v, b_v]):
                    lp[uv_l].uv = (it[1], it[2])
                    lp[vcol_l] = it[3]

    # 4 Gathered Tie-Back Corner Silk Drapes cinched with Gold Cords on Columns 60, 120, 240, 300 deg!
    # Notice: columns 120 & 240 tie BACK away from East entrance (toward 60 & 300), framing the East entry!
    tie_col_specs = [
        ( 60.0, -1.0),  # SW column -> sweeps gently toward 0 deg
        (120.0, -1.0),  # SE column -> sweeps BACK away from East entrance toward 60 deg!
        (240.0, +1.0),  # NE column -> sweeps BACK away from East entrance toward 300 deg!
        (300.0, +1.0),  # NW column -> sweeps gently toward 360/0 deg
    ]
    for col_deg, tang_sign in tie_col_specs:
        a_c = math.radians(col_deg)
        ca, sa = math.cos(a_c), math.sin(a_c)
        col_c = Vector((ca * col_r, sa * col_r, 0.0))
        rad_out = Vector((ca, sa, 0.0))
        tang_dir = Vector((-sa, ca, 0.0)) * tang_sign

        z_top_c, z_tie_c, z_bot_c = 3.54, 1.54, 0.42
        nu, nv = 6, 7
        grid_c = []
        for iv in range(nv + 1):
            tv = iv / float(nv)
            uv_v = 1.0 - tv
            z = z_top_c * (1.0 - tv) + z_bot_c * tv
            cinch = min(1.0, (abs(z - z_tie_c) / 1.35) ** 1.15)
            w_span = 0.20 + 0.48 * cinch
            c_shift = 0.30 + 0.22 * cinch
            row = []
            for iu in range(nu + 1):
                tu = iu / float(nu)
                pleat = 0.036 * math.sin(tu * math.pi * 4.0) * (0.35 + 0.65 * cinch)
                loc_t = c_shift + (tu - 0.35) * w_span
                loc_r = (tu - 0.5) * 0.22 + pleat - 0.05
                p = col_c + tang_dir * loc_t + rad_out * loc_r
                v = bm.verts.new((p.x, p.y, z))
                row.append((v, tu * 0.5, uv_v, ((0.1 + 0.65 * tv) * cinch, max(0.0, min(1.0, (z - 0.3) / 3.4)), 0.5, 1.0)))
            grid_c.append(row)

        for iv in range(nv):
            for iu in range(nu):
                a_v, b_v = grid_c[iv][iu], grid_c[iv][iu + 1]
                c_v, d_v = grid_c[iv + 1][iu + 1], grid_c[iv + 1][iu]
                f = bm.faces.new((a_v[0], d_v[0], c_v[0], b_v[0]))
                f.material_index = m_silk; f.smooth = True
                for lp, it in zip(f.loops, [a_v, d_v, c_v, b_v]):
                    lp[uv_l].uv = (it[1], it[2])
                    lp[vcol_l] = it[3]

        # Antique-gold tie-back cord cinching curtain against column at Z=1.54m + hanging gold tassel!
        cord_pts = []
        for s in range(11):
            ca_l = (s / 10.0) * 2.0 * math.pi
            p_c = col_c + tang_dir * (0.14 + 0.28 * math.cos(ca_l)) + rad_out * (0.28 * math.sin(ca_l))
            cord_pts.append((Vector((p_c.x, p_c.y, z_tie_c + 0.02 * math.cos(ca_l))), 0.022))
        add_tube(bm, cord_pts, segs=6, mat_idx=m_gold, cap_start=False, cap_end=False,
                 uv_l=uv_l, vcol_l=vcol_l, vcol_val=(0.0, 0.35, 0.5, 1.0))
        kp = col_c + tang_dir * 0.42 + rad_out * 0.10
        add_lathe_gold(bm, (kp.x, kp.y, z_tie_c - 0.28), [(0.045, 0.0), (0.032, 0.14), (0.040, 0.22), (0.018, 0.28)],
                       segs=8, mat_idx=m_gold, uv_l=uv_l, vcol_l=vcol_l, vcol_val=(0.12, 0.35, 0.5, 1.0))

    obj = finalize_with_custom_normals("Overlay_GazeboWisteriaCanopy", bm, mats, custom_norms_map=cnorms)
    return export_fbx([obj], os.path.join(ENV_DIR, "Overlay_GazeboWisteriaCanopy.fbx"))


# ==============================================================================
# 6. PROP_BALUSTRADEVINEDRAPE_A & B (~450 tris each, 3.2m HUGGING Z=0.94m RAIL!)
# ==============================================================================
def build_balustrade_vine_drape(variant_name, seed, asymmetric=False):
    clear_scene()
    mats = ["Mat_Vine_Bougainvillea"]
    bm = bmesh.new()
    uv_l = bm.loops.layers.uv.verify()
    vcol_l = bm.loops.layers.color.new("Col")
    cnorms = {}
    rng = random.Random(seed)

    # Exact balustrade handrail from build_citadel_terraces_blender.py:
    # Handrail cap centered at Z=0.94m (Z=0.875..1.005, Y in [-0.18, +0.18], gold top at Z=1.025m)!
    # Span: 3.20m along X (X in [-1.60, +1.60]), pivot at ground (0, 0, 0)!
    span = 3.20
    half_s = span * 0.5

    # 1) Front (+Y) cascading floral garland sheet hugging rail outer edge (Y=+0.21m, Z=1.03m)
    n_f = 16
    top_f, drop_f, odir_f = [], [], []
    for i in range(n_f):
        t = i / float(n_f - 1)
        x = -half_s + t * span
        env = math.sin(t * math.pi)
        if not asymmetric:
            # Variant A: Lush double-swag garland with generous twin hanging curtains!
            z_crest = 1.02 + 0.06 * env
            drop = 0.24 + 0.48 * env + 0.22 * abs(math.sin(t * math.pi * 2.0 + 0.3))
        else:
            # Variant B: Windswept asymmetric single-peak cascade trailing lower toward +X!
            skew = (t ** 0.72) * math.sin(t * math.pi)
            z_crest = 1.01 + 0.08 * skew
            drop = 0.22 + 0.66 * skew + 0.16 * math.sin(t * math.pi * 3.0)
        top_f.append(Vector((x, 0.21, z_crest)))
        drop_f.append(max(0.18, drop))
        odir_f.append(Vector((0.0, 1.0, 0.10)).normalized())
    add_vine_drape_sheet(
        bm, uv_l, vcol_l, cnorms, top_f, drop_f, odir_f,
        mat_idx=0, rows=4, z_min_ref=0.20, z_max_ref=1.18,
        base_wind=0.04, max_wind=0.92, u_repeat=1.6, curl_out=0.14, warm_seed=seed
    )

    # 2) Back (-Y) shorter cascading wrap sheet hugging inner rail edge (Y=-0.21m, Z=1.02m)
    n_b = 12
    top_b, drop_b, odir_b = [], [], []
    for i in range(n_b):
        t = i / float(n_b - 1)
        x = -half_s * 0.92 + t * (span * 0.92)
        env = math.sin(t * math.pi)
        drop = (0.18 + 0.34 * env) if not asymmetric else (0.16 + 0.40 * ((1.0 - t) ** 0.8) * env)
        top_b.append(Vector((x, -0.21, 1.01 + 0.05 * env)))
        drop_b.append(max(0.16, drop))
        odir_b.append(Vector((0.0, -1.0, 0.12)).normalized())
    add_vine_drape_sheet(
        bm, uv_l, vcol_l, cnorms, top_b, drop_b, odir_b,
        mat_idx=0, rows=3, z_min_ref=0.25, z_max_ref=1.18,
        base_wind=0.04, max_wind=0.78, u_repeat=1.4, curl_out=0.10, warm_seed=seed + 19
    )

    # 3) Lush crowning top-of-rail ivy & bougainvillea blossom clusters resting snugly over the Z=1.03m rail!
    n_top = 52  # ~450 tris total!
    for k in range(n_top):
        t = (k + 0.5) / float(n_top)
        x = -half_s * 0.95 + t * (span * 0.95) + rng.uniform(-0.04, 0.04)
        env = math.sin(t * math.pi)
        side_y = rng.uniform(-0.22, 0.24)
        z = 1.03 + 0.08 * env - abs(side_y) * 0.22 + rng.uniform(-0.03, 0.04)
        out_v = Vector((rng.uniform(-0.2, 0.2), side_y * 2.4, 0.72)).normalized()
        add_vine_cluster_card(
            bm, uv_l, vcol_l, cnorms,
            center=(x, side_y, z), out_dir=out_v, up_dir=(0, 0, 1),
            width=rng.uniform(0.38, 0.62) * (0.65 + 0.45 * env),
            height=rng.uniform(0.34, 0.54) * (0.65 + 0.45 * env),
            mat_idx=0, z_min_ref=0.25, z_max_ref=1.20,
            wind_top=0.08, wind_bot=0.35, warm=rng.uniform(0.20, 0.85),
            u_sub=((k % 3) * 0.25, (k % 3) * 0.25 + 0.50), v_sub=(0.30, 0.98)
        )

    # Extra hanging trailing blossom accent cards below main crest
    for k in range(14):
        t = (k + 1.0) / 15.0
        x = -half_s * 0.85 + t * (span * 0.85)
        env = math.sin(t * math.pi)
        sy = 0.25 if (k % 3 != 0) else -0.24
        z = 0.76 - 0.32 * env + rng.uniform(-0.08, 0.08)
        add_vine_cluster_card(
            bm, uv_l, vcol_l, cnorms,
            center=(x, sy, z), out_dir=(0.0, 1.0 if sy > 0 else -1.0, 0.15), up_dir=(0, 0, 1),
            width=rng.uniform(0.36, 0.52), height=rng.uniform(0.38, 0.56),
            mat_idx=0, z_min_ref=0.20, z_max_ref=1.18,
            wind_top=0.35, wind_bot=0.92, warm=rng.uniform(0.25, 0.90),
            u_sub=(0.15, 0.85), v_sub=(0.08, 0.85)
        )

    obj = finalize_with_custom_normals(variant_name, bm, mats, custom_norms_map=cnorms)
    return export_fbx([obj], os.path.join(ENV_DIR, f"{variant_name}.fbx"))


# ==============================================================================
# 7. VFX_SAKURAPETAL3D.FBX (8 tris, CURVED NOTCHED SAKURA PETAL, R=0.5m!)
# ==============================================================================
def build_vfx_sakura_petal_3d():
    clear_scene()
    mats = ["Mat_SakuraPetal"]
    bm = bmesh.new()
    uv_l = bm.loops.layers.uv.verify()

    # Centered cleanly at origin (0, 0, 0), radius ~0.50m (Y in [-0.50, +0.50], X in [-0.42, +0.42])!
    # Iconic cupped saucer curve (Z camber) + delicate heart-notched cherry blossom apex (+Y)!
    v_base   = bm.verts.new(( 0.00, -0.50,  0.05))  # Narrow stem base (curled gently up)
    v_mid_c  = bm.verts.new(( 0.00, -0.02, -0.05))  # Cupped center depression
    v_left1  = bm.verts.new((-0.34, -0.18,  0.02))  # Lower-left shoulder
    v_right1 = bm.verts.new(( 0.34, -0.18,  0.02))  # Lower-right shoulder
    v_left2  = bm.verts.new((-0.41,  0.24,  0.06))  # Wide upper-left lobe
    v_right2 = bm.verts.new(( 0.41,  0.24,  0.06))  # Wide upper-right lobe
    v_tip_l  = bm.verts.new((-0.18,  0.50,  0.09))  # Left apex lobe tip
    v_tip_r  = bm.verts.new(( 0.18,  0.50,  0.09))  # Right apex lobe tip
    v_notch  = bm.verts.new(( 0.00,  0.34,  0.03))  # Iconic sakura heart-notch cleft!

    # Exactly 8 clean triangles forming a smooth organic curved notched sakura petal!
    tris = [
        (v_base,  v_right1, v_mid_c),
        (v_base,  v_mid_c,  v_left1),
        (v_mid_c, v_right1, v_right2),
        (v_mid_c, v_left2,  v_left1),
        (v_mid_c, v_right2, v_tip_r),
        (v_mid_c, v_tip_r,  v_notch),
        (v_mid_c, v_notch,  v_tip_l),
        (v_mid_c, v_tip_l,  v_left2),
    ]
    uv_map = {
        v_base:   (0.50, 0.02),
        v_mid_c:  (0.50, 0.48),
        v_left1:  (0.16, 0.32),
        v_right1: (0.84, 0.32),
        v_left2:  (0.08, 0.74),
        v_right2: (0.92, 0.74),
        v_tip_l:  (0.32, 0.98),
        v_tip_r:  (0.68, 0.98),
        v_notch:  (0.50, 0.84),
    }
    for t_verts in tris:
        f = bm.faces.new(t_verts)
        f.material_index = 0
        f.smooth = True
        for lp in f.loops:
            lp[uv_l].uv = uv_map[lp.vert]

    obj = finalize_with_custom_normals("VFX_SakuraPetal3D", bm, mats, recalc_non_custom=True)
    return export_fbx([obj], os.path.join(ENV_DIR, "VFX_SakuraPetal3D.fbx"))


# ==============================================================================
# 8. VFX_SKYDOVE.FBX (~90 tris, UNITY +Z FORWARD, VCOL R=0 BODY -> 1 WINGTIPS!)
# ==============================================================================
def build_vfx_sky_dove():
    clear_scene()
    mats = ["Mat_SkyDove"]
    bm = bmesh.new()
    uv_l = bm.loops.layers.uv.verify()
    vcol_l = bm.loops.layers.color.new("Col")

    # EMPIRICALLY VERIFIED ORIENTATION:
    # Blender -Y -> Unity +Z (Forward!), Blender +Z -> Unity +Y (Up!), Blender +-X -> Wingspan!
    # So beak points toward -Y, tail points toward +Y, dorsal back faces +Z!

    # 1) Streamlined Stylized Anime Sea-Dove Body (6 axial stations, 4-point diamond cross-section -> ~44 tris!)
    # (y_pos, half_w, z_top, z_bot)
    body_stations = [
        (-0.44, 0.006,  0.032,  0.024),  # Delicate pointed beak tip (-Y = Unity +Z forward!)
        (-0.34, 0.044,  0.072,  0.008),  # Head crown
        (-0.22, 0.056,  0.070, -0.018),  # Graceful neck
        (-0.04, 0.112,  0.092, -0.072),  # Broad chest & wing shoulder
        ( 0.16, 0.076,  0.058, -0.038),  # Tapered lower torso
        ( 0.30, 0.038,  0.026, -0.010),  # Tail root
    ]
    rings = []
    for y_p, hw, zt, zb in body_stations:
        zm = 0.5 * (zt + zb)
        pts = [
            (0.0,  y_p, zt),
            ( hw,  y_p, zm + 0.06 * (zt - zb)),
            (0.0,  y_p, zb),
            (-hw,  y_p, zm + 0.06 * (zt - zb)),
        ]
        rings.append([bm.verts.new(p) for p in pts])

    v_beak_tip = bm.verts.new((0.0, -0.47, 0.028))
    for j in range(4):
        nj = (j + 1) % 4
        f = bm.faces.new((v_beak_tip, rings[0][nj], rings[0][j]))
        f.material_index = 0; f.smooth = True

    for k in range(len(rings) - 1):
        r0, r1 = rings[k], rings[k + 1]
        for j in range(4):
            nj = (j + 1) % 4
            f = bm.faces.new((r0[j], r0[nj], r1[nj], r1[j]))
            f.material_index = 0; f.smooth = True

    # 2) Fanned Wedge Dove Tail (Y = +0.30 -> +0.52, gently lifted) -> 8 tris!
    tail_r = rings[-1]
    t_l = bm.verts.new((-0.14, 0.50, 0.042))
    t_c = bm.verts.new(( 0.00, 0.54, 0.048))
    t_r = bm.verts.new(( 0.14, 0.50, 0.042))
    tail_faces = [
        (tail_r[0], tail_r[1], t_r),
        (tail_r[0], t_r, t_c),
        (tail_r[0], t_c, t_l),
        (tail_r[0], t_l, tail_r[3]),
        (tail_r[2], t_r, tail_r[1]),
        (tail_r[2], t_c, t_r),
        (tail_r[2], t_l, t_c),
        (tail_r[2], tail_r[3], t_l),
    ]
    for tv in tail_faces:
        f = bm.faces.new(tv)
        f.material_index = 0; f.smooth = True

    # 3) Sweeping Gull-Arched Cambered Wings (4 spanwise sections per side -> 16 tris/wing = 32 tris total!)
    # Smooth spanwise stations so BTB_SkyBirdFlap.shader bends wings in a silky arched arc!
    wing_half_span = 0.88
    # (x_abs, y_lead, y_trail, z_arch)
    wing_stations = [
        (0.085, -0.15,  0.11,  0.042),  # Wing root embedded cleanly in chest (R=0.0)
        (0.320, -0.18,  0.13,  0.095),  # Inner wing arching gracefully up
        (0.600, -0.11,  0.14,  0.075),  # Wrist / elbow sweep
        (0.880,  0.06,  0.16,  0.015),  # Sleek swept primary wingtip (R=1.0!)
    ]
    for side in (-1.0, 1.0):
        w_cols = []
        for xa, yl, yt, za in wing_stations:
            x = side * xa
            # 3-point cambered airfoil profile (leading edge, top camber crest, trailing edge)
            v_le = bm.verts.new((x, yl, za - 0.008))
            v_cr = bm.verts.new((x, 0.42 * yl + 0.58 * yt, za + 0.022 * (1.0 - 0.65 * (xa / wing_half_span))))
            v_te = bm.verts.new((x, yt, za - 0.012))
            w_cols.append((v_le, v_cr, v_te))
        for k in range(len(w_cols) - 1):
            c0, c1 = w_cols[k], w_cols[k + 1]
            # Upper airfoil faces (2 quads = 4 tris per station)
            if side > 0:
                f1 = bm.faces.new((c0[0], c1[0], c1[1], c0[1]))
                f2 = bm.faces.new((c0[1], c1[1], c1[2], c0[2]))
                # Thin underside closing quad (1 quad = 2 tris per station -> watertight sleek wing!)
                f3 = bm.faces.new((c0[2], c1[2], c1[0], c0[0]))
            else:
                f1 = bm.faces.new((c0[0], c0[1], c1[1], c1[0]))
                f2 = bm.faces.new((c0[1], c0[2], c1[2], c1[1]))
                f3 = bm.faces.new((c0[2], c0[0], c1[0], c1[2]))
            for f in (f1, f2, f3):
                f.material_index = 0
                f.smooth = True

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.normal_update()

    # Paint EXACT Vertex Color `Col` for BTB_SkyBirdFlap.shader:
    # R = 0.0 on body/head/tail -> smooth 0.0 .. 1.0 ramp from wing root (|x|=0.10) to wingtips (|x|=0.88)!
    # G = dorsal brightness (0.4 belly -> 1.0 back), B = 1.0, A = 1.0!
    for f in bm.faces:
        for lp in f.loops:
            co = lp.vert.co
            ax = abs(co.x)
            if ax <= 0.115:
                flap_r = 0.0
            else:
                t_w = max(0.0, min(1.0, (ax - 0.115) / (wing_half_span - 0.115)))
                flap_r = t_w ** 1.12  # Smooth natural hinge-to-tip arch!
            dorsal_g = max(0.35, min(1.0, (co.z + 0.08) / 0.18))
            lp[vcol_l] = (flap_r, dorsal_g, 1.0, 1.0)
            lp[uv_l].uv = (co.x / (2.0 * wing_half_span) + 0.5, (co.y + 0.5) / 1.05)

    obj = finalize_with_custom_normals("VFX_SkyDove", bm, mats, recalc_non_custom=False)
    return export_fbx([obj], os.path.join(ENV_DIR, "VFX_SkyDove.fbx"))


if __name__ == "__main__":
    print("=== BUILDING PHASE 2 CITADEL ARCHITECTURAL DRESSING, CARPETS & VFX MESHES ===")
    counts = {}
    counts["Overlay_ColonnadeCanopyVines.fbx"] = build_overlay_colonnade_canopy_vines()
    counts["Prop_CarpetRunner_StairA.fbx"]     = build_carpet_runner_stair_a()
    counts["Prop_CarpetRunner_StairB.fbx"]     = build_carpet_runner_stair_b()
    counts["Overlay_TriumphArchDrapes.fbx"]    = build_overlay_triumph_arch_drapes()
    counts["Overlay_GazeboWisteriaCanopy.fbx"] = build_overlay_gazebo_wisteria_canopy()
    counts["Prop_BalustradeVineDrape_A.fbx"]   = build_balustrade_vine_drape("Prop_BalustradeVineDrape_A", seed=701, asymmetric=False)
    counts["Prop_BalustradeVineDrape_B.fbx"]   = build_balustrade_vine_drape("Prop_BalustradeVineDrape_B", seed=733, asymmetric=True)
    counts["VFX_SakuraPetal3D.fbx"]            = build_vfx_sakura_petal_3d()
    counts["VFX_SkyDove.fbx"]                  = build_vfx_sky_dove()
    print("=== ALL 9 CITADEL DRESSING & VFX FBXs EXPORTED SUCCESSFULLY ===")
    for k, v in counts.items():
        print(f"  {k}: {v} tris")
