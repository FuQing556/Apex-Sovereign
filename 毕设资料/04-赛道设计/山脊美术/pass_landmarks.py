"""Roadside landmarks for the baked Ridge FBX. Ground coordinates are Blender Z-up metres."""
from math import cos, pi, sin
from mathutils import Vector


UP = Vector((0, 0, 1))
BOX = [(0,2,3,1),(4,5,7,6),(0,1,5,4),(2,6,7,3),(0,4,6,2),(1,3,7,5)]


def build_pass_landmarks(path, ground, river, add, pole):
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

    # The high northern hairpin cuts across a folded outcrop. Build the toe,
    # ledges, slanted joints and a broad backslope as a single closed landform.
    # The existing alpine material projects its schist on the steep faces and
    # lays meadow on the shelves without requiring new textures or materials.
    name = "North pass - schist cutting"
    rings = []
    stations = list(range(72,111,2))
    for k,station in enumerate(stations):
        centre,right,_ = section(station)
        outside = -right
        t = k/(len(stations)-1)
        weight = sin(pi*t)**.72
        depth = 3.3*sin(k*.65) + 1.4*cos(k*1.38)
        foot = 17.1 + .28*depth
        crest = (6.9 + 2.0*sin(k*.73) + .95*sin(k*1.91))*weight
        end_y = ground(*(centre+outside*foot)[:2])-.55
        front_y = end_y + (centre.z-1.0-end_y)*min(1, weight*2.3)
        shelf = .5+.5*cos(k*.90+.4*sin(k*.9))
        upper = .5+.5*sin(k*1.29)
        levels = [(foot, end_y-.6), (foot+.15,front_y), (foot+1.1,front_y+crest*.24),
                  (foot+.74,front_y+crest*(.33+.12*upper)),(foot+.77+1.05*shelf,front_y+crest*(.48+.04*upper)),
                  (foot+1.94,front_y+crest*.67),(foot+1.72,front_y+crest*.77),
                  (foot+1.82+1.04*upper,front_y+crest*.88),(foot+4.0,front_y+crest+1.1*weight),
                  (foot+7.0+1.03*depth,front_y+crest*.92),
                  (foot+12+depth,front_y*.63+crest*.34)]
        back = centre+outside*(foot+19.2+depth)
        levels.append((foot+19.2+depth, ground(back.x,back.y)-1))
        ring=[]
        for j,(offset,h) in enumerate(levels):
            p=centre+outside*offset
            # Displaced bedding planes remain continuous, unlike stacked props.
            p.z=h + (.33*sin(k*.71+j*.52)*weight if 2<j<10 else 0)
            ring.append(p)
        rings.append(ring)
    rock_verts=[p for ring in rings for p in ring]
    band=len(rings[0]); faces=[]
    for i in range(len(rings)-1):
        for j in range(band-1):
            a=i*band+j; b=a+band
            faces.extend([(a,a+1,b),(a+1,b+1,b)] if (i+j)%2 else [(a,a+1,b+1),(a,b+1,b)])
    add(name,"Meadow",rock_verts,[tuple(reversed(face)) for face in faces])

    # Individual fractured blocks interrupt the long bedding planes. Set the
    # back edge inside the rock and let the two tapered ends die into the face.
    for i in (3,5,8,9,12,14,16):
        _,inward,along=section(stations[i])
        layer=4 if i%3 else 6
        p=rings[i][layer]
        length=1.6+.68*(1+sin(i*1.8)); height=.80+.58*(1+cos(i*1.13))
        ends=[p-along*length+UP*.32,p+along*(length*.78)-UP*.28]
        front=[ends[0]+inward*.64+UP*.12,ends[1]+inward*.83-UP*.04]
        cap=[ends[0]-inward*.58+UP*height,ends[1]-inward*.84+UP*(height*.74)]
        pts=front+[front[0]+UP*(height*.83)+along*.34,front[1]+UP*(height*.48)-along*.21]+cap
        faces=[(0,1,3,2),(2,3,5,4),(0,2,4),(1,5,3)]
        oriented=[]
        for face in faces:
            normal=(pts[face[1]]-pts[face[0]]).cross(pts[face[2]]-pts[face[0]])
            # Point the top up and the large exterior shoulder towards traffic.
            target=inward if face==faces[0] else UP if face==faces[1] else -along if face==faces[2] else along
            if normal.dot(target)<0:face=tuple(reversed(face))
            oriented.append(face)
        add(name,"Meadow",pts,oriented)

    # Sparse bolts mark the stabilised section at the exit. Rods terminate in
    # the face itself, so they follow its height through the uphill turn.
    for i in (7,10,13,16):
        _,inward,_=section(stations[i])
        for layer in (3,6):
            p=rings[i][layer]
            pole(name,"Galvanized",p-inward*.09,p+inward*.11,.115,6)

    # The gauging station stands on the established creek's west bank, with a
    # maintenance walk and a marked gauge that extends down to the real water.
    name="East creek - hydrology station"
    z_stream=-19.4
    bank=river(z_stream)-4.8
    hut_x=307.75
    def creek(x,y,h):
        return Vector((hut_x+x,z_stream+y,h))
    deck=4.45
    slab(name,"Bark",creek,-3.78,4.1,-3.55,3.55,deck-.30,deck)
    for x in (-3.40,3.72):
        for y in (-3.1,3.1):
            p=creek(x,y,0);p.z=ground(p.x,p.y)-.45
            pole(name,"Pit charcoal",p,creek(x,y,deck),.19,8)
        beam(name,"Galvanized",creek(x,-3.1,1.3),creek(x,3.1,deck-.30),.09,.12)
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
    slab(name,"Pit ivory",creek,walk_end-.13,walk_end+.08,-.47,.47,.80,4.90)
    for i in range(1,8):
        slab(name,"Safety orange",creek,walk_end-.145,walk_end-.132,-.45,.45 if i%2==0 else .03,1+i*.46,1.13+i*.46)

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
