using UnityEngine;

public static class MageUITheme
{
    public static readonly Color Panel=new Color(.025f,.038f,.064f,.94f);
    public static readonly Color Gold=new Color(.94f,.74f,.40f);
    public static readonly Color Muted=new Color(.70f,.76f,.84f);
    static GUISkin skin;
    static Texture2D normal,hover,selected;
    public static GUISkin Skin
    {
        get
        {
            if(skin!=null) return skin;
            skin=Object.Instantiate(GUI.skin); skin.name="Mage menu skin"; skin.hideFlags=HideFlags.HideAndDontSave;
            normal=Texture(new Color(.10f,.15f,.22f)); hover=Texture(new Color(.20f,.27f,.36f)); selected=Texture(new Color(.30f,.24f,.15f));
            skin.label.fontSize=16; skin.label.normal.textColor=new Color(.90f,.93f,.97f); skin.label.wordWrap=true;
            skin.label.padding=new RectOffset(6,6,4,4);
            foreach(var style in new[]{skin.button})
            {
                style.fontSize=16; style.normal.textColor=Color.white; style.hover.textColor=Gold; style.focused.textColor=Gold;
                style.normal.background=normal; style.hover.background=hover; style.focused.background=hover;
                style.active.background=selected; style.onNormal.background=selected; style.onHover.background=hover; style.onFocused.background=selected;
                style.onNormal.textColor=Gold; style.padding=new RectOffset(12,12,7,7); style.wordWrap=true;
            }
            skin.toggle.fontSize=16; skin.toggle.normal.textColor=Color.white; skin.toggle.onNormal.textColor=Gold;
            skin.window.normal.background=Texture(Panel); skin.window.padding=new RectOffset(22,22,16,16);
            skin.box.normal.background=normal; skin.box.padding=new RectOffset(12,12,10,10);
            return skin;
        }
    }
    static Texture2D Texture(Color color)
    {
        var texture=new Texture2D(1,1){hideFlags=HideFlags.HideAndDontSave}; texture.SetPixel(0,0,color); texture.Apply(); return texture;
    }
    public static string School(MageSchool school)=>school==MageSchool.Fire?RiftText.Get("school.fire.name"):school==MageSchool.Frost?RiftText.Get("school.frost.name"):RiftText.Get("school.arcane.name");
    public static string Caption(string value) => RiftText.Content(value);
    public static string Description(string value) => RiftText.Content(value);
}
