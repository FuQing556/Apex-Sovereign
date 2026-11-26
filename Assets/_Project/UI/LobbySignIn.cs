using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace Apex {
[ExecuteAlways]
public sealed class LobbySignIn : MonoBehaviour {
    public Camera backdrop;
    public RectTransform sheet,photo;
    public TMP_InputField account,password;
    public Button login,register,offline,visibility;
    public TMP_Text visibilityLabel,status;
    OnlineRace network;

    public void Bind(OnlineRace link,System.Action playOffline){
        network=link;
        if(backdrop)backdrop.enabled=false;
        account.text=PlayerPrefs.GetString("Apex.Server.Username","");
        visibility.onClick.AddListener(()=>SetRevealed(password.inputType==TMP_InputField.InputType.Password));
        login.onClick.AddListener(()=>Submit(false));
        register.onClick.AddListener(()=>Submit(true));
        account.onSubmit.AddListener(_=>{if(!account.wasCanceled)password.Select();});
        password.onSubmit.AddListener(_=>{if(!password.wasCanceled && login.IsInteractable())Submit(false);});
        offline.onClick.AddListener(()=>{if(!network.Authenticating)playOffline();});
    }
    void SetRevealed(bool show){
        password.inputType=show?TMP_InputField.InputType.Standard:TMP_InputField.InputType.Password;
        visibilityLabel.text=show?"隐藏":"显示";password.ForceLabelUpdate();
    }
    void Submit(bool signup){
        if(network.Authenticating || !network.Connected)return;
        if(string.IsNullOrWhiteSpace(account.text)){status.text="请输入账号";account.Select();return;}
        if(password.text.Length==0){status.text="请输入密码";password.Select();return;}
        if(password.text.Length<8){status.text="密码至少需要 8 个字符";password.Select();return;}
        network.Auth(account.text,password.text,signup);
    }
    public void Feedback(string value,bool available,bool ready){
        status.text=value;status.color=network.AuthError?new Color32(255,165,140,255):new Color32(185,203,205,255);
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
    public void Dismiss(){if(!gameObject.activeSelf)return;password.text="";SetRevealed(false);gameObject.SetActive(false);}
    void OnEnable()=>Fit();
    void OnRectTransformDimensionsChange()=>Fit();
    void Fit(){
        if(!sheet || !photo)return;
        var size=((RectTransform)transform).rect.size;
        if(size.x<1 || size.y<1)return;
        bool wide=size.x>=size.y*1.12f;
        float width=wide?1000:394;
        if(photo.gameObject.activeSelf!=wide)photo.gameObject.SetActive(wide);
        sheet.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,width);
        sheet.localScale=Vector3.one*Mathf.Clamp(Mathf.Min((size.x-32)/width,(size.y-32)/460),.1f,1.15f);
    }
}
}
