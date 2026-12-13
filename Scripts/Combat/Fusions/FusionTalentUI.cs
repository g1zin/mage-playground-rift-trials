using System.Linq;
using UnityEngine;

public sealed class FusionTalentUI
{
    string first=SkillProgressionDefinition.Fire,second="wind-gust";
    System.Func<string> messageText;
    string message => messageText?.Invoke();
    Vector2 scroll;
    public void Draw(PlayerSkillProgression player)
    {
        var slot=player.GetComponent<PlayerFusionSkills>();var data=player.TalentTree.fusions;
        if(slot==null||data==null){GUILayout.Label(RiftText.Get("gameplay.combinations_are_unavailable_in_this_scene"));return;}
        var wrap=new GUIStyle(GUI.skin.label){wordWrap=true};
        GUILayout.Label(slot.SlotUnlocked?RiftText.Get("gameplay.combination_altar_one_fusion_slot"):RiftText.Get("gameplay.sealed_altar_unlocks_at_level_15"),
            new GUIStyle(wrap){fontStyle=FontStyle.Bold,normal={textColor=MageUITheme.Gold}});
        GUILayout.Label(RiftText.Get("gameplay.both_spells_must_be_unlocked_combining_costs_no_points_and_does_not"),wrap);
        string[] ingredients=data.recipes.SelectMany(r=>new[]{r.first,r.second}).Distinct().ToArray();
        bool enabled=GUI.enabled;GUI.enabled=enabled&&slot.SlotUnlocked;
        GUILayout.BeginHorizontal();first=Picker(first,ingredients,player);second=Picker(second,ingredients,player);GUILayout.EndHorizontal();GUI.enabled=enabled;
        var selected=data.Pair(first,second);
        scroll=GUILayout.BeginScrollView(scroll,GUILayout.Height(140));
        for(int row=0;row<data.recipes.Length;row+=2)
        {
            GUILayout.BeginHorizontal();
            for(int column=row;column<Mathf.Min(row+2,data.recipes.Length);column++)
            {
                var recipe=data.recipes[column];bool learned=slot.Learned(recipe.id);
                var old=GUI.backgroundColor;GUI.backgroundColor=selected==recipe?new Color(.65f,.45f,.14f):learned?new Color(.3f,.45f,.28f):new Color(.22f,.25f,.35f);
                if(GUILayout.Button(recipe.LocalizedTitle()+"\n"+(slot.Equipped==recipe.id?RiftText.Get("gameplay.equipped"):learned?RiftText.Get("gameplay.created"):RiftText.Get("gameplay.recipe")),GUILayout.Height(46)))
                {first=recipe.first;second=recipe.second;messageText=null;}
                GUI.backgroundColor=old;
            }
            GUILayout.EndHorizontal();
        }
        GUILayout.EndScrollView();selected=data.Pair(first,second);
        if(selected==null){GUILayout.Label(RiftText.Get("gameplay.this_pair_has_none_of_the_eight_selected_fusions_choose_another_spell"),wrap);return;}
        GUILayout.Label(selected.LocalizedTitle(),new GUIStyle(wrap){fontStyle=FontStyle.Bold});GUILayout.Label(selected.LocalizedDescription(),wrap);
        GUILayout.Label(RiftText.Get("gameplay.requires")+MageFusionCatalog.IngredientName(selected.first,player)+" + "+MageFusionCatalog.IngredientName(selected.second,player),wrap);
        bool known=slot.Learned(selected.id);bool ready=player.CanBuyTalent(selected.TalentId,out var reason);
        if(!slot.SlotUnlocked)reason=RiftText.Get("gameplay.reach_level_15_to_use_the_combination_slot");
        bool canEquip=slot.SlotUnlocked&&known&&MageFusionCatalog.Ingredients(selected,player,out _)&&player.GetComponent<PlayerAbilityLoadout>().CanEditFromMenu(out _);
        GUILayout.Label(known?RiftText.Get("gameplay.fusion_created_cooldown")+slot.Cooldown(selected).ToString("0.0",RiftText.Culture)+"s":reason??RiftText.Get("gameplay.ready_to_combine"),wrap);
        GUI.enabled=enabled&&(ready||canEquip);
        if(GUILayout.Button(known?RiftText.Get("gameplay.equip_in_fusion_slot")+PlayerPauseMenu.BindingLabel(slot.Action,"G")+"]":RiftText.Get("gameplay.combine_and_equip_no_extra_cost"),GUILayout.Height(30)))
        {
            bool acquired=known||player.BuyTalentFromMenu(selected.TalentId);
            bool equipped=acquired&&slot.TryEquipFromMenu(selected.id);
            messageText=()=>equipped?selected.LocalizedTitle()+RiftText.Get("gameplay.equipped_2"):RiftText.Get("gameplay.unable_to_equip_right_now");
        }
        GUI.enabled=enabled&&slot.SlotUnlocked&&slot.Equipped!=null;
        if(GUILayout.Button(RiftText.Get("gameplay.empty_fusion_slot")))slot.TryEquipFromMenu(null);GUI.enabled=enabled;
        if(!string.IsNullOrEmpty(message))GUILayout.Label(message,wrap);
    }
    string Picker(string current,string[] choices,PlayerSkillProgression player)
    {
        int index=System.Array.IndexOf(choices,current);if(index<0)index=0;
        var arrow=new GUIStyle(GUI.skin.button){padding=new RectOffset(0,0,0,0)};
        if(GUILayout.Button("<",arrow,GUILayout.Width(25)))index=(index+choices.Length-1)%choices.Length;
        GUILayout.Label(MageFusionCatalog.IngredientName(choices[index],player),GUILayout.Width(180));
        if(GUILayout.Button(">",arrow,GUILayout.Width(25)))index=(index+1)%choices.Length;
        return choices[index];
    }
}
