using UnityEngine;
using UnityEngine.UI;

namespace Apex {
public sealed class TyreTemperaturePanel : MonoBehaviour {
    [System.Serializable]
    public struct Wheel {
        public RawImage tread;
        public Text reading;
    }
    public RectTransform diagram;
    public Text status;
    [Tooltip("左前、右前、左后、右后，与 RaceCar.wheels 的顺序相同。")]
    public Wheel[] wheels;
    [SerializeField, Min(0)] float panelSpacing=10;
    [SerializeField] Color cold = new Color32(110,191,255,255), warm = new Color32(99,226,185,255),
        hot = new Color32(255,180,77,255), overheated = new Color32(255,88,81,255);
    readonly int[] displayed = new int[4];
    readonly RaceHudRail[] heat=new RaceHudRail[4];

    public const int InstrumentWidth=228,InstrumentHeight=161;
    public void FitInstruments(){
        var title=transform.Find("标题").GetComponent<Text>();
        title.text="胎温  °C";title.fontSize=19;title.fontStyle=FontStyle.Bold;
        DaylightUI.Place(title,0,1,13,-4,121,28);
        DaylightUI.Place(status,1,1,-13,-4,84,28);status.fontSize=16;
        title.verticalOverflow=status.verticalOverflow=VerticalWrapMode.Overflow;
        DaylightUI.Place(diagram,0,1,0,-33,InstrumentWidth,124);
        var plan=wheels[0].tread.transform.parent;
        plan.localScale=Vector3.one*.77f;
        foreach(Transform child in diagram){
            if(child.name=="分隔线")child.gameObject.SetActive(false);
        }
        string[] positions={"左前","右前","左后","右后"};
        for(int i=0;i<wheels.Length;i++){
            var label=diagram.Find(positions[i]+"轮位").GetComponent<Text>();
            var value=wheels[i].reading;
            bool left=(i%2)==0;
            float x=left?5:153,top=i<2?1:63;
            DaylightUI.Place(label,0,1,x,-top,70,22);
            DaylightUI.Place(value,0,1,x,-top-21,70,34);
            label.fontSize=16;value.fontSize=27;
            label.fontStyle=FontStyle.Normal;value.fontStyle=FontStyle.Bold;
            label.verticalOverflow=value.verticalOverflow=VerticalWrapMode.Overflow;
            label.alignment=value.alignment=left?TextAnchor.MiddleRight:TextAnchor.MiddleLeft;
            var rail=new GameObject("轮胎热量",typeof(RectTransform),typeof(RaceHudRail)).GetComponent<RaceHudRail>();
            rail.transform.SetParent(diagram,false);rail.raycastTarget=false;
            DaylightUI.Place(rail,0,1,left?37:153,-top-56,38,3);
            heat[i]=rail;
        }
    }
    public void Dock(RectTransform neighbour,bool below){
        var r=(RectTransform)transform;
        r.anchorMin=neighbour.anchorMin;r.anchorMax=neighbour.anchorMax;r.pivot=neighbour.pivot;
        float separation=neighbour.rect.height+panelSpacing;
        r.anchoredPosition=neighbour.anchoredPosition+Vector2.up*(below?-separation:separation);
    }
    public void Bind(RaceCar car){
        Bind(car.CompetitionChassis!=null && !car.Replica);
        if(car.Replica)status.text="未同步";
    }
    public void Bind(bool measured){
        diagram.gameObject.SetActive(true);
        for(int i=0;i<displayed.Length;i++){
            displayed[i]=int.MinValue;
            if(measured)continue;
            var wheel=wheels[i];wheel.reading.text="—";wheel.reading.color=Color.gray;wheel.tread.color=Color.gray;
            if(heat[i])heat[i].Set(0,3,Color.gray);
            wheel.tread.rectTransform.localRotation=Quaternion.identity;
        }
        status.text=measured?"":"未采集";
        status.color=Color.gray;
    }
    Color Tint(float c,CompetitionSetup setup){
        if(c<setup.warmTyreC)return Color.Lerp(cold,warm,Mathf.InverseLerp(setup.ambientC,setup.warmTyreC,c));
        if(c<setup.hotTyreC)return Color.Lerp(warm,hot,Mathf.InverseLerp(setup.warmTyreC,setup.hotTyreC,c));
        return Color.Lerp(hot,overheated,Mathf.InverseLerp(setup.hotTyreC,setup.overheatC,c));
    }
    public void Refresh(RaceCar car){
        if(car.Replica){
            for(int i=0;i<wheels.Length;i++)wheels[i].tread.rectTransform.localRotation=Quaternion.Euler(0,0,-car.WheelSamples[i].steer);
            return;
        }
        var chassis=car.CompetitionChassis;
        if(chassis==null)return;
        Refresh(car.spec.competition,new Vector4(chassis.TyreC(0),chassis.TyreC(1),chassis.TyreC(2),chassis.TyreC(3)),
            new Vector4(car.wheels[0].steerAngle,car.wheels[1].steerAngle,car.wheels[2].steerAngle,car.wheels[3].steerAngle));
    }
    public void Refresh(CompetitionSetup setup,Vector4 temperatures,Vector4 steer){
        int overheatMask=0;
        float highest=float.NegativeInfinity;
        for(int i=0;i<wheels.Length;i++){
            float c=temperatures[i];
            highest=Mathf.Max(highest,c);
            if(c>=setup.overheatC)overheatMask|=1<<i;
            var wheel=wheels[i];
            var tint=Tint(c,setup);
            if(heat[i])heat[i].Set(Mathf.Lerp(.12f,1,Mathf.InverseLerp(setup.ambientC,setup.overheatC,c)),3,tint);
            wheel.tread.color=tint;
            wheel.tread.rectTransform.localRotation=Quaternion.Euler(0,0,-steer[i]);
            wheel.reading.color=Color.Lerp(tint,Color.white,.23f);
            int value=Mathf.RoundToInt(c);
            if(value==displayed[i])continue;
            displayed[i]=value;wheel.reading.text=value.ToString();
        }
        if(overheatMask!=0){
            status.text=overheatMask switch {
                1=>"左前过热",2=>"右前过热",4=>"左后过热",8=>"右后过热",
                3=>"前轮过热",12=>"后轮过热",15=>"四轮过热",_=>"多轮过热"
            };
        }else status.text=highest>=setup.hotTyreC?"高温":highest<setup.warmTyreC?"冷胎":"工作温度";
        status.color=Tint(highest,setup);
    }
}
}
