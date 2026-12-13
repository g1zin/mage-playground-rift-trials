using UnityEngine;

// Reusable procedural sigil: no gameplay colliders, particles or dynamic lights.
[DefaultExecutionOrder(50)]
public sealed class ArcaneChargeSigil : MonoBehaviour
{
    private PlayerSpellCaster caster;
    private PlayerCombatHealth health;
    private LineRenderer[] strokes;
    private Vector3[][] paths;
    private float[] starts, ends;
    private float progress, releaseAge;
    private bool releasing;
    private int rank, reachedStage;
    private float pulseAt = float.NegativeInfinity;
    private MaterialPropertyBlock glow;
    private bool ultimateVisual;
    public bool IsUltimateVisual => ultimateVisual;
    public int StagePulseCount => reachedStage;
    public float Progress => progress;
    public bool IsReleasing => releasing;
    public void Initialize(PlayerSpellCaster owner, bool ornateUltimate = false)
    {
        caster = owner; health = owner.GetComponent<PlayerCombatHealth>();
        ultimateVisual = ornateUltimate;
        glow = new MaterialPropertyBlock();
        paths = new Vector3[10][]; starts = new float[10]; ends = new float[10]; strokes = new LineRenderer[ultimateVisual ? 10 : 3];
        paths[0] = Ring(.65f, 65); starts[0] = .25f; ends[0] = .5f;
        paths[1] = Ring(.51f, 49); starts[1] = .5f; ends[1] = ultimateVisual ? .8f : 1f;
        paths[2] = new[]{new Vector3(0,-.31f,0),new Vector3(-.37f,.24f,0),new Vector3(.37f,.24f,0),new Vector3(0,-.31f,0)};
        starts[2] = 0; ends[2] = .25f;
        paths[9] = new Vector3[6];
        for (int i = 0; i < 6; i++)
        {
            float angle = Mathf.PI * .5f + (i * 2 % 5) * Mathf.PI * 2 / 5;
            paths[9][i] = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0) * .46f;
        }
        starts[9] = .5f; ends[9] = .95f;
        for (int i = 0; i < 6; i++)
        {
            float a = i * Mathf.PI / 3;
            Vector3 radial = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0), tangent = new Vector3(-radial.y, radial.x, 0);
            Vector3 center = radial * .575f;
            paths[i+3] = new[]{center-radial*.04f-tangent*.035f,center+radial*.04f,center-radial*.04f+tangent*.035f,center-radial*.015f,center+radial*.04f};
            starts[i+3] = .7f + i*.035f; ends[i+3] = .8f + i*.04f;
        }
        for (int i = 0; i < strokes.Length; i++)
        {
            var line = CombatDesignVisuals.Line(transform, new Color(.65f,.22f,1f), i == 0 ? .035f : .022f);
            line.name = "Arcane sigil stroke " + i; line.useWorldSpace = false; line.positionCount = 0;
            line.numCornerVertices = 3; line.numCapVertices = 3; strokes[i] = line;
        }
    }
    private static Vector3[] Ring(float radius, int count)
    {
        var points = new Vector3[count];
        for(int i=0;i<count;i++){float angle=Mathf.PI*.5f+i*Mathf.PI*2/(count-1);points[i]=new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0)*radius;}
        return points;
    }
    public void Begin()
    {
        releasing = false; releaseAge = 0; progress = 0;
        rank = ultimateVisual ? 3 : caster.ArcaneMissileCapacity; reachedStage = 0; pulseAt = float.NegativeInfinity;
        gameObject.SetActive(true); Refresh(0);
    }
    public void Refresh(float charge)
    {
        if (releasing) return;
        progress = Mathf.Clamp01(charge);
        int stage = rank == 1 ? (progress >= 1 ? 1 : 0) : progress >= 1 ? 3 : progress >= .5f ? 2 : progress >= .25f ? 1 : 0;
        if (stage > reachedStage) { reachedStage = stage; pulseAt = Time.time; }
        Place(); Draw(1);
    }
    public void Release(bool complete)
    {
        progress = complete ? 1 : Mathf.Max(.15f, progress); releasing = true; releaseAge = 0;
        gameObject.SetActive(true); Place(); Draw(1.3f);
    }
    public void Hide() { releasing = false; gameObject.SetActive(false); }
    public void RefreshUltimate(Vector3 position, Quaternion rotation, float charge, float scale)
    {
        if (!ultimateVisual) return;
        Refresh(charge);
        transform.SetPositionAndRotation(position, rotation);
        transform.localScale = Vector3.one * scale;
    }
    private void Place()
    {
        if(caster==null || ultimateVisual)return;
        transform.position = caster.ArcaneOrbOrigin(0) + Vector3.up*.2f;
        transform.rotation = Quaternion.Euler(0,caster.AimCamera.transform.eulerAngles.y,0);
        transform.localScale = Vector3.one;
    }
    private void Draw(float width)
    {
        float pulse = Mathf.Clamp01(1 - (Time.time - pulseAt) / .24f);
        pulse *= pulse;
        glow.SetColor("_BaseColor", Color.Lerp(new Color(.65f,.22f,1f), new Color(1f,.9f,1f), pulse));
        for(int i=0;i<strokes.Length;i++)
        {
            float fraction = rank == 1 ? (i == 2 ? progress : 0) : Mathf.InverseLerp(starts[i], ends[i], progress);
            var path = paths[i]; var line = strokes[i];
            if(fraction<=0){line.positionCount=0;continue;}
            float along = fraction*(path.Length-1); int whole=Mathf.FloorToInt(along);
            int count = Mathf.Min(path.Length,whole+2); line.positionCount=count;
            for(int j=0;j<count-1;j++)line.SetPosition(j,path[j]);
            line.SetPosition(count-1,Vector3.Lerp(path[Mathf.Min(whole,path.Length-1)],path[Mathf.Min(whole+1,path.Length-1)],along-whole));
            line.widthMultiplier=(i==0?.035f:.022f)*width*(1 + pulse * .65f);
            line.SetPropertyBlock(glow);
        }
    }
    private void LateUpdate()
    {
        // Ultimate controller owns its aim, duration, cancellation and parent lifetime.
        if (ultimateVisual) return;
        if(caster==null||!caster.isActiveAndEnabled||health!=null&&health.IsDead||PlayerPauseMenu.BlocksGameplay){Hide();return;}
        if(!releasing){Refresh(caster.ArcaneChargeFraction);return;}
        releaseAge += Time.deltaTime; Place();
        if(releaseAge>=.32f){Hide();return;}
        Draw((1-releaseAge/.32f)*1.3f);
    }
}
