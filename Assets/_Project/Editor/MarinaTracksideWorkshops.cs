using System;
using UnityEditor;
using UnityEngine;

namespace Apex.Editor {
// These two plots were surveyed against the baked street geometry. The origin
// of each frontage is the centre of the sidewalk-facing edge, in circuit space.
public static class MarinaTracksideWorkshops {
    const string Folder = "Assets/_Project/Tracks/MarinaBay";
    const string RootName = "Trackside workshops and quay mural";
    const int Steel = 0x45525a, Rubber = 0x24272b, Zinc = 0x889098;
    const int Warm = 0xffca80, WorkLight = 0xfff5da;
    const int AmberTube = 0xff9638, BoneEnamel = 0xf6e1bb;

    sealed class StreetFront {
        internal readonly MarinaGeometry mesh = new();
        internal readonly Vector3 inland, right;
        readonly Vector3 origin;

        internal StreetFront(MarinaStreets map, int station, int side) {
            var pavement = map.main[station];
            var travel = MarinaStreets.Forward(map.main, station);
            inland = Vector3.Cross(Vector3.up, travel) * side;
            right = Vector3.Cross(Vector3.up, inland);
            origin = pavement + inland * (map.Width(pavement) * .5f + 6.2f)
                   + Vector3.up * MarinaRiver.LandY;
        }

        internal Vector3 P(float x, float y, float z) => origin + right*x + Vector3.up*y + inland*z;
        internal void Box(float x, float y, float z, float w, float h, float d, int color) =>
            mesh.Box(P(x,y,z), w,h,d, color,inland);
        internal void Bar(Vector3 a, Vector3 b, float radius, int color) => mesh.Beam(a,b,radius,color,6);
        internal void Text(string words, float x, float y, float z, float size, int color) =>
            mesh.Lettering(words, P(x,y,z), inland,size,color);

        internal void SaveWithWash(string name, Transform parent, Material surface, params Vector3[] lamps) {
            var existing=parent.Find(name);
            var baked=existing ? mesh.SaveMesh(Folder,name) : mesh.Save(Folder,name,parent,surface).GetComponent<MeshFilter>().sharedMesh;
            var vertices=baked.vertices;
            var normals=baked.normals;
            var paint=baked.colors32;
            var light=new Vector2[vertices.Length];
            // Marina Night already reads warm bounced light from UV1.y. Bake the
            // visible work lights onto benches, shutters and the sidewalk here.
            for (int i=0; i<vertices.Length; i++) {
                // Two local sign finishes. The fourth vertex channel already
                // controls emission in City night; the other buildings keep
                // the same lights and the same exposure.
                int pigment=paint[i].r<<16 | paint[i].g<<8 | paint[i].b;
                if(pigment==AmberTube) paint[i].a=192;
                if(pigment==BoneEnamel) paint[i].a=110;
                float total=0;
                foreach (var lamp in lamps) {
                    var toward=lamp-vertices[i];
                    float sq=toward.sqrMagnitude;
                    if (sq<.002f || toward.y<-.12f) continue;
                    float facing=Mathf.Max(0,Vector3.Dot(normals[i],toward)/Mathf.Sqrt(sq));
                    total+=(.15f+.85f*facing)*2.1f/(1+sq*.23f);
                }
                light[i].y=Mathf.Min(total,1.1f);
            }
            baked.uv2=light; baked.colors32=paint;
            EditorUtility.SetDirty(baked);
        }
    }

    public static void Install(Circuit course) {
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "/Kingfisher quay mural.jpg");
        if (!texture) throw new InvalidOperationException("Kingfisher quay mural is missing.");
        var pigment = MarinaBayBuilder.MaterialAt("Kingfisher wall paint", "Apex/Marina Painted Masonry");
        pigment.SetTexture("_Paint",texture);
        var surface = MarinaBayBuilder.MaterialAt("City night","Apex/Marina Night");
        var existing = course.transform.Find(RootName);
        if (existing) UnityEngine.Object.DestroyImmediate(existing.gameObject);
        var group = new GameObject(RootName).transform;
        group.SetParent(course.transform,false);
        var map = new MarinaStreets();
        BakeTyreWorks(map,group,surface);
        var store = new StreetFront(map,828,1);
        var painting = new MarinaGeometry();
        ColdStore(store,painting);
        store.SaveWithWash("Kingfisher cold store",group,surface,store.P(-5.98f,5.04f,.18f),store.P(0,5.04f,.18f),store.P(5.98f,5.04f,.18f));
        painting.Save(Folder,"Kingfisher painted river wall",group,pigment);
    }

