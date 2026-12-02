using UnityEngine;

/// <summary>피격된 액터의 짧은 정지와 충돌을 고려한 밀림. 전역 시간 배율은 변경하지 않는다.</summary>
public sealed class CombatReaction : MonoBehaviour
{
    float holdUntil, moveUntil, nextStop;
    Vector2 push;
    Animator animator;
    float originalSpeed;
    bool holding;
    Material material;
    readonly RaycastHit2D[] hits = new RaycastHit2D[12];
    public static bool Frozen(Component actor)
    {
        var reaction = actor.GetComponent<CombatReaction>();
        return reaction != null && Time.time < reaction.holdUntil;
    }
    public static CombatReaction Get(Component actor)
    {
        return actor.GetComponent<CombatReaction>() ?? actor.gameObject.AddComponent<CombatReaction>();
    }
    public void Impact(Vector2 from, float weight, bool boss)
    {
        Vector2 direction = (Vector2)transform.position - from;
        if (direction.sqrMagnitude < .001f) direction = Vector2.right;
        Spark(direction.normalized,weight);
        if (boss) return;
        Pause(Mathf.Lerp(.025f,.065f,Mathf.Clamp01(weight/2f)));
        push = direction.normalized * Mathf.Clamp(weight*.22f,.06f,.42f);
        moveUntil = Time.time + .12f;
    }
    public void Pause(float seconds)
    {
        if (Time.time < nextStop) return;
        nextStop = Time.time + .1f;
        holdUntil = Time.time + seconds;
    }
    void LateUpdate()
    {
        if(!holding && Time.time<holdUntil)
        {
            animator=GetComponent<Animator>();
            if(animator!=null){originalSpeed=animator.speed;holding=true;animator.speed=0;}
        }
        if (holding && Time.time >= holdUntil) Restore();
    }
    public static bool ConsumeMovement(MonsterBase monster)
    {
        var reaction = monster.GetComponent<CombatReaction>();
        if (reaction == null) return false;
        if (Time.time < reaction.holdUntil) return true;
        if (Time.time >= reaction.moveUntil) return false;
        var body = monster.GetComponent<Rigidbody2D>();
        Vector2 delta = reaction.push * (Time.fixedDeltaTime/.12f);
        float distance = delta.magnitude;
        var filter = new ContactFilter2D { useTriggers=false };
        int count = body.Cast(delta.normalized,filter,reaction.hits,distance+.02f);
        for(int i=0;i<count;i++)
        {
            var collider=reaction.hits[i].collider;
            if(collider == null || collider.GetComponentInParent<PlayerStats>() != null) continue;
            distance=Mathf.Min(distance,Mathf.Max(0,reaction.hits[i].distance-.02f));
        }
        body.MovePosition(body.position+delta.normalized*distance);
        return true;
    }
    void Spark(Vector2 direction,float weight)
    {
        if(material==null) material=new Material(Shader.Find("Sprites/Default"));
        var go=new GameObject("검격 명중");
        go.transform.SetParent(transform,false);
        var line=go.AddComponent<LineRenderer>();
        line.sharedMaterial=material; line.useWorldSpace=false;
        line.sortingOrder=YSortRenderer.WorldOverlayOrder;
        line.startColor=new Color(1,.94f,.76f); line.endColor=new Color(.7f,.85f,1,.2f);
        line.startWidth=.05f; line.endWidth=.015f; line.positionCount=3;
        var cross=new Vector2(-direction.y,direction.x)*Mathf.Clamp(.15f+weight*.09f,.17f,.35f);
        line.SetPositions(new[]{(Vector3)(-cross-direction*.08f),Vector3.zero,(Vector3)(cross+direction*.08f)});
        Destroy(go,.10f);
    }
    void Restore()
    {
        if(animator!=null) animator.speed=originalSpeed;
        holding=false;
    }
    void OnDisable() { Restore(); holdUntil=moveUntil=0; push=Vector2.zero; }
    void OnDestroy() { if(material!=null) Destroy(material); }
}
