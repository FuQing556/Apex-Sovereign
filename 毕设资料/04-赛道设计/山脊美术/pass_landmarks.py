"""Roadside landmarks for the baked Ridge FBX. Ground coordinates are Blender Z-up metres."""
from math import cos, pi, sin
from random import Random
from mathutils import Vector
import numpy as np
from pavilion_rocks import schist_bed, talus_chip


UP = Vector((0, 0, 1))
BOX = [(0,2,3,1),(4,5,7,6),(0,1,5,4),(2,6,7,3),(0,4,6,2),(1,3,7,5)]


def bake_north_cut_surface(mesh,items,vertices,materials,xs,ys,heights,gx,gy):
    """Blend the exposures into the *actual* adjacent surface in all lighting modes."""
    pos=np.asarray(vertices)
    x,y,z=pos.T
    i=np.clip(np.searchsorted(xs,x)-1,0,len(xs)-2)
    j=np.clip(np.searchsorted(ys,y)-1,0,len(ys)-2)
    u=(x-xs[i])/(xs[i+1]-xs[i])
    v=(y-ys[j])/(ys[j+1]-ys[j])
    # Both relief triangles share the SW/NE diagonal. The terrain renderer
    # interpolates its smooth vertex normals across these same triangles.
    def sample(field):
        return ((1-np.maximum(u,v))*field[i,j]+np.maximum(u-v,0)*field[i+1,j]
                +np.maximum(v-u,0)*field[i,j+1]+np.minimum(u,v)*field[i+1,j+1])
    lengths=np.sqrt(1+gx*gx+gy*gy)
    normal=np.column_stack((sample(-gx/lengths),sample(-gy/lengths),sample(1/lengths)))
    normal/=np.linalg.norm(normal,axis=1)[:,None]
    loop=np.empty(len(mesh.loops),np.int32)
    mesh.loops.foreach_get("vertex_index",loop)
    # The same georeferenced map, rock projections and canopy transitions as
    # the neighbouring terrain. Each rock foot also uses the ground's normal.
    mesh.materials.clear()
    mesh.materials.append(materials["Embedded schist"])
    for polygon in mesh.polygons:
        polygon.material_index=0
        polygon.use_smooth=True
    mesh.normals_split_custom_set_from_vertices(normal.tolist())
    mesh.uv_layers[0].data.foreach_set("uv",np.asarray(pos[loop,:2]*.19,np.float32).ravel())
    style=np.concatenate([np.full(len(points),-2. if mat=="Pavilion fractured face" else -1.)
                          for mat,(points,_) in items])
    contact=np.column_stack((z-sample(heights),style))
    assert len(mesh.uv_layers)==2, "North pass expects a baked sky/horizon layer in UV2"
    mesh.uv_layers.new(name="Height above ground and cleavage").data.foreach_set(
        "uv",np.asarray(contact[loop],np.float32).ravel())


