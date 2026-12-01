using UnityEngine;
using static Apex.Editor.MarinaStreets;

namespace Apex.Editor {
internal sealed class MarinaWaterfront {
    const int Steel=0x586679,Glass=0x27384d,Stone=0xbeb9a9,Cyan=0x77e9fc,Pink=0xff559e,Amber=0xffca80;
    readonly MarinaStreets streets;
    readonly System.Random random=new(20080928);
    readonly Transform parent;
    readonly MarinaRiver river;
    readonly System.Collections.Generic.List<Bounds> plots=new();
    readonly Material city,water;
    readonly string folder;
    MarinaGeometry g=new();
    readonly Vector3 up=Vector3.up;
    Vector3 At(float x,float y)=>streets.At(x,y);
    float R(float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());
    public MarinaWaterfront(MarinaStreets streets,MarinaRiver river,Transform parent,string folder,Material city,Material water){
        this.streets=streets;this.river=river;this.parent=parent;this.folder=folder;this.city=city;this.water=water;
    }
    void Finish(string name,Material finish=null){g.Save(folder,name,parent,finish?finish:city);g=new MarinaGeometry();}
    // Architectural storefronts have a dedicated occlusion/illuminated-bay channel.
    // These free-standing steel, glazing and sail-shaped fins use only their real lamps.
    Material LandmarkSurface()=>MarinaBayBuilder.MaterialAt("Landmark steel and glazing","Apex/Marina Night",-1);
    void BuildingCollider(Vector3 p,float w,float h,float d,Vector3 forward=default){
        var go=new GameObject("Building footprint");go.transform.SetParent(parent,false);
        go.transform.position=p+up*(h*.5f);
        if(forward!=Vector3.zero)go.transform.rotation=Quaternion.LookRotation(forward);
        go.AddComponent<BoxCollider>().size=new Vector3(w,h,d);
    }
    void Tower(Vector3 p,float w,float h,float d,int style){
        int[] glass={0x293a51,0x373850,0x2d4c59,0x3e4359};
        int[] windows={0x91c1d7,0xe2c28f,0x63798a,0x9abfbe,0xf5d4a4};
        plots.Add(new Bounds(p,new Vector3(w+3,6,d+3)));
        g.Box(p-up*.03f,w+1.6f,.22f,d+1.6f,0x747778);
        g.Box(p+up*(h*.5f),w,h,d,glass[style%4]);
        BuildingCollider(p,w,h,d);
        for(int face=0;face<4;face++){
            var normal=Quaternion.Euler(0,face*90,0)*Vector3.forward;
            Vector3 right=Vector3.Cross(up,normal);float length=face%2==0?w:d;
            var basePos=p+normal*((face%2==0?d:w)*.5f+.06f);
            int cols=Mathf.Max(2,Mathf.FloorToInt(length/4.8f));
            for(float y=4;y<h-1;y+=style%3==2?5.1f:3.9f){
                for(int c=0;c<cols;c++){
                    if(random.NextDouble()<.37)continue;
                    var mid=basePos+right*((c+.5f-cols*.5f)*length/cols)+up*y;
                    var a=right*(length/cols*R(.27f,.45f));var b=up*R(.55f,1.15f);
                    g.Quad(mid-a-b,mid+a-b,mid+a+b,mid-a+b,windows[random.Next(windows.Length)]);
                }
            }
            if(style%4==1){
                var a=basePos-right*length*.47f;
                g.Beam(a+up*4,a+up*(h-1),.22f,style%2==0?Cyan:Pink);
            }
        }
        g.Box(p+up*(h+.5f),w+1,1,d+1,style%3==1?0xb3a2ce:0x627583);
        if(h>48)g.Box(p+up*(h+2.9f),w*.60f,5,d*.62f,Glass);
    }
    void Blocks(string name,int xmin,int xmax,int ymin,int ymax,int spacing,float low,float high){
        for(int x=xmin;x<=xmax;x+=spacing)for(int y=ymin;y<=ymax;y+=spacing){
            var p=At(x+R(-6,6),y+R(-6,6));
            float w=R(22,46),d=R(23,49);
            float radius=Mathf.Sqrt(w*w+d*d)*.5f;
            if(streets.Clearance(p)<radius+5 || !river.Dry(p,radius))continue;
            Tower(p,w,R(low,high),d,random.Next(12));
        }
        Finish(name);
    }
    internal void Flyer(){
        var basePos=At(1514,664);
        const float radius=73;
        var hub=basePos+up*85;
        var sideways=new Vector3(.76f,0,.65f).normalized;
        var axis=Vector3.Cross(up,sideways);
        var lights=new MarinaLandmarkLighting();
        var steelMotion=new MarinaMotionBake.WheelBindings(hub,axis);
        var lightMotion=new MarinaMotionBake.WheelBindings(hub,axis);
        var blue=MarinaLandmarkLighting.Blue;var rose=MarinaLandmarkLighting.Pink;
        Vector3 Ring(float turns,float r,float offset){
            float a=turns*Mathf.PI*2;
            return hub+axis*offset+(sideways*Mathf.Cos(a)+up*Mathf.Sin(a))*r;
        }
        Color Ribbon(float t)=>Color.Lerp(blue,rose,Mathf.SmoothStep(0,1,(Mathf.Sin(t*2*Mathf.PI-.55f)+.35f)*1.45f));
        for(int face=-1;face<=1;face+=2){
            float z=face*3.25f;
            int first=g.VertexCount;
            for(int i=0;i<84;i++){
                float t=i/84f,nt=(i+1)/84f;
                g.Beam(Ring(t,radius,z),Ring(nt,radius,z),.58f,0x6993b5);
                g.Beam(Ring(t,radius-3.2f,z),Ring(nt,radius-3.2f,z),.50f,0x858199);
                g.Beam(Ring(t,radius,z),Ring(nt,radius-3.2f,z),.20f,0xb4b1bd);
                if(i%3==0){
                    g.Beam(Ring(t,5,z*.68f),Ring(nt,radius-3.2f,z),.21f,0x7d89a4);
                    g.Beam(Ring(t,5,-z*.68f),Ring(t,radius-3.2f,z),.15f,0x778f9e);
                    g.Beam(Ring(t,radius,z),Ring(t,radius,-z),.24f,0x919fb0);
                }
            }
            // The rear rim carries only structure. At shallow viewing angles a second
            // complete high-powered ribbon would obscure the depth of the wheel.
            if(face>0){
                lights.Run(112,t=>Ring(t,radius+.15f,z+.44f),Ribbon,.80f,3.3f,true);
                lights.Run(112,t=>Ring(t,radius-3.18f,z+.42f),t=>Ribbon(t+.49f),.34f,1.08f,true);
                for(int spoke=0;spoke<4;spoke++){
                    float t=.065f+spoke*.25f;
                    lights.Strip(Ring(t,14,z*.73f),Ring(t+1/84f,radius-4,z+.28f),Ribbon(t),.22f,.83f);
                }
            }
            steelMotion.Rim(first,g.VertexCount);
            foreach(int foot in new[]{-1,1}){
                var pad=basePos+sideways*(foot*32)+axis*(face*14);
                var crown=hub+axis*z;
                g.Box(pad+up*.94f,5.8f,1.88f,6.2f,0x9c9aab,sideways);
                g.Beam(pad+up*1.4f,crown,1.65f,0x424a58,8);
            }
        }
        g.Beam(hub-axis*5.5f,hub+axis*5.5f,3.9f,0x7192aa,24);
        lightMotion.Rim(0,lights.VertexCount);
        for(int pod=0;pod<28;pod++){
            float t=pod/28f+.25f;
            var pin=Ring(t,radius,0);var cabin=pin-up*2.7f;
            int steelStart=g.VertexCount,lightStart=lights.VertexCount;
            g.Beam(pin,cabin,.24f,0x959ca1,6);
            g.Box(cabin,6.4f,2.35f,3.15f,0x4a5d76,sideways);
            g.Box(cabin+up*1.28f,6.72f,.28f,3.34f,0x9ba9bf,sideways);
            for(int side=-1;side<=1;side+=2){
                var windows=cabin+axis*(side*3.21f);
                for(int k=-1;k<=1;k++)
                    g.Box(windows+up*.09f+sideways*(k*.93f),.08f,1.32f,.83f,k==0?0xe2c28f:0x91c1d7,sideways);
                lights.Strip(windows-sideways*1.55f+up*1.27f,windows+sideways*1.55f+up*1.27f,Ribbon(t),.21f,1.28f);
            }
            steelMotion.Cabin(steelStart,g.VertexCount,pin);
            lightMotion.Cabin(lightStart,lights.VertexCount,pin);
        }
        g.Box(basePos-up*.04f,73,.32f,37,0x747d83,sideways);
        g.Box(basePos+up*3,64,6,25,0x192330);
        const string name="Singapore Flyer";
        var mat=MarinaBayBuilder.MaterialAt("Flyer operating steel","Apex/Marina Night",-1);
        mat.EnableKeyword("MARINA_FLYER");
        var node=parent.Find(name);
        if(!node)node=g.Save(folder,name,parent,mat).transform;
        else{
            node.GetComponent<MeshFilter>().sharedMesh=g.SaveMesh(folder,name);
            node.GetComponent<MeshRenderer>().sharedMaterial=mat;
        }
        if(!node.TryGetComponent(out MarinaObservationWheel wheel))wheel=node.gameObject.AddComponent<MarinaObservationWheel>();
        wheel.axle=axis;
        steelMotion.Apply(node.GetComponent<MeshFilter>().sharedMesh);
        lightMotion.Apply(lights.Save(folder,parent,true));
        g=new MarinaGeometry();
    }
    void Hall(Vector3 p,float w,float d,float h,Vector3 f){
        var right=Vector3.Cross(up,f);
        g.Box(p-up*.05f,w+5,.27f,d+7,0x90908b,f);
        plots.Add(new Bounds(p,new Vector3(Mathf.Abs(right.x)*w+Mathf.Abs(f.x)*d+6,4,Mathf.Abs(right.z)*w+Mathf.Abs(f.z)*d+6)));
        g.Box(p+up*(h*.5f),w,h,d,Stone,f);
        g.Box(p+up*(h+1),w+3,2,d+4,0xe1d2b8,f);
        for(int s=-1;s<=1;s+=2){
            var front=p+f*(s*d*.5f);
            g.Box(front+f*(s*.78f)+up*.69f,w+3,1.63f,3.5f,0xa29685,f);
            for(int i=0;i<Mathf.RoundToInt(w/6);i++){
                var basePos=p+right*(-w*.45f+i*6)+f*(s*(d*.5f+.9f));
                g.Beam(basePos+up*1.5f,basePos+up*(h-.5f),.7f,0xf2d8af,8);
                g.Box(basePos+up*1.4f,2,1.2f,2,0xd1b997);
                var opening=basePos+right*2.9f-f*(s*.84f);
                for(float y=3.5f;y<h-1.8f;y+=4.0f){
                    g.Box(opening+up*y,2.3f,2.5f,.14f,0x52616a,f);
                    g.Box(opening+up*(y-1.28f),2.64f,.16f,.34f,0xb0a995,f);
                    g.Box(opening+up*y+f*s*.09f,.12f,2.5f,.10f,0xb0a995,f);
                }
            }
            for(int i=0;i<4;i++){
                float top=1.22f-i*.32f;
                g.Box(front+f*(s*(2.6f+i*.50f))+up*((top-.15f)*.5f),w+4,top+.15f,.58f,Stone,f);
            }
            for(float x=-d*.39f;x<=d*.39f;x+=5)for(float y=3.6f;y<h-1.6f;y+=4)
                g.Box(p+right*(s*(w*.5f+.07f))+f*x+up*y,.16f,2.3f,2.0f,0x53616a,f);
        }
    }
    void Civic(){
        var dir=(At(360,392)-At(220,651)).normalized;var right=Vector3.Cross(up,dir);
        var p=At(303,526);
        g.Box(p+right*68-up*.13f,110,.25f,260,0x395249,dir);
        for(int i=0;i<4;i++)g.Box(p+right*68+dir*(i*52-75)+up*.015f,84,.025f,.18f,0x8eaca1,dir);
        Hall(p-right*50,136,36,16,right);
        Hall(At(335,735),54,28,13,Vector3.forward);
        var clock=At(335,735)+up*21;g.Box(clock,8,17,8,Stone);g.Box(clock+up*10,9,3,9,0x868e96);
        Hall(At(350,1082),83,42,23,(At(360,963)-At(310,913)).normalized);
        Finish("Padang City Hall and Fullerton");
    }
    void Domes(){
        var lights=new MarinaLandmarkLighting();
        for(int dome=0;dome<2;dome++){
            var p=dome==0?At(646,617):At(713,603);
            var primary=dome==0?MarinaLandmarkLighting.Blue:MarinaLandmarkLighting.Pink;
            var accent=dome==0?MarinaLandmarkLighting.Pink:MarinaLandmarkLighting.Blue;
            const int slices=36,rows=7;
            const float w=26,d=18,h=20;
            // Two local grazers light the shoulders. The bay of glass facing the
            // road between them and the rear elevation remain in natural shadow.
            float first=dome==0?.61f:.51f,second=dome==0?.94f:.84f;
            float Lamp(float turn,float centre){
                float offset=Mathf.DeltaAngle(turn*360,centre*360)/21;
                return Mathf.Exp(-offset*offset);
            }
            int Coating(int dark,int lit,float mix){
                var ink=(Color32)Color.Lerp(MarinaGeometry.Ink(dark),MarinaGeometry.Ink(lit),mix);
                return ink.r<<16|ink.g<<8|ink.b;
            }
            Vector3 Shell(float turn,float rise,float shellOffset=0){
                float angle=2*Mathf.PI*turn,lat=Mathf.PI*.5f*rise;
                return p+new Vector3(Mathf.Cos(angle)*(w+shellOffset)*Mathf.Cos(lat),
                    3.7f+(h+shellOffset)*Mathf.Sin(lat),Mathf.Sin(angle)*(d+shellOffset)*Mathf.Cos(lat));
            }
            for(int i=0;i<slices;i++){
                float a=(float)i/slices,b=(i+1f)/slices;
                var sill=Shell(a,0);var end=Shell(b,0);
                float graze=Mathf.Max(Lamp((a+b)*.5f,first),Lamp((a+b)*.5f,second));
                g.Quad(sill-up*3.85f,sill,end,end-up*3.85f,Coating(0x12202a,0x374453,graze));
                g.Beam(sill-up*3.55f,sill,.18f,Coating(0x26313a,0x64717c,graze));
                for(int row=0;row<rows;row++){
                    float low=(float)row/rows,high=(row+1f)/rows;
                    var foot=Shell(a,low);var left=Shell(a,high);
                    var right=Shell(b,low);var top=Shell(b,high);
                    int glass=Coating(0x16212c,0x343d4a,graze*.6f);
                    if(row+1==rows)g.Triangle(foot,left,right,glass,true);
                    else g.Quad(foot,left,top,right,glass);
                    if(row+1==rows)continue;
                    // The real roof reads as overlapping sun fins. Their shaded side
                    // and lit edge give the shell depth even between illuminated ribs.
                    var lip=Shell((a+b)*.5f,low+.037f,1.1f);
                    float pool=graze*(1-.67f*low);
                    int facing=Coating(0x35404d,dome==0?0x8098ad:0x9c8299,pool);
                    int sideFace=Coating(0x2a3440,dome==0?0x536776:0x695763,pool*.68f);
                    g.Triangle(foot,left,lip,facing,true);
                    g.Triangle(lip,left,top,sideFace,true);
                    g.Triangle(lip,top,right,Coating(0x202a34,0x404c58,pool*.25f),true);
                }
            }
            foreach(float source in new[]{first,second}){
                lights.Run(20,t=>Shell(source+(t-.5f)*.17f,0,.40f),t=>primary,.28f,1.85f);
                lights.Run(12,t=>Shell(source+(t-.5f)*.105f,.845f,.30f),t=>accent,.16f,.88f);
                for(int rib=-1;rib<=1;rib+=2){
                    float azimuth=source+rib*.055f;
                    var col=rib<0?primary:Color.Lerp(primary,accent,.53f);
                    lights.Run(18,t=>Shell(azimuth+t*.042f,.035f+t*.805f,1.15f),t=>col,.23f,1.32f);
                }
                var fixture=Shell(source,0,.65f);
                g.Beam(fixture-up*3.15f,fixture-up*2.35f,.36f,0x435467,8);
                lights.GroundFixture(fixture,dome==1);
            }
        }
        Finish("Esplanade twin shells",LandmarkSurface());lights.Save(folder,parent,false);
    }
    public static void Stand(MarinaGeometry g,Vector3 front,Vector3 forward,float width,int rows){
        int[] clothes={0x425064,0x656682,0x9c7a8b,0x495c65,0xa1a4aa,0x907068,0x496978};
        var random=new System.Random(Mathf.RoundToInt(front.x*7+front.z*19));var right=Vector3.Cross(Vector3.up,forward);
        for(int i=0;i<rows;i++){
            var p=front+forward*(i*1.3f)+Vector3.up*(i*.66f+.5f);
            float top=i*.66f+1;
            g.Box(front+forward*(i*1.3f)+Vector3.up*(top*.5f-.06f),width,top+.12f,1.5f,i%3==0?0x648497:0x465b76,forward);
            g.Box(p+Vector3.up*.59f,width,.18f,.45f,i%5==0?0xff8a99:0x9bbdc5,forward);
            if(i%2==0)for(float x=-width*.48f;x<width*.48f;x+=1.15f){
                if(random.NextDouble()<.38)continue;
                var seat=p+right*x+Vector3.up*1.04f;
                g.Box(seat,.43f,.57f,.4f,clothes[random.Next(clothes.Length)],forward);
                g.Box(seat+Vector3.up*.40f,.25f,.25f,.26f,random.Next(2)==0?0xb19888:0x90796f,forward);
            }
        }
    }
    void WaterfrontStand(){
        var mid=At(1036,689);var right=Vector3.right;
        for(int i=-2;i<=2;i++)Stand(g,mid+right*(i*30),Vector3.forward,29,12);
        var roof=At(1095,684);g.Box(roof+up*8.4f,34,1.8f,20,0x7890a4);
        g.Box(roof+up*9.55f,34,.4f,20,0x94b1c6);
        foreach(int s in new[]{-1,1})foreach(int z in new[]{-1,1}){
            var foot=roof+Vector3.right*s*15+Vector3.forward*z*8;
            if(streets.Clearance(foot)>1){g.Box(foot,1.5f,.34f,1.5f,0x969b9c);g.Beam(foot,foot+up*8,.5f,Steel);}
        }
        // The event float is served from the walk directly behind the grandstand.
        var quayside=river.Bank(At(1034,0).x,false,out _);
        var floatDeck=quayside-Vector3.forward*60+up*(MarinaRiver.WaterY+.65f);
        g.Box(floatDeck,127,1.1f,56,0x456a60);
        for(int j=-1;j<=1;j+=2){
            var land=river.Bank(At(1034+j*42,0).x,false,out _)+Vector3.forward*.5f;
            var pontoon=floatDeck+Vector3.right*(j*42*streets.scale)+Vector3.forward*26+up*.55f;
            var cross=Vector3.Cross(up,(pontoon-land).normalized).normalized;
            g.Quad(land-cross*1.3f,pontoon-cross*1.3f,pontoon+cross*1.3f,land+cross*1.3f,0xacadb0);
            foreach(int sign in new[]{-1,1})g.Beam(land+cross*sign*1.3f+up,pontoon+cross*sign*1.3f+up,.07f,Steel);
        }
        Finish("Bay grandstand and floating platform");
    }
    void Construction(){
        for(int i=0;i<3;i++){
            var p=At(995+i*96,1486-i*25);int floors=11+i*2;
            g.Box(p-up*.02f,51,.35f,26,0x6e7279);
            for(int j=0;j<floors;j++)g.Box(p+up*(j*4+2),49,.85f,24,0x878797);
            for(int k=-2;k<=2;k++)foreach(int sign in new[]{-1,1})
                g.Beam(p+new Vector3(k*10,0,sign*9),p+new Vector3(k*10,floors*4+2,sign*9),.65f,Steel);
            var mast=p+new Vector3(-32,0,6);var top=mast+up*(floors*4+19);
            g.Box(mast,4,.48f,4,0x777b80);
            g.Beam(mast,top,1.1f,Amber);g.Beam(top-Vector3.right*11,top+Vector3.right*43,.8f,Amber);
            g.Beam(top+up*5,top+Vector3.right*40,.29f,Amber);g.Beam(top,top+up*5,.4f,Amber);
            g.Beam(top+Vector3.right*31,top+Vector3.right*31-up*15,.13f,Stone);
        }
        Finish("Bayfront construction cranes");
    }
    void Palm(Vector3 p,float height){
        var top=p+up*height+Vector3.right*.65f;
        // The crown baker uses the stem tip and splits foliage into city blocks.
        g.Beam(p,top,.25f,0x776a5c);
    }
    void PlantPalm(Vector3 p,Vector3 f){
        g.Box(p+up*.025f,3.1f,.26f,4.4f,0x8e9287,f);
        g.Box(p+up*.148f,2.75f,.05f,4.05f,0x4a5542,f);
        Palm(p+up*.12f,R(6,10));
    }
    void RiversideWalk(){
        int index=0;
        foreach(var site in river.Promenade()){
            var f=site.direction;var inland=site.inland;
            var paving=site.edge+inland*3.7f;var tree=site.edge+inland*9;
            if(plots.Exists(b=>b.Contains(paving)) || !river.Dry(paving,2))continue;
            var post=site.edge+inland*1.55f;
            g.Box(post, .63f,.36f,.63f,0x94918a,f);
            g.Beam(post,post+up*3.8f,.095f,0x565b60,8);
            g.Box(post+up*3.83f,.49f,.15f,.49f,0x4e5559,f);
            g.Box(post+up*4.18f,.36f,.60f,.36f,0xffca80,f);
            g.Box(post+up*4.51f,.59f,.10f,.59f,0x4e5559,f);
            if(index++%2==0){
                var seat=paving+f*2;
                foreach(int sign in new[]{-1,1})g.Box(seat+f*sign*.72f+up*.19f,.48f,.56f,.16f,0x737877,f);
                g.Box(seat+up*.51f,.64f,.12f,2.25f,0xa18d76,f);
                g.Box(seat+inland*.27f+up*.74f,.11f,.53f,2.25f,0x998773,f);
            }
            if(!river.Dry(tree,8.1f) || streets.Clearance(tree)<9 || plots.Exists(b=>b.Contains(tree)))continue;
            int station=Nearest(streets.main,tree);
            if(river.BridgeReserve(station,25) && streets.Clearance(tree)<28)continue;
            g.Box(tree-up*.049f,8,.13f,14,0x485c4f,f);
            PlantPalm(tree,f);
        }
    }
    void Streetscape(){
        // Public pavements and parallel access streets run between the hotel blocks.
        foreach(int y in new[]{70,150,220,293,365,542}){
            for(int x=450;x<1390;x+=22){
                var p=At(x,y);
                if(streets.Clearance(p)<16 || !river.Dry(p,9) || plots.Exists(b=>b.Contains(p)))continue;
                g.Box(p-up*.058f,22*streets.scale,.1f,9,0x474f5a);
                g.Box(p+Vector3.forward*5+up*.032f,22*streets.scale,.13f,1.2f,0x676971);
                if(x%66==10){g.Beam(p+Vector3.forward*6,p+Vector3.forward*6+up*5,.10f,Steel);g.Box(p+Vector3.forward*6+up*5,1.6f,.22f,.6f,Amber);}
            }
        }
        for(int i=0;i<streets.main.Length;i+=11){
            var p=streets.main[i];var f=Forward(streets.main,i);var side=Vector3.Cross(up,f);
            var coords=p/streets.scale;
            bool green=coords.x < -310 || coords.z < -135 || coords.x>240 && coords.z>40;
            if(!green || river.BridgeReserve(i,68))continue;
            int sign=(i/11)%3==0?-1:1;var basePos=p+side*(sign*(streets.Width(p)*.5f+R(4,7)));
            if(streets.Clearance(basePos)<3.7f || !river.Dry(basePos,4.5f) || plots.Exists(b=>b.Contains(basePos)))continue;
            PlantPalm(basePos,f);
        }
        RiversideWalk();
        Finish("Street markets boulevards and palms");
    }
    public void Build(){
        Flyer();Civic();Domes();WaterfrontStand();Construction();
        Blocks("Raffles Boulevard hotels",605,1350,112,418,71,27,116);
        Blocks("Marina Square arcades",716,1390,500,600,66,15,55);
        Blocks("City Hall blocks",-110,390,90,305,65,20,99);
        Blocks("Financial district skyline",-140,566,1110,1300,86,55,187);
        Blocks("North city skyline",425,1600,-190,28,112,45,153);
        Streetscape();
    }
}
}
