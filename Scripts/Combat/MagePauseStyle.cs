using System.Collections.Generic;
using UnityEngine;

// Pause-only IMGUI treatment; the existing settings and build logic keep ownership.
public static class MagePauseStyle
{
    static GUISkin skin;
    static GUIStyle heading,subtitle,navigation,glyph;
    static readonly List<Texture2D> textures=new List<Texture2D>();
    public static GUISkin Skin
    {
        get
        {
            if(skin!=null)return skin;
            skin=Object.Instantiate(MageUITheme.Skin);skin.name="Runic pause menu";skin.hideFlags=HideFlags.HideAndDontSave;
            skin.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var normal=Frame(new Color(.035f,.055f,.09f,.78f),new Color(.65f,.49f,.25f,.8f));
            var hover=Frame(new Color(.22f,.14f,.065f,.97f),new Color(1,.86f,.48f));
            var selected=Frame(new Color(.12f,.09f,.18f,.94f),MageUITheme.Gold);
            skin.button=new GUIStyle(skin.button){border=new RectOffset(6,6,6,6),padding=new RectOffset(14,14,7,7),fontSize=16,fontStyle=FontStyle.Bold};
            skin.button.normal.background=normal;skin.button.normal.textColor=new Color(1,.89f,.66f);
            skin.button.hover.background=hover;skin.button.hover.textColor=Color.white;
            skin.button.focused.background=hover;skin.button.focused.textColor=Color.white;
            skin.button.active.background=selected;skin.button.active.textColor=Color.white;
            skin.button.onNormal.background=selected;skin.button.onNormal.textColor=MageUITheme.Gold;
            skin.button.onHover.background=hover;skin.button.onFocused.background=hover;
            skin.label=new GUIStyle(skin.label){fontSize=16,wordWrap=true,padding=new RectOffset(4,4,4,4)};
            skin.label.normal.textColor=new Color(.88f,.91f,.97f);
            skin.window=new GUIStyle(skin.window){border=new RectOffset(6,6,6,6)};
            skin.window.normal.background=Frame(new Color(.018f,.031f,.059f,.94f),new Color(.82f,.63f,.32f,.9f));
            skin.toggle=new GUIStyle(skin.button){fontStyle=FontStyle.Normal,alignment=TextAnchor.MiddleLeft,fixedHeight=34};
            skin.horizontalSlider=new GUIStyle(skin.horizontalSlider){border=new RectOffset(4,4,4,4),fixedHeight=8,margin=new RectOffset(8,8,10,12)};
            skin.horizontalSlider.normal.background=Frame(new Color(.025f,.043f,.075f),new Color(.42f,.34f,.22f));
            skin.horizontalSliderThumb=new GUIStyle(skin.horizontalSliderThumb){border=new RectOffset(5,5,5,5),fixedWidth=18,fixedHeight=20};
            skin.horizontalSliderThumb.normal.background=Frame(new Color(.87f,.66f,.30f),new Color(1,.87f,.57f));
            skin.horizontalSliderThumb.hover.background=hover;skin.horizontalSliderThumb.active.background=selected;
            skin.verticalScrollbar=new GUIStyle(skin.verticalScrollbar){fixedWidth=10};
            skin.verticalScrollbar.normal.background=normal;
            skin.verticalScrollbarThumb=new GUIStyle(skin.verticalScrollbarThumb){border=new RectOffset(4,4,4,4)};
            skin.verticalScrollbarThumb.normal.background=selected;skin.verticalScrollbarThumb.hover.background=hover;
            skin.verticalScrollbarUpButton.fixedHeight=skin.verticalScrollbarDownButton.fixedHeight=0;
            heading=new GUIStyle(skin.label){fontSize=28,fontStyle=FontStyle.Bold,padding=new RectOffset()};heading.normal.textColor=MageUITheme.Gold;
            subtitle=new GUIStyle(skin.label){fontSize=14,padding=new RectOffset()};subtitle.normal.textColor=MageUITheme.Muted;
            navigation=new GUIStyle(skin.button){alignment=TextAnchor.MiddleLeft,padding=new RectOffset(49,10,6,6),fontSize=15};
            glyph=new GUIStyle(skin.label){alignment=TextAnchor.MiddleCenter,fontSize=26,padding=new RectOffset()};glyph.normal.textColor=MageUITheme.Gold;
            return skin;
        }
    }
    static Texture2D Frame(Color fill,Color border)
    {
        const int size=17,cut=4;var pixels=new Color[size*size];
        for(int y=0;y<size;y++)for(int x=0;x<size;x++)
        {
            int diagonal=Mathf.Min(Mathf.Min(x+y,size-1-x+y),Mathf.Min(x+size-1-y,2*(size-1)-x-y));
            if(diagonal<cut)continue;
            bool edge=x==0||y==0||x==size-1||y==size-1||diagonal==cut;
            pixels[y*size+x]=edge?border:fill;
        }
        var texture=new Texture2D(size,size,TextureFormat.RGBA32,false){name="Runic UI frame",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.HideAndDontSave};
        texture.SetPixels(pixels);texture.Apply();textures.Add(texture);return texture;
    }
    public static void Panel(Rect rect)=>GUI.Box(rect,GUIContent.none,Skin.window);
    public static void Title(Rect rect,string title)=>GUI.Label(rect,title,heading);
    public static void Note(Rect rect,string value)=>GUI.Label(rect,value,subtitle);
    public static void Line(Rect rect,Color color)
    {
        var old=GUI.color;GUI.color=color;GUI.DrawTexture(rect,Texture2D.whiteTexture);GUI.color=old;
    }
    public static bool Tab(Rect rect,string title,int index,bool selected)
    {
        bool value=GUI.Toggle(rect,selected,title,navigation);
        if(value && !selected)MageAudio.UI(MageSound.PageTurn);
        var icon=new Rect(rect.x+12,rect.y+12,26,26);
        var sprite=index==0?MageUIArt.Icon("talent"):index==1||index==5?MageUIArt.Icon("grimoire"):null;
        if(sprite!=null)GUI.DrawTextureWithTexCoords(icon,sprite.texture,new Rect(sprite.rect.x/sprite.texture.width,sprite.rect.y/sprite.texture.height,sprite.rect.width/sprite.texture.width,sprite.rect.height/sprite.texture.height));
        else GUI.Label(icon,index==2?"F":index==3?"♪":"◈",glyph);
        return value;
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset()
    {
        if(skin!=null)Object.Destroy(skin);
        foreach(var texture in textures)if(texture!=null)Object.Destroy(texture);
        textures.Clear();skin=null;heading=subtitle=navigation=glyph=null;
    }
}
