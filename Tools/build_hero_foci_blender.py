r"""
Beyond the Blue — Phase 3 Hero Floating Signature Weapons Builder
Blender 5.3 Python Script -> Exports 2 sculpted floating foci into Assets/_Project/Art/Characters/Shared/:
  1. Weapon_Caelum_AbyssAstrolabe.fbx (~950 tris, diameter ~0.58m)
  2. Weapon_Nyx_MeridianCompass.fbx   (~1,050 tris, diameter ~0.60m)

Conventions:
- Blender 5.3 rule: attach materials to mesh.materials BEFORE bm.to_mesh(mesh) so polygon.material_index
  slots survive cleanly into FBX.
- Exported via bake_space_transform=True, axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE',
  colors_type='SRGB' so Blender +Z maps to Unity +Y and all sub-objects pivot cleanly at (0, 0, 0)
  for HeroIdentityController ring counter-rotation & crystal core spin!
- Materials match project standard names: Mat_Sanctuary_Gold, Mat_Sanctuary_Crystal.

Run with:
  "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" --background --python Tools/build_hero_foci_blender.py
"""

import math
import os

import bmesh
import bpy
from mathutils import Euler, Matrix, Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, ".."))
OUT_DIR = os.path.join(PROJECT_ROOT, "Assets", "_Project", "Art", "Characters", "Shared")
os.makedirs(OUT_DIR, exist_ok=True)


# =============================================================================
# Core Scene, Material & Blender 5.3 Safe Mesh Helpers
# =============================================================================

MAT_SPECS = {
    "Mat_Sanctuary_Gold":    ((0.90, 0.72, 0.28, 1.0), 0.90, 0.24),
    "Mat_Sanctuary_Crystal": ((0.18, 0.86, 0.98, 1.0), 0.08, 0.12),
}


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def get_mat(name):
    mat = bpy.data.materials.get(name)
    if mat is not None:
        return mat
    mat = bpy.data.materials.new(name=name)
    col, met, rough = MAT_SPECS.get(name, ((0.85, 0.85, 0.85, 1.0), 0.0, 0.5))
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


def ensure_uv_and_project(bm, scale=2.2):
    """Assign clean triplanar box UVs so specular/MatCap and tangents are artifact-free."""
    uv_layer = bm.loops.layers.uv.verify()
    for f in bm.faces:
        n = f.normal
        ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
        for loop in f.loops:
            co = loop.vert.co
            if az >= ax and az >= ay:
                u, v = co.x * scale + 0.5, co.y * scale + 0.5
            elif ax >= ay and ax >= az:
                u, v = co.y * scale + 0.5, co.z * scale + 0.5
            else:
                u, v = co.x * scale + 0.5, co.z * scale + 0.5
            loop[uv_layer].uv = (u, v)


def make_mesh_object(name, bm, mat_names, sharp_angle_deg=38.0):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ensure_uv_and_project(bm)

    mesh = bpy.data.meshes.new(name)
    # CRITICAL Blender 5.3 rule: attach ALL material slots BEFORE bm.to_mesh(mesh)!
    for mname in mat_names:
        mesh.materials.append(get_mat(mname))

    bm.to_mesh(mesh)
    bm.free()

    # Preserve crisp faceted bevel highlights while smoothing gentle curves
    bm2 = bmesh.new()
    bm2.from_mesh(mesh)
    thresh = math.radians(sharp_angle_deg)
    for e in bm2.edges:
        if len(e.link_faces) == 2:
            f0, f1 = e.link_faces[0], e.link_faces[1]
            if not f0.smooth or not f1.smooth:
                e.smooth = False
            else:
                e.smooth = (f0.normal.angle(f1.normal, 0.0) <= thresh)
        else:
            e.smooth = False
    bm2.to_mesh(mesh)
    bm2.free()
    mesh.update()

    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    return obj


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
    print(f"[EXPORTED] {filename:38s} | {tris:4d} tris | {size_kb:5.1f} KB | mats={mats}")
    return filepath, tris, mats


# =============================================================================
# Sculpted Celestial Geometry Primitives (BMesh)
# =============================================================================

