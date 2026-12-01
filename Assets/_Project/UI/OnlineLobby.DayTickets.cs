using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Apex {
public sealed partial class OnlineLobby {
    static readonly Color paper=new Color32(255,250,238,255),ink=new Color32(35,36,34,255),scarlet=new Color32(187,40,39,255);
    RectTransform picker,pickerDock,brand,eventCard,trackRow,modeRow,ghostRow,ruleRow;
    Button eventSettings,eventDone;
    Text noGhost,pickerPaintName;
    Button[] modelTabs,pickerColors;
    Button pickerDone;
    RectTransform pickerHeading,pickerSwatches;
    bool picking;

    void BuildDayTickets(RectTransform parent){
        brand=parent.Find("车库标题") as RectTransform;
        if(brand){
            foreach(Transform child in brand)child.gameObject.SetActive(false);
            brand.GetComponent<Image>().color=Color.clear;
            var mast=Art(brand,"页眉衬纸","LeftVellum",-68,-38,502,156);
            mast.transform.SetAsFirstSibling();
            var logo=DaylightUI.Picture(brand,"赛事字标","Wordmark");Stretch(logo.rectTransform);logo.preserveAspect=true;
        }
        BuildRacePass(parent);BuildEventSettings();BuildTrackPicker();
        picker=Group(parent,"选车展位");Stretch(picker);
        var surface=Group(picker,"拖动车辆视角");Stretch(surface);
        surface.gameObject.AddComponent<Image>().color=Color.clear;
        surface.gameObject.AddComponent<ShowroomDrag>().session=race;
        pickerDock=Group(picker,"车型与车色");
        DaylightUI.Surface(pickerDock.gameObject.AddComponent<Image>(),DaylightUI.Light);
        pickerHeading=Group(picker,"车型标题");
        DaylightUI.Surface(pickerHeading.gameObject.AddComponent<Image>(),DaylightUI.Dark);
        var modelHeading=Label(pickerHeading,"车型选择",33,24,3,377,53);DaylightUI.Title(modelHeading,33);modelHeading.color=paper;
        pickerSpec=Label(pickerHeading,"",19,26,53,381,33);pickerSpec.color=new Color32(230,221,206,255);
        var orbit=Label(pickerHeading,"拖动展车可环视",16,26,88,355,30);orbit.color=new Color32(215,188,158,255);
        modelTabs=new Button[race.entries.Length];float modelWidth=790f/Mathf.Max(1,modelTabs.Length);
        for(int i=0;i<modelTabs.Length;i++){
            int index=i;var entry=race.entries[i];
            var b=modelTabs[i]=Button(pickerDock,entry.spec.displayName,()=>race.ChooseGarageCar(index));
            Rect(b,0,1,184+modelWidth*i,-12,modelWidth-9,69);
            Art(b.transform,"车辆缩略图",entry.spec.frontWheelDrive?"LynkPreview":"GR86Preview",14,6,109,56).preserveAspect=true;
            b.GetComponentInChildren<Text>().rectTransform.offsetMin=new Vector2(116,0);
        }
        pickerSwatches=Group(picker,"车色");DaylightUI.Surface(pickerSwatches.gameObject.AddComponent<Image>(),DaylightUI.Light);
        pickerPaintName=Label(pickerSwatches,"",18,16,0,164,49);
        pickerPaintName.resizeTextForBestFit=true;pickerPaintName.resizeTextMinSize=14;pickerPaintName.resizeTextMaxSize=18;
        var paletteRow=Group(pickerSwatches,"色样");Rect(paletteRow,0,1,186,-6,315,38);pickerColors=Swatches(paletteRow);
        pickerDone=Button(pickerDock,"返回大厅",()=>SetPicker(false));
        Rect(pickerDone,0,1,16,-20,146,52);StyleUtility(pickerDone,21);
        picker.gameObject.SetActive(false);
    }
    void StyleTicket(Button b,Color fill,Color lettering,int size,float tilt=0){
        DaylightUI.Ticket(b,fill==scarlet?DaylightUI.Primary:fill==ink?DaylightUI.Dark:DaylightUI.Light);
        var text=b.GetComponentInChildren<Text>(true);text.color=lettering;text.fontSize=size;text.fontStyle=FontStyle.Bold;
        text.CrossFadeColor(Color.white,0,true,true);
        b.transform.localRotation=Quaternion.Euler(0,0,tilt);
        TicketMotion.Attach(b,fill==paper?DaylightUI.Red:paper);
    }
    void StyleUtility(Button button,int size){
        var face=button.GetComponent<Image>();face.sprite=null;face.type=Image.Type.Simple;face.color=Color.clear;
        var label=button.GetComponentInChildren<Text>(true);label.color=Color.white;label.fontSize=Mathf.Max(17,size);
        label.fontStyle=FontStyle.Bold;label.alignment=TextAnchor.MiddleCenter;
        button.targetGraphic=label;
        var colors=ColorBlock.defaultColorBlock;
        colors.normalColor=ink;
        colors.selectedColor=colors.highlightedColor=new Color32(117,25,20,255);
        colors.pressedColor=new Color32(104,21,16,255);
        colors.disabledColor=new Color32(118,109,94,255);colors.fadeDuration=.08f;
        button.colors=colors;
        TicketMotion.Attach(button,DaylightUI.Red);
    }
    void BuildEventSettings(){
        eventCard=Group(screen,"赛事设置票");Rect(eventCard,.5f,.5f,0,0,970,488);
        DaylightUI.Page(eventCard.gameObject.AddComponent<Image>());
        Heading(eventCard,"赛事设置",26,20,555,43);Rule(eventCard,32,92,907);
        eventPhoto=CircuitPhoto(eventCard,"赛道预览","RidgePhoto",472,120,460,259);
        trackRow=EventRow("赛道",134);modeRow=EventRow("赛制",211);
        ghostRow=EventRow("参赛幽灵",288);ruleRow=EventRow("对手车辆",288);
        noGhost=Label(ghostRow,"暂无可用幽灵",16,100,0,258,46);noGhost.color=new Color32(100,86,71,255);
        MountEventControl(p.track,trackRow);MountEventControl(p.replays.open,ghostRow);
        eventDone=ActionButton(eventCard,"返回大厅",739,403,188,()=>{Close();eventSettings.Select();});
        StyleTicket(eventDone,ink,paper,17);
    }
    RectTransform trackPicker;
    Button[] trackOptions;
    void BuildTrackPicker(){
        trackPicker=Group(screen,"选择赛道");Rect(trackPicker,.5f,.5f,0,0,970,488);
        DaylightUI.Page(trackPicker.gameObject.AddComponent<Image>());
        Heading(trackPicker,"赛道选择",26,20,650,43);Rule(trackPicker,32,91,907);
        var choices=race.tracks??System.Array.Empty<RaceSession.TrackChoice>();
        trackOptions=new Button[choices.Length];
        float width=906f/Mathf.Max(1,choices.Length);
        for(int i=0;i<choices.Length;i++){
            int index=i;var choice=choices[i];var button=Button(trackPicker,choice.title,()=>{
                race.ChooseGarageTrack(index);ShowPage(Page.Event);p.track.Select();
            });
            trackOptions[i]=button;Rect(button,0,1,32+width*i,-122,width-12,233);
            var caption=button.GetComponentInChildren<Text>(true);
            Rect(caption,0,0,17,5,width-50,49);caption.alignment=TextAnchor.MiddleLeft;
            CircuitPhoto(button.transform,"赛道景观",choice.scene=="Ridge"?"RidgePhoto":"MarinaPhoto",8,8,width-28,164);
        }
        ActionButton(trackPicker,"返回赛事设置",717,412,200,()=>{ShowPage(Page.Event);p.track.Select();});
    }
    public void OpenTrackChoice(){
        if(page!=Page.Event || trackOptions.Length==0){race.NextTrack();return;}
        ShowPage(Page.Track);
        for(int i=0;i<trackOptions.Length;i++){
            bool selected=race.tracks[i].scene==race.SelectedTrackScene;
            StyleTicket(trackOptions[i],selected?scarlet:paper,selected?paper:ink,23);
            Caption(trackOptions[i],race.tracks[i].title+(selected?"   ·  当前":""));
            if(selected)trackOptions[i].Select();
        }
    }
    RectTransform EventRow(string title,int y){
        var row=Group(eventCard,title+"行");Rect(row,0,1,26,-y,415,50);
        var titleText=Label(row,title,17,0,0,95,46);titleText.color=new Color32(111,37,27,255);titleText.fontStyle=FontStyle.Bold;
        var line=Group(row,"分隔线");Rect(line,0,1,0,-47,404,1);
        var stroke=line.gameObject.AddComponent<Image>();stroke.raycastTarget=false;stroke.color=new Color32(169,151,122,175);
        return row;
    }
    void MountEventControl(Button button,RectTransform row){
        if(button.transform.parent==row)return;
        button.transform.SetParent(row,false);Rect(button,0,1,0,0,405,46);StyleUtility(button,18);
        var label=button.GetComponentInChildren<Text>(true);label.alignment=TextAnchor.MiddleLeft;
        label.rectTransform.offsetMin=new Vector2(100,0);label.rectTransform.offsetMax=new Vector2(-18,0);
    }
    void LayoutTickets(Button mode,Button rules,bool ghost){
        palette.gameObject.SetActive(false);
        p.carData.gameObject.SetActive(false);p.garageKeys.gameObject.SetActive(false);
        raceMode.text=net.InRoom?"好友竞速":race.RacingGrid?"四车竞速":"计时赛";
        eventPhoto.sprite=passPhoto.sprite=TrackPhoto();
        routeOutline.sprite=DaylightUI.Load(race.SelectedTrackScene=="Ridge"?"RidgeRoute":"MarinaBayRoute");
        MountEventControl(mode,modeRow);MountEventControl(rules,ruleRow);
        Rect(mode,0,1,0,0,405,46);Rect(rules,0,1,0,0,405,46);
        bool grid=race.RacingGrid;
        Caption(p.track,p.location.text+"    ›");
        Caption(mode,grid?"四车竞速    ›":"计时赛    ›");
        Caption(rules,race.PureGrid?"同款车 · 随机配件    ›":"随机对手车辆    ›");
        Caption(p.replays.open,"选择幽灵    ›");noGhost.gameObject.SetActive(!ghost);
        ghostRow.gameObject.SetActive(!grid);ruleRow.gameObject.SetActive(grid);
    }
    void ScaleTickets(Rect area){
        bool narrow=area.width<area.height;
        ScaleRacePass(area,narrow);
        Rect(pickerDock,.5f,0,0,0,994,95);
        Rect(pickerHeading,0,1,area.width*.03f,-area.height*.17f,414,129);
        pickerHeading.localScale=Vector3.one*Mathf.Min(1,area.width/1200);
        Rect(pickerSwatches,1,0,-18,102*Mathf.Min(1,(area.width-24)/994),510,51);
        pickerSwatches.localScale=Vector3.one*Mathf.Min(1,(area.width-24)/540);
        pickerDock.localScale=Vector3.one*Mathf.Min(1,(area.width-24)/994);
    }
    public void OpenPicker(){if(page==Page.Home)SetPicker(true);}
    public void ClosePicker(){if(picking)SetPicker(false);}
    void SetPicker(bool open){
        picking=open;picker.gameObject.SetActive(open);
        p.garageCard.gameObject.SetActive(!open);
        navigation.gameObject.SetActive(!open && page==Page.Home);
        carStrip.gameObject.SetActive(!open);homeVeil.gameObject.SetActive(!open);
        race.InspectGarageCar(open);
        if(open){RefreshPicker();modelTabs[race.GarageCarIndex].Select();}
        else if(p.changeCar.isActiveAndEnabled)p.changeCar.Select();
    }
    void RefreshPicker(){
        if(!picking)return;
        var spec=race.entries[race.GarageCarIndex].spec;
        pickerSpec.text=(spec.frontWheelDrive?"前轮驱动":"后轮驱动")+"   /   "+spec.gears.Length+" 速   /   "+Mathf.RoundToInt(spec.mass)+" kg";
        pickerPaintName.text="车色  ·  "+race.ChoiceLivery(race.Skin).title;
        for(int i=0;i<modelTabs.Length;i++){
            bool selected=i==race.GarageCarIndex;
            StyleTicket(modelTabs[i],selected?scarlet:paper,selected?paper:ink,19);
        }
        Paint(pickerColors);
    }
}
}
