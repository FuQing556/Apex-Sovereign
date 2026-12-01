using UnityEngine;
using UnityEngine.UI;
using System.Text;

namespace Apex {
public sealed partial class OnlineLobby {
    RectTransform recordOverlay,recordCard;
    Button trackFilter,modelFilter,recordTab,prevRecord,nextRecord;
    Text recordHeading,recordRows,personalTime,recordPage;
    RectTransform localBoard;
    readonly Text[] localTrack=new Text[4],localModel=new Text[4],localBest=new Text[4];
    readonly Image[] localMark=new Image[4];
    Text localHint;
    RaceMessage recordData;
    int trackIndex,modelIndex,recordIndex;
    bool history;
    RaceSession.TrackChoice FilterTrack=>race.tracks[trackIndex];
    CarSpec FilterModel=>race.entries[modelIndex].spec;
    static void Caption(Button b,string s)=>b.GetComponentInChildren<Text>(true).text=s;
    void OpenRecords(){
        var current=race.OnlinePick("selection");
        trackIndex=Mathf.Max(0,System.Array.FindIndex(race.tracks,t=>t.scene==current.track));
        modelIndex=Mathf.Max(0,System.Array.FindIndex(race.entries,c=>c.spec.name==current.car));
        history=false;ShowPage(Page.Records);FetchRecords();
        if(net.Account.Length>0)recordTab.Select();else trackFilter.Select();
    }
    void BuildRecords(){
        recordOverlay=Group(screen,"成绩册背景");
        recordOverlay.anchorMin=Vector2.zero;recordOverlay.anchorMax=Vector2.one;recordOverlay.offsetMin=recordOverlay.offsetMax=Vector2.zero;
        recordCard=Group(recordOverlay,"成绩册");Rect(recordCard,.5f,.5f,0,0,720,474);
        DaylightUI.Page(recordCard.gameObject.AddComponent<Image>());
        recordHeading=Heading(recordCard,"成绩册",13,10,202,30);Rule(recordCard,24,64,672);Rule(recordCard,24,166,672);
        recordTab=ActionButton(recordCard,"切换记录",214,18,278,()=>{history=!history;recordIndex=0;DrawRecords();});
        ActionButton(recordCard,"返回",574,18,122,BackToLobby);
        trackFilter=ActionButton(recordCard,"赛道",24,76,324,()=>{trackIndex=(trackIndex+1)%race.tracks.Length;FetchRecords();});
        modelFilter=ActionButton(recordCard,"车型",366,76,330,()=>{modelIndex=(modelIndex+1)%race.entries.Length;FetchRecords();});
        personalTime=Label(recordCard,"",17,24,130,672,35);DaylightUI.Title(personalTime,21);
        recordRows=Label(recordCard,"",20,24,171,672,224);recordRows.alignment=TextAnchor.UpperLeft;
        localBoard=Group(recordCard,"本机各组成绩");Rect(localBoard,0,1,24,-169,672,235);
        void Column(string title,float x,float w){var h=Label(localBoard,title,16,x,0,w,30);h.fontStyle=FontStyle.Bold;h.color=mint;}
        Column("赛道",17,215);Column("车型",239,271);Column("最佳全程",526,145);
        for(int i=0;i<localTrack.Length;i++){
            float y=31+i*40;var row=Group(localBoard,"成绩行");Rect(row,0,1,0,-y,671,39);
            var mark=Group(row,"当前组别");Rect(mark,0,1,0,-6,4,28);
            localMark[i]=mark.gameObject.AddComponent<Image>();localMark[i].color=DaylightUI.Red;localMark[i].raycastTarget=false;
            localTrack[i]=Label(row,"",17,17,0,213,38);localModel[i]=Label(row,"",17,239,0,276,38);
            localBest[i]=Label(row,"",19,526,0,140,38);localBest[i].fontStyle=FontStyle.Bold;Rule(row,0,38,671);
        }
        localHint=Label(localBoard,"完整跑完计时赛且未使用复位，即可记录成绩。",16,16,193,642,39);localHint.color=mint;
        prevRecord=ActionButton(recordCard,"上一页",24,413,125,()=>{recordIndex--;DrawRecords();});
        nextRecord=ActionButton(recordCard,"下一页",571,413,125,()=>{recordIndex++;DrawRecords();});
        recordPage=Label(recordCard,"",16,185,413,350,40);recordPage.alignment=TextAnchor.MiddleCenter;
        recordOverlay.gameObject.SetActive(false);
    }
    public void ClearRecords(){
        recordData=null;
        if(recordOverlay && recordOverlay.gameObject.activeSelf)DrawRecords();
    }
    void FetchRecords(){
        recordData=null;recordIndex=0;
        net.Records("records",FilterTrack.scene,FilterTrack.routeRevision,FilterModel.name);DrawRecords();
    }
    public void ReceiveRecords(RaceMessage result){
        if(!recordOverlay.gameObject.activeSelf || result.track!=FilterTrack.scene ||
            result.revision!=FilterTrack.routeRevision || result.car!=FilterModel.name)return;
        recordData=result;DrawRecords();
    }
    void DrawRecords(){
        bool auth=net.Account.Length>0;
        recordHeading.text=auth?"成绩册":"本机成绩";
        recordTab.gameObject.SetActive(auth);
        prevRecord.gameObject.SetActive(auth);nextRecord.gameObject.SetActive(auth);
        Caption(recordTab,history?"最近联机比赛　›":"计时赛好友榜　›");
        trackFilter.gameObject.SetActive(!history);modelFilter.gameObject.SetActive(!history);
        Caption(trackFilter,FilterTrack.title+"　›");Caption(modelFilter,FilterModel.displayName+"　›");
        float pb=PlayerPrefs.GetFloat(RaceSession.TrialKey(FilterTrack.scene,FilterTrack.routeRevision,FilterModel.name),0);
        personalTime.text=history?"最近十场已结算的联机比赛，最新在前":"本机最佳全程　"+(pb>0?SessionPanel.Clock(pb):"暂无有效成绩");
        localBoard.gameObject.SetActive(!auth);recordRows.gameObject.SetActive(auth);
        if(!auth){DrawLocalBoard();return;}
        int pages=history?(recordData?.races?.Length??0):((recordData?.board?.Length??0)+5)/6;
        recordIndex=Mathf.Clamp(recordIndex,0,Mathf.Max(0,pages-1));prevRecord.interactable=recordIndex>0;nextRecord.interactable=recordIndex+1<pages;
        recordPage.text=pages>0?$"{recordIndex+1} / {pages}":"";
        if(recordData==null){recordRows.text=net.Connected?"正在读取成绩…":"服务器未连接，暂时无法读取好友成绩。";return;}
        if(pages==0){recordRows.text=history?"还没有已结算的比赛。":"你和好友在这个组别还没有有效成绩。";return;}
        var text=new StringBuilder();
        if(history){
            var recent=recordData.races[recordIndex];
            var t=System.Array.Find(race.tracks,x=>x.scene==recent.track);
            personalTime.text=t?.title??recent.track;
            for(int i=0;i<recent.drivers.Length;i++){
                var d=recent.drivers[i];
                string time=d.retired?"退赛":d.elapsed<0?"未完赛":SessionPanel.Clock(d.elapsed);
                var car=System.Array.Find(race.entries,x=>x.spec.name==d.car);
                text.AppendLine($"{i+1}　{d.name}　{(car?car.spec.displayName:d.car)}　{time}");
            }
        }else{
            for(int i=recordIndex*6;i<Mathf.Min(recordData.board.Length,(recordIndex+1)*6);i++){
                var d=recordData.board[i];text.AppendLine($"{i+1}　{d.name}　　 {SessionPanel.Clock(d.elapsed)}");
            }
        }
        recordRows.text=text.ToString();
    }
    void DrawLocalBoard(){
        int models=race.entries.Length,total=race.tracks.Length*models,pageSize=localTrack.Length;
        int pages=Mathf.Max(1,(total+pageSize-1)/pageSize);
        recordIndex=Mathf.Clamp(recordIndex,0,pages-1);
        prevRecord.gameObject.SetActive(pages>1);nextRecord.gameObject.SetActive(pages>1);
        prevRecord.interactable=recordIndex>0;nextRecord.interactable=recordIndex+1<pages;
        recordPage.text=pages>1?$"{recordIndex+1} / {pages}":"";
        bool hasBest=false;
        for(int i=0;i<pageSize;i++){
            int entry=recordIndex*pageSize+i;localTrack[i].transform.parent.gameObject.SetActive(entry<total);
            if(entry>=total)continue;
            var track=race.tracks[entry/models];var car=race.entries[entry%models].spec;
            float best=PlayerPrefs.GetFloat(RaceSession.TrialKey(track.scene,track.routeRevision,car.name),0);
            localTrack[i].text=track.title;localModel[i].text=car.displayName;
            localBest[i].text=best>0?SessionPanel.Clock(best):"—";localBest[i].color=best>0?ink:mint;
            localMark[i].enabled=entry/models==trackIndex && entry%models==modelIndex;
            hasBest|=best>0;
        }
        localHint.gameObject.SetActive(!hasBest);
    }
}
}
