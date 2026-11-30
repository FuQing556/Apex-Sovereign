using UnityEngine;
using static Apex.Editor.MarinaCityForms;

namespace Apex.Editor {
// The covered walk and shopfronts stay open below these occupied upper floors.
// Coordinates are in metres. The front of each lease faces the road at local -z.
internal sealed class MarinaStreetVenues {
    public enum Kind {Standard,Cinema,TerraceHotel,MarketHall,GlassGallery}
    internal static readonly (int station,int side,float minWidth,Kind kind)[] StreetAddresses={
        (251,-1,18,Kind.MarketHall),(282,1,13,Kind.GlassGallery),(323,-1,11,Kind.Cinema),
        (364,1,16,Kind.TerraceHotel),(403,-1,17,Kind.MarketHall),(448,1,13,Kind.GlassGallery),
        (491,-1,11,Kind.Cinema),(505,1,15,Kind.TerraceHotel),(535,-1,17,Kind.MarketHall),
        (583,1,16,Kind.TerraceHotel),(614,-1,13,Kind.GlassGallery),(660,1,11,Kind.Cinema),
        (708,-1,18,Kind.MarketHall),(751,1,13,Kind.GlassGallery)
    };
    const int rose=0xff559a,ice=0x68e7ff,ivory=0xfff5da;
    const int steel=0x364754,slate=0x414659,ceramic=0xb5b5ae;
    static readonly Vector3 up=Vector3.up;
    readonly MarinaGeometry structure,windows;
    readonly Vector3 basePos,forward,right;
    readonly float w,d;
    readonly int floors,seed;
    MarinaStreetVenues(MarinaGeometry g,MarinaGeometry glass,Vector3 p,Vector3 f,float width,float depth,int levels,int variation){
        structure=g;windows=glass;basePos=p;forward=f;right=Vector3.Cross(up,f);
        w=width;d=depth;floors=levels;seed=variation;
    }
    Vector3 At(float x,float y,float z)=>basePos+right*x+up*y+forward*z;
    void Box(float x,float y,float z,float width,float height,float depth,int ink)=>
        structure.Box(At(x,y,z),width,height,depth,ink,forward);
    void ShellAt(float x,float y,float z,float width,float depth,float height,int ink,int style)=>
        Shell(windows,At(x,y,z),forward,width,depth,height,ink,slate,style);
    void Rib(Vector3 a,Vector3 b,float radius,int ink)=>structure.Beam(a,b,radius,ink,6);

