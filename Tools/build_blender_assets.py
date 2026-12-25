"""
Blender 5.3.1 Studio Micro-Voxel Asset Builder & FBX Exporter for Blockfall Skies.
Exports true high-resolution micro-voxel .fbx assets with:
  - Hidden-face culling (lean GPU-friendly geometry)
  - Baked 3-neighbor Cycles-style per-vertex Ambient Occlusion (stored in UVMap_AO)
  - Per-voxel-face 0..1 UVs (for real riveted metal & masonry Normal/Roughness maps in Unity)
  - Linear vertex colors (alpha < 0.95 encodes HDR emission strength for VoxelMicroPBR.shader)
  - Unity-ready coordinate axes (-Y forward -> +Z forward in Unity FBX importer)
Also renders a visual contact sheet PNG so we can verify every hero model against the reference images!
"""
import os
import math
import bpy
import bmesh
from mathutils import Vector

OUT_DIR = r"D:\voxel+ace+combat\BlockfallSkies\Assets\Resources\Models"
PREVIEW_PATH = r"D:\voxel+ace+combat\Tools\contact_sheet.png"
os.makedirs(OUT_DIR, exist_ok=True)


def hex_col(h: str, emissive: bool = False, glow: float = 0.65):
    h = h.lstrip('#')
    r = int(h[0:2], 16) / 255.0
    g = int(h[2:4], 16) / 255.0
    b = int(h[4:6], 16) / 255.0
    # Store sRGB directly in vertex color (matching Unity Mesh.SetColors Color behavior)
    a = max(0.05, min(0.90, 1.0 - glow)) if emissive else 1.0
    return (r, g, b, a)


DIRS = [
    (1, 0, 0), (-1, 0, 0),
    (0, 1, 0), (0, -1, 0),
    (0, 0, 1), (0, 0, -1),
]

TAN_U = [
    (0, 0, 1), (0, 0, -1),
    (1, 0, 0), (1, 0, 0),
    (-1, 0, 0), (1, 0, 0),
]

TAN_V = [
    (0, 1, 0), (0, 1, 0),
    (0, 0, 1), (0, 0, -1),
    (0, 1, 0), (0, 1, 0),
]

# Unity-oriented quad corners (X right, Y up, Z forward), converted to Blender (X, Z, Y) on mesh write
FACE_VERTS = [
    [(0.5, -0.5, -0.5), (0.5,  0.5, -0.5), (0.5,  0.5,  0.5), (0.5, -0.5,  0.5)],
    [(-0.5, -0.5, 0.5), (-0.5, 0.5,  0.5), (-0.5, 0.5, -0.5), (-0.5, -0.5, -0.5)],
    [(-0.5,  0.5, -0.5), (-0.5, 0.5, 0.5), (0.5,  0.5,  0.5), (0.5,  0.5, -0.5)],
    [(-0.5, -0.5,  0.5), (-0.5, -0.5, -0.5), (0.5, -0.5, -0.5), (0.5, -0.5, 0.5)],
    [(0.5, -0.5,  0.5), (0.5,  0.5,  0.5), (-0.5, 0.5,  0.5), (-0.5, -0.5,  0.5)],
    [(-0.5, -0.5, -0.5), (-0.5, 0.5, -0.5), (0.5, 0.5, -0.5), (0.5, -0.5, -0.5)],
]

SIGN_U = (-1, -1, 1, 1)
SIGN_V = (-1,  1, 1, -1)
QUAD_UV = ((0.0, 0.0), (0.0, 1.0), (1.0, 1.0), (1.0, 0.0))


