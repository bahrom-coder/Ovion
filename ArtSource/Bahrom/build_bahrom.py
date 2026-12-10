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


# ============================================================================ proportions (1.78 m)
PELVIS, WAIST, CHEST, UPCHEST = V((0, 0, 0.97)), V((0, 0, 1.10)), V((0, 0, 1.25)), V((0, 0, 1.37))
NECK0, NECK1 = V((0, 0.005, 1.46)), V((0, 0.012, 1.555))
SH, ELB, WRI = V((0.175, 0.0, 1.415)), V((0.365, 0.016, 1.225)), V((0.535, 0.0, 1.055))
HAND_DIR = V((0.69, 0, -0.72)).normalized()
PALM_IN = V((-0.72, 0, -0.69)).normalized()          # palm faces the thigh
HIP, THIGH, KNEE = V((0.092, 0, 0.925)), V((0.102, -0.006, 0.72)), V((0.112, -0.014, 0.51))
CALF, ANKLE = V((0.122, 0.014, 0.31)), V((0.13, 0.012, 0.09))
BALL, TOE = V((0.134, -0.075, 0.025)), V((0.137, -0.15, 0.025))
HEAD_C, HEAD_R = V((0, -0.004, 1.648)), V((0.077, 0.088, 0.106))


# ============================================================================ materials manifest
MATS = {}
def mat(name, base=(1, 1, 1), metallic=0.0, smooth=0.4, baseMap="", normalMap="", normalScale=1.0,
        msMap="", emissionMap="", emission=(0, 0, 0), emissionIntensity=0.0, tile=0.0):
    MATS[name] = dict(name=name, baseColor=list(base), metallic=metallic, smoothness=smooth, baseMap=baseMap,
                      normalMap=normalMap, normalScale=normalScale, metallicMap=msMap, emissionMap=emissionMap,
                      emissionColor=list(emission), emissionIntensity=emissionIntensity, tile=tile)
    return name

GLOW = (0.32, 0.68, 1.0)
M_SKIN = mat("M_Skin", (0.98, 0.84, 0.76), smooth=0.42)
M_EYE = mat("M_Eye", baseMap="Eye_Base", emissionMap="Eye_Emission", emission=(1, 1, 1), emissionIntensity=1.2, smooth=0.85)
M_LINE = mat("M_FaceLine", (0.05, 0.045, 0.07), smooth=0.2)
M_LIPS = mat("M_Lips", (0.62, 0.36, 0.38), smooth=0.35)
M_HAIR = mat("M_Hair", (0.04, 0.042, 0.06), smooth=0.45)
M_HAIRHI = mat("M_HairHighlight", (0.06, 0.1, 0.24), smooth=0.5)
M_NAVY = mat("M_JacketNavy", (0.10, 0.13, 0.27), smooth=0.3, baseMap="Weave_Base", normalMap="Weave_Normal", msMap="Weave_MS", tile=0.16)
M_BLACK = mat("M_TrousersBlack", (0.07, 0.07, 0.085), smooth=0.28, baseMap="Weave_Base", normalMap="Weave_Normal", msMap="Weave_MS", tile=0.16)
M_WHITE = mat("M_WhiteCloth", (0.9, 0.92, 0.96), smooth=0.25, baseMap="Weave_Base", normalMap="Weave_Normal", msMap="Weave_MS", tile=0.16)
M_LEATHER = mat("M_Leather", (0.09, 0.085, 0.1), smooth=0.55, baseMap="Leather_Base", normalMap="Leather_Normal", msMap="Leather_MS", tile=0.13, normalScale=0.6)
M_BROWN = mat("M_LeatherBrown", (0.24, 0.15, 0.1), smooth=0.5, baseMap="Leather_Base", normalMap="Leather_Normal", msMap="Leather_MS", tile=0.13, normalScale=0.6)
M_SILVER = mat("M_Silver", (0.86, 0.88, 0.93), metallic=1.0, smooth=0.82, baseMap="Metal_Base", normalMap="Metal_Normal", normalScale=0.5, msMap="Metal_MS", tile=0.18)
M_DARKMETAL = mat("M_DarkMetal", (0.16, 0.17, 0.22), metallic=1.0, smooth=0.86, baseMap="Metal_Base", normalMap="Metal_Normal", normalScale=0.4, msMap="Metal_MS", tile=0.18)
M_GLOW = mat("M_Glow", (0.35, 0.68, 1.0), smooth=0.6, emission=GLOW, emissionIntensity=6.0)
M_CRYSTAL = mat("M_Crystal", (0.25, 0.55, 1.0), smooth=0.95, emission=(0.35, 0.72, 1.0), emissionIntensity=3.5)
M_CLOAK = mat("M_Cloak", (1, 1, 1), smooth=0.25, baseMap="Cloak_Base", normalMap="Weave_Normal", normalScale=0.6,
              emissionMap="Cloak_Emission", emission=(1, 1, 1), emissionIntensity=4.0)
