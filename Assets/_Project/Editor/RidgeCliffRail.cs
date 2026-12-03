using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Apex.Editor {
public static class RidgeCliffRail {
    const string Folder="Assets/_Project/Tracks/RidgeArt/";
    // Height above the lower lip, setback from the traffic face in metres.
    static readonly Vector2[] Fold={
        new(0,-.071f),new(.029f,-.061f),new(.081f,0),new(.151f,-.070f),
        new(.228f,0),new(.281f,-.060f),new(.310f,-.071f)
    };
    static Material Reflector(){
        const string path=Folder+"Materials/Amber road reflector.mat";
        var material=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!material){material=new Material(Shader.Find("Apex/Ridge Road Reflector"));AssetDatabase.CreateAsset(material,path);}
        return material;
    }

    public static void Bake(Circuit course,RoadsideSettings spec){
        var road=course.transform.Find("Road and kerbs").GetComponent<MeshCollider>().sharedMesh.vertices;
        var zinc=AssetDatabase.LoadAssetAtPath<Material>(Folder+"Materials/Galvanized.mat");
        var backing=AssetDatabase.LoadAssetAtPath<Material>(Folder+"Materials/Pit charcoal.mat");
        var enamel=AssetDatabase.LoadAssetAtPath<Material>(Folder+"Materials/Pit ivory.mat");
        var amber=Reflector();
        var materials=new[]{zinc,backing,enamel,amber};
        for(int side=0;side<2;side++){
            var barrier=course.transform.Find(side==0?"LeftBarrier":"RightBarrier");
            var fence=new RailMesh();
            fence.Build(road,side,spec);
            string name=side==0?"Outer cliff guardrail":"Inner mountain guardrail";
            string path=Folder+name+".asset";
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(!mesh){mesh=new Mesh();AssetDatabase.CreateAsset(mesh,path);}
            fence.Save(mesh,name);
            barrier.GetComponent<MeshFilter>().sharedMesh=mesh;
            barrier.GetComponent<MeshRenderer>().sharedMaterials=materials;
        }
    }

    sealed class RailMesh {
        readonly List<Vector3> vertices=new();
        readonly List<int>[] faces={new(),new(),new(),new()};

        void Quad(int material,Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 outward){
            if(Vector3.Dot(Vector3.Cross(b-a,c-a),outward)<0)(b,d)=(d,b);
            int p=vertices.Count;
            vertices.Add(a);vertices.Add(b);vertices.Add(c);vertices.Add(d);
            faces[material].AddRange(new[]{p,p+1,p+2,p,p+2,p+3});
        }
        void Box(int material,Vector3 centre,Vector3 along,Vector3 across,float halfHeight){
            var up=Vector3.up*halfHeight;
            var a=centre-along-across;var b=centre+along-across;
            var c=centre+along+across;var d=centre-along+across;
            Quad(material,a-up,b-up,b+up,a+up,-across);
            Quad(material,b-up,c-up,c+up,b+up,along);
            Quad(material,c-up,d-up,d+up,c+up,across);
            Quad(material,d-up,a-up,a+up,d+up,-along);
            Quad(material,a+up,b+up,c+up,d+up,Vector3.up);
            Quad(material,d-up,c-up,b-up,a-up,Vector3.down);
        }
        void Beam(Vector3 a,Vector3 b,Vector3 ia,Vector3 ib,float bottom){
            Vector3 At(Vector3 p,Vector3 inside,Vector2 cross)=>p+Vector3.up*(bottom+cross.x)+inside*cross.y;
            for(int i=1;i<Fold.Length;i++){
                var lo=Fold[i-1];var hi=Fold[i];
                var p=At(a,ia,lo);var q=At(a,ia,hi);var r=At(b,ib,hi);var s=At(b,ib,lo);
                Quad(0,p,q,r,s,ia+ib);
                Quad(0,p-ia*.008f,q-ia*.008f,r-ib*.008f,s-ib*.008f,-ia-ib);
            }
            foreach(int index in new[]{0,Fold.Length-1}){
                var p=At(a,ia,Fold[index]);var q=At(b,ib,Fold[index]);
                Quad(0,p,q,q-ib*.008f,p-ia*.008f,index==0?Vector3.down:Vector3.up);
            }
        }
        void Fixings(Vector3 p,Vector3 tangent,Vector3 inside,float height,int post){
            // Channel posts and stand-off blocks hold both beams ahead of the supports.
            var back=p-inside*.26f;
            Box(0,back+Vector3.up*(height*.46f),tangent*.073f,inside*.057f,height*.46f);
            foreach(float level in new[]{height-.72f,height-.16f}){
                Box(1,p-inside*.15f+Vector3.up*level,tangent*.079f,inside*.103f,.074f);
                if(post%2==0){
                    // The pressed splice plate follows the central hollow of the W.
                    Box(0,p-inside*.045f+Vector3.up*level,tangent*.19f,inside*.019f,.040f);
                    for(int end=-1;end<=1;end+=2)
                        Box(1,p-inside*.018f+tangent*(end*.115f)+Vector3.up*level,tangent*.020f,inside*.009f,.018f);
                }
            }
            if(post%4!=0)return;
            // Delineator turns into approaching traffic. A face parallel to the rail
            // almost disappears until the driver is beside it.
            Vector3 face=(inside*.70f-tangent*.72f).normalized;
            Vector3 width=Vector3.Cross(Vector3.up,face).normalized;
            var centre=p-inside*.060f+Vector3.up*(height-.44f);
            Box(2,centre,width*.066f,face*.027f,.125f);
            Box(3,centre+face*.032f,width*.044f,face*.005f,.057f);
        }
        public void Build(Vector3[] road,int side,RoadsideSettings spec){
            int n=road.Length/8;
            var basePoints=new Vector3[n];var inward=new Vector3[n];
            int rear=side==0?1:6,edge=side==0?2:5;
            for(int i=0;i<n;i++){
                var back=road[8*i+rear];
                inward[i]=Vector3.ProjectOnPlane(road[8*i+edge]-back,Vector3.up).normalized;
                basePoints[i]=back+inward[i]*spec.barrierWidth;
            }
            // Equal spacing on the entire closed loop also avoids a doubled post at the finish.
            float total=0;
            for(int i=0;i<n;i++)total+=Vector3.Distance(basePoints[i],basePoints[(i+1)%n]);
            float spacing=total/Mathf.Max(1,Mathf.RoundToInt(total/3.15f));
            float along=0,postStation=.5f*spacing;int post=0;
            for(int i=0;i<n;i++){
                int j=(i+1)%n;
                var a=basePoints[i];var b=basePoints[j];var ia=inward[i];var ib=inward[j];
                Beam(a,b,ia,ib,spec.barrierHeight-.88f);
                Beam(a,b,ia,ib,spec.barrierHeight-.31f);
                float length=Vector3.Distance(a,b);
                var tangent=Vector3.ProjectOnPlane(b-a,Vector3.up).normalized;
                while(postStation<along+length){
                    float t=(postStation-along)/length;
                    Fixings(Vector3.Lerp(a,b,t),tangent,Vector3.Slerp(ia,ib,t),spec.barrierHeight,post++);
                    postStation+=spacing;
                }
                along+=length;
            }
        }
        public void Save(Mesh mesh,string name){
            mesh.Clear();mesh.name=name;mesh.indexFormat=vertices.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16;
            mesh.SetVertices(vertices);mesh.subMeshCount=faces.Length;
            for(int i=0;i<faces.Length;i++)mesh.SetTriangles(faces[i],i);
            mesh.RecalculateNormals();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
        }
    }
}
}
