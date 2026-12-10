"""
Procedural build of OVION's hand-shaped nature props in Blender: oak (+ cherry blossom), pine, rock, berry bush.

Run headless:
    blender -b --factory-startup -P ArtSource/Nature/build_nature.py -- [--preview DIR] [--no-export]

Outputs (unless --no-export):
    Assets/OVION/Models/Nature/<Kind>.fbx    4 variants per kind (objects <Kind>_0 .. <Kind>_3)
    ArtSource/Nature/Nature.blend            editable source scene

Every mesh carries a "Col" vertex colour (sRGB albedo with baked ambient occlusion), which the OVION toon
shader reads (PropsWind / PropsStatic materials). Pivot at the base, 1 unit = 1 metre, Blender Z-up.
Oak variant 3 is the cherry-blossom tree, matching PropMeshFactory's oak/sakura split.
Colours use a natural, realistic palette (olive greens, grey-brown bark) rather than the anime WorldLook one.
"""
import bpy, bmesh, math, random, os, sys
# Distro builds of Blender use the system Python; the FBX exporter needs numpy:
#   python3 -m pip install --target ~/.cache/ovion-blender-pylib numpy
sys.path.append(os.path.expanduser("~/.cache/ovion-blender-pylib"))
from mathutils import Vector as V, Matrix, noise
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.abspath(os.path.join(HERE, "..", ".."))
OUT = os.path.join(PROJECT, "Assets", "OVION", "Models", "Nature")
argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
PREVIEW = argv[argv.index("--preview") + 1] if "--preview" in argv else None
EXPORT = "--no-export" not in argv

bpy.ops.wm.read_factory_settings(use_empty=True)
scn = bpy.context.scene

# ------------------------------------------------------------------ palette (sRGB, from WorldLook.asset)
OAK_BARK = (0.42, 0.28, 0.18)
OAK_LEAF_A, OAK_LEAF_B, OAK_LEAF_SH = (0.42, 0.76, 0.30), (0.58, 0.84, 0.34), (0.14, 0.36, 0.20)
SAK_BARK = (0.32, 0.20, 0.17)
SAK_A, SAK_B, SAK_SH = (1.0, 0.74, 0.86), (1.0, 0.82, 0.90), (0.78, 0.40, 0.58)
PINE_BARK = (0.40, 0.27, 0.18)
PINE_A, PINE_B, PINE_SH = (0.18, 0.48, 0.38), (0.24, 0.55, 0.36), (0.10, 0.30, 0.26)
STONE = (0.58, 0.58, 0.62)
MOSS = (0.36, 0.58, 0.28)
BUSH_A, BUSH_SH = (0.30, 0.62, 0.30), (0.13, 0.36, 0.19)
BERRY = (0.95, 0.22, 0.38)


def lerp(a, b, t): return a + (b - a) * t
def clamp01(x): return min(max(x, 0.0), 1.0)
def mix(c1, c2, t): t = clamp01(t); return tuple(lerp(a, b, t) for a, b in zip(c1, c2))
def scale_c(c, s): return tuple(clamp01(x * s) for x in c)
def smooth(e0, e1, x): t = clamp01((x - e0) / (e1 - e0)); return t * t * (3 - 2 * t)


# ------------------------------------------------------------------ part helpers
class Part:
    """A bmesh plus a colour function f(co, normal) -> sRGB, applied once the part's shape is final."""
    def __init__(self, bm, color_fn, flat=False, ao=1.0):
        self.bm, self.color_fn, self.flat, self.ao = bm, color_fn, flat, ao


def bm_to_mesh(bm, name):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    return me


def mesh_to_bm(me):
    bm = bmesh.new()
    bm.from_mesh(me)
    return bm


def add_ellipsoid(bm, center, radii, subdiv=3):
    tmp = bmesh.new()
    bmesh.ops.create_icosphere(tmp, subdivisions=subdiv, radius=1.0)
    for v in tmp.verts:
        v.co = V((v.co.x * radii[0], v.co.y * radii[1], v.co.z * radii[2])) + V(center)
    me = bm_to_mesh(tmp, "_tmp"); tmp.free()
    bm.from_mesh(me); bpy.data.meshes.remove(me)


def noise_displace(bm, scale, amount, seed):
    off = V((seed * 13.7, seed * 7.1, seed * 3.3))
    bm.normal_update()
    for v in bm.verts:
        n = noise.noise(v.co * scale + off, noise_basis='PERLIN_ORIGINAL')
        v.co += v.normal * n * amount


def decimate(bm, target_tris):
    tris = sum(len(f.verts) - 2 for f in bm.faces)
    if tris <= target_tris: return bm
    me = bm_to_mesh(bm, "_dec"); bm.free()
    ob = bpy.data.objects.new("_dec", me); scn.collection.objects.link(ob)
    d = ob.modifiers.new("d", 'DECIMATE'); d.decimate_type = 'COLLAPSE'; d.ratio = target_tris / tris
    dg = bpy.context.evaluated_depsgraph_get()
    out = bpy.data.meshes.new_from_object(ob.evaluated_get(dg))
    nb = mesh_to_bm(out)
    bpy.data.objects.remove(ob); bpy.data.meshes.remove(me); bpy.data.meshes.remove(out)
    return nb


def remesh(bm, voxel, smooth_iters=0, smooth_factor=0.5, ratio=None, planar_deg=None):
    """Voxel-remesh a bmesh (merges overlapping blobs into one skin), optionally smooth and decimate."""
    me = bm_to_mesh(bm, "_remesh")
    ob = bpy.data.objects.new("_remesh", me)
    scn.collection.objects.link(ob)
    m = ob.modifiers.new("r", 'REMESH'); m.mode = 'VOXEL'; m.voxel_size = voxel; m.adaptivity = 0.0
    if smooth_iters:
        s = ob.modifiers.new("s", 'SMOOTH'); s.iterations = smooth_iters; s.factor = smooth_factor
    if ratio:
        d = ob.modifiers.new("d", 'DECIMATE'); d.decimate_type = 'COLLAPSE'; d.ratio = ratio
    if planar_deg:
        d = ob.modifiers.new("p", 'DECIMATE'); d.decimate_type = 'DISSOLVE'; d.angle_limit = math.radians(planar_deg)
        t = ob.modifiers.new("t", 'TRIANGULATE')
    dg = bpy.context.evaluated_depsgraph_get()
    out = bpy.data.meshes.new_from_object(ob.evaluated_get(dg))
    nb = mesh_to_bm(out)
    bpy.data.objects.remove(ob); bpy.data.meshes.remove(me); bpy.data.meshes.remove(out)
    return nb


