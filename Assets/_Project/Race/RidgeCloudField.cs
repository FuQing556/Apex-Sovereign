using System.Collections.Generic;
using UnityEngine;

namespace Apex {
// Surveyed in the same metre coordinates as Ridge: x east, y elevation, z north.
// The centres sit in the open valleys, saddles and lee of the distant crests.
static class RidgeCloudField {
    enum Form { Wisp, Bank, Cumulus }

    readonly struct Cloud {
        public readonly Vector3 centre;
        public readonly float span, height, depth, bearing;
        public readonly Form form;
        public Cloud(float x,float y,float z,float span,float height,float depth,float bearing,Form form){
            centre=new Vector3(x,y,z);
            this.span=span;this.height=height;this.depth=depth;
            this.bearing=bearing*Mathf.Deg2Rad;this.form=form;
        }
    }

    static readonly Cloud[] clouds={
        // Near field: descending cloud tongues, clear of the road at every wind phase.
        new(53,32,328,115,32,51,12,Form.Bank),
        new(216,54,282,105,43,62,-29,Form.Cumulus),
        new(-125,34,178,107,37,48,44,Form.Bank),
        new(-194,-8,58,143,26,50,82,Form.Wisp),
        new(-211,47,-178,114,44,67,36,Form.Cumulus),
        new(-36,30,-353,119,32,60,18,Form.Bank),
        new(136,-16,-382,128,26,52,-22,Form.Wisp),
        new(240,31,-254,93,29,51,-51,Form.Bank),
        new(383,34,-125,119,48,72,78,Form.Cumulus),
        new(417,48,69,125,34,58,46,Form.Bank),
        new(79,102,87,84,31,59,-8,Form.Wisp),
        // Middle field: rock spurs cut across the ends while the denser heads stay in view.
        new(-243,130,293,169,55,83,23,Form.Cumulus),
        new(-81,154,477,174,42,77,71,Form.Bank),
        new(209,162,465,145,62,86,25,Form.Cumulus),
        new(363,114,244,145,37,63,-34,Form.Wisp),
        new(615,149,136,176,52,86,87,Form.Bank),
        new(579,138,-114,165,63,101,55,Form.Cumulus),
        new(340,144,-358,145,46,69,-21,Form.Bank),
        new(57,126,-457,174,49,77,8,Form.Wisp),
        new(-264,143,-354,181,66,98,54,Form.Cumulus),
        new(-380,125,-42,143,53,67,78,Form.Bank),
        // Far field: clouds follow gaps in the skyline, not a ring at one elevation.
        new(-623,266,519,240,73,112,33,Form.Bank),
        new(-95,249,789,271,89,135,-3,Form.Cumulus),
        new(395,279,725,224,59,110,48,Form.Wisp),
        new(783,245,426,246,71,106,-28,Form.Bank),
        new(887,269,-87,289,93,159,65,Form.Cumulus),
        new(535,232,-644,245,57,123,14,Form.Wisp),
        new(222,244,-802,272,83,146,28,Form.Bank),
        new(-458,264,-682,239,79,134,-12,Form.Cumulus),
        new(-707,278,-170,221,53,102,73,Form.Wisp),
    };

