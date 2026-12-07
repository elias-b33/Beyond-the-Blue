r"""
Beyond the Blue — Phase 2 Stylized Anime Environmental Storytelling Props & Botanical Flora Builder
Blender 5.3 Python Script -> Exports all 15 FBX assets into Assets/_Project/Art/Environment/

Conventions:
- Blender Z-up, front facing -Y -> Exported via:
    bake_space_transform=True, axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE', colors_type='SRGB'
  so Blender +Z maps cleanly to Unity +Y and Blender -Y maps cleanly to Unity +Z.
- Botanical foliage & wind-swaying canopy/ivy assets use:
    * Clean [0..1] UVs per painterly leaf/blossom cluster card (matches Foliage_GachaLeaves.png)
    * Data-Transferred smooth spherical/dome/ellipsoid canopy normals (Blender 5.3 DATA_TRANSFER CUSTOM_NORMAL)
    * Vertex Color attribute 'Col' (BYTE_COLOR, CORNER domain, raw sRGB bytes):
        R = wind sway weight (0 anchored -> 1 max flutter)
        G = height/canopy shadow gradient (0 shaded interior/bottom -> 1 sunlit crown top)
        B = tip / blossom highlight accent (0..1)
- Architectural/craft props use clean world-scaled box/cylindrical UVs & chamfered top edges to trigger
  BTB_StylizedArchitecture's sunlit convex bevel highlights and MikkTSpace tangents.
- Material slot names match Unity's InstantiateEnvMesh exact named remap table verbatim.

Run with:
  "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" --background --python Tools/build_citadel_props_polish_blender.py
"""

import math
import os
import random

import bmesh
import bpy
from mathutils import Euler, Matrix, Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, ".."))
OUT_DIR = os.path.join(PROJECT_ROOT, "Assets", "_Project", "Art", "Environment")
os.makedirs(OUT_DIR, exist_ok=True)


# =============================================================================
# Core Scene, Material & Export Helpers
# =============================================================================

MAT_PREVIEW_SPECS = {
    "Mat_Sanctuary_Marble":   ((0.91, 0.88, 0.83, 1.0), 0.0,  0.42),
    "Mat_Sanctuary_Gold":     ((0.88, 0.69, 0.27, 1.0), 0.88, 0.28),
    "Mat_Sanctuary_Cliff":    ((0.49, 0.46, 0.43, 1.0), 0.0,  0.82),
    "Mat_Garden_Lawn":        ((0.36, 0.65, 0.34, 1.0), 0.0,  0.85),
    "Mat_Carpet_Royal":       ((0.13, 0.23, 0.56, 1.0), 0.0,  0.88),
    "Mat_Skiff_Wood":         ((0.43, 0.25, 0.14, 1.0), 0.0,  0.56),
    "Mat_Sanctuary_Crystal":  ((0.20, 0.84, 0.98, 1.0), 0.05, 0.14),
    "Mat_Chest_GoldBlue":     ((0.20, 0.36, 0.66, 1.0), 0.25, 0.38),
    "Mat_Silk_Canopy":        ((0.16, 0.33, 0.74, 1.0), 0.0,  0.62),
    "Mat_Vine_Bougainvillea": ((0.76, 0.38, 0.62, 1.0), 0.0,  0.65),
    "Mat_Fountain_Water":     ((0.18, 0.78, 0.88, 1.0), 0.0,  0.08),
    "Mat_TreeBark":           ((0.29, 0.18, 0.14, 1.0), 0.0,  0.86),
    "Mat_BlossomFoliage":     ((0.94, 0.58, 0.75, 1.0), 0.0,  0.62),
    "Mat_SanctuaryFoliage":   ((0.31, 0.67, 0.37, 1.0), 0.0,  0.64),
}


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def get_mat(name):
    mat = bpy.data.materials.get(name)
    if mat is not None:
        return mat
    mat = bpy.data.materials.new(name=name)
    col, met, rough = MAT_PREVIEW_SPECS.get(name, ((0.8, 0.8, 0.8, 1.0), 0.0, 0.5))
    mat.diffuse_color = col
    mat.metallic = met
    mat.roughness = rough
    if getattr(mat, "node_tree", None):
        bsdf = mat.node_tree.nodes.get("Principled BSDF")
        if bsdf:
            bsdf.inputs["Base Color"].default_value = col
            bsdf.inputs["Metallic"].default_value = met
            bsdf.inputs["Roughness"].default_value = rough
    return mat


def attach_materials(obj, mat_names):
    obj.data.materials.clear()
    for name in mat_names:
        obj.data.materials.append(get_mat(name))


def make_mesh_object(name, bm, mat_names, recalculate_normals=True):
    if recalculate_normals:
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    # Attach material slots BEFORE bm.to_mesh so Blender 5.3 preserves all polygon.material_index values!
    for mname in mat_names:
        mesh.materials.append(get_mat(mname))
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    return obj


def set_sharp_edges_by_angle(obj, angle_deg=44.0):
    """Preserve smooth curved surfaces while keeping crisp architectural bevels."""
    mesh = obj.data
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bm.edges.ensure_lookup_table()
    thresh = math.radians(angle_deg)
    for e in bm.edges:
        if len(e.link_faces) == 2:
            f0, f1 = e.link_faces[0], e.link_faces[1]
            if not f0.smooth or not f1.smooth:
                e.smooth = False
            else:
                ang = f0.normal.angle(f1.normal, 0.0)
                e.smooth = (ang <= thresh)
        else:
            e.smooth = False
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()


def count_tris(objs):
    total = 0
    for o in objs:
        if o.type == "MESH":
            total += sum(max(0, len(p.vertices) - 2) for p in o.data.polygons)
    return total


def export_fbx(objs, filename):
    filepath = os.path.join(OUT_DIR, filename)
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.export_scene.fbx(
        filepath=filepath,
        use_selection=True,
        bake_space_transform=True,
        axis_forward="-Z",
        axis_up="Y",
        mesh_smooth_type="FACE",
        use_mesh_modifiers=True,
        colors_type="SRGB",
        add_leaf_bones=False,
    )
    tris = count_tris(objs)
    mats = sorted(set(m.name for o in objs if o.type == "MESH" for m in o.data.materials if m))
    size_kb = os.path.getsize(filepath) / 1024.0
    print(f"[EXPORTED] {filename:34s} | {tris:5d} tris | {size_kb:6.1f} KB | mats={mats}")
    return {"file": filename, "tris": tris, "size_kb": size_kb, "mats": mats}


# =============================================================================
# Procedural BMesh Architectural & Botanical Sculpting Primitives
# =============================================================================

def ensure_uv(bm):
    return bm.loops.layers.uv.verify()


def box_project_faces(faces, uv_layer, scale=1.0, offset=(0.0, 0.0)):
    ox, oy = offset
    for f in faces:
        n = f.normal
        ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
        for loop in f.loops:
            co = loop.vert.co
            if az >= ax and az >= ay:
                u, v = co.x * scale + ox, co.y * scale + oy
            elif ax >= ay:
                u, v = co.y * scale + ox, co.z * scale + oy
            else:
                u, v = co.x * scale + ox, co.z * scale + oy
            loop[uv_layer].uv = (u, v)


def add_box(bm, center, size, mat_idx, rot=(0.0, 0.0, 0.0), bevel=0.0, bevel_segs=1,
            uv_scale=1.0, smooth=False):
    sx, sy, sz = size
    mat = (
        Matrix.Translation(Vector(center))
        @ Euler(rot, "XYZ").to_matrix().to_4x4()
        @ Matrix.Diagonal((sx, sy, sz, 1.0))
    )
    res = bmesh.ops.create_cube(bm, size=1.0, matrix=mat)
    verts = res["verts"]
    vset = set(verts)
    faces = [f for f in bm.faces if all(v in vset for v in f.verts)]
    edges = [e for e in bm.edges if e.verts[0] in vset and e.verts[1] in vset]

    if bevel > 0.0 and edges:
        max_b = min(sx, sy, sz) * 0.42
        b = min(bevel, max_b)
        bres = bmesh.ops.bevel(
            bm,
            geom=edges,
            offset=b,
            segments=bevel_segs,
            profile=0.5,
            affect="EDGES",
            clamp_overlap=True,
        )
        new_faces = [g for g in bres.get("faces", []) if isinstance(g, bmesh.types.BMFace)]
        faces = list(set(faces) | set(new_faces))

    uv_layer = ensure_uv(bm)
    valid_faces = []
    for f in faces:
        if f.is_valid:
            f.material_index = mat_idx
            f.smooth = smooth
            valid_faces.append(f)
    box_project_faces(valid_faces, uv_layer, scale=uv_scale)
    return valid_faces


def add_lathe(bm, profile, segs, mat_idx, center=(0.0, 0.0, 0.0), rot=(0.0, 0.0, 0.0),
              smooth=True, cap_bottom=True, cap_top=True, flute_amp=0.0, flute_count=0,
              uv_scale=1.0, phase_offset=0.0):
    """Revolve list of (radius, z) tuples around local Z with optional classical fluting."""
    uv_layer = ensure_uv(bm)
    xform = Matrix.Translation(Vector(center)) @ Euler(rot, "XYZ").to_matrix().to_4x4()

    rings = []
    cum_v = [0.0]
    for i in range(1, len(profile)):
        dr = profile[i][0] - profile[i - 1][0]
        dz = profile[i][1] - profile[i - 1][1]
        cum_v.append(cum_v[-1] + math.hypot(dr, dz))

    for rad, z in profile:
        ring = []
        for si in range(segs):
            ang = (2.0 * math.pi * si) / segs + phase_offset
            r_eff = rad
            if flute_amp != 0.0 and flute_count > 0 and rad > 0.01:
                r_eff = rad + flute_amp * math.cos(ang * flute_count)
            p = xform @ Vector((r_eff * math.cos(ang), r_eff * math.sin(ang), z))
            ring.append(bm.verts.new(p))
        rings.append(ring)

    faces = []
    avg_r = max(0.08, sum(r for r, _ in profile) / max(1, len(profile)))
    circum = 2.0 * math.pi * avg_r
    for ri in range(len(rings) - 1):
        r0, r1 = rings[ri], rings[ri + 1]
        v0 = cum_v[ri] * uv_scale
        v1 = cum_v[ri + 1] * uv_scale
        for si in range(segs):
            sn = (si + 1) % segs
            u0 = (si / segs) * circum * uv_scale
            u1 = ((si + 1) / segs) * circum * uv_scale
            try:
                f = bm.faces.new((r0[si], r0[sn], r1[sn], r1[si]))
                f.material_index = mat_idx
                f.smooth = smooth
                f.loops[0][uv_layer].uv = (u0, v0)
                f.loops[1][uv_layer].uv = (u1, v0)
                f.loops[2][uv_layer].uv = (u1, v1)
                f.loops[3][uv_layer].uv = (u0, v1)
                faces.append(f)
            except ValueError:
                pass

    if cap_bottom and profile[0][0] > 1e-4:
        try:
            f = bm.faces.new(list(reversed(rings[0])))
            f.material_index = mat_idx
            f.smooth = False
            box_project_faces([f], uv_layer, scale=uv_scale)
            faces.append(f)
        except ValueError:
            pass

    if cap_top and profile[-1][0] > 1e-4:
        try:
            f = bm.faces.new(rings[-1])
            f.material_index = mat_idx
            f.smooth = False
            box_project_faces([f], uv_layer, scale=uv_scale)
            faces.append(f)
        except ValueError:
            pass

    return faces


def add_cylinder(bm, p0, p1, r0, r1, segs, mat_idx, smooth=True, cap0=True, cap1=True, uv_scale=1.0):
    v0 = Vector(p0)
    v1 = Vector(p1)
    d = v1 - v0
    length = d.length
    if length < 1e-5:
        return []
    rot = d.normalized().to_track_quat("Z", "Y").to_euler("XYZ")
    return add_lathe(
        bm,
        [(r0, 0.0), (r1, length)],
        segs=segs,
        mat_idx=mat_idx,
        center=v0,
        rot=rot,
        smooth=smooth,
        cap_bottom=cap0,
        cap_top=cap1,
        uv_scale=uv_scale,
    )


def _parallel_frames(points, closed=False):
    """Rotation-minimizing frames along a 3D polyline (zero twist pinches)."""
    n = len(points)
    pts = [Vector(p) for p in points]
    tangents = []
    for i in range(n):
        if closed:
            t = pts[(i + 1) % n] - pts[(i - 1) % n]
        elif i == 0:
            t = pts[1] - pts[0]
        elif i == n - 1:
            t = pts[-1] - pts[-2]
        else:
            t = pts[i + 1] - pts[i - 1]
        if t.length < 1e-6:
            t = Vector((0.0, 0.0, 1.0))
        tangents.append(t.normalized())

    ref = Vector((0.0, 0.0, 1.0)) if abs(tangents[0].z) < 0.92 else Vector((1.0, 0.0, 0.0))
    u = tangents[0].cross(ref).normalized()
    v = tangents[0].cross(u).normalized()
    frames = [(tangents[0], u, v)]
    for i in range(1, n):
        t_prev, u_prev, _ = frames[-1]
        t_cur = tangents[i]
        rot_q = t_prev.rotation_difference(t_cur)
        u_cur = (rot_q @ u_prev)
        u_cur = (u_cur - t_cur * u_cur.dot(t_cur))
        if u_cur.length < 1e-6:
            alt = Vector((0.0, 0.0, 1.0)) if abs(t_cur.z) < 0.9 else Vector((1.0, 0.0, 0.0))
            u_cur = t_cur.cross(alt)
        u_cur.normalize()
        v_cur = t_cur.cross(u_cur).normalized()
        frames.append((t_cur, u_cur, v_cur))
    return pts, frames


def add_tube_path(bm, points, radii, segs, mat_idx, smooth=True, cap_start=True, cap_end=True,
                  uv_scale=1.0, closed=False, scale_v=1.0):
    """Sweep a circular/elliptical tube along points with smooth parallel-transport frames."""
    uv_layer = ensure_uv(bm)
    pts, frames = _parallel_frames(points, closed=closed)
    n = len(pts)
    rads = [float(radii)] * n if isinstance(radii, (int, float)) else list(radii)

    cum_l = [0.0]
    for i in range(1, n):
        cum_l.append(cum_l[-1] + (pts[i] - pts[i - 1]).length)

    rings = []
    for i in range(n):
        _, u, v = frames[i]
        r = rads[i]
        ring = []
        for s in range(segs):
            ang = 2.0 * math.pi * s / segs
            p = pts[i] + (u * math.cos(ang) + v * (math.sin(ang) * scale_v)) * r
            ring.append(bm.verts.new(p))
        rings.append(ring)

    faces = []
    avg_r = max(0.02, sum(rads) / max(1, len(rads)))
    circ = 2.0 * math.pi * avg_r
    end_idx = n if closed else n - 1
    for i in range(end_idx):
        i_next = (i + 1) % n
        r0, r1 = rings[i], rings[i_next]
        v0 = cum_l[i] * uv_scale
        v1 = (cum_l[i] + (pts[i_next] - pts[i]).length) * uv_scale
        for s in range(segs):
            sn = (s + 1) % segs
            u0 = (s / segs) * circ * uv_scale
            u1 = ((s + 1) / segs) * circ * uv_scale
            try:
                f = bm.faces.new((r0[s], r0[sn], r1[sn], r1[s]))
                f.material_index = mat_idx
                f.smooth = smooth
                f.loops[0][uv_layer].uv = (u0, v0)
                f.loops[1][uv_layer].uv = (u1, v0)
                f.loops[2][uv_layer].uv = (u1, v1)
                f.loops[3][uv_layer].uv = (u0, v1)
                faces.append(f)
            except ValueError:
                pass

    if not closed and cap_start and rads[0] > 1e-4:
        try:
            f = bm.faces.new(list(reversed(rings[0])))
            f.material_index = mat_idx
            f.smooth = False
            box_project_faces([f], uv_layer, scale=uv_scale)
            faces.append(f)
        except ValueError:
            pass
    if not closed and cap_end and rads[-1] > 1e-4:
        try:
            f = bm.faces.new(rings[-1])
            f.material_index = mat_idx
            f.smooth = False
            box_project_faces([f], uv_layer, scale=uv_scale)
            faces.append(f)
        except ValueError:
            pass
    return faces


