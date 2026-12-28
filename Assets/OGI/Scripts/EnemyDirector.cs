using UnityEngine;

/// <summary>Kalabalıkta herkes aynı anda vurmasın: yakıncılar sırayla saldırır.</summary>
public static class EnemyDirector
{
    private const float Gap = 1.35f;
    private static float next;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() => next = 0f;

    public static bool TryAttack()
    {
        if (Time.time < next && next - Time.time <= Gap) return false;
        next = Time.time + Gap;
        return true;
    }

    private static readonly System.Collections.Generic.List<UnityEngine.AI.NavMeshAgent> all = new System.Collections.Generic.List<UnityEngine.AI.NavMeshAgent>();

    /// <summary>Düşmanlar iç içe girmesin: yakındakinden hafifçe uzaklaştırır.</summary>
    public static void Separate(UnityEngine.AI.NavMeshAgent me, float space)
    {
        if (!all.Contains(me)) all.Add(me);
        Vector3 push = Vector3.zero;
        for (int i = all.Count - 1; i >= 0; i--)
        {
            var o = all[i];
            if (o == null) { all.RemoveAt(i); continue; }
            if (o == me || !o.enabled) continue;
            Vector3 d = me.transform.position - o.transform.position;
            d.y = 0f;
            float m = d.magnitude;
            if (m < space) push += (m > 0.05f ? d / m : new Vector3(Mathf.Sin(me.GetInstanceID()), 0f, Mathf.Cos(me.GetInstanceID()))) * (space - m);
        }
        if (push != Vector3.zero && me.enabled && me.isOnNavMesh) me.Move(push * (3.5f * Time.deltaTime));
    }
}
