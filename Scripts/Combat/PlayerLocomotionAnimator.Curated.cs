using UnityEngine;

public sealed partial class PlayerLocomotionAnimator
{
    private enum Gesture { None, Fire, Arcane, Shield, Blink, MeteorAim, MeteorRelease, FrostUltimate, ArcaneUltimate, UltimateExit, ArcaneUltimateExit, FrostUltimateExit }
    private bool hasCuratedAnimations, convergenceAccent;
    private Gesture gesture;
    private string gestureState;
    private float gestureTime;
    private MageUltimateEffect animatedUltimate;
    private int fireGestureLayer = -1;
    private int arcaneGestureLayer = -1;
    private int GestureLayer => gesture == Gesture.Fire && fireGestureLayer >= 0 ? fireGestureLayer :
        gesture == Gesture.Arcane && arcaneGestureLayer >= 0 ? arcaneGestureLayer : 1;

    private void BeginCurated(Gesture next)
    {
        StopTaunt(); ResetIdle(); CancelCast();
        gesture = next;
        convergenceAccent = false;
        switch (next)
        {
            case Gesture.Fire: PlayGesture("SpellFireEnter"); break;
            case Gesture.Arcane: PlayGesture("SpellArcaneEnter"); break;
            case Gesture.Shield: PlayGesture("SpellShieldEnter"); break;
            case Gesture.Blink: PlayGesture("SpellBlink"); break;
            case Gesture.MeteorAim: PlayGesture("SpellMeteorEnter"); break;
            case Gesture.MeteorRelease: PlayGesture("SpellMeteorRelease"); break;
            case Gesture.FrostUltimate: PlayGesture("SpellFrostEnter"); break;
            case Gesture.ArcaneUltimate: PlayGesture("SpellBeamEnter"); break;
        }
    }

    private void PlayGesture(string state)
    {
        if (animator == null || !animator.isActiveAndEnabled) return;
        gestureState = state; gestureTime = 0;
        int layer = GestureLayer;
        animator.SetLayerWeight(layer, 1);
        // Normalized offsets also work for the zero-speed held pose; fixed-time
        // offsets collapse to frame zero when a state's playback speed is zero.
        if (state == "SpellFrostHold")
            animator.CrossFade(state, .03f, layer, .35f);
        // Resume the exact held frame. A normalized-duration transition out of
        // a zero-speed source cannot progress, so continue without a blend.
        else if (state == "SpellFrostExit") animator.Play(state, layer, .35f);
        else animator.CrossFadeInFixedTime(state, state == "SpellFireShoot" || state == "SpellArcaneShoot" ? .025f : .06f, layer, 0);
    }

    private void TrackUltimateGesture()
    {
        if (!hasCuratedAnimations || animator == null) return;
        if (animatedUltimate == null) animatedUltimate = GetComponent<MageUltimateEffect>();
        bool ultimateGesture = gesture == Gesture.MeteorAim || gesture == Gesture.FrostUltimate || gesture == Gesture.ArcaneUltimate;
        if (health != null && health.IsDead) { if (ultimateGesture) CancelCast(); return; }
        if (animatedUltimate == null || !animatedUltimate.IsBusy)
        {
            if (ultimateGesture)
            {
                if (PlayerPauseMenu.BlocksGameplay || Time.timeScale <= 0) CancelCast();
                else
                {
                    bool arcaneExit = gesture == Gesture.ArcaneUltimate && animator.HasState(1, Animator.StringToHash("SpellBeamExit"));
                    bool frostExit = gesture == Gesture.FrostUltimate && animator.HasState(1, Animator.StringToHash("SpellFrostExit"));
                    gesture = arcaneExit ? Gesture.ArcaneUltimateExit : frostExit ? Gesture.FrostUltimateExit : Gesture.UltimateExit;
                    PlayGesture(arcaneExit ? "SpellBeamExit" : frostExit ? "SpellFrostExit" : "SpellUltimateExit");
                }
            }
            return;
        }
        if (animatedUltimate.IsTargeting)
        {
            if (gesture != Gesture.MeteorAim) BeginCurated(Gesture.MeteorAim);
        }
        else if (animatedUltimate.School == MageSchool.Fire)
        {
            // The meteor sequence continues independently after the release gesture.
            if (gesture == Gesture.MeteorAim) BeginCurated(Gesture.MeteorRelease);
        }
        else
        {
            Gesture next = animatedUltimate.School == MageSchool.Frost ? Gesture.FrostUltimate : Gesture.ArcaneUltimate;
            if (gesture != next) BeginCurated(next);
            if (next == Gesture.ArcaneUltimate && !convergenceAccent && animatedUltimate.Elapsed >= 5f)
            {
                convergenceAccent = true;
                PlayGesture("SpellBeamAccent");
            }
        }
    }

    private bool UpdateCuratedGesture(float dt)
    {
        if (gesture == Gesture.None) return false;
        gestureTime += dt;
        switch (gestureState)
        {
            case "SpellFireEnter": if (gestureTime >= .32f) PlayGesture("SpellFireHold"); break;
            case "SpellArcaneEnter": if (gestureTime >= .34f) PlayGesture("SpellArcaneHold"); break;
            case "SpellShieldEnter": if (gestureTime >= .28f) PlayGesture("SpellShieldHold"); break;
            case "SpellShieldHold": if (shield == null || !shield.IsCasting) PlayGesture("SpellShieldExit"); break;
            case "SpellMeteorEnter": if (gestureTime >= .65f) PlayGesture("SpellMeteorHold"); break;
            case "SpellFrostEnter": if (gestureTime >= iceAnimationLength * .35f / 2f) PlayGesture("SpellFrostHold"); break;
            case "SpellBeamEnter": if (gestureTime >= (animator.HasState(1, Animator.StringToHash("SpellBeamExit")) ? .8f : .32f)) PlayGesture("SpellBeamHold"); break;
            case "SpellBeamAccent": if (gestureTime >= .38f) PlayGesture("SpellBeamHold"); break;
            case "SpellFireShoot": if (gestureTime >= .3f) PlayGesture("SpellFireExit"); break;
            case "SpellArcaneShoot": if (arcaneGestureLayer >= 0 && gestureTime >= .3f) PlayGesture("SpellArcaneExit"); break;
        }
        int layer = GestureLayer;
        var state = animator.GetCurrentAnimatorStateInfo(layer);
        bool fading = animator.IsInTransition(layer) && animator.GetNextAnimatorStateInfo(layer).IsName("Empty");
        if (state.IsName("Empty") && !animator.IsInTransition(layer) && gestureTime > .12f)
        {
            gesture = Gesture.None; gestureState = null;
            animator.SetLayerWeight(layer, 0);
            return true;
        }
        float weight = fading ? 1 - animator.GetAnimatorTransitionInfo(layer).normalizedTime : 1;
        animator.SetLayerWeight(layer, Mathf.Clamp01(weight));
        return true;
    }

}
