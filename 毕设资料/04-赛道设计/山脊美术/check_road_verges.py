"""Check the exported Ridge scene meshes. Run from the project root with blender -b --python this_file."""
import csv
import hashlib
from collections import Counter
from pathlib import Path
import re

import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree
import numpy as np


track = Path("Assets/_Project/Tracks")
art = track / "RidgeArt"
scenery = art / "Ridgeline valley.fbx"
kerbs = art / "Precast mountain kerbs.asset"
surface = art / "Ridge surface UV.asset"
roadbed = track / "RidgeRoadbed.asset"
verge = track / "RidgeVergeDetails.asset"
out = Path("Logs/RidgeFoundationQA/VergeDelivery")
out.mkdir(parents=True, exist_ok=True)


def unity_mesh(path):
    """Read the position stream and triangle submeshes of these serialized Unity meshes."""
    data = path.read_bytes()
    count = int(re.search(rb"m_VertexCount: (\d+)", data)[1])
    raw = bytes.fromhex(re.search(rb"_typelessdata: ([0-9a-fA-F]+)", data)[1].decode())
    points = np.ndarray((count, 3), "<f4", raw, strides=(len(raw)//count, 4))
    # Blender Z up, Unity Y up.
    points = points[:, [0, 2, 1]].copy()
    indices = bytes.fromhex(re.search(rb"m_IndexBuffer: ([0-9a-fA-F]+)", data)[1].decode())
    dtype = "<u4" if b"m_IndexFormat: 1" in data else "<u2"
    meshes = []
    for first, num in re.findall(rb"firstByte: (\d+)\s+indexCount: (\d+)", data):
        meshes.append(np.frombuffer(indices, dtype, count=int(num), offset=int(first)).reshape(-1, 3))
    return points, meshes


def baked_tree(objects):
    vertices, faces, ends, names = [], [], [], []
    for obj in objects:
        mesh = obj.data
        if not mesh.polygons:
            continue
        start = len(vertices)
        vertices.extend(tuple(obj.matrix_world @ v.co) for v in mesh.vertices)
        faces.extend(tuple(i + start for i in f.vertices) for f in mesh.polygons)
        ends.append(len(faces))
        names.append(obj.name)
    tree = BVHTree.FromPolygons(vertices, faces)
    def name(index):
        return names[np.searchsorted(ends, index, side="right")]
    return tree, name


def mesh_tree(vertices, indices):
    return BVHTree.FromPolygons(vertices.tolist(), indices.tolist(), all_triangles=True)


down = (0, 0, -1)
up = np.array((0, 0, 1))
road, _ = unity_mesh(surface)
strips = road.reshape(-1, 4, 3)
n = len(strips)
bed, bed_faces = unity_mesh(roadbed)
bed_tree = mesh_tree(bed, bed_faces[0])
# Roadbed is swept face-by-face with station pairs; face 0 and 4 are the two shoulders.
bed_sections = bed.reshape(5, n, 2, 3)
coping, coping_faces = unity_mesh(kerbs)
coping_tree = mesh_tree(coping, coping_faces[0])
blades, verge_faces = unity_mesh(verge)
grass_tree = mesh_tree(blades, verge_faces[0])
centre = (strips[:, 1] + strips[:, 2]) * .5
station_length = np.linalg.norm(np.roll(centre, -1, axis=0) - centre, axis=1)
chainage = np.r_[0., np.cumsum(station_length, dtype=float)]

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(scenery.resolve()))
objects = [o for o in bpy.context.scene.objects if o.type == "MESH"]
land, _ = baked_tree(o for o in objects if o.name.startswith("Relief "))
props, prop_name = baked_tree(o for o in objects if not o.name.startswith("Relief ") and o.name != "Corner boards")

# Unlike point samples, these pairs detect small triangles that cross either road
# edge in between stations. Only the two top submeshes of the bed are in bed_tree.
for label, a, b in (("kerb/terrain",coping_tree,land), ("kerb/scenery",coping_tree,props),
                    ("kerb/grass blades",coping_tree,grass_tree), ("shoulder/terrain",bed_tree,land),
                    ("shoulder/scenery",bed_tree,props)):
    pairs=a.overlap(b)
    hits=Counter(prop_name(j) for _,j in pairs) if b is props else {}
    print("EXACT",label,"intersecting triangle pairs",len(pairs),hits)

# Each block has five profile points at each end. Locate the one jump from
# the left strip to the right, then test all joins, including the finish seam.
blocks=coping.reshape(-1,2,5,3)
separation=np.linalg.norm(blocks[:-1,1]-blocks[1:,0],axis=2).max(axis=1)
split=int(np.argmax(separation))+1
for name, row in (("left",blocks[:split]),("right",blocks[split:])):
    seams=np.linalg.norm(row[:,1]-np.roll(row[:,0],-1,axis=0),axis=2)
    print("JOINT",name,"blocks",len(row),"max separation metres",float(seams.max()))


def at_height(tree, position):
    hit, _, _, _ = tree.ray_cast(tuple(position + 800*up), down, 1600.)
    return None if hit is None else float(hit.z)


def camera_at(metres):
    s = metres % chainage[-1]
    i = min(n-1, np.searchsorted(chainage, s, side="right")-1)
    t = (s-chainage[i])/station_length[i]
    return Vector(centre[i]*(1-t) + centre[(i+1)%n]*t + 1.75*up)


rows = []
seen = Counter()
for i in range(n):
    j = (i+1) % n
    for side, inner, outer, face, back in (("left", 1, 0, 0, 1), ("right", 2, 3, 4, 0)):
        gaps, grass_gaps, paint_rise, sight = [], [], [], []
        missing = relief_holes = grass_on_kerb = scenery_kerb = scenery_shoulder = 0
        for f in (.08,.25,.5,.75,.92):
            ring = strips[i]*(1-f) + strips[j]*f
            far = bed_sections[face,i,back]*(1-f) + bed_sections[face,j,back]*f
            targets = [(True, ring[inner]*(1-a)+ring[outer]*a) for a in (.05,.20,.55,.82,.96)]
            targets += [(False, ring[outer]*(1-a)+far*a) for a in (.05,.25,.5,.75,.90)]
            for k, position in targets:
                top = at_height(coping_tree if k else bed_tree, position)
                if top is None:
                    missing += 1
                    continue
                ground = at_height(land, position)
                if ground is None:
                    relief_holes += 1
                    point, _, idx, _=props.ray_cast((position[0],position[1],top-.01),down,1000.)
                    seen[(prop_name(idx) if point is not None else "open"),"below relief opening"]+=1
                else:
                    (gaps if k else grass_gaps).append(top-ground)
                if k:
                    paint_rise.append(top-position[2])
                near = (position[0], position[1], top+.55)
                hit, _, idx, _ = props.ray_cast(near, down, .547)
                if hit is not None:
                    seen[prop_name(idx), "kerb" if k else "shoulder"] += 1
                    scenery_kerb += int(k)
                    scenery_shoulder += int(not k)
                if k and grass_tree.ray_cast(near, down, .547)[0] is not None:
                    grass_on_kerb += 1
            # Driver eye at 1.75 m on the racing surface; ray stops short of the target itself.
            pos = ring[inner]*.47 + ring[outer]*.53
            z = at_height(coping_tree, pos)
            if z is None:
                continue
            target = Vector((pos[0],pos[1],z+.01))
            for ahead in (8., 16., 25.):
                eye = camera_at(chainage[i]+station_length[i]*f-ahead)
                diff = target-eye
                hits = [(tree.ray_cast(eye,diff.normalized(),diff.length-.02),name)
                        for tree,name in ((land,None),(props,prop_name),(grass_tree,None))]
                blocked = any(hit[0] is not None for hit,_ in hits)
                sight.append(int(blocked))
                for h,(hit,name) in enumerate(hits):
                    if hit[0] is not None:
                        seen[(name(hit[2]) if name else ("terrain" if h==0 else "roadside grass")), "sight"] += 1
        rows.append((i, side, min(gaps,default=float("nan")), min(grass_gaps,default=float("nan")), min(paint_rise), missing, grass_on_kerb,
                     scenery_kerb, scenery_shoulder, sum(sight), len(sight),relief_holes))

header=("station","side","kerb_terrain_gap_m","shoulder_terrain_gap_m","kerb_rise_min_m","top_misses",
        "grass_over_kerb","scenery_over_kerb","scenery_over_shoulder","sight_rays_blocked","sight_rays","base_terrain_opening")
with (out/"cross_sections.csv").open("w",newline="",encoding="utf8") as handle:
    writer=csv.writer(handle);writer.writerow(header);writer.writerows(rows)
for side in ("left","right"):
    subset = [r for r in rows if r[1] == side]
    print("RESULT",side,"minima (kerb-terrain, shoulder-terrain, kerb-contact metres)",
          [round(float(np.nanmin([r[i] for r in subset])),5) for i in (2,3,4)],"sums (miss, blade, scenery kerb/shoulder, blocked, sight, relief opening)",
          [sum(r[i] for r in subset) for i in range(5,12)])
print("OBJECTS",seen.most_common(35))
for asset in (scenery,kerbs,surface,roadbed,verge):
    print("INPUT",asset.name,hashlib.sha256(asset.read_bytes()).hexdigest())
