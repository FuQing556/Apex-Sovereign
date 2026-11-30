def revolve(name, profile_axial_radial, sign, mat, parent, sectors=72):
    """Revolve a closed section around the local wheel X axis."""
    profile_count=len(profile_axial_radial)
    coords=[(sign*x,r*cos(a),r*sin(a)) for i in range(sectors)
            for a in [2*pi*i/sectors] for x,r in profile_axial_radial]
    faces=[(i*profile_count+j, ((i+1)%sectors)*profile_count+j,
            ((i+1)%sectors)*profile_count+(j+1)%profile_count,i*profile_count+(j+1)%profile_count)
           for i in range(sectors) for j in range(profile_count)]
    obj=mesh(name,coords,faces,mat,parent,smooth=True)
    bm=bmesh.new();bm.from_mesh(obj.data);bmesh.ops.recalc_face_normals(bm,faces=bm.faces)
    bm.to_mesh(obj.data);bm.free()
    if name in ("Ventilated brake disc","Brake bell"):
        for poly in obj.data.polygons:
            if abs(poly.normal.x)>.96:poly.use_smooth=False
    return obj

def wheelpoint(sign,x,r,t,shift=0):
    return (sign*x,r*cos(t)-shift*sin(t),r*sin(t)+shift*cos(t))

for front in (True,False):
    for sg in (-1,1):
        tag=("F" if front else "R")+("L" if sg<0 else "R")
        origin=(sg*.829,axle if front else -axle,tyre_radius)
        wheel=anchor("Wheel_"+tag,origin)
        fixed=anchor("Caliper_"+tag,origin)
        moving[tag]=wheel
        tyre_profile=[(-.120,.225),(-.129,.237),(-.136,.285),(-.133,.310),(-.122,.324),
                      (-.105,.330),(.105,.330),(.122,.324),(.133,.31),(.136,.285),(.129,.237),(.120,.225)]
        revolve("Nominal 260-660 R18",tyre_profile,sg,rubber,wheel,96)
        for word,ang,w,h in [("KUMHO",1.22,.126,.018),("ECSTA",1.92,.099,.013),("260/660 R18",4.82,.115,.012)]:
            def tyre_text(u,v):
                phase=ang-sg*u/.285
                return wheelpoint(sg,.1364,.285+v,phase)
            obj=label("Sidewall "+word,word,w,h,tyre_text,disc,(sg,0,0))
            obj.parent=wheel
        for offset in [-.082,.082]:
            revolve("Mould witness band",[(offset-.0009,.3299),(offset-.0007,.3301),(offset+.0007,.3301),(offset+.0009,.3299)],sg,black,wheel)
        revolve("Rolled ten inch wheel barrel",[(-.127,.213),(-.130,.233),(-.123,.240),(-.115,.236),
                (-.12,.2286),(.12,.2286),(.124,.236),(.132,.238),(.135,.231),(.123,.214)],sg,metal,wheel)
        revolve("Hub",[ (.072,.016),(.073,.065),(.091,.076),(.111,.058),(.113,.021)],sg,metal,wheel)
        revolve("Spindle cap",[(.109,.001),(.110,.024),(.119,.024),(.120,.001)],sg,black,wheel)
        for k in range(10):
            angle=2*pi*k/10+pi/17
            section=[(.055,.089,.018),(.080,.091,.021),(.138,.107,.012),(.202,.124,.009),(.224,.123,.012)]
            rows=[]
            for radius,x,hw in section:
                rows.append([wheelpoint(sg,x+depth,radius,angle,side) for side,depth in
                             [(-hw,-.014),(-hw+.002,.002),(hw-.002,.002),(hw,-.014),(-hw,-.014)]])
            surface("Cast tapered spoke",rows,metal,None,False,wheel)
        for k in range(5):
            angle=2*pi*k/5
            tube("Lug nut",[wheelpoint(sg,x,.049,angle) for x in (.102,.119)],.010,black,wheel,6)
            tube("Nut face",[wheelpoint(sg,x,.049,angle) for x in (.119,.122)],.0067,metal,wheel,6)
        rr=.190 if front else .139
        revolve("Ventilated brake disc",[(.049,.068),(.049,rr-.002),(.051,rr),(.068,rr),(.071,rr-.002),(.071,.068)],sg,disc,wheel)
        for radius in [rr*.80,rr*.92]:
            revolve("Rotor wear ring",[(.0712,radius-.0007),(.0714,radius),(.0712,radius+.0007)],sg,gray,wheel)
        revolve("Brake bell",[(.052,.019),(.058,.080),(.073,.086),(.080,.061),(.082,.019)],sg,gray,wheel)
        for k in range(20):
            angle=k*2*pi/20
            tube("Rotor slot",[wheelpoint(sg,.072,rr*f,angle+.22*(f-.75)) for f in (.76,.82,.91)],.0017,gray,wheel,4)
        # Cast caliper stays with its own upright when the wheel spins.
        center_angle=pi if front else 0
        rows=[]
        for a in steps(center_angle-.46,center_angle+.46,12):
            rows.append([wheelpoint(sg,x,r,a) for x,r in
                         [(.042,rr-.037),(.043,rr+.010),(.067,rr+.020),(.089,rr+.007),(.089,rr-.034),(.042,rr-.037)]])
        surface("Upright mounted brake caliper",rows,gray,None,False,fixed)
