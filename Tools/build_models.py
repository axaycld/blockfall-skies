"""
Blockfall Skies model builder (Blender 5.3, headless).

Models are authored as smooth shapes in real metres using Unity axes (x right, y up, z forward),
then converted to voxels (sizes in VOX) and exported as FBX with named material slots; Models.cs
binds each slot to a shader material. Vertex colour R holds voxel ambient occlusion and uv.x holds
10 + voxel size, which the Surface shader uses to colour each block.

  blender -b -P Tools/build_models.py -- [--preview DIR] [ModelName ...]
"""
import bpy, bmesh, math, os, random, sys
import numpy as np
from mathutils import Vector

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "BlockfallSkies", "Assets", "Resources", "Models")
TAU = math.tau

PREVIEW_COLORS = {
    "Paint": (.33, .37, .33), "Paint2": (.42, .22, .12), "Metal": (.55, .56, .58), "Dark": (.06, .065, .075),
    "Rubber": (.02, .02, .02), "Glass": (.03, .05, .07), "EmRed": (1, .05, .02), "EmCyan": (.1, .7, 1),
    "EmWarm": (1, .7, .3), "EmWhite": (1, 1, 1), "EmGreen": (.05, 1, .3), "White": (.75, .75, .73),
    "RedPaint": (.5, .05, .04), "Yellow": (.7, .45, .05), "Concrete": (.4, .4, .38), "Leaf": (.07, .13, .05),
    "Bark": (.13, .09, .06), "Grass": (.08, .2, .06), "Blue": (.08, .18, .35),
}


# Voxel edge length in metres
VOX = {"Freighter": .4, "Freighter_Prop": .2, "Patchwork_Fighter": .25, "Squadron_Fighter": .25, "Korrin_Drone": .2, "Korrin_Helicopter": .25, "Korrin_Rotor": .25,
       "Korrin_Bomber": .5, "Rebuilder": .4, "AA_Turret": .3, "Target_Balloon": .6, "Siege_Cruiser": 2, "Korrin_Carrier": 4, "Lattice_Citadel": 4, "Fuel_Truck": .2,
       "Tree_Pine": 1.1, "Tree_Broad": 1.2, "Hangar": 1, "Control_Tower": 1, "Lighthouse": .6, "Container_Ship": 1.5, "Harbor_Crane": 1, "Tower_Crane": .8, "Stadium": 2.5,
       "Bay_Bridge": 1.5, "Truss_Bridge": .8, "Fuel_Station": .4, "Boarding_Pod": .5, "Missile": .15}
CURRENT = [None]


