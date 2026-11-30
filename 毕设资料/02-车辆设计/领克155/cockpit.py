"""Stripped touring-car cockpit. Forward is +Y, driver is on the left."""
def strap(name,path,width,mat):
    # All belts and stitched edges are on top of the shell, around the driver.
    rows=[[(x-width*.5,y,z),(x+width*.5,y,z)] for x,y,z in path]
    return surface(name,rows,mat,(0,1,1),smooth=False)


def edge_pad(name,x,path,half_width,thickness):
    rings=[]
    for y,z in path:
        rings.append([(x+half_width*cos(a),y+thickness*sin(a),z)
                      for a in steps(0,2*pi,12)[:-1]])
    return section_solid(name,rings,vinyl,True)


# The finished floor, wheel tubs and sealed rear deck prevent looking through
# the greenhouse into daylight. Longitudinal ribs follow the bare body shell.
box("Cockpit pan",(0,-.08,.236),(1.48,2.73,.046),gray,.022)
for x in [-.61,-.49,.26,.40,.54,.67]:
    tube("Pressed floor rib",[(x,-1.34,.257),(x,-1.21,.275),(x,.71,.275),(x,.83,.259)],.014,gray)
section_solid("Transmission and heat tunnel",[
    [(-w,y,.24),(-.81*w,y,h),(.81*w,y,h),(w,y,.24)]
    for y,w,h in [(-1.54,.085,.37),(-.78,.10,.42),(.23,.115,.445),(.74,.15,.54),(1.02,.17,.58)]
],black)
for sg in (-1,1):
    # Roll-cage feet and A-pillar follow the roof curve clear of the glass.
    tube("Front cage leg",[(sg*.70,.91,.26),(sg*.696,.89,.85),
         (sg*.646,.63,1.116),(sg*.559,.30,1.272),(sg*.551,.21,1.305)],.023,disc,sides=12)
    tube("Main cage hoop",[(sg*.70,-.49,.26),(sg*.701,-.49,1.057),
         (sg*.62,-.49,1.257),(sg*.536,-.49,1.318),(0,-.49,1.337)],.025,disc,sides=12)
    tube("Roof side rail",[(sg*.551,.21,1.305),(sg*.55,-.31,1.325),(sg*.536,-.49,1.318)],.022,disc)
    tube("Rear cage stay",[(sg*.55,-.49,1.314),(sg*.635,-1.35,.68),(sg*.65,-1.56,.51)],.021,disc)
    for path in [[(sg*.67,-.49,.34),(sg*.70,-.26,.43),(sg*.708,.55,.735),(sg*.693,.86,.82)],
                 [(sg*.70,-.49,.77),(sg*.708,.03,.57),(sg*.70,.61,.37),(sg*.70,.86,.32)]]:
        tube("Door intrusion bar",path,.021,disc)
    for y in [-.49,.87]:
        box("Welded cage foot",(sg*.685,y,.272),(.117,.143,.020),gray,.007)
    section_solid("Moulded inner door card",[
        [(sg*x,y,z) for y,z in [(-1.24,.45),(-1.04,.80),(-.56,.871),(.67,.867),(.85,.73),(.73,.42),(-.77,.365)]]
        for x in (.727,.743)],black)
    tube("Door release cable",[(sg*.725,.12,.74),(sg*.712,.08,.665),(sg*.712,.03,.733)],.009,red)
    for dx in [.0,.065]:
        box("Door release mounting",(sg*.722,.05+dx,.743),(.018,.033,.025),disc,.003)
box("Windscreen cage header",(0,.23,1.307),(1.10,.039,.036),disc,.012)
tube("Rear brace diagonal",[(-.52,-.49,1.31),(.55,-1.48,.53)],.022,disc)
section_solid("Rear compartment bulkhead",[
    [(-w,y,lo),(-w,y,hi),(w,y,hi),(w,y,lo)]
    for y,w,lo,hi in [(-1.55,.63,.25,.67),(-1.41,.71,.254,.78),(-1.18,.71,.26,.636)]
],gray)
for x in [-.52,-.34,-.16,.16,.34,.52]:
    tube("Rear bulkhead press rib",[(x,-1.175,.335),(x,-1.183,.595),(x,-1.31,.691)],.012,gray)
