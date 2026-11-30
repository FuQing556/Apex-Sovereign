using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Apex.Editor {
// The street meshes share a coordinate system. Bake sky coverage from the
// undersides of their actual slabs, awnings, sills and plant-room overhangs.
// UV3.x stores blocked light so meshes without a bake stay fully exposed.
internal static class MarinaArcadeOcclusion {
    const float Reach = 5f;
    const float CellSize = 6f;
    const float OriginBias = .08f;
    static readonly Vector2[] Slopes = {
        Vector2.zero, new(.55f,0), new(1.15f,0),
        new(.6f,.65f), new(.6f,-.65f), new(.07f,.95f), new(.07f,-.95f)
    };

    struct Deck {
        public Vector2 centre, axisA, axisB;
        public float halfA, halfB, height;
        public bool Covers(Vector2 p) {
            var delta=p-centre;
            return Mathf.Abs(Vector2.Dot(delta,axisA))<=halfA &&
                   Mathf.Abs(Vector2.Dot(delta,axisB))<=halfB;
        }
    }

    sealed class Sky {
        readonly Dictionary<Vector2Int,List<Deck>> cells = new();

        static Vector2 Plan(Vector3 p) => new(p.x,p.z);
        static Vector2Int Cell(Vector2 p) => Vector2Int.FloorToInt(p/CellSize);

        public Sky(Mesh structure) {
            var p=structure.vertices;
            var normals=structure.normals;
            // Frontage structure is emitted as independent four-vertex box faces.
            for (int i=0;i+3<p.Length;i+=4) {
                if (normals[i].y>-.99f) continue;
                var a=Plan(p[i]); var b=Plan(p[i+1]); var d=Plan(p[i+3]);
                var ab=b-a; var ad=d-a;
                float w=ab.magnitude,h=ad.magnitude;
                if (Mathf.Min(w,h)<.16f || w*h<.55f) continue;
                var deck=new Deck {centre=(b+d)*.5f,axisA=ab/w,axisB=ad/h,
                    halfA=w*.5f,halfB=h*.5f,height=p[i].y};
                var radius=new Vector2(Mathf.Abs(ab.x)+Mathf.Abs(ad.x),
                    Mathf.Abs(ab.y)+Mathf.Abs(ad.y))*.5f+Vector2.one*(Reach*1.15f);
                var min=Cell(deck.centre-radius); var max=Cell(deck.centre+radius);
                for(int x=min.x;x<=max.x;x++) for(int z=min.y;z<=max.y;z++) {
                    var key=new Vector2Int(x,z);
                    if(!cells.TryGetValue(key,out var nearby)) cells.Add(key,nearby=new List<Deck>());
                    nearby.Add(deck);
                }
            }
        }

        public float Coverage(Vector3 point,Vector3 normal) {
            // Downward-facing soffits receive a little bounced diffuse skylight.
            if(normal.y<-.8f) return .78f;
            point+=normal*OriginBias+Vector3.up*.025f;
            var origin=Plan(point);
            if(!cells.TryGetValue(Cell(origin),out var nearby)) return 0;
            var facing=Plan(normal).normalized;
            if(facing.sqrMagnitude<.1f) facing=Vector2.up;
            var side=new Vector2(-facing.y,facing.x);
            Span<float> covered=stackalloc float[7];
            covered.Clear();
            foreach(var deck in nearby) {
                float rise=deck.height-point.y;
                if(rise<.015f || rise>Reach) continue;
                float weight=1-.42f*rise/Reach;
                for(int ray=0;ray<Slopes.Length;ray++) {
                    if(covered[ray]>=weight) continue;
                    var slope=Slopes[ray];
                    // Up-facing faces sample the whole sky. Facades sample the
                    // outward half only, so their own building cannot darken them.
                    if(normal.y>.8f && ray>=3) slope.x=-slope.x;
                    var hit=origin+(facing*slope.x+side*slope.y)*rise;
                    if(deck.Covers(hit)) covered[ray]=weight;
                }
            }
            float sum=0;
            for(int ray=0;ray<Slopes.Length;ray++) sum+=covered[ray];
            return sum/Slopes.Length;
        }
    }

    struct Readings {
        public int count;
        public double recessed,open;
    }

    static void Apply(Sky sky,Mesh mesh) {
        var points=mesh.vertices; var normals=mesh.normals;
        var channel=new List<Vector2>(points.Length);
        for(int i=0;i<points.Length;i++)
            channel.Add(new Vector2(sky.Coverage(points[i],normals[i]),0));
        mesh.SetUVs(2,channel);
        EditorUtility.SetDirty(mesh);
    }

    public static void Bake(Mesh structure,Mesh upper,Mesh shops) {
        var sky=new Sky(structure);
        Apply(sky,structure); Apply(sky,upper); Apply(sky,shops);
    }

    [MenuItem("Apex/Maps/Refresh Marina arcade occlusion")]
    public static void Refresh() {
        const string folder="Assets/_Project/Tracks/MarinaBay";
        const string suffix="arcades and cornices.asset";
        int blocks=0;
        var readings=new Readings();
        foreach(string guid in AssetDatabase.FindAssets("t:Mesh",new[]{folder})) {
            string path=AssetDatabase.GUIDToAssetPath(guid);
            if(!path.EndsWith(suffix,StringComparison.Ordinal)) continue;
            string area=path.Substring(0,path.Length-suffix.Length);
            var structure=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            var upper=AssetDatabase.LoadAssetAtPath<Mesh>(area+"upper facades.asset");
            var shops=AssetDatabase.LoadAssetAtPath<Mesh>(area+"shop windows.asset");
            var sky=new Sky(structure);
            Apply(sky,structure); Apply(sky,upper); Apply(sky,shops); blocks++;
            var points=shops.vertices; var normals=shops.normals;
            var occlusion=shops.uv3;
            for(int i=0;i+3<points.Length;i+=4) {
                // GPU interpolation at the middle of this quad's diagonal.
                readings.recessed+=(occlusion[i].x+occlusion[i+2].x)*.5f;
                readings.open+=(sky.Coverage(points[i]+normals[i]*3.5f,normals[i])+
                    sky.Coverage(points[i+2]+normals[i+2]*3.5f,normals[i+2]))*.5f;
                readings.count++;
            }
        }
        AssetDatabase.SaveAssets();
        if(readings.count>0)
            Debug.Log($"Marina sky occlusion: {blocks} blocks, {readings.count} shop bays. "+
                $"Mean coverage on window {readings.recessed/readings.count:P1}, "+
                $"3.5m out {readings.open/readings.count:P1}.");
    }
}
}
