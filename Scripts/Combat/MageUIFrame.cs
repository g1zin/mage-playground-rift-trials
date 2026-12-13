using UnityEngine;
using UnityEngine.UI;

// Resolution-independent, flat fantasy ornament. No textures or per-frame allocations.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class MageUIFrame : MaskableGraphic
{
    public enum Style { Button, Portrait, Skill, Empty, Ultimate, HudRail, HudPanel }
    public Style FrameStyle { get; private set; }
    Color accent = new Color(.94f,.74f,.40f);
    bool emphasized, unavailable;
    float interaction;

    public void SetInteraction(float value)
    {
        if (Mathf.Approximately(interaction, value)) return;
        interaction = value;
        SetVerticesDirty();
    }

    public void SetStyle(Style style) { FrameStyle = style; SetVerticesDirty(); }

    public void SetState(Color school, bool selected = false, bool dimmed = false)
    {
        if(accent == school && emphasized == selected && unavailable == dimmed) return;
        accent = school; emphasized = selected; unavailable = dimmed; SetVerticesDirty();
    }

    public static MageUIFrame Attach(RectTransform panel, Style style, Color accent)
    {
        var obj = new GameObject("Ornamental frame", typeof(RectTransform), typeof(MageUIFrame));
        var rect = obj.GetComponent<RectTransform>(); rect.SetParent(panel,false);
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero; rect.SetAsFirstSibling();
        var frame = obj.GetComponent<MageUIFrame>(); frame.FrameStyle = style;
        frame.accent = accent; frame.raycastTarget = style == Style.Button || style == Style.Portrait;
        var image = panel.GetComponent<Image>(); if(image != null) image.enabled = false;
        var outline = panel.GetComponent<Outline>(); if(outline != null) outline.enabled = false;
        return frame;
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear(); var r = GetPixelAdjustedRect();
        if(FrameStyle==Style.HudRail)
        {
            // The action icons provide their own backgrounds; leave the world visible between them.
            var rail=new Color(accent.r,accent.g,accent.b,.55f);
            float middle=r.center.x,y=r.yMin+10;
            Line(vh,new Vector2(r.xMin+170,y),new Vector2(middle-10,y),1,rail);
            Line(vh,new Vector2(middle+10,y),new Vector2(r.xMax-170,y),1,rail);
            Diamond(vh,new Vector2(middle,y),3,rail);return;
        }
        if(FrameStyle==Style.HudPanel)
        {
            // Thin metal outline over a translucent well, reserved for small HUD readouts.
            Polygon(vh,r,6,new Color(.012f,.025f,.05f,.55f));
            var edge=new Color(accent.r,accent.g,accent.b,.6f);
            Line(vh,new Vector2(r.xMin+6,r.yMin),new Vector2(r.xMax-6,r.yMin),1,edge);
            Line(vh,new Vector2(r.xMin+6,r.yMax),new Vector2(r.xMax-6,r.yMax),1,edge);
            Line(vh,new Vector2(r.xMin,r.yMin+6),new Vector2(r.xMin,r.yMax-6),1,edge);
            Line(vh,new Vector2(r.xMax,r.yMin+6),new Vector2(r.xMax,r.yMax-6),1,edge);
            for(int x=0;x<2;x++)for(int y=0;y<2;y++)
            {
                float sx=x==0?1:-1,sy=y==0?1:-1;
                var p=new Vector2(x==0?r.xMin:r.xMax,y==0?r.yMin:r.yMax);
                Line(vh,p+new Vector2(sx*6,0),p+new Vector2(0,sy*6),1,edge);
            }
            return;
        }
        bool button = FrameStyle == Style.Button, portrait = FrameStyle == Style.Portrait;
        bool empty = FrameStyle == Style.Empty;
        float cut = button ? 13 : portrait ? 12 : 7;
        var gold = new Color(.78f,.58f,.28f,1);
        var border = empty || unavailable ? new Color(.32f,.38f,.46f,1) : gold;
        if(emphasized) border = Color.Lerp(new Color(1,.83f,.46f),accent,.42f);
        border = Color.Lerp(border, new Color(1,.86f,.48f), interaction);
        var dark = new Color(.025f,.043f,.073f,.98f);
        dark = Color.Lerp(dark, new Color(.22f,.14f,.065f,.98f), interaction);
        if (interaction > 0)
        {
            // Soft stepped halo follows the cut corners of the pixel-art frame.
            Polygon(vh, Inset(r,-7),cut+7,new Color(1,.66f,.20f,.07f*interaction));
            Polygon(vh, Inset(r,-4),cut+4,new Color(1,.76f,.30f,.12f*interaction));
            Polygon(vh, Inset(r,-2),cut+2,new Color(1,.85f,.46f,.22f*interaction));
        }
        Polygon(vh, r, cut, border);
        Polygon(vh, Inset(r,2), Mathf.Max(1,cut-1), new Color(.075f,.10f,.15f));
        Polygon(vh, Inset(r,4), Mathf.Max(1,cut-2), Color.Lerp(border,dark,.45f));
        Polygon(vh, Inset(r,5), Mathf.Max(1,cut-3), dark);
        // Discrete bevels keep the art crisp, including at smaller Game View sizes.
        Line(vh,new Vector2(r.xMin+cut+3,r.yMax-2),new Vector2(r.xMax-cut-3,r.yMax-2),1,Color.Lerp(border,Color.white,.3f));
        Color detail = empty || unavailable ? border : Color.Lerp(gold,accent,.6f);
        float arm = portrait ? 24 : button ? 17 : 12;
        for(int x=0;x<2;x++) for(int y=0;y<2;y++)
        {
            float sx = x==0?1:-1, sy = y==0?1:-1;
            var p = new Vector2(x==0?r.xMin+8:r.xMax-8, y==0?r.yMin+8:r.yMax-8);
            Line(vh,p+new Vector2(0,sy*arm),p+new Vector2(0,sy*4),2,detail);
            Line(vh,p+new Vector2(0,sy*4),p+new Vector2(sx*4,0),2,detail);
            Line(vh,p+new Vector2(sx*4,0),p+new Vector2(sx*arm,0),2,detail);
        }
        if(button)
        {
            // Side chevrons and the inset bottom jewel echo the reference buttons.
            for(int s=-1;s<=1;s+=2)
            {
                float edge = s<0?r.xMin+17:r.xMax-17;
                var p = new Vector2(edge,r.center.y);
                Line(vh,p+new Vector2(-s*4,-5),p+new Vector2(s*1,0),1,detail);
                Line(vh,p+new Vector2(s*1,0),p+new Vector2(-s*4,5),1,detail);
            }
        }
        if(button || portrait || FrameStyle == Style.Ultimate)
        {
            var p = new Vector2(r.center.x,r.yMin+4);
            Diamond(vh,p,5,border); Diamond(vh,p,2,dark);
            if(portrait || FrameStyle == Style.Ultimate)
            {
                var top = new Vector2(r.center.x,r.yMax-5);
                Diamond(vh,top,5,detail); Diamond(vh,top,2,dark);
            }
        }
        if(FrameStyle == Style.Skill || FrameStyle == Style.Ultimate)
        {
            // The artwork occupies the entire slot inside the ornament.
            var well = Inset(r,7);
            Polygon(vh,well,5,Color.Lerp(detail,dark,unavailable?.65f:.3f));
            Polygon(vh,Inset(well,1),4,new Color(.012f,.024f,.045f,1));
        }
    }

    static Rect Inset(Rect r, float v) => new Rect(r.x+v,r.y+v,r.width-2*v,r.height-2*v);
    void Vertex(VertexHelper vh, Vector2 p, Color tint)
    {
        vh.AddVert(p,tint*color,Vector2.zero);
    }
    void Polygon(VertexHelper vh, Rect r, float cut, Color tint)
    {
        int start=vh.currentVertCount;
        Vertex(vh,new Vector2(r.xMin+cut,r.yMin),tint); Vertex(vh,new Vector2(r.xMax-cut,r.yMin),tint);
        Vertex(vh,new Vector2(r.xMax,r.yMin+cut),tint); Vertex(vh,new Vector2(r.xMax,r.yMax-cut),tint);
        Vertex(vh,new Vector2(r.xMax-cut,r.yMax),tint); Vertex(vh,new Vector2(r.xMin+cut,r.yMax),tint);
        Vertex(vh,new Vector2(r.xMin,r.yMax-cut),tint); Vertex(vh,new Vector2(r.xMin,r.yMin+cut),tint);
        for(int i=1;i<7;i++) vh.AddTriangle(start,start+i,start+i+1);
    }
    void Line(VertexHelper vh, Vector2 a, Vector2 b, float width, Color tint)
    {
        int start=vh.currentVertCount; var n=new Vector2(-(b-a).y,(b-a).x).normalized*width*.5f;
        Vertex(vh,a-n,tint); Vertex(vh,a+n,tint); Vertex(vh,b+n,tint); Vertex(vh,b-n,tint);
        vh.AddTriangle(start,start+1,start+2); vh.AddTriangle(start,start+2,start+3);
    }
    void Diamond(VertexHelper vh, Vector2 p, float size, Color tint)
    {
        int start=vh.currentVertCount;
        Vertex(vh,p+Vector2.up*size,tint); Vertex(vh,p+Vector2.right*size,tint);
        Vertex(vh,p+Vector2.down*size,tint); Vertex(vh,p+Vector2.left*size,tint);
        vh.AddTriangle(start,start+1,start+2); vh.AddTriangle(start,start+2,start+3);
    }
}