def add_swept_ring(bm, radius, profile_2d, segments, mat_idx=0, xform=None, smooth=True):
    """
    Sweep a closed 2D cross-section profile [(dr, dz), ...] around the XY plane circle of `radius`.
    """
    if xform is None:
        xform = Matrix.Identity(4)
    n_prof = len(profile_2d)
    rings = []
    for s in range(segments):
        ang = (2.0 * math.pi * s) / segments
        ca, sa = math.cos(ang), math.sin(ang)
        ring_verts = []
        for dr, dz in profile_2d:
            r = radius + dr
            p = Vector((ca * r, sa * r, dz))
            v = bm.verts.new(xform @ p)
            ring_verts.append(v)
        rings.append(ring_verts)

    for s in range(segments):
        r0 = rings[s]
        r1 = rings[(s + 1) % segments]
        for p in range(n_prof):
            p_next = (p + 1) % n_prof
            f = bm.faces.new((r0[p], r1[p], r1[p_next], r0[p_next]))
            f.material_index = mat_idx
            f.smooth = smooth


def add_faceted_spire(bm, base_w, base_d, length, base_offset=0.0, mat_idx=0, xform=None, waist_t=0.22, waist_scale=1.22):
    """
    Sculpted diamond-section celestial spire pointing along +X from x=base_offset to x=base_offset+length.
    """
    if xform is None:
        xform = Matrix.Identity(4)

    def make_quad_ring(x, w, d):
        pts = [
            Vector((x, 0.0, d)),
            Vector((x, w, 0.0)),
            Vector((x, 0.0, -d)),
            Vector((x, -w, 0.0)),
        ]
        return [bm.verts.new(xform @ pt) for pt in pts]

    x0 = base_offset
    x1 = base_offset + length * waist_t
    x2 = base_offset + length

    r0 = make_quad_ring(x0, base_w * 0.78, base_d * 0.85)
    r1 = make_quad_ring(x1, base_w * waist_scale, base_d * waist_scale)
    v_tip = bm.verts.new(xform @ Vector((x2, 0.0, 0.0)))
    v_tail = bm.verts.new(xform @ Vector((x0 - length * 0.06, 0.0, 0.0)))

    for i in range(4):
        j = (i + 1) % 4
        # Base cap pyramid
        f_back = bm.faces.new((v_tail, r0[j], r0[i]))
        f_back.material_index = mat_idx
        f_back.smooth = False
        # Collar flare quad
        f_mid = bm.faces.new((r0[i], r0[j], r1[j], r1[i]))
        f_mid.material_index = mat_idx
        f_mid.smooth = False
        # Sharp tapered spire tip
        f_tip = bm.faces.new((r1[i], r1[j], v_tip))
        f_tip.material_index = mat_idx
        f_tip.smooth = False


def add_diamond_pip(bm, sx, sy, sz, mat_idx=0, xform=None):
    """Compact 8-triangle beveled octahedron pip/stud/jewel inlay."""
    if xform is None:
        xform = Matrix.Identity(4)
    v_px = bm.verts.new(xform @ Vector((sx, 0.0, 0.0)))
    v_nx = bm.verts.new(xform @ Vector((-sx, 0.0, 0.0)))
    v_py = bm.verts.new(xform @ Vector((0.0, sy, 0.0)))
    v_ny = bm.verts.new(xform @ Vector((0.0, -sy, 0.0)))
    v_pz = bm.verts.new(xform @ Vector((0.0, 0.0, sz)))
    v_nz = bm.verts.new(xform @ Vector((0.0, 0.0, -sz)))

    tris = [
        (v_px, v_py, v_pz), (v_py, v_nx, v_pz), (v_nx, v_ny, v_pz), (v_ny, v_px, v_pz),
        (v_py, v_px, v_nz), (v_nx, v_py, v_nz), (v_ny, v_nx, v_nz), (v_px, v_ny, v_nz),
    ]
    for tri in tris:
        f = bm.faces.new(tri)
        f.material_index = mat_idx
        f.smooth = False


