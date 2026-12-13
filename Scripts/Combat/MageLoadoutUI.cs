using System.Collections.Generic;
using UnityEngine;

// A single, contextual picker for the equipped spell bar. Gameplay owns all equip rules.
public sealed class MageLoadoutUI
{
    public int SelectedSlot { get; private set; } = -1;
    string feedbackKey;
    public string Feedback { get => feedbackKey==null?null:RiftText.Resolve(feedbackKey); private set => feedbackKey=RiftText.SourceKey(value); }
    Vector2 choicesScroll, descriptionScroll;
    string inspected;
    GUIStyle label, small, title, centered, badge;
    static readonly Color Ink = new Color(.025f,.038f,.065f,.96f);
    static readonly Color Purple = new Color(.45f,.32f,.70f);
    static readonly Color Cream = new Color(.94f,.91f,.83f);
    private static readonly string[] RolesKeys = { "gameplay.basic", "gameplay.2nd_basic", "gameplay.spell_1", "gameplay.spell_2", "gameplay.spell_3", "gameplay.shield", "gameplay.step", "gameplay.ultimate", "gameplay.fusion_2" };
    private static string[] Roles => RiftText.List(RolesKeys);

    public void SelectSlot(int slot)
    {
        if(slot < 0 || slot >= Roles.Length) return;
        SelectedSlot=slot;Feedback=null;inspected=null;choicesScroll=descriptionScroll=Vector2.zero;
        MageAudio.UI(MageSound.PageTurn);
    }

    public List<string> Available(PlayerSkillProgression player)
    {
        var result=new List<string>();
        var loadout=player.GetComponent<PlayerAbilityLoadout>();
        if(SelectedSlot==8)
        {
            var fusion=player.GetComponent<PlayerFusionSkills>();
            if(fusion?.SlotUnlocked==true && fusion.Catalog!=null)
                foreach(var recipe in fusion.Catalog.recipes)
                    if(fusion.Learned(recipe.id) && MageFusionCatalog.Ingredients(recipe,player,out _)) result.Add(recipe.id);
        }
        else if(SelectedSlot>=0 && SelectedSlot<=4 && (SelectedSlot!=1 || loadout.SecondaryUnlocked))
            foreach(var definition in player.Catalog)
            {
                if(definition==null || player.Rank(definition.skillId)==0) continue;
                string id=definition.skillId;
                if(SelectedSlot<=1 ? PlayerAbilityLoadout.IsBasic(id) && (SelectedSlot!=1 || id!=loadout.Primary) : PlayerAbilityLoadout.IsCommon(id))
                    if(!result.Contains(id)) result.Add(id);
            }
        return result;
    }

    public bool Equip(PlayerSkillProgression player, string id)
    {
        // Recheck eligibility at the moment of the click, including after a scene/build change.
        if(id!=null && !Available(player).Contains(id)) return false;
        var loadout=player.GetComponent<PlayerAbilityLoadout>();
        bool changed=SelectedSlot==0 ? loadout.TryEquipPrimaryFromMenu(id) :
            SelectedSlot==1 ? loadout.TryEquipSecondaryFromMenu(id) :
            SelectedSlot>=2 && SelectedSlot<=4 ? loadout.TryEquipCommonFromMenu(SelectedSlot-2,id) :
            SelectedSlot==8 && player.GetComponent<PlayerFusionSkills>()?.TryEquipFromMenu(id)==true;
        Feedback=changed ? id==null ? RiftText.Get("gameplay.slot_emptied") : RiftText.Get("gameplay.spell_equipped") : RiftText.Get("gameplay.unable_to_change_this_slot");
        if(changed){inspected=id;descriptionScroll=Vector2.zero;MageAudio.UI(MageSound.Equip);}
        return changed;
    }

