using UnityEngine;
using UnityEngine.UI;

[DefaultExecutionOrder(360)]
public sealed class FusionGameplayHUD : MonoBehaviour
{
    PlayerFusionSkills fusions;PlayerSkillProgression progression;Text key,state,title,hint;
    MageUIFrame frame;
    MageSkillSlot visual;
    CombatHudGlyph artwork;
    void Start()
    {
        fusions=GetComponent<PlayerFusionSkills>();progression=GetComponent<PlayerSkillProgression>();
        var canvas=GetComponent<PlayerGameplayHUD>()?.HudCanvas;if(canvas==null||fusions==null||fusions.Catalog==null)return;
        var slot=MageUI.Panel(canvas.transform,"Fusion slot",MageSkillSlot.Position(7),new Vector2(MageSkillSlot.Size,MageSkillSlot.Size),MageUITheme.Panel);
        slot.anchorMin=slot.anchorMax=slot.pivot=new Vector2(.5f,0);slot.GetComponent<Image>().raycastTarget=false;
        frame=MageUIFrame.Attach(slot,MageUIFrame.Style.Skill,MageUITheme.Gold);
        key=MageUI.Label(slot,"G",new Vector2(0,43),new Vector2(80,18),14);key.alignment=TextAnchor.MiddleRight;
        var icon=new GameObject("Fusion glyph",typeof(RectTransform),typeof(CombatHudGlyph));var rect=icon.GetComponent<RectTransform>();
        rect.SetParent(slot,false);rect.anchoredPosition=new Vector2(0,17);rect.sizeDelta=new Vector2(32,32);
        var glyph=icon.GetComponent<CombatHudGlyph>();glyph.symbol=CombatHudGlyph.Symbol.Arcane;glyph.color=MageUITheme.Gold;glyph.raycastTarget=false;
        title=MageUI.Label(slot,RiftText.Get("gameplay.fusion"),new Vector2(0,-10),new Vector2(84,18),12);title.color=MageUITheme.Muted;
        state=MageUI.Label(slot,RiftText.Get("gameplay.lv_15"),new Vector2(0,-33),new Vector2(84,28),13);
        var note=MageUI.Label(slot,RiftText.Get("gameplay.combination"),new Vector2(0,-48),new Vector2(84,12),10);note.color=MageUITheme.Gold;
        artwork=glyph;visual=MageSkillSlot.Create(slot,glyph,key,state);
        hint=MageUI.Label(canvas.transform,"",new Vector2(0,232),new Vector2(690,38),15);
        hint.rectTransform.anchorMin=hint.rectTransform.anchorMax=hint.rectTransform.pivot=new Vector2(.5f,0);
    }
    void LateUpdate()
    {
        if(state==null)return;key.text=PlayerPauseMenu.BindingLabel(fusions.Action,"G");
        frame.SetState(MageUITheme.Gold,false,!fusions.SlotUnlocked||fusions.Definition==null||fusions.CooldownRemaining(fusions.Equipped)>0);
        state.color=fusions.SlotUnlocked?MageUITheme.Gold:MageUITheme.Muted;
        visual.SetState(fusions.CooldownRemaining(fusions.Equipped),fusions.Definition!=null?fusions.Cooldown(fusions.Definition):1,
            isLocked:!fusions.SlotUnlocked,isEmpty:fusions.SlotUnlocked&&fusions.Definition==null,unlockLevel:"15");
        artwork.ArtworkTint=!fusions.SlotUnlocked||fusions.Definition==null||fusions.CooldownRemaining(fusions.Equipped)>0?new Color(.5f,.5f,.5f,1):Color.white;
        artwork.enabled=fusions.Definition!=null;
        title.text=fusions.Definition==null?RiftText.Get("gameplay.fusion"):fusions.Definition.LocalizedTitle();title.fontSize=10;
        hint.gameObject.SetActive(!PlayerPauseMenu.BlocksGameplay&&Time.unscaledTime<fusions.FeedbackUntil);
        hint.text=fusions.Feedback;hint.color=MageUITheme.Gold;
    }
}
