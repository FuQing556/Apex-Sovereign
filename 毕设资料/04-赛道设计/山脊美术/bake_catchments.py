"""Bake one georeferenced albedo for the 3.192 km Ridge heightfield.

Requires NumPy, SciPy and Pillow. Run from any directory:
python bake_catchments.py --blender D:/Blender/blender.exe
"""
import argparse
from io import BytesIO
from pathlib import Path
import subprocess
import sys
from tempfile import NamedTemporaryFile

import numpy as np


HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
RIDGE = ROOT / "Assets/_Project/Tracks/RidgeArt"
FBX = RIDGE / "Ridgeline valley.fbx"
DEM = ROOT / "Logs/RidgeFoundationQA/catchment-relief.npz"
EXTENT = 3192
LOW = -1520


def extract_dem():
    import bpy

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(FBX))
    vertices, crowns = [], []
    for obj in bpy.context.scene.objects:
        if not obj.name.startswith(("Relief ", "Forest ")) or obj.type != "MESH":
            continue
        positions = np.empty(len(obj.data.vertices) * 3, dtype=np.float32)
        obj.data.vertices.foreach_get("co", positions)
        transform = np.array(obj.matrix_world)
        world = positions.reshape(-1, 3) @ transform[:3, :3].T + transform[:3, 3]
        if obj.name.startswith("Forest "):
            # Crossed quads share a root; merge all sides of each crown.
            crowns.append(np.round(world.reshape(-1, 4, 3).mean(axis=1)[:, :2], 2))
        else:
            vertices.append(world)
    x, z, height = np.vstack(vertices).T
    x, z = x.round(2), z.round(2)
    xs, ix = np.unique(x, return_inverse=True)
    zs, iz = np.unique(z, return_inverse=True)
    elevation = np.full((len(zs), len(xs)), np.nan, dtype=np.float32)
    elevation[iz, ix] = height
    assert np.isfinite(elevation).all()
    assert np.allclose([xs[0], zs[0], xs[-1], zs[-1]], [LOW, LOW, LOW+EXTENT, LOW+EXTENT])
    DEM.parent.mkdir(exist_ok=True, parents=True)
    stems = np.unique(np.vstack(crowns), axis=0)
    np.savez_compressed(DEM, x=xs, z=zs, h=elevation, stems=stems)


def smooth(lo, hi, value):
    x = np.clip((value - lo) / (hi - lo), 0, 1)
    return x*x*(3-2*x)


def drainage_area(height):
    """Area flowing downhill into a cell, measured on eight-connected terrain."""
    size = height.shape[0]
    cells = np.arange(height.size, dtype=np.int32).reshape(height.shape)
    downhill = cells.copy()
    steepest = np.zeros_like(height)
    edges = np.pad(height, 1, mode="edge")
    for dz, dx in [(0, 1), (0, -1), (1, 0), (-1, 0),
                   (1, 1), (-1, 1), (1, -1), (-1, -1)]:
        slope = (height - edges[1+dz:1+dz+size, 1+dx:1+dx+size]) / np.hypot(dx, dz)
        update = slope > steepest
        if dz:
            update[-1 if dz > 0 else 0, :] = False
        if dx:
            update[:, -1 if dx > 0 else 0] = False
        downhill[update] = cells[update] + dz*size + dx
        steepest[update] = slope[update]
    target = downhill.ravel()
    area = np.ones(height.size, dtype=np.float32)
    for source in np.argsort(height, axis=None)[::-1]:
        if target[source] != source:
            area[target[source]] += area[source]
    return np.log1p(area.reshape(height.shape))


def source_detail(path):
    from PIL import Image
    from scipy.ndimage import gaussian_filter

    source = np.asarray(Image.open(path).convert("L").resize((512, 512)), dtype=np.float32)
    # Remove baked broad light; retain real small-scale rock fabric / canopy.
    grain = source - gaussian_filter(source, 30)
    return np.clip(grain / max(5, np.std(grain)), -3, 3)


