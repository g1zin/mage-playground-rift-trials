using UnityEngine;
using UnityEngine.UI;

[DefaultExecutionOrder(80)]
public sealed class MageUltimateHUD : MonoBehaviour
{
    private MageLoadoutController loadout;
    private UltimateAbilityController ultimate;
    private Text label;
    private Text hotkey,hint;
    private bool compact;
    private MageUIFrame frame;
    private CombatHudGlyph artwork;
    private MageSkillSlot visual;
    private void Start()
    {
        loadout = GetComponent<MageLoadoutController>(); ultimate = GetComponent<UltimateAbilityController>();
        var hud = GetComponent<PlayerGameplayHUD>();
        if (hud == null || hud.HudCanvas == null) return;
        compact=GetComponent<PlayerRunSession>()!=null;
        if(compact)
        {
            var slot=MageUI.Panel(hud.HudCanvas.transform,"Ultimate slot",MageSkillSlot.Position(6),new Vector2(MageSkillSlot.Size,MageSkillSlot.Size),MageUITheme.Panel);
            slot.anchorMin=slot.anchorMax=slot.pivot=new Vector2(.5f,0); slot.GetComponent<Image>().raycastTarget=false;
            frame=MageUIFrame.Attach(slot,MageUIFrame.Style.Ultimate,loadout.Specialization.color);
            hotkey=MageUI.Label(slot,"V",new Vector2(0,43),new Vector2(80,18),14); hotkey.alignment=TextAnchor.MiddleRight;
            var icon=new GameObject("Ultimate glyph",typeof(RectTransform),typeof(CombatHudGlyph));
            var iconRect=icon.GetComponent<RectTransform>(); iconRect.SetParent(slot,false); iconRect.anchoredPosition=new Vector2(0,18); iconRect.sizeDelta=new Vector2(36,34);
            var glyph=icon.GetComponent<CombatHudGlyph>(); glyph.symbol=loadout.Specialization.school==MageSchool.Fire?CombatHudGlyph.Symbol.Fire:loadout.Specialization.school==MageSchool.Frost?CombatHudGlyph.Symbol.Ice:CombatHudGlyph.Symbol.Arcane;
            glyph.color=loadout.Specialization.color; glyph.raycastTarget=false;
            glyph.Artwork=MageUIArt.Ultimate(loadout.Specialization.school);
            artwork=glyph;
            var title=MageUI.Label(slot,RiftText.Get("content.ultimate"),new Vector2(0,-10),new Vector2(84,18),12); title.color=MageUITheme.Muted;
            label=MageUI.Label(slot,"",new Vector2(0,-33),new Vector2(84,28),13);
            var rank=MageUI.Label(slot,RiftText.Get("content.rank_1"),new Vector2(0,-48),new Vector2(84,12),11); rank.color=MageUITheme.Gold;
            visual=MageSkillSlot.Create(slot,glyph,hotkey,label);
            hint=MageUI.Label(hud.HudCanvas.transform,"",new Vector2(0,188),new Vector2(690,40),16);
            hint.rectTransform.anchorMin=hint.rectTransform.anchorMax=hint.rectTransform.pivot=new Vector2(.5f,0);
            return;
        }
        var panel = MageUI.Panel(hud.HudCanvas.transform, "Ultimate slot", Vector2.zero, new Vector2(320, 132), new Color(0.035f, 0.055f, 0.09f, 0.94f));
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(1, 1); panel.anchoredPosition = new Vector2(-28, -210);
        panel.GetComponent<Image>().raycastTarget = false;
        label = MageUI.Label(panel, "", Vector2.zero, new Vector2(296, 118), 17);
    }
    private void LateUpdate()
    {
        if (label == null || loadout == null || loadout.Specialization == null || ultimate == null) return;
        if(compact)
        {
            bool unavailable=!ultimate.IsUnlocked||!loadout.HasEquippedEpicStaff||ultimate.CooldownRemaining>0;
            frame.SetState(loadout.Specialization.color,ultimate.IsActive||ultimate.IsTargeting,unavailable);
            artwork.ArtworkTint=unavailable?new Color(.5f,.5f,.5f,1):Color.white;
            hotkey.text=PlayerPauseMenu.BindingLabel(ultimate.Action,"V");
            visual.SetState(ultimate.CooldownRemaining,ultimate.Definition!=null?ultimate.Definition.cooldownSeconds:1,
                isLocked:!ultimate.IsUnlocked||!loadout.HasEquippedEpicStaff,action:ultimate.IsTargeting||ultimate.IsActive?"ACTIVE":null);
            hint.gameObject.SetActive(ultimate.IsTargeting || ultimate.IsActive);
            hint.color=loadout.Specialization.color;
            hint.text=ultimate.IsTargeting?(ultimate.HasValidTarget?RiftText.Get("content.release")+hotkey.text+RiftText.Get("content.to_cast_rmb_cancels"):RiftText.Get("content.invalid_location_rmb_cancels")):ultimate.Definition.LocalizedName()+" / "+hotkey.text+
                (loadout.Specialization.school==MageSchool.Fire?RiftText.Get("content.to_cancel"):RiftText.Get("content.or_rmb_to_cancel"));
            hint.text=hint.text.Replace("RMB",PlayerSlotHotkeys.ContextLabel(gameObject));
            return;
        }
        label.color = ultimate.IsUnlocked ? loadout.Specialization.color : new Color(0.6f, 0.65f, 0.75f);
        label.text = loadout.Specialization.LocalizedName() + "\n[" + PlayerPauseMenu.BindingLabel(ultimate.Action, "V") + "] " + (ultimate.Definition == null ? RiftText.Get("content.ultimate") : ultimate.Definition.LocalizedName()) + "\n" +
            (!ultimate.IsUnlocked ? RiftText.Get("content.locked_obtain_the_boss_staff") : !ultimate.HasImplementation ? RiftText.Get("content.effect_unavailable") : ultimate.IsTargeting ? (ultimate.HasValidTarget ? RiftText.Get("content.aim_release_to_cast_rmb_cancels") : RiftText.Get("content.invalid_location_rmb_cancels_2")) : ultimate.IsActive ? RiftText.Get("content.active") + PlayerPauseMenu.BindingLabel(ultimate.Action, "V") + (loadout.Specialization.school==MageSchool.Fire?RiftText.Get("content.cancels"):RiftText.Get("content.or_rmb_cancels")) : ultimate.CooldownRemaining > 0 ? ultimate.CooldownRemaining.ToString("0.0",RiftText.Culture) + "s" : ultimate.Definition != null && ultimate.Definition.school == MageSchool.Fire ? RiftText.Get("content.hold_to_aim_release_to_cast") : RiftText.Get("content.ready")) + "\n" +
            (loadout.HasEpicStaff ? loadout.Specialization.staff.LocalizedName() + RiftText.Get("content.equipped") : RiftText.Get("content.no_epic_staff"));
        label.text=label.text.Replace("RMB",PlayerSlotHotkeys.ContextLabel(gameObject));
    }
}
