using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using Apex;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

public static class CourseArtPerf {
    const int Pairs=12, WarmPairs=3;
    static readonly int[] Stations={83,201,335,188,402,574,809};
    static readonly string[] Places={"north-cut","creek-station","timber-bridge","tyre-works","tideline","rotor","kingfisher"};
    const string Header="track,station,landmark,phase,pair,order,slot,geometry,width,height,cpu_submit_ms,sync_readback_ms,render_readback_ms";
    static readonly CultureInfo CI=CultureInfo.InvariantCulture;
    static string F(double v)=>v.ToString("F4",CI);
    static double MS(long t)=>t*1000.0/Stopwatch.Frequency;
    static readonly string[] ChangedTextures={"_MarinaIrradiance","_MarinaLightPositions","_MarinaLacquerPanels","_MarinaLacquerArtwork","_MarinaFestivalCampaigns"};
    static readonly string[] ChangedVectors={"_MarinaFieldUV","_MarinaLacquerGrid"};
    static readonly string[] ChangedFloats={"_MarinaLampCount","_MarinaRainAmount","_MarinaEconomyRain"};
    static string DirectoryFor(string run){
        if(string.IsNullOrEmpty(run) || run.Length>48 || run.Any(c=>!(char.IsLetterOrDigit(c)||c=='-'||c=='_')))throw new ArgumentException("Invalid run label.");
        return Path.Combine("Logs","CourseArtPerf",run);
    }
    public static string Measure(int view,string run){
        if(view<0||view>=Stations.Length)throw new ArgumentOutOfRangeException(nameof(view));
        var dir=DirectoryFor(run); Directory.CreateDirectory(dir);
        string file=Path.Combine(dir,Places[view]+".csv");
        var rows=File.Exists(file)?File.ReadAllLines(file).Skip(1).ToList():new List<string>();
        int completed=rows.Count(s=>s.Split(',')[3]=="measure")/2;
        if(completed==Pairs)return Places[view]+" already complete";
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Use Edit Mode.");
        var wall=Stopwatch.StartNew(); bool city=view>=3;string track=city?"MarinaBay":"Ridge";
        string path="Assets/_Project/Scenes/"+track+".unity";var old=SceneManager.GetActiveScene();
        if(SceneManager.GetSceneByPath(path).isLoaded)throw new InvalidOperationException("Review needs a closed "+track+" scene.");
        var raster=Handles.GetMainGameViewSize();int width=Mathf.RoundToInt(raster.x),height=Mathf.RoundToInt(raster.y);
        if(width<128 || height<128)throw new InvalidOperationException("Game View has no valid active raster: "+raster);
        if(rows.Any(s=>{var bits=s.Split(',');return bits[8]!=width.ToString()||bits[9]!=height.ToString();}))
            throw new InvalidOperationException("Game View changed size within this station sample.");
        var oldTex=ChangedTextures.Select(k=>Shader.GetGlobalTexture(k)).ToArray();
        var oldVec=ChangedVectors.Select(k=>Shader.GetGlobalVector(k)).ToArray();
        var oldFloat=ChangedFloats.Select(k=>Shader.GetGlobalFloat(k)).ToArray();
        var async=ShaderUtil.allowAsyncCompilation;var prevRT=RenderTexture.active;
        var scene=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
        try{
            SceneManager.SetActiveScene(scene); ShaderUtil.allowAsyncCompilation=false;
            var roots=scene.GetRootGameObjects();
            var course=roots.SelectMany(g=>g.GetComponentsInChildren<Circuit>()).Single();
            var cam=roots.SelectMany(g=>g.GetComponentsInChildren<Camera>()).Single(c=>c.CompareTag("MainCamera"));
            var mask=EditorSceneManager.CalculateAvailableSceneCullingMask();
            EditorSceneManager.SetSceneCullingMask(scene,mask);cam.overrideSceneCullingMask=mask;
            cam.aspect=(float)width/height;
            MeshRenderer[] tested;
            Vector3[] line;
            if(city){
                course.GetComponent<MarinaFloodlights>().BindLighting(); Shader.SetGlobalFloat("_MarinaRainAmount",0);Shader.SetGlobalFloat("_MarinaEconomyRain",0);
                foreach(var drone in course.GetComponentsInChildren<MarinaBroadcastDrone>())
                    foreach(var renderer in drone.GetComponentsInChildren<Renderer>())renderer.enabled=false;
                tested=new[]{"Trackside workshops and quay mural","Marina city districts/Waterfront festival pavilions"}
                    .SelectMany(p=>course.transform.Find(p).GetComponentsInChildren<MeshRenderer>()).ToArray();
                if(tested.Length!=7)throw new InvalidOperationException("Expected seven static city renderers, found "+tested.Length);
                line=course.mapCenterline;
            }else{
                var names=new[]{"North pass - schist cutting","East creek - hydrology station","South saddle - timber footbridge"};
                tested=course.GetComponentsInChildren<MeshRenderer>().Where(r=>names.Contains(r.name)).ToArray();
                if(tested.Length!=3)throw new InvalidOperationException("Expected three pass renderers.");
                var road=course.transform.Find("Road and kerbs").GetComponent<MeshFilter>();var v=road.sharedMesh.vertices;
                line=Enumerable.Range(0,v.Length/4).Select(i=>road.transform.TransformPoint((v[4*i+1]+v[4*i+2])*.5f)).ToArray();
            }
            if(tested.Any(r=>!r.enabled))throw new InvalidOperationException("Unexpected disabled renderer in source scene.");
            var car=AssetDatabase.LoadAssetAtPath<CarSpec>("Assets/_Project/Vehicles/SHIBATA31/Okuibuki.asset");
            int s=Stations[view];var f=(line[s+1]-line[s-1]).normalized;var up=Vector3.Cross(f,Vector3.Cross(Vector3.up,f)).normalized;
            var datum=line[s]+up*.35f;var eye=datum+Quaternion.LookRotation(f,up)*car.cameraOffset;
            cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(datum+f*car.lookAhead+Vector3.up-eye));
            var urp=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            var desc=new RenderTextureDescriptor(width,height,RenderTextureFormat.ARGB32,24){sRGB=true, msaaSamples=cam.allowMSAA && urp?urp.msaaSampleCount:1};
            desc.msaaSamples=SystemInfo.GetRenderTextureSupportedMSAASampleCount(desc);
            var rt=RenderTexture.GetTemporary(desc);
            var resolved=desc.msaaSamples>1?RenderTexture.GetTemporary(width,height,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB):rt;
            var pixel=new Texture2D(1,1,TextureFormat.RGBA32,false);
            var request=new RenderPipeline.StandardRequest{destination=rt};
            try{
                cam.targetTexture=rt;
                int perStation=0;
                var visible=tested.Where(r=>GeometryUtility.TestPlanesAABB(GeometryUtility.CalculateFrustumPlanes(cam),r.bounds)).Select(r=>r.name);
                string env=Path.Combine(dir,Places[view]+"-environment.txt");
                File.WriteAllLines(env,new[]{
                    "utc "+DateTime.UtcNow.ToString("O",CI),"scene "+path,"station "+s+" "+Places[view],"GameView target "+width+"x"+height,
                    "scene camera "+cam.name+" FOV "+cam.fieldOfView+" position "+cam.transform.position.ToString("F3")+" rotation "+cam.transform.rotation.ToString("F4"),
                    "quality "+QualitySettings.names[QualitySettings.GetQualityLevel()]+"; colour space "+QualitySettings.activeColorSpace+"; camera HDR "+cam.allowHDR+"; target ARGB32 sRGB; near/far "+cam.nearClipPlane+"/"+cam.farClipPlane+"; target MSAA "+desc.msaaSamples,
                    "renderer "+(urp?urp.name:"?")+"; URP render scale "+(urp?urp.renderScale:0)+"; camera post "+cam.GetUniversalAdditionalCameraData().renderPostProcessing+"; vSync setting "+QualitySettings.vSyncCount,
                    "unity "+Application.unityVersion+"; OS "+SystemInfo.operatingSystem,"graphics "+SystemInfo.graphicsDeviceName+"; API "+SystemInfo.graphicsDeviceVersion+"; VRAM MiB "+SystemInfo.graphicsMemorySize,
                    "cpu "+SystemInfo.processorType+"; logical cores "+SystemInfo.processorCount+"; RAM MiB "+SystemInfo.systemMemorySize,
                    "static renderers toggled "+string.Join(" | ",tested.Select(r=>r.name)),"enabled bounds within frustum "+string.Join(" | ",visible),
                    "Edit Mode. Original race camera, fixed default GR86 chase position, no car, HUD, AI, player, runtime drones or rain spray. Both city states use clear night shaders and identical baked reflection tables. Renderer toggle executed outside timer.",
                    "Each observation times one URP StandardRequest plus optional MSAA resolve and a synchronous one-pixel centre readback. ReadPixels without Apply. Renders submitted serially without presentation. These are wall durations, not GPU timestamps or interactive frame rate.",
                    "3 warm-up pairs per invocation; 12 measured pairs per station; order alternates AB / BA; median and linear-interpolated P95; interval excludes setup and CSV writes."
                });
                for(int j=-WarmPairs;j<Pairs-completed;j++){
                    int pair=(j<0?j+WarmPairs:completed+j)+1;
                    for(int slot=0;slot<2;slot++){
                        bool firstOn=((pair+view)%2)==0;
                        bool on=slot==0?firstOn:!firstOn;
                        foreach(var r in tested)r.enabled=on;
                        long begin=Stopwatch.GetTimestamp();
                        RenderPipeline.SubmitRenderRequest(cam,request);
                        long submitted=Stopwatch.GetTimestamp();
                        if(resolved!=rt)rt.ResolveAntiAliasedSurface(resolved);
                        RenderTexture.active=resolved;
                        pixel.ReadPixels(new Rect(width/2,height/2,1,1),0,0,false);
                        long done=Stopwatch.GetTimestamp();
                        rows.Add(string.Join(",",track,s,Places[view],j<0?"warm":"measure",pair,firstOn?"BA":"AB",slot+1,on?"on":"off",width,height,F(MS(submitted-begin)),F(MS(done-submitted)),F(MS(done-begin))));
                    }
                    if(j>=0)perStation++;
                    if(j>=0 && wall.Elapsed.TotalSeconds>=35)break;
                }
                File.WriteAllLines(file,new[]{Header}.Concat(rows));
                return Places[view]+" "+(completed+perStation)+"/"+Pairs+"; "+width+"x"+height+"; "+F(wall.Elapsed.TotalSeconds)+" sec";
            }finally{
                cam.targetTexture=null;RenderTexture.active=prevRT;
                Object.DestroyImmediate(pixel);if(resolved!=rt)RenderTexture.ReleaseTemporary(resolved);RenderTexture.ReleaseTemporary(rt);
                foreach(var r in tested)r.enabled=true;
            }
        }finally{
            ShaderUtil.allowAsyncCompilation=async;SceneManager.SetActiveScene(old);EditorSceneManager.CloseScene(scene,true);
            for(int i=0;i<oldTex.Length;i++)Shader.SetGlobalTexture(ChangedTextures[i],oldTex[i]);
            for(int i=0;i<oldVec.Length;i++)Shader.SetGlobalVector(ChangedVectors[i],oldVec[i]);
            for(int i=0;i<oldFloat.Length;i++)Shader.SetGlobalFloat(ChangedFloats[i],oldFloat[i]);
            RenderTexture.active=prevRT;
        }
    }
    static double Quantile(IEnumerable<double> values,double q){
        var a=values.OrderBy(v=>v).ToArray();double index=(a.Length-1)*q;int lower=(int)index;
        return a[lower]+(a[Math.Min(lower+1,a.Length-1)]-a[lower])*(index-lower);
    }
    public static string Summarise(string run){
        var dir=DirectoryFor(run);
        var raw=new List<string>{Header};
        var summary=new List<string>{"track,station,landmark,width,height,pairs,off_median_ms,on_median_ms,off_p95_ms,on_p95_ms,paired_delta_median_ms,paired_delta_p95_ms"};
        foreach(string place in Places){
            var lines=File.ReadAllLines(Path.Combine(dir,place+".csv")).Skip(1).ToArray();raw.AddRange(lines);
            var set=lines.Select(l=>l.Split(',')).Where(x=>x[3]=="measure").ToArray();
            var pair=set.GroupBy(x=>int.Parse(x[4],CI)).ToArray();
            if(set.Length!=Pairs*2 || pair.Length!=Pairs || pair.Any(g=>g.Select(x=>x[7]).Distinct().Count()!=2))
                throw new InvalidOperationException("Incomplete pairs at "+place);
            var off=set.Where(x=>x[7]=="off").Select(x=>double.Parse(x[12],CI));var on=set.Where(x=>x[7]=="on").Select(x=>double.Parse(x[12],CI));
            var d=pair.Select(g=>double.Parse(g.Single(x=>x[7]=="on")[12],CI)-double.Parse(g.Single(x=>x[7]=="off")[12],CI));
            var first=set[0];
            summary.Add(string.Join(",",first[0],first[1],first[2],first[8],first[9],Pairs,F(Quantile(off,.5)),F(Quantile(on,.5)),F(Quantile(off,.95)),F(Quantile(on,.95)),F(Quantile(d,.5)),F(Quantile(d,.95))));
        }
        File.WriteAllLines(Path.Combine(dir,"all-frames.csv"),raw);File.WriteAllLines(Path.Combine(dir,"summary.csv"),summary);
        return string.Join("\n",summary);
    }
}
