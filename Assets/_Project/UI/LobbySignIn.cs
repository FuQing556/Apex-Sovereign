using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace Apex {
public sealed class LobbySignIn : MonoBehaviour {
    public RectTransform sheet;
    public TMP_InputField account,password;
    public Button login,register,offline,visibility;
    public TMP_Text visibilityLabel,status;
    OnlineRace network;
    string validationMessage = "";
    bool registering;
    TMP_Text passTitle;

    public void Bind(OnlineRace link,System.Action playOffline){
        network=link;
        ApplyDaylight();
        BuildPass();
        GetComponent<Image>().color=new Color(0.10f,0.09f,0.07f,.16f);
        Fit();
        account.text=PlayerPrefs.GetString("Apex.Server.Username","");
        account.onValueChanged.AddListener(_=>ClearValidation());
        password.onValueChanged.AddListener(_=>ClearValidation());
        visibility.onClick.AddListener(()=>SetRevealed(password.inputType==TMP_InputField.InputType.Password));
        login.onClick.AddListener(()=>Submit(registering));
        register.onClick.AddListener(()=>Registration(!registering));
        account.onSubmit.AddListener(_=>{if(!account.wasCanceled)password.Select();});
        password.onSubmit.AddListener(_=>{if(!password.wasCanceled && login.IsInteractable())Submit(registering);});
        offline.onClick.AddListener(()=>{if(!network.Authenticating)playOffline();});
    }
    // The prefab and the runtime form use the same typography and button faces.
    public void ApplyDaylight(){
        sheet.GetComponent<Image>().color=DaylightUI.Paper;
        foreach(var label in sheet.GetComponentsInChildren<TMP_Text>(true)){
            if(label.transform.parent==sheet)label.color=label.name=="游戏名称"?DaylightUI.Red:DaylightUI.Ink;
        }
        foreach(Transform child in sheet){
            if(child is RectTransform line && line.rect.height<=3 && line.TryGetComponent<Image>(out var stripe))
                stripe.color=DaylightUI.Red;
        }
        foreach(var field in new[]{account,password}){
            var fill=field.transform.Find("输入底色").GetComponent<Image>();
            DaylightUI.Surface(fill,DaylightUI.Field);
            var colors=ColorBlock.defaultColorBlock;
            colors.normalColor=DaylightUI.Paper;
            colors.highlightedColor=new Color32(155,116,92,255);
            colors.selectedColor=colors.pressedColor=DaylightUI.Red;
            field.colors=colors;
            field.textComponent.color=field.caretColor=DaylightUI.Ink;
            field.selectionColor=new Color(.72f,.22f,.12f,.28f);
            field.placeholder.color=new Color32(99,92,80,255);
        }
        DaylightUI.Ticket(login,DaylightUI.Primary);
        DaylightUI.Ticket(register,DaylightUI.Dark);
        DaylightUI.Ticket(offline,DaylightUI.Light);
        login.GetComponentInChildren<TMP_Text>(true).color=DaylightUI.Paper;
        register.GetComponentInChildren<TMP_Text>(true).color=DaylightUI.Paper;
        offline.GetComponentInChildren<TMP_Text>(true).color=DaylightUI.Ink;
        visibility.image.color=new Color32(231,220,198,255);
        visibilityLabel.color=DaylightUI.Ink;
    }
    RectTransform wordmark;
    void BuildPass(){
        var mast=DaylightUI.Picture(transform,"页眉衬纸","LeftVellum");wordmark=mast.rectTransform;
        var logo=DaylightUI.Picture(mast.transform,"赛事字标","Wordmark");logo.preserveAspect=true;
        DaylightUI.Place(logo,0,1,48,-14,310,91);
        sheet.GetComponent<Image>().color=Color.clear;
        foreach(Transform child in sheet){
            if(child.name=="游戏名称" || (child is RectTransform line && line.rect.height<=3))child.gameObject.SetActive(false);
        }
        var card=DaylightUI.Picture(sheet,"车手通行证","PassFace");
        DaylightUI.Surface(card,DaylightUI.Summary);
        DaylightUI.Place(card,0,1,-7,8,409,462);card.transform.SetAsFirstSibling();
        var clip=DaylightUI.Picture(sheet,"挂扣","PassClip");
        DaylightUI.Place(clip,.5f,1,0,92,62,100);clip.preserveAspect=true;
        var title=passTitle=sheet.Find("标题").GetComponent<TMP_Text>();title.text="/  车手登录";title.fontStyle=FontStyles.Bold|FontStyles.Italic;
        DaylightUI.Place(title,0,1,32,-29,331,56);
        DaylightUI.Place(login,0,1,32,-303,330,55);
        DaylightUI.Place(register,0,1,31,-380,159,45);DaylightUI.Place(offline,0,1,202,-380,157,45);
        foreach(var b in new[]{register,offline}){
            DaylightUI.Ticket(b,DaylightUI.Light);b.GetComponentInChildren<TMP_Text>(true).color=DaylightUI.Ink;
        }
    }
    void Registration(bool value){
        registering=value;ClearValidation();
        passTitle.text=value?"/  注册车手账号":"/  车手登录";
        login.GetComponentInChildren<TMP_Text>(true).text=value?"创建账号":"登录";
        register.GetComponentInChildren<TMP_Text>(true).text=value?"返回登录":"注册账号";
        account.Select();
    }
    void SetRevealed(bool show){
        password.inputType=show?TMP_InputField.InputType.Standard:TMP_InputField.InputType.Password;
        visibilityLabel.text=show?"隐藏":"显示";password.ForceLabelUpdate();
    }
    void Submit(bool signup){
        if(network.Authenticating || !network.Connected)return;
        if(string.IsNullOrWhiteSpace(account.text)){Invalid(account,"请输入账号");return;}
        if(password.text.Length<8){Invalid(password,password.text.Length==0?"请输入密码":"密码至少需要 8 个字符");return;}
        ClearValidation();
        network.Auth(account.text,password.text,signup);
    }
    void Invalid(TMP_InputField field,string message){
        validationMessage=message;status.text=message;status.color=DaylightUI.Red;field.Select();
    }
    void ClearValidation(){
        validationMessage="";
        if(network){status.text=network.Status;status.color=network.AuthError?DaylightUI.Red:DaylightUI.Ink;}
    }
    public void Feedback(string value,bool available,bool ready){
        if(!available)validationMessage="";
        status.text=validationMessage.Length>0?validationMessage:value;
        status.color=network.AuthError || validationMessage.Length>0?DaylightUI.Red:DaylightUI.Ink;
        login.interactable=register.interactable=ready && available && !network.Authenticating;
        offline.interactable=ready && !network.Authenticating;
    }
    public void SignedIn(string name){
#if UNITY_EDITOR || APEX_ONLINE_CHECK
        if(!OnlinePairCheck.Running)
#endif
        {PlayerPrefs.SetString("Apex.Server.Username",name);PlayerPrefs.Save();}
        password.text="";
    }
    public void Dismiss(){if(!gameObject.activeSelf)return;if(registering)Registration(false);ClearValidation();password.text="";SetRevealed(false);gameObject.SetActive(false);}
    void OnEnable()=>Fit();
    void OnRectTransformDimensionsChange()=>Fit();
    void Fit(){
        if(!network || !sheet)return;
        var size=((RectTransform)transform).rect.size;
        if(size.x<1 || size.y<1)return;
        bool wide=size.x>=size.y*1.12f;
        if(wordmark){DaylightUI.Place(wordmark,0,1,0,0,482,127);
            wordmark.localScale=Vector3.one*Mathf.Min(size.x/1550,size.y/900);}
        const float width=394;
        sheet.anchorMin=sheet.anchorMax=sheet.pivot=new Vector2(wide?0:.5f,.5f);
        sheet.anchoredPosition=new Vector2(wide?Mathf.Min(65,size.x*.045f):0,-size.y*.065f);
        sheet.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,width);
        sheet.localScale=Vector3.one*Mathf.Clamp(Mathf.Min((size.x-32)/width,size.y*.67f/460),.1f,1.15f);
    }
}
}
