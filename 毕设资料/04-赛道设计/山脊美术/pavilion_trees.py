"""Open-crowned mountain cherries for the driving approach to the saddle."""
from math import cos, sin, pi, floor
from random import Random

import numpy as np

TREE_COLOURS = {
    "Saddle cherry wood": (.115,.073,.061),
    "Saddle cherry leaf": (.130,.215,.082),
    "Saddle cherry new leaf": (.25,.29,.102),
    "Saddle cherry petal": (.85,.69,.63),
}


def build_distant_mountain_cherry(habitat, name, scaffold, shoots):
    """Fold the actual shoot envelopes into a second, fully 3D crown."""
    wood, leaf, young, blossom = TREE_COLOURS
    buckets = {}

    def emit(material, points, faces):
        vertices, polygons = buckets.setdefault(material, ([], []))
        offset = len(vertices)
        vertices.extend(points)
        polygons.extend(tuple(offset + j for j in face) for face in faces)

    up = np.array((0., 0., 1.))

    def pruned_branch(nodes, radii, sides):
        # A pointed end replaces the thin last ring. The proximal rim is
        # embedded in its parent branch or in the original ground.
        vertices = []
        for i, (node, radius) in enumerate(zip(nodes[:-1], radii)):
            axis = nodes[min(i+1, len(nodes)-1)] - nodes[max(0,i-1)]
            axis = axis / np.linalg.norm(axis)
            side = np.cross(axis, (1.,0.,0.) if abs(axis[2]) > .93 else up)
            side /= np.linalg.norm(side)
            normal = np.cross(axis, side)
            vertices.extend(node + radius*(side*cos(j*2*pi/sides) + normal*sin(j*2*pi/sides))
                            for j in range(sides))
        end = len(vertices)
        vertices.append(nodes[-1])
        faces = []
        for i in range(len(nodes)-2):
            for j in range(sides):
                a, b = i*sides+j, i*sides+(j+1)%sides
                faces.extend(((a,b,b+sides),(a,b+sides,a+sides)))
        base = (len(nodes)-2)*sides
        faces.extend((base+j,base+(j+1)%sides,end) for j in range(sides))
        emit(wood,vertices,faces)

    for i, (nodes, radii) in enumerate(scaffold):
        pruned_branch(nodes,radii,4 if i==0 else 3)

    for i, (root, tip, thickness, foliage, petals) in enumerate(shoots):
        # A fork joins the crown below its dense centre, keeping the negative
        # space between the main arms from the full-resolution specimen.
        centre = foliage.mean(axis=0)
        pruned_branch((root,centre), (thickness,), 3)
        branch = tip[:2]-root[:2]
        heading = np.arctan2(branch[1],branch[0])
        relative = foliage[:,:2]-centre[:2]
        rim = []
        for j in range(5):
            angle = heading+2*pi*j/5+.11*sin(2*i+3*j)
            projection = relative @ np.array((cos(angle),sin(angle)))
            fringe = foliage[projection >= np.percentile(projection,97.0)]
            edge = fringe.mean(axis=0)
            # The upper light and lower dark lobes meet along an angular rim.
            # The recessed inner shoulder stops neighbouring sprays from
            # merging into a single umbrella.
            # The 97th-percentile rim omits the fine tips. Grow the broad
            # lobes around this local spray centre to retain their projected
            # coverage at 100 m, while leaving the inner notch in place.
            spread = .72 if j==2 and i%3 else .98
            rim.append(centre+(edge-centre)*spread)
        near_top = foliage[foliage[:,2] >= np.percentile(foliage[:,2],97)].mean(axis=0)
        near_base = foliage[foliage[:,2] <= np.percentile(foliage[:,2],3)].mean(axis=0)
        top = np.r_[centre[:2]*.55+near_top[:2]*.45, near_top[2]]
        lower = np.r_[centre[:2]*.58+near_base[:2]*.42, near_base[2]]
        light_face = i%5
        flowering = len(petals)>0 and (i%4==2 or len(petals)>600 and i%3==0)
        if flowering:
            cluster = petals.mean(axis=0)
            light_face = min(range(5), key=lambda j: np.linalg.norm(
                (rim[j]+rim[(j+1)%5]+top)/3-cluster))
        for j in range(5):
            a, b = rim[j],rim[(j+1)%5]
            upper_material = leaf if j!=light_face else blossom if flowering else young
            emit(upper_material,(a,b,top),((0,1,2),))
            emit(leaf,(b,a,lower),((0,1,2),))

    for material,(vertices,faces) in buckets.items():
        habitat.add(name+" distant",material,vertices,faces)


