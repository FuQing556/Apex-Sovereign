using System.Collections.Generic;
using UnityEngine;

namespace Apex.Editor {
// Each harbour facility occupies a surveyed landward parcel. The platform, signs,
// loading doors and projecting roof are all included inside the reserved footprint.
internal static class MarinaPortBuildings {
    const int Concrete=0x9b9e94, Cream=0xc2beac, Steel=0x52636b, Copper=0x996c55;
    const int Glass=0x294555, Warm=0xffca80, White=0xfff9ec;
    public static void Build(int kind,Vector3 basePoint,Vector3 inland,float width,float depth,
        string folder,Transform parent,Material surface,List<Vector4> emitters){
        var g=new MarinaGeometry();var right=Vector3.Cross(Vector3.up,inland);
        Vector3 P(float u,float y,float v)=>basePoint+right*(u*width)+Vector3.up*y+inland*(v*depth);
        void Box(float u,float y,float v,float w,float h,float d,int c)=>
            g.Box(P(u,y,v),w,h,d,c,inland);
        void Light(float u,float y,float v,float w){
            Box(u,y,v,w,.10f,.14f,White);
            var q=P(u,y,v);emitters.Add(new Vector4(q.x,q.y,q.z,2));
        }
        void Board(string text,float u,float y,float v,float px){
            // A double-sided blade can be read on approach and in the rearward view.
            var q=P(u,y,v);float length=(text.Length*6+3)*px;
            g.Box(q,length,px*10,.22f,0x254647,right);
            g.Lettering(text,q-right*.125f,right,px,White);
            g.Lettering(text,q+right*.125f,-right,px,White);
            g.Box(q+Vector3.up*px*4.8f,length,.09f,.26f,Warm,right);
        }
        Box(0,.115f,0,width,.29f,depth,Concrete);
        if(kind==0){
            // Open, cantilevered ferry waiting area with a shallow folded canopy.
            Box(0,2.35f,.21f,width*.94f,4.2f,depth*.53f,Cream);
            Box(0,2.35f,-.063f,width*.87f,3.36f,.13f,Glass);
            for(int j=-2;j<=2;j++)Box(j*.17f,2.32f,-.076f,.13f,3.45f,.17f,Steel);
            var front=P(0,4.25f,-.48f);var ridge=P(0,5.08f,-.07f);var rear=P(0,4.48f,.47f);
            var span=right*width*.49f;
            g.Quad(front-span,ridge-span,ridge+span,front+span,0xb6c5bc);
            g.Quad(ridge-span,rear-span,rear+span,ridge+span,0x81968f);
            g.Beam(front-span,front+span,.16f,0x70918c);
            foreach(int s in new[]{-1,0,1}){
                float u=s*.39f;
                g.Beam(P(u,.27f,-.27f),P(u,4.73f,-.22f),.12f,Steel);
                g.Beam(P(u,3.73f,-.23f),P(u,4.25f,-.47f),.095f,Steel);
                Box(u,.66f,-.165f,2.2f,.13f,.55f,Copper);
                Box(u,.41f,-.165f,1.1f,.36f,.35f,Steel);
            }
            Light(.08f,4.17f,-.45f,width*.43f);
            Board("FERRY",-.40f,3.04f,-.28f,.066f);
        }else if(kind==1){
            // Corrugated boat workshop, with two roller doors below its raised northlight.
            Box(0,2.9f,.055f,width*.94f,5.28f,depth*.84f,0x7e8179);
            for(int s=-1;s<=1;s+=2){
                float u=s*.22f;
                Box(u,2.35f,-.375f,width*.365f,4.22f,.20f,Steel);
                for(int j=0;j<10;j++)Box(u,.54f+j*.38f,-.395f,width*.35f,.09f,.13f,0x8c9897);
                Light(u,4.71f,-.419f,width*.18f);
            }
            for(int j=0;j<3;j++){
                float a=-.465f+j*.31f,b=a+.31f;
                var e=P(a,5.55f,-.39f);var peak=P(b,6.78f,-.39f);
                var back=inland*(depth*.86f);
                g.Quad(e,e+back,peak+back,peak,0x566d70);
                g.Quad(peak,peak+back,peak+back-Vector3.up*1.24f,peak-Vector3.up*1.24f,0x9ba9a0);
                g.Triangle(e,peak,peak-Vector3.up*1.23f,Cream,true);
                g.Beam(peak,peak+back,.10f,Steel);
            }
            Box(0,5.29f,-.378f,width*.95f,.28f,.28f,Copper);
        }else{
            // A compact dispatch office. The overhanging glass observation gallery
            // and communications mast give the shore end a recognisable silhouette.
            Box(0,2.10f,.04f,width*.70f,3.68f,depth*.66f,Cream);
            Box(-.15f,1.48f,-.308f,1.22f,2.48f,.17f,Glass);
            Box(0,4.01f,0,width*.90f,.37f,depth*.88f,Concrete);
            Box(0,5.12f,0,width*.835f,2.05f,depth*.80f,Glass);
            for(int j=-2;j<=2;j++)Box(j*.192f,5.12f,-.404f,.14f,2.04f,.16f,Cream);
            Box(0,6.35f,0,width*.91f,.45f,depth*.91f,0x879fa0);
            Light(0,4.13f,-.439f,width*.72f);
            g.Beam(P(.30f,6.54f,.21f),P(.30f,9.65f,.21f),.085f,Steel);
            g.Beam(P(.245f,8.92f,.21f),P(.355f,8.92f,.21f),.075f,Steel);
            Board("PORT",-.31f,2.74f,-.29f,.061f);
        }
        string[] names={"Harbour passenger hall","Harbour boat service shed","Harbour dispatch gallery"};
        var building=g.Save(folder,names[kind],parent,surface);
        building.GetComponent<MeshRenderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.On;
    }
}
}
