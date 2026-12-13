using System;
using System.Collections.Generic;
using UnityEngine;

namespace VFXLab.Fusion
{
    [Flags] public enum FusionElement { None = 0, Fire = 1, Ice = 2, Arcane = 4, Stone = 8, Nature = 16, Lightning = 32 }
    public enum FusionPattern { Singularity, Echo, Barrier, Cataclysm, Projectile }
    public enum FusionForm { Legacy, VolcanicBoulder, FireClone, GlacialBoulder, ConductiveRoots,
        GravityMeteor, CryoSingularity, SolarShield, EmberCyclone }

    [CreateAssetMenu(menuName = "Mage Playground/Lab/Fusion catalog")]
    public sealed class FusionCatalog : ScriptableObject
    {
        [Serializable] public sealed class Ingredient
        {
            public string id, title, adjective;
            public FusionElement element;
            public Color color;
            public SkillVFXEffect visual;
            public FireballVFXController fireball;
        }
        [Serializable] public sealed class Recipe
        {
            public string id, title;
            [TextArea] public string description;
            public int first, second;
            public FusionPattern pattern;
            public FusionForm form;
            [Min(1)] public float baseDamage = 12;
            [Min(.5f)] public float baseRadius = 2.4f;
            [Min(1)] public float cooldown = 10;
            public bool Has(int index) => first == index || second == index;
        }
        // Stable indices mirror the existing lab selector, including the separate fireball.
        public const int Fire = 0, Ice = 1, Arcane = 2, Shield = 3, Rock = 4, Wall = 5, Roots = 6,
            Blink = 7, Meteor = 8, Frost = 9, Beam = 10, Vortex = 11, Spear = 12,
            Prison = 13, Dragon = 14, Lightning = 15, Gravity = 16;
        public Ingredient[] ingredients = Array.Empty<Ingredient>();
        public Recipe[] recipes = Array.Empty<Recipe>();
        public bool curated;
        public UnifiedFusionArt art;

        public Recipe Find(int a, int b)
        {
            foreach (var recipe in recipes)
                if (recipe != null && (recipe.first == a && recipe.second == b || recipe.first == b && recipe.second == a)) return recipe;
            return null;
        }
        public FusionElement Elements(Recipe r) => ingredients[r.first].element | ingredients[r.second].element;
        public bool Validate(out string error)
        {
            error = null;
            if (ingredients.Length != 17 || recipes.Length != (curated ? 8 : 136)) { error = "Unexpected ingredient/recipe count."; return false; }
            if (curated && (art == null || !art.IsComplete)) { error = "Missing unified fusion art."; return false; }
            var ids = new HashSet<string>();
            for (int i = 0; i < ingredients.Length; i++)
            {
                var s = ingredients[i];
                if (s == null || string.IsNullOrEmpty(s.id) || !ids.Add(s.id) ||
                    (i == Fire ? s.fireball == null : s.visual == null)) { error = "Missing/duplicate ingredient or visual: " + i; return false; }
            }
            ids.Clear();
            foreach (var r in recipes)
                if (r == null || r.first < 0 || r.second >= ingredients.Length || r.first >= r.second ||
                    !ids.Add(r.id) || string.IsNullOrEmpty(r.title) || string.IsNullOrEmpty(r.description) ||
                    !float.IsFinite(r.baseDamage) || r.baseDamage <= 0 || !float.IsFinite(r.baseRadius) || r.baseRadius <= 0 ||
                    !float.IsFinite(r.cooldown) || r.cooldown <= 0 || !Enum.IsDefined(typeof(FusionPattern), r.pattern))
                { error = "Invalid recipe."; return false; }
            var forms = new HashSet<FusionForm>();
            if (curated) foreach (var r in recipes)
            {
                if (r.form == FusionForm.Legacy || !forms.Add(r.form)) { error = "Missing/duplicate unified form."; return false; }
            }
            else for (int a = 0; a < 17; a++) for (int b = a + 1; b < 17; b++)
                if (Find(a, b) == null) { error = "Missing pair: " + a + "/" + b; return false; }
            return true;
        }
    }
}
