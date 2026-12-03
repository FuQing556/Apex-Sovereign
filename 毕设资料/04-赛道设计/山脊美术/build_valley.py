"""Bake metre-scale scenery around the actual sampled Ridge centreline. Unity (x,y,z) -> Blender (x,z,y)."""
from pathlib import Path
from math import sin,cos,pi,atan2
import re, math, random, collections, json, sys, bpy
import numpy as np
from mathutils import Vector
root=Path(__file__).resolve().parents[3]
out=root/"Assets/_Project/Tracks/RidgeArt";out.mkdir(exist_ok=True)
sys.path.insert(0,str(Path(__file__).resolve().parent))
from south_crest import Saddle
from ridge_topography import BENCHES, RidgeTerrain, Tributary, ease, noise
from ridge_skyline import refine_crests
from mountain_light import bake_horizon
from summit_places import SummitPlaces
from ridge_ecology import RidgeEcology, carve_cascade_channels, flower_cover, sculpt_tarns
from pavilion_rocks import ROCK_COLOURS, build_pavilion_rocks
from pavilion_flora import PLANT_COLOURS, build_pavilion_plants
from pavilion_trees import TREE_COLOURS
from valley_banks import COLOURS as BANK_COLOURS, build_valley_banks
from ridge_chamber import cave_ambient, cave_roof, blend_roof_normals, terrain_triangle
from ridge_cliff_walk import build_cliff_walk, cliff_walk_clear
saddle=Saddle(out.parent)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene;rng=random.Random(31)
src=(root/"Assets/_Project/Tracks/Ridge.asset").read_text(encoding="utf8")
knots=np.array([[float(k) for k in p] for p in re.findall(r'- \{x: ([-\d.]+), y: ([-\d.]+), z: ([-\d.]+)\}',src)])
n=len(knots);path=[]
for i,b in enumerate(knots):
    a=knots[i-1];c=knots[(i+1)%n];d=knots[(i+2)%n]
    for t in np.arange(26)/26:
        path.append(.5*(2*b+(-a+c)*t+(2*a-5*b+4*c-d)*t*t+(-a+3*b-3*c+d)*t**3))
path=np.array(path)
places=SummitPlaces(path)
colors={"Meadow":(.155,.205,.098),"Heather":(.21,.229,.126),"Shale":(.205,.211,.18),"Distant ridge":(.12,.18,.188),"Fir shade":(.036,.083,.055),"Spruce":(.065,.132,.078),"Fir tips":(.089,.159,.087),"Autumn leaf":(.261,.243,.11),"Bark":(.131,.087,.052),"Creek water":(.084,.257,.261),"Ripple":(.39,.57,.53),"Galvanized":(.388,.415,.409),"Pit charcoal":(.079,.092,.098),"Pit ivory":(.712,.685,.57),"Safety orange":(.83,.186,.039),"Timing glass":(.10,.20,.23),"Sign ink":(.028,.044,.047),"Asphalt apron":(.12,.13,.134)}
mats={}
colors.update({"Cedar boughs":(.84,.89,.83),"Birch canopy":(.90,.89,.83)})
colors.update({"Wild cherry sprays":(1.,.94,.94),"Alpine wildflowers":(1.,1.,1.),"Cascade water":(.45,.64,.71)})
colors.update({"Cherry blossom clusters":(1.,.87,.89),"Fall spray":(.40,.58,.65)})
colors["Amber opal"]=(.95,.49,.14)
colors["Pavilion gorge limestone"]=(.55,.50,.43)
colors["Embedded schist"]=colors["Meadow"]
natural_materials={**ROCK_COLOURS,**PLANT_COLOURS,**TREE_COLOURS,**BANK_COLOURS}
colors.update(natural_materials)
plant_tissue="Saddle plant tissue"
colors[plant_tissue]=(1.,1.,1.)
(Path(__file__).parent/"surfaces.json").write_text(json.dumps(dict(surfaces=[dict(name=n,r=c[0],g=c[1],b=c[2],a=1,metal=.55 if n=="Galvanized" else 0 if n in natural_materials or n==plant_tissue else .08,gloss=.75 if n in ("Creek water","Timing glass") else .24,emission=3 if n=="Amber opal" else 0) for n,c in colors.items() if n not in PLANT_COLOURS and n not in TREE_COLOURS and n not in BANK_COLOURS]),indent=2),encoding="utf8")
for name,col in colors.items():
    m=bpy.data.materials.new(name);m.diffuse_color=(*col,1);mats[name]=m