    // A low marquee bends around both corners. The stepped fly tower has an
    // illuminated vertical fin with letters facing both directions of travel.
    Vector3 Cinema(){
        float h=Mathf.Clamp(3.35f*floors,8.7f,16.3f);
        float face=-d*.46f, notch=w*.22f;
        ShellAt(0,0,.12f,w-.50f,d-.65f,h*.68f,0x8d7783,2);
        ShellAt(-w*.08f,h*.68f,.35f,w*.72f,d*.72f,h*.22f,0xb2939c,2);
        ShellAt(-w*.14f,h*.90f,.45f,w*.44f,d*.57f,h*.19f,0x877680,2);
        for(int j=0;j<3;j++){
            float x=(j-1)*w*.17f, cap=h*(1.03f+.08f*(1-Mathf.Abs(j-1)));
            Box(x,cap*.5f,face,w*.10f,cap,.96f,0xa69a98);
            Box(x,cap*.54f,face-.495f,.14f,cap*.91f,.085f,j==1?ivory:rose);
        }
        float canopy=w*.50f-.30f;
        var prev=At(-canopy,.05f,face-.48f);var back=At(-canopy,.05f,face+.30f);
        structure.Quad(back,back+up*.83f,prev+up*.83f,prev,slate);
        for(int k=1;k<=12;k++){
            float angle=k*Mathf.PI/12;
            var next=At(-canopy*Mathf.Cos(angle),.05f,face-.48f-1.02f*Mathf.Sin(angle));
            var nextBack=At(-canopy*Mathf.Cos(angle),.05f,face+.30f);
            structure.Quad(prev,prev+up*.83f,next+up*.83f,next,slate);
            structure.Quad(prev+up*.83f,back+up*.83f,nextBack+up*.83f,next+up*.83f,slate);
            structure.Quad(prev,next,nextBack,back,slate);
            Rib(prev+up*.14f,next+up*.14f,.092f,rose);
            Rib(prev+up*.64f,next+up*.64f,.064f,ivory);
            prev=next;back=nextBack;
        }
        structure.Quad(prev,prev+up*.83f,back+up*.83f,back,slate);
        float bladeX=-notch-w*.13f, bladeY=h*.39f;
        Box(bladeX,bladeY,face-.47f,.46f,h*.67f,1.8f,steel);
        Box(bladeX,bladeY,face-1.40f,.50f,h*.65f,.11f,rose);
        string title=seed%3==0?"MIRA":seed%3==1?"LUNA":"NOVA";
        float px=Mathf.Min(.16f,h*.62f/(title.Length*8.5f));
        for(int j=0;j<title.Length;j++)for(int side=-1;side<=1;side+=2){
            var position=At(bladeX+side*.235f,bladeY+(1.5f-j)*8.5f*px,face-.55f);
            structure.Lettering(title[j].ToString(),position,-right*side,px,ivory);
        }
        // A compact, raised poster panel has a contrasting dark surround.
        float posterX=w*.32f;
        Box(posterX,h*.41f,face,w*.22f,h*.51f,.91f,steel);
        for(int j=0;j<3;j++){
            float span=.76f-.14f*j;
            Box(posterX,h*(.52f-.09f*j),face-.48f,w*.22f*span,.14f,.08f,j==0?ivory:rose);
        }
        return At(0,.24f,face-1f);
    }

    // Alternating garden decks turn progressively smaller around a single core.
    Vector3 TerraceHotel(){
        int levels=Mathf.Clamp(floors,3,7);
        float storey=3.25f, width=w-.72f, depth=d-1.25f;
        for(int j=0;j<levels;j++){
            float k=(float)j/(levels-1),span=width*(1-.30f*k),deep=depth*(1-.25f*k);
            float x=-w*.085f*k,z=.18f+d*.105f*k,y=j*storey;
            float porch=j%2==0?.8f:1.2f;
            ShellAt(x,y,z+deep*.095f,span*.88f,deep*.66f,storey,0x405369,1);
            Box(x,y+.10f,z,span,.26f,deep,ceramic);
            float edge=z-deep*.5f+.13f;
            Box(x,y+.67f,edge,span-.17f,.58f,.18f,0x526b78);
            Box(x,y+1.06f,edge,span-.15f,.095f,.14f,j%2==0?ice:0x9cabb3);
            for(int s=-1;s<=1;s+=2){
                float end=x+s*(span*.5f-.15f);
                Box(end,y+.63f,z,.18f,.63f,deep-.16f,0x546574);
                Box(end,y+1.06f,z,.15f,.09f,deep-.16f,j%2==0?ice:0x9cabb3);
            }
            float bed=x+span*(j%2==0?.22f:-.22f);
            Box(bed,y+.38f,edge+porch,span*.29f,.52f,.75f,0x686564);
            Box(bed,y+.82f,edge+porch,span*.28f,.49f,.68f,0x416457);
        }
        var top=levels*storey;
        ShellAt(-w*.08f,top,.65f,w*.39f,d*.43f,1.75f,0x526776,1);
        Box(-w*.08f,top+1.80f,.65f,w*.43f,.20f,d*.48f,0x8396a2);
        float entry=-depth*.48f;
        Box(w*.17f,.28f,entry,w*.47f,.21f,.20f,ice);
        return At(w*.17f,.28f,entry);
    }