    public bool Draw(Rect area, PlayerSkillProgression player, PlayerAbilityLoadout loadout, bool editable, string blockedReason)
    {
        Styles();
        bool talents=false;
        GUI.BeginGroup(area);
        try
        {
            Text(new Rect(0,0,780,28),editable ? RiftText.Get("gameplay.click_a_slot_to_choose_a_spell_hover_for_details") : RiftText.Content(blockedReason),small,
                editable ? MageUITheme.Muted : MageUITheme.Gold);
            Text(new Rect(4,31,430,20),RiftText.Get("gameplay.basics_and_spells"),small,MageUITheme.Gold);
            Text(new Rect(460,31,320,20),RiftText.Get("gameplay.defense_ultimate_fusion"),small,MageUITheme.Gold);
            var hotkeys=player.GetComponent<PlayerSlotHotkeys>();
            var fusion=player.GetComponent<PlayerFusionSkills>();
            for(int slot=0;slot<9;slot++)
            {
                bool compact=slot>=5;
                Rect tile=new Rect(compact ? 460+(slot-5)*78 : 4+slot*87,compact ? 62 : 54,compact ? 64 : 76,compact ? 64 : 76);
                string id=Equipped(player,slot);
                bool locked=Locked(player,slot);
                string key=PlayerPauseMenu.BindingLabel(slot==0?hotkeys?.Primary:slot==1?hotkeys?.Secondary:
                    slot<5?hotkeys?.Common(slot-2):slot==5?hotkeys?.Shield:slot==6?hotkeys?.Blink:
                    slot==7?player.GetComponent<UltimateAbilityController>()?.Action:fusion?.Action,"—");
                if(GUI.Button(new Rect(tile.x-3,50,tile.width+6,124),GUIContent.none,GUIStyle.none)) SelectSlot(slot);
                bool hover=new Rect(tile.x-3,50,tile.width+6,124).Contains(Event.current.mousePosition);
                Frame(tile,SelectedSlot==slot?MageUITheme.Gold:hover?Cream:new Color(.42f,.36f,.30f),SelectedSlot==slot);
                DrawArt(Inset(tile,4),player,id,locked?.32f:1);
                if(id==null && !locked) Text(new Rect(tile.x,tile.y+6,tile.width,tile.height-24),"+",centered,MageUITheme.Muted);
                if(locked) DrawLock(new Rect(tile.center.x-8,tile.y+11,16,20));
                string rank=id!=null && slot!=7 && slot!=8 && !locked ? "R"+player.Rank(id) : null;
                if(rank!=null) Badge(new Rect(tile.xMax-27,tile.y+3,24,18),rank);
                Badge(new Rect(tile.x+3,tile.yMax-21,Mathf.Min(40,tile.width-6),18),key);
                Text(new Rect(tile.x-3,134,tile.width+6,19),Roles[slot],centered,SelectedSlot==slot?MageUITheme.Gold:Cream);
                Text(new Rect(tile.x-3,153,tile.width+6,18),locked ? slot==1?RiftText.Get("gameplay.level_10"):slot==8?RiftText.Get("gameplay.level_15"):RiftText.Get("gameplay.sealed_2") : id==null?RiftText.Get("gameplay.empty"):RiftText.Get("gameplay.equipped_3"),centered,MageUITheme.Muted);
            }
            MagePauseStyle.Line(new Rect(0,181,780,1),new Color(.94f,.74f,.4f,.24f));
            Rect palette=new Rect(0,194,452,228), detail=new Rect(466,194,314,228);
            MagePauseStyle.Panel(palette);MagePauseStyle.Panel(detail);
            if(SelectedSlot<0)
            {
                Icon(new Rect(190,238,68,68),MageUIArt.Icon("grimoire"));
                Text(new Rect(25,318,402,25),RiftText.Get("gameplay.your_magic_starts_with_a_slot"),title,MageUITheme.Gold);
                Text(new Rect(25,351,402,54),RiftText.Get("gameplay.select_an_icon_above_spells_learned_for_that_position_appear_here"),label,Cream);
                Text(new Rect(484,211,280,28),RiftText.Get("gameplay.your_loadout"),title,MageUITheme.Gold);
                Text(new Rect(484,251,276,142),RiftText.Get("gameplay.hotkeys_appear_on_the_icons_magic_shield_and_spectral_step_have_dedicated"),label,Cream);
                return false;
            }
            string equipped=Equipped(player,SelectedSlot);
            Text(new Rect(14,203,424,25),RiftText.Get("gameplay.choose")+Roles[SelectedSlot].ToUpperInvariant(),title,MageUITheme.Gold);
            var choices=Available(player);
            string hovered=null;
            if(choices.Count>0)
            {
                Rect viewport=new Rect(10,235,432,177);
                choicesScroll=GUI.BeginScrollView(viewport,choicesScroll,new Rect(0,0,414,Mathf.Max(177,Mathf.Ceil(choices.Count/4f)*88)),false,false);
                try
                {
                    for(int i=0;i<choices.Count;i++)
                    {
                        string id=choices[i];Rect cell=new Rect(i%4*104,i/4*88,98,87);
                        bool over=cell.Contains(Event.current.mousePosition);
                        if(over) hovered=id;
                        if(GUI.Button(cell,new GUIContent("",Name(player,id)),GUIStyle.none) && editable && equipped!=id) Equip(player,id);
                        Rect art=new Rect(cell.x+22,cell.y+1,54,54);
                        Frame(art,id==equipped?MageUITheme.Gold:over?Cream:new Color(.36f,.3f,.42f),id==equipped);
                        DrawArt(Inset(art,3),player,id,editable?1:.5f);
                        if(id==equipped) Badge(new Rect(art.xMax-18,art.y+2,16,16),"✓");
                        Text(new Rect(cell.x,cell.y+56,98,31),Name(player,id),centered,id==equipped?MageUITheme.Gold:Cream);
                    }
                }
                finally { GUI.EndScrollView(); }
            }
            else
            {
                string message=SelectedSlot==1 && !loadout.SecondaryUnlocked ? RiftText.Get("gameplay.the_second_basic_unlocks_at_level_10_then_choose_another_basic_spell") :
                    SelectedSlot==8 && fusion?.SlotUnlocked!=true ? RiftText.Get("gameplay.the_fusion_slot_unlocks_at_level_15") :
                    SelectedSlot==5 || SelectedSlot==6 ? RiftText.Get("gameplay.dedicated_defense_position_this_spell_is_equipped_automatically_when_learned") :
                    SelectedSlot==7 ? RiftText.Get("gameplay.your_ultimate_belongs_to_your_school_and_unlocks_with_the_epic_staff") :
                    SelectedSlot==8 ? RiftText.Get("gameplay.create_a_fusion_in_talents_combinations_available_fusions_appear_here") : RiftText.Get("gameplay.learn_new_spells_in_the_talent_tree_to_select_them_here");
                DrawArt(new Rect(22,247,64,64),player,equipped ?? (SelectedSlot==8?"portal":"grimoire"),1);
                Text(new Rect(104,245,324,106),message,label,Cream);
                if(SelectedSlot!=7)
                    if(GUI.Button(new Rect(22,370,406,32),SelectedSlot==8?RiftText.Get("gameplay.view_combinations_in_talents"):RiftText.Get("gameplay.view_talent_tree"))) talents=true;
            }
            if(hovered!=null && hovered!=inspected){inspected=hovered;descriptionScroll=Vector2.zero;}
            string preview=inspected ?? equipped;
            DrawDetails(detail,player,preview,equipped,editable);
        }
        finally { GUI.EndGroup(); }
        return talents;
    }