class VoxelModel:
    def __init__(self, size: float, metallic_rivets: bool = False):
        self.voxels = {}
        self.size = size
        self.rivets = 1.0 if metallic_rivets else 0.0

    def set(self, x: int, y: int, z: int, col):
        self.voxels[(x, y, z)] = col

    def box(self, x0: int, y0: int, z0: int, x1: int, y1: int, z1: int, col):
        for x in range(x0, x1 + 1):
            for y in range(y0, y1 + 1):
                for z in range(z0, z1 + 1):
                    self.voxels[(x, y, z)] = col

    def mirror_x(self, x: int, y: int, z: int, col):
        self.voxels[(x, y, z)] = col
        if x != 0:
            self.voxels[(-x, y, z)] = col

    def is_solid(self, p):
        c = self.voxels.get(p)
        return c is not None and c[3] >= 0.95

    def vertex_ao(self, npos, tu, tv):
        s1 = self.is_solid((npos[0] + tu[0], npos[1] + tu[1], npos[2] + tu[2]))
        s2 = self.is_solid((npos[0] + tv[0], npos[1] + tv[1], npos[2] + tv[2]))
        c  = self.is_solid((npos[0] + tu[0] + tv[0], npos[1] + tu[1] + tv[1], npos[2] + tu[2] + tv[2]))
        occ = 3 if (s1 and s2) else (int(s1) + int(s2) + int(c))
        return (1.0, 0.78, 0.56, 0.36)[occ]

    def to_blender_object(self, name: str, material=None):
        mesh = bpy.data.meshes.new(name + "_Mesh")
        bm = bmesh.new()
        uv0 = bm.loops.layers.uv.new("UVMap")
        uv1 = bm.loops.layers.uv.new("UVMap_AO")
        col_layer = bm.loops.layers.color.new("Col")

        s = self.size
        voxels = self.voxels
        rivet_flag = self.rivets

        for (px, py, pz), col in voxels.items():
            is_em = col[3] < 0.95
            for d in range(6):
                dx, dy, dz = DIRS[d]
                npos = (px + dx, py + dy, pz + dz)
                if npos in voxels:
                    continue

                if is_em:
                    ao = (1.0, 1.0, 1.0, 1.0)
                else:
                    tu = TAN_U[d]
                    tv = TAN_V[d]
                    ao = (
                        self.vertex_ao(npos, (tu[0]*SIGN_U[0], tu[1]*SIGN_U[0], tu[2]*SIGN_U[0]), (tv[0]*SIGN_V[0], tv[1]*SIGN_V[0], tv[2]*SIGN_V[0])),
                        self.vertex_ao(npos, (tu[0]*SIGN_U[1], tu[1]*SIGN_U[1], tu[2]*SIGN_U[1]), (tv[0]*SIGN_V[1], tv[1]*SIGN_V[1], tv[2]*SIGN_V[1])),
                        self.vertex_ao(npos, (tu[0]*SIGN_U[2], tu[1]*SIGN_U[2], tu[2]*SIGN_U[2]), (tv[0]*SIGN_V[2], tv[1]*SIGN_V[2], tv[2]*SIGN_V[2])),
                        self.vertex_ao(npos, (tu[0]*SIGN_U[3], tu[1]*SIGN_U[3], tu[2]*SIGN_U[3]), (tv[0]*SIGN_V[3], tv[1]*SIGN_V[3], tv[2]*SIGN_V[3])),
                    )

                # Convert Unity (x, y, z) -> Blender (x, z, y) so FBX export (-Z fwd, Y up) imports into Unity with exact +Z forward & +Y up!
                bverts = []
                for k in range(4):
                    vx, vy, vz = FACE_VERTS[d][k]
                    ux = (px + vx) * s
                    uy = (py + vy) * s
                    uz = (pz + vz) * s
                    bverts.append(bm.verts.new((ux, uz, uy)))

                # Unity LH winding -> Blender RH winding (reverse order so outward normals match!)
                if ao[0] + ao[2] > ao[1] + ao[3]:
                    tri_sets = ((0, 2, 1), (0, 3, 2))
                else:
                    tri_sets = ((1, 3, 2), (1, 0, 3))

                for tri in tri_sets:
                    try:
                        f = bm.faces.new((bverts[tri[0]], bverts[tri[1]], bverts[tri[2]]))
                        for idx, loop in zip(tri, f.loops):
                            loop[uv0].uv = QUAD_UV[idx]
                            loop[uv1].uv = (ao[idx], rivet_flag)
                            loop[col_layer] = col
                    except ValueError:
                        pass

        bm.to_mesh(mesh)
        bm.free()
        mesh.update()

        obj = bpy.data.objects.new(name, mesh)
        bpy.context.collection.objects.link(obj)
        if material is not None:
            obj.data.materials.append(material)
        return obj


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def make_preview_material(name="PreviewVoxelMat"):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    attr = nt.nodes.new("ShaderNodeAttribute")
    attr.attribute_name = "Col"
    lt = nt.nodes.new("ShaderNodeMath")
    lt.operation = 'LESS_THAN'
    lt.inputs[1].default_value = 0.95
    em_mul = nt.nodes.new("ShaderNodeMath")
    em_mul.operation = 'MULTIPLY'
    em_mul.inputs[1].default_value = 5.0
    nt.links.new(attr.outputs["Color"], bsdf.inputs["Base Color"])
    nt.links.new(attr.outputs["Color"], bsdf.inputs["Emission Color"])
    nt.links.new(attr.outputs["Alpha"], lt.inputs[0])
    nt.links.new(lt.outputs[0], em_mul.inputs[0])
    nt.links.new(em_mul.outputs[0], bsdf.inputs["Emission Strength"])
    bsdf.inputs["Roughness"].default_value = 0.42
    bsdf.inputs["Metallic"].default_value = 0.30
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return mat


def export_fbx(objs, filename: str):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    path = os.path.join(OUT_DIR, filename)
    bpy.ops.export_scene.fbx(
        filepath=path,
        use_selection=True,
        apply_scale_options='FBX_SCALE_ALL',
        axis_forward='Y',
        axis_up='Z',
        mesh_smooth_type='OFF',
        colors_type='SRGB',
        use_mesh_modifiers=False,
        bake_anim=False,
    )
    print(f"[FBX] Exported {filename} ({sum(len(o.data.polygons) for o in objs)} tris)")


