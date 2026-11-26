using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Apex {
public sealed partial class OnlineLobby {
    RectTransform navigation;
    Text accountLabel;
    Button homeFriends,homeMessages,homeRooms,homeRecords,accountAction;
    static void Stretch(RectTransform r){
        r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;
    }
    void BuildNavigation(RectTransform parent){
        navigation=Group(parent,"大厅导航");
        Rect(navigation,1,1,-28,-28,750,58);
        navigation.gameObject.AddComponent<Image>().color=dark;
        accountLabel=Label(navigation,"",16,14,7,144,44);accountLabel.color=mint;
        homeFriends=ActionButton(navigation,"好友",164,8,102,()=>OpenSocial(SocialPage.Friends));
        homeMessages=ActionButton(navigation,"聊天",274,8,102,()=>OpenSocial(SocialPage.Messages));
        homeRooms=ActionButton(navigation,"房间",384,8,110,Open);
        homeRecords=ActionButton(navigation,"成绩册",502,8,106,OpenRecords);
        accountAction=ActionButton(navigation,"账号",616,8,120,()=>{
            if(net.Account.Length==0){Open();return;}
            ShowPage(Page.Login);net.Logout();Refresh();
        });
    }
    void RefreshNavigation(){
        bool auth=net.Account.Length>0;
        accountLabel.text=auth?net.Account:"单机大厅";
        homeFriends.gameObject.SetActive(auth);homeMessages.gameObject.SetActive(auth);
        homeRooms.gameObject.SetActive(auth);accountAction.interactable=!net.InRoom;
        int requests=net.Contacts.Count(c=>c.relation=="incoming"),unread=net.Contacts.Sum(c=>c.unread);
        Caption(homeFriends,WithCount("好友",requests));Caption(homeMessages,WithCount("聊天",unread));
        Caption(homeRooms,net.InRoom?"返回房间":WithCount("房间",net.Invites.Length));
        Caption(accountAction,auth?"退出账号":"账号登录");
        navigation.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,auth?750:404);
        ScaleNavigation(((RectTransform)p.transform).rect.width);
        Rect(homeRecords,0,1,auth?502:150,-8,106,40);
        Rect(accountAction,0,1,auth?616:264,-8,120,40);
    }
    static string WithCount(string label,int count)=>count==0?label:label+" ("+count+")";
    void ScaleNavigation(float width){
        bool narrow=width<1100;
        navigation.anchoredPosition=new Vector2(-24,narrow?-103:-28);
        navigation.localScale=Vector3.one*Mathf.Min(1,(width-48)/navigation.sizeDelta.x);
    }
}
}
