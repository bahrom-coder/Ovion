"""
Procedural build of "Bahrom", the OVION hero, as a rigged, game-ready humanoid.

Run headless:
    blender -b --factory-startup -P ArtSource/Bahrom/build_bahrom.py -- [--preview DIR] [--no-export]

Outputs (unless --no-export):
    Assets/OVION/Resources/OVION/Characters/Bahrom/Bahrom.fbx              skinned mesh + Unity-humanoid skeleton
    Assets/OVION/Resources/OVION/Characters/Bahrom/Textures/*.png          PBR textures (URP Lit layout)
    Assets/OVION/Resources/OVION/Characters/Bahrom/Bahrom_materials.json   material manifest read by the Unity importer
    ArtSource/Bahrom/Bahrom.blend                                 editable source scene

Conventions: metres, Blender Z-up, character faces -Y, his left side is +X, A-pose.
Everything is built in world space so every object has an identity transform.
"""
import bpy, bmesh, math, random, os, sys, json
# Distro builds of Blender use the system Python, which may lack numpy:
#   python3 -m pip install --target ~/.cache/ovion-blender-pylib numpy
sys.path.append(os.path.expanduser("~/.cache/ovion-blender-pylib"))
import numpy as np
from mathutils import Vector as V, Matrix, Quaternion
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.abspath(os.path.join(HERE, "..", ".."))
OUT = os.path.join(PROJECT, "Assets", "OVION", "Resources", "OVION", "Characters", "Bahrom")
TEX = os.path.join(OUT, "Textures")
argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
PREVIEW = argv[argv.index("--preview") + 1] if "--preview" in argv else None
EXPORT = "--no-export" not in argv
os.makedirs(TEX, exist_ok=True)

random.seed(11)
bpy.ops.wm.read_factory_settings(use_empty=True)
scn = bpy.context.scene


# ============================================================================ helpers
def lerp(a, b, t): return a + (b - a) * t
def clamp01(x): return min(max(x, 0.0), 1.0)
def smooth(e0, e1, x):
    t = clamp01((x - e0) / (e1 - e0)); return t * t * (3 - 2 * t)
def srgb2lin(c): return tuple((x / 12.92) if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c)
def mirror(p): return V((-p[0], p[1], p[2]))
def link(ob): scn.collection.objects.link(ob); return ob


class Part:
    """One exported mesh object, accumulated in a bmesh, with a material list."""
    def __init__(self, name, mats):
        self.name, self.mats, self.bm = name, mats, bmesh.new()

    def mi(self, mat): return self.mats.index(mat)

    def add_mesh(self, me, mat):
        n = len(self.bm.faces)
        self.bm.from_mesh(me)
        self.bm.faces.ensure_lookup_table()
        for f in self.bm.faces[n:]: f.material_index = self.mi(mat)

    def add_bm(self, tmp, mat):
        me = bpy.data.meshes.new("tmp"); tmp.to_mesh(me); tmp.free()
        self.add_mesh(me, mat); bpy.data.meshes.remove(me)

    def bvh(self): return BVHTree.FromBMesh(self.bm)


def evaluated_mesh(ob):
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(dg))
    data = ob.data
    bpy.data.objects.remove(ob)
    if isinstance(data, bpy.types.Mesh): bpy.data.meshes.remove(data)
    elif isinstance(data, bpy.types.Curve): bpy.data.curves.remove(data)
    return me


def skin(nodes, edges, radii, sub=2, smoothing=0.0):
    """Skin-modifier tube network -> clean quad mesh (body parts, sleeves, boots)."""
    me = bpy.data.meshes.new("sk"); me.from_pydata([V(n) for n in nodes], edges, [])
    ob = link(bpy.data.objects.new("sk", me))
    m = ob.modifiers.new("Skin", "SKIN"); m.branch_smoothing = smoothing; m.use_smooth_shade = True
    sv = me.skin_vertices[0].data
    for i, r in enumerate(radii): sv[i].radius = (r, r) if isinstance(r, (int, float)) else r
    sv[0].use_root = True
    if sub: s = ob.modifiers.new("Sub", "SUBSURF"); s.levels = sub; s.render_levels = sub
    return evaluated_mesh(ob)


def recalc(bm): bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])


def frame(tan, nrm):
    tan = tan.normalized(); nn = (nrm - tan * nrm.dot(tan)).normalized(); side = tan.cross(nn).normalized()
    return tan, nn, side


def sweep(pts, nrms, w, t, closed=False, taper=None, lift=0.0):
    """Rectangular strap swept along pts, lying on the surface given by nrms (width w, thickness t)."""
    bm = bmesh.new(); n = len(pts); rings = []
    for i in range(n):
        if closed: tan = pts[(i + 1) % n] - pts[i - 1]
        else: tan = pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]
        _, nn, side = frame(tan, nrms[i])
        s = taper(i / max(n - 1, 1)) if taper else 1.0
        hw = w * 0.5 * s; th = t * max(s, 0.35)
        base = pts[i] + nn * lift
        ring = [base + side * hw, base + side * hw + nn * th, base - side * hw + nn * th, base - side * hw]
        rings.append([bm.verts.new(p) for p in ring])
    for i in range(n if closed else n - 1):
        a, b = rings[i], rings[(i + 1) % n]
        for k in range(4): bm.faces.new((a[k], b[k], b[(k + 1) % 4], a[(k + 1) % 4]))
    if not closed: bm.faces.new(rings[0][::-1]); bm.faces.new(rings[-1])
    recalc(bm); return bm


def tube(pts, radius, seg=8, closed=False, taper=None, up=V((0, 0, 1))):
    bm = bmesh.new(); n = len(pts); rings = []
    for i in range(n):
        tan = (pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]) if not closed else (pts[(i + 1) % n] - pts[i - 1])
        ref = up if abs(tan.normalized().dot(up)) < 0.95 else V((1, 0, 0))
        _, nn, side = frame(tan, ref)
        r = radius * (taper(i / max(n - 1, 1)) if taper else 1.0)
        rings.append([bm.verts.new(pts[i] + (nn * math.cos(a) + side * math.sin(a)) * r)
                      for a in [2 * math.pi * k / seg for k in range(seg)]])
    for i in range(n if closed else n - 1):
        a, b = rings[i], rings[(i + 1) % n]
        for k in range(seg): bm.faces.new((a[k], a[(k + 1) % seg], b[(k + 1) % seg], b[k]))
    if not closed:
        bm.faces.new(rings[0][::-1]); bm.faces.new(rings[-1])
    recalc(bm); return bm


def ellipsoid(center, radii, seg=16, rings=10, rot=None):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=rings, radius=1.0)
    m = Matrix.Diagonal((radii[0], radii[1], radii[2], 1.0))
    if rot is not None: m = rot.to_matrix().to_4x4() @ m
    bmesh.ops.transform(bm, matrix=Matrix.Translation(V(center)) @ m, verts=bm.verts)
    return bm


def box(center, size, rot=None, bevel=0.0):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1.0)
    m = Matrix.Diagonal((size[0], size[1], size[2], 1.0))
    if rot is not None: m = rot.to_matrix().to_4x4() @ m
    bmesh.ops.transform(bm, matrix=Matrix.Translation(V(center)) @ m, verts=bm.verts)
    if bevel > 0: bmesh.ops.bevel(bm, geom=bm.edges[:], offset=bevel, segments=2, affect='EDGES', profile=0.5)
    return bm


def octa(center, up, side, h, w, d):
    """Elongated crystal (bipyramid with a hexagonal girdle)."""
    up = up.normalized(); side = (side - up * side.dot(up)).normalized(); fwd = up.cross(side)
    c = V(center); bm = bmesh.new()
    top = bm.verts.new(c + up * h * 0.62); bot = bm.verts.new(c - up * h * 0.38)
    ring = [bm.verts.new(c + side * math.cos(a) * w * 0.5 + fwd * math.sin(a) * d * 0.5)
            for a in [2 * math.pi * k / 6 for k in range(6)]]
    for k in range(6):
        bm.faces.new((ring[k], ring[(k + 1) % 6], top)); bm.faces.new((ring[(k + 1) % 6], ring[k], bot))
    recalc(bm); return bm


def cast(bvhs, origin, d):
    best = None
    for t in bvhs:
        loc, n, _, dist = t.ray_cast(V(origin), V(d))
        if loc is not None and (best is None or dist < best[2]):
            if n.dot(V(d)) > 0: n = -n
            best = (loc, n, dist)
    return best


def ring_cast(bvhs, phi, z, start=0.42):
    """Outermost surface point at height z, angle phi (0 = front/-Y, 90deg = his left/+X).
    Rays start just outside the torso so arms and hands are never hit."""
    o = V((math.sin(phi), -math.cos(phi), 0)) * start + V((0, 0, z))
    return cast(bvhs, o, V((-math.sin(phi), math.cos(phi), 0)))


def front_cast(bvhs, x, z, sign=-1):
    """sign -1: from the front, +1: from the back."""
    return cast(bvhs, (x, sign * 1.5, z), (0, -sign, 0))


def catmull(P, t):
    n = len(P); i = min(int(t), n - 2); u = t - i
    p0 = P[i - 1] if i > 0 else P[0] * 2 - P[1]
    p1, p2 = P[i], P[i + 1]
    p3 = P[i + 2] if i + 2 < n else P[-1] * 2 - P[-2]
    return 0.5 * ((2 * p1) + (-p0 + p2) * u + (2 * p0 - 5 * p1 + 4 * p2 - p3) * u * u + (-p0 + 3 * p1 - 3 * p2 + p3) * u ** 3)


def shell_grid(P, thick, outward, uv=None, rim_inner=True):
    """Two-sided cloth panel from a point grid P[r][c]. Returns bmesh with face layers:
    material_index 0 = outer, 1 = inner, 2 = rim."""
    R, C = len(P), len(P[0]); bm = bmesh.new(); uvl = bm.loops.layers.uv.new("UVMap")
    N = [[None] * C for _ in range(R)]
    for r in range(R):
        for c in range(C):
            du = P[r][min(c + 1, C - 1)] - P[r][max(c - 1, 0)]
            dv = P[min(r + 1, R - 1)][c] - P[max(r - 1, 0)][c]
            n = du.cross(dv).normalized()
            if n.dot(outward(P[r][c])) < 0: n = -n
            N[r][c] = n
    O = [[bm.verts.new(P[r][c]) for c in range(C)] for r in range(R)]
    I = [[bm.verts.new(P[r][c] - N[r][c] * thick) for c in range(C)] for r in range(R)]

    def face(vs, mat, uvs):
        f = bm.faces.new(vs); f.material_index = mat
        for l, q in zip(f.loops, uvs): l[uvl].uv = q
        return f

    def UV(r, c): return uv(r, c) if uv else (c / (C - 1), 1 - r / (R - 1))
    for r in range(R - 1):
        for c in range(C - 1):
            q = [(r, c), (r, c + 1), (r + 1, c + 1), (r + 1, c)]
            f = face([O[a][b] for a, b in q], 0, [UV(a, b) for a, b in q])
            if f.normal.dot(N[r][c]) < 0: f.normal_flip()
            g = face([I[a][b] for a, b in q[::-1]], 1, [UV(a, b) for a, b in q[::-1]])
            if g.normal.dot(N[r][c]) > 0: g.normal_flip()
    edges = [[(0, c) for c in range(C)], [(R - 1, c) for c in range(C)],
             [(r, 0) for r in range(R)], [(r, C - 1) for r in range(R)]]
    for e in edges:
        for (a, b), (a2, b2) in zip(e[:-1], e[1:]):
            face([O[a][b], O[a2][b2], I[a2][b2], I[a][b]], 2, [UV(a, b), UV(a2, b2), UV(a2, b2), UV(a, b)])
    recalc(bm); return bm


# ============================================================================ proportions (1.78 m athletic anime hero silhouette)
PELVIS, WAIST, CHEST, UPCHEST = V((0, 0, 0.97)), V((0, 0, 1.11)), V((0, 0, 1.26)), V((0, 0, 1.38))
NECK0, NECK1 = V((0, 0.005, 1.460)), V((0, 0.011, 1.542))
SH, ELB, WRI = V((0.188, 0.0, 1.416)), V((0.372, 0.016, 1.225)), V((0.538, 0.0, 1.055))
HAND_DIR = V((0.69, 0, -0.72)).normalized()
PALM_IN = V((-0.72, 0, -0.69)).normalized()          # palm faces the thigh
HIP, THIGH, KNEE = V((0.088, 0, 0.925)), V((0.098, -0.004, 0.72)), V((0.108, -0.014, 0.51))
CALF, ANKLE = V((0.118, 0.015, 0.31)), V((0.126, 0.012, 0.092))
BALL, TOE = V((0.130, -0.074, 0.020)), V((0.132, -0.162, 0.018))
HEAD_C, HEAD_R = V((0, -0.005, 1.635)), V((0.091, 0.098, 0.112))


