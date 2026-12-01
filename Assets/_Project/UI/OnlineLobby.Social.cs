using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Apex {
public sealed partial class OnlineLobby {
    enum SocialPage { Friends, Messages, Add, Requests, Seat, Invite, Invitations, ConfirmRemove }
    RectTransform socialOverlay,socialCard,rows;
    Button backSocial,addFriend,inviteChoice,aiChoice,previous,next;
    Button friendsTab,messagesTab;
    InputField lookup;
    Text socialTitle,socialFeedback,pageNumber;
    SocialPage socialPage;
    int listPage;
    string selectedFriend="";
    RectTransform contactDetail;
    Text contactName,contactStatus,emptyContact;
    Button addTab,requestTab,detailChat,detailRemove;
    RectTransform removePanel;
    Text removeQuestion;
    Button cancelRemove,confirmRemove;
    string removeTarget="";
    bool removing;

    Button ActionButton(Transform parent,string title,float x,float y,float width,UnityEngine.Events.UnityAction action){
        var button=Button(parent,title,action);
        Rect(button,0,1,x,-y,width,40);
        return button;
    }
    void BuildSocial(){
        socialOverlay=Group(screen,"好友面板背景");
        socialOverlay.anchorMin=Vector2.zero;socialOverlay.anchorMax=Vector2.one;socialOverlay.offsetMin=socialOverlay.offsetMax=Vector2.zero;
        socialCard=Group(socialOverlay,"好友面板");Rect(socialCard,.5f,.5f,0,0,1010,533);
        DaylightUI.Page(socialCard.gameObject.AddComponent<Image>());
        socialTitle=Heading(socialCard,"社交",26,13,610,42);
        Rule(socialCard,29,79,949);Rule(socialCard,29,139,949);
        friendsTab=ActionButton(socialCard,"好友",28,88,142,()=>OpenSocial(SocialPage.Friends));
        messagesTab=ActionButton(socialCard,"消息",174,88,142,()=>OpenSocial(SocialPage.Messages));
        backSocial=ActionButton(socialCard,"返回",835,27,140,BackSocial);
        socialFeedback=Label(socialCard,"",16,350,89,617,38);socialFeedback.color=mint;
        lookup=Input(socialCard,"输入好友账号",98,215,492,false);lookup.characterLimit=24;
        addFriend=ActionButton(socialCard,"添加好友",619,215,230,()=>net.Social("friend_request",lookup.text.Trim()));
        lookup.onValueChanged.AddListener(_=>{addFriend.interactable=!string.IsNullOrWhiteSpace(lookup.text);socialFeedback.text="";});
        addFriend.interactable=false;StyleTicket(addFriend,scarlet,paper,19);
        addTab=ActionButton(socialCard,"添加好友入口",28,153,157,()=>OpenSocial(SocialPage.Add));StyleUtility(addTab,18);Caption(addTab,"＋ 添加好友");
        requestTab=ActionButton(socialCard,"好友申请",191,153,174,()=>OpenSocial(SocialPage.Requests));StyleUtility(requestTab,18);
        contactDetail=Group(socialCard,"联系人详情");Rect(contactDetail,0,1,637,-182,332,260);
        var avatar=Art(contactDetail,"车手头像","DriverAvatar",14,12,88,82);avatar.preserveAspect=true;
        contactName=Label(contactDetail,"",24,119,15,208,53);DaylightUI.Title(contactName,24);
        contactStatus=Label(contactDetail,"",16,119,70,207,31);contactStatus.color=mint;
        Rule(contactDetail,14,119,290);
        detailChat=ActionButton(contactDetail,"私聊",16,150,164,()=>{if(IsFriend(selectedFriend))OpenChat(selectedFriend);});
        StyleTicket(detailChat,scarlet,paper,20);Caption(detailChat,"发消息");
        detailRemove=ActionButton(contactDetail,"删除好友",190,150,119,()=>{if(IsFriend(selectedFriend))AskRemove(selectedFriend);});
        StyleUtility(detailRemove,16);
        emptyContact=Label(socialCard,"",19,43,266,508,65);emptyContact.color=mint;
        rows=Group(socialCard,"好友列表");Rect(rows,0,1,24,-168,672,252);
        previous=ActionButton(socialCard,"上一页",28,464,124,()=>{listPage--;DrawContacts();});
        next=ActionButton(socialCard,"下一页",459,464,124,()=>{listPage++;DrawContacts();});
        pageNumber=Label(socialCard,"",16,162,464,288,40);pageNumber.alignment=TextAnchor.MiddleCenter;
        inviteChoice=ActionButton(socialCard,"邀请好友",24,160,320,()=>OpenSocial(SocialPage.Invite));
        aiChoice=ActionButton(socialCard,"添加 AI",362,160,334,()=>{net.Configure("bots");Open();});
        removePanel=Group(socialCard,"删除确认");Rect(removePanel,0,1,143,-176,722,225);
        DaylightUI.Surface(removePanel.gameObject.AddComponent<Image>(),DaylightUI.Summary);
        removeQuestion=Label(removePanel,"",22,28,9,662,100);
        cancelRemove=ActionButton(removePanel,"取消",152,158,176,()=>OpenSocial(SocialPage.Friends));
        confirmRemove=ActionButton(removePanel,"确认删除",346,158,176,()=>{
            if(removing || removeTarget.Length==0)return;
            removing=true;cancelRemove.interactable=confirmRemove.interactable=false;
            net.Social("friend_remove",removeTarget);
        });

        socialOverlay.gameObject.SetActive(false);
    }
    void OpenSocial(SocialPage destination){
        if(net.Account.Length==0){Open();return;}
        listPage=0;socialPage=destination;ShowPage(Page.Social);
        socialFeedback.text="";socialFeedback.color=mint;DrawSocial();
        switch(destination){
            case SocialPage.ConfirmRemove: cancelRemove.Select();break;
            case SocialPage.Add: lookup.Select();break;
            case SocialPage.Friends: friendsTab.Select();break;
            case SocialPage.Messages: messagesTab.Select();break;
            case SocialPage.Seat: inviteChoice.Select();break;
            default:backSocial.Select();break;
        }
    }
    void AskRemove(string name){
        removeTarget=name;removing=false;
        cancelRemove.interactable=confirmRemove.interactable=true;
        removeQuestion.text="要将「"+name+"」从双方的好友列表中移除吗？";
        OpenSocial(SocialPage.ConfirmRemove);
    }
    bool IsFriend(string name)=>net.Contacts.Any(c=>c.relation=="friend" && c.name==name);
    public void ContactsUpdated(){
        if(page==Page.Social && socialPage==SocialPage.ConfirmRemove && !IsFriend(removeTarget))
            OpenSocial(SocialPage.Friends);
        if(page==Page.Chat && !IsFriend(partner)){
            ResetComposer();OpenSocial(SocialPage.Messages);socialFeedback.text="好友关系已解除";
        }
        Refresh();
    }
    public void ResetSocial(){
        ResetComposer();pendingPartner="";pendingBody="";messages=Array.Empty<ChatLine>();
    }
    void BackSocial(){
        switch(socialPage){
        case SocialPage.Add: case SocialPage.Requests: OpenSocial(SocialPage.Friends);break;
        case SocialPage.Invite: OpenSocial(SocialPage.Seat);break;
        case SocialPage.Invitations: Open();break;
        default: BackToLobby();break;
        }
    }
    void SocialRefresh(){
        if(net.Account.Length==0){ShowPage(Page.Login);return;}
        if(!net.InRoom && (socialPage==SocialPage.Invite || socialPage==SocialPage.Seat)){Open();return;}
        DrawSocial();
    }
    public void RequestFeedback(RaceMessage m){
        bool failed=m.kind=="error";
        var ink=failed?errorInk:mint;
        switch(m.action){
        case "friend_remove":
            if(page==Page.Social && socialPage==SocialPage.ConfirmRemove){
                if(failed){removing=false;cancelRemove.interactable=confirmRemove.interactable=true;}
                else OpenSocial(SocialPage.Friends);
                socialFeedback.color=ink;socialFeedback.text=m.note;
            }
            break;
        case "friend_request":case "friend_accept":case "friend_decline":
            if(page==Page.Social && (socialPage==SocialPage.Friends || socialPage==SocialPage.Add || socialPage==SocialPage.Requests)){
                if(!failed && m.action=="friend_request" && string.Equals(lookup.text.Trim(),m.name,StringComparison.OrdinalIgnoreCase))lookup.text="";
                socialFeedback.color=ink;socialFeedback.text=m.note;
            }
            break;
        case "invite":case "accept_invite":case "decline_invite":
            var dest=m.action=="invite"?SocialPage.Invite:SocialPage.Invitations;
            if(page==Page.Social && socialPage==dest){socialFeedback.color=ink;socialFeedback.text=m.note;}
            break;
        case "message":case "history":
            ChatError(m);break;
        case "records":
            if(page==Page.Records && m.track==FilterTrack.scene && m.car==FilterModel.name && m.revision==FilterTrack.routeRevision)recordRows.text=m.note;
            break;
        case "create":case "join":case "start":case "pick":case "configure":case "fit":case "leave":
            if(page==Page.Rooms){roomFeedback=m.note;UpdateRoomControls();}
            break;
        case null:case "":
            // Older protocol-5 hosts omit action. Never reuse an unscoped notice as room status.
            if(page==Page.Social){socialFeedback.color=ink;socialFeedback.text=m.note;}
            else if(failed && page==Page.Chat)ChatError(m);
            else if(failed && page==Page.Rooms){roomFeedback=m.note;UpdateRoomControls();}
            break;
        }
    }
    void DrawSocial(){
        bool friends=socialPage==SocialPage.Friends,seat=socialPage==SocialPage.Seat;
        bool confirm=socialPage==SocialPage.ConfirmRemove;
        bool conversations=socialPage==SocialPage.Messages;
        friendsTab.gameObject.SetActive(friends || conversations);
        messagesTab.gameObject.SetActive(friends || conversations);
        Caption(friendsTab,WithCount("好友",net.Contacts.Count(c=>c.relation=="incoming")));
        Caption(messagesTab,WithCount("消息",net.Contacts.Sum(c=>c.unread)));
        socialTitle.text=socialPage switch {
            SocialPage.Friends=>"社交",SocialPage.Messages=>"消息",SocialPage.Add=>"添加好友",SocialPage.Requests=>"好友申请",SocialPage.Invitations=>"房间邀请",
            SocialPage.Seat=>"空车位",SocialPage.ConfirmRemove=>"删除好友",_=>"邀请好友"};
        navigation.gameObject.SetActive(!confirm && socialPage!=SocialPage.Seat && socialPage!=SocialPage.Invite);
        removePanel.gameObject.SetActive(confirm);backSocial.gameObject.SetActive(!confirm);
        Rect(rows,0,1,31,friends?-203:-165,559,250);
        addTab.gameObject.SetActive(friends);requestTab.gameObject.SetActive(friends);
        Caption(requestTab,WithCount("好友申请",net.Contacts.Count(c=>c.relation=="incoming")));
        StyleTicket(friendsTab,friends?scarlet:paper,friends?paper:ink,19);
        StyleTicket(messagesTab,conversations?scarlet:paper,conversations?paper:ink,19);
        contactDetail.gameObject.SetActive(false);emptyContact.gameObject.SetActive(false);
        lookup.gameObject.SetActive(socialPage==SocialPage.Add);addFriend.gameObject.SetActive(socialPage==SocialPage.Add);
        inviteChoice.gameObject.SetActive(seat);aiChoice.gameObject.SetActive(seat && net.Owner==net.Account);
        bool showList=!seat && !confirm && socialPage!=SocialPage.Add;
        rows.gameObject.SetActive(showList);
        previous.gameObject.SetActive(showList);next.gameObject.SetActive(showList);pageNumber.gameObject.SetActive(showList);
        if(showList)DrawContacts();
    }
    void DrawContacts(){
        var items=new List<Action<float>>();
        if(socialPage==SocialPage.Invitations){
            foreach(var invite in net.Invites)items.Add(y=>Row(y,invite.name,"邀请你加入房间 "+invite.room,
                "加入",()=>net.Social("accept_invite",room:invite.room),"婉拒",()=>net.Social("decline_invite",room:invite.room)));
        }
        bool directory=socialPage==SocialPage.Friends || socialPage==SocialPage.Messages;
        var contacts=net.Contacts.Where(c=>socialPage switch {
            SocialPage.Invitations=>false,SocialPage.Requests=>c.relation!="friend",_=>c.relation=="friend"
        }).OrderByDescending(c=>c.unread>0).ThenByDescending(c=>c.online).ThenBy(c=>c.name).ToArray();
        if(directory){
            var selection=Array.Find(contacts,c=>c.name==selectedFriend);
            if(selection==null && contacts.Length>0)selection=contacts[0];
            selectedFriend=selection?.name??"";
            contactDetail.gameObject.SetActive(selection!=null);
            if(selection!=null){
                contactName.text=selection.name;contactStatus.text=selection.online?"●  在线":"○  离线";
                detailRemove.gameObject.SetActive(socialPage==SocialPage.Friends);
            }
        }
        foreach(var c in contacts){
            if(directory){items.Add(y=>ContactRow(y,c));continue;}
            if(socialPage==SocialPage.Invite){
                if(c.relation=="friend")items.Add(y=>Row(y,c.name,c.available?"在线":c.online?"已在房间":"离线",
                    "邀请",c.available?(UnityEngine.Events.UnityAction)(()=>net.Social("invite",c.name)):null));
            }else if(c.relation=="incoming")items.Add(y=>Row(y,c.name,"申请加你为好友","同意",()=>net.Social("friend_accept",c.name),
                "拒绝",()=>net.Social("friend_decline",c.name)));
            else if(c.relation=="outgoing")items.Add(y=>Row(y,c.name,"已发送好友申请","等待回应",null));
            else items.Add(y=>Row(y,c.name,(c.online?"在线":"离线")+(c.unread>0?" · "+c.unread+" 条未读":""),
                "私聊",()=>OpenChat(c.name),socialPage==SocialPage.Friends?"删除好友":null,()=>AskRemove(c.name)));
        }
        foreach(Transform child in rows){child.gameObject.SetActive(false);Destroy(child.gameObject);}
        int pages=Mathf.Max(1,(items.Count+3)/4);
        listPage=Mathf.Clamp(listPage,0,pages-1);
        for(int i=listPage*4;i<Mathf.Min(items.Count,(listPage+1)*4);i++)items[i]((i%4)*62);
        if(items.Count==0){emptyContact.gameObject.SetActive(true);emptyContact.text=socialPage switch { SocialPage.Requests=>"没有待处理的申请。", SocialPage.Invite=>"暂无可邀请的好友",SocialPage.Invitations=>"还没有房间邀请。",SocialPage.Messages=>"添加好友后，就能在这里聊天。",_=>"好友列表为空。点击「添加好友」发送申请。"};}
        previous.gameObject.SetActive(pages>1);next.gameObject.SetActive(pages>1);pageNumber.gameObject.SetActive(pages>1);
        previous.interactable=listPage>0;next.interactable=listPage+1<pages;pageNumber.text=(listPage+1)+" / "+pages;
    }
    void ContactRow(float y,FriendContact contact){
        var row=ActionButton(rows,contact.name,0,y,554,()=>{selectedFriend=contact.name;DrawContacts();detailChat.Select();});
        Rect(row,0,1,0,-y,554,56);
        var selected=contact.name==selectedFriend;
        row.image.sprite=null;row.image.type=Image.Type.Simple;
        row.image.color=selected?new Color32(232,204,183,255):new Color32(249,240,229,255);
        var label=row.GetComponentInChildren<Text>();label.alignment=TextAnchor.MiddleLeft;label.fontSize=22;
        label.rectTransform.offsetMin=new Vector2(62,0);label.rectTransform.offsetMax=new Vector2(-188,0);label.color=ink;
        Art(row.transform,"车手","DriverAvatar",9,5,43,44).preserveAspect=true;
        var detail=Label(row.transform,contact.unread>0?contact.unread+" 条未读":contact.online?"●  在线":"○  离线",16,363,6,180,44);
        detail.color=contact.online?new Color32(54,99,59,255):mint;Rule(row.transform,2,55,550);
    }
    void Row(float y,string name,string detail,string primary,UnityEngine.Events.UnityAction act,string secondary=null,UnityEngine.Events.UnityAction alt=null){
        var line=Group(rows,name);Rect(line,0,1,0,-y,909,56);line.gameObject.AddComponent<Image>().color=new Color32(237,222,205,255);
        Label(line,name,18,12,1,386,27);var hint=Label(line,detail,15,12,27,389,25);hint.color=mint;
        var b=ActionButton(line,primary,secondary==null?763:624,8,116,()=>act?.Invoke());b.interactable=act!=null;
        if(secondary!=null)ActionButton(line,secondary,763,8,116,alt);
    }

}
}
