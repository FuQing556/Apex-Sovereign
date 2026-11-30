using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Apex.Editor {
internal static class MarinaAtmosphereBake {
    const string ShaderName="Apex/Marina Light Shaft";
    static Material Air(string name,Vector3 scatter,float length,float lens){
        var mat=MarinaBayBuilder.MaterialAt(name,ShaderName);
        mat.SetVector("_Scattering",new Vector4(scatter.x,scatter.y,scatter.z,0));
        mat.SetFloat("_Length",length);mat.SetFloat("_Lens",lens);mat.enableInstancing=true;
        EditorUtility.SetDirty(mat);
        return mat;
    }
    static void Column(Transform parent,Mesh cube,Vector3 origin,Vector3 axis,float length,float endRadius,Material mat){
        axis.Normalize();
        var go=new GameObject(mat.name);
        go.transform.SetParent(parent,false);
        go.transform.SetPositionAndRotation(origin+axis*(length*.5f),Quaternion.FromToRotation(Vector3.up,axis));
        go.transform.localScale=new Vector3(endRadius*2,length,endRadius*2);
        go.AddComponent<MeshFilter>().sharedMesh=cube;
        var r=go.AddComponent<MeshRenderer>();
        r.sharedMaterial=mat;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
        r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;
        r.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
    }
    static void FarQuayBeacons(MarinaStreets map,MarinaRiver river,Transform parent,Mesh cube,MarinaGeometry steel){
        const float reach=232;
        var blue=Air("Outer quay electric blue",new Vector3(.008f,.020f,.053f),reach,.049f);
        var orchid=Air("Outer quay orchid",new Vector3(.045f,.008f,.040f),reach,.049f);
        for(int i=0;i<2;i++){
            var bank=river.Bank(map.At(1628+i*72,0).x,true,out var along);
            var towardWater=Vector3.Cross(along,Vector3.up);
            // The southern quay is paved for 4.8 metres toward negative Z.
            var basePos=bank-Vector3.forward*2.7f+Vector3.up*MarinaRiver.LandY;
            var top=basePos+Vector3.up*7.2f;
            foreach(int end in new[]{-1,1}){
                var foot=basePos+along*(end*5);
                if(!river.Dry(foot,1))throw new System.InvalidOperationException("Festival floodlight tower lost its quay footing.");
                steel.Box(foot+Vector3.up*.18f,1.7f,.36f,1.8f,0x566475,along);
                foreach(int side in new[]{-1,1}){
                    var toe=foot+towardWater*(side*.52f);
                    steel.Beam(toe,toe+Vector3.up*7.2f,.11f,0x657486,7);
                }
                steel.Beam(foot-towardWater*.52f+Vector3.up*.4f,foot+towardWater*.52f+Vector3.up*3.5f,.067f,0xa2a6b5);
                var axis=(Vector3.up+towardWater*(.20f+.15f*i)+along*(end*(.32f+.32f*i))).normalized;
                var head=top+along*(end*5)+Vector3.up*.68f;
                steel.Beam(head-axis*.65f,head+axis*.56f,.57f,0x405165,12);
                var lens=head+axis*.59f;
                bool isBlue=(i==0)==(end<0);
                steel.Beam(lens-axis*.045f,lens+axis*.02f,.47f,isBlue?0x68e7ff:0xff559a,12);
                Column(parent,cube,lens,axis,reach,11.4f,isBlue?blue:orchid);
            }
            steel.Box(top,1.35f,.65f,12.4f,0x5d6571,along);
        }
    }
    public static void Install(Circuit course,MarinaFloodlights floods,Transform district,Material city,string folder){
        var parent=new GameObject("Marine air and festival searchlights").transform;
        parent.SetParent(district,false);
        course.GetComponentInChildren<Camera>().GetUniversalAdditionalCameraData().requiresDepthTexture=true;
        var cube=Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        var cool=Air("Cool floodlight mist",new Vector3(.011f,.019f,.031f),13,.22f);
        var warm=Air("Warm floodlight mist",new Vector3(.027f,.020f,.016f),13,.22f);
        // Select separated banks of the existing three-head circuit floods.
        // Their lenses are horizontal and the haze ends above the pavement.
        for(int i=0;i<floods.fixtures.Length;i++){
            int cycle=i%14;
            if(cycle!=0 && cycle!=2 && cycle!=7 && cycle!=10)continue;
            Column(parent,cube,floods.fixtures[i],Vector3.down,13,4.7f,i%9<3?warm:cool);
        }
        var cyan=Air("Blue harbour searchlight",new Vector3(.0048f,.017f,.039f),104,.065f);
        var rose=Air("Rose harbour searchlight",new Vector3(.037f,.0048f,.022f),104,.065f);
        var fixtures=new MarinaGeometry();
        var map=new MarinaStreets();var river=new MarinaRiver(map);
        // Mount the pair on the two ends of the existing floating ferry
        // landing. Their axes point out over the water above the anchorages.
        var bank=river.Bank(map.At(933,0).x,false,out var along);
        var waterward=Vector3.Cross(Vector3.up,along);
        var deck=bank+waterward*18+Vector3.up*(MarinaRiver.WaterY+.95f);
        foreach(int sign in new[]{-1,1}){
            var foot=deck+along*(sign*11.6f);
            var axis=(Vector3.up+waterward*.23f-along*(sign*.52f)).normalized;
            fixtures.Box(foot+Vector3.up*.22f,1.12f,.44f,1.12f,0x485362,along);
            var yoke=foot+Vector3.up*.87f;
            foreach(int side in new[]{-1,1})
                fixtures.Beam(foot+waterward*(side*.38f),yoke+waterward*(side*.38f),.12f,0x5b6572,6);
            fixtures.Beam(yoke-axis*.42f,yoke+axis*.36f,.39f,0x364556,10);
            var lens=yoke+axis*.39f;
            fixtures.Beam(lens-axis*.04f,lens+axis*.018f,.32f,sign<0?0x68e7ff:0xff559a,12);
            Column(parent,cube,lens,axis,104,6.7f,sign<0?cyan:rose);
        }
        FarQuayBeacons(map,river,parent,cube,fixtures);
        fixtures.Save(folder,"Ferry landing festival projectors",parent,city);
        Debug.Log($"Marina atmosphere: {parent.childCount-7} street mist volumes, two pontoon and four outer quay searchlights.");
    }
}
}
