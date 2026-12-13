using UnityEngine;

public sealed partial class PlayerLocomotionAnimator
{
    // Only the arrival director supplies this velocity. Normal input remains
    // blocked and the same production locomotion blend tree animates the walk.
    internal void BeginArrivalPresentation()
    {
        if(animator==null)return;
        ResetIdle();CancelCast();ClearDamage();jumpPending=false;
        animator.SetBool(Grounded,true);
        if(extendedController)animator.CrossFadeInFixedTime("Locomotion",.08f,0,0);
    }
    internal void PresentArrivalSpeed(float speed,float deltaTime)
    {
        if(animator==null)return;
        animator.SetFloat(Speed,speed,.08f,deltaTime);
        if(directionalController)animator.SetFloat(MoveSpeed,speed,.08f,deltaTime);
        if(strafeController)animator.SetFloat(StrafeSpeed,0);
        animator.SetBool(Grounded,true);
        if(extendedController)animator.SetFloat(VerticalSpeed,0);
        if(hasJumpPhase)animator.SetFloat(JumpPhase,1);
    }
}
