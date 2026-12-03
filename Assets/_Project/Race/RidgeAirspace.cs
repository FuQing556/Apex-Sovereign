using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Apex {
// The valley owns the wind and flight paths, independent of the driving camera.
[DisallowMultipleComponent]
public sealed class RidgeAirspace : MonoBehaviour {
    public Material cloudMaterial, birdMaterial, shelfMaterial;
    public Material fixtureMetal, fixtureLens;
    Mesh banks, birds, shelf;
    RidgeCourseLighting courseLighting;
    RidgeBirdFlights flights;
    float lampStrength=1;

    void Start(){
        LightTrailFixtures();
        if(fixtureMetal && fixtureLens && TryGetComponent<Circuit>(out var circuit)){
            courseLighting=gameObject.AddComponent<RidgeCourseLighting>();
            courseLighting.Install(circuit,fixtureMetal,fixtureLens);
            courseLighting.SetStrength(lampStrength);
        }
        if(cloudMaterial){banks=RidgeCloudField.Build();Install(banks,cloudMaterial);}
        if(shelfMaterial){shelf=CloudShelf();Install(shelf,shelfMaterial);}
        if(birdMaterial){birds=Birds();flights=new RidgeBirdFlights(Install(birds,birdMaterial));}
    }

    public void SetCourseLampStrength(float strength){
        lampStrength=strength;
        if(courseLighting)courseLighting.SetStrength(strength);
    }

    void LightTrailFixtures(){
        var scenery=transform.Find("山谷围场");
        if(!scenery)return;
        foreach(var name in new[]{"Pavilion pendant lantern","Chamber service lantern"}){
            var fixture=scenery.Find(name);
            if(!fixture || !fixture.TryGetComponent<MeshRenderer>(out var lens))continue;
            // The baked vertices are in terrain coordinates. The mesh origin is common to the whole valley.
            var holder=new GameObject(name+" light");
            holder.transform.SetParent(fixture,false);
            holder.transform.position=lens.bounds.center;
            var light=holder.AddComponent<Light>();
            light.type=LightType.Point;
            light.color=new Color(1f,.64f,.32f);
            // The gallery lamp pools light on the entrance ledge. Its six
            // metres leave the turn into the inner chamber in shadow.
            bool inChamber=name=="Chamber service lantern";
            light.range=inChamber?6f:7f;
            light.intensity=inChamber?21f:2.4f;
            light.shadows=LightShadows.None;
        }
    }

    void LateUpdate(){flights?.Update(Time.timeSinceLevelLoad);}

    MeshRenderer Install(Mesh mesh,Material material){
        var node=new GameObject(mesh.name);
        node.transform.SetParent(transform,false);
        node.AddComponent<MeshFilter>().sharedMesh=mesh;
        var renderer=node.AddComponent<MeshRenderer>();
        renderer.sharedMaterial=material;
        renderer.shadowCastingMode=ShadowCastingMode.Off;
        renderer.receiveShadows=false;
        renderer.lightProbeUsage=LightProbeUsage.Off;
        renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
        renderer.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
        renderer.allowOcclusionWhenDynamic=false;
        return renderer;
    }

    static Mesh Birds(){
        // A folded primaries edge, a forward head, and a fanned tail keep the
        // silhouette recognisable as the flock banks across a bright patch of sky.
        var vertices=new List<Vector3>();
        var wing=new List<Vector2>();
        var triangles=new List<int>();
            for(int bird=0;bird<12;bird++){
                int first=vertices.Count;
                void Vertex(float x,float y,float z,float flex){
                    float span=.86f+.04f*(bird*5%8);
                    vertices.Add(new Vector3(x*span,y,z));wing.Add(new Vector2(flex,bird));
                }
                void Face(int a,int b,int c){triangles.Add(first+a);triangles.Add(first+b);triangles.Add(first+c);}
                Vertex(0,.04f,.39f,0);Vertex(-.095f,0,.10f,0);Vertex(.095f,0,.10f,0);
                Vertex(-.135f,0,-.38f,0);Vertex(.135f,0,-.38f,0);
                Face(0,1,2);Face(1,2,3);Face(2,3,4);
                for(int side=0;side<2;side++){
                    int s=side==0?-1:1, n=5+side*5;
                    Vertex(s*.08f,0,.16f,0);Vertex(s*.47f,.09f,.20f,.36f);
                    Vertex(s*.99f,.06f,.015f,1);Vertex(s*.80f,.045f,-.10f,.85f);
                    Vertex(s*.40f,.055f,-.18f,.30f);
                    Face(n,n+1,n+4);Face(n+1,n+2,n+3);Face(n+1,n+3,n+4);Face(n,n+4,3+side);
                }
            }
        var mesh=new Mesh{name="Ridge soaring flocks"};
        mesh.SetVertices(vertices);mesh.SetUVs(0,wing);
        mesh.SetTriangles(triangles,0);
        mesh.bounds=new Bounds(new Vector3(165,49,-15),new Vector3(500,112,725));
        mesh.UploadMeshData(true);
        return mesh;
    }

    static Mesh CloudShelf(){
        var vertices=new List<Vector3>();var centres=new List<Vector4>();
        var shapes=new List<Vector4>();var indices=new List<int>();
        void Pocket(float x,float y,float z,float length,float height,float width,float degrees,float seed){
            var centre=new Vector3(x,y,z);
            float angle=degrees*Mathf.Deg2Rad;
            Vector3 along=new(Mathf.Cos(angle),0,Mathf.Sin(angle));
            Vector3 cross=new(-along.z,0,along.x);
            int start=vertices.Count;
            for(int i=0;i<8;i++){
                vertices.Add(centre+along*((i&1)==0?-length:length)+Vector3.up*((i&2)==0?-height:height)
                    +cross*((i&4)==0?-width:width));
                centres.Add(new Vector4(x,y,z,seed));shapes.Add(new Vector4(length,height,width,angle));
            }
            // Outward shell; the fragment shader integrates only inside the ellipsoid.
            int[] tris={1,3,7,1,7,5, 4,6,2,4,2,0, 2,6,7,2,7,3,
                        4,0,1,4,1,5, 5,7,6,5,6,4, 0,2,3,0,3,1};
            foreach(int i in tris)indices.Add(start+i);
        }
        // Wind overruns the rim locally. Ellipsoids overlap irregularly at the
        // northern switchback, eastern shelf and lower southern combes.
        Pocket(60,5,230,68,8,26,11,.3f);
        Pocket(116,14,224,58,11,25,-17,7.1f);
        Pocket(185,14,201,56,8,28,-54,13.2f);
        Pocket(170,12,76,45,9,24,-35,18.2f);
        Pocket(250,4,70,54,10,27,-19,26.7f);
        Pocket(318,5,-11,52,11,29,-85,29.3f);
        Pocket(183,4,-93,53,8,28,177,37.4f);
        Pocket(149,14,-215,50,9,28,-114,42.5f);
        Pocket(110,12,-252,61,12,23,29,48.3f);
        Pocket(-4,4,-286,66,7,27,172,55.8f);
        Pocket(-124,3,-160,57,10,26,87,60.2f);
        // Shallow filaments curl up the infield cut. Their tops pass over
        // the berm while their feet dissolve into the shoulder and rock.
        Pocket(126,21,183,46,11,15,-15,65.6f);
        Pocket(233,13,-46,37,8,16,-168,72.4f);
        Pocket(90,22,-179,43,10,17,-48,78.1f);
        var mesh=new Mesh{name="Road-height wind through the mountain passes"};
        mesh.SetVertices(vertices);mesh.SetUVs(0,centres);mesh.SetUVs(1,shapes);
        mesh.SetTriangles(indices,0);mesh.RecalculateBounds();mesh.UploadMeshData(true);
        return mesh;
    }

    void OnDestroy(){
        if(banks)Destroy(banks);
        if(birds)Destroy(birds);
        if(shelf)Destroy(shelf);
    }
}
}
