using UnityEngine;
using UnityEngine.UI;

namespace Apex {
// The hand of the first upcoming corner comes directly from the route note.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class RaceTurnArrow : MaskableGraphic {
    bool right;
    public void SetTurn(bool turnRight){
        if(right==turnRight)return;
        right=turnRight;SetVerticesDirty();
    }
    protected override void OnPopulateMesh(VertexHelper mesh){
        mesh.Clear();Rect r=rectTransform.rect;
        Vector2 Point(float x,float y)=>new(r.center.x+(right?x:-x)*r.width,r.yMin+y*r.height);
        Vector2 previous=Point(-.28f,.10f);
        // Continuous quarter bend, followed by the directional arrowhead.
        for(int i=0;i<=7;i++){
            float a=(Mathf.PI/2)*(i/7f);
            var p=Point(-.28f+.42f*(1-Mathf.Cos(a)),.39f+.32f*Mathf.Sin(a));
            Vector2 side=new Vector2(previous.y-p.y,p.x-previous.x).normalized*(r.height*.076f);
            int k=mesh.currentVertCount;
            mesh.AddVert(previous-side,color,Vector2.zero);mesh.AddVert(previous+side,color,Vector2.zero);
            mesh.AddVert(p+side,color,Vector2.zero);mesh.AddVert(p-side,color,Vector2.zero);
            mesh.AddTriangle(k,k+1,k+2);mesh.AddTriangle(k,k+2,k+3);previous=p;
        }
        int n=mesh.currentVertCount;
        mesh.AddVert(Point(.095f,.48f),color,Vector2.zero);mesh.AddVert(Point(.095f,.94f),color,Vector2.zero);
        mesh.AddVert(Point(.43f,.71f),color,Vector2.zero);mesh.AddTriangle(n,n+1,n+2);
    }
}
}
