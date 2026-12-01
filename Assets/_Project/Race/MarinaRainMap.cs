using UnityEngine;
using UnityEngine.SceneManagement;

namespace Apex {
// A constant world-space grid shared by the offline survey and the rainfall renderer.
public static class MarinaRainMap {
    public const float Cell=1.5f;
    // B records catchment, including damp but freely draining road. Only the
    // upper band holds standing water. The asphalt shader receives this same
    // profile; ZW reject a surface on another level (bridge or shelter).
    internal static readonly Vector4 PuddleProfile=new(180f/255f,244f/255f,.30f,.65f);
    public static RectInt SurveyBounds(Vector3[] line){
        var bounds=new Bounds(line[0],Vector3.zero);
        foreach(var p in line)bounds.Encapsulate(p);
        const float margin=80;
        int x=Mathf.FloorToInt((bounds.min.x-margin)/Cell),z=Mathf.FloorToInt((bounds.min.z-margin)/Cell);
        return new RectInt(x,z,Mathf.CeilToInt((bounds.max.x+margin)/Cell)-x,Mathf.CeilToInt((bounds.max.z+margin)/Cell)-z);
    }
    public static Color32 Survey(PhysicsScene physics,Scene scene,RaycastHit[] hits,Vector3 point,float roadY,Texture2D moisture){
        point.y=roadY+240;
        int count=physics.Raycast(point,Vector3.down,hits,256,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
        float highest=roadY-5;
        int top=-1;
        for(int i=0;i<count;i++){
            ref var h=ref hits[i];
            if(h.rigidbody || h.collider.gameObject.scene!=scene || h.normal.y<=.2f || h.point.y<=highest)continue;
            highest=h.point.y;top=i;
        }
        byte wet=0;
        if(top>=0 && hits[top].normal.y>.75f && hits[top].collider.TryGetComponent<TyreSurface>(out var tyre)
           && (tyre.cover==RoadCover.Asphalt || tyre.cover==RoadCover.Kerb)){
            float basin=.35f;
            if(moisture && moisture.isReadable && hits[top].collider is MeshCollider){
                var uv=hits[top].textureCoord;
                basin=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.27f,.75f,moisture.GetPixelBilinear(uv.x,uv.y/4450f).b));
            }
            wet=(byte)(1+Mathf.RoundToInt(basin*254));
        }
        int height=Mathf.Clamp(Mathf.RoundToInt((highest-roadY+16)*256),0,65535);
        return new Color32((byte)(height>>8),(byte)(height&255),wet,255);
    }
}
}
