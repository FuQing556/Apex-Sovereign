using System.Collections.Generic;
using UnityEngine;
using static Apex.Editor.MarinaCityForms;

namespace Apex.Editor {
// Author the street-facing plots while the district planner still knows their
// frontage, depth, land use and occupied footprint. No placement at runtime.
internal sealed class MarinaNightFrontage {
    sealed class Block {
        public readonly MarinaGeometry structure=new(), shop=new(), blades=new(), posters=new(), glass=new();
    }
    readonly Dictionary<Vector2Int,Block> blocks=new();
    public readonly List<Vector4> emitters=new();
    static readonly Vector3 up=Vector3.up;
    static readonly int[] ceramic={0x73716e,0x4e686e,0x696466,0x73747a};
    static readonly int[] frame={0x383f51,0x434453,0x304654};
    static readonly int[] lamp={0x68e7ff,0xff559a,0xffca80};
    static readonly int[] cladding={0x4b5873,0x735864,0x486968,0x635c73,0x776658};
    static readonly int[] diffuser={0x638bfa,0xd675c5,0x38cdbc,0xa17ae9,0xee955e};
    readonly List<(Vector3 position,int art)> highStreetBlades=new();
    readonly int[] highStreetCounts=new int[3];
    readonly List<Plot> plots=new();
    int fasciaOnly;
    sealed class Plot {
        public Vector3 p,forward;
        public float width,depth,height,walk;
        public Use use;
        public int seed,station,side;
        public MarinaStreetVenues.Kind venue;
    }
    public void Add(Use use,Vector3 p,Vector3 f,float w,float d,float h,int seed,int station,int side,float walk){
        plots.Add(new Plot{use=use,p=p,forward=f,width=w,depth=d,height=h,seed=seed,station=station,side=side,walk=walk});
    }
    void ChooseVenues(){
        // Use actual approved plots. A market roof needs a wide lease; a
        // theatre entrance can fit into a narrow corner without crossing the kerb.
        foreach(var target in MarinaStreetVenues.StreetAddresses){
            Plot winner=null;
            float best=float.MaxValue;
            foreach(var site in plots){
                int delta=Mathf.Abs(site.station-target.station);
                if(delta>25 || site.venue!=MarinaStreetVenues.Kind.Standard || site.width<target.minWidth)continue;
                if(plots.Exists(q=>q.venue!=MarinaStreetVenues.Kind.Standard && (q.p-site.p).sqrMagnitude<39*39))continue;
                float cost=delta+(site.side==target.side?0:10)+(site.walk>0?0:10);
                if(cost>=best)continue;
                best=cost;winner=site;
            }
            if(winner!=null){
                winner.venue=target.kind;
                Debug.Log($"Marina street venue {target.kind} at {winner.station} side {winner.side}, {winner.width:F1} m frontage.");
            }
        }
    }

    int StreetSign(Vector3 position,Use use,float plotWidth,int seed){
        if(plotWidth<17 || (use==Use.Court && seed%3!=0))return -1;
        int unavailable=0;
        foreach(var other in highStreetBlades){
            float gap=(position-other.position).sqrMagnitude;
            if(gap<34*34)return -1;
            if(gap<115*115)unavailable|=1<<other.art;
        }
        // Atlas columns are a night market, a seafood restaurant and a motor shop.
        int first=use==Use.Hotel?1:use==Use.Hall || use==Use.Depot?2:seed%3;
        for(int n=0;n<3;n++){
            int art=(first+n)%3;
            if((unavailable&(1<<art))!=0 || (art==2 && (use==Use.Hotel || use==Use.Court)))continue;
            highStreetBlades.Add((position,art));highStreetCounts[art]++;return art;
        }
        return -1;
    }

    static void Face(MarinaGeometry mesh,Vector3 centre,Vector3 right,float w,float h,Rect uv) {
        var x=right*(w*.5f);var y=up*(h*.5f);
        mesh.Quad(centre-x-y,centre-x+y,centre+x+y,centre+x-y,0xffffff,uv);
    }
    void Source(Vector3 p,int family) => emitters.Add(new Vector4(p.x,p.y,p.z,family+3));

