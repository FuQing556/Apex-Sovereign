using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Apex {
// Pole shoes bolt to the barrier outside the driveable surface. Only light
// pools near the driving camera need real lights.
public sealed class RidgeCourseLighting : MonoBehaviour {
    readonly List<Light> lamps=new();
    Mesh fittings;
    MeshRenderer housing;
    MaterialPropertyBlock appearance;
    Camera driverCamera;
    float strength=1;
    Vector3 lastView=new(float.MaxValue,0,0);

    public void Install(Circuit circuit,Material metal,Material lens){
        driverCamera=Camera.main;
        var points=new List<Vector3>();
        var faces=new[]{new List<int>(),new List<int>()};
        var assembly=new GameObject("Alpine course lamps");
        assembly.transform.SetParent(transform,false);
        void Box(Vector3 centre,Vector3 x,Vector3 y,Vector3 z,int material){
            void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d){
                int first=points.Count;
                points.Add(assembly.transform.InverseTransformPoint(a));points.Add(assembly.transform.InverseTransformPoint(b));
                points.Add(assembly.transform.InverseTransformPoint(c));points.Add(assembly.transform.InverseTransformPoint(d));
                faces[material].AddRange(new[]{first,first+1,first+2,first,first+2,first+3});
            }
            Face(centre+x-y-z,centre+x+y-z,centre+x+y+z,centre+x-y+z);
            Face(centre-x-y+z,centre-x+y+z,centre-x+y-z,centre-x-y-z);
            Face(centre-x+y-z,centre-x+y+z,centre+x+y+z,centre+x+y-z);
            Face(centre-x-y+z,centre-x-y-z,centre+x-y-z,centre+x-y+z);
            Face(centre+x-y+z,centre+x+y+z,centre-x+y+z,centre-x-y+z);
            Face(centre-x-y-z,centre-x+y-z,centre+x+y-z,centre+x-y-z);
        }
        void Place(int gateIndex,int side,float along,bool start){
            var gate=circuit.gates[gateIndex];
            Vector3 forward=Vector3.ProjectOnPlane(gate.forward,Vector3.up).normalized;
            Vector3 right=Vector3.Cross(Vector3.up,forward);
            var limits=circuit.gateLateralLimits[gateIndex];
            float offset=side<0?limits.x:limits.y;
            Vector3 foot=gate.position+right*(offset+side*.23f)+forward*along;
            Vector3 up=Vector3.up;
            float height=start?6.65f:5.4f;
            Box(foot+up*1.00f,right*.16f,up*.46f,forward*.19f,0);
            Box(foot+up*(height*.5f),right*.074f,up*(height*.5f),forward*.074f,0);
            Vector3 head=foot+up*height-right*(side*1.65f);
            Box((foot+up*height+head)*.5f,right*.89f,up*.07f,forward*.085f,0);
            Box(head,right*.44f,up*.12f,forward*.23f,0);
            Box(head-up*.12f,right*.38f,up*.041f,forward*.20f,1);
            var holder=new GameObject("Gate "+(gateIndex+1)+" road light");
            holder.transform.SetParent(assembly.transform,false);
            holder.transform.position=head-up*.19f;
            Vector3 landing=gate.position+forward*(along+3.8f)+right*(offset*.12f);
            holder.transform.rotation=Quaternion.LookRotation(landing-holder.transform.position);
            var light=holder.AddComponent<Light>();
            light.type=LightType.Spot;
            light.color=start?new Color(1f,.89f,.72f):new Color(1f,.74f,.46f);
            light.range=start?40:34;light.spotAngle=98;light.innerSpotAngle=63;
            light.shadows=LightShadows.None;light.renderMode=LightRenderMode.Auto;
            lamps.Add(light);
        }
        // Pairs around the grid; asymmetric pools mark selected approaching turns.
        var gates=new[]{0,1,5,8,11,14,16,19,22,24,27,29,32};
        var sides=new[]{-1,1,-1,1,1,-1,1,-1,1,1,-1,1,-1};
        for(int i=0;i<gates.Length;i++)Place(gates[i],sides[i],0,i<2);
        Place(0,1,-13,true);
        fittings=new Mesh{name="Cutoff luminaires, brackets and steel uprights"};
        fittings.SetVertices(points);fittings.subMeshCount=faces.Length;
        for(int i=0;i<faces.Length;i++)fittings.SetTriangles(faces[i],i);
        fittings.RecalculateNormals();fittings.RecalculateBounds();fittings.UploadMeshData(true);
        assembly.AddComponent<MeshFilter>().sharedMesh=fittings;
        housing=assembly.AddComponent<MeshRenderer>();
        housing.sharedMaterials=new[]{metal,lens};housing.shadowCastingMode=ShadowCastingMode.Off;
        appearance=new MaterialPropertyBlock();
    }

    public void SetStrength(float value){
        strength=value;
        if(!housing)return;
        appearance.SetColor("_EmissionColor",new Color(2.6f,1.56f,.68f)*value);
        housing.SetPropertyBlock(appearance,1);
        RefreshLights();
    }
    void LateUpdate(){
        if(driverCamera && (driverCamera.transform.position-lastView).sqrMagnitude>9f)RefreshLights();
    }
    void RefreshLights(){
        if(!driverCamera)return;
        lastView=driverCamera.transform.position;
        foreach(var lamp in lamps){
            float distance=Vector3.Distance(lamp.transform.position,lastView);
            float reach=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(75,112,distance));
            lamp.intensity=(lamp.range>35?185f:138f)*reach*strength;
            lamp.enabled=lamp.intensity>.05f;
        }
    }
    void OnDestroy(){if(fittings)Destroy(fittings);}
}
}
