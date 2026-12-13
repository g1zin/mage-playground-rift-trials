using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Mage Playground/Talent Tree")]
public sealed class TalentTreeDefinition : ScriptableObject
{
    [Serializable] public sealed class Branch
    {
        public string title;
        public Color color = Color.white;
    }
    [Serializable] public sealed class Node
    {
        public string id, title;
        public string fusionId;
        [TextArea] public string description;
        [Tooltip("Empty for a passive. Otherwise uses an existing skill catalog ID.")] public string skillId;
        public int branch, row;
        public string prerequisite;
        [Min(1)] public int prerequisiteRank = 1;
        [Range(1, 3)] public int maximumRank = 3;
        [Tooltip("Passive upgrades can be purchased again using each new level's talent point.")] public bool repeatable;
        [Range(.1f, 2)] public float cooldownMultiplier = 1;
        [Range(.1f, 2)] public float damageMultiplier = 1;
        public bool IsFusion => !string.IsNullOrEmpty(fusionId);
        public bool IsPassive => !IsFusion && string.IsNullOrEmpty(skillId);
        public int PurchaseLimit => repeatable ? PlayerExperienceState.MaximumLevel-1 : maximumRank;
        public float DamageAt(int rank) => repeatable ? 1+(damageMultiplier-1)*rank : Mathf.Pow(damageMultiplier,rank);
        public float CooldownAt(int rank) => repeatable ? 1/(1+(1/cooldownMultiplier-1)*rank) : Mathf.Pow(cooldownMultiplier,rank);
    }
    public Branch[] branches = Array.Empty<Branch>();
    public Node[] nodes = Array.Empty<Node>();
    public MageFusionCatalog fusions;
    public Node Find(string id)
    {
        if (nodes != null) foreach (var node in nodes) if (node != null && node.id == id) return node;
        return null;
    }
    public bool Validate(out string error)
    {
        error = "Árvore de talentos inválida.";
        if (branches == null || branches.Length == 0 || nodes == null || nodes.Length == 0) return false;
        var ids = new HashSet<string>(); var skills = new HashSet<string>(); var cells = new HashSet<string>();
        foreach (var node in nodes)
        {
            if (node == null || string.IsNullOrWhiteSpace(node.id) || string.IsNullOrWhiteSpace(node.title) ||
                !ids.Add(node.id) || node.branch < 0 || node.branch >= branches.Length || branches[node.branch] == null ||
                node.row < 0 || !cells.Add(node.branch + ":" + node.row) || node.maximumRank < 1 || node.maximumRank > 3 ||
                node.prerequisiteRank < 1 || !FinitePositive(node.cooldownMultiplier) || !FinitePositive(node.damageMultiplier) ||
                node.repeatable && (!node.IsPassive || node.maximumRank!=1 || node.cooldownMultiplier>1 || node.damageMultiplier<1) ||
                !node.IsPassive && !node.IsFusion && !skills.Add(node.skillId) ||
                node.IsFusion && (fusions==null||fusions.Find(node.fusionId)==null||node.maximumRank!=1)) return false;
        }
        foreach (var node in nodes)
        {
            var seen = new HashSet<string> { node.id }; var current = node;
            while (!string.IsNullOrEmpty(current.prerequisite))
            {
                var parent = Find(current.prerequisite);
                if (parent == null || !seen.Add(parent.id) || current.prerequisiteRank > parent.PurchaseLimit) return false;
                current = parent;
            }
        }
        error = null; return true;
    }
    static bool FinitePositive(float value) => !float.IsNaN(value) && !float.IsInfinity(value) && value > 0;
}