    void DrawDetails(Rect rect,PlayerSkillProgression player,string id,string equipped,bool editable)
    {
        DrawArt(new Rect(rect.x+14,rect.y+14,46,46),player,id ?? "grimoire",1);
        Text(new Rect(rect.x+72,rect.y+12,228,48),id==null?Roles[SelectedSlot]+RiftText.Get("gameplay.empty_2"):Name(player,id),title,MageUITheme.Gold);
        string status=id==null?RiftText.Get("gameplay.select_a_spell_on_the_left") : id==equipped?Locked(player,SelectedSlot)?RiftText.Get("gameplay.not_unlocked_yet"):RiftText.Get("gameplay.equipped_in_this_slot"):
            SelectedSlot==8?RiftText.Get("gameplay.click_the_icon_to_equip"):player.GetComponent<PlayerAbilityLoadout>().CommonSlot(id) is int other && other>=0 ? RiftText.Get("gameplay.swap_with_spell")+(other+1)+".":RiftText.Get("gameplay.click_the_icon_to_equip");
        if(id!=null && SelectedSlot<7 && player.Rank(id)>0) status=RiftText.Get("gameplay.rank")+player.Rank(id)+"  ·  "+status;
        Text(new Rect(rect.x+14,rect.y+66,286,38),status,small,Cream);
        string description=Description(player,id);
        var view=new Rect(rect.x+14,rect.y+108,286,70);
        float height=Mathf.Max(view.height,label.CalcHeight(new GUIContent(description),view.width-17));
        descriptionScroll=GUI.BeginScrollView(view,descriptionScroll,new Rect(0,0,view.width-17,height));
        Text(new Rect(0,0,view.width-17,height),description,label,Cream);GUI.EndScrollView();
        bool removable=SelectedSlot>=1 && SelectedSlot<=4 || SelectedSlot==8;
        if(removable && equipped!=null)
        {
            bool old=GUI.enabled;GUI.enabled=old && editable;
            if(GUI.Button(new Rect(rect.x+14,rect.y+187,286,29),RiftText.Get("gameplay.empty_slot"))) Equip(player,null);
            GUI.enabled=old;
        }
        else Text(new Rect(rect.x+14,rect.y+185,286,35),Feedback ?? (SelectedSlot>=5 && SelectedSlot<=7?RiftText.Get("gameplay.fixed_position"):RiftText.Get("gameplay.swapping_preserves_ranks_and_cooldowns")),small,MageUITheme.Muted);
    }

