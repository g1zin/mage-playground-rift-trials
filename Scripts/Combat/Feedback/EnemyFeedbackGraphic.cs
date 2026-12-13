using UnityEngine;
using UnityEngine.UI;

// Pixel glyphs built from quads, sharing the standard UI material/white texture.
// Movement/fade uses transforms/CanvasRenderer; the digit mesh changes only on damage.
public sealed class EnemyDamageNumberGraphic : MaskableGraphic
{
    static readonly int[] Glyphs = {0b111_101_101_101_111,0b010_110_010_010_111,0b111_001_111_100_111,
        0b111_001_111_001_111,0b101_101_111_001_001,0b111_100_111_001_111,0b111_100_111_101_111,
        0b111_001_010_010_010,0b111_101_111_101_111,0b111_101_111_001_111};
    string digits="";
    public void SetDigits(string value) { if(digits==value)return;digits=value;SetVerticesDirty(); }
    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();float width=digits.Length*8-2,start=-width*.5f;
        Draw(vh,start+1,-1,new Color32(20,12,18,255)); Draw(vh,start,0,new Color32(255,225,165,255));
    }
    void Draw(VertexHelper vh,float start,float yOffset,Color32 tint)
    {
        for(int i=0;i<digits.Length;i++)
        {
            char c=digits[i];if(c=='.'){Quad(vh,start+i*8, yOffset,2,2,tint);continue;}
            if(c<'0'||c>'9')continue;int bits=Glyphs[c-'0'];
            for(int row=0;row<5;row++)for(int col=0;col<3;col++)
                if((bits&(1<<((4-row)*3+2-col)))!=0)Quad(vh,start+i*8+col*2,yOffset+(4-row)*2,2,2,tint);
        }
    }
    internal static void Quad(VertexHelper vh,float x,float y,float width,float height,Color32 tint)
    {
        int index=vh.currentVertCount;
        vh.AddVert(new Vector3(x,y),tint,Vector2.zero);vh.AddVert(new Vector3(x,y+height),tint,Vector2.zero);
        vh.AddVert(new Vector3(x+width,y+height),tint,Vector2.zero);vh.AddVert(new Vector3(x+width,y),tint,Vector2.zero);
        vh.AddTriangle(index,index+1,index+2);vh.AddTriangle(index,index+2,index+3);
    }
}

public sealed class EnemyHealthBarGraphic : MaskableGraphic
{
    int fill=36;
    public void SetHealth(float fraction) { int value=Mathf.Clamp(Mathf.CeilToInt(fraction*36),0,36);if(value==fill)return;fill=value;SetVerticesDirty(); }
    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();EnemyDamageNumberGraphic.Quad(vh,-20,-3,40,6,new Color32(21,20,29,235));
        EnemyDamageNumberGraphic.Quad(vh,-19,-2,38,4,new Color32(92,71,60,255));
        EnemyDamageNumberGraphic.Quad(vh,-18,-1,36,2,new Color32(45,24,31,255));
        if(fill>0)EnemyDamageNumberGraphic.Quad(vh,-18,-1,fill,2,new Color32(174,58,58,255));
    }
}
