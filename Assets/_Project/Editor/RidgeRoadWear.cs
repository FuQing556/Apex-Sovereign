using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Apex.Editor {
public static class RidgeRoadWear {
    const string Folder="Assets/_Project/Tracks/RidgeArt/";
    // Distance along the circuit, repaired length/2, lateral centre as a fraction
    // of half the road width, and repaired width/2 (metres).
    static readonly Vector4[] Repairs={
        new(49,7,-.39f,2.7f),new(193,11,.44f,3.2f),new(327,8,-.59f,2.15f),
        new(555,13,.13f,3.65f),new(704,6.5f,.64f,2.2f),new(923,9,-.27f,3.1f),
        new(1138,7,.52f,2.55f),new(1371,10,-.58f,2.35f),
    };
    public static void Refresh(){
        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(Folder+"Ridge surface UV.asset");
        var material=AssetDatabase.LoadAssetAtPath<Material>(Folder+"Materials/Ridge aggregate.mat");
        if(!mesh || !material)throw new System.InvalidOperationException("Missing ridge road render assets");
        Bake(mesh);Configure(material);RefreshShoulder();
        var kerbs=AssetDatabase.LoadAssetAtPath<Mesh>(Folder+"Precast mountain kerbs.asset");
        if(kerbs){
            kerbs.uv2=Skyline(kerbs.vertices);
            EditorUtility.SetDirty(kerbs);
        }
        AssetDatabase.SaveAssets();
    }
    public static void RefreshShoulder(){
        BakeShoulder(AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Project/Tracks/RidgeRoadbed.asset"));
    }
    public static Material VergeMaterial(){
        string path=Folder+"Materials/Mountain track verge.mat";
        var material=AssetDatabase.LoadAssetAtPath<Material>(path);
        Shader shader=AssetDatabase.LoadAssetAtPath<Shader>(Folder+"Track verge.shader");
        if(!material){material=new Material(shader);AssetDatabase.CreateAsset(material,path);}
        material.shader=shader;
        var meadow=AssetDatabase.LoadAssetAtPath<Material>(Folder+"Materials/Meadow.mat");
        material.SetTexture("_Turf",meadow.GetTexture("_BaseMap"));
        material.SetTexture("_Aggregate",AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"Circuit asphalt.jpg"));
        EditorUtility.SetDirty(material);
        return material;
    }
    public static void InstallKerbs(Circuit course){
        var surface=course.transform.Find("Road and kerbs").GetComponent<MeshFilter>().sharedMesh;
        var vertices=surface.vertices;
        int n=vertices.Length/4;
        var points=new List<Vector3>();var distances=new List<Vector2>();
        var types=new List<Vector2>();var triangles=new List<int>();
        for(int side=0;side<2;side++){
            int inside=side==0?1:2, outside=side==0?0:3;
            int block=0;
            for(int i=0;i<n;i++){
                int next=(i+1)%n;
                var a=vertices[i*4+inside];var b=vertices[next*4+inside];
                var outerA=vertices[i*4+outside];var outerB=vertices[next*4+outside];
                float length=Vector3.Distance(a,b);
                int pieces=Mathf.Max(1,Mathf.RoundToInt(length/1.85f));
                for(int part=0;part<pieces;part++,block++){
                    int start=points.Count;
                    float kind=block%5==0?1:2;
                    for(int end=0;end<2;end++){
                        float t=(part+end)/(float)pieces;
                        var inner=Vector3.Lerp(a,b,t);var outer=Vector3.Lerp(outerA,outerB,t);
                        void Vertex(float across,float rise){
                            points.Add(Vector3.LerpUnclamped(inner,outer,across)+Vector3.up*rise);
                            distances.Add(new Vector2(end,1-end)*length/pieces);
                            types.Add(new Vector2(across,kind));
                        }
                        Vertex(0,.009f);Vertex(.15f,.024f);Vertex(.84f,.055f);
                        Vertex(.99f,.040f);Vertex(1.015f,-.015f);
                    }
                    for(int face=0;face<4;face++){
                        int p=start+face,q=p+1,r=p+5,s=r+1;
                        if(side==0)triangles.AddRange(new[]{p,q,r,q,s,r});
                        else triangles.AddRange(new[]{p,r,q,q,r,s});
                    }
                }
            }
        }
        string path=Folder+"Precast mountain kerbs.asset";
        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(!mesh){mesh=new Mesh();AssetDatabase.CreateAsset(mesh,path);}
        mesh.Clear();mesh.name="Precast mountain kerbs";mesh.SetVertices(points);
        mesh.SetUVs(0,distances);mesh.uv2=Skyline(points.ToArray());mesh.SetUVs(2,types);
        mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        const string name="Precast mountain kerbs";
        var node=course.transform.Find(name);
        if(!node){node=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer)).transform;node.SetParent(course.transform,false);}
        node.GetComponent<MeshFilter>().sharedMesh=mesh;
        node.GetComponent<MeshRenderer>().sharedMaterial=VergeMaterial();
        // Keep the four-vertex section layout for road tools and the full contact ribbon
        // for tyres. Only the flat painted faces under the new coping lose their draws.
        var visual=AssetDatabase.LoadAssetAtPath<Mesh>(Folder+"Ridge surface UV.asset");
        if(visual && visual==surface){
            visual.SetTriangles(System.Array.Empty<int>(),1);
            visual.SetTriangles(System.Array.Empty<int>(),2);
            EditorUtility.SetDirty(visual);
        }
    }
    public static void BakeShoulder(Mesh mesh){
        mesh.uv2=Skyline(mesh.vertices);
        int count=mesh.vertexCount/10;
        var across=new Vector2[mesh.vertexCount];
        // Sweep writes each face as its own strip of station pairs. The
        // visible shoulders are the first and last faces, in reverse order.
        for(int i=0;i<2*count;i++){
            across[i]=new Vector2(i%2,0);
            across[8*count+i]=new Vector2(1-i%2,0);
        }
        mesh.uv3=across;
        EditorUtility.SetDirty(mesh);
    }
    static Vector2[] Skyline(Vector3[] vertices){
        using var survey=System.IO.File.OpenRead("毕设资料/04-赛道设计/山脊美术/road_sky.bin");
        using var reader=new System.IO.BinaryReader(survey);
        if(new string(reader.ReadChars(4))!="RSH1")throw new System.IO.InvalidDataException("Invalid Ridge horizon survey");
        int nx=reader.ReadInt32(), nz=reader.ReadInt32();
        float originX=reader.ReadSingle(), originZ=reader.ReadSingle(), spacing=reader.ReadSingle();
        var samples=reader.ReadBytes(checked(nx*nz*2));
        if(samples.Length!=nx*nz*2)throw new System.IO.EndOfStreamException("Incomplete Ridge horizon survey");
        Vector2 At(int x,int z){
            int i=(x*nz+z)*2;
            return new Vector2(samples[i],samples[i+1])*(1f/255);
        }
        var horizon=new Vector2[vertices.Length];
        for(int i=0;i<vertices.Length;i++){
            float x=Mathf.Clamp((vertices[i].x-originX)/spacing,0,nx-1);
            float z=Mathf.Clamp((vertices[i].z-originZ)/spacing,0,nz-1);
            int a=Mathf.Min(Mathf.FloorToInt(x),nx-2), b=Mathf.Min(Mathf.FloorToInt(z),nz-2);
            horizon[i]=Vector2.Lerp(Vector2.Lerp(At(a,b),At(a+1,b),x-a),
                                    Vector2.Lerp(At(a,b+1),At(a+1,b+1),x-a),z-b);
        }
        return horizon;
    }
    public static void Configure(Material material){
        material.shader=AssetDatabase.LoadAssetAtPath<Shader>(Folder+"Circuit asphalt.shader");
        material.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"Ridge worn chip and roughness.png"));
        material.SetTexture("_WeatherMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"Ridge binder weathering.jpg"));
        material.SetTexture("_BumpMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"Ridge worn chip normals.png"));
        EditorUtility.SetDirty(material);
    }
    // Each ring crosses both kerbs and both asphalt edges. Fit a smooth illustrative rubber line
    // through the available carriageway, and bake signed lateral distances in metres into UV2.
    public static void Bake(Mesh mesh){
        var vertices=mesh.vertices;
        int n=vertices.Length/4;
        if(n<3 || n*4!=vertices.Length)throw new System.ArgumentException("Unexpected ridge road mesh");
        var middle=new Vector3[n];var lateral=new Vector3[n];var width=new float[n];
        var stations=new Vector3[n];var nextStations=new Vector3[n];var coordinates=new Vector2[vertices.Length];
        for(int i=0;i<n;i++){
            var left=vertices[4*i+1];var right=vertices[4*i+2];
            middle[i]=stations[i]=(left+right)*.5f;
            lateral[i]=(right-left).normalized;width[i]=Vector3.Distance(left,right)*.5f;
        }
        for(int pass=0;pass<160;pass++){
            for(int i=0;i<n;i++){
                int prev=(i+n-1)%n,next=(i+1)%n;
                float a=Vector3.Distance(middle[prev],middle[i]),b=Vector3.Distance(middle[i],middle[next]);
                var chord=Vector3.Lerp(stations[prev],stations[next],a/Mathf.Max(.01f,a+b));
                float limit=Mathf.Max(.1f,width[i]-2.25f);
                float move=Mathf.Clamp(Vector3.Dot(chord-middle[i],lateral[i]),-limit,limit);
                nextStations[i]=middle[i]+lateral[i]*move;
            }
            var swap=stations;stations=nextStations;nextStations=swap;
        }
        float distance=0;
        var service=new Vector2[vertices.Length];
        for(int i=0;i<n;i++){
            if(i>0) distance+=Vector3.Distance(middle[i-1],middle[i]);
            var repair=Repairs[0];
            foreach(var candidate in Repairs)
                if(Mathf.Abs(distance-candidate.x)<Mathf.Abs(distance-repair.x))repair=candidate;
            for(int j=0;j<4;j++){
                var pos=vertices[4*i+j];
                float across=Vector3.Dot(pos-middle[i],lateral[i]);
                coordinates[4*i+j]=new Vector2(Vector3.Dot(pos-stations[i],lateral[i]),across/width[i]);
                service[4*i+j]=new Vector2(Mathf.Min(12,Mathf.Abs(distance-repair.x)-repair.y),
                    (across-repair.z*width[i])/repair.w);
            }
        }
        mesh.uv2=coordinates;mesh.uv3=service;mesh.uv4=Skyline(vertices);EditorUtility.SetDirty(mesh);
    }
}
}
