using UnityEngine;

// Published snapshot of approved authoring poses. No dependency on Editor assets.
public sealed class StaffCombatAnimationSet : ScriptableObject
{
    public AnimationClip[] body = new AnimationClip[4];
    public AnimationClip[] staff = new AnimationClip[4];
    // Authored clips are split at the original Blender frame, independent of playback speed.
    public bool authoredFrameHold;
    public float sourceFps = 30;
    public int sourceFirstFrame = 1, sourceHoldFrame = 37, sourceLastFrame = 40;
    public float preparationSeconds = .30f;
    public float sourceSampleRate = 120;
    public AuthoredStaffBoneTrack[] authoredBones = new AuthoredStaffBoneTrack[0];
    public bool unityRecoil;
    public float releaseBlendSeconds = .035f;
    public AnimationClip authoredFkClip;
}

// Local FK samples in the production bind space. Preserve authored arm twist
// which a muscles-only Humanoid round trip redistributes between arm bones.
[System.Serializable]
public sealed class AuthoredStaffBoneTrack
{
    public string bone;
    public Vector3[] positions;
    public Quaternion[] rotations;
}
