using UnityEngine;
using UnityEngine.UI;

[DefaultExecutionOrder(350)]
public sealed class MageHudPresentation : MonoBehaviour
{
    Transform root;
    PlayerCarry carry;
    PlayerAbilityLoadout loadout;
    RectTransform inventory;
    RectTransform controlsPanel,fpsPanel;
    MageSkillSlot secondaryVisual;
    readonly GameObject[] emptySlots=new GameObject[3];
    readonly Text[] emptySlotLabels=new Text[3];
    public bool Applied { get; private set; }
    void Start()
    {
        root=GetComponent<PlayerGameplayHUD>().HudCanvas.transform;
        carry=GetComponent<PlayerCarry>(); loadout=GetComponent<PlayerAbilityLoadout>();
        // Resource orbs frame the approved action bar; XP remains in the upper left.
        foreach(var name in new[]{"Vitals","Run progression","Sprint stamina"})
        {
            var old=Get(name);if(old!=null)old.gameObject.SetActive(false);
        }
        if(GetComponent<MageVitalsPanel>()==null)gameObject.AddComponent<MageVitalsPanel>();
        var status=Get("Exploration status"); if(status!=null) { status.anchorMin=status.anchorMax=status.pivot=new Vector2(1,1); status.anchoredPosition=new Vector2(-28,-28); status.sizeDelta=new Vector2(310,76); }
        Move("Exploration counter",new Vector2(16,-10),new Vector2(278,56));
        Move("Cursor hint",new Vector2(0,-204),new Vector2(470,39));
        Move("Interaction",new Vector2(0,236),new Vector2(360,44));
        inventory=Get("Inventory"); if(inventory!=null) inventory.sizeDelta=new Vector2(250,76);
        Move("Inventory title",new Vector2(16,-8),new Vector2(218,22));
        Move("Inventory state",new Vector2(16,-34),new Vector2(218,34));
        var potion=Get("Potion slot"); if(potion!=null)
        {
            potion.anchorMin=potion.anchorMax=potion.pivot=new Vector2(.5f,0); potion.anchoredPosition=MageSkillSlot.Position(0);
            MageUIFrame.Attach(potion,MageUIFrame.Style.Empty,MageUITheme.Gold);
            var count=Get("Potion count").GetComponent<Text>();
            MageSkillSlot.Create(potion,Get("Potion artwork").GetComponent<Image>(),Get("Potion hotkey").GetComponent<Text>(),count);
            count.fontSize=16;count.rectTransform.anchoredPosition=new Vector2(14,-19);count.rectTransform.sizeDelta=new Vector2(30,22);
        }
        var second=Get("Second basic slot"); if(second!=null)
        {
            second.anchoredPosition=MageSkillSlot.Position(2);
            MageUIFrame.Attach(second,MageUIFrame.Style.Empty,MageUITheme.Muted);
            secondaryVisual=MageSkillSlot.Create(second,null,Get("Second basic hotkey").GetComponent<Text>(),Get("Second basic state").GetComponent<Text>());
        }
        var potionAccent=Get("Potion accent"); if(potionAccent!=null)potionAccent.gameObject.SetActive(false);
        Move("Potion accent",Vector2.zero,new Vector2(116,3));
        fpsPanel=Get("FPS counter"); if(fpsPanel!=null) fpsPanel.gameObject.SetActive(true);
        controlsPanel=Get("Controls"); if(controlsPanel!=null) controlsPanel.sizeDelta=new Vector2(270,90);
        Move("Controls text",new Vector2(16,-33),new Vector2(238,50));
        Get("Controls text").GetComponent<Text>().fontSize=14;
        var title=Get("Controls title")?.GetComponent<Text>(); if(title!=null) RiftText.Bind(title,()=>RiftText.Get("gameplay.hotkeys_esc_menu"));
        foreach(var rect in root.GetComponentsInChildren<RectTransform>(true))
        {
            if(rect.Find("Spell glyph")==null) continue;
            if(rect.GetComponentInChildren<MageSkillSlot>(true)?.IsDefenseSlot==true) continue;
            rect.sizeDelta=new Vector2(MageSkillSlot.Size,MageSkillSlot.Size);
        }
        foreach(var image in root.GetComponentsInChildren<Image>(true))
            if(image.color.a>.8f && image.color.r<.06f && image.color.g<.08f) image.color=MageUITheme.Panel;
        for(int i=0;i<3;i++)
        {
            var slot=MageUI.Panel(root,"Empty common slot "+i,MageSkillSlot.Position(3+i),new Vector2(MageSkillSlot.Size,MageSkillSlot.Size),MageUITheme.Panel);
            slot.anchorMin=slot.anchorMax=slot.pivot=new Vector2(.5f,0); slot.SetAsFirstSibling(); slot.GetComponent<Image>().raycastTarget=false;
            MageUIFrame.Attach(slot,MageUIFrame.Style.Empty,MageUITheme.Muted);
            var text=MageUI.Label(slot,"",Vector2.zero,new Vector2(82,18),12);
            var counter=MageUI.Label(slot,"",Vector2.zero,new Vector2(76,42),26);
            MageSkillSlot.Create(slot,null,text,counter).SetState(isEmpty:true);
            emptySlotLabels[i]=text;
            emptySlots[i]=slot.gameObject;
        }
        Applied=true;
    }
    RectTransform Get(string name)
    {
        foreach(var rect in root.GetComponentsInChildren<RectTransform>(true)) if(rect.name==name) return rect;
        return null;
    }
    void Move(string name,Vector2 position,Vector2 size) { var rect=Get(name); if(rect!=null) { rect.anchoredPosition=position; rect.sizeDelta=size; } }
    void LateUpdate()
    {
        if(!Applied) return;
        // On narrower viewports, lift the corner hints clear of the right-hand orb.
        bool narrow=((RectTransform)root).rect.width<1670;
        if(controlsPanel!=null)controlsPanel.anchoredPosition=new Vector2(-28,narrow?190:28);
        if(fpsPanel!=null)fpsPanel.anchoredPosition=new Vector2(-28,narrow?292:145);
        if(inventory!=null) inventory.gameObject.SetActive(carry!=null && (carry.HasRedKey || carry.HasStone));
        var hotkeys=GetComponent<PlayerSlotHotkeys>();
        if(secondaryVisual!=null)secondaryVisual.SetState(isLocked:!loadout.SecondaryUnlocked,isEmpty:loadout.SecondaryUnlocked,unlockLevel:"10");
        for(int i=0;i<3;i++)
        {
            emptySlots[i].SetActive(loadout.Common(i)==null);
            if(hotkeys!=null)emptySlotLabels[i].text=PlayerPauseMenu.BindingLabel(hotkeys.Common(i));
        }
    }
}