# ============================================================================ materials manifest
MATS = {}
def mat(name, base=(1, 1, 1), metallic=0.0, smooth=0.4, baseMap="", normalMap="", normalScale=1.0,
        msMap="", emissionMap="", emission=(0, 0, 0), emissionIntensity=0.0, tile=0.0):
    MATS[name] = dict(name=name, baseColor=list(base), metallic=metallic, smoothness=smooth, baseMap=baseMap,
                      normalMap=normalMap, normalScale=normalScale, metallicMap=msMap, emissionMap=emissionMap,
                      emissionColor=list(emission), emissionIntensity=emissionIntensity, tile=tile)
    return name

GLOW = (0.30, 0.72, 0.96)
M_SKIN = mat("M_Skin", (0.98, 0.86, 0.79), baseMap="Face_Base", smooth=0.26)
M_EYE = mat("M_Eye", baseMap="Eye_Base", emissionMap="Eye_Emission", emission=(0.40, 0.72, 0.96), emissionIntensity=0.34, smooth=0.88)
M_LINE = mat("M_FaceLine", (0.11, 0.08, 0.10), smooth=0.22)
M_LIPS = mat("M_Lips", (0.72, 0.43, 0.42), smooth=0.32)
M_HAIR = mat("M_Hair", (0.09, 0.095, 0.13), smooth=0.52)
M_HAIRHI = mat("M_HairHighlight", (0.14, 0.23, 0.42), smooth=0.58)
M_NAVY = mat("M_JacketNavy", (0.17, 0.26, 0.46), smooth=0.30, baseMap="Weave_Base", normalMap="Weave_Normal", msMap="Weave_MS", tile=0.15)
M_SCARF = mat("M_Scarf", (0.52, 0.18, 0.21), smooth=0.28, baseMap="Weave_Base", normalMap="Weave_Normal", msMap="Weave_MS", tile=0.13)
M_BLACK = mat("M_TrousersBlack", (0.14, 0.15, 0.19), smooth=0.28, baseMap="Weave_Base", normalMap="Weave_Normal", msMap="Weave_MS", tile=0.15)
M_WHITE = mat("M_WhiteCloth", (0.90, 0.87, 0.81), smooth=0.26, baseMap="Weave_Base", normalMap="Weave_Normal", msMap="Weave_MS", tile=0.15)
M_LEATHER = mat("M_Leather", (0.24, 0.17, 0.13), smooth=0.48, baseMap="Leather_Base", normalMap="Leather_Normal", msMap="Leather_MS", tile=0.13, normalScale=0.55)
M_BROWN = mat("M_LeatherBrown", (0.40, 0.24, 0.15), smooth=0.48, baseMap="Leather_Base", normalMap="Leather_Normal", msMap="Leather_MS", tile=0.13, normalScale=0.55)
M_SILVER = mat("M_Silver", (0.84, 0.87, 0.92), metallic=0.96, smooth=0.82, baseMap="Metal_Base", normalMap="Metal_Normal", normalScale=0.45, msMap="Metal_MS", tile=0.18)
M_GOLD = mat("M_Gold", (0.84, 0.68, 0.38), metallic=0.92, smooth=0.80, baseMap="Metal_Base", normalMap="Metal_Normal", normalScale=0.40, msMap="Metal_MS", tile=0.18)
M_DARKMETAL = mat("M_DarkMetal", (0.31, 0.35, 0.43), metallic=0.88, smooth=0.78, baseMap="Metal_Base", normalMap="Metal_Normal", normalScale=0.40, msMap="Metal_MS", tile=0.18)
M_GLOW = mat("M_Glow", (0.34, 0.78, 1.0), smooth=0.65, emission=GLOW, emissionIntensity=3.0)
M_CRYSTAL = mat("M_Crystal", (0.28, 0.68, 1.0), smooth=0.95, emission=(0.35, 0.78, 1.0), emissionIntensity=2.1)
M_CLOAK = mat("M_Cloak", (1, 1, 1), smooth=0.26, baseMap="Cloak_Base", normalMap="Weave_Normal", normalScale=0.55,
              emissionMap="Cloak_Emission", emission=(0.42, 0.74, 0.96), emissionIntensity=1.05)
M_LINING = mat("M_CloakLining", (0.38, 0.13, 0.17), smooth=0.28, baseMap="Weave_Base", normalMap="Weave_Normal", msMap="Weave_MS", tile=0.15)
M_BOOT = mat("M_Boots", (0.32, 0.19, 0.12), smooth=0.50, baseMap="Leather_Base", normalMap="Leather_Normal", msMap="Leather_MS", tile=0.13, normalScale=0.55)


# ============================================================================ textures
TN = 1024
def fnoise(n, size, seed, aniso=(1, 1)):
    r = np.random.default_rng(seed); w = r.standard_normal((n, n))
    fy = np.fft.fftfreq(n)[:, None]; fx = np.fft.fftfreq(n)[None, :]
    g = np.exp(-2 * (np.pi * size) ** 2 * ((fx * aniso[0]) ** 2 + (fy * aniso[1]) ** 2))
    o = np.real(np.fft.ifft2(np.fft.fft2(w) * g)); o -= o.min(); o /= o.max(); return o


def normal_map(h, s):
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 0.5 * s
    dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 0.5 * s
    n = np.stack([-dx, -dy, np.ones_like(h)], -1); n /= np.linalg.norm(n, axis=-1, keepdims=True)
    return n * 0.5 + 0.5


def save_png(name, arr, alpha=None):
    h, w = arr.shape[:2]
    if arr.ndim == 2: arr = np.stack([arr] * 3, -1)
    a = np.ones((h, w, 1)) if alpha is None else alpha[..., None]
    arr = np.concatenate([arr, a], -1)
    img = bpy.data.images.new(name, w, h, alpha=alpha is not None)
    img.pixels.foreach_set(np.clip(arr, 0, 1).astype(np.float32).ravel())
    path = os.path.join(TEX, name + ".png"); img.filepath_raw = path; img.file_format = "PNG"; img.save()
    bpy.data.images.remove(img)
    return path


def seg_mask(n, segs, width, mask=None):
    """Rasterise line segments (in pixel coords, wrapping not handled) into a soft mask."""
    m = np.zeros((n, n)) if mask is None else mask
    for (x0, y0, x1, y1) in segs:
        pad = width * 2 + 2
        xa, xb = int(max(min(x0, x1) - pad, 0)), int(min(max(x0, x1) + pad, n - 1))
        ya, yb = int(max(min(y0, y1) - pad, 0)), int(min(max(y0, y1) + pad, n - 1))
        if xb <= xa or yb <= ya: continue
        yy, xx = np.mgrid[ya:yb + 1, xa:xb + 1].astype(float)
        dx, dy = x1 - x0, y1 - y0; L2 = dx * dx + dy * dy + 1e-9
        t = np.clip(((xx - x0) * dx + (yy - y0) * dy) / L2, 0, 1)
        d = np.hypot(xx - (x0 + t * dx), yy - (y0 + t * dy))
        v = np.clip(1.0 - (d - width * 0.5) / 1.2, 0, 1)
        m[ya:yb + 1, xa:xb + 1] = np.maximum(m[ya:yb + 1, xa:xb + 1], v)
    return m


def glyph_segs(cx, cy, s, rnd):
    pts = [(cx + (i - 1) * s * 0.4, cy + (j - 1) * s * 0.5) for j in range(3) for i in range(3)]
    segs = [(pts[1][0], pts[1][1], pts[7][0], pts[7][1])]  # spine
    for _ in range(rnd.randint(2, 3)):
        a, b = rnd.sample(range(9), 2); segs.append((pts[a][0], pts[a][1], pts[b][0], pts[b][1]))
    return segs


