"""Near-bank wildflower colonies, flowering cherry trees, rock buttresses and two mountain cascades."""
from math import atan2, cos, sin, pi, hypot, floor
from random import Random

import numpy as np
from pavilion_trees import build_mountain_cherry


# Both routes follow drainage on the actual opposite faces. The southern falls
# are seen over the rail on the approach to the saddle. The northern burn faces
# the outbound straight, then opens up again on the run back to the paddock.
FALLS = (
    ("South falls", [(125,-585),(144,-546),(165,-523),(171,-481),(202,-442),(237,-408),(245,-385),
                     (233,-378),(219,-378),(209,-368),(199,-358),(195,-345),(183,-338),(165,-330)], 8.7),
    ("North falls", [(-307,476),(-292,442),(-276,435),(-255,399),(-250,377),(-223,345),(-200,321),
                     (-183,299),(-163,279),(-144,259),(-119,245),(-106,242),(-81,256),(-56,266)], 6.8),
)

TARNS=((165,-330,31,23),(-56,266,26,20))
FLOWER_SLOPES=((29,72,16,31,.20),(147,163,22,19,-.36),(245,-18,25,20,.15))

def carve_cascade_channels(xs,ys,terrain):
    """Cut the gorge before baking the landscape and its lighting."""
    channels={}
    for (name,points,width),(cx,cy,rx,ry) in zip(FALLS,TARNS):
        points=np.asarray(points,dtype=float)
        stations=np.r_[0,np.cumsum(np.linalg.norm(np.diff(points,axis=0),axis=1))]
        s=np.linspace(0,stations[-1],int(stations[-1]/2.15)+1)
        xy=np.column_stack([np.interp(s,stations,points[:,k]) for k in range(2)])
        inside=np.flatnonzero(((xy[:,0]-cx)/rx)**2+((xy[:,1]-cy)/ry)**2<.83)
        end=inside[0]+1 if len(inside) else len(s)
        s,xy=s[:end],xy[:end]
        i=np.searchsorted(xs,xy[:,0])-1;j=np.searchsorted(ys,xy[:,1])-1
        u=(xy[:,0]-xs[i])/(xs[i+1]-xs[i]);v=(xy[:,1]-ys[j])/(ys[j+1]-ys[j])
        bed=np.where(u>v,(1-u)*terrain[i,j]+(u-v)*terrain[i+1,j]+v*terrain[i+1,j+1],
                     (1-v)*terrain[i,j]+(v-u)*terrain[i,j+1]+u*terrain[i+1,j+1])
        level=np.maximum.accumulate((bed+.54)[::-1])[::-1]
        lips=(.13,.34,.57) if name=="South falls" else (.18,.41,.69)
        progress=s/s[-1]
        w=width*(1.19+.50*np.sin(pi*progress)**.7+.18*np.sin(s*.043+.4))
        for k,(lip,factor,spread) in enumerate(zip(lips,(1.2,1.02,.69),(.064,.079,.089))):
            w+=width*factor*np.exp(-((progress-lip-.024)/spread)**2)
            edge=int(lip*(len(s)-1));start=max(0,edge-5-k%2)
            level[start:edge+1]=np.maximum(level[start:edge+1],level[start]-.15)
        # Leave room for landscape triangles straddling the banks. The finer
        # rock bed below joins the edge of the cut to the water surface.
        for (x,y),height,span in zip(xy,level,w):
            inner=span*.62+5.;outer=inner+13.
            a,b=np.searchsorted(xs,[x-outer,x+outer]);c,d=np.searchsorted(ys,[y-outer,y+outer])
            dist=np.hypot(xs[a:b,None]-x,ys[None,c:d]-y)
            t=np.clip((outer-dist)/(outer-inner),0,1)
            part=terrain[a:b,c:d]
            part-=np.maximum(0,part-(height-1.1))*t*t*(3-2*t)
        channels[name]=(s,xy,level,w,lips)
    return channels


