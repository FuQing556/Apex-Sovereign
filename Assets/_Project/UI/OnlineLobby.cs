using System;
using UnityEngine;
using UnityEngine.UI;

namespace Apex {
public sealed partial class OnlineLobby:MonoBehaviour {
    RaceSession race;SessionPanel p;OnlineRace net;
    RectTransform screen,card,palette,workPalette;
    CanvasGroup garageControls;
    enum Page { Home,Login,Rooms,Social,Chat,Records,Account,Event,Track,LeaveRoom }
    Page page;
    public bool IsOpen=>page!=Page.Home;
    Button close,create,join,start,leave,trackChoice,carChoice,diffChoice,wheelChoice;
    RectTransform roomPanel;
    readonly Button[] seatAction=new Button[4];
    readonly Text[] seatName=new Text[4],seatDetail=new Text[4];
    readonly Image[] seatStripe=new Image[4];
    readonly RoomCarPreview[] seatPreview=new RoomCarPreview[4];
    InputField code;
    Text title,status,roomTitle,startHint,startLabel;
    Button[] garageSwatches,roomSwatches,shopSwatches;
    readonly Color dark=new Color32(247,237,223,255),mint=new Color32(75,58,47,255);
    static readonly Vector2 TL=new Vector2(0,1);
    public void Build(RaceSession session,OnlineRace network){
        race=session;p=race.panel;net=network;p.hall=this;
        var parent=(RectTransform)p.garage.transform;
        if(!p.garageCard.TryGetComponent(out garageControls))garageControls=p.garageCard.gameObject.AddComponent<CanvasGroup>();
        BuildNavigation(parent);
        palette=Group(p.garageCard,"车库色盘");garageSwatches=Swatches(palette);
        workPalette=Group(p.workshopCard,"仓库色盘");shopSwatches=Swatches(workPalette);
        Rect(workPalette,0,1,20,-398,314,38);
        var wr=p.workshopCard;wr.sizeDelta=new Vector2(wr.sizeDelta.x,512);
        screen=Group(parent,"联机大厅");screen.anchorMin=Vector2.zero;screen.anchorMax=Vector2.one;screen.offsetMin=screen.offsetMax=Vector2.zero;
        screen.gameObject.AddComponent<Image>().color=new Color(.047f,.061f,.081f,.55f);
        card=Group(screen,"联机面板");Rect(card,.5f,.5f,0,0,560,512);card.gameObject.AddComponent<Image>().color=dark;
        BuildRoomBrowser();
        BuildStartingGrid();
        BuildSocial();BuildChat();BuildRecords();BuildAccount();
        BuildDayTickets(parent);BuildWorkshopPages();
        foreach(var sheet in new[]{card,socialCard,chatCard,recordCard,accountCard,eventCard,trackPicker,setupPage,libraryCard})
            FramePaper(sheet);
        foreach(var section in new[]{p.garageCard,pickerDock,p.workshopCard,p.signIn.sheet})
            AddArrival(section);
        p.signIn.Bind(net,Close);ShowPage(Page.Login);Refresh();
    }
    void ShowPage(Page destination){
        if(picking && destination!=Page.Home)SetPicker(false);
        if(page!=destination){roomFeedback="";code.SetTextWithoutNotify("");}
        page=destination;
        bool sheet=page!=Page.Home && page!=Page.Login;
        p.garageCard.gameObject.SetActive(page==Page.Home && !picking);
        if(brand)brand.gameObject.SetActive(page!=Page.Login);
        homeVeil.gameObject.SetActive(page==Page.Home && !picking);
        carStrip.gameObject.SetActive(page==Page.Home && !picking);
        garageControls.interactable=garageControls.blocksRaycasts=page==Page.Home;
        navigation.gameObject.SetActive(!picking && page!=Page.Login && page!=Page.Account && page!=Page.LeaveRoom);
        homeSocial.GetComponent<TicketMotion>().Current(page==Page.Social || page==Page.Chat);
        homeRooms.GetComponent<TicketMotion>().Current(page==Page.Rooms);
        homeRecords.GetComponent<TicketMotion>().Current(page==Page.Records);
        screen.gameObject.SetActive(sheet);
        card.gameObject.SetActive(page==Page.Rooms || page==Page.LeaveRoom);
        confirmLeave.gameObject.SetActive(page==Page.LeaveRoom);
        roomControls.interactable=roomControls.blocksRaycasts=page==Page.Rooms;
        socialOverlay.gameObject.SetActive(page==Page.Social);
        chatCard.gameObject.SetActive(page==Page.Chat);
        recordOverlay.gameObject.SetActive(page==Page.Records);
        accountCard.gameObject.SetActive(page==Page.Account);
        eventCard.gameObject.SetActive(page==Page.Event);
        trackPicker.gameObject.SetActive(page==Page.Track);
        if(page==Page.Login){
            p.signIn.gameObject.SetActive(true);p.signIn.transform.SetAsLastSibling();
        }else p.signIn.Dismiss();
        if(sheet){screen.SetAsLastSibling();brand.SetAsLastSibling();navigation.SetAsLastSibling();}
        Scale();
    }
    public void Open(){
        if(net.Account.Length==0){ShowPage(Page.Login);Refresh();p.signIn.login.Select();return;}
        ShowPage(Page.Rooms);Refresh();
        if(!net.InRoom)create.Select();else if(start.IsInteractable())start.Select();else carChoice.Select();
    }
    public void Close(){
        var previous=page;
        ResetComposer();
        ShowPage(Page.Home);Refresh();
        if(!p.garage.activeInHierarchy)return;
        var focus=previous switch {Page.Account=>accountAction,Page.Rooms=>homeRooms,Page.Records=>homeRecords,
            Page.Social or Page.Chat=>homeSocial,Page.Event or Page.Track=>eventSettings,_=>p.launch};
        if(focus && focus.isActiveAndEnabled)focus.Select();else p.launch.Select();
    }
    void BackToLobby(){
        if(net.InRoom)Open();else Close();
    }
    public void Authenticated(){
        p.signIn.SignedIn(net.Account);
        if(page==Page.Login)Close();
    }
    public void AccountLost(){
        ResetComposer();recordData=null;
        if(page!=Page.Home || net.Account.Length>0)ShowPage(Page.Login);
        Refresh();
    }
    RectTransform Group(Transform parent,string name){
        var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);return r;
    }
    static void Rect(Component obj,float ax,float ay,float x,float y,float w,float h){
        var r=(RectTransform)obj.transform;r.anchorMin=r.anchorMax=r.pivot=new Vector2(ax,ay);
        r.anchoredPosition=new Vector2(x,y);r.sizeDelta=new Vector2(w,h);
    }
    Text Label(Transform parent,string value,int size,float x,float y,float w,float h){
        var r=Group(parent,value);Rect(r,0,1,x,-y,w,h);
        var label=r.gameObject.AddComponent<Text>();label.font=p.garageKeys.font;label.fontSize=size;
        label.alignment=TextAnchor.MiddleLeft;label.color=DaylightUI.Ink;label.text=value;label.raycastTarget=false;
        label.supportRichText=false;return label;
    }
    Button Button(Transform parent,string name,UnityEngine.Events.UnityAction action){
        var b=Instantiate(p.track,parent);b.name=name;b.interactable=true;b.onClick=new Button.ButtonClickedEvent();b.onClick.AddListener(action);
        b.transform.localRotation=Quaternion.identity;
        var face=b.GetComponent<Image>();face.sprite=null;face.color=Color.white;
        face.type=Image.Type.Simple;b.targetGraphic=face;
        b.colors=ColorBlock.defaultColorBlock;
        var label=b.GetComponentInChildren<Text>();label.text=name;label.fontSize=17;label.color=Color.white;
        label.CrossFadeColor(Color.white,0,true,true);
        label.rectTransform.offsetMin=label.rectTransform.offsetMax=Vector2.zero;
        label.alignment=TextAnchor.MiddleCenter;StyleTicket(b,paper,ink,17);return b;
    }
    InputField Input(Transform parent,string hint,float x,float y,float width,bool secret){
        var field=Instantiate(p.replays.nameField,parent);field.name=hint;field.gameObject.SetActive(true);
        field.text="";field.contentType=secret?InputField.ContentType.Password:InputField.ContentType.Standard;
        field.characterLimit=128;field.onValueChanged=new InputField.OnChangeEvent();field.onEndEdit.RemoveAllListeners();
        Rect(field,0,1,x,-y,width,40);
        var placeholder=field.placeholder as Text;
        if(!placeholder){placeholder=Instantiate(field.textComponent,field.textComponent.transform.parent);field.placeholder=placeholder;}
        placeholder.text=hint;placeholder.color=new Color(.7f,.76f,.78f);placeholder.raycastTarget=false;
        LobbyInputStyle.Apply(field);DaylightUI.PaperField(field);return field;
    }
    Button[] Swatches(RectTransform parent){
        var buttons=new Button[4];
        for(int i=0;i<buttons.Length;i++){
            int index=i;var b=buttons[i]=Button(parent,"车色 "+(i+1),()=>race.SelectLivery(index));
            Rect(b,0,1,i*77,0,70,36);
            var rim=b.gameObject.AddComponent<Outline>();
            rim.effectColor=new Color32(60,47,44,205);rim.effectDistance=new Vector2(1.35f,-1.35f);
        }return buttons;
    }
    void Paint(Button[] buttons){
        var self=Array.Find(net.Members,s=>s.name==net.Account);
        for(int i=0;i<buttons.Length;i++){
            var who=Array.Find(net.Members,s=>s.skin==i);
            var color=(who==null?race.ChoiceLivery(i):race.RoomLivery(i,who.car)).paint;var b=buttons[i];
            bool mine=self!=null?self.skin==i:race.Skin==i;
            b.interactable=who==null || who==self;
            b.targetGraphic.color=color;
            var text=b.GetComponentInChildren<Text>(true);
            text.color=color.grayscale>.57f?Color.black:Color.white;
            TicketMotion.Attach(b,text.color);
            text.text=mine?"已选":who!=null?"占用":i==0?"原厂":"";
        }
    }
    public void Refresh(){
        if(!navigation)return;
        RefreshNavigation();
        if(homeHeading)homeHeading.text=net.Account.Length>0?"在线大厅":"单机大厅";
        if(page==Page.Login)p.signIn.Feedback(net.Status,net.Connected,race.State==RaceSession.Phase.Lobby);
        if(page==Page.Social)SocialRefresh();
        p.changeCar.interactable=p.openWorkshop.interactable=true;p.track.interactable=!net.InRoom || net.Owner==net.Account;
        p.openSettings.interactable=!net.InRoom;
        if(race.State==RaceSession.Phase.Lobby)p.launchLabel.text=net.InRoom?(net.CanStart?"开始好友赛":"返回联机房间"):race.RacingGrid?"开始四车竞速":"开始计时赛";
        Paint(garageSwatches);Paint(shopSwatches);Paint(roomSwatches);
        RefreshPicker();
        if(page==Page.LeaveRoom && !net.InRoom){Close();return;}
        if(page!=Page.Rooms)return;
        bool room=net.InRoom;
        title.text=room?"房间 "+net.Room:"比赛房间";
        UpdateRoomControls();
        Rect(card,.5f,.5f,0,0,room?984:836,room?538:433);
        roomBrowser.gameObject.SetActive(!room);roomPanel.gameObject.SetActive(room);
        inviteInbox.GetComponentInChildren<Text>(true).text=net.Invites.Length>0?"房间邀请　("+net.Invites.Length+")":"房间邀请";
        Scale();
        if(room)ShowRoom();
    }
    public void Layout(Button mode,Button rules,Button oldLivery,bool ghost,bool grid){
        var dock=p.garageCard;
        foreach(Transform t in dock){
            if(t.name=="车辆标签" || t.name=="场地标签" || t.name=="分隔线")t.gameObject.SetActive(false);
            if(t.GetComponent<Image>() && t.childCount==0 && !t.GetComponent<Button>())t.gameObject.SetActive(false);
        }
        oldLivery.gameObject.SetActive(false);
        LayoutTickets(mode,rules,ghost);
        if(net.InRoom)p.launchLabel.text="返回联机房间";
        Scale();Refresh();
    }
    public void Scale(){
        if(!p || !pickerDock || !accountCard)return;
        var area=((RectTransform)p.transform).rect;
        if(area.width<=16 || area.height<=16)return;
        ScaleNavigation(area.width);
        ScaleTickets(area);ScaleWorkshopPages(area);
        accountCard.localScale=Vector3.one*Mathf.Min(1,(area.width-20)/408,(area.height-20)/202);
        FitPaper(recordCard,area);
        FitPaper(chatCard,area);
        FitPaper(socialCard,area);FitPaper(card,area);FitPaper(eventCard,area);FitPaper(trackPicker,area);
    }
}
}