    public static void RefreshTyreWorks(Circuit course) {
        var group=course.transform.Find(RootName);
        if(!group || !group.Find("Rotary tyre works"))throw new InvalidOperationException("Existing trackside workshop required.");
        var surface=group.Find("Rotary tyre works").GetComponent<MeshRenderer>().sharedMaterial;
        BakeTyreWorks(new MarinaStreets(),group,surface);
        AssetDatabase.SaveAssetIfDirty(group.Find("Rotary tyre works").GetComponent<MeshFilter>().sharedMesh);
    }

    static void BakeTyreWorks(MarinaStreets map,Transform group,Material surface) {
        var shop=new StreetFront(map,204,-1);
        TyreWorks(shop);
        shop.SaveWithWash("Rotary tyre works",group,surface,shop.P(-5.95f,4.37f,2.34f),
            shop.P(-.03f,4.37f,2.34f),shop.P(-8.73f,4.31f,.72f),shop.P(-9.49f,5.10f,2.85f));
    }

    static void TyreWorks(StreetFront s) {
        const int Cream = 0xc2b79f, Brick = 0x906756, Enamel = 0xa14c39;
        s.Box(0,.11f,4.4f,18.6f,.28f,8.75f,0x827b75);
        s.Box(0,2.8f,8.31f,18.5f,5.5f,.53f,Brick);
        foreach (float end in new[]{-9.02f,9.02f})
            s.Box(end,2.8f,4.86f,.4f,5.5f,7.4f,Brick);

        // Barrel vault and steel arches over two genuinely open work bays.
        Vector3 Arch(float x, float angle) =>
            s.P(x,5.45f + 2.35f*Mathf.Sin(angle),4.43f - 4.22f*Mathf.Cos(angle));
        for (int i=0; i<12; i++) {
            float a=Mathf.PI*i/12, b=Mathf.PI*(i+1)/12;
            s.mesh.Quad(Arch(-9.28f,a),Arch(-9.28f,b),Arch(9.28f,b),Arch(9.28f,a),
                i%3==0 ? 0x82918c : 0x768380);
            foreach (float x in new[]{-9.21f,0,9.21f}) {
                s.Bar(Arch(x,a),Arch(x,b),.087f,Steel);
                if (x!=0)
                    s.mesh.Triangle(Arch(x,a),s.P(x,5.42f,4.43f),Arch(x,b),Cream,true);
            }
            if(i<8) {
                // A single warm reveal along the leading end of the barrel
                // vault defines its curved roof against the neighbouring shops.
                s.mesh.Beam(Arch(-9.34f,a),Arch(-9.34f,b),.083f,0xee955e,6);
            }
            s.Bar(Arch(-9.28f,a),Arch(9.28f,a),.034f,Zinc);
        }
        foreach (float x in new[]{-8.98f,-2.9f,3.0f,9.0f})
            s.Box(x,2.65f,1.02f,.38f,5.22f,.50f,Steel);
        s.Box(0,4.96f,.76f,18.45f,.91f,.64f,Cream);
        s.Box(0,5.46f,.69f,18.48f,.12f,.82f,Enamel);
        s.Box(-5.91f,4.53f,.84f,5.31f,.12f,.24f,Steel);
        s.Box(-6.45f,4.47f,.80f,3.86f,.054f,.16f,AmberTube);
        s.Box(-8.76f,3.55f,.86f,.072f,1.66f,.11f,0xee955e);
        s.Text("ROTARY TYRE WORKS",0,4.98f,.424f,.079f,0x352e2d);

        // Corrugated shutter covers only the office. The neighbouring bays
        // have visible floor depth, a tool chest, a lift and a spare tyre rack.
        s.Box(6.02f,2.25f,1.22f,5.55f,4.18f,.24f,0x6a7470);
        for (int i=0;i<11;i++)
            s.Box(6.02f,.5f+i*.34f,1.075f,5.41f,.063f,.09f,Zinc);
        for (int i=0;i<2;i++) {
            float x=-5.95f+i*5.92f;
            s.Box(x,4.47f,2.34f,3.65f,.16f,.33f,Steel);
            s.Box(x,4.37f,2.34f,3.41f,.06f,.22f,WorkLight);
            s.Box(x,2.08f,7.98f,4.61f,2.92f,.17f,i==0?0xa38b64:0x657c79);
        }
        s.Box(-5.86f,1.0f,6.78f,3.15f,1.42f,.86f,Enamel);
        s.Box(-5.86f,1.78f,6.78f,3.35f,.13f,.98f,Zinc);
        for(int j=0; j<4; j++) s.Box(-5.86f,.59f+j*.28f,6.337f,2.78f,.054f,.05f,Steel);
        foreach (float x in new[]{-.99f,1.41f}) {
            s.Box(x,1.41f,5.27f,.30f,2.52f,.36f,0x607f8d);
            s.Bar(s.P(x,.69f,5.26f),s.P(x*.35f,.67f,3.83f),.10f,Enamel);
        }
        for(int j=0;j<3;j++){
            var axle=s.P(-7.48f+j*.66f,1.13f,3.21f);
            s.mesh.Beam(axle-s.right*.22f,axle+s.right*.22f,.62f,Rubber,14);
        }
        s.Box(-6.82f,.46f,3.2f,2.22f,.20f,1.12f,Steel);
        s.Box(-6.82f,.95f,2.67f,2.22f,.12f,.11f,Zinc);

        // Cantilever the blade beyond the upstream gable. On the old mount
        // the nearer roof hid the lower half of the wheel. The modest toe-in
        // faces approaching traffic while keeping the whole sign over the lot.
        var away=(s.right+s.inland*.34f).normalized;
        var across=Vector3.Cross(Vector3.up,away);
        var hub=s.P(-10.14f,8.16f,2.18f);
        Vector3 Rim(float t)=>across*Mathf.Cos(t)+Vector3.up*Mathf.Sin(t);
        s.Bar(s.P(-9.14f,5.58f,2.17f),hub-Vector3.up*1.87f,.14f,Steel);
        s.Bar(s.P(-9.14f,7.00f,3.15f),hub+away*.20f,.11f,Steel);
        const int sections=32;
        for (int j=0;j<sections;j++) {
            var a=Rim(j*Mathf.PI*2/sections);var b=Rim((j+1)*Mathf.PI*2/sections);
            s.mesh.Beam(hub+a*1.58f,hub+b*1.58f,.37f,Rubber,8);
            foreach(int side in new[]{-1,1}) {
                var face=hub+away*(side*.302f);
                // Outer split amber ring, inner bead and five forked spokes
                // have distinct thicknesses, like the tread and rim of a tyre.
                if(j!=6 && j!=7 && j!=22 && j!=23)
                    s.mesh.Beam(face+a*1.71f,face+b*1.71f,.094f,AmberTube,6);
                s.mesh.Beam(face+a*1.24f,face+b*1.24f,.062f,BoneEnamel,6);
            }
        }
        foreach(int side in new[]{-1,1}) {
            var face=hub+away*(side*.32f);
            for(int j=0;j<5;j++){
                float a=(j+.25f)*Mathf.PI*2/5;
                var fork=face+Rim(a)*.63f;
                s.mesh.Beam(face+Rim(a)*.22f,fork,.086f,BoneEnamel,6);
                foreach(float spread in new[]{-.18f,.18f})
                    s.mesh.Beam(fork,face+Rim(a+spread)*1.23f,.068f,BoneEnamel,6);
            }
        }
        s.mesh.Beam(hub-away*.37f,hub+away*.37f,.20f,AmberTube,10);
        var plaque=hub-Vector3.up*2.35f;
        s.mesh.Box(plaque,3.71f,.94f,.25f,0x302b28,away);
        foreach(int side in new[]{-1,1})
            s.mesh.Lettering("TYRE",plaque-away*(side*.136f),away*side,.099f,BoneEnamel);
    }

