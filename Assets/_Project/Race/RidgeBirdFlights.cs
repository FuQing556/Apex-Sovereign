using UnityEngine;

namespace Apex {
// Each valley has a common passage through rising air. At each passage the birds
// converge briefly, then peel away onto individual, continuous three-dimensional paths.
sealed class RidgeBirdFlights {
    static readonly Vector3[][] Passages={
        new[]{new Vector3(1,32,218),new(67,34,210),new(114,40,227),new(150,49,254),new(104,66,285),new(22,57,276),new(-22,39,243)},
        new[]{new Vector3(300,51,98),new(297,42,62),new(312,38,14),new(292,40,-33),new(309,54,-74),new(354,64,-52),new(362,46,17),new(337,38,80)},
        new[]{new Vector3(152,46,-241),new(116,42,-254),new(82,30,-287),new(28,44,-269),new(-8,53,-280),new(10,64,-321),new(90,54,-317),new(143,37,-285)}
    };
    struct Flight {
        public Vector3[] path;
        public float duration, launch, style;
    }
    readonly Flight[] flights=new Flight[12];
    readonly Vector4[] positions=new Vector4[12];
    readonly Vector4[] directions=new Vector4[12];
    readonly MaterialPropertyBlock state=new();
    readonly Renderer renderer;
    static readonly int Positions=Shader.PropertyToID("_FlightPosition");
    static readonly int Directions=Shader.PropertyToID("_FlightHeading");

    public RidgeBirdFlights(Renderer target){
        renderer=target;
        // Across-track departure distances, climb heights and independent departure
        // times in seconds. Individuals near the first passage still have wing clearance.
        Add(0,0,-11,2,-.3f,.14f); Add(1,0,14,7,1.15f,1.71f);
        Add(2,0,-22,10,.79f,3.73f); Add(3,0,5,-4,-.83f,5.31f);
        Add(4,1,12,-2,.5f,.83f); Add(5,1,-17,10,-.66f,2.27f);
        Add(6,1,25,5,-1.35f,4.60f); Add(7,1,3,15,1.25f,5.98f);
        Add(8,1,-7,-6,.92f,3.16f);
        Add(9,2,20,9,-.79f,.55f); Add(10,2,-12,3,.6f,2.98f); Add(11,2,5,-4,1.27f,5.35f);
        Update(0);
    }
    void Add(int id,int valley,float depart,float climb,float lead,float style){
        Vector3[] gates=Passages[valley], path=new Vector3[gates.Length];
        for(int j=0;j<path.Length;j++){
            Vector3 heading=(gates[(j+1)%path.Length]-gates[(j+path.Length-1)%path.Length]).normalized;
            Vector3 right=Vector3.Cross(Vector3.up,heading).normalized;
            float open=Mathf.Pow(Mathf.Sin(Mathf.PI*j/path.Length),2);
            float thermal=Mathf.Sin(1.71f*j+style);
            path[j]=gates[j]+right*(depart*(.16f+.84f*open)+thermal*open*9)
                +Vector3.up*(climb*(.33f+.67f*open)+open*thermal*6.3f)+heading*(3.8f*thermal*open);
        }
        flights[id]=new Flight{path=path,duration=valley==0?43:valley==1?51:48,
            launch=lead+(valley==0?0:valley==1?14:27),style=style};
    }
    static Vector3 Sample(Flight flight,float time){
        var path=flight.path;
        float u=Mathf.Repeat((time+flight.launch)/flight.duration,1)*path.Length;
        int b=Mathf.FloorToInt(u)%path.Length;
        float t=u-Mathf.Floor(u),tt=t*t;
        Vector3 a=path[(b+path.Length-1)%path.Length],p=path[b],c=path[(b+1)%path.Length],d=path[(b+2)%path.Length];
        return .5f*(2*p+(-a+c)*t+(2*a-5*p+4*c-d)*tt+(-a+3*p-3*c+d)*tt*t);
    }
    public void Update(float time){
        for(int i=0;i<flights.Length;i++){
            var flight=flights[i];
            // The lead bird can catch a thermal while its neighbours are still gliding.
            float t=time+.52f*Mathf.Sin(time*.19f+flight.style);
            Vector3 past=Sample(flight,t-.35f),p=Sample(flight,t),next=Sample(flight,t+.35f);
            Vector3 incoming=(p-past).normalized,outgoing=(next-p).normalized;
            Vector3 heading=(next-past).normalized;
            float bank=Mathf.Clamp(Vector3.Cross(incoming,outgoing).y*4.1f,-.64f,.64f);
            positions[i]=new Vector4(p.x,p.y,p.z,flight.style);
            directions[i]=new Vector4(heading.x,heading.y,heading.z,bank);
        }
        state.SetVectorArray(Positions,positions);state.SetVectorArray(Directions,directions);
        renderer.SetPropertyBlock(state);
    }
}
}
