using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace Apex.Editor {
    public static class VehicleArtBuilder {
        const string CarDir="Assets/_Project/Vehicles/SHIBATA31/";
        const string MapDir="Assets/_Project/Tracks/RidgeArt/";
        const string CarModel=CarDir+"SHIBATA31.Detail.fbx", MapModel=MapDir+"Ridgeline valley.fbx";
        const string Ridge="Assets/_Project/Scenes/Ridge.unity";
        static readonly string[] Axles={"FL","FR","RL","RR"};
        [Serializable] class Surface { public string name; public float r,g,b,a,metal,gloss,emission; }
        [Serializable] class Palette { public Surface[] surfaces; }
        [Serializable] class Link { public string name,axle,mode; public Vector3 start,end; public bool steer; }
        [Serializable] class Linkage { public Link[] links; }

        static T Load<T>(string path) where T:Object => AssetDatabase.LoadAssetAtPath<T>(path);
        static Material MaterialAsset(string path,string shader){
            var mat=Load<Material>(path);
            if(mat)return mat;
            var program=Shader.Find(shader);
            if(!program)throw new InvalidOperationException(shader);
            mat=new Material(program);
            AssetDatabase.CreateAsset(mat,path);
            return mat;
        }
        static void Transparent(Material mat){
            mat.SetFloat("_Surface",1);mat.SetFloat("_SrcBlend",(int)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);mat.SetFloat("_ZWrite",0);
            mat.SetOverrideTag("RenderType","Transparent");mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue=(int)RenderQueue.Transparent;
            mat.SetShaderPassEnabled("ShadowCaster",false);
        }
        static void FinishVehicleSurface(Material material,string name){
            switch(name){
                case "Candy scarlet":
                case "Oxblood pearl":
                case "Cyan enamel":
                    var lacquer=Shader.Find("Apex/Racing Lacquer");
                    if (!lacquer) throw new InvalidOperationException("Missing racing lacquer shader");
                    material.shader=lacquer;
                    material.SetFloat("_ClearCoat",1f);
                    material.SetFloat("_ClearCoatMask",.8f);
                    material.SetFloat("_ClearCoatSmoothness",.91f);
                    material.EnableKeyword("_CLEARCOAT");
                    break;
                case "Graphite composite":
                case "Carbon satin":
                    material.SetFloat("_Metallic",.04f);
                    material.SetFloat("_Smoothness",.59f);
                    break;
                case "Tail light guides":
                case "Tail LEDs":
                    material.EnableKeyword("_EMISSION");
                    material.SetColor("_EmissionColor",RearLamp.RunningEmission);
                    // URP's material validation rebuilds _EMISSION from these flags on import.
                    material.globalIlluminationFlags=MaterialGlobalIlluminationFlags.BakedEmissive;
                    break;
                case "Laminated smoke glass":
                case "Race glazing":
                    material.shader=Shader.Find("Apex/Racing Lacquer");
                    material.SetFloat("_Metallic",.02f);
                    material.SetFloat("_Smoothness",.93f);
                    material.SetFloat("_SrcBlend",(int)BlendMode.One);
                    material.EnableKeyword("_ALPHAPREMULTIPLY_ON");
                    break;
            }
        }
        static void ImportModel(string model,string manifest,bool readable){
            string dir=Path.GetDirectoryName(model).Replace('\\','/')+"/Materials";
            if(!AssetDatabase.IsValidFolder(dir))AssetDatabase.CreateFolder(Path.GetDirectoryName(dir).Replace('\\','/'),"Materials");
            var importer=(ModelImporter)AssetImporter.GetAtPath(model);
            importer.isReadable=readable;importer.addCollider=false;importer.importCameras=false;importer.importLights=false;
            var palette=JsonUtility.FromJson<Palette>(File.ReadAllText(manifest));
            foreach(var s in palette.surfaces){
                var mat=MaterialAsset(dir+"/"+s.name+".mat","Universal Render Pipeline/Lit");
                if(model==MapModel && (s.name=="Meadow" || s.name=="Embedded schist")){
                    mat.shader=Load<Shader>(MapDir+"Alpine ground.shader");
                    if(s.name=="Embedded schist")mat.EnableKeyword("_RIDGE_OUTCROP");
                    else mat.DisableKeyword("_RIDGE_OUTCROP");
                    mat.SetTexture("_BaseMap",Load<Texture2D>(MapDir+"Meadow grain.png"));
                    mat.SetTexture("_RockMap",Load<Texture2D>(MapDir+"Fractured gneiss.png"));
                    mat.SetTexture("_CutFace",Load<Texture2D>(MapDir+"Inclined schist face.png"));
                    mat.SetTexture("_CatchmentMap",Load<Texture2D>(MapDir+"Mountain catchments.jpg"));
                    mat.SetTexture("_MassifMap",Load<Texture2D>(MapDir+"Massif granite.jpg"));
                    mat.SetTexture("_Canopy",Load<Texture2D>(MapDir+"Conifer canopy.png"));
                    mat.SetTexture("_FlowerMeadow",Load<Texture2D>(MapDir+"Flowering sward.png"));
                    mat.SetFloat("_MeadowMetres",4.8f);mat.SetFloat("_RockMetres",15f);
                    EditorUtility.SetDirty(mat);
                    importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material),s.name),mat);
                    continue;
                }
                var color=new Color(s.r,s.g,s.b).gamma;color.a=s.a;
                if(model==MapModel && (s.name.StartsWith("Pavilion ",StringComparison.Ordinal) || s.name=="Saddle plant tissue")){
                    mat.shader=Load<Shader>(MapDir+"Saddle close scenery.shader");
                    mat.SetColor("_BaseColor",color);
                    mat.SetFloat("_Cull",(int)(s.name=="Saddle plant tissue"?CullMode.Off:CullMode.Back));
                    bool stone=s.name=="Pavilion folded schist" || s.name=="Pavilion fractured face"
                        || s.name=="Pavilion weathered mica" || s.name=="Pavilion milky quartz";
                    bool soil=s.name=="Pavilion humus" || s.name=="Pavilion gravel loam";
                    bool dressedStone=s.name=="Pavilion gorge limestone";
                    if(dressedStone)mat.EnableKeyword("_SADDLE_MASONRY");else mat.DisableKeyword("_SADDLE_MASONRY");
                    if(stone || soil || dressedStone){
                        mat.SetTexture("_Detail",Load<Texture2D>(MapDir+(soil?"Meadow grain.png":"Inclined schist face.png")));
                        mat.SetFloat("_GrainScale",soil?.91f:.31f);
                        mat.EnableKeyword("_SADDLE_MINERAL");
                    }else mat.DisableKeyword("_SADDLE_MINERAL");
                    if(s.name=="Saddle plant tissue")mat.EnableKeyword("_SADDLE_FOLIAGE");
                    else mat.DisableKeyword("_SADDLE_FOLIAGE");
                    EditorUtility.SetDirty(mat);
                    importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material),s.name),mat);
                    continue;
                }
                mat.SetColor("_BaseColor",color);mat.SetFloat("_Metallic",s.metal);
                mat.SetFloat("_Smoothness",s.gloss);mat.SetFloat("_Cull",(int)CullMode.Off);
                if(model==MapModel && s.name=="Bark"){
                    mat.SetTexture("_BaseMap",Load<Texture2D>(MapDir+"Weathered bridge timber.jpg"));
                    mat.SetColor("_BaseColor",Color.white);mat.SetFloat("_Metallic",0);mat.SetFloat("_Smoothness",.18f);
                }
                if(model==MapModel && (s.name=="Cascade water" || s.name=="Fall spray")){
                    mat.shader=Load<Shader>(MapDir+(s.name=="Fall spray"?"Cascade spray.shader":"Mountain cascade.shader"));
                    mat.renderQueue=(int)RenderQueue.Transparent-(s.name=="Fall spray"?77:80);
                    EditorUtility.SetDirty(mat);
                    importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material),s.name),mat);
                    continue;
                }
                if(s.name=="Cedar boughs" || s.name=="Birch canopy" || s.name=="Wild cherry sprays" || s.name=="Cherry blossom clusters" || s.name=="Alpine wildflowers"){
                    mat.shader=Load<Shader>(MapDir+"Mountain foliage.shader");
                    string texture=s.name switch {
                        "Cedar boughs"=>"Japanese cedar.png", "Birch canopy"=>"Mountain birch.png",
                        "Wild cherry sprays"=>"Wild cherry spray.png", "Cherry blossom clusters"=>"Cherry blossom clusters.png",
                        _=>"Alpine wildflowers.png"
                    };
                    var tree=Load<Texture2D>(MapDir+texture);
                    mat.SetTexture("_BaseMap",tree);mat.SetFloat("_AlphaClip",1);mat.SetFloat("_Cutoff",.34f);
                    mat.SetFloat("_PetalLight",s.name=="Cedar boughs" || s.name=="Birch canopy"?0:.72f);
                    mat.EnableKeyword("_ALPHATEST_ON");mat.SetOverrideTag("RenderType","TransparentCutout");
                    mat.renderQueue=(int)RenderQueue.AlphaTest;
                }
                if(s.a<1)Transparent(mat);
                if(s.emission>0){mat.EnableKeyword("_EMISSION");mat.SetColor("_EmissionColor",color*s.emission);}
                FinishVehicleSurface(mat,s.name);
                EditorUtility.SetDirty(mat);
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material),s.name),mat);
            }
            importer.SaveAndReimport();
        }
        [MenuItem("Apex/Art/Refresh ridge scenery materials")]
        public static void RefreshRidgeMaterials(){
            ImportModel(MapModel,"毕设资料/04-赛道设计/山脊美术/surfaces.json",false);
            AssetDatabase.SaveAssets();
        }
        [MenuItem("Apex/Art/Import Zhuzhou 155 model")]
        public static void ImportZhuzhou155(){
            ImportModel("Assets/_Project/Vehicles/Lynk155/Lynk155.fbx",
                "毕设资料/02-车辆设计/领克155/surfaces.json",false);
            ZhuzhouCarBuilder.SyncImportedMaterials();
            AssetDatabase.SaveAssets();
        }

        static void Clear(Transform t){
            for(int i=t.childCount-1;i>=0;i--)Object.DestroyImmediate(t.GetChild(i).gameObject);
        }
        static Transform Named(Transform root,string name)=>root.GetComponentsInChildren<Transform>(true).Single(t=>t.name==name);
        public static void AddTyrePlume(RaceCar car){
            const string shaderName="Apex/Tyre Aerosol";
            var mat=MaterialAsset(CarDir+"Materials/Tyre smoke.mat",shaderName);
            mat.shader=Shader.Find(shaderName);
            mat.SetTexture("_BaseMap",Load<Texture2D>("Assets/_Project/Vehicles/Tyre aerosol density.png"));
            EditorUtility.SetDirty(mat);
            if(!car.TryGetComponent<TyreSlipPlume>(out var fx))fx=car.gameObject.AddComponent<TyreSlipPlume>();
            fx.plume=mat;
        }
        static Transform Rig(GameObject root,Transform model){
            var previous=root.transform.Find("轮端连杆");
            if(previous)Object.DestroyImmediate(previous.gameObject);
            var mounts=new GameObject("轮端连杆").transform;mounts.SetParent(root.transform,false);
            if(!root.TryGetComponent<SuspensionVisualRig>(out var rig))rig=root.AddComponent<SuspensionVisualRig>();
            rig.steeringWheel=Named(model,"18_Steering_wheel");
            rig.frontLeft=root.transform.Find("FL caliper pose");rig.frontRight=root.transform.Find("FR caliper pose");
            BindRearLamp(model,"Tail light guides");
            var source=JsonUtility.FromJson<Linkage>(File.ReadAllText("毕设资料/02-车辆设计/SHIBATA-31/精细装配/joints.json"));
            rig.joints=source.links.Select(l=>{
                var piece=Named(model,l.name);
                var pivot=new GameObject(l.name+" pivot").transform;pivot.SetParent(mounts,false);
                pivot.localPosition=l.start;
                pivot.localRotation=Quaternion.LookRotation((l.end-l.start).normalized,Vector3.up);
                piece.SetParent(pivot,true);
                var carrier=root.transform.Find(l.axle+" caliper pose");
                return new SuspensionVisualRig.Joint{pivot=pivot,carrier=carrier,chassisPoint=l.start,wheelRest=l.end,
                    wheelOffset=l.end-carrier.localPosition,bindLength=Vector3.Distance(l.start,l.end),
                    bindRotation=pivot.localRotation,followsSteer=l.steer,
                    attachment=(SuspensionVisualRig.Attachment)Enum.Parse(typeof(SuspensionVisualRig.Attachment),l.mode)};
            }).ToArray();
            return mounts;
        }

        public static void BindRearLamp(Transform model,string lensName){
            var lens=model.GetComponentsInChildren<MeshRenderer>().Single(r=>
                r.sharedMaterials.Any(m=>m && m.name==lensName));
            if(!lens.TryGetComponent<RearLamp>(out var lamp))lamp=lens.gameObject.AddComponent<RearLamp>();
            lamp.materialIndex=Array.FindIndex(lens.sharedMaterials,m=>m && m.name==lensName);
        }

        public static void ApplyCar(){
            ImportModel(CarModel,"毕设资料/02-车辆设计/SHIBATA-31/精细装配/surfaces.json",true);
            var model=Load<GameObject>(CarModel);
            foreach(string path in new[]{CarDir+"OkuibukiVisual.prefab",CarDir+"OkuibukiCar.prefab"}){
                var root=PrefabUtility.LoadPrefabContents(path);
                try{
                    var assembly=root.transform.Find("Assembly");
                    if(!assembly)throw new InvalidOperationException("Missing assembly in "+path);
                    var visual=Object.Instantiate(model,root.transform);visual.transform.localRotation=Quaternion.Euler(0,180,0);
                    foreach(string tag in Axles){
                        var wheel=Named(visual.transform,"Wheel_"+tag);
                        var carrier=Named(visual.transform,"Caliper_"+tag);
                        var pose=root.transform.Find(tag+" wheel pose");
                        var mount=root.transform.Find(tag+" caliper pose");
                        if(Vector3.Distance(wheel.position,pose.position)>.001f || Vector3.Distance(carrier.position,mount.position)>.001f)
                            throw new InvalidOperationException("Wheel datum mismatch: "+tag+" at "+wheel.position+" vs "+pose.position);
                        Clear(pose);Clear(mount);wheel.SetParent(pose,true);carrier.SetParent(mount,true);
                        var tyre=pose.GetComponentsInChildren<MeshFilter>().Single(f=>f.name.StartsWith("Tyre_",StringComparison.Ordinal));
                        if(!tyre.sharedMesh.isReadable)throw new InvalidOperationException("Unreadable rubber "+tag);
                    }
                    Object.DestroyImmediate(assembly.gameObject);visual.name="Assembly";
                    var mounts=Rig(root,visual.transform);
                    var renderers=root.GetComponentsInChildren<Renderer>();
                    var reduced=renderers.Where(r=>!r.transform.IsChildOf(mounts) && !(r.transform.IsChildOf(visual.transform) &&
                        Enumerable.Range(9,7).Any(i=>r.transform.parent.name.StartsWith(i.ToString("00")+"_")))).ToArray();
                    if(!root.TryGetComponent<LODGroup>(out var lod))lod=root.AddComponent<LODGroup>();
                    lod.SetLODs(new[]{new LOD(.22f,renderers),new LOD(.004f,reduced)});lod.RecalculateBounds();
                    if(root.TryGetComponent<RaceCar>(out var car))AddTyrePlume(car);
                    if(!PrefabUtility.SaveAsPrefabAsset(root,path))throw new IOException(path);
                }finally{PrefabUtility.UnloadPrefabContents(root);}
            }
            AssetDatabase.SaveAssets();
        }

        static Material Asphalt(){
            var mat=MaterialAsset(MapDir+"Materials/Ridge aggregate.mat","Apex/Ridge Circuit Asphalt");
            RidgeRoadWear.Configure(mat);return mat;
        }
        public static void DressRidge(Circuit course){
            if(!Load<GameObject>(MapModel))return;
            var scene=course.gameObject.scene;
            if(SceneManager.GetActiveScene()!=scene)throw new InvalidOperationException("Make Ridge active before dressing.");
            if(!course.TryGetComponent<RidgeAirspace>(out var air))air=course.gameObject.AddComponent<RidgeAirspace>();
            air.cloudMaterial=Load<Material>(MapDir+"Materials/Valley cloud banks.mat");
            air.shelfMaterial=Load<Material>(MapDir+"Materials/Road height cloud.mat");
            air.birdMaterial=Load<Material>(MapDir+"Materials/Soaring birds.mat");
            air.fixtureMetal=Load<Material>(MapDir+"Materials/Galvanized.mat");
            air.fixtureLens=Load<Material>(MapDir+"Materials/Amber opal.mat");
            ImportModel(MapModel,"毕设资料/04-赛道设计/山脊美术/surfaces.json",false);
            var old=course.transform.Find("山谷围场");
            if(old)Object.DestroyImmediate(old.gameObject);
            var art=(GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(MapModel),scene);
            art.name="山谷围场";art.transform.SetParent(course.transform,false);
            art.transform.localRotation=Quaternion.Euler(0,180,0);
            RoadsideDetailBuilder.HideOldBoards(art.transform);
            var road=course.transform.Find("Road and kerbs");
            var src=Load<Mesh>("Assets/_Project/Tracks/RidgeSurface.asset");
            string path=MapDir+"Ridge surface UV.asset";var surf=Load<Mesh>(path);
            if(!surf){surf=Object.Instantiate(src);AssetDatabase.CreateAsset(surf,path);}
            else EditorUtility.CopySerialized(src,surf);
            surf.name="Ridge surface UV";surf.uv=src.vertices.Select(v=>new Vector2(v.x*.64f,v.z*.64f)).ToArray();
            surf.RecalculateTangents();RidgeRoadWear.Bake(surf);
            RidgeRoadWear.RefreshShoulder();
            road.GetComponent<MeshFilter>().sharedMesh=surf;
            RidgeRoadWear.InstallKerbs(course);
            var renderer=road.GetComponent<MeshRenderer>();var mats=renderer.sharedMaterials;mats[0]=Asphalt();renderer.sharedMaterials=mats;
            RenderSettings.fog=true;RenderSettings.fogMode=FogMode.Linear;
            RenderSettings.fogStartDistance=155;RenderSettings.fogEndDistance=2280;
            foreach(var root in scene.GetRootGameObjects())
                foreach(var camera in root.GetComponentsInChildren<Camera>())camera.farClipPlane=2600;
            RenderSettings.fogColor=new Color(.65f,.73f,.80f);
            var sky=MaterialAsset(MapDir+"Materials/Mountain daylight.mat","Apex/Valley Sky");
            sky.shader=Load<Shader>(MapDir+"Valley sky.shader");
            sky.SetTexture("_Panorama",Load<Texture2D>(MapDir+"Dawn cloud ceiling.png"));
            sky.SetTexture("_NightPanorama",Load<Texture2D>(MapDir+"Alpine night sky.png"));
            sky.SetTexture("_SunrisePanorama",Load<Texture2D>(MapDir+"Firelit cloud ceiling.png"));
            sky.SetFloat("_Rotation",-118);sky.SetFloat("_Exposure",1);
            RenderSettings.skybox=sky;EditorUtility.SetDirty(sky);
            var sun=scene.GetRootGameObjects().SelectMany(go=>go.GetComponentsInChildren<Light>()).First(l=>l.type==LightType.Directional);
            sun.transform.rotation=Quaternion.Euler(37,-32,0);sun.color=new Color(1,.935f,.82f);sun.intensity=1.15f;sun.shadows=LightShadows.Soft;
            CircuitReflectionBake.Install(course,trackName:"Ridge");
            EditorSceneManager.MarkSceneDirty(scene);
        }
        [MenuItem("Apex/Art/Install 31 and Ridgeline art")]
        public static void Install(){
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Requires Edit Mode.");
            ApplyCar();
            var previous=SceneManager.GetActiveScene();
            var s=SceneManager.GetSceneByPath(Ridge);bool open=s.isLoaded;
            if(!open)s=EditorSceneManager.OpenScene(Ridge,OpenSceneMode.Additive);
            try{
                if(s.isDirty)throw new InvalidOperationException("Save pending Ridge edits first.");
                SceneManager.SetActiveScene(s);
                DressRidge(s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Circuit>()).Single());
                if(!EditorSceneManager.SaveScene(s))throw new IOException(Ridge);
                AssetDatabase.SaveAssets();
            }finally{SceneManager.SetActiveScene(previous);if(!open)EditorSceneManager.CloseScene(s,true);}
        }
    }
}