def tube(bm, path, radii, sides, twist=0.0, flare=None, cap_top=True, profile=None):
    """Tapered tube along a polyline. flare(i_side) -> radius multiplier on the first ring (root buttresses)."""
    rings = []
    up_prev = V((1, 0, 0))
    for i, p in enumerate(path):
        d = (path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]).normalized()
        side = d.cross(up_prev)
        if side.length < 1e-4: side = d.cross(V((0, 1, 0)))
        side.normalize(); up = side.cross(d).normalized(); up_prev = up
        ring = []
        for k in range(sides):
            a = k / sides * math.tau + twist * i
            r = radii[i]
            if flare is not None and i == 0: r *= flare(k)
            if profile is not None: r *= profile(k)
            ring.append(bm.verts.new(p + (side * math.cos(a) + up * math.sin(a)) * r))
        rings.append(ring)
    for i in range(len(rings) - 1):
        for k in range(sides):
            a, b = rings[i][k], rings[i][(k + 1) % sides]
            c, d = rings[i + 1][(k + 1) % sides], rings[i + 1][k]
            bm.faces.new((d, c, b, a))          # wound so normals face outward
    if cap_top:
        tip = bm.verts.new(path[-1] + (path[-1] - path[-2]).normalized() * radii[-1] * 0.6)
        for k in range(sides):
            bm.faces.new((tip, rings[-1][(k + 1) % sides], rings[-1][k]))
    return rings


def bend_path(start, direction, length, segs, rnd, wiggle=0.25, gravity=0.0):
    pts = [V(start)]
    d = V(direction).normalized()
    step = length / segs
    for i in range(segs):
        d = (d + V((rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.uniform(-0.3, 0.3))) * wiggle + V((0, 0, -gravity))).normalized()
        pts.append(pts[-1] + d * step)
    return pts


# ------------------------------------------------------------------ colour + AO bake
HEMI = []
_r = random.Random(5)
for _ in range(28):
    u, v = _r.random(), _r.random()
    r, th = math.sqrt(u), math.tau * v
    HEMI.append(V((r * math.cos(th), r * math.sin(th), math.sqrt(max(0.0, 1 - u)))))


def finish(parts, name, ao_strength=0.65, ao_dist=1.6):
    """Colour each part, join, bake AO into the vertex colours, return a mesh object."""
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Col")
    for p in parts:
        p.bm.normal_update()
        me = bm_to_mesh(p.bm, "_part")
        nb = bmesh.new(); nb.from_mesh(me); bpy.data.meshes.remove(me)
        nb.normal_update()
        lc = nb.loops.layers.color.new("Col")
        for f in nb.faces:
            f.smooth = not p.flat
            for l in f.loops:
                n = f.normal if p.flat else l.vert.normal
                c = p.color_fn(l.vert.co, n)
                l[lc] = (c[0], c[1], c[2], p.ao)
        me = bm_to_mesh(nb, "_part"); nb.free()
        bm.from_mesh(me); bpy.data.meshes.remove(me)
        p.bm.free()
    col = bm.loops.layers.color["Col"]
    bm.normal_update()
    bvh = BVHTree.FromBMesh(bm)
    ao = {}
    for v in bm.verts:
        n = v.normal
        t = n.orthogonal().normalized(); b = n.cross(t)
        o = v.co + n * 0.03
        hit = 0
        for h in HEMI:
            d = (t * h.x + b * h.y + n * h.z).normalized()
            if bvh.ray_cast(o, d, ao_dist)[0] is not None: hit += 1
        # ground occlusion near the base
        g = 1.0 - 0.35 * (1.0 - smooth(0.0, 0.8, v.co.z))
        ao[v.index] = (1.0 - ao_strength * hit / len(HEMI)) * g
    for f in bm.faces:
        for l in f.loops:
            c = l[col]; a = lerp(1.0, ao[l.vert.index], c[3])
            l[col] = (c[0] * a, c[1] * a, c[2] * a, 1.0)
    me = bm_to_mesh(bm, name); bm.free()
    # Store as an sRGB byte colour attribute (what FBX exports and the toon shader decodes).
    src = me.color_attributes["Col"]
    # bmesh colour layers are byte colours: read the stored sRGB values back as they were written
    # (reading .color would linearise them and the sRGB write below would darken everything a second time)
    vals = [tuple(d.color_srgb) if src.data_type == 'BYTE_COLOR' else tuple(d.color) for d in src.data]
    me.color_attributes.remove(src)
    dst = me.color_attributes.new("Col", 'BYTE_COLOR', 'CORNER')
    for d, c in zip(dst.data, vals): d.color_srgb = c
    me.color_attributes.active_color = dst
    me.validate(); me.update()
    ob = bpy.data.objects.new(name, me)
    scn.collection.objects.link(ob)
    return ob


# ------------------------------------------------------------------ realistic palette (sRGB)
# Natural, less saturated colours than the anime WorldLook palette: olive greens, grey-brown bark.
OAK_BARK = (0.42, 0.36, 0.29)
OAK_LEAF = ((0.38, 0.56, 0.22), (0.54, 0.66, 0.27)); OAK_LEAF_SH = (0.17, 0.28, 0.11); OAK_WARM = (0.62, 0.64, 0.32)
SAK_BARK = (0.27, 0.21, 0.19)
SAK = ((0.95, 0.80, 0.85), (0.99, 0.89, 0.91)); SAK_SH = (0.66, 0.46, 0.52); SAK_WARM = (1.0, 0.95, 0.94)
PINE_BARK = (0.40, 0.25, 0.17)
PINE_A, PINE_B, PINE_SH = (0.22, 0.40, 0.24), (0.29, 0.46, 0.25), (0.10, 0.20, 0.12)
PINE_TIP = (0.45, 0.56, 0.30)
MOSS = (0.30, 0.38, 0.16)
BUSH_LEAF = ((0.30, 0.48, 0.21), (0.40, 0.56, 0.25)); BUSH_SH = (0.13, 0.23, 0.10); BUSH_WARM = (0.55, 0.6, 0.3)
BERRY = (0.68, 0.07, 0.14)


