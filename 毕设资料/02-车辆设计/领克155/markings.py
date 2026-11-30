# Letterforms traced as strokes from the large CYAN graphic on media 14890.
logo=[
 [(0,.13),(.017,.97),(.043,1),(.233,1),(.232,.879),(.055,.879),(.046,.139),(.184,.137),(.163,.031),(.024,.029)],
 [(.278,.998),(.302,.998),(.302,.415),(.443,1),(.489,1),(.304,.235),(.27,.361)],
 [(.337,.145),(.514,1),(.564,1),(.564,.028),(.531,.028),(.531,.788),(.378,.044)],
 [(.627,.034),(.627,.922),(.645,1),(.831,1),(.845,.969),(.845,.029),(.81,.029),(.81,.873),(.663,.873),(.663,.034)]]

def rect(name,w,h,mapper,mat,normal):
    return mapped(name,[(-w/2,-h/2),(w/2,-h/2),(w/2,h/2),(-w/2,h/2)],mapper,mat,normal)
def screenpoint(sign,s,z,d):
    return canopy(sign,s,(z-cabbase(s))/(roof(s)-cabbase(s)),d)
def offsetmap(mapper,a,b):
    return lambda u,v:mapper(a+u,b+v)
def shell_mark(name,mapper,size):
    coords=[(-.46,-.1),(-.49,.10),(-.39,.34),(-.16,.47),(.12,.47),(.34,.36),(.48,.14),(.48,-.08),(.29,-.22),(.24,-.42),(-.24,-.42),(-.30,-.23)]
    centre=Vector(mapper(0,0))
    n=(Vector(mapper(.002,0))-centre).cross(Vector(mapper(0,.002))-centre).normalized()
    if n.dot(Vector((centre.x,0,centre.z-.5)))<0:n.negate()
    mapped(name,[(x*size,y*size) for x,y in coords],mapper,red,n)
    mapped(name+" fill",[(x*size*.85,y*size*.85) for x,y in coords],lambda a,b:Vector(mapper(a,b))+n*.0018,ochre,n)
    for x,y in [(-.40,.12),(-.27,.31),(-.09,.38),(.12,.38),(.29,.30),(.40,.12)]:
        mapped("Shell fan detail",[(0,-.28*size),((x-.009)*size,y*size),((x+.009)*size,y*size)],
               lambda a,b:Vector(mapper(a,b))+n*.0027,red,n)

for sg in (-1,1):
    normal=(sg,0,0)
    def skin(s,z,d=.004):return flank(sg,s,z,d)
    for letter in logo:
        def logomap(x,y):
            # At the opposite door the word still reads left to right.
            s=-1.86+2.34*x if sg==1 else .13-2.34*x
            z=.422+.405*y
            return skin(s,z,.006)
        obj=mapped("CYAN door graphic",letter,logomap,vinyl,normal)
        import bmesh
        bm=bmesh.new(); bm.from_mesh(obj.data)
        for face in list(bm.faces):
            c=face.calc_center_median()
            if c.z < opening(c.y)+.010:bm.faces.remove(face)
        bm.to_mesh(obj.data);bm.free()
    def plaque(s,z,w,h,fill,caption=None,ink=white):
        mapper=lambda u,v:skin(s+sg*u,z+v,.009)
        rect("Race decal backing",w,h,mapper,fill,normal)
        if caption:label("Race decal "+caption,caption,w*.89,h*.66,lambda u,v:skin(s+sg*u,z+v,.012),ink,normal)
    plaque(.405,.716,.443,.138,red,"TCR TV")
    plaque(.405+sg*.335,.716,.221,.138,white,"155",black)
    plaque(.934,.666,.183,.158,white,"MARELLI",indigo)
    for s,value,w in [(-.56,"Aurobay",.42),(.51,"Shell HELIX",.32)]:
        z=.295 if s<0 else .223
        label("Sill "+value,value,w,.064,lambda u,v:skin(s+sg*u,z+v,.006),white,normal)
    shell_mark("Shell sill emblem",lambda u,v:skin(.277+sg*u,.225+v,.008),.09)
    window=lambda u,v:screenpoint(sg,-.79+sg*u,1.201+v,.015)
    label("Fluorescent side 155","155",.274,.147,window,yellow,normal)
    label("Side Ma Qing Hua","Ma Qing Hua",.54,.066,lambda u,v:screenpoint(sg,-.83+sg*u,1.062+v,.016),white,normal)
    flag=lambda u,v:screenpoint(sg,-.83+sg*(-.36+u),1.065+v,.015)
    rect("Chinese flag",.118,.075,flag,red,normal)
    def star(mapper,cx,cy,r):
        pts=[]
        for i in range(10):
            a=pi/2+i*pi/5; radius=r*(.40 if i%2 else 1)
            pts.append((cx+radius*cos(a),cy+radius*sin(a)))
        mapped("Flag star",pts,mapper,yellow,normal)
    topflag=lambda u,v:screenpoint(sg,-.83+sg*(-.36+u),1.065+v,.018)
    star(topflag,-.034,.012,.016)
    for u,v in [(-.011,.027),(-.002,.017),(-.001,.002),(-.012,-.007)]:star(topflag,u,v,.005)
    bumper_x=sg*.738
    rect("Kumho red bumper plate",.202,.060,lambda u,v:endmap(True,bumper_x-u,.154+v,.028),red,(0,1,0))
    label("Kumho tyre sponsor","KUMHO",.177,.037,lambda u,v:endmap(True,bumper_x-u,.154+v,.031),white,(0,1,0))
    rect("Tour red social tab",.155,.050,lambda u,v:endmap(True,bumper_x-u,.215+v,.024),red,(0,1,0))
    label("Tour social tab","TCR SERIES",.129,.023,lambda u,v:endmap(True,bumper_x-u,.215+v,.026),white,(0,1,0))
    rearbadge=lambda u,v:endmap(False,sg*.55+u,.174+v,.026)
    rect("Rear bumper Kumho",.263,.058,rearbadge,red,(0,-1,0))
    label("Rear Kumho","KUMHO",.236,.041,lambda u,v:endmap(False,sg*.55+u,.174+v,.030),white,(0,-1,0))

