using UnityEngine;
using UnityEngine.AI;

// Move only the arriving player on unscaled time; encounters and the run clock
// remain frozen. The native controller still resolves collisions on every step.
[DefaultExecutionOrder(16000)]
[DisallowMultipleComponent]
public sealed class MageArrivalWalk : MonoBehaviour
{
    const float PreferredDistance=3.2f;
    const float NominalSpeed=1.5f;
    const float SettleSeconds=.35f;
    CharacterController capsule;
    ThirdPersonPlayerController movement;
    PlayerLocomotionAnimator presentation;
    Animator animator;
    MageCapeSimulation cape;
    Canvas hud;
    AnimatorUpdateMode previousUpdateMode;
    bool previousHudEnabled,begun,restored;
    Vector3 start,end;
    float elapsed,duration,stepDistance,rootHeight;
    public bool IsComplete { get; private set; }
    public float PlannedDistance { get; private set; }
    public float TravelledDistance { get; private set; }
    public Vector3 Destination=>end;
    public float PresentationSpeed { get; private set; }

    public void Begin()
    {
        if(begun)return;
        capsule=GetComponent<CharacterController>();movement=GetComponent<ThirdPersonPlayerController>();
        presentation=GetComponent<PlayerLocomotionAnimator>();animator=GetComponentInChildren<Animator>();
        cape=GetComponentInChildren<MageCapeSimulation>();hud=GetComponent<PlayerGameplayHUD>()?.HudCanvas;
        if(capsule==null || !capsule.enabled || animator==null || presentation==null || !TryRoute())
        { IsComplete=true;return; }
        begun=true;
        previousUpdateMode=animator.updateMode;
        animator.updateMode=AnimatorUpdateMode.UnscaledTime;
        if(hud!=null){previousHudEnabled=hud.enabled;hud.enabled=false;}
        // This reposition happens while the arrival cover is still opaque.
        capsule.enabled=false;transform.position=start;capsule.enabled=true;
        Physics.SyncTransforms();capsule.Move(Vector3.down*.03f);
        presentation.BeginArrivalPresentation();presentation.PresentArrivalSpeed(0,1f/60);
        cape?.ResetSimulation();
        var camera=Camera.main;
        camera?.GetComponent<ThirdPersonOrbitCamera>()?.RefreshAfterTeleport();
        camera?.GetComponent<ScrollWheelCameraZoom>()?.RefreshAfterTeleport();
    }
    bool TryRoute()
    {
        if(!NavMesh.SamplePosition(transform.position,out var destination,2,NavMesh.AllAreas))return false;
        rootHeight=(capsule.height*.5f-capsule.center.y)*transform.lossyScale.y+capsule.skinWidth*.25f;
        end=destination.position+Vector3.up*rootHeight;
        Vector3 forward=Vector3.ProjectOnPlane(transform.forward,Vector3.up).normalized;
        // Prefer a straight approach ending at the authored spawn. Shorten or
        // angle it only when terrain, navmesh borders or scenery require it.
        foreach(float length in new[]{PreferredDistance,2.4f,1.6f,1f})
            foreach(float angle in new[]{0f,25f,-25f,50f,-50f})
            {
                var direction=Quaternion.Euler(0,angle,0)*forward;
                var candidate=destination.position-direction*length;
                if(!NavMesh.SamplePosition(candidate,out var origin,.45f,NavMesh.AllAreas))continue;
                if(Vector3.Distance(candidate,origin.position)>.45f || Mathf.Abs(origin.position.y-destination.position.y)>.5f)continue;
                if(NavMesh.Raycast(origin.position,destination.position,out _,NavMesh.AllAreas))continue;
                var root=origin.position+Vector3.up*rootHeight;
                if(!ClearCapsuleRoute(root,end))continue;
                start=root;PlannedDistance=Vector3.Distance(start,end);
                // SmoothStep has a peak derivative of 1.5, matching the existing
                // 1.5 m/s Walk threshold without blending into the running clip.
                duration=PlannedDistance*1.5f/NominalSpeed;
                transform.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(end-start,Vector3.up));
                return true;
            }
        return false;
    }
    bool ClearCapsuleRoute(Vector3 from,Vector3 to)
    {
        float scale=Mathf.Abs(transform.lossyScale.y);
        float radius=capsule.radius*scale*.9f;
        float half=Mathf.Max(0,capsule.height*.5f*scale-radius);
        var center=from+transform.TransformVector(capsule.center);
        var delta=to-from;
        foreach(var hit in Physics.CapsuleCastAll(center+Vector3.up*half,center-Vector3.up*half,radius,delta.normalized,delta.magnitude,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
            if(!hit.collider.transform.IsChildOf(transform))return false;
        return true;
    }
    void Update()
    {
        if(!begun || IsComplete)return;
        float deltaTime=Mathf.Min(Time.unscaledDeltaTime,.05f);
        elapsed+=deltaTime;
        if(elapsed<=duration)
        {
            var desired=Vector3.Lerp(start,end,Mathf.SmoothStep(0,1,elapsed/duration));
            if(NavMesh.SamplePosition(desired-Vector3.up*rootHeight,out var floor,.5f,NavMesh.AllAreas))desired.y=floor.position.y+rootHeight;
            var before=transform.position;
            var collisions=capsule.Move(desired-transform.position+Vector3.down*.03f);
            var horizontal=Vector3.ProjectOnPlane(transform.position-before,Vector3.up);
            TravelledDistance+=horizontal.magnitude;stepDistance+=horizontal.magnitude;
            PresentationSpeed=horizontal.magnitude/Mathf.Max(.001f,deltaTime);
            if(stepDistance>.8f)
            {
                stepDistance-=.8f;
                // The world's audio is paused; this existing voice lane allows
                // only quiet arrival footsteps and respects the audio settings.
                MageAudio.Play(MageSound.Step,transform.position,MageAudioLane.Interface,.8f);
            }
            if((collisions&CollisionFlags.Sides)!=0 && horizontal.magnitude<.001f)elapsed=duration;
        }
        else PresentationSpeed=0;
        presentation.PresentArrivalSpeed(PresentationSpeed,deltaTime);
        if(elapsed>=duration+SettleSeconds)
        {
            presentation.PresentArrivalSpeed(0,1);IsComplete=true;Restore();
        }
    }
    void LateUpdate()
    {
        if(begun && !IsComplete && cape!=null)cape.Simulate(Mathf.Min(Time.unscaledDeltaTime,.05f));
    }
    public void Restore()
    {
        if(!begun || restored)return;restored=true;
        if(animator!=null)animator.updateMode=previousUpdateMode;
        if(hud!=null)hud.enabled=previousHudEnabled;
        movement?.ResetVerticalMotion();
    }
    void OnDestroy()=>Restore();
}