def build_north_cut(habitat):
    """Beds in three groups along the northern outside bank, in survey metres."""
    node="North pass - schist cutting"
    # Trace the joints, not the track. Each entry is easting, northing,
    # bed width and exposed rise over the surveyed surface. The headland
    # starts just below the crest; the next two outcrops step down into the gully.
    beds=(
        ((135.7,225.5,1,-.45),(140.9,225.1,2.1,.31),(146.4,224.1,4.2,1.15),
         (149.2,223.8,4.7,1.38),(151.5,222.2,3.4,.74),(153.1,221.4,2.7,.11),
         (156.8,218.5,3.2,.66),(161.6,215.8,2.6,.42),(166.4,214.4,1,-.48)),
        ((146,231,.8,-.45),(149.6,230,1.6,.47),(152.7,229.7,2.4,.72),
         (155.8,227.8,2.6,.79),(159.4,225.9,1.3,.32),(162.3,224.5,.7,-.35)),
        ((177.2,215.5,1,-.45),(180,210.7,2.6,.51),(181.9,207.1,3.4,.72),
         (184.1,205.3,2.9,.41),(184.5,200.9,1,-.19),(187.6,197.3,.7,-.5)),
        ((202.4,186.2,.9,-.45),(205.6,183.5,2.4,.5),(205.9,180.1,3.8,1.03),
         (208.3,174.5,3.4,.66),(209.9,169.5,1,-.48)),
        ((213.3,184.6,.9,-.43),(215.5,182.3,1.7,.32),(216.2,178.8,2.3,.62),
         (215.7,176.4,1.5,.39),(216.4,173.8,.75,-.46)),
    )
    for index,trace in enumerate(beds):
        schist_bed(habitat,trace,31+index,node)

    # Talus collects where the slope relaxes well below the exposed beds.
    # The large fragments stop at the head of each fan. Smaller flakes
    # spread across the toe. Steep ground rejects loose stone.
    rng=Random(5187)
    for x,y,azimuth,length,spread,count in (
            (163.5,285.6,1.01,18,6.9,30),(244,191.5,.49,11,4.8,18)):
        for k in range(count):
            down=rng.uniform(.04,1.)
            lateral=rng.gauss(0,.48)*spread*(.26+.74*down)
            qx=x+cos(azimuth)*length*down-sin(azimuth)*lateral
            qy=y+sin(azimuth)*length*down+cos(azimuth)*lateral
            scale=rng.uniform(.24,1.20)*(1.24-.59*down)
            talus_chip(habitat,node,qx,qy,scale,scale*rng.uniform(.36,.69),
                       scale*rng.uniform(.22,.53),azimuth+rng.uniform(-1.1,1.0),9100+k)


