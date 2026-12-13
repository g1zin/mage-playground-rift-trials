using UnityEngine;

// One source for the optional guide in the menu and the paused game.
public static class MageGameGuide
{
    
    private static readonly string[] TitlesKeys = { "guidecredits.schools_of_magic", "guidecredits.learning_and_progression", "guidecredits.abilities_and_controls", "guidecredits.your_journey", "guidecredits.audio_credits", "guidecredits.music_and_recordings" };
    public static string[] Titles => RiftText.List(TitlesKeys);
    
    private static readonly string[] PagesKeys = {
        "guidecredits.choose_fire_ice_or_arcane_each_school_determines_your_mage_s_appearance",
        "guidecredits.fight_enemies_to_reach_level_99_and_earn_one_point_per_level",
        "guidecredits.the_three_common_slots_are_free_for_your_spells_magic_shield_r",
        "guidecredits.before_setting_out_choose_whether_to_explore_by_day_or_at_night",
        "guidecredits.fantasy_sound_effects_library_little_robot_sound_factory_www_littlerobotsoundfactory_com_license",
        "guidecredits.menu_mystical_enigmatic_background_music_cleyton_kauffman_soundcloud_com_cleytonkauffman_exploration_iremos"
    };
    public static string[] Pages => RiftText.List(PagesKeys);
    public static string Page(int page)
    {
        if(page!=2)return Pages[page];
        var hotkeys=Object.FindAnyObjectByType<PlayerSlotHotkeys>();
        return string.Format(RiftText.Culture,Pages[page],PlayerPauseMenu.BindingLabel(hotkeys?.Shield,"R"),PlayerPauseMenu.BindingLabel(hotkeys?.Blink,"E"));
    }

    public static void DrawPaused(ref int page)
    {
        var heading = new GUIStyle(GUI.skin.label) { fontSize = 22, wordWrap = true };
        var body = new GUIStyle(GUI.skin.label) { fontSize = 18, wordWrap = true };
        GUILayout.Label(Titles[page], heading);
        GUILayout.Space(12);
        GUILayout.Label(Page(page), body);
        GUILayout.Space(20);
        GUILayout.BeginHorizontal();
        if(GUILayout.Button(RiftText.Get("guidecredits.previous"), GUILayout.Height(34)))page=(page+Titles.Length-1)%Titles.Length;
        GUILayout.Label((page+1)+" / "+Titles.Length, new GUIStyle(GUI.skin.label) { alignment=TextAnchor.MiddleCenter });
        if(GUILayout.Button(RiftText.Get("guidecredits.next"), GUILayout.Height(34)))page=(page+1)%Titles.Length;
        GUILayout.EndHorizontal();
    }
}
