using UnityEngine;

public enum EnemyHealthBarMode { Automatic, Always, Off }

public static class EnemyFeedbackSettings
{
    public const string PreferenceKey = "Mage.Combat.EnemyHealthBars.v1";
    public static EnemyHealthBarMode HealthBars => (EnemyHealthBarMode)Mathf.Clamp(PlayerPrefs.GetInt(PreferenceKey,0),0,2);
    public static void SetHealthBars(EnemyHealthBarMode mode)
    {
        int value=Mathf.Clamp((int)mode,0,2);if((int)HealthBars==value)return;
        PlayerPrefs.SetInt(PreferenceKey,value);PlayerPrefs.Save();
    }
    public static void Draw()
    {
        GUILayout.Space(14);GUILayout.Label(RiftText.Get("interface.enemy_health_bars"));
        var current=HealthBars;
        if(GUILayout.Toggle(current==EnemyHealthBarMode.Automatic,RiftText.Get("interface.automatic"),GUILayout.Height(30))&&current!=EnemyHealthBarMode.Automatic)SetHealthBars(EnemyHealthBarMode.Automatic);
        if(GUILayout.Toggle(current==EnemyHealthBarMode.Always,RiftText.Get("interface.always_visible"),GUILayout.Height(30))&&current!=EnemyHealthBarMode.Always)SetHealthBars(EnemyHealthBarMode.Always);
        if(GUILayout.Toggle(current==EnemyHealthBarMode.Off,RiftText.Get("interface.disabled"),GUILayout.Height(30))&&current!=EnemyHealthBarMode.Off)SetHealthBars(EnemyHealthBarMode.Off);
        GUILayout.Label(RiftText.Get("interface.based_on_distance_and_visibility_damage_numbers_remain_independent"));
    }
}
