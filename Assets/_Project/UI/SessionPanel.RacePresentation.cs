using System;
using UnityEngine;
using UnityEngine.UI;

namespace Apex {
public sealed partial class SessionPanel {
    static readonly Color32 raceWhite=new(250,247,238,255),raceInk=new(21,25,31,255),
        raceRed=new(167,38,34,255),raceAqua=new(44,219,230,255),raceGold=new(255,202,65,255);
    static readonly Vector2 topLeft=new(0,1),topRight=new(1,1),bottomLeft=Vector2.zero,bottomRight=new(1,0);
    Sprite slate,ribbon,driftFace,touringFace;
    RectTransform classification,timing,dial;
    Image touringPaper,gearPatch;
    Text trackStrip,carBadge,speedUnit;
    readonly Image[] startLamps=new Image[3];
    readonly Text[] liveNames=new Text[3],finishNames=new Text[4],finishTimes=new Text[4];
    readonly Image[] liveStrips=new Image[3],finishStrips=new Image[4];
    RaceRevBand revBand;
    RaceCar instrumentCar;
    string raceTrackName;

    static void Place(Component c,Vector2 corner,float x,float y,float w,float h){
        DaylightUI.Place(c,corner.x,corner.y,x,y,w,h);
    }
    static void Face(Image image,Sprite sprite,Color tint){
        image.sprite=sprite;image.type=Image.Type.Simple;image.color=tint;
    }
    static void SkinCard(Transform card,Sprite sprite,Color tint){
        Face(card.GetComponent<Image>(),sprite,tint);
        var rule=card.Find("分隔线");if(rule)rule.gameObject.SetActive(false);
    }
    Image Strip(Transform parent,string title,Sprite sprite,Color tint,float x,float y,float w,float h){
        var node=new GameObject(title,typeof(RectTransform),typeof(Image));
        node.transform.SetParent(parent,false);
        var image=node.GetComponent<Image>();image.raycastTarget=false;
        Face(image,sprite,tint);Place(image,topLeft,x,-y,w,h);return image;
    }
    Text RaceLabel(Transform parent,string title,float x,float y,float w,float h,int size){
        var t=Instantiate(mode,parent,false);t.name=title;t.text="";t.color=raceWhite;
        t.fontSize=size;t.fontStyle=FontStyle.BoldAndItalic;t.alignment=TextAnchor.MiddleLeft;
        t.resizeTextForBestFit=true;t.resizeTextMinSize=Mathf.Min(13,size);t.resizeTextMaxSize=size;
        t.horizontalOverflow=HorizontalWrapMode.Wrap;t.verticalOverflow=VerticalWrapMode.Truncate;
        Place(t,topLeft,x,-y,w,h);return t;
    }
    void SetUpRacePresentation(){
        slate=Resources.Load<Sprite>("RaceHUD/RaceSlate");ribbon=Resources.Load<Sprite>("RaceHUD/PositionRibbon");
        driftFace=Resources.Load<Sprite>("RaceHUD/DriftCluster");touringFace=Resources.Load<Sprite>("RaceHUD/TouringCluster");

        var mapCard=mapTitle.transform.parent;
        SkinCard(mapCard,slate,new Color(1,1,1,.86f));Place(mapCard,topLeft,22,-20,213,132);
        var viewport=map.transform.parent;Place(viewport,topLeft,8,-12,197,111);
        viewport.GetComponent<Image>().color=Color.clear;
        mapTitle.gameObject.SetActive(false);mapKey.gameObject.SetActive(false);
        mapOrientation.fontSize=11;Place(mapOrientation,topRight,-12,-2,70,18);

        timing=(RectTransform)mode.transform.parent;
        SkinCard(timing,slate,new Color(1,1,1,.91f));Place(timing,topRight,-22,-20,260,101);
        Place(mode,topLeft,16,-6,225,21);mode.fontSize=15;
        Place(sessionTitle,topLeft,15,-21,227,48);sessionTitle.fontSize=37;sessionTitle.fontStyle=FontStyle.BoldAndItalic;
        Place(lapData,topLeft,15,-69,232,23);lapData.fontSize=14;
        lapData.horizontalOverflow=HorizontalWrapMode.Overflow;

        classification=new GameObject("赛道与排名",typeof(RectTransform)).GetComponent<RectTransform>();
        classification.SetParent(hud.transform,false);Place(classification,bottomLeft,22,57,290,162);
        var head=Strip(classification,"场地条",ribbon,raceInk,0,0,241,30);
        trackStrip=RaceLabel(head.transform,"场地名称",16,0,202,30,19);
        var progress=Strip(classification,"赛事进度条",ribbon,raceInk,0,32,283,37);
        sessionData.transform.SetParent(progress.transform,false);Place(sessionData,topLeft,17,0,246,37);
        sessionData.fontStyle=FontStyle.BoldAndItalic;sessionData.fontSize=21;
        for(int i=0;i<liveNames.Length;i++){
            liveStrips[i]=Strip(classification,"相邻名次 "+i,ribbon,raceInk,4,72+29*i,211,27);
            liveNames[i]=RaceLabel(liveStrips[i].transform,"车手",15,0,172,27,18);
        }

        dial=(RectTransform)speed.transform.parent;
        SkinCard(dial,driftFace,Color.white);Place(dial,bottomRight,-22,20,343,161);
        touringPaper=Strip(dial,"浅色液晶",ribbon,new Color32(227,236,241,255),9,22,325,117);
        touringPaper.transform.SetAsFirstSibling();
        gearPatch=gear.transform.parent.GetComponent<Image>();
        Face(gearPatch,ribbon,raceRed);Place(gearPatch,topLeft,253,-54,70,55);
        Place(gear,topLeft,5,-1,60,52);gear.fontSize=40;gear.fontStyle=FontStyle.BoldAndItalic;
        gearPatch.transform.Find("挡位标签").gameObject.SetActive(false);
        speed.fontSize=62;speed.fontStyle=FontStyle.BoldAndItalic;Place(speed,topLeft,51,-37,127,81);
        speedUnit=dial.Find("车速单位").GetComponent<Text>();speedUnit.text="km/h";speedUnit.fontStyle=FontStyle.Italic;
        Place(speedUnit,topLeft,181,-69,54,31);speedUnit.fontSize=17;
        rpmLabel.gameObject.SetActive(false);revFill.transform.parent.gameObject.SetActive(false);
        var band=new GameObject("实时转速带",typeof(RectTransform),typeof(RaceRevBand));
        band.transform.SetParent(dial,false);revBand=band.GetComponent<RaceRevBand>();revBand.raycastTarget=false;
        var bandRect=revBand.rectTransform;bandRect.anchorMin=Vector2.zero;bandRect.anchorMax=Vector2.one;bandRect.offsetMin=bandRect.offsetMax=Vector2.zero;
        carBadge=RaceLabel(dial,"车辆编号",18,117,103,28,16);
        rpm.fontStyle=FontStyle.BoldAndItalic;rpm.fontSize=15;driveStatus.fontSize=16;driveStatus.fontStyle=FontStyle.Bold;

        var nav=leave.transform.parent;Place(nav,bottomLeft,22,14,248,34);
        DaylightUI.Ticket(leave,DaylightUI.Dark);Place(leave,bottomLeft,0,0,102,32);
        leave.GetComponentInChildren<Text>().fontSize=15;Place(driveKeys,topLeft,112,0,110,32);
        var keyHint=Strip(nav,"遥测键提示",ribbon,raceInk,106,1,85,31);
        driveKeys.transform.SetParent(keyHint.transform,false);Place(driveKeys,topLeft,7,0,70,31);
        driveKeys.alignment=TextAnchor.MiddleCenter;driveKeys.color=raceWhite;
        SkinCard(coach.transform,ribbon,raceInk);coach.transform.Find("教练标签").gameObject.SetActive(false);
        Place(advice,topLeft,18,0,289,41);advice.alignment=TextAnchor.MiddleCenter;advice.fontStyle=FontStyle.BoldAndItalic;
        SkinCard(startSignal.transform,slate,new Color(1,1,1,.91f));
        signal.fontStyle=FontStyle.BoldAndItalic;
        Place(signal,topLeft,5,-18,168,84);
        for(int i=0;i<startLamps.Length;i++)
            startLamps[i]=Strip(startSignal.transform,"起跑灯 "+i,ribbon,raceRed,39+i*35,10,28,8);
        // The Chinese font's line box is taller than the visible digits, especially at fractional Canvas scales.
        foreach(var field in new[]{mode,sessionTitle,speed,gear,signal,signalCaption,lapData,speedUnit,driveStatus,rpm}){
            field.verticalOverflow=VerticalWrapMode.Overflow;field.horizontalOverflow=HorizontalWrapMode.Overflow;
        }
        SkinCard(monitor.transform,slate,Color.white);SkinCard(tyreTemperatures.transform,slate,Color.white);
        StyleFinishSheet();
    }
    void FitRacePresentation(bool narrow){
        if(!classification)return;
        Place(coach.transform,new Vector2(.5f,1),0,narrow?-186:-22,325,41);
        Place(startSignal.transform,new Vector2(.5f,.67f),0,0,178,143);
        var keys=keyCaps[0].transform.parent;
        Place(keys,bottomLeft,narrow?22:324,narrow?228:20,212,72);
        Place(monitor.transform,bottomLeft,narrow?22:324,narrow?309:99,347,197);
        tyreTemperatures.Dock(dial,false);
        var resultCard=resultTitle.transform.parent;
        Place(resultCard,narrow?new Vector2(.5f,.5f):new Vector2(0,.5f),narrow?0:45,0,486,373);
    }
    void ResetRaceReadouts(){
        mode.text="本圈用时";mode.color=raceGold;sessionTitle.color=raceWhite;
        lapData.gameObject.SetActive(true);timing.sizeDelta=new Vector2(260,101);
        trackStrip.text=raceTrackName;classification.sizeDelta=new Vector2(290,69);
        foreach(var row in liveStrips)row.gameObject.SetActive(false);
    }
    void PresentVehicle(RaceCar car,bool detailed){
        var spec=car.spec;bool touring=spec.frontWheelDrive;
        bool measured=car.CompetitionChassis!=null && !car.Replica;
        if(instrumentCar!=car){
            instrumentCar=car;
            Face(dial.GetComponent<Image>(),touring?touringFace:driftFace,Color.white);
            touringPaper.gameObject.SetActive(touring);
            Face(gearPatch,ribbon,touring?raceGold:raceRed);
            speed.color=speedUnit.color=gear.color=touring?raceInk:raceWhite;
            carBadge.text=touring?"03 TCR / "+spec.factoryRaceNumber:"GR86 / "+spec.factoryRaceNumber;
            carBadge.color=rpm.color=touring?raceInk:raceWhite;
            Place(carBadge,topLeft,touring?46:20,touring?-22:-119,104,26);
            Place(rpm,topLeft,touring?197:126,touring?-22:-119,111,26);
            Place(driveStatus,topLeft,touring?35:213,touring?-108:-118,touring?268:110,28);
            driveStatus.alignment=touring?TextAnchor.MiddleCenter:TextAnchor.MiddleRight;
            tyreTemperatures.Bind(measured);
        }
        tyreTemperatures.gameObject.SetActive(detailed && measured);
        keyCaps[0].transform.parent.gameObject.SetActive(detailed);
        if(measured)tyreTemperatures.Refresh(car);
        var thermal=tyreTemperatures.status;
        if(measured && thermal.text.Contains("过热")){
            driveStatus.color=touring?raceRed:raceGold;driveStatus.text=thermal.text;
        }else{
            driveStatus.color=touring?raceInk:raceWhite;
            if(touring)driveStatus.text=measured?$"前胎 °C    左 {tyreTemperatures.wheels[0].reading.text}    右 {tyreTemperatures.wheels[1].reading.text}":"前胎 °C    —";
            else driveStatus.text=car.BoostRemaining>0?$"短喷 {car.BoostRemaining:F1} s":$"侧滑 {car.SignedDriftAngle:+0;-0;0}°";
        }
    }
    void PresentGrid(GridRace race,float elapsed){
        var order=race.order;var target=race.Watching;bool watching=race.Player.Finished;
        int rank=Array.IndexOf(order,target);
        bool closing=!float.IsInfinity(race.Deadline);
        mode.text=closing?"领跑车已冲线":"比赛用时";mode.color=closing?raceGold:raceWhite;
        sessionTitle.text=closing?$"收车　{Mathf.Max(0,race.Deadline-elapsed):F1} 秒":Clock(elapsed);
        sessionTitle.color=closing?raceGold:raceWhite;
        lapData.gameObject.SetActive(watching);timing.sizeDelta=new Vector2(260,watching?101:77);
        if(watching)lapData.text=$"你已冲线   P{Array.IndexOf(order,race.Player)+1}    {Clock(race.Player.finish)}";
        driveKeys.text=watching?"冲线后观战":"F7  遥测";
        trackStrip.text=watching?"观战  "+target.Name:raceTrackName;
        sessionData.text=$"P{rank+1} / {order.Length}      圈  {race.Lap(target)} / {race.course.laps}";
        int count=Mathf.Min(liveNames.Length,order.Length);
        classification.sizeDelta=new Vector2(290,69+count*29);
        int first=Mathf.Clamp(rank-1,0,order.Length-count);
        for(int i=0;i<liveNames.Length;i++){
            liveStrips[i].gameObject.SetActive(i<count);
            if(i>=count)continue;
            var entry=order[first+i];bool focus=entry==target;
            liveStrips[i].color=focus?raceAqua:raceInk;liveNames[i].color=focus?raceInk:raceWhite;
            liveNames[i].text=$"{first+i+1}     {(entry==race.Player?"你":entry.Name)}";
        }
    }
    void StyleFinishSheet(){
        var card=resultTitle.transform.parent;
        SkinCard(card,DaylightUI.Load("PagePaper"),Color.white);
        foreach(var t in card.GetComponentsInChildren<Text>(true))t.color=DaylightUI.Ink;
        resultTitle.fontStyle=FontStyle.BoldAndItalic;
        resultTime.fontStyle=FontStyle.BoldAndItalic;resultBest.color=DaylightUI.Red;
        Place(resultTitle,topLeft,29,-17,428,56);
        DaylightUI.Ticket(retry,DaylightUI.Primary);DaylightUI.Ticket(returnFromResults,DaylightUI.Light);
        DaylightUI.Ticket(replays.yes,DaylightUI.Primary);DaylightUI.Ticket(replays.no,DaylightUI.Light);
        retry.GetComponentInChildren<Text>().color=raceWhite;replays.yes.GetComponentInChildren<Text>().color=raceWhite;
        for(int i=0;i<finishNames.Length;i++){
            finishStrips[i]=Strip(card,"成绩行 "+(i+1),ribbon,Color.white,24,85+44*i,435,39);
            finishNames[i]=RaceLabel(finishStrips[i].transform,"名次与车手",18,0,228,39,21);
            finishTimes[i]=RaceLabel(finishStrips[i].transform,"完赛成绩",248,0,164,39,20);
            finishTimes[i].alignment=TextAnchor.MiddleRight;
            finishNames[i].color=finishTimes[i].color=raceInk;
            finishStrips[i].gameObject.SetActive(false);
        }
    }
}
}
