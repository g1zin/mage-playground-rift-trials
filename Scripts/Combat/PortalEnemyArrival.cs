using UnityEngine;
using UnityEngine.AI;

// Briefly animates the render-only child. Actor position, AI, colliders and spawn timing stay authoritative.
[DisallowMultipleComponent]
public sealed class PortalEnemyArrival : MonoBehaviour
{
    const float Duration = .4f;
    EnemyHealth owner;
    Transform originalParent;
    Vector3 restPosition, restScale, offset;
    float age, appliedScale=1;
    bool running;

    public static bool Play(EnemyHealth enemy, Transform portal)
    {
        if(enemy==null || portal==null || enemy.IsDead) return false;
        var model=enemy.GetComponentInChildren<EnemyModelAnimator>();
        if(model==null || model.transform==enemy.transform || model.transform.parent==null || model.GetComponentsInChildren<Collider>(true).Length!=0 ||
            model.GetComponentsInChildren<Rigidbody>(true).Length!=0 || model.GetComponentsInChildren<NavMeshAgent>(true).Length!=0) return false;
        var effect=model.GetComponent<PortalEnemyArrival>();
        if(effect==null) effect=model.gameObject.AddComponent<PortalEnemyArrival>();
        effect.Restore();
        effect.owner=enemy; effect.originalParent=model.transform.parent;
        effect.restPosition=model.transform.localPosition; effect.restScale=model.transform.localScale;
        var camera=Camera.main;
        float side=camera!=null && Vector3.Dot(camera.transform.position-portal.position,portal.forward)<0?-1:1;
        effect.offset=effect.originalParent.InverseTransformVector(-portal.forward*side*.65f);
        effect.age=0; effect.running=true; effect.enabled=true; effect.Apply(0);
        return true;
    }
    void Apply(float progress)
    {
        float eased=Mathf.SmoothStep(0,1,progress);
        appliedScale=Mathf.Lerp(.25f,1,eased);
        transform.localPosition=restPosition+offset*(1-eased);
        transform.localScale=restScale*appliedScale;
    }
    void LateUpdate()
    {
        if(!running) return;
        if(owner==null || owner.IsDead || transform.parent!=originalParent) { Restore(); enabled=false; return; }
        if(PlayerPauseMenu.BlocksGameplay || Time.timeScale<=0) return;
        age+=Time.deltaTime; Apply(Mathf.Clamp01(age/Duration));
        if(age>=Duration) { Restore(); enabled=false; }
    }
    void Restore()
    {
        if(!running) return;
        running=false;
        if(transform.parent==originalParent) { transform.localPosition=restPosition; transform.localScale=restScale; }
        // Death presentation may detach the model. Do not move or reparent the corpse.
        else transform.localScale/=appliedScale;
        appliedScale=1;
    }
    void OnDisable() => Restore();
}