buckets=collections.defaultdict(lambda:[[],[]])
def add(name,mat,vs,fs):
    key=(name,mat);v,f=buckets[key];off=len(v);v.extend(tuple(p) for p in vs);f.extend(tuple(off+k for k in face) for face in fs)
def quad(n,m,a,b,c,d):add(n,m,[a,b,c,d],[(0,1,2,3)])
def block(n,m,pos,size):
    x,y,z=pos;dx,dy,dz=[v*.5 for v in size]
    vs=[(x+i*dx,y+j*dy,z+k*dz) for k in (-1,1) for j in (-1,1) for i in (-1,1)]
    add(n,m,vs,[(0,2,3,1),(4,5,7,6),(0,1,5,4),(2,6,7,3),(0,4,6,2),(1,3,7,5)])
def pole(n,m,a,b,r,sides=7):
    a,b=Vector(a),Vector(b);d=(b-a).normalized();u=d.cross(Vector((0,1,0)) if abs(d.y)<.85 else Vector((0,0,1))).normalized();v=d.cross(u)
    pts=[p+r*(u*cos(i*2*pi/sides)+v*sin(i*2*pi/sides)) for p in [a,b] for i in range(sides)]
    add(n,m,pts,[(i,(i+1)%sides,(i+1)%sides+sides,i+sides) for i in range(sides)]+[tuple(range(sides,2*sides))])
terrain=RidgeTerrain(saddle.line)
stream=Tributary(terrain.ground)
river=stream.x
def distance(x,y):
    return abs(terrain.road.at(x,y)[0])

# Common knots in both axes give identical boundaries between neighbouring
# tiles. The original 3.8 to 38 m survey also locates established tree stands.
def axes(core_min,core_max):
    values=[];starts=[]
    for tile in range(-10,11):
        start=152*tile;starts.append(len(values))
        cells=40 if core_min<=start<core_max else 16 if -608<=start<608 else 8 if -912<=start<912 else 4
        values.extend(start+152*j/cells for j in range(cells))
    starts.append(len(values));values.append(1672.)
    return np.array(values),starts
mesh_x,tiles_x=axes(-152,304)
mesh_y,tiles_y=axes(-304,304)
heights=np.empty((len(mesh_x),len(mesh_y)))
for i,x in enumerate(mesh_x):
    for j,y in enumerate(mesh_y):
        h=stream.carve(x,y,terrain.ground(x,y))
        heights[i,j]=places.grade(x,y,h)
tarn_levels=sculpt_tarns(mesh_x,mesh_y,heights)
fall_channels=carve_cascade_channels(mesh_x,mesh_y,heights)
survey_x,survey_y,survey_heights=mesh_x,mesh_y,heights
mesh_x,mesh_y,heights=refine_crests(survey_x,survey_y,survey_heights)
tiles_x=np.searchsorted(mesh_x,survey_x[tiles_x])
tiles_y=np.searchsorted(mesh_y,survey_y[tiles_y])
flowers=np.zeros_like(heights)
for i,x in enumerate(mesh_x):
    for j,y in enumerate(mesh_y):
        if -215<y<216 and 0<x<295:
            cover=flower_cover(x,y,lambda xx,yy:terrain.road.at(xx,yy)[0])
            flowers[i,j]=cover
gx,gy=np.gradient(heights,mesh_x,mesh_y)
horizon=bake_horizon(mesh_x,mesh_y,heights)
# The Unity road builder owns the independent shoulder mesh. Share the same
# horizon survey over the road's 3.8 m grid with that editor-only bake.
import struct
road_x=np.flatnonzero((mesh_x>=-152)&(mesh_x<=304))
road_y=np.flatnonzero((mesh_y>=-304)&(mesh_y<=304))
road_sky=horizon[np.ix_(road_x,road_y)]
header=struct.pack('<4sIIfff',b'RSH1',len(road_x),len(road_y),mesh_x[road_x[0]],mesh_y[road_y[0]],3.8)
(Path(__file__).parent/'road_sky.bin').write_bytes(header+np.rint(road_sky*255).astype('u1').tobytes())

