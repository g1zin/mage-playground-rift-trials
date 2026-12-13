using UnityEngine;
using UnityEngine.Rendering;

public sealed class MageNarrativeFragment : MonoBehaviour,IInteractable
{
    MageNarrative owner;
    PlayerRunSession player;
    TextMesh label;
    LineRenderer diamond;
    Transform visual;
    Camera cameraView;
    public int Id { get; private set; }
    public bool CanInteract=>isActiveAndEnabled && owner!=null && player!=null && !player.GetComponent<PlayerCombatHealth>().IsDead &&
        !PlayerPauseMenu.BlocksGameplay && Time.timeScale>0 && (player.transform.position-transform.position).sqrMagnitude<=9;
    public string InteractionLabel=>RiftText.Get("guidecredits.read_record")+(Id+1)+(owner.HasRead(Id)?RiftText.Get("guidecredits.read"):RiftText.Get("guidecredits.optional"));
    public void Initialize(MageNarrative narrative,PlayerRunSession run,int id)
    {
        owner=narrative; player=run; Id=id; cameraView=Camera.main;
        var trigger=gameObject.AddComponent<SphereCollider>(); trigger.isTrigger=true; trigger.center=Vector3.up*.8f; trigger.radius=.55f;
        var node=new GameObject("Record glyph"); node.transform.SetParent(transform,false); visual=node.transform;
        diamond=node.AddComponent<LineRenderer>(); diamond.useWorldSpace=false; diamond.loop=true; diamond.positionCount=4;
        diamond.SetPositions(new[]{new Vector3(0,.32f,0),new Vector3(.24f,0,0),new Vector3(0,-.32f,0),new Vector3(-.24f,0,0)});
        diamond.startWidth=diamond.endWidth=.04f; MageVfxResources.Configure(diamond,MageVfxResources.Ribbon);
        var textNode=new GameObject("Record label"); textNode.transform.SetParent(visual,false); textNode.transform.localPosition=Vector3.up*.55f;
        label=textNode.AddComponent<TextMesh>(); label.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); label.fontSize=48; label.characterSize=.04f;
        label.anchor=TextAnchor.MiddleCenter; label.alignment=TextAlignment.Center;
        var renderer=label.GetComponent<MeshRenderer>(); renderer.sharedMaterial=label.font.material; renderer.shadowCastingMode=ShadowCastingMode.Off;
        // Keep the discoverable glyph and interaction prompt without a permanent caption.
        renderer.enabled = !MageVfxResources.IsGameplay(gameObject.scene);
    }
    public void Interact() { if(CanInteract) owner.Read(Id); }
    void LateUpdate()
    {
        if(owner==null) return;
        if(!PlayerPauseMenu.BlocksGameplay && Time.timeScale>0) visual.localPosition=Vector3.up*(1.1f+Mathf.Sin(Time.time*1.5f+Id)*.06f);
        if(cameraView!=null) visual.rotation=Quaternion.LookRotation(cameraView.transform.forward);
        bool read=owner.HasRead(Id); label.text=RiftText.Get("guidecredits.record")+(Id+1)+(read?RiftText.Get("guidecredits.read"):RiftText.Get("guidecredits.f"));
        label.color=diamond.startColor=diamond.endColor=read?MageUITheme.Muted:MageUITheme.Gold;
    }
}
