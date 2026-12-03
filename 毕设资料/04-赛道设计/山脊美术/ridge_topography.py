"""Road-centred mountain relief, in metres. x/z on the Unity map are x/y here."""
from functools import lru_cache
from math import cos, exp, floor, hypot, sin, sqrt
from random import Random

import numpy as np


def ease(low, high, x):
    t = max(0., min(1., (x-low)/(high-low)))
    return t*t*(3.-2.*t)


def mix(a, b, t):
    return a+(b-a)*t


@lru_cache(maxsize=65536)
def corner(i, j):
    seed=(i*374761393+j*668265263) & 0xffffffff
    seed=(seed^(seed >> 13))*1274126177 & 0xffffffff
    return ((seed^(seed >> 16))/0xffffffff)*2-1


def noise(x, y, period):
    x=x/period; y=y/period; i=floor(x); j=floor(y)
    u=x-i; v=y-j
    u=u*u*(3-2*u); v=v*v*(3-2*v)
    return mix(mix(corner(i,j),corner(i+1,j),u),mix(corner(i,j+1),corner(i+1,j+1),u),v)


class RoadShelf:
    """Signed distance and grade along the segments of the actual baked carriageway."""
    def __init__(self, line):
        self.points = line[:, :2]
        self.grade = line[:, 2]
        self.end = np.roll(self.points, -1, axis=0)
        self.rise = np.roll(self.grade, -1)-self.grade
        self.axis = self.end-self.points
        self.squared = np.sum(self.axis*self.axis, axis=1)
        self.half = np.sqrt(self.squared)*.5
        self.mid = (self.end+self.points)*.5
        self.clockwise = sum(self.points[:, 0]*self.end[:, 1]-self.end[:, 0]*self.points[:, 1]) < 0

    @lru_cache(maxsize=32768)
    def candidates(self, i, j):
        mid = np.array([(i+.5)*40, (j+.5)*40])
        to_mid = np.linalg.norm(self.mid-mid, axis=1)
        # Any point in this 40m square is within sqrt(800) metres of its centre.
        limit = min(to_mid)+2*sqrt(800.)
        return np.nonzero(to_mid-self.half <= limit)[0]

    def at(self, x, y):
        entries = self.candidates(floor(x/40), floor(y/40))
        offset = np.array((x, y))-self.points[entries]
        axis = self.axis[entries]
        t = np.clip((offset[:, 0]*axis[:, 0]+offset[:, 1]*axis[:, 1])/self.squared[entries], 0, 1)
        foot = offset-axis*t[:, None]
        sq = foot[:, 0]**2+foot[:, 1]**2
        m = np.argmin(sq)
        side = axis[m, 1]*foot[m, 0]-axis[m, 0]*foot[m, 1]
        inner = side > 0 if self.clockwise else side < 0
        index = entries[m]
        return (1 if inner else -1)*sqrt(sq[m]), self.grade[index]+self.rise[index]*t[m]


# Elevations along surveyed-design arêtes. Endpoints are foothills; interior
# saddles interrupt the skyline. They are independent of the mirrored road edge.
INNER = (
    ((-45,-213,38),(-7,-184,76),(4,-169,98),(23,-144,67),(39,-101,52),
     (42,-65,61),(64,-34,100),(71,-12,115),(83,0,136),(72,19,106),
     (58,39,76),(62,66,73),(79,93,96),(68,114,118),(82,132,86),(85,155,52),(110,171,35)),
    ((61,-33,81),(89,-31,66),(117,-20,59),(150,-13,67),(175,-15,54),(201,-8,62),(229,-20,32)),
    ((-38,-181,46),(-8,-177,81),(21,-184,66),(46,-202,48),(79,-205,32)),
)
OUTER = (
    ((-890,110,110),(-670,270,184),(-505,351,206),(-459,447,265),(-399,482,196),
     (-337,475,187),(-262,505,250),(-200,551,203),(-125,581,222),(30,629,113)),
    ((-60,667,100),(85,635,176),(201,562,225),(285,553,183),(370,516,247),
     (457,525,296),(493,494,343),(542,477,271),(603,417,304),(718,369,184),(845,297,128)),
    ((880,315,154),(830,216,235),(913,123,275),(846,32,244),(790,-65,287),
     (809,-144,195),(747,-213,212),(699,-325,297),(646,-377,323),(609,-426,234),(534,-502,135)),
    ((581,-672,114),(452,-670,175),(369,-631,217),(287,-658,169),(201,-635,199),
     (95,-681,291),(33,-649,218),(-40,-665,255),(-124,-605,185),(-200,-571,211),(-291,-544,160)),
    ((-353,-513,117),(-433,-445,210),(-499,-373,184),(-570,-277,255),
     (-532,-204,198),(-563,-116,183),(-531,-51,231),(-575,65,191),(-640,148,120)),
)
# Back range, visible through the low cols and beyond the near cirque.
BACK = (
    ((-1410,-560,230),(-1080,-270,421),(-1110,-119,359),(-968,32,461),(-1032,220,336),
     (-900,442,398),(-1040,700,343),(-864,888,462),(-637,962,357),(-466,1075,489),(-225,1156,391),(35,1235,343)),
    ((-120,1260,274),(167,1171,413),(355,1110,372),(517,1078,505),(692,1022,417),
     (867,1006,472),(967,846,389),(1110,680,457),(1199,435,325),(1294,261,406)),
    ((1453,310,262),(1374,83,488),(1253,-129,409),(1318,-333,452),(1170,-510,338),
     (1072,-696,463),(886,-775,391),(732,-987,472),(516,-1091,369),(285,-1177,466),(104,-1181,381)),
    ((135,-1266,315),(-112,-1229,413),(-319,-1188,371),(-491,-1127,463),
     (-691,-1054,341),(-882,-956,427),(-1030,-806,402),(-1185,-596,327)),
)