def ground(x,y,xs=mesh_x,ys=mesh_y,relief=heights):
    # Return the height of the actual triangulated mesh, also on distant
    # steep slopes. Roots and landmark footings cannot hover above its facets.
    i=max(0,min(len(xs)-2,xs.searchsorted(x,side="right")-1))
    j=max(0,min(len(ys)-2,ys.searchsorted(y,side="right")-1))
    u=(x-xs[i])/(xs[i+1]-xs[i])
    v=(y-ys[j])/(ys[j+1]-ys[j])
    if u>v:
        return (1-u)*relief[i,j]+(u-v)*relief[i+1,j]+v*relief[i+1,j+1]
    return (1-v)*relief[i,j]+(v-u)*relief[i,j+1]+u*relief[i+1,j+1]

def forest_survey(x,y):
    return ground(x,y,survey_x,survey_y,survey_heights)

tile_normals={}
tile_flowers={}
light_uv={}
ecology=RidgeEcology(saddle.line,ground,lambda x,y: terrain.road.at(x,y)[0],places.keeps_clear,add,pole)
ecology.build(BENCHES,tarn_levels,fall_channels)
print("Pavilion geology:",build_pavilion_rocks(ecology),flush=True)
print("Pavilion plants:",build_pavilion_plants(ecology),"modelled cherries:",ecology.modelled_trees,flush=True)
places.chamber.register_grid(mesh_x,mesh_y)
for ix,(i0,i1) in enumerate(zip(tiles_x,tiles_x[1:])):
    for iy,(j0,j1) in enumerate(zip(tiles_y,tiles_y[1:])):
        tile=f"Relief {ix-10} {iy-10}"
        verts=[(mesh_x[i],mesh_y[j],heights[i,j]) for i in range(i0,i1+1) for j in range(j0,j1+1)]
        tile_normals[tile]=[Vector((-gx[i,j],-gy[i,j],1)).normalized() for i in range(i0,i1+1) for j in range(j0,j1+1)]
        light_uv[tile,"Meadow"]=horizon[i0:i1+1,j0:j1+1].reshape(-1,2)
        coverage=flowers[i0:i1+1,j0:j1+1].ravel()
        if np.any(coverage>0):tile_flowers[tile]=coverage
        stride=j1-j0+1;faces=[]
        for i in range(i1-i0):
            for j in range(j1-j0):
                if places.chamber.replaces_cell(i+i0,j+j0):continue
                a=i*stride+j
                faces.extend(((a,a+stride,a+stride+1),(a,a+stride+1,a+1)))
        add(tile,"Meadow",verts,faces)
occupied=set()
tree_vertices=0
forest=[]
def tree(x,y,h,far):
    global tree_vertices
    planes=2 if far else 3
    if tree_vertices+planes*4>92448:return
    cell=(math.floor(x/3.6),math.floor(y/3.6))
    if cell in occupied or places.keeps_clear(x,y) or ecology.wet(x,y):return
    if flower_cover(x,y,lambda xx,yy:terrain.road.at(xx,yy)[0])>.12:return
    if any(math.hypot(x-a,y-b)<4.7 for a,b in ecology.cherries):return
    d=distance(x,y)
    if d<21 or (stream.first<y<stream.last and abs(x-river(y))<6) or (-78<x<13 and -56<y<90):return
    z=forest_survey(x,y)
    slope=math.hypot(forest_survey(x+2,y)-forest_survey(x-2,y),forest_survey(x,y+2)-forest_survey(x,y-2))/4.
    shelter=noise(x+119,y-73,83)
    if slope>1.67+.28*shelter or z>168+39*shelter:return
    if slope>1.17:
        h*=max(.46,1-.48*(slope-1.17))
    broad=z<65 and rng.random()<.19;width=h*(.34 if broad else .238)*rng.uniform(.81,1.25)
    phase=rng.random()*pi
    if saddle.blocks_view(x,y,z,h,width) or cliff_walk_clear(x,y):return
    occupied.add(cell)
    tree_vertices+=planes*4
    forest.append((x,y,h,width,phase,planes,broad,slope))

