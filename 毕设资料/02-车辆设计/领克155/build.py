"""Blender --background --factory-startup --python-exit-code 1 --python build.py"""
import json
from pathlib import Path
here=Path(__file__).resolve().parent
for module in ("geometry","coachwork","cockpit","markings","wheels"):
    path=here/(module+".py")
    exec(compile(path.read_text(encoding="utf8"),str(path),"exec"))

for scr in bpy.data.screens:
    for area in scr.areas:
        if area.type=='VIEW_3D':
            sp=area.spaces.active
            sp.shading.color_type='MATERIAL'
            sp.overlay.show_overlays=False
            sp.region_3d.view_distance=6.4
            sp.region_3d.view_location=(0,0,.69)
            sp.region_3d.view_rotation=(Vector((0,0,.64))-Vector((4.3,6,2.55))).to_track_quat('-Z','Y')
scene.render.engine='CYCLES'
bpy.context.view_layer.update()
# The Zhuzhou rear three-quarter photographs show the lower valance lifting
# behind the rear wheels. Carry the fold through the badges and diffuser too.
# Its influence ends before the rear wheel opening and below the tail lamp.
def tuck_rear_quarter():
    for piece in body.children:
        xf=piece.matrix_world.copy()
        inverse=xf.inverted()
        for vertex in piece.data.vertices:
            p=xf @ vertex.co
            ramp=max(0,min(1,(-p.y-1.76)/.57))
            if ramp==0 or p.z>=.535:continue
            ramp=ramp*ramp*(3-2*ramp)
            depth=max(0,min(1,(.535-p.z)/.44))
            depth=depth*depth*(3-2*depth)
            weight=ramp*depth
            p.x*=1-.041*weight
            p.y+=.067*weight
            p.z+=.119*weight
            vertex.co=inverse @ p
        piece.data.update()
tuck_rear_quarter()
bpy.context.view_layer.update()
def body_width(include_mirrors=False):
    graph=bpy.context.evaluated_depsgraph_get()
    xs=[]
    for part in body.children:
        if not include_mirrors and part.name.startswith("Mirror"):continue
        ev=part.evaluated_get(graph);data=ev.to_mesh()
        xs.extend((ev.matrix_world @ v.co).x for v in data.vertices)
        ev.to_mesh_clear()
    return max(xs)-min(xs)

body.scale.x=1.950/body_width()
bpy.context.view_layer.update()
measured_width=body_width()
# The door and mirror foot follow the shoulder while the tip-to-tip span
# established in the reference model stays fixed.
mirror_extension=(2.065636-body_width(include_mirrors=True))*.5
for piece in body.children:
    if not piece.name.startswith("Mirror"):continue
    xf=piece.matrix_world.copy()
    inverse=xf.inverted()
    for vertex in piece.data.vertices:
        point=xf @ vertex.co
        reach=max(0,min(1,(abs(point.x)-.813)/.09))
        point.x+=mirror_extension*reach*(1 if point.x>0 else -1)
        vertex.co=inverse @ point
    piece.data.update()
bpy.context.view_layer.update()
source=here/'株洲155号领克03FL.blend'
bpy.ops.wm.save_as_mainfile(filepath=str(source),compress=True)

# Keep the editable pressings and vinyls in the master. Batch the game mesh by
# rigid assembly, preserving each wheel's local spin pivot and the fixed calipers.
from mathutils import Matrix
graph=bpy.context.evaluated_depsgraph_get()
packets=[]
all_world=[]
body_slots=["Carbon satin","DRL silver","Black vinyl","Race red","Shell yellow","Cyan enamel",
            "White print","Race glazing","Titanium spokes","Grille metal","Number yellow",
            "Hood blue ink","Plate teal","Tail LEDs","Machined steel"]
