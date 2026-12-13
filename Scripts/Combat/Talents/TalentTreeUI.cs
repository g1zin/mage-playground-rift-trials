using UnityEngine;

// IMGUI presentation inside the existing pause menu: no gameplay input or camera ownership.
public sealed class TalentTreeUI
{
    public string SelectedId { get; private set; }
    System.Func<string> feedbackText;
    public string Feedback => feedbackText?.Invoke();
    Vector2 detailScroll;
    int section;
    readonly FusionTalentUI fusionUI=new FusionTalentUI();

    public void Select(string id) { SelectedId = id; feedbackText = null; detailScroll = Vector2.zero; }
    public bool Confirm(PlayerSkillProgression player)
    {
        if (!player.CanBuyTalent(SelectedId, out string reason)) { feedbackText = () => { player.CanBuyTalent(SelectedId,out var currentReason);return currentReason; }; return false; }
        bool bought = player.BuyTalentFromMenu(SelectedId);
        feedbackText = () => bought ? RiftText.Get("content.acquired_2") + player.TalentTree.Find(SelectedId).LocalizedTitle() + "." : RiftText.Get("content.unable_to_acquire");
        return bought;
    }
    public void Draw(PlayerSkillProgression player)
    {
        var tree = player.TalentTree;
        if (tree == null) { GUILayout.Label(RiftText.Get("content.talent_tree_unavailable")); return; }
        if(tree.fusions!=null)
        {
            section=GUILayout.SelectionGrid(section,new[]{RiftText.Get("interface.talents"),RiftText.Get("content.combinations_level_15")},2,GUILayout.Height(28));
            if(section==1){fusionUI.Draw(player);return;}
        }
        if (tree.Find(SelectedId) == null || tree.Find(SelectedId).IsFusion)
            Select(tree.Find(player.GetComponent<PlayerAbilityLoadout>()?.Primary)?.id ?? tree.nodes[0].id);
        GUILayout.Label(RiftText.Get("content.runic_tree_1_point_per_purchase"), new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold });
        Rect area = GUILayoutUtility.GetRect(640, 320, GUILayout.ExpandWidth(true));
        float canvasWidth = area.width - 218, column = canvasWidth / tree.branches.Length;
        var small = new GUIStyle(GUI.skin.label) { fontSize = 11, alignment = TextAnchor.MiddleCenter, padding = new RectOffset(2,2,1,1) };
        var card = new GUIStyle(GUI.skin.button) { fontSize = 12, padding = new RectOffset(3,3,3,3), alignment = TextAnchor.MiddleCenter };
        System.Func<TalentTreeDefinition.Node, Rect> bounds = n => new Rect(area.x + n.branch * column + 3, area.y + 29 + n.row * 60, column - 7, 51);
        for (int i = 0; i < tree.branches.Length; i++)
        {
            var color = GUI.color; GUI.color = tree.branches[i].color;
            GUI.Label(new Rect(area.x + i * column, area.y, column, 25), tree.branches[i].LocalizedTitle(), small); GUI.color = color;
        }
        foreach (var node in tree.nodes)
        {
            if(node.IsFusion)continue;
            var parent = tree.Find(node.prerequisite); if (parent == null) continue;
            Rect from = bounds(parent), to = bounds(node);
            Color color = player.TalentRank(parent.id) >= node.prerequisiteRank ? tree.branches[node.branch].color : new Color(.24f,.29f,.35f);
            // Side routing keeps a long prerequisite link from running through other nodes.
            float x = to.x - 2;
            Line(new Vector2(from.x,from.center.y),new Vector2(x,from.center.y),color);
            Line(new Vector2(x,from.center.y),new Vector2(x,to.center.y),color);
            Line(new Vector2(x,to.center.y),new Vector2(to.x,to.center.y),color);
        }
        foreach (var node in tree.nodes)
        {
            if(node.IsFusion)continue;
            Rect rect = bounds(node); int rank = player.TalentRank(node.id);
            bool available = player.CanBuyTalent(node.id, out _);
            Color state = rank > 0 ? MageUITheme.Gold : available ? tree.branches[node.branch].color : new Color(.30f,.35f,.42f);
            Fill(new Rect(rect.x-2,rect.y-2,rect.width+4,rect.height+4), SelectedId == node.id ? Color.white : state);
            var old = GUI.backgroundColor; GUI.backgroundColor = rank > 0 ? new Color(.42f,.34f,.20f) : available ? new Color(.24f,.40f,.46f) : new Color(.17f,.20f,.25f);
            string caption = node.LocalizedTitle() + "\n" + (rank > 0 ? node.repeatable ? RiftText.Get("gameplay.rank_2")+rank+" +" : rank + "/" + player.MaximumTalentRank(node) : available ? RiftText.Get("content.1_pt") : RiftText.Get("content.sealed"));
            if (GUI.Button(rect,new GUIContent(caption,node.LocalizedDescription()),card)) Select(node.id);
            GUI.backgroundColor = old;
        }
        Rect panel = new Rect(area.x + canvasWidth + 8,area.y,210,area.height);
        Fill(panel, new Color(.04f,.065f,.10f));
        var selected = tree.Find(SelectedId);
        var title = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, normal = { textColor = MageUITheme.Gold } };
        var art = MageUIArt.Icon(selected.skillId) ?? MageUIArt.Icon("talent");
        if (art != null)
        {
            var uv = art.rect; uv.x /= art.texture.width; uv.width /= art.texture.width; uv.y /= art.texture.height; uv.height /= art.texture.height;
            GUI.DrawTextureWithTexCoords(new Rect(panel.x+8,panel.y+9,32,32),art.texture,uv);
        }
        GUI.Label(new Rect(panel.x+48,panel.y+5,panel.width-56,46),selected.LocalizedTitle(),title);
        int current = player.TalentRank(selected.id), max = player.MaximumTalentRank(selected);
        bool canBuy = player.CanBuyTalent(selected.id, out string blocked);
        string description = selected.LocalizedDescription() + "\n\n" + (selected.IsPassive ? RiftText.Get("content.general_passive") : RiftText.Get("interface.ability")) + RiftText.Get("gameplay.rank_4") + current + (selected.repeatable?RiftText.Get("content.repeatable"):"/" + max) + RiftText.Get("content.cost_1_point");
        if(selected.repeatable)
        {
            if(selected.damageMultiplier>1)description+=RiftText.Get("content.damage")+((selected.DamageAt(current)-1)*100).ToString("0.#",RiftText.Culture)+"% → +"+((selected.DamageAt(Mathf.Min(current+1,max))-1)*100).ToString("0.#",RiftText.Culture)+"%";
            if(selected.cooldownMultiplier<1)description+=RiftText.Get("content.cooldown_reduction")+((1-selected.CooldownAt(current))*100).ToString("0.#",RiftText.Culture)+"% → "+((1-selected.CooldownAt(Mathf.Min(current+1,max)))*100).ToString("0.#",RiftText.Culture)+"%";
        }
        if (!string.IsNullOrEmpty(selected.prerequisite)) description += RiftText.Get("content.requires_2") + tree.Find(selected.prerequisite).LocalizedTitle() + RiftText.Get("gameplay.rank_4") + selected.prerequisiteRank;
        if (!selected.IsPassive)
        {
            int next = Mathf.Min(current+1,max);
            description += "\n\n" + (current < max ? RiftText.Get("content.next_rank") : RiftText.Get("content.current_rank")) + MageUITheme.Description(player.Definition(selected.skillId)?.At(next)?.LocalizedDescription());
        }
        description += "\n\n" + (canBuy ? RiftText.Get("content.available_to_acquire") : blocked);
        var body = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true };
        Rect scrollRect = new Rect(panel.x+6,panel.y+54,panel.width-12,205);
        float height = Mathf.Max(scrollRect.height, body.CalcHeight(new GUIContent(description),scrollRect.width-20));
        detailScroll = GUI.BeginScrollView(scrollRect,detailScroll,new Rect(0,0,scrollRect.width-20,height));
        GUI.Label(new Rect(0,0,scrollRect.width-20,height),description,body); GUI.EndScrollView();
        bool oldEnabled = GUI.enabled; GUI.enabled = canBuy;
        if (GUI.Button(new Rect(panel.x+8,panel.y+266,panel.width-16,34),current >= max ? RiftText.Get("content.max_rank") : current == 0 ? RiftText.Get("content.unlock_1") : RiftText.Get("content.upgrade_1"))) Confirm(player);
        GUI.enabled = oldEnabled;
        GUI.Label(new Rect(panel.x+6,panel.y+303,panel.width-12,17),Feedback ?? RiftText.Get("content.select_a_seal_and_confirm"),new GUIStyle(body) { fontSize = 11 });
        GUILayout.Label(RiftText.Get("content.gold_acquired_color_available_gray_locked_white_selected"),new GUIStyle(body) { fontSize = 12 });
    }
    static void Fill(Rect rect, Color color)
    {
        var old = GUI.color; GUI.color = color; GUI.DrawTexture(rect,Texture2D.whiteTexture); GUI.color = old;
    }
    static void Line(Vector2 from, Vector2 to, Color color)
    {
        Fill(new Rect(Mathf.Min(from.x,to.x),Mathf.Min(from.y,to.y),Mathf.Max(1,Mathf.Abs(to.x-from.x)),Mathf.Max(1,Mathf.Abs(to.y-from.y))),color);
    }
}
