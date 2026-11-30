using UnityEditor;
using UnityEngine;

namespace Apex.Editor {
// Open bridge-style crash rails along two sections of the quay. An uninterrupted
// collider at the original impact face keeps wheel and body contacts stable.
internal static class MarinaQuayRail {
    const string RailName="North quay steel crash rails";
    const string WallName="Marina road and quay barrier faces";
    static readonly Vector3 Up=Vector3.up;
    static readonly Vector2[] Profile={
        new(.22f,-.087f),new(.048f,-.087f),new(.018f,-.052f),
        new(.018f,.052f),new(.048f,.087f),new(.22f,.087f)
    };
    static readonly int[] Finish={0x677676,0x92a6a8,0xa7b7b6,0xc7cfca,0xbac5bf,0x687b7c};
    static float Run(int i,int start,int end)=>Mathf.Clamp01(Mathf.Min(i-start,end-i)*.5f);
    static float Open(int i)=>Mathf.Max(Run(i,1150,1324),Run(i,1338,1468));
    static void Girder(MarinaGeometry rail,Vector3 a,Vector3 b,Vector3 rightA,Vector3 rightB,float height){
        Vector3 Section(Vector3 origin,Vector3 normal,int corner)=>
            origin+normal*Profile[corner].x+Up*(height+Profile[corner].y);
        for(int i=0;i<Profile.Length;i++){
            int j=(i+1)%Profile.Length;
            rail.Quad(Section(a,rightA,i),Section(b,rightB,i),Section(b,rightB,j),Section(a,rightA,j),Finish[i]);
        }
    }
    internal static void Install(Circuit course,Mesh impactMesh,string folder){
        var wall=course.transform.Find("Concrete race barriers").GetComponent<MeshFilter>();
        var xyz=impactMesh.vertices;var uv=impactMesh.uv;
        var centre=course.mapCenterline;
        if(centre.Length!=MarinaStreets.Count || xyz.Length!=centre.Length*24)
            throw new System.InvalidOperationException("North quay railing requires surveyed Marina barrier sections.");
        // Alpha selects the coastal stainless cable weave on the existing full-height
        // screen. Left and right each occupy one independent quad per station.
        var fence=course.transform.Find("Catch fencing").GetComponent<MeshFilter>().sharedMesh;
        var wire=fence.colors32;
        if(wire.Length!=centre.Length*8)
            throw new System.InvalidOperationException("Expected two debris screens per Marina section.");
        for(int i=0;i<centre.Length;i++){
            for(int k=0;k<4;k++){
                bool atEnd=k==1 || k==2;
                wire[i*8+4+k].a=(byte)(255f*Run(i+(atEnd?1:0),1136,1474));
            }
        }
        fence.colors32=wire;EditorUtility.SetDirty(fence);
        var rail=new MarinaGeometry();
        int count=0;
        for(int i=0;i+1<centre.Length;i++){
            if(Open(i)<=0 && Open(i+1)<=0)continue;
            var forward=MarinaStreets.Forward(centre,i);
            var rightA=Vector3.Cross(Up,forward);
            var rightB=Vector3.Cross(Up,MarinaStreets.Forward(centre,i+1));
            // Right inside face is the fourth quad in each pair of wall segments.
            int start=i*24+12;
            var a=xyz[start];var b=xyz[start+1];
            for(int k=start;k<start+12;k++){
                if(xyz[k].y<.9f)continue;
                bool atEnd=(k-start)/4==2?(k%4==0 || k%4==3):(k%4==1 || k%4==2);
                xyz[k].y=Mathf.Lerp(1,.19f,Open(atEnd?i+1:i));
                uv[k].y=xyz[k].y;
            }
            Girder(rail,a,b,rightA,rightB,.455f);
            Girder(rail,a,b,rightA,rightB,.91f);
            // Secondary tension cable and galvanised box-beam posts sit behind the impact face.
            rail.Beam(a+Up*.684f+rightA*.15f,b+Up*.684f+rightB*.15f,.027f,0x93a2a1,5);
            if(i%2==0){
                rail.Box(a+rightA*.30f+Up*.59f,.21f,.82f,.23f,0x728284,forward);
                rail.Box(a+rightA*.30f+Up*.215f,.37f,.055f,.39f,0x424f53,forward);
            }
            if(i%4==0){
                foreach(float h in new[]{.455f,.91f}){
                    rail.Box(a+rightA*.025f+Up*h,.025f,.135f,.53f,0x819797,forward);
                    foreach(float along in new[]{-.16f,.16f})
                        rail.Beam(a+rightA*.015f+Up*h+forward*along,
                            a+Up*h+forward*along,.033f,0xd1d7cb,6);
                }
            }
            count++;
        }
        string path=folder+"/"+WallName+".asset";
        var visible=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(!visible){visible=new Mesh();AssetDatabase.CreateAsset(visible,path);}
        EditorUtility.CopySerialized(impactMesh,visible);
        visible.name=WallName;visible.vertices=xyz;visible.uv=uv;visible.RecalculateBounds();
        EditorUtility.SetDirty(visible);wall.sharedMesh=visible;EditorUtility.SetDirty(wall);
        var old=course.transform.Find(RailName);
        if(old)Object.DestroyImmediate(old.gameObject);
        var material=MarinaBayBuilder.MaterialAt("City night","Apex/Marina Night");
        rail.Save(folder,RailName,course.transform,material);
        Debug.Log($"North quay rails: {count} supported sections, full-height collision and debris fencing retained.");
    }
}
}
