using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Apex.Editor {
// One quad per lens. Its centre and horizontal sector are local to the parent,
// so the same mesh data works on a moving boat and on a fixed quay or rooftop.
internal sealed class MarinaSignalLights {
    readonly List<Vector3> positions=new(),axes=new();
    readonly List<Vector4> shapes=new();
    readonly List<Vector4> timing=new();
    readonly List<Color32> colours=new();
    readonly List<int> triangles=new();
    static readonly Vector2[] Corners={new(-1,-1),new(-1,1),new(1,1),new(1,-1)};

    internal void Add(Vector3 centre,Color32 ink,float radius,Vector3 axis=default,float halfArc=180f,
                      float period=0f,float phase=0f,float duration=.55f,float prominence=1f){
        int first=positions.Count;
        axis.y=0;
        bool sector=halfArc<180f && axis.sqrMagnitude>.0001f;
        float cutoff=sector?Mathf.Cos(halfArc*Mathf.Deg2Rad):-2f;
        var direction=sector?axis.normalized:Vector3.forward;
        foreach(var corner in Corners){
            positions.Add(centre);axes.Add(direction);colours.Add(ink);
            shapes.Add(new Vector4(corner.x,corner.y,radius,cutoff));
            timing.Add(new Vector4(period,phase,duration,prominence));
        }
        triangles.Add(first);triangles.Add(first+1);triangles.Add(first+2);
        triangles.Add(first);triangles.Add(first+2);triangles.Add(first+3);
    }

    internal void Save(string folder,string name,Transform parent){
        if(positions.Count==0)return;
        string path=folder+"/"+name+".asset";
        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool fresh=!mesh;
        if(fresh)mesh=new Mesh{name=name};else mesh.Clear(false);
        mesh.SetVertices(positions);mesh.SetNormals(axes);mesh.SetColors(colours);
        mesh.SetUVs(0,shapes);mesh.SetUVs(1,timing);mesh.SetTriangles(triangles,0);
        mesh.RecalculateBounds();
        var bounds=mesh.bounds;bounds.Expand(16f);mesh.bounds=bounds;
        if(fresh)AssetDatabase.CreateAsset(mesh,path);else EditorUtility.SetDirty(mesh);
        var child=parent.Find(name);
        if(!child){child=new GameObject(name).transform;child.SetParent(parent,false);}
        if(!child.TryGetComponent(out MeshFilter filter))filter=child.gameObject.AddComponent<MeshFilter>();
        if(!child.TryGetComponent(out MeshRenderer renderer))renderer=child.gameObject.AddComponent<MeshRenderer>();
        filter.sharedMesh=mesh;
        renderer.sharedMaterial=MarinaBayBuilder.MaterialAt("Marina signal lenses","Apex/Marina Signal Lights");
        renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
        renderer.lightProbeUsage=LightProbeUsage.Off;renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
    }
}
}