def flower_cover(x,y,distance):
    mask=0.
    for cx,cy,rx,ry,a in FLOWER_SLOPES:
        dx,dy=x-cx,y-cy
        if abs(dx)>rx+ry or abs(dy)>rx+ry:continue
        u=(cos(a)*dx+sin(a)*dy)/rx
        v=(-sin(a)*dx+cos(a)*dy)/ry
        q=u*u+v*v+.11*sin(.35*dy+.10*dx)+.07*cos(.37*dx-.17*dy)
        mask=max(mask,min(1,(1.14-q)*1.9))
    return mask*max(0,min(1,(distance(x,y)-16.6)*.36)) if mask>0 else 0.


def sculpt_tarns(xs,ys,heights):
    """A shallow receiving basin in each alluvial valley. Return the two shore levels."""
    levels=[]
    for x,y,rx,ry in TARNS:
        i,j=np.abs(xs-x).argmin(),np.abs(ys-y).argmin()
        water=heights[i,j]+1.15
        levels.append(water)
        r=np.sqrt(((xs[:,None]-x)/rx)**2+((ys[None,:]-y)/ry)**2)
        weight=np.clip((1.55-r)/.38,0,1);weight=weight*weight*(3-2*weight)
        bank=water+np.minimum(4.4,3.6*(r**2-1))
        heights+=weight*(bank-heights)
    return levels