M_LINING = mat("M_CloakLining", (0.06, 0.08, 0.2), smooth=0.3, baseMap="Weave_Base", normalMap="Weave_Normal", msMap="Weave_MS", tile=0.16)
M_BOOT = mat("M_Boots", (0.075, 0.07, 0.08), smooth=0.6, baseMap="Leather_Base", normalMap="Leather_Normal", msMap="Leather_MS", tile=0.13, normalScale=0.6)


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
    # ---- cloak: black twill, silver-white trim along edges/hem, glowing rune bands and a back emblem
    U, Vv = xx, 1 - yy  # Vv: 0 at collar, 1 at hem (matches the cloak's UVs)
    base = np.zeros((n, n, 3)); twill = 0.92 + 0.05 * (np.sin((xx + yy) * np.pi * 220) * 0.5 + 0.5) + 0.15 * (macro - 0.5)
    for k, c in enumerate(srgb2lin((0.03, 0.03, 0.04))): base[..., k] = c * twill
    base = np.clip(base ** (1 / 2.2), 0, 1)  # back to sRGB-ish storage
    em = np.zeros((n, n))
    def edge_dist():
        return np.minimum(np.minimum(U, 1 - U), 1 - Vv)
    ed = edge_dist()
    trim = ((ed > 0.006) & (ed < 0.016)).astype(float)
    trim2 = ((ed > 0.022) & (ed < 0.026)).astype(float)
    rnd = random.Random(21); segs = []
    # rune band along both side edges and the hem, between the trims
    for i in range(46):
        t = (i + 0.5) / 46
        s = n * 0.03
        segs += glyph_segs(0.06 * n, t * n, s, rnd) + glyph_segs(0.94 * n, t * n, s, rnd)
    for i in range(36):
        t = (i + 0.5) / 36
        segs += glyph_segs(t * n, n * 0.06, n * 0.03, rnd)   # hem is at image row 0 (V=1)
    runes = seg_mask(n, segs, 2.2)
    # emblem on the back: ring + four-point star, like the OVION mark
    cx, cy = 0.5 * n, (1 - 0.30) * n
    rr = np.hypot(xx * n - cx, yy * n - cy)
    ring = np.clip(1 - np.abs(rr - 0.11 * n) / 3.0, 0, 1) + np.clip(1 - np.abs(rr - 0.125 * n) / 1.6, 0, 1)
    ang = np.arctan2(yy * n - cy, xx * n - cx)
    star_r = 0.16 * n * (np.abs(np.cos(2 * ang)) ** 6) + 0.03 * n
    star = np.clip(1 - np.abs(rr - star_r) / 2.4, 0, 1) * (rr < 0.2 * n)
    glyph_ring = []
    for i in range(24):
        a = 2 * math.pi * i / 24
        glyph_ring += glyph_segs(cx + math.cos(a) * 0.145 * n, cy + math.sin(a) * 0.145 * n, n * 0.018, rnd)
    emblem = np.clip(ring + star, 0, 1); emblem = np.maximum(emblem, seg_mask(n, glyph_ring, 1.6))
    # faint flowing lines rising from the hem
    flow = np.clip(1 - np.abs(np.sin(U * np.pi * 9 + np.sin(Vv * 7) * 0.6)) * 30, 0, 1) * smooth_np(0.55, 1.0, Vv) * 0.6
    em = np.clip(runes + emblem + flow, 0, 1) * (1 - trim)
    white = np.array([0.88, 0.9, 0.95]); blue = np.array([0.35, 0.65, 1.0])
    base = base * (1 - trim[..., None]) + white * trim[..., None]
    base = base * (1 - trim2[..., None] * 0.7) + blue * 0.5 * trim2[..., None] * 0.7
    base = base * (1 - em[..., None]) + blue * em[..., None]
    save_png("Cloak_Base", base)
    save_png("Cloak_Emission", np.stack([em * 0.35, em * 0.68, em * 1.0], -1) + np.stack([trim2 * 0.1, trim2 * 0.2, trim2 * 0.35], -1))
    # ---- anime eye (UV space = eye shape, see build_face)
    eb = np.zeros((512, 512, 3)); ee = np.zeros((512, 512, 3))
    ey, ex = np.mgrid[0:512, 0:512] / 512.0
    wx, wy = ex * EYE_W, ey * EYE_VSPAN - EYE_V0       # metres in the eye plane
    sclera = np.array([0.96, 0.97, 1.0]) * (0.86 + 0.14 * np.clip((EYE_TOPMEAN - wy) / 0.012, 0, 1))[..., None]
    eb[:] = sclera
    icx, icy, ir = EYE_W * 0.52, 0.0042, 0.0098
    d = np.hypot(wx - icx, (wy - icy) * 0.92); a = np.arctan2(wy - icy, wx - icx)
    t = np.clip(d / ir, 0, 1)
    vert = np.clip((wy - (icy - ir)) / (2 * ir), 0, 1)                 # 0 bottom .. 1 top
    deep = np.array([0.04, 0.07, 0.22]); mid = np.array([0.12, 0.36, 0.85]); light = np.array([0.45, 0.85, 1.0])
    iris = deep[None, None] * vert[..., None] + (mid * (1 - vert[..., None]) + light * (1 - vert[..., None]) ** 2 * 0.6)
    streak = 0.85 + 0.15 * np.sin(a * 38)
    iris = iris * streak[..., None] * (0.75 + 0.35 * t[..., None])
    limbal = np.clip((t - 0.86) / 0.14, 0, 1)
    iris = iris * (1 - 0.8 * limbal[..., None])
    pupil = np.clip(1 - (np.hypot(wx - icx, (wy - icy) * 0.85) - 0.0036) / 0.0006, 0, 1)
    iris = iris * (1 - pupil[..., None]) + np.array([0.01, 0.015, 0.05]) * pupil[..., None]
    inside = (d < ir).astype(float)
    eb = eb * (1 - inside[..., None]) + iris * inside[..., None]
    for hx, hy, hr in ((icx + 0.0042, icy + 0.0045, 0.0026), (icx - 0.0045, icy - 0.004, 0.0012)):
        hl = np.clip(1 - (np.hypot(wx - hx, wy - hy) - hr) / 0.0004, 0, 1)
        eb = eb * (1 - hl[..., None]) + hl[..., None]
    lid = np.clip((wy - (EYE_TOPMEAN - 0.006)) / 0.006, 0, 1)            # lash shadow on the upper iris
    eb = eb * (1 - 0.55 * lid[..., None])
    glow = inside * (1 - pupil) * (1 - limbal) * (0.35 + 0.65 * (1 - vert))
    ee[:] = (np.array([0.15, 0.45, 1.0]) * glow[..., None])
    save_png("Eye_Base", np.clip(eb, 0, 1)); save_png("Eye_Emission", np.clip(ee, 0, 1))


def smooth_np(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1); return t * t * (3 - 2 * t)


# eye shape constants (shared by texture + mesh)
EYE_W = 0.034; EYE_V0 = 0.011; EYE_VSPAN = 0.038; EYE_TOPMEAN = 0.0125


def eye_top(a): a = clamp01(a); return 0.0065 * a + 0.0128 * math.sin(math.pi * a ** 0.75) ** 0.7
def eye_bot(a): a = clamp01(a); return 0.0045 * a - 0.0055 * math.sin(math.pi * a) ** 1.3


# ============================================================================ body
def build_body():
    p = Part("Body", [M_SKIN])
    nodes = [PELVIS, WAIST, CHEST, UPCHEST, NECK0, NECK1]
    radii = [(0.12, 0.088), (0.1, 0.074), (0.118, 0.082), (0.132, 0.082), 0.05, 0.046]
    edges = [(0, 1), (1, 2), (2, 3), (3, 4), (4, 5)]
    for s in (1, -1):
        f = (lambda q: V(q)) if s > 0 else mirror
        b = len(nodes)
        nodes += [f(SH), f(ELB), f(WRI), f(WRI + HAND_DIR * 0.09)]
        radii += [0.044, 0.033, (0.027, 0.02), (0.024, 0.011)]
        edges += [(3, b), (b, b + 1), (b + 1, b + 2), (b + 2, b + 3)]
        b = len(nodes)
        nodes += [f(HIP), f(THIGH), f(KNEE), f(CALF), f(ANKLE), f(TOE)]
        radii += [0.076, 0.062, 0.043, 0.045, 0.032, (0.028, 0.02)]
        edges += [(0, b), (b, b + 1), (b + 1, b + 2), (b + 2, b + 3), (b + 3, b + 4), (b + 4, b + 5)]
    me = skin(nodes, edges, radii, sub=1)
    # Everything below the collar is covered by clothing: cull it (standard game-ready practice,
    # avoids skin poking through cloth when animated).
    bm = bmesh.new(); bm.from_mesh(me)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z < 1.43], context="VERTS")
    bm.to_mesh(me); bm.free()
    p.add_mesh(me, M_SKIN)
    return p


