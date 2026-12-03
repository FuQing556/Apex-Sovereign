"""Riparian woodland, sedges and flowering shrubs around the two tarns and east valley."""
from math import atan2, cos, floor, hypot, pi, sin
from random import Random

from pavilion_flora import blade
from ridge_ecology import TARNS

COLOURS = {
    "Valley alder bark": (.108,.105,.083), "Valley willow bark": (.175,.170,.126),
    "Valley willow leaf": (.142,.231,.089),
    "Valley silver reed": (.261,.306,.157), "Valley straw": (.382,.328,.177),
}


def leaf_fan(h,group,root,span,height,heading,material,rng,tile=0):
    """Three bowed branches occupy different planes, including the overhead view."""
    x,y,z=root
    node=group.replace("Valley banks","Valley sprays")
    for i,pitch in enumerate((.32,.74,1.35)):
        a=heading+i*2.16+rng.uniform(-.29,.29)
        extent=span*rng.uniform(.81,1.15)
        dx,dy=cos(a)*extent*.5,sin(a)*extent*.5
        tx,ty=-sin(a)*height*pitch,cos(a)*height*pitch
        top=height*(1.06-.19*i)
        mid=(x+tx*.53,y+ty*.53,z+top*.66)
        vs=[(x-dx*.62,y-dy*.62,z),(x+dx*.62,y+dy*.62,z),
            (mid[0]-dx,mid[1]-dy,mid[2]),(mid[0]+dx,mid[1]+dy,mid[2]),
            (x+tx-dx*.85,y+ty-dy*.85,z+top),(x+tx+dx*.85,y+ty+dy*.85,z+top)]
        u0,u1=((tile+.015)/3,(tile+.985)/3) if material=="Alpine wildflowers" else (0.,1.)
        if rng.random()<.5:u0,u1=u1,u0
        h.add(node,material,vs,((0,1,3,2),(2,3,5,4)))
        h.uv.setdefault((node,material),[]).extend(((u0,0),(u1,0),(u0,.56),(u1,.56),(u0,1),(u1,1)))


def tree(h,group,x,y,z,height,willow,r):
    wood="Valley willow bark" if willow else "Valley alder bark"
    tilt=r.uniform(0,2*pi)
    base=(x,y,z-.24)
    fork=(x+.08*height*cos(tilt),y+.08*height*sin(tilt),z+height*.31)
    h.pole(group,wood,base,fork,height*r.uniform(.023,.033),6)
    for j in range(r.choice((3,4,5))):
        a=tilt+j*2.4+r.uniform(-.45,.45)
        reach=height*(.35 if willow else .24)*r.uniform(.6,1.2)
        joint=(fork[0]+reach*.56*cos(a),fork[1]+reach*.56*sin(a),z+height*r.uniform(.48,.65))
        tip=(fork[0]+reach*cos(a),fork[1]+reach*sin(a),z+height*r.uniform(.69,.92))
        h.pole(group,wood,fork,joint,height*.013,5)
        h.pole(group,wood,joint,tip,height*.008,4)
        leaf_fan(h,group,joint,height*(.53 if willow else .43),height*r.uniform(.34,.49),a,"Birch canopy",r)
        leaf_fan(h,group,tip,height*.33,height*.25,a+.9,"Birch canopy",r)


def scrub(h,group,x,y,z,size,flowering,r):
    for j in range(r.randint(2,4)):
        a=r.uniform(0,2*pi)
        px=x+size*.33*cos(a);py=y+size*.33*sin(a)
        at=(px,py,h.ground(px,py)-.035)
        leaf_fan(h,group,at,size*r.uniform(.81,1.32),size*.65,a,"Birch canopy",r)
        if flowering:
            leaf_fan(h,group,at,size*.76,size*r.uniform(.39,.71),a+.7,"Alpine wildflowers",r,1 if j else 2)


