using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Apex.Editor {
internal static class MarinaMediaFacades {
    // These are viewing positions, not billboard positions. Each screen has to fit
    // a real vertical wall with a clear view from this part of the racing line.
    static readonly int[] approaches={40,143,252,343,422,485,561,664,754,848,946,1058,1188,1280,1380,1516};
    static readonly int[] gallery={3,0,1,2,3,1,0,2,1,0,3,2,0,3,1,2};
    struct Wall {
        public Vector3 middle,right,normal;
        public float width,height;
        public Rect image;
        public bool Obscures(Vector3 eye,Vector3 ray,float distance){
            float denom=Vector3.Dot(ray,normal);
            if(Mathf.Abs(denom)<.03f)return false;
            float t=Vector3.Dot(middle-eye,normal)/denom;
            if(t<1 || t>distance-1.5f)return false;
            var offset=eye+ray*t-middle;
            return Mathf.Abs(offset.y)<height*.5f && Mathf.Abs(Vector3.Dot(offset,right))<width*.5f;
        }
    }
    static List<Wall> Collect(Circuit course,Material facade){
        var walls=new List<Wall>();
        foreach(var r in course.GetComponentsInChildren<MeshRenderer>()){
            if(r.sharedMaterial!=facade || !r.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh)continue;
            var vs=filter.sharedMesh.vertices;
            for(int i=0;i+3<vs.Length;i+=4){
                var a=filter.transform.TransformPoint(vs[i]);var b=filter.transform.TransformPoint(vs[i+1]);
                var c=filter.transform.TransformPoint(vs[i+2]);var d=filter.transform.TransformPoint(vs[i+3]);
                float h=b.y-a.y,w=Vector3.Distance(d,a);
                if(h<4 || w<5 || Mathf.Abs(d.y-a.y)>.15f || (b-a-Vector3.up*h).sqrMagnitude>.10f)continue;
                var right=(d-a)/w;var n=Vector3.Cross(Vector3.up,right);
                walls.Add(new Wall{middle=(a+c)*.5f,right=right,normal=n,width=w,height=h});
            }
        }
        return walls;
    }
    // Keep the original square artwork in proportion on both tall towers and wide LED gantries.
    static Rect Artwork(int art,float aspect){
        float w=.485f*Mathf.Min(1,aspect),h=.485f*Mathf.Min(1,1/aspect);
        var centre=new Vector2((art%2+.5f)*.50f,(1-art/2+.5f)*.50f);
        return new Rect(centre-new Vector2(w,h)*.5f,new Vector2(w,h));
    }
    internal static void Broadcast(Mesh mesh){
        var vs=mesh.vertices;var uv=mesh.uv;
        for(int i=0;i+3<vs.Length;i+=4){
            var crop=Artwork((i/4+1)%4,Vector3.Distance(vs[i],vs[i+3])/Vector3.Distance(vs[i],vs[i+1]));
            uv[i]=crop.min;uv[i+1]=new Vector2(crop.xMin,crop.yMax);
            uv[i+2]=crop.max;uv[i+3]=new Vector2(crop.xMax,crop.yMin);
        }
        mesh.uv=uv;EditorUtility.SetDirty(mesh);
    }
    static void BakeReflections(Circuit course,List<Wall> buildings,List<Wall> screens,Material road,Material art){
        var route=course.mapCenterline;
        int cells=Mathf.CeilToInt(MarinaStreets.LapMetres/12);
        var slots=new int[cells,2];
        for(int cell=0;cell<cells;cell++){
            slots[cell,0]=slots[cell,1]=-1;
            var p=route[Mathf.FloorToInt((cell+.5f)*route.Length/cells)]+Vector3.up*.12f;
            float best=0,second=0;
            for(int j=0;j<screens.Count;j++){
                var screen=screens[j];var v=screen.middle-p;float d=v.magnitude;
                if(d>250)continue;
                var dir=v/d;float facing=-Vector3.Dot(screen.normal,dir);
                if(facing<.12f || buildings.Exists(w=>w.Obscures(p,dir,d)))continue;
                float score=screen.width*screen.height*facing/(100+d*d);
                if(score>best){second=best;slots[cell,1]=slots[cell,0];best=score;slots[cell,0]=j;}
                else if(score>second){second=score;slots[cell,1]=j;}
            }
        }
        var pixels=new Color[cells*6];
        for(int cell=0;cell<cells;cell++)for(int k=0;k<2;k++){
            int id=slots[cell,k];if(id<0)continue;
            var s=screens[id];int index=cell+cells*k*3;
            float fade=1;
            for(int offset=-3;offset<=3;offset++){
                int other=(cells+cell+offset)%cells;
                if(slots[other,0]!=id && slots[other,1]!=id)fade=Mathf.Min(fade,(Mathf.Abs(offset)-.5f)/3);
            }
            pixels[index]=new Color(s.middle.x,s.middle.y,s.middle.z,s.width);
            pixels[index+cells]=new Color(s.right.x,fade,s.right.z,s.height);
            pixels[index+2*cells]=new Color(s.image.x,s.image.y,s.image.width,s.image.height);
        }
        var table=MarinaNightLightingBake.AssetTexture("Media facade road reflection lookup",cells,6,TextureFormat.RGBAFloat,pixels,FilterMode.Point);
        road.SetTexture("_MediaSources",table);road.SetTexture("_Artwork",art.GetTexture("_Artwork"));EditorUtility.SetDirty(road);
    }
    internal static void Install(Circuit course,Transform district,string folder,Material facade,Material hardware,Material art,Material road,List<Vector4> emitters){
        var walls=Collect(course,facade);var used=new List<Vector3>();
        var luminous=new List<Wall>();
        var skins=new MarinaGeometry();var trim=new MarinaGeometry();
        for(int j=0;j<approaches.Length;j++){
            int station=approaches[j];
            var eye=course.mapCenterline[station]+Vector3.up*2;
            var forward=MarinaStreets.Forward(course.mapCenterline,station);
            var candidates=new List<(float score,Wall wall)>();
            foreach(var wall in walls){
                if(wall.width<12 || wall.height<9 || wall.middle.y<7 || used.Exists(p=>(p-wall.middle).sqrMagnitude<75*75))continue;
                var delta=wall.middle-eye;float d=delta.magnitude;
                if(d<24 || d>330 || delta.y/d>.45f)continue;
                var ray=delta/d;float front=Vector3.Dot(forward,ray),facing=-Vector3.Dot(wall.normal,ray);
                if(front<.69f || facing<.37f)continue;
                float area=Mathf.Min(wall.width,43)*Mathf.Min(wall.height,40);
                candidates.Add((front*front*facing*area/(500+d*d),wall));
            }
            candidates.Sort((a,b)=>b.score.CompareTo(a.score));
            foreach(var candidate in candidates){
                var w=candidate.wall;var delta=w.middle-eye;
                var direction=delta.normalized;float distance=delta.magnitude;
                if(walls.Exists(other=>other.Obscures(eye,direction,distance)))continue;
                var face=w.middle+w.normal*.84f;
                float width=Mathf.Min(w.width*.83f,46),height=Mathf.Min(w.height*.76f,Mathf.Min(42,width*1.48f));
                var horizontal=w.right*width*.5f;var vertical=Vector3.up*height*.5f;
                int design=gallery[j];
                trim.Box(face-w.normal*.45f,width+.48f,height+.50f,.84f,0x302b43,w.normal);
                skins.Quad(face-horizontal-vertical,face-horizontal+vertical,face+horizontal+vertical,face+horizontal-vertical,0xffffff,Artwork(design,width/height));
                // Horizontal service joints help the image read as a facade at close range.
                for(float y=2.95f;y<height-.7f;y+=2.95f)
                    trim.Box(face-vertical+Vector3.up*y+w.normal*.035f,width,.062f,.072f,0x282536,w.normal);
                var lower=face-vertical;int family=design==0?6:design==1?4:design==2?5:8;
                emitters.Add(new Vector4(lower.x,lower.y,lower.z,family));used.Add(w.middle);
                luminous.Add(new Wall{middle=face,right=w.right,normal=w.normal,width=width,height=height,image=Artwork(design,width/height)});
                break;
            }
        }
        skins.Save(folder,"Waterfront festival media on building facades",district,art);
        trim.Save(folder,"Media facade cabinets and panel joints",district,hardware);
        BakeReflections(course,walls,luminous,road,art);
        Debug.Log($"Marina media festival: {used.Count} building-mounted installations from {walls.Count} actual facade panels.");
    }
}
}
