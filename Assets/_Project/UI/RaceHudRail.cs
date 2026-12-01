using UnityEngine;
using UnityEngine.UI;

namespace Apex {
// A fractional, segmented race-control strip. Each instance submits a single UI mesh.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class RaceHudRail : MaskableGraphic {
    static readonly Color32 empty=new(86,101,111,215);
    int divisions=1,level=-1;
    Color32 lit;

    public void Set(float fraction,int segments,Color32 tint){
        int value=Mathf.RoundToInt(Mathf.Clamp01(fraction)*100);
        segments=Mathf.Clamp(segments,1,40);
        if(level==value && divisions==segments && lit.Equals(tint))return;
        level=value;divisions=segments;lit=tint;SetVerticesDirty();
    }
    protected override void OnPopulateMesh(VertexHelper mesh){
        mesh.Clear();
        Rect r=rectTransform.rect;
        float pitch=r.width/divisions,width=pitch-(divisions>1?1.8f:0);
        float litEnd=r.width*level*.01f;
        for(int i=0;i<divisions;i++){
            float start=i*pitch;
            float bright=Mathf.Clamp(litEnd-start,0,width);
            if(bright>0)Bar(mesh,r,start,bright,lit);
            if(bright<width)Bar(mesh,r,start+bright,width-bright,empty);
        }
    }
    static void Bar(VertexHelper mesh,Rect r,float x,float width,Color32 tint){
        int start=mesh.currentVertCount;
        float left=r.xMin+x,rake=Mathf.Min(r.height*.4f,1.7f);
        mesh.AddVert(new Vector2(left,r.yMin),tint,Vector2.zero);
        mesh.AddVert(new Vector2(left+rake,r.yMax),tint,Vector2.zero);
        mesh.AddVert(new Vector2(left+width+rake,r.yMax),tint,Vector2.zero);
        mesh.AddVert(new Vector2(left+width,r.yMin),tint,Vector2.zero);
        mesh.AddTriangle(start,start+1,start+2);mesh.AddTriangle(start,start+2,start+3);
    }
}
}