    static void ColdStore(StreetFront s, MarinaGeometry painting) {
        const int Chalk=0xbcb59f, Teal=0x4c7b79, Board=0x304247;
        s.Box(0,.17f,6.0f,18.63f,.45f,11.9f,0x878178);
        s.Box(0,4.16f,6.2f,17.86f,7.92f,11.4f,Chalk);
        s.Box(0,8.30f,6.18f,18.05f,.42f,11.54f,0x948e80);
        // Stepped parapet with a clerestory, louvres and two rooftop cowls.
        s.Box(0,8.86f,5.52f,10.7f,1.85f,5.20f,Teal);
        s.Box(0,9.83f,5.52f,11.0f,.22f,5.51f,Zinc);
        for(int i=-3;i<=3;i++){
            s.Box(i*1.39f,8.91f,2.89f,1.19f,.87f,.13f,Board);
            s.Box(i*1.39f,9.13f,2.77f,1.24f,.075f,.28f,Zinc);
            s.Box(i*1.39f,8.86f,2.77f,1.24f,.075f,.28f,Zinc);
        }
        foreach(float x in new[]{-6.35f,-3.85f}){
            var riser=s.P(x,8.47f,10.0f);
            s.mesh.Beam(riser,riser+Vector3.up*1.4f,.37f,Zinc,10);
            s.mesh.Beam(riser+Vector3.up*1.35f,riser+Vector3.up*1.52f,.58f,Steel,10);
        }
        // Cream, stepped street elevation with a striped tailor-made awning.
        s.Box(0,6.36f,.43f,17.86f,1.55f,.22f,Teal);
        s.Text("QUAY COLD STORE",.25f,6.40f,.30f,.136f,0xf5d4a4);
        for (int i=0;i<13;i++) {
            float left=-8.84f+i*1.36f; const float width=1.36f;
            int ink=i%2==0 ? 0xbab6a3 : 0x416e70;
            var a=s.P(left,5.53f,.56f);var b=s.P(left,5.24f,.08f);
            s.mesh.Quad(a,a+s.right*width,b+s.right*width,b,ink);
            s.Box(left+width*.5f,5.12f,.08f,width,.24f,.10f,ink);
        }
        foreach(float x in new[]{-5.98f,0,5.98f}){
            s.Box(x,5.04f,.18f,1.12f,.075f,.18f,Warm);
            s.Box(x,2.86f,.39f,5.26f,4.38f,.25f,Board);
            s.Box(x,2.73f,.21f,4.94f,3.94f,.14f,0x6c8985);
            for(int j=-1;j<=1;j++) s.Box(x+j*1.42f,2.70f,.10f,.088f,3.76f,.12f,Steel);
            s.Box(x,2.91f,.11f,4.83f,.12f,.12f,Steel);
        }
        // The upstream end wall, not the street front, faces the player for
        // several seconds. Pigment wraps the actual wall plane, below coping.
        float wallX=8.944f, nearEdge=.69f, farEdge=11.75f, bottom=1.93f, top=7.46f;
        painting.Quad(s.P(wallX,bottom,nearEdge),s.P(wallX,top,nearEdge),s.P(wallX,top,farEdge),
            s.P(wallX,bottom,farEdge),0xffffff,new Rect(0,0,1,1));
        foreach(float u in new[]{.24f,.76f}){
            float z=Mathf.Lerp(nearEdge,farEdge,u);
            s.Bar(s.P(8.91f,7.83f,z),s.P(9.31f,7.99f,z),.055f,Steel);
            s.Box(9.26f,7.93f,z,.25f,.15f,.80f,Steel);
            s.Box(9.21f,7.84f,z,.18f,.05f,.65f,WorkLight);
        }
        s.Bar(s.P(-8.62f,.41f,.31f),s.P(-8.62f,7.89f,.31f),.080f,Zinc);
    }
}
}