def build_head():
    p = Part("Head", [M_SKIN])
    bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=32, v_segments=22, radius=1.0)
    for v in bm.verts:
        x, y, z = v.co
        if z < 0:
            k = (-z) ** 1.6
            x *= 1 - 0.42 * k
            y *= (1 - 0.12 * k) if y < 0 else (1 - 0.4 * k)
            if y < 0: y -= 0.06 * k * (1 - abs(x))          # chin forward
        if y < -0.55: y = -0.55 + (y + 0.55) * 0.55           # flatter anime face
        if y > 0: y *= 1.07
        # cheekbones and a small nose
        y -= 0.06 * math.exp(-((x) ** 2 / 0.006 + (z + 0.33) ** 2 / 0.01)) * (y < 0)
        v.co = V((x * HEAD_R.x, y * HEAD_R.y, z * HEAD_R.z)) + HEAD_C
    p.add_bm(bm, M_SKIN)
    for s in (1, -1):  # ears
        e = ellipsoid(HEAD_C + V((s * HEAD_R.x * 0.97, 0.012, -0.012)), (0.011, 0.019, 0.026), 10, 8)
        p.add_bm(e, M_SKIN)
    return p


def build_face(head):
    p = Part("Face", [M_EYE, M_LINE, M_LIPS])
    hb = [head.bvh()]

    def onface(x, z, lift):
        hit = cast(hb, (x, -0.5, z), (0, 1, 0))
        return hit[0] + hit[1] * lift, hit[1]

    EZ = 1.627
    for s in (1, -1):
        x0 = 0.0135
        bm = bmesh.new(); uvl = bm.loops.layers.uv.new("UVMap")
        A, T = 14, 8; grid = []
        for i in range(A + 1):
            a = i / A; col = []
            for j in range(T + 1):
                b = lerp(eye_bot(a), eye_top(a), j / T)
                pos, _ = onface(s * (x0 + a * EYE_W), EZ + b, 0.0009)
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
        # upper lash line with a flick at the outer corner
        pts, nrm = [], []
        for i in range(19):
            a = -0.04 + i / 18 * 1.16
            b = eye_top(min(a, 1.0)) + 0.0006 + (max(a - 1.0, 0) * 0.05)
            q, n = onface(s * (x0 + a * EYE_W), EZ + b, 0.0011); pts.append(q); nrm.append(n)
        p.add_bm(sweep(pts, nrm, 0.0032, 0.0012, taper=lambda t: 0.35 + 0.9 * math.sin(math.pi * min(t * 1.1, 1)) ** 0.5), M_LINE)
        # lower lash, outer half only
        pts, nrm = [], []
        for i in range(8):
            a = 0.5 + i / 7 * 0.5
            q, n = onface(s * (x0 + a * EYE_W), EZ + eye_bot(a) - 0.0004, 0.0011); pts.append(q); nrm.append(n)
        p.add_bm(sweep(pts, nrm, 0.0014, 0.0008, taper=lambda t: 0.2 + 0.8 * t), M_LINE)
        # brows: straight, slightly lowered inner end -> calm, confident
        pts, nrm = [], []
        for i in range(12):
            a = -0.08 + i / 11 * 1.15
            z = EZ + 0.024 + 0.003 * math.sin(math.pi * clamp01(a)) + 0.0045 * a
            q, n = onface(s * (x0 + a * EYE_W), z, 0.0012); pts.append(q); nrm.append(n)
        p.add_bm(sweep(pts, nrm, 0.0042, 0.0012, taper=lambda t: 1.0 - 0.7 * t ** 1.5), M_LINE)
    # mouth: a short line with the faintest smirk
    pts, nrm = [], []
    for i in range(9):
        t = i / 8; x = lerp(-0.0095, 0.0095, t)
        q, n = onface(x, 1.585 + 0.0012 * (t - 0.5) * 2 + 0.0009 * math.sin(math.pi * t), 0.0008); pts.append(q); nrm.append(n)
    p.add_bm(sweep(pts, nrm, 0.0013, 0.0006, taper=lambda t: 0.4 + 0.6 * math.sin(math.pi * t)), M_LIPS)
    # nose tip shading line
    pts, nrm = [], []
    for i in range(5):
        t = i / 4; q, n = onface(lerp(-0.003, 0.003, t), 1.6055, 0.0008); pts.append(q); nrm.append(n)
    p.add_bm(sweep(pts, nrm, 0.0012, 0.0005), M_LINE)
    return p


def head_point(d, scale=1.0):
    return HEAD_C + V((d.x * HEAD_R.x, d.y * HEAD_R.y, d.z * HEAD_R.z)) * scale


def hairline(d):
    # front hairline high on the forehead, low at the nape
    front = clamp01(-d.y); back = clamp01(d.y)
    return lerp(-0.25, 0.35, front ** 1.5) - 0.45 * back ** 1.2