def add_curved_crescent_fin(bm, inner_r, outer_peak_r, start_deg, end_deg, steps, half_thick, mat_idx=0, xform=None):
    """
    Sculpted curved anime crescent fin hugging the outer rim of an astrolabe ring and sweeping gracefully
    to tapered dagger-crescent tips.
    """
    if xform is None:
        xform = Matrix.Identity(4)

    rings = []
    for i in range(steps + 1):
        t = i / float(steps)
        ang = math.radians(start_deg + (end_deg - start_deg) * t)
        ca, sa = math.cos(ang), math.sin(ang)

        # Asymmetric sweeping sickle profile peaking near t=0.38 and tapering sharply at both tips
        arch = math.sin(math.pi * (t ** 0.82))
        r_in = inner_r + 0.008 * (1.0 - arch)
        r_out = inner_r + (outer_peak_r - inner_r) * (0.18 + 0.82 * arch)
        r_mid = r_in + (r_out - r_in) * 0.42
        z_t = half_thick * (0.25 + 0.75 * arch)

        if i == 0 or i == steps:
            tip_r = inner_r + (outer_peak_r - inner_r) * 0.14
            v_tip = bm.verts.new(xform @ Vector((ca * tip_r, sa * tip_r, 0.0)))
            rings.append([v_tip])
        else:
            pts = [
                Vector((ca * r_in,  sa * r_in,  0.0)),
                Vector((ca * r_mid, sa * r_mid, z_t)),
                Vector((ca * r_out, sa * r_out, 0.0)),
                Vector((ca * r_mid, sa * r_mid, -z_t)),
            ]
            rings.append([bm.verts.new(xform @ pt) for pt in pts])

    for i in range(steps):
        a = rings[i]
        b = rings[i + 1]
        if len(a) == 1 and len(b) == 4:
            for k in range(4):
                kn = (k + 1) % 4
                f = bm.faces.new((a[0], b[k], b[kn]))
                f.material_index = mat_idx
                f.smooth = False
        elif len(a) == 4 and len(b) == 1:
            for k in range(4):
                kn = (k + 1) % 4
                f = bm.faces.new((a[k], b[0], a[kn]))
                f.material_index = mat_idx
                f.smooth = False
        elif len(a) == 4 and len(b) == 4:
            for k in range(4):
                kn = (k + 1) % 4
                f = bm.faces.new((a[k], b[k], b[kn], a[kn]))
                f.material_index = mat_idx
                f.smooth = False


def add_faceted_crystal_core(bm, sides, radius_major, radius_minor, half_height, waist_half_h, mat_idx=0, xform=None):
    """
    Luminous faceted crystal octahedron/star-bipyramid with a crisp chamfered equatorial girdle so every facet
    catches vivid cel rim & specular highlights.
    """
    if xform is None:
        xform = Matrix.Identity(4)

    upper = []
    lower = []
    for i in range(sides):
        ang = (2.0 * math.pi * i) / sides
        r = radius_major if (i % 2 == 0) else radius_minor
        ca, sa = math.cos(ang), math.sin(ang)
        upper.append(bm.verts.new(xform @ Vector((ca * r, sa * r, waist_half_h))))
        lower.append(bm.verts.new(xform @ Vector((ca * r, sa * r, -waist_half_h))))

    v_top = bm.verts.new(xform @ Vector((0.0, 0.0, half_height)))
    v_bot = bm.verts.new(xform @ Vector((0.0, 0.0, -half_height)))

    for i in range(sides):
        j = (i + 1) % sides
        f_top = bm.faces.new((upper[i], upper[j], v_top))
        f_top.material_index = mat_idx
        f_top.smooth = False

        f_band = bm.faces.new((lower[i], lower[j], upper[j], upper[i]))
        f_band.material_index = mat_idx
        f_band.smooth = False

        f_bot = bm.faces.new((lower[j], lower[i], v_bot))
        f_bot.material_index = mat_idx
        f_bot.smooth = False


# =============================================================================
# Weapon 1: Caelum Orin — Abyss Astrolabe (~950 tris, diameter ~0.58m)
# =============================================================================