def build_textures():
    n = TN; yy, xx = np.mgrid[0:n, 0:n] / n
    # ---- woven cloth
    f = 96
    warp = np.abs(np.sin(np.pi * xx * f)) ** 0.6; weft = np.abs(np.sin(np.pi * yy * f)) ** 0.6
    checker = ((np.floor(xx * f) + np.floor(yy * f)) % 2).astype(bool)
    weave = np.where(checker, warp * (0.6 + 0.4 * weft), weft * (0.6 + 0.4 * warp))
    macro = fnoise(n, 40, 2); fine = fnoise(n, 1.5, 3)
    h = 0.65 * weave + 0.2 * fine + 0.15 * macro
    save_png("Weave_Base", 0.8 + 0.22 * (h - 0.5) + 0.12 * (macro - 0.5))
    save_png("Weave_Normal", normal_map(h, 6.0))
    save_png("Weave_MS", np.zeros((n, n)), alpha=np.clip(0.55 + 0.35 * (weave - 0.5) + 0.2 * (fine - 0.5), 0, 1))
    # ---- leather
    grain = fnoise(n, 1.6, 5); cell = fnoise(n, 5, 6)
    crease = (1 - np.abs(fnoise(n, 22, 7) * 2 - 1)) ** 10
    h = 0.55 * grain + 0.35 * cell - 0.45 * crease
    hn = (h - h.min()) / (h.max() - h.min())
    save_png("Leather_Base", 0.78 + 0.35 * (hn - 0.5) - 0.15 * crease + 0.1 * (fnoise(n, 60, 8) - 0.5))
    save_png("Leather_Normal", normal_map(hn, 6.0))
    save_png("Leather_MS", np.zeros((n, n)), alpha=np.clip(0.75 - 0.35 * crease + 0.2 * (grain - 0.5), 0, 1))
    # ---- brushed metal with fine scratches
    brush = fnoise(n, 0.7, 9, aniso=(70, 1)); mac = fnoise(n, 50, 10)
    rnd = random.Random(4); segs = []
    for _ in range(140):
        x0, y0 = rnd.uniform(0, n), rnd.uniform(0, n); a = rnd.uniform(0, math.pi); L = rnd.uniform(20, 120)
        segs.append((x0, y0, x0 + math.cos(a) * L, y0 + math.sin(a) * L))
    scr = seg_mask(n, segs, 0.6) * 0.5
    save_png("Metal_Base", 0.9 + 0.1 * (brush - 0.5) + 0.06 * (mac - 0.5) - 0.06 * scr)
    save_png("Metal_Normal", normal_map(brush * 0.6 + scr * 0.4, 3.0))
    save_png("Metal_MS", np.ones((n, n)), alpha=np.clip(0.95 - 0.25 * scr - 0.12 * mac, 0, 1))
    # ---- natural face shading map (soft cheek warmth, subtle eye-socket/nose-side & jaw shadows)
    fy, fx = np.mgrid[0:512, 0:512] / 512.0
    fb = np.ones((512, 512, 3)) * np.array([0.992, 0.980, 0.970])
    blush_l = np.exp(-(((fx - 0.31) / 0.12) ** 2 + ((fy - 0.42) / 0.08) ** 2))
    blush_r = np.exp(-(((fx - 0.69) / 0.12) ** 2 + ((fy - 0.42) / 0.08) ** 2))
    nose_warm = np.exp(-(((fx - 0.50) / 0.042) ** 2 + ((fy - 0.43) / 0.085) ** 2)) * 0.40
    eye_ao = (np.exp(-(((fx - 0.34) / 0.09) ** 2 + ((fy - 0.54) / 0.05) ** 2)) +
              np.exp(-(((fx - 0.66) / 0.09) ** 2 + ((fy - 0.54) / 0.05) ** 2))) * 0.11
    lip_ao = np.exp(-(((fx - 0.50) / 0.08) ** 2 + ((fy - 0.24) / 0.03) ** 2)) * 0.10
    blush_mask = np.clip(blush_l + blush_r + nose_warm, 0, 1) * 0.42
    fb = fb * (1 - blush_mask[..., None]) + np.array([0.98, 0.77, 0.72]) * blush_mask[..., None]
    jaw_ao = np.exp(-(((fx - 0.50) / 0.28) ** 2 + ((fy - 0.16) / 0.08) ** 2)) * 0.14
    fb *= (1 - np.clip(jaw_ao + eye_ao + lip_ao, 0, 0.4)[..., None] * np.array([0.16, 0.42, 0.48]))
    save_png("Face_Base", np.clip(fb, 0, 1))
    # ---- cloak: washed indigo wool twill, warm antique gold border trim & celestial compass star
    U, Vv = xx, 1 - yy
    base = np.zeros((n, n, 3)); twill = 0.94 + 0.04 * (np.sin((xx + yy) * np.pi * 220) * 0.5 + 0.5) + 0.12 * (macro - 0.5)
    for k, c in enumerate(srgb2lin((0.11, 0.16, 0.32))): base[..., k] = c * twill
    base = np.clip(base ** (1 / 2.2), 0, 1)
    em = np.zeros((n, n))
    ed = np.minimum(np.minimum(U, 1 - U), 1 - Vv)
    trim = ((ed > 0.005) & (ed < 0.015)).astype(float)
    trim2 = ((ed > 0.022) & (ed < 0.028)).astype(float)
    cx, cy = 0.5 * n, (1 - 0.30) * n
    rr = np.hypot(xx * n - cx, yy * n - cy)
    ring = np.clip(1 - np.abs(rr - 0.088 * n) / 2.2, 0, 1) + np.clip(1 - np.abs(rr - 0.104 * n) / 1.5, 0, 1)
    ang = np.arctan2(yy * n - cy, xx * n - cx)
    star_r = 0.135 * n * (np.abs(np.cos(2 * ang)) ** 7) + 0.024 * n
    star = np.clip(1 - np.abs(rr - star_r) / 2.0, 0, 1) * (rr < 0.155 * n)
    hem_dots = np.zeros((n, n))
    for i in range(1, 12):
        hx = i / 12.0 * n; hy = 0.044 * n
        dr = np.abs(xx * n - hx) + np.abs(yy * n - hy)
        hem_dots = np.maximum(hem_dots, np.clip(1 - np.abs(dr - 0.009 * n) / 1.6, 0, 1))
    em = np.clip(ring + star + hem_dots * 0.85, 0, 1) * (1 - trim)
    gold = np.array([0.84, 0.70, 0.42]); blue = np.array([0.38, 0.72, 1.0])
    base = base * (1 - trim[..., None]) + gold * trim[..., None]
    base = base * (1 - trim2[..., None] * 0.75) + blue * 0.7 * trim2[..., None] * 0.75
    base = base * (1 - em[..., None]) + blue * em[..., None]
    save_png("Cloak_Base", base)
    save_png("Cloak_Emission", np.stack([em * 0.35, em * 0.72, em * 1.0], -1) + np.stack([trim2 * 0.14, trim2 * 0.30, trim2 * 0.55], -1))
    # ---- anime eye (rich multi-toned sapphire + lower golden-aqua reflection + crisp lid shadow)
    eb = np.zeros((512, 512, 3)); ee = np.zeros((512, 512, 3))
    ey, ex = np.mgrid[0:512, 0:512] / 512.0
    wx, wy = ex * EYE_W, ey * EYE_VSPAN - EYE_V0
    sclera = np.array([0.97, 0.975, 1.0]) * (0.82 + 0.18 * np.clip((EYE_TOPMEAN - wy) / 0.011, 0, 1))[..., None]
    eb[:] = sclera
    icx, icy, ir = EYE_W * 0.52, 0.0045, 0.0116
    d = np.hypot(wx - icx, (wy - icy) * 0.90); a = np.arctan2(wy - icy, wx - icx)
    t = np.clip(d / ir, 0, 1)
    vert = np.clip((wy - (icy - ir)) / (2 * ir), 0, 1)
    deep = np.array([0.04, 0.08, 0.28]); mid = np.array([0.16, 0.46, 0.96]); light = np.array([0.56, 0.92, 1.0])
    iris = deep[None, None] * (vert[..., None] ** 0.82) + (mid * (1 - vert[..., None]) + light * (1 - vert[..., None]) ** 2 * 0.78)
    streak = 0.86 + 0.14 * np.sin(a * 42)
    iris = iris * streak[..., None] * (0.76 + 0.34 * t[..., None])
    limbal = np.clip((t - 0.86) / 0.14, 0, 1)
    iris = iris * (1 - 0.82 * limbal[..., None])
    pupil = np.clip(1 - (np.hypot(wx - icx, (wy - icy) * 0.85) - 0.0040) / 0.0006, 0, 1)
    iris = iris * (1 - pupil[..., None]) + np.array([0.01, 0.015, 0.05]) * pupil[..., None]
    inside = (d < ir).astype(float)
    eb = eb * (1 - inside[..., None]) + iris * inside[..., None]
    for hx, hy, hr in ((icx + 0.0049, icy + 0.0050, 0.0032), (icx - 0.0050, icy - 0.0046, 0.0016), (icx + 0.0038, icy - 0.0050, 0.0011)):
        hl = np.clip(1 - (np.hypot(wx - hx, wy - hy) - hr) / 0.0004, 0, 1)
        eb = eb * (1 - hl[..., None]) + hl[..., None]
    lid = np.clip((wy - (EYE_TOPMEAN - 0.006)) / 0.006, 0, 1)
    eb = eb * (1 - 0.50 * lid[..., None])
    glow = inside * (1 - pupil) * (1 - limbal) * (0.38 + 0.62 * (1 - vert))
    ee[:] = (np.array([0.18, 0.52, 1.0]) * glow[..., None])
    save_png("Eye_Base", np.clip(eb, 0, 1)); save_png("Eye_Emission", np.clip(ee, 0, 1))


def smooth_np(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1); return t * t * (3 - 2 * t)


# eye shape constants (shared by texture + mesh)
EYE_W = 0.039; EYE_V0 = 0.013; EYE_VSPAN = 0.044; EYE_TOPMEAN = 0.0145


def eye_top(a): a = clamp01(a); return 0.0070 * a + 0.0145 * math.sin(math.pi * a ** 0.75) ** 0.7
def eye_bot(a): a = clamp01(a); return 0.0045 * a - 0.0060 * math.sin(math.pi * a) ** 1.3


# ============================================================================ body
def build_body():
    p = Part("Body", [M_SKIN])
    nodes = [PELVIS, WAIST, CHEST, UPCHEST, NECK0, NECK1]
    radii = [(0.112, 0.082), (0.095, 0.070), (0.118, 0.080), (0.130, 0.080), 0.048, 0.045]
    edges = [(0, 1), (1, 2), (2, 3), (3, 4), (4, 5)]
    for s in (1, -1):
        f = (lambda q: V(q)) if s > 0 else mirror
        b = len(nodes)
        nodes += [f(SH), f(ELB), f(WRI), f(WRI + HAND_DIR * 0.09)]
        radii += [0.042, 0.032, (0.026, 0.019), (0.022, 0.011)]
        edges += [(3, b), (b, b + 1), (b + 1, b + 2), (b + 2, b + 3)]
        b = len(nodes)
        nodes += [f(HIP), f(THIGH), f(KNEE), f(CALF), f(ANKLE), f(TOE)]
        radii += [0.070, 0.056, 0.040, 0.042, 0.030, (0.026, 0.018)]
        edges += [(0, b), (b, b + 1), (b + 1, b + 2), (b + 2, b + 3), (b + 3, b + 4), (b + 4, b + 5)]
    me = skin(nodes, edges, radii, sub=1)
    # Everything below collarbone is clothed: cull unseen body vertices cleanly.
    bm = bmesh.new(); bm.from_mesh(me)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z < 1.38], context="VERTS")
    bm.to_mesh(me); bm.free()
    p.add_mesh(me, M_SKIN)
    return p


def build_head():
    p = Part("Head", [M_SKIN])
    bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=36, v_segments=26, radius=1.0)
    uvl = bm.loops.layers.uv.new("UVMap")
    for v in bm.verts:
        x, y, z = v.co
        # Sculpted 5-point anime jawline + expressive cheekbones + graceful pointed chin
        if z < 0:
            k = (-z) ** 1.45
            jaw = smooth(-0.20, -0.95, z)
            x *= 1 - 0.34 * k - 0.08 * jaw * (1 - abs(x))
            y *= (1 - 0.14 * k) if y < 0 else (1 - 0.36 * k)
            if y < 0:
                y -= 0.056 * k * (1 - abs(x) * 0.72)
        if y < -0.50:
            y = -0.50 + (y + 0.50) * 0.52
        if y > 0:
            y *= 1.08
        if y < -0.35:
            eye_l = math.exp(-((abs(x) - 0.36) ** 2 / 0.065 + (z + 0.12) ** 2 / 0.045))
            y += 0.022 * eye_l
            nose_bridge = math.exp(-(x ** 2 / 0.012 + (z + 0.28) ** 2 / 0.07))
            nose_tip = math.exp(-(x ** 2 / 0.008 + (z + 0.41) ** 2 / 0.016))
            y -= 0.052 * nose_bridge + 0.088 * nose_tip
        v.co = V((x * HEAD_R.x, y * HEAD_R.y, z * HEAD_R.z)) + HEAD_C
    for f in bm.faces:
        for l in f.loops:
            co = l.vert.co
            if co.y < HEAD_C.y:
                u = clamp01((co.x / HEAD_R.x) * 0.5 + 0.5)
                vv = clamp01(((co.z - HEAD_C.z) / HEAD_R.z) * 0.5 + 0.5)
                l[uvl].uv = (u, vv)
            else:
                l[uvl].uv = (0.04, 0.96)
    p.add_bm(bm, M_SKIN)
    for s in (1, -1):
        ear_rot = Quaternion(V((0, 0, 1)), -s * math.radians(18)) @ Quaternion(V((1, 0, 0)), math.radians(6))
        e = ellipsoid(HEAD_C + V((s * HEAD_R.x * 0.96, 0.014, -0.014)), (0.011, 0.018, 0.028), 10, 8, rot=ear_rot)
        uv_e = e.loops.layers.uv.new("UVMap")
        for f in e.faces:
            for l in f.loops: l[uv_e].uv = (0.04, 0.96)
        p.add_bm(e, M_SKIN)
    return p