# =============================================================================
# 1. C-130 CARGO PLANE + PROPELLER (Ref Image 1 exact silhouette & digital camo!)
# =============================================================================
def build_c130():
    g = VoxelModel(0.22, metallic_rivets=True)
    c_khaki  = hex_col("#8C967A")
    c_sage   = hex_col("#647356")
    c_olive  = hex_col("#46533D")
    c_forest = hex_col("#2B3426")
    c_glass  = hex_col("#0D1622")
    c_steel  = hex_col("#3E4856")
    c_tire   = hex_col("#15181F")
    c_red    = hex_col("#FF3B28", True, 0.92)
    c_green  = hex_col("#2EE88A", True, 0.92)

    def camo(x, y, z):
        cx, cy, cz = x // 3, y // 3, z // 3
        h = abs(cx * 17 + cy * 31 + cz * 13) % 12
        if h < 3: return c_khaki
        if h < 6: return c_sage
        if h < 9: return c_olive
        return c_forest

    # Muscular rounded tubular cargo fuselage (Z: -36..+32, X: ±6, Y: -6..+7)
    for z in range(-36, 33):
        hw = 2 if z > 26 else (3 if z > 21 else (5 if z > 15 else (2 if z < -28 else (4 if z < -20 else (5 if z < -13 else 6)))))
        hh = 2 if z > 28 else (3 if z > 22 else (5 if z > 16 else (2 if z < -29 else (4 if z < -20 else (5 if z < -12 else 6)))))
        ymin = min(hh - 1, -hh + (-10 - z) // 4) if z < -10 else -hh
        for x in range(-hw, hw + 1):
            for y in range(ymin, hh + 1):
                if abs(x) == hw and abs(y) == hh and hw >= 4: continue
                if abs(x) >= hw - 1 and abs(y) == hh and hw >= 6: continue
                if abs(x) < hw and ymin < y < hh and -36 < z < 32: continue
                g.set(x, y, z, camo(x, y, z))

    # Rounded dark radome nose + multi-pane wrap-around cockpit windshield
    g.box(-2, -1, 31, 2, 1, 33, c_tire)
    g.box(-1, -1, 34, 1, 0, 34, c_tire)
    for x in range(-3, 4):
        g.set(x, 3, 21, c_glass)
        g.set(x, 2, 22, c_glass)
    for z in range(17, 21):
        g.mirror_x(5, 2, z, c_glass)
        g.mirror_x(4, 3, z, c_glass)

    # Side crew doors & recessed cargo cabin portholes
    for y in range(-3, 1):
        g.mirror_x(6, y, -7, c_forest)
    for z in range(2, 13, 4):
        g.mirror_x(6, 0, z, c_glass)

    # Tall iconic swept C-130 vertical stabilizer fin (Y: 4..29) + glowing red strobe flush on top!
    for y in range(4, 30):
        zb = -36 + (y - 4) // 5
        zf = max(zb + 2, -18 - (y - 4) * 2 // 3)
        ht = 1 if y < 12 else 0
        for x in range(-ht, ht + 1):
            for z in range(zb, zf + 1):
                g.set(x, y, z, camo(x, y, z))
    g.set(0, 30, -30, c_red)

    # Horizontal tail stabilizers
    for x in range(1, 19):
        zb = -36 + x // 4
        zf = -26 - x // 3
        for z in range(zb, zf + 1):
            g.mirror_x(x, 5, z, camo(x, 5, z))

    # High shoulder-mounted tapered airfoil cargo wings (X: 5..44 -> 89 voxels wide!)
    for x in range(5, 45):
        zb = -8 + (x - 5) // 5
        zf = 11 - (x - 5) // 6
        for z in range(zb, zf + 1):
            g.set(-x, 7, z, camo(-x, 7, z))
            g.set( x, 7, z, camo( x, 7, z))
            if x <= 30 and zb < z < zf:
                g.set(-x, 6, z, camo(-x, 6, z))
                g.set( x, 6, z, camo( x, 6, z))
            if x <= 16 and zb + 1 < z < zf - 1:
                g.set(-x, 5, z, camo(-x, 5, z))
                g.set( x, 5, z, camo( x, 5, z))
    g.set(-44, 7, 2, c_red)
    g.set( 44, 7, 2, c_green)
    g.set( 16, 7, 10, c_green)

    # 4 Underslung turboprop engine nacelles
    for ex in (14, 27):
        for z in range(0, 16):
            g.mirror_x(ex, 5, z, c_steel)
            g.mirror_x(ex, 4, z, c_olive)
            if 2 <= z <= 13:
                g.mirror_x(ex - 1, 4, z, c_steel)
                g.mirror_x(ex + 1, 4, z, c_steel)
                g.mirror_x(ex - 1, 3, z, c_olive)
                g.mirror_x(ex + 1, 3, z, c_olive)
                g.mirror_x(ex, 2, z, c_forest)
        g.mirror_x(ex, 4, 16, c_tire)

    # Bulky side wheel-well sponsons + twin circular dark landing gear wheels (visible in Ref 1!)
    for z in range(-9, 8):
        g.mirror_x(6, -4, z, c_forest)
        g.mirror_x(6, -5, z, c_olive)
        g.mirror_x(7, -5, z, c_forest)
    for wz in (-4, 4):
        for dz in range(-1, 2):
            for dy in range(-7, -5):
                g.mirror_x(6, dy, wz + dz, c_tire)

    return g


def build_c130_prop():
    g = VoxelModel(0.18, metallic_rivets=False)
    hub = hex_col("#8C96A6")
    blade = hex_col("#1C2027")
    tip = hex_col("#E3B252")
    g.set(0, 0, 0, hub)
    for i in range(1, 8):
        c = tip if i == 7 else blade
        g.set(i, 0, 0, c); g.set(-i, 0, 0, c)
        g.set(0, i, 0, c); g.set(0, -i, 0, c)
    return g


# =============================================================================
# 2. PATCHWORK FIGHTER (Ref Image 2 exact bolted armor plates & wing emblem!)
# =============================================================================
def build_patchwork_fighter():
    g = VoxelModel(0.16, metallic_rivets=True)
    c_steel = hex_col("#6E7887")
    c_bare  = hex_col("#B2BCCB")
    c_dark  = hex_col("#313945")
    c_rust  = hex_col("#922F21")
    c_tan   = hex_col("#87734B")
    c_olive = hex_col("#4C543E")
    c_glass = hex_col("#111B2B")
    c_cyan  = hex_col("#38BDF8", True, 0.92)
    c_hot   = hex_col("#E0F8FF", True, 0.90)
    c_gold  = hex_col("#E8A438")
    c_red   = hex_col("#FF3B28", True, 0.88)

    def patch(x, y, z):
        px, pz = x // 4, z // 4
        h = abs(px * 19 + y * 11 + pz * 7) % 10
        if h < 3: return c_rust
        if h < 5: return c_steel
        if h < 7: return c_dark
        if h < 9: return c_tan
        return c_bare

    for z in range(-25, 28):
        hw = 1 if z > 21 else (2 if z > 14 else (3 if z > 8 else 4))
        hh = 1 if z > 19 else (2 if z > 12 else 3)
        for x in range(-hw, hw + 1):
            for y in range(-hh, hh + 1):
                if abs(x) == hw and abs(y) == hh and hw >= 3: continue
                if abs(x) < hw and -hh < y < hh and -25 < z < 27: continue
                g.set(x, y, z, patch(x, y, z))

    # Stepped avionics spine + blade antenna + recessed framed canopy (Ref Image 2!)
    for z in range(-19, 7):
        g.box(-1, 4, z, 1, 4, z, patch(0, 4, z))
    g.box(0, 5, -3, 0, 9, -2, c_steel)
    g.box(-2, 4, 7, 2, 5, 16, c_glass)
    g.mirror_x(2, 5, 7, c_dark); g.mirror_x(2, 5, 16, c_dark); g.mirror_x(2, 5, 11, c_steel)
    g.set(0, 0, 28, c_bare); g.set(0, 0, 29, c_dark)

    # Twin HDR cyan-white afterburners
    g.mirror_x(2, 0, -26, c_cyan)
    g.mirror_x(1, 0, -26, c_hot)
    g.mirror_x(2, -1, -26, c_cyan)

    # Exact Ref Image 2 SINGLE central tall swept riveted tail fin (olive top, rust-red base/mid, steel leading edge!)
    for y in range(4, 21):
        z_front = -10 - (y - 4) * 3 // 5
        z_back = -25 + (y - 4) // 5
        ht = 1 if y < 10 else 0
        for x in range(-ht, ht + 1):
            for z in range(z_back, z_front + 1):
                c = c_olive if y >= 14 else (c_rust if y >= 8 else patch(x, y, z))
                if z == z_front: c = c_steel
                g.set(x, y, z, c)
    # Horizontal swept tail elevators
    for x in range(3, 16):
        zb = -25 + (x - 3) // 2
        zf = -17 - (x - 3) // 3
        for z in range(zb, zf + 1):
            g.mirror_x(x, 0, z, c_rust if x > 10 else c_dark)

    # Wide swept delta wings + Crisp 11x11 Octagonal Patchwork Squadron Emblem on right wing!
    for x in range(5, 33):
        zb = -19 + (x - 5) // 2
        zf = 6 - (x - 5) // 2
        for z in range(zb, zf + 1):
            lc = c_rust if (x >= 20 and z < -3) else patch(-x, 0, z)
            rc = c_bare if x >= 24 else patch(x, 0, z)
            if 11 <= x <= 21 and -11 <= z <= -1:
                ex, ez = abs(x - 16), abs(z + 6)
                ring = max(ex, ez)
                if ex + ez <= 7:
                    if ring == 5 or ex + ez == 7: rc = c_bare
                    elif ring == 4: rc = hex_col("#1B212C")
                    elif ring == 3: rc = c_gold
                    elif ring == 2: rc = c_bare
                    else: rc = hex_col("#1B212C")
                else:
                    rc = c_dark
            g.set(-x, 0, z, lc)
            g.set( x, 0, z, rc)
            if x <= 18:
                g.set(-x, -1, z, c_dark)
                g.set( x, -1, z, c_dark)
    g.set(-32, 0, -6, c_red)
    g.set( 32, 0, -6, c_cyan)
    return g


# =============================================================================
# 3. KORRIN HUNTER DRONE (Ref Image 2 menacing crimson-eyed insectoid!)
# =============================================================================
def build_korrin_drone():
    g = VoxelModel(0.20, metallic_rivets=True)
    c_body  = hex_col("#222834")
    c_armor = hex_col("#4A566B")
    c_trim  = hex_col("#6E7E96")
    c_red   = hex_col("#FF3420", True, 0.95)
    c_eng   = hex_col("#FF8B2E", True, 0.90)

    g.box(-3, -2, -4, 3, 2, 4, c_body)
    g.box(-2, 3, -3, 2, 3, 2, c_armor)
    g.box(-2, -3, -2, 2, -3, 2, c_armor)
    # Curved lower twin pincer mandibles
    g.mirror_x(2, -3, 3, c_armor); g.mirror_x(2, -4, 4, c_trim); g.mirror_x(1, -4, 5, c_body)
    # Angry slanted HDR crimson dual-eye visor (`> <`)
    g.set(-2, 1, 5, c_red); g.set(-1, 0, 5, c_red); g.set(-2, 0, 5, c_red)
    g.set( 2, 1, 5, c_red); g.set( 1, 0, 5, c_red); g.set( 2, 0, 5, c_red)
    g.set(0, 0, 5, c_body)
    # Sleek downward-angled lower wings + upper V-fins + glowing red wingtip dots
    for x in range(4, 15):
        zf = 2 - (x - 4) // 2
        zb = -1 - (x - 4) // 2
        for z in range(zb, zf + 1):
            g.mirror_x(x, -1 - (x - 4) // 5, z, c_trim if x % 3 == 0 else c_armor)
        if x <= 9:
            g.mirror_x(x, 2 + (x - 3), -2 - (x - 4) // 2, c_armor)
    g.mirror_x(14, -3, -5, c_red)
    g.set(0, 0, -5, c_eng)
    return g


# =============================================================================
# 4. LATTICE SKY CITADEL (Ref Image 1 ornate 9-spire gothic sky fortress!)
# =============================================================================
def build_lattice_citadel():
    g = VoxelModel(1.75, metallic_rivets=True)
    c_dark  = hex_col("#1F2735")
    c_mid   = hex_col("#3D4A5E")
    c_light = hex_col("#6B7B94")
    c_warm  = hex_col("#FFDC8A", True, 0.78)
    c_cyan  = hex_col("#4AD5FF", True, 0.85)
    c_red   = hex_col("#FF3420", True, 0.94)

    for x in range(-22, 23):
        for z in range(-22, 23):
            ax, az = abs(x), abs(z)
            if ax + az > 30: continue
            cheb = max(ax, az)
            on_cross = ax <= 5 or az <= 5
            if cheb <= 18 or (on_cross and cheb <= 22):
                if cheb >= 17 and ((x + z) % 3 == 0): continue
                g.set(x, 0, z, c_light if (x + z) % 3 == 0 else c_mid)
                if cheb <= 15: g.set(x, 1, z, c_mid)
                if cheb <= 13: g.set(x, -1, z, c_dark)
                if cheb <= 10: g.set(x, -2, z, c_dark)
            if cheb <= 15 and (ax == az or ax == 0 or az == 0) and cheb >= 6:
                g.set(x, -2, z, c_mid)
                if cheb <= 11: g.set(x, -3, z, c_dark)
            if cheb == 16 and (ax % 4 == 0 or az % 4 == 0):
                g.set(x, 0, z, c_warm if (ax + az) % 2 == 0 else c_cyan)
            if cheb == 11 and (ax % 3 == 0 and az % 3 == 0):
                g.set(x, -2, z, c_cyan)
            if on_cross and cheb == 22 and (ax == 0 or az == 0):
                g.set(x, 0, z, c_red)

    g.box(-11, 2, -11, 11, 3, 11, c_mid)
    g.box(-8, 4, -8, 8, 5, 8, c_light)
    g.box(-5, 6, -5, 5, 7, 5, c_mid)
    for i in range(-10, 11, 4):
        g.set(i, 2, 11, c_warm); g.set(i, 2, -11, c_warm)
        g.set(11, 2, i, c_warm); g.set(-11, 2, i, c_warm)

    # Central underside reactor collar
    for x in range(-6, 7):
        for z in range(-6, 7):
            d2 = x * x + z * z
            if 18 <= d2 <= 36:
                g.set(x, -3, z, c_dark)
                g.set(x, -4, z, c_cyan)

    # 4 Thick tapered downward corner thruster legs
    for px in (-13, 13):
        for pz in (-13, 13):
            for y in range(-7, 0):
                r = 1 if y >= -3 else 0
                for dx in range(-r, r + 1):
                    for dz in range(-r, r + 1):
                        g.set(px + dx, y, pz + dz, c_dark if y == -7 else c_mid)
            g.set(px, -8, pz, c_cyan)

    # 9 Stepped Gothic/Industrial Spires with glowing red aviation beacons (Ref Image 1!)
    spires = [
        (0, 0, 7, 16),
        (-7, -7, 5, 11), (7, -7, 5, 11), (-7, 7, 5, 11), (7, 7, 5, 11),
        (-13, 0, 3, 9), (13, 0, 3, 9), (0, -13, 3, 9), (0, 13, 3, 9),
    ]
    for sx, sz, by, sh in spires:
        for y in range(by, by + sh + 1):
            r = 1 if y < by + sh // 2 else 0
            for dx in range(-r, r + 1):
                for dz in range(-r, r + 1):
                    g.set(sx + dx, y, sz + dz, c_light if y % 2 == 0 else c_mid)
        g.set(sx, by + sh + 1, sz, c_red)
    return g


# =============================================================================
# 5. KORRIN REBUILDING CARRIER (Ref Image 3 split armored warship + core!)
# =============================================================================
def build_korrin_carrier():
    g = VoxelModel(2.4, metallic_rivets=True)
    c_dark  = hex_col("#1B222E")
    c_hull  = hex_col("#2C3546")
    c_armor = hex_col("#48556B")
    c_cyan  = hex_col("#4EE2FF", True, 0.94)
    c_warm  = hex_col("#FFE294", True, 0.80)
    c_red   = hex_col("#FF4026", True, 0.90)

    # Split massive armored carrier hull leaving an electric core chasm at Z: -4..+4 (Ref Image 3!)
    for z in list(range(-28, -4)) + list(range(5, 29)):
        hw = 4 if abs(z) > 23 else (6 if abs(z) > 16 else 8)
        hh = 3 if abs(z) > 22 else 5
        for x in range(-hw, hw + 1):
            for y in range(-hh, hh + 1):
                if abs(x) < hw and -hh < y < hh and abs(z) not in (5, 28): continue
                c = c_armor if (y == hh or abs(x) == hw and y % 2 == 0) else (c_dark if z % 4 == 0 else c_hull)
                g.set(x, y, z, c)
        # Tiny lit porthole strip along the flanks (Ref Image 3!)
        if abs(z) % 3 == 0 and abs(z) < 22:
            g.mirror_x(hw, 1, z, c_warm)
        # Glowing cyan edge around the split energy chasm!
        if abs(z) == 5:
            for x in range(-5, 6):
                for y in range(-3, 4):
                    if abs(x) == 5 or abs(y) == 3:
                        g.set(x, y, z, c_cyan)

    # Towering command island superstructure on aft-left deck
    g.box(-6, 6, -18, 0, 14, -8, c_hull)
    g.box(-5, 15, -16, -1, 18, -10, c_armor)
    for x in range(-4, -1):
        g.set(x, 16, -9, c_warm)
    for y in range(19, 26):
        g.set(-3, y, -13, c_armor)
    g.set(-3, 26, -13, c_red)
    # Forward triple naval turret barrels
    for tx in (-2, 0, 2):
        for tz in range(29, 34):
            g.set(tx, 3, tz, c_armor)
    return g


# =============================================================================
# 6. 5 ULTRA-DETAILED REF IMAGE 1 ARCHITECTURAL BUILDINGS (Shell + Lights!)
# =============================================================================
def build_city_building(variant: int):
    shell = VoxelModel(0.88, metallic_rivets=False)
    lights = VoxelModel(0.88, metallic_rivets=False)

    stone_dark  = hex_col("#222835")
    stone_mid   = hex_col("#394354")
    stone_light = hex_col("#556378")
    brick_warm  = hex_col("#4F3F3D")
    brick_light = hex_col("#6E5953")
    glass_dark  = hex_col("#141B26")
    roof_dark   = hex_col("#191E28")
    warm_gold   = hex_col("#E8BA62", True, 0.72)
    warm_cream  = hex_col("#F5DCA4", True, 0.74)
    cool_office = hex_col("#76B8E6", True, 0.68)
    pink_neon   = hex_col("#E35A92", True, 0.82)
    cyan_neon   = hex_col("#46C6F5", True, 0.84)
    red_beacon  = hex_col("#FF3420", True, 0.94)

    def add_lit_window(rx, y, rz, col):
        # Put glowing glass in `lights` AND dark room backing 1 voxel deeper in `shell` -> ZERO Z-fighting, dark room on M1 blackout!
        lights.set(rx, y, rz, col)
        bx = rx - (1 if rx > 0 else (-1 if rx < 0 else 0))
        bz = rz - (1 if rz > 0 else (-1 if rz < 0 else 0))
        shell.set(bx, y, bz, glass_dark)

    if variant == 2:
        # HERO: Stepped Art-Deco Landmark Skyscraper (Ref Image 1 center-left!)
        for y in range(0, 50):
            w = 10 if y < 24 else (7 if y < 38 else 4)
            is_ledge = y in (3, 23, 37, 49)
            for x in range(-w, w + 1):
                for z in range(-w, w + 1):
                    on_x, on_z = abs(x) == w, abs(z) == w
                    if not on_x and not on_z and not is_ledge: continue
                    corner = on_x and on_z
                    pilaster = (abs(x) % 3 == 0 and on_z) or (abs(z) % 3 == 0 and on_x)
                    if is_ledge:
                        shell.set(x, y, z, brick_light)
                        if on_x: shell.set(x + (1 if x > 0 else -1), y, z, brick_light)
                        if on_z: shell.set(x, y, z + (1 if z > 0 else -1), brick_light)
                    elif corner or pilaster:
                        shell.set(x, y, z, brick_light if corner else brick_warm)
                    elif y >= 4 and y % 3 != 0:
                        rx = x - (1 if x > 0 else -1) if on_x else x
                        rz = z - (1 if z > 0 else -1) if on_z else z
                        h = abs((x // 3) * 17 + (y // 3) * 11 + (z // 3) * 13) % 10
                        if h < 6 or y > 38:
                            add_lit_window(rx, y, rz, warm_cream if y > 36 else warm_gold)
                        else:
                            shell.set(rx, y, rz, glass_dark)
                    else:
                        shell.set(x, y, z, brick_warm)
        shell.box(-2, 50, -2, 2, 53, 2, brick_light)
        for x in (-2, 0, 2):
            lights.set(x, 52, 3, warm_cream); lights.set(x, 52, -3, warm_cream)
        for y in range(54, 69):
            shell.set(0, y, 0, stone_light)
        lights.set(0, 69, 0, red_beacon)

    elif variant == 3:
        # HERO: Sleek Dark-Blue Cyberpunk Glass Tower with Crisp Vertical Cyan Corner Strips (Ref Image 1 center-right!)
        for y in range(0, 44):
            w = 9 if y < 28 else (7 if y < 38 else 5)
            is_band = (y % 5 == 0)
            for x in range(-w, w + 1):
                for z in range(-w, w + 1):
                    on_x, on_z = abs(x) == w, abs(z) == w
                    if not on_x and not on_z and y < 43: continue
                    corner = on_x and on_z
                    mullion = (not corner) and ((on_z and abs(x) % 3 == 0) or (on_x and abs(z) % 3 == 0))
                    if corner:
                        shell.set(x, y, z, stone_dark)
                        if 4 <= y <= 36:
                            lights.set(x + (1 if x > 0 else -1), y, z, cyan_neon)
                    elif is_band or mullion:
                        shell.set(x, y, z, stone_mid if is_band else stone_dark)
                    elif y >= 2:
                        rx = x - (1 if x > 0 else -1) if on_x else x
                        rz = z - (1 if z > 0 else -1) if on_z else z
                        rh = abs((x // 3) * 19 + (y // 3) * 13 + (z // 3) * 7) % 10
                        if rh < 4:
                            add_lit_window(rx, y, rz, cool_office if rh == 0 else warm_gold)
                        else:
                            shell.set(rx, y, rz, glass_dark)
                    else:
                        shell.set(x, y, z, stone_dark)
        shell.box(-4, 44, -4, 4, 45, 4, roof_dark)
        lights.set(-4, 46, -4, red_beacon)
        lights.set( 4, 46,  4, red_beacon)

    else:
        # URBAN BLOCKS 0, 1, 4: Recessed wide warm horizontal windows, stone cornices, awnings, water tower & billboards!
        wx = 11 if variant == 0 else (12 if variant == 1 else 13)
        wz = 9  if variant == 0 else (10 if variant == 1 else 9)
        h  = 18 if variant == 0 else (22 if variant == 1 else 14)
        wall_main = brick_warm if variant == 0 else (stone_mid if variant == 1 else stone_dark)
        wall_trim = brick_light if variant == 0 else stone_light

        for y in range(0, h):
            is_shop = 1 <= y <= 3
            is_awning = y == 4
            is_cornice = (y == h - 1) or (y > 5 and y % 6 == 0)
            is_win = (6 <= y < h - 1) and ((y - 6) % 3 != 2) and not is_cornice
            for x in range(-wx, wx + 1):
                for z in range(-wz, wz + 1):
                    if variant == 1 and x > 4 and z > 3: continue
                    on_x = abs(x) == wx or (variant == 1 and x == 4 and z > 3)
                    on_z = abs(z) == wz or (variant == 1 and z == 3 and x > 4)
                    if not on_x and not on_z and y < h - 1: continue
                    corner = on_x and on_z
                    mullion = (not corner) and ((on_z and (x + 20) % 5 == 0) or (on_x and (z + 20) % 5 == 0))
                    if is_awning and not corner:
                        shell.set(x, y, z, wall_trim)
                        if on_z and abs(x) < wx - 1: shell.set(x, y, z + (1 if z > 0 else -1), stone_dark)
                        if on_x and abs(z) < wz - 1: shell.set(x + (1 if x > 0 else -1), y, z, stone_dark)
                    elif is_shop and not corner and not mullion:
                        rx = x - (1 if x > 0 else -1) if on_x else x
                        rz = z - (1 if z > 0 else -1) if on_z else z
                        add_lit_window(rx, y, rz, warm_cream if y == 2 else warm_gold)
                    elif is_win and not corner and not mullion:
                        rx = x - (1 if x > 0 else -1) if on_x else x
                        rz = z - (1 if z > 0 else -1) if on_z else z
                        rh = abs((x // 5) * 13 + (y // 3) * 17 + (z // 5) * 7 + variant * 3) % 10
                        if rh < 5:
                            add_lit_window(rx, y, rz, cool_office if rh == 0 else (warm_gold if rh < 3 else warm_cream))
                        else:
                            shell.set(rx, y, rz, glass_dark)
                    else:
                        shell.set(x, y, z, wall_trim if (corner or is_cornice or mullion) else wall_main)
                        if is_cornice and on_z: shell.set(x, y, z + (1 if z > 0 else -1), wall_trim)
                        if is_cornice and on_x: shell.set(x + (1 if x > 0 else -1), y, z, wall_trim)

        shell.box(-wx + 1, h - 1, -wz + 1, (3 if variant == 1 else wx - 1), h - 1, (2 if variant == 1 else wz - 1), roof_dark)
        shell.box(-5, h, -4, -1, h + 3, 0, stone_mid)
        shell.box(2, h, -5, 6, h + 1, -2, stone_light)
        if variant == 0:
            for tx in (-7, -5):
                for tz in (3, 5):
                    shell.set(tx, h, tz, stone_dark)
            shell.box(-7, h + 1, 3, -5, h + 3, 5, brick_warm)
            shell.set(-6, h + 4, 4, stone_dark)
        if variant == 4:
            for y in range(h, h + 9):
                shell.set(0, y, 0, stone_light)
            lights.set(0, h + 9, 0, red_beacon)

        sign_col = cyan_neon if variant == 0 else (pink_neon if variant == 1 else warm_gold)
        for x in range(-5, 6):
            for y in range(h, h + 4):
                if x in (-5, 5) or y in (h, h + 3):
                    shell.set(x, y, wz, stone_dark)
                else:
                    lights.set(x, y, wz + 1, sign_col)
                    shell.set(x, y, wz, stone_dark)
        if variant == 1:
            for y in range(5, 15):
                lights.set(-wx - 1, y, wz - 2, cyan_neon)

    return shell, lights


def render_contact_sheet(preview_mat):
    """Renders a clean visual contact sheet PNG of our newly sculpted Blender hero models for instant inspection!"""
    clear_scene()
    mat = make_preview_material()

    # Frame ALL 6 hero models cleanly in one wide showcase shot!
    c130 = build_c130().to_blender_object("Preview_C130", mat)
    c130.location = (-20, 4, 2)
    c130.rotation_euler = (0, 0, math.radians(-55))

    fighter = build_patchwork_fighter().to_blender_object("Preview_Fighter", mat)
    fighter.location = (18, 2, 2)
    fighter.rotation_euler = (0, 0, math.radians(-130))

    drone = build_korrin_drone().to_blender_object("Preview_Drone", mat)
    drone.location = (24, -10, 6)
    drone.rotation_euler = (0, 0, math.radians(150))

    citadel = build_lattice_citadel().to_blender_object("Preview_Citadel", mat)
    citadel.location = (0, 46, 22)
    citadel.scale = (0.38, 0.38, 0.38)

    b0_s, b0_l = build_city_building(0)
    b0_so = b0_s.to_blender_object("Preview_Bldg0_S", mat); b0_so.location = (-26, 36, -10); b0_so.scale = (0.75, 0.75, 0.75)
    b0_lo = b0_l.to_blender_object("Preview_Bldg0_L", mat); b0_lo.location = (-26, 36, -10); b0_lo.scale = (0.75, 0.75, 0.75)

    b2_s, b2_l = build_city_building(2)
    b2_so = b2_s.to_blender_object("Preview_Bldg2_S", mat); b2_so.location = (24, 42, -16); b2_so.scale = (0.55, 0.55, 0.55)
    b2_lo = b2_l.to_blender_object("Preview_Bldg2_L", mat); b2_lo.location = (24, 42, -16); b2_lo.scale = (0.55, 0.55, 0.55)

    b3_s, b3_l = build_city_building(3)
    b3_so = b3_s.to_blender_object("Preview_Bldg3_S", mat); b3_so.location = (0, 44, -14); b3_so.scale = (0.55, 0.55, 0.55)
    b3_lo = b3_l.to_blender_object("Preview_Bldg3_L", mat); b3_lo.location = (0, 44, -14); b3_lo.scale = (0.55, 0.55, 0.55)

    # Dark moody night world + key light + warm bounce
    world = bpy.data.worlds.new("NightWorld")
    bpy.context.scene.world = world
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.015, 0.025, 0.05, 1.0)
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.6

    sun_data = bpy.data.lights.new("Moon", type='SUN')
    sun_data.energy = 2.6
    sun_data.color = (0.72, 0.85, 1.0)
    sun = bpy.data.objects.new("Moon", sun_data)
    bpy.context.collection.objects.link(sun)
    sun.rotation_euler = (math.radians(50), 0, math.radians(-40))

    warm_data = bpy.data.lights.new("CityBounce", type='POINT')
    warm_data.energy = 12000
    warm_data.color = (1.0, 0.68, 0.35)
    warm = bpy.data.objects.new("CityBounce", warm_data)
    bpy.context.collection.objects.link(warm)
    warm.location = (0, -12, -8)

    cam_data = bpy.data.cameras.new("Cam")
    cam_data.lens = 26
    cam = bpy.data.objects.new("Cam", cam_data)
    bpy.context.collection.objects.link(cam)
    cam.location = (0, -48, 12)
    direction = Vector((0, 20, 8)) - cam.location
    cam.rotation_euler = direction.to_track_quat('-Z', 'Y').to_euler()
    bpy.context.scene.camera = cam

    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_EEVEE'
    scene.render.resolution_x = 1280
    scene.render.resolution_y = 720
    scene.render.filepath = PREVIEW_PATH
    scene.view_settings.view_transform = 'AgX'
    bpy.ops.render.render(write_still=True)
    print(f"[Preview] Saved contact sheet to {PREVIEW_PATH}")


def main():
    # Export every hero & city model cleanly to Unity Assets/Resources/Models/*.fbx
    exports = [
        ("C130_Cargo.fbx",        lambda: [build_c130().to_blender_object("C130_Cargo")]),
        ("C130_Propeller.fbx",    lambda: [build_c130_prop().to_blender_object("C130_Propeller")]),
        ("Patchwork_Fighter.fbx", lambda: [build_patchwork_fighter().to_blender_object("Patchwork_Fighter")]),
        ("Korrin_Drone.fbx",      lambda: [build_korrin_drone().to_blender_object("Korrin_Drone")]),
        ("Lattice_Citadel.fbx",   lambda: [build_lattice_citadel().to_blender_object("Lattice_Citadel")]),
        ("Korrin_Carrier.fbx",    lambda: [build_korrin_carrier().to_blender_object("Korrin_Carrier")]),
    ]

    for fname, fn in exports:
        clear_scene()
        objs = fn()
        export_fbx(objs, fname)

    for v in range(5):
        clear_scene()
        s_mod, l_mod = build_city_building(v)
        o_shell = s_mod.to_blender_object("BuildingShell")
        o_light = l_mod.to_blender_object("WinBand")
        export_fbx([o_shell, o_light], f"CityBldg_{v}.fbx")

    render_contact_sheet(None)
    print("[Studio] All Blender 5.3 micro-voxel FBX assets + contact sheet completed!")


if __name__ == "__main__":
    main()