box("Rear shelf",(0,-1.53,.776),(1.26,.29,.029),black,.013)

# One moulded bucket with a cupped back, forward-projecting bolsters and head
# wings. Each row wraps laterally towards the front of the seat.
driver_x=-.335
back=[(.42,-.13,.163,.071),(.49,-.224,.19,.079),(.62,-.28,.201,.086),
      (.78,-.334,.219,.102),(.933,-.392,.236,.092),(1.015,-.414,.205,.063),
      (1.055,-.421,.192,.108),(1.13,-.433,.185,.117),(1.164,-.431,.153,.083)]
rows=[]
for z,y,w,reach in back:
    rows.append([(driver_x+w*u,y+reach*abs(u)**2.2,z-.012*abs(u)) for u in steps(-1,1,12)])
shell=surface("Composite bucket shell",rows,black,(0,1,0))
solid=shell.modifiers.new("Shell wall",'SOLIDIFY');solid.thickness=.018
for sign in (-1,1):
    tube("Bucket rolled edge",[row[0 if sign<0 else -1] for row in rows],.010,black)
    side=[(-.313,.54),(-.306,.79),(-.214,.754),(-.16,.645),(.12,.556),(.19,.499),(.14,.405),(-.19,.377)]
    section_solid("Bucket side restraint",[
        [(driver_x+sign*w,y,z) for y,z in side] for w in (.172,.209)],black)
    edge_pad("Rib bolster",driver_x+sign*.151,[(-.18,.52),(-.234,.6),(-.271,.7),(-.296,.815)],.037,.055)
    edge_pad("Head wing pad",driver_x+sign*.153,[(-.343,1.049),(-.326,1.074),(-.318,1.13),(-.349,1.152)],.035,.051)
    for y in [-.20,.11]:
        section_solid("Seat mounting bracket",[
            [(driver_x+sign*w,y-.068,.265),(driver_x+sign*w,y+.068,.265),
             (driver_x+sign*w,y+.061,.441),(driver_x+sign*w,y-.025,.437)]
            for w in (.186,.198)],disc)
for z,y,w in [(.582,-.219,.124),(.705,-.252,.129),(.827,-.285,.13),(.943,-.332,.128),(1.103,-.385,.103)]:
    box("Seat upholstered insert",(driver_x,y,z),(w*2,.075,.094),vinyl,.026)
box("Seat squab",(driver_x,.007,.427),(.332,.376,.077),vinyl,.033)
tube("Harness mounting bar",[(-.67,-.50,.828),(.67,-.50,.828)],.021,disc)
for sign in (-1,1):
    x=driver_x+sign*.089
    strap("Shoulder harness",[(x,-.508,.813),(x,-.411,.961),(x,-.337,1.007),(x,-.290,.925),
          (x,-.23,.718),(driver_x+sign*.061,-.12,.535),(driver_x+sign*.032,.007,.475)],.049,red)
    box("Shoulder belt adjuster",(x,-.246,.776),(.065,.017,.035),disc,.005)
    strap("Lap belt",[(driver_x+sign*.202,-.052,.447),(driver_x+sign*.153,-.025,.503),
         (driver_x+sign*.055,.011,.477),(driver_x+sign*.02,.011,.475)],.041,red)
    strap("Anti-submarine strap",[(driver_x+sign*.048,.17,.451),(driver_x+sign*.039,.09,.469),
         (driver_x+sign*.019,.011,.474)],.032,red)
box("Cam lock buckle",(driver_x,.008,.489),(.080,.058,.034),gray,.012)

# Black pressure-formed dash pad, separate instrument pod and switch console.
section_solid("Wraparound dashboard",[
    [(x,.445+e,.694),(x,.432+e,.807),(x,.50+e,h),(x,.73,h+.012),(x,.915,.819),(x,.88,.703)]
    for x,e,h in [(-.715,.167,.844),(-.59,.045,.877),(-.36,0,.891),(-.12,.038,.863),
                  (.14,.061,.859),(.53,.082,.845),(.707,.147,.823)]],black,True)
