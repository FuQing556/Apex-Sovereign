using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Apex {
public sealed partial class SessionPanel {
    static readonly Color32 raceWhite=new(250,247,238,255),raceInk=new(21,25,31,255),
        raceRed=new(167,38,34,255),raceAqua=new(44,219,230,255),raceGold=new(255,202,65,255);
    static readonly Vector2 topLeft=new(0,1),topRight=new(1,1),bottomLeft=Vector2.zero,bottomRight=new(1,0);
    Sprite slate,ribbon,driftFace,touringFace;
    RectTransform classification,timing,dial,keys;
    Image touringPaper,gearPatch,positionPatch;
    TextMeshProUGUI trackStrip,carBadge,positionMark;
    RaceHudRail clockRail;
    RaceTurnArrow turnArrow;
    readonly RaceHudRail[] commandRails=new RaceHudRail[5];
    readonly TextMeshProUGUI[] commandNames=new TextMeshProUGUI[5];
    readonly TextMeshProUGUI[] rpmScale=new TextMeshProUGUI[5];
    static readonly Color32 quietWhite=new(211,224,229,255),warningRed=new(255,104,85,255);
    Text speedUnit;
    readonly Text[] keyLegends=new Text[5];
    readonly Image[] startLamps=new Image[3];
    readonly TextMeshProUGUI[] liveNames=new TextMeshProUGUI[3],finishNames=new TextMeshProUGUI[4],finishTimes=new TextMeshProUGUI[4];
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
    RaceHudRail Rail(Transform parent,string title,float x,float y,float w,float h){
        var rail=new GameObject(title,typeof(RectTransform),typeof(RaceHudRail)).GetComponent<RaceHudRail>();
        rail.transform.SetParent(parent,false);rail.raycastTarget=false;
        Place(rail,topLeft,x,-y,w,h);return rail;
    }
    TextMeshProUGUI RaceLabel(Transform parent,string title,float x,float y,float w,float h,int size){
        var node=new GameObject(title,typeof(RectTransform),typeof(TextMeshProUGUI));node.transform.SetParent(parent,false);
        var t=node.GetComponent<TextMeshProUGUI>();t.font=signIn.account.textComponent.font;
        t.text="";t.color=raceWhite;t.fontSize=size;t.fontStyle=FontStyles.Normal;t.alignment=TextAlignmentOptions.MidlineLeft;
        t.textWrappingMode=TextWrappingModes.NoWrap;t.overflowMode=TextOverflowModes.Ellipsis;
        t.richText=false;t.raycastTarget=false;
        // Ellipsis checks the entire line box before it emits a glyph, even for a one-line name.
        var face=t.font.faceInfo;
        float lineBox=Mathf.Max(h,Mathf.Ceil(size*face.lineHeight*face.scale/face.pointSize)+2);
        Place(t,topLeft,x,-y+(lineBox-h)*.5f,w,lineBox);return t;
    }
    void SetUpRacePresentation(){
        slate=Resources.Load<Sprite>("RaceHUD/RaceSlate");ribbon=Resources.Load<Sprite>("RaceHUD/PositionRibbon");
        driftFace=Resources.Load<Sprite>("RaceHUD/DriftCluster");touringFace=Resources.Load<Sprite>("RaceHUD/TouringCluster");

        var mapCard=mapTitle.transform.parent;
        SkinCard(mapCard,slate,new Color(1,1,1,.96f));Place(mapCard,topLeft,22,-20,228,151);
        var viewport=map.transform.parent;Place(viewport,topLeft,10,-32,208,110);
        viewport.GetComponent<Image>().color=Color.clear;
        mapKey.gameObject.SetActive(false);
        mapTitle.text="赛道";mapTitle.fontSize=16;mapTitle.color=raceWhite;
        mapTitle.alignment=TextAnchor.MiddleLeft;mapTitle.verticalOverflow=VerticalWrapMode.Overflow;
        Place(mapTitle,topLeft,13,-5,113,25);
        mapOrientation.fontSize=15;mapOrientation.color=quietWhite;Place(mapOrientation,topRight,-13,-5,90,25);
        mapOrientation.verticalOverflow=VerticalWrapMode.Overflow;

        timing=(RectTransform)mode.transform.parent;
        SkinCard(timing,slate,Color.white);Place(timing,topRight,-22,-20,282,119);
        Place(mode,topLeft,16,-6,242,25);mode.fontSize=18;mode.fontStyle=FontStyle.Normal;
        Place(sessionTitle,topLeft,15,-29,250,45);sessionTitle.fontSize=40;sessionTitle.fontStyle=FontStyle.BoldAndItalic;
        Place(lapData,topLeft,16,-86,255,25);lapData.color=quietWhite;lapData.fontSize=16;lapData.fontStyle=FontStyle.Normal;
        clockRail=Rail(timing,"赛段与收车时限",17,77,245,5);
        lapData.horizontalOverflow=HorizontalWrapMode.Overflow;

        classification=new GameObject("赛道与排名",typeof(RectTransform)).GetComponent<RectTransform>();
        classification.SetParent(hud.transform,false);Place(classification,bottomLeft,22,94,308,162);
        var head=Strip(classification,"场地与分段",slate,Color.white,0,0,300,66);
        positionPatch=Strip(head.transform,"相对名次或车号",ribbon,raceAqua,4,6,72,53);
        positionMark=RaceLabel(positionPatch.transform,"赛车号牌",2,0,69,53,29);
        positionMark.alignment=TextAlignmentOptions.Midline;positionMark.fontStyle=FontStyles.Bold|FontStyles.Italic;
        trackStrip=RaceLabel(head.transform,"场地名称",83,4,207,28,21);
        sessionData.transform.SetParent(head.transform,false);Place(sessionData,topLeft,83,-35,211,23);
        sessionData.color=quietWhite;sessionData.fontStyle=FontStyle.Normal;sessionData.fontSize=17;sessionData.verticalOverflow=VerticalWrapMode.Overflow;
        for(int i=0;i<liveNames.Length;i++){
            liveStrips[i]=Strip(classification,"相邻名次 "+i,ribbon,raceInk,0,69+27*i,229,25);
            liveNames[i]=RaceLabel(liveStrips[i].transform,"车手",15,0,196,25,18);
        }

        dial=(RectTransform)speed.transform.parent;
        SkinCard(dial,driftFace,Color.white);Place(dial,bottomRight,-22,20,343,161);
        touringPaper=Strip(dial,"浅色液晶",ribbon,new Color32(227,236,241,255),9,22,325,117);
        touringPaper.transform.SetAsFirstSibling();
        gearPatch=gear.transform.parent.GetComponent<Image>();
        Face(gearPatch,ribbon,raceRed);Place(gearPatch,topLeft,253,-54,70,55);
        Place(gear,topLeft,5,-1,60,52);gear.fontSize=40;gear.fontStyle=FontStyle.BoldAndItalic;
        gearPatch.transform.Find("挡位标签").gameObject.SetActive(false);
        speed.fontSize=64;speed.fontStyle=FontStyle.BoldAndItalic;Place(speed,topLeft,48,-37,130,81);
        gear.resizeTextForBestFit=true;gear.resizeTextMinSize=27;gear.resizeTextMaxSize=40;
        speedUnit=dial.Find("车速单位").GetComponent<Text>();speedUnit.text="km/h";speedUnit.fontStyle=FontStyle.Italic;
        Place(speedUnit,topLeft,181,-69,54,31);speedUnit.fontSize=17;
        rpmLabel.gameObject.SetActive(false);revFill.transform.parent.gameObject.SetActive(false);
        var band=new GameObject("实时转速带",typeof(RectTransform),typeof(RaceRevBand));
        band.transform.SetParent(dial,false);revBand=band.GetComponent<RaceRevBand>();revBand.raycastTarget=false;
        var bandRect=revBand.rectTransform;bandRect.anchorMin=Vector2.zero;bandRect.anchorMax=Vector2.one;bandRect.offsetMin=bandRect.offsetMax=Vector2.zero;
        for(int i=0;i<rpmScale.Length;i++){
            var label=RaceLabel(dial,"千转刻度 "+i,0,0,24,18,14);
            label.text=(i*2).ToString();label.alignment=TextAlignmentOptions.Midline;label.color=quietWhite;
            rpmScale[i]=label;
        }
        carBadge=RaceLabel(dial,"车辆编号",18,117,103,28,16);
        rpm.fontStyle=FontStyle.Normal;rpm.fontSize=18;driveStatus.fontSize=18;driveStatus.fontStyle=FontStyle.Normal;

        var nav=leave.transform.parent;Place(nav,bottomLeft,22,14,248,34);
        Face(leave.GetComponent<Image>(),ribbon,raceInk);Place(leave,bottomLeft,0,0,105,32);
        var exitLabel=leave.GetComponentInChildren<Text>();exitLabel.fontSize=16;exitLabel.color=raceWhite;
        var keyHint=Strip(nav,"遥测键提示",ribbon,raceInk,107,1,99,31);
        driveKeys.transform.SetParent(keyHint.transform,false);Place(driveKeys,topLeft,5,0,88,31);
        driveKeys.alignment=TextAnchor.MiddleCenter;driveKeys.color=raceWhite;driveKeys.fontSize=16;driveKeys.verticalOverflow=VerticalWrapMode.Overflow;
        SkinCard(coach.transform,ribbon,raceInk);coach.transform.Find("教练标签").gameObject.SetActive(false);
        var turn=new GameObject("首个弯道方向",typeof(RectTransform),typeof(RaceTurnArrow));
        turn.transform.SetParent(coach.transform,false);turnArrow=turn.GetComponent<RaceTurnArrow>();turnArrow.raycastTarget=false;
        turnArrow.color=raceGold;Place(turnArrow,topLeft,15,-5,35,36);
        Place(advice,topLeft,55,0,325,46);advice.alignment=TextAnchor.MiddleLeft;advice.fontStyle=FontStyle.Normal;advice.fontSize=21;
        advice.verticalOverflow=VerticalWrapMode.Overflow;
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
        tyreTemperatures.FitInstruments();
        keys=(RectTransform)keyCaps[0].transform.parent;
        string[] captions={"油门","左转","右转","制动","手刹"};
        int[] columns={0,1,3,2,4};
        for(int i=0;i<keyCaps.Length;i++){
            keyLegends[i]=keyCaps[i].GetComponentInChildren<Text>();
            keyLegends[i].fontSize=21;keyLegends[i].fontStyle=FontStyle.Bold;
            keyLegends[i].verticalOverflow=VerticalWrapMode.Overflow;
            float width=i==4?77:56;
            Place(keyCaps[i],topLeft,columns[i]*58,0,width,58);
            Face(keyCaps[i],slate,Color.white);
            Place(keyLegends[i],topLeft,2,-1,width-4,26);
            var caption=RaceLabel(keyCaps[i].transform,"驾驶动作",2,24,width-4,23,16);
            caption.text=captions[i];caption.alignment=TextAlignmentOptions.Midline;caption.color=quietWhite;commandNames[i]=caption;
            commandRails[i]=Rail(keyCaps[i].transform,"实际输入量",8,49,width-17,4);
        }
        ApplyKeyLegends();
        ShowKeys(0);
        StyleFinishSheet();
    }
    void FitRacePresentation(bool narrow){
        if(!classification)return;
        Place(coach.transform,new Vector2(.5f,1),0,narrow?-216:-22,394,46);
        Place(startSignal.transform,new Vector2(.5f,.67f),0,0,178,143);
        Place(keys,bottomLeft,22,narrow?55:20,309,58);
        Place(leave.transform.parent,bottomLeft,narrow?22:344,narrow?14:20,211,32);
        classification.anchoredPosition=new Vector2(22,narrow?124:91);
        Place(monitor.transform,bottomLeft,narrow?22:344,narrow?292:68,347,197);
        // Keep both instruments on the same baseline where there is room; stack them on narrow screens.
        var tyreOffset=narrow?new Vector2(-22,190):new Vector2(-373,20);
        Place(tyreTemperatures,bottomRight,tyreOffset.x,tyreOffset.y,TyreTemperaturePanel.InstrumentWidth,TyreTemperaturePanel.InstrumentHeight);
        var resultCard=resultTitle.transform.parent;
        Place(resultCard,narrow?new Vector2(.5f,.5f):new Vector2(0,.5f),narrow?0:45,0,486,373);
    }
    void ResetRaceReadouts(){
        mode.text="本圈用时";mode.color=raceGold;sessionTitle.color=raceWhite;
        lapData.gameObject.SetActive(true);timing.sizeDelta=new Vector2(282,119);
        trackStrip.text=raceTrackName;classification.sizeDelta=new Vector2(308,66);
        clockRail.Set(0,1,raceAqua);
        foreach(var rail in commandRails)rail.Set(0,1,raceAqua);
        tyreTemperatures.gameObject.SetActive(true);
        keys.gameObject.SetActive(true);
        foreach(var row in liveStrips)row.gameObject.SetActive(false);
    }
    void PresentVehicle(RaceCar car){
        var spec=car.spec;bool touring=spec.frontWheelDrive;
        bool measured=car.CompetitionChassis!=null && !car.Replica;
        if(instrumentCar!=car){
            instrumentCar=car;
            Face(dial.GetComponent<Image>(),touring?touringFace:driftFace,Color.white);
            touringPaper.gameObject.SetActive(touring);
            Face(gearPatch,ribbon,touring?raceGold:raceRed);
            speed.color=speedUnit.color=gear.color=touring?raceInk:raceWhite;
            carBadge.text=touring?"03 TCR / "+spec.factoryRaceNumber:"GR86 / "+spec.factoryRaceNumber;
            if(map.Field==null){
                positionMark.text=spec.factoryRaceNumber.ToString();
                positionPatch.color=touring?raceAqua:raceRed;
                positionMark.color=touring?raceInk:raceWhite;
            }
            carBadge.color=rpm.color=touring?raceInk:raceWhite;
            float limit=spec.competition?spec.competition.limiterRpm:spec.upshift;
            for(int i=0;i<rpmScale.Length;i++){
                float t=i*2000f/Mathf.Max(1,limit);
                var label=rpmScale[i];label.gameObject.SetActive(!touring && t<=1);
                if(touring || t>1)continue;
                var point=RaceRevBand.DriftPoint(t);
                Place(label,topLeft,point.x*dial.rect.width-12,-point.y*dial.rect.height+22,24,21);
                label.color=t>.8f?warningRed:quietWhite;
            }
            Place(carBadge,topLeft,touring?42:18,touring?-22:-119,111,26);
            Place(rpm,topLeft,touring?193:126,touring?-22:-119,111,26);
            Place(driveStatus,topLeft,touring?35:213,touring?-108:-118,touring?268:110,28);
            driveStatus.alignment=touring?TextAnchor.MiddleCenter:TextAnchor.MiddleRight;
            tyreTemperatures.Bind(car);
        }
        tyreTemperatures.Refresh(car);
        var thermal=tyreTemperatures.status;
        if(measured && thermal.text.Contains("过热")){
            driveStatus.color=touring?raceRed:raceGold;driveStatus.text=thermal.text;
        }else{
            driveStatus.color=touring?raceInk:raceWhite;
            if(touring)driveStatus.text=car.ManualGears?"前驱  /  手动换挡":"前驱  /  自动换挡";
            else driveStatus.text=car.BoostRemaining>0?$"短喷 {car.BoostRemaining:F1} s":$"侧滑 {car.SignedDriftAngle:+0;-0;0}°";
        }
    }
    void PresentGrid(GridRace race,float elapsed){
        var order=race.order;var target=race.Watching;bool watching=race.Player.Finished;
        int rank=Array.IndexOf(order,target);
        float deadline=race.Deadline;bool closing=!float.IsInfinity(deadline);
        float remaining=Mathf.Max(0,deadline-elapsed);
        Color32 accent=closing?(remaining<6?warningRed:raceGold):raceAqua;
        mode.text=closing?"领跑车已冲线  ·  收车倒计时":"比赛用时";mode.color=closing?accent:quietWhite;
        sessionTitle.text=closing?$"{remaining:F1} 秒":Clock(elapsed);
        sessionTitle.color=closing?accent:raceWhite;
        clockRail.Set(closing?remaining/Mathf.Max(.1f,race.tune.finishWindow):Mathf.Clamp01((float)target.passed/Mathf.Max(1,race.course.gates.Length*race.course.laps)),closing?10:race.course.gates.Length,accent);
        lapData.gameObject.SetActive(watching);timing.sizeDelta=new Vector2(282,watching?119:94);
        if(watching)lapData.text=$"你已冲线   P{Array.IndexOf(order,race.Player)+1}    {Clock(race.Player.finish)}";
        driveKeys.text=watching?"冲线后观战":KeyName(DrivingAction.Telemetry)+"  遥测";
        if(keys.gameObject.activeSelf==watching)keys.gameObject.SetActive(!watching);
        trackStrip.text=watching?"观战  "+target.Name:raceTrackName;
        positionMark.text="P"+(rank+1);positionMark.color=raceInk;positionPatch.color=raceAqua;
        sessionData.text=$"{order.Length} 车竞速   圈 {race.Lap(target)} / {race.course.laps}";
        int count=Mathf.Min(liveNames.Length,order.Length);
        classification.sizeDelta=new Vector2(308,66+count*27);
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
            finishTimes[i].alignment=TextAlignmentOptions.MidlineRight;
            finishNames[i].color=finishTimes[i].color=raceInk;
            finishStrips[i].gameObject.SetActive(false);
        }
    }
}
}
