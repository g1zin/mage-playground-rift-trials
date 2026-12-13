using System;
using UnityEngine;

[Serializable]
public sealed class StaffBoneRotation
{
    public HumanBodyBones bone;
    public Quaternion localRotation;
}

[Serializable]
public sealed class StaffEditablePose
{
    public string phase;
    public StaffBoneRotation[] original;
    public float[] originalMuscles;
    public StaffBoneRotation[] approved;
    public float[] muscles;
    public StaffBoneRotation[] draft;
    public bool hasDraft;
    // Additional rotation relative to each staff's existing hand attachment.
    public Quaternion staffApproved = Quaternion.identity;
    public Quaternion staffDraft = Quaternion.identity;
    public Vector3 staffPositionApproved;
    public Vector3 staffPositionDraft;
}

// Editor assembly and experimental folder only. Rotations are the edit source;
// muscles are the approved, derived representation for Humanoid clip baking.
public sealed class StaffPoseLibrary : ScriptableObject
{
    public int formatVersion = 1;
    public string avatarGuid;
    public StaffEditablePose[] poses;
    public float[] idleMuscles;
}