def add_torus_ring(bm, center, major_r, minor_r, major_segs, minor_segs, mat_idx,
                   rot=(0.0, 0.0, 0.0), smooth=True, uv_scale=1.5):
    xform = Matrix.Translation(Vector(center)) @ Euler(rot, "XYZ").to_matrix().to_4x4()
    pts = []
    for i in range(major_segs):
        a = 2.0 * math.pi * i / major_segs
        pts.append(xform @ Vector((major_r * math.cos(a), major_r * math.sin(a), 0.0)))
    return add_tube_path(bm, pts, minor_r, minor_segs, mat_idx, smooth=smooth,
                         cap_start=False, cap_end=False, uv_scale=uv_scale, closed=True)


def add_rock_boulder(bm, center, radii, mat_idx, seed=1, subdivs=2, noise_amp=0.22,
                     flat_top=0.0, flat_bottom=0.0, rot=(0.0, 0.0, 0.0), uv_scale=0.6):
    """Stylized faceted anime limestone boulder with crisp chiseled planes."""
    rng = random.Random(seed)
    res = bmesh.ops.create_icosphere(bm, subdivisions=subdivs, radius=1.0)
    verts = res["verts"]
    vset = set(verts)
    rx, ry, rz = radii
    xform = Matrix.Translation(Vector(center)) @ Euler(rot, "XYZ").to_matrix().to_4x4()

    lobes = [(Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-1, 1))).normalized(),
              rng.uniform(0.6, 1.35)) for _ in range(6)]
    for v in verts:
        p = v.co.copy()
        disp = 0.0
        for d, w in lobes:
            proj = p.dot(d)
            if proj > 0.0:
                disp += (proj ** 2) * 0.14 * w
        n_jit = rng.uniform(-noise_amp, noise_amp)
        scale_f = 1.0 + disp * 0.45 + n_jit
        p.x *= rx * scale_f
        p.y *= ry * scale_f
        p.z *= rz * scale_f
        if flat_top > 0.0 and p.z > rz * (1.0 - flat_top):
            p.z = rz * (1.0 - flat_top) + (p.z - rz * (1.0 - flat_top)) * 0.25
        if flat_bottom > 0.0 and p.z < -rz * (1.0 - flat_bottom):
            p.z = -rz * (1.0 - flat_bottom) + (p.z + rz * (1.0 - flat_bottom)) * 0.15
        v.co = xform @ p

    faces = [f for f in bm.faces if all(v in vset for v in f.verts)]
    uv_layer = ensure_uv(bm)
    for f in faces:
        f.material_index = mat_idx
        f.smooth = False
    box_project_faces(faces, uv_layer, scale=uv_scale)
    return faces


def add_crystal_shard(bm, base_pos, height, radius, mat_idx, rot=(0.0, 0.0, 0.0), sides=6):
    """Faceted hexagonal anime crystal prism terminating in a crisp chisel tip."""
    xform = Matrix.Translation(Vector(base_pos)) @ Euler(rot, "XYZ").to_matrix().to_4x4()
    uv_layer = ensure_uv(bm)
    r_mid = radius * 1.12
    z_mid = height * 0.72
    bot = [bm.verts.new(xform @ Vector((radius * math.cos(2 * math.pi * i / sides),
                                        radius * math.sin(2 * math.pi * i / sides), 0.0))) for i in range(sides)]
    mid = [bm.verts.new(xform @ Vector((r_mid * math.cos(2 * math.pi * i / sides),
                                        r_mid * math.sin(2 * math.pi * i / sides), z_mid))) for i in range(sides)]
    tip = bm.verts.new(xform @ Vector((0.0, 0.0, height)))
    faces = []
    for i in range(sides):
        j = (i + 1) % sides
        f1 = bm.faces.new((bot[i], bot[j], mid[j], mid[i]))
        f2 = bm.faces.new((mid[i], mid[j], tip))
        for f in (f1, f2):
            f.material_index = mat_idx
            f.smooth = False
            faces.append(f)
    f_bot = bm.faces.new(list(reversed(bot)))
    f_bot.material_index = mat_idx
    f_bot.smooth = False
    faces.append(f_bot)
    box_project_faces(faces, uv_layer, scale=1.5)
    return faces


def add_foliage_card(bm, uv_layer, center, face_normal, width, height, roll=0.0,
                     cup_depth=0.04, mat_idx=0, flip_u=False, min_z=None):
    """Create a softly angled painterly leaf/blossom quad with full [0..1] UV map."""
    c = Vector(center)
    n = Vector(face_normal)
    if n.length < 1e-5:
        n = Vector((0.0, 0.0, 1.0))
    n.normalize()
    up_ref = Vector((0.0, 0.0, 1.0)) if abs(n.z) < 0.92 else Vector((1.0, 0.0, 0.0))
    right = up_ref.cross(n).normalized()
    up = n.cross(right).normalized()
    if roll != 0.0:
        cr, sr = math.cos(roll), math.sin(roll)
        right, up = right * cr + up * sr, -right * sr + up * cr

    hw, hh = width * 0.5, height * 0.5
    pts = [
        c - right * hw - up * hh - n * cup_depth,
        c + right * hw - up * hh + n * (cup_depth * 0.4),
        c + right * hw + up * hh - n * cup_depth,
        c - right * hw + up * hh + n * (cup_depth * 0.4),
    ]
    if min_z is not None:
        for p in pts:
            if p.z < min_z:
                p.z = min_z
    verts = [bm.verts.new(p) for p in pts]
    f = bm.faces.new(verts)
    f.material_index = mat_idx
    f.smooth = True
    u0, u1 = (1.0, 0.0) if flip_u else (0.0, 1.0)
    f.loops[0][uv_layer].uv = (u0, 0.0)
    f.loops[1][uv_layer].uv = (u1, 0.0)
    f.loops[2][uv_layer].uv = (u1, 1.0)
    f.loops[3][uv_layer].uv = (u0, 1.0)
    return f


def transfer_spherical_normals(target_obj, ref_ellipsoids):
    """Blender 5.3 Data-Transfer smooth spherical canopy normals from smooth ellipsoids."""
    ref_bm = bmesh.new()
    for center, radii in ref_ellipsoids:
        rx, ry, rz = radii
        mat = Matrix.Translation(Vector(center)) @ Matrix.Diagonal((rx, ry, rz, 1.0))
        bmesh.ops.create_icosphere(ref_bm, subdivisions=3, radius=1.0, matrix=mat)
    for f in ref_bm.faces:
        f.smooth = True
    bmesh.ops.recalc_face_normals(ref_bm, faces=ref_bm.faces)
    ref_mesh = bpy.data.meshes.new("_CanopyNormRef")
    ref_bm.to_mesh(ref_mesh)
    ref_bm.free()
    ref_obj = bpy.data.objects.new("_CanopyNormRef", ref_mesh)
    bpy.context.collection.objects.link(ref_obj)

    for p in target_obj.data.polygons:
        p.use_smooth = True

    mod = target_obj.modifiers.new(name="TransferCanopyNormals", type="DATA_TRANSFER")
    mod.object = ref_obj
    mod.use_loop_data = True
    mod.data_types_loops = {"CUSTOM_NORMAL"}
    mod.loop_mapping = "POLYINTERP_NEAREST"

    bpy.ops.object.select_all(action="DESELECT")
    target_obj.select_set(True)
    bpy.context.view_layer.objects.active = target_obj
    bpy.ops.object.modifier_apply(modifier=mod.name)

    bpy.data.objects.remove(ref_obj, do_unlink=True)
    bpy.data.meshes.remove(ref_mesh, do_unlink=True)


def transfer_profile_normals(target_obj, profile_pts, segs=22, center=(0.0, 0.0, 0.0)):
    """Transfer smooth normals from a revolved smooth silhouette (e.g. columnar cypress flame)."""
    ref_bm = bmesh.new()
    add_lathe(ref_bm, profile_pts, segs=segs, mat_idx=0, center=center, smooth=True,
              cap_bottom=True, cap_top=True)
    for f in ref_bm.faces:
        f.smooth = True
    bmesh.ops.recalc_face_normals(ref_bm, faces=ref_bm.faces)
    ref_mesh = bpy.data.meshes.new("_ProfileNormRef")
    ref_bm.to_mesh(ref_mesh)
    ref_bm.free()
    ref_obj = bpy.data.objects.new("_ProfileNormRef", ref_mesh)
    bpy.context.collection.objects.link(ref_obj)

    for p in target_obj.data.polygons:
        p.use_smooth = True

    mod = target_obj.modifiers.new(name="TransferProfileNormals", type="DATA_TRANSFER")
    mod.object = ref_obj
    mod.use_loop_data = True
    mod.data_types_loops = {"CUSTOM_NORMAL"}
    mod.loop_mapping = "POLYINTERP_NEAREST"

    bpy.ops.object.select_all(action="DESELECT")
    target_obj.select_set(True)
    bpy.context.view_layer.objects.active = target_obj
    bpy.ops.object.modifier_apply(modifier=mod.name)

    bpy.data.objects.remove(ref_obj, do_unlink=True)
    bpy.data.meshes.remove(ref_mesh, do_unlink=True)


def bake_vertex_colors(obj, color_fn, attr_name="Col"):
    """Bake exact 0..1 RGB values into CORNER BYTE_COLOR color_srgb for Unity IN.color."""
    mesh = obj.data
    ca = mesh.color_attributes.get(attr_name)
    if ca is None:
        ca = mesh.color_attributes.new(name=attr_name, type="BYTE_COLOR", domain="CORNER")
    uv_layer = mesh.uv_layers[0] if mesh.uv_layers else None
    for poly in mesh.polygons:
        for li in poly.loop_indices:
            vco = mesh.vertices[mesh.loops[li].vertex_index].co
            uv = uv_layer.data[li].uv if uv_layer else Vector((0.5, 0.5))
            r, g, b = color_fn(vco, uv)
            ca.data[li].color_srgb = (
                max(0.0, min(1.0, r)),
                max(0.0, min(1.0, g)),
                max(0.0, min(1.0, b)),
                1.0,
            )


# =============================================================================
# 1. Prop_CantileverTreeBalcony.fbx (~650 tris)
# =============================================================================

def build_cantilever_tree_balcony():
    clear_scene()
    mats = ["Mat_Sanctuary_Cliff", "Mat_Sanctuary_Marble", "Mat_Sanctuary_Gold", "Mat_Garden_Lawn"]
    M_CLIFF, M_MARBLE, M_GOLD, M_LAWN = 0, 1, 2, 3
    bm = bmesh.new()
    uv_layer = ensure_uv(bm)

    # 1) Curved classical marble retaining curb & cantilevered corbel lip (R ~1.72m, Z = -0.44..+0.13m)
    curb_profile = [
        (1.42, -0.42),
        (1.62, -0.22),
        (1.74, -0.02),
        (1.74,  0.10),
        (1.68,  0.14),
        (1.53,  0.14),
        (1.48,  0.04),
    ]
    add_lathe(bm, curb_profile, segs=14, mat_idx=M_MARBLE, smooth=True,
              cap_bottom=False, cap_top=False, uv_scale=0.65)

    # 6 sculptural marble cantilever corbel ribs + gold medallion bosses
    for i in range(6):
        ang = i * (2.0 * math.pi / 6.0) + math.pi / 6.0
        pts = [
            Vector((1.58 * math.cos(ang), 1.58 * math.sin(ang), -0.08)),
            Vector((1.42 * math.cos(ang), 1.42 * math.sin(ang), -0.36)),
            Vector((1.14 * math.cos(ang), 1.14 * math.sin(ang), -0.78)),
        ]
        add_tube_path(bm, pts, [0.14, 0.12, 0.07], segs=4, mat_idx=M_MARBLE,
                      smooth=False, uv_scale=0.8)
        add_box(bm, (1.72 * math.cos(ang), 1.72 * math.sin(ang), -0.03),
                (0.11, 0.11, 0.09), M_GOLD, rot=(0.0, 0.0, ang), uv_scale=1.5)

    # 2) Twin antique-gold horizontal molding bands wrapping the marble retaining ring
    add_torus_ring(bm, (0.0, 0.0,  0.08), 1.745, 0.026, 14, 4, M_GOLD, smooth=True, uv_scale=1.5)
    add_torus_ring(bm, (0.0, 0.0, -0.22), 1.630, 0.024, 14, 4, M_GOLD, smooth=True, uv_scale=1.5)

    # 3) Mossy rounded soil mound top (top soil right at Z=0.0m!)
    soil_profile = [
        (1.52, -0.04),
        (1.12,  0.00),
        (0.56,  0.04),
        (0.01,  0.055),
    ]
    add_lathe(bm, soil_profile, segs=12, mat_idx=M_LAWN, smooth=True,
              cap_bottom=False, cap_top=True, uv_scale=0.65)

    # 4) Faceted floating-island cliff crag extending down from Z=-0.30m to Z=-3.40m
    rng = random.Random(101)
    cliff_rings = [
        (-0.30, 1.56, 0.10),
        (-0.82, 1.40, 0.16),
        (-1.48, 1.06, 0.20),
        (-2.22, 0.64, 0.18),
        (-2.88, 0.30, 0.12),
    ]
    segs = 9
    rings = []
    for ri, (z, r, jitter) in enumerate(cliff_rings):
        ring = []
        for si in range(segs):
            ang = 2.0 * math.pi * si / segs + (ri * 0.28)
            r_j = r * (1.0 + rng.uniform(-jitter, jitter))
            z_j = z + rng.uniform(-0.10, 0.10) if ri > 0 else z
            ring.append(bm.verts.new(Vector((r_j * math.cos(ang), r_j * math.sin(ang), z_j))))
        rings.append(ring)
    tip_v = bm.verts.new(Vector((0.08, -0.06, -3.40)))
    cliff_faces = []
    for ri in range(len(rings) - 1):
        r0, r1 = rings[ri], rings[ri + 1]
        for si in range(segs):
            sn = (si + 1) % segs
            f = bm.faces.new((r0[sn], r0[si], r1[si], r1[sn]))
            f.material_index = M_CLIFF
            f.smooth = False
            cliff_faces.append(f)
    for si in range(segs):
        sn = (si + 1) % segs
        f = bm.faces.new((rings[-1][sn], rings[-1][si], tip_v))
        f.material_index = M_CLIFF
        f.smooth = False
        cliff_faces.append(f)
    box_project_faces(cliff_faces, uv_layer, scale=0.42)

    # 2 bold cantilevered side rock crags breaking circular symmetry cleanly
    add_rock_boulder(bm, (0.94, 0.62, -1.22), (0.68, 0.56, 0.74), M_CLIFF, seed=11, subdivs=1, uv_scale=0.45)
    add_rock_boulder(bm, (-0.98, -0.45, -1.58), (0.64, 0.58, 0.86), M_CLIFF, seed=12, subdivs=1, uv_scale=0.45)

    obj = make_mesh_object("Prop_CantileverTreeBalcony", bm, mats)
    set_sharp_edges_by_angle(obj, 42.0)
    return export_fbx([obj], "Prop_CantileverTreeBalcony.fbx")


# =============================================================================
# 2. Prop_MarbleBench_Curved.fbx (~650 tris)
# =============================================================================

def _add_curved_extrusion(bm, cross_section, r_center, arc_rad, segs, mat_idx,
                          smooth=True, uv_scale=1.0, cap_ends=True):
    uv_layer = ensure_uv(bm)
    rings = []
    n_cs = len(cross_section)
    for si in range(segs + 1):
        t = si / segs
        ang = (t - 0.5) * arc_rad
        sin_a, cos_a = math.sin(ang), math.cos(ang)
        ring = []
        for dr, z in cross_section:
            r = r_center + dr
            ring.append(bm.verts.new(Vector((r * sin_a, r * cos_a - r_center, z))))
        rings.append(ring)

    faces = []
    arc_len = r_center * arc_rad
    for si in range(segs):
        r0, r1 = rings[si], rings[si + 1]
        u0 = (si / segs) * arc_len * uv_scale
        u1 = ((si + 1) / segs) * arc_len * uv_scale
        for ci in range(n_cs):
            cn = (ci + 1) % n_cs
            f = bm.faces.new((r0[ci], r0[cn], r1[cn], r1[ci]))
            f.material_index = mat_idx
            f.smooth = smooth
            f.loops[0][uv_layer].uv = (u0, (ci / n_cs) * uv_scale)
            f.loops[1][uv_layer].uv = (u0, ((ci + 1) / n_cs) * uv_scale)
            f.loops[2][uv_layer].uv = (u1, ((ci + 1) / n_cs) * uv_scale)
            f.loops[3][uv_layer].uv = (u1, (ci / n_cs) * uv_scale)
            faces.append(f)

    if cap_ends:
        f_start = bm.faces.new(list(reversed(rings[0])))
        f_end = bm.faces.new(rings[-1])
        for f in (f_start, f_end):
            f.material_index = mat_idx
            f.smooth = False
            faces.append(f)
        box_project_faces([f_start, f_end], uv_layer, scale=uv_scale)
    return faces


