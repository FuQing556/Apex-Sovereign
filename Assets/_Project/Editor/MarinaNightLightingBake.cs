using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Apex.Editor {
public static class MarinaNightLightingBake {
    const string Folder="Assets/_Project/Tracks/MarinaBay";
    const string ScenePath="Assets/_Project/Scenes/MarinaBay.unity";
    const string Night="Apex/Marina Night";
    static Texture2D Source(string path) {
        var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if(!texture)throw new InvalidOperationException("Missing Marina art: "+path);
        return texture;
    }
    static Material Artwork(string name,float surface,string image) {
        var m=MarinaBayBuilder.MaterialAt(name,Night,surface);
        m.SetTexture("_Artwork",Source(Folder+"/"+image+".png"));EditorUtility.SetDirty(m);
        return m;
    }
    internal static void FinishStreet(Transform district,string folder,Material glass,MarinaNightFrontage fronts) {
        var course=district.GetComponentInParent<Circuit>();
        var city=MarinaBayBuilder.MaterialAt("City night",Night);
        var primary=Artwork("Blue hologram",3,"High tide billboard");
        var orange=Artwork("Nightshift racing display",4,"Nightshift billboard");
        var shop=Artwork("Quay arcade windows",6,"Quay storefronts");
        var blade=Artwork("Night market projecting signs",7,"Neon blades");
        var asphalt=MarinaBayBuilder.MaterialAt("Track at night",Night,1);
        asphalt.SetTexture("_Aggregate",Source(folder+"/Street aggregate.png"));
        asphalt.SetTexture("_AsphaltRelief",Source(folder+"/Street aggregate relief.png"));
        asphalt.SetTexture("_WearSurvey",MarinaRoadSurfaceBake.Bake(course,folder));
        EditorUtility.SetDirty(asphalt);
        glass.SetTexture("_OfficeWindows",Source(folder+"/Night offices.png"));EditorUtility.SetDirty(glass);
        MarinaCurtainWallBake.Install(course,glass);
        MarinaBarrierBake.Install(course);
        fronts.Save(folder,district,city,glass,shop,blade,orange);
        AddPitFrontage(course,district,city,primary,orange,fronts.emitters);
        MarinaSkylineBake.Build(course,district,folder,city,glass);
        var media=Artwork("Harbour media festival",8,"Festival media facades");
        MarinaMediaFacades.Install(course,district,folder,glass,city,media,asphalt,fronts.emitters);
        // Both banks of large screens were already part of the circuit and have a quad per display.
        foreach(var filter in course.GetComponentsInChildren<MeshFilter>()) {
            if(filter.name!="Animated blue advertising screens" && filter.name!="Race broadcast - LED walls")continue;
            bool warm=filter.name.StartsWith("Race broadcast",StringComparison.Ordinal);
            filter.GetComponent<MeshRenderer>().sharedMaterial=warm?orange:media;
            if(!warm)MarinaMediaFacades.Broadcast(filter.sharedMesh);
            var vertices=filter.sharedMesh.vertices;
            for(int v=0;v+3<vertices.Length;v+=4){
                var centre=filter.transform.TransformPoint((vertices[v]+vertices[v+2])*.5f);
                fronts.emitters.Add(new Vector4(centre.x,centre.y,centre.z,warm?5:3));
            }
        }
        var receiver=course.transform.Find("Grand Prix asphalt").GetComponent<MeshRenderer>();
        receiver.receiveShadows=true;
        var fill=course.transform.Find("Cool night fill").GetComponent<Light>();
        fill.color=new Color(.63f,.74f,1); fill.intensity=.35f;
        fill.shadows=LightShadows.Soft;fill.shadowStrength=.82f;
        RenderSettings.ambientMode=AmbientMode.Trilight;
        RenderSettings.ambientSkyColor=new Color(.19f,.255f,.39f);
        RenderSettings.ambientEquatorColor=new Color(.105f,.14f,.225f);
        RenderSettings.ambientGroundColor=new Color(.040f,.059f,.103f);
        var sky=RenderSettings.skybox;
        sky.SetTexture("_CloudDecks",Source(folder+"/Harbour cloud decks.png"));EditorUtility.SetDirty(sky);
        var floods=course.GetComponent<MarinaFloodlights>();
        InstallPromenadeLights(course,district,city,fronts.emitters,floods.fixtures);
        MarinaAtmosphereBake.Install(course,district,city,folder);
        MarinaLandmarkLighting.AddGroundSources(course,fronts.emitters);
        floods.signs=fronts.emitters.ToArray();floods.roadSurface=asphalt;BakeField(floods);floods.BindLighting();
        EditorUtility.SetDirty(floods);
        MarinaMediaLandmark.Install(course);
        MarinaTracksideWorkshops.Install(course);
        MarinaPatrolBake.Install(course);
        CircuitReflectionBake.Install(course,false,"MarinaBay");
    }
    static void InstallPromenadeLights(Circuit course,Transform district,Material city,List<Vector4> sources,Vector3[] poles) {
        var fittings=new MarinaGeometry();
        var streets=new MarinaStreets();
        var line=course.mapCenterline;
        for(int i=0;i<poles.Length;i++){
            int station=MarinaStreets.Nearest(line,poles[i]);
            bool market=station>=390 && station<=745;
            bool promenade=station>=1140 && station<=1410;
            if(!market && !promenade)continue;
            var forward=MarinaStreets.Forward(line,station);
            var outward=Vector3.Cross(Vector3.up,forward);
            float side=Mathf.Sign(Vector3.Dot(poles[i]-line[station],outward));
            // Leave the seaward side open. On the commercial street the two banks
            // pick up different colours from the venues further along the block.
            if(promenade && side>0 || market && i%5==0)continue;
            outward*=side;
            var pole=line[station]+outward*(streets.Width(line[station])*.5f+1);
            var centre=pole+forward*.24f+Vector3.up*5.3f;
            bool rose=promenade?i%8<4:side<0;
            int family=rose?4:3,colour=rose?0xff559a:0x68e7ff;
            if(market && station>570 && station<670){family=rose?7:6;colour=rose?0xa17ae9:0x38cdbc;}
            fittings.Box(centre,.42f,3.5f,.36f,0x293342,forward);
            for(int end=-1;end<=1;end+=2){
                var socket=centre+Vector3.up*(end*1.62f);
                fittings.Beam(socket-outward*.24f,socket+outward*.24f,.13f,0x657486);
            }
            fittings.Box(centre-outward*.22f,.085f,2.98f,.27f,colour,forward);
            fittings.Box(centre-forward*.20f-outward*.085f,.18f,2.98f,.06f,colour,forward);
            sources.Add(new Vector4(centre.x,centre.y,centre.z,family));
        }
        fittings.Save(Folder,"Festival promenade mast luminaires",district,city);
    }
    static void AddPitFrontage(Circuit course,Transform root,Material city,Material blue,Material red,List<Vector4> sources) {
        var structure=new MarinaGeometry();var cold=new MarinaGeometry();var warm=new MarinaGeometry();
        var gate=course.gates[0];var f=gate.forward;var r=gate.right;var up=Vector3.up;
        var face=gate.position-r*21.65f;
        for(int i=-4;i<=4;i++) {
            var p=face+f*(i*23.8f)+up*8.64f;
            var along=f*10.75f;var y=up*1.56f;
            var g=i%3==0?warm:cold;
            g.Quad(p-along-y,p-along+y,p+along+y,p+along-y,0xffffff,0,1);
            var floor=p-up*5.72f;
            for(int j=-1;j<=1;j++) {
                var q=floor+f*(j*6.7f);
                structure.Box(q,.43f,5.66f,.42f,0x525c6a,f);
                structure.Box(q+r*.23f,.065f,5.28f,.23f,i%3==0?0xffca80:0x68e7ff,f);
            }
            sources.Add(new Vector4(p.x,p.y,p.z,i%3==0?5:3));
        }
        // The upper leaves of the grandstand are deliberately open; these screens face oncoming cars.
        foreach(int side in new[]{-1,1}) {
            float along=side==1?57:-57;
            var basePos=gate.position+f*along+r*(side==1?15.8f:-15.85f);
            float h=11.7f,w=5.6f;
            var frame=basePos+up*h;
            structure.Box(basePos+up*5f,.62f,10,1.2f,0x384456,f);
            structure.Box(frame,w,5.0f,.63f,0x232b39,f);
            var q=frame-f*.33f;
            var screen=side==1?cold:warm;
            screen.Quad(q-r*(w*.5f-.14f)-up*2.35f,q-r*(w*.5f-.14f)+up*2.35f,
                        q+r*(w*.5f-.14f)+up*2.35f,q+r*(w*.5f-.14f)-up*2.35f,0xffffff,0,1);
            structure.Box(q-up*2.58f,w-.1f,.12f,.9f,side==1?0x68e7ff:0xffca80,f);
            sources.Add(new Vector4(q.x,q.y,q.z,side==1?3:5));
        }
        structure.Save(Folder,"Pit street gantries and light columns",root,city);
        cold.Save(Folder,"Pit waterfront night festival screens",root,blue);
        warm.Save(Folder,"Pit Nightshift campaign screens",root,red);
    }
    internal static Texture2D AssetTexture(string title,int w,int h,TextureFormat format,Color[] pixels,FilterMode filter) {
        string path=Folder+"/"+title+".asset";
        var t=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        bool create=!t;
        if(create)t=new Texture2D(w,h,format,false,true){name=title};
        else if(t.width!=w || t.height!=h || t.format!=format)t.Reinitialize(w,h,format,false);
        t.wrapMode=TextureWrapMode.Clamp;t.filterMode=filter;t.SetPixels(pixels);t.Apply(false,false);
        if(create)AssetDatabase.CreateAsset(t,path);else EditorUtility.SetDirty(t);
        return t;
    }
    static Color Spectrum(int code) {
        switch(code) {
        case 2:return new Color(1,.66f,.36f);
        case 3:case 11:return new Color(.015f,.84f,1);
        case 4:case 12:return new Color(1,.045f,.31f);
        case 5:return new Color(1,.32f,.055f);
        case 6:return new Color(.013f,1,.48f);
        case 7:return new Color(.41f,.075f,1);
        case 8:return new Color(.037f,.31f,1);
        default:return new Color(.67f,.83f,1);
        }
    }
    internal static void BakeField(MarinaFloodlights rig) {
        var lamps=rig.fixtures;
        if(lamps==null || lamps.Length<4)throw new InvalidOperationException("No floodlights in Marina scene.");
        int lutWidth=Mathf.NextPowerOfTwo(lamps.Length);
        var table=new Color[lutWidth*3];var bounds=new Bounds(lamps[0],Vector3.zero);
        for(int i=0;i<lamps.Length;i++){
            var p=lamps[i];bounds.Encapsulate(p);table[i]=new Color(p.x,p.y,p.z,i%9<3?2:1);
            float nearest=float.MaxValue,second=float.MaxValue;int a=-1,b=-1;
            for(int j=0;j<rig.signs.Length;j++){
                float sq=(p-(Vector3)rig.signs[j]).sqrMagnitude;
                if(sq<nearest){nearest=sq;a=j;}
            }
            // Adjacent modules on one shop sign describe one source in a wet-road reflection.
            // Give the other lookup a different visible fixture whenever one is nearby.
            if(a>=0)for(int j=0;j<rig.signs.Length;j++){
                if(((Vector3)rig.signs[a]-(Vector3)rig.signs[j]).sqrMagnitude<12*12)continue;
                float sq=(p-(Vector3)rig.signs[j]).sqrMagnitude;
                if(sq<second){second=sq;b=j;}
            }
            if(a>=0)table[lutWidth+i]=(Color)rig.signs[a];
            if(b>=0)table[2*lutWidth+i]=(Color)rig.signs[b];
        }
        foreach(Vector4 source in rig.signs)bounds.Encapsulate((Vector3)source);
        bounds.Expand(new Vector3(116,0,116));
        rig.positions=AssetTexture("Night fixture reflection lookup",lutWidth,3,TextureFormat.RGBAFloat,table,FilterMode.Point);
        const float metres=2;
        var origin=bounds.min;
        int width=Mathf.CeilToInt(bounds.size.x/metres),height=Mathf.CeilToInt(bounds.size.z/metres);
        var pixels=new Color[width*height];
        void Splat(Vector3 p,int family,float reach,float power){
            var colour=Spectrum(family);
            float rx=(p.x-origin.x)/metres,rz=(p.z-origin.z)/metres;
            int radius=Mathf.CeilToInt(reach/metres);
            for(int z=Mathf.Max(0,(int)rz-radius);z<Mathf.Min(height,(int)rz+radius+1);z++) {
                for(int x=Mathf.Max(0,(int)rx-radius);x<Mathf.Min(width,(int)rx+radius+1);x++) {
                    float dx=(x+.5f-rx)*metres,dz=(z+.5f-rz)*metres;
                    float sq=dx*dx+dz*dz;
                    float cut=Mathf.Max(0,1-sq/(reach*reach));
                    float attenuation=cut*cut/(1+sq/(p.y*p.y+46));
                    pixels[z*width+x]+=colour*(.5f*power*attenuation);
                }
            }
        }
        for(int i=0;i<lamps.Length;i++)Splat(lamps[i],i%9<3?2:1,28,1.04f);
        foreach(var sign in rig.signs){
            int family=Mathf.RoundToInt(sign.w);
            // Bridge projectors point into the truss. Only scattered light reaches the deck.
            if(family==11 || family==12){Splat((Vector3)sign,family,24,.76f);continue;}
            bool neon=family==3 || family==4 || family>=6;
            // A shop window or a low bollard lights its own pavement. The higher
            // billboards reach further across the carriageway.
            float elevation=Mathf.InverseLerp(4,15,sign.y);
            float reach=neon?Mathf.Lerp(17,34,elevation):Mathf.Lerp(15,29,elevation);
            float power=neon?Mathf.Lerp(1.40f,2.15f,elevation):Mathf.Lerp(1.0f,1.65f,elevation);
            Splat((Vector3)sign,family,reach,power);
        }
        // Integer station in alpha, read unfiltered by the lacquer shader. The same
        // world texel selects nearby emitters for every car regardless of camera position.
        var route=rig.GetComponent<Circuit>().mapCenterline;
        var nearestStationDistance=new float[pixels.Length];
        const float corridor=40;
        for(int i=0;i<pixels.Length;i++){pixels[i].a=0;nearestStationDistance[i]=corridor*corridor;}
        int radiusTexels=Mathf.CeilToInt(corridor/metres);
        for(int station=0;station<route.Length;station++){
            float rx=(route[station].x-origin.x)/metres,rz=(route[station].z-origin.z)/metres;
            for(int z=Mathf.Max(0,(int)rz-radiusTexels);z<=Mathf.Min(height-1,(int)rz+radiusTexels);z++)
                for(int x=Mathf.Max(0,(int)rx-radiusTexels);x<=Mathf.Min(width-1,(int)rx+radiusTexels);x++){
                    float dx=(x+.5f-rx)*metres,dz=(z+.5f-rz)*metres;
                    float square=dx*dx+dz*dz;int texel=z*width+x;
                    if(square>=nearestStationDistance[texel])continue;
                    nearestStationDistance[texel]=square;pixels[texel].a=station+1;
                }
        }
        // HDR preserves the hue where several illuminated storefronts overlap.
        rig.irradiance=AssetTexture("Marina practical light field",width,height,TextureFormat.RGBAHalf,pixels,FilterMode.Bilinear);
        rig.fieldUV=new Vector4(origin.x,origin.z,1/(width*metres),1/(height*metres));
    }
    [MenuItem("Apex/Maps/Refresh Marina night architecture and lighting")]
    public static void Refresh() {
        if(EditorApplication.isPlaying)throw new InvalidOperationException("Use Edit Mode to refresh Marina Bay.");
        var previous=SceneManager.GetActiveScene();var existing=SceneManager.GetSceneByPath(ScenePath);
        if(existing.isLoaded && existing.isDirty)throw new InvalidOperationException("Save pending Marina scene edits before refreshing.");
        bool opened=!existing.isLoaded;
        var scene=opened?EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Additive):existing;
        try{
            SceneManager.SetActiveScene(scene);
            var course=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Circuit>()).Single();
            var old=course.transform.Find("Marina city districts");
            if(old)UnityEngine.Object.DestroyImmediate(old.gameObject);
            MarinaPalmBake.Install(course.transform);
            var map=new MarinaStreets();var river=new MarinaRiver(map);
            var harbour=course.transform.Find("Race night - streets and harbour");
            var city=MarinaBayBuilder.MaterialAt("City night",Night);
            new MarinaHarbour(map,river,harbour,Folder,city).Build();
            var district=MarinaBayBuilder.MaterialAt("City district architecture","Apex/Marina District");
            new MarinaCityDistricts(map,river,course.transform,Folder,district).Build();
            EditorSceneManager.MarkSceneDirty(scene);
            if(!EditorSceneManager.SaveScene(scene))throw new InvalidOperationException("Failed saving MarinaBay.");
            AssetDatabase.SaveAssets();
        }finally{
            if(previous.IsValid() && previous.isLoaded)SceneManager.SetActiveScene(previous);
            if(opened)EditorSceneManager.CloseScene(scene,true);
        }
    }
}
}