# Rock benches mapped onto particular faces. Each has an irregular tapered
# end, its own strike and a gently inclined upper surface. No bench circles a hill.
# x, y, bench elevation, strike radians, half-length, half-width, cut depth.
BENCHES = (
    (32,69,23,1.41,34,19,19), (49,17,36,1.26,27,14,16),
    (41,-39,61,1.18,30,17,19), (83,131,79,.56,28,13,15),
    (100,111,44,-.60,21,14,16), (12,-153,67,.23,34,14,19),
    (-19,-182,63,-.69,24,13,18), (55,-210,32,.09,31,17,19),
    (184,10,28,.21,32,18,17),(112,-33,62,.13,28,16,14),
    (203,-454,91,-.40,97,48,44), (137,-427,-6,.19,75,39,39),
    (250,-354,-47,.67,88,35,35), (360,-391,107,1.20,99,49,49),
    (454,-236,84,.33,83,36,40), (465,241,119,.85,107,59,52),
    (313,407,149,-.71,106,51,48), (62,476,103,-1.09,76,41,44),
    (-159,414,95,.28,93,49,51), (-297,-383,98,.27,85,48,44),
    (-387,107,60,-.82,87,48,46), (-399,-43,84,-1.20,95,46,46),
)
# Steep upper channels feed wider chutes downslope. Each lower fan stays
# attached to its local channel instead of following a world-space frequency.
CHANNELS = (
    ([(63,105),(60,93),(49,87),(35,78),(24,70)],7,9),
    ([(68,-20),(60,-16),(58,-6),(46,4),(31,13)],8,10),
    ([(3,-170),(0,-181),(4,-193),(10,-206),(13,-225)],8,11),
    ([(82,5),(90,18),(98,23),(105,27),(121,31)],7,9),
    ([(125,-585),(144,-546),(165,-523),(171,-481),(202,-442),(237,-408)],28,29),
    ([(284,-574),(267,-539),(245,-523),(247,-481),(220,-451),(215,-423)],24,24),
    ([(466,433),(451,409),(425,393),(411,352),(399,329),(376,307)],26,27),
    ([(-307,476),(-292,442),(-276,435),(-255,399),(-250,377),(-223,345)],26,25),
    ([(-467,-363),(-430,-363),(-411,-344),(-380,-343),(-356,-326)],31,29),
    ([(-485,202),(-459,191),(-433,152),(-405,145),(-377,121)],28,27),
)