def build_face(head):
    p = Part("Face", [M_EYE, M_LINE, M_LIPS])
    hb = [head.bvh()]

    def onface(x, z, lift):
        hit = cast(hb, (x, -0.5, z), (0, 1, 0))
        return hit[0] + hit[1] * lift, hit[1]

    EZ = 1.616
    for s in (1, -1):
        x0 = 0.0145
        bm = bmesh.new(); uvl = bm.loops.layers.uv.new("UVMap")
        A, T = 14, 8; grid = []
        for i in range(A + 1):
            a = i / A; col = []
            for j in range(T + 1):
                b = lerp(eye_bot(a), eye_top(a), j / T)
                pos, _ = onface(s * (x0 + a * (EYE_W + 0.002)), EZ + b, 0.0009)
                col.append((bm.verts.new(pos), (a, (b + EYE_V0) / EYE_VSPAN)))
            grid.append(col)
        for i in range(A):
            for j in range(T):
                q = [grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1]]
                if s < 0: q = q[::-1]
                f = bm.faces.new([c[0] for c in q])
                for l, c in zip(f.loops, q): l[uvl].uv = c[1]
        for f in bm.faces:
            if f.normal.y > 0: f.normal_flip()
        p.add_bm(bm, M_EYE)
        # expressive upper lash with sharp outer wing
        pts, nrm = [], []
        for i in range(19):
            a = -0.04 + i / 18 * 1.18
            b = eye_top(min(a, 1.0)) + 0.0007 + (max(a - 1.0, 0) * 0.055)
            q, n = onface(s * (x0 + a * (EYE_W + 0.002)), EZ + b, 0.0012); pts.append(q); nrm.append(n)
        p.add_bm(sweep(pts, nrm, 0.0034, 0.0012, taper=lambda t: 0.35 + 0.9 * math.sin(math.pi * min(t * 1.1, 1)) ** 0.5), M_LINE)
        # delicate outer lower lash accent
        pts, nrm = [], []
        for i in range(8):
            a = 0.52 + i / 7 * 0.48
            q, n = onface(s * (x0 + a * (EYE_W + 0.002)), EZ + eye_bot(a) - 0.0004, 0.0011); pts.append(q); nrm.append(n)
        p.add_bm(sweep(pts, nrm, 0.0015, 0.0008, taper=lambda t: 0.25 + 0.75 * t), M_LINE)
        # confident expressive eyebrows positioned cleanly above eyes + delicate upper eyelid fold
        pts, nrm = [], []
        for i in range(13):
            a = 0.08 + i / 12 * 0.84
            b = eye_top(a) + 0.0036
            q, n = onface(s * (x0 + a * (EYE_W + 0.002)), EZ + b, 0.0010); pts.append(q); nrm.append(n)
        p.add_bm(sweep(pts, nrm, 0.0008, 0.0005, taper=lambda t: math.sin(math.pi * t)), M_LINE)
        pts, nrm = [], []
        for i in range(12):
            a = -0.08 + i / 11 * 1.16
            z = EZ + 0.023 + 0.0032 * math.sin(math.pi * clamp01(a)) + 0.004 * a
            q, n = onface(s * (x0 + a * (EYE_W + 0.002)), z, 0.0013); pts.append(q); nrm.append(n)
        p.add_bm(sweep(pts, nrm, 0.0035, 0.0011, taper=lambda t: 1.0 - 0.72 * t ** 1.4), M_LINE)
    # subtle warm micro-shadow under nose tip (no harsh black speck)
    pts, nrm = [], []
    for i in range(4):
        t = i / 3
        q, n = onface(0.0018 + t * 0.0012, 1.591 - t * 0.0018, 0.0005); pts.append(q); nrm.append(n)
    p.add_bm(sweep(pts, nrm, 0.0005, 0.0002, taper=lambda t: math.sin(math.pi * (0.2 + 0.6 * t))), M_LIPS)
    # crisp confident mouth + faint lower-lip tint arc
    pts, nrm = [], []
    for i in range(9):
        t = i / 8; x = lerp(-0.0110, 0.0110, t)
        z = 1.574 + 0.0015 * ((t - 0.5) * 2) ** 2 + 0.0008 * (t - 0.5)
        q, n = onface(x, z, 0.0008); pts.append(q); nrm.append(n)
    p.add_bm(sweep(pts, nrm, 0.0015, 0.0006, taper=lambda t: 0.35 + 0.65 * math.sin(math.pi * t)), M_LIPS)
    pts, nrm = [], []
    for i in range(5):
        t = i / 4; x = lerp(-0.0045, 0.0045, t)
        q, n = onface(x, 1.5695, 0.0007); pts.append(q); nrm.append(n)
    p.add_bm(sweep(pts, nrm, 0.0010, 0.0004, taper=lambda t: math.sin(math.pi * t)), M_LIPS)
    return p


def head_point(d, scale=1.0):
    return HEAD_C + V((d.x * HEAD_R.x, d.y * HEAD_R.y, d.z * HEAD_R.z)) * scale


def hairline(d):
    front = clamp01(-d.y); back = clamp01(d.y)
    return lerp(0.28, 0.62, front ** 1.3) - 0.45 * back ** 1.2


def hair_ribbon(pts, nrms, w0, w_mid, thick=0.009):
    """Sculpted anime hair blade: curved diamond/crescent cross-section with crisp central spine."""
    bm = bmesh.new(); n = len(pts); rings = []
    for i in range(n):
        u = i / max(n - 1, 1)
        tan = pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]
        if tan.length < 1e-6: tan = V((0, 0, -1))
        _, nn, side = frame(tan, nrms[i])
        env = math.sin(math.pi * (0.14 + 0.86 * u)) ** 0.5 * (1.0 - 0.92 * (u ** 2.2))
        hw = lerp(w0, w_mid, smooth(0.0, 0.42, u)) * max(env, 0.04) * 0.5
        th = thick * max(env, 0.12)
        if i == n - 1:
            tip = bm.verts.new(pts[i])
            rings.append([tip])
        else:
            p = pts[i]
            rings.append([
                bm.verts.new(p - side * hw),
                bm.verts.new(p + nn * th * 0.85),
                bm.verts.new(p + side * hw),
                bm.verts.new(p - nn * th * 0.40),
            ])
    for i in range(n - 1):
        a, b = rings[i], rings[i + 1]
        if len(b) == 1:
            for k in range(4):
                bm.faces.new((a[k], b[0], a[(k + 1) % 4]))
        else:
            for k in range(4):
                bm.faces.new((a[k], b[k], b[(k + 1) % 4], a[(k + 1) % 4]))
    bm.faces.new(rings[0][::-1])
    recalc(bm); return bm


def build_hair():
    p = Part("Hair", [M_HAIR, M_HAIRHI])
    # Sculpted full scalp hair volume tucked strictly UNDER outer hair ribbons (zero forehead stair-step visible)
    bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=32, v_segments=22, radius=1.0)
    kill = [v for v in bm.verts if v.co.z < hairline(v.co)]
    bmesh.ops.delete(bm, geom=kill, context="VERTS")
    for v in bm.verts:
        d = v.co.normalized()
        loft = 0.011 + 0.008 * clamp01(d.y) + 0.011 * clamp01(d.z)
        v.co = head_point(v.co, 1.0) + V((d.x, d.y * 1.1, d.z)).normalized() * loft
    p.add_bm(bm, M_HAIR)

    def make_lock(roots_d, dirs, lengths, w0, w_mid, thick=0.010, mat=M_HAIR, min_scale=1.07, out_lift=0.18, root_scale=1.02):
        for rd, dv, L in zip(roots_d, dirs, lengths):
            start = head_point(rd.normalized(), root_scale)
            pts, nrms = [start], []
            cur = rd.normalized()
            v = dv.normalized()
            steps = 7
            seg = L / steps
            for k in range(steps + 1):
                nrm = V((cur.x, cur.y, max(0.15, cur.z))).normalized()
                nrms.append(nrm)
                if k == steps: break
                if k >= steps - 2:
                    v = (v + nrm * out_lift).normalized()
                nxt_w = pts[-1] + v * seg
                rel = nxt_w - HEAD_C
                scaled = V((rel.x / HEAD_R.x, rel.y / HEAD_R.y, rel.z / HEAD_R.z))
                min_r = min_scale + 0.03 * (k / steps)
                if scaled.length < min_r:
                    scaled = scaled.normalized() * min_r
                    nxt_w = head_point(scaled, 1.0)
                cur = scaled
                pts.append(nxt_w)
            p.add_bm(hair_ribbon(pts, nrms, w0, w_mid, thick), mat)

    # 1. Crown-radiating swept anime bangs covering forehead cleanly above eyebrows (hides scalp edge completely!)
    part_x = -0.22
    for k in range(13):
        t = k / 12.0
        bx = lerp(-0.78, 0.78, t)
        rx = lerp(part_x, bx, 0.36)
        rd = V((rx, -0.32, 0.88))
        aside = -0.32 if bx < part_x else 0.36
        L = 0.155 if abs(bx - part_x) < 0.16 else (0.182 if abs(bx) < 0.48 else 0.200)
        dv = V((aside * 0.48 + (bx - part_x) * 0.38, -0.52, -0.82))
        mat = M_HAIRHI if k in (9,) else M_HAIR
        ms = 1.125 if k in (9,) else 1.085
        w0 = 0.024 if k == 9 else 0.033
        w_m = 0.030 if k == 9 else 0.040
        rs = 1.005 if k == 9 else 0.96
        make_lock([rd], [dv], [L], w0, w_m, 0.012, mat, min_scale=ms, out_lift=0.14, root_scale=rs)

    # 2. Natural gravity-draped side-locks softly framing cheekbones and jawline (no stiff side horns)
    for s in (1, -1):
        for j in range(3):
            z0 = 0.78 - j * 0.14
            y0 = -0.36 + j * 0.18
            rd = V((s * 0.72, y0, z0))
            dv = V((s * 0.10, -0.14, -0.98))
            L = 0.195 - j * 0.010
            make_lock([rd], [dv], [L], 0.030, 0.035, 0.011, M_HAIR, min_scale=1.075, out_lift=0.08)
        make_lock([V((s * 0.84, 0.10, 0.46))], [V((s * 0.14, -0.05, -0.98))], [0.150], 0.025, 0.026, 0.009, M_HAIR, min_scale=1.07, out_lift=0.07)

    # 3. Layered flowing crown & back anime hair locks falling naturally around nape & collar
    for row_idx, (n_locks, z_start, len_base, thick_r) in enumerate((
        (16, 0.90, 0.24, 0.012),
        (16, 0.56, 0.20, 0.011),
        (12, 0.22, 0.14, 0.010),
    )):
        for i in range(n_locks):
            u = i / max(n_locks - 1, 1)
            phi = lerp(math.radians(-122), math.radians(122), u) + (0.07 if row_idx % 2 else -0.05)
            rd = V((math.sin(phi) * 0.85, math.cos(phi) * 0.78, z_start))
            flare = 0.10 if row_idx < 2 else 0.05
            dv = V((math.sin(phi) * 0.15, math.cos(phi) * flare + 0.10, -0.97))
            L = len_base + 0.018 * math.sin(i * 2.1 + row_idx)
            mat = M_HAIRHI if (row_idx == 0 and i == 11) else M_HAIR
            make_lock([rd], [dv], [L], 0.030, 0.038, thick_r, mat, min_scale=1.07, out_lift=0.09)

    # 4. Expressive single asymmetric anime crown sweep
    make_lock([V((-0.03, -0.06, 0.98))],
              [V((0.42, 0.38, 0.22))],
              [0.082], 0.017, 0.018, 0.007, M_HAIR, min_scale=1.07, out_lift=0.05)
    return p