# ------------------------------------------------------------------ natural growth helpers
def rotate_toward(d, axis_angle_deg, rnd, up_bias=0.0):
    """A direction deviating from d by about axis_angle_deg in a random azimuth, nudged upward by up_bias."""
    d = V(d).normalized()
    t = d.orthogonal().normalized(); b = d.cross(t)
    az = rnd.uniform(0, math.tau)
    a = math.radians(axis_angle_deg * rnd.uniform(0.7, 1.2))
    nd = d * math.cos(a) + (t * math.cos(az) + b * math.sin(az)) * math.sin(a)
    return (nd + V((0, 0, up_bias))).normalized()


def grow(bm, start, direction, length, radius, depth, rnd, tips, spread=40.0, up_bias=0.25, gravity=0.0,
         children=(2, 3), sides=(10, 7, 5, 4), kids_from=0.45):
    """Recursive branching: each limb is a bent tapered tube, children sprout along its upper part.
    Leaf clumps go on the tips (tips list gets (position, direction, depth))."""
    segs = 5 if depth >= 2 else 3
    path = bend_path(start, direction, length, segs, rnd, wiggle=0.14, gravity=gravity)
    r_end = radius * 0.55
    tube(bm, path, [lerp(radius, r_end, k / segs) for k in range(segs + 1)], sides[min(3, 3 - depth)] if depth < 3 else sides[0])
    if depth == 0:
        tips.append((path[-1], (path[-1] - path[-2]).normalized(), depth))
        return
    n = rnd.randint(*children)
    for c in range(n):
        u = lerp(kids_from, 1.0, (c + rnd.uniform(0.2, 0.8)) / n)
        idx = min(segs, max(1, int(round(u * segs))))
        p = path[idx]
        pd = (path[min(idx + 1, segs)] - path[idx - 1]).normalized()
        cd = rotate_toward(pd, spread, rnd, up_bias)
        grow(bm, p, cd, length * rnd.uniform(0.55, 0.75), r_end * rnd.uniform(0.75, 0.95), depth - 1, rnd, tips,
             spread, up_bias, gravity, children, sides, kids_from)
    # the limb itself continues past its last child
    tips.append((path[-1], (path[-1] - path[-2]).normalized(), depth))


def clumps_mesh(centers, rnd, voxel, tris, leaf_noise=0.07, seed=0, smooth_iters=2):
    """Leaf clumps (irregular ellipsoids) merged where they touch, then roughened with fine noise so the
    surface reads as foliage rather than a smooth balloon."""
    bm = bmesh.new()
    for (p, s, squash) in centers:
        add_ellipsoid(bm, p, (s * rnd.uniform(0.85, 1.15), s * rnd.uniform(0.85, 1.15), s * squash), 2)
    noise_displace(bm, 2.2 / max(0.3, centers[0][1]), 0.18 * centers[0][1], seed)
    bm = remesh(bm, voxel, smooth_iters=smooth_iters, smooth_factor=0.5)
    # fine leafy breakup: two noise octaves along the normal
    bm.normal_update()
    off = V((seed * 3.1, seed * 1.7, seed * 5.3))
    for v in bm.verts:
        n1 = noise.noise(v.co * 3.2 + off)
        n2 = noise.noise(v.co * 7.5 + off * 2.0)
        v.co += v.normal * (n1 * leaf_noise + n2 * leaf_noise * 0.45)
    return decimate(bm, tris)


def foliage_color_fn(clumps, palette, sh, lo, hi, warm, seed):
    """Per-clump hue (nearest clump centre), darker toward the inside and bottom, sun-warmed on top."""
    tints = []
    r = random.Random(seed)
    for _ in clumps:
        tints.append(mix(palette[0], palette[1], r.random()))
    cs = [c[0] for c in clumps]

    def f(co, n):
        best, bd = 0, 1e9
        for k, c in enumerate(cs):
            d = (co - c).length_squared
            if d < bd: bd, best = d, k
        base = tints[best]
        h = clamp01((co.z - lo) / max(0.01, hi - lo))
        c = mix(sh, base, 0.35 + 0.65 * smooth(0.0, 0.8, h))
        c = mix(c, warm, smooth(0.45, 1.0, n.z) * smooth(0.4, 1.0, h) * 0.35)
        c = mix(c, sh, smooth(-0.2, -0.8, n.z) * 0.45)
        k = noise.noise(co * 2.4 + V((seed, 0, 0)))
        return scale_c(c, 1.0 + 0.1 * k)
    return f


def bark_color_fn(bark, seed):
    def f(co, n):
        # vertical fissures + lichen-grey patches + dark damp base
        fis = noise.noise(V((co.x * 9.0, co.y * 9.0, co.z * 0.9)) + V((seed, 0, 0)))
        c = scale_c(bark, 0.9 + 0.25 * fis)
        lic = smooth(0.25, 0.55, noise.noise(co * 1.8 + V((0, seed, 0))))
        c = mix(c, (0.55, 0.55, 0.5), lic * 0.3)
        return mix(c, scale_c(bark, 0.7), smooth(0.5, 0.0, co.z) * 0.35)
    return f