    void Draw(Plot plot) {
        var use=plot.use;var p=plot.p;var f=plot.forward;
        float plotWidth=plot.width,plotDepth=plot.depth,height=plot.height,footway=plot.walk;
        int seed=plot.seed;
        bool nearHighStreet=plot.station>=MarinaCityDistricts.FirstStreet && plot.station<=MarinaCityDistricts.LastStreet;
        bool venue=plot.venue!=MarinaStreetVenues.Kind.Standard;
        var key=new Vector2Int(Mathf.FloorToInt(p.x/280),Mathf.FloorToInt(p.z/280));
        if(!blocks.TryGetValue(key,out var b)){b=new Block();blocks.Add(key,b);}
        var g=b.structure;var r=Vector3.Cross(up,f);
        float w=plotWidth-1.6f,d=plotDepth-1.4f;
        float floor=4.35f,arcade=2.05f;
        var front=p-f*(d*.5f);var shop=front+f*arcade;
        int tint=ceramic[seed%ceramic.Length],metal=frame[seed%frame.Length],hue=seed%3;
        int band=(plot.station/82+(plot.side>0?2:0))%cladding.Length;
        if(seed%3==0)tint=cladding[band];
        var blade=front+r*(w*.37f)+up*7.1f-f*.18f;
        int artwork=venue?-1:nearHighStreet?StreetSign(blade,use,plotWidth,seed):hue;
        if(nearHighStreet && artwork<0)fasciaOnly++;
        int floors=Mathf.Clamp(Mathf.FloorToInt((height-floor)/3.15f),2,11);
        float wing=Mathf.Max(7,w*(use==Use.Hotel?.71f:.85f));
        g.Box(p+up*.10f,plotWidth,.24f,plotDepth,0x747c80,f);
        if(footway>0){
            var step=p-f*((plotDepth+footway)*.5f);
            g.Box(step+up*.07f,plotWidth,.18f,footway,0x918f84,f);
            var kerb=step-f*(footway*.5f-.09f);
            g.Box(kerb+up*.132f,plotWidth,.085f,.18f,0xb5b1a5,f);
        }
        g.Box(p+f*(arcade*.5f)+up*floor*.5f,w,floor,d-arcade,metal,f);
        // Continuous covered five-foot way, a recessed storefront and an open corner return.
        g.Box(front+f*1.1f+up*4.6f,w+.46f,.52f,2.76f,tint,f);
        int localHue=plot.side<0?((plot.station/72)%2):1-((plot.station/72)%2);
        int soffit=venue?lamp[localHue]:artwork>=0?lamp[nearHighStreet?localHue:hue]:seed%4==0?0xfff5da:0x64747a;
        float lightLength=artwork<0?w*.34f:w*.68f;
        g.Box(front+f*.15f+up*4.28f,lightLength,.065f,.15f,soffit,f);
        int bays=Mathf.Clamp(Mathf.RoundToInt(w/5.5f),3,7);
        float bay=w/bays;
        for(int j=0;j<bays;j++) {
            var centre=shop+r*((j+.5f)*bay-w*.5f);
            float u=((seed+j)%4)*.25f;
            Face(b.shop,centre-f*.039f+up*2.15f,r,bay-.28f,3.94f,new Rect(u+.002f,.014f,.246f,.969f));
            var column=front+r*(j*bay-w*.5f+.18f)+f*.29f;
            g.Box(column+up*2.16f,.36f,4.30f,.43f,tint,f);
            g.Box(column+up*.35f,.53f,.70f,.58f,0x55565f,f);
            g.Box(centre-f*.10f+up*2.05f+r*(bay*.5f-.12f),.22f,4.12f,.32f,metal,f);
            if(j%2==0)g.Box(centre-f*1.13f+up*4.26f,bay*.50f,.07f,.29f,0xfff9ec,f);
        }
        g.Box(front+r*(w*.5f-.17f)+f*.3f+up*2.16f,.34f,4.30f,.42f,tint,f);
        for(int s=-1;s<=1;s+=2) {
            var inside=r*(-s);
            var end=shop+r*s*(w*.5f+.02f)+f*2.38f;
            Face(b.shop,end+up*2.15f,f*s,4.72f,3.94f,new Rect(((seed+1)%4)*.25f+.002f,.014f,.246f,.969f));
            g.Box(end+inside*.72f+up*4.55f,1.72f,.44f,5.1f,tint,f);
        }
        var upper=p+up*4.86f+f*.45f;
        float floorH=3.15f,lowerH=Mathf.Min(floors,3)*floorH;
        if(venue){
            var entrance=MarinaStreetVenues.Draw(plot.venue,g,b.glass,upper,f,w,d,floors,seed,out int family);
            Source(entrance,family);
            return;
        }
        Shell(b.glass,upper,f,w-.72f,d-1.28f,lowerH,tint,0x45505b,2);
        for(int j=1;j<=Mathf.Min(floors,3);j++){
            var line=upper+up*(j*floorH);
            g.Box(line,w+.05f,.24f,d-.75f,tint,f);
            var sill=line-f*(d*.5f-.45f)-up*.52f;
            g.Box(sill,w-.74f,.74f,.55f,metal,f);
            // An illuminated glass apron, split into real panels and opaque
            // joints, wraps one occupied cafe or lounge floor over the arcade.
            if(j==1+seed%Mathf.Min(floors,3) && seed%3==0){
                int first=bays>3 && seed%2==0?1:0;
                int end=bays>4?bays-1:bays;
                for(int lease=first;lease<end;lease++){
                    var pane=sill+r*((lease+.5f)*bay-w*.5f)-f*.31f;
                    g.Box(pane,bay-.24f,.56f,.075f,diffuser[band],f);
                }
                int corner=first==0?-1:1;
                var edge=sill+r*(corner*(w*.5f-.12f))+f*1.46f;
                g.Box(edge,.11f,.56f,2.87f,diffuser[band],f);
            }
            for(int m=0;m<bays;m++){
                var bayCentre=sill+r*((m+.5f)*bay-w*.5f);
                g.Box(bayCentre,.14f,2.54f,.56f,metal,f);
                if((m+seed+j)%4!=0)continue;
                var ac=bayCentre-r*.83f+f*.02f+up*.63f;
                g.Box(ac,1.24f,.68f,.81f,0x89969b,f);
                for(int l=-1;l<2;l++)g.Box(ac-f*.415f+up*l*.15f,.93f,.06f,.04f,0x45505a,f);
            }
        }
        var roof=upper+up*lowerH;
        if(floors>3) {
            int rest=floors-3;float depth=d*.68f;
            var tower=roof+f*(d*.075f);
            Shell(b.glass,tower,f,wing,depth,rest*floorH,0x4f6674,0x76868b,1);
            for(int j=1;j<=rest;j++)
                g.Box(tower+up*(j*floorH),wing+.4f,.22f,depth+.4f,metal,f);
            for(int s=-1;s<=1;s+=2) {
                var fin=tower+r*(s*wing*.5f)-f*(depth*.5f);
                g.Box(fin+up*rest*floorH*.5f,.28f,rest*floorH,.52f,tint,f);
                if(seed%4==0)g.Box(fin-f*.29f+up*rest*floorH*.5f,.10f,rest*floorH,.06f,lamp[hue],f);
            }
            roof=tower+up*rest*floorH;
        }
        g.Box(roof+up*.85f,wing*.32f,1.65f,d*.40f,0x435059,f);
        g.Box(roof+up*1.05f+r*(wing*.25f),1.8f,2.04f,d*.30f,0x707879,f);
        // Blade projects out of the wall, facing approaching traffic along the street.
        if(artwork>=0){
            float h=5.85f+(seed%3)*.61f;
            g.Box(blade-f*.64f,.34f,h,1.62f,metal,f);
            for(int s=-1;s<=1;s+=2)
                Face(b.blades,blade-f*.64f+r*(s*.181f),f*s,1.58f,h-.1f,new Rect((artwork+.012f)/3,0,.325f,1));
            int family=artwork==0?2:artwork==1?0:1;
            g.Box(blade-f*1.49f,.34f,h,.08f,lamp[nearHighStreet?family:hue],f);
            Source(blade-f*1.51f,family);
        }
        if(seed%5==0 && w>19 && (!nearHighStreet || artwork>=0)) {
            var board=front+up*(lowerH+2.5f)-f*.32f;
            var aim=(f+r*(seed%2==0?.75f:-.75f)).normalized;
            g.Box(board,w*.58f,3.8f,.30f,metal,aim);
            Face(b.posters,board-aim*.17f,Vector3.Cross(up,aim),w*.58f-.19f,3.64f,new Rect(0,0,1,1));
            Source(board-aim*.26f,2);
        }
    }