# ============================================================================ clothes (heroic V-taper adventurer coat + breastplate)
def build_jacket():
    p = Part("Jacket", [M_NAVY, M_WHITE, M_SILVER, M_GOLD, M_SCARF])
    torso_nodes = [V((0, 0, 0.92)), WAIST, CHEST, UPCHEST, NECK0 + V((0, 0, -0.008))]
    torso_radii = [(0.130, 0.098), (0.114, 0.084), (0.140, 0.100), (0.162, 0.102), 0.056]
    torso_edges = [(0, 1), (1, 2), (2, 3), (3, 4)]
    torso_only = Part("TorsoOnly", [M_NAVY])
    torso_only.add_mesh(skin(torso_nodes, torso_edges, torso_radii, sub=2), M_NAVY)
    torso_bvh = [torso_only.bvh()]

    nodes = list(torso_nodes)
    radii = list(torso_radii)
    edges = list(torso_edges)
    for s in (1, -1):
        f = (lambda q: V(q)) if s > 0 else mirror
        b = len(nodes); nodes += [f(SH), f(ELB), f(WRI + HAND_DIR * -0.01)]
        radii += [0.054, 0.043, 0.036]; edges += [(3, b), (b, b + 1), (b + 1, b + 2)]
    p.add_mesh(skin(nodes, edges, radii, sub=2), M_NAVY)

    # Ivory adventurer waistcoat front V-placket peeking cleanly beneath chestplate (high-contrast torso layering!)
    for s in (1, -1):
        pts, nrm = [], []
        for i in range(9):
            t = i / 8; z = lerp(1.03, 1.24, t); x = s * lerp(0.016, 0.055, t)
            h = front_cast(torso_bvh, x, z, -1)
            if h: pts.append(h[0]); nrm.append(h[1])
        if len(pts) > 2:
            p.add_bm(sweep(pts, nrm, 0.032, 0.004, lift=0.003), M_WHITE)
            p.add_bm(sweep(pts, nrm, 0.007, 0.002, lift=0.0055), M_GOLD)

    # Tailored rolled open-V adventurer collar framing neck proportionally with gold edge trim
    Pcol = []
    for r in range(5):
        v = r / 4; row = []
        for c in range(25):
            u = c / 24
            phi = lerp(math.radians(28), math.radians(332), u)
            rad = lerp(0.056, 0.080, v) + 0.006 * smooth(0.4, 1.0, math.cos(phi))
            z_top = lerp(1.452, 1.532, v) - 0.042 * v * smooth(0.15, 0.95, max(0.0, -math.cos(phi)))
            row.append(V((math.sin(phi) * rad, -math.cos(phi) * rad * 0.92 + 0.008, z_top)))
        Pcol.append(row)
    bm = shell_grid(Pcol, 0.006, lambda q: V((q.x, q.y - 0.008, 0.1)))
    me = bpy.data.meshes.new("tmp"); bm.to_mesh(me); bm.free()
    n0 = len(p.bm.faces); p.bm.from_mesh(me); bpy.data.meshes.remove(me); p.bm.faces.ensure_lookup_table()
    for fc in p.bm.faces[n0:]: fc.material_index = p.mi(M_NAVY)
    p.add_bm(tube(Pcol[-1], 0.0036, seg=6), M_GOLD)

    # Softly folded burgundy wool neck scarf cowl + natural cascading fabric tail (no stiff stripe wire)
    cowl_pts, cowl_nrm = [], []
    for i in range(21):
        phi = lerp(math.radians(16), math.radians(344), i / 20)
        rad_x, rad_y = 0.088, 0.082
        z_c = 1.482 - 0.028 * max(0.0, -math.cos(phi))
        cowl_pts.append(V((math.sin(phi) * rad_x, -math.cos(phi) * rad_y + 0.005, z_c)))
        cowl_nrm.append(V((math.sin(phi), -math.cos(phi), 0.16)).normalized())
    p.add_bm(sweep(cowl_pts, cowl_nrm, 0.052, 0.013, taper=lambda t: 0.76 + 0.24 * math.sin(math.pi * t)), M_SCARF)
    drape_pts = [V((0.056, -0.078, 1.466)), V((0.074, -0.094, 1.432)), V((0.088, -0.103, 1.388))]
    drape_nrm = [V((0.28, -0.94, 0.15)).normalized(), V((0.32, -0.94, 0.10)).normalized(), V((0.35, -0.93, 0.05)).normalized()]
    for i in range(1, 8):
        t = i / 7
        x = lerp(0.088, 0.112, t) + 0.005 * math.sin(t * math.pi)
        z = lerp(1.388, 1.288, t)
        h = front_cast(torso_bvh, x, z, -1)
        if h:
            drape_pts.append(h[0] + h[1] * lerp(0.022, 0.019, t))
            drape_nrm.append(h[1])
    p.add_bm(sweep(drape_pts, drape_nrm, 0.056, 0.011, taper=lambda t: 0.88 - 0.20 * t + 0.06 * math.sin(t * math.pi * 2)), M_SCARF)

    # Clean ivory inner V-shirt collar & gold/white wrist cuffs
    p.add_bm(tube([NECK0 + V((0, 0.002, -0.014)), NECK0 + V((0, 0.004, 0.024))], 0.049, seg=20, taper=lambda t: 1 - 0.06 * t), M_WHITE)
    for s in (1, -1):
        f = (lambda q: V(q)) if s > 0 else mirror
        a, b = f(ELB.lerp(WRI, 0.87)), f(WRI + HAND_DIR * 0.004)
        p.add_bm(tube([a, b], 0.039, seg=16, taper=lambda t: 1 + 0.10 * t), M_WHITE)
        p.add_bm(tube([b - f(HAND_DIR) * 0.008, b], 0.042, seg=16), M_GOLD)
    return p, torso_only


def build_trousers():
    p = Part("Trousers", [M_BLACK])
    nodes = [V((0, 0, 1.0)), V((0, 0, 0.94))]
    radii = [(0.126, 0.095), (0.128, 0.098)]
    edges = [(0, 1)]
    for s in (1, -1):
        f = (lambda q: V(q)) if s > 0 else mirror
        b = len(nodes); nodes += [f(HIP), f(THIGH), f(KNEE), f(CALF), f(ANKLE + V((0, 0, 0.03)))]
        radii += [0.084, 0.075, 0.048, 0.047, 0.036]
        edges += [(1, b), (b, b + 1), (b + 1, b + 2), (b + 2, b + 3), (b + 3, b + 4)]
    p.add_mesh(skin(nodes, edges, radii, sub=2), M_BLACK)
    return p


def build_boots():
    p = Part("Boots", [M_BOOT, M_SILVER, M_GOLD, M_BROWN, M_DARKMETAL])
    for s in (1, -1):
        f = (lambda q: V(q)) if s > 0 else mirror
        top = KNEE + V((0, -0.004, -0.035))
        heel_pos = V((ANKLE.x + 0.001, 0.022, 0.015))
        nodes = [f(top), f(CALF), f(ANKLE + V((0, 0, 0.016))), f(heel_pos), f(BALL), f(TOE)]
        radii = [0.057, 0.055, 0.044, (0.036, 0.024), (0.040, 0.022), (0.030, 0.018)]
        edges = [(0, 1), (1, 2), (2, 3), (2, 4), (4, 5)]
        p.add_mesh(skin(nodes, edges, radii, sub=2), M_BOOT)
        sole_pts = [
            f(V((ANKLE.x + 0.001, 0.024, 0.000))),
            f(V((ANKLE.x + 0.002, -0.022, 0.000))),
            f(V((BALL.x, BALL.y + 0.006, 0.000))),
            f(V((TOE.x, TOE.y + 0.022, 0.001))),
        ]
        sole_nrms = [V((0, 0, 1))] * len(sole_pts)
        p.add_bm(sweep(sole_pts, sole_nrms, 0.068, 0.028, taper=lambda t: 0.72 + 0.28 * math.sin(math.pi * t) - 0.14 * t), M_BROWN)
        p.add_bm(box(f(V((ANKLE.x + 0.001, 0.014, 0.017))), (0.056, 0.044, 0.034), bevel=0.005), M_BOOT)
        # Warm chestnut leather cuff & gold trim ring fitted snugly around upper shin
        c0 = f(top + V((0, 0, -0.012)))
        p.add_bm(tube([c0, c0 + V((0, 0, 0.036))], 0.0565, seg=20, taper=lambda t: 1 + 0.05 * t), M_BROWN)
        p.add_bm(tube([c0 + V((0, 0, 0.037)), c0 + V((0, 0, 0.042))], 0.060, seg=20), M_GOLD)
        # Sculpted faceted front shin greave & knee shield framed in champagne gold
        kp = f(KNEE + V((0, -0.050, -0.008)))
        krot = Quaternion(V((1, 0, 0)), math.radians(10)) @ Quaternion(V((0, 0, 1)), -s * math.radians(12))
        p.add_bm(box(kp, (0.062, 0.016, 0.068), rot=krot, bevel=0.006), M_GOLD)
        p.add_bm(box(kp + V((0, -0.006, 0)), (0.042, 0.011, 0.048), rot=krot, bevel=0.004), M_DARKMETAL)
        gp = f(V((lerp(KNEE.x, ANKLE.x, 0.48), -0.044, 0.30)))
        grot = Quaternion(V((1, 0, 0)), math.radians(-3)) @ Quaternion(V((0, 0, 1)), -s * math.radians(8))
        p.add_bm(box(gp, (0.046, 0.016, 0.24), rot=grot, bevel=0.005), M_DARKMETAL)
        p.add_bm(box(gp + V((0, -0.006, 0)), (0.014, 0.008, 0.22), rot=grot, bevel=0.002), M_GOLD)
        # Rich brown leather straps with gold buckles
        for z, r in ((0.35, 0.057), (0.18, 0.049)):
            c = f(V((lerp(KNEE.x, ANKLE.x, (0.51 - z) / 0.42), 0.004, z)))
            p.add_bm(tube([c, c + V((0, 0, 0.016))], r, seg=20), M_BROWN)
            bk = box(c + V((s * r * 0.55, -r * 0.84, 0.008)), (0.018, 0.005, 0.018), bevel=0.002)
            p.add_bm(bk, M_GOLD)
        # Flush steel & gold toe armor cap
        p.add_bm(ellipsoid(f(TOE + V((0, 0.044, 0.008))), (0.025, 0.026, 0.012), 12, 8), M_SILVER)
    return p


def build_hands():
    p = Part("Gloves", [M_LEATHER, M_SILVER])
    for s in (1, -1):
        f = (lambda q: V(q)) if s > 0 else mirror
        across = V((0, 1, 0))
        nodes = [WRI + HAND_DIR * -0.02, WRI + HAND_DIR * 0.03]
        radii = [0.032, (0.027, 0.018)]
        edges = [(0, 1)]
        for k, (off, ln) in enumerate(((-0.022, 0.074), (-0.007, 0.082), (0.008, 0.076), (0.022, 0.062))):
            kn = WRI + HAND_DIR * 0.088 + across * off + PALM_IN * 0.002
            b = len(nodes); nodes.append(kn); radii.append(0.0115); edges.append((1, b))
            prev = b; d = HAND_DIR
            for j in range(3):
                d = (d + PALM_IN * 0.22).normalized()      # natural relaxed curl
                q = nodes[prev] + d * ln / 3
                nodes.append(q); radii.append(0.0108 - j * 0.0011); edges.append((prev, len(nodes) - 1)); prev = len(nodes) - 1
        tb = WRI + HAND_DIR * 0.03 + across * -0.022 + PALM_IN * 0.011
        tdir = (HAND_DIR * 0.55 + across * -0.6 + PALM_IN * 0.4).normalized()
        b = len(nodes); nodes.append(tb); radii.append(0.013); edges.append((1, b))
        nodes.append(tb + tdir * 0.028); radii.append(0.0105); edges.append((b, b + 1))
        nodes.append(tb + tdir * 0.054); radii.append(0.0088); edges.append((b + 1, b + 2))
        nodes = [f(q) for q in nodes]
        p.add_mesh(skin(nodes, edges, radii, sub=1), M_LEATHER)
        # Dorsal knuckle plate lying completely flush along the back of the hand (fixed orientation)
        back_nrm = f(-PALM_IN).normalized()
        d_fwd = f(HAND_DIR).normalized()
        d_side = d_fwd.cross(back_nrm).normalized()
        rot_mat = Matrix((d_side, d_fwd, back_nrm)).transposed().to_quaternion()
        kp = f(WRI + HAND_DIR * 0.062 - PALM_IN * 0.017)
        p.add_bm(box(kp, (0.052, 0.030, 0.008), rot=rot_mat, bevel=0.0025), M_SILVER)
    return p


def build_bracers(surf):
    p = Part("Bracers", [M_LEATHER, M_SILVER, M_CRYSTAL])
    for s in (1, -1):
        f = (lambda q: V(q)) if s > 0 else mirror
        a, b = ELB.lerp(WRI, 0.34), ELB.lerp(WRI, 0.85)
        p.add_bm(tube([f(a), f(a.lerp(b, 0.5)), f(b)], 0.045, seg=18, taper=lambda t: 1.0 - 0.14 * t), M_LEATHER)
        for t in (0.0, 1.0):
            c = f(a.lerp(b, t))
            p.add_bm(tube([c, c + (f(b) - f(a)).normalized() * 0.007], 0.047 - 0.006 * t, seg=18), M_SILVER)
        # Sleek brushed steel forearm vambrace plate + flush inlaid crystal dot orthogonal to arm
        arm_d = (b - a).normalized()
        out = (V((0.83, -0.15, 0.54)) - arm_d * arm_d.dot(V((0.83, -0.15, 0.54)))).normalized()
        pts = [f(a.lerp(b, 0.08 + 0.84 * i / 8) + out * (0.040 - 0.005 * i / 8)) for i in range(9)]
        nrm = [f(out) for _ in pts]
        p.add_bm(sweep(pts, nrm, 0.026, 0.0040, taper=lambda t: 0.72 + 0.28 * math.sin(math.pi * t)), M_SILVER)
        gem = f(a.lerp(b, 0.5) + out * 0.0415)
        p.add_bm(ellipsoid(gem, (0.007, 0.007, 0.0045), 8, 6), M_CRYSTAL)
    return p


