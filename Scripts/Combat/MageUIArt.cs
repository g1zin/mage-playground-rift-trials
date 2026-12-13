using System.Collections.Generic;
using UnityEngine;

// Shared artwork. Labels, bindings, ranks and gameplay remain live UI.
public static class MageUIArt
{
    public const string ResourceRoot = "UI/PixelCartoon/";
    public static readonly string[] IconIds = {
        "firebolt", "ice-spike", "arcane-bolt", "grasping-roots", "wind-gust", "blink-step",
        "stone-wall", "magic-shield", "fire-dragon", "ice-prison", "chain-lightning", "gravity-well",
        "arcane-vortex", "meteor", "blizzard", "rift-beam", "health-potion", "stamina",
        "school-fire", "school-frost", "school-arcane", "talent", "grimoire", "portal"
    };
    static readonly Dictionary<string, Sprite> icons = new Dictionary<string, Sprite>();
    static Texture2D atlas;
    public static Sprite Background => Resources.Load<Sprite>(ResourceRoot + "MenuBackground");
    public static Sprite Logo => Resources.Load<Sprite>("UI/Branding/LogoTransparent");
    public static Sprite Portrait(MageSchool school) => Resources.Load<Sprite>(ResourceRoot + "Portrait" + school);
    public static Sprite Ultimate(MageSchool school) => Icon(school == MageSchool.Fire ? "meteor" : school == MageSchool.Frost ? "blizzard" : "rift-beam");
    public static Sprite Symbol(CombatHudGlyph.Symbol symbol) => Icon(symbol == CombatHudGlyph.Symbol.Fire ? "firebolt" :
        symbol == CombatHudGlyph.Symbol.Ice ? "ice-spike" : symbol == CombatHudGlyph.Symbol.Shield ? "magic-shield" :
        symbol == CombatHudGlyph.Symbol.Wall ? "stone-wall" : symbol == CombatHudGlyph.Symbol.Gust ? "wind-gust" :
        symbol == CombatHudGlyph.Symbol.Roots ? "grasping-roots" : symbol == CombatHudGlyph.Symbol.Blink ? "blink-step" : "arcane-bolt");
    public static Sprite Icon(string id)
    {
        if (id == "thorn-spear") id = "grasping-roots"; // Shared thorn artwork; no new image was generated.
        if (string.IsNullOrEmpty(id)) return null;
        if (icons.TryGetValue(id, out var sprite)) return sprite;
        if (atlas == null) atlas = Resources.Load<Texture2D>(ResourceRoot + "Icons");
        if (atlas == null) return null;
        int index = System.Array.IndexOf(IconIds, id); if (index < 0) return null;
        sprite = Sprite.Create(atlas, IconRect(index), new Vector2(.5f,.5f), 100, 0, SpriteMeshType.FullRect);
        sprite.name = id; sprite.hideFlags = HideFlags.DontSave; icons.Add(id, sprite); return sprite;
    }
    public static Rect IconRect(int index)
    {
        // Hand-checked row separators: the generated sheet is not a uniform grid.
        int[] rows = { 0, 292, 557, 806, 1024 };
        int row = index / 6;
        return new Rect(index % 6 * 256, 1024 - rows[row + 1], 256, rows[row + 1] - rows[row]);
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset()
    {
        foreach (var sprite in icons.Values) if (sprite != null) Object.Destroy(sprite);
        icons.Clear(); atlas = null;
    }
}