def build_hair():
    p = Part("Hair", [M_HAIR, M_HAIRHI])
    # scalp cap
    bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=28, v_segments=18, radius=1.0)
    kill = [v for v in bm.verts if v.co.z < hairline(v.co)]
    bmesh.ops.delete(bm, geom=kill, context="VERTS")
    for v in bm.verts:
        v.co = head_point(v.co, 1.0) + (head_point(v.co, 1.0) - HEAD_C).normalized() * 0.006
    p.add_bm(bm, M_HAIR)

    crown = V((0, 0.3, 1)).normalized()
    golden = math.pi * (3 - math.sqrt(5)); roots = []
    for i in range(900):
        z = 1 - (i + 0.5) / 900 * 2; r = math.sqrt(1 - z * z); a = i * golden
        d = V((math.cos(a) * r, math.sin(a) * r, z))
        if d.z > hairline(d) + 0.05: roots.append(d)
    rnd = random.Random(3); rnd.shuffle(roots)
    curves = {M_HAIR: [], M_HAIRHI: []}
    for d in roots[:150]:
        t = d * d.dot(crown) - crown
        if t.length < 1e-3: t = V((rnd.uniform(-1, 1), -1, 0))
        t.normalize()
        front = d.y < -0.25 and abs(d.x) < 0.75
        back = d.y > 0.2
        side = not front and not back
        L = (rnd.uniform(0.85, 1.1) if front else rnd.uniform(0.75, 1.0) if side else rnd.uniform(0.85, 1.15))
        L *= 1.0 if d.z < 0.7 else rnd.uniform(0.7, 1.0)
        n = 7; seg = L / n; pnt = d * 1.06; v = t; pts = [head_point(d * 1.0, 1.0)]
        for k in range(n):
            grav = 0.18 if not front else 0.32
            v = (v + V((0, 0, -grav)) + V((rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.uniform(-1, 1))) * 0.08).normalized()
            if k >= n - 2: v = (v + pnt.normalized() * 0.35 * (0.5 if front else 1.0)).normalized()   # flicked tips
            nxt = pnt + v * seg
            rmin = 1.1 + 0.014 * k
            if nxt.length < rmin: nxt = nxt.normalized() * rmin
            if front and nxt.z < -0.12: break           # bangs stop at the brows
            pnt = nxt; pts.append(head_point(pnt))
        if len(pts) < 3: continue
        width = rnd.uniform(0.017, 0.025) * (1.1 if back else 1.0)
        hi = rnd.random() < 0.2 and d.z > 0.25
        curves[M_HAIRHI if hi else M_HAIR].append((pts, width))
    for m, strands in curves.items():
        cu = bpy.data.curves.new("hair", "CURVE"); cu.dimensions = "3D"
        cu.bevel_depth = 1.0; cu.bevel_resolution = 0; cu.resolution_u = 3; cu.use_fill_caps = True
        cu.twist_mode = "MINIMUM"
        for pts, w in strands:
            sp = cu.splines.new("POLY" if False else "BEZIER"); sp.bezier_points.add(len(pts) - 1)
            for i, (bp, q) in enumerate(zip(sp.bezier_points, pts)):
                bp.co = q; bp.handle_left_type = bp.handle_right_type = "AUTO"
                tt = i / (len(pts) - 1)
                bp.radius = w * (1 - tt) ** 0.85 + 0.0008
        ob = link(bpy.data.objects.new("hair", cu))
        p.add_mesh(evaluated_mesh(ob), m)
    return p


# ============================================================================ clothes
def build_jacket():
    p = Part("Jacket", [M_NAVY, M_WHITE, M_SILVER])
    nodes = [V((0, 0, 0.98)), WAIST, CHEST, UPCHEST, NECK0 + V((0, 0, -0.005))]
    radii = [(0.148, 0.112), (0.124, 0.096), (0.144, 0.106), (0.161, 0.106), 0.063]
    edges = [(0, 1), (1, 2), (2, 3), (3, 4)]
    for s in (1, -1):
        f = (lambda q: V(q)) if s > 0 else mirror
        b = len(nodes); nodes += [f(SH), f(ELB), f(WRI + HAND_DIR * -0.01)]
        radii += [0.058, 0.046, 0.04]; edges += [(3, b), (b, b + 1), (b + 1, b + 2)]
    p.add_mesh(skin(nodes, edges, radii, sub=2), M_NAVY)
    # white high-collared shirt edge peeking above the armour + white cuffs
    p.add_bm(tube([NECK0 + V((0, 0, -0.01)), NECK0 + V((0, 0.002, 0.045))], 0.062, seg=20, taper=lambda t: 1 - 0.12 * t), M_WHITE)
    for s in (1, -1):
        f = (lambda q: V(q)) if s > 0 else mirror
        a, b = f(ELB.lerp(WRI, 0.86)), f(WRI + HAND_DIR * 0.005)
        p.add_bm(tube([a, b], 0.044, seg=16, taper=lambda t: 1 + 0.12 * t), M_WHITE)
    return p


def build_trousers():
    p = Part("Trousers", [M_BLACK])
    nodes = [V((0, 0, 1.0)), V((0, 0, 0.95))]
    radii = [(0.142, 0.108), (0.15, 0.115)]
    edges = [(0, 1)]
    for s in (1, -1):
        f = (lambda q: V(q)) if s > 0 else mirror
        b = len(nodes); nodes += [f(HIP), f(THIGH), f(KNEE), f(CALF), f(ANKLE + V((0, 0, 0.03)))]
        radii += [0.097, 0.081, 0.06, 0.062, 0.045]
        edges += [(1, b), (b, b + 1), (b + 1, b + 2), (b + 2, b + 3), (b + 3, b + 4)]
    p.add_mesh(skin(nodes, edges, radii, sub=2), M_BLACK)
    return p


def build_boots():
    p = Part("Boots", [M_BOOT, M_SILVER, M_LEATHER])
    for s in (1, -1):
        f = (lambda q: V(q)) if s > 0 else mirror
        top = KNEE + V((0, -0.006, -0.035))
        nodes = [f(top), f(CALF), f(ANKLE + V((0, 0, 0.02))), f(V((ANKLE.x, 0.04, 0.035))), f(BALL + V((0, 0, 0.01))), f(TOE + V((0, -0.008, 0.012)))]
        radii = [0.066, 0.064, 0.052, (0.04, 0.036), (0.045, 0.03), (0.034, 0.025)]
        edges = [(0, 1), (1, 2), (2, 3), (2, 4), (4, 5)]
        p.add_mesh(skin(nodes, edges, radii, sub=2), M_BOOT)
        # sole
        sole = box(f(V((ANKLE.x + 0.003, -0.045, 0.011))), (0.086, 0.228, 0.022), bevel=0.006)
        p.add_bm(sole, M_LEATHER)
        # folded cuff with silver rim
        c0 = f(top + V((0, 0, -0.01)))
        p.add_bm(tube([c0, c0 + V((0, 0, 0.045))], 0.071, seg=20, taper=lambda t: 1 + 0.12 * t), M_LEATHER)
        p.add_bm(tube([c0 + V((0, 0, 0.048)), c0 + V((0, 0, 0.056))], 0.0805, seg=20), M_SILVER)
        # two straps with buckles
        for z, r in ((0.36, 0.066), (0.2, 0.06)):
            c = f(V((lerp(KNEE.x, ANKLE.x, (0.51 - z) / 0.42), 0.005, z)))
            p.add_bm(tube([c, c + V((0, 0, 0.016))], r, seg=20), M_LEATHER)
            bk = box(c + V((s * r * 0.55, -r * 0.8, 0.008)), (0.022, 0.006, 0.022), bevel=0.002)
            p.add_bm(bk, M_SILVER)
        # toe cap plate
        p.add_bm(ellipsoid(f(TOE + V((0, 0.02, 0.022))), (0.034, 0.045, 0.018), 12, 8), M_SILVER)
    return p


