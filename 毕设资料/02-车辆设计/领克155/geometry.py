import math
from math import cos, sin, pi, sqrt
from pathlib import Path
import bpy
from mathutils import Vector

home = Path(__file__).resolve().parent
project = home.parents[2]
target = project / "Assets/_Project/Vehicles/Lynk155"
target.mkdir(parents=True, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
bpy.context.preferences.filepaths.save_version = 0
bpy.context.preferences.filepaths.file_preview_type = 'NONE'

def material(name, rgb, metallic=0, rough=.4, emission=0):
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = (*rgb, 1)
    mat.use_nodes = True
    inputs = mat.node_tree.nodes.get("Principled BSDF").inputs
    for key, value in {"Base Color": (*rgb,1), "Metallic": metallic, "Roughness": rough,
                       "Emission Color": (*rgb,1), "Emission Strength": emission}.items():
        inputs[key].default_value = value
    return mat

blue = material("Cyan enamel", (.003,.245,.615), .24,.255)
blue_bsdf = blue.node_tree.nodes.get("Principled BSDF").inputs
blue_bsdf["Coat Weight"].default_value = .8
blue_bsdf["Coat Roughness"].default_value = .09
black = material("Carbon satin", (.012,.015,.019), .04,.41)
vinyl = material("Black vinyl", (.007,.009,.013), .12,.31)
rubber = material("Tyre compound", (.021,.023,.026), .01,.76)
metal = material("Titanium spokes", (.245,.235,.22), .83,.25)
disc = material("Machined steel", (.29,.31,.325), .77,.32)
glass = material("Race glazing", (.037,.065,.077), .02,.07)
glass.node_tree.nodes.get("Principled BSDF").inputs["Alpha"].default_value=.39
white = material("White print", (.86,.9,.91), .04,.42)
yellow = material("Number yellow", (.92,.79,.009), .04,.37)
red = material("Race red", (.65,.013,.022), .06,.34)
ice = material("DRL silver", (.64,.77,.83), .32,.18,.14)
tail = material("Tail LEDs", (.7,.008,.013), .18,.21,.32)
indigo = material("Hood blue ink", (.025,.14,.42), .2,.32)
gray = material("Grille metal", (.042,.052,.059),.42,.37)
ochre = material("Shell yellow", (.98,.55,.014),.04,.33)

def anchor(name, location=(0,0,0)):
    obj = bpy.data.objects.new(name, None)
    scene.collection.objects.link(obj)
    obj.location = location
    obj.empty_display_size = .08
    return obj

body = anchor("Body")
moving = {}
def mesh(name, points, faces, mat, parent=None, normal=None, smooth=False):
    data = bpy.data.meshes.new(name)
    data.from_pydata(points, [], faces)
    data.materials.append(mat)
    data.update()
    for poly in data.polygons:
        if normal is not None and poly.normal.dot(Vector(normal)) < 0:
            poly.flip()
        poly.use_smooth = smooth
    obj = bpy.data.objects.new(name, data)
    scene.collection.objects.link(obj)
    obj.parent = parent or body
    return obj

def surface(name, rows, mat, normal, smooth=True, parent=None):
    stride = len(rows[0])
    faces = [(a,a+1,a+stride+1,a+stride) for r in range(len(rows)-1)
             for c in range(stride-1) for a in [r*stride+c]]
    return mesh(name, [p for row in rows for p in row], faces, mat, parent, normal, smooth)

def box(name, center, dims, mat, bevel=0):
    bpy.ops.mesh.primitive_cube_add(size=1,location=center)
    obj=bpy.context.object
    obj.name=name
    obj.dimensions=dims
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    obj.parent=body
    obj.data.materials.append(mat)
    if bevel:
        mod=obj.modifiers.new("Rolled edge",'BEVEL')
        mod.width=bevel
        mod.segments=3
        obj.modifiers.new("Face normals",'WEIGHTED_NORMAL')
    return obj

def tube(name, points, radius, mat, parent=None, sides=8):
    vertices=[]
    for i,p in enumerate(points):
        tangent=(Vector(points[min(i+1,len(points)-1)])-Vector(points[max(0,i-1)])).normalized()
        ref=Vector((1,0,0)) if abs(tangent.x)<.78 else Vector((0,1,0))
        u=tangent.cross(ref).normalized()
        v=tangent.cross(u)
        vertices.extend(Vector(p)+radius*(u*cos(2*pi*k/sides)+v*sin(2*pi*k/sides)) for k in range(sides))
    faces=[(i*sides+k,i*sides+(k+1)%sides,(i+1)*sides+(k+1)%sides,(i+1)*sides+k)
           for i in range(len(points)-1) for k in range(sides)]
    faces += [tuple(reversed(range(sides))),tuple(range(len(vertices)-sides,len(vertices)))]
    return mesh(name, vertices, faces, mat, parent, smooth=True)

def steps(lo,hi,n):
    return [lo+(hi-lo)*i/n for i in range(n+1)]

def profile(knots, pos):
    if pos<=knots[0][0]:return knots[0][1]
    for i,((x,a),(xx,b)) in enumerate(zip(knots,knots[1:])):
        if pos<=xx:
            t=(pos-x)/(xx-x)
            def slope(k):
                if k in (0,len(knots)-1):return 0
                x0,a0=knots[k-1]; x1,a1=knots[k]; x2,a2=knots[k+1]
                s0=(a1-a0)/(x1-x0); s1=(a2-a1)/(x2-x1)
                return 2*s0*s1/(s0+s1) if s0*s1>0 else 0
            return (1-3*t*t+2*t**3)*a+(3*t*t-2*t**3)*b+(xx-x)*(t*(1-t)**2*slope(i)+(t-1)*t*t*slope(i+1))
    return knots[-1][1]

def polygon(name, pts, mat, outward):
    return mesh(name,pts,[tuple(range(len(pts)))],mat,normal=outward)

def section_solid(name, rings, mat, smooth=False):
    """Build a capped pressing from corresponding cross-sections."""
    import bmesh
    n=len(rings[0])
    count=len(rings)
    faces=[tuple(range(n-1,-1,-1)),tuple((count-1)*n+j for j in range(n))]
    for i in range(count-1):
        for j in range(n):
            k=(j+1)%n
            faces.append((i*n+j,i*n+k,(i+1)*n+k,(i+1)*n+j))
    obj=mesh(name,[v for row in rings for v in row],faces,mat,smooth=smooth)
    bm=bmesh.new();bm.from_mesh(obj.data)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    bm.to_mesh(obj.data);bm.free()
    return obj

def mapped(name, coords, mapping, mat, normal):
    """Subdivide the flat artwork before projecting it onto curved panels."""
    from mathutils.geometry import tessellate_polygon
    from mathutils import Vector as V
    flat=[V((a,b,0)) for a,b in coords]
    triangles=tessellate_polygon([flat]); points=[]; faces=[]
    for tri in triangles:
        a,b,c=[flat[k] for k in tri]
        segments=max(1, min(18, math.ceil(max((a-b).length,(b-c).length,(c-a).length)/.07)))
        indices={}
        for i in range(segments+1):
            for j in range(segments+1-i):
                v=a+(b-a)*i/segments+(c-a)*j/segments
                indices[i,j]=len(points); points.append(mapping(v.x,v.y))
        for i in range(segments):
            for j in range(segments-i):
                faces.append((indices[i,j],indices[i+1,j],indices[i,j+1]))
                if i+j<segments-1:
                    faces.append((indices[i+1,j],indices[i+1,j+1],indices[i,j+1]))
    return mesh(name,points,faces,mat,normal=normal)

font_file=Path("C:/Windows/Fonts/arialbd.ttf")
font=bpy.data.fonts.load(str(font_file)) if font_file.exists() else bpy.data.fonts.get("Bfont")
def label(name, value, width, height, mapping, mat, normal):
    curve=bpy.data.curves.new(name,'FONT')
    curve.body=value; curve.align_x='CENTER'; curve.align_y='CENTER'; curve.resolution_u=4
    if font:curve.font=font
    obj=bpy.data.objects.new(name,curve); scene.collection.objects.link(obj)
    evaluated=obj.evaluated_get(bpy.context.evaluated_depsgraph_get())
    data=evaluated.to_mesh()
    data.calc_loop_triangles()
    pts=[v.co.copy() for v in data.vertices]
    faces=[tuple(t.vertices) for t in data.loop_triangles]
    xmin,xmax=min(v.x for v in pts),max(v.x for v in pts)
    ymin,ymax=min(v.y for v in pts),max(v.y for v in pts)
    points=[mapping(((v.x-xmin)/(xmax-xmin)-.5)*width,((v.y-ymin)/(ymax-ymin)-.5)*height) for v in pts]
    evaluated.to_mesh_clear()
    bpy.data.objects.remove(obj,do_unlink=True)
    bpy.data.curves.remove(curve)
    return mesh(name,points,faces,mat,normal=normal)