def sedge(h,group,root,r):
    a=r.uniform(0,2*pi);s=r.uniform(.48,1.08)
    for j in range(r.randint(5,8)):
        phi=a+j*2.40+r.uniform(-.28,.28)
        tint=r.choice(("Valley willow leaf","Valley silver reed","Valley silver reed","Valley straw"))
        blade(h,group,tint,root,phi,s*r.uniform(.26,.68),s*r.uniform(.36,.94),
              s*r.uniform(.028,.057),s*.15,s*.025)


def build_valley_banks(h,levels,occupied,clear):
    r=Random(96731)
    # Each clump seeds a small community; clearings overlook the water and
    # cliffs stay exposed. Nothing is placed in a repeating ring around a lake.
    stats=[0,0,0,0]
    def habitat_site(label,x,y,radius,heading,water,bank):
        group="Valley banks - "+label
        used=set()
        for _ in range(110):
            a,b=r.gauss(0,radius),r.gauss(0,radius*.49)
            if hypot(a/radius,b/(radius*.49))>1.72:continue
            xx=x+a*cos(heading)-b*sin(heading);yy=y+a*sin(heading)+b*cos(heading)
            z=h.ground(xx,yy)
            # Distance below the road is intentional. Reed belts stop at the
            # waterline and willows give way to dry exposed stone on the scree.
            if clear(xx,yy) or h.signed_distance(xx,yy)>-27:continue
            if bank:
                cx,cy,rx,ry=bank
                q=hypot((xx-cx)/rx,(yy-cy)/ry)
                if z<water+.12 or q<.93 or (q<1.13 and h.wet(xx,yy) and z<water+.38):continue
                if q>1.20 and h.wet(xx,yy):continue
            elif h.wet(xx,yy) or z>-54:continue
            grade=hypot(h.ground(xx+1,yy)-h.ground(xx-1,yy),
                        h.ground(xx,yy+1)-h.ground(xx,yy-1))*.5
            if grade>1.12:continue
            key=(floor(xx/2.),floor(yy/2.))
            if key in used:continue
            used.add(key)
            moist=bank and z-water<5
            cell=(floor(xx/3.6),floor(yy/3.6))
            room=not any((cell[0]+i,cell[1]+j) in occupied for i in (-1,0,1) for j in (-1,0,1))
            choice=r.random()
            if choice<.15 and room and grade<.90:
                tree(h,group,xx,yy,z,r.uniform(4.8,10.2),bool(moist or r.random()<.4),r)
                occupied.add(cell);stats[0]+=1
            elif choice<.44 and grade<.98:
                bloom=not moist and sin(.23*xx+.12*yy)+.6*cos(.17*yy)>.08
                scrub(h,group,xx,yy,z-.10,r.uniform(.83,1.9),bloom,r)
                stats[1]+=1;stats[3]+=int(bloom)
            else:
                sedge(h,group,(xx,yy,z-.05),r);stats[2]+=1

    # Separated planting sites leave stretches of open shoreline between stands.
    arcs=(((.64,1.22,16), (2.74,1.22,18), (3.88,1.53,21), (5.02,1.34,15)),
          ((.70,1.47,22), (1.63,1.30,15), (3.34,1.35,16), (4.62,1.20,15)))
    for bank,water,sites,label in zip(TARNS,levels,arcs,("south tarn","north tarn")):
        cx,cy,rx,ry=bank
        for angle,distance,radius in sites:
            x=cx+rx*distance*cos(angle);y=cy+ry*distance*sin(angle)
            habitat_site(label,x,y,radius,atan2(ry*cos(angle),-rx*sin(angle)),water,bank)
    for x,y,radius,angle in ((335,-125,27,.49),(363,-83,33,1.15),(397,-64,25,.72),
                              (389,-103,18,.23),(425,-62,17,-.26)):
        habitat_site("east hollow",x,y,radius,angle,None,None)
    return dict(zip(("trees","shrubs","sedge clumps","shrubs in flower"),stats))