def cap_shell(center, up, along, rx, ry, rz, lat1, thick, nlat=8, nlon=24):
    up = up.normalized(); along = (along - up * along.dot(up)).normalized(); fwd = up.cross(along)
    bm = bmesh.new()
    def P(lat, lon, k=1.0):
        return center + (along * (rx * math.sin(lat) * math.cos(lon)) + fwd * (ry * math.sin(lat) * math.sin(lon)) + up * (rz * math.cos(lat))) * k
    rows = []
    pole_o = bm.verts.new(P(0, 0)); pole_i = bm.verts.new(P(0, 0, 1 - thick / rz))
    for i in range(1, nlat + 1):
        lat = lat1 * i / nlat
        rows.append(([bm.verts.new(P(lat, 2 * math.pi * j / nlon)) for j in range(nlon)],
                     [bm.verts.new(P(lat, 2 * math.pi * j / nlon, 1 - thick / max(rx, rz))) for j in range(nlon)]))
    for j in range(nlon):
        k = (j + 1) % nlon
        bm.faces.new((pole_o, rows[0][0][j], rows[0][0][k])); bm.faces.new((pole_i, rows[0][1][k], rows[0][1][j]))
    for i in range(nlat - 1):
        for j in range(nlon):
            k = (j + 1) % nlon
            bm.faces.new((rows[i][0][j], rows[i + 1][0][j], rows[i + 1][0][k], rows[i][0][k]))
            bm.faces.new((rows[i][1][k], rows[i + 1][1][k], rows[i + 1][1][j], rows[i][1][j]))
    lo, li = rows[-1]
    for j in range(nlon):
        k = (j + 1) % nlon; bm.faces.new((lo[j], li[j], li[k], lo[k]))
    recalc(bm)
    rim = [P(lat1, 2 * math.pi * j / nlon, 1.0 + 0.002 / rx) for j in range(nlon)]
    return bm, rim, [(q - center).normalized() for q in rim]


def build_pauldrons():
    """Asymmetric heroic shoulder armor: 3-tier left knight-explorer pauldron with gold crest + sleek compact right sword-arm guard."""
    p = Part("Pauldrons", [M_SILVER, M_GOLD, M_DARKMETAL, M_NAVY, M_BROWN])
    arm = (ELB - SH).normalized()
    up = V((0.55, 0, 0.84)).normalized()
    # Left shoulder (+X): heroic 3-tier beveled darkmetal & gold-edged knight pauldron
    layers_L = [(0.0, 0.092, 0.095, 0.060, 1.14), (0.042, 0.082, 0.086, 0.052, 0.98), (0.080, 0.070, 0.076, 0.045, 0.86)]
    for k, (off, rx, ry, rz, lat) in enumerate(layers_L):
        c = SH + arm * off + V((0, 0, -0.008 * k))
        u = (up + arm * 0.35 * k).normalized()
        bm, rim, _ = cap_shell(c, u, arm, rx, ry, rz, lat, 0.0055)
        p.add_bm(bm, M_DARKMETAL if k < 2 else M_SILVER)
        p.add_bm(tube(rim, 0.0026, seg=6, closed=True), M_GOLD)
    p.add_bm(ellipsoid(SH + arm * 0.015 + V((0, 0, 0.003)), (0.076, 0.080, 0.054), 14, 8), M_NAVY)

    # Right shoulder (-X, sword-drawing side): agile single slim steel & brown-leather shoulder guard
    layers_R = [(0.0, 0.082, 0.086, 0.050, 0.98)]
    for k, (off, rx, ry, rz, lat) in enumerate(layers_R):
        c = mirror(SH + arm * off)
        u = mirror((up + arm * 0.25).normalized())
        bm, rim, _ = cap_shell(c, u, mirror(arm), rx, ry, rz, lat, 0.005)
        p.add_bm(bm, M_BROWN)
        p.add_bm(tube(rim, 0.0024, seg=6, closed=True), M_GOLD)
    return p


def build_armor(bvh_under):
    """Sleek form-fitted dark steel chest cuirass with gold filigree framing & Aether sapphire crystal."""
    p = Part("ChestArmor", [M_DARKMETAL, M_SILVER, M_GOLD, M_CRYSTAL, M_GLOW])
    P = []; rows, cols = 10, 28
    for r in range(rows + 1):
        v = r / rows; row = []
        for c in range(cols):
            phi = 2 * math.pi * c / cols
            z = lerp(1.425, 1.215, v) - 0.025 * v * max(0.0, math.cos(phi)) ** 1.5
            h = ring_cast(bvh_under, phi, z)
            q = (h[0] + h[1] * 0.011) if h else V((math.sin(phi) * 0.14, -math.cos(phi) * 0.10, z))
            row.append(q)
        row.append(row[0])
        P.append(row)
    bm = shell_grid(P, 0.007, lambda q: V((q.x, q.y, 0)))
    me = bpy.data.meshes.new("tmp"); bm.to_mesh(me); bm.free()
    n0 = len(p.bm.faces); p.bm.from_mesh(me); bpy.data.meshes.remove(me); p.bm.faces.ensure_lookup_table()
    for fc in p.bm.faces[n0:]: fc.material_index = p.mi(M_DARKMETAL if fc.material_index != 2 else M_GOLD)
    armor_bvh = [p.bvh()]
    # Champagne gold gorget & lower V-cuirass edge borders
    for row_pts, w in ((P[0][:-1], 0.0085), (P[-1][:-1], 0.0105)):
        nrm = [V((q.x, q.y, 0)).normalized() for q in row_pts]
        p.add_bm(sweep(row_pts, nrm, w, 0.0042, closed=True, lift=0.0022), M_GOLD)
    # Recessed Aether sapphire diamond chest core set in gold bevels + silver wing filigree
    h = front_cast(armor_bvh, 0, 1.325)
    c, n = h[0], h[1]
    p.add_bm(octa(c + n * 0.006, V((0, 0, 1)), V((1, 0, 0)), 0.044, 0.025, 0.016), M_CRYSTAL)
    hexa = [c + n * 0.004 + V((math.cos(a) * 0.021, 0, math.sin(a) * 0.030)) for a in np.linspace(0, 2 * math.pi, 12, endpoint=False)]
    p.add_bm(tube(hexa, 0.0040, seg=6, closed=True), M_GOLD)
    for s in (1, -1):
        pts, nrm = [], []
        for i in range(10):
            t = i / 9; x = s * (0.025 + t * 0.115); z = 1.325 + 0.024 * math.sin(t * math.pi)
            hh = front_cast(armor_bvh, x, z)
            if hh: pts.append(hh[0]); nrm.append(hh[1])
        if len(pts) > 3: p.add_bm(sweep(pts, nrm, 0.0075, 0.0028, taper=lambda t: 1 - 0.72 * t), M_GOLD)
    # Throat brooch crystal set in gold beneath open collar
    hc = front_cast(bvh_under, 0, 1.438)
    if hc:
        p.add_bm(octa(hc[0] + hc[1] * 0.012, V((0, 0, 1)), V((1, 0, 0)), 0.022, 0.014, 0.010), M_CRYSTAL)
    return p


def build_coat(bvh_hips):
    """Heroic open-front tailored adventurer trench coat skirt trimmed in gold & anchored hip tassets."""
    p = Part("CoatTails", [M_NAVY, M_LINING, M_GOLD, M_BROWN])
    outward = lambda q: V((q.x, q.y, 0))
    def ellip(phi, z, extra):
        h = ring_cast(bvh_hips, phi, 1.0)
        return (V((h[0].x, h[0].y, 0)).length if h else 0.13) + extra
    for (a0, a1, cols) in ((math.radians(24), math.radians(174), 14), (math.radians(186), math.radians(336), 14)):
        P = []; rows = 12
        for r in range(rows + 1):
            v = r / rows; row = []
            for c in range(cols + 1):
                phi = lerp(a0, a1, c / cols)
                rad = ellip(phi, 1.0, 0.014) * (1 + 0.32 * v ** 1.15) + 0.007 * v * math.sin(c * 1.6)
                z = lerp(1.01, 0.64, v) - 0.04 * v * smooth(0.4, 1.0, abs(math.sin(phi)))
                row.append(V((math.sin(phi) * rad, -math.cos(phi) * rad, z)))
            P.append(row)
        bm = shell_grid(P, 0.0055, outward)
        tmp_mi = {0: M_NAVY, 1: M_LINING, 2: M_GOLD}
        me = bpy.data.meshes.new("tmp"); bm.to_mesh(me); bm.free()
        n0 = len(p.bm.faces); p.bm.from_mesh(me); bpy.data.meshes.remove(me); p.bm.faces.ensure_lookup_table()
        for fc in p.bm.faces[n0:]: fc.material_index = p.mi(tmp_mi[fc.material_index])
        hem = [q + V((0, 0, 0.007)) for q in P[-1]]
        p.add_bm(sweep(hem, [outward(q).normalized() for q in hem], 0.014, 0.0030, lift=0.0005), M_GOLD)
        for side_c in (0, cols):
            edge = [P[r][side_c] for r in range(rows + 1)]
            p.add_bm(sweep(edge, [outward(q).normalized() for q in edge], 0.009, 0.0024, lift=0.0005), M_GOLD)
    coat_bvh = [p.bvh()]
    for s in (1, -1):
        phi = s * math.radians(82)
        h = ring_cast(coat_bvh, phi, 0.89)
        if h:
            rot = Quaternion(V((0, 0, 1)), phi) @ Quaternion(V((1, 0, 0)), math.radians(8))
            p.add_bm(box(h[0] + h[1] * 0.010, (0.105, 0.010, 0.165), rot=rot, bevel=0.004), M_BROWN)
    return p


def build_belts(bvhs):
    p = Part("Belts", [M_BROWN, M_GOLD, M_LEATHER])
    for zf, w, slant in ((lambda phi: 1.035, 0.038, 0), (lambda phi: 0.985 - 0.030 * math.sin(phi), 0.028, 1)):
        pts, nrm = [], []
        for i in range(56):
            phi = 2 * math.pi * i / 56; h = ring_cast(bvhs, phi, zf(phi))
            if h: pts.append(h[0]); nrm.append(h[1])
        if len(pts) >= 12:
            p.add_bm(sweep(pts, nrm, w, 0.006, closed=True, lift=0.002), M_BROWN)
        h = ring_cast(bvhs, 0.0 if not slant else math.radians(-18), zf(0.0 if not slant else math.radians(-18)))
        if not h: continue
        c = h[0] + h[1] * 0.009
        rot = Quaternion(V((0, 0, 1)), math.atan2(h[1].x, -h[1].y))
        for bx, bz, sx, sz in ((0, 0.019, 0.048, 0.007), (0, -0.019, 0.048, 0.007), (0.020, 0, 0.007, 0.044), (-0.020, 0, 0.007, 0.044)):
            p.add_bm(box(c + rot @ V((bx, 0, bz)) * (w / 0.040), (sx * w / 0.040, 0.006, sz * w / 0.040), rot=rot, bevel=0.0015), M_GOLD)
    for phi, sz in ((math.radians(66), (0.046, 0.026, 0.056)), (math.radians(-74), (0.042, 0.026, 0.052))):
        z = 0.985 - 0.030 * math.sin(phi) - 0.032
        h = ring_cast(bvhs, phi, z)
        if not h: continue
        rot = Quaternion(V((0, 0, 1)), phi)
        c = h[0] + h[1] * (sz[1] * 0.5 + 0.004)
        p.add_bm(box(c, sz, rot=rot, bevel=0.007), M_LEATHER)
        p.add_bm(box(c + V((0, 0, sz[2] * 0.30)) + h[1] * 0.003, (sz[0] * 1.05, sz[1] * 1.08, sz[2] * 0.34), rot=rot, bevel=0.005), M_BROWN)
        p.add_bm(box(c + V((0, 0, sz[2] * 0.12)) + h[1] * (sz[1] * 0.54 + 0.003), (0.01, 0.004, 0.012), rot=rot, bevel=0.001), M_GOLD)
    c = mirror(THIGH) + V((0, 0, 0.06))
    p.add_bm(tube([c, c + V((0, 0, 0.020))], 0.072, seg=20), M_BROWN)
    return p


def build_baldric(bvhs):
    """Fitted diagonal sword harness across chest with champagne gold clasps."""
    p = Part("Baldric", [M_BROWN, M_GOLD])
    pts, nrm = [], []
    for i in range(16):
        t = i / 15; x = lerp(0.115, -0.095, t); z = lerp(1.03, 1.425, t)
        h = front_cast(bvhs, x, z, -1)
        if h: pts.append(h[0]); nrm.append(h[1])
    for i in range(1, 6):
        t = i / 6; y = lerp(-0.05, 0.09, t)
        h = cast(bvhs, (-0.105, y, 2.0), (0, 0, -1))
        if h: pts.append(h[0]); nrm.append(h[1])
    for i in range(16):
        t = i / 15; x = lerp(-0.095, 0.125, t); z = lerp(1.425, 1.03, t)
        h = front_cast(bvhs, x, z, 1)
        if h: pts.append(h[0]); nrm.append(h[1])
    sm = [pts[0]] + [(pts[i - 1] + pts[i] * 2 + pts[i + 1]) / 4 for i in range(1, len(pts) - 1)] + [pts[-1]]
    smn = [nrm[0]] + [(nrm[i - 1] + nrm[i] * 2 + nrm[i + 1]).normalized() for i in range(1, len(nrm) - 1)] + [nrm[-1]]
    p.add_bm(sweep(sm, smn, 0.030, 0.005, lift=0.003), M_BROWN)
    for i in (6, 26):
        q, n = sm[i], smn[i]
        rot = Quaternion(V((0, 0, 1)), math.atan2(n.x, -n.y))
        p.add_bm(box(q + n * 0.009, (0.026, 0.005, 0.026), rot=rot, bevel=0.0025), M_GOLD)
    return p