def crown(x,y,h,width,phase,planes,broad,slope):
    sector=f"Forest {math.floor(x/145)} {math.floor(y/145)}"
    z=ground(x,y)-.32-.24*min(slope,1.)
    i=mesh_x.searchsorted(x)-1;j=mesh_y.searchsorted(y)-1
    tx=(x-mesh_x[i])/(mesh_x[i+1]-mesh_x[i]);ty=(y-mesh_y[j])/(mesh_y[j+1]-mesh_y[j])
    uv=(1-tx)*((1-ty)*horizon[i,j]+ty*horizon[i,j+1])+tx*((1-ty)*horizon[i+1,j]+ty*horizon[i+1,j+1])
    mat="Birch canopy" if broad else "Cedar boughs"
    light_uv.setdefault((sector,mat),[]).extend([uv]*(planes*4))
    for k in range(planes):
        ang=phase+pi*k/planes;dx=cos(ang)*width;dy=sin(ang)*width
        quad(sector,mat,(x-dx,y-dy,z),(x+dx,y+dy,z),(x+dx,y+dy,z+h),(x-dx,y-dy,z+h))
# Old rockfall benches trap soil and shelter copses below the headwall. Put
# the larger local stands here before distributing the rest down the valleys.
ledge_rng=random.Random(381)
for x,y,height,angle,length,width,_ in BENCHES:
    for _ in range(55 if length<70 else 110):
        u=ledge_rng.uniform(-.77,.77)*length;v=ledge_rng.gauss(0,.24*width)
        dx,dy=cos(angle),sin(angle)
        tree(x+u*dx-v*dy,y+u*dy+v*dx,ledge_rng.uniform(6.7,15.6),length>70)
# Grow stands round seed trees. On a shelf their long axis follows the contour.
# Trunks and crowns overlap in sheltered valley woods, thinning up to broken
# rock faces. The far stands use two intersecting planes per tree.
for outer,stands in ((False,210),(True,224)):
    for _ in range(stands):
        cx=rng.uniform(-905,955) if outer else rng.uniform(-427,530)
        cy=rng.uniform(-825,868) if outer else rng.uniform(-492,440)
        if outer and -390<cx<495 and -460<cy<410:continue
        relief=forest_survey(cx,cy)
        if relief>200 or -85<cx<5 and -50<cy<100:continue
        sx=forest_survey(cx+8,cy)-forest_survey(cx-8,cy)
        sy=forest_survey(cx,cy+8)-forest_survey(cx,cy-8)
        angle=atan2(sx,-sy)+rng.uniform(-.36,.36)
        u,v=cos(angle),sin(angle)
        reach=rng.uniform(25,54) if outer else rng.uniform(17,38)
        spread=reach*rng.uniform(.32,.67)
        base_h=rng.uniform(10,18) if relief<75 else rng.uniform(8,13)
        density=rng.randint(55,103) if relief<12 else rng.randint(34,74)
        for _ in range(density):
            across=rng.gauss(0.,spread*.57);along=rng.gauss(0.,reach*.58)
            x=cx+along*u-across*v;y=cy+along*v+across*u
            tree(x,y,base_h*rng.uniform(.57,1.28),outer)

# The exposed side of a stand thins into short wind-pruned trees. Derive
# the open direction from real neighbours, so runners cross an elevation
# contour on sheltered ribs and end before bare cliff faces.
cells=collections.defaultdict(list)
for x,y,*_ in forest:
    cells[math.floor(x/24),math.floor(y/24)].append((x,y))
