using System.Collections.Generic;
using UnityEngine;

namespace Apex {
// The renderer user value selects a chassis, including when two cars touch.
// Liveries and brake lamps retain their own material property blocks.
internal sealed class MarinaCarWater {
    static readonly int Frames=Shader.PropertyToID("_MarinaWetCarFrames");
    static readonly int Clock=Shader.PropertyToID("_MarinaWetCarTime");
    readonly RaceCar[] cars=new RaceCar[4];
    readonly Matrix4x4[] frames=new Matrix4x4[4];
    readonly List<MeshRenderer> renderers=new();
    readonly List<Material> materials=new();
    public void Update(RaceSession session){
        if(!session)return;
        var grid=session.Grid;
        for(int i=0;i<cars.Length;i++){
            var car=grid==null?(i==0?session.Car:null):(i<grid.entries.Length?grid.entries[i].car:null);
            if(cars[i] && cars[i]!=car){Mark(cars[i],0);cars[i]=null;}
        }
        for(int i=0;i<cars.Length;i++){
            var car=grid==null?(i==0?session.Car:null):(i<grid.entries.Length?grid.entries[i].car:null);
            SetCar(i,car,car?car.VisualVelocity:Vector3.zero);
        }
        Shader.SetGlobalMatrixArray(Frames,frames);
        Shader.SetGlobalFloat(Clock,Time.timeSinceLevelLoad);
    }

    void SetCar(int slot,RaceCar car,Vector3 velocity){
        if(cars[slot]!=car){
            if(car)Mark(car,(uint)(slot+1));
            cars[slot]=car;
        }
        if(!car){frames[slot]=Matrix4x4.zero;return;}
        var pose=car.transform;
        var frame=pose.worldToLocalMatrix;
        // Gravity carries a resting drop down the panel. Air shear pulls the film
        // towards the tail at speed and reverses on a reversing car.
        var air=MarinaRainEffects.FallVelocity-velocity;
        var flow=pose.InverseTransformDirection(Vector3.down*8f+new Vector3(air.x,0,air.z)*.53f);
        frame.SetRow(3,new Vector4(flow.x,flow.y,flow.z,1));
        frames[slot]=frame;
    }

    void Mark(RaceCar car,uint value){
        car.GetComponentsInChildren(true,renderers);
        foreach(var renderer in renderers){
            renderer.GetSharedMaterials(materials);
            foreach(var material in materials){
                if(!material || material.shader.name!="Apex/Racing Lacquer")continue;
                renderer.SetShaderUserValue(value);
                break;
            }
        }
    }
}
}
