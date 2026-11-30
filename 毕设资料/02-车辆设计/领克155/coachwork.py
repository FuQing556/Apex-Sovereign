# Longitudinal stations are in metres, front is +Y. Wheel arch boundaries share
# the tyre axes so changing a station cannot silently shorten the wheelbase.
axle=1.380
tyre_radius=.330
arch_radius=.359
rear=-2.34
nose=2.25
widths=[(rear,.861),(-2.12,.922),(-1.52,.975),(-1.10,.957),(-.65,.905),
        (.42,.906),(.96,.949),(1.38,.975),(1.72,.967),(2.05,.938),(nose,.883)]
heights=[(rear,.887),(-2.13,.95),(-1.76,.944),(-.95,.931),(.52,.923),
         (1.02,.914),(1.40,.864),(1.78,.802),(2.02,.735),(nose,.607)]
def deck(s):
    return profile(heights,s)
def outer(s,z):
    lower=profile(widths,s)
    # The sill sits inside the arch flares; the shoulder character line catches
    # a continuous highlight from the nose to the leading edge of the tail lamp.
    door=math.exp(-(s/1.02)**4)
    wheel_shoulder=max(math.exp(-((s-a)/.54)**4) for a in (-axle,axle))
    shoulder=.018*math.exp(-((z-(deck(s)-.115))/.047)**2)
    scallop=door*(.036*math.exp(-((z-.46)/.18)**2)+.008*math.exp(-((z-.68)/.075)**2))
    flare=wheel_shoulder*.021*math.exp(-((z-.58)/.155)**2)
    return lower+flare+shoulder-scallop-.020*max(0,(.42-z)/.34)**2-.045*max(0,(z-(deck(s)-.17))/.17)**1.5
def hood(x,s):
    w=profile(widths,s)
    return deck(s)-.042*(abs(x)/(w-.044))**3
def bend(s,x):
    # Bumpers wrap around both front and rear corners.
    return s-.122*max(0,(s-1.88)/.37)**1.5*(abs(x)/.9)**3+.123*max(0,(-s-2.04)/.30)**1.4*(abs(x)/.9)**3
def flank(sign,s,z,d=0):
    x=sign*(outer(s,z)+d)
    return (x,bend(s,x),z)
def opening(s):
    d=min(abs(s-axle),abs(s+axle))
    if d<=arch_radius: return tyre_radius+sqrt(max(0,arch_radius**2-d*d))
    return profile([(arch_radius,tyre_radius),(arch_radius+.035,.085)],d)
stations=set(steps(rear,nose,112))
for cy in (-axle,axle):
    stations.update(cy+arch_radius*cos(pi*k/64) for k in range(65))
    stations.update([cy-arch_radius-.035,cy+arch_radius+.035])
stations=sorted(stations)
skirt=[(rear,.256),(-2.03,.385),(-1.15,.406),(-.64,.344),(.03,.270),
       (.92,.246),(1.43,.233),(1.80,.220),(2.02,.125),(nose,.112)]