class RockFaces:
    def __init__(self):
        self.benches=[(x,y,h,cos(a),sin(a),length,width,depth)
                      for x,y,h,a,length,width,depth in BENCHES]
        self.chutes=[]
        for path,maxwidth,depth in CHANNELS:
            for i,(a,b) in enumerate(zip(path,path[1:])):
                dx,dy=b[0]-a[0],b[1]-a[1]
                self.chutes.append((a[0],a[1],dx,dy,1/(dx*dx+dy*dy),i/(len(path)-1),
                                    1/(len(path)-1),maxwidth,depth))

    def carve(self,x,y,height,road_distance):
        original=height
        for cx,cy,h,dx,dy,length,width,depth in self.benches:
            if abs(cx-x)>length+width or abs(cy-y)>length+width:continue
            along=(x-cx)*dx+(y-cy)*dy
            across=(y-cy)*dx-(x-cx)*dy
            bow=4*sin(2.5*along/length)+.05*along
            reach=(along/length)**2+((across-bow)/width)**2
            if reach>=1:continue
            cap=h+.11*along+.16*across+1.3*sin(3.4*along/length)
            change=cap-height
            foot=(1-ease(.53,1,reach))*(1-ease(.72*depth,1.60*depth,abs(change)))
            height+=.93*change*foot
        cut=0.
        for ax,ay,dx,dy,inv,f,df,maxwidth,deep in self.chutes:
            if x<min(ax,ax+dx)-maxwidth or x>max(ax,ax+dx)+maxwidth:continue
            if y<min(ay,ay+dy)-maxwidth or y>max(ay,ay+dy)+maxwidth:continue
            t=max(0.,min(1.,((x-ax)*dx+(y-ay)*dy)*inv))
            progress=f+df*t
            r=hypot(x-ax-t*dx,y-ay-t*dy)/(maxwidth*(.29+.71*progress))
            if r<1:
                shape=ease(0,.17,progress)*(1-ease(.74,1,progress))*(1-r*r)**2
                cut=max(cut,deep*shape)
        return mix(original,height-cut,ease(17,31,road_distance))


class Crests:
    def __init__(self, lines, branches=0):
        # Watershed spurs leave each summit in two different directions, splitting
        # again lower down. A hard peak, a ravine and a long forested buttress
        # have visibly different cross sections even from a distant viewpoint.
        if branches:
            spread=[]
            seed=Random(branches)
            for line in lines:
                for j in range(1,len(line)-1):
                    x,y,h=line[j]
                    if h<line[j-1][2] or h<line[j+1][2]:
                        continue
                    fx,fy=75-x,-23-y
                    length=hypot(fx,fy);fx/=length;fy/=length
                    for side in (-1,1):
                        turn=side*seed.uniform(.21,.83)
                        dx,dy=fx*cos(turn)-fy*sin(turn),fx*sin(turn)+fy*cos(turn)
                        run=seed.uniform(.70,1.25)*branches
                        start=(x,y,h-3)
                        mid=(x+dx*run*.40,y+dy*run*.40,h-.47*run*.40)
                        drift=seed.uniform(.1,.44)*run*side
                        low=(x+dx*run*.74-dy*drift*.55,y+dy*run*.74+dx*drift*.55,h-.60*run*.74)
                        toe=(x+dx*run-dy*drift,y+dy*run+dx*drift,h-.69*run)
                        spread.append((start,mid,low,toe))
                        spur=(low[0]+dx*run*.48+dy*drift*1.3,low[1]+dy*run*.48-dx*drift*1.3,low[2]-.36*run)
                        spread.append((mid,spur))
            lines=tuple(lines)+tuple(spread)
        segments = [(p, q) for line in lines for p, q in zip(line, line[1:])]
        self.bounds = []
        for p, q in segments:
            dx, dy = q[0]-p[0], q[1]-p[1]
            self.bounds.append((p[0], p[1], p[2], dx, dy, q[2]-p[2], 1/(dx*dx+dy*dy)))

    @lru_cache(maxsize=2048)
    def nearby(self, cell_x, cell_y):
        x,y=(cell_x+.5)*120,(cell_y+.5)*120
        keep=[]
        for segment in self.bounds:
            px,py,h,dx,dy,dh,inv=segment
            t=max(0.,min(1.,((x-px)*dx+(y-py)*dy)*inv))
            nearest=max(0,hypot(x-px-t*dx,y-py-t*dy)-85)
            if max(h,h+dh)-.76*nearest > -184:
                keep.append(segment)
        return keep

    def surface(self, x, y, slope, floor_height):
        best = floor_height
        for px, py, h, dx, dy, dh, inv in self.nearby(floor(x/120),floor(y/120)):
            if max(h, h+dh) <= best:
                continue
            ax, ay = x-px, y-py
            t = max(0., min(1., (ax*dx+ay*dy)*inv))
            distance=hypot(ax-t*dx, ay-t*dy)
            # The upper exposed face is steeper than its basal scree fan.
            descent=distance*(.83+.36/(1+distance/63.))
            best = max(best, h+dh*t-slope*descent)
        return best