def build_caelum_abyss_astrolabe():
    clear_scene()
    objs = []

    # 1. Astrolabe_OuterRing (Mat_Sanctuary_Gold):
    #    Beveled antique-gold meridian ring + 8 equatorial meridian notches + 2 sweeping curved crescent fins
    bm_outer = bmesh.new()
    outer_tilt = Euler((math.radians(16.0), math.radians(-10.0), math.radians(12.0)), "XYZ").to_matrix().to_4x4()
    outer_profile = [
        (-0.017,  0.000),  # inner knife bevel
        (-0.009,  0.011),  # top-inner chamfer
        ( 0.010,  0.011),  # top-outer chamfer
        ( 0.018,  0.000),  # outer knife bevel
        ( 0.010, -0.011),  # bottom-outer chamfer
        (-0.009, -0.011),  # bottom-inner chamfer
    ]
    add_swept_ring(bm_outer, radius=0.228, profile_2d=outer_profile, segments=28, mat_idx=0, xform=outer_tilt, smooth=True)

    # 8 meridian notch pips around the outer equator
    for i in range(8):
        ang = math.radians(i * 45.0)
        m_pip = outer_tilt @ Matrix.Rotation(ang, 4, "Z") @ Matrix.Translation((0.248, 0.0, 0.0))
        add_diamond_pip(bm_outer, sx=0.015, sy=0.008, sz=0.014, mat_idx=0, xform=m_pip)

    # 2 delicate curved crescent fins sweeping outward to radius ~0.296m (diameter ~0.58m!)
    add_curved_crescent_fin(
        bm_outer, inner_r=0.236, outer_peak_r=0.298,
        start_deg=-40.0, end_deg=54.0, steps=9, half_thick=0.0095,
        mat_idx=0, xform=outer_tilt,
    )
    add_curved_crescent_fin(
        bm_outer, inner_r=0.236, outer_peak_r=0.298,
        start_deg=140.0, end_deg=234.0, steps=9, half_thick=0.0095,
        mat_idx=0, xform=outer_tilt,
    )

    objs.append(make_mesh_object("Astrolabe_OuterRing", bm_outer, ["Mat_Sanctuary_Gold"], sharp_angle_deg=34.0))

    # 2. Astrolabe_InnerRing (Mat_Sanctuary_Gold):
    #    Intersecting tilted meridian gimbal ring + 4 cardinal inward caliper pointers
    bm_inner = bmesh.new()
    inner_tilt = Euler((math.radians(-42.0), math.radians(32.0), math.radians(-18.0)), "XYZ").to_matrix().to_4x4()
    inner_profile = [
        (-0.012,  0.000),
        ( 0.000,  0.0095),
        ( 0.012,  0.000),
        ( 0.000, -0.0095),
    ]
    add_swept_ring(bm_inner, radius=0.178, profile_2d=inner_profile, segments=24, mat_idx=0, xform=inner_tilt, smooth=True)

    # 4 cardinal inward astrolabe pointers aimed toward the abyssal crystal core
    for i in range(4):
        ang = math.radians(i * 90.0)
        # Rotate +180 so spire points inward (-X -> toward center)
        m_ptr = inner_tilt @ Matrix.Rotation(ang + math.pi, 4, "Z") @ Matrix.Translation((-0.170, 0.0, 0.0))
        add_faceted_spire(bm_inner, base_w=0.009, base_d=0.008, length=0.046, base_offset=0.0, mat_idx=0, xform=m_ptr)

    objs.append(make_mesh_object("Astrolabe_InnerRing", bm_inner, ["Mat_Sanctuary_Gold"], sharp_angle_deg=32.0))

    # 3. Astrolabe_CrystalCore (Mat_Sanctuary_Crystal + Mat_Sanctuary_Gold clasp collar):
    #    Luminous faceted abyssal-teal crystal octahedron core + antique-gold equatorial setting band
    bm_core = bmesh.new()
    # Elongated vertical crystal oriented upright along Z (maps cleanly to Unity +Y)
    add_faceted_crystal_core(
        bm_core, sides=8,
        radius_major=0.068, radius_minor=0.056,
        half_height=0.098, waist_half_h=0.014,
        mat_idx=0,  # Mat_Sanctuary_Crystal
    )
    # Gold equatorial bezel collar cradling the crystal
    collar_profile = [
        (-0.007,  0.000),
        ( 0.000,  0.008),
        ( 0.007,  0.000),
        ( 0.000, -0.008),
    ]
    add_swept_ring(bm_core, radius=0.075, profile_2d=collar_profile, segments=12, mat_idx=1, smooth=True)
    # 4 tiny gold prong clasps on crystal diagonals
    for i in range(4):
        ang = math.radians(i * 90.0 + 45.0)
        m_prong = Matrix.Rotation(ang, 4, "Z") @ Matrix.Translation((0.068, 0.0, 0.0))
        add_diamond_pip(bm_core, sx=0.010, sy=0.009, sz=0.022, mat_idx=1, xform=m_prong)

    objs.append(
        make_mesh_object(
            "Astrolabe_CrystalCore",
            bm_core,
            ["Mat_Sanctuary_Crystal", "Mat_Sanctuary_Gold"],
            sharp_angle_deg=26.0,
        )
    )

    return export_fbx(objs, "Weapon_Caelum_AbyssAstrolabe.fbx")


# =============================================================================
# Weapon 2: Nyx Valen — Meridian Star-Compass (~1,050 tris, diameter ~0.60m)
# =============================================================================

