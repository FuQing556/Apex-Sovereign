"""Cut a real opening in the uphill face and join it to its original survey grid."""
from math import atan2, cos, hypot, pi, sin
from random import Random

from pavilion_rocks import SCHIST, SPLIT, MICA


def smooth(a,b,x):
    t=max(0.,min(1.,(x-a)/(b-a)))
    return t*t*(3.-2.*t)


def cave_ambient(site,x,y,z):
    u,v=site.uv(x,y)
    return 1.-.84*smooth(-2.4,8.4,v+.15*abs(u))


def cave_roof(site,x,y,z):
    """Encode the highest ENE shaft that can still reach an inner vertex."""
    u,v=site.uv(x,y)
    if v< -2.72:return 0.
    sx,sy=sin(64*pi/180),cos(64*pi/180)
    distance=(v+2.72)/max(.15,-(site.dx*sx+site.dy*sy))
    opening_u=u+distance*(site.dy*sx-site.dx*sy)
    if abs(opening_u)>5.37:return smooth(-2.72,-1.7,v)
    headroom=max(0.,4.48-2.64*(abs(opening_u)/5.37)**3.2-(z-site.h))
    ceiling=headroom/max(.01,hypot(distance,headroom))
    return (1.-ceiling)*smooth(-2.72,-1.7,v)


def terrain_triangle(samples,i,j,u,v):
    """Interpolate in the exact two triangles used by a Relief grid cell."""
    import numpy as np
    vector=samples.ndim==3
    if vector:u,v=u[:,None],v[:,None]
    return np.where(u>=v,(1-u)*samples[i,j]+(u-v)*samples[i+1,j]+v*samples[i+1,j+1],
                    (1-v)*samples[i,j]+(v-u)*samples[i,j+1]+u*samples[i+1,j+1])


def blend_roof_normals(mesh,xs,ys,heights,gx,gy):
    import numpy as np
    p=np.array([v.co[:] for v in mesh.vertices])
    _,corners=np.unique(np.round(p,5),axis=0,return_inverse=True)
    joined=np.zeros((corners.max()+1,3))
    for face in mesh.polygons:
        face.use_smooth=True
        weighted=np.array(face.normal)*face.area
        for vi in face.vertices:joined[corners[vi]]+=weighted
    def unit(v):return v/np.maximum(1.e-10,np.linalg.norm(v,axis=-1,keepdims=True))
    actual=unit(joined[corners])
    i=np.searchsorted(xs,p[:,0],side='right')-1;j=np.searchsorted(ys,p[:,1],side='right')-1
    u=(p[:,0]-xs[i])/(xs[i+1]-xs[i]);v=(p[:,1]-ys[j])/(ys[j+1]-ys[j])
    base=terrain_triangle(heights,i,j,u,v)
    # Original terrain normals are normalized per vertex before interpolation.
    surveyed=unit(np.stack((-gx,-gy,np.ones_like(gx)),axis=-1))
    host=unit(terrain_triangle(surveyed,i,j,u,v))
    displaced=np.clip((np.abs(base-p[:,2])-.10)/1.38,0,1)
    # Where the excavation visibly bends away from the mountain its local
    # folds may turn the normal. The entire boundary retains native shading.
    local=(displaced*displaced*(3-2*displaced)*.74)[:,None]
    mesh.normals_split_custom_set_from_vertices(unit(host*(1-local)+actual*local).tolist())