def build_cloak():
    """Heroic tapered swallowtail cape anchored by gold collar clasps."""
    p = Part("Cloak", [M_CLOAK, M_LINING, M_WHITE, M_GOLD, M_CRYSTAL])
    def ring(phi, rx, ry, z): return V((math.sin(phi) * rx, -math.cos(phi) * ry, z))
    def phimin(t): return lerp(math.radians(108), math.radians(136), smooth(0.5, 2.0, t))
    def phimax(t): return lerp(math.radians(252), math.radians(224), smooth(0.5, 2.0, t))
    def zhem(u):
        center_v = 1.0 - abs(u - 0.5) * 2.0
        return lerp(0.56, 0.42, center_v ** 1.3) + 0.02 * math.sin(u * math.pi * 4)
    ts = list(np.linspace(0, 1, 6)) + list(np.linspace(1, 2, 15))[1:] + list(np.linspace(2, 3, 19))[1:]
    C = 52; P = []
    for t in ts:
        row = []
        for c in range(C + 1):
            u = c / C; phi = lerp(phimin(t), phimax(t), u); side = abs(math.sin(phi))
            ctrl = [ring(phi, 0.095, 0.088, 1.455),
                    ring(phi, 0.215, 0.140, 1.40 - 0.02 * side),
                    ring(phi, 0.280, 0.190, 1.02),
                    ring(phi, 0.340, 0.255, zhem(u))]
            q = catmull(ctrl, t)
            fold = smooth(1.0, 3.0, t) * (0.028 * math.sin(u * 2 * math.pi * 3.5 + 0.4) + 0.010 * math.sin(u * 2 * math.pi * 7.5))
            rad = V((q.x, q.y, 0)).normalized()
            row.append(q + rad * fold)
        P.append(row)
    bm = shell_grid(P, 0.006, lambda q: V((q.x, q.y, 0.3)), uv=lambda r, c: (c / C, 1 - ts[r] / 3))
    me = bpy.data.meshes.new("tmp"); bm.to_mesh(me); bm.free()
    n0 = len(p.bm.faces); p.bm.from_mesh(me); bpy.data.meshes.remove(me); p.bm.faces.ensure_lookup_table()
    for fc in p.bm.faces[n0:]: fc.material_index = p.mi({0: M_CLOAK, 1: M_LINING, 2: M_GOLD}[fc.material_index])
    # Champagne gold & sapphire shoulder cape clasps seated right at collar-cape join
    for s in (1, -1):
        bc = V((s * 0.114, -0.068, 1.432))
        p.add_bm(ellipsoid(bc, (0.017, 0.011, 0.017), 12, 8), M_GOLD)
        p.add_bm(octa(bc + V((0, -0.007, 0)), V((0, 0, 1)), V((1, 0, 0)), 0.014, 0.009, 0.006), M_CRYSTAL)
    return p, P, ts


def build_sword(bvh_back):
    p = Part("Sword", [M_DARKMETAL, M_SILVER, M_GOLD, M_LEATHER, M_GLOW, M_CRYSTAL])
    L = 0.78
    local = []
    bm = bmesh.new(); loops = []
    for i in range(22):
        t = i / 21; z = t * L
        w = 0.025 * (1 - 0.14 * t) * (1 if t < 0.84 else math.cos((t - 0.84) / 0.16 * math.pi / 2) ** 0.8)
        th = 0.0058 * (1 - 0.3 * t)
        if i == 21: loops.append([bm.verts.new((0, 0, L + 0.02))]); break
        loops.append([bm.verts.new(q) for q in ((-w, 0, z), (0, -th, z), (w, 0, z), (0, th, z))])
    for i in range(len(loops) - 1):
        a, b = loops[i], loops[i + 1]
        for k in range(4):
            if len(b) == 1: bm.faces.new((a[k], a[(k + 1) % 4], b[0]))
            else: bm.faces.new((a[k], a[(k + 1) % 4], b[(k + 1) % 4], b[k]))
    bm.faces.new(loops[0][::-1]); recalc(bm); local.append((bm, M_DARKMETAL))
    # Fitted leather scabbard + gold mouth/chape sheathing lower two-thirds cleanly
    local.append((box((0, 0, L * 0.44), (0.044, 0.016, L * 0.76), bevel=0.004), M_LEATHER))
    local.append((box((0, 0, L * 0.07), (0.050, 0.020, 0.032), bevel=0.003), M_GOLD))
    local.append((box((0, 0, L * 0.81), (0.040, 0.018, 0.040), bevel=0.003), M_GOLD))
    for sy in (-1, 1):
        pts = [V((0, sy * 0.009, t * L)) for t in np.linspace(0.08, 0.76, 8)]
        local.append((sweep(pts, [V((0, sy, 0))] * 8, 0.0032, 0.0006, lift=0.0002), M_GLOW))
    local.append((box((0, 0, -0.008), (0.056, 0.026, 0.028), bevel=0.004), M_GOLD))
    for sx in (-1, 1):
        pts = [V((sx * (0.020 + 0.058 * t), 0, -0.004 + 0.028 * t ** 2)) for t in np.linspace(0, 1, 9)]
        local.append((sweep(pts, [V((0, 0, 1))] * 9, 0.018, 0.013, taper=lambda t: 1 - 0.72 * t, lift=-0.006), M_SILVER))
    for sy in (-1, 1):
        local.append((octa(V((0, sy * 0.014, -0.008)), V((0, 0, 1)), V((1, 0, 0)), 0.024, 0.015, 0.008), M_CRYSTAL))
    local.append((tube([V((0, 0, -0.02)), V((0, 0, -0.12)), V((0, 0, -0.215))], 0.013, seg=10, taper=lambda t: 1 + 0.08 * math.sin(math.pi * t)), M_LEATHER))
    spiral = [V((math.cos(a) * 0.0138, math.sin(a) * 0.0138, -0.025 - a / (2 * math.pi) * 0.022)) for a in np.linspace(0, 2 * math.pi * 8.5, 120)]
    local.append((tube(spiral, 0.0016, seg=4), M_GOLD))
    local.append((ellipsoid((0, 0, -0.235), (0.020, 0.016, 0.023), 12, 8), M_GOLD))
    local.append((octa(V((0, 0, -0.260)), V((0, 0, -1)), V((1, 0, 0)), 0.024, 0.013, 0.013), M_CRYSTAL))
    ang = math.radians(144)
    rot = Quaternion(V((0, 1, 0)), ang)
    guard = V((-0.148, 0, 1.448)); tip = guard + rot @ V((0, 0, L))
    ys = []
    for t in np.linspace(-0.25, 1.0, 20):
        q = guard.lerp(tip, t) if t >= 0 else guard + (guard - tip).normalized() * (-t) * L
        h = front_cast(bvh_back, q.x, q.z, 1)
        ys.append((t, (h[0].y if h else 0.16) + 0.036))
    yg = max(y for t, y in ys if t <= 0.25); yt = max(y for t, y in ys if t >= 0.65)
    for t, y in ys:
        need = y - lerp(yg, yt, max(t, 0))
        if need > 0: yg += need; yt += need
    tip_y = yt; guard_y = yg
    pitch = math.atan2(tip_y - guard_y, L)
    M = Matrix.Translation(V((guard.x, guard_y, guard.z))) @ rot.to_matrix().to_4x4() @ Matrix.Rotation(-pitch, 4, "X")
    for bmx, m in local:
        bmesh.ops.transform(bmx, matrix=M, verts=bmx.verts)
        p.add_bm(bmx, m)
    return p


# ============================================================================ assemble
print("[bahrom] textures"); build_textures()
print("[bahrom] body")
body = build_body(); head = build_head(); face = build_face(head); hair = build_hair()
jacket, torso_only = build_jacket(); trousers = build_trousers(); boots = build_boots(); hands = build_hands()
armor = build_armor([torso_only.bvh()])
bracers = build_bracers(None); pauldrons = build_pauldrons()
coat = build_coat([trousers.bvh(), torso_only.bvh(), armor.bvh()])
belts = build_belts([coat.bvh(), trousers.bvh(), torso_only.bvh(), armor.bvh()])
cloak, cloak_grid, cloak_ts = build_cloak()
baldric = build_baldric([armor.bvh(), torso_only.bvh()])
torso_only.bm.free()
sword = build_sword([cloak.bvh(), baldric.bvh(), armor.bvh(), coat.bvh(), trousers.bvh()])
parts = [body, head, face, hair, jacket, trousers, boots, hands, armor, bracers, pauldrons, coat, belts, baldric, cloak, sword]


# ---------------------------------------------------------------------------- blender materials (preview + FBX)
def load_img(name, data):
    if not name: return None
    img = bpy.data.images.load(os.path.join(TEX, name + ".png"), check_existing=True)
    if data: img.colorspace_settings.name = "Non-Color"
    return img


def make_material(e):
    m = bpy.data.materials.new(e["name"]); m.use_nodes = True
    nt = m.node_tree; bsdf = nt.nodes["Principled BSDF"]; N = nt.nodes.new; L = nt.links.new
    col = srgb2lin(e["baseColor"]) + (1.0,)
    if e["baseMap"]:
        t = N("ShaderNodeTexImage"); t.image = load_img(e["baseMap"], False)
        mix = N("ShaderNodeMix"); mix.data_type = "RGBA"; mix.blend_type = "MULTIPLY"; mix.inputs[0].default_value = 1.0
        mix.inputs[6].default_value = col; L(t.outputs["Color"], mix.inputs[7]); L(mix.outputs[2], bsdf.inputs["Base Color"])
    else:
        bsdf.inputs["Base Color"].default_value = col
    bsdf.inputs["Metallic"].default_value = e["metallic"]
    bsdf.inputs["Roughness"].default_value = 1 - e["smoothness"]
    if e["metallicMap"]:
        t = N("ShaderNodeTexImage"); t.image = load_img(e["metallicMap"], True)
        mul = N("ShaderNodeMath"); mul.operation = "MULTIPLY"; mul.inputs[1].default_value = e["smoothness"]
        inv = N("ShaderNodeMath"); inv.operation = "SUBTRACT"; inv.inputs[0].default_value = 1.0
        L(t.outputs["Alpha"], mul.inputs[0]); L(mul.outputs[0], inv.inputs[1]); L(inv.outputs[0], bsdf.inputs["Roughness"])
    if e["normalMap"]:
        t = N("ShaderNodeTexImage"); t.image = load_img(e["normalMap"], True)
        nm = N("ShaderNodeNormalMap"); nm.inputs["Strength"].default_value = e["normalScale"]
        L(t.outputs["Color"], nm.inputs["Color"]); L(nm.outputs["Normal"], bsdf.inputs["Normal"])
    if e["emissionIntensity"] > 0:
        ec = srgb2lin(e["emissionColor"]) + (1.0,)
        bsdf.inputs["Emission Strength"].default_value = e["emissionIntensity"]
        if e["emissionMap"]:
            t = N("ShaderNodeTexImage"); t.image = load_img(e["emissionMap"], False)
            L(t.outputs["Color"], bsdf.inputs["Emission Color"])
        else:
            bsdf.inputs["Emission Color"].default_value = ec
    return m


bmats = {name: make_material(e) for name, e in MATS.items()}
TILED = {k: e["tile"] for k, e in MATS.items() if e["tile"] > 0}


def box_uv(bm, mats):
    uvl = bm.loops.layers.uv.verify()
    for f in bm.faces:
        size = TILED.get(mats[f.material_index])
        if not size: continue
        n = f.normal; a = max(range(3), key=lambda i: abs(n[i]))
        for l in f.loops:
            co = l.vert.co
            u, v = ((co.y, co.z) if a == 0 else (co.x, co.z) if a == 1 else (co.x, co.y))
            l[uvl].uv = (u / size, v / size)