class RidgeTerrain:
    def __init__(self, actual_line):
        self.road = RoadShelf(actual_line)
        self.inner = Crests(INNER)
        self.outer = Crests(OUTER,165)
        self.back = Crests(BACK,196)
        self.faces=RockFaces()

    def ground(self, x, y):
        signed, grade = self.road.at(x, y)
        distance = abs(signed)
        shoulder = grade-1.12
        if distance < 15:
            return shoulder
        # Eroded gullies run down-slope in a branching pattern. The core ridge
        # and the cliff benches have different wavelengths and angular profiles.
        broad=noise(x+41,y+58,91)
        ribs=noise(.90*x+.43*y+18*broad,.90*y-.43*x,28)
        grain=1.85*noise(x-17,y,10)
        if signed > 0:
            core = self.inner.surface(x, y, 1.35, grade+1)
            core += (7*ribs+grain)*ease(20,56,distance)
            # Scarps retreat irregularly at the shoulders, leaving a visible
            # saddle through the central neck instead of a wall at every apex.
            flank = max(0.,distance-17.)*(1.45+.29*cos(x*.061+y*.014)+.20*ribs)
            flank += .92*max(0.,distance-38.)
            flank += 7*ribs*ease(27,48,distance)
            height=shoulder+min(max(0.,core-shoulder),flank)*ease(15,30,distance)
            return self.faces.carve(x,y,height,distance)

        variation = .5+.5*broad
        lip = 16.+6*variation
        depth = 112.+34*variation+12*cos(y*.023+x*.012)
        run = max(0.,distance-lip)
        # The hard bedrock step starts close to the guardrail. Broken ledges
        # and lower scree fans broaden out toward the flat-bottomed glacial trough.
        shelf = shoulder-depth*(1-exp(-(run/(52.+17*variation))**1.45))
        shelf += ease(20,55,distance)*(14*broad+7*ribs+grain)
        # Opposite mountain ranges grow from the *other* side of the valley.
        # A slight planar warp breaks the straight joins between surveyed spurs.
        wx = x + 26*noise(x-93,y+163,111) + 6*noise(x,y,33)
        wy = y + 23*noise(x+291,y-51,89) + 7*noise(x-69,y+33,45)
        opposite = self.outer.surface(wx, wy, 1.15, -174)
        if distance > 390:
            opposite = max(opposite,self.back.surface(wx, wy, .86, -174))
        ravine=1-ease(.01,.24,abs(noise(wx+45*broad,wy,85)))
        relief=opposite+18*broad+7*ribs-18*ravine*ease(-90,100,opposite)
        height = max(shelf,mix(shelf,relief,ease(100,265,distance)))
        height=self.faces.carve(x,y,height,distance)
        # The existing service bays occupy a rock terrace joined to the start
        # straight. Its apron ends in the valley wall instead of mid-air.
        west = max(0.,-67.-x,x+10.)
        north = max(0.,-40.-y,y-73.)
        bench = hypot(west,north)
        if bench < 22:
            height = mix(.69,height,ease(0.,22.,bench))
        return height


class Tributary:
    """Descending east-side mountain stream with its head at the road shoulder."""
    # From the gauging station down the eastern trough to its low gravel fan.
    # Extending this brook south-east used to slice through an opposing 230 m
    # ridge, because the downstream survey must maintain a falling water level.
    first = -168.
    last = -16.
    step = 2.

    @staticmethod
    def x(y):
        # The station's existing upper bank transitions into the valley floor.
        upper=332+15*sin(y/47)+6*sin(y/17)+max(0.,-y-52)*.53
        trough=float(np.interp(y,(-168,-149,-124,-103,-83),(312,314,329,346,340)))
        return mix(trough,upper,ease(-100,-74,y))

    def __init__(self, ground):
        self.stations = np.arange(self.first,self.last+.01,self.step)
        heights = [ground(self.x(y), y)-1.4 for y in self.stations]
        for i in range(len(heights)-2, -1, -1):
            heights[i] = min(heights[i], heights[i+1]-.036)
        self.heights = heights

    def level(self, y):
        return float(np.interp(y,self.stations,self.heights))

    def carve(self, x, y, height):
        if y < self.first-10 or y > self.last+15:
            return height
        d = abs(x-self.x(y))
        if d > 15:
            return height
        ends = ease(self.first-10,self.first+3,y)*(1-ease(self.last-3,self.last+15,y))
        # A raised rim outside the wet channel keeps the water surface joined to the mesh.
        bottom = self.level(y)-.65+1.04*ease(2,5,d)
        return mix(height,bottom,ends*(1-ease(5,15,d)))