# ------------------------------------------------------------------ oak / sakura
def build_oak(i, sakura=False):
    rnd = random.Random(100 + i)
    bark = SAK_BARK if sakura else OAK_BARK
    tb = bmesh.new()
    tips = []
    # trunk: one bent limb with root flare; main limbs split off the top third
    h = rnd.uniform(2.3, 2.9) if not sakura else rnd.uniform(1.8, 2.3)
    lean = V((rnd.uniform(-0.2, 0.2), rnd.uniform(-0.2, 0.2), 1.0))
    trunk = bend_path((0, 0, -0.35), lean, h + 0.35, 5, rnd, wiggle=0.1)
    lobes = rnd.randint(4, 6)
    tube(tb, trunk, [lerp(0.38, 0.24, k / 5) for k in range(6)], 12, twist=0.06,
         flare=lambda k: 1.15 + 0.6 * max(0.0, math.cos(k / 12 * math.tau * lobes / 2)) ** 3)
    n_main = rnd.randint(3, 4) if not sakura else rnd.randint(4, 5)
    az0 = rnd.uniform(0, math.tau)
    for m in range(n_main):
        az = az0 + m / n_main * math.tau + rnd.uniform(-0.35, 0.35)
        upz = rnd.uniform(0.9, 1.6) if not sakura else rnd.uniform(0.35, 0.7)
        d = V((math.cos(az), math.sin(az), upz)).normalized()
        start = trunk[rnd.randint(3, 5)]
        L = rnd.uniform(1.5, 2.0) * (1.25 if sakura else 1.0)
        grow(tb, start, d, L, 0.17, 2, rnd, tips, spread=38 if not sakura else 45,
             up_bias=0.3 if not sakura else 0.12, gravity=0.0 if not sakura else 0.05, children=(2, 4))
    tb = decimate(tb, 900)
    parts = [Part(tb, bark_color_fn(bark, i), ao=0.5)]

    # leaf clumps on the branch tips (+ a few filling the inner crown), so the crown follows the branches
    clumps = []
    for (p, d, depth) in tips:
        s = rnd.uniform(0.48, 0.7) * (1.0 if depth == 0 else 1.2)
        if sakura: s *= 1.05
        clumps.append((p + d * s * 0.35 + V((0, 0, s * 0.15)), s, 0.62 if sakura else 0.8))
    cen = sum((c[0] for c in clumps), V()) / len(clumps)
    for _ in range(4):
        q = cen + V((rnd.uniform(-0.7, 0.7), rnd.uniform(-0.7, 0.7), rnd.uniform(-0.1, 0.5)))
        clumps.append((q, rnd.uniform(0.8, 1.0), 0.75))
    lo = min(c[0].z - c[1] for c in clumps); hi = max(c[0].z + c[1] for c in clumps)
    leaves = clumps_mesh(clumps, rnd, 0.09, 2200, leaf_noise=0.09 if not sakura else 0.07, seed=i + 20)
    if sakura:
        fn = foliage_color_fn(clumps, SAK, SAK_SH, lo, hi, SAK_WARM, i + 5)
    else:
        fn = foliage_color_fn(clumps, OAK_LEAF, OAK_LEAF_SH, lo, hi, OAK_WARM, i + 5)
    parts.append(Part(leaves, fn))
    return finish(parts, f"Oak_{i}", ao_strength=0.5, ao_dist=1.3)


# ------------------------------------------------------------------ pine
def build_pine(i):
    rnd = random.Random(200 + i)
    h = rnd.uniform(5.2, 6.6)
    tb = bmesh.new()
    path = bend_path((0, 0, -0.3), (rnd.uniform(-0.04, 0.04), rnd.uniform(-0.04, 0.04), 1), h + 0.1, 6, rnd, wiggle=0.03)
    tube(tb, path, [lerp(0.3, 0.05, k / 6) for k in range(7)], 9, flare=lambda k: 1.2 + 0.35 * (k % 3 == 0))
    parts = [Part(tb, bark_color_fn(PINE_BARK, i + 9), ao=0.4)]

    # whorls of drooping boughs; each bough is a flattened, tapered, bent leaf mass
    boughs = bmesh.new()
    bough_info = []
    y = h * rnd.uniform(0.14, 0.2)
    while y < h * 0.93:
        u = (y / h - 0.15) / 0.8
        L = lerp(2.1, 0.45, clamp01(u)) * rnd.uniform(0.85, 1.12)
        n = rnd.randint(5, 7) if u < 0.7 else rnd.randint(3, 5)
        az0 = rnd.uniform(0, math.tau)
        for k in range(n):
            if rnd.random() < 0.12 and u < 0.6: continue          # a missing bough here and there
            az = az0 + k / n * math.tau + rnd.uniform(-0.3, 0.3)
            d = V((math.cos(az), math.sin(az), 0))
            Lk = L * rnd.uniform(0.8, 1.1)
            tmp = bmesh.new()
            bmesh.ops.create_icosphere(tmp, subdivisions=2, radius=1.0)
            droop = rnd.uniform(0.25, 0.45) * Lk
            side = V((-d.y, d.x, 0))
            for v in tmp.verts:
                x = (v.co.x + 1) * 0.5                                # 0 at trunk .. 1 at tip
                w = math.sin(math.pi * min(1.0, x * 0.92 + 0.08)) ** 0.7  # wider in the middle, pointed tip
                lat = v.co.y * 0.3 * Lk * (0.3 + 0.7 * w)
                thick = v.co.z * 0.13 * Lk * (0.4 + 0.6 * w)
                along = x * Lk
                z = y + thick - droop * x * x + 0.12 * Lk * x * (1 - x)
                v.co = d * along + side * lat + V((0, 0, z))
            me = bm_to_mesh(tmp, "_b"); tmp.free(); boughs.from_mesh(me); bpy.data.meshes.remove(me)
            bough_info.append((y, Lk))
        y += rnd.uniform(0.36, 0.5) * lerp(1.0, 0.75, clamp01(u))
    # leader on top
    tmp = bmesh.new()
    bmesh.ops.create_cone(tmp, cap_ends=True, segments=6, radius1=0.16, radius2=0.0, depth=0.9)
    for v in tmp.verts: v.co.z += h * 0.93 + 0.3
    me = bm_to_mesh(tmp, "_l"); tmp.free(); boughs.from_mesh(me); bpy.data.meshes.remove(me)
    noise_displace(boughs, 4.0, 0.09, i * 7)
    boughs = decimate(boughs, 2300)
    top_c = mix(PINE_A, PINE_B, rnd.random())
    tip_c = mix(top_c, PINE_TIP, 0.6)                     # fresh lighter growth at the tips

    def f(co, n, h=h):
        d = math.hypot(co.x, co.y)
        u = co.z / h
        reach = lerp(2.1, 0.45, clamp01((u - 0.15) / 0.8)) + 0.01
        x = clamp01(d / reach)
        c = mix(PINE_SH, top_c, 0.35 + 0.5 * x + 0.2 * u)
        c = mix(c, tip_c, smooth(0.7, 1.0, x) * 0.6)
        c = mix(c, PINE_SH, smooth(-0.1, -0.7, n.z) * 0.6)
        k = noise.noise(co * 2.0 + V((i, 0, 0)))
        return scale_c(c, 1.0 + 0.09 * k)
    parts.append(Part(boughs, f, ao=0.75))
    return finish(parts, f"Pine_{i}", ao_strength=0.4, ao_dist=0.9)