def _add_bench_scroll_leg(bm, center, yaw, m_marble, m_gold):
    """Carved Okhema/Fontaine classical volute pedestal leg with paw plinth & gold scroll bosses."""
    rot_m = Matrix.Translation(Vector(center)) @ Euler((0.0, 0.0, yaw), "XYZ").to_matrix().to_4x4()
    add_box(bm, rot_m @ Vector((0.0, 0.0, 0.036)), (0.20, 0.56, 0.072), m_marble,
            rot=(0.0, 0.0, yaw), uv_scale=1.2)
    add_box(bm, rot_m @ Vector((0.0, 0.0, 0.215)), (0.14, 0.36, 0.29), m_marble,
            rot=(0.0, 0.0, yaw), uv_scale=1.2)
    add_box(bm, rot_m @ Vector((0.0, 0.0, 0.082)), (0.18, 0.45, 0.024), m_gold,
            rot=(0.0, 0.0, yaw), uv_scale=1.8)
    for sy in (-0.23, 0.23):
        add_cylinder(
            bm,
            rot_m @ Vector((-0.095, sy, 0.285)),
            rot_m @ Vector(( 0.095, sy, 0.285)),
            0.078, 0.078, segs=7, mat_idx=m_marble, smooth=True, uv_scale=1.4,
        )
        add_cylinder(
            bm,
            rot_m @ Vector((-0.106, sy, 0.285)),
            rot_m @ Vector(( 0.106, sy, 0.285)),
            0.044, 0.044, segs=6, mat_idx=m_gold, smooth=True, uv_scale=2.0,
        )


def _add_gold_tassel(bm, top_pos, mat_idx, length=0.115):
    profile = [
        (0.028, -length),
        (0.014, -length * 0.32),
        (0.020, -length * 0.16),
        (0.008,  0.0),
    ]
    add_lathe(bm, profile, segs=5, mat_idx=mat_idx, center=Vector(top_pos), smooth=True, uv_scale=3.0)


def build_marble_bench_curved():
    clear_scene()
    mats = ["Mat_Sanctuary_Marble", "Mat_Sanctuary_Gold", "Mat_Carpet_Royal"]
    M_MARBLE, M_GOLD, M_CARPET = 0, 1, 2
    bm = bmesh.new()

    r_center = 3.80
    arc_rad = math.radians(36.0)  # arc length ~2.39m

    # 1) Carved chamfered alabaster marble bench deck (Z=0.35..0.445m)
    seat_cs = [
        (-0.33, 0.375),
        (-0.33, 0.425),
        (-0.30, 0.448),
        ( 0.30, 0.448),
        ( 0.33, 0.425),
        ( 0.33, 0.375),
        ( 0.26, 0.348),
        (-0.26, 0.348),
    ]
    _add_curved_extrusion(bm, seat_cs, r_center, arc_rad, segs=8, mat_idx=M_MARBLE,
                          smooth=True, uv_scale=0.8)

    # 2) Inlaid antique-gold trim strips along front & back fascia
    for dr in (-0.336, 0.336):
        trim_cs = [(dr - 0.010, 0.386), (dr + 0.010, 0.386), (dr + 0.010, 0.414), (dr - 0.010, 0.414)]
        _add_curved_extrusion(bm, trim_cs, r_center, arc_rad * 0.99, segs=7, mat_idx=M_GOLD,
                              smooth=True, uv_scale=1.5, cap_ends=False)

    # 3) Two sculpted classical volute scroll legs + slender gilded stretcher
    leg_angles = (-arc_rad * 0.37, arc_rad * 0.37)
    for ang in leg_angles:
        _add_bench_scroll_leg(bm, (r_center * math.sin(ang), r_center * math.cos(ang) - r_center, 0.0),
                              -ang, M_MARBLE, M_GOLD)
    stretcher_pts = [
        Vector((r_center * math.sin(a), r_center * math.cos(a) - r_center, 0.16))
        for a in (leg_angles[0] + (leg_angles[1] - leg_angles[0]) * (i / 4.0) for i in range(5))
    ]
    add_tube_path(bm, stretcher_pts, 0.022, segs=4, mat_idx=M_GOLD, smooth=True, uv_scale=2.0)

    # 4) Plush royal-sapphire tufted velvet cushion (seat height ~0.48-0.52m!)
    uv_layer = ensure_uv(bm)
    segs_c = 10
    c_cs_base = [
        (-0.255, 0.448),
        (-0.272, 0.484),
        (-0.215, 0.514),
        ( 0.000, 0.524),
        ( 0.215, 0.514),
        ( 0.272, 0.484),
        ( 0.255, 0.448),
    ]
    cush_arc = arc_rad * 0.88
    rings = []
    for si in range(segs_c + 1):
        t = si / segs_c
        ang = (t - 0.5) * cush_arc
        tuft_wave = 0.012 * abs(math.sin(t * 5.0 * math.pi))
        end_taper = math.sin(t * math.pi) ** 0.35
        sin_a, cos_a = math.sin(ang), math.cos(ang)
        ring = []
        for ci, (dr, z) in enumerate(c_cs_base):
            r = r_center + dr * (0.94 + 0.06 * end_taper)
            z_off = (z - 0.448) * (0.72 + 0.28 * end_taper) + (tuft_wave if ci in (2, 3, 4) else 0.0)
            ring.append(bm.verts.new(Vector((r * sin_a, r * cos_a - r_center, 0.448 + z_off))))
        rings.append(ring)

    for si in range(segs_c):
        r0, r1 = rings[si], rings[si + 1]
        for ci in range(len(c_cs_base) - 1):
            f = bm.faces.new((r0[ci], r0[ci + 1], r1[ci + 1], r1[ci]))
            f.material_index = M_CARPET
            f.smooth = True
            f.loops[0][uv_layer].uv = ((si / segs_c) * 2.2, ci / 6.0)
            f.loops[1][uv_layer].uv = ((si / segs_c) * 2.2, (ci + 1) / 6.0)
            f.loops[2][uv_layer].uv = (((si + 1) / segs_c) * 2.2, (ci + 1) / 6.0)
            f.loops[3][uv_layer].uv = (((si + 1) / segs_c) * 2.2, ci / 6.0)
    for cap_ring, rev in ((rings[0], True), (rings[-1], False)):
        f = bm.faces.new(list(reversed(cap_ring)) if rev else cap_ring)
        f.material_index = M_CARPET
        f.smooth = True
        box_project_faces([f], uv_layer, scale=1.5)

    # 4 hanging gold corner tassels + 3 inlaid gold tuft buttons
    for s_ang in (-0.5, 0.5):
        ang = s_ang * cush_arc
        for dr in (-0.26, 0.26):
            r = r_center + dr
            _add_gold_tassel(bm, (r * math.sin(ang), r * math.cos(ang) - r_center, 0.468), M_GOLD, 0.12)
    for k in (-0.30, 0.0, 0.30):
        ang = k * cush_arc
        add_box(bm, (r_center * math.sin(ang), r_center * math.cos(ang) - r_center, 0.518),
                (0.036, 0.036, 0.016), M_GOLD, rot=(0.0, 0.0, -ang), uv_scale=3.0)

    obj = make_mesh_object("Prop_MarbleBench_Curved", bm, mats)
    set_sharp_edges_by_angle(obj, 45.0)
    return export_fbx([obj], "Prop_MarbleBench_Curved.fbx")


# =============================================================================
# 3. Prop_MarbleBench_Straight.fbx (~500 tris)
# =============================================================================

def build_marble_bench_straight():
    clear_scene()
    mats = ["Mat_Sanctuary_Marble", "Mat_Sanctuary_Gold", "Mat_Carpet_Royal"]
    M_MARBLE, M_GOLD, M_CARPET = 0, 1, 2
    bm = bmesh.new()
    uv_layer = ensure_uv(bm)

    # 1) Carved chamfered alabaster marble bench deck (2.40m x 0.65m, Z=0.35..0.448m)
    add_box(bm, (0.0, 0.0, 0.408), (2.40, 0.65, 0.080), M_MARBLE, bevel=0.018, uv_scale=0.8)
    add_box(bm, (0.0, 0.0, 0.354), (2.18, 0.54, 0.034), M_MARBLE, uv_scale=0.8)

    # 2) Inlaid antique-gold trim molding wrapping front, back & ends + center medallion
    add_box(bm, (0.0, -0.328, 0.400), (2.36, 0.016, 0.026), M_GOLD, uv_scale=1.6)
    add_box(bm, (0.0,  0.328, 0.400), (2.36, 0.016, 0.026), M_GOLD, uv_scale=1.6)
    for sx in (-1.202, 1.202):
        add_box(bm, (sx, 0.0, 0.400), (0.016, 0.62, 0.026), M_GOLD, uv_scale=1.6)
    add_box(bm, (0.0, -0.28, 0.352), (0.18, 0.04, 0.06), M_GOLD, uv_scale=2.0)

    # 3) Two sculpted classical volute scroll legs + gold stretcher
    for sx in (-0.86, 0.86):
        _add_bench_scroll_leg(bm, (sx, 0.0, 0.0), 0.0, M_MARBLE, M_GOLD)
    add_cylinder(bm, (-0.80, 0.0, 0.16), (0.80, 0.0, 0.16), 0.020, 0.020, segs=5, mat_idx=M_GOLD, smooth=True)

    # 4) Plush tufted royal-sapphire velvet cushion (Z=0.448..0.522m, seat height ~0.48m!)
    segs_x = 8
    c_cs = [
        (-0.255, 0.448),
        (-0.270, 0.484),
        (-0.212, 0.514),
        ( 0.000, 0.524),
        ( 0.212, 0.514),
        ( 0.270, 0.484),
        ( 0.255, 0.448),
    ]
    rings = []
    half_len = 1.06
    for si in range(segs_x + 1):
        t = si / segs_x
        x = (t * 2.0 - 1.0) * half_len
        tuft_wave = 0.012 * abs(math.sin(t * 4.0 * math.pi))
        end_taper = math.sin(t * math.pi) ** 0.35
        ring = []
        for ci, (y, z) in enumerate(c_cs):
            z_off = (z - 0.448) * (0.72 + 0.28 * end_taper) + (tuft_wave if ci in (2, 3, 4) else 0.0)
            ring.append(bm.verts.new(Vector((x, y * (0.94 + 0.06 * end_taper), 0.448 + z_off))))
        rings.append(ring)

    for si in range(segs_x):
        r0, r1 = rings[si], rings[si + 1]
        for ci in range(len(c_cs) - 1):
            f = bm.faces.new((r0[ci], r0[ci + 1], r1[ci + 1], r1[ci]))
            f.material_index = M_CARPET
            f.smooth = True
            f.loops[0][uv_layer].uv = ((si / segs_x) * 2.2, ci / 6.0)
            f.loops[1][uv_layer].uv = ((si / segs_x) * 2.2, (ci + 1) / 6.0)
            f.loops[2][uv_layer].uv = (((si + 1) / segs_x) * 2.2, (ci + 1) / 6.0)
            f.loops[3][uv_layer].uv = (((si + 1) / segs_x) * 2.2, ci / 6.0)
    for cap_ring, rev in ((rings[0], True), (rings[-1], False)):
        f = bm.faces.new(list(reversed(cap_ring)) if rev else cap_ring)
        f.material_index = M_CARPET
        f.smooth = True
        box_project_faces([f], uv_layer, scale=1.5)

    for sx in (-1.05, 1.05):
        for sy in (-0.255, 0.255):
            _add_gold_tassel(bm, (sx, sy, 0.468), M_GOLD, 0.12)
    for bx in (-0.53, 0.0, 0.53):
        add_box(bm, (bx, 0.0, 0.518), (0.036, 0.036, 0.016), M_GOLD, uv_scale=3.0)

    obj = make_mesh_object("Prop_MarbleBench_Straight", bm, mats)
    set_sharp_edges_by_angle(obj, 45.0)
    return export_fbx([obj], "Prop_MarbleBench_Straight.fbx")


# =============================================================================
# 4. Prop_ArchivistStation.fbx (~1.8k tris)
# =============================================================================

def _add_book(bm, pos, size, yaw, m_cover, m_pages, m_gold):
    w, d, h = size
    add_box(bm, pos, (w, d, h), m_cover, rot=(0.0, 0.0, yaw), uv_scale=2.0)
    rot_m = Matrix.Translation(Vector(pos)) @ Euler((0.0, 0.0, yaw), "XYZ").to_matrix().to_4x4()
    add_box(bm, rot_m @ Vector((0.008, 0.0, 0.0)), (w * 0.94, d * 0.92, h * 0.78), m_pages,
            rot=(0.0, 0.0, yaw), uv_scale=2.0)
    for sy in (-d * 0.26, d * 0.26):
        add_box(bm, rot_m @ Vector((-w * 0.49, sy, 0.0)), (0.014, 0.022, h * 1.04), m_gold,
                rot=(0.0, 0.0, yaw), uv_scale=3.0)


