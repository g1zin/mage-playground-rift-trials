using UnityEngine;

// Scene-owned decorative crystal beacons. No colliders, navigation or gameplay callbacks.
public sealed class MageNightWayfinding : MonoBehaviour
{
    public const int LightLimit = 4;
    [SerializeField] Transform[] anchors;
    readonly Light[] lights = new Light[LightLimit];
    readonly Transform[] nearest = new Transform[LightLimit];
    public int BeaconCount => anchors != null ? anchors.Length : 0;
    public int EnabledLightCount { get; private set; }

    void Awake()
    {
        for(int i=0;i<lights.Length;i++)
        {
            var node=new GameObject("Pooled crystal light "+i);node.transform.SetParent(transform,false);
            var light=node.AddComponent<Light>();light.type=LightType.Point;light.range=9.5f;light.intensity=3.5f;
            light.color=new Color(.25f,.72f,1);light.shadows=LightShadows.None;light.enabled=false;lights[i]=light;
        }
    }

    public void Refresh(Transform player)
    {
        for(int i=0;i<nearest.Length;i++)nearest[i]=null;
        if(player!=null && anchors!=null)foreach(var anchor in anchors)
        {
            if(anchor==null)continue;
            float distance=(anchor.position-player.position).sqrMagnitude;
            if(distance>24*24)continue;
            for(int i=0;i<nearest.Length;i++)
            {
                if(nearest[i]!=null && (nearest[i].position-player.position).sqrMagnitude<=distance)continue;
                for(int j=nearest.Length-1;j>i;j--)nearest[j]=nearest[j-1];nearest[i]=anchor;break;
            }
        }
        EnabledLightCount=0;
        for(int i=0;i<lights.Length;i++)
        {
            lights[i].enabled=nearest[i]!=null;
            if(nearest[i]==null)continue;
            lights[i].transform.position=nearest[i].position+Vector3.up*.55f;EnabledLightCount++;
        }
    }
}
