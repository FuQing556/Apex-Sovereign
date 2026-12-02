using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace Apex {
// Rows follow actual wet contact positions. Water from adjacent rows shares the same
// surface, even when several metres of road pass under the wheel between frames.
internal sealed class MarinaWheelSheets {
    internal const float Lifetime=.32f;
    const int Rows=24, Across=7;
    const MeshUpdateFlags Upload=MeshUpdateFlags.DontRecalculateBounds|MeshUpdateFlags.DontValidateIndices;
    static readonly Bounds Area=new(Vector3.zero,new Vector3(168,160,168));
    internal struct Row {
        public Vector3 point, normal, side, velocity;
        public float time, water, scrub;
        public bool join;
    }
    sealed class Wheel {
        public readonly Row[] rows=new Row[Rows];
        public int next,count;
        public bool wet,haveTip;
        public Row tip;
        public void Reset(){next=count=0;wet=haveTip=false;}
    }
    readonly Wheel[] wheels=new Wheel[16];
    readonly Mesh mesh;
    readonly MeshRenderer renderer;
    [StructLayout(LayoutKind.Sequential)]
    struct Vertex { public Vector3 position;public Color32 color;public Vector2 uv; }
    readonly Vertex[] vertices=new Vertex[16*(Rows+1)*Across];
    readonly ushort[] indices=new ushort[16*Rows*(Across-1)*6];
    int vertexCount,indexCount,drawn=-1;

    public MarinaWheelSheets(Transform parent,Material water){
        for(int i=0;i<wheels.Length;i++)wheels[i]=new Wheel();
        var node=new GameObject("Wheel water sheets");
        node.transform.SetParent(parent,false);
        mesh=new Mesh{name="Continuous wheel water sheets"};mesh.MarkDynamic();
        mesh.SetVertexBufferParams(vertices.Length,new VertexAttributeDescriptor(VertexAttribute.Position),
            new VertexAttributeDescriptor(VertexAttribute.Color,VertexAttributeFormat.UNorm8,4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0,VertexAttributeFormat.Float32,2));
        mesh.SetIndexBufferParams(indices.Length,IndexFormat.UInt16);
        mesh.subMeshCount=1;mesh.bounds=Area;
        SetDrawCount(0);
        node.AddComponent<MeshFilter>().sharedMesh=mesh;
        renderer=node.AddComponent<MeshRenderer>();renderer.sharedMaterial=water;
        renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
        renderer.lightProbeUsage=LightProbeUsage.Off;renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
        var props=new MaterialPropertyBlock();props.SetFloat("_WaterShape",2);renderer.SetPropertyBlock(props);
        renderer.enabled=false;
    }
    public void Reset(int index)=>wheels[index].Reset();
    public void Clear(){
        foreach(var wheel in wheels)wheel.Reset();
        SetDrawCount(0);renderer.enabled=false;
    }
    public void Break(int index){var w=wheels[index];w.wet=w.haveTip=false;}
    public void Add(int index,Row row){
        var w=wheels[index];
        row.join=w.wet;
        w.rows[w.next]=row;w.next=(w.next+1)%Rows;w.count=Mathf.Min(Rows,w.count+1);
        w.wet=true;
    }
    public void Tip(int index,Row row){
        var w=wheels[index];row.join=w.wet;w.tip=row;w.haveTip=true;
    }

    // The following axle crosses a partially drained rut on a straight. A sliding car's
    // following wheel can reach undisturbed water beside that path and throw a full spray.
    public float RemainingWater(int leadingWheel,Vector3 contact,float now){
        var w=wheels[leadingWheel];float swept=0;
        int next=(w.next+Rows-1)%Rows;
        for(int j=1;j<w.count;j++){
            var b=w.rows[next];next=(next+Rows-1)%Rows;var a=w.rows[next];
            if(now-a.time>Lifetime)break;
            if(!b.join)continue;
            var line=b.point-a.point;
            float f=Mathf.Clamp01(Vector3.Dot(contact-a.point,line)/Mathf.Max(.0001f,line.sqrMagnitude));
            float distance=(contact-(a.point+line*f)).sqrMagnitude;
            float overlap=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.04f,.28f,distance));
            swept=Mathf.Max(swept,overlap*Mathf.Lerp(a.water,b.water,f));
        }
        return 1-.78f*swept;
    }

    public void Draw(float now){
        vertexCount=indexCount=0;
        var local=renderer.transform.worldToLocalMatrix;
        for(int i=0;i<wheels.Length;i++){
            var w=wheels[i];
            int first=(w.next-w.count+Rows)%Rows;
            while(w.count>0 && now-w.rows[first].time>=Lifetime){first=(first+1)%Rows;w.count--;}
            int previous=-1;
            int rows=w.count+(w.haveTip?1:0);
            for(int j=0;j<rows;j++){
                var row=j<w.count?w.rows[(first+j)%Rows]:w.tip;
                int start=vertexCount;
                bool nextJoins=j+1<w.count?w.rows[(first+j+1)%Rows].join:j+1==w.count && w.haveTip && w.tip.join;
                float opacity=previous>=0 && row.join && nextJoins?1f:0f;
                if(j==w.count && previous>=0 && row.join)opacity=.72f;
                WriteRow(row,now,local,i,opacity);
                if(previous>=0 && row.join){
                    for(int k=0;k<Across-1;k++){
                        indices[indexCount++]=(ushort)(previous+k);indices[indexCount++]=(ushort)(start+k);
                        indices[indexCount++]=(ushort)(previous+k+1);indices[indexCount++]=(ushort)(previous+k+1);
                        indices[indexCount++]=(ushort)(start+k);indices[indexCount++]=(ushort)(start+k+1);
                    }
                }
                previous=start;
            }
        }
        if(indexCount>0){
            mesh.SetVertexBufferData(vertices,0,0,vertexCount,0,Upload);
            mesh.SetIndexBufferData(indices,0,0,indexCount,Upload);
        }
        SetDrawCount(indexCount);renderer.enabled=indexCount>0;
    }
    void SetDrawCount(int count){
        if(count==drawn)return;
        mesh.SetSubMesh(0,new SubMeshDescriptor(0,count){bounds=Area,vertexCount=vertices.Length},Upload);
        drawn=count;
    }
    void WriteRow(Row r,float now,Matrix4x4 local,int index,float cap){
        float t=Mathf.Clamp(now-r.time,0,Lifetime),age=t/Lifetime;
        float energy=.45f+.55f*r.water;
        float wakeMetres=r.velocity.magnitude*.65f*t;
        float sheetFade=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.20f,1.60f,wakeMetres));
        float eddy=Mathf.PerlinNoise(r.point.x*1.13f+index*7.2f,r.point.z*1.13f+index*.73f);
        float width=.20f+(1-Mathf.Exp(-15*t))*(.54f+.30f*r.scrub)*energy*(.72f+.62f*eddy);
        float rise=Mathf.Max(0,(1.9f+1.23f*r.scrub)*energy*(.60f+.78f*eddy)*t-4.9f*t*t);
        var basePoint=r.point+r.normal*.036f+r.velocity*(.35f*t)+r.side*(.035f+(.65f+eddy)*t);
        float opacity=r.water*cap*sheetFade*(1-Mathf.SmoothStep(0,1,age));
        var color=(Color32)new Color(r.scrub,Mathf.Repeat(index*.381966f,1),1,opacity);
        for(int i=0;i<Across;i++){
            float u=i/(float)(Across-1);
            float arch=u*(2.7f-1.9f*u);
            var p=basePoint+r.side*(width*u)+r.normal*(rise*arch);
            vertices[vertexCount++]=new Vertex{position=local.MultiplyPoint3x4(p),uv=new Vector2(u,age),color=color};
        }
    }
    public void Dispose(){Object.Destroy(mesh);}
}
}
