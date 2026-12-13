using UnityEngine;
using UnityEngine.UI;

// Faceted glass and a clipped liquid level, built as UI geometry at any resolution.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class MageResourceOrb : MaskableGraphic
{
    public float Fraction { get; private set; }
    Color liquid;
    float nextRipple;
    public void SetState(float fraction,Color tint)
    {
        fraction=Mathf.Clamp01(fraction);
        if(Fraction==fraction && liquid==tint)return;
        Fraction=fraction;liquid=tint;SetVerticesDirty();
    }
    void Update()
    {
        if(Fraction<=0 || Fraction>=1 || Time.time<nextRipple)return;
        nextRipple=Time.time+.08f;SetVerticesDirty();
    }
    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();var rect=GetPixelAdjustedRect();var c=rect.center;
        float r=Mathf.Min(rect.width,rect.height)*.5f;
        Disc(vh,c,r,new Color(.015f,.022f,.04f));
        Disc(vh,c,r-2,new Color(.60f,.42f,.18f));
        Disc(vh,c,r-5,new Color(.98f,.78f,.41f));
        Disc(vh,c,r-8,new Color(.13f,.15f,.22f));
        Disc(vh,c,r-11,new Color(.027f,.038f,.085f));
        float inside=r-13,fill=Mathf.Lerp(-inside,inside,Fraction);
        for(float y=-inside;y<fill;y+=2)
        {
            float top=Mathf.Min(y+2,fill);
            float half=Mathf.Sqrt(Mathf.Max(0,inside*inside-Mathf.Max(y*y,top*top)));
            // Quantized shading gives the liquid a rounded, gem-like pixel finish.
            for(int column=0;column<12;column++)
            {
                float width=half*2/12,x=-half+column*width;
                float u=(x+width*.5f)/inside,v=(y+top)*.5f/inside;
                float light=Mathf.Sqrt(Mathf.Max(0,1-u*u-v*v));
                float shade=.28f+Mathf.Floor(light*7)/7*.8f;
                var tint=new Color(liquid.r*shade,liquid.g*shade,liquid.b*shade,1);
                Quad(vh,new Rect(c.x+x,c.y+y,width,top-y),tint);
            }
        }
        if(Fraction>0 && Fraction<1)
        {
            float half=Mathf.Sqrt(Mathf.Max(0,inside*inside-fill*fill));
            for(int i=0;i<16;i++)
            {
                float x=Mathf.Lerp(-half,half,i/16f),width=half*2/16;
                float wave=Mathf.Sin(i*.7f+Time.time*1.5f)*.8f;
                Quad(vh,new Rect(c.x+x,c.y+fill+wave-1,width,1.5f),Color.Lerp(liquid,Color.white,.5f));
            }
        }
        // Small angular glints keep the finish cartoon/pixel-art rather than realistic.
        Disc(vh,c+new Vector2(-inside*.37f,inside*.44f),inside*.16f,new Color(1,1,1,.18f),6);
        Disc(vh,c+new Vector2(-inside*.53f,inside*.16f),inside*.07f,new Color(1,1,1,.15f),4);
        for(int i=0;i<8;i++)
        {
            float angle=i*Mathf.PI/4;
            var p=c+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*(r-5);
            Disc(vh,p,3.2f,new Color(.20f,.14f,.10f),4);
            Disc(vh,p,1.5f,MageUITheme.Gold,4);
        }
        // The upper rune and side fittings echo the existing gold skill frames.
        Disc(vh,c+Vector2.up*(r-7),7,new Color(.33f,.21f,.10f),4);
        Disc(vh,c+Vector2.up*(r-7),4,MageUITheme.Gold,4);
        for(int side=-1;side<=1;side+=2)
        {
            var p=c+Vector2.right*side*(r-5);
            Quad(vh,new Rect(p.x-3,p.y-16,6,32),new Color(.54f,.38f,.17f));
            Quad(vh,new Rect(p.x-1,p.y-12,2,24),MageUITheme.Gold);
        }
    }
    void Disc(VertexHelper vh,Vector2 center,float radius,Color tint,int sides=24)
    {
        if(radius<=0)return;
        int start=vh.currentVertCount;vh.AddVert(center,tint*color,Vector2.zero);
        for(int i=0;i<=sides;i++)
        {
            float angle=i*Mathf.PI*2/sides;
            vh.AddVert(center+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*radius,tint*color,Vector2.zero);
            if(i>0)vh.AddTriangle(start,start+i,start+i+1);
        }
    }
    void Quad(VertexHelper vh,Rect r,Color tint)
    {
        int start=vh.currentVertCount;tint*=color;
        vh.AddVert(new Vector2(r.xMin,r.yMin),tint,Vector2.zero);vh.AddVert(new Vector2(r.xMin,r.yMax),tint,Vector2.zero);
        vh.AddVert(new Vector2(r.xMax,r.yMax),tint,Vector2.zero);vh.AddVert(new Vector2(r.xMax,r.yMin),tint,Vector2.zero);
        vh.AddTriangle(start,start+1,start+2);vh.AddTriangle(start,start+2,start+3);
    }
}
