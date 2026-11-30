using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Apex.Editor {
public sealed class DaylightPavilionBuilder {
    const string Lobby = "Assets/_Project/Scenes/Lobby.unity";
    const string Dir = "Assets/_Project/Lobby/Daylight";
    Transform group;
    Material ivory, aluminium, graphite, red, floor, joint, lamp;

    [MenuItem("Apex/Art/Build daylight showroom")]
    public static void Build(){
        if(EditorApplication.isPlaying)throw new System.InvalidOperationException("在编辑模式制作展厅");
        var previous = SceneManager.GetActiveScene();
        var scene = SceneManager.GetSceneByPath(Lobby);
        bool opened = !scene.isLoaded;
        if(opened)scene = EditorSceneManager.OpenScene(Lobby,OpenSceneMode.Additive);
        try {
            SceneManager.SetActiveScene(scene);
            var room = scene.GetRootGameObjects().Select(r=>r.GetComponent<Showroom>()).First(r=>r);
            if(!AssetDatabase.IsValidFolder(Dir))AssetDatabase.CreateFolder("Assets/_Project/Lobby","Daylight");
            var old = room.transform.Find("滨水展厅");
            if(old)Object.DestroyImmediate(old.gameObject);
            foreach(var r in room.bench.transform.parent.GetComponentsInChildren<MeshRenderer>())r.enabled=false;
            foreach(var o in scene.GetRootGameObjects().Where(o=>o.name=="Floor" || o.name=="Bay marking"))
                o.GetComponent<MeshRenderer>().enabled=false;
            var hall = new GameObject("滨水展厅").transform;
            hall.SetParent(room.transform,false);
            new DaylightPavilionBuilder().Construct(hall);
            var sun=scene.GetRootGameObjects().Select(o=>o.GetComponent<Light>()).First(l=>l && l.type==LightType.Directional);
            sun.transform.rotation=Quaternion.LookRotation(new Vector3(.58f,-.72f,.49f));
            sun.color=new Color(1,.94f,.87f);sun.intensity=1.34f;sun.shadows=LightShadows.Soft;sun.shadowStrength=.70f;
            RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=new Color(.77f,.83f,.89f);
            RenderSettings.ambientEquatorColor=new Color(.70f,.67f,.62f);
            RenderSettings.ambientGroundColor=new Color(.45f,.43f,.41f);
            var probe=new GameObject("展位环境反射").AddComponent<ReflectionProbe>();
            probe.transform.SetParent(hall,false);probe.transform.position=new Vector3(0,1.35f,0);
            probe.size=new Vector3(22,11,20);probe.center=new Vector3(0,2,0);probe.boxProjection=true;
            probe.resolution=128;probe.farClipPlane=130;probe.mode=ReflectionProbeMode.Baked;
            string capture=Dir+"/Pavilion.exr";
            if(!Lightmapping.BakeReflectionProbe(probe,capture))throw new System.InvalidOperationException("展位反射烘焙失败");
            AssetDatabase.ImportAsset(capture);
            probe.mode=ReflectionProbeMode.Custom;probe.customBakedTexture=AssetDatabase.LoadAssetAtPath<Cubemap>(capture);
            room.overviewEye=new Vector3(3.87f,1.54f,4.42f);room.overviewTarget=new Vector3(0,.67f,0);
            var camera=scene.GetRootGameObjects().Select(o=>o.GetComponent<Camera>()).First(c=>c);
            camera.fieldOfView=44;camera.nearClipPlane=.09f;
            camera.backgroundColor=new Color(.74f,.84f,.94f);
            EditorSceneManager.MarkSceneDirty(scene);
            if(!EditorSceneManager.SaveScene(scene))throw new System.InvalidOperationException("无法保存大厅");
            AssetDatabase.SaveAssets();
        } finally {
            if(previous.isLoaded)SceneManager.SetActiveScene(previous);
            if(opened)EditorSceneManager.CloseScene(scene,true);
        }
    }
    Material Finish(string name,string hex,float smooth,float metal=0,bool unlit=false){
        var path=Dir+"/"+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!m){m=new Material(Shader.Find("Universal Render Pipeline/"+(unlit?"Unlit":"Lit")));AssetDatabase.CreateAsset(m,path);}
        ColorUtility.TryParseHtmlString("#"+hex,out var color);m.SetColor("_BaseColor",color);
        if(!unlit){m.SetFloat("_Smoothness",smooth);m.SetFloat("_Metallic",metal);}
        EditorUtility.SetDirty(m);return m;
    }
    void Section(Transform hall,string name){
        group=new GameObject(name).transform;group.SetParent(hall,false);
    }
    Transform Box(string name,Material mat,Vector3 centre,Vector3 size,float zTilt=0){
        var o=GameObject.CreatePrimitive(PrimitiveType.Cube);o.name=name;o.transform.SetParent(group,false);
        o.transform.localPosition=centre;o.transform.localScale=size;o.transform.localRotation=Quaternion.Euler(0,0,zTilt);
        Object.DestroyImmediate(o.GetComponent<Collider>());o.GetComponent<MeshRenderer>().sharedMaterial=mat;
        GameObjectUtility.SetStaticEditorFlags(o,StaticEditorFlags.BatchingStatic|StaticEditorFlags.ReflectionProbeStatic);
        return o.transform;
    }
    void Beam(Vector3 start,Vector3 end,float width,Material mat){
        var d=end-start;
        var t=Box("杆件",mat,(start+end)*.5f,new Vector3(width,d.magnitude,width));
        t.rotation=Quaternion.FromToRotation(Vector3.up,d);
    }
    void Construct(Transform hall){
        ivory=Finish("Porcelain","EBE7DC",.36f);aluminium=Finish("Brushed aluminium","BCC5C6",.53f,.45f);
        graphite=Finish("Charcoal","343B41",.33f,.12f);red=Finish("Vermilion","BE302B",.37f);
        floor=Finish("Limestone","F5F5F3",.51f);joint=Finish("Expansion joint","ABA99F",.39f);
        floor.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Lobby/PavilionStone.png"));
        floor.SetTextureScale("_BaseMap",new Vector2(8,7));
        lamp=Finish("Strip diffuser","FFF2D2",0,0,true);
        Section(hall,"展坪与导引线");
        Box("磨光地坪",floor,new Vector3(0,-.09f,0),new Vector3(23,.18f,21));
        for(int i=-4;i<=4;i++){
            var xJoint=Box("石面接缝",joint,new Vector3(i*2.5f,.002f,0),new Vector3(.014f,.002f,20));
            var zJoint=Box("石面接缝",joint,new Vector3(0,.0025f,i*2.5f),new Vector3(22,.002f,.014f));
            xJoint.GetComponent<Renderer>().shadowCastingMode=ShadowCastingMode.Off;
            zJoint.GetComponent<Renderer>().shadowCastingMode=ShadowCastingMode.Off;
        }
        Box("展位侧线",red,new Vector3(-2.32f,.005f,0),new Vector3(.16f,.005f,10.8f));
        for(int i=0;i<7;i++){
            var mark=Box("入场斜纹",red,new Vector3(2.7f,.007f,-2.2f+i*.34f),new Vector3(.42f,.005f,.12f));
            mark.localRotation=Quaternion.Euler(0,-32,0);
        }
        Section(hall,"玻璃幕墙与临水栏杆");
        for(int i=-2;i<=2;i++){
            Box("落地窗竖梃",aluminium,new Vector3(i*5,2.85f,-9.7f),new Vector3(.13f,5.7f,.18f));
            Box("侧窗竖梃",aluminium,new Vector3(-10.6f,2.85f,i*4.75f),new Vector3(.18f,5.7f,.13f));
        }
        foreach(float y in new[]{.18f,4.7f,5.65f}){
            Box("窗横梁",ivory,new Vector3(0,y,-9.7f),new Vector3(21.4f,.16f,.22f));
            Box("侧窗横梁",ivory,new Vector3(-10.6f,y,0),new Vector3(.22f,.16f,19.8f));
        }
        for(int i=-5;i<=5;i++){
            Box("栏杆立柱",aluminium,new Vector3(i*2,.52f,-10.15f),new Vector3(.045f,1.04f,.045f));
            Box("侧栏杆立柱",aluminium,new Vector3(-11,.52f,i*1.9f),new Vector3(.045f,1.04f,.045f));
        }
        foreach(float y in new[]{.38f,1.04f}){
            Box("临水栏杆",aluminium,new Vector3(0,y,-10.15f),new Vector3(21,.045f,.045f));
            Box("侧栏杆",aluminium,new Vector3(-11,y,0),new Vector3(.045f,.045f,19.4f));
        }
        Section(hall,"屋架与灯带");
        for(int i=-2;i<=2;i++){
            float z=i*4.6f;
            foreach(float y in new[]{5.45f,6.15f})Box("桁架弦杆",ivory,new Vector3(0,y,z),new Vector3(21.4f,.12f,.14f));
            for(int j=0;j<12;j++)Beam(new Vector3(-10.5f+j*1.75f,5.48f+(j%2)*.64f,z),new Vector3(-10.5f+(j+1)*1.75f,5.48f+((j+1)%2)*.64f,z),.072f,aluminium);
            Box("漫射灯带",lamp,new Vector3(0,5.36f,z),new Vector3(17,.032f,.085f));
        }
        for(int i=-3;i<=3;i++){
            Box("纵向檩条",aluminium,new Vector3(i*3f,6.19f,0),new Vector3(.09f,.10f,20));
            if(i%2==0)Box("顶棚板",ivory,new Vector3(i*3f,6.29f,0),new Vector3(2.9f,.09f,20));
        }
        Section(hall,"赛事吊旗");
        for(int i=-1;i<=1;i++){
            float x=i*5.4f,z=-6.7f;
            foreach(float dx in new[]{-.70f,.70f})Beam(new Vector3(x+dx,5.85f,z),new Vector3(x+dx,4.9f,z),.016f,graphite);
            Box("布旗上压条",aluminium,new Vector3(x,4.90f,z),new Vector3(1.57f,.042f,.065f));
            Box("朱红赛事布旗",red,new Vector3(x,3.95f,z),new Vector3(1.50f,1.85f,.035f));
            for(int j=0;j<2;j++)
                Box("白色斜纹",ivory,new Vector3(x+.11f+j*.17f,3.62f,z+.023f),new Vector3(.095f,.92f,.008f),-37);
        }
        Section(hall,"车队工位");
        Box("车队背墙",ivory,new Vector3(0,2.9f,9.65f),new Vector3(21.3f,5.8f,.21f));
        Box("侧墙",ivory,new Vector3(10.6f,2.9f,0),new Vector3(.21f,5.8f,19.5f));
        Box("车队识别带",red,new Vector3(0,2.44f,9.50f),new Vector3(21,.25f,.028f));
        for(int i=-2;i<=2;i++){
            float x=i*3.85f;Box("设备舱",graphite,new Vector3(x,1.06f,9.46f),new Vector3(3.55f,2.12f,.17f));
            for(int j=0;j<8;j++)Box("卷门横缝",aluminium,new Vector3(x,.24f+j*.23f,9.36f),new Vector3(3.46f,.018f,.018f));
        }
        // The close-up camera and the differential mount share this worktop position.
        Box("配件工作台",graphite,new Vector3(-3.40f,.98f,-4.05f),new Vector3(3.4f,.08f,.9f));
        for(int i=0;i<3;i++){
            float x=-4.5f+i*1.1f;Box("工具柜",red,new Vector3(x,.47f,-4.1f),new Vector3(1.04f,.92f,.7f));
            for(int j=0;j<4;j++)Box("抽屉拉手",aluminium,new Vector3(x,.23f+j*.17f,-3.741f),new Vector3(.65f,.026f,.035f));
        }
        Section(hall,"窗外海湾");
        Panorama();
    }
    void Panorama(){
        var tex=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Lobby/DaylightBay.png");
        if(!tex)throw new System.InvalidOperationException("缺少海湾远景");
        var mat=Finish("Waterfront","FFFFFF",0,0,true);mat.SetTexture("_BaseMap",tex);
        const int n=48;
        var points=new Vector3[(n+1)*2];var uv=new Vector2[points.Length];var indices=new int[n*6];
        for(int i=0;i<=n;i++){
            float u=(float)i/n,a=(115+u*214)*Mathf.Deg2Rad;
            var b=58*new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));int k=i*2;
            points[k]=b+Vector3.down*17;points[k+1]=b+Vector3.up*28;
            uv[k]=new Vector2(u,0);uv[k+1]=new Vector2(u,1);
            if(i<n){int j=i*6;indices[j]=k;indices[j+1]=k+1;indices[j+2]=k+3;indices[j+3]=k;indices[j+4]=k+3;indices[j+5]=k+2;}
        }
        string path=Dir+"/Waterfront.asset";var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(!mesh){mesh=new Mesh{name="海湾弧幕"};AssetDatabase.CreateAsset(mesh,path);}
        mesh.Clear();mesh.vertices=points;mesh.uv=uv;mesh.triangles=indices;mesh.RecalculateBounds();mesh.RecalculateNormals();EditorUtility.SetDirty(mesh);
        var o=new GameObject("海湾弧幕",typeof(MeshFilter),typeof(MeshRenderer));o.transform.SetParent(group,false);
        o.GetComponent<MeshFilter>().sharedMesh=mesh;var r=o.GetComponent<MeshRenderer>();r.sharedMaterial=mat;
        r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
    }
}
}
