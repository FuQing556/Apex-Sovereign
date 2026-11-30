using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Apex.Editor {
internal static class MarinaCurtainWallBake {
    internal static readonly string[] Districts={
        "Raffles Boulevard hotels","Marina Square arcades","City Hall blocks",
        "Financial district skyline","North city skyline"
    };
    static int Ink(Color32 c)=>(c.r<<16)|(c.g<<8)|c.b;
    static bool OldPane(int ink)=>ink==0x91c1d7 || ink==0xe2c28f || ink==0x63798a || ink==0x9abfbe || ink==0xf5d4a4;
    static bool Facade(int ink)=>ink==0x293a51 || ink==0x373850 || ink==0x2d4c59 || ink==0x3e4359;

    // The old waterfront meshes used a separate bright quad for every occupied
    // window. Remove those faces and mark only the actual vertical glass surfaces.
    internal static void Install(Circuit course,Material curtain) {
        foreach(string district in Districts){
            var building=course.transform.Find(district);
            if(!building)throw new System.InvalidOperationException("Missing waterfront district: "+district);
            building.GetComponent<MeshRenderer>().sharedMaterial=curtain;
            var mesh=building.GetComponent<MeshFilter>().sharedMesh;
            var old=mesh.triangles;
            var ink=mesh.colors32;
            var indices=new List<int>(old.Length);
            for(int i=0;i<old.Length;i+=3){
                if(OldPane(Ink(ink[old[i]])))continue;
                indices.Add(old[i]);indices.Add(old[i+1]);indices.Add(old[i+2]);
            }
            if(indices.Count==old.Length)continue;
            var xyz=mesh.vertices;var normals=mesh.normals;var coords=mesh.uv;
            var used=new bool[xyz.Length];
            foreach(int v in indices)used[v]=true;
            var remap=new int[xyz.Length];
            var points=new List<Vector3>();var ns=new List<Vector3>();
            var uv=new List<Vector2>();var colours=new List<Color32>();
            for(int v=0;v<used.Length;v++){
                if(!used[v])continue;
                remap[v]=points.Count;points.Add(xyz[v]);ns.Add(normals[v]);colours.Add(ink[v]);
                var st=coords[v];
                if(Mathf.Abs(normals[v].y)<.25f && Facade(Ink(ink[v])))st.y=1;
                uv.Add(st);
            }
            for(int i=0;i<indices.Count;i++)indices[i]=remap[indices[i]];
            mesh.Clear(false);
            mesh.indexFormat=points.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16;
            mesh.SetVertices(points);mesh.SetNormals(ns);mesh.SetColors(colours);mesh.SetUVs(0,uv);
            mesh.SetTriangles(indices,0);mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
        }
    }
}
}