# ------------------------------------------------------------------ rock
def build_rock(i):
    rnd = random.Random(300 + i)
    bm = bmesh.new()
    add_ellipsoid(bm, (0, 0, 0.25), (1.3, 1.05, 0.85), 3)
    for k in range(rnd.randint(1, 2)):
        a = rnd.uniform(0, math.tau)
        s = rnd.uniform(0.5, 0.75)
        add_ellipsoid(bm, (math.cos(a) * 0.9, math.sin(a) * 0.75, s * 0.15), (s, s * 0.85, s * 0.7), 3)
    noise_displace(bm, 0.8, 0.28, i * 3)
    noise_displace(bm, 2.4, 0.08, i * 3 + 1)
    # sedimentary layering: pull heights toward terraces on a slightly tilted plane
    tilt = V((rnd.uniform(-0.15, 0.15), rnd.uniform(-0.15, 0.15), 1)).normalized()
    step = rnd.uniform(0.16, 0.24)
    for v in bm.verts:
        hgt = v.co.dot(tilt)
        q = math.floor(hgt / step) * step + step * smooth(0.25, 0.75, (hgt % step) / step)
        v.co += tilt * (q - hgt) * 0.75
    bm = remesh(bm, 0.07, smooth_iters=1, smooth_factor=0.4)
    bm = decimate(bm, 700)
    for v in bm.verts:
        if v.co.z < -0.45: v.co.z = -0.45
    mossy = i in (1, 2)

    def f(co, n):
        s = noise.noise(co * 1.5 + V((i * 5, 0, 0)))
        c = mix((0.56, 0.55, 0.57), (0.64, 0.6, 0.55), smooth(-0.4, 0.4, s))   # cool and warm greys
        c = scale_c(c, 0.92 + 0.12 * noise.noise(co * 6.0))
        c = mix(c, scale_c(c, 1.15), smooth(0.5, 0.95, n.z) * 0.5)
        lichen = smooth(0.45, 0.6, noise.noise(co * 4.5 + V((0, i * 7, 0))))
        c = mix(c, (0.78, 0.76, 0.55), lichen * 0.45)
        c = mix(c, (0.36, 0.3, 0.24), smooth(0.0, -0.4, co.z) * 0.5)          # damp soil line
        if mossy:
            m = smooth(0.5, 0.85, n.z) * smooth(-0.25, 0.25, noise.noise(co * 1.2 + V((0, i * 3, 0))))
            c = mix(c, mix(MOSS, (0.48, 0.62, 0.3), noise.noise(co * 5) * 0.5 + 0.5), m)
        return c
    return finish([Part(bm, f, flat=True)], f"Rock_{i}", ao_strength=0.45, ao_dist=0.7)


# ------------------------------------------------------------------ berry bush
def build_bush(i):
    rnd = random.Random(400 + i)
    tb = bmesh.new()
    tips = []
    for s in range(rnd.randint(4, 6)):
        az = rnd.uniform(0, math.tau)
        d = V((math.cos(az) * 0.6, math.sin(az) * 0.6, 1.0)).normalized()
        grow(tb, (rnd.uniform(-0.1, 0.1), rnd.uniform(-0.1, 0.1), -0.1), d, rnd.uniform(0.6, 0.85), 0.045, 1, rnd,
             tips, spread=40, up_bias=0.1, children=(1, 2), sides=(5, 5, 4, 4))
    clumps = [(p + d * 0.1, rnd.uniform(0.32, 0.45), 0.8) for (p, d, _) in tips]
    clumps.append((V((0, 0, 0.35)), 0.5, 0.75))
    leaves = clumps_mesh(clumps, rnd, 0.06, 1600, leaf_noise=0.045, seed=i + 70)
    for v in leaves.verts:
        if v.co.z < -0.05: v.co.z = -0.05
    lo = -0.05; hi = max(c[0].z + c[1] for c in clumps)
    parts = [Part(tb, bark_color_fn(OAK_BARK, i), ao=0.3),
             Part(leaves, foliage_color_fn(clumps, BUSH_LEAF, BUSH_SH, lo, hi, BUSH_WARM, i))]
    leaves.normal_update()
    bvh = BVHTree.FromBMesh(leaves)
    berries = bmesh.new()
    c0 = V((0, 0, 0.45))
    placed = 0
    for _ in range(120):
        if placed >= 9: break
        a = rnd.uniform(0, math.tau); el = rnd.uniform(0.0, 0.8)
        d = V((math.cos(a) * math.cos(el), math.sin(a) * math.cos(el), math.sin(el)))
        hit = bvh.ray_cast(c0 + d * 3.0, -d, 5.0)
        if hit[0] is None: continue
        for b in range(rnd.randint(3, 5)):                              # small clusters, like real berries
            s = rnd.uniform(0.045, 0.065)
            off = V((rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.uniform(-1, 0.3))) * 0.07
            add_ellipsoid(berries, hit[0] + hit[1] * 0.02 + off, (s, s, s), 1)
        placed += 1

    def bf(co, n):
        return mix(scale_c(BERRY, 0.65), mix(BERRY, (1, 0.75, 0.75), 0.25), smooth(-0.3, 0.9, n.z))
    parts.append(Part(berries, bf, ao=0.5))
    return finish(parts, f"Bush_{i}", ao_strength=0.45, ao_dist=0.6)


# ------------------------------------------------------------------ fiber plant (wild grass / sedge clump)
def blade(bm, base, direction, length, width, rnd, segs=5, gravity=0.35):
    """A two-sided curved grass blade (separate front/back faces so it is visible from both sides)."""
    d = V(direction).normalized()
    side = d.cross(V((0, 0, 1)))
    if side.length < 1e-3: side = V((1, 0, 0))
    side.normalize()
    pts = [V(base)]
    for k in range(segs):
        d = (d + V((0, 0, -gravity / segs)) + V((rnd.uniform(-1, 1), rnd.uniform(-1, 1), 0)) * 0.03).normalized()
        pts.append(pts[-1] + d * length / segs)
    for face_dir in (1, -1):
        rows = []
        for k, p in enumerate(pts):
            w = width * (1 - k / segs) ** 0.8 * (0.6 + 0.4 * math.sin(math.pi * min(1, k / segs + 0.25)))
            if k == segs: rows.append([bm.verts.new(p)])
            else: rows.append([bm.verts.new(p - side * w), bm.verts.new(p + side * w)])
        for k in range(segs):
            a = rows[k]; b = rows[k + 1]
            if len(b) == 1:
                f = (a[0], a[1], b[0]) if face_dir > 0 else (a[1], a[0], b[0])
            else:
                f = (a[0], a[1], b[1], b[0]) if face_dir > 0 else (a[1], a[0], b[0], b[1])
            bm.faces.new(f)
    return pts[-1]


