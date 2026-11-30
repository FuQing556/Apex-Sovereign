using System.Collections.Generic;
using UnityEngine;

namespace Apex.Editor {
internal static class MarinaSkylineBake {
    static readonly Vector3 up=Vector3.up;
    static readonly int[] views={0,2,5,7,10,13};
    static readonly int[] facades={0x526a76,0x705d60,0x425e6a,0x5c6479,0x856f68,0x40626a};
    static readonly int[] crowns={0x68e7ff,0xffca80,0xff559a};

    static BoxCollider Select(Circuit course,int station,List<BoxCollider> candidates,List<Vector3> selected) {
        var marker=course.gates[station];
        var eye=marker.position-marker.forward*42+up*2.2f;
        float best=0;BoxCollider winner=null;
        foreach(var candidate in candidates) {
            var b=candidate.bounds;var direction=b.center-eye;direction.y=0;
            float distance=direction.magnitude;
            if(distance<62 || distance>1150 || selected.Exists(p=>(p-b.center).sqrMagnitude<95*95))continue;
            float front=Vector3.Dot(marker.forward,direction/distance);
            if(front<.57f)continue;
            var aim=b.center+up*b.extents.y*.87f;
            var sight=new Ray(eye,(aim-eye).normalized);
            float range=Vector3.Distance(aim,eye);
            bool covered=false;
            foreach(var other in candidates) {
                if(other==candidate)continue;
                if(other.bounds.IntersectRay(sight,out var t) && t>0 && t<range-6){covered=true;break;}
            }
            if(covered)continue;
            float score=front*front*front*(b.size.y/(distance+110))*(1+Mathf.Clamp01(b.size.y/110));
            if(score<best)continue;
            best=score;winner=candidate;
        }
        return winner;
    }

    internal static void Build(Circuit course,Transform parent,string path,Material city,Material glass) {
        var candidates=new List<BoxCollider>();
        foreach(var c in course.GetComponentsInChildren<BoxCollider>())
            if(c.name=="Building footprint" && c.size.y>36)candidates.Add(c);
        var selected=new List<Vector3>();
        for(int i=0;i<views.Length;i++) {
            var c=Select(course,views[i],candidates,selected);
            if(!c)continue;
            var b=c.bounds;selected.Add(b.center);
            var p=new Vector3(b.center.x,b.min.y,b.center.z);
            var f=c.transform.forward;var r=c.transform.right;
            float w=c.size.x+.94f,d=c.size.z+.94f,h=c.size.y;
            var trim=new MarinaGeometry();var windows=new MarinaGeometry();
            int shell=facades[i%facades.Length],halo=crowns[i%3];
            float podium=Mathf.Clamp(h*.16f,7.4f,14);
            // The existing tower remains the core. A wider public podium and
            // a second, inset upper volume change the silhouette at both ends.
            MarinaCityForms.Shell(windows,p,f,w+3.2f,d+3.2f,podium,0x888489,0x53616b,2);
            trim.Box(p+up*podium,w+3.75f,.42f,d+3.75f,0xaab2b0,f);
            MarinaCityForms.Shell(windows,p+up*(podium+.22f),f,w,d,h-podium,shell,0x515963,1);
            int fins=i%2==0?5:3;
            for(int j=0;j<fins;j++) {
                float lateral=(j/(float)(fins-1)-.5f)*(w-.55f);
                foreach(int side in new[]{-1,1}){
                    var q=p+r*lateral+f*side*(d*.5f+.07f);
                    trim.Box(q+up*((h+podium)*.5f),.32f,h-podium,.48f,0x768492,f);
                }
            }
            float belt=Mathf.Floor(h*.57f/3.5f)*3.5f;
            trim.Box(p+up*belt,w+.56f,2.8f,d+.56f,0x283844,f);
            for(int l=0;l<5;l++)
                trim.Box(p+up*(belt-1.12f+l*.54f),w+.7f,.12f,d+.7f,0x738289,f);
            float topH=Mathf.Clamp(h*.16f,6.4f,22);
            var terrace=p+up*(h+.5f);
            if(i%3==0) {
                // A lit skybridge unites two separate service crowns.
                for(int s=-1;s<=1;s+=2) {
                    var q=terrace+r*(s*w*.27f);
                    MarinaCityForms.Shell(windows,q,f,w*.31f,d*.64f,topH,shell,0x737d82,1);
                    trim.Box(q+up*topH,w*.32f,.34f,d*.65f,halo,f);
                }
                trim.Box(terrace+up*topH*.74f,w*.54f,2.8f,d*.28f,0x788a94,f);
            } else if(i%3==1){
                // Successive setbacks and diagonal crown braces read on the skyline.
                MarinaCityForms.Shell(windows,terrace-r*w*.08f,f,w*.74f,d*.70f,topH*.65f,shell,0x707879,1);
                var lantern=terrace-r*w*.18f+up*topH*.65f;
                MarinaCityForms.Shell(windows,lantern,f,w*.43f,d*.53f,topH*.46f,0x53808a,0x899797,1);
                for(int s=-1;s<=1;s+=2) {
                    var low=lantern+r*(w*.22f)+f*(s*d*.24f);
                    var tip=lantern-r*(w*.22f)+f*(s*d*.24f)+up*topH*.84f;
                    trim.Beam(low,tip,.23f,halo,5);
                    trim.Beam(lantern-r*(w*.22f)+f*(s*d*.24f),tip,.29f,0x81919a,5);
                }
            } else {
                // An offset roof lantern floats above a plant floor with open vertical fins.
                var lantern=terrace+up*topH*.45f;
                trim.Box(terrace+up*topH*.23f,w*.60f,topH*.46f,d*.53f,0x313e4a,f);
                for(int j=0;j<9;j++){
                    var q=terrace+r*((j/8f-.5f)*w*.82f)-f*d*.34f;
                    trim.Box(q+up*topH*.22f,.26f,topH*.44f,.8f,0x93a3ae,f);
                }
                MarinaCityForms.Shell(windows,lantern,f,w*.84f,d*.69f,topH*.29f,0x51828b,0x566a76,1);
                trim.Box(lantern+up*topH*.30f,w*.87f,.32f,d*.72f,halo,f);
            }
            string label="Skyline view "+views[i]+" ";
            trim.Save(path,label+"crown and plant floors",parent,city);
            windows.Save(path,label+"curtain wall and podium",parent,glass);
        }
        Debug.Log($"Marina skyline: {selected.Count} towers visible across {views.Length} approach sightlines.");
    }
}
}
