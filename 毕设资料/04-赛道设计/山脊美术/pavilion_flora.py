"""Solid, metre-scale plants on the approach to the saddle and its descending turns."""
from math import atan2, cos, floor, hypot, pi, sin
from random import Random

from pavilion_rocks import pavilion_clearance, rock_footprint, shelf_surface


SAGE = "Pavilion bluegrass"
LEAF = "Pavilion leaf"
STRAW = "Pavilion dry grass"
IVORY = "Pavilion ivory"
MAUVE = "Pavilion harebell"
CLAY = "Pavilion seed clay"
OCHRE = "Pavilion ochre"
PLANT_COLOURS = {
    SAGE:(.165,.255,.133), LEAF:(.095,.194,.079), STRAW:(.30,.279,.151),
    IVORY:(.90,.84,.66), MAUVE:(.54,.44,.73), CLAY:(.34,.176,.115), OCHRE:(.55,.335,.115),
}


def blade(habitat, name, mat, base, azimuth, reach, rise, width, arch, fold):
    """A folded five-vertex blade. Both sides are lit by the foliage material."""
    x,y,z=base
    u,v=cos(azimuth),sin(azimuth)
    length=max(.002,hypot(reach,rise))
    nx,ny,nz=-rise*u/length,-rise*v/length,reach/length
    cx,cy=x+.49*reach*u,y+.49*reach*v
    cz=z+.55*rise+arch
    verts=[base,(cx-v*width,cy+u*width,cz),(cx+v*width,cy-u*width,cz),
           (cx+nx*fold,cy+ny*fold,cz+nz*fold),(x+reach*u,y+reach*v,z+rise)]
    habitat.add(name,mat,verts,((0,3,1),(0,2,3),(1,3,4),(3,2,4)))


def stem(habitat,name,mat,base,tip,radius):
    """Use the full width of each stalk; the broader stems retain a folded edge."""
    dx,dy,dz=(tip[i]-base[i] for i in range(3))
    run=max(.0001,hypot(dx,dy))
    sx,sy=-radius*dy/run,radius*dx/run
    vertices=[(p[0]+k*sx,p[1]+k*sy,p[2]) for p in (base,tip) for k in (-1,1)]
    if radius<.011:
        habitat.add(name,mat,vertices,((0,1,3,2),))
        return
    span=max(.0001,hypot(run,dz))
    offset=(dx*dz/(run*span)*radius,dy*dz/(run*span)*radius,-run/span*radius)
    vertices.extend(tuple(p[i]+offset[i] for i in range(3)) for p in (base,tip))
    habitat.add(name,mat,vertices,((0,4,5,2),(4,1,3,5)))


def pod(habitat,n,mat,p,radius,height,angle,sides=5):
    """A seed case or an unopened bud with a shoulder, calyx and pointed cap."""
    x,y,z=p
    verts=[(x,y,z-height*.30),(x,y,z+height)]
    for j in range(sides):
        a=angle+2*pi*j/sides
        verts.append((x+cos(a)*radius,y+sin(a)*radius,z+height*.28))
    faces=[]
    for j in range(sides):
        k=(j+1)%sides
        faces.extend(((0,2+k,2+j),(1,2+j,2+k)))
    habitat.add(n,mat,verts,faces)