def build_archivist_station():
    clear_scene()
    mats = [
        "Mat_Sanctuary_Marble",
        "Mat_Skiff_Wood",
        "Mat_Sanctuary_Gold",
        "Mat_Carpet_Royal",
        "Mat_Sanctuary_Crystal",
    ]
    M_MARBLE, M_WOOD, M_GOLD, M_CARPET, M_CRYSTAL = 0, 1, 2, 3, 4
    bm = bmesh.new()
    uv_layer = ensure_uv(bm)

    # 1) Circular woven cobalt-and-gold scholar rug underneath (R=1.26m, Z=0..0.022m)
    add_lathe(bm, [(1.26, 0.0), (1.26, 0.016), (1.20, 0.022)], segs=18, mat_idx=M_CARPET,
              smooth=True, cap_bottom=True, cap_top=True, uv_scale=0.9)
    add_torus_ring(bm, (0.0, 0.0, 0.022), 1.12, 0.012, 16, 4, M_GOLD, smooth=True, uv_scale=2.0)
    add_torus_ring(bm, (0.0, 0.0, 0.022), 0.76, 0.008, 14, 4, M_GOLD, smooth=True, uv_scale=2.0)

    # 2) Carved marble & walnut angled reading lectern (center X=0.0, Y=0.12)
    lx, ly = 0.0, 0.12
    add_lathe(bm, [(0.38, 0.02), (0.38, 0.09), (0.33, 0.14), (0.23, 0.21)],
              segs=8, mat_idx=M_MARBLE, center=(lx, ly, 0.0), smooth=False, uv_scale=1.1)
    add_lathe(bm, [(0.16, 0.21), (0.14, 0.56), (0.15, 0.88), (0.22, 0.94)],
              segs=10, mat_idx=M_MARBLE, center=(lx, ly, 0.0), smooth=True,
              flute_amp=0.011, flute_count=10, uv_scale=1.2)
    add_torus_ring(bm, (lx, ly, 0.23), 0.175, 0.022, 10, 4, M_GOLD, smooth=True)
    add_torus_ring(bm, (lx, ly, 0.89), 0.185, 0.024, 10, 4, M_GOLD, smooth=True)

    for sx in (-0.28, 0.28):
        bpts = [
            Vector((lx + sx * 0.45, ly, 0.74)),
            Vector((lx + sx * 0.92, ly - 0.03, 0.86)),
            Vector((lx + sx * 1.15, ly - 0.06, 1.00)),
        ]
        add_tube_path(bm, bpts, [0.024, 0.020, 0.018], segs=4, mat_idx=M_GOLD, smooth=True)

    tilt = math.radians(24.0)
    desk_c = Vector((lx, ly - 0.02, 1.06))
    desk_m = Matrix.Translation(desk_c) @ Euler((tilt, 0.0, 0.0), "XYZ").to_matrix().to_4x4()
    add_box(bm, desk_c, (0.90, 0.58, 0.048), M_WOOD, rot=(tilt, 0.0, 0.0), bevel=0.010, uv_scale=1.4)
    add_box(bm, desk_m @ Vector((0.0, -0.265, 0.042)), (0.86, 0.028, 0.038), M_GOLD,
            rot=(tilt, 0.0, 0.0), uv_scale=2.0)
    for sx in (-0.42, 0.42):
        for sy in (-0.26, 0.26):
            add_box(bm, desk_m @ Vector((sx, sy, 0.026)), (0.065, 0.065, 0.012), M_GOLD,
                    rot=(tilt, 0.0, 0.0), uv_scale=2.5)

    # 3) Open illuminated celestial codex
    add_box(bm, desk_m @ Vector((-0.18, 0.02, 0.042)), (0.34, 0.42, 0.014), M_WOOD, rot=(tilt, 0.0, 0.0), uv_scale=2.0)
    add_box(bm, desk_m @ Vector(( 0.18, 0.02, 0.042)), (0.34, 0.42, 0.014), M_WOOD, rot=(tilt, 0.0, 0.0), uv_scale=2.0)
    page_xs = [-0.32, -0.21, -0.09, 0.0, 0.09, 0.21, 0.32]
    page_zs = [0.056, 0.088, 0.092, 0.055, 0.092, 0.088, 0.056]
    p_rows = [[bm.verts.new(desk_m @ Vector((px, py, pz))) for px, pz in zip(page_xs, page_zs)] for py in (-0.17, 0.21)]
    for i in range(len(page_xs) - 1):
        f = bm.faces.new((p_rows[0][i], p_rows[0][i + 1], p_rows[1][i + 1], p_rows[1][i]))
        f.material_index = M_MARBLE
        f.smooth = True
        f.loops[0][uv_layer].uv = (i / 6.0, 0.0)
        f.loops[1][uv_layer].uv = ((i + 1) / 6.0, 0.0)
        f.loops[2][uv_layer].uv = ((i + 1) / 6.0, 1.0)
        f.loops[3][uv_layer].uv = (i / 6.0, 1.0)
    add_box(bm, desk_m @ Vector((0.16, 0.04, 0.095)), (0.11, 0.11, 0.008), M_CRYSTAL,
            rot=(tilt, 0.0, math.radians(45)), uv_scale=2.5)
    rib_pts = [
        desk_m @ Vector((0.0, 0.02, 0.062)),
        desk_m @ Vector((0.02, -0.20, 0.060)),
        desk_m @ Vector((0.03, -0.32, -0.08)),
    ]
    add_tube_path(bm, rib_pts, 0.013, segs=4, mat_idx=M_CARPET, smooth=True, scale_v=0.35)

    # 4) Stacked leather-bound tomes beside base
    _add_book(bm, (-0.64, 0.22, 0.056), (0.34, 0.26, 0.068),  0.18, M_WOOD,   M_MARBLE, M_GOLD)
    _add_book(bm, (-0.62, 0.21, 0.120), (0.30, 0.24, 0.060), -0.12, M_CARPET, M_MARBLE, M_GOLD)
    _add_book(bm, (-0.65, 0.23, 0.176), (0.27, 0.21, 0.052),  0.34, M_WOOD,   M_MARBLE, M_GOLD)
    _add_book(bm, (-0.34, 0.44, 0.052), (0.28, 0.22, 0.060), -0.45, M_CARPET, M_MARBLE, M_GOLD)
    _add_book(bm, (-0.35, 0.43, 0.106), (0.24, 0.19, 0.048),  0.08, M_WOOD,   M_MARBLE, M_GOLD)

    # 5) Brass scroll basket filled with rolled star-scrolls
    bx, by = 0.64, 0.24
    bask_prof = [(0.16, 0.022), (0.20, 0.20), (0.23, 0.40), (0.20, 0.40), (0.18, 0.06)]
    add_lathe(bm, bask_prof, segs=10, mat_idx=M_GOLD, center=(bx, by, 0.0), smooth=True, uv_scale=1.8)
    add_torus_ring(bm, (bx, by, 0.21), 0.208, 0.012, 10, 4, M_GOLD, smooth=True)
    scroll_specs = [
        (( 0.06,  0.03), ( 0.18, -0.10, 0.0), 0.60, M_MARBLE),
        ((-0.07,  0.05), (-0.15,  0.14, 0.0), 0.56, M_MARBLE),
        (( 0.01, -0.07), ( 0.10,  0.20, 0.0), 0.64, M_CRYSTAL),
        ((-0.05, -0.05), (-0.22, -0.08, 0.0), 0.52, M_MARBLE),
        (( 0.08, -0.04), ( 0.24,  0.06, 0.0), 0.50, M_MARBLE),
        ((-0.01,  0.08), (-0.06, -0.18, 0.0), 0.58, M_MARBLE),
    ]
    for (ox, oy), srot, slen, smat in scroll_specs:
        p0 = Vector((bx + ox, by + oy, 0.08))
        dvec = Euler(srot, "XYZ").to_matrix() @ Vector((0.0, 0.0, slen))
        p1 = p0 + dvec
        add_cylinder(bm, p0, p1, 0.032, 0.032, segs=6, mat_idx=smat, smooth=True, uv_scale=2.2)
        pm = p0 + dvec * 0.72
        add_cylinder(bm, pm - dvec * 0.04, pm + dvec * 0.04, 0.038, 0.038, segs=6, mat_idx=M_GOLD, smooth=True)

    # 6) Side scholarly taboret table + glowing tabletop mini-astrolabe!
    tx, ty = 0.66, -0.32
    add_lathe(bm, [(0.24, 0.022), (0.21, 0.08), (0.08, 0.14), (0.07, 0.68), (0.28, 0.76), (0.28, 0.79)],
              segs=8, mat_idx=M_WOOD, center=(tx, ty, 0.0), smooth=True, uv_scale=1.4)
    add_torus_ring(bm, (tx, ty, 0.775), 0.285, 0.014, 10, 4, M_GOLD, smooth=True)
    ac = Vector((tx, ty, 1.03))
    add_lathe(bm, [(0.08, 0.79), (0.03, 0.85), (0.025, 0.90)], segs=7, mat_idx=M_GOLD, center=(tx, ty, 0.0), smooth=True)
    add_torus_ring(bm, ac, 0.15, 0.012, 12, 4, M_GOLD, rot=(math.radians(90), 0.0, math.radians(20)), smooth=True)
    add_torus_ring(bm, ac, 0.125, 0.010, 12, 4, M_GOLD, rot=(math.radians(65), math.radians(38), 0.0), smooth=True)
    add_torus_ring(bm, ac, 0.095, 0.009, 10, 4, M_GOLD, rot=(math.radians(15), math.radians(-22), 0.0), smooth=True)
    add_crystal_shard(bm, ac + Vector((0, 0, -0.045)), 0.095, 0.036, M_CRYSTAL, sides=5)

    # 7) Ornate brass oil lamp on low marble side-stool
    ox, oy = -0.62, -0.34
    add_lathe(bm, [(0.20, 0.022), (0.18, 0.08), (0.12, 0.46), (0.20, 0.54)],
              segs=8, mat_idx=M_MARBLE, center=(ox, oy, 0.0), smooth=False, uv_scale=1.3)
    lamp_prof = [(0.065, 0.54), (0.040, 0.57), (0.095, 0.62), (0.082, 0.67), (0.040, 0.71)]
    add_lathe(bm, lamp_prof, segs=8, mat_idx=M_GOLD, center=(ox, oy, 0.0), smooth=True, uv_scale=2.5)
    spout_pts = [Vector((ox + 0.07, oy - 0.02, 0.63)), Vector((ox + 0.14, oy - 0.05, 0.66)), Vector((ox + 0.19, oy - 0.07, 0.69))]
    add_tube_path(bm, spout_pts, [0.028, 0.018, 0.012], segs=5, mat_idx=M_GOLD, smooth=True)
    handle_pts = [
        Vector((ox - 0.07, oy + 0.02, 0.66)),
        Vector((ox - 0.14, oy + 0.04, 0.69)),
        Vector((ox - 0.13, oy + 0.04, 0.61)),
        Vector((ox - 0.07, oy + 0.02, 0.60)),
    ]
    add_tube_path(bm, handle_pts, 0.011, segs=4, mat_idx=M_GOLD, smooth=True)
    add_crystal_shard(bm, Vector((ox + 0.19, oy - 0.07, 0.695)), 0.085, 0.022, M_CRYSTAL, sides=5)

    obj = make_mesh_object("Prop_ArchivistStation", bm, mats)
    set_sharp_edges_by_angle(obj, 44.0)
    return export_fbx([obj], "Prop_ArchivistStation.fbx")


# =============================================================================
# 5. Prop_SkiffwrightBench.fbx (~1.9k tris)
# =============================================================================

def build_skiffwright_bench():
    clear_scene()
    mats = ["Mat_Skiff_Wood", "Mat_Sanctuary_Gold", "Mat_Sanctuary_Crystal", "Mat_Chest_GoldBlue"]
    M_WOOD, M_GOLD, M_CRYSTAL, M_CHEST = 0, 1, 2, 3
    bm = bmesh.new()
    uv_layer = ensure_uv(bm)

    # 1) Sturdy timber-and-brass drafting table (2.16m x 1.00m, tabletop Z=0.86m)
    add_box(bm, (0.0, 0.0, 0.835), (2.16, 1.00, 0.068), M_WOOD, bevel=0.012, uv_scale=0.9)
    add_box(bm, (0.0, -0.42, 0.755), (1.92, 0.05, 0.09), M_WOOD, uv_scale=1.0)
    add_box(bm, (0.0,  0.42, 0.755), (1.92, 0.05, 0.09), M_WOOD, uv_scale=1.0)
    for sx in (-0.94, 0.94):
        for sy in (-0.41, 0.41):
            add_box(bm, (sx, sy, 0.41), (0.095, 0.095, 0.82), M_WOOD, uv_scale=1.0)
            add_box(bm, (sx, sy, 0.045), (0.108, 0.108, 0.09), M_GOLD, uv_scale=2.0)
            add_box(bm, (sx * 1.09, sy * 1.12, 0.835), (0.11, 0.11, 0.078), M_GOLD, uv_scale=2.0)
    for sx in (-0.94, 0.94):
        add_box(bm, (sx, 0.0, 0.22), (0.07, 0.82, 0.065), M_WOOD, uv_scale=1.0)
    add_box(bm, (0.0, 0.0, 0.22), (1.88, 0.74, 0.040), M_WOOD, uv_scale=0.9)
    add_box(bm, (0.0, -0.495, 0.875), (2.06, 0.022, 0.022), M_GOLD, uv_scale=2.0)

    # 2) Unrolled glowing cyan Sky-Skiff hull blueprint
    add_box(bm, (-0.30, -0.04, 0.874), (0.76, 0.58, 0.008), M_CRYSTAL, rot=(0.0, 0.0, 0.05), uv_scale=1.6)
    add_cylinder(bm, (-0.68, -0.34, 0.895), (-0.65, 0.24, 0.895), 0.024, 0.024, segs=7, mat_idx=M_CRYSTAL, smooth=True)
    add_cylinder(bm, ( 0.07, -0.30, 0.895), ( 0.10, 0.28, 0.895), 0.020, 0.020, segs=7, mat_idx=M_CRYSTAL, smooth=True)
    add_box(bm, (-0.54,  0.18, 0.888), (0.07, 0.07, 0.026), M_GOLD, uv_scale=3.0)
    add_box(bm, (-0.06, -0.22, 0.888), (0.07, 0.07, 0.026), M_GOLD, uv_scale=3.0)
    add_box(bm, (-0.30,  0.22, 0.886), (0.58, 0.036, 0.010), M_GOLD, rot=(0.0, 0.0, 0.05), uv_scale=2.0)

    # 3) Miniature carved wooden Sky-Skiff scale model on cradle
    mx, my, mz = 0.58, 0.08, 0.92
    for cx in (-0.16, 0.14):
        add_box(bm, (mx + cx, my, 0.895), (0.04, 0.22, 0.052), M_WOOD, uv_scale=2.0)
    hull_stations = [
        (-0.32, 0.05, 0.06, 0.07),
        (-0.20, 0.11, 0.08, 0.02),
        ( 0.00, 0.13, 0.09, 0.00),
        ( 0.18, 0.10, 0.08, 0.02),
        ( 0.34, 0.02, 0.05, 0.11),
    ]
    h_rings = []
    for hx, hw, hh, hz in hull_stations:
        sec = [
            (0.0, -hh * 0.8), (hw * 0.78, -hh * 0.35), (hw, hh * 0.5),
            (hw * 0.72, hh * 0.62), (-hw * 0.72, hh * 0.62), (-hw, hh * 0.5), (-hw * 0.78, -hh * 0.35),
        ]
        h_rings.append([bm.verts.new(Vector((mx + hx, my + sy, mz + hz + sz))) for sy, sz in sec])
    h_faces = []
    for ri in range(len(h_rings) - 1):
        r0, r1 = h_rings[ri], h_rings[ri + 1]
        for ci in range(len(r0)):
            cn = (ci + 1) % len(r0)
            f = bm.faces.new((r0[ci], r0[cn], r1[cn], r1[ci]))
            f.material_index = M_WOOD
            f.smooth = True
            h_faces.append(f)
    for cap_r, rev in ((h_rings[0], True), (h_rings[-1], False)):
        f = bm.faces.new(list(reversed(cap_r)) if rev else cap_r)
        f.material_index = M_WOOD
        f.smooth = False
        h_faces.append(f)
    box_project_faces(h_faces, uv_layer, scale=2.2)

    for sy in (-1.0, 1.0):
        add_box(bm, (mx - 0.04, my + sy * 0.17, mz + 0.05), (0.28, 0.14, 0.014), M_GOLD,
                rot=(sy * 0.22, 0.0, sy * -0.18), uv_scale=2.5)
    add_cylinder(bm, (mx + 0.02, my, mz + 0.05), (mx + 0.02, my, mz + 0.36), 0.010, 0.006, 6, M_GOLD, smooth=True)
    add_cylinder(bm, (mx + 0.02, my - 0.15, mz + 0.26), (mx + 0.02, my + 0.15, mz + 0.26), 0.007, 0.007, 5, M_GOLD, smooth=True)
    add_crystal_shard(bm, (mx + 0.34, my, mz + 0.12), 0.09, 0.022, M_CRYSTAL, rot=(0.0, math.radians(65), 0.0), sides=5)
    add_crystal_shard(bm, (mx + 0.02, my, mz + 0.35), 0.055, 0.016, M_CRYSTAL, sides=5)

    # 4) Brass calipers / drafting dividers
    cal_pivot = Vector((0.26, -0.22, 0.885))
    add_cylinder(bm, cal_pivot - Vector((0, 0, 0.012)), cal_pivot + Vector((0, 0, 0.016)), 0.024, 0.024, 7, M_GOLD, smooth=True)
    for side in (-1, 1):
        pts = [
            cal_pivot,
            cal_pivot + Vector((side * 0.09, -0.09, 0.0)),
            cal_pivot + Vector((side * 0.11, -0.19, 0.0)),
            cal_pivot + Vector((side * 0.05, -0.24, 0.0)),
        ]
        add_tube_path(bm, pts, [0.011, 0.010, 0.008, 0.004], segs=4, mat_idx=M_GOLD, smooth=True)

    # 5) Coiled golden rigging rope beside left leg & coiled loop hanging on right peg
    for k in range(4):
        add_torus_ring(bm, (-0.82, -0.58, 0.030 + k * 0.048), 0.19 - k * 0.012, 0.028, 12, 5, M_GOLD, smooth=True, uv_scale=2.2)
    add_cylinder(bm, (1.06, -0.22, 0.78), (1.16, -0.22, 0.78), 0.015, 0.012, 5, M_GOLD, smooth=True)
    add_torus_ring(bm, (1.12, -0.22, 0.63), 0.14, 0.022, 11, 5, M_GOLD, rot=(0.0, math.radians(82), 0.0), smooth=True)

    # 6) Wooden tool chest on lower shelf + mallet
    tc = Vector((-0.38, -0.04, 0.385))
    trot = (0.0, 0.0, 0.16)
    tm = Matrix.Translation(tc) @ Euler(trot, "XYZ").to_matrix().to_4x4()
    add_box(bm, tc, (0.58, 0.36, 0.28), M_CHEST, rot=trot, bevel=0.012, uv_scale=1.4)
    add_box(bm, tm @ Vector((0.0, 0.0, 0.16)), (0.60, 0.38, 0.055), M_CHEST, rot=trot, bevel=0.014, uv_scale=1.4)
    for bx in (-0.21, 0.21):
        add_box(bm, tm @ Vector((bx, 0.0, 0.02)), (0.036, 0.39, 0.34), M_GOLD, rot=trot, uv_scale=2.2)
    add_box(bm, tm @ Vector((0.0, -0.195, 0.10)), (0.08, 0.025, 0.08), M_GOLD, rot=trot, uv_scale=2.5)
    add_cylinder(bm, (0.14, -0.14, 0.26), (0.38, -0.06, 0.26), 0.016, 0.016, 5, M_WOOD, smooth=True)
    add_box(bm, (0.40, -0.05, 0.275), (0.09, 0.15, 0.08), M_WOOD, rot=(0.0, 0.0, 0.32), uv_scale=2.0)

    # 7) Glowing cyan levitation-crystal containment jar
    jx, jy = -0.86, 0.26
    add_lathe(bm, [(0.13, 0.87), (0.13, 0.90), (0.105, 0.92)], segs=8, mat_idx=M_GOLD, center=(jx, jy, 0.0), smooth=False)
    add_lathe(bm, [(0.105, 1.18), (0.125, 1.20), (0.075, 1.25), (0.020, 1.27)], segs=8, mat_idx=M_GOLD, center=(jx, jy, 0.0), smooth=False)
    for k in range(4):
        a = k * math.pi * 0.5 + math.pi * 0.25
        add_cylinder(bm, (jx + 0.108 * math.cos(a), jy + 0.108 * math.sin(a), 0.90),
                     (jx + 0.108 * math.cos(a), jy + 0.108 * math.sin(a), 1.19), 0.010, 0.010, 4, M_GOLD, smooth=True)
    add_crystal_shard(bm, (jx, jy, 0.93), 0.23, 0.052, M_CRYSTAL, sides=6)
    add_crystal_shard(bm, (jx + 0.032, jy - 0.025, 0.94), 0.15, 0.030, M_CRYSTAL, rot=(0.2, 0.18, 0.5), sides=5)
    add_crystal_shard(bm, (jx - 0.030, jy + 0.028, 0.95), 0.14, 0.028, M_CRYSTAL, rot=(-0.22, -0.15, 1.1), sides=5)

    obj = make_mesh_object("Prop_SkiffwrightBench", bm, mats)
    set_sharp_edges_by_angle(obj, 44.0)
    return export_fbx([obj], "Prop_SkiffwrightBench.fbx")


