using UnityEngine;
using UnityEngine.UI;

// Shared icon-first HUD treatment. The overlay never captures gameplay input.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class MageSkillSlot : MaskableGraphic
{
    public const float Size = 72, IconSize = 56, Gap = 4, Bottom = 28;
    public const float RowWidth = Size * 8 + Gap * 7;
    public const float DefenseSize = 52;
    public static Vector2 Position(int index) => new Vector2((index - 3.5f) * (Size + Gap), Bottom);
    public static Vector2 DefensePosition(int index) => new Vector2(RowWidth*.5f-DefenseSize*.5f-(1-index)*(DefenseSize+Gap), Bottom+Size+20);
    public bool IsDefenseSlot { get; private set; }
    Text counter, hotkey;
    RectTransform badge;
    float cooldown;
    bool locked, empty;

    public static MageSkillSlot Create(RectTransform slot, Graphic icon, Text key, Text status, float size = Size)
    {
        slot.sizeDelta = new Vector2(size,size);
        float iconSize = size-16;
        foreach(var text in slot.GetComponentsInChildren<Text>(true))
            if(text!=key && text!=status) text.gameObject.SetActive(false);
        if(icon!=null)
        {
            var rect=icon.rectTransform;
            rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(.5f,.5f);
            rect.anchoredPosition=Vector2.zero; rect.sizeDelta=new Vector2(iconSize,iconSize);
        }
        var obj=new GameObject("Skill overlay",typeof(RectTransform),typeof(MageSkillSlot));
        var overlay=obj.GetComponent<MageSkillSlot>(); var bounds=overlay.rectTransform;
        bounds.SetParent(slot,false); bounds.anchorMin=Vector2.zero; bounds.anchorMax=Vector2.one;
        bounds.offsetMin=Vector2.one*8; bounds.offsetMax=-Vector2.one*8;
        overlay.raycastTarget=false; overlay.counter=status; overlay.hotkey=key; overlay.IsDefenseSlot=size<Size;
        status.transform.SetAsLastSibling();
        var statusRect=status.rectTransform; statusRect.anchorMin=statusRect.anchorMax=statusRect.pivot=new Vector2(.5f,.5f);
        statusRect.anchoredPosition=Vector2.zero; statusRect.sizeDelta=new Vector2(iconSize,36);
        status.alignment=TextAnchor.MiddleCenter; status.fontSize=22;status.fontStyle=FontStyle.Bold;
        status.raycastTarget=false; status.color=Color.white; status.text="";
        var outline=status.gameObject.AddComponent<Outline>(); outline.effectColor=new Color(0,0,0,.9f);outline.effectDistance=new Vector2(1,-1);
        var badge=MageUI.Panel(slot,"Hotkey badge",Vector2.zero,new Vector2(30,19),new Color(.016f,.025f,.043f,.96f));
        badge.anchorMin=badge.anchorMax=badge.pivot=Vector2.one;badge.anchoredPosition=new Vector2(-6,-6);
        badge.GetComponent<Image>().raycastTarget=false;
        key.rectTransform.SetParent(badge,false);key.rectTransform.anchorMin=Vector2.zero;key.rectTransform.anchorMax=Vector2.one;
        key.rectTransform.offsetMin=key.rectTransform.offsetMax=Vector2.zero;
        key.alignment=TextAnchor.MiddleCenter; key.fontSize=size<Size?10:12;key.color=new Color(1,.9f,.69f);key.fontStyle=FontStyle.Bold;
        key.resizeTextForBestFit=true;key.resizeTextMinSize=9;key.resizeTextMaxSize=size<Size?10:12;
        overlay.badge=badge;
        return overlay;
    }

    public void SetState(float remaining=0, float duration=1, bool isLocked=false, bool isEmpty=false, string action=null, string unlockLevel=null)
    {
        float fraction=!isLocked&&!isEmpty&&action==null?Mathf.Clamp01(remaining/Mathf.Max(.1f,duration)):0;
        if(cooldown!=fraction||locked!=isLocked||empty!=isEmpty)
        { cooldown=fraction;locked=isLocked;empty=isEmpty;SetVerticesDirty(); }
        counter.fontSize=isLocked?12:IsDefenseSlot?16:22;
        counter.rectTransform.anchoredPosition=isLocked?new Vector2(0,-17):Vector2.zero;
        counter.color=Color.white;
        counter.text=isLocked?(unlockLevel??""):isEmpty?"":action!=null?(action.EndsWith("%")||action.Contains("/")?action:""):
            remaining>.01f?FormatCooldown(remaining):"";
    }

    static string FormatCooldown(float value)
    {
        int seconds=Mathf.CeilToInt(value);
        return value>=60?seconds/60+":"+(seconds%60).ToString("00"):value>=1?seconds.ToString():value.ToString("0.0",RiftText.Culture);
    }
    void LateUpdate()
    {
        if(badge!=null)badge.sizeDelta=new Vector2(Mathf.Clamp(hotkey.preferredWidth+10,24,IsDefenseSlot?40:70),IsDefenseSlot?15:19);
    }
    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear(); var r=GetPixelAdjustedRect(); var c=r.center;
        if(locked)
        {
            Quad(vh,r,new Color(0,.01f,.025f,.46f));
            var metal=new Color(.72f,.77f,.83f,1);
            Quad(vh,new Rect(c.x-8,c.y-6,16,13),metal);
            Quad(vh,new Rect(c.x-6,c.y+7,3,7),metal);Quad(vh,new Rect(c.x+3,c.y+7,3,7),metal);
            Quad(vh,new Rect(c.x-3,c.y+12,6,3),metal);
            Quad(vh,new Rect(c.x-1,c.y-2,2,5),new Color(.04f,.06f,.09f,1));
        }
        else if(empty)
        {
            var muted=new Color(.36f,.42f,.51f,.7f);
            Quad(vh,new Rect(c.x-6,c.y-1,12,2),muted);Quad(vh,new Rect(c.x-1,c.y-6,2,12),muted);
        }
        else if(cooldown>0)
        {
            // Clockwise square radial wipe, starting at twelve o'clock.
            int steps=Mathf.CeilToInt(cooldown*72);
            var shade=new Color(.005f,.01f,.02f,.65f);
            for(int i=0;i<steps;i++)
            {
                int start=vh.currentVertCount;
                vh.AddVert(c,shade,Vector2.zero);
                vh.AddVert(Edge(r,Mathf.Min(i/72f,cooldown)),shade,Vector2.zero);
                vh.AddVert(Edge(r,Mathf.Min((i+1)/72f,cooldown)),shade,Vector2.zero);
                vh.AddTriangle(start,start+1,start+2);
            }
        }
    }
    static Vector2 Edge(Rect rect,float turn)
    {
        float angle=turn*Mathf.PI*2;var d=new Vector2(Mathf.Sin(angle),Mathf.Cos(angle));
        float scale=Mathf.Min(rect.width*.5f/Mathf.Max(.0001f,Mathf.Abs(d.x)),rect.height*.5f/Mathf.Max(.0001f,Mathf.Abs(d.y)));
        return rect.center+d*scale;
    }
    static void Quad(VertexHelper vh,Rect r,Color tint)
    {
        int i=vh.currentVertCount;
        vh.AddVert(new Vector2(r.xMin,r.yMin),tint,Vector2.zero);vh.AddVert(new Vector2(r.xMin,r.yMax),tint,Vector2.zero);
        vh.AddVert(new Vector2(r.xMax,r.yMax),tint,Vector2.zero);vh.AddVert(new Vector2(r.xMax,r.yMin),tint,Vector2.zero);
        vh.AddTriangle(i,i+1,i+2);vh.AddTriangle(i,i+2,i+3);
    }
}