def build_nyx_meridian_compass():
    clear_scene()
    objs = []

    # 1. Compass_OuterHalo (Mat_Sanctuary_Gold + Mat_Sanctuary_Crystal cardinal inlays):
    #    Zodiac star-compass halo ring + 8 sharp sunburst pointer spires (diameter ~0.60m!)
    bm_halo = bmesh.new()
    # Upright zodiac halo in XZ plane (facing forward toward -Y in Blender -> +Z in Unity!)
    halo_orient = Matrix.Rotation(math.radians(90.0), 4, "X")
    halo_profile = [
        (-0.016,  0.000),
        (-0.008,  0.010),
        ( 0.009,  0.010),
        ( 0.017,  0.000),
        ( 0.009, -0.010),
        (-0.008, -0.010),
    ]
    add_swept_ring(bm_halo, radius=0.194, profile_2d=halo_profile, segments=32, mat_idx=0, xform=halo_orient, smooth=True)

    # 8 sharp sunburst pointer spires (4 long cardinal reaching R=0.300m -> D=0.60m, 4 diagonal reaching R=0.258m)
    for i in range(8):
        ang = math.radians(i * 45.0)
        is_cardinal = (i % 2 == 0)
        spire_len = 0.094 if is_cardinal else 0.056
        spire_w = 0.016 if is_cardinal else 0.011
        spire_d = 0.012 if is_cardinal else 0.009
        m_spire = halo_orient @ Matrix.Rotation(ang, 4, "Z") @ Matrix.Translation((0.206, 0.0, 0.0))
        add_faceted_spire(
            bm_halo,
            base_w=spire_w,
            base_d=spire_d,
            length=spire_len,
            base_offset=0.0,
            mat_idx=0,
            xform=m_spire,
        )
        # Cardinal luminous star-crystal inlay gems seated right at the compass halo junctions!
        if is_cardinal:
            m_gem = halo_orient @ Matrix.Rotation(ang, 4, "Z") @ Matrix.Translation((0.196, 0.0, 0.0))
            add_diamond_pip(bm_halo, sx=0.014, sy=0.012, sz=0.015, mat_idx=1, xform=m_gem)
        else:
            # Fine zodiac degree stud on the diagonal junctions
            m_stud = halo_orient @ Matrix.Rotation(ang, 4, "Z") @ Matrix.Translation((0.194, 0.0, 0.0))
            add_diamond_pip(bm_halo, sx=0.010, sy=0.010, sz=0.013, mat_idx=0, xform=m_stud)

    objs.append(
        make_mesh_object(
            "Compass_OuterHalo",
            bm_halo,
            ["Mat_Sanctuary_Gold", "Mat_Sanctuary_Crystal"],
            sharp_angle_deg=32.0,
        )
    )

    # 2. Compass_InnerBezel (Mat_Sanctuary_Gold):
    #    Inner counter-rotating compass bezel ring + dual-point meridian compass needle + 8 inward index ticks
    bm_bezel = bmesh.new()
    bezel_orient = Matrix.Rotation(math.radians(90.0), 4, "X") @ Euler((math.radians(12.0), math.radians(-10.0), 0.0), "XYZ").to_matrix().to_4x4()
    bezel_profile = [
        (-0.011,  0.000),
        ( 0.000,  0.0085),
        ( 0.011,  0.000),
        ( 0.000, -0.0085),
    ]
    add_swept_ring(bm_bezel, radius=0.144, profile_2d=bezel_profile, segments=28, mat_idx=0, xform=bezel_orient, smooth=True)

    # Dual-point celestial compass needle spanning horizontally inside the bezel (cleared cleanly around center core)
    for side_ang in (0.0, math.pi):
        m_needle = bezel_orient @ Matrix.Rotation(side_ang, 4, "Z") @ Matrix.Translation((0.072, 0.0, 0.0))
        add_faceted_spire(bm_bezel, base_w=0.009, base_d=0.006, length=0.068, base_offset=0.0, mat_idx=0, xform=m_needle)

    # 2 vertical meridian pointer needles (North/South star axis) + 4 diagonal zodiac index pips
    for side_ang in (math.pi * 0.5, math.pi * 1.5):
        m_axis = bezel_orient @ Matrix.Rotation(side_ang, 4, "Z") @ Matrix.Translation((0.088, 0.0, 0.0))
        add_faceted_spire(bm_bezel, base_w=0.007, base_d=0.005, length=0.048, base_offset=0.0, mat_idx=0, xform=m_axis)

    for i in (1, 3, 5, 7):
        ang = math.radians(i * 45.0)
        m_tick = bezel_orient @ Matrix.Rotation(ang, 4, "Z") @ Matrix.Translation((0.128, 0.0, 0.0))
        add_diamond_pip(bm_bezel, sx=0.011, sy=0.006, sz=0.008, mat_idx=0, xform=m_tick)

    objs.append(make_mesh_object("Compass_InnerBezel", bm_bezel, ["Mat_Sanctuary_Gold"], sharp_angle_deg=32.0))

    # 3. Compass_StarCore (Mat_Sanctuary_Crystal + Mat_Sanctuary_Gold filigree ring):
    #    Faceted 8-point celestial star-crystal core cradled by a delicate gold meridian ring
    bm_star = bmesh.new()
    # 8-point star bipyramid (alternating star ridges at 0.066m & 0.038m -> crisp starburst silhouette!)
    add_faceted_crystal_core(
        bm_star, sides=8,
        radius_major=0.066, radius_minor=0.038,
        half_height=0.078, waist_half_h=0.012,
        mat_idx=0,  # Mat_Sanctuary_Crystal
    )
    # Fine gold tilted filigree orbit band hugging the star core
    filigree_tilt = Euler((math.radians(36.0), math.radians(24.0), 0.0), "XYZ").to_matrix().to_4x4()
    filigree_profile = [
        (-0.005,  0.000),
        ( 0.000,  0.0055),
        ( 0.005,  0.000),
        ( 0.000, -0.0055),
    ]
    add_swept_ring(bm_star, radius=0.076, profile_2d=filigree_profile, segments=14, mat_idx=1, xform=filigree_tilt, smooth=True)

    objs.append(
        make_mesh_object(
            "Compass_StarCore",
            bm_star,
            ["Mat_Sanctuary_Crystal", "Mat_Sanctuary_Gold"],
            sharp_angle_deg=24.0,
        )
    )

    return export_fbx(objs, "Weapon_Nyx_MeridianCompass.fbx")