def build_pass_landmarks(path, ground, river, water_level, add, pole):
    def section(station):
        p = path[station]
        tangent = path[(station+1) % len(path)] - path[station-1]
        f = Vector((tangent[0], tangent[2], 0)).normalized()
        return Vector((p[0],p[2],p[1])), Vector((f.y,-f.x,0)), f

    def beam(name, material, start, end, width, height):
        axis = (end-start).normalized()
        side = axis.cross(UP if abs(axis.z) < .95 else Vector((0,1,0))).normalized()
        up = side.cross(axis).normalized()
        # x, y, z of this box are side, axis, up respectively.
        points = [(start if j==-1 else end) + side*(i*width*.5) + up*(k*height*.5)
                  for k in (-1,1) for j in (-1,1) for i in (-1,1)]
        add(name, material, points, BOX)

    def slab(name, material, at, x0, x1, y0, y1, z0, z1):
        add(name, material, [at(x,y,z) for z in (z0,z1) for y in (y0,y1) for x in (x0,x1)], BOX)

    # The gauging station stands on the established creek's west bank, with a
    # maintenance walk and a marked gauge that extends down to the real water.
    name="East creek - hydrology station"
    z_stream=-19.4
    bank=river(z_stream)-4.8
    hut_x=307.75
    def creek(x,y,h):
        return Vector((hut_x+x,z_stream+y,h))
    # Mount the station on the shoulder beside the cut. The landing still
    # reaches the actual water level after the outer valley has dropped.
    deck=max(ground(hut_x+x,z_stream+y) for x in (-3.4,3.72) for y in (-3.1,3.1))+.78
    water=water_level(z_stream)
    slab(name,"Bark",creek,-3.78,4.1,-3.55,3.55,deck-.30,deck)
    for x in (-3.40,3.72):
        for y in (-3.1,3.1):
            p=creek(x,y,0);p.z=ground(p.x,p.y)-.45
            pole(name,"Pit charcoal",p,creek(x,y,deck),.19,8)
        beam(name,"Galvanized",creek(x,-3.1,ground(hut_x+x,z_stream-3.1)+.18),creek(x,3.1,deck-.30),.09,.12)
    slab(name,"Pit ivory",creek,-1.86,2.96,-2.10,2.42,deck,deck+3.13)
    slab(name,"Safety orange",creek,-1.91,3.01,-2.15,2.47,deck+2.78,deck+2.98)
    # A calibrated enamel gauge on the approach gable makes this station
    # identifiable while the actual water gauge is below the driver's sightline.
    slab(name,"Pit charcoal",creek,-1.45,1.35,2.43,2.50,deck+.65,deck+2.58)
    for j in range(5):
        slab(name,"Pit ivory",creek,-1.28,-.51 if j%2 else .08,2.50,2.54,deck+.79+j*.34,deck+.89+j*.34)
    # Louvres, glazed window recesses and a pitched sheet roof face the road.
    for y in (-1.05,.66):
        slab(name,"Pit charcoal",creek,-1.94,-1.84,y-.72,y+.72,deck+.87,deck+2.56)
        slab(name,"Timing glass",creek,-1.97,-1.94,y-.59,y+.59,deck+1.08,deck+2.40)
        slab(name,"Galvanized",creek,-2.04,-1.93,y-.75,y+.75,deck+.89,deck+1.00)
    for i in range(7):
        slab(name,"Pit charcoal",creek,.10,1.64,-2.18,-2.09,deck+1.0+i*.17,deck+1.08+i*.17)
    for sign in (-1,1):
        a=creek(.55,-2.54,deck+4.28); b=creek(.55,2.86,deck+4.28)
        c=creek(.55+sign*2.92,2.86,deck+3.13); d=creek(.55+sign*2.92,-2.54,deck+3.13)
        verts=[a,b,c,d] if sign==-1 else [d,c,b,a]
        add(name,"Galvanized",verts,[(0,1,2,3)])
        beam(name,"Bark",d,c,.15,.21)
    # Staff gauge tower: three tapered lattice legs with an instrument cabinet
    # and a striped wind cone on a bearing. It reads over the concrete barrier.
    tower=creek(-2.76,2.44,deck)
    def leg(j,h):
        r=.77-.041*h
        return tower+Vector((cos(j*2*pi/3)*r,sin(j*2*pi/3)*r,h))
    for j in range(3):
        pole(name,"Galvanized",leg(j,0),leg(j,8),.073,7)
        for k in range(5):
            h=k*1.6
            pole(name,"Galvanized",leg(j,h+.10),leg(j+1,h+1.57),.037,5)
            pole(name,"Galvanized",leg(j,h),leg(j+1,h),.043,5)
    shaft=tower+UP*9.22
    pole(name,"Galvanized",tower+UP*7.83,shaft,.12,8)
    pole(name,"Galvanized",shaft,shaft+Vector((-.90,0,0)),.08,8)
    cloth=[]; axis=Vector((.38,.91,-.16)).normalized(); u=axis.cross(UP).normalized(); v=axis.cross(u)
    for j in range(6):
        centre=shaft+Vector((-.9,0,0))+axis*(j*.54)-UP*(.018*j*j)
        r=.47-j*.061
        cloth.append([centre+r*(u*cos(i*2*pi/10)+v*sin(i*2*pi/10)) for i in range(10)])
    for j in range(5):
        for i in range(10):
            ni=(i+1)%10
            add(name,"Safety orange" if j%2==0 else "Pit ivory",
                [cloth[j][i],cloth[j][ni],cloth[j+1][ni],cloth[j+1][i]],[(0,1,2,3)])
    # A landing at the measured bank line anchors the catwalk to the water.
    walk_end=bank-hut_x+2.8
    slab(name,"Bark",creek,3.88,walk_end,-.77,.77,deck-.24,deck)
    for y in (-.70,.70):
        for j in range(5):
            x=3.91+(walk_end-3.95)*j/4
            pole(name,"Galvanized",creek(x,y,deck),creek(x,y,deck+1.04),.058,6)
            if j in (2,4):
                at=creek(x,y,0)
                pole(name,"Bark",creek(x,y,ground(at.x,at.y)-.9),creek(x,y,deck),.15,8)
        pole(name,"Galvanized",creek(3.88,y,deck+1.04),creek(walk_end,y,deck+1.04),.055)
    # The gauge starts at the brook. Twin steel rails link it to the high landing.
    for y in (-.57,.57):
        pole(name,"Galvanized",creek(walk_end,y,water-.35),creek(walk_end,y,deck+1.04),.08,8)
    slab(name,"Pit ivory",creek,walk_end-.13,walk_end+.08,-.47,.47,water-.45,water+3.62)
    for i in range(1,8):
        h=water-.27+i*.46
        slab(name,"Safety orange",creek,walk_end-.145,walk_end-.132,-.45,.45 if i%2==0 else .03,h,h+.13)

    # A small timber pedestrian truss crosses the south saddle. Its stringers,
    # intermediate stair landings and piers are all supported to local ground.
    name="South saddle - timber footbridge"
    centre,right,forward=section(343)
    floor=centre.z+6.95
    def bridge(x,y,h):
        p=centre+right*x+forward*y
        return Vector((p.x,p.y,h))
    span=16.6
    slab(name,"Bark",bridge,-span-.55,span+.55,-1.22,1.22,floor-.28,floor)
    for y in (-1.15,1.15):
        for h in (floor+.08,floor+2.77):
            beam(name,"Bark",bridge(-span,y,h),bridge(span,y,h),.22,.31)
        for i in range(9):
            x=-span+2*span*i/8
            beam(name,"Bark",bridge(x,y,floor),bridge(x,y,floor+2.80),.20,.20)
            if i<8:
                nx=x+2*span/8
                a,b=(floor+.12,floor+2.65) if i%2==0 else (floor+2.65,floor+.12)
                beam(name,"Bark",bridge(x,y,a),bridge(nx,y,b),.19,.25)
                pole(name,"Galvanized",bridge(x,y,floor+.97),bridge(nx,y,floor+.97),.045,6)
            if i%2==0:
                beam(name,"Bark",bridge(x,-1.16,floor+2.81),bridge(x,1.16,floor+2.81),.20,.24)
    for sign in (-1,1):
        main=span*sign
        for y in (-1.05,1.05):
            at=bridge(main,y,0)
            pole(name,"Galvanized",bridge(main,y,ground(at.x,at.y)-.36),
                 bridge(main,y,floor-.28),.22,10)
        # Dogleg stair outside the impact barrier. Run and rise are measured
        # in metres: two parallel flights meet at a real intermediate landing.
        x1=main+sign*1.3; x2=main+sign*3.62; flight=12.0
        foot=bridge(x2,.64,0); base=ground(foot.x,foot.y)+.16
        half=(floor+base)*.5
        slab(name,"Bark",bridge,min(main,x1)-1.02,max(main,x1)+1.02,-1.20,.54,floor-.28,floor)
        slab(name,"Bark",bridge,min(x1,x2)-1.04,max(x1,x2)+1.04,flight,flight+1.58,half-.24,half)
        def rail(a,b,level):
            for p in (a,b):
                pole(name,"Galvanized",bridge(*p,level),bridge(*p,level+1.13),.054,7)
            for rise in (.55,1.08):
                pole(name,"Galvanized",bridge(*a,level+rise),bridge(*b,level+rise),.046,7)
        end=x1+sign*.98
        rail((main,-1.15),(end,-1.15),floor)
        rail((end,-1.15),(end,.54),floor)
        a=min(x1,x2)-.99; b=max(x1,x2)+.99
        rail((a,flight),(a,flight+1.52),half)
        rail((a,flight+1.52),(b,flight+1.52),half)
        rail((b,flight+1.52),(b,flight),half)
        for x,y,low,high in [(x1,1,floor,half),(x2,-1,half,base)]:
            count=max(2,round(abs(high-low)/.17))
            start=.54 if y==1 else flight
            end=flight if y==1 else .54
            for i in range(count):
                t=i/count; h=low+(high-low)*t
                a=start+(end-start)*t; b=start+(end-start)*(i+1)/count
                slab(name,"Bark",bridge,x-.94,x+.94,min(a,b)-.014,max(a,b)+.014,h-.10,h)
            for dx in (-.93,.93):
                beam(name,"Pit charcoal",bridge(x+dx,start,low-.16),bridge(x+dx,end,high-.16),.13,.25)
                pole(name,"Galvanized",bridge(x+dx,start,low+1.0),bridge(x+dx,end,high+1.0),.053,6)
                for j in range(5):
                    t=j*.25; a=start+(end-start)*t; h=low+(high-low)*t
                    pole(name,"Galvanized",bridge(x+dx,a,h-.05),bridge(x+dx,a,h+1.02),.04,6)
        for x in (x1-.8,x2+.8):
            at=bridge(x,flight+.86,0)
            pole(name,"Galvanized",bridge(x,flight+.86,ground(at.x,at.y)-.45),
                 bridge(x,flight+.86,half-.20),.16,8)