for sg in [-1,1]:
    points=[];faces=[];vinyl_faces=[];previous=[]
    for s in stations:
        lo=opening(s)
        hi=hood(profile(widths,s)-.044,s)
        seam=max(lo,min(hi,profile(skirt,s)))
        levels=steps(lo,seam,3)+[seam+(hi-seam)*k for k in (.14,.31,.49,.67,.81,.92,1)]
        row=[]
        for j,z in enumerate(levels):
            if j==0 or z-levels[j-1]>.000001:
                row.append(len(points))
                points.append(flank(sg,s,z))
            else:row.append(row[-1])
        if previous:
            for j in range(len(row)-1):
                quad=tuple(dict.fromkeys((previous[j],previous[j+1],row[j+1],row[j])))
                if len(quad)<3:continue
                if j<3:vinyl_faces.append(len(faces))
                faces.append(quad)
        previous=row
    side=mesh("Pressed side and flared wings",points,faces,blue,normal=(sg,0,0),smooth=True)
    side.data.materials.append(vinyl)
    for index in vinyl_faces:side.data.polygons[index].material_index=1
    for cy in (-axle,axle):
        arc=steps(0,pi,64)
        rows=[]
        for a in arc:
            s=cy+arch_radius*cos(a); z=tyre_radius+arch_radius*sin(a)
            rows.append([flank(sg,s,z), (sg*.67,s,z+.004)])
        surface("Wheel tub return",rows,black,(0,0,-1))
        polygon("Wheelhouse inner liner",[(sg*.667,cy+arch_radius*cos(a),tyre_radius+arch_radius*sin(a))
                for a in arc]+[(sg*.667,cy-arch_radius,.134),(sg*.667,cy+arch_radius,.134)],black,(sg,0,0))
        tube("Rolled arch edge",[flank(sg,cy+arch_radius*cos(a),tyre_radius+arch_radius*sin(a),.0008) for a in arc],.005,blue)
    box("Composite sill rail",(sg*.908,0,.09),(.063,1.97,.067),black,.016)
    for s0 in (-1.19,-.23,.83):
        zs=steps(max(.19,opening(s0)+.015),deck(s0)-.054,16)
        tube("Door shut line",[flank(sg,s0-.09*(z-.82)**2,z,.0024) for z in zs],.0028,black)
    for s0 in (-.96,.02):
        pts=[flank(sg,s0+u,.795+.010*cos(14*u),.012) for u in steps(-.068,.068,10)]
        tube("Recessed door handle",pts,.011,blue)

rows=[]
for s in stations:
    w=outer(s,deck(s)-.042)
    rows.append([(x,bend(s,x),hood(x,s)) for x in steps(-w,w,24)])
top_skin=surface("Bonnet shoulder and boot stamping",rows,blue,(0,0,1))
import bmesh
bm=bmesh.new();bm.from_mesh(top_skin.data)
for f in list(bm.faces):
    x,y,z=f.calc_center_median()
    if -1.73<y<.94 and abs(x)<.74:bm.faces.remove(f)
bm.to_mesh(top_skin.data);bm.free()

def cabbase(s):return deck(s)-.022
roofline=[(-1.90,.946),(-1.73,1.016),(-1.38,1.232),(-1.09,1.355),(-.80,1.392),
          (-.35,1.406),(.06,1.397),(.35,1.348),(.64,1.212),(.90,1.037),(1.075,.911)]
def roof(s):return max(cabbase(s)+.006,profile(roofline,s))
def belt(s):return profile([(-1.9,.685),(-1.55,.815),(-.75,.852),(.3,.845),(.78,.820),(1.075,.735)],s)
def rail(s):return belt(s)-.125*min(1,max(0,(roof(s)-cabbase(s))/.39))
def canopy(sign,s,t,offset=0):
    z=cabbase(s)+(roof(s)-cabbase(s))*t
    x=belt(s)+(rail(s)-belt(s))*t+.016*sin(pi*t)
    return (sign*(x+offset),s,z)
def roofpoint(x,s,d=0):
    return (x,s,roof(s)+.021*(1-(x/rail(s))**2)+d)
def limits(s):
    bottom=.12
    top=profile([(-1.255,.13),(-1.22,.48),(-1.10,.90),(-.98,.934),
                 (.29,.93),(.59,.78),(.78,.50),(.909,.13)],s)
    return bottom,top
for sg in [-1,1]:
    for lo,hi in [(-1.90,-1.255),(.909,1.075)]:
        surface("Painted C or A pillar",[[canopy(sg,s,t) for t in steps(0,1,9)] for s in steps(lo,hi,28)],blue,(sg,0,0))
    for lo,hi in [(-1.255,-.32),(-.32,.909)]:
        rows=[]
        bottomrail=[]; gutter=[]
        for s in steps(lo,hi,48):
            a,b=limits(s)
            rows.append([canopy(sg,s,t,.006) for t in steps(a,b,6)])
            bottomrail.append([canopy(sg,s,t) for t in steps(0,a,4)])
            gutter.append([canopy(sg,s,t) for t in steps(b,1,6)])
        surface("Inset side glass",rows,glass,(sg,0,0))
        surface("Window belt",bottomrail,blue,(sg,0,0))
        surface("Roof gutter",gutter,blue,(sg,0,0))
        for tindex in (0,1):
            tube("Glass weatherstrip",[canopy(sg,s,limits(s)[tindex],.008) for s in steps(lo,hi,48)],.008,black)
    # B pillar joins the panes including the black ceramic edge.
    surface("B pillar",[[canopy(sg,s,t,.012) for t in steps(.12,.925,12)] for s in (-.37,-.285)],black,(sg,0,0))
    if sg<0:
        for t in steps(.18,.81,5):
            tube("Window net webbing",[canopy(sg,s,t,-.026) for s in steps(-.22,.40,10)],.008,black)
        for s in steps(-.22,.40,7):
            tube("Window net webbing",[canopy(sg,s+.023*t,t,-.025) for t in steps(.18,.83,7)],.008,black)