def build_hands():
    p = Part("Gloves", [M_LEATHER, M_SILVER])
    for s in (1, -1):
        f = (lambda q: V(q)) if s > 0 else mirror
        across = V((0, 1, 0))
        nodes = [WRI + HAND_DIR * -0.02, WRI + HAND_DIR * 0.03]
        radii = [0.036, (0.03, 0.02)]
        edges = [(0, 1)]
        for k, (off, ln) in enumerate(((-0.024, 0.078), (-0.008, 0.086), (0.008, 0.08), (0.023, 0.066))):
            kn = WRI + HAND_DIR * 0.092 + across * off + PALM_IN * 0.002
            b = len(nodes); nodes.append(kn); radii.append(0.0128); edges.append((1, b))
            prev = b; d = HAND_DIR
            for j in range(3):
                d = (d + PALM_IN * 0.18).normalized()      # relaxed curl
                q = nodes[prev] + d * ln / 3
                nodes.append(q); radii.append(0.0118 - j * 0.0012); edges.append((prev, len(nodes) - 1)); prev = len(nodes) - 1
        tb = WRI + HAND_DIR * 0.03 + across * -0.024 + PALM_IN * 0.012
        tdir = (HAND_DIR * 0.55 + across * -0.6 + PALM_IN * 0.4).normalized()
        b = len(nodes); nodes.append(tb); radii.append(0.014); edges.append((1, b))
        nodes.append(tb + tdir * 0.03); radii.append(0.0115); edges.append((b, b + 1))
        nodes.append(tb + tdir * 0.058); radii.append(0.0095); edges.append((b + 1, b + 2))
        nodes = [f(q) for q in nodes]
        p.add_mesh(skin(nodes, edges, radii, sub=1), M_LEATHER)
        # knuckle plate
        kp = f(WRI + HAND_DIR * 0.07 - PALM_IN * 0.017)
        p.add_bm(ellipsoid(kp, (0.026, 0.034, 0.008), 10, 6,
                           rot=Quaternion(V((0, 1, 0)), -s * math.radians(46))), M_SILVER)
    return p


def build_bracers(surf):
    p = Part("Bracers", [M_LEATHER, M_SILVER, M_GLOW])
    for s in (1, -1):
        f = (lambda q: V(q)) if s > 0 else mirror
        a, b = ELB.lerp(WRI, 0.3), ELB.lerp(WRI, 0.84)
        p.add_bm(tube([f(a), f(a.lerp(b, 0.5)), f(b)], 0.052, seg=18, taper=lambda t: 1.0 - 0.14 * t), M_LEATHER)
        for t in (0.0, 1.0):
            c = f(a.lerp(b, t))
            p.add_bm(tube([c - f(HAND_DIR) * 0.004 * 0 + V((0, 0, 0)), c + (f(b) - f(a)).normalized() * 0.008], 0.0545 - 0.007 * t, seg=18), M_SILVER)
        # silver plate on the outer forearm with a glowing inlay
        out = V((0.72, 0, 0.69)).normalized()        # outer side of the left forearm (away from the body, up)
        pts = [f(a.lerp(b, 0.08 + 0.84 * i / 8) + out * (0.049 - 0.006 * i / 8)) for i in range(9)]
        nrm = [f(out) for _ in pts]
        p.add_bm(sweep(pts, nrm, 0.034, 0.006, taper=lambda t: 0.75 + 0.25 * math.sin(math.pi * t)), M_SILVER)
        p.add_bm(sweep(pts[1:-1], nrm[1:-1], 0.006, 0.0012, lift=0.0062), M_GLOW)
        gem = f(a.lerp(b, 0.5) + out * 0.056)
        p.add_bm(octa(gem, f(b - a), f(out), 0.022, 0.012, 0.009), M_GLOW)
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
    p = Part("Pauldrons", [M_SILVER, M_GLOW, M_NAVY])
    for s in (1, -1):
        f = (lambda q: V(q)) if s > 0 else mirror
        arm = (ELB - SH).normalized()
        up = V((0.55, 0, 0.84)).normalized()
        layers = [(0.0, 0.095, 0.098, 0.07, 1.25), (0.045, 0.088, 0.09, 0.062, 1.08), (0.085, 0.078, 0.082, 0.056, 0.98)]
        for k, (off, rx, ry, rz, lat) in enumerate(layers):
            c = SH + arm * off + V((0, 0, -0.008 * k))
            u = (up + arm * 0.35 * k).normalized()
            bm, rim, rn = cap_shell(f(c), f(u), f(arm), rx, ry, rz, lat, 0.006)
            p.add_bm(bm, M_SILVER)
            p.add_bm(tube(rim, 0.0022, seg=5, closed=True), M_GLOW if k == 0 else M_SILVER)
        # navy padding under the plates
        p.add_bm(ellipsoid(f(SH + arm * 0.02 + V((0, 0, 0.005))), (0.082, 0.085, 0.06), 14, 8), M_NAVY)
        # filigree crest on top plate
        c = SH + up * 0.072
        pts = [f(c + arm * (0.05 * math.cos(a)) + V((0, 0.05 * math.sin(a), 0))) for a in np.linspace(-1.2, 1.2, 10)]
        nrm = [f(up) for _ in pts]
        p.add_bm(sweep(pts, nrm, 0.006, 0.003), M_SILVER)
    return p


