using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Apex {
public sealed partial class OnlineLobby {
    RectTransform navigation,accountCard;
    Text accountName;
    readonly System.Collections.Generic.List<Text> navDividers=new();
    Button homeSocial,homeRooms,homeRecords,accountAction,accountClose,signOut;
    static void Stretch(RectTransform r){
        r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;
    }
    void BuildNavigation(RectTransform parent){
        navigation=Group(parent,"大厅导航");
        Rect(navigation,1,1,-24,-28,578,52);
        DaylightUI.Surface(navigation.gameObject.AddComponent<Image>(),DaylightUI.Light);
        homeSocial=ActionButton(navigation,"社交",114,6,104,()=>OpenSocial(SocialPage.Friends));
        homeRooms=ActionButton(navigation,"房间",10,6,104,Open);
        homeRecords=ActionButton(navigation,"成绩册",216,6,84,OpenRecords);
        p.openSettings.transform.SetParent(navigation,false);
        var gear=Group(p.openSettings.transform,"设置齿轮");Rect(gear,0,.5f,9,0,22,22);
        var icon=gear.gameObject.AddComponent<Image>();icon.sprite=Resources.Load<Sprite>("DaylightUI/SettingsIcon");
        icon.preserveAspect=true;icon.raycastTarget=false;
        accountAction=ActionButton(navigation,"账号",408,6,164,()=>{
            if(net.Account.Length==0){Open();return;}
            ShowPage(Page.Account);Refresh();accountClose.Select();
        });
        foreach(var button in new[]{homeSocial,homeRooms,homeRecords,p.openSettings,accountAction})
            StyleUtility(button,16);
        Caption(p.openSettings,"设置");
        p.openSettings.GetComponentInChildren<Text>(true).rectTransform.offsetMin=new Vector2(21,0);
        foreach(float x in new[]{107f,211f}){var slash=Label(navigation,"/",21,x,8,16,36);slash.color=scarlet;slash.gameObject.AddComponent<CanvasGroup>().blocksRaycasts=false;navDividers.Add(slash);}
        var label=accountAction.GetComponentInChildren<Text>();
        label.horizontalOverflow=HorizontalWrapMode.Wrap;
        label.resizeTextForBestFit=true;label.resizeTextMinSize=12;label.resizeTextMaxSize=16;
    }
    void BuildAccount(){
        accountCard=Group(screen,"车手账号");Rect(accountCard,.5f,.5f,0,0,408,202);
        accountCard.gameObject.AddComponent<Image>().color=paper;
        var heading=Label(accountCard,"车手账号",17,24,16,354,28);heading.color=DaylightUI.Red;
        accountName=Label(accountCard,"",23,24,50,360,66);accountName.color=ink;
        accountClose=ActionButton(accountCard,"返回大厅",24,137,168,()=>{Close();accountAction.Select();});
        signOut=ActionButton(accountCard,"确认退出账号",204,137,180,()=>{
            if(net.InRoom || !net.Connected)return;
            ShowPage(Page.Login);net.Logout();Refresh();
        });
        StyleTicket(accountClose,ink,paper,16);StyleUtility(signOut,16);
    }
    void RefreshNavigation(){
        bool auth=net.Account.Length>0;
        foreach(var slash in navDividers)slash.gameObject.SetActive(auth);
        homeSocial.gameObject.SetActive(auth);homeRooms.gameObject.SetActive(auth);
        int requests=net.Contacts.Count(c=>c.relation=="incoming"),unread=net.Contacts.Sum(c=>c.unread);
        Caption(homeSocial,WithCount("社交",requests+unread));
        Caption(homeRooms,net.InRoom?"返回房间":WithCount("房间",net.Invites.Length));
        Caption(accountAction,auth?net.Account+"  ›":"账号登录");
        if(page==Page.Account && auth){
            accountName.text=net.Account;
            signOut.interactable=!net.InRoom && net.Connected;
            Caption(signOut,net.InRoom?"离房后可退出":"确认退出账号");
        }
        navigation.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,auth?578:366);
        Rect(homeRecords,0,1,auth?216:4,-6,84,40);
        Rect(p.openSettings,0,1,auth?306:94,-6,98,40);
        Rect(accountAction,0,1,auth?408:196,-6,164,40);
        ScaleNavigation(((RectTransform)p.transform).rect.width);
    }
    static string WithCount(string label,int count)=>count==0?label:label+" ("+count+")";
    void ScaleNavigation(float width){
        bool wrap=width<navigation.sizeDelta.x+372;
        float inset=Mathf.Clamp(width*.018f,8,32);
        navigation.anchoredPosition=new Vector2(-inset,wrap?-69:-inset*.65f);
        navigation.localScale=Vector3.one*Mathf.Clamp((width-24)/navigation.sizeDelta.x,.1f,1.30f);
    }
}
}
