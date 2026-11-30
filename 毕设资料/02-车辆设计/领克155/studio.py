"""Render the editable model with front, side, rear and front-wheel comparison cameras."""
from pathlib import Path
import bpy
from mathutils import Vector

out=Path(__file__).resolve().parent/"模型预览"
out.mkdir(exist_ok=True)
scene=bpy.context.scene
scene.render.engine='CYCLES'
scene.cycles.samples=10
scene.cycles.use_denoising=True
scene.view_settings.view_transform='AgX'
scene.view_settings.look='AgX - Medium High Contrast'
scene.render.resolution_x=1080;scene.render.resolution_y=620;scene.render.resolution_percentage=100
scene.render.image_settings.file_format='PNG'
scene.world=bpy.data.worlds.new("Studio ambient")
scene.world.use_nodes=True
bg=scene.world.node_tree.nodes.get("Background")
bg.inputs[0].default_value=(.39,.45,.53,1);bg.inputs[1].default_value=.37
bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.003))
floor=bpy.context.object
mat=bpy.data.materials.new("Neutral sweep");mat.use_nodes=True
mat.node_tree.nodes.get("Principled BSDF").inputs["Base Color"].default_value=(.045,.059,.073,1)
floor.data.materials.append(mat)
def softbox(name,pos,power,w,h,color):
    lamp=bpy.data.lights.new(name,'AREA')
    obj=bpy.data.objects.new(name,lamp);scene.collection.objects.link(obj)
    lamp.energy=power;lamp.shape='RECTANGLE';lamp.size=w;lamp.size_y=h;lamp.color=color
    obj.location=pos;obj.rotation_euler=(Vector((0,0,.6))-obj.location).to_track_quat('-Z','Y').to_euler()
softbox("Long softbox",(2.4,1.8,5),480,5,2.0,(.86,.94,1))
softbox("Front fill",(-2.1,4,2.4),280,3,1.9,(1,.89,.78))
softbox("Roof strip",(-3,-2,4.6),530,5,1.3,(.85,.94,1))
softbox("Tail fill",(2,-4,2.5),310,2.8,1.45,(1,.94,.85))
bpy.ops.object.camera_add()
camera=bpy.context.object;scene.camera=camera
def render(name,pos,target,lens,ortho=None):
    camera.location=pos;camera.rotation_euler=(Vector(target)-camera.location).to_track_quat('-Z','Y').to_euler()
    camera.data.type='ORTHO' if ortho else 'PERSP'
    camera.data.lens=lens
    if ortho:camera.data.ortho_scale=ortho
    scene.render.filepath=str(out/(name+".png"))
    bpy.ops.render.render(write_still=True)
render("01-前侧",(6.3,7.65,2.70),(0,.04,.65),60)
render("02-正侧",(10,0,.77),(0,0,.77),65,5.50)
render("03-后侧",(5.7,-7.7,2.53),(0,-.14,.73),62)
render("04-前轮",(4.9,1.81,.65),(.83,1.38,.38),112)
render("05-座舱",(.49,-.66,1.15),(-.17,.30,.70),26)
render("06-车尾底部",(2.60,-4.95,.77),(0,-1.72,.48),63)
