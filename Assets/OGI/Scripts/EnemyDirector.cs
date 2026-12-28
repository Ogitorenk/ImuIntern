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
}
