using UnityEngine;
using UnityEngine.UI;

namespace Apex {
// One UI mesh for the drift tachometer or the lamps printed into the touring cluster.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class RaceRevBand : MaskableGraphic {
    const int DriftTicks=49, TouringLamps=13;
    bool touring;
    int lit=-1;
    public static Vector2 DriftPoint(float fraction)=>new(.06f+.86f*fraction,.17f+.36f*(1-fraction)*(1-fraction));

    public void SetReading(bool useLamps,float rpmFraction){
        int count=useLamps?TouringLamps:DriftTicks;
        float level=useLamps?Mathf.InverseLerp(.52f,.98f,rpmFraction):Mathf.Clamp01(rpmFraction);
        int next=Mathf.RoundToInt(level*count);
        if(touring==useLamps && lit==next)return;
        touring=useLamps;lit=next;SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh){
        mesh.Clear();
        Rect bounds=rectTransform.rect;
        Vector2 Point(float x,float down)=>new Vector2(bounds.xMin+x*bounds.width,bounds.yMax-down*bounds.height);
        if(touring){
            for(int i=0;i<TouringLamps;i++){
                float x=.27f+i*.0386f;
                var tint=i>=lit?new Color32(72,76,78,255):i<7?new Color32(90,248,144,255):
                    i<10?new Color32(255,214,59,255):new Color32(255,78,67,255);
                Quad(mesh,Point(x-.009f,.032f),Point(x+.009f,.032f),Point(x+.009f,.061f),Point(x-.009f,.061f),tint);
            }
            return;
        }
        // Shallow rising arc leaves space directly under it for the speed reading.
        for(int i=0;i<DriftTicks;i++){
            float t=i/(DriftTicks-1f);var mark=DriftPoint(t);
            Vector2 p=Point(mark.x,mark.y);
            Vector2 tangent=new Vector2(.86f*bounds.width,.72f*(1-t)*bounds.height).normalized;
            Vector2 inward=new Vector2(tangent.y,-tangent.x)*(i%6==0?12:7);
            Vector2 side=tangent*(i%6==0?1.65f:1.05f);
            var tint=i>=lit?(i>=39?new Color32(134,57,51,255):new Color32(115,118,124,255)):
                i>=39?new Color32(255,75,64,255):new Color32(255,244,218,255);
            Quad(mesh,p-side,p+side,p+side+inward,p-side+inward,tint);
        }
    }
    static void Quad(VertexHelper mesh,Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color32 tint){
        int n=mesh.currentVertCount;
        mesh.AddVert(a,tint,Vector2.zero);mesh.AddVert(b,tint,Vector2.zero);
        mesh.AddVert(c,tint,Vector2.zero);mesh.AddVert(d,tint,Vector2.zero);
        mesh.AddTriangle(n,n+1,n+2);mesh.AddTriangle(n,n+2,n+3);
    }
}
}
