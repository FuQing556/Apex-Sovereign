using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Apex {
public sealed partial class OnlineLobby {
    enum SocialPage { Friends, Messages, Seat, Invite, Invitations, ConfirmRemove }
    RectTransform socialOverlay,socialCard,rows;
    Button backSocial,addFriend,inviteChoice,aiChoice,previous,next;
    InputField lookup;
    Text socialTitle,socialFeedback,pageNumber;
    SocialPage socialPage;
    int listPage;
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
        socialCard=Group(socialOverlay,"好友面板");Rect(socialCard,.5f,.5f,0,0,720,512);
        socialCard.gameObject.AddComponent<Image>().color=dark;
        socialTitle=Label(socialCard,"好友",28,24,16,524,42);
        backSocial=ActionButton(socialCard,"返回",582,18,114,BackSocial);
        socialFeedback=Label(socialCard,"",16,24,64,672,32);socialFeedback.color=mint;
        lookup=Input(socialCard,"输入好友账号",24,110,488,false);lookup.characterLimit=24;
        addFriend=ActionButton(socialCard,"添加好友",528,110,168,()=>net.Social("friend_request",lookup.text.Trim()));
        lookup.onValueChanged.AddListener(_=>{addFriend.interactable=!string.IsNullOrWhiteSpace(lookup.text);socialFeedback.text="";});
        addFriend.interactable=false;
        rows=Group(socialCard,"好友列表");Rect(rows,0,1,24,-168,672,252);
        previous=ActionButton(socialCard,"上一页",24,448,124,()=>{listPage--;DrawContacts();});
        next=ActionButton(socialCard,"下一页",572,448,124,()=>{listPage++;DrawContacts();});
        pageNumber=Label(socialCard,"",16,198,448,324,40);pageNumber.alignment=TextAnchor.MiddleCenter;
        inviteChoice=ActionButton(socialCard,"邀请好友",24,160,320,()=>OpenSocial(SocialPage.Invite));
        aiChoice=ActionButton(socialCard,"添加 AI",362,160,334,()=>{net.Configure("bots");Open();});
        removePanel=Group(socialCard,"删除确认");Rect(removePanel,0,1,24,-136,672,230);
        removeQuestion=Label(removePanel,"",22,0,4,672,104);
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
        if(destination==SocialPage.ConfirmRemove)cancelRemove.Select();else backSocial.Select();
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
            if(page==Page.Social && socialPage==SocialPage.Friends){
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
        socialTitle.text=socialPage switch {
            SocialPage.Friends=>"好友",SocialPage.Messages=>"聊天",SocialPage.Invitations=>"房间邀请",
            SocialPage.Seat=>"空车位",SocialPage.ConfirmRemove=>"删除好友",_=>"邀请好友"};
        removePanel.gameObject.SetActive(confirm);backSocial.gameObject.SetActive(!confirm);
        Rect(rows,0,1,24,friends?-168:-112,672,252);
        lookup.gameObject.SetActive(friends);addFriend.gameObject.SetActive(friends);
        inviteChoice.gameObject.SetActive(seat);aiChoice.gameObject.SetActive(seat && net.Owner==net.Account);
        bool showList=!seat && !confirm;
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
        foreach(var c in net.Contacts.Where(x=>socialPage!=SocialPage.Invitations && (socialPage!=SocialPage.Messages || x.relation=="friend")).OrderByDescending(x=>socialPage==SocialPage.Messages && x.unread>0).ThenBy(x=>x.relation=="incoming"?0:x.relation=="friend"?1:2).ThenByDescending(x=>x.online)){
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
        if(items.Count==0)Label(rows,socialPage switch { SocialPage.Invite=>"暂无可邀请的好友",SocialPage.Invitations=>"还没有房间邀请。",SocialPage.Messages=>"添加好友后，就能在这里聊天。",_=>"输入对方的账号，发送好友申请。"},18,0,24,650,44);
        previous.interactable=listPage>0;next.interactable=listPage+1<pages;pageNumber.text=(listPage+1)+" / "+pages;
    }
    void Row(float y,string name,string detail,string primary,UnityEngine.Events.UnityAction act,string secondary=null,UnityEngine.Events.UnityAction alt=null){
        var line=Group(rows,name);Rect(line,0,1,0,-y,672,56);line.gameObject.AddComponent<Image>().color=new Color32(25,40,47,255);
        Label(line,name,18,12,1,386,27);var hint=Label(line,detail,15,12,27,389,25);hint.color=mint;
        var b=ActionButton(line,primary,secondary==null?546:416,8,116,()=>act?.Invoke());b.interactable=act!=null;
        if(secondary!=null)ActionButton(line,secondary,546,8,116,alt);
    }

}
}