def voxel_quads(V, T, TM, names, vs):
    """Voxelise triangles (V verts in Unity axes, T indices, TM material ids). Returns merged quads: (4 corners, material, 4 ao)."""
    keys, mats, wts = [], [], []
    P = V[T]; e1, e2 = P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]
    N = np.cross(e1, e2); L = np.linalg.norm(N, axis=1); ok = L > 1e-9; P, e1, e2, N, TM = P[ok], e1[ok], e2[ok], N[ok] / L[ok][:, None], TM[ok]
    size = np.maximum(np.linalg.norm(e1, axis=1), np.maximum(np.linalg.norm(e2, axis=1), np.linalg.norm(e2 - e1, axis=1)))
    n = np.clip(np.ceil(size / (vs * .42)).astype(int), 1, 4000)
    em = np.array([4.0 if x.startswith("Em") else 1.0 for x in names])
    for k in np.unique(n):
        i, j = np.meshgrid(np.arange(k + 1), np.arange(k + 1), indexing="ij"); keep = i + j <= k
        a, b = i[keep] / k, j[keep] / k; idx = np.nonzero(n == k)[0]
        for part in np.array_split(idx, max(1, len(idx) * len(a) // 2000000 + 1)):
            pts = P[part, 0][:, None] + e1[part][:, None] * a[None, :, None] + e2[part][:, None] * b[None, :, None] - N[part][:, None] * vs * .03
            q = np.floor(pts / vs).astype(np.int64).reshape(-1, 3); m = np.repeat(TM[part], len(a))
            w = np.repeat(size[part] ** 2 / len(a), len(a)) * em[m]
            keys.append(q); mats.append(m); wts.append(w)
    q, m, w = np.concatenate(keys), np.concatenate(mats), np.concatenate(wts)
    lo = q.min(0) - 2; dim = q.max(0) - lo + 3; q = q - lo
    flat = np.ravel_multi_index(q.T, dim); nm = len(names)
    u, inv = np.unique(flat * nm + m, return_inverse=True); tot = np.bincount(inv, w)
    order = np.lexsort((tot, u // nm)); vox, mt = (u // nm)[order], (u % nm)[order]
    last = np.append(vox[1:] != vox[:-1], True)                     # heaviest material wins
    slot = np.full(int(np.prod(dim)), -1, np.int16); slot[vox[last]] = mt[last]; slot = slot.reshape(dim); shell = slot >= 0
    inside = ~shell
    for ax in range(3):
        c = np.maximum.accumulate(shell, ax); r = np.flip(np.maximum.accumulate(np.flip(shell, ax), ax), ax); inside &= c & r
    slot[inside] = 0; solid = shell | inside; out = []
    light = (.5, .7, .86, 1.0)
    for ax in range(3):
        u_, v_ = [(1, 2), (2, 0), (0, 1)][ax]
        for sgn in (1, -1):
            front = np.roll(solid, -sgn, ax); face = solid & ~front
            def occ(du, dv): return np.roll(np.roll(front, -du, u_), -dv, v_)
            s = {(a, b): occ(a, b) for a in (-1, 0, 1) for b in (-1, 0, 1) if a or b}; ao = []
            for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                x, y, z = s[(a, 0)], s[(0, b)], s[(a, b)]; ao.append(np.where(x & y, 0, 3 - x.astype(int) - y - z).astype(np.int64))
            code = np.where(face, 1 + slot.astype(np.int64) + nm * (ao[0] + 4 * ao[1] + 16 * ao[2] + 64 * ao[3]), 0)
            flatao = (ao[0] == ao[1]) & (ao[1] == ao[2]) & (ao[2] == ao[3])
            code = np.moveaxis(code, (ax, u_, v_), (0, 1, 2)); flatao = np.moveaxis(flatao, (ax, u_, v_), (0, 1, 2))
            for d in np.nonzero(code.any((1, 2)))[0]:
                g = code[d].copy(); fl = flatao[d]
                for a, b in np.argwhere(g):
                    c = g[a, b]
                    if not c: continue
                    w1 = h1 = 1
                    if fl[a, b]:
                        while g[a, b + h1] == c: h1 += 1
                        while (g[a + w1, b:b + h1] == c).all(): w1 += 1
                    g[a:a + w1, b:b + h1] = 0
                    base = np.zeros(3); base[ax] = d + (1 if sgn > 0 else 0); quad = []
                    for x, y in ((a, b), (a + w1, b), (a + w1, b + h1), (a, b + h1)):
                        p = base.copy(); p[u_] = x; p[v_] = y; quad.append((p + lo) * vs)
                    k = (c - 1) // nm; aos = [light[(k >> (2 * t)) & 3] for t in range(4)]
                    if sgn < 0: quad.reverse(); aos.reverse()
                    out.append((quad, int((c - 1) % nm), aos))
    return out


def u2b(p):
    """Unity (x right, y up, z fwd) -> Blender (z up, -y fwd). Unity's importer mirrors x back."""
    return Vector((-p[0], -p[2], p[1]))


def lerp(a, b, t):
    return a + (b - a) * t


class Model:
    def __init__(self):
        self.bm = bmesh.new()
        self.mats = []

    def mat(self, name):
        if name not in self.mats:
            self.mats.append(name)
        return self.mats.index(name)

    def v(self, p):
        return self.bm.verts.new(u2b(p))

    def f(self, vs, mat):
        uniq = []
        for x in vs:
            if x not in uniq:
                uniq.append(x)
        if len(uniq) < 3:
            return None
        try:
            face = self.bm.faces.new(uniq)
        except ValueError:
            return None
        face.material_index = self.mat(mat)
        face.smooth = True
        return face

    # -- primitives ---------------------------------------------------------------------------
    def rings(self, rings, mat, cap0=True, cap1=True, closed=True):
        """Skin a list of equally sized point rings."""
        vr = [[self.v(p) for p in r] for r in rings]
        n = len(rings[0])
        for a, b in zip(vr, vr[1:]):
            for i in range(n if closed else n - 1):
                j = (i + 1) % n
                self.f([a[i], a[j], b[j], b[i]], mat)
        if cap0:
            self.f(list(reversed(vr[0])), mat)
        if cap1:
            self.f(vr[-1], mat)
        return vr

    def box(self, c, s, mat, bevel=0.0, taper=(1, 1), shear=(0, 0)):
        """Box at centre c with size s. taper scales the top face in x/z, shear offsets it."""
        x, y, z = s[0] / 2, s[1] / 2, s[2] / 2
        b = min(bevel, x * .9, y * .9, z * .9)

        def ring(yy, inset, t, sh):
            hx, hz = (x - inset) * t[0], (z - inset) * t[1]
            k = min(b, hx * .9, hz * .9) if b > 0 else 0
            if k <= 0:
                pts = [(-hx, -hz), (hx, -hz), (hx, hz), (-hx, hz)]
            else:
                pts = [(-hx + k, -hz), (hx - k, -hz), (hx, -hz + k), (hx, hz - k),
                       (hx - k, hz), (-hx + k, hz), (-hx, hz - k), (-hx, -hz + k)]
            return [(c[0] + px + sh[0], c[1] + yy, c[2] + pz + sh[1]) for px, pz in pts]
        if b > 0:
            rs = [ring(-y, b, (1, 1), (0, 0)), ring(-y + b, 0, (1, 1), (0, 0)),
                  ring(y - b, 0, taper, shear), ring(y, b, taper, shear)]
        else:
            rs = [ring(-y, 0, (1, 1), (0, 0)), ring(y, 0, taper, shear)]
        self.rings(rs, mat)

    def cyl(self, a, b, r0, r1, mat, n=20, caps=True):
        a, b = Vector(a), Vector(b)
        d = (b - a).normalized()
        up = Vector((0, 1, 0)) if abs(d.y) < .9 else Vector((1, 0, 0))
        u = d.cross(up).normalized()
        w = d.cross(u)
        def ring(c, r):
            return [tuple(c + u * math.cos(TAU * i / n) * r + w * math.sin(TAU * i / n) * r) for i in range(n)]
        self.rings([ring(a, r0), ring(b, r1)], mat, caps, caps)

    def lathe(self, prof, mat, c=(0, 0, 0), axis="y", n=32, caps=True):
        """Revolve [(radius, height)] about an axis through c."""
        rs = []
        for r, h in prof:
            ring = []
            for i in range(n):
                a = TAU * i / n
                p, q = math.cos(a) * r, math.sin(a) * r
                ring.append((c[0] + p, c[1] + h, c[2] + q) if axis == "y" else (c[0] + p, c[1] + q, c[2] + h))
            rs.append(ring)
        self.rings(rs, mat, caps, caps)

    def sphere(self, c, r, mat, n=16, m=10, sy=1.0):
        prof = [(max(.001, math.sin(math.pi * i / m)) * r, -math.cos(math.pi * i / m) * r * sy) for i in range(m + 1)]
        self.lathe(prof, mat, c, "y", n)

    def torus(self, c, R, r, mat, n=48, m=10, sy=1.0):
        rs = []
        for i in range(n + 1):
            a = TAU * i / n
            rs.append([(c[0] + math.cos(a) * (R + r * math.cos(TAU * j / m)), c[1] + r * sy * math.sin(TAU * j / m),
                        c[2] + math.sin(a) * (R + r * math.cos(TAU * j / m))) for j in range(m)])
        self.rings(rs, mat, False, False)

    def beam(self, a, b, w, mat):
        self.cyl(a, b, w * .7, w * .7, mat, 4)

    # -- aircraft parts -----------------------------------------------------------------------
    def fuselage(self, secs, mat, n=32, sub=4, cap=True):
        """secs: [(z, cx, cy, rx, ry, power)], smooth interpolated superellipse loft."""
        body = Loft(secs)
        zs = []
        for a, b in zip(secs, secs[1:]):
            zs += [lerp(a[0], b[0], i / sub) for i in range(sub)]
        zs.append(secs[-1][0])
        self.rings([[body.point(z, TAU * i / n) for i in range(n)] for z in zs], mat, cap, cap)
        return body

    def patch(self, body, z0, z1, a0, a1, mat, off=.03, nz=6, na=6):
        """Surface-hugging panel, angles in degrees: 0 = right, 90 = top."""
        g = [[self.v(body.point(lerp(z0, z1, i / nz), math.radians(lerp(a0, a1, j / na)), off))
              for j in range(na + 1)] for i in range(nz + 1)]
        for i in range(nz):
            for j in range(na):
                self.f([g[i][j], g[i + 1][j], g[i + 1][j + 1], g[i][j + 1]], mat)

    def wing(self, stations, mat, vertical=False, n=9, tipcap=True):
        """stations: [(spanwise pos (x,y,z) of leading edge, chord, thickness ratio)]"""
        def airfoil(chord, th):
            up, lo = [], []
            for i in range(n + 1):
                t = .5 - .5 * math.cos(math.pi * i / n)
                y = 5 * th * chord * (.2969 * math.sqrt(t) - .126 * t - .3516 * t * t + .2843 * t ** 3 - .1015 * t ** 4)
                up.append((t * chord, y)); lo.append((t * chord, -y * .8))
            return up + list(reversed(lo[1:-1]))
        rs = []
        for (p, chord, th) in stations:
            rs.append([(p[0] + (h if vertical else 0), p[1] + (0 if vertical else h), p[2] - c) for c, h in airfoil(chord, th)])
        last = stations[-1]
        if tipcap:
            prev = stations[-2]
            d = [last[0][i] - prev[0][i] for i in range(3)]
            L = math.sqrt(sum(q * q for q in d)) or 1
            e = last[1] * last[2] * .8
            tip = tuple(last[0][i] + d[i] / L * e for i in range(3))
            rs.append([(tip[0] + (h * .25 if vertical else 0), tip[1] + (0 if vertical else h * .25), tip[2] - last[1] * .08 - c * .84)
                       for c, h in airfoil(last[1], last[2])])
        self.rings(rs, mat)

    def wings(self, stations, mat, mat_right=None, **kw):
        self.wing(stations, mat_right or mat, **kw)
        self.wing([((-p[0], p[1], p[2]), c, t) for p, c, t in stations], mat, **kw)

    def missile(self, c, L, r, mat="White"):
        x, y, z = c
        self.lathe([(.01, L / 2), (r * .7, L / 2 - r * 1.6), (r, L / 2 - r * 4), (r, -L / 2), (r * .7, -L / 2)], mat, (x, y, z), "z", 12)
        for k in range(4):
            a = TAU * (k + .5) / 4
            for zz, s in ((-L / 2 + .3, 1), (L * .18, .7)):
                p = [(x + math.cos(a) * r, y + math.sin(a) * r, z + zz + .22 * s), (x + math.cos(a) * r, y + math.sin(a) * r, z + zz - .22 * s),
                     (x + math.cos(a) * r * 3.4 * s, y + math.sin(a) * r * 3.4 * s, z + zz - .22 * s)]
                self.f([self.v(q) for q in p], "Dark"); self.f([self.v(q) for q in reversed(p)], "Dark")

    # -- output -------------------------------------------------------------------------------
    def finish(self, name, ao_dist, rays=20):
        bmesh.ops.remove_doubles(self.bm, verts=self.bm.verts, dist=1e-4)
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces)
        self.bm.verts.ensure_lookup_table(); self.bm.verts.index_update()
        vs = VOX[CURRENT[0]]
        V = np.array([(-v.co.x, v.co.z, -v.co.y) for v in self.bm.verts])
        tris = self.bm.calc_loop_triangles()
        T = np.array([[l.vert.index for l in t] for t in tris]); TM = np.array([t[0].face.material_index for t in tris])
        V = V * np.array([1, 1, 1]); T = T[:, ::-1]                       # u2b mirrors handedness
        quads = voxel_quads(V, T, TM, self.mats, vs)
        me = bpy.data.meshes.new(name)
        me.from_pydata([tuple(u2b(p)) for q in quads for p in q[0]], [], [(i * 4 + 3, i * 4 + 2, i * 4 + 1, i * 4) for i in range(len(quads))])
        me.polygons.foreach_set("material_index", [q[1] for q in quads])
        for m in self.mats:
            mt = bpy.data.materials.get(m) or bpy.data.materials.new(m)
            mt.diffuse_color = (*PREVIEW_COLORS.get(m, (.5, .5, .5)), 1)
            me.materials.append(mt)
        attr = me.color_attributes.new("AO", "FLOAT_COLOR", "POINT")
        attr.data.foreach_set("color", [c for q in quads for k in q[2] for c in (k, k, k, 1)])
        uv = me.uv_layers.new(name="UVMap"); uv.data.foreach_set("uv", [10 + vs, 0] * len(me.loops))
        me.validate(); me.update()
        ob = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(ob)
        self.bm.free()
        return ob


class Loft:
    def __init__(self, secs):
        self.s = sorted(secs, key=lambda q: q[0])

    def at(self, z):
        s = self.s
        z = max(s[0][0], min(s[-1][0], z))
        i = 0
        while i < len(s) - 2 and z > s[i + 1][0]:
            i += 1
        a, b = s[i], s[i + 1]
        pa, pb = s[max(0, i - 1)], s[min(len(s) - 1, i + 2)]
        h = b[0] - a[0]
        t = (z - a[0]) / h
        out = []
        for k in range(1, 6):
            # monotone-limited Hermite keeps the skin free of overshoot
            d = (b[k] - a[k]) / h
            m0 = (b[k] - pa[k]) / (b[0] - pa[0])
            m1 = (pb[k] - a[k]) / (pb[0] - a[0])
            def lim(m):
                return 0 if m * d <= 0 else math.copysign(min(abs(m), 3 * abs(d)), d)
            m0, m1 = lim(m0), lim(m1)
            t2, t3 = t * t, t ** 3
            out.append((2 * t3 - 3 * t2 + 1) * a[k] + (t3 - 2 * t2 + t) * h * m0 + (-2 * t3 + 3 * t2) * b[k] + (t3 - t2) * h * m1)
        return out

    def point(self, z, a, off=0):
        cx, cy, rx, ry, pw = self.at(z)
        c, s = math.cos(a), math.sin(a)
        e = 2 / pw
        return (cx + math.copysign(abs(c) ** e, c) * (rx + off), cy + math.copysign(abs(s) ** e, s) * (ry + off), z)


# =============================================================================================
# Aircraft
# =============================================================================================
def Freighter():
    """Four-engine tactical freighter: 30 m long, 40 m span."""
    m = Model()
    b = m.fuselage([(14.9, 0, -.75, .05, .05, 2), (14.5, 0, -.7, .62, .6, 2), (13.6, 0, -.55, 1.2, 1.1, 2), (12.2, 0, -.2, 1.75, 1.75, 2.1),
                    (10.4, 0, 0, 2.12, 2.15, 2.2), (8, 0, 0, 2.2, 2.2, 2.2), (-3.5, 0, 0, 2.2, 2.2, 2.2), (-6.5, 0, .28, 2.1, 1.9, 2.2),
                    (-10, 0, .95, 1.6, 1.25, 2.2), (-13.2, 0, 1.45, .9, .75, 2), (-15, 0, 1.7, .25, .3, 2)], "Paint")
    # flight deck glazing, two rows, with frames left as body paint
    for a0, a1 in ((92, 106), (110, 126), (130, 147), (74, 88), (54, 70), (33, 50)):
        m.patch(b, 11.2, 12.45, a0, a1, "Glass", .03, 4, 4)
    for a0, a1 in ((150, 166), (14, 30)):
        m.patch(b, 11.0, 12.0, a0, a1, "Glass", .03, 3, 3)
    m.patch(b, 13.5, 14.88, 0, 360, "Dark", .015, 5, 28)
    for z in (6.5, 3.5, -1.5, -4):
        for a in (12, 168):
            m.patch(b, z, z + .45, a - 5, a + 5, "Glass", .02, 2, 2)
    for s in (0, 180):
        m.patch(b, 7.9, 8.8, s - 34, s + 14 if s else 14, "Paint2", .02, 3, 6)
    # high wing with dihedral, fairing and flap track lines
    m.box((0, 2.2, 1.6), (4.2, .9, 6.6), "Paint", .4)
    m.wings([((0, 2.5, 4.1), 4.95, .16), ((5.2, 2.52, 4.1), 4.9, .16), ((20.0, 2.85, 3.3), 2.5, .12)], "Paint", n=10)
    # nacelles
    for x in (5.0, 10.2):
        for sx in (x, -x):
            y = 2.1 + (x - 5) * .02
            nac = m.fuselage([(7.6, sx, y, .5, .55, 2), (7.2, sx, y, .68, .78, 2.2), (5.5, sx, y - .02, .72, .92, 2.3),
                              (2.5, sx, y, .65, .8, 2.2), (-.2, sx, y + .1, .35, .4, 2), (-1, sx, y + .15, .12, .15, 2)], "Paint", 20)
            m.patch(nac, 7.05, 7.62, 0, 360, "Metal", .02, 2, 20)
            m.patch(nac, 6.6, 7.3, 235, 305, "Dark", .05, 2, 6)
            m.cyl((sx + .0, y - .7, .9), (sx, y - .75, -.35), .24, .2, "Dark", 12)
    # tail
    m.wing([((0, 1.6, -8.2), 6.4, .1), ((0, 3.2, -9.9), 4.6, .12), ((0, 9.6, -12.4), 2.7, .11)], "Paint", vertical=True)
    m.wing([((0, 5.6, -11.05), 3.4, .15), ((0, 7.0, -11.6), 3.1, .15)], "Paint2", vertical=True, tipcap=False)
    m.wings([((0, 2.0, -11.0), 3.7, .11), ((8.0, 2.1, -12.4), 1.9, .1)], "Paint")
    # sponsons and gear
    for s in (-1, 1):
        m.fuselage([(4.4, s * 2.15, -1.55, .1, .1, 2), (3.4, s * 2.3, -1.55, .55, .65, 2.6), (-2.8, s * 2.3, -1.55, .55, .65, 2.6),
                    (-4.6, s * 2.1, -1.45, .1, .1, 2)], "Paint", 16)
        for z in (1.5, -.1):
            m.cyl((s * 2.15, -2.4, z), (s * 2.65, -2.4, z), .68, .68, "Rubber", 22)
            m.cyl((s * 2.1, -2.4, z), (s * 2.7, -2.4, z), .3, .3, "Metal", 12)
    for x in (-.28, .28):
        m.cyl((x - .13, -2.55, 10), (x + .13, -2.55, 10), .5, .5, "Rubber", 20)
    m.cyl((0, -2.5, 10), (0, -1.5, 10), .1, .12, "Metal", 10)
    # ramp seams, antennas, lights
    m.box((0, 2.35, 7.2), (.06, .6, .5), "Dark", 0, (1, .5), (0, -.15))
    m.box((0, 2.35, -2.8), (.06, .5, .5), "Dark", 0, (1, .5), (0, -.15))
    m.sphere((-20.35, 2.86, 2.6), .14, "EmRed", 10, 6); m.sphere((20.35, 2.86, 2.6), .14, "EmGreen", 10, 6)
    m.sphere((0, 9.95, -13.4), .14, "EmRed", 10, 6); m.sphere((0, 2.72, 4.9), .13, "EmRed", 10, 6)
    return m.finish("Freighter", 3)


def Freighter_Prop():
    m = Model()
    m.lathe([(.01, .75), (.18, .62), (.33, .3), (.36, 0), (.36, -.2)], "Metal", axis="z", n=20)
    for k in range(4):
        a = TAU * k / 4
        c, s = math.cos(a), math.sin(a)
        rs = []
        for r, w, tw in ((.25, .22, 60), (.7, .42, 45), (1.3, .46, 32), (1.8, .4, 24), (2.06, .24, 20)):
            t = math.radians(tw)
            pts = []
            for u, h in ((-.5, 0), (-.15, .06), (.5, 0), (-.15, -.05)):
                q = u * w
                zz, xx = q * math.sin(t) + h * math.cos(t), q * math.cos(t) - h * math.sin(t)
                pts.append((c * r - s * xx, s * r + c * xx, zz))
            rs.append(pts)
        m.rings(rs[:4], "Dark"); m.rings(rs[3:], "Yellow")
    return m.finish("Freighter_Prop", .6)


def fighter(name, paint_l, paint_r, tail_l, tail_r, nose):
    """Twin-engine multirole fighter: 17.5 m long, 12.4 m span."""
    m = Model()
    b = m.fuselage([(9.3, 0, -.12, .02, .02, 2), (8.6, 0, -.1, .22, .2, 2), (7.2, 0, 0, .48, .45, 2), (5.6, 0, .12, .66, .66, 2.1),
                    (3.8, 0, .15, .78, .8, 2.3), (2, 0, .08, .95, .82, 2.5), (-1, 0, 0, 1.15, .75, 2.8), (-5, 0, 0, 1.3, .66, 2.8),
                    (-7.2, 0, 0, 1.2, .56, 2.6)], "Paint", 32)
    m.patch(b, 7.2, 9.28, 0, 360, nose, .012, 6, 24)
    # canopy
    can = m.fuselage([(6.0, 0, .55, .1, .1, 2), (5.3, 0, .72, .4, .42, 2), (4.3, 0, .82, .5, .62, 2), (3.1, 0, .82, .48, .52, 2), (1.6, 0, .78, .2, .2, 2)], "Glass", 24)
    m.patch(can, 4.93, 5.02, 0, 180, "Dark", .02, 1, 14); m.patch(can, 3.0, 3.12, 0, 180, "Dark", .02, 1, 14)
    m.fuselage([(2.4, 0, .7, .3, .3, 2.2), (0, 0, .6, .5, .34, 2.4), (-5, 0, .5, .3, .25, 2.2), (-7, 0, .4, .1, .1, 2)], "Paint", 16)
    for s in (-1, 1):
        pr = paint_r if s > 0 else paint_l
        # side intake with a dark throat, blended to the engine tunnel
        m.fuselage([(2.9, s * 1.22, -.12, .4, .52, 4), (1.6, s * 1.25, -.12, .5, .6, 4), (-2.5, s * 1.02, -.08, .75, .66, 3), (-7.4, s * .74, 0, .62, .6, 2)], pr, 24, cap=False)
        m.box((s * 1.22, -.12, 2.6), (.68, .9, .1), "Dark", .04)
        # nozzle: petals, inner liner, burner disc
        m.lathe([(.62, -7.2), (.6, -7.8), (.48, -8.6), (.43, -8.6), (.5, -7.7)], "Metal", (s * .74, 0, 0), "z", 24, False)
        m.lathe([(.5, -7.7), (.01, -7.7)], "EmWarm", (s * .74, 0, 0), "z", 24, False)
        # leading-edge extension + main wing + tailplane
        flat = [((s * .7, .22, 5.0), 5.2, .02), ((s * 1.5, .2, 2.2), 4.4, .04)]
        m.wing(flat, "Paint", tipcap=False)
        m.wing([((s * 1.2, .16, 1.9), 5.6, .05), ((s * 6.0, .05, -1.9), 1.55, .045)], pr)
        m.wing([((s * 1.2, 0, -5.4), 2.9, .05), ((s * 3.6, -.08, -7.6), 1.15, .045)], "Paint")
        m.wing([((s * 1.25, .45, -3.7), 3.1, .055), ((s * 1.95, 3.1, -5.9), 1.25, .05)], tail_r if s > 0 else tail_l, vertical=True)
        # stores
        for x, y, L, r in ((6.12, .04, 2.9, .065), (4.4, -.42, 3.4, .09), (2.9, -.46, 3.4, .09)):
            m.missile((s * x, y, -1.3 if x > 6 else -.9), L, r)
            if x < 6:
                m.box((s * x, -.18, -1.0), (.09, .4, 1.7), "Metal", .02)
        m.sphere((s * 6.05, .1, -2.0), .06, "EmGreen" if s > 0 else "EmRed", 8, 5)
        # mismatched repair plates with rivet strips
    m.wing([((2.2, .24, .3), 1.7, .012), ((3.7, .2, -.9), 1.4, .012)], "Metal", tipcap=False)
    m.wing([((-3.0, .21, -.9), 1.5, .012), ((-4.2, .17, -1.7), 1.0, .012)], "Paint2", tipcap=False)
    m.cyl((.62, .35, 5.4), (.62, .35, 6.4), .05, .05, "Dark", 8)
    m.box((0, 1.0, -1.5), (.05, .45, .5), "Dark", 0, (1, .4), (0, -.15))
    return m.finish(name, 1.6)


def Patchwork_Fighter():
    return fighter("Patchwork_Fighter", "Paint", "Paint2", "RedPaint", "Paint", "Dark")


def Squadron_Fighter():
    return fighter("Squadron_Fighter", "Paint", "Paint", "Paint2", "Paint2", "Dark")


def Korrin_Drone():
    """Hunter drone: armoured head with glowing red eyes and four blade arms, 11 m span."""
    m = Model()
    m.box((0, 0, 0), (2.4, 1.8, 3.0), "Paint"); m.box((0, 1.1, -.2), (1.6, .6, 2.2), "Metal"); m.box((0, 1.5, -.4), (.8, .4, 1.4), "Paint")
    m.box((0, -1.1, 0), (1.6, .6, 2.0), "Dark"); m.box((0, 0, 1.6), (2.0, 1.4, .4), "Dark"); m.box((0, -.5, 1.9), (.8, .6, .4), "Metal")
    for s in (-1, 1):
        for k in range(4):                                                     # slanted angry eyes
            m.box((s * (.3 + k * .2), .1 + k * .1, 1.9), (.2, .4 if k else .2, .2), "EmRed")
        for (x, y, z, L, up) in ((1.2, .1, .2, 4.2, -.28), (1.0, .8, -.6, 2.6, .85)):   # long lower blades, short raised ones
            n = int(L / .2)
            for k in range(n):
                t = k / n; w = lerp(1.2, .4, t); m.box((s * (x + t * L), y + t * L * up, z - t * 1.4), (.22, .3 if t < .6 else .2, w), "Metal" if k % 7 < 5 else "Paint")
            e = (s * (x + L), y + L * up, z - 1.4); m.box(e, (.4, .4, .5), "EmRed")
        m.box((s * .7, -1.5, .5), (.3, .8, .4), "Dark"); m.box((s * .5, -1.9, .8), (.2, .3, .6), "Metal")
        m.box((s * .7, 0, -1.7), (.8, .8, .5), "Metal"); m.box((s * .7, 0, -1.95), (.5, .5, .2), "EmRed")
    return m.finish("Korrin_Drone", 1.2)


def Korrin_Helicopter():
    m = Model()
    b = m.fuselage([(7.6, 0, -.55, .1, .1, 2), (7.0, 0, -.45, .42, .42, 2.4), (5.4, 0, -.1, .6, .8, 2.6), (3, 0, .1, .75, 1.05, 2.8), (0, 0, .15, .95, 1.15, 2.8),
                    (-2.6, 0, .35, .7, .8, 2.5), (-4.5, 0, .55, .36, .42, 2), (-9.4, 0, .85, .2, .24, 2)], "Paint", 24)
    m.patch(b, 4.9, 6.5, 25, 155, "Glass", .03, 5, 12); m.patch(b, 2.4, 4.6, 30, 150, "Glass", .05, 5, 12)
    m.box((0, 1.5, .1), (1.3, .75, 3.4), "Paint", .25)
    for s in (-1, 1):
        m.fuselage([(1.8, s * .95, 1.25, .3, .35, 2.4), (-.2, s * 1.0, 1.25, .42, .45, 2.4), (-2.4, s * .95, 1.25, .3, .3, 2)], "Dark", 16)
        m.wing([((s * .8, -.05, 1.5), 1.5, .1), ((s * 3.0, -.25, 1.2), 1.1, .1)], "Paint")
        for x in (1.75, 2.75):
            m.lathe([(.12, .95), (.27, .85), (.27, -.75), (.16, -.9)], "Dark", (s * x, -.65, .6), "z", 14)
        m.wing([((s * .1, .95, -8.0), 1.1, .1), ((s * 1.7, .95, -8.3), .75, .1)], "Paint")
        m.cyl((s * 1.1, -1.75, 2.5), (s * 1.32, -1.75, 2.5), .36, .36, "Rubber", 16)
        m.beam((s * .7, -.8, 2.1), (s * 1.15, -1.7, 2.5), .1, "Metal")
        m.sphere((s * 3.05, -.28, .7), .08, "EmRed", 8, 5)
    m.wing([((0, .6, -8.2), 2.0, .12), ((0, 2.9, -9.7), 1.2, .1)], "Paint2", vertical=True)
    for k in range(3):
        a = math.pi * k / 3
        c, s = math.cos(a) * 1.25, math.sin(a) * 1.25
        m.box((.32, 2.2, -9.7), (.03, .16, 2.4), "Dark") if k == 0 else m.beam((.32, 2.2 - c, -9.7 - s), (.32, 2.2 + c, -9.7 + s), .06, "Dark")
    m.cyl((0, 1.8, 0), (0, 2.45, 0), .16, .13, "Metal", 12)
    m.sphere((0, -.95, 6.6), .3, "Dark", 14, 8); m.cyl((0, -1.05, 6.6), (0, -1.12, 8.1), .06, .05, "Metal", 8)
    m.box((0, -.42, 7.45), (.5, .12, .1), "EmRed", .03)
    return m.finish("Korrin_Helicopter", 1.5)


def Korrin_Rotor():
    m = Model()
    m.lathe([(.2, -.15), (.34, 0), (.2, .2)], "Metal", n=14)
    for k in range(5):
        a = TAU * k / 5
        c, s = math.cos(a), math.sin(a)
        rs = []
        for r, y in ((.3, 0), (2, .02), (5, -.02), (7.2, -.12)):
            rs.append([(c * r - s * q, y + h, s * r + c * q) for q, h in ((-.24, 0), (0, .035), (.24, 0), (0, -.03))])
        m.rings(rs, "Dark")
    return m.finish("Korrin_Rotor", .5)


def Korrin_Bomber():
    """Heavy bomber: 44 m span blended flying wing with four buried engines."""
    m = Model()
    b = m.fuselage([(14, 0, 0, .1, .1, 2), (12, 0, .1, 1.3, .8, 2.2), (7, 0, .3, 2.4, 1.7, 2.3), (0, 0, .4, 2.9, 1.9, 2.4), (-7, 0, .3, 2.3, 1.1, 2.4), (-11, 0, .1, .8, .3, 2)], "Paint", 32)
    for a0, a1 in ((60, 86), (94, 120), (36, 56), (124, 144)):
        m.patch(b, 10.2, 11.5, a0, a1, "Glass", .04, 4, 5)
    for s in (-1, 1):
        m.wing([((s * 1, .2, 9), 17, .09), ((s * 9, .15, 1.2), 8.6, .1), ((s * 22, .5, -8.4), 3.2, .08)], "Paint", n=11)
        m.wing([((s * 9.4, .6, -3.4), 5, .08), ((s * 11, 5.2, -7.4), 2.2, .07)], "Paint2", vertical=True)
        for x in (4.6, 7.2):
            m.fuselage([(4.8, s * x, .95, .8, .5, 4), (2, s * x, 1.1, 1, .72, 3), (-4, s * x, .8, .95, .6, 3), (-7.6, s * x, .4, .8, .3, 4)], "Paint", 20)
            m.box((s * x, .95, 4.8), (1.4, .75, .12), "Dark", .05)
            m.box((s * x, .42, -7.65), (1.4, .38, .15), "EmWarm", .05)
        m.sphere((s * 22.2, .5, -9.6), .22, "EmRed", 10, 6)
        for z in (3, -1, -5):
            m.box((s * 1.1, -1.42, z), (.9, .1, 2.6), "Dark", .04)
    m.cyl((0, -1.6, 9), (0, -1.9, 11.2), .12, .1, "Metal", 8); m.sphere((0, -1.4, 8.8), .7, "Dark", 16, 8)
    m.box((0, -1.55, 2.6), (.5, .1, .5), "EmRed", .03)
    return m.finish("Korrin_Bomber", 4)


def Rebuilder():
    """28 m Lattice frigate. Exported as a core plus separate armour plates that scatter and return."""
    objs = []
    m = Model()
    m.fuselage([(9, 0, 0, .5, .5, 2), (5, 0, 0, 1.0, 1.0, 2), (-5, 0, 0, 1.0, 1.0, 2), (-10, 0, 0, .7, .7, 2)], "Dark", 20)
    m.sphere((0, 0, 0), 1.9, "EmRed", 24, 16)
    for z in (-2.6, 2.6):
        m.lathe([(1.5, z - .2), (1.9, z), (1.5, z + .2)], "Metal", axis="z", n=24)
    objs.append(m.finish("Core", 2))
    parts = []
    def plate(fn):
        q = Model(); fn(q); parts.append(q)
    plate(lambda q: q.fuselage([(15, 0, 0, .1, .1, 2), (12.5, 0, 0, 1.0, .7, 3), (8, 0, 0, 2.2, 1.5, 3.4), (5.6, 0, 0, 2.5, 1.9, 3.6)], "Paint", 24))
    plate(lambda q: (q.fuselage([(-5.4, 0, 0, 2.5, 1.9, 3.6), (-9, 0, 0, 2.2, 1.6, 3.4), (-12.4, 0, 0, 1.5, 1.2, 3)], "Paint", 24), q.box((0, 0, -12.6), (1.9, 1.3, .3), "EmCyan", .1)))
    for s in (-1, 1):
        plate(lambda q, s=s: (q.box((s * 2.4, 1.0, 2.6), (1.1, 2.2, 5.6), "Paint", .35), q.box((s * 3.0, 1.0, 2.6), (.08, .14, 4.4), "EmCyan")))
        plate(lambda q, s=s: (q.box((s * 2.4, 1.0, -2.8), (1.1, 2.2, 4.8), "Paint2", .35), q.box((s * 3.0, 1.0, -2.8), (.08, .14, 3.6), "EmCyan")))
        plate(lambda q, s=s: q.box((s * 2.3, -1.4, 0), (1.3, 1.7, 9.4), "Paint", .35))
        plate(lambda q, s=s: q.wing([((s * 2.6, .2, 3.4), 7, .08), ((s * 9.5, -1.2, -3.6), 2.6, .08)], "Paint"))
        plate(lambda q, s=s: q.wing([((s * 1.8, 1.6, -5), 5, .08), ((s * 4.2, 6.2, -9.4), 2.2, .07)], "Paint2", vertical=True))
    plate(lambda q: (q.box((0, 2.2, 0), (3.6, .8, 9.6), "Paint", .3), q.box((0, 3.0, -1.5), (1.5, 1.2, 3), "Dark", .3), q.box((0, 3.1, .05), (1.1, .3, .1), "EmRed")))
    plate(lambda q: q.box((0, -2.3, 0), (3.0, .7, 8.4), "Dark", .25))
    for i, q in enumerate(parts):
        objs.append(q.finish(f"Plate_{i:02d}", 2))
    return objs


def AA_Turret():
    m = Model()
    m.lathe([(4.2, 0), (4.2, .8), (3.6, 1.2)], "Concrete", n=8)
    m.lathe([(2.0, 1.2), (2.0, 1.8), (1.7, 2.0)], "Dark", n=24)
    m.box((0, 3.0, -.2), (3.0, 2.0, 3.6), "Paint", .3, (.8, .8))
    for s in (-1, 1):
        m.box((s * 1.9, 3.2, 0), (.8, 1.5, 2.4), "Paint2", .15)
        for y in (2.95, 3.4):
            m.cyl((s * 1.9, y, 1), (s * 1.9, y + 1.9, 5.6), .1, .08, "Metal", 10)
            m.cyl((s * 1.9, y + 1.7, 5.1), (s * 1.9, y + 1.95, 5.75), .14, .14, "Dark", 10)
    m.lathe([(.1, -.2), (1.1, .1), (1.2, .2)], "Metal", (0, 4.6, -1), "z", 20); m.beam((0, 3.9, -1), (0, 4.6, -1), .15, "Dark")
    m.box((0, 3.4, 1.55), (1, .3, .1), "EmRed", .03)
    return m.finish("AA_Turret", 2)


def Target_Balloon():
    m = Model()
    prof = [(max(.01, math.sin(math.pi * i / 16) ** .8) * 5, 7 - 6.2 * math.cos(math.pi * (16 - i) / 16)) for i in range(17)]
    m.lathe(prof, "RedPaint", n=32)
    m.lathe([(4.98, 6.2), (5.06, 7), (4.98, 7.8)], "White", n=32, caps=False)
    m.box((0, -3, 0), (1.6, 1.1, 1.6), "Dark", .15); m.box((0, -2.3, 0), (.5, .4, .5), "EmRed", .05)
    for x in (-.7, .7):
        for z in (-.7, .7):
            m.beam((x, -2.5, z), (x * 2.4, 2.2, z * 2.4), .03, "Dark")
    return m.finish("Target_Balloon", 3)


# =============================================================================================
# Capital ships
# =============================================================================================
def greebles(m, rnd, n, xr, zr, top, mats, size):
    for _ in range(n):
        x, z = rnd.uniform(*xr), rnd.uniform(*zr)
        s = (rnd.uniform(.4, 1) * size, rnd.uniform(.2, .8) * size, rnd.uniform(.4, 1.8) * size)
        m.box((x, top(x, z) + s[1] * .4, z), s, rnd.choice(mats), size * .06)


def Siege_Cruiser():
    """330 m airborne siege cruiser."""
    m = Model(); rnd = random.Random(7)
    b = m.fuselage([(165, 0, -4, 1, 1, 2.5), (135, 0, -2, 13, 9, 3.4), (70, 0, 0, 27, 15, 4), (-60, 0, 0, 33, 17, 4), (-125, 0, 2, 28, 15, 4), (-150, 0, 2, 21, 12, 4)], "Paint", 40, 4)
    m.box((0, 19, -20), (30, 8, 170), "Paint", 2.5, (.85, .95)); m.box((0, 27, -55), (22, 10, 70), "Paint2", 2, (.8, .85))
    m.box((0, 38, -62), (15, 14, 34), "Paint", 1.5, (.75, .8), (0, -3)); m.box((0, 42, -46.6), (11, 2, 1), "EmWarm")
    m.box((0, 48, -64), (24, 2.5, 7), "Dark", .8)
    for x, h in ((-4, 26), (3, 34), (0, 20)):
        m.cyl((x, 44, -68), (x, 44 + h, -70), .7, .25, "Metal", 8)
    m.sphere((3, 78.4, -70), .9, "EmRed", 10, 6)
    greebles(m, rnd, 90, (-13, 13), (-100, 60), lambda x, z: 22.5, ["Paint", "Dark", "Paint2", "Metal"], 5)
    for s in (-1, 1):
        for z in (96, 62, 28, -86, -112):           # deck gun turrets
            y = 13 if z > 90 else 16
            m.lathe([(5, 0), (5, 2)], "Dark", (s * 17, y, z), n=16); m.box((s * 17, y + 4, z), (8, 4.5, 10), "Paint2", 1, (.75, .7))
            for q in (-1.6, 1.6):
                m.cyl((s * 17 + q, y + 4.4, z + 4), (s * 17 + q, y + 6, z + 17), .55, .45, "Metal", 10)
        m.box((s * 38, -2, -40), (18, 13, 110), "Paint", 3, (.9, .9)); m.box((s * 47.2, -1, -40), (.6, 1.2, 88), "EmRed")
        for z in (-5, -40, -75):                     # lift engines
            m.lathe([(9, 2), (10, -4), (8, -10), (6.8, -10), (7.4, -4)], "Metal", (s * 38, -6, z), n=28, caps=False)
            m.lathe([(7.2, -5), (.1, -5)], "EmRed", (s * 38, -6, z), n=28, caps=False)
        for x in (8, 19):
            m.lathe([(6, -148), (7, -156), (5.6, -166), (4.8, -166), (5.4, -154)], "Metal", (s * x, 2, 0), "z", 24, False)
            m.lathe([(5.4, -155), (.1, -155)], "EmWarm", (s * x, 2, 0), "z", 24, False)
        for z in range(-110, 110, 7):
            if rnd.random() < .7:
                p = b.point(z, math.radians(8 if s > 0 else 172), .15); m.box((p[0], p[1] + 2, z), (.4, .7, 3), "EmWarm")
    for z in range(-90, 100, 24):                    # bomb bays
        m.box((0, -16.6 if z < 60 else -15.4, z), (17, 1.2, 17), "Dark", .4); m.box((0, -17.3 if z < 60 else -16.1, z), (.8, .4, 14), "EmRed")
    return m.finish("Siege_Cruiser", 24, 16)


def Korrin_Carrier():
    """640 m twin-hull sky carrier around an exposed Lattice core."""
    m = Model(); rnd = random.Random(11)
    for s in (-1, 1):
        m.fuselage([(320, s * 62, 0, 3, 3, 3), (270, s * 66, 0, 26, 17, 4), (90, s * 70, 0, 38, 26, 4), (-200, s * 70, 0, 42, 28, 4), (-300, s * 66, 3, 32, 20, 4)], "Paint", 40, 4)
        m.box((s * 78, 34, 10), (66, 7, 500), "Dark", 2)                      # flight decks
        m.box((s * 78, 37.8, 10), (1.4, .4, 440), "EmWarm"); m.box((s * 110, 37.8, 10), (.8, .4, 470), "EmCyan")
        for z in range(-190, 200, 40):
            m.box((s * 78, 37.7, z), (22, .3, 2.4), "White")
        greebles(m, rnd, 60, (s * 70 - 30, s * 70 + 30), (-280, 250), lambda x, z: -36, ["Paint", "Paint2", "Dark"], 14)
        for z in range(-240, 230, 60):
            m.lathe([(15, 4), (17, -6), (13, -16), (11, -16), (12, -6)], "Metal", (s * 88, -26, z), n=28, caps=False)
            m.lathe([(11.8, -8), (.1, -8)], "EmCyan", (s * 88, -26, z), n=28, caps=False)
        for y in (-8, 10):
            for x in (-14, 14):
                m.lathe([(11, -298), (13, -312), (10, -328), (8.6, -328), (10, -310)], "Metal", (s * 66 + x, y, 0), "z", 24, False)
                m.lathe([(10, -312), (.1, -312)], "EmCyan", (s * 66 + x, y, 0), "z", 24, False)
        for z in range(-270, 260, 11):
            for y in (-6, 4, 14):
                if rnd.random() < .5:
                    m.box((s * 112.4 if z < 90 else s * 104, y, z), (.8, 1.2, 5), "EmWarm")
    for z in (-250, -130, 130, 220):                                          # cross trusses
        m.box((0, 2, z), (90, 16, 22), "Paint2", 4); m.box((0, 11, z), (80, 1, 3), "EmCyan")
    m.sphere((0, 0, 0), 30, "EmCyan", 32, 20)
    for r, t in ((44, 3.5), (52, 2.2)):
        m.torus((0, 0, 0), r, t, "Metal", 64, 8)
    m.box((78, 62, -90), (34, 50, 74), "Paint", 5, (.7, .75)); m.box((78, 78, -54), (24, 4, 2), "EmWarm"); m.box((78, 92, -92), (44, 5, 24), "Dark", 2)
    for x, h in ((70, 60), (80, 84), (88, 48)):
        m.cyl((x, 85, -96), (x, 85 + h, -100), 1.6, .4, "Metal", 8)
    m.sphere((80, 170, -100), 2, "EmRed", 10, 6)
    return m.finish("Korrin_Carrier", 45, 14)


def Lattice_Citadel():
    """460 m power platform: ring hull, radial trusses, reactor and control towers."""
    m = Model(); rnd = random.Random(3)
    m.lathe([(200, 8), (228, 4), (230, -8), (206, -18), (180, -14), (176, 4)], "Paint", n=72, caps=False)
    m.rings([[(math.cos(TAU * i / 72) * r, h, math.sin(TAU * i / 72) * r) for i in range(72)] for r, h in ((176, 4), (200, 8))], "Paint", False, False)
    m.lathe([(74, 26), (92, 16), (96, -6), (70, -30), (42, -44), (30, -44)], "Paint", n=56, caps=False)
    m.lathe([(74, 26), (.1, 30)], "Dark", n=56, caps=False)
    m.lathe([(34, -43), (.1, -40)], "EmCyan", n=48, caps=False)
    m.torus((0, -34, 0), 60, 3, "EmCyan", 64, 8); m.torus((0, -2, 0), 231, 1.3, "EmWarm", 96, 6)
    for k in range(12):
        a = TAU * k / 12; c, s = math.cos(a), math.sin(a)
        def P(r, y, t=0): return (c * r - s * t, y, s * r + c * t)
        for t in (-7, 7):
            m.beam(P(86, 12, t), P(190, 5, t), 4, "Paint2"); m.beam(P(80, -20, t), P(190, -12, t), 4, "Paint2")
            for i in range(6):
                r0, r1 = 88 + i * 17, 88 + (i + 1) * 17
                m.beam(P(r0, 11 if i % 2 else -18, t), P(r1, -17 if i % 2 else 10, t), 2, "Metal")
        m.cyl(P(214, 4), P(214, 40 + 18 * (k % 3)), 5, 3, "Paint2", 12); m.sphere(P(214, 43 + 18 * (k % 3)), 1.8, "EmRed", 10, 6)
        if k % 3 == 0:                                                         # lift thrusters
            m.lathe([(17, 0), (20, -14), (14, -36), (11, -36), (14, -14)], "Metal", P(204, -12), n=28, caps=False)
            m.lathe([(13.6, -20), (.1, -20)], "EmCyan", P(204, -12), n=28, caps=False)
    for (x, z, w, h) in ((0, 0, 34, 150), (36, 18, 20, 96), (-34, 22, 22, 112), (22, -36, 20, 84), (-28, -30, 18, 100), (52, -14, 14, 60), (-54, -6, 14, 66)):
        y0 = 24
        m.box((x, y0 + h * .3, z), (w, h * .6, w), "Paint", 2, (.86, .86)); m.box((x, y0 + h * .78, z), (w * .7, h * .36, w * .7), "Paint2", 1.5, (.7, .7))
        m.cyl((x, y0 + h * .95, z), (x, y0 + h * 1.35, z), w * .05, .3, "Metal", 8); m.sphere((x, y0 + h * 1.36, z), 1.5, "EmRed", 10, 6)
        for f in range(4, int(h * .58), 5):
            for q in (-1, 1):
                if rnd.random() < .75: m.box((x + q * w * .485, y0 + f, z), (.5, 1.4, w * rnd.uniform(.3, .75)), "EmWarm")
                if rnd.random() < .75: m.box((x, y0 + f, z + q * w * .485), (w * rnd.uniform(.3, .75), 1.4, .5), "EmWarm")
    for _ in range(150):
        a, r = rnd.uniform(0, TAU), rnd.uniform(184, 204)
        s = rnd.uniform(3, 9); m.box((math.cos(a) * r, 8 + s * .3, math.sin(a) * r), (s, s * .8, s * 1.3), rnd.choice(["Paint", "Paint2", "Dark", "Metal"]), .4)
    for k in range(110):                                                       # jagged deck slabs breaking up the rim
        a = TAU * k / 110 + rnd.uniform(-.02, .02); r = rnd.uniform(196, 236); long = rnd.uniform(24, 64); w = rnd.uniform(12, 28); y = rnd.choice([-20, -12, -8, 0, 4, 8])
        ax = abs(math.cos(a)) > abs(math.sin(a)); m.box((math.cos(a) * r, y, math.sin(a) * r), (long if ax else w, rnd.choice([4, 8]), w if ax else long), rnd.choice(["Paint", "Paint", "Paint2", "Metal"]))
        if k % 3 == 0: m.box((math.cos(a) * (r + 2), y, math.sin(a) * (r + 2)), (long * .5 if ax else w + 1, 2, w + 1 if ax else long * .5), "EmWarm")
    for k in range(9):                                                         # stepped rim towers
        a = TAU * (k + .5) / 9; x, z, h = math.cos(a) * 150, math.sin(a) * 150, rnd.uniform(40, 84)
        m.box((x, 0, z), (44, 16, 44), "Paint")
        for t in range(4): m.box((x, h * (t + .5) / 4 + 6, z), (28 - t * 7, h / 4 + 2, 28 - t * 7), "Paint" if t % 2 else "Paint2")
        m.box((x, h + 14, z), (3, 20, 3), "Metal"); m.box((x, h + 26, z), (4, 4, 4), "EmRed")
        for t in range(6): m.box((x + rnd.choice([-14, 14]), 10 + rnd.uniform(0, h * .2), z + rnd.uniform(-10, 10)), (3, 3, 5), "EmWarm")
    return m.finish("Lattice_Citadel", 40, 14)


# =============================================================================================
# Ground and sea
# =============================================================================================
def Fuel_Truck():
    m = Model()
    m.box((0, .95, -.4), (1.0, .28, 9.6), "Dark", .05)
    m.box((0, 1.95, 3.6), (2.45, 2.1, 1.9), "Paint", .22, (.92, .82), (0, -.1)); m.box((0, 1.25, 4.75), (2.4, .85, .7), "Paint", .15)
    m.box((0, 2.35, 4.45), (2.05, .85, .12), "Glass", .04)
    for s in (-1, 1):
        m.box((s * 1.2, 2.35, 3.7), (.06, .75, .95), "Glass", .02); m.box((s * .85, 1.2, 5.13), (.36, .24, .06), "EmWarm", .02)
        m.box((s * .95, 1.05, -5.22), (.3, .16, .06), "EmRed", .02); m.cyl((s * 1.05, 1.6, 2.4), (s * 1.05, 3.4, 2.4), .08, .08, "Metal", 10)
        for z in (3.9, -1.9, -3.2, -4.4):
            m.cyl((s * .85, .52, z), (s * 1.22, .52, z), .52, .52, "Rubber", 20); m.cyl((s * 1.1, .52, z), (s * 1.25, .52, z), .27, .27, "Metal", 12)
    m.fuselage([(2.0, 0, 2.15, 1.0, .85, 2.4), (1.75, 0, 2.15, 1.2, 1.02, 2.4), (-4.9, 0, 2.15, 1.2, 1.02, 2.4), (-5.15, 0, 2.15, 1.0, .85, 2.4)], "White", 28, 2)
    for z in (-3.4, -1.4, .6):
        m.cyl((0, 3.1, z), (0, 3.3, z), .3, .3, "Metal", 14)
    m.box((0, 2.15, -1.5), (2.44, .28, 6.2), "RedPaint", .05)
    return m.finish("Fuel_Truck", 1.2)


def Tree_Pine():
    m = Model(); rnd = random.Random(5)
    m.cyl((0, 0, 0), (0, 4, 0), .28, .2, "Bark", 7, False)
    for i in range(6):
        y = 2.2 + i * 1.9; r = 3.1 * (1 - i / 6.6)
        ring = lambda rr, yy, j: [(math.cos(TAU * k / 9 + i) * rr * (1 + .22 * ((k * 7 + i * 3 + j) % 3 - 1)), yy + (.25 if k % 2 else -.2) * (1 - j), math.sin(TAU * k / 9 + i) * rr * (1 + .22 * ((k * 5 + i) % 3 - 1))) for k in range(9)]
        m.rings([ring(r, y, 0), ring(.12, y + 3.1, 1)], "Leaf", True, True)
    return m.finish("Tree_Pine", 2)


def Tree_Broad():
    m = Model(); rnd = random.Random(9)
    m.cyl((0, 0, 0), (0, 4.2, 0), .3, .2, "Bark", 7, False)
    for c, r in (((0, 6.2, 0), 2.6), ((1.6, 5.4, .6), 1.8), ((-1.4, 5.6, .9), 1.9), ((.2, 5.4, -1.7), 1.9), ((.3, 7.8, .2), 1.7)):
        n0 = len(m.bm.verts); m.sphere(c, r, "Leaf", 9, 6, .85); m.bm.verts.ensure_lookup_table()
        for v in list(m.bm.verts)[n0:]:
            v.co += Vector((rnd.uniform(-.25, .25), rnd.uniform(-.25, .25), rnd.uniform(-.25, .25)))
    return m.finish("Tree_Broad", 2.5)


def Hangar():
    """62 x 70 m arched maintenance hangar, open toward +z."""
    m = Model(); n = 24
    def arch(z, r, h): return [(math.cos(math.pi * i / n) * r, max(0, math.sin(math.pi * i / n)) ** .75 * h, z) for i in range(n + 1)]
    m.rings([arch(35, 31, 19), arch(-35, 31, 19)], "Metal", False, False, False)
    m.rings([arch(-34.5, 30.4, 18.5), arch(35, 30.4, 18.5)], "Dark", False, False, False)
    m.f([m.v(p) for p in arch(-35, 31, 19)], "Concrete")
    for z in range(-35, 36, 7):
        m.rings([arch(z - .4, 31.05, 19.05), arch(z - .4, 31.6, 19.6), arch(z + .4, 31.6, 19.6), arch(z + .4, 31.05, 19.05)], "Paint", False, False, False)
    for s in (-1, 1):
        for k in range(3): m.box((s * (17 + k * 4.6), 6.5, 35.4 + k * .5), (4.6, 13, .4), "Paint2", .05)
        for z in (-22, 0, 22): m.box((s * 12, 17.0, z), (1.2, .3, 7), "EmWarm")
    m.box((0, .1, 0), (60, .2, 69), "Concrete")
    m.box((0, 20.4, 34), (1, 1, 1), "EmRed")
    return m.finish("Hangar", 14)


def Control_Tower():
    m = Model()
    m.box((0, 5, 0), (34, 10, 24), "Concrete", .3); m.box((0, 6.5, 12.1), (30, 2, .2), "Glass"); m.box((0, 3, 12.1), (30, 2, .2), "EmWarm")
    m.lathe([(5.2, 10), (4.2, 20), (3.9, 44), (5.5, 48), (8.6, 51)], "Concrete", n=20, caps=False)
    m.lathe([(8.6, 51), (8.8, 52)], "Dark", n=16, caps=False); m.lathe([(8.2, 52), (9.6, 56.5)], "Glass", n=16, caps=False)
    for i in range(16):
        a = TAU * i / 16; m.beam((math.cos(a) * 8.25, 52, math.sin(a) * 8.25), (math.cos(a) * 9.65, 56.5, math.sin(a) * 9.65), .2, "Dark")
    m.lathe([(6.5, 52.3), (6.5, 53)], "EmWarm", n=16); m.lathe([(10.2, 56.5), (10, 57.6), (4, 58.2)], "White", n=16)
    m.sphere((0, 60.4, 0), 2.6, "White", 20, 12); m.cyl((3.6, 58, 0), (3.6, 68, 0), .16, .08, "Metal", 8); m.sphere((3.6, 68.2, 0), .4, "EmRed", 8, 6)
    return m.finish("Control_Tower", 8)


def Lighthouse():
    m = Model()
    for i in range(5):
        r0, r1 = 4.4 - i * .42, 4.4 - (i + 1) * .42
        m.lathe([(r0, i * 6.5), (r1, (i + 1) * 6.5)], "White" if i % 2 == 0 else "RedPaint", n=28, caps=False)
    m.lathe([(3.4, 32.5), (3.4, 33.2)], "Dark", n=28); m.lathe([(1.9, 33.2), (1.9, 36.6)], "EmWarm", n=14); m.lathe([(2.6, 36.6), (.1, 39)], "RedPaint", n=20)
    m.box((9, 2.6, 0), (9, 5.2, 7), "White", .1); m.box((9, 6, 0), (9.6, 1.8, 7.6), "RedPaint", 0, (1, .1))
    return m.finish("Lighthouse", 5)


def Container_Ship():
    """235 m container vessel."""
    m = Model(); rnd = random.Random(2)
    def hull(y, k): return [(x * k, y, z) for x, z in ((0, 118), (7, 104), (14, 84), (16, 60), (16, -100), (13, -117), (-13, -117), (-16, -100), (-16, 60), (-14, 84), (-7, 104))]
    m.rings([hull(-3, .82), hull(3, .97)], "RedPaint", True, False); m.rings([hull(3, .97), hull(15, 1)], "Paint", False, True)
    for zi in range(11):
        z = 78 - zi * 14.2
        if -84 < z < -56: continue
        for xi in range(11):
            if abs(xi - 5) > (3 if z > 70 else 5): continue
            for y in range(rnd.randint(3, 6)):
                m.box(((xi - 5) * 2.6, 16.4 + y * 2.65, z), (2.44, 2.55, 12.2), rnd.choice(["RedPaint", "Blue", "Yellow", "White", "Paint2", "Paint"]))
    m.box((0, 30, -72), (30, 30, 13), "White", .4); m.box((0, 46.5, -71), (34, 3.4, 9), "White", .3); m.box((0, 46.8, -66.4), (32, 1.5, .2), "EmWarm")
    for y in range(20, 44, 4): m.box((0, y, -65.4), (24, .9, .2), "EmWarm")
    m.box((0, 40, -96), (9, 24, 9), "Blue", .5); m.cyl((0, 48, -72), (0, 62, -72), .5, .2, "Metal", 8); m.sphere((0, 62.3, -72), .6, "EmRed", 8, 6)
    return m.finish("Container_Ship", 14, 12)


def Harbor_Crane():
    """Ship-to-shore gantry crane, 75 m boom height."""
    m = Model()
    for x in (-9, 9):
        for z in (-14, 14): m.box((x, 22, z), (1.7, 44, 1.7), "Blue", .1); m.box((x, 1, z), (2.4, 2, 6), "Dark", .2)
        m.box((x, 44, 0), (1.8, 2.4, 32), "Blue", .1); m.beam((x, 14, -14), (x, 43, 14), 1.1, "Blue"); m.box((x, 14, 0), (1.4, 1.8, 28), "Blue", .1)
    for z in (-14, 14): m.box((0, 44, z), (18, 2.2, 1.6), "Blue", .1); m.box((0, 14, z), (18, 1.8, 1.4), "Blue", .1)
    for x in (-3.4, 3.4): m.box((x, 47, 18), (1.3, 2.6, 104), "Blue", .1)
    for z in range(-32, 70, 8): m.box((0, 47, z), (6, .7, .7), "Blue")
    for x in (-3.4, 3.4): m.beam((x, 48, 10), (0, 74, 8), 1.0, "Blue"); m.beam((x, 48, -14), (0, 74, 8), 1.0, "Blue"); m.beam((0, 74, 8), (x, 48, 64), .4, "Metal"); m.beam((0, 74, 8), (x, 48, 38), .4, "Metal")
    m.box((0, 51, -22), (8, 6, 14), "White", .3); m.box((0, 44.6, 34), (3, 2.6, 3), "White", .2); m.box((0, 44.4, 35.6), (2.4, 1, .1), "EmWarm")
    for x in (-1, 1): m.cyl((x, 46, 34), (x, 24, 34), .07, .07, "Dark", 5)
    m.box((0, 23, 34), (2.6, .8, 12), "Yellow", .1); m.sphere((0, 74.8, 8), .6, "EmRed", 8, 6)
    return m.finish("Harbor_Crane", 8, 12)


def Tower_Crane():
    m = Model()
    for y in range(0, 90, 5):
        for x, z in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
            m.beam((x, y, z), (x, y + 5, z), .14, "Yellow"); m.beam((x, y, z), (-z, y + 5, x), .08, "Yellow")
    m.box((0, 91, 0), (2.6, 2, 2.6), "Yellow", .1); m.box((1.8, 90.6, 1), (1.4, 2, 1.8), "Glass", .1); m.beam((0, 92, 0), (0, 101, 0), .5, "Yellow")
    for z0, z1 in ((0, 58), (0, -18)):
        d = 1 if z1 > 0 else -1
        for x in (-.7, .7): m.beam((x, 92, z0), (x, 92, z1), .14, "Yellow")
        m.beam((0, 93.4, z0), (0, 93.4 if d < 0 else 92.6, z1), .14, "Yellow")
        for q in range(0, abs(z1), 3): m.beam((.7, 92, q * d), (0, 93.4, (q + 1.5) * d), .07, "Yellow"); m.beam((-.7, 92, (q + 3) * d), (0, 93.4, (q + 1.5) * d), .07, "Yellow")
    m.box((0, 90.6, -16), (2.4, 3, 3.4), "Concrete", .1); m.beam((0, 101, 0), (0, 93, 44), .09, "Metal"); m.beam((0, 101, 0), (0, 93, -16), .09, "Metal")
    m.cyl((0, 92, 38), (0, 56, 38), .05, .05, "Dark", 5); m.sphere((0, 101.4, 0), .5, "EmRed", 8, 6); m.sphere((0, 93.2, 58), .4, "EmRed", 8, 6)
    return m.finish("Tower_Crane", 3, 10)


def Stadium():
    """240 x 195 m bowl stadium."""
    m = Model(); n = 72
    def el(a, b, y, wave=0): return [(math.cos(TAU * i / n) * a, y + wave * math.cos(2 * TAU * i / n), math.sin(TAU * i / n) * b) for i in range(n)]
    m.rings([el(62, 44, 2), el(84, 64, 14)], "Blue", False, False); m.rings([el(84, 64, 14), el(85, 65, 18)], "Concrete", False, False)
    m.rings([el(85, 65, 18), el(108, 87, 38, 4)], "White", False, False); m.rings([el(108, 87, 38, 4), el(118, 96, 36, 4), el(112, 90, 0)], "Concrete", False, False)
    m.rings([el(120, 98, 44, 5), el(84, 64, 47, 5), el(84, 64, 46, 5), el(120, 98, 42.5, 5), el(120, 98, 44, 5)], "White", False, False)
    m.rings([el(83.6, 63.6, 45.8, 5), el(83.6, 63.6, 44.8, 5)], "EmWhite", False, False)
    for i in range(0, n, 3):
        a = TAU * i / n; w = 5 * math.cos(2 * a); m.beam((math.cos(a) * 112, 0, math.sin(a) * 90), (math.cos(a) * 119, 43 + w, math.sin(a) * 97), 1.1, "Metal")
    m.f([m.v(p) for p in el(62, 44, 1.8)], "Concrete"); m.box((0, 2, 0), (105, .3, 68), "Grass")
    for s in ((0, 0, .5, 68), (52, 0, .5, 68), (-52, 0, .5, 68), (0, 33.7, 105, .5), (0, -33.7, 105, .5)): m.box((s[0], 2.2, s[1]), (s[2], .1, s[3]), "White")
    return m.finish("Stadium", 25, 14)


def Bay_Bridge():
    """1,200 m suspension bridge, deck at 45 m, towers 165 m."""
    m = Model()
    m.box((0, 44, 0), (28, 1.4, 1200), "Dark", 0); m.box((0, 41.4, 0), (25, 3.8, 1200), "Metal", 0, (1, 1))
    for x in (-13.4, 13.4): m.box((x, 45.4, 0), (.5, 1.3, 1200), "Metal")
    for x in (-7, -3.5, 3.5, 7):
        for z in range(-590, 600, 24): m.box((x, 44.78, z), (.25, .06, 9), "White")
    m.box((0, 44.8, 0), (.6, .1, 1200), "Yellow")
    for z in (-340, 340):
        for s in (-1, 1): m.box((s * 17, 80, z), (6, 172, 9), "RedPaint", .5, (.75, .75)); m.box((s * 17, -2, z), (16, 14, 24), "Concrete", 1); m.sphere((s * 17, 167.5, z), 1.1, "EmRed", 10, 6)
        for y in (62, 96, 128, 160): m.box((0, y, z), (32, 5, 5), "RedPaint", .4)
    def cable(z):
        a = abs(z)
        if a <= 340: return 50 + 114 * (z / 340) ** 2
        return 164 - 118 * ((a - 340) / 260) ** .9
    zs = list(range(-600, 601, 20))
    for s in (-1, 1):
        for a, b in zip(zs, zs[1:]): m.cyl((s * 14.5, cable(a), a), (s * 14.5, cable(b), b), .55, .55, "RedPaint", 6, False)
        for z in zs:
            if cable(z) > 48: m.cyl((s * 14.5, 45, z), (s * 14.5, cable(z), z), .12, .12, "Metal", 4, False)
        for z in range(-580, 600, 40): m.cyl((s * 12.8, 45, z), (s * 12.8, 54, z), .14, .1, "Metal", 5); m.box((s * 11.8, 54, z), (2.4, .25, .6), "EmWarm")
    for z in range(-600, -340, 65):
        for q in (z, -z): m.box((0, 18, q), (18, 44, 4), "Concrete", .4)
    return m.finish("Bay_Bridge", 18, 10)


def Truss_Bridge():
    """240 m steel arch road bridge, deck at y = 0."""
    m = Model()
    m.box((0, -.9, 0), (15, 1.4, 250), "Concrete"); m.box((0, -.1, 0), (11, .2, 250), "Dark")
    for z in range(-120, 121, 12): m.box((0, .03, z), (.25, .06, 5), "White")
    for s in (-1, 1):
        m.box((s * 7, .8, 0), (.4, 1.4, 250), "Metal"); pts = [(s * 8, 34 * (1 - (z / 118) ** 2) - 3, z) for z in range(-118, 119, 12)]
        pts2 = [(s * 8, 41 * (1 - (z / 125) ** 2) - 3 + 1, z) for z in range(-118, 119, 12)]
        for a, b in zip(pts, pts[1:]): m.beam(a, b, 1.3, "RedPaint")
        for a, b in zip(pts2, pts2[1:]): m.beam(a, b, 1.0, "RedPaint")
        for i, (a, b) in enumerate(zip(pts, pts2)):
            m.beam(a, b, .5, "RedPaint")
            if i + 1 < len(pts): m.beam(a, pts2[i + 1], .4, "RedPaint")
            if a[1] > 1: m.cyl((a[0], 0, a[2]), a, .16, .16, "Metal", 5)
        for z in (-100, -50, 0, 50, 100): m.cyl((s * 7.2, 0, z), (s * 7.2, 7, z), .12, .1, "Metal", 6); m.box((s * 6.6, 7, z), (1.4, .2, .5), "EmRed")
    for z in range(-70, 71, 14):
        y = 41 * (1 - (z / 125) ** 2) - 2; m.beam((-8, y, z), (8, y, z), .7, "RedPaint")
    for z in (-122, 122): m.box((0, -22, z), (20, 42, 8), "Concrete", .6)
    return m.finish("Truss_Bridge", 12, 12)


def Fuel_Station():
    m = Model()
    m.box((0, .1, 0), (44, .2, 30), "Concrete"); m.box((-13, 2.4, -7), (15, 4.6, 10), "White", .1); m.box((-13, 2.0, -1.9), (12, 2.6, .15), "EmWarm"); m.box((-13, 4.4, -1.8), (15.2, 1, .3), "RedPaint")
    m.box((9, 6, 2), (22, .9, 14), "White", .15); m.box((9, 6, 2), (22.3, .45, 14.3), "RedPaint"); m.box((9, 5.5, 2), (16, .1, 1), "EmWhite")
    for x in (2, 16):
        for z in (-2, 6): m.cyl((x, 0, z), (x, 5.6, z), .25, .25, "Metal", 10)
        m.box((x, 1, 2), (1, 1.9, .7), "RedPaint", .1); m.box((x, 1.4, 2.4), (.6, .4, .06), "EmWhite")
    m.box((24, 5, 12), (.5, 10, .5), "Metal"); m.box((24, 9.5, 12), (.6, 4, 3.4), "RedPaint", .1); m.box((24, 9.5, 12), (.7, 2.6, 2.6), "EmWarm")
    return m.finish("Fuel_Station", 4)


def Boarding_Pod():
    m = Model()
    m.lathe([(.1, 14), (3, 9), (4.2, 2), (4.2, -8), (3.2, -11)], "Paint", axis="z", n=20)
    for k in range(4):
        a = TAU * k / 4; m.beam((math.cos(a) * 4, math.sin(a) * 4, -9), (math.cos(a) * 6.8, math.sin(a) * 6.8, 7), .8, "Paint2"); m.box((math.cos(a) * 4.2, math.sin(a) * 4.2, -2), (.5, .5, 7), "EmRed")
    m.lathe([(2.6, -11.1), (.1, -11.1)], "EmWarm", axis="z", n=20, caps=False)
    return m.finish("Boarding_Pod", 4)


def Missile():
    m = Model(); m.missile((0, 0, 0), 3.6, .1); m.lathe([(.07, -1.82), (.01, -1.82)], "EmWarm", axis="z", n=10, caps=False)
    return m.finish("Missile", .5)


ALL = [Freighter, Freighter_Prop, Patchwork_Fighter, Squadron_Fighter, Korrin_Drone, Korrin_Helicopter, Korrin_Rotor, Korrin_Bomber, Rebuilder, AA_Turret, Target_Balloon,
       Siege_Cruiser, Korrin_Carrier, Lattice_Citadel, Fuel_Truck, Tree_Pine, Tree_Broad, Hangar, Control_Tower, Lighthouse, Container_Ship, Harbor_Crane, Tower_Crane, Stadium,
       Bay_Bridge, Truss_Bridge, Fuel_Station, Boarding_Pod, Missile]


def preview(objs, path):
    sc = bpy.context.scene
    lo, hi = Vector((1e9,) * 3), Vector((-1e9,) * 3)
    for o in objs:
        for c in o.bound_box:
            for i in range(3):
                lo[i], hi[i] = min(lo[i], c[i]), max(hi[i], c[i])
    ctr, size = (lo + hi) / 2, (hi - lo).length
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam")); sc.collection.objects.link(cam)
    cam.data.clip_end = 1e5; cam.data.lens = 50
    d = Vector((-.75, -1, .5)).normalized()
    cam.location = ctr + d * size * 1.25
    cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
    sc.camera = cam
    sc.render.engine = "BLENDER_WORKBENCH"
    sh = sc.display.shading; sh.light = "STUDIO"; sh.color_type = "MATERIAL"; sh.show_cavity = True; sh.show_shadows = True
    sc.render.resolution_x, sc.render.resolution_y = 640, 400
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    pv = None
    if "--preview" in args:
        i = args.index("--preview"); pv = args[i + 1]; del args[i:i + 2]
    for fn in ALL:
        if args and fn.__name__ not in args:
            continue
        bpy.ops.wm.read_factory_settings(use_empty=True)
        CURRENT[0] = fn.__name__
        objs = fn()
        objs = objs if isinstance(objs, list) else [objs]
        for o in objs:
            o.select_set(True)
        bpy.context.view_layer.objects.active = objs[0]
        bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, fn.__name__ + ".fbx"), use_selection=True, object_types={"MESH"}, axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                                 apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL", mesh_smooth_type="OFF", colors_type="LINEAR", bake_anim=False, add_leaf_bones=False)
        print(f"MODEL {fn.__name__}: {sum(len(o.data.vertices) for o in objs)} verts, {sum(len(o.data.polygons) for o in objs)} faces")
        if pv:
            preview(objs, os.path.join(pv, fn.__name__ + ".png"))


main()
