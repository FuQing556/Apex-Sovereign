"""A rest pavilion and a natural rock chamber. Coordinates are horizontal X/Y, height Z."""
from math import cos, hypot, pi, sin
from ridge_chamber import RockChamber


def fade(lo, hi, x):
    t = max(0., min(1., (x-lo)/(hi-lo)))
    return t*t*(3-2*t)


class Site:
    def __init__(self, path, station, setback, approach, rise):
        x, h, y = path[station]
        dx, _, dy = path[station+1]-path[station-1]
        length = hypot(dx,dy)
        self.x, self.y = x+setback*dy/length, y-setback*dx/length
        dx, dy = self.x-path[approach,0], self.y-path[approach,2]
        length = hypot(dx,dy)
        self.dx, self.dy = dx/length, dy/length  # Positive depth runs away from the driver.
        self.h = h+rise

    def uv(self, x, y):
        return (self.dy*(x-self.x)-self.dx*(y-self.y),
                self.dx*(x-self.x)+self.dy*(y-self.y))

    def xyz(self, u, v, z):
        return (self.x+self.dy*u+self.dx*v, self.y-self.dx*u+self.dy*v, self.h+z)


class SummitPlaces:
    def __init__(self, path):
        self.cave = Site(path,136,26,136,1.4)
        self.chamber = RockChamber(self.cave)
        self.hut = Site(path,296,32,283,5.4)
        self.views = []
        for site, station in ((self.cave,123),(self.hut,283)):
            x, _, y = path[station]
            dx, dy = site.x-x, site.y-y
            self.views.append((x,y,dx,dy,dx*dx+dy*dy))

    def grade(self, x, y, height):
        if abs(x-self.hut.x)<21 and abs(y-self.hut.y)<21:
            u, v = self.hut.uv(x,y)
            weight = (1-fade(5.,12.,abs(u)))*fade(-14.,-9.,v)*(1-fade(4.,12.,v))
            bench = self.hut.h-.27-max(0.,-v-3)*.235
            height += (bench-height)*weight
        return height

    def keeps_clear(self, x, y):
        for site, reach in ((self.cave,20),(self.hut,13)):
            if (x-site.x)**2+(y-site.y)**2<reach*reach:
                return True
        for ax,ay,dx,dy,dd in self.views:
            t = ((x-ax)*dx+(y-ay)*dy)/dd
            if 0<t<1 and (x-ax-t*dx)**2+(y-ay-t*dy)**2<7.5**2:
                return True
        return False

    def build(self, ground, add, pole):
        from mathutils import Vector
        from pass_landmarks import BOX

        def mesh(group, material, site, points, faces):
            add(group,material,[site.xyz(*p) for p in points],faces)

        def beam(group, material, site, a, b, width, height):
            a, b = Vector(site.xyz(*a)), Vector(site.xyz(*b))
            axis = (b-a).normalized()
            side = axis.cross(Vector((0,0,1)) if abs(axis.z)<.95 else Vector((0,1,0))).normalized()
            normal = side.cross(axis).normalized()
            verts = [(a if j==-1 else b)+side*i*width*.5+normal*k*height*.5
                     for k in (-1,1) for j in (-1,1) for i in (-1,1)]
            add(group,material,verts,BOX)

        def box(name, mat, site, x0,x1,y0,y1,z0,z1):
            mesh(name,mat,site,[(x,y,z) for z in (z0,z1) for y in (y0,y1) for x in (x0,x1)],BOX)

        def at_ground(site, u, v):
            x, y, _ = site.xyz(u,v,0)
            return ground(x,y)-site.h

        def lamp(name, site, u,v,z,r=.15):
            # The emitter is its own small, centred mesh so Unity can site a
            # practical light inside it even when FBX axis conversion changes.
            def stem(mat, h0,h1, radius):
                pole(name,mat,site.xyz(u,v,z+h0),site.xyz(u,v,z+h1),radius,8)
            stem("Pit charcoal",-.25,-.19,r*1.38)
            stem("Amber opal",-.19,.18,r)
            stem("Pit charcoal",.18,.25,r*1.5)
            for i in range(4):
                sx,sy=u+r*cos(i*pi/2),v+r*sin(i*pi/2)
                pole(name,"Pit charcoal",site.xyz(sx,sy,z-.2),site.xyz(sx,sy,z+.2),.013,5)

        self.chamber.build(ground,add)
        cave=self.cave
        name="Summit chamber - lantern bracket"
        # Attached to the left wall in the second bay; the pendant is still
        # individually locatable by the Unity practical-light installer.
        beam(name,"Galvanized",cave,(-5.56,-.10,2.43),(-4.45,-.10,2.46),.065,.075)
        pole(name,"Galvanized",cave.xyz(-4.45,-.10,2.46),cave.xyz(-4.45,-.10,2.12),.027,7)
        lamp("Chamber service lantern",cave,-4.45,-.10,1.91,.16)

        site=self.hut
        name="Summit trail - saddle pavilion"
        # Octagonal dressed-stone plinth, edged in a narrow lip with three
        # corners visible around the approach. Wood columns land on stone shoes.
        footprint=[(-3.5,-1.8),(-2.5,-2.8),(2.5,-2.8),(3.5,-1.8),(3.5,1.8),
                   (2.5,2.8),(-2.5,2.8),(-3.5,1.8)]
        bottom=[(u,v,min(-.62,at_ground(site,u,v)-.45)) for u,v in footprint]
        for radius,height,low in ((1.,.30,bottom),(1.025,.43,[(u,v,.30) for u,v in footprint])):
            top=[(u*radius,v*radius,height) for u,v in footprint]; n=len(top)
            mesh(name,"Shale",site,low+top,[tuple(range(n,2*n))]+[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)])
        for s in (-1,1):
            for t in (-1,1):
                u,v=2.72*s,1.98*t
                box(name,"Shale",site,u-.28,u+.28,v-.28,v+.28,.42,.82)
                beam(name,"Bark",site,(u,v,.76),(u,v,3.30),.30,.30)
                beam(name,"Bark",site,(u,v,2.32),(u-.80*s,v,3.10),.15,.18)
                beam(name,"Bark",site,(u,v,2.32),(u,v-.69*t,3.10),.15,.18)
            beam(name,"Bark",site,(-3.4,1.98*s,3.16),(3.4,1.98*s,3.16),.22,.32)
            beam(name,"Bark",site,(2.72*s,-2.6,3.18),(2.72*s,2.6,3.18),.20,.29)
        # Warm timber fascia, slate roof facets, raised tips and a slim ridge cap.
        eave=[(u*1.22,v*1.22,3.16+.14*(abs(v)>2)) for u,v in footprint]
        mids=[(u*.59,v*.54,4.05) for u,v,_ in eave]
        ridge=[(max(-1.3,min(1.3,u*.7)),v*.032,4.82) for u,v,_ in mids]
        for i in range(8):
            k=(i+1)%8
            a,b=eave[i],eave[k]
            beam(name,"Bark",site,a,b,.17,.20)
            mesh(name,"Pit charcoal",site,[a,b,mids[k],mids[i]],[(0,1,2),(0,2,3)])
            mesh(name,"Pit charcoal",site,[mids[i],mids[k],ridge[k],ridge[i]],[(0,1,2),(0,2,3)])
            if i%2==0:
                beam(name,"Galvanized",site,a,mids[i],.07,.075)
                beam(name,"Galvanized",site,mids[i],ridge[i],.07,.075)
        beam(name,"Pit charcoal",site,(-1.52,0,4.85),(1.52,0,4.85),.23,.18)
        for v in (-.09,.12):
            beam(name,"Bark",site,(-2.22,1.52+v,.96),(2.22,1.52+v,.96),.24,.10)
        for u in (-1.7,1.7):
            box(name,"Pit charcoal",site,u-.13,u+.13,1.39,1.77,.43,.91)
        for j in range(11):
            v=-2.76-j*.54; z=.43-.16*(j+1)
            box(name,"Shale",site,-1.16,1.16,v-.56,v,min(z-.17,at_ground(site,0,v)-.4),z)
        for s in (-1,1):
            for j in (0,5,10):
                v=-2.94-j*.54; z=.43-.16*(j+1)
                pole(name,"Bark",site.xyz(s*1.06,v,z-.10),site.xyz(s*1.06,v,z+.9),.066,8)
            beam(name,"Bark",site,(s*1.06,-2.94,1.17),(s*1.06,-8.34,-.43),.10,.10)
        pole(name,"Galvanized",site.xyz(0,-.15,4.60),site.xyz(0,-.15,3.17),.025,5)
        lamp("Pavilion pendant lantern",site,0,-.15,2.93,.24)
        for j in (2,8):
            v=-2.95-j*.54; z=.43-.16*(j+1)
            pole(name,"Pit charcoal",site.xyz(1.5,v,at_ground(site,1.5,v)-.28),site.xyz(1.5,v,z+.85),.092,8)
            lamp("Summit trail - stair lanterns",site,1.5,v,z+1.03)