def build_fiber(i):
    rnd = random.Random(500 + i)
    bm = bmesh.new()
    heads = bmesh.new()
    n = rnd.randint(22, 30)
    for k in range(n):
        az = rnd.uniform(0, math.tau)
        lean = rnd.uniform(0.15, 0.75)
        d = V((math.cos(az) * lean, math.sin(az) * lean, 1.0))
        L = rnd.uniform(0.7, 1.35)
        tip = blade(bm, (math.cos(az) * rnd.uniform(0, 0.12), math.sin(az) * rnd.uniform(0, 0.12), -0.05), d, L,
                    rnd.uniform(0.018, 0.03), rnd, gravity=lean * 0.9)
    for k in range(rnd.randint(3, 5)):                    # seed stalks with tan heads
        az = rnd.uniform(0, math.tau)
        d = V((math.cos(az) * 0.15, math.sin(az) * 0.15, 1.0))
        tip = blade(bm, (0, 0, -0.05), d, rnd.uniform(1.2, 1.55), 0.008, rnd, gravity=0.1)
        add_ellipsoid(heads, tip + V((0, 0, 0.05)), (0.035, 0.035, 0.11), 1)

    def f(co, n):
        t = clamp01(co.z / 1.2)
        c = mix((0.32, 0.43, 0.18), (0.55, 0.63, 0.30), t)
        c = mix(c, (0.68, 0.62, 0.36), smooth(0.6, 1.0, t) * 0.7)   # dry, straw-coloured tips
        return scale_c(c, 1.0 + 0.12 * noise.noise(co * 6.0 + V((i, 0, 0))))
    return finish([Part(bm, f, ao=0.6), Part(heads, lambda co, n: (0.62, 0.52, 0.34), ao=0.3)],
                  f"Fiber_{i}", ao_strength=0.3, ao_dist=0.35)


# ------------------------------------------------------------------ cactus (saguaro)
def build_cactus(i):
    rnd = random.Random(600 + i)
    bm = bmesh.new()
    ribs = rnd.choice((10, 12))
    prof = lambda k: 1.0 + 0.09 * math.cos(k / 24 * math.tau * ribs)
    h = rnd.uniform(2.2, 2.9)
    r0 = rnd.uniform(0.22, 0.27)
    path = bend_path((0, 0, -0.2), (0, 0, 1), h, 8, rnd, wiggle=0.02)
    radii = [r0 * (1.0 - 0.15 * (k / 8) ** 3) for k in range(9)]
    tube(bm, path, radii, 24, profile=prof, cap_top=False)
    add_ellipsoid(bm, path[-1], (radii[-1] * 1.02, radii[-1] * 1.02, radii[-1] * 0.8), 2)
    for a in range(rnd.randint(1, 3) if i != 3 else 0):
        az = rnd.uniform(0, math.tau)
        out = V((math.cos(az), math.sin(az), 0))
        z0 = rnd.uniform(0.35, 0.6) * h
        ra = r0 * rnd.uniform(0.55, 0.7)
        L = rnd.uniform(0.35, 0.5)
        up = rnd.uniform(0.5, 1.0)
        pts = [V((0, 0, z0)) + out * r0 * 0.3]
        for k in range(1, 4):                                  # out, then bending upward
            t = k / 3
            pts.append(pts[0] + out * L * math.sin(t * math.pi / 2) + V((0, 0, L * 0.6 * (1 - math.cos(t * math.pi / 2)))))
        for k in range(1, 4):
            pts.append(pts[3] + V((0, 0, up * k / 3)))
        tube(bm, pts, [ra] * len(pts), 16, profile=lambda k: 1.0 + 0.09 * math.cos(k / 16 * math.tau * 8), cap_top=False)
        add_ellipsoid(bm, pts[-1], (ra, ra, ra * 0.8), 2)

    def f(co, n):
        ang = math.atan2(co.y, co.x)
        groove = 0.5 + 0.5 * math.cos(ang * ribs)
        c = mix((0.24, 0.34, 0.20), (0.36, 0.47, 0.27), groove)
        c = mix(c, (0.58, 0.58, 0.40), smooth(0.85, 1.0, n.z) * 0.4)      # sun-bleached tops
        spines = smooth(0.62, 0.7, noise.noise(co * 22.0))
        c = mix(c, (0.85, 0.82, 0.68), spines * 0.5)
        return mix(c, (0.42, 0.36, 0.26), smooth(0.25, -0.1, co.z) * 0.6)
    return finish([Part(bm, f)], f"Cactus_{i}", ao_strength=0.45, ao_dist=0.6)


# ------------------------------------------------------------------ rock shapes shared by iron vein / pebbles
def rock_shape(rnd, i, size=1.0, tris=700, extra=(1, 2)):
    bm = bmesh.new()
    add_ellipsoid(bm, (0, 0, 0.25 * size), (1.3 * size, 1.05 * size, 0.85 * size), 3)
    for k in range(rnd.randint(*extra)):
        a = rnd.uniform(0, math.tau)
        s = rnd.uniform(0.5, 0.75) * size
        add_ellipsoid(bm, (math.cos(a) * 0.9 * size, math.sin(a) * 0.75 * size, s * 0.15), (s, s * 0.85, s * 0.7), 3)
    noise_displace(bm, 0.8 / size, 0.28 * size, i * 3)
    noise_displace(bm, 2.4 / size, 0.08 * size, i * 3 + 1)
    bm = remesh(bm, 0.07 * size, smooth_iters=1, smooth_factor=0.4)
    bm = decimate(bm, tris)
    for v in bm.verts:
        if v.co.z < -0.45 * size: v.co.z = -0.45 * size
    return bm


