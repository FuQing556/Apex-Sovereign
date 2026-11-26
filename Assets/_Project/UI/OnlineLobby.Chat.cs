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
    Text conversation,chatTitle,chatFeedback,chatPage;
    string partner="",pendingPartner="",pendingBody="";
    SocialPage chatOrigin;
    long historyBefore;
    bool olderAvailable;
    ChatLine[] messages=Array.Empty<ChatLine>();
    readonly Stack<long> newerPages=new Stack<long>();
    void BuildChat(){
        chatCard=Group(screen,"私聊");Rect(chatCard,.5f,.5f,0,0,720,512);
        chatCard.gameObject.AddComponent<Image>().color=dark;
        chatTitle=Label(chatCard,"聊天",28,24,16,544,42);
        ActionButton(chatCard,"返回",582,18,114,()=>OpenSocial(chatOrigin));
        chatFeedback=Label(chatCard,"",16,24,64,672,32);chatFeedback.color=mint;
        older=ActionButton(chatCard,"上一页",24,448,124,PageBack);
        newer=ActionButton(chatCard,"下一页",572,448,124,PageNext);
        chatPage=Label(chatCard,"",16,198,448,324,40);chatPage.alignment=TextAnchor.MiddleCenter;
        var viewport=Group(chatCard,"聊天记录");Rect(viewport,0,1,24,-108,672,250);
        viewport.gameObject.AddComponent<Image>().color=new Color32(25,40,47,255);
        viewport.gameObject.AddComponent<RectMask2D>();
        chatScroll=viewport.gameObject.AddComponent<ScrollRect>();chatScroll.horizontal=false;chatScroll.viewport=viewport;
        chatScroll.movementType=ScrollRect.MovementType.Clamped;
        transcript=Group(viewport,"消息");transcript.anchorMin=new Vector2(0,1);transcript.anchorMax=Vector2.one;
        transcript.pivot=new Vector2(.5f,1);transcript.sizeDelta=Vector2.zero;chatScroll.content=transcript;
        conversation=Label(transcript,"",17,12,4,644,250);
        conversation.alignment=TextAnchor.UpperLeft;conversation.verticalOverflow=VerticalWrapMode.Overflow;
        compose=Input(chatCard,"给好友发消息",24,382,530,false);compose.characterLimit=240;
        send=ActionButton(chatCard,"发送",570,382,126,SendChat);
        compose.onValueChanged.AddListener(_=>UpdateSendButton());
        compose.onSubmit.AddListener(_=>{if(!compose.wasCanceled && send.IsInteractable())SendChat();});
    }
    void ResetComposer(){
        partner="";compose.text="";lookup.text="";conversation.text="";socialFeedback.text="";
        historyBefore=0;newerPages.Clear();
    }
    void OpenChat(string name){
        chatOrigin=socialPage;partner=name;compose.text="";newerPages.Clear();historyBefore=0;olderAvailable=false;
        messages=Array.Empty<ChatLine>();conversation.text="";chatFeedback.text="";chatTitle.text="与 "+name+" 的对话";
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
        conversation.text=messages.Length==0?"还没有消息。":string.Join("\n\n",messages.Select(x=>(x.name==net.Account?"你":x.name)+"　"+x.body));
        float h=Mathf.Max(250,conversation.preferredHeight+12);transcript.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,h);
        conversation.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,h);
        Canvas.ForceUpdateCanvases();chatScroll.verticalNormalizedPosition=historyBefore==0?0:1;
        DrawChat();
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
