using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Apex.Editor {
// Each ribbon follows a physical tube. A whole wheel or both shells share one
// transparent draw. The colour field takes its low fixtures from the same build.
internal sealed class MarinaLandmarkLighting {
    const string WheelLights="Flyer illuminated trusses";
    const string ShellLights="Esplanade illuminated ribs";
    const string BridgeLights="Anderson festival lighting";
    internal static readonly Color Blue=new Color32(52,192,255,255),Pink=new Color32(255,67,157,255);
    readonly List<Vector3> positions=new(),tangents=new();
    internal int VertexCount=>positions.Count;
    readonly List<Vector2> widths=new(),styles=new();
    readonly List<Color32> colors=new();
    readonly List<int> indices=new();
    readonly List<(Vector3 position,bool pink)> uplights=new();

    internal void Run(int segments,Func<float,Vector3> point,Func<float,Color> colour,float radius,float power,bool closed=false){
        int start=positions.Count;
        for(int i=0;i<=segments;i++){
            float t=(float)i/segments,halfStep=.5f/segments;
            Vector3 previous=point(closed?Mathf.Repeat(t-halfStep,1):Mathf.Max(0,t-halfStep));
            Vector3 next=point(closed?Mathf.Repeat(t+halfStep,1):Mathf.Min(1,t+halfStep));
            Vector3 along=(next-previous).normalized,centre=point(t);
            var ink=(Color32)colour(t);
            foreach(int side in new[]{-1,1}){
                positions.Add(centre);tangents.Add(along);colors.Add(ink);
                widths.Add(new Vector2(side,radius));styles.Add(new Vector2(t,power));
            }
            if(i==0)continue;
            int a=start+2*(i-1);
            indices.Add(a);indices.Add(a+2);indices.Add(a+3);
            indices.Add(a);indices.Add(a+3);indices.Add(a+1);
        }
    }
    internal void Strip(Vector3 a,Vector3 b,Color colour,float radius,float power){
        Run(1,t=>Vector3.Lerp(a,b,t),t=>colour,radius,power);
    }
    internal void GroundFixture(Vector3 p,bool pink)=>uplights.Add((p,pink));
    internal Mesh Save(string folder,Transform parent,bool wheel)=>Save(folder,parent,wheel?WheelLights:ShellLights);
    internal void SaveBridge(string folder,Transform parent)=>Save(folder,parent,BridgeLights);
    Mesh Save(string folder,Transform parent,string name){
        string path=folder+"/"+name+".asset";
        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool fresh=!mesh;
        if(fresh)mesh=new Mesh {name=name};else mesh.Clear(false);
        mesh.SetVertices(positions);mesh.SetNormals(tangents);mesh.SetUVs(0,widths);mesh.SetUVs(1,styles);
        mesh.SetColors(colors);mesh.SetTriangles(indices,0);mesh.RecalculateBounds();
        var expanded=mesh.bounds;expanded.Expand(22);mesh.bounds=expanded;
        if(fresh)AssetDatabase.CreateAsset(mesh,path);else EditorUtility.SetDirty(mesh);
        bool wheel=name==WheelLights;
        var node=wheel?parent.Find(name):null;
        if(!node){node=new GameObject(name).transform;node.SetParent(parent,false);}
        if(!node.TryGetComponent(out MeshFilter filter))filter=node.gameObject.AddComponent<MeshFilter>();
        if(!node.TryGetComponent(out MeshRenderer renderer))renderer=node.gameObject.AddComponent<MeshRenderer>();
        filter.sharedMesh=mesh;
        renderer.sharedMaterial=MarinaBayBuilder.MaterialAt(wheel?"Flyer turning light tubing":"Architectural light tubing","Apex/Marina Landmark Tubing");
        if(wheel)renderer.sharedMaterial.EnableKeyword("MARINA_FLYER");
        renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
        renderer.lightProbeUsage=LightProbeUsage.Off;renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
        foreach(var lamp in uplights){
            var anchor=new GameObject(lamp.pink?"Pink uplight":"Blue uplight").transform;
            anchor.SetParent(node,false);anchor.localPosition=lamp.position;
        }
        return mesh;
    }
    internal static void AddGroundSources(Circuit course,List<Vector4> emitters){
        foreach(string name in new[]{WheelLights,ShellLights,BridgeLights}){
            var lights=course.transform.Find(name);
            if(!lights)continue;
            foreach(Transform fixture in lights){
                var p=fixture.position;
                int blue=name==BridgeLights?11:3;
                emitters.Add(new Vector4(p.x,p.y,p.z,blue+(fixture.name=="Pink uplight"?1:0)));
            }
        }
    }
}
}