def build_iron(i):
    rnd = random.Random(700 + i)
    bm = rock_shape(rnd, i + 40)
    bm.normal_update()
    bvh = BVHTree.FromBMesh(bm)
    ore = bmesh.new()
    spots = []
    for _ in range(60):
        if len(spots) >= 9: break
        a = rnd.uniform(0, math.tau); el = rnd.uniform(-0.1, 0.9)
        d = V((math.cos(a) * math.cos(el), math.sin(a) * math.cos(el), math.sin(el)))
        hit = bvh.ray_cast(V((0, 0, 0.3)) + d * 4.0, -d, 6.0)
        if hit[0] is None: continue
        s = rnd.uniform(0.12, 0.22)
        add_ellipsoid(ore, hit[0], (s, s * 0.8, s * 0.6), 1)
        spots.append(hit[0])
    noise_displace(ore, 6.0, 0.03, i)

    def f(co, n):
        s = noise.noise(co * 1.5 + V((i * 5, 0, 0)))
        c = mix((0.45, 0.43, 0.43), (0.52, 0.47, 0.42), smooth(-0.4, 0.4, s))
        d = min((co - p).length for p in spots) if spots else 9
        rust = smooth(0.55, 0.15, d) * (0.6 + 0.4 * noise.noise(co * 5.0))
        c = mix(c, (0.55, 0.30, 0.15), clamp01(rust))                       # rusty halo around the ore
        streak = smooth(0.3, 0.5, noise.noise(V((co.x * 2, co.y * 2, co.z * 8))))
        c = mix(c, (0.5, 0.32, 0.2), streak * 0.25)
        return mix(c, (0.34, 0.29, 0.24), smooth(0.0, -0.4, co.z) * 0.5)

    def of(co, n):
        return mix((0.24, 0.24, 0.27), (0.55, 0.55, 0.6), smooth(0.2, 0.9, n.z))  # dark metallic, glinting tops
    return finish([Part(bm, f, flat=True), Part(ore, of, flat=True, ao=0.4)], f"Iron_{i}", ao_strength=0.45, ao_dist=0.7)


def build_pebbles(i):
    rnd = random.Random(800 + i)
    parts = []
    for k in range(rnd.randint(5, 8)):
        a = rnd.uniform(0, math.tau); r = rnd.uniform(0, 0.55)
        s = rnd.uniform(0.12, 0.26)
        bm = bmesh.new()
        add_ellipsoid(bm, (0, 0, 0), (s * rnd.uniform(1.1, 1.5), s, s * rnd.uniform(0.5, 0.75)), 2)
        noise_displace(bm, 3.0 / s * 0.3, s * 0.15, i * 20 + k)
        rot = Matrix.Rotation(rnd.uniform(0, math.tau), 3, 'Z') @ Matrix.Rotation(rnd.uniform(-0.3, 0.3), 3, 'X')
        off = V((math.cos(a) * r, math.sin(a) * r, s * 0.35))
        for v in bm.verts: v.co = rot @ v.co + off
        tint = mix((0.55, 0.54, 0.55), (0.66, 0.61, 0.52), rnd.random())

        def f(co, n, tint=tint):
            c = scale_c(tint, 0.9 + 0.15 * noise.noise(co * 9.0))
            return mix(c, (0.38, 0.33, 0.27), smooth(0.08, -0.02, co.z) * 0.6)
        parts.append(Part(bm, f))
    return finish(parts, f"Pebbles_{i}", ao_strength=0.5, ao_dist=0.3)


# ------------------------------------------------------------------ quartz crystal cluster
def build_crystal(i):
    rnd = random.Random(900 + i)
    base = rock_shape(rnd, i + 80, size=0.55, tris=300)
    bm = bmesh.new()
    n = rnd.randint(6, 9)
    for k in range(n):
        main = k == 0
        az = rnd.uniform(0, math.tau)
        tilt = 0 if main else rnd.uniform(18, 45)
        d = V((math.sin(math.radians(tilt)) * math.cos(az), math.sin(math.radians(tilt)) * math.sin(az),
               math.cos(math.radians(tilt))))
        L = rnd.uniform(1.6, 2.1) if main else rnd.uniform(0.5, 1.2)
        r = 0.2 if main else rnd.uniform(0.07, 0.14)
        start = V((math.cos(az) * (0 if main else rnd.uniform(0.1, 0.35)),
                   math.sin(az) * (0 if main else rnd.uniform(0.1, 0.35)), 0.05))
        body = [start - d * 0.3, start + d * L * 0.78]
        rings = tube(bm, body, [r, r * 0.95], 6, cap_top=False)
        apex = bm.verts.new(start + d * L)
        for j in range(6):
            bm.faces.new((apex, rings[-1][(j + 1) % 6], rings[-1][j]))
    tints = [(0.80, 0.88, 0.96), (0.84, 0.78, 0.96), (0.90, 0.92, 0.95), (0.76, 0.86, 0.92)]
    tint = tints[i % 4]

    def f(co, n):
        c = mix(scale_c(tint, 0.55), tint, smooth(0.0, 1.2, co.z))
        facet = 0.5 + 0.5 * math.sin((n.x * 3.1 + n.y * 2.3) * 2.0)
        return scale_c(c, 0.9 + 0.2 * facet)

    def bf(co, n):
        return mix((0.40, 0.38, 0.40), (0.52, 0.50, 0.50), smooth(-0.3, 0.6, n.z))
    return finish([Part(base, bf, flat=True, ao=0.6), Part(bm, f, flat=True, ao=0.35)], f"Crystal_{i}",
                  ao_strength=0.4, ao_dist=0.5)