for lo,hi,mat in [(-1.90,-1.84,blue),(-1.84,-1.13,glass),(-1.13,.32,blue),(.32,1.034,glass),(1.034,1.075,black)]:
    rows=[[roofpoint(t*rail(s),s) for t in steps(-1,1,22)] for s in steps(lo,hi,32)]
    surface("Canopy roof or glazing",rows,mat,(0,0,1))
    if mat==glass:
        for sg in [-1,1]:
            tube("Screen edge",[roofpoint(sg*rail(s),s,.001) for s in steps(lo,hi,26)],.012,black)

def endmap(front,x,z,depth=0):
    s=nose if front else rear
    shape=profile([(.08,.025),(.14,.015),(.34,-.025),(.49,-.004),(.58,.003),(.67,-.018),(.94,-.042)],z)
    if front:
        shape-=.112*max(0,1-(abs(x)/.55)**8)*max(0,1-(abs(z-.232)/.133)**6)
    else:
        shape-=.056*max(0,1-(abs(x)/.61)**6)*max(0,1-(abs(z-.30)/.13)**4)
        shape+=.018*math.exp(-((z-.49)/.055)**2)*(1-(min(abs(x)/.90,1))**3)
    return (x,bend(s,x)+(1 if front else -1)*(shape+depth),z)
for front in (True,False):
    sg=1 if front else -1; s=nose if front else rear
    limit=outer(s,deck(s)-.042)
    surface("Front fascia" if front else "Tailgate pressing",
            [[endmap(front,x,.09+(hood(x,s)-.09)*t) for x in steps(-limit,limit,64)] for t in steps(0,1,16)],
            blue,(0,sg,0))
    surface("Rolled bonnet or boot edge",[
        [(x,bend(s,x),hood(x,s)),endmap(front,x,hood(x,s))] for x in steps(-limit,limit,64)
    ],blue,(0,0,1))
    # Continuous narrow corner returns close the space between side and end surfaces.
    for sign in (-1,1):
        rows=[]
        for z in steps(.088,hood(limit,s),18):
            rows.append([flank(sign,s,z),endmap(front,sign*limit,z)])
        surface("Bumper corner",rows,blue,(sign,sg,0))