    // Each shed has a pitched opaque roof, an upright clerestory and an open
    // truss beneath. All three read on the street elevation as well as from above.
    Vector3 MarketHall(){
        float eave=Mathf.Clamp(2.15f*floors,4.1f,7.2f), deep=d-.9f, span=w-.65f;
        int n=span>21?4:3;float bay=span/n, rise=Mathf.Min(bay*.58f,3.35f);
        ShellAt(0,0,.15f,span,deep,eave,0x665d6c,4);
        float front=.15f-deep*.5f,back=.15f+deep*.5f;
        for(int j=0;j<n;j++){
            float left=-span*.5f+j*bay,rightEdge=left+bay;
            var low=At(left,eave,front);var high=At(rightEdge-.36f,eave+rise,front);var foot=At(rightEdge,eave,front);
            structure.Quad(low,At(left,eave,back),At(rightEdge-.36f,eave+rise,back),high,j%2==0?0x638397:0x826e89);
            windows.Quad(high,At(rightEdge-.36f,eave+rise,back),At(rightEdge,eave,back),foot,0x6793a3,1,1);
            windows.Triangle(low,high,foot,0x6c8193);
            Rib(low,high,.094f,j%2==0?ice:0xbd96aa);
            Rib(high,foot,.095f,0xa1adb0);
            var post=At(left+.16f,0,front-.15f);
            Box(left+.16f,eave*.5f,front-.15f,.26f,eave,.37f,steel);
            Rib(post+up*eave*.54f,At(left+bay*.32f,eave,front-.15f),.095f,0x8d8a8a);
        }
        Box(0,eave-.22f,front-.24f,span,.46f,.68f,steel);
        Box(0,eave-.21f,front-.61f,span*.94f,.16f,.065f,rose);
        return At(0,eave-.21f,front-.61f);
    }

    // A chamfered lantern stands above the main gallery. The diagonal fins
    // stop at its metal pressure bars and wrap around the two visible facets.
    Vector3 GlassGallery(){
        float h=Mathf.Clamp(floors*2.85f,6.8f,15.5f),x=w*.465f,z=(d-.97f)*.5f;
        float bevel=Mathf.Min(w*.13f,d*.22f);
        var outline=new[]{At(-x+bevel,0,-z),At(x-bevel,0,-z),At(x,0,-z+bevel),At(x,0,z),
            At(-x,0,z),At(-x,0,-z+bevel)};
        for(int i=0;i<outline.Length;i++){
            var a=outline[i];var b=outline[(i+1)%outline.Length];
            windows.Quad(a,a+up*h,b+up*h,b,0x446077,1,1);
            Rib(a+up*h,b+up*h,.13f,i==0 || i==1 || i==5?ice:steel);
            Rib(a,a+up*h,.14f,0x80929c);
            if(i==2 || i==3 || i==4)continue;
            int bays=i==0?Mathf.Max(2,Mathf.RoundToInt((b-a).magnitude/5f)):1;
            for(int j=0;j<bays;j++){
                var l=Vector3.Lerp(a,b,(float)j/bays);
                var r=Vector3.Lerp(a,b,(j+1f)/bays);
                var mid=(l+r)*.5f+up*h*.53f;
                Rib(l,mid,.13f,0xbdc4c5);
                Rib(mid,r+up*h,.13f,0xbdc4c5);
            }
        }
        for(int i=1;i+1<outline.Length;i++)
            windows.Triangle(outline[0]+up*h,outline[i+1]+up*h,outline[i]+up*h,slate);
        ShellAt(-w*.09f,h,.29f,w*.50f,d*.52f,2.2f,0x557489,1);
        Box(-w*.09f,h+2.28f,.29f,w*.56f,.23f,d*.56f,0x84929e);
        Box(0,.20f,-z,w*.53f,.17f,.18f,ice);
        return At(0,.20f,-z);
    }

    public static Vector3 Draw(Kind kind,MarinaGeometry structure,MarinaGeometry glass,Vector3 p,Vector3 f,
        float w,float d,int floors,int seed,out int family){
        var venue=new MarinaStreetVenues(structure,glass,p,f,w,d,floors,seed);
        family=kind==Kind.MarketHall || kind==Kind.Cinema?1:0;
        switch(kind){
        case Kind.Cinema:return venue.Cinema();
        case Kind.TerraceHotel:return venue.TerraceHotel();
        case Kind.MarketHall:return venue.MarketHall();
        case Kind.GlassGallery:return venue.GlassGallery();
        default:throw new System.ArgumentOutOfRangeException(nameof(kind));
        }
    }
}
}