# ------------------------------------------------------------------ mystic tree (ancient silver-barked willow)
def build_mystic(i):
    rnd = random.Random(1000 + i)
    tb = bmesh.new()
    tips = []
    h = rnd.uniform(2.4, 3.0)
    trunk = bend_path((0, 0, -0.35), (rnd.uniform(-0.3, 0.3), rnd.uniform(-0.3, 0.3), 1), h, 6, rnd, wiggle=0.18)
    tube(tb, trunk, [lerp(0.4, 0.22, k / 6) for k in range(7)], 12, twist=0.25,
         flare=lambda k: 1.2 + 0.7 * max(0.0, math.cos(k / 12 * math.tau * 2.5)) ** 4)
    for m in range(rnd.randint(4, 5)):
        az = m / 4.5 * math.tau + rnd.uniform(-0.4, 0.4)
        d = V((math.cos(az), math.sin(az), rnd.uniform(0.9, 1.4))).normalized()
        grow(tb, trunk[rnd.randint(4, 6)], d, rnd.uniform(1.0, 1.3), 0.15, 2, rnd, tips, spread=30, up_bias=0.25,
             gravity=0.08, children=(2, 3))
    tb = decimate(tb, 900)
    clumps = []
    for (p, d, depth) in tips:                               # drooping, curtain-like foliage
        s = rnd.uniform(0.45, 0.65)
        clumps.append((p + V((0, 0, -s * 0.5)), s, 1.6))
    lo = min(c[0].z - c[1] * 1.6 for c in clumps); hi = max(c[0].z + c[1] for c in clumps)
    leaves = clumps_mesh(clumps, rnd, 0.09, 2200, leaf_noise=0.08, seed=i + 90)
    fn = foliage_color_fn(clumps, ((0.40, 0.55, 0.62), (0.55, 0.54, 0.70)), (0.13, 0.17, 0.24), lo, hi,
                          (0.80, 0.86, 0.95), i + 9)
    fruit = bmesh.new()
    for k in range(6):
        p, d, _ = tips[rnd.randrange(len(tips))]
        add_ellipsoid(fruit, p + V((0, 0, -0.9)), (0.09, 0.09, 0.11), 1)

    def bf(co, n):
        c = bark_color_fn((0.56, 0.54, 0.58), i)(co, n)
        return c
    return finish([Part(tb, bf, ao=0.5), Part(leaves, fn), Part(fruit, lambda co, n: (1.0, 0.93, 0.62), ao=0.1)],
                  f"Mystic_{i}", ao_strength=0.5, ao_dist=1.2)


# ------------------------------------------------------------------ build all
kinds = {
    "Oak": [build_oak(0), build_oak(1), build_oak(2), build_oak(3, sakura=True)],
    "Pine": [build_pine(k) for k in range(4)],
    "Rock": [build_rock(k) for k in range(4)],
    "Bush": [build_bush(k) for k in range(4)],
    "Fiber": [build_fiber(k) for k in range(4)],
    "Cactus": [build_cactus(k) for k in range(4)],
    "Iron": [build_iron(k) for k in range(4)],
    "Pebbles": [build_pebbles(k) for k in range(4)],
    "Crystal": [build_crystal(k) for k in range(4)],
    "Mystic": [build_mystic(k) for k in range(4)],
}
ONLY = argv[argv.index("--only") + 1].split(",") if "--only" in argv else None
for name, obs in kinds.items():
    tris = sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in obs)
    print(f"[nature] {name}: {len(obs)} variants, {tris // len(obs)} tris avg")

if EXPORT:
    os.makedirs(OUT, exist_ok=True)
    for name, obs in kinds.items():
        bpy.ops.object.select_all(action='DESELECT')
        for o in obs: o.select_set(True)
        bpy.context.view_layer.objects.active = obs[0]
        bpy.ops.export_scene.fbx(
            filepath=os.path.join(OUT, name + ".fbx"), use_selection=True, object_types={'MESH'},
            apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', bake_space_transform=True,
            axis_forward='-Z', axis_up='Y', mesh_smooth_type='OFF', use_mesh_modifiers=True,
            colors_type='SRGB', add_leaf_bones=False, bake_anim=False, path_mode='STRIP')
        print("[nature] wrote", name + ".fbx")
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "Nature.blend"), compress=True)

# ------------------------------------------------------------------ preview render
if PREVIEW:
    os.makedirs(PREVIEW, exist_ok=True)
    mat = bpy.data.materials.new("VC"); mat.use_nodes = True
    nt = mat.node_tree; bsdf = nt.nodes["Principled BSDF"]
    attr = nt.nodes.new("ShaderNodeVertexColor"); attr.layer_name = "Col"
    nt.links.new(attr.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.85
    for obs in kinds.values():
        for o in obs: o.data.materials.append(mat)
    # ground
    bpy.ops.mesh.primitive_plane_add(size=80, location=(0, 0, 0))
    g = bpy.context.active_object
    gm = bpy.data.materials.new("G"); gm.use_nodes = True
    gm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.16, 0.36, 0.09, 1)
    g.data.materials.append(gm)
    sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", 'SUN'))
    sun.data.energy = 4.0; sun.data.angle = math.radians(3)
    sun.rotation_euler = (math.radians(50), 0, math.radians(20)); scn.collection.objects.link(sun)
    world = bpy.data.worlds.new("W"); scn.world = world; world.use_nodes = True
    world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.45, 0.65, 1.0, 1)
    world.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.9
    scn.render.engine = 'CYCLES'; scn.cycles.samples = 32; scn.cycles.use_denoising = False
    scn.cycles.device = 'CPU'
    scn.render.resolution_x, scn.render.resolution_y = 1200, 525
    scn.view_settings.view_transform = 'AgX'; scn.view_settings.look = 'AgX - Medium High Contrast'
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam")); scn.collection.objects.link(cam)
    scn.camera = cam
    spacing = {"Oak": 6.5, "Pine": 5.0, "Rock": 3.5, "Bush": 2.6, "Fiber": 1.8, "Cactus": 2.2, "Iron": 3.5,
               "Pebbles": 1.6, "Crystal": 2.2, "Mystic": 6.0}
    height = {"Oak": 3.3, "Pine": 3.0, "Rock": 0.6, "Bush": 0.6, "Fiber": 0.5, "Cactus": 1.3, "Iron": 0.6,
              "Pebbles": 0.15, "Crystal": 0.8, "Mystic": 2.8}
    dist = {"Oak": 21, "Pine": 18, "Rock": 10.5, "Bush": 7.5, "Fiber": 5.5, "Cactus": 7.5, "Iron": 10.5,
            "Pebbles": 5.0, "Crystal": 7.0, "Mystic": 20}
    for name, obs in kinds.items():
        if ONLY and name not in ONLY: continue
        for o in bpy.data.objects:
            if o.type == 'MESH' and o is not g: o.hide_render = True
        sp = spacing[name]
        for k, o in enumerate(obs):
            o.hide_render = False
            o.location = ((k - 1.5) * sp, 0, 0)
        cam.data.lens = 35
        cam.location = (0, -dist[name], height[name] + dist[name] * 0.22)
        cam.rotation_euler = (math.radians(80), 0, 0)
        scn.render.filepath = os.path.join(PREVIEW, name + ".png")
        bpy.ops.render.render(write_still=True)
        for o in obs: o.location = (0, 0, 0)
        print("[nature] preview", scn.render.filepath)