class RidgeEcology:
    def __init__(self, road, ground, signed_distance, clear, add, pole):
        self.road=road
        self.ground=ground
        self.signed_distance=signed_distance
        self.clear=clear
        self.add=add
        self.pole=pole
        self.uv={}
        self.rng=Random(619817)
        self.cherries=[]
        self.flower_count=0
        self.crag_count=0
        self.modelled_trees=0
        self.channels={}
        for _,points,width in FALLS:
            radius=width*1.65+2.7
            for (ax,ay),(bx,by) in zip(points,points[1:]):
                dx,dy=bx-ax,by-ay
                entry=(ax,ay,dx,dy,1/(dx*dx+dy*dy),radius*radius)
                for i in range(floor((min(ax,bx)-radius)/32),floor((max(ax,bx)+radius)/32)+1):
                    for j in range(floor((min(ay,by)-radius)/32),floor((max(ay,by)+radius)/32)+1):
                        self.channels.setdefault((i,j),[]).append(entry)

    def wet(self,x,y):
        for cx,cy,rx,ry in TARNS:
            if ((x-cx)/rx)**2+((y-cy)/ry)**2<1.22:return True
        for ax,ay,dx,dy,inv,squared in self.channels.get((floor(x/32),floor(y/32)),()):
            u,v=x-ax,y-ay
            t=max(0,min(1,(u*dx+v*dy)*inv))
            if (u-dx*t)**2+(v-dy*t)**2<squared:return True
        return False

    def station(self, index, across, along=0):
        i=index%len(self.road)
        f=self.road[(i+1)%len(self.road),:2]-self.road[i-1,:2]
        f=f/np.linalg.norm(f)
        return self.road[i,:2]+across*np.array((f[1],-f[0]))+along*f

    def gradient(self,x,y):
        g=self.ground
        return (g(x+1,y)-g(x-1,y))*.5,(g(x,y+1)-g(x,y-1))*.5

    def patch(self,n,m,vertices,uv):
        self.add(n,m,vertices,[(0,1,2,3)])
        self.uv.setdefault((n,m),[]).extend(uv)

    def bough(self,n,root,tip,width,angle,mat,tile=0):
        # A spray opens from the wood. Bending the card towards its growing tip
        # preserves the horizontal, tiered habit of the wild cherry crown.
        dx,dy=cos(angle)*width*.5,sin(angle)*width*.5
        x,y,z=root;tx,ty,tz=tip
        u0,u1=((tile+.012)/3,(tile+.988)/3) if mat=="Alpine wildflowers" else (0,1)
        self.patch(n,mat,[(x-dx,y-dy,z),(x+dx,y+dy,z),(tx+dx,ty+dy,tz),(tx-dx,ty-dy,tz)],
                   [(u0,0),(u1,0),(u1,1),(u0,1)])

    def on_pavilion_approach(self,x,y):
        if y>-23 or y<-273 or x<-94 or x>289:return False
        offset=self.road[:,:2]-(x,y)
        nearest=int(np.argmin(offset[:,0]**2+offset[:,1]**2))
        return 220<=nearest<=365

    def cherry(self,n,x,y,height):
        r=self.rng
        if self.on_pavilion_approach(x,y):
            build_mountain_cherry(self,x,y,height)
            self.modelled_trees+=1
            return
        z=self.ground(x,y)-.20;size=height/6
        lean=r.uniform(0,2*pi)
        p=np.array((x,y,z));j=p+size*np.array((.32*cos(lean),.32*sin(lean),1.8))
        self.pole(n,"Bark",p,j,.19*size,8)
        turns=r.randint(5,7)
        for k in range(turns):
            angle=(k/turns)*2*pi+lean+r.uniform(-.33,.33)
            reach=size*r.uniform(2.2,3.7)
            unit=np.array((cos(angle),sin(angle),0))
            elbow=j+unit*reach*.43+(0,0,size*r.uniform(1.1,2.1))
            self.pole(n,"Bark",j,elbow,.085*size,6)
            for side in (-1,1):
                angle2=angle+side*r.uniform(.24,.7)
                u=np.array((cos(angle2),sin(angle2),0))
                end=elbow+u*reach*.60+(0,0,size*r.uniform(.42,1.20))
                self.pole(n,"Bark",elbow,end,.034*size,5)
                # Read as a crown from the driving line: opaque flower clusters
                # in the interior, fine independent sprays on its perimeter.
                for layer in range(3):
                    a=angle2+layer*2.10
                    start=end-u*(.38*size)+np.array((cos(a)*.30,sin(a)*.30,-.49))*size
                    tip=start+np.array((cos(a)*.76,sin(a)*.76,1.60))*size
                    self.bough(n,start,tip,size*r.uniform(2.45,3.15),a+pi/2,"Cherry blossom clusters")
                for spray in range(4):
                    a=angle2+(spray-1.5)*.83+r.uniform(-.17,.17)
                    start=elbow+(end-elbow)*r.uniform(.48,1.08)
                    twig=start+np.array((cos(a)*.78,sin(a)*.78,r.uniform(.78,1.5)))*size
                    self.bough(n,start,twig,size*r.uniform(1.75,2.45),a+pi*.5,"Wild cherry sprays")

    def plant(self):
        r=self.rng
        # Each colony follows a different inner terrace. At driving speed one
        # sees fields with a dominant species, with small pockets at their edge.
        colonies=((22,18,0),(52,12,2),(79,17,0),(106,12,1),(155,15,1),(192,14,2),
                  (217,16,0),(250,14,2),(284,15,1),(310,16,0),(343,15,2),(386,16,1),(418,17,0))
        for station,span,kind in colonies:
            n=f"Flower bank {station}"
            for _ in range(20):
                local=station+r.randrange(-span,span+1)
                cx,cy=self.station(local,r.uniform(19,37))
                if self.clear(cx,cy):continue
                angle=r.uniform(0,2*pi)
                length=r.uniform(2.1,6.4);width=r.uniform(1.1,3.2)
                for _ in range(20):
                    u=r.gauss(0,.62)*length;v=r.gauss(0,.58)*width
                    x=cx+u*cos(angle)-v*sin(angle);y=cy+u*sin(angle)+v*cos(angle)
                    if self.signed_distance(x,y)<16.5 or self.clear(x,y) or self.on_pavilion_approach(x,y):continue
                    gx,gy=self.gradient(x,y)
                    grade=hypot(gx,gy)
                    if grade>1.10:continue
                    m=kind if r.random()<.90 else (kind+1)%3
                    # Crossed tufts tilt with the ledge. Sample all feet separately:
                    # a wide phlox cushion must not hover on the downhill side.
                    s=r.uniform(.60,1.18)
                    h=(.65 if m==0 else .80)*s
                    a=atan2(gx,-gy)+r.uniform(-.30,.30) if grade>.50 else r.uniform(0,pi)
                    for orient in (a,a+pi*.51):
                        tuft_radius=s*(.33 if grade>.50 and orient!=a else .58)
                        dx,dy=cos(orient)*tuft_radius,sin(orient)*tuft_radius
                        z0=self.ground(x-dx,y-dy)-.055;z1=self.ground(x+dx,y+dy)-.055
                        t0=(m+.012)/3;t1=(m+.988)/3
                        self.patch(n,"Alpine wildflowers",[(x-dx,y-dy,z0),(x+dx,y+dy,z1),
                                   (x+dx+.10,y+dy,z1+h),(x-dx+.10,y-dy,z0+h)],[(t0,0),(t1,0),(t1,1),(t0,1)])
                    self.flower_count+=1
        for station,stations in ((45,(41,46,52)),(76,(76,83,90,95)),(164,(158,165,171)),
                                 (204,(194,198,204,214)),(301,(294,303,311,318)),
                                 (353,(345,350,354)),(387,(380,388,394)),(425,(421,428))):
            for i in stations:
                for attempt in range(10):
                    x,y=self.station(i,r.uniform(20,34),r.uniform(-2,2))
                    if self.signed_distance(x,y)<19.0 or self.clear(x,y):continue
                    if hypot(*self.gradient(x,y))>1.5:continue
                    if any(hypot(x-a,y-b)<6.6 for a,b in self.cherries):continue
                    self.cherries.append((x,y))
                    self.cherry(f"Cherry grove {station}",x,y,r.uniform(4.8,8.0))
                    break
        for i,(cx,cy,rx,ry,a) in enumerate(FLOWER_SLOPES):
            n=f"Flower bank ridge {i}"
            for _ in range(580):
                x=cx+r.uniform(-rx,rx);y=cy+r.uniform(-ry,ry)
                weight=flower_cover(x,y,self.signed_distance)
                gx,gy=self.gradient(x,y);grade=hypot(gx,gy)
                if weight<.10 or r.random()>weight or self.clear(x,y) or grade>1.10 or self.on_pavilion_approach(x,y):continue
                species=0 if sin(x*.19)+cos(y*.25)>-.4 else 1 if i%2==0 else 2
                angle=atan2(gx,-gy)+r.uniform(-.32,.32) if grade>.50 else r.random()*pi
                for a,span in ((angle,.80),(angle+1.20,.46 if grade>.50 else .76)):
                    dx,dy=cos(a)*span,sin(a)*span
                    h=r.uniform(.68,.98)
                    z0=self.ground(x-dx,y-dy)-.06;z1=self.ground(x+dx,y+dy)-.06
                    u0,u1=(species+.012)/3,(species+.988)/3
                    self.patch(n,"Alpine wildflowers",[(x-dx,y-dy,z0),(x+dx,y+dy,z1),
                           (x+dx+.13,y+dy,z1+h),(x-dx+.13,y-dy,z0+h)],[(u0,0),(u1,0),(u1,1),(u0,1)])
                self.flower_count+=1
        for i,(x,y,h) in enumerate(((34,72,8),(31,80,6.5),(56,-148,8.4),(64,-166,8.2),(77,-172,6.3))):
            if self.signed_distance(x,y)<18 or self.clear(x,y):continue
            self.cherries.append((x,y));self.cherry(f"Cherry grove terrace {i//2}",x,y,h)

    def crag(self,n,x,y,length,width,rise):
        # Irregular slivers of folded rock emerge from a shared bedding plane.
        # Every foot joins the triangulated terrain; the exposed face is always
        # on the downhill side. Upper benches can carry trees between ribs.
        r=self.rng;gx,gy=self.gradient(x,y)
        g=hypot(gx,gy)
        if g<.59 or self.wet(x,y):return
        d=np.array((-gx/g,-gy/g));axis=np.array((-d[1],d[0]));centre=np.array((x,y))
        points=[];facets=[];end=r.uniform(-.25,.25)
        for i in range(6):
            t=i/5;u=(t-.5)*2
            width_here=width*(.26+.72*sin(pi*t)**.74)
            across=axis*(length*u*.5)+d*(width*end*u)
            envelope=sin(pi*t)**.76
            margin=rise*envelope*(.80+r.uniform(-.10,.12))
            crest=self.ground(*(centre+across))+margin*.56
            offsets=(-width_here*.65,-width_here*.20,width_here*.56,width_here*.70,width_here*.96)
            for k,w in enumerate(offsets):
                p=centre+across+d*w;ground=self.ground(*p)
                if k in (0,4) or i in (0,5):z=ground-min(.48,width*.11)
                elif k==1:z=min(ground+.52*margin,max(ground+.08*margin,crest+margin*.23))
                elif k==2:z=min(ground+margin,max(ground+.26*margin,crest+margin*.42))
                else:z=min(ground+.45*margin,max(ground+.07*margin,crest-margin*.40))
                points.append((p[0],p[1],z))
            if i:
                for k in range(4):
                    a=(i-1)*5+k
                    facets.extend(((a,a+1,a+6),(a,a+6,a+5)))
        self.add(n,"Meadow",points,facets)
        self.crag_count+=1

    def crags(self,benches):
        r=self.rng
        # Near-cut sectors are separated from far rock fans for frustum culling.
        for i in range(4,len(self.road),11):
            for _ in range(5):
                x,y=self.station(i,r.uniform(27,60),r.uniform(-10,10))
                length=r.uniform(5,14)
                if self.signed_distance(x,y)<20+length*.55 or self.clear(x,y):continue
                self.crag(f"Rock ribs {i//55}",x,y,length,r.uniform(2,4.2),r.uniform(1.8,5))
        for x,y,_,a,length,width,_ in benches:
            if min(hypot(x-u,y-v) for u,v in self.road[:,:2])<115:continue
            group=f"Opposite buttresses {floor(x/200)} {floor(y/200)}"
            for _ in range(20):
                u=r.uniform(-.95,.95)*length;v=r.uniform(-.9,.9)*width
                qx=x+cos(a)*u-sin(a)*v;qy=y+sin(a)*u+cos(a)*v
                self.crag(group,qx,qy,r.uniform(14,49),r.uniform(4,11),r.uniform(3,12))

    def spindrift(self,name,origin,drift,radius,seed):
        r=Random(seed)
        pts=[];faces=[];uv=[]
        for clump in range(5):
            scale=radius*(1-clump*.105)*r.uniform(.75,1.13)
            offset=drift*(clump*.42*radius)+np.array((r.uniform(-.3,.3)*radius,r.uniform(-.3,.3)*radius,scale*.32+radius*.13*clump))
            base=len(pts);phase=r.uniform(0,6.3)
            for k in range(7):
                phi=-pi*.5+k*pi/6
                for j in range(10):
                    a=j*2*pi/10
                    shape=np.array((1.40*cos(a)*cos(phi),.95*sin(a)*cos(phi),.74*sin(phi)))
                    pts.append(origin+offset+shape*scale)
                    uv.append((k/6,phase))
            for k in range(6):
                for j in range(10):
                    a=base+k*10+j;b=base+k*10+(j+1)%10
                    faces.append((a,b,b+10,a+10))
        node=name+" spindrift"
        self.add(node,"Fall spray",pts,faces)
        self.uv.setdefault((node,"Fall spray"),[]).extend(uv)

    def waterfall(self,name,points,width,level,basin,channel):
        s,centres,z,w,lips=channel
        direction=np.gradient(centres,axis=0);direction/=np.linalg.norm(direction,axis=1)[:,None]
        side=np.column_stack((-direction[:,1],direction[:,0]))
        cross=np.array((-.54,-.43,-.31,-.19,-.065,.065,.19,.31,.43,.54))
        edge=1+.070*np.sin(s[:,None]*.095+cross*7.1)+.048*np.cos(s[:,None]*.19-cross*4.3)
        stream_lines=centres[:,None,:]+side[:,None,:]*(cross[None,:,None]*w[:,None,None]*edge[:,:,None])
        # Adjacent ribbons reach the same ledge within a metre of each other.
        # Independent columns climbing opposite banks produced hanging teeth.
        heights=np.stack([np.interp(s+.90*sin(5.8*t),s,z) for t in cross],axis=1)
        length=np.r_[0,np.cumsum(np.hypot(np.diff(s),np.diff(z)))]
        for k,fraction in enumerate((*lips,.80,.98)):
            centre=int(fraction*len(z))
            # The strongest nearby step establishes the foot at which spray
            # is launched instead of placing a fixed puff in midair.
            lo=max(0,centre-3);hi=min(len(z)-1,centre+10)
            landing=lo+np.argmax(z[lo:hi]-z[lo+1:hi+1])+1
            impact=centres[landing]+side[landing]*w[landing]*(.14 if k%2 else -.16)
            channel_height=heights[landing,6 if k%2 else 3]
            src=np.r_[impact,channel_height+.4]
            drift=np.r_[direction[landing]*.85+side[landing]*.24,.15]
            self.spindrift(name,src,drift,min(width*1.30,w[landing]*.51),k+int(-points[0][1]))
        rocks=[];sheets=[];faces=[];uv=[];bankfaces=[]
        for i,(c,b,wi,h) in enumerate(zip(centres,side,w,z)):
            for sign,k in ((-1,0),(1,-1)):
                for offset in (0,.18,.42,.90):
                    q=stream_lines[i,k]+sign*b*wi*offset
                    natural=self.ground(*q)
                    rim=heights[i,k]-.68
                    if offset==.18:rim+=.55+wi*.040
                    if offset==.42:rim=(rim+natural)*.5
                    if offset==.90:rim=natural-.6
                    rocks.append((*q,rim))
            for col,t in enumerate(cross):
                q=stream_lines[i,col]
                sheets.append((*q,heights[i,col]+.055*cos(i*.23+t*4)))
                uv.append((t+.54,length[i]/10))
            if i:
                for k in (0,1,2,4,5,6):
                    v=(i-1)*8+k
                    face=(v,v+8,v+9,v+1)
                    bankfaces.append(face if k>=4 else tuple(reversed(face)))
                for k in range(len(cross)-1):
                    v=(i-1)*len(cross)+k;faces.append((v,v+len(cross),v+len(cross)+1,v+1))
        floor=[(x,y,h-1.15) for x,y,h in sheets]
        self.add(name+" gorge","Meadow",rocks,bankfaces)
        self.add(name+" gorge","Meadow",floor,faces)
        self.add(name,"Cascade water",sheets,faces);self.uv[name,"Cascade water"]=uv
        # A protruding rib splits the wider middle curtain. Both narrow mouths
        # meet the main flow above and below the rock in the same channel.
        for start,stop,sign in ((.115,.245,1),(.36,.50,-1)):
            verts=[];indices=[];fork_uv=[]
            lo=int(start*len(z));hi=int(stop*len(z))
            for row,i in enumerate(range(lo,hi+1)):
                reach=sin(pi*row/(hi-lo))**.75
                wi=w[i];b=side[i];c=centres[i]+sign*b*reach*wi*.81
                outer=heights[i,-1 if sign>0 else 0]
                elevation=(1-reach)*z[i]+reach*(outer-.06*wi)
                for j,t in enumerate((-.53,-.31,0,.27,.53)):
                    pos=c+b*t*wi*(.19+.20*reach)
                    verts.append((*pos,elevation))
                    fork_uv.append((t+.54,length[i]/10+2.1))
                    if j<4 and row:
                        q=(row-1)*5+j;indices.append((q,q+5,q+6,q+1))
            self.add(name,"Cascade water",verts,indices);self.uv[name,"Cascade water"].extend(fork_uv)
            self.add(name+" gorge","Meadow",[(x,y,h-1.40) for x,y,h in verts],indices)
        x,y,rx,ry=basin
        rim=[]
        for angle in np.arange(64)*2*pi/64:
            dx,dy=rx*cos(angle),ry*sin(angle)
            # Intersect the imported triangulated bank along each spoke, even if
            # grid spacing differs between the northern and southern receiving basins.
            high=1.55;low=0.
            for _ in range(10):
                mid=(low+high)*.5
                if self.ground(x+dx*mid,y+dy*mid)>level:high=mid
                else:low=mid
            rim.append((x+dx*high,y+dy*high,level+.014))
        lake=[(x,y,level+.014)]+rim
        self.add(name,"Cascade water",lake,[(0,i+1,(i+1)%len(rim)+1) for i in range(len(rim))])
        # A separate UV band identifies the still tarn in the water shader.
        self.uv[name,"Cascade water"].extend([(2.5,0.)]+[(2.5,1.) for _ in rim])

    def build(self,benches,levels,channels):
        self.plant()
        self.crags(benches)
        for (name,points,width),level,basin in zip(FALLS,levels,TARNS):
            self.waterfall(name,points,width,level,basin,channels[name])
        print("Ridge ecology:",self.flower_count,"flower clumps,",len(self.cherries),"flowering trees,",
              self.crag_count,"rock ribs, 2 cascades",flush=True)