# =============================================================================
# 6. Prop_WharfCargoCluster.fbx (~1.3k tris)
# =============================================================================

def _add_strapped_crate(bm, center, size, yaw, m_wood, m_gold):
    sx, sy, sz = size
    c = Vector(center)
    rot = (0.0, 0.0, yaw)
    rm = Matrix.Translation(c) @ Euler(rot, "XYZ").to_matrix().to_4x4()
    add_box(bm, c, (sx, sy, sz), m_wood, rot=rot, bevel=0.012, uv_scale=1.1)
    for k in (-1, 1):
        add_box(bm, rm @ Vector((0.0, 0.0, k * sz * 0.34)), (sx + 0.026, sy + 0.026, 0.048), m_gold,
                rot=rot, uv_scale=1.8)
    for ix in (-1, 1):
        for iy in (-1, 1):
            add_box(bm, rm @ Vector((ix * sx * 0.495, iy * sy * 0.495, 0.0)), (0.052, 0.052, sz + 0.014),
                    m_gold, rot=rot, uv_scale=2.0)


def _add_harbor_barrel(bm, center, height, radius, m_wood, m_gold, rot=(0.0, 0.0, 0.0)):
    r_end = radius * 0.82
    prof = [
        (r_end, 0.0), (radius * 0.94, height * 0.24),
        (radius, height * 0.50), (radius * 0.94, height * 0.76), (r_end, height),
    ]
    add_lathe(bm, prof, segs=10, mat_idx=m_wood, center=center, rot=rot, smooth=True,
              cap_bottom=True, cap_top=True, flute_amp=0.005, flute_count=10, uv_scale=1.2)
    xform = Matrix.Translation(Vector(center)) @ Euler(rot, "XYZ").to_matrix().to_4x4()
    for frac, hr in ((0.14, radius * 0.90), (0.50, radius * 1.015), (0.86, radius * 0.90)):
        add_torus_ring(bm, xform @ Vector((0.0, 0.0, height * frac)), hr, 0.015, 10, 4,
                       m_gold, rot=rot, smooth=True, uv_scale=2.0)


def build_wharf_cargo_cluster():
    clear_scene()
    mats = ["Mat_Skiff_Wood", "Mat_Sanctuary_Gold", "Mat_Silk_Canopy", "Mat_Sanctuary_Crystal"]
    M_WOOD, M_GOLD, M_SILK, M_CRYSTAL = 0, 1, 2, 3
    bm = bmesh.new()
    uv_layer = ensure_uv(bm)

    # 1) Main large strapped mahogany harbor crate + tilted medium crate stacked on top
    _add_strapped_crate(bm, (-0.28, 0.14, 0.42), (0.88, 0.88, 0.84),  0.18, M_WOOD, M_GOLD)
    _add_strapped_crate(bm, (-0.36, 0.22, 1.09), (0.56, 0.56, 0.50), -0.32, M_WOOD, M_GOLD)

    # 2) Two stave-ribbed wooden harbor barrels with brass hoops
    _add_harbor_barrel(bm, (0.64,  0.18, 0.0), 0.88, 0.30, M_WOOD, M_GOLD)
    _add_harbor_barrel(bm, (0.52, -0.44, 0.0), 0.68, 0.25, M_WOOD, M_GOLD)

    # 3) Draped royal-sapphire sailcloth tarp hugging the top & side of the stacked crates cleanly!
    nu, nv = 6, 6
    grid = []
    for iv in range(nv + 1):
        tv = iv / nv
        row = []
        for iu in range(nu + 1):
            tu = iu / nu
            x = -0.62 + tv * 0.94 + (tu - 0.5) * 0.14
            y =  0.48 - tu * 0.78 + tv * 0.08
            if tv < 0.42:
                z = 1.355 - (tv / 0.42) * 0.04
            elif tv < 0.64:
                f = (tv - 0.42) / 0.22
                z = 1.315 - f * 0.45
            else:
                f = (tv - 0.64) / 0.36
                z = 0.865 - f * 0.70
            edge_d = max(0.0, abs(tu - 0.5) - 0.32) / 0.18
            z -= edge_d * 0.22 * (1.0 - tv * 0.65)
            fold = 0.022 * math.sin(tu * 4.0 * math.pi + tv * 2.0) * (0.20 + 0.80 * tv)
            row.append(bm.verts.new(Vector((x, y, max(0.06, z + fold)))))
        grid.append(row)

    for iv in range(nv):
        for iu in range(nu):
            f = bm.faces.new((grid[iv][iu], grid[iv][iu + 1], grid[iv + 1][iu + 1], grid[iv + 1][iu]))
            f.material_index = M_SILK
            f.smooth = True
            f.loops[0][uv_layer].uv = (iu / nu, 1.0 - iv / nv)
            f.loops[1][uv_layer].uv = ((iu + 1) / nu, 1.0 - iv / nv)
            f.loops[2][uv_layer].uv = ((iu + 1) / nu, 1.0 - (iv + 1) / nv)
            f.loops[3][uv_layer].uv = (iu / nu, 1.0 - (iv + 1) / nv)

    # 4) Coiled golden mooring rope resting cleanly in front-left
    for k in range(3):
        add_torus_ring(bm, (-0.64, -0.54, 0.032 + k * 0.052), 0.24 - k * 0.020, 0.032, 12, 5,
                       M_GOLD, smooth=True, uv_scale=2.0)

    # 5) Open-slat glowing crystal-ore shipping crate bursting with faceted cyan crystals
    cx, cy = -0.02, -0.62
    cyaw = -0.14
    cm = Matrix.Translation(Vector((cx, cy, 0.0))) @ Euler((0.0, 0.0, cyaw), "XYZ").to_matrix().to_4x4()
    add_box(bm, cm @ Vector((0.0, 0.0, 0.03)), (0.56, 0.44, 0.06), M_WOOD, rot=(0, 0, cyaw), uv_scale=1.5)
    for sz in (0.14, 0.28):
        for sy in (-0.20, 0.20):
            add_box(bm, cm @ Vector((0.0, sy, sz)), (0.56, 0.035, 0.075), M_WOOD, rot=(0, 0, cyaw), uv_scale=1.5)
        for sx in (-0.26, 0.26):
            add_box(bm, cm @ Vector((sx, 0.0, sz)), (0.035, 0.42, 0.075), M_WOOD, rot=(0, 0, cyaw), uv_scale=1.5)
    for ix in (-0.265, 0.265):
        for iy in (-0.205, 0.205):
            add_box(bm, cm @ Vector((ix, iy, 0.175)), (0.048, 0.048, 0.35), M_GOLD, rot=(0, 0, cyaw), uv_scale=2.2)

    shards = [
        (( 0.00,  0.00, 0.08), 0.44, 0.085, ( 0.08, -0.06, 0.2)),
        ((-0.13,  0.04, 0.08), 0.36, 0.068, (-0.18, -0.22, 0.9)),
        (( 0.14, -0.03, 0.08), 0.38, 0.070, ( 0.16,  0.24, 1.8)),
        ((-0.05, -0.08, 0.08), 0.30, 0.058, (-0.26,  0.10, 2.4)),
        (( 0.07,  0.08, 0.08), 0.31, 0.060, ( 0.22, -0.14, 0.5)),
    ]
    for loc, h, r, srot in shards:
        add_crystal_shard(bm, cm @ Vector(loc), h, r, M_CRYSTAL, rot=srot, sides=5)

    obj = make_mesh_object("Prop_WharfCargoCluster", bm, mats)
    set_sharp_edges_by_angle(obj, 44.0)
    return export_fbx([obj], "Prop_WharfCargoCluster.fbx")


# =============================================================================
# 7. Prop_WharfGangplankAndMooring.fbx (~850 tris)
# =============================================================================

def build_wharf_gangplank_and_mooring():
    clear_scene()
    mats = ["Mat_Skiff_Wood", "Mat_Sanctuary_Gold"]
    M_WOOD, M_GOLD = 0, 1
    bm = bmesh.new()
    uv_layer = ensure_uv(bm)

    length = 4.20
    half_l = length * 0.5
    width = 1.60
    half_w = width * 0.5
    arch_h = 0.28

    def z_arch(y):
        t = max(-1.0, min(1.0, y / half_l))
        return arch_h * (1.0 - t * t)

    # 1) Arched timber boarding deck
    n_seg = 8
    deck_cs = [
        (-half_w,       -0.05),
        (-half_w,        0.045),
        (-half_w + 0.03, 0.06),
        ( half_w - 0.03, 0.06),
        ( half_w,        0.045),
        ( half_w,       -0.05),
    ]
    rings = []
    for i in range(n_seg + 1):
        y = -half_l + (i / n_seg) * length
        za = z_arch(y)
        end_t = math.sin((i / n_seg) * math.pi) ** 0.35
        ring = []
        for dx, dz in deck_cs:
            z_off = dz * (0.40 + 0.60 * end_t)
            z_val = max(0.0, za + z_off) if i in (0, n_seg) and dz < 0 else za + z_off
            ring.append(bm.verts.new(Vector((dx, y, z_val))))
        rings.append(ring)

    deck_faces = []
    for i in range(n_seg):
        r0, r1 = rings[i], rings[i + 1]
        for ci in range(len(deck_cs)):
            cn = (ci + 1) % len(deck_cs)
            f = bm.faces.new((r0[ci], r0[cn], r1[cn], r1[ci]))
            f.material_index = M_WOOD
            f.smooth = False
            deck_faces.append(f)
    for cap_r, rev in ((rings[0], True), (rings[-1], False)):
        f = bm.faces.new(list(reversed(cap_r)) if rev else cap_r)
        f.material_index = M_WOOD
        f.smooth = False
        deck_faces.append(f)
    box_project_faces(deck_faces, uv_layer, scale=0.75)

    # 2) Twin curved mahogany curb stringers + inlaid gold rail trim
    for sx in (-1.0, 1.0):
        s_pts = [Vector((sx * (half_w - 0.04), -half_l + (i / 6.0) * length,
                         z_arch(-half_l + (i / 6.0) * length) + 0.075)) for i in range(7)]
        add_tube_path(bm, s_pts, 0.044, segs=4, mat_idx=M_WOOD, smooth=False, uv_scale=1.0)
        g_pts = [p + Vector((sx * 0.044, 0.0, 0.014)) for p in s_pts]
        add_tube_path(bm, g_pts, 0.017, segs=4, mat_idx=M_GOLD, smooth=True, uv_scale=1.8)

    # 3) Transverse brass non-slip boarding cleats
    for i in range(1, 8):
        y = -half_l + (i / 8.0) * length
        za = z_arch(y)
        slope = math.atan2(-2.0 * arch_h * y / (half_l * half_l), 1.0)
        add_box(bm, (0.0, y, za + 0.062), (width - 0.24, 0.045, 0.018), M_GOLD,
                rot=(slope, 0.0, 0.0), uv_scale=2.0)

    # 4) 6 turned classical brass stanchions with base collars & finials
    stanchion_ys = (-1.72, 0.0, 1.72)
    rope_eye_pts = {-1.0: [], 1.0: []}
    for sx in (-1.0, 1.0):
        for sy in stanchion_ys:
            z0 = z_arch(sy) + 0.06
            px = sx * (half_w - 0.03)
            prof = [
                (0.058, 0.00), (0.030, 0.07), (0.026, 0.44),
                (0.036, 0.48), (0.024, 0.80), (0.044, 0.87), (0.006, 0.93),
            ]
            add_lathe(bm, prof, segs=6, mat_idx=M_GOLD, center=(px, sy, z0), smooth=True, uv_scale=2.5)
            rope_eye_pts[sx].append(Vector((px, sy, z0 + 0.82)))

    # 5) Catenary golden mooring ropes draping gracefully between stanchions + end tie-offs
    for sx in (-1.0, 1.0):
        eyes = rope_eye_pts[sx]
        for seg_i in range(2):
            pA, pB = eyes[seg_i], eyes[seg_i + 1]
            c_pts = [pA.lerp(pB, k / 6.0) + Vector((0.0, 0.0, -0.20 * 4.0 * (k / 6.0) * (1.0 - k / 6.0)))
                     for k in range(7)]
            add_tube_path(bm, c_pts, 0.022, segs=4, mat_idx=M_GOLD, smooth=True, uv_scale=2.4)
        for end_i, end_y in ((0, -2.02), (2, 2.02)):
            pA = eyes[end_i]
            pB = Vector((sx * (half_w - 0.04), end_y, z_arch(end_y) + 0.08))
            add_tube_path(bm, [pA, pA.lerp(pB, 0.5) + Vector((0, 0, -0.14)), pB],
                          0.020, segs=4, mat_idx=M_GOLD, smooth=True, uv_scale=2.4)

    obj = make_mesh_object("Prop_WharfGangplankAndMooring", bm, mats)
    set_sharp_edges_by_angle(obj, 45.0)
    return export_fbx([obj], "Prop_WharfGangplankAndMooring.fbx")


# =============================================================================
# 8. Prop_WharfKioskAwning.fbx (~1.4k tris)
# =============================================================================

