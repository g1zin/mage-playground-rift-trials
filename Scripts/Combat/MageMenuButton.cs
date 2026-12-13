using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

// The ornament needs its own hover fill: tint alone barely affects its dark well.
public sealed class MageMenuButton : Button
{
    float target, current;

    protected override void DoStateTransition(SelectionState state, bool instant)
    {
        base.DoStateTransition(state, instant);
        if(!instant && target<=0 && (state==SelectionState.Highlighted||state==SelectionState.Selected) && Time.timeSinceLevelLoad>.3f)
            MageAudio.UI(MageSound.MenuHover);
        target = state == SelectionState.Highlighted || state == SelectionState.Selected ? 1 :
            state == SelectionState.Pressed ? .55f : 0;
        if (instant) { current = target; ApplyFeedback(); }
    }
    public override void OnPointerClick(PointerEventData data)
    {
        if(data.button==PointerEventData.InputButton.Left && IsActive() && IsInteractable())MageAudio.UI();
        base.OnPointerClick(data);
    }
    public override void OnSubmit(BaseEventData data)
    {
        if(IsActive()&&IsInteractable())MageAudio.UI();base.OnSubmit(data);
    }

    void Update()
    {
        if (Mathf.Approximately(current, target)) return;
        current = Mathf.MoveTowards(current, target, Time.unscaledDeltaTime * 9);
        ApplyFeedback();
    }

    void ApplyFeedback()
    {
        var frame = targetGraphic as MageUIFrame;
        if (frame != null) frame.SetInteraction(current);
        var caption = GetComponentInChildren<Text>();
        if (caption != null) caption.color = Color.Lerp(new Color(1,.89f,.66f), Color.white, current);
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        target = current = 0;
        ApplyFeedback();
    }
}
