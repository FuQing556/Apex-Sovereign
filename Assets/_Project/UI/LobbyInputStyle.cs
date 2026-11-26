using UnityEngine;
using UnityEngine.UI;

namespace Apex {
public static class LobbyInputStyle {
    static RectTransform Child(RectTransform parent,string name){
        if(parent.Find(name) is RectTransform existing)return existing;
        var child=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
        child.SetParent(parent,false);
        return child;
    }
    static void Stretch(RectTransform r){
        r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;
    }
    public static RectTransform Frame(Selectable field,int trailing){
        var root=(RectTransform)field.transform;
        var fill=Child(root,"输入底色");Stretch(fill);fill.offsetMin=Vector2.one*2;fill.offsetMax=-Vector2.one*2;
        fill.SetAsFirstSibling();
        if(!fill.TryGetComponent<Image>(out var image))image=fill.gameObject.AddComponent<Image>();
        image.color=new Color32(14,29,38,255);image.raycastTarget=false;
        var border=new Color32(101,126,138,255);
        // The neutral edge is also visible in the editor before Selectable starts.
        field.image.color=Color.white;
        var colors=field.colors;colors.normalColor=border;colors.highlightedColor=new Color32(143,182,189,255);
        colors.selectedColor=colors.pressedColor=new Color32(93,220,184,255);colors.colorMultiplier=1;
        field.colors=colors;field.transition=Selectable.Transition.ColorTint;
        var area=Child(root,"文字与光标");
        area.anchorMin=new Vector2(0,.5f);area.anchorMax=new Vector2(1,.5f);
        area.offsetMin=new Vector2(12,-13);area.offsetMax=new Vector2(-trailing,13);
        if(!area.TryGetComponent<RectMask2D>(out _))area.gameObject.AddComponent<RectMask2D>();
        return area;
    }
    public static void Apply(InputField field,int trailing=12){
        var area=Frame(field,trailing);
        void Fit(Text t){
            t.rectTransform.SetParent(area,false);Stretch(t.rectTransform);
            t.alignment=TextAnchor.MiddleLeft;t.resizeTextForBestFit=false;t.fontSize=18;
            t.verticalOverflow=VerticalWrapMode.Overflow;t.supportRichText=false;t.raycastTarget=false;
        }
        Fit(field.textComponent);
        if(field.placeholder is Text hint){Fit(hint);hint.color=new Color32(170,191,199,255);}
        field.caretWidth=2;field.customCaretColor=true;field.caretColor=new Color32(201,246,230,255);
        field.selectionColor=new Color(.20f,.65f,.55f,.55f);
    }
}
}
