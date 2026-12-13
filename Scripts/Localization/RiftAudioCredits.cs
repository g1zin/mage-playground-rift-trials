// Localized prose; authors, work titles, licenses and URLs are preserved in the tables.
public static class RiftAudioCredits
{
    static readonly string[] Keys={"guidecredits.audio_credits_rift","guidecredits.fantasy_sound_effects_library_little_robot_sound_factory_https_www_littlerobotsoundfactory_com","guidecredits.80_cc0_rpg_sfx_rubberduck_https_opengameart_org_content_80_cc0_rpg","guidecredits.impact_sounds_kenney_https_kenney_nl_assets_impact_sounds_cc0_1_0","guidecredits.ambient_bird_sounds_isaiah658_https_opengameart_org_content_ambient_bird_sounds_cc0","guidecredits.grunts_of_male_death_and_pain_thebardofblasphemy_https_opengameart_org_content_grunts","guidecredits.menu_mystical_enigmatic_background_music_cleyton_kauffman_https_soundcloud_com_cleytonkauffman_https","guidecredits.exploration_iremos_forest_theme_loop_beardalaxy_https_opengameart_org_content_iremos_forest","guidecredits.combat_hope_orchestral_battle_music_mintodog_https_opengameart_org_content_hopeorchestral_battle","guidecredits.cc0_license_https_creativecommons_org_publicdomain_zero_1_0_sources_verified_on"};
    static readonly string[] cached=new string[2];
    public static string Contents { get { int lang=RiftText.IsEnglish?1:0; return cached[lang]??(cached[lang]=string.Join("\n\n",RiftText.List(Keys))+"\n"); } }
}