def topmap(x,s):
    height=roofpoint(x,s)[2] if -1.90<s<1.075 else hood(x,s)
    return (x,bend(s,x),height+.005)
# Off-centre stripes change from blue on the bonnet to yellow on roof and deck.
for x,w in [(-.41,.018),(-.36,.032),(-.287,.052),(-.182,.083),(-.035,.112)]:
    for lo,hi,mat in [(.335,1.026,None),(1.078,2.235,indigo),(-1.125,.315,yellow),(-2.32,-1.904,yellow)]:
        if mat is None:continue
        surface("Graduated livery stripe",[[topmap(x+v,s) for v in (0,w)] for s in steps(lo,hi,30)],mat,(0,0,1))
for letter in logo:
    mapped("Bonnet CYAN",letter,lambda u,v:topmap(.68-1.62*u,2.11-.31*v),vinyl,(0,0,1))
shell_mark("Bonnet Shell",lambda u,v:Vector(topmap(-u,1.35-v))+Vector((0,0,.006)),.28)
def roof_badge(u,v,h):
    return roofpoint(.23+u,-.53+v,h)
rect("Roof number panel",.50,.39,lambda u,v:roof_badge(u,v,.009),white,(0,0,1))
label("Roof race number","155",.42,.235,lambda u,v:roof_badge(u,v,.012),black,(0,0,1))
def wind(x,s): return roofpoint(x,s,.009)
surface("Windshield championship sunstrip",[[wind(x,s) for x in steps(-rail(s)*.99,rail(s)*.99,22)] for s in steps(.355,.50,14)],black,(0,1,1))
def windtext(name,val,x,s,w,h,mat):
    label(name,val,w,h,lambda u,v:roofpoint(x-u,s-v,.018),mat,(0,1,1))
windtext("Championship masthead","TCR WORLD TOUR",.085,.425,.822,.081,white)
windtext("Tyre wordmark","KUMHO",-.48,.425,.222,.062,white)
windtext("Windshield name","Ma Qing Hua",.382,.550,.493,.059,white)
windtext("Windshield number","155",.493,.689,.355,.160,yellow)
tube("Windscreen wiper",[roofpoint(.63,.987,.023),roofpoint(.15,1.002,.028),roofpoint(-.34,.936,.032)],.010,black)
def rearprint(name,value,x,z,w,h,ink):
    label(name,value,w,h,lambda u,v:endmap(False,x+u,z+v,.027),ink,(0,-1,0))
rearprint("Boot sponsor","Aurobay",0,.586,.505,.104,white)
rearprint("Lamp bridge wordmark","LYNK & CO",0,.794,.238,.032,disc)
rearprint("Rear Helix","Shell HELIX",0,.859,.365,.048,white)
rect("Green partner plate",.44,.13,lambda u,v:endmap(False,u,.312+v,.021),material("Plate teal",(.015,.21,.20)),(0,-1,0))
previous_font=font
cjk=Path("C:/Windows/Fonts/msyhbd.ttc")
if cjk.exists():
    font=bpy.data.fonts.load(str(cjk))
    label("Chinese rear plate","驾控魔方",.265,.061,lambda u,v:endmap(False,.044+u,.314+v,.028),white,(0,-1,0))
    font=previous_font
for shift in [0,.021]:
    square=[(-.17+shift,.279+shift),(-.126+shift,.279+shift),(-.126+shift,.326+shift),(-.17+shift,.326+shift),(-.17+shift,.279+shift)]
    tube("Rear cube emblem",[endmap(False,x,z,.030) for x,z in square],.002,white)
for sg in [-1,1]:
    tube("Tailgate shut line",[endmap(False,sg*x,z,.005) for x,z in [(.706,.728),(.69,.59),(.655,.482),(.60,.449),(.42,.444),(0,.444)]],.003,black)
label("Rear screen name","Ma Qing Hua",.51,.065,lambda u,v:roofpoint(u,-1.625+v,.015),white,(0,-1,1))
label("Intake sponsor","Aurobay",.36,.080,lambda u,v:endmap(True,-u,.389+v,.035),white,(0,1,0))
label("Wing upper surface branding","LYNK & CO CYAN",1.15,.085,lambda u,v:(u,-2.277+v,1.220-.17*v),white,(0,0,1))
