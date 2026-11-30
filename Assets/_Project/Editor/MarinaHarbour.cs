using UnityEngine;
using UnityEditor;

namespace Apex.Editor {
internal sealed class MarinaHarbour {
    readonly MarinaStreets streets;
    readonly MarinaRiver river;
    readonly Transform root;
    readonly Material city;
    readonly string folder;
    readonly Vector3 up=Vector3.up;
    readonly MarinaSignalLights signals=new();
    static readonly Color32 Port=new(255,9,5,255),Starboard=new(5,242,48,255),White=new(255,237,207,255),Amber=new(255,145,28,255);
    static readonly Vector4 InnerBuoy=new(3f,.4f,.65f,0),OuterBuoy=new(4f,1.9f,.7f,0);
    static readonly int[] cargo={0xaa5250,0x54777c,0xc69254,0x59718b,0x924c61,0x778572};
    public MarinaHarbour(MarinaStreets streets,MarinaRiver river,Transform root,string folder,Material city){
        this.streets=streets;this.river=river;this.root=root;this.folder=folder;this.city=city;
    }
    GameObject SaveGeometry(MarinaGeometry geometry,string name){
        var existing=root.Find(name);
        if(!existing)return geometry.Save(folder,name,root,city);
        existing.GetComponent<MeshFilter>().sharedMesh=geometry.SaveMesh(folder,name);
        return existing.gameObject;
    }
    // Stations from transom to stem. The narrower waterline gives the bow its flare.
    static void Hull(MarinaGeometry g,Vector3 origin,Vector3 f,float length,float width,float height,int paint){
        float[] z={-.50f,-.44f,-.26f,.22f,.34f,.44f,.5f};
        float[] beam={.70f,.94f,1,1,.89f,.55f,.025f};
        var r=Vector3.Cross(Vector3.up,f);
        Vector3 P(int i,int side,float y,float breadth)=>origin+f*(z[i]*length)+r*(side*width*.5f*beam[i]*breadth)+Vector3.up*y;
        for(int i=0;i+1<z.Length;i++){
            int n=i+1;
            g.Quad(P(i,-1,height,1),P(n,-1,height,1),P(n,1,height,1),P(i,1,height,1),0x898783);
            foreach(int s in new[]{-1,1}){
                void Plate(float low,float a,float high,float b,int color){
                    var p=P(i,s,low,a);var q=P(n,s,low,a);var t=P(n,s,high,b);var v=P(i,s,high,b);
                    if(s>0)g.Quad(v,t,q,p,color);else g.Quad(p,q,t,v,color);
                }
                Plate(-height*.30f,.83f,height*.18f,.92f,0x9a4d42);
                Plate(height*.18f,.92f,height,1,paint);
            }
        }
        g.Quad(P(0,-1,-height*.30f,.83f),P(0,-1,height,1),P(0,1,height,1),P(0,1,-height*.30f,.83f),paint);
        int bow=z.Length-1;
        g.Quad(P(bow,1,-height*.30f,.83f),P(bow,1,height,1),P(bow,-1,height,1),P(bow,-1,-height*.30f,.83f),paint);
    }
    static void Mast(MarinaGeometry g,Vector3 p,Vector3 f,float h){
        var r=Vector3.Cross(Vector3.up,f);var top=p+Vector3.up*h;
        g.Beam(p,top,.14f,0xc6c5b5);g.Beam(top-r*2.7f,top+r*2.7f,.13f,0xaeb9bf);
        g.Box(top+Vector3.up*.5f,.35f,.5f,.35f,0xa9ada8,f);
    }
    bool WetFootprint(Vector3 p,Vector3 f,float length,float width){
        var r=Vector3.Cross(up,f);
        for(int i=-4;i<=4;i++)foreach(int side in new[]{-1,1})
            if(river.Dry(p+f*(i*length/8)+r*(side*width/2)))return false;
        return true;
    }
    // Forward is local +Z. The side sector bisects the arc between dead ahead
    // and 22.5 degrees abaft the beam, so broadside shows only the near colour.
    static void Sidelight(MarinaSignalLights lights,Vector3 p,Vector3 forward,int side,float radius){
        var axis=Quaternion.AngleAxis(side*56.25f,Vector3.up)*forward;
        lights.Add(p,side<0?Port:Starboard,radius,axis,56.25f);
    }
    static Vector3 LightPost(MarinaGeometry g,Vector3 foot,float height){
        var head=foot+Vector3.up*height;
        g.Beam(foot,head,.085f,0x676b65,6);
        return head+Vector3.up*.12f;
    }
    void Ship(string name,float x,float y,float angle,float length,bool liner,bool atAnchor=false){
        var p=streets.At(x,y)+up*MarinaRiver.WaterY;var f=Quaternion.Euler(0,angle,0)*Vector3.forward;
        var r=Vector3.Cross(up,f);float w=liner?33:30,h=liner?8:9;
        if(!WetFootprint(p,f,length+10,w+8))throw new System.InvalidOperationException(name+" crosses a quay");
        var g=new MarinaGeometry();Hull(g,p,f,length,w,h,liner?0x344761:0x354850);
        Vector3 P(float across,float above,float along)=>p+r*across+up*(h+above)+f*along;
        if(liner){
            for(int level=0;level<6;level++){
                float span=length*(.76f-level*.047f),width=w-3-level*.85f;
                var mid=P(0,level*3.15f+1.57f,-length*.026f);
                g.Box(mid,width,3.15f,span,0xcbd3cf,f);
                g.Box(mid+up*1.32f,width+.9f,.38f,span+.9f,0xefddc7,f);
                foreach(int side in new[]{-1,1}){
                    var flank=mid+r*side*(width*.5f+.03f);
                    g.Box(flank,.11f,1.55f,span-2,0x3d5368,f);
                    for(float z=-span/2+3;z<span/2-2;z+=4.9f)
                        g.Box(flank+r*(side*.10f)+f*z,.15f,1.16f,2.7f,((int)(z+180)+level)%4==0?0xe2c28f:0x9abfbe,f);
                }
                foreach(int end in new[]{-1,1}){
                    var front=mid+f*(end*(span*.5f+.07f));
                    g.Box(front,width-1,1.55f,.16f,0x455c70,f);
                    for(float across=-width*.43f;across<width*.45f;across+=3.1f)
                        g.Box(front+r*across+f*(end*.1f),1.95f,.96f,.10f,level%2==0?0xa4bfc2:0xe2c28f,f);
                }
            }
            foreach(int side in new[]{-1,1})for(int k=-3;k<=3;k++){
                var boat=P(side*w*.495f,6.1f,k*12f);g.Box(boat,2.8f,1.65f,8.8f,0xc67543,f);
                g.Box(boat+up*.92f,2.1f,.44f,7,0xead6ae,f);
            }
            g.Box(P(0,20.2f,-19),8,6,13,0xb95d63,f);g.Box(P(0,23.5f,-19),8.6f,.9f,13.6f,0x343c50,f);
            g.Box(P(0,18.8f,32),w-5,3,9,0xcbd3cf,f);g.Box(P(0,19,36.55f),w-6,1.5f,.16f,0x77a0b2,f);
            Mast(g,P(0,19,23),f,6);
            signals.Add(P(0,25.85f,23),White,.27f,f,112.5f);
            Mast(g,P(0,18.9f,-48),f,10);
            signals.Add(P(0,29.75f,-48),White,.28f,f,112.5f);
            for(int s=-1;s<=1;s+=2){
                var a=P(s*w*.46f,1.1f,length*.32f);var b=P(s*w*.24f,1.1f,length*.445f);var tip=P(0,1.1f,length*.493f);
                g.Beam(a,b,.12f,0xd4c8ad);g.Beam(b,tip,.12f,0xd4c8ad);
                for(int k=0;k<6;k++){
                    var rail=k<3?Vector3.Lerp(a,b,k/3f):Vector3.Lerp(b,tip,(k-3)/3f);
                    g.Beam(rail-up*1.1f,rail,.08f,0xbcbcae);
                }
                var capstan=P(s*3.2f,.10f,length*.375f);
                g.Beam(capstan,capstan+up*1.5f,.78f,0x738193,8);
                g.Lettering("MERIDIAN",P(s*w*.501f,-2.45f,length*.105f),-r*s,.26f,0xf2dec2);
            }
        }else{
            for(int bay=0;bay<8;bay++)for(int row=-2;row<=2;row++){
                int stack=2+(bay*13+row*row+row+8)%3;
                for(int k=0;k<stack;k++){
                    var mid=P(row*4.85f,1.55f+k*3.14f,(bay-3.0f)*15.7f);
                    int paint=cargo[(bay*7+row+2+k*3)%cargo.Length];
                    g.Box(mid,4.65f,3.05f,15.2f,paint,f);
                    if(Mathf.Abs(row)==2)for(int rib=-3;rib<=3;rib++)
                        g.Box(mid+r*(Mathf.Sign(row)*2.35f)+f*rib*2f,.08f,2.75f,.13f,0x525d65,f);
                }
            }
            float aft=-length*.355f;
            g.Box(P(0,7,aft),w*.69f,14,17,0xc2c5b9,f);g.Box(P(0,15.5f,aft),w*.89f,4.2f,19,0xded2b7,f);
            foreach(int side in new[]{-1,1})g.Box(P(side*w*.448f,16,aft),.12f,1.45f,15,0x9abfbe,f);
            g.Box(P(0,16,aft+9.6f),w*.73f,1.4f,.2f,0x91c1d7,f);
            g.Box(P(0,10,aft-12),6,17,7,0xb16449,f);g.Box(P(0,19,aft-12),6.2f,1.4f,7.2f,0x313d47,f);
            Mast(g,P(0,17.6f,aft+2),f,7);
            if(!atAnchor){
                Mast(g,P(0,0,length*.374f),f,17);
                signals.Add(P(0,17.85f,length*.374f),White,.25f,f,112.5f);
                signals.Add(P(0,25.45f,aft+2),White,.28f,f,112.5f);
            }
        }
        if(atAnchor){
            // Keep the forward anchor light above the container stacks.
            Mast(g,P(0,0,length*.43f),f,17f);
            signals.Add(P(0,17.85f,length*.43f),White,.22f);
            signals.Add(LightPost(g,P(0,0,-length*.465f),3.8f),White,.19f);
        }else{
            foreach(int side in new[]{-1,1}){
                var wing=liner?P(side*(w-5)*.5f,20.3f,35):P(side*w*.444f,17.6f,-length*.355f+7);
                Sidelight(signals,LightPost(g,wing,.25f),f,side,.25f);
            }
            signals.Add(LightPost(g,P(0,0,-length*.495f),1.45f),White,.22f,-f,67.5f);
        }
        for(int side=-1;side<=1;side+=2)for(int k=-4;k<=4;k++)
            g.Box(P(side*w*.49f,.45f,k*length*.068f),.35f,.5f,.7f,0xffca80,f);
        SaveGeometry(g,name);
    }
    void Launch(MarinaGeometry g,Vector3 p,Vector3 f,float length,bool sail,int paint){
        var r=Vector3.Cross(up,f);float beam=length*(sail?.27f:.33f);
        Hull(g,p,f,length,beam,.86f,paint);
        var cabin=p+up*1.23f-f*.7f;g.Box(cabin,beam*.69f,.80f,length*.43f,0xe1d8bb,f);
        if(sail){
            var heel=p+up*.86f+f*.8f;var top=heel+up*(length*.86f);
            g.Beam(heel,top,.065f,0xabab9b);
            var tack=heel+up*1.2f;var clew=tack-f*length*.4f+r*.95f;
            g.Triangle(top-up*.2f,clew,tack,0xd4c9b5,true);
            g.Triangle(top-up*1.25f,tack+f*.26f,heel+f*length*.36f,0x9eaec0,true);
            g.Beam(tack,clew,.07f,0x747c84);
        }else{
            g.Box(cabin+up*.65f,beam*.62f,.62f,length*.35f,0x496379,f);
            g.Box(cabin+up*1.03f,beam*.76f,.18f,length*.40f,0xe8d8bd,f);
            g.Box(cabin+up*1.22f,.27f,.28f,.32f,0xffca80,f);
        }
    }
    // A passenger launch on the outer side of its landing, visible across the
    // entry bend. Both quay and pontoon heights come from the same shoreline.
    Vector3 PassengerLanding(MarinaGeometry g){
        var bank=river.Bank(streets.At(933,0).x,false,out var along);
        var seaward=Vector3.Cross(up,along);
        var pontoon=bank+seaward*18+up*(MarinaRiver.WaterY+.64f);
        g.Box(pontoon,3.8f,.62f,26,0x856d55,along);
        var foot=bank-seaward*.6f+along*8;
        var end=pontoon+up*.34f-along*7;
        var width=Vector3.Cross(up,(end-foot).normalized).normalized*1.03f;
        g.Quad(foot-width,foot+width,end+width,end-width,0xa9a59a);
        g.Quad(end-width,end+width,foot+width,foot-width,0xa9a59a);
        foreach(int side in new[]{-1,1}){
            g.Beam(foot+width*side+up*.94f,end+width*side+up*.94f,.06f,0x899c9e);
            for(int i=0;i<=6;i++){
                var post=Vector3.Lerp(foot,end,i/6f)+width*side;
                g.Beam(post,post+up*.94f,.044f,0xa1adac,5);
            }
            var pile=pontoon+seaward*1.55f+along*(side*10);
            g.Beam(pile-up*1.3f,pile+up*1.6f,.18f,0x4d554f,8);
            signals.Add(pile+up*1.68f,Amber,.09f);
        }
        var boat=pontoon+seaward*5.9f+along*.5f;boat.y=MarinaRiver.WaterY;
        if(!WetFootprint(boat,along,24,8))throw new System.InvalidOperationException("Passenger landing lost its navigable berth.");
        Hull(g,boat,along,22,6.3f,1.85f,0x34677a);
        var saloon=boat+up*2.97f-along*.72f;
        g.Box(saloon,5.4f,2.22f,14.7f,0xe2dbbd,along);
        g.Box(saloon+up*1.18f,5.85f,.28f,15.3f,0xb9c3b9,along);
        g.Box(saloon+along*7.33f+up*.17f,4.93f,1.14f,.15f,0x435c66,along);
        foreach(int side in new[]{-1,1})for(int i=0;i<7;i++){
            var window=saloon+seaward*(side*2.74f)+along*(i*1.94f-5.8f)+up*.16f;
            g.Box(window,.09f,1.02f,1.63f,i%4==1?0x63798a:0xe2c28f,along);
        }
        Mast(g,saloon+up*1.35f+along*4.4f,along,3.15f);
        var lamp=pontoon+along*10-seaward*1.25f;
        g.Beam(lamp,lamp+up*4.4f,.09f,0x535e63,8);
        g.Box(lamp+up*4.2f,.55f,.43f,.55f,0xffca80,along);
        var lens=lamp+up*4.48f;
        signals.Add(lens,new Color32(255,180,87,255),.19f);
        return lens;
    }
    Vector3 ChannelBeacon(MarinaGeometry g,int station,float offset,bool port){
        var coast=river.Bank(streets.main[station].x,false,out var along);
        var p=coast+Vector3.Cross(up,along)*offset+up*MarinaRiver.WaterY;
        g.Beam(p-up*.5f,p+up*.55f,1.05f,0x354550,10);
        g.Beam(p+up*.55f,p+up*.94f,.74f,port?0xa63e31:0x338459,8);
        for(int i=0;i<3;i++){
            float a=i*(2*Mathf.PI/3);
            var foot=p+up*.94f+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*.46f;
            g.Beam(foot,p+up*3,.075f,0xb6b8a6,5);
        }
        // Paint stays dark between flashes. The lens and its water glint share timing.
        g.Beam(p+up*3,p+up*3.32f,.21f,0x414b47,8);
        var lamp=p+up*3.43f;
        var timing=port?OuterBuoy:InnerBuoy;
        signals.Add(lamp,port?Port:Starboard,.22f,period:timing.x,phase:timing.y,duration:timing.z);
        return lamp;
    }
    void QuayHead(MarinaGeometry g,int station){
        var edge=river.Bank(streets.main[station].x,false,out var along);
        // Low, fixed amber quay-edge fixtures. Higher off-water than the buoys.
        var foot=edge-Vector3.Cross(up,along)*.40f+up*MarinaRiver.LandY;
        g.Box(foot+up*.1f,.41f,.2f,.41f,0x666562,along);
        var top=LightPost(g,foot+up*.2f,1.47f);
        g.Box(top-up*.12f,.25f,.16f,.25f,0x555453,along);
        signals.Add(top,Amber,.13f);
    }
    // The roach and the cambered cross-sections are shared by sailcloth and
    // battens so their silhouette holds up when viewed broadside from the car.
    static void Sail(MarinaGeometry g,Vector3 head,Vector3 tack,Vector3 clew,float fullness,bool marked,int trim){
        Vector3 Cloth(float v,float u){
            var luff=Vector3.Lerp(tack,head,v);
            var leech=Vector3.Lerp(clew,head,v)+Vector3.back*(.24f*Mathf.Sin(Mathf.PI*v));
            return Vector3.Lerp(luff,leech,u)+Vector3.right*(fullness*Mathf.Sin(Mathf.PI*u)*(1-v));
        }
        const int rows=8,panels=5;
        for(int j=0;j<rows;j++)for(int k=0;k<panels;k++){
            float v=(float)j/rows,nv=(j+1f)/rows,u=(float)k/panels,nu=(k+1f)/panels;
            var a=Cloth(v,u);var b=Cloth(v,nu);var c=Cloth(nv,nu);var d=Cloth(nv,u);
            int fabric=marked && j==5?trim:(j+k)%3==0?0xe8d9bc:0xddcfb1;
            g.Triangle(a,b,c,fabric,true);
            if(j+1<rows)g.Triangle(a,c,d,fabric,true);
        }
        for(int j=2;j<rows;j+=2){
            float v=(float)j/rows;
            for(int k=3;k<panels;k++)
                g.Beam(Cloth(v,(float)k/panels),Cloth(v,(k+1f)/panels),.018f,0xb5ac9b,4);
        }
    }
    void RacingYacht(string name,float planX,float offshore,float length,int channel,int paint,int trim){
        var bank=river.Bank(streets.At(planX,0).x,false,out var tangent);
        var outboard=Vector3.Cross(up,tangent);
        var centre=bank+outboard*offshore+up*MarinaRiver.WaterY;
        var along=tangent*(channel==0?16:26);var across=outboard*(channel==0?8:12);
        for(int k=0;k<24;k++){
            float a=k*Mathf.PI/12,s=Mathf.Sin(a),c=Mathf.Cos(a);
            if(!WetFootprint(centre+along*c+across*s,(-along*s+across*c).normalized,length+3,length*.32f+2))
                throw new System.InvalidOperationException(name+" reaches dry land.");
        }
        var g=new MarinaGeometry();var f=Vector3.forward;var r=Vector3.right;
        var runningLights=new MarinaSignalLights();
        float beam=length*.31f,h=length*.083f;Hull(g,Vector3.zero,f,length,beam,h,paint);
        g.Box(up*(h+.22f)-f*.30f,beam*.69f,.52f,length*.47f,0xd6d3bf);
        g.Box(up*(h+.55f)+f*.24f,beam*.55f,.40f,length*.32f,0xc6c9ba);
        foreach(int side in new[]{-1,1}){
            var flank=r*(side*beam*.349f)+up*(h+.31f);
            for(int k=0;k<4;k++)g.Box(flank+f*(k-1.6f)*length*.10f,.045f,.25f,length*.077f,0x334d60);
            var bow=f*length*.44f+up*(h+.54f);
            var stern=-f*length*.37f+up*(h+.54f)+r*(side*beam*.43f);
            var shoulder=f*length*.18f+up*(h+.54f)+r*(side*beam*.45f);
            g.Beam(bow,shoulder,.029f,0xc0c4b5);g.Beam(shoulder,stern,.029f,0xc0c4b5);
            Sidelight(runningLights,shoulder+up*.07f,f,side,.1f);
            for(int k=0;k<4;k++){
                var stanchion=Vector3.Lerp(shoulder,stern,k/3f);
                g.Beam(stanchion-up*.54f,stanchion,.025f,0x829395);
            }
        }
        var heel=up*(h+.7f)+f*(length*.084f);var head=heel+up*(length*1.08f);
        var tack=heel+up*(length*.09f);var clew=tack-f*(length*.43f)+r*.85f+up*.28f;
        g.Beam(heel,head,.095f,0xc1bba8,7);g.Beam(tack,clew,.083f,0x8e9996,7);
        Sail(g,head-up*.15f,tack,clew,length*.08f,true,trim);
        var bowTack=f*(length*.44f)+up*(h+.12f);
        var jibHeel=heel-f*(length*.055f)+up*.65f+r*1.05f;
        Sail(g,head-up*(length*.12f),bowTack,jibHeel,length*.052f,false,trim);
        g.Beam(head,bowTack,.023f,0xb6b5ae);g.Beam(head,-f*length*.43f+up*h,.023f,0xb6b5ae);
        foreach(int side in new[]{-1,1}){
            var spread=heel+up*(length*.51f)+r*side*beam*.31f;
            g.Beam(heel+up*(length*.51f),spread,.043f,0x879393);
            g.Beam(head,spread,.021f,0xaba99e);g.Beam(spread,heel+r*(side*beam*.47f)-up*.7f,.021f,0xaba99e);
        }
        g.Box(head+up*.14f,.14f,.25f,.14f,0xa9ada8);
        runningLights.Add(LightPost(g,-f*length*.482f+up*h,.43f),White,.10f,-f,67.5f);
        var go=SaveGeometry(g,name);
        if(!go.TryGetComponent(out MarinaSailingYacht yacht))yacht=go.AddComponent<MarinaSailingYacht>();
        runningLights.Save(folder,name+" running lights",go.transform);
        yacht.loopCentre=centre;yacht.along=along;yacht.across=across;
        yacht.channel=channel;yacht.period=channel==0?92:116;yacht.initialPhase=channel==0?.98f:4.38f;
        yacht.Pose(0);
    }
    public void Build(){
        Ship("Harbour - Meridian ocean liner",865,948,264,218,true);
        Ship("Harbour - Eastbound container ship",1190,1100,78,235,false);
        Ship("Harbour - Outer anchorage freighter",1518,987,280,190,false,true);
        var boats=new MarinaGeometry();int index=0,moorings=0;
        var platform=river.Bank(streets.At(1034,0).x,false,out _)-Vector3.forward*60;
        foreach(var site in river.Promenade()){
            if(site.inland.z<.4f || streets.Clearance(site.edge)>148 || index++%3!=0)continue;
            var p=site.edge-site.inland*11+up*MarinaRiver.WaterY;
            if(Vector3.Distance(p,platform)<93 || !WetFootprint(p,site.direction,23,9))continue;
            var dock=site.edge-site.inland*5+up*(MarinaRiver.WaterY+.35f);
            boats.Box(dock,3,.62f,18,0x806f5b,site.direction);
            var shore=site.edge+site.inland*.25f+up*.08f;var end=dock+up*.31f;
            var along=site.direction*.8f;
            boats.Quad(shore-along,shore+along,end+along,end-along,0x9c9689);
            boats.Quad(end-along,end+along,shore+along,shore-along,0x9c9689);
            foreach(int s in new[]{-1,1}){
                var bollard=dock+site.direction*s*6;boats.Beam(bollard,bollard+up*1.1f,.13f,0x515665);
                boats.Beam(bollard+up*.7f,p+site.direction*s*4.2f+site.inland*1.3f+up*.85f,.045f,0xb5aa91);
            }
            Launch(boats,p,site.direction,moorings%2==0?12:10,moorings%3==0,moorings%2==0?0x537a85:0xb5634d);moorings++;
        }
        if(moorings==0)throw new System.InvalidOperationException("No sheltered moorings were found");
        var water=root.parent.Find("Marina reservoir and river").GetComponent<MeshRenderer>().sharedMaterial;
        void LightPosition(string key,Vector3 at){water.SetVector(key,new Vector4(at.x,at.y,at.z,1));}
        LightPosition("_LandingLight",PassengerLanding(boats));
        LightPosition("_ChannelLightA",ChannelBeacon(boats,1178,54,false));
        LightPosition("_ChannelLightB",ChannelBeacon(boats,1300,87,true));
        water.SetVector("_InnerBuoyTiming",InnerBuoy);water.SetVector("_OuterBuoyTiming",OuterBuoy);
        QuayHead(boats,1186);QuayHead(boats,1228);QuayHead(boats,1442);QuayHead(boats,1454);
        LightPosition("_WheelLights",streets.At(1514,664)+up*85);
        LightPosition("_BlueDome",streets.At(646,617)+new Vector3(0,5,-18));
        LightPosition("_RoseDome",streets.At(713,603)+new Vector3(0,5,-18));
        RacingYacht("Harbour - Ivory cutter",949,42,14,0,0x315b76,0xb65b46);
        RacingYacht("Harbour - Bluewater sloop",1190,49,17.2f,1,0xced3c7,0x527e99);
        EditorUtility.SetDirty(water);
        SaveGeometry(boats,"Harbour - Moored launches sails and pontoons");
        signals.Save(folder,"Harbour - Ship and quay signal lights",root);
    }
}
}
