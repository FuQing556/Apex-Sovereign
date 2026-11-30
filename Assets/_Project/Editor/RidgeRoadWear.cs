using UnityEditor;
using UnityEngine;

namespace Apex.Editor {
public static class RidgeRoadWear {
    const string Folder="Assets/_Project/Tracks/RidgeArt/";
    public static void Refresh(){
        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(Folder+"Ridge surface UV.asset");
        var material=AssetDatabase.LoadAssetAtPath<Material>(Folder+"Materials/Ridge aggregate.mat");
        if(!mesh || !material)throw new System.InvalidOperationException("Missing ridge road render assets");
        Bake(mesh);Configure(material);AssetDatabase.SaveAssets();
    }
    public static void Configure(Material material){
        material.shader=AssetDatabase.LoadAssetAtPath<Shader>(Folder+"Circuit asphalt.shader");
        material.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"Circuit asphalt.jpg"));
        material.SetTexture("_BumpMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"AggregateNormal.png"));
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
        for(int i=0;i<n;i++){
            for(int j=0;j<4;j++){
                var pos=vertices[4*i+j];
                coordinates[4*i+j]=new Vector2(Vector3.Dot(pos-stations[i],lateral[i]),Vector3.Dot(pos-middle[i],lateral[i])/width[i]);
            }
        }
        mesh.uv2=coordinates;EditorUtility.SetDirty(mesh);
    }
}
}