    static string Equipped(PlayerSkillProgression player,int slot)
    {
        var loadout=player.GetComponent<PlayerAbilityLoadout>();
        return slot==0?loadout.Primary:slot==1?loadout.Secondary:slot<5?loadout.Common(slot-2):
            slot==5?SkillProgressionDefinition.Shield:slot==6?"blink-step":slot==7?"ultimate":player.GetComponent<PlayerFusionSkills>()?.Equipped;
    }
    static bool Locked(PlayerSkillProgression player,int slot) => slot==1 ? !player.GetComponent<PlayerAbilityLoadout>().SecondaryUnlocked :
        slot==5 || slot==6 ? player.Rank(slot==5?SkillProgressionDefinition.Shield:"blink-step")==0 :
        slot==7 ? !player.GetComponent<PlayerAbilityLoadout>().UltimateAvailable : slot==8 && player.GetComponent<PlayerFusionSkills>()?.SlotUnlocked!=true;
    static string Name(PlayerSkillProgression player,string id) => id=="ultimate" ? MageUITheme.Caption(player.GetComponent<PlayerAbilityLoadout>().Ultimate?.LocalizedName() ?? RiftText.Get("gameplay.ultimate")) :
        MageUITheme.Caption(player.GetComponent<PlayerFusionSkills>()?.Catalog?.Find(id)?.LocalizedTitle() ?? player.Definition(id)?.LocalizedName() ?? (id==null?RiftText.Get("gameplay.empty"):RiftText.Get("localization.unavailable")));
    static string Description(PlayerSkillProgression player,string id)
    {
        if(id==null)return RiftText.Get("gameplay.choose_a_spell_for_this_slot_hotkeys_stay_bound_to_the_same");
        if(id=="ultimate")return RiftText.Get("gameplay.your_school_s_unique_power_requires_the_epic_staff_equipped_cooldown")+
            (player.GetComponent<PlayerAbilityLoadout>().Ultimate?.cooldownSeconds ?? 0).ToString("0.#",RiftText.Culture)+" s.";
        var recipe=player.GetComponent<PlayerFusionSkills>()?.Catalog?.Find(id);
        if(recipe!=null)return recipe.LocalizedDescription();
        return MageUITheme.Description(player.Definition(id)?.At(Mathf.Max(1,player.Rank(id)))?.LocalizedDescription()) ?? RiftText.Get("gameplay.learn_this_spell_in_talents");
    }
    static void DrawArt(Rect rect,PlayerSkillProgression player,string id,float opacity)
    {
        var color=GUI.color;GUI.color=new Color(color.r,color.g,color.b,color.a*opacity);
        var recipe=player.GetComponent<PlayerFusionSkills>()?.Catalog?.Find(id);
        if(recipe!=null)
        {
            Icon(new Rect(rect.x,rect.y,rect.width*.70f,rect.height*.70f),MageUIArt.Icon(recipe.first==MageFusionCatalog.MeteorIngredient?"meteor":recipe.first));
            Icon(new Rect(rect.x+rect.width*.3f,rect.y+rect.height*.3f,rect.width*.70f,rect.height*.70f),MageUIArt.Icon(recipe.second));
        }
        else Icon(rect,id=="ultimate"?MageUIArt.Ultimate(player.GetComponent<MageLoadoutController>().Specialization.school):MageUIArt.Icon(id));
        GUI.color=color;
    }
    static void Icon(Rect rect,Sprite art)
    {
        if(art==null)return;
        var uv=art.rect;uv.x/=art.texture.width;uv.width/=art.texture.width;uv.y/=art.texture.height;uv.height/=art.texture.height;
        GUI.DrawTextureWithTexCoords(rect,art.texture,uv);
    }
    void Styles()
    {
        if(label!=null)return;
        label=new GUIStyle(GUI.skin.label){fontSize=15,padding=new RectOffset(),wordWrap=true};
        small=new GUIStyle(label){fontSize=13};
        title=new GUIStyle(label){fontSize=18,fontStyle=FontStyle.Bold};
        centered=new GUIStyle(small){alignment=TextAnchor.UpperCenter};
        badge=new GUIStyle(small){fontSize=12,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleCenter,wordWrap=false};
    }
    static Rect Inset(Rect rect,float inset)=>new Rect(rect.x+inset,rect.y+inset,rect.width-inset*2,rect.height-inset*2);
    static void Frame(Rect rect,Color color,bool selected)
    {
        MagePauseStyle.Line(rect,color);MagePauseStyle.Line(Inset(rect,selected?2:1),selected?new Color(.13f,.08f,.20f):Ink);
        if(selected)MagePauseStyle.Line(new Rect(rect.x+8,rect.yMax+3,rect.width-16,2),Purple);
    }
    void Badge(Rect rect,string text)
    {
        MagePauseStyle.Line(rect,Ink);
        int size=badge.fontSize;
        while(badge.fontSize>8 && badge.CalcSize(new GUIContent(text)).x>rect.width-2)badge.fontSize--;
        Text(rect,text,badge,Cream);badge.fontSize=size;
    }
    static void DrawLock(Rect rect)
    {
        MagePauseStyle.Line(new Rect(rect.x+3,rect.y,10,11),MageUITheme.Gold);
        MagePauseStyle.Line(new Rect(rect.x+5,rect.y+2,6,7),Ink);
        MagePauseStyle.Line(new Rect(rect.x,rect.y+8,16,12),MageUITheme.Gold);
        MagePauseStyle.Line(new Rect(rect.x+7,rect.y+11,2,5),Ink);
    }
    static void Text(Rect rect,string text,GUIStyle style,Color color)
    {
        var previous=GUI.color;GUI.color=color;GUI.Label(rect,text ?? "",style);GUI.color=previous;
    }
}