def planblade(name,outline,z,thickness,mat):
    n=len(outline)
    verts=[(x,y,z+dz) for dz in (0,thickness) for x,y in outline]
    faces=[tuple(range(n-1,-1,-1)),tuple(range(n,n*2))]
    faces += [(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]
    return mesh(name,verts,faces,mat)
planblade("Competition front splitter",[(-.944,1.79),(.944,1.79),(.94,2.14),(.84,2.24),(.55,2.306),(.28,2.32),(-.28,2.32),(-.55,2.306),(-.84,2.24),(-.94,2.14)],.061,.021,black)
box("Flat floor",(0,.15,.115),(1.40,3.67,.055),black,.025)

def facegraphic(name,poly,mat,front=True,depth=.012):
    return mapped(name,poly,lambda x,z:endmap(front,x,z,depth),mat,(0,1 if front else -1,0))
facegraphic("Upper grille and split projector mask",[(-.85,.52),(-.81,.583),(-.7,.603),(.70,.603),(.81,.583),(.85,.52),(.79,.473),(.58,.46),(-.58,.46),(-.79,.473)],black)
facegraphic("Lower cooling aperture",[(-.649,.10),(-.623,.297),(-.509,.397),(.51,.397),(.623,.297),(.65,.10)],black)
facegraphic("Recessed radiator",[(-.437,.128),(-.435,.334),(.443,.334),(.445,.128)],gray,depth=.017)
for i in range(26):
    z=.135+i*.0075
    tube("Intercooler fin",[endmap(True,x,z,.022) for x in steps(-.429,.43,8)],.0018,black,sides=4)
for sg in (-1,1):
    def frontpart(name,p,mat,d):facegraphic(name,[(sg*x,z) for x,z in p],mat,depth=d)
    frontpart("Vertical bumper duct",[(.81,.526),(.836,.469),(.826,.12),(.615,.113),(.63,.223),(.69,.27),(.745,.431),(.64,.464)],black,.018)
    frontpart("Projector housing",[(.492,.501),(.55,.552),(.758,.552),(.799,.523),(.77,.505)],gray,.022)
    for k in range(3):
        x=.567+.073*k
        frontpart("Projector optics",[(x,.516),(x+.028,.516),(x+.032,.535),(x+.003,.538)],disc,.025)
    # Paired vertical daytime running lights on top of the fender, following the bonnet.
    for k in (0,1):
        x=.636+.075*k
        points=[(x-.02,1.632),(x+.011,1.59),(x+.055,1.697),(x+.098,2.048),(x+.080,2.125),(x+.048,2.109),(x+.018,1.84)]
        for name,scale,mat,d in [("Blade lamp housing",1,black,.005),("Blade lamp lens",.58,ice,.009)]:
            mapped(name,[(sg*(x+(a-x)*scale),(b-1.85)*(.90 if scale<1 else 1)+1.85) for a,b in points],
                   lambda x,s:(x,bend(s,x),hood(x,s)+d),mat,(0,0,1))
    for cy in [1.27]:
        mapped("Bonnet extractor",[(sg*x,s) for x,s in [(.48,cy-.10),(.66,cy-.11),(.69,cy+.11),(.503,cy+.08)]],
               lambda x,s:(x,s,hood(x,s)+.007),black,(0,0,1))
        for y in steps(cy-.07,cy+.066,4):
            tube("Extractor louvre",[(sg*x,y,hood(x,y)+.014) for x in steps(.51,.651,4)],.006,gray)
    tube("Bonnet shut line",[(sg*x,bend(s,sg*x),hood(x,s)+.003) for x,s in [( .654,1.06),(.702,1.3),(.75,1.55),(.748,1.78),(.736,1.99)]],.0026,black)
    # Compact unpainted stalk and horizontal mirror cap.
    tube("Mirror pedestal",[(sg*.835,.70,.943),(sg*.919,.72,.971),(sg*.959,.69,1.005)],.023,black)
    box("Mirror housing",(sg*.965,.673,1.034),(.148,.199,.091),black,.041)
    box("Mirror glass",(sg*.966,.587,1.036),(.112,.015,.061),disc,.006)

# Tail lamps span the boot and turn down at the corners.
facegraphic("Smoked rear light surround",[(-.844,.82),(-.832,.695),(-.8,.60),(-.744,.633),(-.708,.744),(.708,.744),(.744,.633),(.80,.60),(.832,.695),(.844,.82),(.794,.848),(-.794,.848)],black,False)
# Dark red recessed reflector connects the individual light pipes. A narrow
# clear highlight along the top reads across the boot even in daylight.
facegraphic("Lens bridge reflector",[(-.734,.766),(.734,.766),(.763,.809),(.73,.821),(-.73,.821),(-.763,.809)],
            gray,False,.015)
for sg in (-1,1):
    tube("Lamp upper bright edge",[endmap(False,sg*x,z,.019) for x,z in
         [(.121,.822),(.47,.824),(.704,.824),(.792,.835),(.831,.823)]],.0035,disc)
for x in steps(-.68,.68,27):
    if abs(x)<.11:continue
    facegraphic("Individual tail lamp segment",[(x-.007,.771),(x+.006,.773),(x+.006,.809),(x-.007,.812)],tail,False,.021)
for sg in (-1,1):
    for x in [.762,.804]:
        facegraphic("Outer tail lamp blades",[(sg*(x-.008),.818),(sg*(x+.008),.818),(sg*(x+.005),.698),(sg*(x-.016),.65),(sg*(x-.023),.68)],tail,False,.023)
diffuser_outline=[(0,.405),(.50,.405),(.59,.378),(.68,.222),(.83,.20),(.86,.19)]
surface("Rear diffuser reveal",[
    [endmap(False,x,z,.012) for z in steps(.089,profile(diffuser_outline,abs(x)),12)]
    for x in steps(-.843,.843,90)
],black,(0,-1,0))
# The floor follows the bumper's sweep in plan view. A straight rear edge
# would project beyond both quarter panels and cut across the sponsor panels.
def floor_y(x,t):
    return -1.65+(endmap(False,x,.113,.013)[1]+1.65)*t
section_solid("Kicked rear diffuser",[
    [(x,floor_y(x,t),h+offset) for x,offset in
     [(-w,0),(-w*.94,.008),(0,.010),(w*.94,.008),(w,0),(w,-.014),(-w,-.014)]]
    for t,w,h in [(0,.708,.101),(.35,.753,.097),(.62,.806,.098),(.83,.817,.102),(1,.814,.113)]],black)
for x in [-.69,-.45,-.22,.22,.45,.69]:
    section_solid("Diffuser channel fence",[
        [(x+dx,floor_y(x+dx,t),z) for dx,z in [(-.007,h),(.007,h),(.007,lo),(-.007,lo)]]
        for t,h,lo in [(.27,.106,.089),(.61,.106,.060),(.87,.115,.052),(.994,.119,.075)]],black)
for sg in (-1,1):
    surface("Diffuser outlet channel lip",[
        [endmap(False,sg*x,z,.025),endmap(False,sg*(x-.012),z+.018,.043)] for x,z in
        [(.823,.196),(.683,.214),(.637,.264),(.562,.375),(.507,.39),(.25,.39)]
    ],gray,(0,-1,1))
    tube("Rear quarter service latch",[endmap(False,sg*x,z,.016) for x,z in
         [(.696,.572),(.718,.586),(.734,.581),(.740,.548),(.721,.532),(.696,.54),(.696,.572)]],.005,gray)
# Rolled exhaust tip with visible dark wall and recessed bore.
for name,radius,length,mat in [("Tailpipe wall",.054,.179,metal),("Tailpipe lining",.046,.16,black)]:
    ends=[-2.18,-2.18-length]
    rows=[[(radius*cos(a),y,.179+radius*sin(a)) for a in steps(0,2*pi,32)] for y in ends]
    surface(name,rows,mat,None)
tube("Tailpipe rolled lip",[(.051*cos(a),-2.36,.179+.051*sin(a)) for a in steps(0,2*pi,32)],.0045,metal)
# Wing rear tips are the aft-most points in the reference measuring envelope.
for sg in (-1,1):
    support=[(-2.184,.911),(-2.063,.917),(-2.085,.967),(-2.12,1.042),
             (-2.113,1.171),(-2.147,1.204),(-2.196,1.206),(-2.16,1.071)]
    section_solid("Wing stanchion",[
        [(sg*x,s,z) for s,z in support] for x in (.35,.371)],black)
    foot=box("Wing fixing foot",(sg*.36,-2.126,.935),(.08,.164,.017),black,.006)
    for y in [-2.168,-2.09]:
        box("Wing fixing head",(sg*.383,y,.946),(.011,.012,.005),disc,.002)
wing_sections=[(-2.397,1.21),(-2.365,1.229),(-2.22,1.208),(-2.135,1.181),(-2.139,1.168),(-2.31,1.189),(-2.397,1.203)]
section_solid("Rear wing airfoil",[[(x,s,z) for s,z in wing_sections] for x in [-.828,.828]],black)
tube("Trailing gurney edge",[(x,-2.394,1.223) for x in [-.827,.827]],.0052,black,sides=6)
for sg in (-1,1):
    endplate=[(-2.42,1.10),(-2.42,1.255),(-2.19,1.247),(-2.10,1.202),(-2.11,1.13),(-2.17,1.101)]
    section_solid("Wing endplate",[[(sg*x,s,z) for s,z in endplate] for x in [.828,.837]],black)
    for y,z in [(-2.365,1.206),(-2.176,1.18)]:
        tube("Wing endplate fixing",[(sg*.836,y,z),(sg*.839,y,z)],.005,disc,sides=8)
tube("Roof aerial",[(0,-.28,1.424),(0,-.31,1.712)],.003,black,sides=6)
