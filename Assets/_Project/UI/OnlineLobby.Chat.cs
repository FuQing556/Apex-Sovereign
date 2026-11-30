using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Apex {
public sealed partial class OnlineLobby {
    RectTransform chatCard,transcript;
    ScrollRect chatScroll;
    InputField compose;
    Button send,older,newer;
    Text conversation,chatTitle,chatFeedback,chatPage,chatContact;
    string partner="",pendingPartner="",pendingBody="";
    SocialPage chatOrigin;
    long historyBefore;
    bool olderAvailable;
    ChatLine[] messages=Array.Empty<ChatLine>();
    readonly Stack<long> newerPages=new Stack<long>();
    void BuildChat(){
        chatCard=Group(screen,"私聊");Rect(chatCard,.5f,.5f,0,0,1010,533);
        DaylightUI.Page(chatCard.gameObject.AddComponent<Image>());
        chatTitle=Heading(chatCard,"好友私聊",26,12,740,42);Rule(chatCard,29,85,949);
        ActionButton(chatCard,"返回",835,27,140,()=>OpenSocial(chatOrigin));
        chatFeedback=Label(chatCard,"",16,311,90,653,30);chatFeedback.color=mint;
        older=ActionButton(chatCard,"上一页",311,456,124,PageBack);
        newer=ActionButton(chatCard,"下一页",843,456,124,PageNext);
        chatPage=Label(chatCard,"",16,468,456,324,40);chatPage.alignment=TextAnchor.MiddleCenter;
        var avatar=Art(chatCard,"联系人头像","DriverAvatar",35,131,91,91);avatar.preserveAspect=true;
        chatContact=Label(chatCard,"",25,35,227,254,48);DaylightUI.Title(chatContact,25);
        Rule(chatCard,35,296,235);
        var contacts=ActionButton(chatCard,"切换会话",31,322,164,()=>OpenSocial(SocialPage.Messages));StyleUtility(contacts,18);
        var viewport=Group(chatCard,"聊天记录");Rect(viewport,0,1,311,-125,656,251);
        viewport.gameObject.AddComponent<Image>().color=new Color32(237,224,211,255);
        viewport.gameObject.AddComponent<RectMask2D>();
        chatScroll=viewport.gameObject.AddComponent<ScrollRect>();chatScroll.horizontal=false;chatScroll.viewport=viewport;
        chatScroll.movementType=ScrollRect.MovementType.Clamped;
        transcript=Group(viewport,"消息");transcript.anchorMin=new Vector2(0,1);transcript.anchorMax=Vector2.one;
        transcript.pivot=new Vector2(.5f,1);transcript.sizeDelta=Vector2.zero;chatScroll.content=transcript;
        conversation=Label(transcript,"",17,12,4,644,250);
        conversation.alignment=TextAnchor.UpperLeft;conversation.verticalOverflow=VerticalWrapMode.Overflow;
        compose=Input(chatCard,"给好友发消息",311,394,520,false);compose.characterLimit=240;
        send=ActionButton(chatCard,"发送",845,394,122,SendChat);StyleTicket(send,scarlet,paper,18);
        compose.onValueChanged.AddListener(_=>UpdateSendButton());
        compose.onSubmit.AddListener(_=>{if(!compose.wasCanceled && send.IsInteractable())SendChat();});
    }
    void ResetComposer(){
        partner="";compose.text="";lookup.text="";conversation.text="";socialFeedback.text="";
        historyBefore=0;newerPages.Clear();
    }
    void OpenChat(string name){
        chatOrigin=socialPage;partner=name;compose.text="";newerPages.Clear();historyBefore=0;olderAvailable=false;
        messages=Array.Empty<ChatLine>();conversation.text="";chatFeedback.text="";chatTitle.text="好友私聊";chatContact.text=name;DrawBubbles();
        ShowPage(Page.Chat);DrawChat();compose.Select();
        net.Social("history",name);
    }
    void PageBack(){
        if(!olderAvailable || messages.Length==0)return;
        newerPages.Push(historyBefore);historyBefore=messages[0].id;olderAvailable=false;DrawChat();
        net.Social("history",partner,before:historyBefore);
    }
    void PageNext(){
        if(newerPages.Count==0)return;
        historyBefore=newerPages.Pop();net.Social("history",partner,before:historyBefore);
    }
    void SendChat(){
        if(string.IsNullOrWhiteSpace(compose.text) || pendingPartner!="")return;
        pendingPartner=partner;pendingBody=compose.text;send.interactable=false;
        net.Social("message",partner,pendingBody);
    }
    public void ChatEvent(RaceMessage m){
        bool open=page==Page.Chat && partner==m.name;
        if(m.kind=="sent"){
            if(open && pendingPartner==partner && compose.text==pendingBody)compose.text="";
            pendingPartner="";pendingBody="";UpdateSendButton();
            if(open){newerPages.Clear();historyBefore=0;net.Social("history",partner);}return;
        }
        if(!open)return;
        if(m.kind=="message_notice"){if(historyBefore==0)net.Social("history",partner);return;}
        if(m.before!=historyBefore)return;
        messages=m.lines??Array.Empty<ChatLine>();olderAvailable=m.more;
        DrawBubbles();
        Canvas.ForceUpdateCanvases();chatScroll.verticalNormalizedPosition=historyBefore==0?0:1;
        DrawChat();
    }
    void DrawBubbles(){
        foreach(Transform child in transcript){
            if(child==conversation.transform)continue;
            child.gameObject.SetActive(false);Destroy(child.gameObject);
        }
        conversation.text=messages.Length==0?"还没有消息。":"";
        float y=12;
        foreach(var line in messages){
            bool mine=line.name==net.Account;
            var row=Group(transcript,"聊天气泡");
            var face=row.gameObject.AddComponent<Image>();face.raycastTarget=false;
            face.color=mine?DaylightUI.Red:DaylightUI.Paper;
            var body=Label(row,line.body,19,13,8,440,36);
            body.color=mine?DaylightUI.Paper:DaylightUI.Ink;
            body.alignment=TextAnchor.MiddleLeft;body.verticalOverflow=VerticalWrapMode.Overflow;
            float width=Mathf.Clamp(Mathf.Ceil(body.preferredWidth)+31,85,475);
            body.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,width-26);
            float height=Mathf.Max(40,Mathf.Ceil(body.preferredHeight)+17);
            body.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,height-16);
            Rect(row,mine?1:0,1,mine?-15:15,-y,width,height);y+=height+12;
        }
        transcript.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,Mathf.Max(251,y+6));
    }
    void UpdateSendButton()=>send.interactable=pendingPartner.Length==0 && !string.IsNullOrWhiteSpace(compose.text);
    void ChatError(RaceMessage m){
        bool legacy=string.IsNullOrEmpty(m.action);
        if((legacy || m.action=="message") && (legacy || m.name==pendingPartner)){
            pendingPartner="";pendingBody="";UpdateSendButton();
        }
        if(page==Page.Chat && (legacy || m.name==partner)){chatFeedback.color=errorInk;chatFeedback.text=m.note;}
    }
    void DrawChat(){
        older.interactable=olderAvailable;newer.interactable=newerPages.Count>0;
        chatPage.text=historyBefore==0?"最近消息":"历史消息";UpdateSendButton();
    }
}
}