def anemone(h,n,p,a,size,lean,r):
    """A tilted, scalloped cup of broad overlapping tepals, with a convex pollen disk."""
    ca,sa,cl,sl=cos(a),sin(a),cos(lean),sin(lean)
    def point(u,v,w):
        return (p[0]+size*(ca*(cl*u+sl*w)-sa*v),
                p[1]+size*(sa*(cl*u+sl*w)+ca*v),p[2]+size*(cl*w-sl*u))
    count=r.choice((5,6,7))
    phase=r.uniform(0,2*pi)
    ring=[]
    for j in range(count):
        phi=phase+2*pi*j/count
        extent=r.uniform(.92,1.06)
        for delta,rad,z in ((-.49,.69,.21),(-.27,.96,.30),(.17,1.0,.29)):
            angle=phi+2*pi*delta/count
            ring.append((extent*rad*cos(angle),extent*rad*sin(angle),z+r.uniform(-.04,.04)))
    # Petal tissue is paper thin. The lit reverse of the same curved surface
    # keeps the edge profile of each lobe, without drawing a second cone.
    vertices=[point(0,0,.11)]
    rim=len(ring)
    for u,v,w in ring:
        vertices.append(point(u,v,w))
    faces=[]
    for j in range(rim):
        k=(j+1)%rim
        faces.append((0,1+j,1+k))
    h.add(n,IVORY,vertices,faces)
    pollen=[point(0,0,.33)]+[point(.25*cos(j*pi/3),.25*sin(j*pi/3),.16) for j in range(6)]
    h.add(n,OCHRE,pollen,[(0,1+j,1+(j+1)%6) for j in range(6)])


def bell(h,n,p,a,size):
    """The calyx hangs from its pedicel; the flaring mouth points down and out."""
    ca,sa=cos(a),sin(a)
    def point(u,v,w):
        return (p[0]+size*(ca*(.60*u+.80*w)+sa*v),
                p[1]+size*(sa*(.60*u+.80*w)-ca*v),p[2]+size*(.80*u-.60*w))
    # Five shoulder vertices support a ten-point lobed rim. The reverse of
    # the corolla is the throat, including when seen from underneath the bell.
    verts=[point(0,0,0)]; faces=[]
    for j in range(5):
        ph=2*pi*j/5
        verts.append(point(.67*cos(ph),.67*sin(ph),.56))
    for j in range(10):
        ph=2*pi*j/10
        u,v=cos(ph),sin(ph)
        lobe=j%2==0
        lip=1.0 if lobe else .71
        depth=1.30 if lobe else 1.04
        verts.append(point(lip*u,lip*v,depth))
    for j in range(5):
        m,k=1+j,1+(j+1)%5
        p0,p1,p2=6+2*j,6+2*j+1,6+(2*j+2)%10
        faces.extend(((0,k,m),(m,k,p1),(m,p1,p0),(k,p2,p1)))
    h.add(n,MAUVE,verts,faces)


def grass(h,n,root,r,s,a,dry):
    x,y,z=root
    for j in range(r.randint(4,7)):
        direction=a+j*2.4+r.uniform(-.35,.35)
        mat=r.choice((SAGE,SAGE,LEAF,STRAW)) if dry else r.choice((SAGE,LEAF,SAGE))
        blade(h,n,mat,root,direction,s*r.uniform(.24,.50),s*r.uniform(.29,.66),
              s*r.uniform(.030,.049),s*r.uniform(.09,.18),s*.017)
    if dry and r.random()<.58:
        reach=s*r.uniform(.14,.28)
        joint=(x+reach*cos(a)*.45,y+reach*sin(a)*.45,z+s*.55)
        tip=(x+reach*cos(a),y+reach*sin(a),z+s*.83)
        stem(h,n,STRAW,root,joint,s*.009);stem(h,n,STRAW,joint,tip,s*.007)
        for j in range(3):
            f=(j+.5)/3
            k=tuple(joint[t]*(1-f)+tip[t]*f for t in range(3))
            d=a+j*2.53
            blade(h,n,STRAW,k,d,.07*s,.10*s,.017*s,.013*s,.014*s)