def build_wharf_kiosk_awning():
    clear_scene()
    struct_mats = ["Mat_Sanctuary_Marble", "Mat_Sanctuary_Gold", "Mat_Skiff_Wood"]
    M_MARBLE, M_GOLD, M_WOOD = 0, 1, 2
    bm = bmesh.new()

    px_half, py_half = 1.44, 0.94
    eave_z = 2.42
    ridge_z = 3.08

    # 1) 4 slender fluted marble corner posts on carved plinth bases with gilded capitals & knee braces
    for sx in (-1.0, 1.0):
        for sy in (-1.0, 1.0):
            cx, cy = sx * px_half, sy * py_half
            add_box(bm, (cx, cy, 0.09), (0.30, 0.30, 0.18), M_MARBLE, uv_scale=1.1)
            add_box(bm, (cx, cy, 0.21), (0.23, 0.23, 0.07), M_MARBLE, uv_scale=1.1)
            add_lathe(bm, [(0.095, 0.24), (0.082, 2.26)], segs=8, mat_idx=M_MARBLE,
                      center=(cx, cy, 0.0), smooth=True, flute_amp=0.006, flute_count=8, uv_scale=1.0)
            add_torus_ring(bm, (cx, cy, 0.26), 0.102, 0.018, 8, 4, M_GOLD, smooth=True)
            add_lathe(bm, [(0.088, 2.24), (0.145, 2.42)], segs=8, mat_idx=M_GOLD,
                      center=(cx, cy, 0.0), smooth=False, uv_scale=2.0)

            kb_x = [Vector((cx, cy, 2.02)), Vector((cx - sx * 0.14, cy, 2.24)), Vector((cx - sx * 0.36, cy, 2.38))]
            kb_y = [Vector((cx, cy, 2.02)), Vector((cx, cy - sy * 0.12, 2.24)), Vector((cx, cy - sy * 0.30, 2.38))]
            add_tube_path(bm, kb_x, 0.018, segs=4, mat_idx=M_GOLD, smooth=True)
            add_tube_path(bm, kb_y, 0.018, segs=4, mat_idx=M_GOLD, smooth=True)

    # 2) Gilded brass perimeter eave frame, ridge beam & twin celestial spear finials (total height 3.22m)
    for sy in (-py_half, py_half):
        add_box(bm, (0.0, sy, eave_z + 0.03), (px_half * 2.0 + 0.24, 0.075, 0.08), M_GOLD, uv_scale=1.5)
    for sx in (-px_half, px_half):
        add_box(bm, (sx, 0.0, eave_z + 0.03), (0.075, py_half * 2.0 + 0.24, 0.08), M_GOLD, uv_scale=1.5)
    add_cylinder(bm, (-0.72, 0.0, ridge_z), (0.72, 0.0, ridge_z), 0.025, 0.025, 5, M_GOLD, smooth=True)
    for fx in (-0.70, 0.70):
        add_lathe(bm, [(0.044, ridge_z), (0.020, ridge_z + 0.05), (0.036, ridge_z + 0.09), (0.004, 3.22)],
                  segs=6, mat_idx=M_GOLD, center=(fx, 0.0, 0.0), smooth=True)

    # 3) Harbor ledger lectern inside the pavilion
    lx, ly = -0.56, 0.24
    add_box(bm, (lx, ly, 0.045), (0.46, 0.38, 0.09), M_WOOD, uv_scale=1.4)
    add_box(bm, (lx, ly, 0.56),  (0.14, 0.14, 0.96), M_WOOD, uv_scale=1.4)
    tilt = math.radians(22.0)
    lm = Matrix.Translation(Vector((lx, ly - 0.02, 1.08))) @ Euler((tilt, 0.0, 0.0), "XYZ").to_matrix().to_4x4()
    add_box(bm, lm @ Vector((0, 0, 0)), (0.62, 0.44, 0.045), M_WOOD, rot=(tilt, 0.0, 0.0), uv_scale=1.6)
    add_box(bm, lm @ Vector((0, -0.20, 0.036)), (0.58, 0.024, 0.030), M_GOLD, rot=(tilt, 0.0, 0.0), uv_scale=2.2)
    add_box(bm, lm @ Vector((-0.12, 0.01, 0.040)), (0.22, 0.30, 0.024), M_MARBLE, rot=(tilt, 0.0, 0.0), uv_scale=2.0)
    add_box(bm, lm @ Vector(( 0.12, 0.01, 0.040)), (0.22, 0.30, 0.024), M_MARBLE, rot=(tilt, 0.0, 0.0), uv_scale=2.0)

    # 4) Two flanking classical marble & antique-gold amphorae near front posts
    for sx in (-1.05, 1.05):
        ax, ay = sx, -0.74
        amp_prof = [(0.12, 0.00), (0.08, 0.12), (0.19, 0.38), (0.17, 0.52), (0.09, 0.63), (0.14, 0.74)]
        add_lathe(bm, amp_prof, segs=8, mat_idx=M_MARBLE, center=(ax, ay, 0.0), smooth=True, uv_scale=1.5)
        add_torus_ring(bm, (ax, ay, 0.63), 0.095, 0.014, 8, 4, M_GOLD, smooth=True)
        add_torus_ring(bm, (ax, ay, 0.73), 0.140, 0.014, 8, 4, M_GOLD, smooth=True)

    struct_obj = make_mesh_object("Kiosk_Structure", bm, struct_mats)
    set_sharp_edges_by_angle(struct_obj, 44.0)

    # 5) Sloped wind-swaying royal-sapphire & gold silk awning (vertex-color R on lower valance edges!)
    abm = bmesh.new()
    auv = ensure_uv(abm)

    def rect_perim(hx, hy, n_side=6, n_end=4):
        pts = []
        for i in range(n_side):
            pts.append((-hx + 2 * hx * (i / n_side), -hy))
        for i in range(n_end):
            pts.append((hx, -hy + 2 * hy * (i / n_end)))
        for i in range(n_side):
            pts.append((hx - 2 * hx * (i / n_side), hy))
        for i in range(n_end):
            pts.append((-hx, hy - 2 * hy * (i / n_end)))
        return pts

    perim_eave = rect_perim(1.62, 1.12, n_side=6, n_end=4)
    n_p = len(perim_eave)

    def ridge_pt(x, y):
        return Vector((max(-0.68, min(0.68, x * 0.48)), 0.0, ridge_z))

    tiers = [
        (0.00,  0.00, 1.00, 0.00),
        (0.50, -0.05, 0.68, 0.00),
        (1.00,  0.00, 0.28, 0.00),
        (1.01, -0.15, 0.13, 0.026),
        (1.02, -0.32, 0.00, 0.058),
    ]
    a_rings = []
    for frac, dz, v_coord, scallop_amp in tiers:
        ring = []
        for pi, (ex, ey) in enumerate(perim_eave):
            ep = Vector((ex, ey, eave_z))
            rp = ridge_pt(ex, ey)
            if frac <= 1.0:
                p = rp.lerp(ep, frac)
                p.z += dz
            else:
                scallop = scallop_amp * abs(math.sin(pi * math.pi * 0.5))
                p = Vector((ex * frac, ey * frac, eave_z + dz + scallop))
            ring.append(abm.verts.new(p))
        a_rings.append((ring, v_coord))

    for ti in range(len(a_rings) - 1):
        r0, v0 = a_rings[ti]
        r1, v1 = a_rings[ti + 1]
        for pi in range(n_p):
            pn = (pi + 1) % n_p
            u0 = (pi / n_p) * 4.0
            u1 = ((pi + 1) / n_p) * 4.0
            try:
                f = abm.faces.new((r0[pi], r0[pn], r1[pn], r1[pi]))
                f.material_index = 0
                f.smooth = True
                f.loops[0][auv].uv = (u0, v0)
                f.loops[1][auv].uv = (u1, v0)
                f.loops[2][auv].uv = (u1, v1)
                f.loops[3][auv].uv = (u0, v1)
            except ValueError:
                pass

    top_r = a_rings[0][0]
    c_top = abm.verts.new(Vector((0.0, 0.0, ridge_z + 0.01)))
    for pi in range(n_p):
        pn = (pi + 1) % n_p
        try:
            f = abm.faces.new((top_r[pi], top_r[pn], c_top))
            f.material_index = 0
            f.smooth = True
            for lp in f.loops:
                lp[auv].uv = (0.5, 1.0)
        except ValueError:
            pass

    awning_obj = make_mesh_object("Kiosk_SilkAwning", abm, ["Mat_Silk_Canopy"])

    def awning_vcol(vco, uv):
        if vco.z >= eave_z - 0.02:
            t_slope = (vco.z - eave_z) / max(0.01, (ridge_z - eave_z))
            r_wind = 0.16 * math.sin(max(0.0, min(1.0, t_slope)) * math.pi)
        else:
            drop = (eave_z - vco.z) / 0.34
            r_wind = min(1.0, 0.25 + 0.75 * (drop ** 1.25))
        g_height = max(0.0, min(1.0, (vco.z - 2.08) / 1.02))
        b_edge = 1.0 - uv.y
        return (r_wind, g_height, b_edge)

    bake_vertex_colors(awning_obj, awning_vcol)
    return export_fbx([struct_obj, awning_obj], "Prop_WharfKioskAwning.fbx")


# =============================================================================
# 9. Prop_AmphoraAlcoveUrn.fbx (~750 tris)
# =============================================================================

def build_amphora_alcove_urn():
    clear_scene()
    vessel_mats = ["Mat_Sanctuary_Marble", "Mat_Sanctuary_Gold"]
    M_MARBLE, M_GOLD = 0, 1
    bm = bmesh.new()

    # 1) Stepped octagonal classical marble pedestal (Z=0.0..0.42m)
    ped_prof = [(0.32, 0.00), (0.32, 0.08), (0.24, 0.14), (0.22, 0.35), (0.29, 0.42)]
    add_lathe(bm, ped_prof, segs=8, mat_idx=M_MARBLE, smooth=False, uv_scale=1.2)
    add_torus_ring(bm, (0.0, 0.0, 0.385), 0.275, 0.016, 8, 4, M_GOLD, smooth=False)

    # 2) Tall fluted classical marble amphora body (Z=0.42..1.30m)
    urn_prof = [
        (0.20, 0.42), (0.11, 0.56), (0.27, 0.88), (0.26, 1.04),
        (0.15, 1.16), (0.24, 1.29), (0.19, 1.30), (0.16, 1.18),
    ]
    add_lathe(bm, urn_prof, segs=10, mat_idx=M_MARBLE, smooth=True,
              cap_bottom=False, cap_top=False, flute_amp=0.011, flute_count=10, uv_scale=1.3)

    add_torus_ring(bm, (0.0, 0.0, 0.56), 0.118, 0.015, 10, 4, M_GOLD, smooth=True)
    add_torus_ring(bm, (0.0, 0.0, 1.16), 0.162, 0.015, 10, 4, M_GOLD, smooth=True)
    add_torus_ring(bm, (0.0, 0.0, 1.29), 0.246, 0.017, 10, 4, M_GOLD, smooth=True)

    # Twin graceful S-curved antique-gold amphora handles
    for sx in (-1.0, 1.0):
        h_pts = [
            Vector((sx * 0.25, 0.0, 0.94)),
            Vector((sx * 0.36, 0.0, 1.04)),
            Vector((sx * 0.35, 0.0, 1.22)),
            Vector((sx * 0.22, 0.0, 1.26)),
        ]
        add_tube_path(bm, h_pts, [0.020, 0.022, 0.018, 0.016], segs=4, mat_idx=M_GOLD, smooth=True)

    vessel_obj = make_mesh_object("Urn_Vessel", bm, vessel_mats)
    set_sharp_edges_by_angle(vessel_obj, 44.0)

    # 3) Overflowing sculpted emerald ivy & pastel blossom clusters (clean outside belly, Z=0.76..1.65m!)
    fbm = bmesh.new()
    fuv = ensure_uv(fbm)
    rng = random.Random(909)

    n_crown = 86
    for i in range(n_crown):
        t = (i + 0.5) / n_crown
        phi = math.acos(1.0 - t * 0.86)
        theta = i * 2.3999632 + rng.uniform(-0.18, 0.18)
        r_shell = rng.uniform(0.14, 0.30)
        pos = Vector((
            r_shell * math.sin(phi) * math.cos(theta),
            r_shell * math.sin(phi) * math.sin(theta),
            1.31 + r_shell * 1.06 * math.cos(phi),
        ))
        nrm = (pos - Vector((0.0, 0.0, 1.22))).normalized()
        nrm = (nrm + Vector((rng.uniform(-0.24, 0.24), rng.uniform(-0.24, 0.24), rng.uniform(-0.14, 0.24)))).normalized()
        sz = rng.uniform(0.22, 0.32)
        add_foliage_card(fbm, fuv, pos, nrm, sz, sz, roll=rng.uniform(0, 6.28),
                         cup_depth=0.024, mat_idx=0, flip_u=(i % 2 == 0))

    # 3 lush trailing ivy & blossom cascades clearing cleanly OUTSIDE the 0.27m marble amphora belly!
    cascade_angles = [math.radians(-68), math.radians(-145), math.radians(48)]
    for ci, ang in enumerate(cascade_angles):
        n_steps = 12
        for s in range(n_steps):
            frac = s / (n_steps - 1)
            a_sway = ang + math.sin(frac * 4.0 + ci) * 0.14
            # Always clear of the amphora lip (0.25m) and belly (0.28m) by +0.04..0.07m!
            r = 0.29 + 0.055 * math.sin(frac * math.pi)
            z = 1.30 - frac * (0.48 + 0.08 * (ci % 2))
            pos = Vector((r * math.cos(a_sway), r * math.sin(a_sway), z))
            nrm = Vector((math.cos(a_sway), math.sin(a_sway), 0.28 - frac * 0.25)).normalized()
            sz = rng.uniform(0.19, 0.26) * (1.0 - frac * 0.22)
            add_foliage_card(fbm, fuv, pos, nrm, sz, sz, roll=rng.uniform(0, 6.28),
                             cup_depth=0.018, mat_idx=0, flip_u=((s + ci) % 2 == 0))

    foliage_obj = make_mesh_object("Urn_Foliage", fbm, ["Mat_Vine_Bougainvillea"], recalculate_normals=False)
    transfer_spherical_normals(foliage_obj, [((0.0, 0.0, 1.28), (0.38, 0.38, 0.40))])

    def urn_foliage_vcol(vco, uv):
        dist = (vco - Vector((0.0, 0.0, 1.28))).length
        r_wind = min(1.0, 0.18 + dist * 1.40 + max(0.0, 1.20 - vco.z) * 0.85)
        g_height = max(0.06, min(1.0, (vco.z - 0.75) / 0.90))
        b_tip = max(0.0, min(1.0, (dist - 0.18) * 2.1))
        return (r_wind, g_height, b_tip)

    bake_vertex_colors(foliage_obj, urn_foliage_vcol)
    return export_fbx([vessel_obj, foliage_obj], "Prop_AmphoraAlcoveUrn.fbx")


# =============================================================================
# 10. Prop_ObservatoryStarPodium.fbx (~1.1k tris, waist-high 1.15m!)
# =============================================================================