section_solid("Driver instrument hood",[
    [(driver_x-w,y,b),(driver_x-w*.94,y,t),(driver_x+w*.94,y,t),(driver_x+w,y,b)]
    for y,w,b,t in [(.439,.146,.817,.962),(.492,.151,.811,.966),(.56,.105,.834,.913)]],vinyl)
box("Blue LCD",(driver_x,.433,.884),(.241,.009,.087),glass,.007)
for i in range(9):
    box("Shift light lens",(driver_x-.096+i*.024,.433,.943),(.012,.009,.009),
        ice if i<5 else yellow if i<7 else red,.003)
for x in (-.605,.101,.437):
    box("Dash vent bezel",(x,.537,.803),(.122,.035,.046),gray,.011)
    for z in [.795,.811]:
        box("Vent louvre",(x,.513,z),(.098,.012,.004),black)
box("Steering column shroud",(driver_x,.376,.824),(.079,.15,.070),black,.020)
wheel=[(driver_x+.142*cos(a),.31+.022*sin(a),.832+.127*sin(a)) for a in steps(0,2*pi,48)]
tube("Steering wheel rim",wheel,.017,vinyl,sides=12)
tube("Wheel index stripe",wheel[11:14],.018,yellow,sides=12)
for sg in [-1,1]:
    section_solid("Wheel switch spoke",[
        [(driver_x+sg*x,y,z) for x,z in [(.015,.819),(.132,.854),(.135,.822),(.075,.799),(.022,.801)]]
        for y in (.294,.311)],black)
    for x,mat in [(.092,red),(.068,ice)]:
        box("Thumb switch",(driver_x+sg*x,.288,.831),(.017,.009,.013),mat,.003)
tube("Wheel lower spoke",[(driver_x,.307,.828),(driver_x,.288,.711)],.012,gray)
box("Quick-release hub",(driver_x,.291,.822),(.076,.032,.059),gray,.011)
# The passenger side carries electronics and a fire bottle.
box("Switch console pedestal",(.07,.372,.58),(.211,.27,.256),black,.029)
obj=box("Switch panel face",(.07,.298,.686),(.196,.19,.016),gray,.009)
obj.rotation_euler.x=.38
for ix in range(3):
    for iy in range(2):
        y=.262+iy*.071
        tube("Switch toggle",[(.002+ix*.061,y,.687+(y-.298)*.4),
             (.002+ix*.061,y-.006,.708+(y-.298)*.4)],.007,red if ix==0 else disc)
tube("Sequential lever",[(.018,.132,.434),(.018,.150,.61),(.018,.164,.697)],.012,disc)
box("Sequential grip",(.018,.164,.711),(.052,.050,.083),vinyl,.020)
for i in (0,1,2):
    x=driver_x-.103+.105*i
    tube("Pedal arm",[(x,.725,.45),(x,.632,.337)],.010,gray)
    pedal=box("Pedal face",(x,.624,.338),(.059,.022,.078),disc,.007)
    pedal.rotation_euler.x=-.25
    for z in [.321,.337,.353]:box("Pedal grip",(x,.609,z),(.046,.009,.005),gray)
rings=[]
for y,r in [(-.68,.035),(-.654,.073),(-.602,.084),(-.183,.084),(-.134,.066),(-.115,.031)]:
    rings.append([(.425+r*cos(a),y,.349+r*sin(a)) for a in steps(0,2*pi,24)[:-1]])
section_solid("Fire suppression cylinder",rings,red,True)
for y in (-.52,-.25):
    tube("Fire bottle clamp",[(.425+.085*cos(a),y,.349+.085*sin(a)) for a in steps(0,2*pi,32)],.006,disc)
box("Bottle valve",(.425,-.094,.354),(.049,.052,.047),disc,.008)
tube("Fire suppression line",[(.425,-.09,.37),(.48,.029,.301),(.51,.326,.275),(.53,.672,.434)],.007,black)
box("Electronics tray",(.412,.234,.282),(.336,.255,.028),disc,.009)
box("Data recorder",(.412,.234,.337),(.287,.207,.082),black,.014)
for x in [.309,.343,.377,.411,.445,.479,.513]:
    box("Recorder cooling fin",(x,.234,.384),(.011,.18,.013),gray,.002)