def sample_outcrops(source, x, z, height, spacing, rng):
    """Overlap randomly oriented material impressions. Boundaries crossfade in metric space."""
    from scipy.ndimage import map_coordinates

    rows = z[:, 0]
    cols = x[0, :]
    weighted = np.zeros_like(x)
    weights = np.zeros_like(x)
    for grid_z in np.arange(LOW-spacing, LOW+EXTENT+2*spacing, spacing):
        for grid_x in np.arange(LOW-spacing, LOW+EXTENT+2*spacing, spacing):
            cx, cz = np.array([grid_x, grid_z]) + rng.uniform(-.23, .23, 2) * spacing
            rad = 1.14 * spacing
            xs = slice(*np.searchsorted(cols, [cx-rad, cx+rad]))
            zs = slice(*np.searchsorted(rows, [cz-rad, cz+rad]))
            dx, dz = x[zs, xs]-cx, z[zs, xs]-cz
            w = np.maximum(0, 1-(dx**2+dz**2)/rad**2)**2
            theta = rng.uniform(0, np.pi*2)
            scale = rng.uniform(.75, 1.4)*source.shape[0]/(spacing*1.7)
            u = scale*(dx*np.cos(theta) - dz*np.sin(theta)) + rng.uniform(0, 512)
            v = scale*(dx*np.sin(theta) + dz*np.cos(theta) + height[zs, xs]*.48) + rng.uniform(0, 512)
            sample = map_coordinates(source, [v, u], order=1, mode="reflect", prefilter=False)
            weighted[zs, xs] += w * sample
            weights[zs, xs] += w
    return weighted / np.maximum(weights, .001)


