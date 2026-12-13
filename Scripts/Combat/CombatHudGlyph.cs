using UnityEngine;
using UnityEngine.UI;

[ExecuteAlways]
[RequireComponent(typeof(CanvasRenderer))]
public sealed class CombatHudGlyph : Graphic
{
    public enum Symbol { Fire, Ice, Shield, Wall, Gust, Roots, Blink, Arcane }
    public Symbol symbol;
    private Sprite artwork;
    private Color artworkTint = Color.white;
    public Sprite Artwork
    {
        get => artwork;
        set { if (artwork == value) return; artwork = value; SetAllDirty(); }
    }
    public Color ArtworkTint
    {
        get => artworkTint;
        set { if (artworkTint == value) return; artworkTint = value; SetVerticesDirty(); }
    }
    public override Texture mainTexture => artwork != null ? artwork.texture : base.mainTexture;
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if (artwork != null)
        {
            var bounds = rectTransform.rect; var source = artwork.rect;
            float scale = Mathf.Min(bounds.width / source.width, bounds.height / source.height);
            var half = source.size * scale * .5f; var center = bounds.center;
            float x0 = source.xMin / artwork.texture.width, x1 = source.xMax / artwork.texture.width;
            float y0 = source.yMin / artwork.texture.height, y1 = source.yMax / artwork.texture.height;
            var tint = artworkTint; tint.a *= color.a;
            mesh.AddVert(center + new Vector2(-half.x,-half.y),tint,new Vector2(x0,y0));
            mesh.AddVert(center + new Vector2(-half.x,half.y),tint,new Vector2(x0,y1));
            mesh.AddVert(center + new Vector2(half.x,half.y),tint,new Vector2(x1,y1));
            mesh.AddVert(center + new Vector2(half.x,-half.y),tint,new Vector2(x1,y0));
            mesh.AddTriangle(0,1,2); mesh.AddTriangle(2,3,0); return;
        }
        Vector2[] points = symbol == Symbol.Fire ? new[] {
            new Vector2(0,-0.9f), new Vector2(-0.65f,-0.5f), new Vector2(-0.7f,0.05f),
            new Vector2(-0.3f,-0.1f), new Vector2(-0.35f,0.45f), new Vector2(0.15f,1f),
            new Vector2(0.2f,0.2f), new Vector2(0.55f,0.5f), new Vector2(0.7f,-0.25f), new Vector2(0.45f,-0.7f) }
            : symbol == Symbol.Ice ? new[] { new Vector2(0,1), new Vector2(0.6f,0.2f), new Vector2(0.45f,-0.65f), new Vector2(0,-1), new Vector2(-0.45f,-0.65f), new Vector2(-0.6f,0.2f) }
            : new[] { new Vector2(0,0.95f), new Vector2(0.8f,0.65f), new Vector2(0.65f,-0.25f), new Vector2(0,-1), new Vector2(-0.65f,-0.25f), new Vector2(-0.8f,0.65f) };
        Rect rect = rectTransform.rect;
        if (symbol == Symbol.Arcane) points = new[] { new Vector2(0,1),new Vector2(.28f,.3f),new Vector2(.75f,.15f),new Vector2(.3f,-.2f),new Vector2(0,-1),new Vector2(-.3f,-.2f),new Vector2(-.75f,.15f),new Vector2(-.28f,.3f) };
        if (symbol == Symbol.Wall) points = new[] { new Vector2(-0.9f,-0.8f),new Vector2(-0.9f,0.8f),new Vector2(-0.3f,0.8f),new Vector2(-0.3f,0.5f),new Vector2(0.3f,0.5f),new Vector2(0.3f,0.8f),new Vector2(0.9f,0.8f),new Vector2(0.9f,-0.8f) };
        if (symbol == Symbol.Gust) points = new[] { new Vector2(-0.9f,-0.4f),new Vector2(-0.6f,0.65f),new Vector2(0.2f,0.9f),new Vector2(0.85f,0.35f),new Vector2(0.7f,-0.65f),new Vector2(-0.2f,-0.85f) };
        if (symbol == Symbol.Roots) points = new[] { new Vector2(0,1),new Vector2(0.25f,0.15f),new Vector2(0.9f,-0.7f),new Vector2(0.2f,-0.35f),new Vector2(0,-1),new Vector2(-0.2f,-0.35f),new Vector2(-0.9f,-0.7f),new Vector2(-0.25f,0.15f) };
        if (symbol == Symbol.Blink) points = new[] { new Vector2(0,1),new Vector2(0.2f,0.2f),new Vector2(1,0),new Vector2(0.2f,-0.2f),new Vector2(0,-1),new Vector2(-0.2f,-0.2f),new Vector2(-1,0),new Vector2(-0.2f,0.2f) };
        mesh.AddVert(rect.center, color, Vector2.zero);
        for (int i = 0; i < points.Length; i++)
            mesh.AddVert(rect.center + Vector2.Scale(points[i], rect.size * 0.5f), color, Vector2.zero);
        for (int i = 0; i < points.Length; i++) mesh.AddTriangle(0, i + 1, (i + 1) % points.Length + 1);
    }
}
