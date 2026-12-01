using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Apex.Editor {
public static class MarinaMediaLandmark {
    const string Folder="Assets/_Project/Tracks/MarinaBay";
    const string Group="Waterfront festival pavilions";
    const string Original="Waterfront festival media on building facades";
    const string AtlasPath=Folder+"/Pelagic and Rotor festival commissions.png";
    const int Steel=0x364250, Fascia=0x27303e, Silver=0x728598, Sill=0x586576;
    const int Blue=0x68e7ff, Rose=0xff559a, Warm=0xffca80;
    static readonly Vector3 Up=Vector3.up;

    readonly struct Site {
        internal readonly Vector3 original, centre, right, normal;
        internal readonly float width,height,originalHeight,originalWidth;
        internal readonly int program;
        internal string Name=>program==0?"TIDELINE":"ROTOR";
        internal int Accent=>program==0?Blue:Rose;
        internal Site(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int id) {
            program=id;original=(a+c)*.5f;right=(d-a).normalized;normal=Vector3.Cross(Up,right);
            originalWidth=Vector3.Distance(d,a);originalHeight=Vector3.Distance(b,a);
            width=originalWidth*1.047f;height=originalHeight*1.038f;
            centre=original+normal*.84f;
        }
        internal Vector3 Point(float across,float worldY,float projection)=>
            centre+right*across+Up*(worldY-centre.y)+normal*projection;
    }

    static Site FindSite(MeshFilter source,Vector3 address,int program) {
        // Work from the installed wall's actual extent and winding after a city rebuild.
        var v=source.sharedMesh.vertices;
        for(int i=0;i+3<v.Length;i+=4) {
            var a=source.transform.TransformPoint(v[i]);var c=source.transform.TransformPoint(v[i+2]);
            if(((a+c)*.5f-address).sqrMagnitude>9)continue;
            return new Site(a,source.transform.TransformPoint(v[i+1]),c,source.transform.TransformPoint(v[i+3]),program);
        }
        throw new InvalidOperationException("Festival wall missing at "+address);
    }

    static void BuildPavilion(Site s,Transform root,Texture2D atlas,Material metal) {
        var frame=new MarinaGeometry();
        void Box(float x,float y,float z,float w,float h,float d,int color)=>
            frame.Box(s.Point(x,y,z),w,h,d,color,s.normal);
        var screen=new MarinaGeometry();
        float half=s.width*.5f, bottom=s.centre.y-s.height*.5f, top=s.centre.y+s.height*.5f;
        screen.Quad(s.Point(-half,bottom,0),s.Point(-half,top,0),s.Point(half,top,0),s.Point(half,bottom,0),
            0xffffff,new Rect(0,0,1,1));
        Box(0,s.centre.y,-.55f,s.width+.44f,s.height+.42f,1.04f,Fascia);
        float facadeHalf=s.originalWidth/.83f*.5f;
        float bayWidth=facadeHalf-half;
        float baseY=bottom-1.25f;
        float crown=top+2.3f;
        int floors=Mathf.Max(6,Mathf.RoundToInt((crown-baseY)/3.8f));
        float pitch=(crown-baseY)/floors;

        // Each outer bay has lit interiors behind physical floor slabs and a
        // projecting fin. The front and both reveals stay visible on approach.
        for(int side=-1;side<=1;side+=2) {
            float bayX=(half+bayWidth*.5f)*side;
            for(int level=0;level<floors;level++) {
                float y=baseY+(level+.5f)*pitch;
                int pattern=(level*7+s.program*3+(side+1)*5)%11;
                int glass=pattern<2?0x91c1d7:pattern==6?0xe2c28f:pattern<5?0x638bfa:0x26394a;
                Box(bayX,y,-.95f,bayWidth-.32f,pitch-.43f,.20f,glass);
                Box(bayX,y-pitch*.5f,-.42f,bayWidth+.22f,.29f,1.65f,Sill);
                Box(bayX+side*bayWidth*.13f,y,-.71f,.095f,pitch-.31f,.28f,Steel);
                if(pattern==6 || pattern==8)
                    for(int slat=0;slat<3;slat++)Box(bayX,y+pitch*.27f-slat*.20f,-.56f,bayWidth-.39f,.069f,.20f,Silver);
            }
            Box(side*(half+.12f),(baseY+crown)*.5f,-.18f,.29f,crown-baseY,.94f,Steel);
            Box(side*(facadeHalf-.13f),(baseY+crown)*.5f,-.30f,.27f,crown-baseY,1.65f,Silver);
            // Intermittent neon grazes the aluminium reveal, with unlit storeys between runs.
            for(int level=side<0?0:1;level<floors-1;level+=3) {
                float y=baseY+(level+.94f)*pitch;
                Box(side*(facadeHalf-.13f),y,.55f,.16f,pitch*1.67f,.09f,s.Accent);
            }
        }
        // Recessed parapet, stepped canopy and an actual service enclosure.
        Box(0,top+.26f,-.23f,s.width+.85f,.36f,.99f,Silver);
        Box(0,top+.88f,-.81f,s.width+.3f,.85f,.80f,Fascia);
        Box(0,top+1.36f,-.91f,s.width*.92f,.18f,1.12f,Sill);
        for(float x=-half+1;x<half-1;x+=.78f)
            Box(x,top+.86f,-.34f,.17f,.56f,.22f,Steel);
        Box(0,bottom-.28f,.22f,s.width+.76f,.44f,1.16f,Steel);
        Box(0,bottom-.58f,-.26f,s.width+.86f,.17f,1.97f,Silver);
        Box(0,bottom-1.14f,-.03f,s.width*.92f,1.02f,.62f,Fascia);
        float letters=Mathf.Min(.103f,s.width*.0037f);
        frame.Lettering(s.Name,s.Point(-half*.61f,bottom-1.14f,.31f),-s.normal,letters,0xfff5da);
        for(int i=0;i<4;i++) {
            float x=half*(.2f+i*.187f);
            Box(x,bottom-.79f,.37f,s.width*.062f,.085f,.09f,Warm);
        }
        var material=MarinaBayBuilder.MaterialAt(s.Name+" exhibition LED","Apex/Marina Festival Wall");
        material.SetTexture("_Artwork",atlas);material.SetFloat("_Program",s.program);
        material.SetFloat("_Aspect",s.width/s.height);material.SetFloat("_Width",s.width);
        var cabinet=frame.Save(Folder,s.Name+" architectural reveals and canopy",root,metal);
        var display=screen.Save(Folder,s.Name+" continuous LED facade",root,material);
        foreach(var item in new[]{cabinet,display}) {
            var renderer=item.GetComponent<MeshRenderer>();
            renderer.lightProbeUsage=LightProbeUsage.Off;renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
        }
    }

    static void UpdateReflectionTable(Texture2D table,Site[] sites) {
        int columns=table.width;var pixels=table.GetPixels();
        foreach(var s in sites)for(int row=0;row<6;row+=3)for(int x=0;x<columns;x++) {
            int i=row*columns+x;
            var source=pixels[i];var centre=new Vector3(source.r,source.g,source.b);
            if(source.a<2 || (centre-s.original).sqrMagnitude>2.5f)continue;
            pixels[i]=new Color(s.centre.x,s.centre.y,s.centre.z,s.width);
            var span=pixels[i+columns];span.a=s.height;pixels[i+columns]=span;
            pixels[i+2*columns]=new Color(-1-s.program,0,0,0);
        }
        table.SetPixels(pixels);table.Apply(false,false);EditorUtility.SetDirty(table);
    }

    public static void Install(Circuit course) {
        var district=course.transform.Find("Marina city districts");
        var atlas=AssetDatabase.LoadAssetAtPath<Texture2D>(AtlasPath);
        var rig=course.GetComponent<MarinaFloodlights>();
        if(!district || !atlas || !rig || !rig.roadSurface)
            throw new InvalidOperationException("Waterfront festival requires city architecture, exhibition artwork and the floodlight survey.");
        var source=district.Find(Original).GetComponent<MeshFilter>();
        var sites=new[]{FindSite(source,new Vector3(183.44f,23.58f,12.11f),0),
                        FindSite(source,new Vector3(-234.53f,27.66f,276.23f),1)};
        var root=district.Find(Group);
        if(root)UnityEngine.Object.DestroyImmediate(root.gameObject);
        root=new GameObject(Group).transform;root.SetParent(district,false);
        var metal=MarinaBayBuilder.MaterialAt("City night","Apex/Marina Night");
        foreach(var s in sites)BuildPavilion(s,root,atlas,metal);
        var table=rig.roadSurface.GetTexture("_MediaSources") as Texture2D;
        if(!table || table.height!=6)throw new InvalidOperationException("Festival facades require the wet road reflection survey.");
        UpdateReflectionTable(table,sites);
        bool lightingChanged=false;
        foreach(var s in sites) {
            var lower=s.original-Up*(s.originalHeight*.5f);
            for(int i=0;i<rig.signs.Length;i++) {
                if(((Vector3)rig.signs[i]-lower).sqrMagnitude>1)continue;
                int spectrum=s.program==0?3:4;
                if(rig.signs[i].w!=spectrum){rig.signs[i].w=spectrum;lightingChanged=true;}
                break;
            }
        }
        if(lightingChanged)MarinaNightLightingBake.BakeField(rig);
        rig.festivalCampaigns=atlas;rig.BindLighting();EditorUtility.SetDirty(rig);
    }
}
}
