"""South saddle roadside hardware, sightline and landform, in Blender Z-up metres."""
from math import cos, exp, sin
from pathlib import Path
import re
import numpy as np
from mathutils import Vector


def valley_floor(x, y, height, road_distance, smooth):
    # An oblique drainage cut into the southern watershed, seen through the
    # outside of bend 12. Fade into the existing terrain on all four sides.
    reach = -.48*(x-112) - .877*(y+218)
    width = .877*(x-112) - .48*(y+218)
    if not 65 < reach < 450 or abs(width) > 150:
        return height
    weight = (smooth(65,150,reach) * (1-smooth(345,450,reach)) *
              smooth(65,140,road_distance) * (1-smooth(104,150,abs(width))))
    cross = width - 10*sin(reach*.021) - 5*sin(reach*.053)
    ravine = -.55*max(0,height-3)*exp(-(cross/39)**2)
    shoulder = (10 + 5*cos(reach*.052))*exp(-((cross-61)/24)**2)
    return height + weight*(ravine+shoulder)


def mesh_points(file):
    # Use the saved carriageway and parapet. The road builder relaxes grades
    # and inside setbacks after sampling the layout knots.
    data = Path(file).read_bytes()
    vertex_count = int(re.search(rb'm_VertexCount: (\d+)', data)[1])
    size = int(re.search(rb'm_DataSize: (\d+)', data)[1])
    buf = bytes.fromhex(re.search(rb'_typelessdata: (\w+)', data)[1].decode())
    return np.ndarray((vertex_count,3), dtype='<f4', buffer=buf,
                      strides=(size//vertex_count,4)).astype(float)[:,[0,2,1]]


class Saddle:
    def __init__(self, track_dir):
        p = mesh_points(track_dir/'RidgeSurface.asset')
        self.line = (p[1::4]+p[2::4])*.5
        n = len(self.line)
        barrier = mesh_points(track_dir/'RidgeLeftBarrier.asset')
        assert len(barrier) == 12*n
        top = barrier[6*n:8*n].reshape((n,2,3))
        self.mounts = top.mean(axis=1)
        self.views = []
        # A narrow opening towards the meadow at the foot of the drainage
        # cut. Outside these two sightlines the original forest is untouched.
        for start in (314,317):
            a,b = self.line[start].copy(), np.array((61.,-325.,8.3))
            a[2] += 2.0
            self.views.append((a,b,b[:2]-a[:2]))

    def blocks_view(self, x, y, base, height, crown):
        if not 52 < x < 133 or not -331 < y < -185:
            return False
        point = np.array((x,y))
        for a,b,d in self.views:
            t = np.dot(point-a[:2],d)/np.dot(d,d)
            if .05 < t < .98:
                gap = np.linalg.norm(point-a[:2]-d*t)
                line_height = a[2]+(b[2]-a[2])*t
                if gap < crown + 2.6 and base < line_height+1 and base+height > line_height-1:
                    return True
        return False

    def build(self, add, pole):
        up = Vector((0,0,1))
        name = "South crest - route board and edge reflectors"
        def footing(station):
            return Vector(self.mounts[station])
        def face_frame(station, lead):
            anchor = footing(station)
            normal = Vector(self.line[station-lead])-anchor
            normal.z = 0
            normal.normalize()
            right = up.cross(normal)
            def at(x,z,depth=0):
                return anchor+right*x+up*z+normal*depth
            return at
        def face(mat, pts):
            # Face points are specified left-to-right then upwards as seen
            # from the upstream camera. Use a triangle fan for convex artwork.
            add(name, mat, pts, [(0,i,i+1) for i in range(1,len(pts)-1)])
        def corners(at,w,h,bottom,depth,clip):
            a,b=-w/2,w/2
            top=bottom+h
            points=[(a+clip,bottom),(b-clip,bottom),(b,bottom+clip),(b,top-clip),
                    (b-clip,top),(a+clip,top),(a,top-clip),(a,bottom+clip)]
            return [at(x,z,depth) for x,z in points]
        def rounded(at,mat,w,h,bottom,depth,clip=.11):
            face(mat,corners(at,w,h,bottom,depth,clip))
        at=face_frame(299,8)
        pole(name,"Galvanized",at(0,-.32,-.10),at(0,2.84,-.10),.10,8)
        for z in (1.56,2.66):
            pole(name,"Galvanized",at(-1.12,z,-.08),at(1.12,z,-.08),.049,6)
        # Two enamel faces and a folded rim. Pale edge remains visible
        # against the trees when the route pictogram is still subpixel.
        back=corners(at,2.88,2.12,1.12,-.055,.11)
        front=corners(at,2.88,2.12,1.12,.010,.11)
        face("Galvanized",list(reversed(back)))
        for i in range(len(front)):
            j=(i+1)%len(front)
            face("Galvanized",[front[j],front[i],back[i],back[j]])
        rounded(at,"Pit ivory",2.88,2.12,1.12,.010)
        rounded(at,"Sign ink",2.76,2.00,1.18,.020)
        # Actual plan projection of the rising right-hand turn. Anchor its
        # entry heading vertically on the panel and preserve both axis scales.
        forward=self.line[300,:2]-self.line[298,:2]
        forward/=np.linalg.norm(forward)
        lateral=np.array((forward[1],-forward[0]))
        planar=self.line[299:326:2,:2]-self.line[299,:2]
        xy=np.column_stack((planar@lateral,planar@forward))
        scale=min(1.55/max(np.ptp(xy[:,0]),1),1.44/max(np.ptp(xy[:,1]),1))
        xy=(xy-xy.min(axis=0))*scale + np.array((-.37,1.43))
        end=(xy[-1]-xy[-2]);end/=np.linalg.norm(end)
        side=np.array((-end[1],end[0]))
        def stripe(points,width,mat,depth):
            edges=[]
            for i,p in enumerate(points):
                d=points[min(i+1,len(points)-1)]-points[max(i-1,0)]
                d=d/np.linalg.norm(d)
                offset=np.array((-d[1],d[0]))*width*.5
                edges.append((at(*(p+offset),depth),at(*(p-offset),depth)))
            for (left,right),(nl,nr) in zip(edges,edges[1:]):
                face(mat,[left,right,nr,nl])
        stripe(xy,.175,"Pit ivory",.031)
        tip=xy[-1]
        face("Pit ivory",[at(*(tip-side*.26-end*.14),.035),at(*(tip+end*.28),.035),
                          at(*(tip+side*.26-end*.14),.035)])
        # Section number and a contrasting divider are legible up close.
        # Its coloured block also identifies the saddle from further away.
        face("Safety orange",[at(-1.28,1.27,.030),at(-.54,1.27,.030),at(-.54,3.08,.030),at(-1.28,3.08,.030)])
        stripe(np.array([[-1.19,2.30],[-1.08,2.40],[-1.08,1.96]]),.070,"Sign ink",.042)
        stripe(np.array([[-.95,2.32],[-.90,2.40],[-.74,2.40],[-.69,2.33],[-.69,2.26],
                         [-.92,2.03],[-.92,1.98],[-.67,1.98]]),.062,"Sign ink",.042)

        # Outside of the descending right-hander. Bolt each marker into the
        # actual top of the kerb-side concrete rather than placing tall posts
        # down the embankment. Each pair of lenses faces the oncoming car.
        for i in (312,317,323,330):
            at=face_frame(i,7)
            pole(name,"Galvanized",at(0,-.16),at(0,1.02),.074,6)
            rounded(at,"Sign ink",.44,.82,.42,.050,.045)
            for z in (.51,.83):
                face("Pit ivory",[at(-.15,z,.063),at(.15,z+.11,.063),
                                  at(.15,z+.28,.063),at(-.15,z+.17,.063)])
