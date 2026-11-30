using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Apex.Editor {
public static class MarinaGridCheck {
    [MenuItem("Apex/Checks/Marina Bay/Verify cars in painted grid boxes")]
    public static void ValidateStartingGrid(){
        var race=UnityEngine.Object.FindAnyObjectByType<RaceSession>();
        if(!race || race.State!=RaceSession.Phase.Countdown || race.Grid==null || !race.Grid.course.HasStartingBoxes)
            throw new InvalidOperationException("Enter a Marina grid race and run this check during the countdown.");
        Debug.Log(Measure(race.Grid));
    }

    // Read the leading white stripes back from the baked mesh. This catches stale
    // paint or a moved gate even when the runtime and editor use the same formula.
    internal static string Measure(GridRace race){
        var course=race.course;
        var paint=course.transform.Find("Floodlight gantries fencing and paint").GetComponent<MeshFilter>();
        var verts=paint.sharedMesh.vertices;
        var marks=new List<Vector3>();
        var gate=course.gates[0];
        var depth=paint.transform.InverseTransformVector(gate.forward*.12f);
        var width=paint.transform.InverseTransformVector(gate.right*2.4f);
        for(int i=0;i+3<verts.Length;i++){
            if((verts[i+1]-verts[i]-depth).sqrMagnitude>.00001f || (verts[i+2]-verts[i+1]-width).sqrMagnitude>.00001f)continue;
            marks.Add(paint.transform.TransformPoint((verts[i]+verts[i+2])*.5f));
        }
        if(marks.Count!=16)throw new InvalidOperationException($"Expected 16 white front bars, found {marks.Count}.");
        var road=course.transform.Find("Grand Prix asphalt").GetComponent<MeshCollider>();
        Physics.SyncTransforms();
        var log=new StringBuilder("Marina painted grid");
        double previousProgress=double.PositiveInfinity;
        var ordered=race.entries.OrderBy(e=>e.slot).ToArray();
        for(int i=0;i<ordered.Length;i++){
            var entry=ordered[i];var car=entry.car;
            var mark=marks.OrderBy(p=>(p-course.StartingBoxFront(entry.slot)).sqrMagnitude).First();
            var fromMark=car.Chassis.position-mark;
            var lateral=Vector3.Dot(fromMark,gate.right);
            var yaw=Vector3.Angle(car.transform.forward,gate.forward);
            var clearance=-Vector3.Dot(fromMark,gate.forward)-Circuit.NoseReach(car);
            var planar=Vector3.ProjectOnPlane(mark-course.StartingBoxFront(entry.slot),gate.up);
            if(planar.magnitude>.025f || Mathf.Abs(lateral)>.08f || yaw>1 ||
               Mathf.Abs(clearance-Circuit.GridNoseClearance)>.08f ||
               !road.Raycast(new Ray(car.Chassis.position+Vector3.up,Vector3.down),out _,2))
                throw new InvalidOperationException($"P{entry.slot+1} grid registration: x={lateral:F3}, yaw={yaw:F2}, nose gap={clearance:F3}.");
            if(entry.next!=1 || entry.passed!=0 || entry.progress<0 || entry.progress>=previousProgress || race.order[i]!=entry)
                throw new InvalidOperationException($"Incorrect pre-start gate or rank for P{entry.slot+1}.");
            previousProgress=entry.progress;
            var pos=gate.InverseTransformPoint(car.Chassis.position);
            log.Append($" | P{entry.slot+1} {car.spec.name}: x {pos.x:F2}, z {pos.z:F2}, gap {clearance:F2} m");
        }
        return log.ToString();
    }
}
}