def build_mountain_cherry(habitat,x,y,height):
    seed=round(x*27)*379+round(y*31)
    r=Random(seed)
    name=f"Saddle cherry - {floor(x/42)} {floor(y/42)}"
    unit=height/6
    up=np.array([0.,0.,1.])
    origin=np.array([x,y,habitat.ground(x,y)-.52])
    materials={}
    scaffold=[]
    shoots=[]

    def emit(mat,points,polygons):
        verts,faces=materials.setdefault(mat,([],[]))
        base=len(verts)
        verts.extend(tuple(p) for p in points)
        faces.extend(tuple(base+j for j in face) for face in polygons)

    def limb(nodes,radii,sides):
        if sides in (6,8):
            scaffold.append((nodes,radii))
        rings=[]
        phase=r.uniform(0,2*pi)
        for j,centre in enumerate(nodes):
            axis=nodes[min(j+1,len(nodes)-1)]-nodes[max(0,j-1)]
            axis/=np.linalg.norm(axis)
            tangent=np.cross(axis,up if abs(axis[2])<.95 else [1.,0.,0.])
            tangent/=np.linalg.norm(tangent)
            across=np.cross(axis,tangent)
            rings.extend(centre+radii[j]*(tangent*cos(phase+k*2*pi/sides)+across*sin(phase+k*2*pi/sides))
                         for k in range(sides))
        faces=[(j*sides+k,j*sides+(k+1)%sides,(j+1)*sides+(k+1)%sides,(j+1)*sides+k)
               for j in range(len(nodes)-1) for k in range(sides)]
        faces.append(tuple(range(len(rings)-sides,len(rings))))
        emit("Saddle cherry wood",rings,faces)

    def flat_direction(angle):
        return np.array([cos(angle),sin(angle),0.])

    def leaf(start,angle,size,new):
        f=flat_direction(angle)
        across=flat_direction(angle+pi*.5)
        middle=start+(f*.49+up*.13)*size
        tilt=r.uniform(-.85,.85)
        rim=(across*.22+up*.13*tilt)*size
        tip=start+(f+up*r.uniform(-.31,.17))*size
        # Tapered tip, two distinct folded sides and a thin closed underside.
        points=(start,middle+rim,middle+up*.055*size,middle-rim,tip,middle-up*.085*size)
        emit("Saddle cherry new leaf" if new else "Saddle cherry leaf",points,
             [(0,2,1),(0,3,2),(1,2,4),(2,3,4),(0,1,5,3),(1,4,3,5)])

    def flower(centre,angle):
        radius=r.uniform(.043,.066)*unit
        # Five cupped, individually projecting petals on this flower spur.
        sides=[]
        for j in range(5):
            d=flat_direction(angle+j*2*pi/5)
            v=flat_direction(angle+j*2*pi/5+pi*.5)
            sides.extend([centre+.17*radius*d,centre+radius*(.63*d+.32*v+.16*up),
                          centre+radius*(d+.38*up),centre+radius*(.63*d-.32*v+.16*up),
                          centre+radius*(.59*d+.09*up)])
        emit("Saddle cherry petal",sides,
             [tuple(5*j+k for k in poly) for j in range(5)
              for poly in ((0,1,4),(1,2,4),(2,3,4),(3,0,4),(0,3,2,1))])

    lean=flat_direction(r.uniform(0,2*pi))
    knee=origin+unit*(.28*lean+1.24*up)
    fork=origin+unit*(.56*lean+2.18*up)
    collar=origin+up*.60
    limb([origin,collar,knee,fork],[.31*unit,.265*unit,.166*unit,.12*unit],8)
    # Roots break the straight cut at the base, especially on downhill soil.
    for j in range(5):
        run=flat_direction(j*2*pi/5+r.uniform(-.32,.32))
        crease=origin+run*unit*r.uniform(.27,.46)
        foot=origin+run*unit*r.uniform(.73,1.36)
        crease[2]=habitat.ground(*crease[:2])+.024
        foot[2]=habitat.ground(*foot[:2])-.12
        limb([collar+up*.12,crease,foot],[.11*unit,.077*unit,.022*unit],5)
    bloom=r.uniform(.26,.56)
    for arm in range(6):
        theta=arm*2*pi/6+r.uniform(-.32,.32)
        d=flat_direction(theta)
        reach=r.uniform(1.75,3.05)*unit
        root=knee+(fork-knee)*r.uniform(.3,1)
        elbow=root+.44*reach*d+r.uniform(.55,1.4)*unit*up
        wrist=elbow+.46*reach*flat_direction(theta+r.uniform(-.42,.42))+r.uniform(.44,1.1)*unit*up
        limb([root,elbow,wrist],[.11*unit,.072*unit,.034*unit],6)
        for k in range(4):
            a=theta+(k-1.5)*.55+r.uniform(-.22,.22)
            start=elbow+(wrist-elbow)*(.22+.23*k)
            tip=start+flat_direction(a)*r.uniform(.88,1.75)*unit+r.uniform(.51,1.32)*unit*up
            leaf_materials=("Saddle cherry leaf","Saddle cherry new leaf","Saddle cherry petal")
            first=[len(materials[mat][0]) if mat in materials else 0 for mat in leaf_materials]
            bend=(start+tip)*.5+.13*unit*up
            limb([start,bend,tip],[.033*unit,.020*unit,.006*unit],4)
            for side in (-1,1):
                az=a+side*r.uniform(.72,1.45)
                spread=flat_direction(az)
                shoulder=bend+unit*(spread*.46+up*.09)
                end=shoulder+unit*(spread*.37-up*.20)
                limb([bend,shoulder,end],[.018*unit,.010*unit,.004*unit],4)
                for j in range(13):
                    root_leaf=bend+(end-bend)*((j+.5)/13)
                    leaf(root_leaf,az+(1 if j%2 else -1)*r.uniform(.53,1.27),
                         unit*r.uniform(.24,.40),j%7==4)
            for n in range(6):
                branch_angle=a+(1 if n%2 else -1)*r.uniform(.45,1.36)
                foot=bend+(tip-bend)*(n+.4)/6
                end=foot+(flat_direction(branch_angle)*r.uniform(.35,.78)+up*r.uniform(.18,.55))*unit
                limb([foot,end],[.012*unit,.004*unit],3)
                for j in range(6):
                    root_leaf=foot+(end-foot)*(j+.5)/7
                    leaf(root_leaf,branch_angle+(1 if j%2 else -1)*r.uniform(.5,1.36),
                         r.uniform(.18,.30)*unit,j>3 and n%3==0)
                # A spray carries several leaf-bearing spurs at different
                # heights. Overlapping the sprays gives the canopy a shaded
                # interior while keeping open sky between scaffold branches.
                for lateral in (-1,1):
                    spray=flat_direction(branch_angle+lateral*.94)
                    outer=end+unit*(spray*r.uniform(.30,.61)+up*r.uniform(-.13,.33))
                    base_leaf=foot+(end-foot)*r.uniform(.38,.67)
                    limb([base_leaf,outer],[.007*unit,.002*unit],3)
                    for j in range(7):
                        at=base_leaf+(outer-base_leaf)*(j+.3)/7
                        a=branch_angle+lateral*.94+(1 if j%2 else -1)*r.uniform(.51,1.51)
                        leaf(at,a,r.uniform(.18,.33)*unit,j>3 and (arm+n)%3==0)
                if r.random()<bloom:
                    for j in range(r.randint(4,6)):
                        flower(end+unit*.13*flat_direction(branch_angle+1.8*j),branch_angle+j)
            sprays=[materials[mat][0][index:] if mat in materials else []
                    for mat,index in zip(leaf_materials,first)]
            shoots.append((start,tip,.033*unit,np.asarray(sprays[0]+sprays[1]),np.asarray(sprays[2])))

    for material,(verts,faces) in materials.items():
        habitat.add(name,material,verts,faces)
    build_distant_mountain_cherry(habitat,name,scaffold,shoots)