def build_armor(bvh_under):
    p = Part("ChestArmor", [M_LEATHER, M_SILVER, M_CRYSTAL, M_GLOW])
    nodes = [V((0, 0, 1.01)), V((0, 0, 1.10)), V((0, 0, 1.24)), V((0, 0, 1.345))]
    radii = [(0.162, 0.125), (0.142, 0.118), (0.162, 0.127), (0.172, 0.123)]
    me = skin(nodes, [(0, 1), (1, 2), (2, 3)], radii, sub=2)
    p.add_mesh(me, M_LEATHER)
    armor_bvh = [p.bvh()]
    # silver rims top/bottom, and three horizontal plate lines across the abdomen
    for z, w in ((1.035, 0.012), (1.11, 0.006), (1.18, 0.006), (1.41, 0.01)):
        pts, nrm = [], []
        for i in range(48):
            h = ring_cast(armor_bvh, 2 * math.pi * i / 48, z)
            if h: pts.append(h[0]); nrm.append(h[1])
        if len(pts) == 48: p.add_bm(sweep(pts, nrm, w, 0.004, closed=True), M_SILVER)
    # chest crystal with setting
    h = front_cast(armor_bvh, 0, 1.30)
    c, n = h[0], h[1]
    p.add_bm(octa(c + n * 0.008, V((0, 0, 1)), V((1, 0, 0)), 0.058, 0.032, 0.022), M_CRYSTAL)
    hexa = [c + n * 0.004 + V((math.cos(a) * 0.025, 0, math.sin(a) * 0.034)) for a in np.linspace(0, 2 * math.pi, 12, endpoint=False)]
    p.add_bm(tube(hexa, 0.0045, seg=6, closed=True), M_SILVER)
    # silver filigree wings + glowing rune lines spreading from the crystal
    for s in (1, -1):
        for k, (dz, ln) in enumerate(((0.035, 0.12), (0.0, 0.14), (-0.03, 0.1))):
            pts, nrm, glow = [], [], []
            for i in range(12):
                t = i / 11; x = s * (0.03 + t * ln); z = 1.30 + dz * (0.4 + t) + 0.02 * math.sin(t * math.pi) * (1 if k == 0 else -0.5)
                hh = front_cast(armor_bvh, x, z)
                if hh: pts.append(hh[0]); nrm.append(hh[1])
            if len(pts) > 3:
                if k == 1: p.add_bm(sweep(pts, nrm, 0.009, 0.003, taper=lambda t: 1 - 0.8 * t), M_SILVER)
                else: p.add_bm(sweep(pts, nrm, 0.0035, 0.0012, taper=lambda t: 1 - 0.7 * t), M_GLOW)
    pts, nrm = [], []
    for i in range(14):
        z = lerp(1.265, 1.04, i / 13); hh = front_cast(armor_bvh, 0, z)
        pts.append(hh[0]); nrm.append(hh[1])
    p.add_bm(sweep(pts, nrm, 0.004, 0.0012, taper=lambda t: 1 - 0.6 * t), M_GLOW)
    return p