def herb(h,n,root,r,s,a,kind,flowering):
    x,y,z=root
    for j in range(r.randint(4,6)):
        direction=a+2.40*j+r.uniform(-.28,.28)
        blade(h,n,LEAF if j%2 else SAGE,root,direction,s*r.uniform(.22,.45),s*r.uniform(.18,.42),
              s*r.uniform(.077,.121),s*r.uniform(.05,.13),s*.031)
    if not flowering:return
    stems=1 if kind=='bells' else r.choice((1,2,2))
    for j in range(stems):
        direction=a+j*2.82
        reach=s*r.uniform(.17,.31)
        height=s*r.uniform(.67,.94)
        joint=(x+.34*reach*cos(direction),y+.34*reach*sin(direction),z+height*.57)
        tip=(x+reach*cos(direction),y+reach*sin(direction),z+height)
        stem(h,n,LEAF,root,joint,s*.015);stem(h,n,SAGE,joint,tip,s*.012)
        blade(h,n,SAGE,joint,direction+2.05,.23*s,.17*s,.057*s,.032*s,.018*s)
        if kind=='anemone':
            anemone(h,n,tip,a+r.uniform(-1,1),s*r.uniform(.114,.151),r.uniform(.56,1.13),r)
        elif kind=='bells':
            # Alternate three open bells along a bent raceme. Their combined
            # silhouette rises above the leaves without oversizing a single head.
            for k in range(3):
                t=.16+.39*k
                attach=tuple(joint[l]+t*(tip[l]-joint[l]) for l in range(3))
                d=a+(-1 if k==1 else 1)*(.85+.22*k)
                reach=s*(.125+.037*(2-k))
                end=(attach[0]+reach*cos(d),attach[1]+reach*sin(d),attach[2]+s*.048)
                stem(h,n,SAGE,attach,end,.009*s)
                bell(h,n,end,d+(0.37 if k==1 else -.37),s*r.uniform(.072,.099)*(1.12-.075*k))
        else:
            pod(h,n,CLAY,tip,.044*s,.125*s,direction)
        if kind!='bells' and r.random()<.38:
            # A supported second bud shows the growth direction of the plant.
            t=r.uniform(.17,.43)
            ax,ay,az=(joint[k]+t*(tip[k]-joint[k]) for k in range(3))
            d=direction-1.59
            end=(ax+.105*s*cos(d),ay+.105*s*sin(d),az+.15*s)
            stem(h,n,SAGE,(ax,ay,az),end,.007*s)
            pod(h,n,CLAY if kind=='seed' else SAGE,end,.028*s,.081*s,d)


def visible_shelf(h,station,x,y,head):
    """Test the approach rather than assuming proximity makes a low bank visible."""
    for behind in (6,9,13,17):
        i=station-behind
        cx,cy,eye=h.road[i]
        eye+=2.15
        dx,dy=x-cx,y-cy
        length=hypot(dx,dy)
        fx,fy=h.road[i+2,:2]-h.road[i-2,:2]
        if length>70 or (fx*dx+fy*dy)<.70*hypot(fx,fy)*length:continue
        if any(eye+(head-eye)*t<h.ground(cx+t*dx,cy+t*dy)+.15
               for t in (.14,.28,.43,.58,.72,.85,.94)):continue
        # Locate the line's crossing of the inner guardrail; use the nearest
        # station grade there, including the downhill portion of the approach.
        lo,hi=0.,1.
        for _ in range(4):
            mid=(lo+hi)*.5
            if h.signed_distance(cx+mid*dx,cy+mid*dy)>13.65:hi=mid
            else:lo=mid
        t=(lo+hi)*.5
        px,py=cx+t*dx,cy+t*dy
        neighbouring=h.road[i-2:station+4]
        j=((neighbouring[:,0]-px)**2+(neighbouring[:,1]-py)**2).argmin()
        if eye+(head-eye)*t>neighbouring[j,2]+1.25:return True
    return False


