using UnityEngine;
using UnityEngine.UI;

// Crisp beveled fills with optional charge divisions and a brief damage trail.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class MageResourceBar : MaskableGraphic
{
    public float Fraction { get; private set; }
    Color tint;
    int segments=1;
    float trail, trailDelay;
    bool damageTrail;

    public void SetState(float fraction,Color color,int divisions=1,bool showDamageTrail=false)
    {
        fraction=Mathf.Clamp01(fraction);divisions=Mathf.Clamp(divisions,1,30);
        if(Fraction==fraction && tint==color && segments==divisions && damageTrail==showDamageTrail)return;
        if(fraction<Fraction && showDamageTrail)trailDelay=.18f;
        Fraction=fraction;tint=color;segments=divisions;damageTrail=showDamageTrail;
        trail=showDamageTrail?Mathf.Max(trail,Fraction):Fraction;
        SetVerticesDirty();
    }
    void Update()
    {
        if(!damageTrail || trail<=Fraction || Time.deltaTime<=0)return;
        if(trailDelay>0){trailDelay-=Time.deltaTime;return;}
        trail=Mathf.MoveTowards(trail,Fraction,Time.deltaTime*.8f);SetVerticesDirty();
    }
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();var rect=GetPixelAdjustedRect();
        Quad(mesh,rect,new Color(.39f,.30f,.17f));
        var well=new Rect(rect.x+1,rect.y+1,Mathf.Max(0,rect.width-2),Mathf.Max(0,rect.height-2));
        Quad(mesh,well,new Color(.008f,.016f,.033f));
        float gap=segments>1?3:0;
        float width=(well.width-gap*(segments-1))/segments;
        for(int i=0;i<segments;i++)
        {
            var cell=new Rect(well.x+i*(width+gap),well.y,width,well.height);
            Quad(mesh,cell,Color.Lerp(tint,new Color(.018f,.028f,.045f),.85f));
            float amount=Mathf.Clamp01(Fraction*segments-i),echo=Mathf.Clamp01(trail*segments-i);
            if(damageTrail && echo>amount)Quad(mesh,new Rect(cell.x,cell.y,cell.width*echo,cell.height),new Color(.93f,.63f,.28f,.75f));
            if(amount<=0)continue;
            cell.width*=amount;
            Quad(mesh,cell,tint);
            Quad(mesh,new Rect(cell.x,cell.yMax-2,cell.width,Mathf.Min(2,cell.height)),Color.Lerp(tint,Color.white,.45f));
            Quad(mesh,new Rect(cell.x,cell.y,cell.width,1),Color.Lerp(tint,Color.black,.4f));
        }
    }
    void Quad(VertexHelper mesh,Rect rect,Color tint)
    {
        if(rect.width<=0 || rect.height<=0)return;
        int start=mesh.currentVertCount;tint*=color;
        mesh.AddVert(new Vector2(rect.xMin,rect.yMin),tint,Vector2.zero);
        mesh.AddVert(new Vector2(rect.xMin,rect.yMax),tint,Vector2.zero);
        mesh.AddVert(new Vector2(rect.xMax,rect.yMax),tint,Vector2.zero);
        mesh.AddVert(new Vector2(rect.xMax,rect.yMin),tint,Vector2.zero);
        mesh.AddTriangle(start,start+1,start+2);mesh.AddTriangle(start,start+2,start+3);
    }
}