class RockChamber:
    def __init__(self,site):
        self.site=site
        self.bounds=None
        self.border=[]

    def register_grid(self,xs,ys):
        x,y=self.site.x,self.site.y
        a,b=xs.searchsorted((x-19.,x+15.))
        c,d=ys.searchsorted((y-18.,y+15.))
        self.bounds=(a,b,c,d)
        # Every point on the terrain edge appears once, counterclockwise. Its
        # position and height are copied exactly to the replacement's outer ring.
        self.border=([(xs[i],ys[c]) for i in range(a,b)]+
                     [(xs[b],ys[j]) for j in range(c,d)]+
                     [(xs[i],ys[d]) for i in range(b,a,-1)]+
                     [(xs[a],ys[j]) for j in range(d,c,-1)])

    def replaces_cell(self,i,j):
        a,b,c,d=self.bounds
        return a<=i<b and c<=j<d

    def build(self,ground,add):
        site=self.site
        def ground_z(u,v):
            x,y,_=site.xyz(u,v,0.)
            return ground(x,y)-site.h

        def surface(name,mat,points,indices):
            add(name,mat,[site.xyz(*p) for p in points],indices)

        def strips(name,ring0,ring1,material):
            slots={}
            n=len(ring0)
            for i in range(n):
                k=(i+1)%n
                slots.setdefault(material(i),[]).extend(((i,k,n+k),(i,n+k,n+i)))
            for mat,faces in slots.items():
                surface(name,mat,ring0+ring1,faces)

        # A wide dipping ceiling, an offset notch to the right, a sill scoured
        # through the middle. Profile points describe the mouth in tangential
        # order, from the right jamb over the lintel to the left jamb and floor.
        key=[(5.40,-2.63,1.68),(5.31,-2.42,2.92),(4.51,-2.43,3.39),
             (3.56,-2.06,4.52),(2.13,-1.78,4.73),(.16,-1.69,4.48),
             (-1.58,-1.71,4.75),(-3.45,-2.15,4.12),(-4.46,-2.55,3.16),
             (-5.21,-2.66,2.62),(-5.52,-2.87,1.10),(-4.95,-3.10,.02),
             (-4.08,-3.50,-.22),(-2.91,-3.85,-.28),(-1.60,-4.02,-.33),
             (-.13,-4.22,-.36),(1.48,-4.35,-.35),(3.14,-4.05,-.27),
             (4.25,-3.73,-.09),(5.01,-3.31,.29)]
        origin_v=-2.94
        # Sample each corner of the opening AND each vertex of the survey edge.
        # The extra edge samples are linear interpolants on its existing edges.
        edges=[(*site.uv(x,y),ground(x,y)-site.h) for x,y in self.border]
        def angle(p,stretch):return atan2((p[1]-origin_v)*stretch,p[0])%(2*pi)
        # The mouth's footprint is irregular; use its angular order to maintain
        # a nonintersecting surface even where a ledge projects forwards.
        key=sorted(key,key=lambda p:angle(p,3.8))
        edges=sorted(edges,key=lambda p:angle(p,1.))
        angles=sorted(set([angle(p,3.8) for p in key]+[angle(p,1.) for p in edges]))

        def intersect(ring,theta,stretch):
            ux,vy=cos(theta),sin(theta)/stretch
            for a,b in zip(ring,ring[1:]+ring[:1]):
                ex,ey=b[0]-a[0],b[1]-a[1]
                den=ux*ey-vy*ex
                if abs(den)<1.e-9:continue
                proj=(a[0]*ey-(a[1]-origin_v)*ex)/den
                t=(a[0]*vy-(a[1]-origin_v)*ux)/den
                if proj>0 and -.00001<=t<=1.00001:
                    return tuple(a[k]+max(0.,min(t,1.))*(b[k]-a[k]) for k in range(3))
            raise ValueError(('ridge cave perimeter',theta))

        outer=[intersect(edges,theta,1.) for theta in angles]
        lip=[intersect(key,theta,3.8) for theta in angles]
        # The shoulder is sampled from real relief. Close to the portal, broad
        # shelves project from the cliff, leaving the higher mountain above it.
        # On the downhill side the same annulus forms an apron of broken scree.
        rings=[lip]
        for t in (.021,.047,.077,.112,.157,.210,.273,.350,.450,.60,.75,.88,1.):
            row=[]
            for k,(a,b) in enumerate(zip(lip,outer)):
                u,v=(a[i]+(b[i]-a[i])*t for i in (0,1))
                h=ground_z(u,v)
                if t==1.:h=b[2]
                elif t<.45:
                    # Preserve the mountain gradient all the way to the lip.
                    # Fading a height *offset* leaves the roof pitched uphill;
                    # interpolating from a flat crown previously created a turf shelf.
                    h+=(a[2]-ground_z(a[0],a[1]))*(1.-smooth(0.,.45,t))
                    if a[2]>1.15:
                        # Broken beds displace the actual surface. There is
                        # continuous rock between the toe and the weathered top.
                        for left,right,height,dip,thickness,push in (
                            (-6.2,.55,5.02,.14,.60,.42),(-2.1,5.1,6.05,-.092,.75,.48),
                            (3.3,7.0,3.99,-.20,.62,.40),(-7.1,-4.05,3.21,.24,.53,.36)):
                            span=smooth(left,left+.9,u)*(1.-smooth(right-.8,right,u))
                            dz=h-(height+dip*u+.09*sin(u*1.2))
                            fold=smooth(-thickness,-.09,dz)*(1.-smooth(-.09,thickness*.75,dz))
                            v-=push*span*fold*smooth(0.,.055,t)
                row.append((u,v,h))
            rings.append(row)
        for j in range(len(rings)-1):
            # The ordinary cliff shader chooses grass, lichen and stone from
            # slope. A separate material ring here makes the entire portal
            # appear to have a manufactured surround.
            strips('Summit chamber - exposed brow',rings[j+1],rings[j],lambda i:'Meadow')

        # Turn the gallery behind its near buttress. It opens into a second bay
        # then pinches out against a tilted, folded back wall.
        galleries=[lip]
        for j,(d,w,h,offset) in enumerate(((1.0,.96,.96,-.14),(2.55,.91,.87,-.48),
                    (4.6,.80,.84,-.98),(6.1,.72,.79,-1.06),(8.15,.78,.81,-1.78),
                    (10.35,.62,.72,-2.28),(12.55,.47,.55,-2.92),(14.2,.19,.31,-3.25))):
            row=[]
            for i,(u,v,z) in enumerate(lip):
                a=angles[i];side=.28*sin(a*3.3+j*1.04)*w
                height=((z+.34)*h+(.13*sin(2*a+.7*j) if z>.48 else 0.)
                        -.34+.021*d)
                height+=(1.-smooth(.25,1.15,z))*(.065*sin(1.21*u+.38*d)+.095*cos(.49*u-.69*d))
                row.append((offset+u*w+side,v+d+.21*sin(2*a+j*.66),height))
            galleries.append(row)
        for j,(near,far) in enumerate(zip(galleries,galleries[1:])):
            def mineral(i):
                z=(lip[i][2]+lip[(i+1)%len(lip)][2])*.5
                if z<.29:return SCHIST
                if z<1.3 and j<3:return SCHIST
                return SPLIT if j>1 or z>3.5 else SCHIST
            strips('Summit chamber - inner gallery',near,far,mineral)
        final=galleries[-1]
        back=[sum(p[k] for p in final)/len(final) for k in range(3)]
        back[1]+=1.55;back[2]+=.21
        surface('Summit chamber - inner gallery',SPLIT,final+[back],
                [(i,(i+1)%len(final),len(final)) for i in range(len(final))])


        # Small eroded chips in the entrance sill. Sample its actual triangles
        # so low fragments settle into the bed rather than levitating.
        bed_triangles=[]
        for j in range(4):
            for aa,bb in ((rings[j],rings[j+1]),(galleries[j],galleries[j+1])):
                for i in range(len(aa)):
                    k=(i+1)%len(aa)
                    if lip[i][2]<1.4 and lip[k][2]<1.4:
                        bed_triangles.extend(((aa[i],aa[k],bb[k]),(aa[i],bb[k],bb[i])))
        def bed(u,v):
            for p,q,r in bed_triangles:
                x,y=u-p[0],v-p[1]
                a,b=q[0]-p[0],q[1]-p[1];c,d=r[0]-p[0],r[1]-p[1]
                det=a*d-b*c
                if abs(det)<1.e-6:continue
                f=(x*d-y*c)/det;g=(a*y-b*x)/det
                if f>=0 and g>=0 and f+g<=1.:
                    return p[2]+f*(q[2]-p[2])+g*(r[2]-p[2])
        # Broken floor beds crop out of the sediment at the outer sill. Their
        # irregular polygons dip laterally into the real floor at either end.
        for u0,u1,v0,rise,turn in ((-4.6,-1.6,-3.92,.14,.24),(-2.15,1.62,-2.51,.13,-.21),
                                   (1.72,4.6,-3.36,.19,.27),(-3.78,-.85,1.12,.13,.16),
                                   (-2.29,.61,3.07,.15,-.32),(.64,3.3,-4.67,.12,-.20)):
            pts=[];faces=[]
            for j in range(8):
                t=j/7;u=u0+t*(u1-u0);v=v0+turn*(u-u0)+.12*sin(6*t)
                wedge=sin(pi*t)**.72; halfwidth=.13+.31*wedge
                for dv,dh in ((-halfwidth,-.12),(-.52*halfwidth,rise*wedge),
                              (.65*halfwidth,rise*.31*wedge),(halfwidth,-.10)):
                    h=bed(u,v+dv)
                    if h is None:break
                    pts.append((u,v+dv,h+dh))
            if len(pts)!=32:continue
            for j in range(7):
                for k in range(3):
                    a=j*4+k
                    faces.append((a,a+4,a+5,a+1))
            surface('Summit chamber - gallery shale',SPLIT,pts,faces)
        rng=Random(192304)
        for centre_u,centre_v,count in ((-4.0,-3.9,41),(3.55,-4.1,32),(-2.,1.1,15),
                                        (1.3,-1.4,12),(-1.7,-4.6,11),(.72,3.3,9)):
            for _ in range(count):
                u=centre_u+rng.gauss(0.,.70);v=centre_v+rng.gauss(0.,.79)
                h=bed(u,v)
                if h is None:continue
                width=rng.uniform(.12,.42);length=width*rng.uniform(1.2,2.4)
                turn=rng.uniform(-.9,.5)
                pts=[];n=6
                for k in range(n):
                    a=2*pi*k/n+rng.uniform(-.18,.18)
                    x=width*cos(a);y=length*sin(a)
                    pts.append((u+x*cos(turn)-y*sin(turn),v+x*sin(turn)+y*cos(turn),h-.06))
                pts.append((u-width*.22,v+length*.10,h+width*rng.uniform(.3,.74)))
                surface('Summit chamber - gallery shale',rng.choice((SCHIST,SCHIST,SPLIT,MICA)),
                        pts,[(k,(k+1)%n,n) for k in range(n)])