def build_coat(bvh_hips):
    p = Part("CoatTails", [M_NAVY, M_LINING, M_WHITE, M_GLOW])
    outward = lambda q: V((q.x, q.y, 0))
    def ellip(phi, z, extra):
        h = ring_cast(bvh_hips, phi, 1.0)
        return V((h[0].x, h[0].y, 0)).length + extra
    for (a0, a1, cols) in ((math.radians(28), math.radians(84), 7), (math.radians(96), math.radians(264), 18), (math.radians(276), math.radians(332), 7)):
        P = []; rows = 12
        for r in range(rows + 1):
            v = r / rows; row = []
            for c in range(cols + 1):
                phi = lerp(a0, a1, c / cols)
                rad = ellip(phi, 1.0, 0.014) * (1 + 0.42 * v ** 1.25) + 0.012 * v * math.sin(c * 1.9)
                z = lerp(1.005, 0.57, v) - 0.06 * v * smooth(0.5, 1.0, -math.cos(phi))
                row.append(V((math.sin(phi) * rad, -math.cos(phi) * rad, z)))
            P.append(row)
        bm = shell_grid(P, 0.006, outward)
        tmp_mi = {0: M_NAVY, 1: M_LINING, 2: M_WHITE}
        me = bpy.data.meshes.new("tmp"); bm.to_mesh(me); bm.free()
        n0 = len(p.bm.faces); p.bm.from_mesh(me); bpy.data.meshes.remove(me); p.bm.faces.ensure_lookup_table()
        for fc in p.bm.faces[n0:]: fc.material_index = p.mi(tmp_mi[fc.material_index])
        # white hem trim
        hem = P[-1]; nrm = [outward(q).normalized() for q in hem]
        hem = [q + V((0, 0, 0.012)) for q in hem]
        p.add_bm(sweep(hem, nrm, 0.022, 0.0035, lift=0.0005), M_WHITE)
    # white front tabard, pointed, with a glowing rune line
    P = []; rows, cols = 12, 8
    for r in range(rows + 1):
        v = r / rows; row = []
        for c in range(cols + 1):
            u = c / cols; phi = lerp(math.radians(-19), math.radians(19), u)
            rad = ellip(phi, 1.0, 0.022) * (1 + 0.16 * v)
            z = lerp(1.0, 0.64, v) - 0.06 * v * (1 - abs(u - 0.5) * 2)
            row.append(V((math.sin(phi) * rad, -math.cos(phi) * rad, z)))
        P.append(row)
    bm = shell_grid(P, 0.005, outward)
    me = bpy.data.meshes.new("tmp"); bm.to_mesh(me); bm.free()
    n0 = len(p.bm.faces); p.bm.from_mesh(me); bpy.data.meshes.remove(me); p.bm.faces.ensure_lookup_table()
    for fc in p.bm.faces[n0:]: fc.material_index = p.mi(M_WHITE if fc.material_index != 1 else M_LINING)
    mid = [P[r][cols // 2] for r in range(1, rows)]
    p.add_bm(sweep(mid, [outward(q).normalized() for q in mid], 0.006, 0.0012, lift=0.0004), M_GLOW)
    for side_c in (0, cols):
        edge = [P[r][side_c] for r in range(rows + 1)]
        p.add_bm(sweep(edge, [outward(q).normalized() for q in edge], 0.008, 0.002, lift=0.0004), M_GLOW if False else M_WHITE)
    return p


def build_belts(bvhs):
    p = Part("Belts", [M_BROWN, M_SILVER, M_LEATHER])
    # main belt and slanted hip belt
    for zf, w, slant in ((lambda phi: 1.03, 0.042, 0), (lambda phi: 0.965 - 0.035 * math.sin(phi), 0.03, 1)):
        pts, nrm = [], []
        for i in range(56):
            phi = 2 * math.pi * i / 56; h = ring_cast(bvhs, phi, zf(phi))
            pts.append(h[0]); nrm.append(h[1])
        p.add_bm(sweep(pts, nrm, w, 0.006, closed=True, lift=0.002), M_BROWN)
        # buckle
        h = ring_cast(bvhs, 0.0 if not slant else math.radians(-20), zf(0.0 if not slant else math.radians(-20)))
        c = h[0] + h[1] * 0.009
        rot = Quaternion(V((0, 0, 1)), math.atan2(h[1].x, -h[1].y))
        for bx, bz, sx, sz in ((0, 0.019, 0.05, 0.008), (0, -0.019, 0.05, 0.008), (0.021, 0, 0.008, 0.046), (-0.021, 0, 0.008, 0.046)):
            p.add_bm(box(c + rot @ V((bx, 0, bz)) * (w / 0.042), (sx * w / 0.042, 0.006, sz * w / 0.042), rot=rot, bevel=0.0015), M_SILVER)
    # pouches on the hip belt
    for phi, sz in ((math.radians(62), (0.05, 0.03, 0.06)), (math.radians(118), (0.042, 0.028, 0.05)), (math.radians(-70), (0.045, 0.03, 0.055))):
        z = 0.965 - 0.035 * math.sin(phi) - 0.035
        h = ring_cast(bvhs, phi, z)
        rot = Quaternion(V((0, 0, 1)), phi)
        c = h[0] + h[1] * (sz[1] * 0.5 + 0.004)
        p.add_bm(box(c, sz, rot=rot, bevel=0.008), M_LEATHER)
        p.add_bm(box(c + V((0, 0, sz[2] * 0.32)) + h[1] * 0.004, (sz[0] * 1.06, sz[1] * 1.1, sz[2] * 0.35), rot=rot, bevel=0.006), M_BROWN)
        p.add_bm(box(c + V((0, 0, sz[2] * 0.12)) + h[1] * (sz[1] * 0.55 + 0.003), (0.01, 0.004, 0.012), rot=rot, bevel=0.001), M_SILVER)
    # thigh strap on the right leg
    c = mirror(THIGH) + V((0, 0, 0.06))
    p.add_bm(tube([c, c + V((0, 0, 0.022))], 0.085, seg=20), M_BROWN)
    return p


def build_baldric(bvhs):
    """Sword strap: left hip (front) -> right shoulder -> back -> left hip."""
    p = Part("Baldric", [M_BROWN, M_SILVER])
    pts, nrm = [], []
    for i in range(16):
        t = i / 15; x = lerp(0.15, -0.10, t); z = lerp(1.02, 1.43, t)
        h = front_cast(bvhs, x, z, -1); pts.append(h[0]); nrm.append(h[1])
    for i in range(1, 6):   # over the shoulder
        t = i / 6; y = lerp(-0.06, 0.12, t)
        h = cast(bvhs, (-0.115, y, 2.0), (0, 0, -1)); pts.append(h[0]); nrm.append(h[1])
    for i in range(16):
        t = i / 15; x = lerp(-0.10, 0.17, t); z = lerp(1.43, 1.0, t)
        h = front_cast(bvhs, x, z, 1); pts.append(h[0]); nrm.append(h[1])
    # small moving average to avoid kinks where the cast direction changes
    sm = [pts[0]] + [(pts[i - 1] + pts[i] * 2 + pts[i + 1]) / 4 for i in range(1, len(pts) - 1)] + [pts[-1]]
    smn = [nrm[0]] + [(nrm[i - 1] + nrm[i] * 2 + nrm[i + 1]).normalized() for i in range(1, len(nrm) - 1)] + [nrm[-1]]
    p.add_bm(sweep(sm, smn, 0.036, 0.006, lift=0.003), M_BROWN)
    for i in (6, 26):
        q, n = sm[i], smn[i]
        rot = Quaternion(V((0, 0, 1)), math.atan2(n.x, -n.y))
        p.add_bm(box(q + n * 0.01, (0.03, 0.006, 0.03), rot=rot, bevel=0.003), M_SILVER)
    return p


def build_cloak():
    p = Part("Cloak", [M_CLOAK, M_LINING, M_WHITE, M_SILVER, M_CRYSTAL])
    def ring(phi, rx, ry, z): return V((math.sin(phi) * rx, -math.cos(phi) * ry, z))
    def phimin(t): return lerp(math.radians(104), math.radians(128), smooth(0.6, 1.8, t))
    def phimax(t): return lerp(math.radians(262), math.radians(236), smooth(0.6, 1.8, t))
    def zhem(u):
        tooth = abs(((u * 7.0) % 1.0) - 0.5) * 2
        return lerp(0.27, 0.64, u) - 0.045 * (1 - tooth)
    ts = list(np.linspace(0, 1, 6)) + list(np.linspace(1, 2, 15))[1:] + list(np.linspace(2, 3, 19))[1:]
    C = 56; P = []
    for t in ts:
        row = []
        for c in range(C + 1):
            u = c / C; phi = lerp(phimin(t), phimax(t), u); side = abs(math.sin(phi))
            ctrl = [ring(phi, 0.095, 0.09, 1.49),
                    ring(phi, 0.25, 0.165, 1.43 - 0.02 * side),
                    ring(phi, 0.33, 0.25, 1.02),
                    ring(phi, 0.37, 0.36, zhem(u))]
            q = catmull(ctrl, t)
            fold = smooth(1.0, 3.0, t) * (0.034 * math.sin(u * 2 * math.pi * 4.3 + 0.5) + 0.012 * math.sin(u * 2 * math.pi * 10.3))
            rad = V((q.x, q.y, 0)).normalized()
            row.append(q + rad * fold)
        P.append(row)
    R = len(P)
    bm = shell_grid(P, 0.007, lambda q: V((q.x, q.y, 0.3)), uv=lambda r, c: (c / C, 1 - ts[r] / 3))
    me = bpy.data.meshes.new("tmp"); bm.to_mesh(me); bm.free()
    n0 = len(p.bm.faces); p.bm.from_mesh(me); bpy.data.meshes.remove(me); p.bm.faces.ensure_lookup_table()
    for fc in p.bm.faces[n0:]: fc.material_index = p.mi({0: M_CLOAK, 1: M_LINING, 2: M_WHITE}[fc.material_index])
    # high collar, open at the front
    P2 = []
    for r in range(5):
        v = r / 4; row = []
        for c in range(25):
            phi = lerp(math.radians(38), math.radians(322), c / 24)
            rad = lerp(0.076, 0.094, v) + 0.006 * (1 - abs(math.cos(phi)))
            row.append(V((math.sin(phi) * rad, -math.cos(phi) * rad * 0.96 + 0.01, lerp(1.455, 1.565, v) - 0.02 * v * (1 - abs(math.cos(phi / 2))))))
        P2.append(row)
    bm = shell_grid(P2, 0.006, lambda q: V((q.x, q.y - 0.01, 0)), uv=lambda r, c: (c / 24, 0.995))
    me = bpy.data.meshes.new("tmp"); bm.to_mesh(me); bm.free()
    n0 = len(p.bm.faces); p.bm.from_mesh(me); bpy.data.meshes.remove(me); p.bm.faces.ensure_lookup_table()
    for fc in p.bm.faces[n0:]: fc.material_index = p.mi({0: M_CLOAK, 1: M_LINING, 2: M_WHITE}[fc.material_index])
    top = P2[-1]
    p.add_bm(tube(top, 0.0035, seg=6), M_SILVER)
    # brooch on the left collarbone holding the cloak
    bc = ring(math.radians(62), 0.12, 0.13, 1.43)
    nb = V((math.sin(math.radians(62)), -math.cos(math.radians(62)), 0.4)).normalized()
    disc = [bc + (V((math.cos(a), 0, math.sin(a))) * 0.024) for a in np.linspace(0, 2 * math.pi, 14, endpoint=False)]
    rot = Quaternion(V((0, 0, 1)), math.radians(62))
    disc = [bc + rot @ (q - bc) for q in disc]
    p.add_bm(tube(disc, 0.005, seg=6, closed=True), M_SILVER)
    p.add_bm(octa(bc + nb * 0.004, V((0, 0, 1)), rot @ V((1, 0, 0)), 0.03, 0.02, 0.014), M_CRYSTAL)
    return p, P, ts


def build_sword(bvh_back):
    p = Part("Sword", [M_DARKMETAL, M_SILVER, M_LEATHER, M_GLOW, M_CRYSTAL])
    L = 0.84
    local = []  # (bmesh, mat) in sword space: blade along +Z from the guard, width X, thickness Y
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
    # glowing energy lines along both faces
    for sy in (-1, 1):
        for sx in (-1, 1):
            pts, nrm = [], []
            for i in range(14):
                t = 0.05 + i / 13 * 0.74; z = t * L
                w = 0.025 * (1 - 0.14 * t); th = 0.0058 * (1 - 0.3 * t); x = sx * w * 0.42
                y = sy * th * (1 - abs(x) / w)
                pts.append(V((x, y, z))); nrm.append(V((sx * th / w, sy, 0)).normalized())
            local.append((sweep(pts, nrm, 0.0022, 0.0006, lift=0.0002, taper=lambda t: 0.4 + 0.6 * math.sin(math.pi * t) ** 0.4), M_GLOW))
        pts = [V((0, sy * 0.0058 * (1 - 0.3 * t), t * L)) for t in np.linspace(0.04, 0.3, 6)]
        local.append((sweep(pts, [V((0, sy, 0))] * 6, 0.003, 0.0006, lift=0.0002), M_GLOW))
    # winged cross-guard
    local.append((box((0, 0, -0.008), (0.056, 0.028, 0.03), bevel=0.004), M_SILVER))
    for sx in (-1, 1):
        pts = [V((sx * (0.022 + 0.085 * t), 0, -0.005 + 0.04 * t ** 2)) for t in np.linspace(0, 1, 9)]
        local.append((sweep(pts, [V((0, 0, 1))] * 9, 0.022, 0.016, taper=lambda t: 1 - 0.7 * t, lift=-0.008), M_SILVER))
        local.append((ellipsoid(pts[-1] + V((0, 0, 0.004)), (0.007, 0.007, 0.007), 8, 6), M_CRYSTAL))
    for sy in (-1, 1):
        local.append((octa(V((0, sy * 0.015, -0.008)), V((0, 0, 1)), V((1, 0, 0)), 0.026, 0.016, 0.008), M_CRYSTAL))
    # grip with silver wire wrap, pommel with crystal
    local.append((tube([V((0, 0, -0.02)), V((0, 0, -0.12)), V((0, 0, -0.215))], 0.0135, seg=10, taper=lambda t: 1 + 0.08 * math.sin(math.pi * t)), M_LEATHER))
    spiral = [V((math.cos(a) * 0.0142, math.sin(a) * 0.0142, -0.025 - a / (2 * math.pi) * 0.022)) for a in np.linspace(0, 2 * math.pi * 8.5, 120)]
    local.append((tube(spiral, 0.0016, seg=4), M_SILVER))
    local.append((ellipsoid((0, 0, -0.235), (0.021, 0.017, 0.024), 12, 8), M_SILVER))
    local.append((octa(V((0, 0, -0.262)), V((0, 0, -1)), V((1, 0, 0)), 0.026, 0.014, 0.014), M_CRYSTAL))
    # place across the back: hilt over the right shoulder, tip toward the left hip, outside the cloak
    ang = math.radians(146)
    rot = Quaternion(V((0, 1, 0)), ang)
    guard = V((-0.135, 0, 1.53)); tip = guard + rot @ V((0, 0, L))
    ys = []
    for t in np.linspace(-0.25, 1.0, 16):
        q = guard.lerp(tip, t) if t >= 0 else guard + (guard - tip).normalized() * (-t) * L
        h = front_cast(bvh_back, q.x, q.z, 1)
        ys.append((t, (h[0].y if h else 0.15) + 0.03))
    yg = max(y - 0 for t, y in ys if t <= 0.2); yt = max(y for t, y in ys if t > 0.8)
    for t, y in ys:   # make sure the straight line clears every sample
        need = y - lerp(yg, yt, max(t, 0))
        if need > 0: yg += need; yt += need
    tip_y = yt; guard_y = yg
    pitch = math.atan2(tip_y - guard_y, L)
    M = Matrix.Translation(V((guard.x, guard_y, guard.z))) @ rot.to_matrix().to_4x4() @ Matrix.Rotation(-pitch, 4, "X")
    for bmx, m in local:
        bmesh.ops.transform(bmx, matrix=M, verts=bmx.verts)
        p.add_bm(bmx, m)
    # two silver clasps on the baldric holding the blade
    return p


# ============================================================================ assemble
print("[bahrom] textures"); build_textures()
print("[bahrom] body")
body = build_body(); head = build_head(); face = build_face(head); hair = build_hair()
jacket = build_jacket(); trousers = build_trousers(); boots = build_boots(); hands = build_hands()
armor = build_armor([jacket.bvh()])
bracers = build_bracers(None); pauldrons = build_pauldrons()
coat = build_coat([trousers.bvh(), jacket.bvh(), armor.bvh()])
belts = build_belts([armor.bvh(), trousers.bvh(), jacket.bvh(), coat.bvh()])
cloak, cloak_grid, cloak_ts = build_cloak()
baldric = build_baldric([armor.bvh(), jacket.bvh(), cloak.bvh(), pauldrons.bvh()])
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
    scn.render.engine = "BLENDER_EEVEE_NEXT"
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