wheel_slots=["Grille metal","Titanium spokes","Carbon satin","Tyre compound","Machined steel"]
for group in [o for o in scene.objects if o.type=='EMPTY']:
    vertices=[]; faces=[]; indices=[]; smooth=[]
    # Keep the FBX palette reproducible in Blender. Unity may reorder submeshes
    # on import; the editor binds the unpacked visual using Unity's mesh order.
    if group.name=="Body":palette=body_slots
    elif group.name.startswith("Wheel_"):palette=wheel_slots
    else:
        assert group.name.startswith("Caliper_"),group.name
        palette=["Grille metal"]
    inv=Matrix.Translation(group.matrix_world.translation).inverted()
    for obj in group.children:
        ev=obj.evaluated_get(graph); data=ev.to_mesh()
        if not data:continue
        transform=inv @ ev.matrix_world
        offset=len(vertices)
        vertices.extend([tuple(transform @ v.co) for v in data.vertices])
        all_world.extend([ev.matrix_world @ v.co for v in data.vertices])
        for polygon in data.polygons:
            m=data.materials[polygon.material_index]
            faces.append(tuple(offset+i for i in polygon.vertices))
            indices.append(palette.index(m.name));smooth.append(polygon.use_smooth)
        ev.to_mesh_clear()
    packets.append((group.name,tuple(group.location),vertices,faces,palette,indices,smooth))

coordinates=[[min(p[i] for p in all_world),max(p[i] for p in all_world)] for i in range(3)]
wheelbase=moving["FR"].location.y-moving["RR"].location.y
dimensions=dict(wheelbase_m=wheelbase,overall_length_m=coordinates[1][1]-coordinates[1][0],
                body_max_width_m=measured_width,overall_width_with_mirrors_m=coordinates[0][1]-coordinates[0][0],
                tyre_nominal_diameter_m=2*tyre_radius,rim_bead_diameter_m=.4572,rim_bead_width_m=.254,
                wheel_centers_blender_m={k:list(o.location) for k,o in moving.items()},
                triangles=sum(sum(len(f)-2 for f in p[3]) for p in packets))
assert abs(dimensions["overall_length_m"]-4.740)<.001
assert abs(wheelbase-2.760)<.0001
assert abs(dimensions["body_max_width_m"]-1.950)<.0001
assert abs(dimensions["overall_width_with_mirrors_m"]-2.065636)<.001
(here/"尺寸核验.json").write_text(json.dumps(dimensions,indent=2),encoding="utf8")
bpy.data.batch_remove(list(scene.objects))
for name,origin,verts,faces,palette,indices,smooth in packets:
    data=bpy.data.meshes.new(name)
    data.from_pydata(verts,[],faces)
    for mat_name in palette:data.materials.append(bpy.data.materials[mat_name])
    data.polygons.foreach_set("material_index",indices);data.polygons.foreach_set("use_smooth",smooth)
    obj=bpy.data.objects.new(name,data);scene.collection.objects.link(obj)
    # FBX-to-Unity reverses both horizontal axes with this project convention.
    # Rotate the assembled car as a whole to deliver forward +Z and left -X.
    obj.location=(-origin[0],-origin[1],origin[2])
    obj.rotation_euler.z=pi

bpy.ops.export_scene.fbx(filepath=str(target/"Lynk155.fbx"),object_types={'MESH'},
                          axis_forward='-Z',axis_up='Y',use_mesh_modifiers=True,
                          apply_unit_scale=True,add_leaf_bones=False,bake_anim=False)
materials=[]
for mat in bpy.data.materials:
    if not mat.use_nodes:continue
    inputs=mat.node_tree.nodes.get("Principled BSDF").inputs
    materials.append(dict(name=mat.name,r=mat.diffuse_color[0],g=mat.diffuse_color[1],b=mat.diffuse_color[2],a=inputs["Alpha"].default_value,
                          metal=inputs["Metallic"].default_value,gloss=1-inputs["Roughness"].default_value,
                          emission=inputs["Emission Strength"].default_value))
(here/"surfaces.json").write_text(json.dumps({"surfaces":materials},indent=2),encoding="utf8")
print(json.dumps(dimensions),flush=True)