def check_distant_crowns():
    """Run this source file directly to compare generated trees without Blender."""
    class Specimen:
        def __init__(self):
            self.batches={}

        @staticmethod
        def ground(x,y):
            return .3*x-.7*y

        def add(self,name,material,vertices,faces):
            self.batches.setdefault(name,{})[material]=(np.asarray(vertices),faces)

    for x,y,height in ((64.5,-164.7,6.7),(61.,-143.,5.9),(86.,-178.,7.8)):
        specimen=Specimen()
        build_mountain_cherry(specimen,x,y,height)
        near=f"Saddle cherry - {floor(x/42)} {floor(y/42)}"
        far=near+" distant"
        assert set(specimen.batches)=={near,far}
        meshes=specimen.batches[far]
        assert set(meshes)<=set(TREE_COLOURS)
        triangles=sum(len(face)-2 for _,faces in meshes.values() for face in faces)
        assert 150<=triangles<=400
        clouds=[np.concatenate([verts for mat,(verts,_) in specimen.batches[name].items()
                               if mat!="Saddle cherry wood"]) for name in (near,far)]
        az=np.arange(24)*pi/24
        directions=np.array((np.cos(az),np.sin(az),np.zeros_like(az)))
        spans=[np.ptp(cloud@directions,axis=0) for cloud in clouds]
        ratio=spans[1]/spans[0]
        assert np.isfinite(ratio).all() and ratio.min()>.88 and ratio.max()<1.12
        print(f"({x}, {y})  {triangles} triangles  crown width {ratio.min():.1%}–{ratio.max():.1%}")


if __name__=="__main__":
    check_distant_crowns()
