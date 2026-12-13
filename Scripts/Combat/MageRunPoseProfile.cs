using System;
using UnityEngine;

[Serializable]
public sealed class MageRunBoneOffset
{
    public HumanBodyBones bone;
    public Quaternion rotation = Quaternion.identity;
}

[Serializable]
public sealed class MageRunPoseData
{
    public MageRunBoneOffset[] bones = Array.Empty<MageRunBoneOffset>();
    public Vector3 staffPosition;
    public Quaternion staffRotation = Quaternion.identity;

    public MageRunPoseData Copy()
    {
        var copy = new MageRunPoseData { staffPosition = staffPosition, staffRotation = staffRotation,
            bones = new MageRunBoneOffset[bones.Length] };
        for (int i = 0; i < bones.Length; i++)
            copy.bones[i] = new MageRunBoneOffset { bone = bones[i].bone, rotation = bones[i].rotation };
        return copy;
    }

    public void ApplyBones(Animator animator, float weight)
    {
        foreach (var offset in bones)
        {
            var bone = animator.GetBoneTransform(offset.bone);
            if (bone != null) bone.localRotation *= Quaternion.Slerp(Quaternion.identity, offset.rotation, weight);
        }
    }
}

// Only the applied pose lives in Resources. Editor drafts cannot affect gameplay.
public sealed class MageRunPoseProfile : ScriptableObject
{
    public AnimationClip runClip;
    public MageRunPoseData pose = new MageRunPoseData();
}
