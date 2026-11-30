using UnityEngine;
using UnityEngine.UI;

namespace Apex {
internal static class DaylightUI {
    static readonly System.Collections.Generic.Dictionary<string, Sprite> sprites = new System.Collections.Generic.Dictionary<string, Sprite>();
    internal static readonly Color Ink = new Color32(35, 33, 29, 255);
    internal static readonly Color Paper = new Color32(255, 248, 231, 255);
    internal static readonly Color Red = new Color32(154, 32, 22, 255);
    internal static readonly Sprite Primary = Load("VermilionTab");
    internal static readonly Sprite Light = Load("CreamTab");
    internal static readonly Sprite Dark = Load("InkTab");
    internal static readonly Sprite Summary = Load("PassFace");
    internal static readonly Sprite Field = Load("FieldNormal");

    internal static Sprite Load(string name) {
        if (!sprites.TryGetValue(name, out var sprite)) {
            sprite = Resources.Load<Sprite>("DaylightUI/" + name);
            sprites[name] = sprite;
        }
        return sprite;
    }

    internal static RectTransform Place(Component obj,float ax,float ay,float x,float y,float w,float h){
        var r=(RectTransform)obj.transform;r.anchorMin=r.anchorMax=r.pivot=new Vector2(ax,ay);
        r.anchoredPosition=new Vector2(x,y);r.sizeDelta=new Vector2(w,h);return r;
    }
    internal static Image Picture(Transform parent,string name,string art){
        var node=new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));
        node.transform.SetParent(parent,false);
        var image=node.GetComponent<Image>();image.sprite=Load(art);image.raycastTarget=false;return image;
    }
    internal static void Page(Image face){Surface(face,Load("PagePaper"));}
    internal static void Title(Text label,int size){
        label.verticalOverflow=VerticalWrapMode.Overflow;label.alignment=TextAnchor.MiddleLeft;
        label.color=Ink;label.fontStyle=FontStyle.BoldAndItalic;label.fontSize=size;label.raycastTarget=false;
    }
    internal static void PaperField(InputField field){
        var fill=field.transform.Find("输入底色");if(fill)fill.GetComponent<Image>().color=Paper;
        field.textComponent.color=Ink;field.caretColor=Ink;
        if(field.placeholder)field.placeholder.color=new Color32(104,90,79,255);
        var c=field.colors;c.normalColor=new Color32(169,148,130,255);c.selectedColor=c.pressedColor=Red;
        c.highlightedColor=new Color32(128,73,53,255);field.colors=c;field.selectionColor=new Color(.68f,.21f,.12f,.25f);
    }
    internal static void Surface(Image image, Sprite sprite) {
        image.sprite = sprite;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = 2.5f;
        image.color = Color.white;
    }

    internal static void Ticket(Button button, Sprite sprite) {
        var face=button.GetComponent<Image>();
        button.targetGraphic=face;
        Surface(face, sprite);
        var colors = ColorBlock.defaultColorBlock;
        colors.highlightedColor = new Color32(241, 222, 185, 255);
        colors.selectedColor = new Color32(244, 229, 205, 255);
        colors.pressedColor = new Color32(206, 183, 149, 255);
        colors.disabledColor = new Color32(170, 168, 163, 210);
        colors.fadeDuration = .08f;
        button.colors = colors;
        button.transition = Selectable.Transition.ColorTint;
    }
}
}
