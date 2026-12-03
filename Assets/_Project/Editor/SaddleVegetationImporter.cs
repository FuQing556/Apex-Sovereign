using UnityEditor;
using UnityEngine;

namespace Apex.Editor {
    // The FBX batches herbs in short sections. Culling a whole mountainside at
    // once would make the flowers beside the car disappear at a bend.
    sealed class SaddleVegetationImporter : AssetPostprocessor {
        void OnPostprocessModel(GameObject root){
            if(assetPath!="Assets/_Project/Tracks/RidgeArt/Ridgeline valley.fbx")return;
            foreach(var renderer in root.GetComponentsInChildren<MeshRenderer>()){
                bool herbs=renderer.name.StartsWith("Saddle vegetation -",System.StringComparison.Ordinal);
                bool tree=renderer.name.StartsWith("Saddle cherry -",System.StringComparison.Ordinal)
                    && !renderer.name.EndsWith(" distant",System.StringComparison.Ordinal);
                if(!herbs && !tree)continue;
                MeshRenderer distant=null;
                if(tree){
                    var branch=renderer.transform.parent.Find(renderer.name+" distant");
                    if(!branch || !branch.TryGetComponent(out distant))continue;
                }
                var lod=renderer.gameObject.AddComponent<LODGroup>();
                if(herbs){
                    renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                    lod.SetLODs(new[]{new LOD(.044f,new Renderer[]{renderer})});
                }else{
                    lod.SetLODs(new[]{new LOD(.078f,new Renderer[]{renderer}),new LOD(.004f,new Renderer[]{distant})});
                }
                lod.RecalculateBounds();
                // About 120 m at a 60-degree vertical FOV. Each batch is small
                // enough for its individual stems to be sub-pixel at this distance.
                float scale=Mathf.Max(.0001f,Mathf.Abs(renderer.transform.lossyScale.x));
                lod.size=(herbs?6.2f:5f)/scale;
            }
        }
    }
}