def bake():
    from PIL import Image
    from scipy.ndimage import gaussian_filter, map_coordinates
    from scipy.interpolate import RectBivariateSpline

    rng = np.random.default_rng(31155)
    dem = np.load(DEM)
    # Smooth derivatives across the irregular 3.8–38 m mesh. Linear interpolation
    # would paint the grid back onto the mountain wherever neighbouring slopes meet.
    interpolator = RectBivariateSpline(dem["z"], dem["x"], dem["h"], kx=3, ky=3)
    size = 2048
    axis = LOW+(np.arange(size, dtype=np.float32)+.5)*EXTENT/size
    x, z = np.meshgrid(axis, axis)
    h = interpolator(axis, axis).astype(np.float32)
    # World-metre radii soften the triangular source mesh without imprinting its lattice.
    def blur(a, metres):
        return gaussian_filter(a, metres * size / EXTENT, mode="nearest")

    def noise(metres):
        seed = rng.normal(size=(int(EXTENT/metres)+8,)*2).astype(np.float32)
        uv = [(z-LOW)/metres+3, (x-LOW)/metres+3]
        return np.clip(map_coordinates(seed, uv, order=3, mode="reflect"), -2.25, 2.25)

    dz, dx = np.gradient(blur(h, 6), EXTENT/size)
    steep = np.hypot(dx, dz)
    convex = blur(h, 9) - blur(h, 36)
    axis_low = LOW+(np.arange(448)+.5)*EXTENT/448
    contributing = drainage_area(gaussian_filter(interpolator(axis_low, axis_low), .65))
    flow = np.asarray(Image.fromarray(contributing).resize((size, size), Image.Resampling.BILINEAR))
    hollow = smooth(.5, 8.5, -convex)
    gully = smooth(2.4, 5.3, blur(flow, 6)) * (.36+.64*hollow)
    province, spur, ledge = noise(244), noise(79), noise(28)
    weathering = .7*province + .38*spur + .15*ledge
    stature = smooth(.44, .94, steep + .08*spur + .04*ledge)
    rock = smooth(.32, .93, steep+np.clip(convex*.025,-.20,.25)+.10*weathering)
    woodland = (1-rock*.94)*smooth(250, 103, h+24*province+17*spur) * (
        .48+.50*smooth(-1.6, 1.15, dz*.40+spur*.55+ledge*.30+gully))
    # Site the understorey under the actual FBX trees. Thin groups break up
    # into individual roots and denser stands merge across their shelf.
    density = np.zeros_like(h)
    roots = np.clip(((dem["stems"]-LOW)/EXTENT*size).astype(int), 0, size-1)
    np.add.at(density,(roots[:,1],roots[:,0]),1)
    stand = smooth(.0008,.018,blur(density,11)+.55*blur(density,23))
    woodland = np.maximum(woodland,stand*.96)
    rock *= 1-stand*.88
    rubble = smooth(.25, .94, steep)*smooth(-2, 10, -convex+.9*spur+1.4*ledge)
    canopy_grain = sample_outcrops(source_detail(RIDGE/"Conifer canopy.png"), x, z, h, 78, rng)
    granite_grain = sample_outcrops(source_detail(HERE/"远山风化岩面色样.png"), x, z, h, 112, rng)
    schist_grain = sample_outcrops(source_detail(RIDGE/"Fractured gneiss.png"), x, z, h, 61, rng)
    lithology = smooth(-.78, .84, weathering)
    stone_grain = granite_grain*lithology + schist_grain*(1-lithology)

    def mix(a, b, weight):
        return a*(1-weight[..., None])+b*weight[..., None]

    def colours(rgb):
        return np.array(rgb, dtype=np.float32)

    soil = mix(colours([109, 114, 77]), colours([138, 125, 93]), smooth(-1.20, 1.45, weathering))
    bedrock = mix(colours([82, 94, 103]), colours([153, 148, 139]), lithology)
    bedrock += (13.5*stone_grain+6*spur+4*ledge)[..., None]
    debris = colours([128, 126, 114]) + (10*schist_grain+4*ledge)[..., None]
    foliage = mix(colours([43, 67, 59]), colours([75, 87, 64]), smooth(-.9, 1.2, spur))
    foliage += (10*canopy_grain+3*ledge)[..., None]
    ground = mix(soil, foliage, woodland)
    ground = mix(ground, bedrock, rock)
    ground = mix(ground, debris, rubble*(.70-.32*woodland))
    ground *= (1-gully*(.13+.08*stature))[..., None]
    # Fine alluvium and sedge on the lower shores, broken by stone and by the
    # two cascade mouths. Sample the heightfield so the colour follows the bank.
    from ridge_ecology import TARNS
    for cx,cz,rx,rz in TARNS:
        xx=np.flatnonzero(abs(axis-cx)<rx*2.6)
        zz=np.flatnonzero(abs(axis-cz)<rz*2.8)
        region=np.s_[zz[0]:zz[-1]+1,xx[0]:xx[-1]+1]
        radius=np.hypot((x[region]-cx)/rx,(z[region]-cz)/rz)
        shore=(np.median(h[region][(radius>.94)&(radius<1.04)]))
        quiet=(1-smooth(.27,.93,steep[region]))*(1-smooth(1.45,2.35,radius))
        damp=(1-smooth(2,12,h[region]-shore))*quiet
        roots=smooth(-.8,.9,ledge[region]+.43*spur[region])
        loam=mix(colours([92,88,71]),colours([91,108,68]),roots)
        ground[region]=mix(ground[region],loam,.40*damp)
    # Negative world Z is the bottom UV row, whereas PNG row 0 is the top.
    result = Image.fromarray(np.clip(ground[::-1], 0, 255).astype(np.uint8))
    encoded = BytesIO()
    result.save(encoded, format="JPEG", quality=95, subsampling=0)
    output = RIDGE/"Mountain catchments.jpg"
    data = encoded.getvalue()
    if not output.is_file() or output.read_bytes() != data:
        with NamedTemporaryFile(dir=DEM.parent, delete=False) as temporary:
            temporary.write(data)
        Path(temporary.name).replace(output)
    print("Catchments: %.1f%% exposed; %.1f%% wooded; %.1f%% debris; %.1f%% gullies" %
          tuple(100*np.mean(a>.5) for a in (rock,woodland,rubble,gully)))


if __name__ == "__main__":
    if "--extract" in sys.argv:
        extract_dem()
    else:
        parser = argparse.ArgumentParser()
        parser.add_argument("--blender", default="blender")
        args = parser.parse_args()
        stale = not DEM.exists() or DEM.stat().st_mtime < FBX.stat().st_mtime
        if not stale:
            with np.load(DEM) as cache:
                stale = "stems" not in cache
        if stale:
            subprocess.run([args.blender, "-b", "-t", "3", "--python-exit-code", "1",
                            "-P", str(Path(__file__).resolve()), "--", "--extract"], check=True)
        bake()