edge_rng=random.Random(1907)
recruits=0; tapered=0
for x,y,h,width,phase,planes,broad,slope in forest:
    signed,_=terrain.road.at(x,y)
    if signed> -90 or broad:
        crown(x,y,h,width,phase,planes,broad,slope)
        continue
    i,j=math.floor(x/24),math.floor(y/24)
    neighbours=[(a,b) for ci in range(i-1,i+2) for cj in range(j-1,j+2)
                for a,b in cells.get((ci,cj),()) if (a-x)**2+(b-y)**2<24**2]
    dx=sum(x-a for a,b in neighbours)/len(neighbours)
    dy=sum(y-b for a,b in neighbours)/len(neighbours)
    exposed=(1-ease(3,16,len(neighbours)))*(.32+.68*ease(1,10,math.hypot(dx,dy)))
    size=1-exposed*(.30+.23*edge_rng.random())
    crown(x,y,h*size,width*(.45+.55*size),phase,2 if size<.78 else planes,broad,slope)
    tapered+=size<.9
    if exposed<.22 or edge_rng.random()>.23*exposed:
        continue
    direction=atan2(dy,dx)+edge_rng.uniform(-.65,.65)
    for step in range(edge_rng.randint(2,4)):
        run=9+step*7+edge_rng.uniform(-3,3)
        px=x+run*cos(direction)+edge_rng.uniform(-3,3)
        py=y+run*sin(direction)+edge_rng.uniform(-3,3)
        cell=math.floor(px/3.6),math.floor(py/3.6)
        grade=math.hypot(ground(px+2,py)-ground(px-2,py),ground(px,py+2)-ground(px,py-2))/4
        if cell in occupied or grade>1.42 or ecology.wet(px,py) or places.keeps_clear(px,py) or cliff_walk_clear(px,py):
            continue
        height=h*edge_rng.uniform(.42,.68)/(1+step*.23)
        crown(px,py,height,height*edge_rng.uniform(.21,.30),edge_rng.random()*pi,2,False,grade)
        occupied.add(cell);recruits+=1
print("Forest margin:",len(forest),"established trees,",tapered,"shortened edge crowns,",recruits,"saplings",flush=True)
print("Valley flora:",build_valley_banks(ecology,tarn_levels,occupied,cliff_walk_clear),flush=True)
# The old brook was a level strip above the original floor. The cut now
# follows a downhill gradient into the eastern gorge. Rock banks bridge fine
# water geometry to the coarser far-side landscape without a floating ribbon.
for j in range(len(stream.stations)-1):
    y,b=stream.stations[j:j+2]
    width=2.42+.22*sin(y*.13)
    far_width=2.42+.22*sin(b*.13)
    za,zb=stream.level(y),stream.level(b)
    quad("Stream","Creek water",(river(y)-width,y,za),(river(y)+width,y,za),(river(b)+far_width,b,zb),(river(b)-far_width,b,zb))
    for side in (-1,1):
        bank=[]
        for v,w,h in ((y,width,za),(b,far_width,zb)):
            bank.extend([(river(v)+side*(w-.04),v,h-.13),(river(v)+side*(w+1.1),v,h+.36),
                         (river(v)+side*(w+4.3),v,ground(river(v)+side*(w+4.3),v)-.16)])
        for a in (0,1):
            f=(a,a+1,a+4,a+3)
            add("Stream","Meadow",bank,[f if side>0 else tuple(reversed(f))])
    if j%7==0:
        x=river(y)+rng.uniform(-1,1)
        quad("Stream","Ripple",(x-.6,y,za+.013),(x+.5,y+.16,stream.level(y+.16)+.013),
             (x+.72,y+.26,stream.level(y+.26)+.013),(x-.42,y+.1,stream.level(y+.1)+.013))
# Timing tower, pit terrace and service bays to the left of the starting straight.
block("Paddock","Asphalt apron",(-40,13,.74),(45,88,.13))
for y in [-16,-4,8,20,32]:
    block("Service bays","Pit ivory",(-45,y,3.02),(11,11.5,4.45))
    block("Service bays","Pit charcoal",(-39.43,y,2.56),(.15,8.2,3.2))
    for k in range(9):block("Service bays","Galvanized",(-39.31,y,1.17+k*.33),(.052,7.8,.031))
    block("Service bays","Safety orange",(-39.23,y,4.54),(.13,10.7,.19))
