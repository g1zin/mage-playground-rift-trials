using System;
using UnityEngine;
using VFXLab.Fusion;

[CreateAssetMenu(menuName="Mage Playground/Gameplay Fusion Catalog")]
public sealed class MageFusionCatalog : ScriptableObject
{
    public const int UnlockLevel=15;
    public const string MeteorIngredient="ultimate-fire";
    [Serializable] public sealed class Recipe
    {
        public string id,title,description,first,second;
        public FusionForm form;
        public float damage=1.5f,radius=2.6f,cooldown=16,range=20;
        public string TalentId=>"fusion:"+id;
    }
    public UnifiedFusionArt art;
    public Recipe[] recipes=Array.Empty<Recipe>();
    public Recipe Find(string id)=>Array.Find(recipes,r=>r.id==id);
    public Recipe Pair(string a,string b)=>Array.Find(recipes,r=>r.first==a&&r.second==b||r.first==b&&r.second==a);
    public static MageFusionCatalog Load()=>Resources.Load<MageFusionCatalog>("MageFusions/GameplayFusions");
    public bool Validate(out string error)
    {
        error="Catálogo de fusões inválido.";
        if(art==null||!art.IsComplete||recipes.Length!=8)return false;
        var ids=new System.Collections.Generic.HashSet<string>();var forms=new System.Collections.Generic.HashSet<FusionForm>();
        foreach(var r in recipes)
            if(r==null||string.IsNullOrEmpty(r.id)||!ids.Add(r.id)||r.first==r.second||
                string.IsNullOrEmpty(r.first)||string.IsNullOrEmpty(r.second)||r.form==FusionForm.Legacy||!forms.Add(r.form)||
                !float.IsFinite(r.damage)||r.damage<=0||!float.IsFinite(r.radius)||r.radius<=0||
                !float.IsFinite(r.cooldown)||r.cooldown<=0||!float.IsFinite(r.range)||r.range<=0)return false;
        error=null;return true;
    }
    public static string IngredientName(string id,PlayerSkillProgression player)=>id==MeteorIngredient?RiftText.Get("ultimate.fire.name"):player.Definition(id)?.LocalizedName()??RiftText.Get("localization.unavailable");
    public static bool Ingredients(MageFusionCatalog.Recipe recipe,PlayerSkillProgression player,out string reason)
    {
        reason=null;
        foreach(string id in new[]{recipe.first,recipe.second})
        {
            if(id==MeteorIngredient)
            {
                var gear=player.GetComponent<MageLoadoutController>();var ultimate=player.GetComponent<UltimateAbilityController>();
                if(gear?.Specialization?.school!=MageSchool.Fire||gear.HasEquippedEpicStaff!=true||ultimate?.IsUnlocked!=true)
                {reason=RiftText.Get("gameplay.requires_the_fire_ultimate_and_an_equipped_epic_staff");return false;}
            }
            else if(player.Rank(id)<1){reason=RiftText.Get("gameplay.unlock")+IngredientName(id,player)+RiftText.Get("gameplay.in_the_talent_tree");return false;}
        }
        return true;
    }
    public static bool SnapshotIngredients(Recipe recipe,MageRunSnapshot snapshot)
    {
        foreach(string id in new[]{recipe.first,recipe.second})
            if(id==MeteorIngredient ? snapshot.school!=MageSchool.Fire||!snapshot.epicStaff : snapshot.Rank(id)<1)return false;
        return true;
    }
}
