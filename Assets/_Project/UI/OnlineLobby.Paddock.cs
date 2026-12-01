using UnityEngine;
using UnityEngine.UI;

namespace Apex {
public sealed partial class OnlineLobby {
    RectTransform carStrip, homeVeil, setupPage, libraryCard, drivingGroup, mediaGroup;
    Text homeHeading, raceMode, loadHeading, loadSummary, pickerSpec;
    Image routeOutline, passPhoto, eventPhoto, loadPhoto, libraryPhoto, installedThumbnail, candidateThumbnail;
    Button drivingTab, mediaTab;
    Image Art(Transform parent,string name,string asset,float x,float y,float w,float h) {
        var image=DaylightUI.Picture(parent,name,asset);
        Rect(image,0,1,x,-y,w,h);return image;
    }
    Image FillPhoto(RectTransform viewport,string asset) {
        viewport.gameObject.AddComponent<RectMask2D>();
        var photo=DaylightUI.Picture(viewport,"实景画面",asset);
        var fitter=photo.gameObject.AddComponent<AspectRatioFitter>();
        fitter.aspectMode=AspectRatioFitter.AspectMode.EnvelopeParent;
        fitter.aspectRatio=16f/9;
        return photo;
    }
    Image CircuitPhoto(Transform parent,string name,string asset,float x,float y,float w,float h) {
        var viewport=Group(parent,name);Rect(viewport,0,1,x,-y,w,h);
        return FillPhoto(viewport,asset);
    }
    static void AddArrival(RectTransform section) {
        if(section && !section.TryGetComponent<PaddockPaperArrival>(out _))section.gameObject.AddComponent<PaddockPaperArrival>();
    }
    static void FramePaper(RectTransform sheet) {
        var shadow=sheet.GetComponent<Shadow>();
        if(!shadow)shadow=sheet.gameObject.AddComponent<Shadow>();
        shadow.effectColor=new Color(.054f,.045f,.042f,.35f);shadow.effectDistance=new Vector2(2,-5);
        AddArrival(sheet);
    }
    void Rule(Transform parent,float x,float y,float width) {
        var line=Group(parent,"分隔线");Rect(line,0,1,x,-y,width,1);
        var graphic=line.gameObject.AddComponent<Image>();graphic.color=new Color32(142,116,94,170);graphic.raycastTarget=false;
    }
    Text Heading(Transform parent,string title,float x,float y,float w,int size) {
        var slash=Label(parent,"/",size+7,x,y-4,40,size+18);DaylightUI.Title(slash,size+7);slash.color=scarlet;slash.horizontalOverflow=HorizontalWrapMode.Overflow;
        var label=Label(parent,title,size,x+34,y,w-34,size+16);DaylightUI.Title(label,size);return label;
    }
    static void FitPaper(RectTransform panel,Rect area) {
        if(!panel)return;
        float scale=Mathf.Min((area.width-Mathf.Min(56,area.width*.055f))/panel.sizeDelta.x,area.height*.79f/panel.sizeDelta.y);
        panel.localScale=Vector3.one*Mathf.Max(.12f,scale);panel.anchoredPosition=new Vector2(0,-area.height*.036f);
    }
    Sprite TrackPhoto()=>DaylightUI.Load(race.SelectedTrackScene=="Ridge"?"RidgePhoto":"MarinaPhoto");
    void BuildRacePass(RectTransform parent) {
        homeVeil=Art(parent,"展厅斜切纸幕","LeftVellum",0,0,600,900).rectTransform;homeVeil.SetAsFirstSibling();
        var dock=p.garageCard;dock.GetComponent<Image>().color=Color.clear;dock.GetComponent<Image>().raycastTarget=false;
        homeHeading=Heading(dock,"在线大厅",17,0,490,54);
        var pass=Group(dock,"赛事通行证");Rect(pass,0,1,0,-88,510,315);
        var face=pass.gameObject.AddComponent<Image>();DaylightUI.Surface(face,DaylightUI.Summary);face.raycastTarget=false;
        var shadow=pass.gameObject.AddComponent<Shadow>();shadow.effectDistance=new Vector2(1,-4);shadow.effectColor=new Color(0,0,0,.19f);
        passPhoto=CircuitPhoto(pass,"赛道实景","RidgePhoto",19,17,158,96);
        p.location.transform.SetParent(pass,false);Rect(p.location,0,1,191,-18,290,92);DaylightUI.Title(p.location,34);
        p.location.resizeTextForBestFit=true;p.location.resizeTextMinSize=24;p.location.resizeTextMaxSize=34;
        Rule(pass,23,119,461);
        routeOutline=Art(pass,"赛道走向","RidgeRoute",323,129,154,64);routeOutline.preserveAspect=true;
        raceMode=Label(pass,"",27,33,135,290,51);DaylightUI.Title(raceMode,27);
        p.launch.transform.SetParent(pass,false);Rect(p.launch,0,1,17,-206,311,83);StyleTicket(p.launch,scarlet,paper,34);
        p.launchLabel.fontStyle=FontStyle.BoldAndItalic;
        eventSettings=ActionButton(pass,"赛事设置",338,185,151,()=>{
            if(net.InRoom){Open();return;}ShowPage(Page.Event);p.track.Select();
        });
        Rect(eventSettings,0,1,340,-209,147,77);StyleUtility(eventSettings,22);Caption(eventSettings,"赛事设置  ›");
        carStrip=Group(parent,"展车铭牌");DaylightUI.Surface(carStrip.gameObject.AddComponent<Image>(),DaylightUI.Light);
        var plate=Art(carStrip,"车型墨签","InkTab",0,0,342,61);plate.type=Image.Type.Sliced;plate.pixelsPerUnitMultiplier=2;
        p.carName.transform.SetParent(plate.transform,false);Stretch(p.carName.rectTransform);
        p.carName.rectTransform.offsetMin=new Vector2(34,0);DaylightUI.Title(p.carName,25);p.carName.color=paper;
        p.carName.resizeTextForBestFit=true;p.carName.resizeTextMinSize=16;p.carName.resizeTextMaxSize=25;
        int i=0;
        foreach(var b in new[]{p.changeCar,p.openWorkshop}){
            b.transform.SetParent(carStrip,false);Rect(b,0,1,365+i*113,0,101,61);
            StyleUtility(b,24);Caption(b,i==0?"选车":"调校");
            Label(carStrip,"/",27,348+i*113,6,24,48).color=scarlet;i++;
        }
    }
    void ScaleRacePass(Rect area,bool narrow) {
        float unit=Mathf.Min(area.width/1600,area.height/900);
        float scale=narrow?Mathf.Min((area.width-24)/520,area.height*.42f/404):Mathf.Min(area.width*.35f/510,area.height*.52f/404);
        Rect(p.garageCard,0,narrow?0:.5f,narrow?14:area.width*.018f,narrow?105:-area.height*.005f,510,404);
        p.garageCard.localScale=Vector3.one*scale;
        Rect(homeVeil,0,1,0,0,area.width*(narrow?.92f:.40f),area.height);
        Rect(carStrip,1,0,-area.width*.027f,area.height*.065f,595,61);
        carStrip.localScale=Vector3.one*Mathf.Min(unit*1.26f,(area.width-24)/595);
        Rect(brand,0,1,area.width*.035f,-area.height*.023f,343,100);brand.localScale=Vector3.one*unit;
    }
    void BuildWorkshopPages(){
        var w=p.workshopCard;
        foreach(Transform child in w)if(child.GetComponent<Image>() && child.childCount==0)child.gameObject.SetActive(false);
        w.GetComponent<Image>().color=Color.clear;
        var veil=Art(w,"展厅纸幕","LeftVellum",-55,-145,705,1250);veil.transform.SetAsFirstSibling();
        Art(w,"赛事字标","Wordmark",13,-105,290,75).preserveAspect=true;
        var title=w.Find("标题").GetComponent<Text>();title.text="/  调校";DaylightUI.Title(title,49);Rect(title,0,1,12,0,425,70);
        Rect(p.partCar,0,1,18,-73,416,35);p.partCar.color=mint;p.partCar.fontStyle=FontStyle.Bold;p.partCar.fontSize=19;Rule(w,18,110,409);
        Rect(p.chooseAxle,0,1,15,-123,200,47);Rect(p.chooseWheels,0,1,214,-123,155,47);
        var fitted=Art(w,"已装车卡","PassFace",8,189,434,88);DaylightUI.Surface(fitted,DaylightUI.Summary);
        var preview=Art(w,"当前浏览卡","PassFace",8,293,434,151);DaylightUI.Surface(preview,DaylightUI.Summary);
        installedThumbnail=Art(fitted.transform,"已装车缩略图","Axle-original",12,6,111,77);installedThumbnail.preserveAspect=true;
        candidateThumbnail=Art(preview.transform,"浏览缩略图","Axle-original",12,8,110,81);candidateThumbnail.preserveAspect=true;
        WorkshopBadge(fitted,"已装车");WorkshopBadge(preview,"浏览中");
        var edge=preview.gameObject.AddComponent<Outline>();edge.effectDistance=new Vector2(1,-1);
        edge.effectColor=new Color32(164,53,34,220);
        p.fittedName.transform.SetParent(fitted.transform,false);Rect(p.fittedName,0,1,123,-34,289,44);DaylightUI.Title(p.fittedName,26);
        foreach(var item in new[]{p.partName,p.partInfo,p.partNumbers})item.transform.SetParent(preview.transform,false);
        Rect(p.partName,0,1,123,-32,268,46);DaylightUI.Title(p.partName,27);
        Rect(p.partInfo,0,1,20,-85,388,61);p.partInfo.color=ink;p.partInfo.fontSize=17;p.partInfo.verticalOverflow=VerticalWrapMode.Overflow;
        Rect(p.partNumbers,0,1,312,-13,94,35);p.partNumbers.color=DaylightUI.Red;
        Rect(p.previousPart,0,1,35,-451,151,40);Rect(p.nextPart,0,1,225,-451,151,40);
        StyleUtility(p.previousPart,18);StyleUtility(p.nextPart,18);
        Caption(p.previousPart,"‹  上一件");Caption(p.nextPart,"下一件  ›");
        var paintLabel=Label(w,"车身颜色",17,21,501,96,46);paintLabel.color=mint;paintLabel.fontStyle=FontStyle.Bold;
        Rect(workPalette,0,1,117,-507,316,38);
        Rect(p.installPart,0,1,7,-559,250,59);Rect(p.closeWorkshop,0,1,270,-559,158,59);
        StyleTicket(p.installPart,scarlet,paper,25);StyleUtility(p.closeWorkshop,21);
        BuildDrivingPage();BuildLibraryPage();BuildLoadPage();
    }
    void WorkshopBadge(Image card,string text){
        var tab=Art(card.transform,text+"标签","VermilionTab",122,7,95,29);
        var caption=Label(tab.transform,text,16,0,0,95,29);caption.color=DaylightUI.Paper;
        caption.fontStyle=FontStyle.Bold;caption.alignment=TextAnchor.MiddleCenter;
        caption.verticalOverflow=VerticalWrapMode.Overflow;
    }
    public void WorkshopSlot(bool axle,CarSpec car,WorkshopCatalog.Part part,WorkshopCatalog.Part fitted){
        string Icon(WorkshopCatalog.Part item)=>axle?"Axle-"+item.id:item.id=="original"?(car.frontWheelDrive?"Wheel-Lynk":"Wheel-GR86"):"Wheel-"+item.id;
        installedThumbnail.sprite=DaylightUI.Load(Icon(fitted));candidateThumbnail.sprite=DaylightUI.Load(Icon(part));
        p.fittedName.text=fitted.title;
        StyleTicket(p.chooseAxle,axle?scarlet:paper,axle?paper:ink,19);
        StyleTicket(p.chooseWheels,axle?paper:scarlet,axle?ink:paper,19);
    }
    void BuildDrivingPage(){
        setupPage=(RectTransform)p.backFromSettings.transform.parent;Rect(setupPage,.5f,.5f,0,0,940,498);
        DaylightUI.Page(setupPage.GetComponent<Image>());var title=setupPage.Find("标题").GetComponent<Text>();
        title.text="/  驾驶设置";DaylightUI.Title(title,43);Rect(title,0,1,30,-15,690,69);Rule(setupPage,28,94,880);
        drivingGroup=Group(setupPage,"驾驶选项");mediaGroup=Group(setupPage,"显示声音选项");
        Rect(drivingGroup,0,1,252,-119,651,310);Rect(mediaGroup,0,1,252,-119,651,310);
        var coach=setupPage.Find("副驾路书").GetComponent<Button>();
        ArrangeOptions(drivingGroup,new[]{p.toggleAdvanced,p.toggleRecovery,p.toggleGR86Gears,coach});
        var weather=Button(mediaGroup,"滨海湾天气",CycleMarinaWeather);
        marinaWeatherButton=weather;
        ArrangeOptions(mediaGroup,new[]{p.toggleMapView,p.blurToggle,p.cycleVolume,weather});
        RefreshMarinaWeather();
        drivingTab=ActionButton(setupPage,"驾驶",25,122,182,()=>SettingsTab(SettingsSection.Drive));
        bindingTab=ActionButton(setupPage,"操作键位",25,176,182,()=>SettingsTab(SettingsSection.Keys));
        cameraTab=ActionButton(setupPage,"追车镜头",25,230,182,()=>SettingsTab(SettingsSection.Camera));
        mediaTab=ActionButton(setupPage,"显示与声音",25,284,182,()=>SettingsTab(SettingsSection.Media));
        BuildDrivingPreferences();
        Rect(p.advancedKeys,0,1,265,-373,634,65);p.advancedKeys.color=mint;p.advancedKeys.fontSize=16;
        Rect(p.backFromSettings,0,1,25,-431,154,43);StyleTicket(p.backFromSettings,paper,ink,19);
        p.openSettings.onClick.AddListener(()=>SettingsTab(SettingsSection.Drive));
        p.backFromSettings.onClick.AddListener(SaveCamera);
        SettingsTab(SettingsSection.Drive);
    }
    void ArrangeOptions(RectTransform parent,Button[] controls){
        for(int i=0;i<controls.Length;i++){
            var b=controls[i];b.transform.SetParent(parent,false);Rect(b,0,1,0,-i*62,641,55);StyleUtility(b,22);
            b.GetComponentInChildren<Text>(true).alignment=TextAnchor.MiddleLeft;Rule(parent,2,(i+1)*62-4,635);
        }
    }
    void SettingsTab(SettingsSection section){
        drivingGroup.gameObject.SetActive(section==SettingsSection.Drive);mediaGroup.gameObject.SetActive(section==SettingsSection.Media);
        bindingGroup.gameObject.SetActive(section==SettingsSection.Keys);cameraGroup.gameObject.SetActive(section==SettingsSection.Camera);
        p.advancedKeys.gameObject.SetActive(section==SettingsSection.Drive);
        void Tab(Button control,SettingsSection value)=>StyleTicket(control,section==value?scarlet:paper,section==value?paper:ink,20);
        Tab(drivingTab,SettingsSection.Drive);Tab(bindingTab,SettingsSection.Keys);Tab(cameraTab,SettingsSection.Camera);Tab(mediaTab,SettingsSection.Media);
        if(section==SettingsSection.Camera)RefreshCamera();
        else SaveCamera();
    }
    void BuildLibraryPage(){
        var m=p.replays;libraryCard=(RectTransform)m.heading.transform.parent;
        DaylightUI.Page(libraryCard.GetComponent<Image>());libraryCard.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,895);
        DaylightUI.Title(m.heading,32);m.hint.color=mint;
        var view=m.rows.parent.GetComponent<Image>();view.color=new Color32(234,217,200,255);
        StyleTicket(m.rowTemplate,paper,ink,17);StyleTicket(m.primary,scarlet,paper,18);StyleUtility(m.back,18);
        StyleTicket(m.opponent,paper,ink,16);DaylightUI.PaperField(m.nameField);
        libraryPhoto=CircuitPhoto(libraryCard,"赛道照片","RidgePhoto",475,62,383,186);
    }
    void BuildLoadPage(){
        var root=(RectTransform)p.loading.transform;foreach(Transform child in root)child.gameObject.SetActive(false);
        var surround=Group(root,"赛道全景");Stretch(surround);loadPhoto=FillPhoto(surround,"RidgePhoto");
        var pass=Group(root,"载入通行证");Rect(pass,0,0,30,27,726,148);
        DaylightUI.Surface(pass.gameObject.AddComponent<Image>(),DaylightUI.Dark);
        loadHeading=Label(pass,"",18,34,14,650,38);loadHeading.color=new Color32(242,191,119,255);
        loadSummary=Label(pass,"",29,33,52,656,74);DaylightUI.Title(loadSummary,29);loadSummary.color=paper;
        loadSummary.resizeTextForBestFit=true;loadSummary.resizeTextMinSize=20;loadSummary.resizeTextMaxSize=29;
    }
    public void LoadingSheet(bool toRace){
        if(!loadPhoto)return;
        loadPhoto.sprite=TrackPhoto();
        loadHeading.text=toRace?(net.ActiveRace?"联机发车载入":"单机发车载入"):"返回展厅";
        loadSummary.text=toRace?p.location.text+"    /    "+p.carName.text:"正在载入车队大厅";
    }
    void ScaleWorkshopPages(Rect area){
        if(!setupPage)return;
        float scale=Mathf.Min(area.width*.38f/445,area.height*.81f/633);
        Rect(p.workshopCard,0,.5f,area.width*.023f,-area.height*.062f,445,628);
        p.workshopCard.localScale=Vector3.one*Mathf.Max(.18f,scale);
        if(confirmLeave)confirmLeave.GetChild(0).localScale=Vector3.one*Mathf.Min(1,(area.width-24)/460,(area.height-16)/197);
        FitPaper(setupPage,area);FitPaper(libraryCard,area);
        var loadPass=(RectTransform)loadHeading.transform.parent;
        loadPass.anchoredPosition=new Vector2(area.width*.035f,area.height*.055f);
        loadPass.localScale=Vector3.one*Mathf.Min(area.width*.90f/726,area.height*.26f/148,1.4f);
        if(libraryPhoto)libraryPhoto.sprite=TrackPhoto();
    }
}
}