block("Service bays","Pit charcoal",(-44,8,5.44),(14,61,.34))
block("Control tower","Pit ivory",(-25.6,47,4.46),(9.5,13.4,7.4))
block("Control tower","Timing glass",(-25.6,47,7.55),(10.7,14.2,2.6))
block("Control tower","Pit charcoal",(-25.6,47,9.05),(12,15.7,.44))
for y in range(41,54,2):block("Control tower","Galvanized",(-20.18,y,7.55),(.15,.13,2.65))
for z in [6.27,8.82]:block("Control tower","Pit ivory",(-25.6,47,z),(10.9,14.5,.15))
for j in range(12):block("Terrace stair","Galvanized",(-31.9,38+j*.31,.86+j*.2),(1.8,.34,.18))
for i in range(3):
    block("Viewing terrace","Pit ivory",(-47-i*1.3,60,1.16+i*.46),(1.33,17,.5+i*.45))
# Lattice gantry set clear of existing barriers, with 6.5 m clearance over the road.
for x in [-14,14]:
    block("Start bridge","Pit ivory",(x,3,1.96),(1.4,1.8,2.5))
    for y in [2.52,3.48]:pole("Start bridge","Galvanized",(x,y,2.65),(x,y,10.0),.122)
    for z in range(3,10):pole("Start bridge","Galvanized",(x,2.52,z),(x,3.48,z+.9),.07)
for y in [2.52,3.48]:
    for z in [8.9,10.08]:pole("Start bridge","Galvanized",(-14,y,z),(14,y,z),.125)
    for j in range(-14,14,2):
        pole("Start bridge","Galvanized",(j,y,8.92),(j+1,y,10.08),.058)
        pole("Start bridge","Galvanized",(j+1,y,10.08),(j+2,y,8.92),.058)
block("Start bridge","Pit charcoal",(0,2.40,9.52),(13.7,.16,1.22))
for side in [-1,1]:
    for i in range(4):
        for j in range(3):
            if (i+j)%2==0:block("Start bridge","Pit ivory",(side*(4.74+i*.34),2.302,9.20+.34*j),(.34,.012,.34))
# Trackside marshal shelters and reflective chevrons placed from the actual local tangent.
for i in [54,110,157,218,274,321,379]:
    pt=path[i];delta=path[(i+1)%len(path)]-path[i-1];side=np.array([delta[2],-delta[0]]);side/=np.linalg.norm(side)
    x,y=np.array([pt[0],pt[2]])+side*20;z=ground(x,y)
    if distance(x,y)<16:continue
    block("Marshal posts","Pit ivory",(x,y,z+.95),(3.0,2.2,1.9))
    for dx in [-1.34,1.34]:
        for dy in [-.9,.9]:pole("Marshal posts","Galvanized",(x+dx,y+dy,z+1.8),(x+dx,y+dy,z+3.25),.059)
    block("Marshal posts","Safety orange",(x,y,z+3.27),(3.45,2.75,.15))
# Spatial partition forests and terrain; each tile is one mesh with material slots.
for i in [38,87,140,194,239,295,350,418]:
    p=path[i];v=path[(i+1)%len(path)]-path[i-1];v=v/np.linalg.norm(v)
    q=np.array([v[2],-v[0]]); ahead=path[(i+12)%len(path)]-p
    turn=1 if np.dot([ahead[0],ahead[2]],q)>=0 else -1
    x,y=np.array([p[0],p[2]])-turn*q*13.8;q=q*turn;z=p[1]
    def coord(offset,height,forward=0):return (x+offset*q[0]+forward*v[0],y+offset*q[1]+forward*v[2],z+height)
    for k in [-1,1]:pole("Corner boards","Galvanized",coord(k,-.65),coord(k,1.85),.045)
    quad("Corner boards","Sign ink",coord(-1.5,1.14),coord(1.5,1.14),coord(1.5,1.99),coord(-1.5,1.99))
    for k in [-.87,0,.87]:
        quad("Corner boards","Safety orange",coord(k-.29,1.22,-.015),coord(k-.05,1.22,-.015),coord(k+.29,1.57,-.015),coord(k+.04,1.57,-.015))
        quad("Corner boards","Safety orange",coord(k+.04,1.57,-.015),coord(k+.29,1.57,-.015),coord(k-.05,1.92,-.015),coord(k-.29,1.92,-.015))