    public static Mesh Build(){
        var positions=new List<Vector3>();
        var corners=new List<Vector2>();
        var dimensions=new List<Vector4>();
        var winds=new List<Vector4>();
        var appearances=new List<Vector4>();
        var triangles=new List<int>();
        var bounds=new Bounds(clouds[0].centre,Vector3.zero);

        // Alpha-blended distant banks go behind the nearer ones. Keep this
        // order stable as the driver turns so overlapping edges never swap.
        for(int i=clouds.Length-1;i>=0;i--){
            var c=clouds[i];
            // Size follows the survey scale. Wind travels further on a free crest
            // than in the lee of a rock face. Nearby tufts advance together.
            float reach=c.span*(.22f+.12f*Mathf.Repeat(i*.41421f,1));
            float windAngle=c.bearing+(.50f-Mathf.Repeat(i*.3127f,1))*.86f;
            float lift=c.height*(.085f+.037f*Mathf.Repeat(i*.727f,1));
            float omega=Mathf.Lerp(.069f,.036f,Mathf.InverseLerp(82,290,c.span));
            omega*=.90f+.21f*Mathf.Repeat(i*.2679f,1);
            var wind=new Vector4(reach*Mathf.Cos(windAngle),reach*Mathf.Sin(windAngle),omega,
                Mathf.Repeat(.48f+i*2.39996f,Mathf.PI*2));
            var along=new Vector3(Mathf.Cos(c.bearing),0,Mathf.Sin(c.bearing));
            var across=new Vector3(-along.z,0,along.x);
            float reverse=i%2==0 ? 1 : -1;
            float lean=.5f-Mathf.Repeat(i*.61803f,1);

            void Lobe(float u,float v,float y,float w,float h,float d,float alpha,int petal){
                Vector3 p=c.centre+along*(c.span*u*reverse)+across*(c.depth*v)+Vector3.up*(c.height*y);
                int tile=(i*5+petal*3+i/4)%8;
                var size=new Vector4(c.span*w,c.height*h,c.depth*d,tile);
                float heading=c.bearing+lean*.29f+(petal%3-1)*.11f;
                var style=new Vector4(alpha,heading,lift,Mathf.Repeat(.33f+i*.379f+petal*.613f,1));
                int start=positions.Count;
                for(int j=0;j<4;j++){
                    positions.Add(p);
                    corners.Add(new Vector2(j==1 || j==2 ? 1 : 0,j>=2 ? 1 : 0));
                    dimensions.Add(size);winds.Add(wind);appearances.Add(style);
                }
                triangles.Add(start);triangles.Add(start+1);triangles.Add(start+2);
                triangles.Add(start);triangles.Add(start+2);triangles.Add(start+3);
                // The vertices are billboard centres before the shader runs.
                // Include the entire ellipsoid's silhouette and its swept path.
                float radius=.57f*Mathf.Sqrt(size.x*size.x+size.y*size.y+size.z*size.z);
                var envelope=new Vector3(radius+Mathf.Abs(wind.x),radius+lift,radius+Mathf.Abs(wind.y));
                bounds.Encapsulate(p-envelope);bounds.Encapsulate(p+envelope);
            }

            switch(c.form){
                case Form.Wisp:
                    Lobe(.05f,-.05f,0,.89f,.84f,.77f,.83f,0);
                    Lobe(-.32f,.12f,-.09f,.61f,.51f,.67f,.60f,1);
                    break;
                case Form.Bank:
                    Lobe(-.03f,-.06f,0,.85f,.90f,.86f,.91f,0);
                    Lobe(.30f,.09f,-.13f,.58f,.61f,.62f,.78f,1);
                    Lobe(-.34f,.13f,.02f+lean*.14f,.56f,.70f,.58f,.69f,2);
                    break;
                default:
                    // A rising head has a compact upwind shoulder; the lee
                    // streamer falls and thins. Offset them in depth and vary
                    // the height so the tops do not form a chain of equal puffs.
                    float plume=Mathf.Repeat(.31f+i*.539f,1);
                    Lobe(-.04f,-.13f,-.07f,.92f,.70f,.88f,.91f,0);
                    Lobe(.07f+plume*.13f,.13f,.20f+plume*.18f,.58f,.90f,.70f,.94f,1);
                    Lobe(.21f,-.21f,.06f+lean*.17f,.43f,.66f,.54f,.71f,2);
                    Lobe(-.30f-plume*.11f,.22f,-.17f-plume*.09f,.56f,.39f,.40f,.52f,3);
                    break;
            }
        }
        var mesh=new Mesh{name="Cloud banks across the mountain valleys"};
        mesh.SetVertices(positions);mesh.SetUVs(0,corners);
        mesh.SetUVs(1,dimensions);mesh.SetUVs(2,winds);mesh.SetUVs(3,appearances);
        mesh.SetTriangles(triangles,0);mesh.bounds=bounds;mesh.UploadMeshData(true);
        return mesh;
    }
}
}
