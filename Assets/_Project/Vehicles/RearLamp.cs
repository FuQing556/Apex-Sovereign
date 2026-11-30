using UnityEngine;

namespace Apex {
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshRenderer))]
    public sealed class RearLamp : MonoBehaviour {
        public int materialIndex;
        static readonly int Emission=Shader.PropertyToID("_EmissionColor");
        public static readonly Color RunningEmission=new Color(.72f,.012f,.008f,1f);
        static readonly Color StopEmission=new Color(4.2f,.045f,.018f,1f);
        RaceCar car;
        MeshRenderer lens;
        MaterialPropertyBlock properties;
        bool isBraking;

        void Awake(){
            car=GetComponentInParent<RaceCar>();
            if(!car){enabled=false;return;}
            lens=GetComponent<MeshRenderer>();
            properties=new MaterialPropertyBlock();
        }

        void LateUpdate(){
            bool next=car.BrakeLampsOn;
            if(next!=isBraking) SetBraking(next);
        }

        void OnDisable(){
            if(isBraking) SetBraking(false);
        }

        void SetBraking(bool active){
            lens.GetPropertyBlock(properties,materialIndex);
            properties.SetColor(Emission,active?StopEmission:RunningEmission);
            lens.SetPropertyBlock(properties,materialIndex);
            isBraking=active;
        }
    }
}
