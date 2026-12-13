using System;
using UnityEngine;

// Store asset names rather than Unity instance IDs, which change after restarting the game.
[Serializable]
public sealed class MageCheckpointData
{
    public int version = 1;
    public string scene;
    public MageRunSnapshot state;
    public Vector3 position;
    public float yaw;
    public MageTimeOfDay timeOfDay;
    public string hat, shoulders;
    public string[] defeatedBosses = Array.Empty<string>();
    public string[] collectedEquipment = Array.Empty<string>();
    public Vector3[] groundPotions = Array.Empty<Vector3>();
}

public static class MageCheckpointSave
{
    public const string PreferenceKey = "Mage.Run.Checkpoint.v1";
    public static bool TryRead(out MageCheckpointData checkpoint)
    {
        checkpoint = null;
        if (!PlayerPrefs.HasKey(PreferenceKey)) return false;
        try
        {
            var saved = JsonUtility.FromJson<MageCheckpointData>(PlayerPrefs.GetString(PreferenceKey));
            if (saved == null || saved.version != 1 || saved.state == null ||
                !Guid.TryParseExact(saved.state.runId, "N", out _) || !Enum.IsDefined(typeof(MageSchool), saved.state.school) ||
                !Enum.IsDefined(typeof(MageTimeOfDay), saved.timeOfDay) ||
                saved.scene != PlayerRunSession.ExplorationScene && saved.scene != PlayerRunSession.ArenaScene ||
                !Finite(saved.position.x) || !Finite(saved.position.y) || !Finite(saved.position.z) || !Finite(saved.yaw) ||
                saved.defeatedBosses == null || saved.collectedEquipment == null || saved.groundPotions == null) return false;
            // Unity JSON represents missing string values as empty strings. Existing
            // loadout/fusion validation deliberately uses null for vacant slots.
            saved.state.fusion = string.IsNullOrEmpty(saved.state.fusion) ? null : saved.state.fusion;
            saved.state.secondary = string.IsNullOrEmpty(saved.state.secondary) ? null : saved.state.secondary;
            if (saved.state.common != null)
                for (int i = 0; i < saved.state.common.Length; i++)
                    if (string.IsNullOrEmpty(saved.state.common[i]) || PlayerAbilityLoadout.IsDefensive(saved.state.common[i])) saved.state.common[i] = null;
            checkpoint = saved; return true;
        }
        catch (ArgumentException) { return false; }
    }
    static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    public static void Write(MageCheckpointData checkpoint)
    {
        PlayerPrefs.SetString(PreferenceKey, JsonUtility.ToJson(checkpoint));
        PlayerPrefs.Save();
    }
    public static void Clear() { PlayerPrefs.DeleteKey(PreferenceKey); PlayerPrefs.Save(); }
}