def build_observatory_star_podium():
    clear_scene()
    mats = ["Mat_Sanctuary_Marble", "Mat_Sanctuary_Gold", "Mat_Sanctuary_Crystal"]
    M_MARBLE, M_GOLD, M_CRYSTAL = 0, 1, 2
    bm = bmesh.new()

    # 1) Stepped octagonal marble pedestal & fluted column (Z=0.0..0.76m so tilted lectern + quadrant = 1.15m!)
    plinth_prof = [(0.44, 0.00), (0.44, 0.07), (0.39, 0.11), (0.33, 0.14), (0.28, 0.19)]
    add_lathe(bm, plinth_prof, segs=8, mat_idx=M_MARBLE, smooth=False, phase_offset=math.pi / 8.0, uv_scale=1.1)
    add_lathe(bm, [(0.23, 0.19), (0.20, 0.48), (0.23, 0.68), (0.31, 0.75), (0.34, 0.78)],
              segs=8, mat_idx=M_MARBLE, smooth=False, phase_offset=math.pi / 8.0, uv_scale=1.1)

    add_torus_ring(bm, (0.0, 0.0, 0.195), 0.255, 0.018, 8, 4, M_GOLD, rot=(0, 0, math.pi / 8.0), smooth=False)
    add_torus_ring(bm, (0.0, 0.0, 0.695), 0.250, 0.018, 8, 4, M_GOLD, rot=(0, 0, math.pi / 8.0), smooth=False)
    for k in range(4):
        a = k * math.pi * 0.5 + math.pi * 0.25
        add_cylinder(bm, (0.215 * math.cos(a), 0.215 * math.sin(a), 0.20),
                     (0.215 * math.cos(a), 0.215 * math.sin(a), 0.68), 0.015, 0.015, 5, M_GOLD, smooth=True)

    # 2) Tilted octagonal marble & brass star-chart lectern (tilted 26 deg toward -Y, lectern top ~1.05m)
    tilt = math.radians(26.0)
    top_c = Vector((0.0, -0.02, 0.84))
    tm = Matrix.Translation(top_c) @ Euler((tilt, 0.0, 0.0), "XYZ").to_matrix().to_4x4()

    add_lathe(bm, [(0.33, -0.055), (0.41, -0.01), (0.42, 0.024)],
              segs=8, mat_idx=M_MARBLE, center=top_c, rot=(tilt, 0.0, math.pi / 8.0), smooth=False, uv_scale=1.3)
    add_torus_ring(bm, tm @ Vector((0, 0, 0.030)), 0.405, 0.026, 8, 5, M_GOLD,
                   rot=(tilt, 0.0, math.pi / 8.0), smooth=False, uv_scale=2.0)

    # Glowing translucent celestial star-map disc recessed inside the brass rim
    add_lathe(bm, [(0.38, 0.020), (0.25, 0.034), (0.12, 0.042), (0.01, 0.044)],
              segs=16, mat_idx=M_CRYSTAL, center=top_c, rot=(tilt, 0.0, 0.0), smooth=True,
              cap_bottom=False, cap_top=True, uv_scale=1.5)

    # Concentric brass ecliptic rings, meridian crosshair & 8 cardinal studs
    add_torus_ring(bm, tm @ Vector((0, 0, 0.042)), 0.27, 0.010, 14, 4, M_GOLD, rot=(tilt, 0.0, 0.0), smooth=True)
    add_torus_ring(bm, tm @ Vector((0, 0, 0.046)), 0.135, 0.009, 12, 4, M_GOLD, rot=(tilt, 0.0, 0.0), smooth=True)
    for ang_deg in (0, 90):
        a = math.radians(ang_deg)
        p0 = tm @ Vector((-0.37 * math.cos(a), -0.37 * math.sin(a), 0.043))
        p1 = tm @ Vector(( 0.37 * math.cos(a),  0.37 * math.sin(a), 0.043))
        add_cylinder(bm, p0, p1, 0.008, 0.008, 5, M_GOLD, smooth=True)
    for k in range(8):
        a = k * math.pi * 0.25
        add_box(bm, tm @ Vector((0.405 * math.cos(a), 0.405 * math.sin(a), 0.050)),
                (0.036, 0.036, 0.022), M_GOLD, rot=(tilt, 0.0, a), uv_scale=3.0)
    add_crystal_shard(bm, tm @ Vector((0.0, 0.0, 0.044)), 0.09, 0.028, M_CRYSTAL, rot=(tilt, 0.0, 0.0), sides=6)

    # 3) Mounted brass quadrant instrument cresting cleanly right at waist-high 1.15m!
    q_piv = tm @ Vector((0.23, 0.10, 0.042))
    add_cylinder(bm, q_piv - Vector((0, 0, 0.02)), q_piv + Vector((0, 0, 0.045)), 0.020, 0.016, 6, M_GOLD, smooth=True)
    q_orig = q_piv + Vector((0.0, 0.0, 0.045))
    q_r = 0.18
    arc_pts = [q_orig + Vector((0.0, -q_r * math.cos(math.radians(5 + i * 10.5)), q_r * math.sin(math.radians(5 + i * 10.5))))
               for i in range(9)]
    add_tube_path(bm, arc_pts, 0.012, segs=5, mat_idx=M_GOLD, smooth=True)
    add_cylinder(bm, q_orig, arc_pts[0], 0.010, 0.010, 5, M_GOLD, smooth=True)
    add_cylinder(bm, q_orig, arc_pts[-1], 0.010, 0.010, 5, M_GOLD, smooth=True)
    sight_dir = Vector((0.0, -math.cos(math.radians(40)), math.sin(math.radians(40))))
    add_cylinder(bm, q_orig - sight_dir * 0.05, q_orig + sight_dir * 0.22, 0.014, 0.017, 7, M_GOLD, smooth=True)
    add_crystal_shard(bm, q_orig + sight_dir * 0.215, 0.032, 0.015, M_CRYSTAL,
                      rot=(math.radians(50), 0.0, 0.0), sides=6)

    obj = make_mesh_object("Prop_ObservatoryStarPodium", bm, mats)
    set_sharp_edges_by_angle(obj, 42.0)
    return export_fbx([obj], "Prop_ObservatoryStarPodium.fbx")


# =============================================================================
# 11. Prop_GardenSpringSpillway.fbx (~1.1k tris)
# =============================================================================

def build_garden_spring_spillway():
    clear_scene()
    mats = ["Mat_Sanctuary_Marble", "Mat_Sanctuary_Cliff", "Mat_Fountain_Water"]
    M_MARBLE, M_CLIFF, M_WATER = 0, 1, 2
    bm = bmesh.new()
    uv_layer = ensure_uv(bm)

    # 1) Sculpted mossy cliff boulder spring-head horseshoe grotto (Z=0.0..1.85m)
    boulder_specs = [
        (( 0.00,  1.05, 0.92), (1.06, 0.74, 0.96), 201, 2, 0.22, 0.30),
        ((-1.15,  0.55, 0.70), (0.76, 0.74, 0.76), 202, 2, 0.20, 0.28),
        (( 1.18,  0.50, 0.66), (0.74, 0.70, 0.72), 203, 2, 0.20, 0.28),
        ((-1.28, -0.35, 0.36), (0.54, 0.56, 0.42), 204, 1, 0.18, 0.25),
        (( 1.26, -0.38, 0.34), (0.52, 0.54, 0.40), 205, 1, 0.18, 0.25),
        (( 0.08,  0.96, 1.56), (0.72, 0.56, 0.34), 206, 1, 0.18, 0.35),
        ((-0.82,  1.10, 1.32), (0.52, 0.48, 0.42), 207, 1, 0.18, 0.30),
        (( 0.88,  1.04, 1.24), (0.50, 0.46, 0.38), 208, 1, 0.18, 0.30),
    ]
    for pos, rads, seed, subd, amp, ftop in boulder_specs:
        add_rock_boulder(bm, pos, rads, M_CLIFF, seed=seed, subdivs=subd,
                         noise_amp=amp, flat_top=ftop, flat_bottom=0.25, uv_scale=0.45)

    # 2) Carved classical marble upper spring weir & stepped lower turquoise catch-pool basin
    add_box(bm, (0.0, 0.50, 0.80), (1.12, 0.76, 0.22), M_MARBLE, bevel=0.025, uv_scale=0.75)
    for sx in (-0.50, 0.50):
        add_box(bm, (sx, 0.46, 0.98), (0.18, 0.78, 0.18), M_MARBLE, bevel=0.022, uv_scale=0.8)
    add_box(bm, (0.0, 0.04, 0.62), (0.96, 0.38, 0.14), M_MARBLE, bevel=0.022, uv_scale=0.8)

    rim_segs = 14
    arc_start = math.radians(-62.0)
    arc_end = math.radians(242.0)
    r_in, r_out = 0.94, 1.18
    rim_cs = [
        (r_in, 0.00), (r_out, 0.00), (r_out, 0.38),
        (r_out - 0.03, 0.43), (r_in + 0.03, 0.43), (r_in, 0.38),
    ]
    r_rings = []
    for i in range(rim_segs + 1):
        ang = arc_start + (arc_end - arc_start) * (i / rim_segs)
        ca, sa = math.cos(ang), math.sin(ang)
        r_rings.append([bm.verts.new(Vector((r * ca, -0.26 + r * sa, z))) for r, z in rim_cs])
    m_faces = []
    for i in range(rim_segs):
        r0, r1 = r_rings[i], r_rings[i + 1]
        for ci in range(len(rim_cs)):
            cn = (ci + 1) % len(rim_cs)
            f = bm.faces.new((r0[ci], r0[cn], r1[cn], r1[ci]))
            f.material_index = M_MARBLE
            f.smooth = True
            m_faces.append(f)
    for cap_r, rev in ((r_rings[0], True), (r_rings[-1], False)):
        f = bm.faces.new(list(reversed(cap_r)) if rev else cap_r)
        f.material_index = M_MARBLE
        f.smooth = False
        m_faces.append(f)
    box_project_faces(m_faces, uv_layer, scale=0.75)

    add_lathe(bm, [(1.02, 0.00), (1.02, 0.14)], segs=14, mat_idx=M_MARBLE, center=(0.0, -0.26, 0.0), smooth=False, uv_scale=0.7)
    add_box(bm, (0.0, -1.24, 0.16), (0.98, 0.56, 0.26), M_MARBLE, bevel=0.025, uv_scale=0.8)
    for sx in (-0.48, 0.48):
        add_box(bm, (sx, -1.24, 0.34), (0.16, 0.58, 0.16), M_MARBLE, bevel=0.020, uv_scale=0.8)

    # 3) Translucent animated turquoise water cascade + catch-pool + front spillway tongue!
    w_profile = [
        ( 0.84, 0.96, 0.42, 0.00),
        ( 0.32, 0.95, 0.40, 0.30),
        ( 0.14, 0.91, 0.38, 0.45),
        ( 0.04, 0.72, 0.42, 0.62),
        (-0.08, 0.67, 0.44, 0.74),
        (-0.20, 0.38, 0.56, 0.95),
    ]
    w_rows = [([bm.verts.new(Vector((hw * (k / 4.0 * 2.0 - 1.0), y, z))) for k in range(5)], vf)
              for y, z, hw, vf in w_profile]
    for i in range(len(w_rows) - 1):
        r0, v0 = w_rows[i]
        r1, v1 = w_rows[i + 1]
        for k in range(4):
            f = bm.faces.new((r0[k], r0[k + 1], r1[k + 1], r1[k]))
            f.material_index = M_WATER
            f.smooth = True
            f.loops[0][uv_layer].uv = (k / 4.0, v0)
            f.loops[1][uv_layer].uv = ((k + 1) / 4.0, v0)
            f.loops[2][uv_layer].uv = ((k + 1) / 4.0, v1)
            f.loops[3][uv_layer].uv = (k / 4.0, v1)

    pool_c = bm.verts.new(Vector((0.0, -0.26, 0.355)))
    p_ring = [bm.verts.new(Vector((0.99 * math.cos(2 * math.pi * i / 16.0),
                                   -0.26 + 0.99 * math.sin(2 * math.pi * i / 16.0), 0.355))) for i in range(16)]
    for i in range(16):
        j = (i + 1) % 16
        f = bm.faces.new((pool_c, p_ring[i], p_ring[j]))
        f.material_index = M_WATER
        f.smooth = True
        for lp in f.loops:
            lp[uv_layer].uv = (lp.vert.co.x * 0.45 + 0.5, lp.vert.co.y * 0.45 + 0.5)

    sp_profile = [
        (-1.02, 0.355, 0.40, 0.00),
        (-1.38, 0.335, 0.38, 0.35),
        (-1.54, 0.250, 0.39, 0.58),
        (-1.66, 0.040, 0.43, 0.95),
    ]
    sp_rows = [([bm.verts.new(Vector((hw * (k / 4.0 * 2.0 - 1.0), y, z))) for k in range(5)], vf)
               for y, z, hw, vf in sp_profile]
    for i in range(len(sp_rows) - 1):
        r0, v0 = sp_rows[i]
        r1, v1 = sp_rows[i + 1]
        for k in range(4):
            f = bm.faces.new((r0[k], r0[k + 1], r1[k + 1], r1[k]))
            f.material_index = M_WATER
            f.smooth = True
            f.loops[0][uv_layer].uv = (k / 4.0, v0)
            f.loops[1][uv_layer].uv = ((k + 1) / 4.0, v0)
            f.loops[2][uv_layer].uv = ((k + 1) / 4.0, v1)
            f.loops[3][uv_layer].uv = (k / 4.0, v1)

    obj = make_mesh_object("Prop_GardenSpringSpillway", bm, mats)
    set_sharp_edges_by_angle(obj, 42.0)
    return export_fbx([obj], "Prop_GardenSpringSpillway.fbx")


# =============================================================================
# 12. Flora_SakuraWeepingTree.fbx (~2.6k tris, height ~6.8m!)
# =============================================================================

def build_sakura_weeping_tree():
    clear_scene()
    rng = random.Random(1212)

    # --- Child 1: Gracefully arching dark cherry trunk + cantilevered weeping boughs ---
    tbm = bmesh.new()

    trunk_pts = [
        Vector(( 0.00,  0.00, -0.26)),
        Vector(( 0.04, -0.02,  0.55)),
        Vector(( 0.22, -0.10,  1.45)),
        Vector(( 0.46, -0.14,  2.35)),
        Vector(( 0.54, -0.06,  3.22)),
        Vector(( 0.38,  0.08,  3.98)),
        Vector(( 0.16,  0.14,  4.62)),
    ]
    trunk_rads = [0.44, 0.34, 0.28, 0.24, 0.20, 0.14, 0.08]
    add_tube_path(tbm, trunk_pts, trunk_rads, segs=8, mat_idx=0, smooth=True, uv_scale=0.65)

    for ri in range(4):
        ang = ri * math.pi * 0.5 + 0.35
        r_pts = [
            Vector((0.20 * math.cos(ang), 0.20 * math.sin(ang),  0.48)),
            Vector((0.52 * math.cos(ang), 0.52 * math.sin(ang),  0.10)),
            Vector((0.92 * math.cos(ang), 0.92 * math.sin(ang), -0.28)),
        ]
        add_tube_path(tbm, r_pts, [0.16, 0.11, 0.05], segs=5, mat_idx=0, smooth=True, uv_scale=0.8)

    bough_specs = [
        (Vector((0.46, -0.12, 2.52)), -35,  3.20, 4.38, 3.60, 0.15),
        (Vector((0.52, -0.08, 3.00)),  55,  2.92, 4.76, 4.05, 0.14),
        (Vector((0.48, -0.06, 3.15)), 145,  3.10, 4.98, 4.18, 0.14),
        (Vector((0.42, -0.10, 2.82)), -135, 2.82, 4.48, 3.65, 0.13),
        (Vector((0.30,  0.08, 4.05)),  10,  2.20, 5.48, 5.00, 0.11),
    ]
    for bi, (s_pt, ang_d, reach, peak_z, tip_z, br) in enumerate(bough_specs):
        ang = math.radians(ang_d)
        dx, dy = math.cos(ang), math.sin(ang)
        pts, rads = [], []
        for k in range(6):
            t = k / 5.0
            z = s_pt.z * (1.0 - t) + tip_z * t + (peak_z - (s_pt.z + tip_z) * 0.5) * math.sin(t * math.pi)
            sway_lat = 0.22 * math.sin(t * math.pi) * (1 if bi % 2 == 0 else -1)
            pts.append(Vector((s_pt.x + dx * reach * t - dy * sway_lat,
                               s_pt.y + dy * reach * t + dx * sway_lat, z)))
            rads.append(br * (1.0 - t * 0.72))
        add_tube_path(tbm, pts, rads, segs=6, mat_idx=0, smooth=True, uv_scale=0.8)

        for side in (-1.0, 1.0):
            base_k = 2 if side < 0 else 3
            sp = pts[base_k]
            s_ang = ang + side * math.radians(42.0)
            s_reach = reach * 0.44
            s_pts = [
                sp,
                sp + Vector((math.cos(s_ang) * s_reach * 0.55, math.sin(s_ang) * s_reach * 0.55, 0.34)),
                sp + Vector((math.cos(s_ang) * s_reach,        math.sin(s_ang) * s_reach,       -0.12)),
            ]
            add_tube_path(tbm, s_pts, [rads[base_k] * 0.65, rads[base_k] * 0.42, 0.025],
                          segs=5, mat_idx=0, smooth=True, uv_scale=0.9)

    trunk_obj = make_mesh_object("Sakura_Trunk", tbm, ["Mat_TreeBark"])
    set_sharp_edges_by_angle(trunk_obj, 55.0)

    # --- Child 2: Voluminous sakura blossom cloud crown + rich weeping blossom curtains ---
    fbm = bmesh.new()
    fuv = ensure_uv(fbm)

    cloud_pads = [
        (Vector(( 0.24,  0.05, 5.56)), 2.02, 1.92, 1.05, 148),  # sunlit crown crest right at ~6.80m!
        (Vector(( 2.40, -1.60, 4.38)), 1.60, 1.44, 0.90,  90),
        (Vector(( 1.72,  2.00, 4.78)), 1.54, 1.46, 0.90,  86),
        (Vector((-2.00,  1.52, 4.88)), 1.60, 1.48, 0.92,  90),
        (Vector((-1.52, -1.90, 4.40)), 1.50, 1.42, 0.88,  86),
    ]
    ref_ellipsoids = []
    for p_center, rx, ry, rz, count in cloud_pads:
        ref_ellipsoids.append((tuple(p_center), (rx * 1.05, ry * 1.05, rz * 1.08)))
        for i in range(count):
            t = (i + 0.5) / count
            phi = math.acos(1.0 - 1.78 * t)
            theta = i * 2.3999632 + rng.uniform(-0.22, 0.22)
            shell = rng.uniform(0.54, 1.02)
            local = Vector((
                rx * shell * math.sin(phi) * math.cos(theta),
                ry * shell * math.sin(phi) * math.sin(theta),
                rz * shell * math.cos(phi),
            ))
            pos = p_center + local
            out_n = Vector((local.x / rx, local.y / ry, local.z / rz)).normalized()
            jitter_n = (out_n + Vector((rng.uniform(-0.32, 0.32), rng.uniform(-0.32, 0.32), rng.uniform(-0.22, 0.28)))).normalized()
            w = rng.uniform(0.62, 0.96)
            h = w * rng.uniform(0.88, 1.12)
            add_foliage_card(fbm, fuv, pos, jitter_n, w, h, roll=rng.uniform(0, 6.28),
                             cup_depth=0.05, mat_idx=0, flip_u=(i % 2 == 0))

    # Long trailing layered weeping sakura blossom curtains!
    strand_origins = []
    for p_center, rx, ry, rz, _ in cloud_pads:
        n_strands = 12 if p_center.z < 5.2 else 8
        for si in range(n_strands):
            ang = (2.0 * math.pi * si / n_strands) + rng.uniform(-0.22, 0.22)
            rad_f = rng.uniform(0.68, 1.05)
            origin = Vector((
                p_center.x + rx * rad_f * math.cos(ang),
                p_center.y + ry * rad_f * math.sin(ang),
                p_center.z - rz * rng.uniform(0.15, 0.44),
            ))
            if math.hypot(origin.x - 0.30, origin.y) < 1.15:
                continue
            drop_len = min(rng.uniform(1.55, 2.50), max(0.85, origin.z - 1.85))
            strand_origins.append((origin, ang, drop_len))

    ref_ellipsoids.append(((0.20, 0.0, 3.80), (3.45, 3.30, 2.38)))

    for si, (orig, ang, drop_len) in enumerate(strand_origins):
        n_cards = 6 if drop_len < 1.85 else 8
        out_dir = Vector((math.cos(ang), math.sin(ang), 0.0))
        tan_dir = Vector((-math.sin(ang), math.cos(ang), 0.0))
        for ci in range(n_cards):
            frac = ci / max(1, n_cards - 1)
            pos = orig + Vector((0.0, 0.0, -drop_len * frac))
            pos += out_dir * (0.18 * math.sin(frac * math.pi * 0.7))
            pos += tan_dir * (0.10 * math.sin(frac * 3.1 + si))
            rot_yaw = ang + (0.65 if ci % 2 == 0 else -0.65) + rng.uniform(-0.2, 0.2)
            face_n = Vector((math.cos(rot_yaw), math.sin(rot_yaw), 0.18 - frac * 0.10)).normalized()
            w = rng.uniform(0.46, 0.62) * (1.0 - frac * 0.34)
            h = rng.uniform(0.56, 0.72) * (1.0 - frac * 0.22)
            add_foliage_card(fbm, fuv, pos, face_n, w, h, roll=rng.uniform(-0.35, 0.35),
                             cup_depth=0.035, mat_idx=0, flip_u=((ci + si) % 2 == 0))

    canopy_obj = make_mesh_object("Sakura_Canopy", fbm, ["Mat_BlossomFoliage"], recalculate_normals=False)
    transfer_spherical_normals(canopy_obj, ref_ellipsoids)

    def sakura_vcol(vco, uv):
        rad = math.hypot(vco.x - 0.25, vco.y)
        curtain_hang = max(0.0, (4.30 - vco.z) / 2.45)
        r_wind = min(1.0, 0.24 + (rad / 4.2) * 0.45 + curtain_hang * 0.48)
        g_height = max(0.06, min(1.0, (vco.z - 1.80) / 4.95))
        b_tip = max(0.0, min(0.92, (rad / 4.0) * 0.55 + max(0.0, (vco.z - 5.1) / 1.7) * 0.40 + curtain_hang * 0.22))
        return (r_wind, g_height, b_tip)

    bake_vertex_colors(canopy_obj, sakura_vcol)
    return export_fbx([trunk_obj, canopy_obj], "Flora_SakuraWeepingTree.fbx")