    public void Save(string folder,Transform parent,Material city,Material district,Material shop,Material blade,Material poster) {
        ChooseVenues();
        foreach(var plot in plots)Draw(plot);
        Debug.Log($"Marina high street signs: {highStreetCounts[0]} night market, {highStreetCounts[1]} seafood, {highStreetCounts[2]} motor shop, {fasciaOnly} with soffit lighting only.");
        foreach(var pair in blocks) {
            string name="Night street "+pair.Key.x+" "+pair.Key.y+" ";
            var b=pair.Value;
            var structure=b.structure.Save(folder,name+"arcades and cornices",parent,city);
            var glass=b.glass.Save(folder,name+"upper facades",parent,district);
            structure.GetComponent<MeshRenderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.On;
            glass.GetComponent<MeshRenderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.On;
            var shopfront=b.shop.Save(folder,name+"shop windows",parent,shop);
            MarinaArcadeOcclusion.Bake(structure.GetComponent<MeshFilter>().sharedMesh,
                glass.GetComponent<MeshFilter>().sharedMesh,shopfront.GetComponent<MeshFilter>().sharedMesh);
            b.blades.Save(folder,name+"projecting signs",parent,blade);
            b.posters.Save(folder,name+"rooftop signs",parent,poster);
        }
    }
}
}
