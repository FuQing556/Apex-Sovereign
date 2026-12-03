"""The east gorge footpath and the exposed beds on three outer faces. Metres, Z up."""
from math import ceil, cos, hypot, pi, sin, sqrt
import numpy as np


CENTRE = np.array((485., -121.))
STRIKE = np.array((cos(1.05), sin(1.05)))
FRONT = np.array((-STRIKE[1], STRIKE[0]))  # faces the driver's approach
UP = np.array((0., 0., 1.))
STONE = "Pavilion folded schist"
JOINT = "Pavilion fractured face"
GOLD = "Pavilion weathered mica"
TIMBER = "Bark"
ROOF = "Pit charcoal"
LIMESTONE = "Pavilion gorge limestone"
BRIDGE = "Gorge walk - voussoir bridge"
PATH = "Gorge walk - cliff stair"
PAVILION = "Gorge walk - bell pavilion"
BOX = [(0,2,3,1),(4,5,7,6),(0,1,5,4),(2,6,7,3),(0,4,6,2),(1,3,7,5)]
APPROACH = ((-78,13),(-69,10),(-58,7.8),(-50,6),(-40,4.2),(-31,2.2),(-21,0))
LANDING = ((21,0),(27,2.5),(33,4.3),(39,5.7),(45.5,5.7))
BEYOND = ((54.5,5.7),(60,6.6),(66,8.1),(75,10.0),(84,11.7))


def xy(t,v):
    return CENTRE + t*STRIKE + v*FRONT


def at(t,v,z):
    return np.r_[xy(t,v),z]


def cliff_walk_clear(x,y):
    """Tree-root exclusion, including crown overhang at the footpath and its two mouths."""
    if x<423 or x>549 or y< -197 or y> -31:return False
    p=np.array((x,y))-CENTRE
    t,v = np.dot(p,STRIKE),np.dot(p,FRONT)
    if (t-50)**2+(v-5.7)**2 < 9.5**2:return True
    for trail in (APPROACH,((-21,0),(21,0)),LANDING,BEYOND):
        for (ta,va),(tb,vb) in zip(trail,trail[1:]):
            dt,dv=tb-ta,vb-va
            f=max(0.,min(1.,((t-ta)*dt+(v-va)*dv)/(dt*dt+dv*dv)))
            if (t-ta-f*dt)**2+(v-va-f*dv)**2 < 5.1**2:return True
    return False


def member(add,name,mat,a,b,width,depth):
    a,b=np.asarray(a),np.asarray(b)
    along=b-a;along=along/np.linalg.norm(along)
    side=np.cross(along,UP if abs(along[2])<.93 else (0,1,0))
    side/=np.linalg.norm(side)
    crown=np.cross(side,along)
    add(name,mat,[(a if j<0 else b)+i*width*.5*side+k*depth*.5*crown
                  for k in (-1,1) for j in (-1,1) for i in (-1,1)],BOX)


