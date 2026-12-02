using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEditor;
using UnityEngine;
using Face=Apex.MarinaPatrolAirspace.OpticalFace;
using Node=Apex.MarinaPatrolAirspace.OpticalNode;

namespace Apex.Editor {
// The flight map includes masts, tree crowns and the full height under each
// roof for aircraft safety. Searchlights can pass underneath and between them.
internal static class MarinaPatrolOcclusionBake {
    const int LeafSize=8;
    sealed class ByCentre:IComparer<Face> {
        readonly int axis;
        public ByCentre(int axis){this.axis=axis;}
        float Centre(Face f)=>f.a[axis]+(f.ab[axis]+f.ac[axis])/3;
        public int Compare(Face a,Face b)=>Centre(a).CompareTo(Centre(b));
    }
    static readonly IComparer<Face>[] order={new ByCentre(0),new ByCentre(1),new ByCentre(2)};

    internal static void Store(Circuit course,MarinaPatrolAirspace air) {
        var faces=new List<Face>();
        var vertices=new List<Vector3>();var indices=new List<int>();
        float cell=MarinaPatrolAirspace.Cell;
        var min=new Vector2(air.minX,air.minZ)*cell;
        var max=min+new Vector2(air.columns,air.skyline.Length/air.columns)*cell;
        foreach(var filter in course.GetComponentsInChildren<MeshFilter>()){
            var mesh=filter.sharedMesh;var renderer=filter.GetComponent<MeshRenderer>();
            if(!mesh || !renderer || !renderer.enabled || filter.GetComponentInParent<MarinaBroadcastDrone>() ||
               filter.GetComponentInParent<MarinaHarbourVessel>() || filter.GetComponentInParent<MarinaObservationWheel>())continue;
            mesh.GetVertices(vertices);
            var transform=course.transform.worldToLocalMatrix*filter.transform.localToWorldMatrix;
            for(int i=0;i<vertices.Count;i++)vertices[i]=transform.MultiplyPoint3x4(vertices[i]);
            var materials=renderer.sharedMaterials;
            for(int sub=0;sub<mesh.subMeshCount;sub++){
                var material=materials.Length==0?null:materials[Mathf.Min(sub,materials.Length-1)];
                if(!material || material.renderQueue>=3000 || mesh.GetTopology(sub)!=MeshTopology.Triangles)continue;
                mesh.GetTriangles(indices,sub);
                for(int i=0;i<indices.Count;i+=3){
                    var a=vertices[indices[i]];var b=vertices[indices[i+1]];var c=vertices[indices[i+2]];
                    var hi=Vector3.Max(a,Vector3.Max(b,c));var lo=Vector3.Min(a,Vector3.Min(b,c));
                    if(hi.y<2 || hi.x<min.x || hi.z<min.y || lo.x>max.x || lo.z>max.y)continue;
                    var ab=b-a;var ac=c-a;
                    float longest=Mathf.Max(ab.sqrMagnitude,Mathf.Max(ac.sqrMagnitude,(b-c).sqrMagnitude));
                    // A narrow pole or lamp head cannot eclipse the whole projected
                    // pool. Visible foreground geometry is still clipped by scene depth.
                    if(longest<.01f || Vector3.Cross(ab,ac).sqrMagnitude<.65f*.65f*longest)continue;
                    faces.Add(new Face{a=a,ab=ab,ac=ac});
                }
            }
        }
        if(faces.Count==0)throw new InvalidOperationException("No static optical receivers in Marina.");
        var triangles=faces.ToArray();var nodes=new List<Node>();
        Build(nodes,triangles,0,triangles.Length);
        air.opticalFaces=MemoryMarshal.AsBytes(triangles.AsSpan()).ToArray();
        air.opticalNodes=MemoryMarshal.AsBytes(nodes.ToArray().AsSpan()).ToArray();
        EditorUtility.SetDirty(air);
        Debug.Log($"Marina patrol optics baked {triangles.Length} faces, {nodes.Count} nodes, {air.opticalNodes.Length+air.opticalFaces.Length} bytes.");
    }

    static void Build(List<Node> nodes,Face[] faces,int first,int count) {
        int index=nodes.Count;nodes.Add(default);
        var lo=faces[first].a;var hi=lo;
        var centres=new Bounds(lo+(faces[first].ab+faces[first].ac)/3,Vector3.zero);
        for(int i=first;i<first+count;i++){
            var f=faces[i];var b=f.a+f.ab;var c=f.a+f.ac;
            lo=Vector3.Min(lo,Vector3.Min(f.a,Vector3.Min(b,c)));
            hi=Vector3.Max(hi,Vector3.Max(f.a,Vector3.Max(b,c)));
            centres.Encapsulate(f.a+(f.ab+f.ac)/3);
        }
        if(count>LeafSize){
            var size=centres.size;
            int axis=size.x>=size.y && size.x>=size.z?0:size.y>=size.z?1:2;
            Array.Sort(faces,first,count,order[axis]);
            int left=count/2;Build(nodes,faces,first,left);Build(nodes,faces,first+left,count-left);
        }
        nodes[index]=new Node{min=lo-Vector3.one*.001f,max=hi+Vector3.one*.001f,after=nodes.Count,
            first=first,count=count<=LeafSize?count:0};
    }
}
}