for j in range(12):
    y=-24+j*6.4
    block("Pit lane paint","Pit ivory",(-34,y,.816),(6.4,.10,.015))
for x,y in [(-38,-17),(-38,8),(-38,25)]:
    for z in [.97,1.24,1.51]:
        pole("Service tyre stacks","Pit charcoal",(x,y,z-.11),(x,y,z+.11),.37,20)
from pass_landmarks import bake_north_cut_surface, build_north_cut, build_pass_landmarks
build_north_cut(ecology)
build_cliff_walk(ground,add,pole)
build_pass_landmarks(path,ground,river,stream.level,add,pole)
saddle.build(add,pole)
places.build(ground,add,pole)
assembly=collections.defaultdict(list)
for (sector,mat),geom in buckets.items():assembly[sector].append((mat,geom))
for name,items in assembly.items():
    vs=[];fs=[];ids=[];slots=[]
    for mat,(verts,faces) in items:
        off=len(vs);vs.extend(verts);fs.extend(tuple(off+i for i in f) for f in faces);ids.extend([len(slots)]*len(faces));slots.append(mat)
    me=bpy.data.meshes.new(name);me.from_pydata(vs,[],fs);me.update()
    obj=bpy.data.objects.new(name,me);scene.collection.objects.link(obj)
    if name.startswith(("Saddle vegetation","Saddle cherry","Valley banks")):
        # One opaque submesh for a whole community of plants. Each shoot keeps
        # its own colours; alpha measures translucency and never cuts a hole.
        me.materials.append(mats[plant_tissue])
        palette=me.color_attributes.new(name="Foliage colour",type="FLOAT_COLOR",domain="POINT")
        rgba=np.concatenate([np.tile((*colors[m],0. if m in ("Saddle cherry wood","Valley alder bark","Valley willow bark") else 1.),
                                     (len(verts),1)) for m,(verts,_) in items]).astype(np.float32)
        palette.data.foreach_set("color",rgba.ravel())
    else:
        for mat in slots:me.materials.append(mats[mat])
        me.polygons.foreach_set("material_index",ids)
    uv=me.uv_layers.new()
    eco=name.startswith(("Flower bank","Cherry grove","Rock ribs","Opposite buttresses","South falls","North falls",
                         "Saddle vegetation","Saddle cherry","Pavilion slope","Valley banks","Valley sprays",
                         "Summit chamber","Gorge walk","North pass - schist cutting"))
    if eco:
        source=np.concatenate([np.asarray(ecology.uv.get((name,mat),[(p[0]*.26,p[2]*.38) for p in verts]),
                                          dtype=np.float32) for mat,(verts,_) in items])
        loops=np.empty(len(me.loops),dtype=np.int32);me.loops.foreach_get("vertex_index",loops)
        uv.data.foreach_set("uv",source[loops].ravel())
        positions=np.array(vs)
        xx,yy=positions[:,0],positions[:,1]
        ii=np.clip(np.searchsorted(mesh_x,xx)-1,0,len(mesh_x)-2)
        jj=np.clip(np.searchsorted(mesh_y,yy)-1,0,len(mesh_y)-2)
        u=((xx-mesh_x[ii])/(mesh_x[ii+1]-mesh_x[ii]))[:,None]
        v=((yy-mesh_y[jj])/(mesh_y[jj+1]-mesh_y[jj]))[:,None]
        exposure=(1-u)*((1-v)*horizon[ii,jj]+v*horizon[ii,jj+1])+u*((1-v)*horizon[ii+1,jj]+v*horizon[ii+1,jj+1])
        if name=="Summit chamber - exposed brow":
            exposure=terrain_triangle(horizon,ii,jj,u[:,0],v[:,0])
            blend_roof_normals(me,mesh_x,mesh_y,heights,gx,gy)
        lighting=me.uv_layers.new(name="Horizon and sky")
        lighting.data.foreach_set("uv",np.asarray(exposure[loops],dtype=np.float32).ravel())
        if name in ("Summit chamber - inner gallery","Summit chamber - gallery shale"):
            recess=me.uv_layers.new(name="Chamber shelter")
            ao=np.array([(1-cave_ambient(places.cave,*p),cave_roof(places.cave,*p)) for p in vs],dtype=np.float32)
            recess.data.foreach_set("uv",ao[loops].ravel())
    if name.startswith(("Relief","Forest")):
        for face in me.polygons:
            for j,li in enumerate(face.loop_indices):
                co=me.vertices[me.loops[li].vertex_index].co
                uv.data[li].uv=([(0,0),(1,0),(1,1),(0,1)][j] if name.startswith("Forest") else (co.x*.19,co.y*.19))
    if "Meadow" in slots and not name.startswith("Relief"):
        # The survey is indexed by easting/northing. Extra outcrops and river
        # banks must sample the same texel as the valley directly below them.
        for face in me.polygons:
            if slots[face.material_index]!="Meadow":continue
            for li in face.loop_indices:
                co=me.vertices[me.loops[li].vertex_index].co
                uv.data[li].uv=(co.x*.19,co.y*.19)
    if name.startswith(("East creek -","South saddle -","Summit trail -","Gorge walk")):
        for face in me.polygons:
            if slots[face.material_index]!="Bark":continue
            points=[me.vertices[i].co for i in face.vertices]
            edges=[points[(j+1)%len(points)]-p for j,p in enumerate(points)]
            grain=max(edges,key=lambda v:v.length_squared).normalized()
            across=face.normal.cross(grain)
            # World-metre UVs run along the individual beam, including diagonals.
            for li in face.loop_indices:
                co=me.vertices[me.loops[li].vertex_index].co
                uv.data[li].uv=(co.dot(grain)/3.2,co.dot(across)/1.6)
    if name.startswith(("Relief","Forest")):
        # Unity reads this second UV layer as Mesh.uv2. Every vertex of a
        # single crown carries the same sample from the tree's root.
        per_vertex=np.concatenate([np.asarray(light_uv[name,mat],dtype=np.float32) for mat,_ in items])
        ind=np.empty(len(me.loops),dtype=np.int32);me.loops.foreach_get("vertex_index",ind)
        lighting=me.uv_layers.new(name="Horizon and sky")
        lighting.data.foreach_set("uv",per_vertex[ind].ravel())
    if name.startswith("Relief"):
        for f in me.polygons:f.use_smooth=True
        me.normals_split_custom_set_from_vertices(tile_normals[name])
        if name in tile_flowers:
            layer=me.color_attributes.new(name="Flower meadows",type="FLOAT_COLOR",domain="POINT")
            rgba=np.ones((len(vs),4),dtype=np.float32);rgba[:,1]=1-tile_flowers[name]
            layer.data.foreach_set("color",rgba.ravel())
    if name=="North pass - schist cutting" or (name.startswith("Gorge walk -") and name.endswith(" rock face")):
        bake_north_cut_surface(me,items,vs,mats,mesh_x,mesh_y,heights,gx,gy)
# Readable start lettering oriented towards approaching drivers.
font=bpy.data.curves.new("Finish board",'FONT');font.body="RIDGELINE   /   GP";font.align_x='CENTER';font.align_y='CENTER';font.size=.77
obj=bpy.data.objects.new("Gantry legend",font);scene.collection.objects.link(obj);obj.location=(0,2.296,9.51);obj.rotation_euler=(pi/2,0,0);font.materials.append(mats["Pit ivory"])
bpy.context.view_layer.objects.active=obj;obj.select_set(True);bpy.ops.object.convert(target='MESH')
bpy.ops.export_scene.fbx(filepath=str(out/"Ridgeline valley.fbx"),axis_forward='-Z',axis_up='Y',add_leaf_bones=False,bake_anim=False,colors_type='LINEAR',object_types={'MESH'})
print("Track scenery:",len(assembly),"sectors",flush=True)
