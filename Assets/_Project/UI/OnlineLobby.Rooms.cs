using System;
using UnityEngine;
using UnityEngine.UI;

namespace Apex {
public sealed partial class OnlineLobby {
    RectTransform roomBrowser,confirmLeave;
    Text leavePrompt;
    CanvasGroup roomControls;
    Button keepSeat;
    Button inviteInbox;
    Image roomPoster;
    string roomFeedback="";
    static readonly Color errorInk=new Color32(153,34,27,255);
    public void BeginRoomRequest(){roomFeedback="";if(page==Page.Rooms)UpdateRoomControls();}
    public void RoomUpdated(){roomFeedback="";Refresh();}
    static bool ValidCode(string value){
        if(value.Length!=6)return false;
        foreach(char c in value)if(!Uri.IsHexDigit(c))return false;
        return true;
    }
    void UpdateRoomControls(){
        bool inside=net.InRoom,valid=ValidCode(code.text);
        if(!inside)roomPoster.sprite=TrackPhoto();
        create.interactable=!net.Joining;join.interactable=!net.Joining && valid;
        string feedback=roomFeedback;
        if(!inside && feedback.Length==0 && code.text.Length>0 && !valid)feedback="房间号由 6 位数字或 A–F 字母组成";
        status.text=feedback.Length>0?feedback:inside?net.RoomNotice:net.Joining?"正在进入房间…":"";
        status.color=roomFeedback.Length>0?errorInk:mint;
        Rect(status,0,1,inside?24:463,inside?-68:-271,inside?840:345,32);
    }
    void BuildRoomBrowser(){
        DaylightUI.Page(card.GetComponent<Image>());
        roomControls=card.gameObject.AddComponent<CanvasGroup>();
        title=Heading(card,"比赛房间",21,14,420,32);
        close=Button(card,"返回大厅",Close);Rect(close,1,1,-24,-22,116,38);
        status=Label(card,"",17,24,68,600,32);
        roomBrowser=Group(card,"创建与加入");Stretch(roomBrowser);
        roomPoster=CircuitPhoto(roomBrowser,"当前赛事","RidgePhoto",24,87,410,176);
        var byCode=Label(roomBrowser,"使用房间号加入",25,464,89,333,42);DaylightUI.Title(byCode,25);
        create=ActionButton(roomBrowser,"创建房间",24,278,410,()=>net.Join("",true));StyleTicket(create,scarlet,paper,23);
        code=Input(roomBrowser,"好友的 6 位房间号",463,145,337,false);code.characterLimit=6;
        code.onValueChanged.AddListener(_=>{roomFeedback="";UpdateRoomControls();});
        join=ActionButton(roomBrowser,"加入房间",465,219,334,()=>net.Join(code.text,false));
        code.onSubmit.AddListener(_=>{if(!code.wasCanceled && join.IsInteractable())net.Join(code.text,false);});
        Rule(roomBrowser,24,342,776);
        inviteInbox=ActionButton(roomBrowser,"房间邀请",24,359,777,()=>OpenSocial(SocialPage.Invitations));
        StyleUtility(inviteInbox,19);
    }
    void BuildStartingGrid(){
        roomPanel=Group(card,"发车区");roomPanel.anchorMin=Vector2.zero;roomPanel.anchorMax=Vector2.one;
        roomPanel.offsetMin=roomPanel.offsetMax=Vector2.zero;
        roomTitle=Label(roomPanel,"",22,24,96,530,38);
        trackChoice=Button(roomPanel,"更换赛道",()=>net.Configure("track"));Rect(trackChoice,1,1,-24,-94,140,38);
        for(int i=0;i<4;i++)BuildSeat(i);
        var mySetup=Label(roomPanel,"我的赛车",15,24,345,92,23);mySetup.fontStyle=FontStyle.Bold;mySetup.color=DaylightUI.Red;
        Rule(roomPanel,116,356,841);
        carChoice=Choice("切换车型","car",24,194);
        diffChoice=Choice("差速器","diff",232,358);
        wheelChoice=Choice("轮面","wheel",604,356);
        Label(roomPanel,"车身颜色",16,24,418,90,42).color=mint;
        var sw=Group(roomPanel,"房间色盘");Rect(sw,0,1,116,-421,314,40);roomSwatches=Swatches(sw);
        start=Button(roomPanel,"开始比赛",net.StartRoom);Rect(start,1,0,-204,18,222,44);
        startLabel=start.GetComponentInChildren<Text>();
        startHint=Label(roomPanel,"",16,24,476,523,42);
        leave=Button(roomPanel,"离开房间",()=>{ShowPage(Page.LeaveRoom);leavePrompt.text="离开房间 "+net.Room+"？";keepSeat.Select();});
        Rect(leave,1,0,-24,18,164,44);
        confirmLeave=Group(screen,"离开房间确认");Stretch(confirmLeave);
        confirmLeave.gameObject.AddComponent<Image>().color=new Color(.12f,.1f,.07f,.55f);
        var ticket=Group(confirmLeave,"离房确认票");Rect(ticket,.5f,.5f,0,0,460,197);
        DaylightUI.Surface(ticket.gameObject.AddComponent<Image>(),DaylightUI.Summary);
        leavePrompt=Heading(ticket,"离开房间？",20,18,419,30);
        keepSeat=ActionButton(ticket,"留在房间",28,112,180,Open);StyleTicket(keepSeat,paper,ink,19);
        var exit=ActionButton(ticket,"确认离开",243,112,180,()=>{Open();net.Leave();});StyleTicket(exit,scarlet,paper,19);
    }
    Button Choice(string label,string field,float x,float w){
        var button=Button(roomPanel,label,()=>net.Configure(field));Rect(button,0,1,x,-368,w,40);
        return button;
    }
    static string ModelName(RaceSeat seat)=>seat.car=="Okuibuki"?"GR86":"领克 155";
    void BuildSeat(int i){
        var slot=Group(roomPanel,"车位 "+(i+1));Rect(slot,0,1,24+i*239,-150,223,195);
        DaylightUI.Surface(slot.gameObject.AddComponent<Image>(),DaylightUI.Summary);
        var stripe=Group(slot,"车色");Rect(stripe,0,1,0,0,223,4);seatStripe[i]=stripe.gameObject.AddComponent<Image>();
        seatName[i]=Label(slot,"",16,10,4,203,30);
        seatName[i].fontStyle=FontStyle.Bold;seatName[i].resizeTextForBestFit=true;seatName[i].resizeTextMinSize=13;seatName[i].resizeTextMaxSize=18;
        var picture=Group(slot,"赛车");Rect(picture,0,1,0,-35,223,113);
        picture.gameObject.AddComponent<RawImage>().raycastTarget=false;seatPreview[i]=picture.gameObject.AddComponent<RoomCarPreview>();
        var placeholder=Art(slot,"席位图标","SeatPlus",77,50,69,62);placeholder.preserveAspect=true;
        seatDetail[i]=Label(slot,"",15,10,148,203,46);
        seatAction[i]=Button(slot,"车位操作",()=>{if(i<net.Members.Length+net.Bots)net.Configure("bots",-1);else OpenSocial(SocialPage.Seat);});
        Rect(seatAction[i],.5f,0,0,46,166,35);StyleUtility(seatAction[i],16);
    }
    void ShowRoom(){
        bool owner=net.Owner==net.Account;
        roomTitle.text=(net.Track=="Ridge"?"山脊大奖赛道":"滨海湾夜赛")+"　　 "+net.Members.Length+" 名车手  /  "+net.Bots+" 台 AI";
        trackChoice.gameObject.SetActive(owner);
        for(int i=0;i<4;i++){
            var member=i<net.Members.Length?net.Members[i]:null;
            bool bot=member==null && i<net.Members.Length+net.Bots;
            seatPreview[i].Bind(race,member);
            var placeholder=seatName[i].transform.parent.Find("席位图标").GetComponent<Image>();placeholder.enabled=member==null;
            if(member==null)placeholder.sprite=DaylightUI.Load(bot?"BotHelmet":"SeatPlus");
            seatStripe[i].color=member!=null && member.skin>=0?race.RoomLivery(member.skin,member.car).paint:
                bot?new Color32(69,78,85,255):new Color32(178,157,133,255);
            string badge=member==null?"":member.name==net.Owner?(owner?"房主 · 你":"房主"):member.name==net.Account?"你":"";
            seatName[i].text=member!=null?(badge.Length>0?badge+"　":"")+member.name:bot?"AI 车手":"空车位";
            seatDetail[i].text=member!=null?ModelName(member)+" · "+(member.skin<0?"待选色":race.RoomLivery(member.skin,member.car).title)+"\n"+
                p.catalog.differentials[member.diff].title+" / "+p.catalog.wheels[member.wheel].title:bot?"发车时随机抽车和配件":"";
            seatAction[i].gameObject.SetActive(member==null);seatAction[i].interactable=owner || !bot;
            seatAction[i].GetComponentInChildren<Text>().text=bot?(owner?"− 移除 AI":"随机 AI"):"+ 添加车手";
        }
        var mine=Array.Find(net.Members,m=>m.name==net.Account);
        if(mine!=null){
            carChoice.GetComponentInChildren<Text>().text="车型 · "+ModelName(mine)+"  ›";
            diffChoice.GetComponentInChildren<Text>().text="差速器 · "+p.catalog.differentials[mine.diff].title+"  ›";
            wheelChoice.GetComponentInChildren<Text>().text="轮面 · "+p.catalog.wheels[mine.wheel].title+"  ›";
        }
        start.interactable=net.CanStart;startLabel.text=owner?"开始比赛":"等待房主发车";
        StyleTicket(start,scarlet,paper,23);
        var choosing=Array.FindAll(net.Members,m=>m.skin<0);
        var reviewing=Array.FindAll(net.Members,m=>m.reviewing);
        startHint.text=reviewing.Length>0?"等待返回房间　"+string.Join("、",Array.ConvertAll(reviewing,m=>m.name)):choosing.Length>0?"待选车色　"+string.Join("、",Array.ConvertAll(choosing,m=>m.name)):
            net.Members.Length+net.Bots<2?"点击空车位邀请好友或添加 AI。":owner?"阵容就绪，可以发车。":"由 "+net.Owner+" 发车。";
    }
}
}