# =============================================================================
# 13. Flora_CypressColumnar.fbx (~1.1k tris, 5.4m tall!)
# =============================================================================

def build_cypress_columnar():
    clear_scene()
    rng = random.Random(1313)

    # --- Child 1: Carved octagonal marble & gold urn planter (Z=0.0..0.95m) ---
    pbm = bmesh.new()
    planter_mats = ["Mat_Sanctuary_Marble", "Mat_Sanctuary_Gold"]
    M_MARBLE, M_GOLD = 0, 1

    urn_prof = [
        (0.46, 0.00), (0.46, 0.10), (0.38, 0.17), (0.30, 0.28),
        (0.42, 0.52), (0.48, 0.80), (0.52, 0.90), (0.52, 0.95), (0.42, 0.95), (0.39, 0.84),
    ]
    add_lathe(pbm, urn_prof, segs=8, mat_idx=M_MARBLE, smooth=False,
              cap_bottom=True, cap_top=True, phase_offset=math.pi / 8.0, uv_scale=1.1)
    add_torus_ring(pbm, (0.0, 0.0, 0.22), 0.335, 0.020, 8, 4, M_GOLD, rot=(0, 0, math.pi / 8.0), smooth=False)
    add_torus_ring(pbm, (0.0, 0.0, 0.54), 0.438, 0.018, 8, 4, M_GOLD, rot=(0, 0, math.pi / 8.0), smooth=False)
    add_torus_ring(pbm, (0.0, 0.0, 0.91), 0.528, 0.022, 8, 4, M_GOLD, rot=(0, 0, math.pi / 8.0), smooth=False)
    for k in range(8):
        a = k * math.pi * 0.25 + math.pi * 0.125
        add_box(pbm, (0.465 * math.cos(a), 0.465 * math.sin(a), 0.72), (0.062, 0.062, 0.062),
                M_GOLD, rot=(0.0, 0.0, a), uv_scale=2.5)

    planter_obj = make_mesh_object("Cypress_Planter", pbm, planter_mats)
    set_sharp_edges_by_angle(planter_obj, 42.0)

    # --- Child 2: Sleek sculpted Mediterranean columnar Italian cypress (Z=0.86..5.40m) ---
    fbm = bmesh.new()
    fuv = ensure_uv(fbm)

    def cypress_radius(z):
        t = max(0.0, min(1.0, (z - 0.86) / (5.40 - 0.86)))
        base_env = 0.58 * (math.sin(min(1.0, t * 1.15) * math.pi) ** 0.58) * ((1.0 - t) ** 0.42 + 0.10)
        if t < 0.08:
            base_env = 0.30 + (t / 0.08) * 0.22
        elif t > 0.85:
            base_env *= max(0.03, (1.0 - t) / 0.15)
        ripple = 1.0 + 0.09 * math.sin(t * 5.0 * math.pi)
        return max(0.03, base_env * ripple)

    n_outer = 292
    for i in range(n_outer):
        t = (i + 0.5) / n_outer
        z = 0.96 + t * (5.28 - 0.96)
        r = cypress_radius(z) * rng.uniform(0.75, 1.02)
        theta = i * 2.3999632 + rng.uniform(-0.18, 0.18)
        pos = Vector((r * math.cos(theta), r * math.sin(theta), z))
        out_n = Vector((math.cos(theta), math.sin(theta), 0.32 + 0.25 * t)).normalized()
        out_n = (out_n + Vector((rng.uniform(-0.22, 0.22), rng.uniform(-0.22, 0.22), rng.uniform(-0.15, 0.18)))).normalized()
        scale_t = 1.0 - t * 0.48
        w = rng.uniform(0.32, 0.44) * scale_t + 0.09
        h = rng.uniform(0.42, 0.56) * scale_t + 0.11
        add_foliage_card(fbm, fuv, pos, out_n, w, h, roll=rng.uniform(-0.35, 0.35),
                         cup_depth=0.032, mat_idx=0, flip_u=(i % 2 == 0), min_z=0.84)

    n_inner = 48
    for i in range(n_inner):
        t = (i + 0.5) / n_inner
        z = 1.02 + t * (5.16 - 1.02)
        r = cypress_radius(z) * 0.32
        theta = i * 2.3999632
        pos = Vector((r * math.cos(theta), r * math.sin(theta), z))
        nrm = Vector((math.cos(theta + 1.2), math.sin(theta + 1.2), 0.2)).normalized()
        w = 0.42 * (1.0 - t * 0.52) + 0.09
        add_foliage_card(fbm, fuv, pos, nrm, w, w * 1.12, roll=rng.uniform(0, 6.28),
                         cup_depth=0.02, mat_idx=0, flip_u=(i % 2 == 0), min_z=0.84)

    for k in range(3):
        a = k * (2.0 * math.pi / 3.0)
        add_foliage_card(fbm, fuv, (0.02 * math.cos(a), 0.02 * math.sin(a), 5.28),
                         (math.cos(a), math.sin(a), 0.45), 0.20, 0.26, roll=0.0, cup_depth=0.015, mat_idx=0)

    foliage_obj = make_mesh_object("Cypress_Foliage", fbm, ["Mat_SanctuaryFoliage"], recalculate_normals=False)
    prof_pts = [(cypress_radius(0.86 + (k / 16.0) * (5.40 - 0.86)), 0.86 + (k / 16.0) * (5.40 - 0.86))
                for k in range(17)]
    prof_pts[-1] = (0.01, 5.42)
    transfer_profile_normals(foliage_obj, prof_pts, segs=20)

    def cypress_vcol(vco, uv):
        t = max(0.0, min(1.0, (vco.z - 0.84) / (5.40 - 0.84)))
        r_wind = 0.08 + 0.88 * (t ** 1.45)
        g_height = 0.06 + 0.94 * t
        rad = math.hypot(vco.x, vco.y)
        b_tip = max(0.0, min(0.82, t * 0.52 + (rad / 0.64) * 0.30))
        return (r_wind, g_height, b_tip)

    bake_vertex_colors(foliage_obj, cypress_vcol)
    return export_fbx([planter_obj, foliage_obj], "Flora_CypressColumnar.fbx")


# =============================================================================
# 14 & 15. Flora_BlossomShrub_A.fbx & Flora_BlossomShrub_B.fbx (~550 tris each)
# =============================================================================

def _build_blossom_shrub(filename, obj_name, mat_name, lobes, seed, total_cards=274):
    """
    Lush dome-shaped flowering bush (diameter ~1.35m, height ~0.85m, seated cleanly at Z=-0.04..0.86m)
    with Data-Transferred smooth spherical dome normals & wind/height/tip vertex colors.
    """
    clear_scene()
    rng = random.Random(seed)
    fbm = bmesh.new()
    fuv = ensure_uv(fbm)

    total_w = sum(l[4] for l in lobes)
    ref_ellipsoids = []
    for l_idx, (lc, rx, ry, rz, w_lobe) in enumerate(lobes):
        ref_ellipsoids.append((tuple(lc), (rx * 1.05, ry * 1.05, rz * 1.06)))
        n_lobe = max(24, int(round(total_cards * (w_lobe / total_w))))
        n_outer = int(n_lobe * 0.78)
        n_inner = n_lobe - n_outer

        for i in range(n_outer):
            t = (i + 0.5) / n_outer
            phi = math.acos(1.0 - t * 0.96)
            theta = i * 2.3999632 + l_idx * 1.7 + rng.uniform(-0.20, 0.20)
            shell = rng.uniform(0.78, 1.02)
            local = Vector((
                rx * shell * math.sin(phi) * math.cos(theta),
                ry * shell * math.sin(phi) * math.sin(theta),
                rz * shell * math.cos(phi),
            ))
            pos = lc + local
            pos.z = max(0.14, pos.z)
            out_n = Vector((local.x / rx, local.y / ry, max(0.10, local.z / rz))).normalized()
            nrm = (out_n + Vector((rng.uniform(-0.26, 0.26), rng.uniform(-0.26, 0.26), rng.uniform(-0.16, 0.24)))).normalized()
            sz = rng.uniform(0.28, 0.40)
            add_foliage_card(fbm, fuv, pos, nrm, sz, sz * rng.uniform(0.88, 1.10),
                             roll=rng.uniform(0, 6.28), cup_depth=0.030, mat_idx=0,
                             flip_u=(i % 2 == 0), min_z=-0.04)

        for i in range(n_inner):
            t = (i + 0.5) / n_inner
            phi = math.acos(1.0 - t * 0.88)
            theta = i * 2.3999632 + 0.8 + l_idx
            shell = rng.uniform(0.32, 0.66)
            local = Vector((
                rx * shell * math.sin(phi) * math.cos(theta),
                ry * shell * math.sin(phi) * math.sin(theta),
                rz * shell * math.cos(phi),
            ))
            pos = lc + local
            pos.z = max(0.16, pos.z)
            nrm = Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(0.15, 1.0))).normalized()
            sz = rng.uniform(0.30, 0.42)
            add_foliage_card(fbm, fuv, pos, nrm, sz, sz, roll=rng.uniform(0, 6.28),
                             cup_depth=0.024, mat_idx=0, flip_u=(i % 2 == 1), min_z=-0.04)

    obj = make_mesh_object(obj_name, fbm, [mat_name], recalculate_normals=False)
    transfer_spherical_normals(obj, ref_ellipsoids)

    max_h = max(lc.z + rz for lc, _, _, rz, _ in lobes)

    def shrub_vcol(vco, uv):
        h_frac = max(0.0, min(1.0, vco.z / max(0.1, max_h)))
        rad = math.hypot(vco.x, vco.y)
        r_wind = min(0.92, 0.08 + h_frac * 0.64 + (rad / 0.82) * 0.22)
        g_height = max(0.06, min(1.0, 0.08 + h_frac * 0.92))
        b_tip = max(0.0, min(0.85, h_frac * 0.55 + (rad / 0.82) * 0.30))
        return (r_wind, g_height, b_tip)

    bake_vertex_colors(obj, shrub_vcol)
    return export_fbx([obj], filename)


def build_blossom_shrub_a():
    # Lush asymmetric emerald-white sanctuary dome bush (diameter ~1.35m, height ~0.86m)
    lobes = [
        (Vector(( 0.00,  0.00, 0.08)), 0.54, 0.50, 0.66, 0.72),
        (Vector(( 0.26, -0.13, 0.06)), 0.36, 0.35, 0.48, 0.28),
    ]
    return _build_blossom_shrub(
        "Flora_BlossomShrub_A.fbx",
        "Flora_BlossomShrub_A",
        "Mat_SanctuaryFoliage",
        lobes,
        seed=1414,
        total_cards=274,
    )


def build_blossom_shrub_b():
    # Twin-mound pillowy sakura-rose azalea cluster (diameter ~1.38m, height ~0.85m)
    lobes = [
        (Vector((-0.17,  0.04, 0.08)), 0.48, 0.46, 0.65, 0.56),
        (Vector(( 0.24, -0.07, 0.06)), 0.42, 0.42, 0.54, 0.44),
    ]
    return _build_blossom_shrub(
        "Flora_BlossomShrub_B.fbx",
        "Flora_BlossomShrub_B",
        "Mat_BlossomFoliage",
        lobes,
        seed=1515,
        total_cards=276,
    )


# =============================================================================
# Main Execution Pipeline
# =============================================================================

BUILDERS = [
    build_cantilever_tree_balcony,
    build_marble_bench_curved,
    build_marble_bench_straight,
    build_archivist_station,
    build_skiffwright_bench,
    build_wharf_cargo_cluster,
    build_wharf_gangplank_and_mooring,
    build_wharf_kiosk_awning,
    build_amphora_alcove_urn,
    build_observatory_star_podium,
    build_garden_spring_spillway,
    build_sakura_weeping_tree,
    build_cypress_columnar,
    build_blossom_shrub_a,
    build_blossom_shrub_b,
]


def main():
    print("=" * 88)
    print(f"Beyond the Blue — Exporting {len(BUILDERS)} Phase 2 Storytelling Props & Flora FBXs")
    print(f"Output directory: {OUT_DIR}")
    print("=" * 88)
    results = []
    for fn in BUILDERS:
        results.append(fn())
    print("=" * 88)
    total_tris = sum(r["tris"] for r in results)
    print(f"ALL {len(results)} ASSETS EXPORTED SUCCESSFULLY! Total triangles across library: {total_tris:,}")
    print("=" * 88)


if __name__ == "__main__":
    main()