def build_cliff_walk(ground,add,pole):
    def g(t,v):return ground(*xy(t,v))

    def prism(name,mat,ends,bottom,top):
        # The plan is counterclockwise viewed from above.
        n=len(ends)
        add(name,mat,[at(t,v,h(t,v)) for h in (bottom,top) for t,v in ends],
            [tuple(range(n-1,-1,-1)),tuple(range(n,2*n))]+
            [(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)])

    abut = [max(g(t,v) for v in (-1.65,0,1.65))+.75 for t in (-21,21)]
    def deck(t):return abut[0]+(t+21)*(abut[1]-abut[0])/42+.50*max(0,1-(t/21)**2)
    # Find the actual contact of each arch rib with the triangular bank.
    # Small bedded springers straddle that contact; the hill remains exposed
    # between them rather than becoming a solid retaining-wall facade.
    sections=29;rx=19.4;rise=9.8
    def arch_soffit(t):
        return deck(t)-rise-1.82+rise*sqrt(max(0,1-(t/rx)**2))
    for sign in (-1,1):
        for v in (-.86,.86):
            a,b=10.,rx
            for _ in range(13):
                m=(a+b)*.5
                if arch_soffit(sign*m)>g(sign*m,v):a=m
                else:b=m
            bearing=sign*(a+b)*.5
            foot=[(bearing-1.14,v-.63),(bearing+1.14,v-.63),
                  (bearing+1.14,v+.63),(bearing-1.14,v+.63)]
            prism(BRIDGE,LIMESTONE,foot,lambda t,u:g(t,u)-.85,lambda t,u:g(t,u)+.38)
        # Local bearing piers below the deck ends leave the space below open.
        for v in (-1.12,1.12):
            t=sign*20.5
            foot=g(t,v)
            pole(BRIDGE,LIMESTONE,at(t,v,foot-.55),at(t,v,foot+.38),.39,8)
            pole(BRIDGE,LIMESTONE,at(t,v,foot+.32),at(t,v,deck(t)-.27),.24,8)
    # Individual voussoirs enclose one open, shallow masonry arch.
    for k in range(sections):
        a=k*pi/sections+.003;b=(k+1)*pi/sections-.003
        profile=[]
        for phi,rim in ((a,0),(b,0),(b,1),(a,1)):
            t=(rx+rim*1.04)*cos(phi)
            profile.append((t,deck(t)-rise-1.82+(rise+rim*1.18)*sin(phi)))
        # Extrude the voussoir perpendicular to the bridge axis.
        add(BRIDGE,LIMESTONE,
            [at(t,v,h) for v in (-1.39,1.39) for t,h in profile],
            [(3,2,1,0),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)])
    for t in (-19,-15.5,-11,-5,0,5,11,15.5,19):
        top=deck(t)-.36
        spring=deck(t)-rise-1.82+(rise+1.18)*sqrt(max(0,1-(t/(rx+1.04))**2))
        for v in (-.85,.85):
            rect=[(t-.34,v-.31),(t+.34,v-.31),(t+.34,v+.31),(t-.34,v+.31)]
            prism(BRIDGE,LIMESTONE,rect,lambda a,b:spring-.19,lambda a,b:top)
    for i in range(12):
        a=-21+i*3.5;b=a+3.5
        prism(BRIDGE,LIMESTONE,[(a,-1.64),(b,-1.64),(b,1.64),(a,1.64)],
              lambda t,v:deck(t)-.43,lambda t,v:deck(t))
        for v in (-1.47,1.47):
            for h,width in ((.59,.095),(1.12,.16)):
                member(add,BRIDGE,TIMBER,at(a,v,deck(a)+h),at(b,v,deck(b)+h),width,width)
            if i==0:pole(BRIDGE,LIMESTONE,at(a,v,deck(a)-.02),at(a,v,deck(a)+1.24),.14,8)
            pole(BRIDGE,LIMESTONE,at(b,v,deck(b)-.02),at(b,v,deck(b)+1.24),.14,8)

    def lantern(name,t,v,h):
        pole(name,ROOF,at(t,v,h),at(t,v,h+.34),.078,6)
        pole(name,ROOF,at(t,v,h+.31),at(t,v,h+.40),.22,6)
        pole(name,"Amber opal",at(t,v,h+.40),at(t,v,h+.73),.155,6)
        pole(name,ROOF,at(t,v,h+.73),at(t,v,h+.86),.23,6)
    for t,v in ((-21,-1.47),(21,1.47)):lantern(BRIDGE,t,v,deck(t)+1.18)

    # The eaves run along the contour. A shallow timber perch reduces the cliff-side
    # drop; the deck and all six roof loads align with discrete rock sockets.
    ct,cv=50,5.7
    def hexagon(r):return [(ct+r*cos((k+.5)*pi/3),cv+.50*r*sin((k+.5)*pi/3)) for k in range(6)]
    base=hexagon(5.22)
    floor=max(g(t,v) for t,v in base)+.12
    prism(PAVILION,TIMBER,base,lambda t,v:floor-.20,lambda t,v:floor)
    columns=hexagon(3.61)
    for k,(t,v) in enumerate(columns):
        nt,nv=columns[(k+1)%6]
        bed=g(t,v)
        seat=min(floor-.22,bed+.41)
        pole(PAVILION,LIMESTONE,at(t,v,bed-.62),at(t,v,seat),.39,8)
        if floor-.18>seat+.04:
            pole(PAVILION,TIMBER,at(t,v,seat-.03),at(t,v,floor-.17),.22,8)
        member(add,PAVILION,TIMBER,at(t,v,floor-.30),at(nt,nv,floor-.30),.28,.27)
        if (k in (0,1,2) and floor-bed>1.28):
            member(add,PAVILION,TIMBER,at(t,v,max(bed+.43,floor-1.8)),
                   at(t+(nt-t)*.68,v+(nv-v)*.68,floor-.36),.16,.18)
        pole(PAVILION,STONE,at(t,v,floor),at(t,v,floor+.38),.31,8)
        pole(PAVILION,TIMBER,at(t,v,floor+.36),at(t,v,floor+3.77),.21,10)
        member(add,PAVILION,TIMBER,at(t,v,floor+3.53),at(nt,nv,floor+3.53),.25,.38)
        for u in (.18,.82):
            end=(t,v) if u<.5 else (nt,nv)
            member(add,PAVILION,TIMBER,at(*end,floor+2.72),
                   at(t+(nt-t)*u,v+(nv-v)*u,floor+3.46),.16,.18)
        if k not in (0,2,5):  # side entries and steps to lookout
            member(add,PAVILION,TIMBER,at(t,v,floor+.65),at(nt,nv,floor+.65),.34,.14)

    for far,near,drop in ((2.67,1.94,.15),(3.07,2.63,.30),(3.95,3.03,.45)):
        footprint=[(ct-1.65,cv+near),(ct+1.65,cv+near),
                   (ct+1.65,cv+far),(ct-1.65,cv+far)]
        prism(PAVILION,TIMBER,footprint,lambda t,v:floor-drop-.15,lambda t,v:floor-drop)
    for side,column in ((-1,2),(1,0)):
        anchor=at(*columns[column],floor-1.65)
        tip=at(ct+side*1.53,cv+3.86,floor-.58)
        member(add,PAVILION,TIMBER,anchor,tip,.21,.24)
        pole(PAVILION,TIMBER,tip,tip+1.15*UP,.102,8)
    member(add,PAVILION,TIMBER,at(ct-1.53,cv+3.86,floor+.55),at(ct+1.53,cv+3.86,floor+.55),.14,.17)

    # Six tile valleys widen out to upturned eaves. Narrow hip caps and a
    # continuous contrasting fascia outline the roof against the mountains.
    count=30; verts=[]; faces=[]
    profiles=((.23,6.95,0),(1.72,5.85,.06),(3.48,4.72,.20),(5.39,4.02,.68))
    for r,h,kick in profiles:
        for j in range(count):
            sector=j//5;f=(j%5)/5; a=(sector+.5)*pi/3;b=a+pi/3
            t=ct+r*((1-f)*cos(a)+f*cos(b))
            v=cv+.70*r*((1-f)*sin(a)+f*sin(b))
            verts.append(at(t,v,floor+h+kick*(abs(f-.5)*2)**2))
    for ring in range(len(profiles)-1):
        for i in range(count):
            j=(i+1)%count
            faces.append((ring*count+i,(ring+1)*count+i,(ring+1)*count+j,ring*count+j))
    tip=len(verts);verts.append(at(ct,cv,floor+6.95))
    faces.extend((tip,i,(i+1)%count) for i in range(count))
    add(PAVILION,ROOF,verts,faces)
    edges=verts[3*count:4*count]
    soffit=[at(ct,cv,floor+3.92)]+[p-.23*UP for p in edges]
    add(PAVILION,TIMBER,soffit,[(0,(i+1)%count+1,i+1) for i in range(count)])
    for i,a in enumerate(edges):
        b=edges[(i+1)%count]
        member(add,PAVILION,GOLD,a-.12*UP,b-.12*UP,.21,.22)
    for i in range(0,count,5):
        for k in range(3):
            member(add,PAVILION,STONE,verts[k*count+i]+.035*UP,verts[(k+1)*count+i]+.035*UP,.14,.13)
    pole(PAVILION,ROOF,at(ct,cv,floor+6.83),at(ct,cv,floor+7.52),.18,8)
    for i in (0,2):
        t,v=columns[i];lantern(PAVILION,ct+(t-ct)*.92,cv+(v-cv)*.92,floor+2.19)

    def walking_deck(trail,entry,exit):
        widths=.99
        heights=[max(g(t,v-widths),g(t,v+widths))+.19 for t,v in trail]
        heights[0]=entry;heights[-1]=exit
        for j,((a,v),(b,w)) in enumerate(zip(trail,trail[1:])):
            za,zb=heights[j:j+2];length=hypot(b-a,w-v)
            side=np.array((v-w,b-a))*widths/length
            step_count=max(1,ceil(abs(zb-za)/.175)) if abs(zb-za)>.11*length else 1
            for m in range(step_count):
                p=np.array((a,v))+np.array((b-a,w-v))*m/step_count
                q=np.array((a,v))+np.array((b-a,w-v))*(m+1)/step_count
                h=za+(zb-za)*m/step_count
                def surface(t,u):
                    return h if step_count>1 else za+(zb-za)*((t-a)*(b-a)+(u-v)*(w-v))/length**2
                prism(PATH,TIMBER,[p-side,q-side,q+side,p+side],
                      lambda t,u:surface(t,u)-.20,surface)
            # The outside rail follows every change of grade; the uphill
            # side opens to the bank. Trestles anchor the exposed end.
            n=max(1,ceil(length/3.1))
            for k in range(n+1):
                if k==n and j<len(trail)-2:continue
                f=k/n;t=a+(b-a)*f+side[0];u=v+(w-v)*f+side[1];h=za+(zb-za)*f
                bottom=min(h-.24,g(t,u)-.31)
                pole(PATH,TIMBER,at(t,u,bottom),at(t,u,h+1.09),.09,7)
                if h-g(t,u)>.92:
                    back_t=t-2.4*side[0];back_u=u-2.4*side[1]
                    shoe=min(h-.61,g(back_t,back_u)-.15)
                    member(add,PATH,TIMBER,at(back_t,back_u,shoe),at(t,u,h-.24),.17,.22)
                    pole(PATH,LIMESTONE,at(t,u,bottom-.24),at(t,u,bottom+.68),.20,7)
            for lift,r in ((.54,.045),(1.06,.073)):
                pole(PATH,TIMBER,at(a+side[0],v+side[1],za+lift),at(b+side[0],w+side[1],zb+lift),r,7)
            for sign in (-1,1):
                member(add,PATH,TIMBER,at(a+sign*side[0],v+sign*side[1],za-.23),
                       at(b+sign*side[0],w+sign*side[1],zb-.23),.18,.25)
    walking_deck(APPROACH,g(*APPROACH[0])+.08,deck(-21))
    walking_deck(LANDING,deck(21),floor)
    walking_deck(BEYOND,floor,g(*BEYOND[-1])+.08)

    beds=exposed_beds(ground,add)
    return {"bridge span m":42,"middle clearance m":round(deck(0)-rise-1.82+rise-g(0,0),2),
            "pavilion floor":round(floor,2),"exposed beds":beds}