objects = {}
HARD = {"Pauldrons", "Sword", "Belts", "Baldric", "Bracers", "ChestArmor", "Boots"}
for part in parts:
    bm = part.bm
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=1e-6)
    ngons = [f for f in bm.faces if len(f.verts) > 4]          # caps -> tris so tangents export
    if ngons: bmesh.ops.triangulate(bm, faces=ngons, quad_method="BEAUTY", ngon_method="BEAUTY")
    box_uv(bm, part.mats)
    me = bpy.data.meshes.new("Bahrom_" + part.name); bm.to_mesh(me); bm.free()
    for m in part.mats: me.materials.append(bmats[m])
    me.shade_smooth()
    if part.name in HARD or part.name in ("Hair",): me.set_sharp_from_angle(angle=math.radians(40 if part.name != "Hair" else 70))
    # Object names get a prefix so no mesh shares a name with a bone (Unity's humanoid mapping needs unique names).
    objects[part.name] = link(bpy.data.objects.new("Bahrom_" + part.name, me))


# ---------------------------------------------------------------------------- armature (Unity humanoid names)
arm_data = bpy.data.armatures.new("BahromRig"); arm = link(bpy.data.objects.new("Bahrom", arm_data))
arm_data.display_type = "STICK"
bpy.context.view_layer.objects.active = arm; bpy.ops.object.mode_set(mode="EDIT")
BONES = [("Hips", PELVIS, V((0, 0, 1.06)), None), ("Spine", V((0, 0, 1.06)), V((0, 0, 1.18)), "Hips"),
         ("Chest", V((0, 0, 1.18)), V((0, 0, 1.31)), "Spine"), ("UpperChest", V((0, 0, 1.31)), V((0, 0.003, 1.445)), "Chest"),
         ("Neck", V((0, 0.004, 1.455)), V((0, 0.01, 1.565)), "UpperChest"), ("Head", V((0, 0.01, 1.565)), V((0, 0.01, 1.78)), "Neck")]
for s, side in ((1, "Left"), (-1, "Right")):
    f = (lambda q: V(q)) if s > 0 else mirror
    BONES += [(side + "Shoulder", f(V((0.03, 0.0, 1.425))), f(V((0.16, 0.0, 1.42))), "UpperChest"),
              (side + "UpperArm", f(SH), f(ELB), side + "Shoulder"),
              (side + "LowerArm", f(ELB), f(WRI), side + "UpperArm"),
              (side + "Hand", f(WRI), f(WRI + HAND_DIR * 0.09), side + "LowerArm"),
              (side + "UpperLeg", f(HIP), f(KNEE), "Hips"),
              (side + "LowerLeg", f(KNEE), f(ANKLE), side + "UpperLeg"),
              (side + "Foot", f(ANKLE), f(BALL), side + "LowerLeg"),
              (side + "Toes", f(BALL), f(TOE), side + "Foot")]
BONES += [("Cloak_01", V((0, 0.17, 1.43)), V((0, 0.24, 1.12)), "UpperChest"),
          ("Cloak_02", V((0, 0.24, 1.12)), V((0, 0.30, 0.78)), "Cloak_01"),
          ("Cloak_03", V((0, 0.30, 0.78)), V((0, 0.34, 0.45)), "Cloak_02"),
          ("Weapon_Back", V((-0.135, 0.25, 1.53)), V((-0.135, 0.25, 1.63)), "UpperChest")]
for name, h, t, par in BONES:
    eb = arm_data.edit_bones.new(name); eb.head, eb.tail = h, t
    if par: eb.parent = arm_data.edit_bones[par]
    eb.use_connect = False
bpy.ops.object.mode_set(mode="OBJECT")
BONE_SEG = {name: (V(h), V(t)) for name, h, t, _ in BONES}
DEFORM = [b[0] for b in BONES if not b[0].startswith("Weapon")]


def seg_dist(p, a, b):
    ab = b - a; t = clamp01((p - a).dot(ab) / ab.length_squared); return (p - (a + ab * t)).length


def bind(ob, weights_fn):
    ob.parent = arm
    mod = ob.modifiers.new("Armature", "ARMATURE"); mod.object = arm
    groups = {}
    for v in ob.data.vertices:
        for bone, w in weights_fn(v.co).items():
            if w <= 0: continue
            g = groups.get(bone) or ob.vertex_groups.new(name=bone); groups[bone] = g
            g.add([v.index], w, "REPLACE")


def rigid(bone): return lambda co: {bone: 1.0}


def nearest(co, allowed=None):
    best = min((b for b in DEFORM if allowed is None or b in allowed), key=lambda b: seg_dist(co, *BONE_SEG[b]))
    return {best: 1.0}


def auto(ob, allowed=None):
    bpy.ops.object.select_all(action="DESELECT")
    ob.select_set(True); arm.select_set(True); bpy.context.view_layer.objects.active = arm
    bpy.ops.object.parent_set(type="ARMATURE_AUTO")
    names = {g.index: g.name for g in ob.vertex_groups}
    if allowed:   # drop weights on bones that must not influence this part, then renormalise
        for g in list(ob.vertex_groups):
            if g.name not in allowed: ob.vertex_groups.remove(g)
    missing = 0
    for v in ob.data.vertices:
        tot = sum(g.weight for g in v.groups)
        if tot < 1e-4:
            missing += 1
            for b, w in nearest(v.co, allowed).items():
                (ob.vertex_groups.get(b) or ob.vertex_groups.new(name=b)).add([v.index], w, "REPLACE")
    if missing: print(f"[bahrom] {ob.name}: {missing} verts had no heat weight, used nearest bone")


def cloak_weights(co):
    if co.z > 1.40 or (abs(co.x) > 0.2 and co.z > 1.3): return {"UpperChest": 1.0}
    chain = [("UpperChest", 1.43), ("Cloak_01", 1.25), ("Cloak_02", 0.95), ("Cloak_03", 0.62)]
    for (b0, z0), (b1, z1) in zip(chain, chain[1:]):
        if co.z >= z1:
            t = (z0 - co.z) / (z0 - z1); return {b0: 1 - t, b1: t}
    return {"Cloak_03": 1.0}


def coat_weights(co):
    t = smooth(1.0, 0.6, co.z)
    side = "LeftUpperLeg" if co.x > 0 else "RightUpperLeg"
    sidew = smooth(0.03, 0.14, abs(co.x)) * (1 if co.y < 0.06 else 0.4)
    return {"Hips": 1 - t * 0.55 * sidew, side: t * 0.55 * sidew}


def pauldron_weights(co):
    side = "Left" if co.x > 0 else "Right"
    return {side + "UpperArm": 0.55, side + "Shoulder": 0.45}


TORSO = ["Hips", "Spine", "Chest", "UpperChest", "Neck", "LeftShoulder", "RightShoulder", "LeftUpperLeg", "RightUpperLeg"]
print("[bahrom] skinning")
for name in ("Body", "Jacket", "Trousers", "Boots", "Gloves", "Bracers"):
    auto(objects[name])
auto(objects["ChestArmor"], allowed=["Hips", "Spine", "Chest", "UpperChest"])
auto(objects["Belts"], allowed=["Hips", "Spine", "LeftUpperLeg", "RightUpperLeg"])
auto(objects["Baldric"], allowed=["Hips", "Spine", "Chest", "UpperChest", "RightShoulder", "Cloak_01"])
for name in ("Head", "Face", "Hair"): bind(objects[name], rigid("Head"))
bind(objects["Pauldrons"], pauldron_weights)
bind(objects["Cloak"], cloak_weights)
bind(objects["CoatTails"], coat_weights)
bind(objects["Sword"], rigid("Weapon_Back"))

tris = 0
for ob in objects.values():
    ob.data.calc_loop_triangles(); tris += len(ob.data.loop_triangles)
    print(f"[bahrom]   {ob.name:12s} {len(ob.data.loop_triangles):6d} tris  mats={[m.name for m in ob.data.materials]}")
print(f"[bahrom] total triangles: {tris}")


# ---------------------------------------------------------------------------- preview renders
def preview(outdir):
    os.makedirs(outdir, exist_ok=True)
    try:
        scn.render.engine = "BLENDER_EEVEE_NEXT"
    except Exception:
        scn.render.engine = "BLENDER_EEVEE"
    scn.render.resolution_x, scn.render.resolution_y = 640, 960
    scn.view_settings.view_transform = "AgX"; scn.view_settings.look = "AgX - Medium High Contrast"
    world = bpy.data.worlds.new("W"); scn.world = world; world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.11, 0.13, 0.19, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.6
    def light(kind, loc, rot, energy, color=(1, 1, 1), size=1.0):
        ld = bpy.data.lights.new("L", kind); ld.energy = energy; ld.color = color
        if kind == "AREA": ld.size = size
        o = link(bpy.data.objects.new("L", ld)); o.location = loc; o.rotation_euler = [math.radians(a) for a in rot]
    light("SUN", (0, 0, 0), (55, 0, -30), 3.2, (1, 0.96, 0.9))
    light("AREA", (-2.5, 2.5, 2.5), (-60, 0, -135), 400, (0.45, 0.65, 1.0), 2.0)
    light("AREA", (2.5, -1.5, 1.2), (80, 0, 60), 120, (0.9, 0.9, 1.0), 3.0)
    scn.use_nodes = True
    try:
        nt = scn.node_tree; rl = nt.nodes["Render Layers"]; comp = nt.nodes["Composite"]
        g = nt.nodes.new("CompositorNodeGlare"); g.glare_type = "FOG_GLOW"; g.threshold = 1.0; g.size = 6; g.mix = 0.0
        nt.links.new(rl.outputs[0], g.inputs[0]); nt.links.new(g.outputs[0], comp.inputs[0])
    except Exception as ex: print("no glare", ex)
    cam_d = bpy.data.cameras.new("C"); cam = link(bpy.data.objects.new("C", cam_d)); scn.camera = cam
    shots = [("front", (0, -6, 0.92), (90, 0, 0), True, 2.05), ("back", (0, 6, 0.92), (90, 0, 180), True, 2.05),
             ("side", (6, 0, 0.92), (90, 0, 90), True, 2.05), ("threequarter", (2.6, -4.2, 1.25), (85, 0, 32), False, 50),
             ("face", (0.13, -0.62, 1.66), (90, 0, 12), False, 85), ("backq", (-2.6, 4.0, 1.5), (80, 0, 213), False, 50)]
    for name, loc, rot, ortho, val in shots:
        cam.location = loc; cam.rotation_euler = [math.radians(a) for a in rot]
        if ortho: cam_d.type = "ORTHO"; cam_d.ortho_scale = val
        else: cam_d.type = "PERSP"; cam_d.lens = val
        if name == "face": scn.render.resolution_x, scn.render.resolution_y = 800, 800
        else: scn.render.resolution_x, scn.render.resolution_y = 640, 960
        scn.render.filepath = os.path.join(outdir, name + ".png")
        bpy.ops.render.render(write_still=True)


if PREVIEW: preview(PREVIEW)

# ---------------------------------------------------------------------------- export
if EXPORT:
    with open(os.path.join(OUT, "Bahrom_materials.json"), "w") as fh:
        json.dump({"materials": list(MATS.values())}, fh, indent=1)
    for o in list(scn.objects):
        if o.type not in ("MESH", "ARMATURE"): bpy.data.objects.remove(o)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "Bahrom.blend"))   # editable source, Blender convention
    # Unity (with Bake Axis Conversion) would show the -Y-facing model looking down -Z; turn the whole rig
    # 180 degrees and bake it in so the imported character faces Unity's forward (+Z).
    bpy.ops.object.select_all(action="SELECT"); bpy.context.view_layer.objects.active = arm
    arm.rotation_euler = (0, 0, math.pi)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=False, properties=False)
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, "Bahrom.fbx"), use_selection=False,
                             object_types={"ARMATURE", "MESH"}, apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
                             axis_forward="-Z", axis_up="Y", use_mesh_modifiers=False, mesh_smooth_type="FACE",
                             use_tspace=True, add_leaf_bones=False, primary_bone_axis="Y", secondary_bone_axis="X",
                             armature_nodetype="NULL", bake_anim=False, path_mode="STRIP", embed_textures=False)
    print("[bahrom] exported", os.path.join(OUT, "Bahrom.fbx"))