def build_pavilion_plants(habitat):
    """Bake broken drifts through stations 220–365. Return counts for reproducible QA."""
    r=Random(901334)
    # Each reach has a different distance from the road and exposure. Gaps are
    # intentional. Bunchgrasses link the wet lower strip and the flowering shelves.
    reaches=((220,246,21.5,4.3,.36),(239,265,24.2,5.0,.40),(253,282,22.4,4.4,.53),
             (270,296,23.1,6.0,.64),(285,310,22.0,5.6,.65),(301,330,23.8,4.6,.50),
             (321,349,21.2,3.8,.46),(340,365,25.2,5.3,.34))
    occupied=set(); counts={'grass':0,'foliage':0,'anemone':0,'bells':0,'seed':0}
    for index,(start,end,setback,spread,bloom) in enumerate(reaches):
        name=f"Saddle vegetation - bend {start} to {end}"
        successes=0
        colony_kinds=['grass']*9+['anemone']*5+['bells']*3+['seed']
        r.shuffle(colony_kinds)
        for tries in range(230):
            if successes>=18:break
            station=r.uniform(start,end)
            across=setback+spread*sin(station*.157+index*.63)+r.uniform(-3.2,3.2)
            dominant=colony_kinds[successes]
            along=r.uniform(-1.8,1.8)
            centre=habitat.station(int(station),across,along)
            # The open approach is a low meadow; a raised-shelf requirement
            # there would discard almost every planting before the bend.
            if index != 0 and (dominant!='grass' or successes%3==0):
                # From the driver's eye the lower verge disappears behind the
                # double rail. Find the first raised patch where flowers can
                # clear it without planting in the cliff face itself.
                for offset in (0,1.4,3.0,4.8,6.6,8.6,10.6):
                    probe=habitat.station(int(station),across+offset,along)
                    height=shelf_surface(habitat,*probe)-habitat.road[int(station),2]
                    if (.85<height<8.5 and hypot(*habitat.gradient(*probe))<1.37
                            and pavilion_clearance(habitat,*probe,.35) and not rock_footprint(*probe,.45)
                            and visible_shelf(habitat,int(station),*probe,height+habitat.road[int(station),2]+.51)):
                        centre=probe;break
                else:continue
            cx,cy=centre
            if not pavilion_clearance(habitat,cx,cy,.18) or rock_footprint(cx,cy,.24):continue
            tangent=habitat.road[(int(station)+1)%len(habitat.road),:2]-habitat.road[int(station)-1,:2]
            angle=atan2(tangent[1],tangent[0])+r.uniform(-.68,.68)
            ux,uy=cos(angle),sin(angle)
            showy=dominant in ('anemone','bells')
            dry=r.random()<.39; scale=r.uniform(.91,1.16)
            length=r.uniform(1.6,3.5); band=r.uniform(.50,1.4)
            # A rhizomatous colony has a full centre, a smaller fork and new
            # plants at its edges. Uniformly sampling its bounding strip leaves
            # isolated bright pixels at racing distance.
            if showy:
                length=r.uniform(1.85,2.8);band=r.uniform(.63,1.05)
            potential=r.randint(26,37) if showy else r.randint(12,21)
            placed=0
            for _ in range(potential):
                if showy:
                    lobe=r.choice((-.48,-.48,-.48,-.48,.19,.19,.72))
                    t=max(-1,min(1,r.gauss(lobe,.19)))
                    side=band*(r.gauss(0,.45)+sin(3.2*t)*.52)
                else:
                    t=r.uniform(-1,1)
                    side=band*(max(-1,min(1,r.gauss(0,.53)))+sin(t*2.8)*.30)
                x=cx+ux*length*t-uy*side; y=cy+uy*length*t+ux*side
                if habitat.signed_distance(x,y)<16.8 or not pavilion_clearance(habitat,x,y,.33) or rock_footprint(x,y,.30):continue
                key=(floor(x/.32),floor(y/.32))
                if key in occupied:continue
                gx,gy=habitat.gradient(x,y)
                if hypot(gx,gy)>1.46:continue
                occupied.add(key); placed+=1
                s=scale*r.uniform(.83,1.18); az=r.random()*2*pi
                root=(x,y,shelf_surface(habitat,x,y)-.037)
                if dominant=='grass' or r.random()<(.08 if showy else .18):
                    grass(habitat,name,root,r,s,az,dry);counts['grass']+=1
                else:
                    # The bank-facing side receives the open valley's light.
                    # Individual heads and offshoots still have different tilts.
                    if showy:
                        rx,ry=habitat.road[int(station),:2]
                        az=atan2(ry-y,rx-x)+r.uniform(-1.5,1.5)
                    flowering=r.random()<(min(.97,bloom+.39+.13*(1-abs(t))) if showy else bloom+.17)
                    herb(habitat,name,root,r,s,az,dominant,flowering)
                    counts[dominant if flowering else 'foliage']+=1
            if placed>=4:successes+=1
    return counts