# Plan traces cross the contours obliquely. Gaps at the ends leave stretches
# of the original bare face between beds. Width is measured across the dip.
BED_GROUPS={
    "East gorge": (
        (3.7,((438,-221),(448,-205),(455,-194),(454,-184),(463,-169))),
        (3.6,((471,-197),(479,-190),(484,-184),(489,-174))),
        (4.1,((515,-116),(525,-106),(528,-97),(541,-92),(550,-84))),
    ),
    "North cirque": (
        (8.6,((272,362),(279,351),(289,344),(304,334),(310,321),(318,317))),
        (5.9,((302,364),(321,350),(325,343),(343,332),(353,318))),
        (6.8,((338,357),(347,348),(361,338),(366,328))),
    ),
    "South cataract": (
        (5.4,((269,-437),(279,-434),(291,-431),(308,-425),(318,-427))),
        (8.1,((310,-449),(324,-444),(338,-441),(344,-437),(361,-433))),
    ),
}


def exposed_beds(ground,add):
    count=0
    for face_group,beds in BED_GROUPS.items():
        name="Gorge walk - "+face_group+" rock face"
        for scale,plan in beds:
            guide=np.array(plan,dtype=float)
            run=np.r_[0,np.cumsum(np.linalg.norm(np.diff(guide,axis=0),axis=1))]
            s=np.linspace(0,run[-1],max(6,round(run[-1]/4.1)))
            centres=np.column_stack([np.interp(s,run,guide[:,k]) for k in range(2)])
            rings=[]
            mid=centres[len(centres)//2]
            gradient=np.array((ground(mid[0]+2,mid[1])-ground(mid[0]-2,mid[1]),
                               ground(mid[0],mid[1]+2)-ground(mid[0],mid[1]-2)))
            tangent=centres[-1]-centres[0]
            sign=1 if np.dot((-tangent[1],tangent[0]),-gradient)>0 else -1
            for i,(x,y) in enumerate(centres):
                f=s[i]/s[-1];weight=sin(pi*f)**.74
                tangent=centres[min(i+1,len(s)-1)]-centres[max(i-1,0)]
                downhill=sign*np.array((-tangent[1],tangent[0]))/np.linalg.norm(tangent)
                width=scale*(.18+.82*weight)*(1+.13*sin(s[i]*.13+count))
                ring=[]
                profile=((-0.8,-.78),(-.36,.14),(.42,.53),(.62,.46),(.81,.03),(1.16,-.91))
                for side,rise in profile:
                    q=np.array((x,y))+downhill*width*side
                    h=ground(*q)
                    # Heights are local departures from each surveyed vertex.
                    # Even a very steep hillside cannot turn an overhang into
                    # a tall blade. Cross-sections never double back in plan.
                    z=h+min(1.9,max(-1.1,rise*width))*weight-.56*(1-weight)
                    ring.append((*q,z))
                rings.append(ring)
            for strip in range(5):
                vs=[];fs=[]
                for i in range(len(rings)-1):
                    a,b=rings[i:i+2]
                    poly=np.array((a[strip],a[strip+1],b[strip+1],b[strip]))
                    normal=np.cross(poly[1]-poly[0],poly[3]-poly[0])
                    start=len(vs);vs.extend(poly)
                    fs.append(tuple(start+j for j in ((0,1,2,3) if normal[2]>=0 else (3,2,1,0))))
                add(name,"Meadow",vs,fs)
            count+=1
    return count