# =============================================================================
# Post-Export Verification (Re-import in Blender 5.3 & Assert Geometry/Materials)
# =============================================================================

def verify_exported_fbx(filepath):
    clear_scene()
    bpy.ops.import_scene.fbx(filepath=filepath)
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    total_tris = 0
    all_mats = set()
    used_mats = set()
    min_pt = Vector((1e9, 1e9, 1e9))
    max_pt = Vector((-1e9, -1e9, -1e9))

    for o in meshes:
        me = o.data
        total_tris += sum(max(0, len(p.vertices) - 2) for p in me.polygons)
        for m in me.materials:
            if m:
                all_mats.add(m.name)
        for p in me.polygons:
            if 0 <= p.material_index < len(me.materials) and me.materials[p.material_index]:
                used_mats.add(me.materials[p.material_index].name)
        for v in me.vertices:
            w = o.matrix_world @ v.co
            min_pt.x = min(min_pt.x, w.x)
            min_pt.y = min(min_pt.y, w.y)
            min_pt.z = min(min_pt.z, w.z)
            max_pt.x = max(max_pt.x, w.x)
            max_pt.y = max(max_pt.y, w.y)
            max_pt.z = max(max_pt.z, w.z)

    dims = max_pt - min_pt
    max_diam = max(dims.x, dims.y, dims.z)
    names = [o.name for o in meshes]
    print(
        f"[VERIFIED] {os.path.basename(filepath):38s} | parts={names} | tris={total_tris} "
        f"| diam={max_diam:.3f}m ({dims.x:.3f}x{dims.y:.3f}x{dims.z:.3f}) "
        f"| slots={sorted(all_mats)} | used={sorted(used_mats)}"
    )
    assert "Mat_Sanctuary_Gold" in used_mats, f"Missing Mat_Sanctuary_Gold polygons in {filepath}!"
    assert "Mat_Sanctuary_Crystal" in used_mats, f"Missing Mat_Sanctuary_Crystal polygons in {filepath}!"
    assert total_tris >= 600 and total_tris <= 1400, f"Unexpected tri count {total_tris} in {filepath}!"
    assert 0.50 <= max_diam <= 0.66, f"Unexpected diameter {max_diam:.3f}m in {filepath}!"


def main():
    p1, _, _ = build_caelum_abyss_astrolabe()
    p2, _, _ = build_nyx_meridian_compass()
    verify_exported_fbx(p1)
    verify_exported_fbx(p2)
    print("[SUCCESS] Both Phase 3 hero floating foci built and verified cleanly!")


if __name__ == "__main__":
    main()
